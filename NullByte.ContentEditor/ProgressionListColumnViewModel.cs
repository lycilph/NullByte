using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

namespace NullByte.ContentEditor;

public sealed class ProgressionListGroupViewModel
{
    public string Title { get; }
    public ObservableCollection<ProgressionNodeViewModel> Nodes { get; }
    public ICommand SelectNodeCommand { get; }

    public ProgressionListGroupViewModel(
        string title,
        IEnumerable<ProgressionNodeViewModel> nodes,
        Action<ProgressionNodeViewModel> selectNode)
    {
        Title = title;
        Nodes = new ObservableCollection<ProgressionNodeViewModel>(nodes);
        SelectNodeCommand = new RelayCommand<ProgressionNodeViewModel>(node =>
        {
            if (node is not null)
                selectNode(node);
        });
    }
}

public sealed class ProgressionListColumnViewModel(
    string title,
    IEnumerable<ProgressionListGroupViewModel> groups)
{
    public string Title { get; } = title;
    public ObservableCollection<ProgressionListGroupViewModel> Groups { get; } = new(groups);
}
