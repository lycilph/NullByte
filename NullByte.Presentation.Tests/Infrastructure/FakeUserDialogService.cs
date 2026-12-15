using NullByte.Core.Persistence.Contracts;
using NullByte.Presentation.Services;

namespace NullByte.Presentation.Tests.Infrastructure;

/// <summary>Dialog fake recording calls; confirmation result is configurable.</summary>
internal sealed class FakeUserDialogService : IUserDialogService
{
    public FakeUserDialogService(bool confirmResult = true) => ConfirmResult = confirmResult;

    public bool ConfirmResult { get; set; }

    public NewGameMode? NewGameModeResult { get; set; } = NewGameMode.Tutorial;

    public int ConfirmCount { get; private set; }

    public List<string> Errors { get; } = [];

    public List<string> Informations { get; } = [];

    public Task<bool> ConfirmAsync(string title, string message)
    {
        ConfirmCount++;
        return Task.FromResult(ConfirmResult);
    }

    public Task<NewGameMode?> SelectNewGameModeAsync(string title, string message) =>
        Task.FromResult(NewGameModeResult);

    public Task ShowInformationAsync(string title, string message)
    {
        Informations.Add(message);
        return Task.CompletedTask;
    }

    public Task ShowErrorAsync(string title, string message)
    {
        Errors.Add(message);
        return Task.CompletedTask;
    }
}
