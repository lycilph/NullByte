using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Content;

namespace NullByte.ContentEditor;

public partial class EditorViewModel(IContentEditorDialogService dialogs) : ObservableObject
{
    private ContentProjectDefinition? project;

    [ObservableProperty]
    private string projectPath = string.Empty;

    [ObservableProperty]
    private NarrativeDiscoveryDefinition? selectedDiscovery;

    [ObservableProperty]
    private string status = "Open a content project to begin.";

    public ObservableCollection<NarrativeDiscoveryDefinition> Discoveries { get; } = [];

    // Start with an empty graph. The selected project's network file is the
    // only source of server definitions shown in the editor.
    public NetworkEditorViewModel Network { get; } = new();

    public IReadOnlyList<string> Requirements { get; } = ["optional", "required"];

    [RelayCommand]
    private void OpenProject()
    {
        var root = dialogs.SelectContentProjectDirectory();
        if (root is null)
            return;

        try
        {
            var loadedProject = ContentProjectSerializer.Load(root);
            project = loadedProject;
            Discoveries.Clear();

            foreach (var discovery in project.NarrativeDefinition.Discoveries)
                Discoveries.Add(discovery);

            if (project.NetworkDefinition is not null)
                Network.LoadDefinition(project.NetworkDefinition);
            else
                Network.Clear();

            ProjectPath = root;
            SelectedDiscovery = Discoveries.FirstOrDefault();
            Status = $"Loaded {Discoveries.Count} narrative discoveries and {Network.Nodes.Count} servers.";
            SaveCommand.NotifyCanExecuteChanged();
        }
        catch (Exception exception)
        {
            dialogs.ShowError("Could not open content project", exception.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        try
        {
            if (project is null || string.IsNullOrWhiteSpace(ProjectPath))
                return;

            project.NarrativeDefinition.Discoveries = Discoveries.ToList();

            if (Network.HasDefinition)
            {
                Network.Validate();
                if (string.IsNullOrWhiteSpace(project.Network.Definition))
                    project.Network.Definition = "network/network.json";
                project.NetworkDefinition = Network.ToDefinition();
            }

            ContentProjectSerializer.Save(ProjectPath, project);
            Status = $"Saved {Discoveries.Count} narrative discoveries and {Network.Nodes.Count} servers.";
        }
        catch (Exception exception)
        {
            dialogs.ShowError("Could not save content project", exception.Message);
        }
    }

    private bool CanSave() => project is not null && !string.IsNullOrWhiteSpace(ProjectPath);
}
