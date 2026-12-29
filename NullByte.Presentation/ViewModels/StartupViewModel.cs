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
    private StartupPhase phase;

    public StartupViewModel() : this(BootSequence.CreateDefault, startWithAnimation: true)
    {
    }

    public StartupViewModel(bool startWithAnimation) : this(BootSequence.CreateDefault, startWithAnimation)
    {
    }

    public StartupViewModel(Func<BootSequence> sequenceFactory) : this(sequenceFactory, startWithAnimation: true)
    {
    }

    public StartupViewModel(Func<BootSequence> sequenceFactory, bool startWithAnimation)
    {
        ArgumentNullException.ThrowIfNull(sequenceFactory);
        this.sequenceFactory = sequenceFactory;
        sequence = sequenceFactory();
        phase = startWithAnimation ? StartupPhase.Animation : StartupPhase.Boot;
    }

    public event EventHandler? RevealRequested;

    public event EventHandler? Dismissed;

    public event EventHandler? Restarted;

    public event EventHandler? BootStarted;

    public StartupPhase Phase => phase;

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
    [NotifyPropertyChangedFor(nameof(IsAnimationVisible), nameof(IsBootVisible))]
    [NotifyCanExecuteChangedFor(nameof(SkipCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestartCommand))]
    public partial bool IsOverlayVisible { get; set; } = true;

    public string ProgressText => string.Create(CultureInfo.InvariantCulture, $"{Progress * 100d:0}%");

    public bool IsHintVisible => !IsShellVisible;

    public bool IsAnimationVisible => IsOverlayVisible && phase == StartupPhase.Animation;

    public bool IsBootVisible => IsOverlayVisible && phase == StartupPhase.Boot;

    public void Advance(TimeSpan delta)
    {
        if (!IsOverlayVisible || IsShellVisible || phase != StartupPhase.Boot)
            return;

        foreach (var line in sequence.AdvanceBy(delta))
            Lines.Add(line);

        Progress = sequence.Progress;

        if (sequence.IsComplete)
            BeginReveal(skipped: false);
    }

    public void CompleteAnimation()
    {
        if (phase != StartupPhase.Animation || !IsOverlayVisible || IsShellVisible)
            return;

        SetPhase(StartupPhase.Boot);
        BootStarted?.Invoke(this, EventArgs.Empty);
    }

    public void SkipStartup()
    {
        if (!IsOverlayVisible || IsShellVisible)
            return;

        if (phase == StartupPhase.Animation)
        {
            SetPhase(StartupPhase.Boot);
            BootStarted?.Invoke(this, EventArgs.Empty);
        }

        sequence.Skip();
        Progress = sequence.Progress;
        BeginReveal(skipped: true);
        Dismiss();
    }

    [RelayCommand(CanExecute = nameof(CanSkip))]
    public void Skip()
    {
        if (!CanSkip())
            return;

        if (phase == StartupPhase.Animation)
        {
            CompleteAnimation();
            return;
        }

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
        SetPhase(StartupPhase.Boot);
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

    private void SetPhase(StartupPhase next)
    {
        if (phase == next)
            return;

        phase = next;
        OnPropertyChanged(nameof(Phase));
        OnPropertyChanged(nameof(IsAnimationVisible));
        OnPropertyChanged(nameof(IsBootVisible));
    }

    private void BeginReveal(bool skipped)
    {
        IsShellVisible = true;
        StatusText = skipped
            ? "MANUAL OVERRIDE // ENTERING TERMINAL"
            : "SYSTEM READY // ENTERING TERMINAL";
        RevealRequested?.Invoke(this, EventArgs.Empty);
    }
}
