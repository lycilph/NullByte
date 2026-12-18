namespace NullByte.ContentEditor.Services.Navigation;

/// <summary>Tracks the active editor surface without depending on WPF.</summary>
public sealed class NavigationService : INavigationService
{
    private static readonly HashSet<string> KnownSurfaces = new(StringComparer.Ordinal)
    {
        "Workspace", "Graph", "Wizards", "Overview", "Publish"
    };

    public string CurrentSurface { get; private set; } = "Workspace";

    public event EventHandler<string>? SurfaceChanged;

    public void Navigate(string surface)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surface);
        if (!KnownSurfaces.Contains(surface))
            throw new ArgumentOutOfRangeException(nameof(surface), surface, "Unknown editor surface.");
        if (CurrentSurface == surface)
            return;

        CurrentSurface = surface;
        SurfaceChanged?.Invoke(this, surface);
    }
}
