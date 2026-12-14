using CommunityToolkit.Mvvm.Input;

namespace NullByte.ViewModels.System;

public sealed partial class SystemChannelViewModel
{
    public event Action? ReturnRequested;

    [RelayCommand]
    private void Return() => ReturnRequested?.Invoke();
}
