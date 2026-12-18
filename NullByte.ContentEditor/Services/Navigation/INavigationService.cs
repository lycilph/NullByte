namespace NullByte.ContentEditor.Services.Navigation;

/// <summary>Coordinates navigation requests between feature view models and the shell view.</summary>
public interface INavigationService
{
    string CurrentSurface { get; }

    event EventHandler<string>? SurfaceChanged;

    void Navigate(string surface);
}
