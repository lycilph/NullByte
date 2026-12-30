using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed partial class VenueViewModel : ObservableObject
{
    public VenueViewModel(string id, string name, string detail)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
        Name = name;
        Detail = detail;
    }

    public string Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string Detail { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    internal void Update(VenueViewModel row)
    {
        Name = row.Name;
        Detail = row.Detail;
    }
}
