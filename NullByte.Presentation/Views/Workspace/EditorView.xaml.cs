using ControlzEx.Theming;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using NullByte.ViewModels.Workspace;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace NullByte.Views.Workspace;

/// <summary>
/// AvalonEdit-based text editor surface. The view adapts editor-specific operations to the
/// storage-independent document state owned by <see cref="EditorViewModel"/>. Each open
/// document (tab) gets its own AvalonEdit <see cref="TextDocument"/> kept in a cache so
/// switching tabs preserves that document's undo stack; caret offsets are likewise saved
/// per document and restored on activation. This AvalonEdit-specific bookkeeping is why
/// the cache lives in the view rather than the view model.
/// </summary>
public partial class EditorView : UserControl
{
    private static readonly IReadOnlyDictionary<string, string> SyntaxBrushKeys =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Comment"] = "EditorCommentBrush",
            ["String"] = "EditorStringBrush",
            ["Char"] = "EditorStringBrush",
            ["Keywords"] = "EditorKeywordBrush",
            ["ParameterModifiers"] = "EditorKeywordBrush",
            ["Punctuation"] = "EditorForegroundBrush",
            ["Keyword"] = "EditorKeywordBrush",
            ["Visibility"] = "EditorKeywordBrush",
            ["Types"] = "EditorTypeBrush",
            ["Type"] = "EditorTypeBrush",
            ["Namespace"] = "EditorTypeBrush",
            ["Number"] = "EditorNumberBrush",
            ["Digits"] = "EditorNumberBrush",
            ["Preprocessor"] = "EditorPreprocessorBrush",
            ["MethodCall"] = "EditorMethodBrush",
            ["MethodName"] = "EditorMethodBrush",
            ["LINQ"] = "EditorKeywordBrush"
        };

    private readonly Dictionary<EditorDocumentViewModel, TextDocument> documents = [];
    private readonly Dictionary<EditorDocumentViewModel, int> caretOffsets = [];
    private readonly Dictionary<EditorDocumentViewModel, (int Start, int Length)> selections = [];
    private readonly Dictionary<EditorDocumentViewModel, Vector> scrollOffsets = [];
    private EditorViewModel? observedViewModel;
    private EditorDocumentViewModel? observedDocument;
    private bool isSynchronizingText;

    public EditorView()
    {
        InitializeComponent();

        var csharpHighlighting = HighlightingManager.Instance.GetDefinition("C#");
        Editor.SyntaxHighlighting = csharpHighlighting;
        if (csharpHighlighting is not null)
            Editor.TextArea.TextView.LineTransformers.Add(new ThemeHighlightingColorizer(csharpHighlighting));

        Editor.Options.HighlightCurrentLine = true;
        Editor.PreviewKeyDown += OnEditorPreviewKeyDown;
        Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        FindTextBox.PreviewKeyDown += OnFindTextBoxPreviewKeyDown;
        ReplaceTextBox.PreviewKeyDown += OnFindTextBoxPreviewKeyDown;
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.Current.ThemeChanged += OnThemeChanged;
        ApplyEditorTheme();
        AttachViewModel();
        SynchronizeFromViewModel();
        UpdateUndoState();
        if (IsVisible)
            Editor.Focus();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible && IsLoaded)
            Editor.Focus();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.Current.ThemeChanged -= OnThemeChanged;
        DetachViewModel();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        DetachViewModel();
        if (IsLoaded)
        {
            AttachViewModel();
            SynchronizeFromViewModel();
            UpdateUndoState();
        }
    }

    private void AttachViewModel()
    {
        if (observedViewModel is not null || DataContext is not EditorViewModel viewModel)
            return;

        observedViewModel = viewModel;
        observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
        observedViewModel.UndoRequested += OnUndoRequested;
        observedViewModel.RedoRequested += OnRedoRequested;
        observedViewModel.SearchRequested += OnSearchRequested;
        observedViewModel.GoToLineRequested += OnGoToLineRequested;
        observedViewModel.Documents.CollectionChanged += OnDocumentsChanged;
        observedViewModel.OutputLines.CollectionChanged += OnOutputLinesChanged;
    }

    private void DetachViewModel()
    {
        if (observedViewModel is not null)
        {
            observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            observedViewModel.UndoRequested -= OnUndoRequested;
            observedViewModel.RedoRequested -= OnRedoRequested;
            observedViewModel.SearchRequested -= OnSearchRequested;
            observedViewModel.GoToLineRequested -= OnGoToLineRequested;
            observedViewModel.Documents.CollectionChanged -= OnDocumentsChanged;
            observedViewModel.OutputLines.CollectionChanged -= OnOutputLinesChanged;
            observedViewModel = null;
        }

        if (observedDocument is not null)
        {
            observedDocument.PropertyChanged -= OnDocumentPropertyChanged;
            observedDocument = null;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.SelectedDocument))
            ActivateDocument(observedViewModel?.SelectedDocument);
    }

    private void SynchronizeFromViewModel() => ActivateDocument(observedViewModel?.SelectedDocument);

    private void OnDocumentsChanged(object? sender, NotifyCollectionChangedEventArgs e) => PruneDocumentCache();

    private void PruneDocumentCache()
    {
        if (observedViewModel is null)
            return;
        foreach (var stale in documents.Keys.Where(document => !observedViewModel.Documents.Contains(document)).ToArray())
        {
            documents.Remove(stale);
            caretOffsets.Remove(stale);
            selections.Remove(stale);
            scrollOffsets.Remove(stale);
        }
    }

    private void ActivateDocument(EditorDocumentViewModel? document)
    {
        if (document is null)
            return;

        if (observedDocument is not null)
        {
            CaptureEditorState(observedDocument);
            observedDocument.PropertyChanged -= OnDocumentPropertyChanged;
        }

        observedDocument = document;
        document.PropertyChanged += OnDocumentPropertyChanged;
        PruneDocumentCache();

        var textDocument = GetOrCreateTextDocument(document);
        isSynchronizingText = true;
        try
        {
            Editor.Document = textDocument;
            Editor.CaretOffset = caretOffsets.TryGetValue(document, out var offset)
                ? Math.Clamp(offset, 0, textDocument.TextLength)
                : 0;

            if (selections.TryGetValue(document, out var selection) && selection.Length > 0)
            {
                var start = Math.Clamp(selection.Start, 0, textDocument.TextLength);
                var length = Math.Clamp(selection.Length, 0, textDocument.TextLength - start);
                if (length > 0)
                    Editor.Select(start, length);
                else
                    Editor.TextArea.ClearSelection();
            }
            else
            {
                Editor.TextArea.ClearSelection();
            }

            var scrollInfo = (IScrollInfo)Editor.TextArea.TextView;
            if (scrollOffsets.TryGetValue(document, out var scrollOffset))
            {
                scrollInfo.SetHorizontalOffset(scrollOffset.X);
                scrollInfo.SetVerticalOffset(scrollOffset.Y);
            }
            else
            {
                scrollInfo.SetHorizontalOffset(0);
                scrollInfo.SetVerticalOffset(0);
            }
        }
        finally
        {
            isSynchronizingText = false;
        }

        UpdateUndoState();
        UpdateCursorPosition();
        if (Editor.IsLoaded && IsVisible)
            Editor.Focus();
    }


    private void CaptureEditorState(EditorDocumentViewModel document)
    {
        if (Editor.Document is null)
            return;

        caretOffsets[document] = Editor.CaretOffset;

        // AvalonEdit may return a null surrounding segment when no text is selected.
        var segment = Editor.TextArea.Selection?.SurroundingSegment;
        selections[document] = segment is null
            ? (Editor.CaretOffset, 0)
            : (segment.Offset, segment.Length);

        scrollOffsets[document] = Editor.TextArea.TextView.ScrollOffset;
    }

    private TextDocument GetOrCreateTextDocument(EditorDocumentViewModel document)
    {
        if (documents.TryGetValue(document, out var existing))
            return existing;

        var textDocument = new TextDocument(document.Text);
        documents[document] = textDocument;
        textDocument.TextChanged += (_, _) => OnTextDocumentChanged(document, textDocument);
        return textDocument;
    }

    private void OnTextDocumentChanged(EditorDocumentViewModel document, TextDocument textDocument)
    {
        if (isSynchronizingText || !ReferenceEquals(document, observedDocument))
            return;

        if (!string.Equals(document.Text, textDocument.Text, StringComparison.Ordinal))
        {
            isSynchronizingText = true;
            try
            {
                document.Text = textDocument.Text;
            }
            finally
            {
                isSynchronizingText = false;
            }
        }

        UpdateUndoState();
        UpdateCursorPosition();
    }

    private void OnDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EditorDocumentViewModel.Text)
            || isSynchronizingText
            || sender is not EditorDocumentViewModel document
            || !ReferenceEquals(document, observedDocument)
            || Editor.Document is null
            || string.Equals(Editor.Document.Text, document.Text, StringComparison.Ordinal))
            return;

        // The view model replaced the text programmatically (not via typing):
        // mirror it into the AvalonEdit document without echoing back.
        isSynchronizingText = true;
        try
        {
            Editor.Document.Replace(0, Editor.Document.TextLength, document.Text);
            Editor.CaretOffset = 0;
        }
        finally
        {
            isSynchronizingText = false;
        }

        UpdateUndoState();
        UpdateCursorPosition();
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e) => UpdateCursorPosition();

    private void UpdateCursorPosition()
    {
        var position = Editor.TextArea.Caret.Position;
        observedViewModel?.SetCursorPosition(position.Line, position.Column);
    }

    private void OnUndoRequested()
    {
        if (Editor.Document?.UndoStack.CanUndo == true)
            Editor.Undo();
        UpdateUndoState();
    }

    private void OnRedoRequested()
    {
        if (Editor.Document?.UndoStack.CanRedo == true)
            Editor.Redo();
        UpdateUndoState();
    }

    private void UpdateUndoState() =>
        observedViewModel?.UpdateUndoState(
            Editor.Document?.UndoStack.CanUndo ?? false,
            Editor.Document?.UndoStack.CanRedo ?? false);

    private void OnSearchRequested(EditorSearchAction action)
    {
        if (observedViewModel is null || Editor.Document is null || string.IsNullOrEmpty(observedViewModel.FindText))
            return;

        switch (action)
        {
            case EditorSearchAction.FindNext:
                FindNext();
                break;
            case EditorSearchAction.FindPrevious:
                FindPrevious();
                break;
            case EditorSearchAction.ReplaceCurrent:
                ReplaceCurrent();
                break;
            case EditorSearchAction.ReplaceAll:
                ReplaceAll();
                break;
        }
    }

    private void FindNext()
    {
        var viewModel = observedViewModel!;
        var start = Editor.SelectionLength > 0
            ? Editor.SelectionStart + Editor.SelectionLength
            : Editor.CaretOffset;
        var match = Find(viewModel.FindText, start, forward: true)
            ?? Find(viewModel.FindText, 0, forward: true);

        SelectMatch(match);
    }

    private void FindPrevious()
    {
        var viewModel = observedViewModel!;
        var start = Editor.SelectionLength > 0
            ? Editor.SelectionStart - 1
            : Editor.CaretOffset - 1;
        var match = start >= 0
            ? Find(viewModel.FindText, start, forward: false)
            : null;
        match ??= Find(viewModel.FindText, Editor.Text.Length - 1, forward: false);

        SelectMatch(match);
    }

    private (int Offset, int Length)? Find(string query, int start, bool forward)
    {
        var text = Editor.Text;
        if (query.Length == 0 || text.Length == 0)
            return null;

        var comparison = observedViewModel!.MatchCase
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
        var index = forward
            ? text.IndexOf(query, Math.Clamp(start, 0, text.Length), comparison)
            : text.LastIndexOf(query, Math.Clamp(start, 0, text.Length - 1), comparison);

        return index < 0 ? null : (index, query.Length);
    }

    private void SelectMatch((int Offset, int Length)? match)
    {
        if (match is null || Editor.Document is null)
        {
            observedViewModel!.SetSearchStatus("No matches found.");
            return;
        }

        Editor.Select(match.Value.Offset, match.Value.Length);
        Editor.ScrollToLine(Editor.Document.GetLineByOffset(match.Value.Offset).LineNumber);
        observedViewModel!.SetSearchStatus("Match found.");
        Editor.Focus();
    }

    private void ReplaceCurrent()
    {
        var viewModel = observedViewModel!;
        if (!IsCurrentSelectionMatch(viewModel.FindText, viewModel.MatchCase))
        {
            FindNext();
            if (!IsCurrentSelectionMatch(viewModel.FindText, viewModel.MatchCase))
                return;
        }

        Editor.Document!.Replace(
            Editor.SelectionStart,
            Editor.SelectionLength,
            viewModel.ReplaceText);
        viewModel.SetSearchStatus("Replaced one occurrence.");
        FindNext();
    }

    private void ReplaceAll()
    {
        var viewModel = observedViewModel!;
        var query = viewModel.FindText;
        var comparison = viewModel.MatchCase
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
        var count = 0;
        var offset = 0;

        while (offset <= Editor.Text.Length - query.Length)
        {
            var index = Editor.Text.IndexOf(query, offset, comparison);
            if (index < 0)
                break;

            Editor.Document!.Replace(index, query.Length, viewModel.ReplaceText);
            offset = index + viewModel.ReplaceText.Length;
            count++;
        }

        viewModel.SetSearchStatus(count == 0
            ? "No matches found."
            : $"Replaced {count} occurrence(s).");
    }

    private bool IsCurrentSelectionMatch(string query, bool matchCase)
    {
        if (Editor.SelectionLength != query.Length)
            return false;

        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return string.Equals(
            Editor.Text.Substring(Editor.SelectionStart, Editor.SelectionLength),
            query,
            comparison);
    }

    private void OnGoToLineRequested(int line, int column) => GoToLine(line, column);

    private void GoToLine(int line, int column)
    {
        if (Editor.Document is null)
            return;

        var document = Editor.Document;
        var targetLine = Math.Clamp(line, 1, document.LineCount);
        var documentLine = document.GetLineByNumber(targetLine);
        var offset = documentLine.Offset + Math.Clamp(column - 1, 0, documentLine.Length);
        Editor.CaretOffset = offset;
        Editor.ScrollToLine(targetLine);
        Editor.Focus();
        UpdateCursorPosition();
    }

    private void OnGoToLinePreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (observedViewModel is null)
            return;

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            observedViewModel.HideGoToLine();
            Editor.Focus();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            var parts = GoToLineTextBox.Text.Split(':', 2);
            if (int.TryParse(parts[0].Trim(), out var line))
            {
                var column = parts.Length > 1 && int.TryParse(parts[1].Trim(), out var parsedColumn)
                    ? parsedColumn
                    : 1;
                GoToLine(line, column);
            }

            observedViewModel.HideGoToLine();
            Editor.Focus();
        }
    }

    private void OnFindTextBoxPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || observedViewModel is null)
            return;
        e.Handled = true;
        observedViewModel.HideFindWidget();
        Editor.Focus();
    }

    private void OnExplorerSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is FileTreeNodeViewModel node && !node.IsDirectory)
            node.ActivateFileCommand.Execute(null);
    }

    private void OnOutputLinesChanged(object? sender, NotifyCollectionChangedEventArgs e) => OutputPanel.ScrollToEnd();

    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var viewModel = observedViewModel;
        if (viewModel is null)
            return;

        if (e.Key == Key.Z
            && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)
            && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            e.Handled = true;
            Editor.WordWrap = !Editor.WordWrap;
            return;
        }

        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            return;

        switch (e.Key)
        {
            case Key.S:
                e.Handled = true;
                _ = viewModel.SaveFileCommand.ExecuteAsync(null);
                break;
            case Key.W:
                e.Handled = true;
                _ = viewModel.CloseDocumentCommand.ExecuteAsync(viewModel.SelectedDocument);
                break;
            case Key.F:
                e.Handled = true;
                viewModel.ShowFindWidget();
                FindTextBox.Focus();
                FindTextBox.SelectAll();
                break;
            case Key.H:
                e.Handled = true;
                viewModel.ShowFindWidget();
                ReplaceTextBox.Focus();
                ReplaceTextBox.SelectAll();
                break;
            case Key.G:
                e.Handled = true;
                viewModel.ShowGoToLine();
                GoToLineTextBox.Focus();
                GoToLineTextBox.SelectAll();
                break;
            case Key.Tab:
            case Key.PageDown:
                e.Handled = true;
                viewModel.ActivateNextDocument();
                break;
            case Key.PageUp:
                e.Handled = true;
                viewModel.ActivatePreviousDocument();
                break;
            case Key.Z:
                e.Handled = true;
                OnUndoRequested();
                break;
            case Key.Y:
                e.Handled = true;
                OnRedoRequested();
                break;
        }
    }

    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e) => ApplyEditorTheme();

    private void ApplyEditorTheme()
    {
        Editor.TextArea.SelectionBrush = GetBrush("EditorSelectionBrush");
        Editor.TextArea.SelectionForeground = GetBrush("EditorSelectionForegroundBrush");
        Editor.TextArea.Caret.CaretBrush = GetBrush("EditorCaretBrush");
        Editor.TextArea.TextView.CurrentLineBackground = GetBrush("EditorCurrentLineBrush");
        Editor.TextArea.TextView.CurrentLineBorder = new Pen(GetBrush("EditorCurrentLineBrush"), 1);
        Editor.TextArea.TextView.Redraw();
    }

    private static SolidColorBrush GetBrush(string resourceKey) =>
        (SolidColorBrush)Application.Current.FindResource(resourceKey);

    private sealed class ThemeHighlightingColorizer(IHighlightingDefinition definition) : HighlightingColorizer(definition)
    {
        protected override void ApplyColorToElement(VisualLineElement element, HighlightingColor color)
        {
            if (color.Name is not null && SyntaxBrushKeys.TryGetValue(color.Name, out var resourceKey))
            {
                element.TextRunProperties.SetForegroundBrush(GetBrush(resourceKey));
                return;
            }

            base.ApplyColorToElement(element, color);
        }
    }
}
