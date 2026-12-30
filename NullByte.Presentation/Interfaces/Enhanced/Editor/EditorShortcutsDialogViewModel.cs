using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.Interfaces.Enhanced.Editor;

public sealed class EditorShortcutsDialogViewModel : DialogViewModel<bool>
{
    public EditorShortcutsDialogViewModel()
    {
        Shortcuts =
        [
            new("Ctrl+S", "Save"),
            new("Ctrl+W", "Close tab"),
            new("Ctrl+F", "Find"),
            new("Ctrl+H", "Find and replace"),
            new("F3", "Next match (Shift+F3 previous)"),
            new("Ctrl+Z / Ctrl+Y", "Undo / redo"),
            new("Ctrl+Space", "Completion"),
            new("F12", "Go to definition")
        ];
        Notes =
        [
            new(
                "RUNNING SCRIPTS",
                "Run saves the script first. Plain documents are never compiled or run."),
            new(
                "MEMORY",
                "RAM is measured from the current buffer and the origin server's includes."),
            new(
                "OUTPUT",
                "Script output stays in Workspace > Terminal; editor Output is for editor notices.")
        ];
        ConfirmCommand = new RelayCommand(() => Complete(true));
        CancelCommand = new RelayCommand(Cancel);
    }

    public override double Width => 760;

    public string Title => "Editor shortcuts";

    public string Header => "NULLBYTE  //  EDITOR SHORTCUTS";

    public string ConfirmLabel => "CLOSE";

    public IReadOnlyList<EditorShortcutEntry> Shortcuts { get; }

    public IReadOnlyList<EditorShortcutNote> Notes { get; }

    public IRelayCommand ConfirmCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public override void Cancel() => Complete(false);
}
