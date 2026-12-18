using System.Diagnostics;
using System.IO;

namespace NullByte.Presentation.Services;

/// <summary>
/// Asks the VS Code extension to connect and open the game's virtual workspace.
/// </summary>
public sealed class VsCodeLauncher : IVsCodeLauncher
{
    public void Launch()
    {
        if (!IsCodeAvailable())
        {
            throw new InvalidOperationException(
                "VS Code was not found on PATH. Install VS Code and add it to PATH before launching the editor.");
        }

        // code is a .cmd shim on Windows, so it needs cmd.exe when shell execution is disabled.
        var startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = BuildArguments(),
            UseShellExecute = false,
            CreateNoWindow = true
        };

        Process.Start(startInfo);
    }

    internal static string BuildArguments() =>
        "/d /c code --open-url \"vscode://nullbyte.nullbyte-vscode/launch\"";

    private static bool IsCodeAvailable()
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
            return false;

        foreach (var entry in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var directory = entry.Trim('"');
            if (!Directory.Exists(directory))
                continue;

            if (File.Exists(Path.Combine(directory, "code.cmd")) ||
                File.Exists(Path.Combine(directory, "code.exe")))
            {
                return true;
            }
        }

        return false;
    }
}
