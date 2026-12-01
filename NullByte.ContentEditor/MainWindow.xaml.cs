using System.Windows;

namespace NullByte.ContentEditor;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new EditorViewModel(new WpfContentEditorDialogService());
    }
}
