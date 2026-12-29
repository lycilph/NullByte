using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Scripting;
using NullByte.Scripting.Compilation;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace NullByte.Presentation.Interfaces.Enhanced.Editor;

public sealed partial class EditorDocumentViewModel : ObservableObject
{
    public EditorDocumentViewModel(
        IGame runtime,
        ServerId serverId,
        string hostname,
        string? path,
        string content,
        FileRevision revision,
        DateTimeOffset modifiedAt,
        string untitledName = "")
    {
        ArgumentNullException.ThrowIfNull(runtime);
        Runtime = runtime;
        ServerId = serverId;
        Hostname = hostname;
        Path = path;
        SavedText = content;
        Text = content;
        Revision = revision;
        ModifiedAt = modifiedAt;
        UntitledName = untitledName;
    }

    public string Id { get; } = Guid.NewGuid().ToString("N");

    public IGame Runtime { get; private set; }

    public ServerId ServerId { get; private set; }

    public ServerId? DetachedServerId { get; private set; }

    public ServerId? SourceServerId => IsDetached ? DetachedServerId : ServerId;

    public string Hostname { get; private set; }

    public string? Path { get; private set; }

    public string UntitledName { get; private set; }

    public string SavedText { get; private set; }

    public FileRevision Revision { get; private set; }

    public DateTimeOffset ModifiedAt { get; private set; }

