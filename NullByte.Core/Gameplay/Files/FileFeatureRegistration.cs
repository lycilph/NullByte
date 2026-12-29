using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Files;

internal static class FileFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<ChangeDirectoryCommand, string>(
            new DelegateCommandHandler<ChangeDirectoryCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<ReadFileCommand, FileContentResult>(
            new DelegateCommandHandler<ReadFileCommand, FileContentResult>(FileHandlers.Handle));
        registry.RegisterCommand<WriteFileCommand, string>(
            new DelegateCommandHandler<WriteFileCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<MakeDirectoryCommand, string>(
            new DelegateCommandHandler<MakeDirectoryCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<DeletePathCommand, string>(
            new DelegateCommandHandler<DeletePathCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<RemoveDirectoryCommand, string>(
            new DelegateCommandHandler<RemoveDirectoryCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<MovePathCommand, string>(
            new DelegateCommandHandler<MovePathCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<CopyFileCommand, string>(
            new DelegateCommandHandler<CopyFileCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<CopyToServerCommand, ImmutableArray<string>>(
            new DelegateCommandHandler<CopyToServerCommand, ImmutableArray<string>>(FileHandlers.Handle));
        registry.RegisterQuery<GetDirectoryListingQuery, DirectoryListingQueryResult?>(
            new DelegateQueryHandler<GetDirectoryListingQuery, DirectoryListingQueryResult?>(FileHandlers.Handle));
        registry.RegisterQuery<GetFileContentQuery, FileContentQueryResult?>(
            new DelegateQueryHandler<GetFileContentQuery, FileContentQueryResult?>(FileHandlers.Handle));
        registry.RegisterCommand<WriteServerFileCommand, string>(
            new DelegateCommandHandler<WriteServerFileCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<SaveServerFileCommand, FileWriteResult>(
            new DelegateCommandHandler<SaveServerFileCommand, FileWriteResult>(FileHandlers.Handle));
        registry.RegisterCommand<DeleteServerFileCommand, string>(
            new DelegateCommandHandler<DeleteServerFileCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<MoveServerFileCommand, string>(
            new DelegateCommandHandler<MoveServerFileCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<CopyServerFilesCommand, ImmutableArray<string>>(
            new DelegateCommandHandler<CopyServerFilesCommand, ImmutableArray<string>>(FileHandlers.Handle));
        registry.RegisterQuery<GetServerFilesQuery, ServerFilesQueryResult?>(
            new DelegateQueryHandler<GetServerFilesQuery, ServerFilesQueryResult?>(FileHandlers.Handle));
        registry.RegisterQuery<GetServerFileContentQuery, ServerFileContentQueryResult?>(
            new DelegateQueryHandler<GetServerFileContentQuery, ServerFileContentQueryResult?>(FileHandlers.Handle));
    }
}
