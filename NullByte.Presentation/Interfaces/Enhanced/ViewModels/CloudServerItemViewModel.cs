using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Views;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

public sealed partial class CloudServerItemViewModel : ObservableObject
{
    private readonly Func<ServerId, Task> upgrade;
    private readonly Func<ServerId, string, Task> rename;

    public CloudServerItemViewModel(
        ServerId serverId,
        Func<ServerId, Task> upgrade,
        Func<ServerId, string, Task> rename)
    {
        ArgumentNullException.ThrowIfNull(upgrade);
        ArgumentNullException.ThrowIfNull(rename);
        ServerId = serverId;
        this.upgrade = upgrade;
        this.rename = rename;
    }

    public ServerId ServerId { get; }

    [ObservableProperty]
    public partial string Hostname { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RamDisplay { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UpgradeLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RenameDraft { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpgradeCommand))]
    public partial bool CanUpgrade { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand))]
    public partial bool CanRename { get; set; }

    internal void Update(CloudServerView view, decimal money)
    {
        ArgumentNullException.ThrowIfNull(view);
        Hostname = view.Hostname;
        RamDisplay = $"{view.RamGb} GB";
        UpgradeLabel = view.NextRamGb is { } nextRamGb
            ? view.NextUpgradeCost is { } cost
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"Upgrade to {nextRamGb} GB (${cost:N0})")
                : $"Upgrade to {nextRamGb} GB (unavailable)"
            : "Max RAM";
        CanUpgrade = view.NextRamGb is not null &&
            view.NextUpgradeCost is { } upgradeCost &&
            money >= upgradeCost;
        RefreshCanRename();
    }

    partial void OnHostnameChanged(string value) => RefreshCanRename();

    partial void OnRenameDraftChanged(string value) => RefreshCanRename();

    [RelayCommand(CanExecute = nameof(CanUpgrade))]
    private Task UpgradeAsync() => upgrade(ServerId);

    [RelayCommand(CanExecute = nameof(CanRename))]
    private Task RenameAsync() => rename(ServerId, RenameDraft.Trim());

    private void RefreshCanRename()
    {
        var draft = RenameDraft.Trim();
        CanRename = draft.Length > 0 && !string.Equals(draft, Hostname, StringComparison.Ordinal);
    }
}