    [ObservableProperty]
    public partial string Text { get; set; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    [ObservableProperty]
    public partial bool IsDetached { get; set; }

    [ObservableProperty]
    public partial bool IsExternalChanged { get; set; }

    [ObservableProperty]
    public partial bool IsDeleted { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool StatusIsError { get; set; }

    [ObservableProperty]
    public partial int CaretLine { get; set; } = 1;

    [ObservableProperty]
    public partial int CaretColumn { get; set; } = 1;

    [ObservableProperty]
    public partial string ScriptMemoryDisplay { get; set; } = "—";

    [ObservableProperty]
    public partial string ScriptMemoryTooltip { get; set; } = "Not a script";

    [ObservableProperty]
    public partial string RunThreadsText { get; set; } = "1";

    [ObservableProperty]
    public partial string RunArgsText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun))]
    [NotifyPropertyChangedFor(nameof(RunActionLabel))]
    public partial int? RunningPid { get; set; }

    [ObservableProperty]
    public partial bool IsMeasuring { get; set; }

    public long Version { get; private set; }

    public bool IsDirty => !string.Equals(Text, SavedText, StringComparison.Ordinal);

    public bool IsUntitled => Path is null;

    public bool IsIdentified => Path is not null;

    public bool IsScript => Path is not null && IsScriptPath(Path);

    public string LanguageDisplay => Path is null
        ? "Plain Text"
        : System.IO.Path.GetExtension(Path).ToLowerInvariant() switch
        {
            ".cs" or ".cx" => "C#",
            ".json" => "JSON",
            ".md" => "Markdown",
            ".xml" => "XML",
            _ => "Plain Text"
        };

    public string FileName => Path is null
        ? UntitledName
        : System.IO.Path.GetFileName(Path);

    public string TabTitle => Path is null
        ? UntitledName
        : $"{Hostname}:{FileName}";

    public string PathDisplay => Path is null ? "—" : "/" + Path;

    public string ServerDisplay => Hostname;

    public string SizeDisplay => FormatBytes(Encoding.UTF8.GetByteCount(Text));

    public string ModifiedDisplay => IsUntitled
        ? HasSavedContent ? $"{FormatTime(ModifiedAt)} · unsaved changes" : "— (unsaved)"
        : IsDirty
            ? $"{FormatTime(ModifiedAt)} · unsaved changes"
            : FormatTime(ModifiedAt);

    public string SaveStateDisplay => IsDetached
        ? "Previous session · Save As required"
        : IsDirty
            ? "Unsaved changes"
            : IsUntitled
                ? "No file open"
                : $"Saved: {FileName}";

    public string CaretDisplay => $"Ln {CaretLine}, Col {CaretColumn}";

    public ObservableCollection<EditorDiagnosticItem> Diagnostics { get; } = [];

    public int ProblemCount => Diagnostics.Count;

    public bool HasSavedContent => !IsUntitled || !string.Equals(Text, string.Empty, StringComparison.Ordinal);

    public bool CanRun => IsScript && !IsDetached;

    public double? RequiredRunRamGb => ramPerThreadGb is { } perThread
        ? perThread * (TryGetRunThreads(out var threads) ? threads : 1)
        : null;

    public string RunActionLabel => RunningPid is not null ? "Stop Script" : "Run Script";

    public event Action<EditorDocumentViewModel>? Changed;

    private double? ramPerThreadGb;
    private IReadOnlyList<ScriptRamComponent> ramBreakdown = [];
    private string scriptMemoryUnavailable = "Not a script";

    partial void OnTextChanged(string value)
    {
        Version++;
        Diagnostics.Clear();
        OnPropertyChanged(nameof(ProblemCount));
        ResetRamMeasurement(IsScript ? "Measuring current editor buffer..." : "Not a script");
        RaiseDerived();
    }

    partial void OnRunThreadsTextChanged(string value)
    {
        UpdateScriptMemoryPresentation();
        Changed?.Invoke(this);
    }

    partial void OnIsMeasuringChanged(bool value) => UpdateScriptMemoryPresentation();

    partial void OnCaretLineChanged(int value) => OnPropertyChanged(nameof(CaretDisplay));

    partial void OnCaretColumnChanged(int value) => OnPropertyChanged(nameof(CaretDisplay));

    partial void OnRunningPidChanged(int? value)
    {
        OnPropertyChanged(nameof(RunActionLabel));
        OnPropertyChanged(nameof(CanRun));
    }

    partial void OnIsDetachedChanged(bool value)
    {
        RaiseDerived();
        OnPropertyChanged(nameof(CanRun));
    }

    public void MarkSaved(string savedSnapshot, FileRevision revision, DateTimeOffset modifiedAt)
    {
        SavedText = savedSnapshot;
        Revision = revision;
        ModifiedAt = modifiedAt;
        IsExternalChanged = false;
        IsDeleted = false;
        RaiseDerived();
    }

    public void AdoptIdentity(
        IGame runtime,
        ServerId serverId,
        string hostname,
        string path,
        string savedSnapshot,
        FileRevision revision,
        DateTimeOffset modifiedAt)
    {
        Runtime = runtime;
        ServerId = serverId;
        DetachedServerId = null;
        Hostname = hostname;
        Path = path;
        IsDetached = false;
        MarkSaved(savedSnapshot, revision, modifiedAt);
        OnPropertyChanged(nameof(TabTitle));
        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(IsUntitled));
        OnPropertyChanged(nameof(IsIdentified));
        OnPropertyChanged(nameof(IsScript));
        OnPropertyChanged(nameof(LanguageDisplay));
        OnPropertyChanged(nameof(PathDisplay));
        OnPropertyChanged(nameof(ModifiedDisplay));
        OnPropertyChanged(nameof(SizeDisplay));
        OnPropertyChanged(nameof(CanRun));
        ResetRamMeasurement(IsScript ? "Measuring current editor buffer..." : "Not a script");
        Changed?.Invoke(this);
    }

    public void Detach()
    {
        if (!IsDetached)
        {
            DetachedServerId = ServerId;
            IsDetached = true;
        }

        RunningPid = null;
        Diagnostics.Clear();
        ResetRamMeasurement("Previous session document");
        SetStatus("The game session changed. Save As into the current session to keep this document.", true);
    }

    public void UpdateServerName(string hostname)
    {
        if (string.Equals(Hostname, hostname, StringComparison.Ordinal))
            return;
        Hostname = hostname;
        OnPropertyChanged(nameof(Hostname));
        OnPropertyChanged(nameof(TabTitle));
        OnPropertyChanged(nameof(ServerDisplay));
    }

    public void ReloadContent(string content, FileRevision revision, DateTimeOffset modifiedAt)
    {
        if (!string.Equals(Text, content, StringComparison.Ordinal))
        {
            Text = content;
            SavedText = content;
        }
        else
        {
            SavedText = content;
        }

        Revision = revision;
        ModifiedAt = modifiedAt;
        IsExternalChanged = false;
        IsDeleted = false;
        RaiseDerived();
    }

    public void MarkExternalChange()
    {
        IsExternalChanged = true;
        Changed?.Invoke(this);
    }

    public void MarkExternalDeletion()
    {
        IsDeleted = true;
        IsExternalChanged = true;
        Changed?.Invoke(this);
    }

    public void SetDiagnostics(IReadOnlyList<ScriptDiagnostic> diagnostics)
    {
        Diagnostics.Clear();
        foreach (var diagnostic in diagnostics)
        {
            Diagnostics.Add(new EditorDiagnosticItem(
                diagnostic.Severity == ScriptDiagnosticSeverity.Error ? "Error" : "Warning",
                diagnostic.Id,
                diagnostic.Message,
                diagnostic.File ?? Path ?? FileName,
                diagnostic.Line,
                diagnostic.Column,
                diagnostic.EndLine,
                diagnostic.EndColumn));
        }

        OnPropertyChanged(nameof(ProblemCount));
        Changed?.Invoke(this);
    }

    public void SetMeasurement(ScriptRamResult result)
    {
        if (result.Succeeded || result.Diagnostics.Count > 0)
            SetDiagnostics(result.Diagnostics);
        if (!result.Succeeded)
        {
            ResetRamMeasurement(result.FailureMessage ?? "Unable to measure script.");
            return;
        }

        ramPerThreadGb = result.RamCost;
        ramBreakdown = result.Breakdown.ToArray();
        scriptMemoryUnavailable = string.Empty;
        IsMeasuring = false;
        UpdateScriptMemoryPresentation();
        Changed?.Invoke(this);
    }

    public void ClearMeasurement(string tooltip)
    {
        ResetRamMeasurement(tooltip);
        Diagnostics.Clear();
        OnPropertyChanged(nameof(ProblemCount));
    }

    private void ResetRamMeasurement(string tooltip)
    {
        ramPerThreadGb = null;
        ramBreakdown = [];
        scriptMemoryUnavailable = tooltip;
        IsMeasuring = false;
        UpdateScriptMemoryPresentation();
    }

    private void UpdateScriptMemoryPresentation()
    {
        if (!IsScript)
        {
            ScriptMemoryDisplay = "—";
            ScriptMemoryTooltip = "Not a script";
            return;
        }

        if (IsMeasuring)
        {
            ScriptMemoryDisplay = "Calculating\u2026";
            ScriptMemoryTooltip = "Calculating script RAM from the current editor buffer\u2026";
            return;
        }

        if (ramPerThreadGb is not { } perThread)
        {
            ScriptMemoryDisplay = "—";
            ScriptMemoryTooltip = scriptMemoryUnavailable;
            return;
        }

        var threads = TryGetRunThreads(out var parsedThreads) ? parsedThreads : 1;
        var total = perThread * threads;
        ScriptMemoryDisplay = string.Create(CultureInfo.InvariantCulture, $"{total:N2} GB");

        var lines = new List<string>
        {
            "Script RAM breakdown (current editor buffer):"
        };
        foreach (var component in ramBreakdown)
        {
            lines.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"\u2022 {component.Label} \u2014 {component.CostGb:N2} GB"));
        }

        lines.Add(string.Create(CultureInfo.InvariantCulture, $"Per thread: {perThread:N2} GB"));
        lines.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"\u00D7 {threads} thread(s) = {total:N2} GB"));
        ScriptMemoryTooltip = string.Join("\n", lines);
    }

    public void SetStatus(string status, bool isError = false)
    {
        Status = status;
        StatusIsError = isError;
    }

    public void SetCaret(int line, int column)
    {
        CaretLine = Math.Max(1, line);
        CaretColumn = Math.Max(1, column);
    }

    public bool TryGetRunThreads(out int threads)
    {
        if (!int.TryParse(RunThreadsText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out threads) ||
            threads < 1)
        {
            threads = 1;
            return false;
        }

        return true;
    }

    public string[] ParseRunArguments() =>
        RunArgsText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void RaiseDerived()
    {
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(SaveStateDisplay));
        OnPropertyChanged(nameof(ModifiedDisplay));
        OnPropertyChanged(nameof(SizeDisplay));
        Changed?.Invoke(this);
    }

    private static bool IsScriptPath(string path)
    {
        var extension = System.IO.Path.GetExtension(path);
        return extension.Equals(".cs", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".cx", StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatBytes(int bytes) => bytes switch
    {
        < 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes} B"),
        < 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024d:0.0} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024d * 1024d):0.0} MB")
    };

    private static string FormatTime(DateTimeOffset value) =>
        value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}

public sealed record EditorDiagnosticItem(
    string Severity,
    string Id,
    string Message,
    string File,
    int Line,
    int Column,
    int EndLine,
    int EndColumn)
{
    public string Location => $"{File}({Line},{Column})";

    public string Display => $"{Location}: {Severity.ToLowerInvariant()} {Id}: {Message}";

    public bool IsError => Severity == "Error";
}
