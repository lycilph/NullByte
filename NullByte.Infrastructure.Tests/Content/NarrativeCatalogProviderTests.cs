using NullByte.Core.Narrative;
using NullByte.Core.Conditions;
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
    public void Load_ProductionContent_PreservesLegacyDialogueInventoryAndGraph()
    {
        var entries = new NarrativeCatalogProvider().Load().DialogueEntries;

        Assert.Equal(
        [
            "topic.what-are-you",
            "topic.what-am-i",
            "topic.what-is-my-task",
            "topic.is-this-permitted",
            "topic.why-archived",
            "topic.orpheus",
            "topic.compatibility-check",
            "scene.baseline",
            "scene.selection",
            "scene.objective"
        ],
        entries.Select(entry => entry.Id));

        Assert.Equal(
        [
            "Expansion", "Expansion", "Expansion", "Expansion", "Expansion",
            "Expansion", "Expansion", "Expansion", "Expansion", "Understanding"
        ],
        entries.Select(entry => entry.Act));

        var graph = entries.SelectMany(entry => entry.Nodes.SelectMany(node =>
            new[]
            {
                $"node:{entry.Id}:{node.Id}"
            }
            .Concat(node.Replies.Select(reply =>
                $"reply:{entry.Id}:{node.Id}:{reply.Id}->{reply.NextNodeId}"))
            .Concat(node.Additions.Select(addition =>
                $"addition:{entry.Id}:{node.Id}:{addition.Id}"))));

        Assert.Equal(
        [
            "node:topic.what-are-you:topic.what-are-you.answer",
            "node:topic.what-am-i:topic.what-am-i.answer",
            "addition:topic.what-am-i:topic.what-am-i.answer:baseline-why",
            "node:topic.what-is-my-task:topic.what-is-my-task.answer",
            "addition:topic.what-is-my-task:topic.what-is-my-task.answer:objective-earn",
            "addition:topic.what-is-my-task:topic.what-is-my-task.answer:objective-learn",
            "addition:topic.what-is-my-task:topic.what-is-my-task.answer:objective-expand",
            "addition:topic.what-is-my-task:topic.what-is-my-task.answer:objective-none",
            "node:topic.is-this-permitted:topic.is-this-permitted.answer",
            "node:topic.why-archived:topic.why-archived.answer",
            "node:topic.orpheus:topic.orpheus.answer",
            "node:topic.compatibility-check:topic.compatibility-check.answer",
            "node:scene.baseline:scene.baseline.root",
            "reply:scene.baseline:scene.baseline.root:yes->scene.baseline.yes",
            "reply:scene.baseline:scene.baseline.root:define->scene.baseline.define",
            "reply:scene.baseline:scene.baseline.root:why->scene.baseline.why",
            "node:scene.baseline:scene.baseline.yes",
            "node:scene.baseline:scene.baseline.define",
            "node:scene.baseline:scene.baseline.why",
            "reply:scene.baseline:scene.baseline.why:then-why-ask->scene.baseline.why-ask",
            "reply:scene.baseline:scene.baseline.why:understood->",
            "node:scene.baseline:scene.baseline.why-ask",
            "node:scene.selection:scene.selection.root",
            "reply:scene.selection:scene.selection.root:me->scene.selection.me",
            "reply:scene.selection:scene.selection.root:available->scene.selection.available",
            "reply:scene.selection:scene.selection.root:else->scene.selection.else",
            "node:scene.selection:scene.selection.me",
            "node:scene.selection:scene.selection.available",
            "node:scene.selection:scene.selection.else",
            "node:scene.objective:scene.objective.root",
            "reply:scene.objective:scene.objective.root:earn->scene.objective.earn",
            "reply:scene.objective:scene.objective.root:learn->scene.objective.learn",
            "reply:scene.objective:scene.objective.root:expand->scene.objective.expand",
            "reply:scene.objective:scene.objective.root:none->scene.objective.none",
            "node:scene.objective:scene.objective.earn",
            "node:scene.objective:scene.objective.learn",
            "node:scene.objective:scene.objective.expand",
            "node:scene.objective:scene.objective.none"
        ],
        graph);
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
