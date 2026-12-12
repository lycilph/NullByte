using NullByte.ViewModels.Editor;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace NullByte.Views.Editor;

public partial class EditorWorkspaceView : UserControl
{
    public EditorWorkspaceView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorWorkspaceViewModel viewModel)
        {
            try
            {
                await viewModel.ActivateAsync();
            }
            catch (Exception exception)
            {
                Trace.TraceError("Editor activation failed: {0}", exception);
            }
        }
    }
}
