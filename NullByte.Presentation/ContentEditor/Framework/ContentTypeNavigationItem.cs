using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.ContentEditor.Framework;

public sealed class ContentTypeNavigationItem : ObservableObject
{
    private int definitionCount;

    public ContentTypeNavigationItem(ContentTypeRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        Registration = registration;
    }

    public ContentTypeRegistration Registration { get; }

    public string DisplayName => Registration.DisplayName;

    public int DefinitionCount
    {
        get => definitionCount;
        internal set => SetProperty(ref definitionCount, value);
    }
}
