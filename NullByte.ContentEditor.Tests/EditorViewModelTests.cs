using NullByte.ContentEditor;

namespace NullByte.ContentEditor.Tests;

public sealed class EditorViewModelTests
{
    [Fact]
    public void OpenAndSaveCommands_LoadAndPersistDiscoveryFileContent()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-editor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));

        try
        {
            File.WriteAllText(Path.Combine(root, "content.json"),
                """{"formatVersion":1,"narrative":{"discoveries":"narrative/discoveries.json"}}""");
            File.WriteAllText(Path.Combine(root, "narrative", "discoveries.json"),
                """{"discoveries":[{"id":"test","hostname":"home","path":"test.log","requirement":"optional","fileContent":"original file body"}]}""");

            var dialogs = new FakeContentEditorDialogService { SelectedProjectDirectory = root };
            var viewModel = new EditorViewModel(dialogs);

            Assert.False(viewModel.SaveCommand.CanExecute(null));

            viewModel.OpenProjectCommand.Execute(null);

            Assert.Single(viewModel.Discoveries);
            Assert.True(viewModel.SaveCommand.CanExecute(null));
            Assert.Equal("original file body", viewModel.SelectedDiscovery!.FileContent);

            viewModel.SelectedDiscovery.FileContent = "edited file body";
            var n00dles = Assert.Single(viewModel.Network.Nodes.Where(node => node.Hostname == "n00dles"));
            n00dles.MaximumRam = 16;
            viewModel.SaveCommand.Execute(null);

            var saved = File.ReadAllText(Path.Combine(root, "narrative", "discoveries.json"));
            Assert.Contains("test", saved);
            Assert.Contains("edited file body", saved);
            Assert.Contains("Saved 1 narrative discoveries and", viewModel.Status);
            var savedNetwork = File.ReadAllText(Path.Combine(root, "network", "network.json"));
            Assert.Contains("\"maximumRam\": 16", savedNetwork);
            Assert.Empty(dialogs.Errors);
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

        public void ShowError(string title, string message) => Errors.Add((title, message));
    }
}
