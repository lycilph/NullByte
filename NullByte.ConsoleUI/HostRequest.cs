namespace NullByte.ConsoleUI;

/// <summary>
/// An operation that must be performed by the host after the current
/// command has returned from the game thread.
/// </summary>
public abstract record HostRequest
{
    private HostRequest() { }

    public sealed record Shutdown : HostRequest;

    public sealed record Load : HostRequest
    {
        public Load(string slot)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(slot);
            Slot = slot;
        }

        public string Slot { get; }
    }

    public sealed record Reset(bool Freeplay) : HostRequest;

    /// <summary>
    /// Installs the player's augmentations: the current session is replaced by a new one that starts from the given state.
    /// </summary>
    /// <param name="NextState">The state the next run starts from. Built on the game thread, before the request was made.</param>
    /// <param name="GameTime">Where the game clock continues from.</param>
    public sealed record Install(NullByte.Core.Domain.GameState NextState, TimeSpan GameTime) : HostRequest;
}