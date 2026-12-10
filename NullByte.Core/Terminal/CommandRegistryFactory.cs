using NullByte.Core.Files;
using NullByte.Core.Lifecycle;
using NullByte.Core.Terminal.Commands;

namespace NullByte.Core.Terminal;

/// <summary>
/// Creates the built-in terminal command registry.
/// </summary>
public static class CommandRegistryFactory
{
    public static CommandRegistry CreateDefault(IApplicationLifetime applicationLifetime)
    {
        var registry = new CommandRegistry();
        registry.Register(new Help(registry));
        registry.Register(new Exit(applicationLifetime));
        registry.Register(new Clear());
        registry.Register(new Status());
        registry.Register(new Scan());
        registry.Register(new Analyze());
        registry.Register(new Connect());
        registry.Register(new Home());
        registry.Register(new Hack());
        registry.Register(new Cancel());
        registry.Register(new FileSystemTerminalCommand("ls", "List files and directories.", "ls [directory]", FileOperationKind.List));
        registry.Register(new FileSystemTerminalCommand("cd", "Change the working directory.", "cd [directory]", FileOperationKind.ChangeDirectory));
        registry.Register(new FileSystemTerminalCommand("pwd", "Show the current directory.", "pwd", FileOperationKind.PrintWorkingDirectory));
        registry.Register(new FileSystemTerminalCommand("cat", "Display a file's contents.", "cat <filename>", FileOperationKind.Read));
        registry.Register(new FileSystemTerminalCommand("mkdir", "Create a directory and missing parents.", "mkdir <directory>", FileOperationKind.MakeDirectory));
        registry.Register(new FileSystemTerminalCommand("rmdir", "Delete an empty directory.", "rmdir <directory>", FileOperationKind.RemoveDirectory));
        registry.Register(new FileSystemTerminalCommand("rm", "Delete a file or recursively delete a directory.", "rm [-r] <path>", FileOperationKind.Remove));
        registry.Register(new FileSystemTerminalCommand("mv", "Move or rename a file or directory.", "mv <source> <destination>", FileOperationKind.Move));
        registry.Register(new FileSystemTerminalCommand("scp", "Copy files to another server.", "scp <file...> <hostname>", FileOperationKind.Copy));
        registry.Register(new EditTerminalCommand());
        registry.Seal();
        return registry;
    }
}
