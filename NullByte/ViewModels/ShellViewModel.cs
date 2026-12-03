using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels;

public partial class ShellViewModel : ObservableObject
{
    [ObservableProperty]
    public partial ObservableObject? Current { get; set; }
}
