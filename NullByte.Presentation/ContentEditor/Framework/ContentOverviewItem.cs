using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Framework;

public sealed record ContentOverviewColumnValue(string Header, string Value);

public sealed record ContentOverviewItem(
    string Identity,
    string Title,
    IReadOnlyList<ContentOverviewColumnValue> Columns,
    ContentJsonNode Node,
    int Index);
