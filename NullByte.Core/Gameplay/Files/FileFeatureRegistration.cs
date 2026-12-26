using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Files;

internal static class FileFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<ChangeDirectoryCommand, string>(
            new DelegateCommandHandler<ChangeDirectoryCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<ReadFileCommand, FileContentView>(
            new DelegateCommandHandler<ReadFileCommand, FileContentView>(FileHandlers.Handle));
        registry.RegisterCommand<WriteFileCommand, string>(
            new DelegateCommandHandler<WriteFileCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<MakeDirectoryCommand, string>(
            new DelegateCommandHandler<MakeDirectoryCommand, string>(FileHandlers.Handle));
        registry.RegisterCommand<DeletePathCommand, string>(
            new DelegateCommandHandler<DeletePathCommand, string>(FileHandlers.Handle));
        registry.RegisterQuery<GetDirectoryListingQuery, DirectoryListingView?>(
            new DelegateQueryHandler<GetDirectoryListingQuery, DirectoryListingView?>(FileHandlers.Handle));
        registry.RegisterQuery<GetFileContentQuery, FileContentView?>(
            new DelegateQueryHandler<GetFileContentQuery, FileContentView?>(FileHandlers.Handle));
    }
}
