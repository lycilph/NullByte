using System.Windows;

namespace NullByte.ContentEditor;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var viewModel = new EditorViewModel(new WpfContentEditorDialogService());
        DataContext = viewModel;

        var defaultProjectDirectory = DefaultContentProjectLocator.FindDefaultProjectDirectory(AppContext.BaseDirectory);
        if (defaultProjectDirectory is not null)
            viewModel.LoadProject(defaultProjectDirectory);
    }
}
