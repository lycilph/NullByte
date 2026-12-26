using NullByte.Core.Runtime;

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
        registry.RegisterQuery<GetDirectoryListingQuery, DirectoryListingQueryResult?>(
            new DelegateQueryHandler<GetDirectoryListingQuery, DirectoryListingQueryResult?>(FileHandlers.Handle));
        registry.RegisterQuery<GetFileContentQuery, FileContentQueryResult?>(
            new DelegateQueryHandler<GetFileContentQuery, FileContentQueryResult?>(FileHandlers.Handle));
    }
}
