namespace NullByte.ContentEditor.Tests;

public sealed class EditorViewModelTests
{
    [Fact]
    public void OpenAndSaveCommands_LoadAndPersistDiscoveryFileContent()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-editor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));
        Directory.CreateDirectory(Path.Combine(root, "network"));

        try
        {
            File.WriteAllText(Path.Combine(root, "content.json"),
                """{"formatVersion":1,"narrative":{"discoveries":"narrative/discoveries.json","events":"narrative/events.json"},"network":{"definition":"network/network.json"}}""");
            File.WriteAllText(Path.Combine(root, "narrative", "events.json"), """{"events":[{"id":"test.event","act":"initialization","milestoneId":"test.milestone","text":"original event text"}]}""");
            File.WriteAllText(Path.Combine(root, "narrative", "discoveries.json"),
                """{"discoveries":[{"id":"test","hostname":"home","path":"test.log","requirement":"optional","fileContent":"original file body"}]}""");

            File.WriteAllText(Path.Combine(root, "network", "network.json"),
                """{"servers":[{"hostname":"home","maximumMoney":1000,"startingMoney":1000,"minimumSecurity":1,"baseDifficulty":1,"startingSecurity":1,"requiredHackingLevel":1,"growthParameter":1,"maximumRam":8,"hasRootAccess":true},{"hostname":"project-server","maximumMoney":50000,"startingMoney":25000,"minimumSecurity":1,"baseDifficulty":3,"startingSecurity":3,"requiredHackingLevel":1,"growthParameter":30,"maximumRam":4,"hasRootAccess":false}],"connections":[{"from":"home","to":"project-server"}]}""");

            var dialogs = new FakeContentEditorDialogService { SelectedProjectDirectory = root };
            var viewModel = new EditorViewModel(dialogs);

            Assert.False(viewModel.SaveCommand.CanExecute(null));
            Assert.Empty(viewModel.Network.Nodes);

            viewModel.OpenProjectCommand.Execute(null);

            Assert.Single(viewModel.Discoveries);
            Assert.Single(viewModel.Events);
            Assert.Equal("original event text", viewModel.SelectedEvent!.Text);
            var projectServer = Assert.Single(viewModel.Network.Nodes, node => node.Hostname == "project-server");
            Assert.DoesNotContain(viewModel.Network.Nodes, node => node.Hostname == "n00dles");
            Assert.False(viewModel.IsDirty);
            Assert.False(viewModel.SaveCommand.CanExecute(null));
            Assert.Equal("original file body", viewModel.SelectedDiscovery!.FileContent);
            Assert.Equal("NullByte Content Editor", viewModel.WindowTitle);

            viewModel.SelectedDiscovery.FileContent = "edited file body";
            viewModel.SelectedEvent.Text = "edited event text";
            Assert.True(viewModel.IsDirty);
            Assert.True(viewModel.SaveCommand.CanExecute(null));
            Assert.Equal("Modified", viewModel.Status);
            Assert.Equal("NullByte Content Editor *", viewModel.WindowTitle);

            projectServer.MaximumRam = 16;
            viewModel.SaveCommand.Execute(null);

            var savedEvents = File.ReadAllText(Path.Combine(root, "narrative", "events.json"));
            Assert.Contains("edited event text", savedEvents);
            var saved = File.ReadAllText(Path.Combine(root, "narrative", "discoveries.json"));
            Assert.Contains("test", saved);
            Assert.Contains("edited file body", saved);
            Assert.Contains("Saved 1 narrative events, 1 discoveries, 2 servers and", viewModel.Status);
            var savedNetwork = File.ReadAllText(Path.Combine(root, "network", "network.json"));
            Assert.Contains("\"maximumRam\": 16", savedNetwork);
            Assert.False(viewModel.IsDirty);
            Assert.False(viewModel.SaveCommand.CanExecute(null));
            Assert.Equal("NullByte Content Editor", viewModel.WindowTitle);
            Assert.Empty(dialogs.Errors);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void NetworkChanges_MarkEditorDirty()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-editor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));
        Directory.CreateDirectory(Path.Combine(root, "network"));

        try
        {
            File.WriteAllText(Path.Combine(root, "content.json"),
                """{"formatVersion":1,"narrative":{"discoveries":"narrative/discoveries.json","events":"narrative/events.json"},"network":{"definition":"network/network.json"}}""");
            File.WriteAllText(Path.Combine(root, "narrative", "events.json"), """{"events":[]}""");
            File.WriteAllText(Path.Combine(root, "narrative", "discoveries.json"),
                """{"discoveries":[]}""");
            File.WriteAllText(Path.Combine(root, "network", "network.json"),
                """{"servers":[{"hostname":"home","maximumMoney":1000,"startingMoney":1000,"minimumSecurity":1,"baseDifficulty":1,"startingSecurity":1,"requiredHackingLevel":1,"growthParameter":1,"maximumRam":8,"hasRootAccess":true}],"connections":[]}""");

            var dialogs = new FakeContentEditorDialogService { SelectedProjectDirectory = root };
            var viewModel = new EditorViewModel(dialogs);
            viewModel.OpenProjectCommand.Execute(null);

            viewModel.Network.AddServerCommand.Execute(null);

            Assert.True(viewModel.IsDirty);
            Assert.True(viewModel.SaveCommand.CanExecute(null));
            viewModel.SaveCommand.Execute(null);
            Assert.False(viewModel.IsDirty);

            var addedServer = Assert.Single(viewModel.Network.Nodes, node => node.Hostname == "server-1");
            addedServer.MaximumRam = 16;
            Assert.True(viewModel.IsDirty);
            viewModel.SaveCommand.Execute(null);
            Assert.False(viewModel.IsDirty);

            var home = Assert.Single(viewModel.Network.Nodes, node => node.Hostname == "home");
            viewModel.Network.PendingConnection.StartedCommand.Execute(home.Outputs[0]);
            viewModel.Network.PendingConnection.CompletedCommand.Execute(addedServer.Inputs[0]);
            Assert.True(viewModel.IsDirty);
            viewModel.SaveCommand.Execute(null);
            Assert.False(viewModel.IsDirty);

            addedServer.IsSelected = true;
            viewModel.Network.RemoveServerCommand.Execute(null);
            Assert.True(viewModel.IsDirty);
            Assert.DoesNotContain(addedServer, viewModel.Network.Nodes);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void SaveFailure_LeavesEditorDirty()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-editor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));
        Directory.CreateDirectory(Path.Combine(root, "network"));

        try
        {
            File.WriteAllText(Path.Combine(root, "content.json"),
                """{"formatVersion":1,"narrative":{"discoveries":"narrative/discoveries.json","events":"narrative/events.json"},"network":{"definition":"network/network.json"}}""");
            File.WriteAllText(Path.Combine(root, "narrative", "events.json"), """{"events":[]}""");
            File.WriteAllText(Path.Combine(root, "narrative", "discoveries.json"),
                """{"discoveries":[{"id":"test","hostname":"home","path":"test.log","requirement":"optional","fileContent":"body"}]}""");
            File.WriteAllText(Path.Combine(root, "network", "network.json"),
                """{"servers":[{"hostname":"home","maximumMoney":1000,"startingMoney":1000,"minimumSecurity":1,"baseDifficulty":1,"startingSecurity":1,"requiredHackingLevel":1,"growthParameter":1,"maximumRam":8,"hasRootAccess":true}],"connections":[]}""");

            var dialogs = new FakeContentEditorDialogService { SelectedProjectDirectory = root };
            var viewModel = new EditorViewModel(dialogs);
            viewModel.OpenProjectCommand.Execute(null);

            viewModel.SelectedDiscovery!.FileContent = "changed";
            var home = Assert.Single(viewModel.Network.Nodes, node => node.Hostname == "home");
            home.MaximumMoney = 1;
            Assert.True(viewModel.IsDirty);

            viewModel.SaveCommand.Execute(null);

            Assert.True(viewModel.IsDirty);
            Assert.True(viewModel.SaveCommand.CanExecute(null));
            Assert.NotEmpty(dialogs.Errors);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void OpenProjectCommand_DoesNothingWhenDialogIsCancelled()
    {
        var dialogs = new FakeContentEditorDialogService();
        var viewModel = new EditorViewModel(dialogs);

        viewModel.OpenProjectCommand.Execute(null);

        Assert.Empty(viewModel.Discoveries);
        Assert.Equal("Open a content project to begin.", viewModel.Status);
        Assert.Empty(dialogs.Errors);
    }

    private sealed class FakeContentEditorDialogService : IContentEditorDialogService
    {
        public string? SelectedProjectDirectory { get; init; }

        public List<(string Title, string Message)> Errors { get; } = [];

        public string? SelectContentProjectDirectory() => SelectedProjectDirectory;

        public string? SelectSaveGameFile() => null;

        public string? SelectSaveGameSavePath(string? currentPath) => null;

        public void ShowError(string title, string message) => Errors.Add((title, message));
    }
}
