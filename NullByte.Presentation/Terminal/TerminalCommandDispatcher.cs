
namespace NullByte.Presentation.Terminal;

public sealed class TerminalCommandDispatcher
{
    private readonly TerminalCommandCatalog catalog;

    public TerminalCommandDispatcher(TerminalCommandCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        this.catalog = catalog;
    }

    public Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var descriptor = catalog.FindAvailable(arguments[0]);
        if (descriptor is null)
        {
            return Task.FromResult<IReadOnlyList<TerminalEntry>>(
            [
                TerminalFormat.Error(
                    $"Unknown command '{arguments[0]}'. Type 'help' for available commands.")
            ]);
        }

        return descriptor.ExecuteAsync(arguments, cancellationToken);
    }
}
