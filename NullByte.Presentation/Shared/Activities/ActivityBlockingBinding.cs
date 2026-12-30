using NullByte.Presentation.Shared.ViewModels;
using System.ComponentModel;

namespace NullByte.Presentation.Shared.Activities;

/// <summary>Keeps the shared terminal blocked while a focused activity is active.</summary>
public sealed class ActivityBlockingBinding : IDisposable
{
    private readonly ActivityPresenter activity;
    private readonly TerminalViewModel terminal;

    public ActivityBlockingBinding(ActivityPresenter activity, TerminalViewModel terminal)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(terminal);

        this.activity = activity;
        this.terminal = terminal;
        terminal.IsBlocked = activity.IsBlocking;
        activity.PropertyChanged += OnActivityPropertyChanged;
    }

    public void Dispose() => activity.PropertyChanged -= OnActivityPropertyChanged;

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ActivityPresenter.IsBlocking))
            terminal.IsBlocked = activity.IsBlocking;
    }
}
