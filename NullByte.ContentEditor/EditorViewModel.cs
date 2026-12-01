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

    public NetworkEditorViewModel Network { get; } = NetworkEditorViewModel.LoadDefault();

    public IReadOnlyList<string> Requirements { get; } = ["optional", "required"];

    [RelayCommand]
    private void OpenProject()
    {
        var root = dialogs.SelectContentProjectDirectory();
        if (root is null)
            return;

        try
        {
            project = ContentProjectSerializer.Load(root);
            Discoveries.Clear();

            foreach (var discovery in project.NarrativeDefinition.Discoveries)
                Discoveries.Add(discovery);

            Network.LoadDefinition(project.NetworkDefinition ?? Network.ToDefinition());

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

            Network.Validate();
            project.NarrativeDefinition.Discoveries = Discoveries.ToList();
            if (string.IsNullOrWhiteSpace(project.Network.Definition))
                project.Network.Definition = "network/network.json";
            project.NetworkDefinition = Network.ToDefinition();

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
