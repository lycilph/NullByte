using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Presentation.ContentEditor.Documents;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.Framework;

public sealed class ContentOverviewColumnValue : ObservableObject
{
    private string value;

    public ContentOverviewColumnValue(string header, string value)
    {
        Header = header;
        this.value = value;
    }

    public string Header { get; }

    public string Value
    {
        get => value;
        internal set => SetProperty(ref this.value, value);
    }
}

public sealed class ContentOverviewItem : ObservableObject
{
    private string identity;
    private string title;
    private int index;

    public ContentOverviewItem(
        string identity,
        string title,
        IEnumerable<ContentOverviewColumnValue> columns,
        ContentJsonNode node,
        int index)
    {
        this.identity = identity;
        this.title = title;
        Columns = new ObservableCollection<ContentOverviewColumnValue>(columns);
        Node = node;
        this.index = index;
    }

    public string Identity
    {
        get => identity;
        internal set => SetProperty(ref identity, value);
    }

    public string Title
    {
        get => title;
        internal set => SetProperty(ref title, value);
    }

    public ObservableCollection<ContentOverviewColumnValue> Columns { get; }

    public ContentJsonNode Node { get; }

    public int Index
    {
        get => index;
        internal set => SetProperty(ref index, value);
    }

    internal void Update(
        string identity,
        string title,
        IReadOnlyList<ContentOverviewColumnValue> columns,
        int index)
    {
        Identity = identity;
        Title = title;
        Index = index;
        if (Columns.Count == columns.Count &&
            Columns.Select((column, columnIndex) => column.Header == columns[columnIndex].Header).All(matches => matches))
        {
            for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
                Columns[columnIndex].Value = columns[columnIndex].Value;
            return;
        }

        Columns.Clear();
        foreach (var column in columns)
            Columns.Add(new ContentOverviewColumnValue(column.Header, column.Value));
    }
}
