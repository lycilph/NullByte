using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.Startup;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class StartupViewModel : ObservableObject
{
    private readonly Func<BootSequence> sequenceFactory;
    private BootSequence sequence;

    public StartupViewModel() : this(BootSequence.CreateDefault)
    {
    }

    public StartupViewModel(Func<BootSequence> sequenceFactory)
    {
        ArgumentNullException.ThrowIfNull(sequenceFactory);
        this.sequenceFactory = sequenceFactory;
        sequence = sequenceFactory();
    }

    public event EventHandler? RevealRequested;

    public event EventHandler? Dismissed;

    public event EventHandler? Restarted;

    public ObservableCollection<BootLine> Lines { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    public partial double Progress { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; set; } = "INITIALIZING NB-0001";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHintVisible))]
    [NotifyCanExecuteChangedFor(nameof(SkipCommand))]
    public partial bool IsShellVisible { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SkipCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestartCommand))]
    public partial bool IsOverlayVisible { get; set; } = true;

    public string ProgressText => string.Create(CultureInfo.InvariantCulture, $"{Progress * 100d:0}%");

    public bool IsHintVisible => !IsShellVisible;

    public void Advance(TimeSpan delta)
    {
        if (!IsOverlayVisible || IsShellVisible)
            return;

        foreach (var line in sequence.AdvanceBy(delta))
            Lines.Add(line);

        Progress = sequence.Progress;

        if (sequence.IsComplete)
            BeginReveal(skipped: false);
    }

    [RelayCommand(CanExecute = nameof(CanSkip))]
    public void Skip()
    {
        if (!CanSkip())
            return;

        sequence.Skip();
        Progress = sequence.Progress;
        BeginReveal(skipped: true);
    }

    [RelayCommand(CanExecute = nameof(CanRestart))]
    public void Restart()
    {
        if (!CanRestart())
            return;

        sequence = sequenceFactory();
        Lines.Clear();
        Progress = 0d;
        StatusText = "INITIALIZING NB-0001";
        IsShellVisible = false;
        IsOverlayVisible = true;
        Restarted?.Invoke(this, EventArgs.Empty);
    }

    public void Dismiss()
    {
        if (!IsOverlayVisible || !IsShellVisible)
            return;

        IsOverlayVisible = false;
        Dismissed?.Invoke(this, EventArgs.Empty);
    }

    private bool CanSkip() => IsOverlayVisible && !IsShellVisible;

    private bool CanRestart() => !IsOverlayVisible;

    private void BeginReveal(bool skipped)
    {
        IsShellVisible = true;
        StatusText = skipped
            ? "MANUAL OVERRIDE // ENTERING TERMINAL"
            : "SYSTEM READY // ENTERING TERMINAL";
        RevealRequested?.Invoke(this, EventArgs.Empty);
    }
}
