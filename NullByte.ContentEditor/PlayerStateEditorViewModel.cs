using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Formulas;
using NullByte.Core.Persistence;
using NullByte.Core.Programs;
using NullByte.Core.World;

namespace NullByte.ContentEditor;

public sealed partial class PlayerStateEditorViewModel : ObservableObject
{
    private static readonly string[] KnownCapabilities =
    [
        "host.controls", "player.inspect", "player.profile", "network.scan", "network.analyze",
        "network.connect", "server.root-access", "server.backdoor", "server.operations",
        "files.navigation", "files.read", "files.manage", "scripts.execute", "scripts.inspect",
        "scripts.control", "botnet.inspect", "botnet.purchase", "botnet.upgrade",
        "cloud.inspect", "cloud.purchase", "cloud.manage", "system.dialog",
        "factions.inspect", "factions.manage", "augmentations.inspect", "augmentations.purchase",
        "prestige.install", "activities.learn", "activities.work", "activities.crime", "activities.manage"
    ];

    private readonly IContentEditorDialogService dialogs;
    private readonly SaveGameSerializer serializer = new();
    private SaveGame? save;
    private bool suppressChanges;

    [ObservableProperty] private string? savePath;
    [ObservableProperty] private double money;
    [ObservableProperty] private bool isDirty;
    [ObservableProperty] private bool hasSaveGame;
    [ObservableProperty] private string status = "Open a save game to edit player state.";

    public string SavePathDisplay => string.IsNullOrWhiteSpace(SavePath)
        ? string.Empty
        : SavePath + (IsDirty ? "*" : string.Empty);

    partial void OnSavePathChanged(string? value)
    {
        OnPropertyChanged(nameof(SavePathDisplay));
        ReloadCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsDirtyChanged(bool value) => OnPropertyChanged(nameof(SavePathDisplay));

    public bool AreAllCapabilitiesUnlocked => Capabilities.Count > 0 && Capabilities.All(capability => capability.IsUnlocked);
    public string CapabilityToggleButtonText => AreAllCapabilitiesUnlocked ? "Unselect all" : "Unlock all";

    public ObservableCollection<SkillEditorViewModel> Skills { get; } = [];
    public ObservableCollection<ProgramEditorViewModel> Programs { get; } = [];
    public ObservableCollection<CapabilityEditorViewModel> Capabilities { get; } = [];

    public PlayerStateEditorViewModel(IContentEditorDialogService dialogs)
    {
        this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));

