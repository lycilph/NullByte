using NullByte.ContentEditor;
using NullByte.Core.Domain;
using NullByte.Core.Persistence;
using NullByte.Core.World;

namespace NullByte.ContentEditor.Tests;

public sealed class PlayerStateEditorViewModelTests
{
    [Fact]
    public void Constructor_Shows_skill_rows_until_a_save_is_opened()
    {
        var viewModel = new PlayerStateEditorViewModel(new FakeDialogs());

        Assert.False(viewModel.HasSaveGame);
        Assert.Equal(Enum.GetValues<SkillKind>().Length, viewModel.Skills.Count);
        Assert.All(viewModel.Skills, skill => Assert.Equal(0, skill.Experience));
    }

    [Fact]
    public void Load_edit_and_save_changes_only_player_state()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nullbyte-player-state-{Guid.NewGuid():N}.json");
        try
        {
            var original = CreateSave();
            var serializer = new SaveGameSerializer();
            File.WriteAllText(path, serializer.Serialize(original));
            var dialogs = new FakeDialogs { SelectedFile = path };
            var viewModel = new PlayerStateEditorViewModel(dialogs);

            viewModel.OpenSaveGameCommand.Execute(null);

            Assert.False(viewModel.IsDirty);
            Assert.True(viewModel.HasSaveGame);
            Assert.Equal(original.Player.Money, viewModel.Money);
            Assert.Equal(Enum.GetValues<SkillKind>().Length, viewModel.Skills.Count);

            viewModel.Money = 250_000;
            var hacking = Assert.Single(viewModel.Skills, skill => skill.Kind == SkillKind.Hacking);
            hacking.TargetLevel = 25;
            hacking.SetTargetLevelCommand.Execute(null);
            var networkMap = Assert.Single(viewModel.Programs, program => program.Id == "network-map");
            networkMap.IsOwned = true;
            var profile = Assert.Single(viewModel.Capabilities, capability => capability.Id == "player.profile");
            profile.IsUnlocked = true;

            Assert.Equal("Unlock all", viewModel.CapabilityToggleButtonText);
            viewModel.UnlockAllCapabilitiesCommand.Execute(null);
            Assert.All(viewModel.Capabilities, capability => Assert.True(capability.IsUnlocked));
            Assert.Equal("Unselect all", viewModel.CapabilityToggleButtonText);
            viewModel.UnlockAllCapabilitiesCommand.Execute(null);
            Assert.All(viewModel.Capabilities, capability => Assert.False(capability.IsUnlocked));
            Assert.Equal("Unlock all", viewModel.CapabilityToggleButtonText);
            viewModel.UnlockAllCapabilitiesCommand.Execute(null);
            Assert.All(viewModel.Capabilities, capability => Assert.True(capability.IsUnlocked));
            Assert.Equal("Unselect all", viewModel.CapabilityToggleButtonText);
            Assert.True(viewModel.IsDirty);
            viewModel.SaveCommand.Execute(null);

            var saved = serializer.Deserialize(File.ReadAllText(path));
            Assert.Equal(250_000, saved.Player.Money);
            Assert.True(hacking.CurrentLevel >= 25);
            Assert.Equal(Math.Ceiling(hacking.Experience), hacking.Experience);
            Assert.Contains("network-map", saved.Player.OwnedProgramIds);
            Assert.Contains("player.profile", saved.Narrative.UnlockedCapabilities);
            Assert.All(viewModel.Capabilities, capability => Assert.Contains(capability.Id, saved.Narrative.UnlockedCapabilities));
            AssertServersEqual(original.Servers, saved.Servers);
            Assert.Equal(original.Files, saved.Files);
            Assert.Equal(original.Connections, saved.Connections);
            Assert.False(viewModel.IsDirty);
            Assert.Empty(dialogs.Errors);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void Reload_reads_the_selected_file_and_discards_unsaved_editor_changes()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nullbyte-player-reload-{Guid.NewGuid():N}.json");
        try
        {
            var serializer = new SaveGameSerializer();
            var original = CreateSave();
            File.WriteAllText(path, serializer.Serialize(original));
            var viewModel = new PlayerStateEditorViewModel(new FakeDialogs { SelectedFile = path });
            viewModel.OpenSaveGameCommand.Execute(null);

            viewModel.Money = 123_456;
            Assert.True(viewModel.IsDirty);

            var updated = original with { Player = original.Player with { Money = 789_000 } };
            File.WriteAllText(path, serializer.Serialize(updated));

            viewModel.ReloadCommand.Execute(null);

            Assert.Equal(789_000, viewModel.Money);
            Assert.False(viewModel.IsDirty);
            Assert.Equal(path, viewModel.SavePath);
            Assert.Equal($"Loaded {Path.GetFileName(path)}.", viewModel.Status);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Reload_is_disabled_when_no_save_file_has_been_selected()
    {
        var viewModel = new PlayerStateEditorViewModel(new FakeDialogs());

        Assert.False(viewModel.ReloadCommand.CanExecute(null));
    }

    [Fact]
    public void Invalid_save_does_not_replace_the_current_editor_state()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nullbyte-player-state-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ invalid json");
            var dialogs = new FakeDialogs { SelectedFile = path };
            var viewModel = new PlayerStateEditorViewModel(dialogs);

            viewModel.OpenSaveGameCommand.Execute(null);

            Assert.Null(viewModel.SavePath);
            Assert.False(viewModel.HasSaveGame);
            Assert.Equal(Enum.GetValues<SkillKind>().Length, viewModel.Skills.Count);
            Assert.NotEmpty(dialogs.Errors);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void SaveAs_writes_a_copy_and_keeps_original_unchanged()
    {
        var originalPath = Path.Combine(Path.GetTempPath(), $"nullbyte-player-state-{Guid.NewGuid():N}.json");
        var copyPath = Path.Combine(Path.GetTempPath(), $"nullbyte-player-state-copy-{Guid.NewGuid():N}.json");
        try
        {
            var serializer = new SaveGameSerializer();
            var original = CreateSave();
            File.WriteAllText(originalPath, serializer.Serialize(original));
            var dialogs = new FakeDialogs { SelectedFile = originalPath, SavePath = copyPath };
            var viewModel = new PlayerStateEditorViewModel(dialogs);
            viewModel.OpenSaveGameCommand.Execute(null);
            viewModel.Money = 999_000;
            viewModel.SaveAsCommand.Execute(null);

            Assert.Equal(original.Player.Money, serializer.Deserialize(File.ReadAllText(originalPath)).Player.Money);
            Assert.Equal(999_000, serializer.Deserialize(File.ReadAllText(copyPath)).Player.Money);
            Assert.Equal(copyPath, viewModel.SavePath);
            Assert.False(viewModel.IsDirty);
        }
        finally
        {
            if (File.Exists(originalPath)) File.Delete(originalPath);
            if (File.Exists(copyPath)) File.Delete(copyPath);
        }
    }

    private static void AssertServersEqual(IReadOnlyList<ServerSave> expected, IReadOnlyList<ServerSave> actual)
    {
        Assert.Equal(expected.Count, actual.Count);

        for (var i = 0; i < expected.Count; i++)
        {
            // ServerSave record equality does not compare collection properties by contents.
            // Reuse the actual collections for the record comparison, then compare their contents separately.
            var expectedServer = expected[i];
            var actualServer = actual[i];
            Assert.Equal(expectedServer with { Ports = actualServer.Ports, OpenPorts = actualServer.OpenPorts }, actualServer);
            Assert.Equal(expectedServer.Ports, actualServer.Ports);
            Assert.Equal(expectedServer.OpenPorts, actualServer.OpenPorts);
        }
    }

    private static SaveGame CreateSave()
    {
        var state = InitialGameStateFactory.Create(NarrativeProgressionMode.Tutorial);
        return SaveGameMapper.Capture(state, TimeSpan.Zero, [], DateTimeOffset.UtcNow);
    }

    private sealed class FakeDialogs : IContentEditorDialogService
    {
        public string? SelectedFile { get; init; }
        public string? SavePath { get; init; }
        public List<(string Title, string Message)> Errors { get; } = [];
        public string? SelectContentProjectDirectory() => null;
        public string? SelectSaveGameFile() => SelectedFile;
        public string? SelectSaveGameSavePath(string? currentPath) => SavePath;
        public void ShowError(string title, string message) => Errors.Add((title, message));
    }
}
