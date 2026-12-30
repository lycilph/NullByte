using NullByte.Core.Gameplay;
using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class FakeDialogService : IDialogService
{
    private readonly Dictionary<Type, Func<object>> viewFactories = [];

    public Queue<bool> Results { get; } = new();

    public Queue<GameMode?> NewGameModes { get; } = new();

    public int Calls { get; private set; }

    public string LastMessage { get; private set; } = string.Empty;

    public string LastTitle { get; private set; } = string.Empty;

    public object? LastDialog { get; private set; }

    public IReadOnlyDictionary<Type, Func<object>> ViewFactories => viewFactories;

    public IDisposable RegisterView(Type viewModelType, Func<object> viewFactory)
    {
        ArgumentNullException.ThrowIfNull(viewModelType);
        ArgumentNullException.ThrowIfNull(viewFactory);

        viewFactories[viewModelType] = viewFactory;
        return new ViewRegistration(this, viewModelType, viewFactory);
    }

    public void CancelActive()
    {
    }

    public Task<TResult> ShowAsync<TResult>(
        DialogViewModel<TResult> dialog,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        LastDialog = dialog;
        if (dialog is MessageDialogViewModel message)
        {
            LastTitle = message.Title;
            LastMessage = message.Message;
        }
        else if (dialog is NewGameDialogViewModel newGame)
        {
            LastTitle = newGame.Title;
            LastMessage = newGame.Message;
        }

        if (typeof(TResult) == typeof(GameMode?))
        {
            var mode = NewGameModes.Count > 0 ? NewGameModes.Dequeue() : null;
            return Task.FromResult((TResult)(object?)mode!);
        }

        var result = Results.Count > 0 ? Results.Dequeue() : default;
        if (typeof(TResult) == typeof(bool) && result is bool value)
            return Task.FromResult((TResult)(object)value);
        return Task.FromResult<TResult>(default!);
    }

    private sealed class ViewRegistration : IDisposable
    {
        private readonly FakeDialogService owner;
        private readonly Type viewModelType;
        private readonly Func<object> viewFactory;
        private bool disposed;

        public ViewRegistration(FakeDialogService owner, Type viewModelType, Func<object> viewFactory)
        {
            this.owner = owner;
            this.viewModelType = viewModelType;
            this.viewFactory = viewFactory;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;

            if (owner.viewFactories.TryGetValue(viewModelType, out var current) &&
                ReferenceEquals(current, viewFactory))
            {
                owner.viewFactories.Remove(viewModelType);
            }
        }
    }
}
