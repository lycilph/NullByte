using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ControlzEx.Theming;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using NullByte.ViewModels.Workspace;

namespace NullByte.Views.Workspace;

/// <summary>
/// AvalonEdit-based text editor surface. The view adapts editor-specific operations to the
/// storage-independent document state owned by <see cref="EditorViewModel"/>.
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

    private EditorViewModel? observedViewModel;

    public EditorView()
    {
        InitializeComponent();

        var csharpHighlighting = HighlightingManager.Instance.GetDefinition("C#");
        Editor.SyntaxHighlighting = csharpHighlighting;
        if (csharpHighlighting is not null)
            Editor.TextArea.TextView.LineTransformers.Add(new ThemeHighlightingColorizer(csharpHighlighting));

        Editor.Options.HighlightCurrentLine = true;
        Editor.TextChanged += OnEditorTextChanged;
        Editor.PreviewKeyDown += OnEditorPreviewKeyDown;
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.Current.ThemeChanged += OnThemeChanged;
        ApplyEditorTheme();
        AttachViewModel();
        SynchronizeFromViewModel();
        UpdateUndoState();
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
    }

    private void DetachViewModel()
    {
        if (observedViewModel is null)
            return;

        observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        observedViewModel.UndoRequested -= OnUndoRequested;
        observedViewModel.RedoRequested -= OnRedoRequested;
        observedViewModel.SearchRequested -= OnSearchRequested;
        observedViewModel = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.Text))
            SynchronizeFromViewModel();
    }

    private void SynchronizeFromViewModel()
    {
        if (observedViewModel is null || string.Equals(Editor.Text, observedViewModel.Text, StringComparison.Ordinal))
            return;

        Editor.Text = observedViewModel.Text;
        Editor.CaretOffset = 0;
        UpdateUndoState();
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        if (observedViewModel is null)
            return;

        var text = Editor.Text;
        if (!string.Equals(observedViewModel.Text, text, StringComparison.Ordinal))
            observedViewModel.Text = text;

        UpdateUndoState();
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
        observedViewModel?.UpdateUndoState(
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
        observedViewModel.SetSearchStatus("Replaced one occurrence.");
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
            query,
            comparison);
    }

    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            return;

        if (e.Key == Key.F)
        {
            e.Handled = true;
            FindTextBox.Focus();
            FindTextBox.SelectAll();
        }
        else if (e.Key == Key.H)
        {
            e.Handled = true;
            ReplaceTextBox.Focus();
            ReplaceTextBox.SelectAll();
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