        // Keep the skill editor visible before a save is opened; editing remains disabled
        // until there is an actual save game to modify.
        var initialState = InitialGameStateFactory.Create(NarrativeProgressionMode.Tutorial);
        var formulas = CreateSkillFormulas(initialState.Augmentations);
        foreach (var kind in Enum.GetValues<SkillKind>())
        {
            var skill = new SkillEditorViewModel(kind, 0, formulas);
            skill.Changed += OnChildChanged;
            Skills.Add(skill);
        }
    }

    private static SkillFormulas CreateSkillFormulas(AugmentationState state)
    {
        var factions = ProgressionCatalogFactory.CreateDefaultFactions();
        var augmentations = ProgressionCatalogFactory.CreateDefaultAugmentations(factions);
        return new SkillFormulas(new BalanceConfig(), PlayerModifiers.From(augmentations, state));
    }

    [RelayCommand]
    private void OpenSaveGame()
    {
        var path = dialogs.SelectSaveGameFile();
        if (path is not null)
            LoadSaveGame(path);
    }

    [RelayCommand(CanExecute = nameof(CanReload))]
    private void Reload()
    {
        if (!string.IsNullOrWhiteSpace(SavePath))
            LoadSaveGame(SavePath);
    }

    private bool CanReload() => !string.IsNullOrWhiteSpace(SavePath);

    private void LoadSaveGame(string path)
    {
            try
            {
                var loaded = serializer.Deserialize(File.ReadAllText(path));
                var restored = SaveGameMapper.Restore(loaded);
                var formulas = CreateSkillFormulas(restored.State.Augmentations);
    
                suppressChanges = true;
                save = loaded;
                SavePath = path;
                Money = loaded.Player.Money;
                Skills.Clear();
                foreach (var kind in Enum.GetValues<SkillKind>())
                {
                    var key = kind.ToString().ToLowerInvariant();
                    loaded.Player.Skills.TryGetValue(key, out var experience);
                    var skill = new SkillEditorViewModel(kind, experience, formulas);
                    skill.Changed += OnChildChanged;
                    Skills.Add(skill);
                }
                HasSaveGame = true;
    
                Programs.Clear();
                var programIds = ProgramCatalog.All.Select(program => program.Id)
                    .Union(loaded.Player.OwnedProgramIds, StringComparer.OrdinalIgnoreCase)
                    .Order(StringComparer.OrdinalIgnoreCase);
                foreach (var id in programIds)
                {
                    ProgramCatalog.TryGet(id, out var definition);
                    var item = new ProgramEditorViewModel(id, definition?.Name ?? id, loaded.Player.OwnedProgramIds.Contains(id, StringComparer.OrdinalIgnoreCase));
                    item.Changed += OnChildChanged;
                    Programs.Add(item);
                }
    
                Capabilities.Clear();
                var capabilityIds = KnownCapabilities
                    .Union(loaded.Narrative.UnlockedCapabilities, StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal);
                foreach (var id in capabilityIds)
                {
                    var item = new CapabilityEditorViewModel(id, loaded.Narrative.UnlockedCapabilities.Contains(id, StringComparer.Ordinal));
                    item.Changed += OnChildChanged;
                    Capabilities.Add(item);
                }
    
                OnPropertyChanged(nameof(AreAllCapabilitiesUnlocked));
                OnPropertyChanged(nameof(CapabilityToggleButtonText));
                IsDirty = false;
                Status = $"Loaded {Path.GetFileName(path)}.";
            }
            catch (Exception exception)
            {
                dialogs.ShowError("Could not open save game", exception.Message);
            }
            finally
            {
                suppressChanges = false;
                SaveCommand.NotifyCanExecuteChanged();
            }
    }

    [RelayCommand]
    private void UnlockAllCapabilities()
    {
        var unlock = !AreAllCapabilitiesUnlocked;
        foreach (var capability in Capabilities)
            capability.IsUnlocked = unlock;
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        if (save is null || string.IsNullOrWhiteSpace(SavePath))
            return;

        SaveTo(SavePath);
    }

    [RelayCommand]
    private void SaveAs()
    {
        if (save is null)
            return;

        var path = dialogs.SelectSaveGameSavePath(SavePath);
        if (path is not null)
            SaveTo(path);
    }

    private bool CanSave() => save is not null && IsDirty && !string.IsNullOrWhiteSpace(SavePath);

    private void SaveTo(string path)
    {
        try
        {
            if (save is null)
                return;

            if (!double.IsFinite(Money) || Money < 0)
                throw new InvalidDataException("Money must be a finite, non-negative value.");

            var skills = Skills.ToDictionary(
                skill => skill.Kind.ToString().ToLowerInvariant(),
                skill => skill.Experience,
                StringComparer.Ordinal);

            if (skills.Values.Any(value => !double.IsFinite(value) || value < 0))
                throw new InvalidDataException("Skill experience must be finite and non-negative.");

            var updated = save with
            {
                Player = save.Player with
                {
                    Money = Money,
                    Skills = skills,
                    OwnedProgramIds = Programs.Where(program => program.IsOwned).Select(program => program.Id).ToArray()
                },
                Narrative = save.Narrative with
                {
                    UnlockedCapabilities = Capabilities.Where(capability => capability.IsUnlocked).Select(capability => capability.Id).ToArray()
                }
            };

            // Run the same validation used by the game before replacing the file.
            _ = SaveGameMapper.Restore(updated);

            var temporaryPath = path + ".tmp";
            try
            {
                File.WriteAllText(temporaryPath, serializer.Serialize(updated));
                File.Move(temporaryPath, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }

            save = updated;
            SavePath = path;
            IsDirty = false;
            Status = $"Saved {Path.GetFileName(path)}.";
            SaveCommand.NotifyCanExecuteChanged();
        }
        catch (Exception exception)
        {
            dialogs.ShowError("Could not save player state", exception.Message);
        }
    }

    private void OnChildChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(AreAllCapabilitiesUnlocked));
        OnPropertyChanged(nameof(CapabilityToggleButtonText));
        MarkDirty();
    }

    partial void OnMoneyChanged(double value) => MarkDirty();

    private void MarkDirty()
    {
        if (suppressChanges || save is null || IsDirty)
            return;

        IsDirty = true;
        Status = "Modified";
        SaveCommand.NotifyCanExecuteChanged();
    }
}

public sealed partial class SkillEditorViewModel : ObservableObject
{
    private readonly SkillFormulas formulas;

    [ObservableProperty] private double experience;
    [ObservableProperty] private int targetLevel = 1;

    public SkillKind Kind { get; }
    public string Name => Kind.ToString();
    public int CurrentLevel => formulas.CalculateLevel(Kind, Experience);

    public event EventHandler? Changed;

    public SkillEditorViewModel(SkillKind kind, double experience, SkillFormulas formulas)
    {
        Kind = kind;
        this.experience = experience;
        this.formulas = formulas ?? throw new ArgumentNullException(nameof(formulas));
        targetLevel = CurrentLevel;
    }

    [RelayCommand]
    private void SetTargetLevel()
    {
        if (TargetLevel < 1)
            throw new ArgumentOutOfRangeException(nameof(TargetLevel), "Target level must be at least 1.");

        var requiredExperience = formulas.CalculateExperienceForLevel(Kind, TargetLevel);
        Experience = Math.Ceiling(Math.Max(Experience, requiredExperience));
    }

    partial void OnExperienceChanged(double value)
    {
        OnPropertyChanged(nameof(CurrentLevel));
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

public sealed partial class ProgramEditorViewModel(string id, string name, bool isOwned) : ObservableObject
{
    [ObservableProperty] private bool isOwned = isOwned;
    public string Id { get; } = id;
    public string Name { get; } = name;
    public event EventHandler? Changed;
    partial void OnIsOwnedChanged(bool value) => Changed?.Invoke(this, EventArgs.Empty);
}

public sealed partial class CapabilityEditorViewModel(string id, bool isUnlocked) : ObservableObject
{
    [ObservableProperty] private bool isUnlocked = isUnlocked;
    public string Id { get; } = id;
    public event EventHandler? Changed;
    partial void OnIsUnlockedChanged(bool value) => Changed?.Invoke(this, EventArgs.Empty);
}
