using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using NullByte.Scripting.Language;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using NullByte.Presentation.Interfaces.Enhanced.Editor;

namespace NullByte.Presentation.Interfaces.Enhanced.Views.Editor;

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
    private bool isLoaded;
    private bool viewModelAttached;
    private bool syncing;
    private double expandedPanelHeight;
    private CompletionWindow? completionWindow;
    private CancellationTokenSource? completionCancellation;
    private CancellationTokenSource? signatureCancellation;
    private CancellationTokenSource? hoverCancellation;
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
        Unloaded += OnUnloaded;
        Focusable = true;
        Editor.TextChanged += OnEditorTextChanged;
        Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        Editor.TextArea.TextEntering += OnTextEntering;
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
        isLoaded = true;
        AttachViewModel();
        ApplyTheme();
        SyncActiveDocument();
        FocusEditor();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        isLoaded = false;
        CancelCompletion();
        CancelLanguageInfo();
        DetachActiveDocument();
        DetachViewModel();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        DetachActiveDocument();
        DetachViewModel();
        viewModel = e.NewValue as EditorWorkspaceViewModel;
        AttachViewModel();
        if (viewModel is not null)
            SyncActiveDocument();
    }

    private void AttachViewModel()
    {
        if (!isLoaded || viewModel is null || viewModelAttached)
            return;

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.CaretNavigationRequested += OnCaretNavigationRequested;
        viewModel.OutputLines.CollectionChanged += OnOutputLinesChanged;
        viewModelAttached = true;
    }

    private void DetachViewModel()
    {
        if (!viewModelAttached || viewModel is null)
        {
            viewModelAttached = false;
            return;
        }

        viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        viewModel.CaretNavigationRequested -= OnCaretNavigationRequested;
        viewModel.OutputLines.CollectionChanged -= OnOutputLinesChanged;
        viewModelAttached = false;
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
        CancelCompletionRequest();
        CancelLanguageInfo();
    }

    private void OnTextEntering(object? sender, TextCompositionEventArgs e)
    {
        if (e.Text.Length > 0
            && completionWindow is not null
            && !char.IsLetterOrDigit(e.Text[0])
            && e.Text[0] != '_')
        {
            // Commit the selected item before inserting punctuation, because
            // Roslyn can include the commit character in its text changes.
            if (completionWindow.CompletionList.SelectedItem is ScriptCompletionData selected
                && selected.IncludesCommitCharacter)
            {
                e.Handled = true;
            }

            completionWindow.CompletionList.RequestInsertion(e);
        }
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
        CancelCompletionRequest();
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

        CancelCompletion();
        CancelLanguageInfo();
        DetachActiveDocument();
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

    private void DetachActiveDocument()
    {
        if (activeDocument is null)
            return;

        if (Editor.Document is not null)
        {
            activeDocument.Text = Editor.Text;
            activeDocument.SetCaret(Editor.TextArea.Caret.Line, Editor.TextArea.Caret.Column);
        }

        activeDocument.PropertyChanged -= OnActiveDocumentPropertyChanged;
        activeDocument = null;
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
            Editor.Background = background;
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
        if (completionWindow is not null)
            ConfigureCompletionWindow(completionWindow);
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
        if (e.KeyboardDevice.Modifiers.HasFlag(ModifierKeys.Control)
            && e.Key == Key.Space
            && completionWindow is null)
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

    private async Task RequestCompletionAsync(char? triggerCharacter)
    {
        if (viewModel is null || activeDocument is null || !activeDocument.IsScript || activeDocument.IsDetached || viewModel.IsBlocked)
            return;
        CancelCompletionRequest();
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
                .ConfigureAwait(false);
            if (cancellation.IsCancellationRequested ||
                generation != completionGeneration ||
                result is null)
            {
                return;
            }

            await Dispatcher.InvokeAsync(() =>
            {
                if (cancellation.IsCancellationRequested ||
                    generation != completionGeneration ||
                    !ReferenceEquals(viewModel.ActiveDocument, document) ||
                    !ReferenceEquals(activeDocument, document) ||
                    document.Version != version ||
                    Editor.CaretOffset != caret ||
                    result.DocumentVersion != version ||
                    result.CaretOffset != caret ||
                    !string.Equals(result.DocumentId, document.Id, StringComparison.Ordinal))
                {
                    return;
                }

                ShowCompletionWindow(result);
            });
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

    private void ShowCompletionWindow(ScriptCompletionResult result)
    {
        CloseCompletionWindow();
        if (result.Items.Count == 0 || result.Items[0].Changes.Count == 0)
            return;

        var primaryChange = result.Items[0].Changes[0];
        var startOffset = Math.Clamp(primaryChange.Start, 0, Editor.Document.TextLength);
        var endOffset = Math.Clamp(
            primaryChange.Start + primaryChange.Length,
            startOffset,
            Editor.Document.TextLength);
        var window = new CompletionWindow(Editor.TextArea)
        {
            StartOffset = startOffset,
            EndOffset = endOffset,
        };

        foreach (var item in result.Items)
            window.CompletionList.CompletionData.Add(new ScriptCompletionData(item));

        ConfigureCompletionWindow(window);

        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(completionWindow, window))
                completionWindow = null;
        };

        completionWindow = window;
        window.Show();
    }

    private void ConfigureCompletionWindow(CompletionWindow window)
    {
        window.Background = GetBrush("PanelBackgroundBrush");
        window.Foreground = GetBrush("EditorForegroundBrush");
        window.BorderBrush = GetBrush("EditorBorderBrush");
        window.BorderThickness = new Thickness(1);
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.MinWidth = 240;
        window.MaxWidth = 640;

        var completionList = window.CompletionList;
        completionList.Background = GetBrush("PanelBackgroundBrush");
        completionList.Foreground = GetBrush("EditorForegroundBrush");

        // CompletionList hosts its own ListBox; style it explicitly because the
        // default item template does not inherit the editor theme brushes.
        completionList.ApplyTemplate();
        var listBox = FindVisualChild<ListBox>(completionList);
        if (listBox is null)
            return;

        listBox.Background = GetBrush("PanelBackgroundBrush");
        listBox.Foreground = GetBrush("EditorForegroundBrush");
        listBox.BorderThickness = new Thickness(0);
        ScrollViewer.SetHorizontalScrollBarVisibility(listBox, ScrollBarVisibility.Disabled);

        var itemStyle = new Style(typeof(ListBoxItem))
        {
            BasedOn = TryFindResource(typeof(ListBoxItem)) as Style
                ?? System.Windows.Application.Current?.TryFindResource(typeof(ListBoxItem)) as Style
        };
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, GetBrush("EditorForegroundBrush")));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(5, 2, 8, 2)));
        itemStyle.Triggers.Add(new Trigger
        {
            Property = ListBoxItem.IsMouseOverProperty,
            Value = true,
            Setters = { new Setter(Control.BackgroundProperty, GetBrush("NavigationHoverBrush")) }
        });
        itemStyle.Triggers.Add(new Trigger
        {
            Property = ListBoxItem.IsSelectedProperty,
            Value = true,
            Setters =
            {
                new Setter(Control.BackgroundProperty, GetBrush("EditorSelectionBrush")),
                new Setter(Control.ForegroundProperty, GetBrush("EditorSelectionForegroundBrush"))
            }
        });
        listBox.ItemContainerStyle = itemStyle;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
                return match;

            var descendant = FindVisualChild<T>(child);
            if (descendant is not null)
                return descendant;
        }

        return null;
    }

    private Brush GetBrush(string resourceKey) =>
        TryFindResource(resourceKey) as Brush ?? Brushes.Transparent;

    private void CancelCompletionRequest()
    {
        completionGeneration++;
        completionCancellation?.Cancel();
        completionCancellation?.Dispose();
        completionCancellation = null;
    }

    private void CloseCompletionWindow()
    {
        var window = completionWindow;
        completionWindow = null;
        window?.Close();
    }

    private void CancelCompletion()
    {
        CancelCompletionRequest();
        CloseCompletionWindow();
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

    private sealed class ScriptCompletionData(ScriptCompletionItem item) : ICompletionData
    {
        public ImageSource Image => null!;

        public string Text => item.DisplayText;

        public object Content => item.DisplayText;

        public object Description => item.Detail ?? item.Documentation ?? null!;

        public double Priority => 0;

        public bool IncludesCommitCharacter => item.IncludesCommitCharacter;

        public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
        {
            var document = textArea.Document;
            if (item.Changes.Count == 0)
            {
                document.Replace(completionSegment, Text);
                return;
            }

            var primary = item.Changes[0];
            var filterDelta = completionSegment.Length - primary.Length;
            var additionalChanges = item.Changes.Skip(1).ToArray();
            var edits = additionalChanges
                .Select(change => (
                    Offset: change.Start >= primary.Start + primary.Length
                        ? change.Start + filterDelta
                        : change.Start,
                    change.Length,
                    change.NewText))
                .Append((Offset: completionSegment.Offset, Length: completionSegment.Length, NewText: primary.NewText))
                .OrderByDescending(change => change.Offset)
                .ToArray();

            using (document.RunUpdate())
            {
                foreach (var edit in edits)
                {
                    if (edit.Offset < 0 || edit.Length < 0 || edit.Offset + edit.Length > document.TextLength)
                        continue;

                    document.Replace(edit.Offset, edit.Length, edit.NewText);
                }
            }

            var caretOffset = item.NewCaretOffset;
            foreach (var additional in additionalChanges)
            {
                var isBeforePrimary = additional.Start < primary.Start;
                var isBeforeCaretAfterPrimary = additional.Start >= primary.Start + primary.Length
                    && additional.Start < item.NewCaretOffset;
                if (isBeforePrimary || isBeforeCaretAfterPrimary)
                    caretOffset += additional.NewText.Length - additional.Length;
            }

            textArea.Caret.Offset = Math.Clamp(caretOffset, 0, document.TextLength);
        }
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
