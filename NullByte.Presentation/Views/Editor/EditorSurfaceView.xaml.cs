using ControlzEx.Theming;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using NullByte.Core.Scripting;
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
    private EditorDocumentViewModel? observedDocument;
    private bool isSwitchingDocument;
    private CompletionWindow? completionWindow;
    private CancellationTokenSource? completionRequestCancellation;
    private CancellationTokenSource? languageIntelligenceCancellation;
    private ToolTip? languageToolTip;

    public EditorSurfaceView()
    {
        InitializeComponent();

        Editor.Options.HighlightCurrentLine = true;
        Editor.TextChanged += OnEditorTextChanged;
        Editor.TextArea.TextEntering += OnEditorTextEntering;
        Editor.TextArea.TextEntered += OnEditorTextEntered;
        Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        Editor.TextArea.TextView.MouseHover += OnEditorMouseHover;
        Editor.TextArea.TextView.MouseHoverStopped += OnEditorMouseHoverStopped;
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
        CancelCompletionRequest();
        CloseCompletionWindow();
        CancelLanguageIntelligenceRequest();
        ThemeManager.Current.ThemeChanged -= OnThemeChanged;
        DetachCurrentDocument();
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
        CancelCompletionRequest();
        CloseCompletionWindow();
        CancelLanguageIntelligenceRequest();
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
        CancelCompletionRequest();
        CloseCompletionWindow();
        CancelLanguageIntelligenceRequest();
        var next = observedViewModel?.ActiveDocument;
        if (!ReferenceEquals(next, observedDocument))
        {
            DetachCurrentDocument();
            observedDocument = next;
            if (IsLoaded && observedDocument is not null)
                observedDocument.PropertyChanged += OnCurrentDocumentPropertyChanged;
        }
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

    private void DetachCurrentDocument()
    {
        if (observedDocument is not null)
            observedDocument.PropertyChanged -= OnCurrentDocumentPropertyChanged;
        observedDocument = null;
    }

    private void OnCurrentDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not EditorDocumentViewModel document
            || !ReferenceEquals(document, currentDocument))
        {
            return;
        }

        if (e.PropertyName == nameof(EditorDocumentViewModel.Text))
            SyncActiveDocumentTextFromViewModel(document);
        else if (e.PropertyName == nameof(EditorDocumentViewModel.LanguageName)
            || e.PropertyName == nameof(EditorDocumentViewModel.IsScript))
            ApplySyntax(document);
    }

    private void SyncActiveDocumentTextFromViewModel(EditorDocumentViewModel document)
    {
        var editorDocument = Editor.Document;
        if (editorDocument is null
            || string.Equals(editorDocument.Text, document.Text, StringComparison.Ordinal))
        {
            return;
        }

        CancelCompletionRequest();
        CloseCompletionWindow();
        CancelLanguageIntelligenceRequest();
        isSwitchingDocument = true;
        try
        {
            // An external change reloads the active tab's buffer without a tab switch.
            editorDocument.Text = document.Text;
            editorDocument.UndoStack.ClearAll();
        }
        finally
        {
            isSwitchingDocument = false;
        }

        Editor.CaretOffset = Math.Clamp(Editor.CaretOffset, 0, editorDocument.TextLength);
        UpdateUndoState();
        UpdateCaret(document);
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

        CancelCompletionRequest();
        CancelLanguageIntelligenceRequest();
        var text = Editor.Text;
        if (!string.Equals(currentDocument.Text, text, StringComparison.Ordinal))
            currentDocument.Text = text;

        UpdateUndoState();
        UpdateCaret(currentDocument);
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        if (!isSwitchingDocument && currentDocument is not null)
        {
            CancelCompletionRequest();
            CancelLanguageIntelligenceRequest();
            UpdateCaret(currentDocument);
        }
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
        if (e.Key == Key.F12 && currentDocument?.IsScript == true)
        {
            e.Handled = true;
            _ = NavigateToDefinitionAsync();
            return;
        }

        if (e.Key == Key.Space
            && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)
            && currentDocument?.IsScript == true
            && completionWindow is null)
        {
            e.Handled = true;
            _ = RequestCompletionAsync(ScriptCompletionTriggerKind.Invoke, null);
            return;
        }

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

    private void OnEditorTextEntering(object? sender, TextCompositionEventArgs e)
    {
        if (e.Text.Length > 0
            && completionWindow is not null
            && !char.IsLetterOrDigit(e.Text[0])
            && e.Text[0] != '_')
        {
            // Let AvalonEdit commit the selected item before inserting punctuation.
            // Roslyn can include a commit character in the returned text changes.
            if (completionWindow.CompletionList.SelectedItem is ScriptCompletionData selected
                && selected.IncludesCommitCharacter)
            {
                e.Handled = true;
            }

            completionWindow.CompletionList.RequestInsertion(e);
        }
    }

    private void OnEditorTextEntered(object? sender, TextCompositionEventArgs e)
    {
        if (e.Text == "." && currentDocument?.IsScript == true)
            _ = RequestCompletionAsync(ScriptCompletionTriggerKind.Insertion, '.');
        else if ((e.Text is "(" or ",") && currentDocument?.IsScript == true)
            _ = RequestSignatureHelpAsync();
    }

    private void OnEditorMouseHover(object? sender, System.Windows.Input.MouseEventArgs e)
    {
        if (currentDocument?.IsScript != true)
            return;
        var position = Editor.GetPositionFromPoint(e.GetPosition(Editor));
        if (position is null)
            return;
        _ = RequestHoverAsync(Editor.Document.GetOffset(position.Value.Location));
    }

    private void OnEditorMouseHoverStopped(object? sender, System.Windows.Input.MouseEventArgs e) =>
        CancelLanguageIntelligenceRequest();

    private async Task RequestHoverAsync(int offset)
    {
        var viewModel = observedViewModel;
        var document = currentDocument;
        if (viewModel is null || document is null || !document.IsScript)
            return;
        CancelLanguageIntelligenceRequest();
        var cancellation = new CancellationTokenSource();
        languageIntelligenceCancellation = cancellation;
        var version = document.TextVersion;
        try
        {
            var result = await viewModel.GetHoverAsync(document, offset, cancellation.Token).ConfigureAwait(false);
            if (cancellation.IsCancellationRequested || result is null)
                return;
            await Dispatcher.InvokeAsync(() =>
            {
                if (!cancellation.IsCancellationRequested
                    && ReferenceEquals(currentDocument, document)
                    && document.TextVersion == version)
                {
                    var details = result.Documentation;
                    var ram = result.RamCost is { } cost ? $"\nRAM: {cost:0.##} GB" : string.Empty;
                    ShowLanguageToolTip(result.Signature + (string.IsNullOrWhiteSpace(details) ? string.Empty : "\n" + details) + ram);
                }
            });
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceWarning("Script Quick Info request failed: {0}", exception);
        }
        finally
        {
            if (ReferenceEquals(languageIntelligenceCancellation, cancellation))
                languageIntelligenceCancellation = null;
            cancellation.Dispose();
        }
    }

    private async Task RequestSignatureHelpAsync()
    {
        var viewModel = observedViewModel;
        var document = currentDocument;
        if (viewModel is null || document is null || !document.IsScript)
            return;
        CancelLanguageIntelligenceRequest();
        var cancellation = new CancellationTokenSource();
        languageIntelligenceCancellation = cancellation;
        var version = document.TextVersion;
        var caret = Editor.CaretOffset;
        try
        {
            var result = await viewModel.GetSignatureHelpAsync(document, caret, cancellation.Token).ConfigureAwait(false);
            if (cancellation.IsCancellationRequested || result is null)
                return;
            await Dispatcher.InvokeAsync(() =>
            {
                if (cancellation.IsCancellationRequested
                    || !ReferenceEquals(currentDocument, document)
                    || document.TextVersion != version
                    || Editor.CaretOffset != caret)
                    return;
                var text = string.Join("\n\n", result.Signatures.Select((signature, index) =>
                {
                    var marker = index == result.ActiveSignature ? "▶ " : "  ";
                    var active = signature.Parameters.ElementAtOrDefault(signature.ActiveParameter);
                    var parameter = active is null ? string.Empty : $"\nParameter: {active.Label}";
                    var documentation = string.IsNullOrWhiteSpace(signature.Documentation)
                        ? string.Empty : "\n" + signature.Documentation;
                    var ram = signature.RamCost is { } cost ? $"\nRAM: {cost:0.##} GB" : string.Empty;
                    return marker + signature.Label + parameter + documentation + ram;
                }));
                ShowLanguageToolTip(text);
            });
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceWarning("Script signature-help request failed: {0}", exception);
        }
        finally
        {
            if (ReferenceEquals(languageIntelligenceCancellation, cancellation))
                languageIntelligenceCancellation = null;
            cancellation.Dispose();
        }
    }

    private async Task NavigateToDefinitionAsync()
    {
        var viewModel = observedViewModel;
        var document = currentDocument;
        if (viewModel is null || document is null || !document.IsScript)
            return;
        var version = document.TextVersion;
        var caret = Editor.CaretOffset;
        try
        {
            var result = await viewModel.GetDefinitionAsync(document, caret);
            if (result is null || !ReferenceEquals(currentDocument, document)
                || document.TextVersion != version || Editor.CaretOffset != caret)
                return;
            if (result.File is null)
            {
                OnGotoLineRequested(result.Line, result.Column);
                return;
            }
            if (await viewModel.OpenFileAsync("/" + result.File.TrimStart('/'), targetServerId: document.OriginServerGuid))
                OnGotoLineRequested(result.Line, result.Column);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceWarning("Go to definition failed: {0}", exception);
        }
    }

    private void ShowLanguageToolTip(string content)
    {
        HideLanguageToolTip();
        if (string.IsNullOrWhiteSpace(content))
            return;
        languageToolTip = new ToolTip
        {
            Content = content,
            PlacementTarget = Editor,
            Placement = PlacementMode.Mouse,
            StaysOpen = true,
            IsOpen = true,
            MaxWidth = 560,
        };
    }

    private void HideLanguageToolTip()
    {
        if (languageToolTip is null)
            return;
        languageToolTip.IsOpen = false;
        languageToolTip = null;
    }

    private void CancelLanguageIntelligenceRequest()
    {
        var cancellation = Interlocked.Exchange(ref languageIntelligenceCancellation, null);
        if (cancellation is not null)
        {
            try { cancellation.Cancel(); }
            catch (ObjectDisposedException) { }
        }
        HideLanguageToolTip();
    }

    private async Task RequestCompletionAsync(
        ScriptCompletionTriggerKind triggerKind,
        char? triggerCharacter)
    {
        var viewModel = observedViewModel;
        var document = currentDocument;
        if (viewModel is null || document is null || !document.IsScript)
            return;

        CancelCompletionRequest();
        var cancellation = new CancellationTokenSource();
        completionRequestCancellation = cancellation;
        var documentId = document.LanguageDocumentId;
        var documentVersion = document.TextVersion;
        var caretOffset = Editor.CaretOffset;

        try
        {
            var result = await viewModel.GetCompletionsAsync(
                document,
                caretOffset,
                triggerKind,
                triggerCharacter,
                cancellation.Token).ConfigureAwait(false);

            if (cancellation.IsCancellationRequested)
                return;

            await Dispatcher.InvokeAsync(() =>
            {
                if (cancellation.IsCancellationRequested
                    || !ReferenceEquals(currentDocument, document)
                    || !viewModel.IsCompletionContextCurrent(document)
                    || document.LanguageDocumentId != documentId
                    || document.TextVersion != documentVersion
                    || Editor.CaretOffset != caretOffset
                    || result.DocumentId != documentId
                    || result.DocumentVersion != documentVersion
                    || result.CaretOffset != caretOffset)
                {
                    return;
                }

                ShowCompletionWindow(result);
            });
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceWarning("Script completion request failed: {0}", exception);
        }
        finally
        {
            if (ReferenceEquals(completionRequestCancellation, cancellation))
                completionRequestCancellation = null;
            cancellation.Dispose();
        }
    }

    private void ShowCompletionWindow(ScriptCompletionResult result)
    {
        CloseCompletionWindow();
        if (result.Items.Count == 0)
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

        // CompletionList hosts its own ListBox. Style that control explicitly because
        // AvalonEdit's default item template does not inherit the window's theme brushes.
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
            BasedOn = Application.Current.TryFindResource(typeof(ListBoxItem)) as Style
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

    private void CancelCompletionRequest()
    {
        var cancellation = Interlocked.Exchange(ref completionRequestCancellation, null);
        if (cancellation is null)
            return;

        try
        {
            cancellation.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The request completed between the exchange and cancellation.
        }
    }

    private void CloseCompletionWindow()
    {
        var window = completionWindow;
        completionWindow = null;
        window?.Close();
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
                    Length: change.Length,
                    NewText: change.NewText))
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

    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e) => ApplyEditorTheme();

    private void ApplyEditorTheme()
    {
        Editor.TextArea.SelectionBrush = GetBrush("EditorSelectionBrush");
        Editor.TextArea.SelectionForeground = GetBrush("EditorSelectionForegroundBrush");
        Editor.TextArea.Caret.CaretBrush = GetBrush("EditorCaretBrush");
        Editor.TextArea.TextView.CurrentLineBackground = GetBrush("EditorCurrentLineBrush");
        Editor.TextArea.TextView.CurrentLineBorder = new Pen(GetBrush("EditorCurrentLineBrush"), 1);
        Editor.TextArea.TextView.Redraw();
        if (completionWindow is not null)
            ConfigureCompletionWindow(completionWindow);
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
