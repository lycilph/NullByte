using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Schema;

namespace NullByte.Presentation.Shared.Controls;

public partial class ContentEditorOverlay : UserControl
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

    private ContentEditorHostViewModel? viewModel;
    private ContentEditorWorkspaceViewModel? workspaceViewModel;
    private ContentJsonEditorViewModel? jsonEditorViewModel;
    private CompletionWindow? completionWindow;
    private bool syncingJson;

    public ContentEditorOverlay()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
        IsVisibleChanged += OnIsVisibleChanged;
        Focusable = true;
        JsonTextEditor.TextChanged += OnJsonTextChanged;
        JsonTextEditor.TextArea.TextEntered += OnJsonTextEntered;
        JsonTextEditor.PreviewKeyDown += OnJsonPreviewKeyDown;
        ConfigureJsonEditor();
    }

    public event EventHandler? Dismissed;

    public void FocusEditor()
    {
        if (viewModel?.IsOpen != true || !IsLoaded)
            return;
        if (workspaceViewModel?.IsUnlockGraphVisible == true)
            UnlockGraphPanel.FocusSearch();
        else if (workspaceViewModel?.IsJsonMode == true && JsonTextEditor.Visibility == Visibility.Visible)
            FocusJsonTextArea();
        else if (workspaceViewModel?.IsGraphView == true)
            GraphCanvas.FocusSearch();
        else
            FocusSearchBox();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(DataContext as ContentEditorHostViewModel);
        ApplyState(raiseDismissed: false);
        ApplyJsonTheme();
        if (viewModel?.IsOpen == true)
            FocusEditor();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(null);
        CloseCompletionWindow();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        AttachViewModel(e.NewValue as ContentEditorHostViewModel);
        ApplyState(raiseDismissed: false);
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            ApplyJsonTheme();
            if (viewModel?.IsOpen == true)
                FocusEditor();
        }
        else
        {
            CloseCompletionWindow();
        }
    }

    private void AttachViewModel(ContentEditorHostViewModel? next)
    {
        if (viewModel is not null)
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        viewModel = next;

        if (viewModel is not null)
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
        AttachWorkspace(viewModel?.Editor);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ContentEditorHostViewModel.IsOpen):
                if (Dispatcher.CheckAccess())
                    ApplyState(raiseDismissed: true);
                else
                    Dispatcher.BeginInvoke(() => ApplyState(raiseDismissed: true));
                break;
            case nameof(ContentEditorHostViewModel.Editor):
                AttachWorkspace(viewModel?.Editor);
                break;
        }
    }

    private void AttachWorkspace(ContentEditorWorkspaceViewModel? next)
    {
        if (workspaceViewModel is not null)
            workspaceViewModel.PropertyChanged -= OnWorkspacePropertyChanged;

        workspaceViewModel = next;
        if (workspaceViewModel is not null)
            workspaceViewModel.PropertyChanged += OnWorkspacePropertyChanged;
        AttachJsonEditor(workspaceViewModel?.JsonEditor);
    }

    private void OnWorkspacePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ContentEditorWorkspaceViewModel.JsonEditor))
        {
            AttachJsonEditor(workspaceViewModel?.JsonEditor);
            return;
        }

        if (e.PropertyName == nameof(ContentEditorWorkspaceViewModel.IsUnlockGraphVisible) &&
            workspaceViewModel?.IsUnlockGraphVisible == true && IsLoaded)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => UnlockGraphPanel.FocusSearch());
            return;
        }

        if (e.PropertyName == nameof(ContentEditorWorkspaceViewModel.IsJsonMode))
        {
            CloseCompletionWindow();
            ApplyJsonTheme();
            if (workspaceViewModel?.IsJsonMode == true)
            {
                SyncJsonEditorTextFromViewModel();
                if (IsLoaded)
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                    {
                        if (workspaceViewModel?.IsJsonMode == true && jsonEditorViewModel is not null)
                            FocusJsonTextArea();
                    });
                }
            }
        }
    }

    private void AttachJsonEditor(ContentJsonEditorViewModel? next)
    {
        if (jsonEditorViewModel is not null)
            jsonEditorViewModel.PropertyChanged -= OnJsonEditorPropertyChanged;

        jsonEditorViewModel = next;
        if (jsonEditorViewModel is not null)
            jsonEditorViewModel.PropertyChanged += OnJsonEditorPropertyChanged;
        SyncJsonEditorTextFromViewModel();
        JsonTextEditor.IsReadOnly = false;
    }

    private void OnJsonEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ContentJsonEditorViewModel.Text))
        {
            if (Dispatcher.CheckAccess())
                SyncJsonEditorTextFromViewModel();
            else
                Dispatcher.BeginInvoke(SyncJsonEditorTextFromViewModel);
        }
    }

    private void SyncJsonEditorTextFromViewModel()
    {
        var next = jsonEditorViewModel?.Text ?? string.Empty;
        if (string.Equals(JsonTextEditor.Text, next, StringComparison.Ordinal))
            return;

        var caret = JsonTextEditor.CaretOffset;
        syncingJson = true;
        try
        {
            JsonTextEditor.Text = next;
            JsonTextEditor.CaretOffset = Math.Clamp(caret, 0, JsonTextEditor.Text.Length);
        }
        finally
        {
            syncingJson = false;
        }
    }

    private void OnJsonTextChanged(object? sender, EventArgs e)
    {
        if (syncingJson || jsonEditorViewModel is null)
            return;
        if (string.Equals(jsonEditorViewModel.Text, JsonTextEditor.Text, StringComparison.Ordinal))
            return;
        jsonEditorViewModel.Text = JsonTextEditor.Text;
    }

    private void OnJsonPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control)
        {
            ShowJsonCompletion();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CloseCompletionWindow();
        }
    }

    private void OnJsonTextEntered(object sender, TextCompositionEventArgs e)
    {
        if (jsonEditorViewModel is null || syncingJson)
            return;
        if (e.Text is "\"" or ":")
            ShowJsonCompletion();
        else if (e.Text is "," or "}" or "]" or "\n" or "\r")
            CloseCompletionWindow();
    }

    private void OnJsonSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            JsonSearchBox.Text = string.Empty;
            e.Handled = true;
            return;
        }
        if (e.Key != Key.Enter)
            return;
        FindNextJson();
        e.Handled = true;
    }

    private void OnClearableSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || sender is not TextBox box)
            return;
        box.Text = string.Empty;
        e.Handled = true;
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: TextBox box })
            return;
        box.Text = string.Empty;
        box.Focus();
        e.Handled = true;
    }

    private void OnFindJsonClick(object sender, RoutedEventArgs e) => FindNextJson();

    private void FindNextJson()
    {
        var needle = JsonSearchBox.Text;
        if (string.IsNullOrEmpty(needle))
            return;

        var source = JsonTextEditor.Text;
        var start = JsonTextEditor.SelectionLength > 0
            ? JsonTextEditor.SelectionStart + JsonTextEditor.SelectionLength
            : JsonTextEditor.CaretOffset;
        var index = start < source.Length
            ? source.IndexOf(needle, start, StringComparison.Ordinal)
            : -1;
        if (index < 0)
            index = source.IndexOf(needle, StringComparison.Ordinal);
        if (index < 0)
            return;

        JsonTextEditor.Select(index, needle.Length);
        JsonTextEditor.ScrollToLine(JsonTextEditor.Document.GetLineByOffset(index).LineNumber);
        FocusJsonTextArea();
    }

    private void ShowJsonCompletion()
    {
        if (workspaceViewModel?.IsJsonMode != true || jsonEditorViewModel is null)
            return;

        CloseCompletionWindow();
        var suggestions = jsonEditorViewModel.GetCompletions(JsonTextEditor.CaretOffset);
        if (suggestions.Count == 0)
            return;

        var first = suggestions[0];
        var start = Math.Clamp(first.ReplacementStart, 0, JsonTextEditor.Document.TextLength);
        var end = Math.Clamp(
            first.ReplacementStart + first.ReplacementLength,
            start,
            JsonTextEditor.Document.TextLength);
        var window = new CompletionWindow(JsonTextEditor.TextArea)
        {
            StartOffset = start,
            EndOffset = end
        };
        foreach (var suggestion in suggestions)
            window.CompletionList.CompletionData.Add(new JsonCompletionData(suggestion));
        ConfigureCompletionWindow(window);
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(completionWindow, window))
                completionWindow = null;
        };
        completionWindow = window;
        window.Show();
    }

    private void CloseCompletionWindow()
    {
        var window = completionWindow;
        completionWindow = null;
        window?.Close();
    }

    private void ConfigureCompletionWindow(CompletionWindow window)
    {
        var background = ResolveBrush("PanelBackgroundBrush", "WindowBackgroundBrush");
        var foreground = ResolveBrush("EditorForegroundBrush", "PrimaryTextBrush");
        window.Background = background;
        window.Foreground = foreground;
        window.BorderBrush = ResolveBrush("PanelBorderBrush", "PanelBorderBrush");
        window.BorderThickness = new Thickness(1);
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.MinWidth = 240;
        window.MaxWidth = 640;

        var completionList = window.CompletionList;
        completionList.Background = background;
        completionList.Foreground = foreground;
        completionList.ApplyTemplate();
        var listBox = FindVisualChild<ListBox>(completionList);
        if (listBox is null)
            return;
        listBox.Background = background;
        listBox.Foreground = foreground;
        listBox.BorderThickness = new Thickness(0);
        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(5, 2, 8, 2)));
        itemStyle.Triggers.Add(new Trigger
        {
            Property = ListBoxItem.IsMouseOverProperty,
            Value = true,
            Setters = { new Setter(Control.BackgroundProperty, ResolveBrush("NavigationHoverBrush", "NavigationHoverBrush")) }
        });
        itemStyle.Triggers.Add(new Trigger
        {
            Property = ListBoxItem.IsSelectedProperty,
            Value = true,
            Setters =
            {
                new Setter(Control.BackgroundProperty, ResolveBrush("AccentBrush", "AccentBrush")),
                new Setter(Control.ForegroundProperty, ResolveBrush("AccentForegroundBrush", "WindowBackgroundBrush"))
            }
        });
        listBox.ItemContainerStyle = itemStyle;
    }

    private void ConfigureJsonEditor()
    {
        JsonTextEditor.IsReadOnly = false;
        JsonTextEditor.Options.HighlightCurrentLine = true;
        JsonTextEditor.Options.ConvertTabsToSpaces = true;
        JsonTextEditor.Options.IndentationSize = 2;
        JsonTextEditor.Options.EnableHyperlinks = false;
        JsonTextEditor.Options.EnableEmailHyperlinks = false;
    }

    private void ApplyJsonTheme()
    {
        var background = ResolveBrush("EditorBackgroundBrush", "WindowBackgroundBrush");
        var foreground = ResolveBrush("EditorForegroundBrush", "PrimaryTextBrush");
        JsonTextEditor.Background = background;
        JsonTextEditor.Foreground = foreground;
        JsonTextEditor.LineNumbersForeground = ResolveBrush("EditorLineNumberBrush", "SecondaryTextBrush");
        JsonTextEditor.TextArea.SelectionBrush = ResolveBrush("EditorSelectionBrush", "AccentBrush");
        JsonTextEditor.TextArea.SelectionForeground = ResolveBrush("EditorSelectionForegroundBrush", "PrimaryTextBrush");
        JsonTextEditor.TextArea.Caret.CaretBrush = ResolveBrush("EditorCaretBrush", "AccentBrush");
        var currentLine = ResolveBrush("EditorCurrentLineBrush", "NavigationHoverBrush");
        JsonTextEditor.TextArea.TextView.CurrentLineBackground = currentLine;
        JsonTextEditor.TextArea.TextView.CurrentLineBorder = new Pen(
            ResolveBrush("EditorCurrentLineBrush", "PanelBorderBrush"),
            1);
        var definition = HighlightingManager.Instance.GetDefinition("Json");
        JsonTextEditor.SyntaxHighlighting = definition;
        JsonTextEditor.TextArea.TextView.LineTransformers.Clear();
        if (definition is not null)
        {
            JsonTextEditor.TextArea.TextView.LineTransformers.Add(
                new ContentJsonHighlightingColorizer(definition, ResolveSyntaxBrush));
        }
        JsonTextEditor.TextArea.TextView.Redraw();
    }

    private Brush ResolveSyntaxBrush(string colorName)
    {
        if (SyntaxBrushKeys.TryGetValue(colorName, out var editorKey) &&
            TryFindResource(editorKey) is Brush editorBrush)
        {
            return editorBrush;
        }

        return colorName switch
        {
            "Comment" => ResolveBrush("SecondaryTextBrush", "SecondaryTextBrush"),
            "String" or "Char" or "CData" => ResolveBrush("WarningBrush", "WarningBrush"),
            "Number" or "Digits" or "Entity" or "Value" or "Bool" => ResolveBrush("WarningBrush", "WarningBrush"),
            "Keywords" or "Keyword" or "Visibility" or "Types" or "Type" or "Namespace" => ResolveBrush("AccentBrush", "AccentBrush"),
            _ => ResolveBrush("PrimaryTextBrush", "PrimaryTextBrush")
        };
    }

    private Brush ResolveBrush(string preferredKey, string fallbackKey) =>
        TryFindResource(preferredKey) as Brush
        ?? TryFindResource(fallbackKey) as Brush
        ?? Brushes.Transparent;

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

    private void ApplyState(bool raiseDismissed)
    {
        var wasVisible = Visibility == Visibility.Visible;
        var isOpen = viewModel?.IsOpen == true;
        Visibility = isOpen ? Visibility.Visible : Visibility.Collapsed;

        if (isOpen)
        {
            if (IsLoaded)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                {
                    if (viewModel?.IsOpen == true)
                        FocusEditor();
                });
            }
            return;
        }

        if (wasVisible && raiseDismissed)
            Dismissed?.Invoke(this, EventArgs.Empty);
    }

    private void FocusSearchBox()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void FocusJsonTextArea()
    {
        JsonTextEditor.IsEnabled = true;
        JsonTextEditor.IsReadOnly = false;
        JsonTextEditor.TextArea.Focus();
        Keyboard.Focus(JsonTextEditor.TextArea);
    }

    private sealed class JsonCompletionData(ContentCompletionSuggestion suggestion) : ICompletionData
    {
        public ImageSource Image => null!;

        public string Text => suggestion.Text;

        public object Content => suggestion.Text;

        public object Description => suggestion.Description;

        public double Priority => 0;

        public void Complete(ICSharpCode.AvalonEdit.Editing.TextArea textArea, ICSharpCode.AvalonEdit.Document.ISegment completionSegment, EventArgs insertionRequestEventArgs)
        {
            var document = textArea.Document;
            document.Replace(completionSegment, Text);
            textArea.Caret.Offset = Math.Clamp(completionSegment.Offset + Text.Length, 0, document.TextLength);
        }
    }

    private sealed class ContentJsonHighlightingColorizer(
        IHighlightingDefinition definition,
        Func<string, Brush> resolveBrush) : HighlightingColorizer(definition)
    {
        protected override void ApplyColorToElement(VisualLineElement element, HighlightingColor color)
        {
            if (color.Name is not null)
            {
                element.TextRunProperties.SetForegroundBrush(resolveBrush(color.Name));
                return;
            }
            base.ApplyColorToElement(element, color);
        }
    }
}
