namespace NullByte.Presentation.Services;

/// <summary>
/// Opens the game's virtual workspace in VS Code.
/// </summary>
public interface IVsCodeLauncher
{
    /// <summary>
    /// Launches a new VS Code window on the NullByte workspace.
    /// </summary>
    void Launch();
}
