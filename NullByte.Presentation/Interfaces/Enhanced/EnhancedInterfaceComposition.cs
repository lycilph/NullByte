using NullByte.Core.Contracts;
using NullByte.Presentation.Application.Composition;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.Editor;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Interfaces.Enhanced.Views.Editor;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Dialogs;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Shared.Scripting;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Scripting;

namespace NullByte.Presentation.Interfaces.Enhanced;

public sealed class EnhancedInterfaceComposition : IInterfacePresentation
{
    private readonly EditorScriptService? editorScripts;
    private readonly IDisposable? dialogViewRegistration;

    public EnhancedInterfaceComposition(
        IGameSession game,
        TerminalViewModel terminal,
        ActivityPresenter activity,
        IInterfaceSelection interfaces,
        ISaveGameService? saves,
        IDispatcher dispatcher,
        ISettingsService? settings = null,
        INewGameService? newGames = null,
        ScriptRuntime? scripts = null,
        IDialogService? dialogService = null)
    {
        editorScripts = scripts is null ? null : new EditorScriptService(scripts);
        Root = new EnhancedShellViewModel(
            game,
            terminal,
            activity,
            interfaces,
            saves,
            dispatcher,
            settings,
            newGames,
            editorScripts,
            dialogService,
            scripts is null ? null : new ScriptRuntimeSuspender(scripts));
        dialogViewRegistration = dialogService?.RegisterView(
            typeof(EditorShortcutsDialogViewModel),
            static () => new EditorShortcutsDialogView());
    }

    public EnhancedShellViewModel Root { get; }

    public InterfaceKind Kind => InterfaceKind.Enhanced;

    public object RootViewModel => Root;

    public Task OpenEditorPathAsync(string path) => Root.OpenEditorPathAsync(path);

    public Task WarmUpAsync(CancellationToken cancellationToken = default) =>
        Root.WarmUpLanguageAsync(cancellationToken);

    public Task<bool> ConfirmShutdownAsync() => Root.ConfirmShutdownAsync();

    public void Dispose()
    {
        dialogViewRegistration?.Dispose();
        Root.Dispose();
        editorScripts?.Dispose();
    }
}
