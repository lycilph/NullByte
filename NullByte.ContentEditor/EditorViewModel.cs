using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Content;

namespace NullByte.ContentEditor;

public sealed partial class NarrativeDiscoveryViewModel(NarrativeDiscoveryDefinition definition) : ObservableObject
{
    [ObservableProperty] private string id = definition.Id;
    [ObservableProperty] private string hostname = definition.Hostname;
    [ObservableProperty] private string path = definition.Path;
    [ObservableProperty] private string requirement = definition.Requirement;
    [ObservableProperty] private string? message = definition.Message;
    [ObservableProperty] private string fileContent = definition.FileContent;

    public NarrativeDiscoveryDefinition ToDefinition() => new()
    {
        Id = Id,
        Hostname = Hostname,
        Path = Path,
        Requirement = Requirement,
        Message = Message,
        FileContent = FileContent
    };
}

public partial class EditorViewModel : ObservableObject
{
    private readonly IContentEditorDialogService dialogs;
    private ContentProjectDefinition? project;
    private bool suppressChanges;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    private string projectPath = string.Empty;

    [ObservableProperty]
    private NarrativeDiscoveryViewModel? selectedDiscovery;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    private bool isDirty;

    [ObservableProperty]
    private string status = "Open a content project to begin.";

    public ObservableCollection<NarrativeDiscoveryViewModel> Discoveries { get; } = [];

    public NetworkEditorViewModel Network { get; } = new();

    public ProgressionEditorViewModel Progression { get; } = new();

    public PlayerStateEditorViewModel PlayerState { get; }

    public IReadOnlyList<string> Requirements { get; } = ["optional", "required"];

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
        if (root is not null)
            LoadProject(root);
    }

    public void LoadProject(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);

        try
        {
            suppressChanges = true;
            var loadedProject = ContentProjectSerializer.Load(root);
            project = loadedProject;

            foreach (var discovery in Discoveries)
                discovery.PropertyChanged -= OnDiscoveryPropertyChanged;
            Discoveries.Clear();

            foreach (var discovery in project.NarrativeDefinition.Discoveries)
            {
                var viewModel = new NarrativeDiscoveryViewModel(discovery);
                viewModel.PropertyChanged += OnDiscoveryPropertyChanged;
                Discoveries.Add(viewModel);
            }

            if (project.NetworkDefinition is not null)
                Network.LoadDefinition(project.NetworkDefinition);
            else
                Network.Clear();

            Progression.LoadDefinition(project.ProgressionDefinition ?? new ProgressionContentDefinition());

            ProjectPath = Path.GetFullPath(root);
            SelectedDiscovery = Discoveries.FirstOrDefault();
            IsDirty = false;
            Status = $"Loaded {Discoveries.Count} narrative discoveries and {Network.Nodes.Count} servers.";
        }
        catch (Exception exception)
        {
            dialogs.ShowError("Could not open content project", exception.Message);
        }
        finally
        {
            suppressChanges = false;
            SaveCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        try
        {
            if (project is null || string.IsNullOrWhiteSpace(ProjectPath) || !IsDirty)
                return;

            project.NarrativeDefinition.Discoveries = Discoveries.Select(discovery => discovery.ToDefinition()).ToList();
            Progression.Validate();
            project.ProgressionDefinition = Progression.ToDefinition();

            if (Network.HasDefinition)
            {
                Network.Validate();
                if (string.IsNullOrWhiteSpace(project.Network.Definition))
                    project.Network.Definition = "network/network.json";
                project.NetworkDefinition = Network.ToDefinition();
            }

            ContentProjectSerializer.Save(ProjectPath, project);
            IsDirty = false;
            SaveCommand.NotifyCanExecuteChanged();
            Status = $"Saved {Discoveries.Count} narrative discoveries, {Network.Nodes.Count} servers and {Progression.Nodes.Count} progression nodes.";
        }
        catch (Exception exception)
        {
            dialogs.ShowError("Could not save content project", exception.Message);
        }
    }

    private bool CanSave() => project is not null && !string.IsNullOrWhiteSpace(ProjectPath) && IsDirty;

    private void OnNetworkChanged(object? sender, EventArgs e) => MarkDirty();

    private void OnProgressionChanged(object? sender, EventArgs e) => MarkDirty();

    private void OnDiscoveryPropertyChanged(object? sender, PropertyChangedEventArgs e) => MarkDirty();

    private void MarkDirty()
    {
        if (suppressChanges || IsDirty)
            return;

        IsDirty = true;
        Status = "Modified";
        SaveCommand.NotifyCanExecuteChanged();
    }
}
