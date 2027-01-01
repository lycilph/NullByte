using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;

namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>
/// Owns the content editor session hosted inside the current window. Loading is
/// lazy on first open, and closing keeps the edited documents for the session.
/// </summary>
public sealed partial class ContentEditorHostViewModel : ObservableObject
{
    private readonly ContentTypeRegistration[] registrations;
    private ContentPackWorkspace? workspace;
    private bool loaded;

    public ContentEditorHostViewModel(
        string contentRoot,
        IEnumerable<ContentTypeRegistration>? registrations = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        ContentRoot = Path.GetFullPath(contentRoot);
        this.registrations = registrations?.ToArray() ?? ContentTypeCatalog.CreateDefault().ToArray();
    }

    public string ContentRoot { get; }

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    public partial ContentEditorWorkspaceViewModel? Editor { get; set; }

    [ObservableProperty]
    public partial string? LoadError { get; set; }

    [RelayCommand]
    private void Open()
    {
        EnsureLoaded();
        IsOpen = true;
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    private void EnsureLoaded()
    {
        if (loaded)
            return;

        try
        {
            workspace = ContentPackWorkspace.Load(ContentRoot);
            Editor = new ContentEditorWorkspaceViewModel(workspace, registrations);
            LoadError = null;
            loaded = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            LoadError = exception.Message;
            Editor = null;
        }
    }
}
