using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ControlzEx.Theming;
using ICSharpCode.AvalonEdit.Highlighting;
using NullByte.Services;

namespace NullByte.Views.Workspace;

/// <summary>
/// Temporary integration spike for validating AvalonEdit inside the WPF presentation project.
/// This view is not registered in the workspace or exposed to players.
/// </summary>
public partial class AvalonEditSpikeView : UserControl
{
    private static readonly IReadOnlyDictionary<string, string> SyntaxBrushKeys =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Comment"] = "EditorCommentBrush",
            ["String"] = "EditorStringBrush",
            ["Char"] = "EditorStringBrush",
            ["Keywords"] = "EditorKeywordBrush",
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

    private readonly IHighlightingDefinition? csharpHighlighting;

    public AvalonEditSpikeView()
    {
        InitializeComponent();

        csharpHighlighting = HighlightingManager.Instance.GetDefinition("C#");
        Editor.SyntaxHighlighting = csharpHighlighting;
        Editor.Options.HighlightCurrentLine = true;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;

        Editor.Text = """
            // AvalonEdit integration spike
            using System;

            public static class Example
            {
                public static void Run()
                {
                    var message = "Hello, NullByte";
                    Console.WriteLine(message);
                }
            }
            """;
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
        ApplyEditorBrushes();

        var themeName = Application.Current.TryFindResource("EditorSyntaxTheme") as string;
        var isLightTheme = string.Equals(themeName, "Light", StringComparison.OrdinalIgnoreCase);
        ApplySyntaxColors(isLightTheme);

        if (csharpHighlighting is not null)
            Editor.SyntaxHighlighting = csharpHighlighting;

        Editor.TextArea.TextView.Redraw();
    }

    private void ApplyEditorBrushes()
    {
        Editor.TextArea.SelectionBrush = GetBrush("EditorSelectionBrush");
        Editor.TextArea.SelectionForeground = GetBrush("EditorSelectionForegroundBrush");
        Editor.TextArea.Caret.CaretBrush = GetBrush("EditorCaretBrush");
        Editor.TextArea.TextView.CurrentLineBackground = GetBrush("EditorCurrentLineBrush");
        Editor.TextArea.TextView.CurrentLineBorder = new Pen(GetBrush("EditorCurrentLineBrush"), 1);
    }

    private void ApplySyntaxColors(bool isLightTheme)
    {
        if (csharpHighlighting is null)
            return;

        foreach (var color in csharpHighlighting.NamedHighlightingColors)
        {
            if (!SyntaxBrushKeys.TryGetValue(color.Name, out var resourceKey))
                continue;

            var brush = GetBrush(resourceKey);
            color.Foreground = new ICSharpCode.AvalonEdit.Highlighting.SimpleHighlightingBrush(brush.Color);
        }
    }

    private SolidColorBrush GetBrush(string resourceKey) =>
        (SolidColorBrush)Application.Current.FindResource(resourceKey);
}
