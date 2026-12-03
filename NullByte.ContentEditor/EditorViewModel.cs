using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Content;
using NullByte.Core.Narrative;
namespace NullByte.ContentEditor;

public sealed partial class NarrativeDiscoveryViewModel(NarrativeDiscoveryDefinition definition) : ObservableObject
{
    [ObservableProperty] private string id = definition.Id;
    [ObservableProperty] private string hostname = definition.Hostname;
    [ObservableProperty] private string path = definition.Path;
    [ObservableProperty] private string requirement = definition.Requirement;
    [ObservableProperty] private string? message = definition.Message;
    [ObservableProperty] private string fileContent = definition.FileContent;
    public NarrativeDiscoveryDefinition ToDefinition() => new() { Id = Id, Hostname = Hostname, Path = Path, Requirement = Requirement, Message = Message, FileContent = FileContent };
}
public sealed partial class NarrativeEventViewModel(NarrativeEventDefinition definition) : ObservableObject
{
    [ObservableProperty] private string id = definition.Id;
    [ObservableProperty] private string act = definition.Act;
    [ObservableProperty] private string milestoneId = definition.MilestoneId;
    [ObservableProperty] private string text = definition.Text;
    public NarrativeEventDefinition ToDefinition() => new() { Id = Id, Act = Act, MilestoneId = MilestoneId, Text = Text };
    public NarrativeEntry ToEntry()
    {
        if (!Enum.TryParse<NarrativeAct>(Act, true, out var parsedAct))
            throw new InvalidDataException($"Unknown narrative act '{Act}' for event '{Id}'.");
        return new NarrativeEntry(Id, parsedAct, MilestoneId, Text);
    }
}
public partial class EditorViewModel : ObservableObject
{
    private readonly IContentEditorDialogService dialogs;
    private ContentProjectDefinition? project;
    private bool suppressChanges;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(WindowTitle))] private string projectPath = string.Empty;
    [ObservableProperty] private NarrativeDiscoveryViewModel? selectedDiscovery;
    [ObservableProperty] private NarrativeEventViewModel? selectedEvent;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(WindowTitle))] private bool isDirty;
    [ObservableProperty] private string status = "Open a content project to begin.";
    public ObservableCollection<NarrativeDiscoveryViewModel> Discoveries { get; } = [];
    public ObservableCollection<NarrativeEventViewModel> Events { get; } = [];
    public NetworkEditorViewModel Network { get; } = new();
    public ProgressionEditorViewModel Progression { get; } = new();
    public PlayerStateEditorViewModel PlayerState { get; }
    public IReadOnlyList<string> Requirements { get; } = ["optional", "required"];
    public IReadOnlyList<string> Acts { get; } = Enum.GetValues<NarrativeAct>().Select(v => JsonNamingPolicy.CamelCase.ConvertName(v.ToString())).ToArray();
    public string WindowTitle => IsDirty ? "NullByte Content Editor *" : "NullByte Content Editor";
    public EditorViewModel(IContentEditorDialogService dialogs)
    {
        this.dialogs = dialogs;
        Network.Changed += OnNetworkChanged;
        Progression.Changed += OnProgressionChanged;
        PlayerState = new PlayerStateEditorViewModel(dialogs);
    }
    [RelayCommand]
    private void OpenProject()
    {
        var root = dialogs.SelectContentProjectDirectory();
        if (root is not null) LoadProject(root);
    }
    public void LoadProject(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        try
        {
            suppressChanges = true;
            project = ContentProjectSerializer.Load(root);
            foreach (var item in Discoveries) item.PropertyChanged -= OnDiscoveryPropertyChanged;
            Discoveries.Clear();
            foreach (var def in project.NarrativeDefinition.Discoveries)
            {
                var vm = new NarrativeDiscoveryViewModel(def); vm.PropertyChanged += OnDiscoveryPropertyChanged; Discoveries.Add(vm);
            }
            foreach (var item in Events) item.PropertyChanged -= OnEventPropertyChanged;
            Events.Clear();
            foreach (var def in project.NarrativeEventsDefinition.Events)
            {
                var vm = new NarrativeEventViewModel(def); vm.PropertyChanged += OnEventPropertyChanged; Events.Add(vm);
            }
            if (project.NetworkDefinition is not null) Network.LoadDefinition(project.NetworkDefinition); else Network.Clear();
            Progression.LoadDefinition(project.ProgressionDefinition ?? new ProgressionContentDefinition(), Events.Select(e => e.ToEntry()));
            ProjectPath = Path.GetFullPath(root);
            SelectedDiscovery = Discoveries.FirstOrDefault();
            SelectedEvent = Events.FirstOrDefault();
            IsDirty = false;
            Status = $"Loaded {Events.Count} narrative events, {Discoveries.Count} discoveries and {Network.Nodes.Count} servers.";
        }
        catch (Exception ex) { dialogs.ShowError("Could not open content project", ex.Message); }
        finally { suppressChanges = false; SaveCommand.NotifyCanExecuteChanged(); }
    }
    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        try
        {
            if (project is null || string.IsNullOrWhiteSpace(ProjectPath) || !IsDirty) return;
            project.NarrativeDefinition.Discoveries = Discoveries.Select(d => d.ToDefinition()).ToList();
            project.NarrativeEventsDefinition.Events = Events.Select(e => e.ToDefinition()).ToList();
            Progression.Validate();
            project.ProgressionDefinition = Progression.ToDefinition();
            if (Network.HasDefinition)
            {
                Network.Validate();
                if (string.IsNullOrWhiteSpace(project.Network.Definition)) project.Network.Definition = "network/network.json";
                project.NetworkDefinition = Network.ToDefinition();
            }
            ContentProjectSerializer.Save(ProjectPath, project);
            IsDirty = false; SaveCommand.NotifyCanExecuteChanged();
            Status = $"Saved {Events.Count} narrative events, {Discoveries.Count} discoveries, {Network.Nodes.Count} servers and {Progression.Nodes.Count} progression nodes.";
        }
        catch (Exception ex) { dialogs.ShowError("Could not save content project", ex.Message); }
    }
    private bool CanSave() => project is not null && !string.IsNullOrWhiteSpace(ProjectPath) && IsDirty;
    private void OnNetworkChanged(object? sender, EventArgs e) => MarkDirty();
    private void OnProgressionChanged(object? sender, EventArgs e) => MarkDirty();
    private void OnDiscoveryPropertyChanged(object? sender, PropertyChangedEventArgs e) => MarkDirty();
    private void OnEventPropertyChanged(object? sender, PropertyChangedEventArgs e) => MarkDirty();
    private void MarkDirty()
    {
        if (suppressChanges || IsDirty) return;
        IsDirty = true; Status = "Modified"; SaveCommand.NotifyCanExecuteChanged();
    }
}
