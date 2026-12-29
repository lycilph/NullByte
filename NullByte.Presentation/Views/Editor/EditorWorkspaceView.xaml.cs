using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using NullByte.Presentation.Editor;
using NullByte.Scripting.Language;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace NullByte.Presentation.Views.Editor;

public partial class EditorWorkspaceView : UserControl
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
            ["LINQ"] = "EditorKeywordBrush",
            ["Field"] = "EditorKeywordBrush",
            ["Property"] = "EditorKeywordBrush",
            ["Attribute"] = "EditorKeywordBrush",
            ["Element"] = "EditorTypeBrush",
            ["XmlDeclaration"] = "EditorPreprocessorBrush",
            ["CData"] = "EditorStringBrush",
            ["Entity"] = "EditorNumberBrush",
            ["Value"] = "EditorNumberBrush",
            ["Bool"] = "EditorNumberBrush",
            ["Header"] = "EditorKeywordBrush",
            ["Link"] = "EditorTypeBrush",
            ["Image"] = "EditorTypeBrush",
            ["Code"] = "EditorStringBrush"
        };

    private readonly Dictionary<EditorDocumentViewModel, TextDocument> documents = [];
    private EditorWorkspaceViewModel? viewModel;
    private EditorDocumentViewModel? activeDocument;
    private bool syncing;
    private double expandedPanelHeight;
    private CancellationTokenSource? completionCancellation;
    private CancellationTokenSource? signatureCancellation;
    private CancellationTokenSource? hoverCancellation;
    private IReadOnlyList<ScriptCompletionItem> completionItems = [];
    private string? completionDocumentId;
    private long completionDocumentVersion;
    private int completionGeneration;
    private LanguageInfoKind languageInfoKind;

    private enum LanguageInfoKind
    {
        None,
        Hover,
        Signature
    }

    public EditorWorkspaceView()
    {
        InitializeComponent();
        expandedPanelHeight = BottomPanelRow.Height.IsAbsolute ? BottomPanelRow.Height.Value : 140;
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Focusable = true;
        Editor.TextChanged += OnEditorTextChanged;
        Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        Editor.TextArea.TextEntered += OnTextEntered;
        Editor.TextArea.TextView.MouseHover += OnEditorMouseHover;
        Editor.TextArea.TextView.MouseHoverStopped += OnEditorMouseHoverStopped;
        PreviewKeyDown += OnPreviewKeyDown;
        IsVisibleChanged += (_, args) =>
        {
            if (args.NewValue is true)
            {
                ApplyTheme();
                SyncActiveDocument();
                FocusEditor();
            }
            else
            {
                CancelCompletion();
                CancelLanguageInfo();
            }
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyTheme();
        SyncActiveDocument();
        FocusEditor();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (viewModel is not null)
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.CaretNavigationRequested -= OnCaretNavigationRequested;
            viewModel.OutputLines.CollectionChanged -= OnOutputLinesChanged;
        }

        viewModel = e.NewValue as EditorWorkspaceViewModel;
        if (viewModel is not null)
        {
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            viewModel.CaretNavigationRequested += OnCaretNavigationRequested;
            viewModel.OutputLines.CollectionChanged += OnOutputLinesChanged;
            SyncActiveDocument();
        }
    }

    private void OnOutputLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (OutputList.Items.Count == 0)
            return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var last = OutputList.Items[^1];
            OutputList.ScrollIntoView(last);
        }));
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(EditorWorkspaceViewModel.ActiveDocument):
                SyncActiveDocument();
                break;
            case nameof(EditorWorkspaceViewModel.IsBottomPanelCollapsed):
                ApplyPanelState();
                break;
            case nameof(EditorWorkspaceViewModel.IsBlocked):
                if (viewModel?.IsBlocked != true)
                    FocusEditor();
                break;
        }
    }

    private void ApplyPanelState()
    {
        if (viewModel is null)
            return;
        if (viewModel.IsBottomPanelCollapsed)
        {
            if (BottomPanelRow.ActualHeight > 41)
                expandedPanelHeight = BottomPanelRow.ActualHeight;
            BottomPanelRow.Height = new GridLength(40);
        }
        else
        {
            BottomPanelRow.Height = new GridLength(Math.Max(80, expandedPanelHeight));
        }
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        if (syncing || activeDocument is null || viewModel is null)
            return;
        activeDocument = viewModel.ActiveDocument;
        if (activeDocument is null)
            return;
        activeDocument.Text = Editor.Text;
        CancelCompletion();
        CancelLanguageInfo();
    }

    private void OnTextEntered(object? sender, TextCompositionEventArgs e)
    {
        if (syncing || viewModel is null || activeDocument is null)
            return;
        if (e.Text == ".")
            _ = RequestCompletionAsync('.');
        else if (e.Text is "(" or ",")
            _ = RequestSignatureHelpAsync();
    }

    private void OnEditorMouseHover(object? sender, MouseEventArgs e)
    {
        if (viewModel is null ||
            activeDocument is null ||
            !activeDocument.IsScript ||
            activeDocument.IsDetached ||
            viewModel.IsBlocked ||
            Editor.Document is null)
        {
            return;
        }

        var editorPoint = e.GetPosition(Editor);
        if (Editor.GetPositionFromPoint(editorPoint) is not { } position)
            return;
        _ = RequestHoverAsync(Editor.Document.GetOffset(position.Location), editorPoint);
    }

    private void OnEditorMouseHoverStopped(object? sender, MouseEventArgs e) => CancelHover();

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        if (syncing || activeDocument is null)
            return;
        CancelLanguageInfo();
        activeDocument.SetCaret(Editor.TextArea.Caret.Line, Editor.TextArea.Caret.Column);
    }

    private void SyncActiveDocument()
    {
        if (viewModel is null)
            return;
        var next = viewModel.ActiveDocument;
        if (ReferenceEquals(next, activeDocument))
            return;

        if (activeDocument is not null && Editor.Document is not null)
        {
            activeDocument.Text = Editor.Text;
            activeDocument.SetCaret(Editor.TextArea.Caret.Line, Editor.TextArea.Caret.Column);
        }

        CancelCompletion();
        CancelLanguageInfo();
        if (activeDocument is not null)
            activeDocument.PropertyChanged -= OnActiveDocumentPropertyChanged;
        syncing = true;
        try
        {
            activeDocument = next;
            if (next is null)
            {
                Editor.Document = new TextDocument();
                return;
            }

            next.PropertyChanged += OnActiveDocumentPropertyChanged;
            if (!documents.TryGetValue(next, out var document))
            {
                document = new TextDocument(next.Text);
                documents[next] = document;
            }

            Editor.Document = document;
            ApplyHighlighting(next);
            if (!string.Equals(Editor.Text, next.Text, StringComparison.Ordinal))
                Editor.Text = next.Text;
            var line = document.GetLineByNumber(Math.Clamp(next.CaretLine, 1, document.LineCount));
            var offset = line.Offset + Math.Clamp(next.CaretColumn - 1, 0, line.Length);
            Editor.CaretOffset = offset;
            Editor.ScrollToLine(Math.Max(1, next.CaretLine));
        }
        finally
        {
            syncing = false;
        }

        if (viewModel.IsBlocked == false)
            FocusEditor();
    }

    private void OnActiveDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EditorDocumentViewModel.Text) ||
            syncing ||
            activeDocument is null ||
            Editor.Document is null ||
            string.Equals(Editor.Text, activeDocument.Text, StringComparison.Ordinal))
        {
            return;
        }

        CancelCompletion();
        CancelLanguageInfo();
        syncing = true;
        try
        {
            Editor.Text = activeDocument.Text;
        }
        finally
        {
            syncing = false;
        }
    }

    private void ApplyHighlighting(EditorDocumentViewModel document)
    {
        var definition = document.LanguageDisplay switch
        {
            "C#" => HighlightingManager.Instance.GetDefinition("C#"),
            "JSON" => HighlightingManager.Instance.GetDefinition("Json"),
            "Markdown" => HighlightingManager.Instance.GetDefinition("MarkDown"),
            "XML" => HighlightingManager.Instance.GetDefinition("XML"),
            _ => null
        };
        Editor.SyntaxHighlighting = definition;
        Editor.TextArea.TextView.LineTransformers.Clear();
        if (definition is not null)
        {
            Editor.TextArea.TextView.LineTransformers.Add(
                new ThemeHighlightingColorizer(definition, key => TryFindResource(key) as Brush));
        }

        Editor.TextArea.TextView.Redraw();
    }

    private void ApplyTheme()
    {
        if (TryFindResource("EditorBackgroundBrush") is Brush background)
        {
            Editor.Background = background;
            CompletionList.Background = Brushes.Transparent;
        }
        if (TryFindResource("EditorForegroundBrush") is Brush foreground)
            Editor.Foreground = foreground;
        if (TryFindResource("EditorLineNumberBrush") is Brush lineNumber)
            Editor.LineNumbersForeground = lineNumber;
        if (TryFindResource("EditorSelectionBrush") is Brush selection)
            Editor.TextArea.SelectionBrush = selection;
        if (TryFindResource("EditorSelectionForegroundBrush") is Brush selectionForeground)
            Editor.TextArea.SelectionForeground = selectionForeground;
        if (TryFindResource("EditorCaretBrush") is Brush caret)
            Editor.TextArea.Caret.CaretBrush = caret;
        if (TryFindResource("EditorCurrentLineBrush") is Brush currentLine)
        {
            Editor.Options.HighlightCurrentLine = true;
            Editor.TextArea.TextView.CurrentLineBackground = currentLine;
            Editor.TextArea.TextView.CurrentLineBorder = new Pen(currentLine, 1);
        }

        Editor.TextArea.TextView.Redraw();
    }

    public void FocusActiveSurface() => FocusEditor();

    public void FocusEditor()
    {
        if (Editor.Visibility == Visibility.Visible)
            Editor.TextArea.Focus();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (viewModel is null)
            return;
        if (CompletionPopup.IsOpen)
        {
            if (e.Key == Key.Down)
            {
                SelectCompletionIndex(CompletionList.SelectedIndex + 1);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Up)
            {
                SelectCompletionIndex(CompletionList.SelectedIndex - 1);
                e.Handled = true;
                return;
            }
            if (e.Key is Key.Tab or Key.Enter)
            {
                CommitCompletion();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape)
            {
                CancelCompletion();
                e.Handled = true;
                return;
            }
        }

        if (e.KeyboardDevice.Modifiers.HasFlag(ModifierKeys.Control) && e.Key == Key.Space)
        {
            _ = RequestCompletionAsync(triggerCharacter: null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F12)
        {
            _ = NavigateToDefinitionAsync();
            e.Handled = true;
            return;
        }

        if (e.KeyboardDevice.Modifiers.HasFlag(ModifierKeys.Control))
        {
            switch (e.Key)
            {
                case Key.S:
                    viewModel.SaveActiveCommand.Execute(null);
                    e.Handled = true;
                    return;
                case Key.W:
                    if (viewModel.ActiveDocument is { } document)
                        viewModel.CloseDocumentCommand.Execute(document);
                    e.Handled = true;
                    return;
                case Key.F:
                    ShowFindPanel(replace: false);
                    e.Handled = true;
                    return;
                case Key.H:
                    ShowFindPanel(replace: true);
                    e.Handled = true;
                    return;
            }
        }

        if (e.Key == Key.F3)
        {
            FindNext();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && FindPanel.Visibility == Visibility.Visible)
        {
            CloseFindPanel();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
            CancelLanguageInfo();
    }

    private void ShowFindPanel(bool replace)
    {
        FindPanel.Visibility = Visibility.Visible;
        ReplaceRow.Visibility = replace ? Visibility.Visible : Visibility.Collapsed;
        var selected = Editor.SelectedText;
        if (!string.IsNullOrEmpty(selected))
            FindBox.Text = selected;
        FindBox.Focus();
        FindBox.SelectAll();
    }

    private void CloseFindPanel()
    {
        FindPanel.Visibility = Visibility.Collapsed;
        FocusEditor();
    }

    private void FindBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            FindNext();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CloseFindPanel();
            e.Handled = true;
        }
    }

    private void FindNext_Click(object sender, RoutedEventArgs e) => FindNext();

    private void FindPrevious_Click(object sender, RoutedEventArgs e) => FindPrevious();

    private void CloseFind_Click(object sender, RoutedEventArgs e) => CloseFindPanel();

    private void ReplaceCurrent_Click(object sender, RoutedEventArgs e) => ReplaceCurrent();

    private void ReplaceAll_Click(object sender, RoutedEventArgs e) => ReplaceAll();

    private void FindNext() => Find(forward: true);

    private void FindPrevious() => Find(forward: false);

    private void Find(bool forward)
    {
        var needle = FindBox.Text;
        if (needle.Length == 0 || Editor.Document is null)
        {
            FindStatus.Text = "Enter text to find.";
            return;
        }

        var comparison = MatchCaseBox.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var text = Editor.Text;
        if (forward)
        {
            var start = Math.Min(text.Length, Editor.SelectionStart + Editor.SelectionLength);
            var index = text.IndexOf(needle, start, comparison);
            if (index < 0)
                index = text.IndexOf(needle, 0, comparison);
            SelectMatch(index, needle.Length);
        }
        else
        {
            var start = Math.Max(0, Editor.SelectionStart - 1);
            var index = start >= 0 ? text.LastIndexOf(needle, start, comparison) : -1;
            if (index < 0)
                index = text.LastIndexOf(needle, Math.Max(0, text.Length - 1), comparison);
            SelectMatch(index, needle.Length);
        }
    }

    private void SelectMatch(int index, int length)
    {
        if (index < 0)
        {
            FindStatus.Text = "No matches.";
            return;
        }

        Editor.Select(index, length);
        Editor.CaretOffset = index + length;
        var line = Editor.Document.GetLineByOffset(index).LineNumber;
        Editor.ScrollToLine(line);
        FindStatus.Text = $"Match at line {line}.";
    }

    private void ReplaceCurrent()
    {
        if (Editor.SelectedText.Length > 0 && Matches(Editor.SelectedText, FindBox.Text))
        {
            Editor.SelectedText = ReplaceBox.Text;
            Find(false);
        }
        else
        {
            Find(true);
        }
    }

    private void ReplaceAll()
    {
        var needle = FindBox.Text;
        if (needle.Length == 0 || Editor.Document is null)
            return;
        var comparison = MatchCaseBox.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var text = Editor.Text;
        var replacement = ReplaceBox.Text;
        var builder = new System.Text.StringBuilder(text.Length);
        var index = 0;
        var count = 0;
        while (index < text.Length)
        {
            var match = text.IndexOf(needle, index, comparison);
            if (match < 0)
            {
                builder.Append(text, index, text.Length - index);
                break;
            }

            builder.Append(text, index, match - index);
            builder.Append(replacement);
            index = match + needle.Length;
            count++;
        }

        if (count == 0)
        {
            FindStatus.Text = "No matches.";
            return;
        }

        Editor.Document.Replace(0, Editor.Document.TextLength, builder.ToString());
        FindStatus.Text = $"Replaced {count} match{(count == 1 ? "" : "es")}.";
    }

    private bool Matches(string candidate, string needle) =>
        string.Equals(
            candidate,
            needle,
            MatchCaseBox.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    private void ExplorerTree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (viewModel is null || e.ClickCount != 2)
            return;
        var item = FindTreeViewItem(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not EditorExplorerNodeViewModel node)
            return;
        _ = viewModel.OpenExplorerNodeAsync(node);
        e.Handled = true;
    }

    private static TreeViewItem? FindTreeViewItem(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is TreeViewItem item)
                return item;
            source = source is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(source)
                : LogicalTreeHelper.GetParent(source);
        }

        return null;
    }

    private void BottomSplitter_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (BottomPanelRow.ActualHeight > 1)
            expandedPanelHeight = BottomPanelRow.ActualHeight;
    }

    private void OnCaretNavigationRequested(EditorDocumentViewModel document, int line, int column)
    {
        if (viewModel is null)
            return;
        if (!ReferenceEquals(document, viewModel.ActiveDocument))
            viewModel.ActivateCommand.Execute(document);
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (Editor.Document is not { } textDocument)
                return;
            var targetLine = textDocument.GetLineByNumber(Math.Clamp(line, 1, textDocument.LineCount));
            Editor.CaretOffset = targetLine.Offset + Math.Clamp(column - 1, 0, targetLine.Length);
            Editor.ScrollToLine(Math.Clamp(line, 1, textDocument.LineCount));
            FocusEditor();
        }));
    }

    private void CompletionList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        CommitCompletion();
        e.Handled = true;
    }

    private async Task RequestCompletionAsync(char? triggerCharacter)
    {
        if (viewModel is null || activeDocument is null || !activeDocument.IsScript || activeDocument.IsDetached || viewModel.IsBlocked)
            return;
        CancelCompletion();
        var document = activeDocument;
        var version = document.Version;
        var caret = Editor.CaretOffset;
        var generation = ++completionGeneration;
        var cancellation = new CancellationTokenSource();
        completionCancellation = cancellation;
        try
        {
            var result = await viewModel
                .GetCompletionsAsync(caret, triggerCharacter, cancellation.Token)
                .ConfigureAwait(true);
            if (cancellation.IsCancellationRequested ||
                generation != completionGeneration ||
                result is null ||
                !ReferenceEquals(viewModel.ActiveDocument, document) ||
                document.Version != version ||
                result.DocumentVersion != version ||
                !string.Equals(result.DocumentId, document.Id, StringComparison.Ordinal))
            {
                return;
            }

            completionItems = result.Items;
            completionDocumentId = result.DocumentId;
            completionDocumentVersion = result.DocumentVersion;
            CompletionList.ItemsSource = result.Items.Select(item => item.DisplayText).ToArray();
            if (completionItems.Count == 0)
            {
                CompletionPopup.IsOpen = false;
                return;
            }

            PositionCompletionPopup();
            CompletionPopup.IsOpen = true;
            SelectCompletionIndex(0);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            if (ReferenceEquals(completionCancellation, cancellation))
                completionCancellation = null;
            cancellation.Dispose();
        }
    }

    private void CommitCompletion()
    {
        CompletionPopup.IsOpen = false;
        if (viewModel?.ActiveDocument is not { } document ||
            completionItems.Count == 0 ||
            CompletionList.SelectedIndex < 0 ||
            CompletionList.SelectedIndex >= completionItems.Count ||
            !string.Equals(completionDocumentId, document.Id, StringComparison.Ordinal) ||
            completionDocumentVersion != document.Version ||
            Editor.Document is not { } textDocument)
        {
            return;
        }

        var item = completionItems[CompletionList.SelectedIndex];
        var caret = item.NewCaretOffset;
        foreach (var change in item.Changes.OrderByDescending(change => change.Start))
        {
            if (change.Start < 0 || change.Length < 0 || change.Start + change.Length > textDocument.TextLength)
                continue;
            textDocument.Replace(change.Start, change.Length, change.NewText);
            if (change.Start < caret)
                caret += change.NewText.Length - change.Length;
        }

        Editor.CaretOffset = Math.Clamp(caret, 0, textDocument.TextLength);
        completionItems = [];
        completionDocumentId = null;
        FocusEditor();
    }

    private void CancelCompletion()
    {
        completionGeneration++;
        completionCancellation?.Cancel();
        completionCancellation?.Dispose();
        completionCancellation = null;
        CompletionPopup.IsOpen = false;
        completionItems = [];
        completionDocumentId = null;
    }

    private void SelectCompletionIndex(int index)
    {
        if (CompletionList.Items.Count == 0)
        {
            CompletionList.SelectedIndex = -1;
            return;
        }

        var next = Math.Clamp(index, 0, CompletionList.Items.Count - 1);
        CompletionList.SelectedIndex = next;
        CompletionList.ScrollIntoView(CompletionList.Items[next]);
    }

    private void PositionCompletionPopup()
    {
        var caret = GetCaretRectInEditor();
        if (caret.IsEmpty)
        {
            CompletionPopup.HorizontalOffset = 12;
            CompletionPopup.VerticalOffset = 24;
            return;
        }

        var width = 0d;
        var height = 0d;
        if (CompletionPopup.Child is FrameworkElement child)
        {
            child.Measure(new Size(336, 220));
            width = child.DesiredSize.Width;
            height = child.DesiredSize.Height;
        }

        var x = caret.Left;
        if (Editor.ActualWidth > 0 && width > 0 && x + width > Editor.ActualWidth)
            x = Math.Max(0, Editor.ActualWidth - width);
        var y = caret.Bottom + 2;
        if (Editor.ActualHeight > 0 && height > 0 && y + height > Editor.ActualHeight)
        {
            var above = caret.Top - height - 2;
            if (above >= 0)
                y = above;
        }

        CompletionPopup.HorizontalOffset = Math.Max(0, x);
        CompletionPopup.VerticalOffset = Math.Max(0, y);
    }

    private async Task RequestSignatureHelpAsync()
    {
        if (viewModel is null || activeDocument is null || !activeDocument.IsScript || activeDocument.IsDetached || viewModel.IsBlocked)
            return;
        CancelHover();
        CancelSignatureHelp();
        var document = activeDocument;
        var version = document.Version;
        var caret = Editor.CaretOffset;
        var cancellation = new CancellationTokenSource();
        signatureCancellation = cancellation;
        try
        {
            var result = await viewModel.GetSignatureHelpAsync(caret, cancellation.Token).ConfigureAwait(true);
            if (cancellation.IsCancellationRequested ||
                result is null ||
                result.Signatures.Count == 0 ||
                !ReferenceEquals(viewModel.ActiveDocument, document) ||
                document.Version != version ||
                Editor.CaretOffset != caret)
            {
                return;
            }

            var signature = result.Signatures[Math.Clamp(result.ActiveSignature, 0, result.Signatures.Count - 1)];
            var active = signature.ActiveParameter >= 0 && signature.ActiveParameter < signature.Parameters.Count
                ? signature.Parameters[signature.ActiveParameter]
                : null;
            var parameterText = active is null
                ? signature.Documentation ?? string.Empty
                : $"parameter {signature.ActiveParameter + 1}: {active.Label} — {active.Documentation ?? string.Empty}";
            var content = string.IsNullOrWhiteSpace(parameterText)
                ? signature.Label
                : signature.Label + Environment.NewLine + parameterText;
            if (signature.RamCost is { } ramCost)
                content += string.Create(CultureInfo.InvariantCulture, $"{Environment.NewLine}RAM: {ramCost:0.##} GB");
            var anchor = GetCaretRectInEditor();
            if (anchor.IsEmpty)
                anchor = new Rect(8, 8, 0, 0);
            languageInfoKind = LanguageInfoKind.Signature;
            ShowLanguageInfo(content, anchor);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            if (ReferenceEquals(signatureCancellation, cancellation))
                signatureCancellation = null;
            cancellation.Dispose();
        }
    }

    private void CancelSignatureHelp()
    {
        signatureCancellation?.Cancel();
        signatureCancellation?.Dispose();
        signatureCancellation = null;
        if (languageInfoKind == LanguageInfoKind.Signature)
            HideLanguageInfo();
    }

    private async Task RequestHoverAsync(int offset, Point mousePosition)
    {
        if (viewModel is null || activeDocument is null || !activeDocument.IsScript || activeDocument.IsDetached || viewModel.IsBlocked)
            return;
        CancelHover();
        CancelSignatureHelp();
        var cancellation = new CancellationTokenSource();
        hoverCancellation = cancellation;
        var document = activeDocument;
        var version = document.Version;
        try
        {
            var result = await viewModel.GetHoverAsync(offset, cancellation.Token).ConfigureAwait(true);
            if (cancellation.IsCancellationRequested ||
                result is null ||
                !ReferenceEquals(viewModel.ActiveDocument, document) ||
                document.Version != version)
            {
                return;
            }

            var content = result.Signature;
            if (!string.IsNullOrWhiteSpace(result.Documentation))
                content += Environment.NewLine + result.Documentation;
            if (result.RamCost is { } ramCost)
                content += string.Create(CultureInfo.InvariantCulture, $"{Environment.NewLine}RAM: {ramCost:0.##} GB");
            languageInfoKind = LanguageInfoKind.Hover;
            ShowLanguageInfo(content, new Rect(mousePosition, new Size(0, 0)));
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            if (ReferenceEquals(hoverCancellation, cancellation))
                hoverCancellation = null;
            cancellation.Dispose();
        }
    }

    private void CancelHover()
    {
        hoverCancellation?.Cancel();
        hoverCancellation?.Dispose();
        hoverCancellation = null;
        if (languageInfoKind == LanguageInfoKind.Hover)
            HideLanguageInfo();
    }

    private void CancelLanguageInfo()
    {
        CancelHover();
        CancelSignatureHelp();
        HideLanguageInfo();
    }

    private void ShowLanguageInfo(string content, Rect anchor)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            HideLanguageInfo();
            return;
        }

        LanguageInfoText.Text = content;
        LanguageInfoBorder.Measure(new Size(LanguageInfoBorder.MaxWidth, double.PositiveInfinity));
        var size = LanguageInfoBorder.DesiredSize;
        var boundsWidth = Editor.ActualWidth > 0 ? Editor.ActualWidth : double.PositiveInfinity;
        var boundsHeight = Editor.ActualHeight > 0 ? Editor.ActualHeight : double.PositiveInfinity;
        var hasLine = anchor.Height > 0;
        var gap = hasLine ? 4 : 12;
        var x = anchor.Right + (hasLine ? 6 : 12);
        if (x + size.Width > boundsWidth)
            x = Math.Max(4, anchor.Left - size.Width - 8);
        var y = anchor.Bottom + gap;
        if (y + size.Height > boundsHeight)
        {
            var above = anchor.Top - size.Height - gap;
            y = above >= 0 ? above : Math.Max(0, boundsHeight - size.Height);
        }

        LanguageInfoPopup.HorizontalOffset = Math.Max(0, x);
        LanguageInfoPopup.VerticalOffset = Math.Max(0, y);
        LanguageInfoPopup.IsOpen = true;
    }

    private void HideLanguageInfo()
    {
        LanguageInfoPopup.IsOpen = false;
        languageInfoKind = LanguageInfoKind.None;
    }

    private Rect GetCaretRectInEditor()
    {
        var caret = Editor.TextArea.Caret.CalculateCaretRectangle();
        var textView = Editor.TextArea.TextView;
        if (caret.IsEmpty || !textView.IsDescendantOf(Editor))
            return Rect.Empty;
        var topLeft = textView.TranslatePoint(
            new Point(caret.Left - textView.ScrollOffset.X, caret.Top - textView.ScrollOffset.Y),
            Editor);
        return new Rect(topLeft, caret.Size);
    }

    private sealed class ThemeHighlightingColorizer(
        IHighlightingDefinition definition,
        Func<string, Brush?> resolveBrush) : HighlightingColorizer(definition)
    {
        protected override void ApplyColorToElement(VisualLineElement element, HighlightingColor color)
        {
            if (color.Name is not null &&
                SyntaxBrushKeys.TryGetValue(color.Name, out var resourceKey) &&
                resolveBrush(resourceKey) is { } brush)
            {
                element.TextRunProperties.SetForegroundBrush(brush);
                return;
            }

            base.ApplyColorToElement(element, color);
        }
    }

    private async Task NavigateToDefinitionAsync()
    {
        if (viewModel is null)
            return;
        try
        {
            await viewModel.NavigateToDefinitionAsync(Editor.CaretOffset).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
