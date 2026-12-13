using ControlzEx.Theming;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using NullByte.ViewModels.Editor;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace NullByte.Views.Editor;

/// <summary>
/// Single AvalonEdit host for all open documents (spec §7.3): activating a tab swaps
/// <see cref="TextEditor.Document"/> to that document's own <see cref="TextDocument"/>,
/// preserving its undo stack and caret. Verified by the Phase 0 spike.
/// </summary>
public partial class EditorSurfaceView : UserControl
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
    private readonly Dictionary<EditorDocumentViewModel, int> carets = [];
    private readonly Dictionary<EditorDocumentViewModel, (int Start, int Length)> selections = [];
    private readonly Dictionary<EditorDocumentViewModel, Vector> scrollOffsets = [];
    private EditorWorkspaceViewModel? observedViewModel;
    private EditorDocumentViewModel? currentDocument;
    private bool isSwitchingDocument;

    public EditorSurfaceView()
    {
        InitializeComponent();

        Editor.Options.HighlightCurrentLine = true;
        Editor.TextChanged += OnEditorTextChanged;
        Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        Editor.PreviewKeyDown += OnEditorPreviewKeyDown;
        FindTextBox.PreviewKeyDown += OnFindPanelKeyDown;
        ReplaceTextBox.PreviewKeyDown += OnFindPanelKeyDown;
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.Current.ThemeChanged += OnThemeChanged;
        ApplyEditorTheme();
        AttachViewModel();
        SwitchToActiveDocument();
        if (currentDocument is not null)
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
            SwitchToActiveDocument();
        }
    }

    private void AttachViewModel()
    {
        if (observedViewModel is not null || DataContext is not EditorWorkspaceViewModel viewModel)
            return;

        observedViewModel = viewModel;
        observedViewModel.Documents.CollectionChanged += OnDocumentsChanged;
        observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
        observedViewModel.UndoRequested += OnUndoRequested;
        observedViewModel.RedoRequested += OnRedoRequested;
        observedViewModel.SearchRequested += OnSearchRequested;
        observedViewModel.GotoLineRequested += OnGotoLineRequested;
    }

    private void DetachViewModel()
    {
        if (observedViewModel is null)
            return;

        observedViewModel.Documents.CollectionChanged -= OnDocumentsChanged;
        observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        observedViewModel.UndoRequested -= OnUndoRequested;
        observedViewModel.RedoRequested -= OnRedoRequested;
        observedViewModel.SearchRequested -= OnSearchRequested;
        observedViewModel.GotoLineRequested -= OnGotoLineRequested;
        observedViewModel = null;
    }

    private void OnDocumentsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is null)
            return;
        foreach (var item in e.OldItems)
        {
            if (item is EditorDocumentViewModel document)
            {
                documents.Remove(document);
                carets.Remove(document);
                selections.Remove(document);
                scrollOffsets.Remove(document);
            }
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorWorkspaceViewModel.ActiveDocument))
            SwitchToActiveDocument();
    }

    private void SwitchToActiveDocument()
    {
        var next = observedViewModel?.ActiveDocument;
        if (ReferenceEquals(next, currentDocument))
            return;

        isSwitchingDocument = true;
        try
        {
            // Push outgoing text/caret into its view model/document.
            if (currentDocument is not null)
            {
                if (!string.Equals(Editor.Text, currentDocument.Text, StringComparison.Ordinal))
                    currentDocument.Text = Editor.Text;
                CaptureEditorState(currentDocument);
            }

            currentDocument = next;
            if (next is null)
            {
                Editor.Document = new TextDocument();
                Editor.IsEnabled = false;
                return;
            }

            Editor.IsEnabled = true;
            if (!documents.TryGetValue(next, out var document))
            {
                document = new TextDocument(next.Text);
                document.UndoStack.ClearAll();
                documents[next] = document;
            }
            else if (!string.Equals(document.Text, next.Text, StringComparison.Ordinal))
            {
                // Buffer changed externally (e.g. reopen after conflict).
                document.Text = next.Text;
                document.UndoStack.ClearAll();
            }

            Editor.Document = document;
            ApplySyntax(next);
            Editor.CaretOffset = carets.TryGetValue(next, out var caret)
                ? Math.Clamp(caret, 0, document.TextLength)
                : 0;

            if (selections.TryGetValue(next, out var selection) && selection.Length > 0)
            {
                var start = Math.Clamp(selection.Start, 0, document.TextLength);
                var length = Math.Clamp(selection.Length, 0, document.TextLength - start);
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
            if (scrollOffsets.TryGetValue(next, out var scrollOffset))
            {
                scrollInfo.SetHorizontalOffset(scrollOffset.X);
                scrollInfo.SetVerticalOffset(scrollOffset.Y);
            }
            else
            {
                scrollInfo.SetHorizontalOffset(0);
                scrollInfo.SetVerticalOffset(0);
            }

            next.Text = Editor.Text;
            UpdateUndoState();
            UpdateCaret(next);
        }
        finally
        {
            isSwitchingDocument = false;
        }
    }

    private void CaptureEditorState(EditorDocumentViewModel document)
    {
        if (Editor.Document is null)
            return;

        carets[document] = Editor.CaretOffset;

        // AvalonEdit may return a null surrounding segment when no text is selected.
        var segment = Editor.TextArea.Selection?.SurroundingSegment;
        selections[document] = segment is null
            ? (Editor.CaretOffset, 0)
            : (segment.Offset, segment.Length);

        scrollOffsets[document] = Editor.TextArea.TextView.ScrollOffset;
    }

    private void ApplySyntax(EditorDocumentViewModel document)
    {
        var definitionName = document.IsScript ? "C#" : document.LanguageName switch
        {
            "JSON" => "JSON",
            "Markdown" => "Markdown",
            "XML" => "XML",
            _ => null,
        };
        var definition = definitionName is null
            ? null
            : HighlightingManager.Instance.GetDefinition(definitionName);
        Editor.SyntaxHighlighting = definition;
        Editor.TextArea.TextView.LineTransformers.Clear();
        if (definition is not null)
            Editor.TextArea.TextView.LineTransformers.Add(new ThemeHighlightingColorizer(definition));
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        if (isSwitchingDocument || currentDocument is null)
            return;

        var text = Editor.Text;
        if (!string.Equals(currentDocument.Text, text, StringComparison.Ordinal))
            currentDocument.Text = text;

        UpdateUndoState();
        UpdateCaret(currentDocument);
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        if (!isSwitchingDocument && currentDocument is not null)
            UpdateCaret(currentDocument);
    }

    private void UpdateCaret(EditorDocumentViewModel document)
    {
        if (!ReferenceEquals(document, currentDocument))
            return;
        var location = Editor.Document.GetLocation(Math.Clamp(Editor.CaretOffset, 0, Editor.Document.TextLength));
        document.SetCaret(location.Line, location.Column);
    }

    private void OnGotoLineRequested(int line, int column)
    {
        var document = Editor.Document;
        var clampedLine = Math.Clamp(line, 1, Math.Max(1, document.LineCount));
        var lineInfo = document.GetLineByNumber(clampedLine);
        var clampedColumn = Math.Clamp(column, 1, Math.Max(1, lineInfo.Length + 1));
        Editor.CaretOffset = lineInfo.Offset + clampedColumn - 1;
        Editor.ScrollToLine(clampedLine);
        Editor.Focus();
    }

    private void OnUndoRequested()
    {
        if (Editor.Document.UndoStack.CanUndo)
            Editor.Undo();
        UpdateUndoState();
    }

    private void OnRedoRequested()
    {
        if (Editor.Document.UndoStack.CanRedo)
            Editor.Redo();
        UpdateUndoState();
    }

    private void UpdateUndoState() =>
        currentDocument?.UpdateUndoState(
            Editor.Document.UndoStack.CanUndo,
            Editor.Document.UndoStack.CanRedo);

    private void OnSearchRequested(EditorSearchAction action)
    {
        if (observedViewModel is null || string.IsNullOrEmpty(observedViewModel.FindText))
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
        if (match is null)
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

        Editor.Document.Replace(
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

            Editor.Document.Replace(index, query.Length, viewModel.ReplaceText);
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
            query, comparison);
    }

    private void ShowFindPanel(bool replace)
    {
        FindPanel.Visibility = Visibility.Visible;
        if (replace)
        {
            ReplaceTextBox.Focus();
            ReplaceTextBox.SelectAll();
        }
        else
        {
            FindTextBox.Focus();
            FindTextBox.SelectAll();
        }
    }

    private void HideFindPanel()
    {
        FindPanel.Visibility = Visibility.Collapsed;
        Editor.Focus();
    }

    private void OnCloseFindPanel(object sender, RoutedEventArgs e) => HideFindPanel();

    private void OnFindPanelKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideFindPanel();
        }
    }

    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            return;

        if (e.Key == Key.F)
        {
            e.Handled = true;
            ShowFindPanel(replace: false);
        }
        else if (e.Key == Key.H)
        {
            e.Handled = true;
            ShowFindPanel(replace: true);
        }
        else if (e.Key == Key.Z)
        {
            e.Handled = true;
            OnUndoRequested();
        }
        else if (e.Key == Key.Y)
        {
            e.Handled = true;
            OnRedoRequested();
        }
        else if (e.Key == Key.S)
        {
            // Handled here (editor-focused case) as well as by the page-level
            // KeyBinding, so Ctrl+S works regardless of focus routing.
            e.Handled = true;
            if (observedViewModel?.SaveActiveCommand.CanExecute(null) == true)
                observedViewModel.SaveActiveCommand.Execute(null);
        }
        else if (e.Key == Key.W)
        {
            e.Handled = true;
            if (observedViewModel?.CloseActiveDocumentCommand.CanExecute(null) == true)
                observedViewModel.CloseActiveDocumentCommand.Execute(null);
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
