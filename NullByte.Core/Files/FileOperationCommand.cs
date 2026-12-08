using System.Collections.Immutable;
using NullByte.Core.GameRuntime.Commands;

namespace NullByte.Core.Files;

public enum FileOperationKind { List, ChangeDirectory, PrintWorkingDirectory, Read, MakeDirectory, RemoveDirectory, Remove, Move, Copy }

public sealed record FileOperationCommand(FileOperationKind Operation, ImmutableArray<string> Arguments)
    : ICommand<FileOperationResult>;

public sealed record FileOperationResult(ImmutableArray<string> Output);
