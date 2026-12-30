using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay;

namespace NullByte.Presentation.Shared.Dialogs;

public sealed class NewGameDialogViewModel : DialogViewModel<GameMode?>
{
    private GameMode selectedMode = GameMode.Tutorial;

    public NewGameDialogViewModel(string title, string message)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);
        Title = title;
        Message = message;
        ConfirmCommand = new RelayCommand(() => Complete(selectedMode));
        CancelCommand = new RelayCommand(Cancel);
    }

    public override double Width => 700;

    public string Title { get; }

    public string Message { get; }

    public string Header => "NULLBYTE  //  NEW GAME";

    public string ConfirmLabel => "START GAME";

    public string CancelLabel => "CANCEL";

    public bool IsTutorialSelected
    {
        get => selectedMode == GameMode.Tutorial;
        set
        {
            if (value)
                SelectedMode = GameMode.Tutorial;
        }
    }

    public bool IsFreeplaySelected
    {
        get => selectedMode == GameMode.Freeplay;
        set
        {
            if (value)
                SelectedMode = GameMode.Freeplay;
        }
    }

    public GameMode SelectedMode
    {
        get => selectedMode;
        private set
        {
            if (selectedMode == value)
                return;
            selectedMode = value;
            OnPropertyChanged(nameof(SelectedMode));
            OnPropertyChanged(nameof(IsTutorialSelected));
            OnPropertyChanged(nameof(IsFreeplaySelected));
        }
    }

    public IRelayCommand ConfirmCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public override void Cancel() => Complete(null);
}
