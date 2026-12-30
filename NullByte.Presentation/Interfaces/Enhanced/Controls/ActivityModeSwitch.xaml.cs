using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.Shared.Activities;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Presentation.Interfaces.Enhanced.Controls;

public partial class ActivityModeSwitch : UserControl, INotifyPropertyChanged
{
    public static readonly DependencyProperty ActivityProperty = DependencyProperty.Register(
        nameof(Activity),
        typeof(ActivityPresenter),
        typeof(ActivityModeSwitch),
        new PropertyMetadata(null, OnActivityChanged));

    private readonly RelayCommand focusCommand;
    private readonly RelayCommand backgroundCommand;

    public ActivityModeSwitch()
    {
        focusCommand = new RelayCommand(SwitchToFocused, CanInteract);
        backgroundCommand = new RelayCommand(SwitchToBackground, CanInteract);
        InitializeComponent();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ActivityPresenter? Activity
    {
        get => (ActivityPresenter?)GetValue(ActivityProperty);
        set => SetValue(ActivityProperty, value);
    }

    public bool IsFocusedSelected => Activity?.IsBlocking == true;

    public bool IsBackgroundSelected => Activity?.IsBackground == true;

    public ICommand FocusCommand => focusCommand;

    public ICommand BackgroundCommand => backgroundCommand;

    private bool CanInteract() => Activity is { HasActivity: true, IsBusy: false };

    private void SwitchToFocused()
    {
        if (Activity?.FocusCommand.CanExecute(null) == true)
            Activity.FocusCommand.Execute(null);
    }

    private void SwitchToBackground()
    {
        if (Activity?.BackgroundCommand.CanExecute(null) == true)
            Activity.BackgroundCommand.Execute(null);
    }

    private static void OnActivityChanged(DependencyObject dependency, DependencyPropertyChangedEventArgs args)
    {
        var control = (ActivityModeSwitch)dependency;
        if (args.OldValue is ActivityPresenter oldActivity)
            oldActivity.PropertyChanged -= control.OnActivityPropertyChanged;
        if (args.NewValue is ActivityPresenter newActivity)
            newActivity.PropertyChanged += control.OnActivityPropertyChanged;
        control.Refresh();
    }

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(ActivityPresenter.IsBlocking)
            or nameof(ActivityPresenter.IsBackground)
            or nameof(ActivityPresenter.HasActivity)
            or nameof(ActivityPresenter.IsBusy))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        focusCommand.NotifyCanExecuteChanged();
        backgroundCommand.NotifyCanExecuteChanged();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsFocusedSelected)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsBackgroundSelected)));
    }
}
