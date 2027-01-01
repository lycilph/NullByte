using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.Tables;

public sealed class BalanceGroupViewModel
{
    public BalanceGroupViewModel(string heading, IEnumerable<BalanceRowViewModel> rows)
    {
        Heading = heading ?? string.Empty;
        Rows = new ObservableCollection<BalanceRowViewModel>(rows);
    }

    public string Heading { get; }

    public bool HasHeading => Heading.Length > 0;

    public ObservableCollection<BalanceRowViewModel> Rows { get; }
}
