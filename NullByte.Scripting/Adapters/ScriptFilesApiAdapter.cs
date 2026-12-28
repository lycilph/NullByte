using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.ScriptApi;
using System.Collections.Immutable;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptFilesApiAdapter(ScriptApiAdapter core) : IScriptFilesApi
{
    public async Task<IReadOnlyList<string>> ListAsync(string hostname = "")
    {
        core.RequireCapability(UnlockIds.FilesRead);
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        var result = await core.QueryAsync(new GetServerFilesQuery(server.ServerId)).ConfigureAwait(false);
        return result is null
            ? []
            : result.Files.IsDefaultOrEmpty
                ? []
                : result.Files.Order(StringComparer.Ordinal).ToArray();
    }

    public async Task<string?> ReadAsync(string filename, string hostname = "")
    {
        core.RequireCapability(UnlockIds.FilesRead);
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        var result = await core.QueryAsync(
            new GetServerFileContentQuery(server.ServerId, filename)).ConfigureAwait(false);
        return result?.Content;
    }

    public async Task<bool> WriteAsync(string filename, string content, string hostname = "")
    {
        core.RequireCapability(UnlockIds.FilesManage);
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        if (content is null)
            return false;
        return await TrySendAsync(
            new WriteServerFileCommand(server.ServerId, filename, content)).ConfigureAwait(false);
    }

    public async Task<bool> DeleteAsync(string filename, string hostname = "")
    {
        core.RequireCapability(UnlockIds.FilesManage);
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        return await TrySendAsync(
            new DeleteServerFileCommand(server.ServerId, filename)).ConfigureAwait(false);
    }

    public async Task<bool> MoveAsync(string sourceFilename, string destinationFilename, string hostname = "")
    {
        core.RequireCapability(UnlockIds.FilesManage);
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        return await TrySendAsync(
            new MoveServerFileCommand(server.ServerId, sourceFilename, destinationFilename)).ConfigureAwait(false);
    }

    public async Task<bool> CopyAsync(
        string sourceHostname,
        string destinationHostname,
        IReadOnlyList<string> files)
    {
        core.RequireCapability(UnlockIds.FilesManage);
        if (files is null)
            throw new ScriptApiException("invalid-argument", "A file list is required.");
        var source = await core.ResolveServerAsync(sourceHostname).ConfigureAwait(false);
        var destination = await core.ResolveServerAsync(destinationHostname).ConfigureAwait(false);
        return await TrySendAsync(new CopyServerFilesCommand(
            source.ServerId,
            destination.ServerId,
            ImmutableArray.CreateRange(files))).ConfigureAwait(false);
    }

    private async Task<bool> TrySendAsync<TResult>(
        NullByte.Core.Contracts.ICommand<TResult> command)
    {
        try
        {
            await core.SendCommandAsync(command, "The file operation could not be completed.")
                .ConfigureAwait(false);
            return true;
        }
        catch (ScriptApiException exception) when (exception.Code is
            "invalid-file-path" or "missing-file-content" or "path-is-directory" or
            "file-not-found" or "file-exists" or "file-operation-failed" or "invalid-file-operation")
        {
            return false;
        }
    }
}
