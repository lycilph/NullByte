using System.IO;
using NullByte.Content.Network;
using NullByte.Content.Progression;
using NullByte.ContentEditor.Services.Content;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Tests.Services.Content;

public sealed class ContentSessionServiceTests
{
    [Fact]
    public void OpenPackage_ValidPackage_ReplacesSessionAndPersistsRoot()
    {
        using var packages = new TemporaryPackages();
        var initialRoot = packages.Create("initial", "nullbyte.initial");
        var selectedRoot = packages.Create("selected", "nullbyte.selected");
        var settingsPath = Path.Combine(packages.Root, "settings.json");
        var resolver = new ContentEditorRootResolver(settingsPath);
        var session = new ContentSessionService(initialRoot, resolver);
        var changed = false;
        session.SessionChanged += (_, _) => changed = true;

        session.OpenPackage(Path.Combine(selectedRoot, "manifest.json"));

        Assert.Equal(selectedRoot, session.LoadResult.Root.Path);
        Assert.Equal("nullbyte.selected", session.LoadResult.Root.ContentId);
        Assert.False(session.HasChanges);
        Assert.True(changed);
        Assert.Equal(selectedRoot, resolver.Resolve([], packages.CreateDirectory("executable"), packages.CreateDirectory("working")));
    }

    [Fact]
    public void OpenPackage_InvalidPackage_PreservesCurrentSessionAndDrafts()
    {
        using var packages = new TemporaryPackages();
        var initialRoot = packages.Create("initial", "nullbyte.initial");
        var invalidRoot = packages.Create("invalid", "nullbyte.invalid", malformedNetwork: true);
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));
        var session = new ContentSessionService(initialRoot, resolver);
        var originalLoad = session.LoadResult;
        var originalWorkingCopy = session.WorkingCopy;
        session.WorkingCopy.GetFile("network").MarkItemDirty("draft-server");

        Assert.Throws<InvalidDataException>(() =>
            session.OpenPackage(Path.Combine(invalidRoot, "manifest.json")));

        Assert.Same(originalLoad, session.LoadResult);
        Assert.Same(originalWorkingCopy, session.WorkingCopy);
        Assert.True(session.HasChanges);
        Assert.Null(resolver.Resolve([], packages.CreateDirectory("executable"), packages.CreateDirectory("working")));
    }

    [Fact]
    public void Constructor_InvalidNetwork_ExposesStructuredValidationProblems()
    {
        using var packages = new TemporaryPackages();
        var initialRoot = packages.Create("invalid-network", "nullbyte.invalid", invalidNetwork: true);
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));

        var session = new ContentSessionService(initialRoot, resolver);

        var problem = Assert.Single(session.Problems);
        Assert.Equal(ContentProblemSeverity.Error, problem.Severity);
        Assert.Equal("network.homeServer.count", problem.Code);
        Assert.Equal("network", problem.FileKey);
        Assert.Equal(Path.Combine(initialRoot, "network.json"), problem.FilePath);
        Assert.Equal("servers", problem.Path);
        Assert.Null(problem.ItemId);
    }

    [Fact]
    public void Constructor_InvalidProgression_ExposesStructuredValidationProblems()
    {
        using var packages = new TemporaryPackages();
        var root = packages.Create("invalid-progression", "nullbyte.invalid-progression");
        File.WriteAllText(Path.Combine(root, "progression.json"),
            """{"capabilities":[{"id":"","name":""}],"systems":[],"milestones":[],"programs":[]}""");
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));

        var session = new ContentSessionService(root, resolver);

        Assert.Contains(session.Problems, problem =>
            problem.FileKey == "progression" && problem.Code == "progression.id.required");
        Assert.Contains(session.Problems, problem =>
            problem.FileKey == "progression" && problem.Code == "progression.name.required");
    }

    [Fact]
    public void Constructor_MalformedNetworkWithNullEndpoints_ExposesProblemsWithoutThrowing()
    {
        using var packages = new TemporaryPackages();
        var root = packages.Create("null-endpoints", "nullbyte.null-endpoints");
        File.WriteAllText(Path.Combine(root, "network.json"),
            """{"servers":[{"hostname":"home","isHomeServer":true,"minimumSecurity":1,"startingSecurity":1,"requiredHackingLevel":1}],"connections":[{"from":null,"to":null}]}""");
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));

        var session = new ContentSessionService(root, resolver);

        Assert.Contains(session.Problems, problem => problem.Code == "connection.from.unknown");
        Assert.Contains(session.Problems, problem => problem.Code == "connection.to.unknown");
    }

    [Fact]
    public void Constructor_MalformedNetworkWithNullEntries_ExposesProblemsWithoutThrowing()
    {
        using var packages = new TemporaryPackages();
        var root = packages.Create("null-entries", "nullbyte.null-entries");
        File.WriteAllText(Path.Combine(root, "network.json"),
            """{"servers":[null,{"hostname":"home","isHomeServer":true,"minimumSecurity":1,"startingSecurity":1,"requiredHackingLevel":1}],"connections":[null,{"from":null,"to":null}]}""");
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));

        var session = new ContentSessionService(root, resolver);

        Assert.Contains(session.Problems, problem => problem.Code == "server.required");
        Assert.Contains(session.Problems, problem => problem.Code == "connection.required");
        Assert.Contains(session.Problems, problem => problem.Code == "connection.from.unknown");
        Assert.Contains(session.Problems, problem => problem.Code == "connection.to.unknown");
    }

    [Fact]
    public void WorkingCopyDefinitionChanged_RevalidatesAndClearsResolvedProblems()
    {
        using var packages = new TemporaryPackages();
        var initialRoot = packages.Create("initial", "nullbyte.initial");
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));
        var session = new ContentSessionService(initialRoot, resolver);
        var draft = session.WorkingCopy.GetFile("network");

        draft.ReplaceDefinition(new NetworkContentDefinition(), "home");

        Assert.Contains(session.Problems, problem => problem.Code == "network.homeServer.count");

        draft.ReplaceDefinition(new NetworkContentDefinition
        {
            Servers =
            [
                new ServerDefinition
                {
                    Hostname = "home",
                    IsHomeServer = true,
                    MinimumSecurity = 1,
                    StartingSecurity = 1,
                    RequiredHackingLevel = 1
                }
            ]
        }, "home");

        Assert.Empty(session.Problems);
        Assert.Empty(session.NetworkValidationErrors);
    }

    [Fact]
    public void Publish_ValidDirtyNetwork_WritesFileAndClearsDirtyState()
    {
        using var packages = new TemporaryPackages();
        var initialRoot = packages.Create("publish", "nullbyte.publish");
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));
        var session = new ContentSessionService(initialRoot, resolver);
        var draft = session.WorkingCopy.GetFile("network");

        draft.ReplaceDefinition(new NetworkContentDefinition
        {
            Servers =
            [
                new ServerDefinition
                {
                    Hostname = "updated-home",
                    IsHomeServer = true,
                    MinimumSecurity = 1,
                    StartingSecurity = 1,
                    RequiredHackingLevel = 1
                }
            ]
        }, "updated-home");

        var result = session.Publish(acknowledgedValidationRevision: -1);

        var fileResult = Assert.Single(result.Files);
        Assert.Equal(ContentPublishFileStatus.Published, fileResult.Status);
        Assert.False(draft.IsDirty);
        Assert.False(session.HasChanges);
        Assert.Contains("updated-home", File.ReadAllText(Path.Combine(initialRoot, "network.json")));
    }

    [Fact]
    public void Publish_FileWithValidationErrors_BlocksOnlyThatFileAndKeepsDraft()
    {
        using var packages = new TemporaryPackages();
        var initialRoot = packages.Create("blocked-publish", "nullbyte.blocked");
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));
        var session = new ContentSessionService(initialRoot, resolver);
        var draft = session.WorkingCopy.GetFile("network");
        draft.ReplaceDefinition(new NetworkContentDefinition());

        var result = session.Publish(acknowledgedValidationRevision: -1);

        var fileResult = Assert.Single(result.Files);
        Assert.Equal(ContentPublishFileStatus.BlockedByErrors, fileResult.Status);
        Assert.True(draft.IsDirty);
        Assert.Contains("\"hostname\":\"home\"", File.ReadAllText(Path.Combine(initialRoot, "network.json")));
    }

    [Fact]
    public void Publish_InvalidNetworkAndValidProgression_PublishesFilesIndependently()
    {
        using var packages = new TemporaryPackages();
        var root = packages.Create("mixed-publish", "nullbyte.mixed");
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));
        var session = new ContentSessionService(root, resolver);
        var networkDraft = session.WorkingCopy.GetFile("network");
        var progressionDraft = session.WorkingCopy.GetFile("progression");

        networkDraft.ReplaceDefinition(new NetworkContentDefinition());
        progressionDraft.ReplaceDefinition(new ProgressionContentDefinition());

        var result = session.Publish(acknowledgedValidationRevision: -1);

        Assert.Collection(
            result.Files,
            networkResult => Assert.Equal(ContentPublishFileStatus.BlockedByErrors, networkResult.Status),
            progressionResult => Assert.Equal(ContentPublishFileStatus.Published, progressionResult.Status));
        Assert.True(networkDraft.IsDirty);
        Assert.False(progressionDraft.IsDirty);
        Assert.True(session.HasChanges);
        Assert.Contains("\"hostname\":\"home\"", File.ReadAllText(Path.Combine(root, "network.json")));
        Assert.Contains(Environment.NewLine + "  \"capabilities\"", File.ReadAllText(Path.Combine(root, "progression.json")));
    }

    [Fact]
    public void Publish_SourceDestinationUnavailable_FailsAndPreservesDraft()
    {
        using var packages = new TemporaryPackages();
        var root = packages.Create("failed-publish", "nullbyte.failed");
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));
        var session = new ContentSessionService(root, resolver);
        var draft = session.WorkingCopy.GetFile("network");
        draft.ReplaceDefinition(new NetworkContentDefinition
        {
            Servers =
            [
                new ServerDefinition
                {
                    Hostname = "replacement-home",
                    IsHomeServer = true,
                    MinimumSecurity = 1,
                    StartingSecurity = 1,
                    RequiredHackingLevel = 1
                }
            ]
        }, "replacement-home");

        var destination = Path.Combine(root, "network.json");
        File.Delete(destination);
        Directory.CreateDirectory(destination);

        var result = session.Publish(acknowledgedValidationRevision: -1);

        var fileResult = Assert.Single(result.Files);
        Assert.Equal(ContentPublishFileStatus.Conflict, fileResult.Status);
        Assert.True(draft.IsDirty);
        Assert.True(session.HasChanges);
        Assert.Empty(Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories));
    }


    [Fact]
    public void Publish_ManifestIdentityChanges_ReportsConflictAndPreservesSource()
    {
        using var packages = new TemporaryPackages();
        var root = packages.Create("manifest-conflict", "nullbyte.manifest-conflict");
        var session = new ContentSessionService(
            root, new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json")));
        session.WorkingCopy.GetFile("network").ReplaceDefinition(new NetworkContentDefinition
        {
            Servers =
            [
                new ServerDefinition
                {
                    Hostname = "replacement-home",
                    IsHomeServer = true,
                    MinimumSecurity = 1,
                    StartingSecurity = 1,
                    RequiredHackingLevel = 1
                }
            ]
        });

        var manifestPath = Path.Combine(root, "manifest.json");
        File.WriteAllText(manifestPath, File.ReadAllText(manifestPath).Replace("1.0.0", "2.0.0"));

        var result = session.Publish(-1);

        Assert.Equal(ContentPublishFileStatus.Conflict, Assert.Single(result.Files).Status);
        Assert.Contains("\"hostname\":\"home\"", File.ReadAllText(Path.Combine(root, "network.json")));
        Assert.Contains(session.OutputEntries, entry => entry.Category == "Conflict");
        Assert.True(session.HasChanges);
    }

    [Fact]
    public void Publish_SourceFileChanges_RequiresReloadAndReloadRestoresPublishing()
    {
        using var packages = new TemporaryPackages();
        var root = packages.Create("source-conflict", "nullbyte.source-conflict");
        var manifestPath = Path.Combine(root, "manifest.json");
        var session = new ContentSessionService(
            root, new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json")));
        session.WorkingCopy.GetFile("network").ReplaceDefinition(new NetworkContentDefinition
        {
            Servers =
            [
                new ServerDefinition
                {
                    Hostname = "replacement-home",
                    IsHomeServer = true,
                    MinimumSecurity = 1,
                    StartingSecurity = 1,
                    RequiredHackingLevel = 1
                }
            ]
        });

        File.WriteAllText(Path.Combine(root, "network.json"),
            """{"servers":[{"hostname":"external-home","isHomeServer":true,"minimumSecurity":1,"startingSecurity":1,"requiredHackingLevel":1}],"connections":[]}""");

        var conflict = session.Publish(-1);

        Assert.Equal(ContentPublishFileStatus.Conflict, Assert.Single(conflict.Files).Status);
        Assert.Contains("external-home", File.ReadAllText(Path.Combine(root, "network.json")));
        Assert.True(session.HasChanges);

        var blockedUntilReload = session.Publish(-1);
        Assert.Equal(ContentPublishFileStatus.Conflict, Assert.Single(blockedUntilReload.Files).Status);

        session.OpenPackage(manifestPath);
        Assert.False(session.HasChanges);
        session.WorkingCopy.GetFile("network").ReplaceDefinition(new NetworkContentDefinition
        {
            Servers =
            [
                new ServerDefinition
                {
                    Hostname = "reloaded-home",
                    IsHomeServer = true,
                    MinimumSecurity = 1,
                    StartingSecurity = 1,
                    RequiredHackingLevel = 1
                }
            ]
        });

        var published = session.Publish(-1);

        Assert.Equal(ContentPublishFileStatus.Published, Assert.Single(published.Files).Status);
        Assert.Contains("reloaded-home", File.ReadAllText(Path.Combine(root, "network.json")));
        Assert.Contains(session.OutputEntries, entry => entry.Category == "Load");
        Assert.Contains(session.OutputEntries, entry => entry.Category == "Published");
    }


    [Fact]
    public void Publish_UnreachableServerWarning_RequiresAcknowledgementForCurrentRevision()
    {
        using var packages = new TemporaryPackages();
        var root = packages.Create("warning-publish", "nullbyte.warning");
        var session = new ContentSessionService(
            root, new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json")));
        var draft = session.WorkingCopy.GetFile("network");

        draft.ReplaceDefinition(CreateNetworkWithUnreachableServer("isolated-one"));
        var firstRevision = session.ValidationRevision;
        var warning = Assert.Single(session.Problems);
        Assert.Equal(ContentProblemSeverity.Warning, warning.Severity);
        Assert.Equal("editor.network.server.unreachable", warning.Code);

        draft.ReplaceDefinition(CreateNetworkWithUnreachableServer("isolated-two"));

        var staleAcknowledgement = session.Publish(firstRevision);

        Assert.Equal(
            ContentPublishFileStatus.WarningAcknowledgementRequired,
            Assert.Single(staleAcknowledgement.Files).Status);
        Assert.True(draft.IsDirty);

        var acknowledged = session.Publish(session.ValidationRevision);

        Assert.Equal(ContentPublishFileStatus.Published, Assert.Single(acknowledged.Files).Status);
        Assert.False(draft.IsDirty);
        Assert.Contains(session.OutputEntries, entry => entry.Category == "Warning acknowledgement required");
    }

    private static NetworkContentDefinition CreateNetworkWithUnreachableServer(string unreachableHostname) =>
        new()
        {
            Servers =
            [
                new ServerDefinition
                {
                    Hostname = "home",
                    IsHomeServer = true,
                    MinimumSecurity = 1,
                    StartingSecurity = 1,
                    RequiredHackingLevel = 1
                },
                new ServerDefinition
                {
                    Hostname = unreachableHostname,
                    MinimumSecurity = 1,
                    StartingSecurity = 1,
                    RequiredHackingLevel = 1
                }
            ]
        };

    private sealed class TemporaryPackages : IDisposable
    {
        public TemporaryPackages()
        {
            Root = Path.Combine(Path.GetTempPath(), "NullByte.ContentEditor.SessionTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public string CreateDirectory(string name)
        {
            var path = Path.Combine(Root, name);
            Directory.CreateDirectory(path);
            return path;
        }

        public string Create(string name, string contentId, bool malformedNetwork = false, bool invalidNetwork = false)
        {
            var root = CreateDirectory(name);
            Write(root, "manifest.json", $$"""
            {
              "formatVersion": 1,
              "contentId": "{{contentId}}",
              "contentVersion": "1.0.0",
              "network": "network.json",
              "progression": "progression.json",
              "narrativeEvents": "narrative/events.json",
              "discoveries": "narrative/discoveries.json",
              "dialogue": "narrative/dialogue.json",
              "images": "narrative/images.json"
            }
            """);
            Write(root, "network.json", malformedNetwork
                ? "{ invalid"
                : invalidNetwork
                    ? """{"servers":[],"connections":[]}"""
                    : """{"servers":[{"hostname":"home","isHomeServer":true,"minimumSecurity":1,"startingSecurity":1,"requiredHackingLevel":1}],"connections":[]}""");
            Write(root, "progression.json", """{"capabilities":[],"systems":[],"milestones":[],"programs":[]}""");
            Write(root, "narrative/events.json", """{"events":[]}""");
            Write(root, "narrative/discoveries.json", """{"discoveries":[]}""");
            Write(root, "narrative/dialogue.json", """{"entries":[]}""");
            Write(root, "narrative/images.json", """{"images":[]}""");
            return root;
        }

        private static void Write(string root, string relativePath, string value)
        {
            var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, value);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
