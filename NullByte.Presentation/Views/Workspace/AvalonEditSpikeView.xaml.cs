using System.Windows.Controls;
using ICSharpCode.AvalonEdit.Highlighting;

namespace NullByte.Views.Workspace;

/// <summary>
/// Temporary integration spike for validating AvalonEdit inside the WPF presentation project.
/// This view is not registered in the workspace or exposed to players.
/// </summary>
public partial class AvalonEditSpikeView : UserControl
{
    public AvalonEditSpikeView()
    {
        InitializeComponent();

        Editor.SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("C#");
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
}
