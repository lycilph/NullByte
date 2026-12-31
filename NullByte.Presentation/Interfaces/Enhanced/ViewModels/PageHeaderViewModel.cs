using CommunityToolkit.Mvvm.Input;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

/// <summary>
/// Shared breadcrumb header content for Enhanced full-window pages. The page owns
/// its right-side actions and supplies them through <c>PageHeaderView.RightContent</c>.
/// </summary>
public sealed class PageHeaderViewModel
{
    public PageHeaderViewModel(string title, IRelayCommand? backCommand = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Title = title;
        BackCommand = backCommand;
    }

    public string Title { get; }

    public IRelayCommand? BackCommand { get; }

    public string BackText => "Back";

    public string BackToolTip => "Return to previous page";
}
