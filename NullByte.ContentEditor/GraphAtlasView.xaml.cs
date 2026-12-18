using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NullByte.ContentEditor.ViewModels.Graph;

namespace NullByte.ContentEditor;

public partial class GraphAtlasView : UserControl
{
    public GraphAtlasView(GraphViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        InitializeComponent();
        DataContext = viewModel;
    }

    private void Editor_Loaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Editor.FitToScreen());
    }

    private void Fit_Click(object sender, RoutedEventArgs e) => Editor.FitToScreen();

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => Editor.ZoomIn();

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => Editor.ZoomOut();
}
