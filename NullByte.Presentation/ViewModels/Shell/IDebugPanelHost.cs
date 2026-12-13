namespace NullByte.ViewModels.Shell;

/// <summary>
/// Marker for shell pages that may host the shell-level debug panel toggle
/// (the Workspace and the builtin Editor). The shell keeps the panel disabled
/// and hidden on every other page (Startup, Settings).
/// </summary>
public interface IDebugPanelHost
{
}
