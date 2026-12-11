using NullByte.Core.Files;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptFilesApiAdapter(ScriptApiAdapter core) : IScriptFilesApi
{
    public async Task<IReadOnlyList<string>> ListAsync(string hostname = "")
    {
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        var result = await core.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.List, server.Id, ""),
            "The file listing could not be completed.").ConfigureAwait(false);
        return result.Entries.ToArray();
    }

    public async Task<string?> ReadAsync(string filename, string hostname = "")
    {
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        try
        {
            var result = await core.SubmitAsync(
                new ServerFileCommand(ServerFileOperationKind.Read, server.Id, filename),
                "The file could not be read.").ConfigureAwait(false);
            return result.Content;
        }
        catch (ScriptApiException exception) when (exception.Code is "file-not-found" or "path-is-directory" or "invalid-file-path")
        {
            return null;
        }
    }

    public async Task<bool> WriteAsync(string filename, string content, string hostname = "")
    {
        if (content is null)
            throw new ScriptApiException("invalid-argument", "File content cannot be null.");
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        return await TrySubmitAsync(new ServerFileCommand(
            ServerFileOperationKind.Write, server.Id, filename, Content: content)).ConfigureAwait(false);
    }

    public async Task<bool> DeleteAsync(string filename, string hostname = "")
    {
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        return await TrySubmitAsync(new ServerFileCommand(
            ServerFileOperationKind.Delete, server.Id, filename)).ConfigureAwait(false);
    }

    public async Task<bool> MoveAsync(string sourceFilename, string destinationFilename, string hostname = "")
    {
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        return await TrySubmitAsync(new ServerFileCommand(
            ServerFileOperationKind.Move, server.Id, sourceFilename,
            DestinationPath: destinationFilename)).ConfigureAwait(false);
    }

    public async Task<bool> CopyAsync(string sourceHostname, string destinationHostname, IReadOnlyList<string> files)
    {
        if (files is null)
            throw new ScriptApiException("invalid-argument", "A file list is required.");
        var source = await core.ResolveServerAsync(sourceHostname).ConfigureAwait(false);
        var destination = await core.ResolveServerAsync(destinationHostname).ConfigureAwait(false);
        return await TrySubmitAsync(new ServerFileCommand(
            ServerFileOperationKind.Copy, source.Id, "",
            DestinationServerId: destination.Id,
            Paths: System.Collections.Immutable.ImmutableArray.CreateRange(files))).ConfigureAwait(false);
    }

    private async Task<bool> TrySubmitAsync(ServerFileCommand command)
    {
        try
        {
            await core.SubmitAsync(command, "The file operation could not be completed.").ConfigureAwait(false);
            return true;
        }
        catch (ScriptApiException exception) when (exception.Code is
            "file-not-found" or "file-exists" or "path-is-directory" or
            "invalid-file-path" or "missing-file-content" or "file-operation-failed")
        {
            return false;
        }
    }
}
