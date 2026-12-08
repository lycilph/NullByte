using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Services;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Owns the in-memory document and editor actions. File persistence is intentionally
/// delegated to application services and will be connected separately.
/// </summary>
public partial class EditorViewModel : ObservableObject
{
    private readonly IUserDialogService dialogs;
    private string savedText = string.Empty;

    public EditorViewModel(IUserDialogService dialogs)
    {
        this.dialogs = dialogs;
    }

    public event Action? UndoRequested;
    public event Action? RedoRequested;
    public event Action<EditorSearchAction>? SearchRequested;

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DocumentName { get; private set; } = "Untitled";

    [ObservableProperty]
    public partial bool IsDirty { get; private set; }

    [ObservableProperty]
    public partial bool CanUndo { get; private set; }

    [ObservableProperty]
    public partial bool CanRedo { get; private set; }

    [ObservableProperty]
    public partial string FindText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ReplaceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool MatchCase { get; set; }

    [ObservableProperty]
    public partial string SearchStatus { get; private set; } = string.Empty;

    public string DocumentDisplayName => IsDirty ? $"{DocumentName} *" : DocumentName;

    public bool CanSearch => !string.IsNullOrEmpty(FindText);

    [RelayCommand]
    private async Task NewDocumentAsync()
    {
        if (IsDirty && !await dialogs.ConfirmAsync(
                "Discard changes",
                "The current document has unsaved changes. Create a new document and discard them?"))
        {
            return;
        }

        SetDocument("Untitled", string.Empty);
        FindText = string.Empty;
        ReplaceText = string.Empty;
        SearchStatus = string.Empty;
        CanUndo = false;
        CanRedo = false;
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => UndoRequested?.Invoke();

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => RedoRequested?.Invoke();

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void FindNext() => SearchRequested?.Invoke(EditorSearchAction.FindNext);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void FindPrevious() => SearchRequested?.Invoke(EditorSearchAction.FindPrevious);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void ReplaceCurrent() => SearchRequested?.Invoke(EditorSearchAction.ReplaceCurrent);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void ReplaceAll() => SearchRequested?.Invoke(EditorSearchAction.ReplaceAll);

    partial void OnTextChanged(string value) => RefreshDirtyState();

    partial void OnDocumentNameChanged(string value) =>
        OnPropertyChanged(nameof(DocumentDisplayName));

    partial void OnIsDirtyChanged(bool value) =>
        OnPropertyChanged(nameof(DocumentDisplayName));

    partial void OnFindTextChanged(string value)
    {
        OnPropertyChanged(nameof(CanSearch));
        FindNextCommand.NotifyCanExecuteChanged();
        FindPreviousCommand.NotifyCanExecuteChanged();
        ReplaceCurrentCommand.NotifyCanExecuteChanged();
        ReplaceAllCommand.NotifyCanExecuteChanged();
    }

    partial void OnCanUndoChanged(bool value) => UndoCommand.NotifyCanExecuteChanged();

    partial void OnCanRedoChanged(bool value) => RedoCommand.NotifyCanExecuteChanged();

    /// <summary>
    /// Replaces the in-memory document and marks its initial content as saved.
    /// This is the boundary that file loading will use in the next implementation step.
    /// </summary>
    public void SetDocument(string name, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(content);

        DocumentName = name;
        Text = content;
        savedText = content;
        RefreshDirtyState();
        SearchStatus = string.Empty;
    }

    /// <summary>
    /// Marks the current content as saved without coupling the editor to a storage mechanism.
    /// </summary>
    public void MarkSaved()
    {
        savedText = Text;
        RefreshDirtyState();
    }

    /// <summary>
    /// Updates the undo/redo availability reported by the editor control.
    /// </summary>
    public void UpdateUndoState(bool canUndo, bool canRedo)
    {
        CanUndo = canUndo;
        CanRedo = canRedo;
    }

    public void SetSearchStatus(string status) => SearchStatus = status;

    private void RefreshDirtyState() => IsDirty = !string.Equals(Text, savedText, StringComparison.Ordinal);
}

public enum EditorSearchAction
{
    FindNext,
    FindPrevious,
    ReplaceCurrent,
    ReplaceAll
}
