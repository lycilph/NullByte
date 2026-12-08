using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ControlzEx.Theming;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;

namespace NullByte.Views.Workspace;

/// <summary>
/// AvalonEdit-based text editor surface. File persistence is handled by application services,
/// not by this view.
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

    public EditorView()
    {
        InitializeComponent();

        var csharpHighlighting = HighlightingManager.Instance.GetDefinition("C#");
        Editor.SyntaxHighlighting = csharpHighlighting;
        if (csharpHighlighting is not null)
            Editor.TextArea.TextView.LineTransformers.Add(new ThemeHighlightingColorizer(csharpHighlighting));

        Editor.Options.HighlightCurrentLine = true;
        Editor.Text = """
            // NullByte editor
            // C# syntax highlighting is enabled; other text formats remain editable.

            public static class Example
            {
                public static void Run()
                {
                    var message = "Hello, NullByte";
                    System.Console.WriteLine(message);
                }
            }
            """;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.Current.ThemeChanged += OnThemeChanged;
        ApplyEditorTheme();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.Current.ThemeChanged -= OnThemeChanged;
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
