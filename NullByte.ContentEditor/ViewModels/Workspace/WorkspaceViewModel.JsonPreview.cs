using CommunityToolkit.Mvvm.ComponentModel;
using System.Text.Json;
using NullByte.Content.Network;

namespace NullByte.ContentEditor.ViewModels.Workspace;

public partial class WorkspaceViewModel
{
    private static readonly JsonSerializerOptions JsonPreviewOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    [ObservableProperty]
    private string selectedJsonPreview = "Select an item to inspect its JSON.";

    [ObservableProperty]
    private string jsonPreviewStatus = "No item selected";

    private void RefreshJsonPreview()
    {
        if (SelectedRow is null)
        {
            SelectedJsonPreview = "Select an item to inspect its JSON.";
            JsonPreviewStatus = "No item selected";
            return;
        }

        if (contentSession is null || !IsNetworkCatalog)
        {
            SelectedJsonPreview = SelectedRow.JsonPreview;
            JsonPreviewStatus = "Presentation-only sample · not connected to an editable content definition";
            return;
        }

        var networkDraft = contentSession.WorkingCopy.GetFile("network");
        if (networkDraft.CurrentDefinition is not NetworkContentDefinition network)
        {
            SelectedJsonPreview = "The active package does not contain a loaded network definition.";
            JsonPreviewStatus = "Preview unavailable";
            return;
        }

        object? selectedDefinition = SelectedRow.Kind switch
        {
            "Server" => network.Servers.FirstOrDefault(server =>
                server.Hostname.Equals(SelectedRow.Id, StringComparison.OrdinalIgnoreCase)),
            "Connection" => network.Connections.FirstOrDefault(connection =>
                $"{connection.From} → {connection.To}".Equals(SelectedRow.Id, StringComparison.OrdinalIgnoreCase)),
            _ => null
        };

        if (selectedDefinition is null)
        {
            SelectedJsonPreview = "The selected item is no longer present in the active working copy.";
            JsonPreviewStatus = "Preview unavailable";
            return;
        }

        SelectedJsonPreview = JsonSerializer.Serialize(
            selectedDefinition,
            selectedDefinition.GetType(),
            JsonPreviewOptions);
        JsonPreviewStatus = networkDraft.IsDirty
            ? "Unpublished working-copy draft · source file unchanged"
            : "Active package definition · no unpublished changes";
    }
}
