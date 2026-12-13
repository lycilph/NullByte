using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.Scripting;
using System.Collections.ObjectModel;
using System.IO;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// One open editor document (a tab). Owns the document text, its saved baseline for
/// dirty tracking, the identity of the file it was opened from (server, game session
/// and last-observed modification time, per DECISIONS.md #28), and the latest RAM
/// measurement/diagnostics for its buffer. The owning <see cref="EditorViewModel"/>
/// coordinates open/save/run and the debounced RAM measurement scheduling.
/// </summary>
public partial class EditorDocumentViewModel : ObservableObject
{
    private string savedText = string.Empty;

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DocumentName { get; private set; } = "Untitled";

    /// <summary>Path shown in the editor path textbox; typing here does not rename the document until saved.</summary>
    [ObservableProperty]
    public partial string FilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DocumentServerName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsDirty { get; private set; }

    [ObservableProperty]
    public partial double? RamCost { get; private set; }

    [ObservableProperty]
    public partial bool IsRamStale { get; private set; }

    public ObservableCollection<ScriptRamCostEntry> RamBreakdown { get; } = [];

    public ObservableCollection<ScriptRamDiagnostic> Diagnostics { get; } = [];

    /// <summary>Raised when <see cref="Text"/> changes; the owner schedules a debounced RAM measurement.</summary>
    public event Action<EditorDocumentViewModel>? RamRefreshRequested;

    public string DocumentDisplayName => IsDirty ? $"{DocumentName} *" : DocumentName;

    /// <summary>Short extension badge for tabs/tree ("CS", "TXT", ...), empty for untitled documents.</summary>
    public string IconLabel => GetIconLabel(DocumentName);

    public string RamDisplay => RamCost is { } cost ? $"RAM {cost:F2} GB" : "RAM —";

    public string RamTotalDisplay => RamCost is { } cost ? $"{cost:F2} GB" : "—";

    internal string? OpenedServerId { get; set; }

    internal string? OpenedPath { get; set; }

    internal IGame? OpenedGame { get; set; }

    internal DateTimeOffset? OpenedFileModifiedAt { get; set; }

    internal static string GetIconLabel(string documentName)
    {
        var extension = Path.GetExtension(documentName);
        return extension.Length is > 1 and <= 5
            ? extension[1..].ToUpperInvariant()
            : string.Empty;
    }

    /// <summary>Replaces the in-memory document and marks its initial content as saved.</summary>
    public void SetDocument(string name, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(content);
        DocumentName = name;
        Text = content;
        savedText = content;
        RefreshDirtyState();
    }

    public void MarkSaved() => MarkSaved(Text);

    /// <summary>Marks the exact content snapshot accepted by the file system as saved.</summary>
    public void MarkSaved(string savedContent)
    {
        savedText = savedContent ?? throw new ArgumentNullException(nameof(savedContent));
        RefreshDirtyState();
    }

    /// <summary>Records the server hostname this document belongs to (shown in the path row and breadcrumbs).</summary>
    internal void SetOpenedServerName(string serverName) => DocumentServerName = serverName;

    /// <summary>Updates the display name after a successful save-as.</summary>
    internal void SetDisplayName(string name) => DocumentName = name;

    /// <summary>
    /// Applies one RAM measurement outcome. Diagnostics always replace the previous
    /// list; a failed measurement keeps the last successful cost/breakdown and marks
    /// it stale so the UI can show it as outdated rather than current.
    /// </summary>
    internal void ApplyRamMeasurement(ScriptRamResult result)
    {
        Diagnostics.Clear();
        if (result.SourceDiagnostics is not null)
        {
            foreach (var diagnostic in result.SourceDiagnostics)
                Diagnostics.Add(diagnostic);
        }

        if (result.Succeeded)
        {
            RamCost = result.RamCost;
            IsRamStale = false;
            RamBreakdown.Clear();
            if (result.Breakdown is not null)
            {
                foreach (var entry in result.Breakdown)
                    RamBreakdown.Add(entry);
            }
        }
        else
        {
            IsRamStale = RamCost is not null;
        }
    }

    partial void OnTextChanged(string value)
    {
        RefreshDirtyState();
        RamRefreshRequested?.Invoke(this);
    }

    partial void OnDocumentNameChanged(string value)
    {
        OnPropertyChanged(nameof(DocumentDisplayName));
        OnPropertyChanged(nameof(IconLabel));
    }

    partial void OnIsDirtyChanged(bool value) => OnPropertyChanged(nameof(DocumentDisplayName));

    partial void OnRamCostChanged(double? value)
    {
        OnPropertyChanged(nameof(RamDisplay));
        OnPropertyChanged(nameof(RamTotalDisplay));
    }

    private void RefreshDirtyState() => IsDirty = !string.Equals(Text, savedText, StringComparison.Ordinal);
}
