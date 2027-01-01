using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Shared.Dialogs;
using System.ComponentModel;
using System.IO;

namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>
/// Owns the content editor session hosted inside the current window. Loading is
/// lazy on first open, and closing keeps the edited documents for the session.
/// </summary>
public sealed partial class ContentEditorHostViewModel : ObservableObject
{
    private readonly ContentTypeRegistration[] registrations;
    private readonly IDialogService? dialogs;
    private ContentPackWorkspace? workspace;
    private bool loaded;

    public ContentEditorHostViewModel(
        string contentRoot,
        IEnumerable<ContentTypeRegistration>? registrations = null,
        IDialogService? dialogs = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        ContentRoot = Path.GetFullPath(contentRoot);
        this.registrations = registrations?.ToArray() ?? ContentTypeCatalog.CreateDefault().ToArray();
        this.dialogs = dialogs;
    }

    public string ContentRoot { get; }

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PublishCommand))]
    public partial ContentEditorWorkspaceViewModel? Editor { get; set; }

    [ObservableProperty]
    public partial string? LoadError { get; set; }

    [ObservableProperty]
    public partial string PublishStatus { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PublishCommand))]
    public partial bool IsPublishing { get; set; }

    public bool HasUnsavedChanges => Editor?.HasUnsavedChanges == true;

    public bool CanPublish => Editor is not null && !Editor.HasErrors && !IsPublishing;

    [RelayCommand]
    private void Open()
    {
        EnsureLoaded();
        IsOpen = true;
    }

    [RelayCommand]
    private async Task CloseAsync()
    {
        if (!await ConfirmDirtyCloseAsync())
            return;
        IsOpen = false;
    }

    [RelayCommand(CanExecute = nameof(CanPublish))]
    private async Task PublishAsync()
    {
        if (!CanPublish || Editor is null)
            return;

        IsPublishing = true;
        try
        {
            PublishStatus = "Validating content pack...";
            Editor.ValidateCommand.Execute(null);
            if (Editor.HasErrors)
            {
                PublishStatus = $"Publish blocked: {Editor.ValidationSummary}.";
                return;
            }

            var warnings = Editor.Diagnostics
                .Where(diagnostic => diagnostic.Severity == ContentDiagnosticSeverity.Warning)
                .ToArray();
            if (warnings.Length > 0)
            {
                if (dialogs is null)
                {
                    PublishStatus = "Warnings require explicit review before publishing.";
                    return;
                }

                var lines = warnings
                    .Take(10)
                    .Select(diagnostic => $"- {diagnostic.Code}: {diagnostic.Message}")
                    .ToArray();
                if (warnings.Length > lines.Length)
                    lines = [.. lines, $"- ...and {warnings.Length - lines.Length} more warning(s)."];
                var confirmed = await dialogs.ConfirmAsync(
                    "Publish content changes",
                    $"The content pack has {warnings.Length} warning(s):\n\n" +
                    string.Join('\n', lines) +
                    "\n\nPublish anyway?",
                    "PUBLISH",
                    "CANCEL");
                if (!confirmed)
                {
                    PublishStatus = "Publishing cancelled.";
                    return;
                }
            }

            var documents = Editor.Workspace.Documents.ToDictionary(
                document => document.RelativePath,
                document => document.Serialize(),
                StringComparer.OrdinalIgnoreCase);
            var result = await Task.Run(() => ContentPublishService.Publish(ContentRoot, documents));
            Editor.MarkAllSaved();
            PublishStatus = $"Published {result.DocumentCount} document(s) to {result.ContentRoot}. " +
                $"{result.PreservedFileCount} unchanged asset file(s) preserved.";
        }
        catch (ContentPublishException exception)
        {
            PublishStatus = exception.Message;
            if (dialogs is not null)
                await dialogs.ShowErrorAsync("Publish failed", exception.Message);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            PublishStatus = $"Publish failed: {exception.Message}";
            if (dialogs is not null)
                await dialogs.ShowErrorAsync("Publish failed", exception.Message);
        }
        finally
        {
            IsPublishing = false;
        }
    }

    public async Task<bool> ConfirmDirtyCloseAsync()
    {
        if (Editor?.HasUnsavedChanges != true)
            return true;
        if (dialogs is null)
            return false;

        var dirty = Editor.DirtyDocumentPaths;
        var files = dirty.Count == 0
            ? string.Empty
            : "\n\n" + string.Join('\n', dirty.Take(10).Select(path => $"- {path}"));
        return await dialogs.ConfirmAsync(
            "Unsaved content changes",
            $"The content editor has {Editor.DirtyDocumentCount} unsaved document(s). " +
            "Closing now will discard those changes." + files,
            "DISCARD",
            "CANCEL");
    }

    public Task<bool> ConfirmShutdownAsync() => ConfirmDirtyCloseAsync();

    partial void OnEditorChanged(ContentEditorWorkspaceViewModel? oldValue, ContentEditorWorkspaceViewModel? newValue)
    {
        if (oldValue is not null)
            oldValue.PropertyChanged -= OnEditorPropertyChanged;
        if (newValue is not null)
            newValue.PropertyChanged += OnEditorPropertyChanged;
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(CanPublish));
        PublishCommand.NotifyCanExecuteChanged();
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ContentEditorWorkspaceViewModel.HasErrors) or
            nameof(ContentEditorWorkspaceViewModel.Diagnostics) or
            nameof(ContentEditorWorkspaceViewModel.HasUnsavedChanges) or
            nameof(ContentEditorWorkspaceViewModel.DirtyDocumentCount))
        {
            OnPropertyChanged(nameof(HasUnsavedChanges));
            OnPropertyChanged(nameof(CanPublish));
            PublishCommand.NotifyCanExecuteChanged();
        }
    }

    private void EnsureLoaded()
    {
        if (loaded)
            return;

        try
        {
            workspace = ContentPackWorkspace.Load(ContentRoot);
            Editor = new ContentEditorWorkspaceViewModel(workspace, registrations, dialogs);
            LoadError = null;
            PublishStatus = string.Empty;
            loaded = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            LoadError = exception.Message;
            Editor = null;
        }
    }
}
