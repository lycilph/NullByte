using NullByte.Core.Files;
using NullByte.Core.Lifecycle;
using NullByte.Core.Scripting;
using NullByte.Core.Terminal.Commands;
using NullByte.Domain.Networking;

namespace NullByte.Core.Terminal;

/// <summary>
/// Creates the built-in terminal command registry.
/// </summary>
public static class CommandRegistryFactory
{
    public static CommandRegistry CreateDefault(IApplicationLifetime applicationLifetime, IScriptLauncher? scriptLauncher = null)
    {
        scriptLauncher ??= NullScriptLauncher.Instance;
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
        registry.Register(new Grow());
        registry.Register(new Weaken());
        registry.Register(new Backdoor());
        registry.Register(new OpenPortTerminalCommand("brutessh", "Open an SSH port using BruteSSH.", ServerPort.Ssh));
        registry.Register(new OpenPortTerminalCommand("ftpcrack", "Open an FTP port using FTPCrack.", ServerPort.Ftp));
        registry.Register(new OpenPortTerminalCommand("relaysmtp", "Open an SMTP port using relaySMTP.", ServerPort.Smtp));
        registry.Register(new OpenPortTerminalCommand("httpworm", "Open an HTTP port using HTTPWorm.", ServerPort.Http));
        registry.Register(new OpenPortTerminalCommand("sqlinject", "Open an SQL port using SQLInject.", ServerPort.Sql));
        registry.Register(new Nuke());
        registry.Register(new Cancel());
        registry.Register(new FileSystemTerminalCommand("ls", "List files and directories.", "ls [directory]", FileOperationKind.List));
        registry.Register(new FileSystemTerminalCommand("cd", "Change the working directory.", "cd [directory]", FileOperationKind.ChangeDirectory));
        registry.Register(new FileSystemTerminalCommand("pwd", "Show the current directory.", "pwd", FileOperationKind.PrintWorkingDirectory));
        registry.Register(new FileSystemTerminalCommand("cat", "Display a file's contents.", "cat <filename>", FileOperationKind.Read));
        registry.Register(new FileSystemTerminalCommand("mkdir", "Create a directory and missing parents.", "mkdir <directory>", FileOperationKind.MakeDirectory));
        registry.Register(new FileSystemTerminalCommand("rmdir", "Delete an empty directory.", "rmdir <directory>", FileOperationKind.RemoveDirectory));
        registry.Register(new FileSystemTerminalCommand("rm", "Delete a file or recursively delete a directory.", "rm [-r] <path>", FileOperationKind.Remove));
        registry.Register(new FileSystemTerminalCommand("mv", "Move or rename a file or directory.", "mv <source> <destination>", FileOperationKind.Move));
        registry.Register(new FileSystemTerminalCommand("copy", "Copy a file within the current server.", "copy <source> <destination>", FileOperationKind.CopyFile, ["cp"]));
        registry.Register(new FileSystemTerminalCommand("scp", "Copy files to another server.", "scp <file...> <hostname>", FileOperationKind.Copy));
        registry.Register(new EditTerminalCommand());
        registry.Register(new RunScript(scriptLauncher));
        registry.Register(new ScriptMemory(scriptLauncher));
        registry.Register(new ScriptFree(scriptLauncher));
        registry.Register(new ScriptPs(scriptLauncher));
        registry.Register(new ScriptKill(scriptLauncher));
        registry.Register(new ScriptKillAll(scriptLauncher));
        registry.Seal();
        return registry;
    }
}
