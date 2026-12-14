using NullByte.Core.Narrative;
using NullByte.Core.Facts;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class NarrativeCatalogProviderTests
{
    [Fact]
    public void Load_ValidAuthoredContent_MapsNarrativeCatalog()
    {
        using var directory = new TemporaryDirectory();
        WriteContent(directory);

        var catalog = CreateProvider(directory).Load();

        var narrativeEvent = Assert.Single(catalog.Events);
        Assert.Equal("event.first-hack", narrativeEvent.Id);
        Assert.Equal("server.hack-completed", narrativeEvent.FactId);
        Assert.Equal("Hack completed on {targetHostname}: {succeeded}", narrativeEvent.Message);
        Assert.Equal(NarrativeDeliveryScope.Permanent, narrativeEvent.DeliveryScope);
        Assert.Equal(FactPayloadFilterOperator.Equals, Assert.Single(narrativeEvent.Filters).Operator);
        Assert.Equal("n00dles", Assert.Single(catalog.Discoveries).Hostname);
        var dialogue = Assert.Single(catalog.DialogueEntries);
        Assert.Equal(DialogueEntryKind.Scene, dialogue.Kind);
        Assert.Equal("A new signal is available.", dialogue.PendingNotice);
        Assert.Equal("root", Assert.Single(dialogue.Nodes).Id);
    }

    [Fact]
    public void Load_ProductionContent_MapsAuthoredEventsAndDiscoveries()
    {
        var catalog = new NarrativeCatalogProvider().Load();

        Assert.Equal(13, catalog.Events.Length);
        Assert.Equal(3, catalog.Discoveries.Length);
        Assert.Equal(10, catalog.DialogueEntries.Length);
        Assert.Equal(7, catalog.DialogueEntries.Count(entry => entry.Kind == DialogueEntryKind.Topic));
        Assert.Equal(3, catalog.DialogueEntries.Count(entry => entry.Kind == DialogueEntryKind.Scene));
        Assert.Contains(catalog.Events, item => item.Id == "system.network-discovered");
        Assert.Contains(catalog.Events, item => item.Id == "system.first-external-action");
        Assert.Contains(catalog.Discoveries, item => item.Id == "archive.project-profile");
    }

    [Fact]
    public void Load_MapsAuthoredImageCatalog()
    {
        using var directory = new TemporaryDirectory();
        WriteContent(directory, images: """
            {
              "images": [
                { "id": "system.hero", "source": "images/system-hero.png", "altText": "SYSTEM interface artwork." }
              ]
            }
            """);

        var image = Assert.Single(CreateProvider(directory).Load().Images);

        Assert.Equal("system.hero", image.Id);
        Assert.Equal("images/system-hero.png", image.Source);
        Assert.Equal("SYSTEM interface artwork.", image.AltText);
    }

    [Fact]
    public void Load_EventReferencesUnknownFact_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        WriteContent(directory, events: """
            {
              "events": [
                {
                  "id": "event.invalid",
                  "act": "initialization",
                  "category": "network",
                  "factId": "missing.fact",
                  "message": "Something happened."
                }
              ]
            }
            """);

        var exception = Assert.Throws<InvalidDataException>(() => CreateProvider(directory).Load());

        Assert.Contains("missing.fact", exception.Message, StringComparison.Ordinal);
        Assert.Contains("not registered", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_EventUsesUnknownPayloadPlaceholder_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        WriteContent(directory, events: """
            {
              "events": [
                {
                  "id": "event.invalid",
                  "act": "initialization",
                  "category": "network",
                  "factId": "server.hack-completed",
                  "message": "Unexpected value: {unregisteredField}"
                }
              ]
            }
            """);

        var exception = Assert.Throws<InvalidDataException>(() => CreateProvider(directory).Load());

        Assert.Contains("unregisteredField", exception.Message, StringComparison.Ordinal);
        Assert.Contains("not a field", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_FilterUsesUnknownPayloadField_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        WriteContent(directory, events: """
            {
              "events": [
                {
                  "id": "event.invalid",
                  "act": "initialization",
                  "category": "network",
                  "factId": "server.hack-completed",
                  "message": "Hack completed.",
                  "filters": [
                    { "field": "unregisteredField", "operator": "equals", "value": true }
                  ]
                }
              ]
            }
            """);

        var exception = Assert.Throws<InvalidDataException>(() => CreateProvider(directory).Load());

        Assert.Contains("unregisteredField", exception.Message, StringComparison.Ordinal);
    }

    private static NarrativeCatalogProvider CreateProvider(TemporaryDirectory directory) =>
        new(new ContentManifestProvider(directory.GetFilePath("manifest.json")));

    private static void WriteContent(
        TemporaryDirectory directory,
        string? events = null,
        string? discoveries = null,
        string? dialogue = null,
        string? images = null)
    {
        File.WriteAllText(directory.GetFilePath("manifest.json"), """
            {
              "contentId": "nullbyte.test",
              "contentVersion": "1.0.0",
              "progression": "progression.json",
              "narrativeEvents": "events.json",
              "discoveries": "discoveries.json",
              "dialogue": "dialogue.json",
              "images": "images.json"
            }
            """);
        File.WriteAllText(directory.GetFilePath("progression.json"), """
            {
              "capabilities": [],
              "systems": [],
              "milestones": [],
              "programs": []
            }
            """);
        File.WriteAllText(directory.GetFilePath("events.json"), events ?? """
            {
              "events": [
                {
                  "id": "event.first-hack",
                  "act": "initialization",
                  "category": "network",
                  "factId": "server.hack-completed",
                  "message": "Hack completed on {targetHostname}: {succeeded}",
                  "deliveryScope": "permanent",
                  "filters": [
                    { "field": "succeeded", "operator": "equals", "value": true }
                  ]
                }
              ]
            }
            """);
        File.WriteAllText(directory.GetFilePath("discoveries.json"), discoveries ?? """
            {
              "discoveries": [
                {
                  "id": "discovery.profile",
                  "hostname": "n00dles",
                  "path": "etc/profile.txt",
                  "requirement": "optional",
                  "message": "Recovered a profile.",
                  "fileContent": "name=operator"
                }
              ]
            }
            """);
        File.WriteAllText(directory.GetFilePath("images.json"), images ?? """
            { "images": [] }
            """);
        File.WriteAllText(directory.GetFilePath("dialogue.json"), dialogue ?? """
            {
              "entries": [
                {
                  "id": "dialogue.signal",
                  "kind": "scene",
                  "act": "initialization",
                  "category": "system",
                  "title": "Signal",
                  "rootNodeId": "root",
                  "pendingNotice": "A new signal is available.",
                  "nodes": [
                    {
                      "id": "root",
                      "text": "We have detected a signal.",
                      "replies": [],
                      "additions": []
                    }
                  ]
                }
              ]
            }
            """);
    }
}
