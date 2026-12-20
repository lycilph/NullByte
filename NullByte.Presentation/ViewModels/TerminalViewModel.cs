using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Terminal;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ViewModels;

public sealed partial class TerminalViewModel : ObservableObject, IDisposable
{
    private readonly ITerminal terminal;
    private readonly IDisposable subscription;

    [ObservableProperty]
    public partial string Input { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInputEnabled))]
    public partial bool IsSubmitting { get; set; }

    public bool IsInputEnabled => !IsSubmitting;

    public TerminalViewModel(ITerminal terminal, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(dispatcher);
        this.terminal = terminal;

        Lines.Add(new TerminalEntry("NullByte terminal ready. Type 'help' for commands.", TerminalEntryKind.System));
        subscription = terminal.Notifications.Subscribe(entry => dispatcher.Post(() => Lines.Add(entry)));
    }

    public ObservableCollection<TerminalEntry> Lines { get; } = [];

    public void Dispose() => subscription.Dispose();

    [RelayCommand]
    private async Task SubmitAsync()
    {
        var text = Input;
        if (string.IsNullOrWhiteSpace(text))
            return;

        IsSubmitting = true;
        try
        {
            Input = string.Empty;
            Lines.Add(new TerminalEntry($"> {text}", TerminalEntryKind.Input));
            var entries = await terminal.ExecuteAsync(text);
            foreach (var entry in entries)
                Lines.Add(entry);
        }
        catch (Exception exception)
        {
            Lines.Add(new TerminalEntry(exception.Message, TerminalEntryKind.Error));
        }
        finally
        {
            IsSubmitting = false;
        }
    }
}
