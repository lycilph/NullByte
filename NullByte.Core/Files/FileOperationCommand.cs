using System.Collections.Immutable;

namespace NullByte.Core.Files;

public enum FileOperationKind { List, ChangeDirectory, PrintWorkingDirectory, Read, MakeDirectory, RemoveDirectory, Remove, Move, Copy, CopyFile }

public sealed record FileOperationCommand(FileOperationKind Operation, ImmutableArray<string> Arguments)
    : ICommand<FileOperationResult>;

public sealed record FileOperationResult(ImmutableArray<string> Output);
