using Microsoft.Win32;
using NullByte.Content;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;

namespace NullByte.ContentEditor;

public partial class MainWindow : Window
{
    private readonly EditorViewModel viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OpenProject_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "NullByte content project|content.json",
            Title = "Open NullByte Content Project"
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            viewModel.Load(Path.GetDirectoryName(dialog.FileName)!);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not open content project",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            viewModel.Save();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save content project",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

internal sealed class EditorViewModel : INotifyPropertyChanged
{
    private ContentProjectDefinition? project;
    private string? projectPath;
    private NarrativeDiscoveryDefinition? selectedDiscovery;
    private string status = "Open a content project to begin.";

    public ObservableCollection<NarrativeDiscoveryDefinition> Discoveries { get; } = [];
    public IReadOnlyList<string> Requirements { get; } = ["optional", "required"];

    public string ProjectPath
    {
        get => projectPath ?? string.Empty;
        private set { projectPath = value; OnPropertyChanged(); }
    }

    public NarrativeDiscoveryDefinition? SelectedDiscovery
    {
        get => selectedDiscovery;
        set { selectedDiscovery = value; OnPropertyChanged(); }
    }

    public string Status
    {
        get => status;
        private set { status = value; OnPropertyChanged(); }
    }

    public void Load(string root)
    {
        project = ContentProjectSerializer.Load(root);
        Discoveries.Clear();

        foreach (var discovery in project.NarrativeDefinition.Discoveries)
            Discoveries.Add(discovery);

        ProjectPath = root;
        SelectedDiscovery = Discoveries.FirstOrDefault();
        Status = $"Loaded {Discoveries.Count} narrative discoveries.";
    }

    public void Save()
    {
        if (project is null || projectPath is null)
            throw new InvalidOperationException("No content project is open.");

        project.NarrativeDefinition.Discoveries = Discoveries.ToList();
        ContentProjectSerializer.Save(projectPath, project);
        Status = $"Saved {Discoveries.Count} narrative discoveries.";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
