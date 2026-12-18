using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.ContentEditor.Services.Content;

namespace NullByte.ContentEditor.ViewModels.Publish;

/// <summary>Publishes the active session's dirty content files and reports each file's outcome.</summary>
public partial class PublishViewModel : ObservableObject
{
    private readonly IContentSessionService? contentSession;

    [ObservableProperty]
    private bool acknowledgeWarnings;

    [ObservableProperty]
    private string publishStatus = "No files are waiting to be published.";

    [ObservableProperty]
    private string publishSummary = "Publishing writes only dirty source files. Validation errors block their file.";

    [ObservableProperty]
    private bool publishCompleted;

    public ObservableCollection<ContentPublishFileResult> Results { get; } = [];

    public bool HasChanges => contentSession?.HasChanges == true;

    public int DirtyFileCount => contentSession?.WorkingCopy.DirtyFileCount ?? 0;

    public int ErrorCount =>\n        contentSession?.Problems.Count(problem => problem.Severity == ContentProblemSeverity.Error) ?? 0;

    public int WarningCount =>\n        contentSession?.Problems.Count(problem => problem.Severity == ContentProblemSeverity.Warning) ?? 0;

    public bool HasWarnings => WarningCount > 0;

    public int ValidationRevision => contentSession?.ValidationRevision ?? 0;

    public PublishViewModel(IContentSessionService? contentSession = null)
    {
        this.contentSession = contentSession;
        if (contentSession is not null)
        {
            contentSession.SessionChanged += OnSessionChanged;
            contentSession.ProblemsChanged += OnProblemsChanged;
        }

        Refresh();
    }

    partial void OnAcknowledgeWarningsChanged(bool value) => PublishCommand.NotifyCanExecuteChanged();

    [RelayCommand(CanExecute = nameof(CanPublish))]
    private void Publish()
    {
        if (contentSession is null)
            return;

        var acknowledgedRevision = AcknowledgeWarnings ? contentSession.ValidationRevision : -1;
        var result = contentSession.Publish(acknowledgedRevision);

        Results.Clear();
        foreach (var fileResult in result.Files)
            Results.Add(fileResult);

        PublishCompleted = true;
        PublishStatus = result.PublishedCount > 0
            ? $"Published {result.PublishedCount} file(s)."
            : "No files were published.";
        PublishSummary =\n            $"{result.BlockedCount} blocked · {result.FailedCount} failed · {result.PublishedCount} published.";
        AcknowledgeWarnings = false;
        Refresh();
    }

    private bool CanPublish() => HasChanges;

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        AcknowledgeWarnings = false;
        Results.Clear();
        PublishCompleted = false;
        PublishStatus = "Content package changed. Review the current drafts before publishing.";
        Refresh();
    }

    private void OnProblemsChanged(object? sender, EventArgs e)
    {
        AcknowledgeWarnings = false;
        PublishCompleted = false;
        PublishStatus = "Validation changed. Review the current problems and acknowledge warnings again if needed.";
        Refresh();
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(HasChanges));
        OnPropertyChanged(nameof(DirtyFileCount));
        OnPropertyChanged(nameof(ErrorCount));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(HasWarnings));
        OnPropertyChanged(nameof(ValidationRevision));
        PublishCommand?.NotifyCanExecuteChanged();
    }
}
