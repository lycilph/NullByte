using System.Reflection;

namespace NullByte.ContentEditor.Tests;

public sealed class EditorViewModelTests
{
    [Fact]
    public void ViewModel_LoadsAndSavesDiscoveries()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-editor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));

        try
        {
            File.WriteAllText(Path.Combine(root, "content.json"),
                """{"formatVersion":1,"narrative":{"discoveries":"narrative/discoveries.json"}}""");
            File.WriteAllText(Path.Combine(root, "narrative", "discoveries.json"),
                """{"discoveries":[{"id":"test","hostname":"home","path":"test.log","requirement":"optional","fileContent":"original file body"}]}""");

            var type = typeof(MainWindow).Assembly.GetType("NullByte.ContentEditor.EditorViewModel")!;
            var vm = Activator.CreateInstance(type)!;
            type.GetMethod("Load")!.Invoke(vm, [root]);

            var discoveries = (System.Collections.ICollection)type.GetProperty("Discoveries")!.GetValue(vm)!;
            Assert.Single(discoveries);
            var discovery = discoveries.Cast<object>().Single();
            var contentProperty = discovery.GetType().GetProperty("FileContent")!;
            Assert.Equal("original file body", contentProperty.GetValue(discovery));
            contentProperty.SetValue(discovery, "edited file body");

            type.GetMethod("Save")!.Invoke(vm, []);

            var saved = File.ReadAllText(Path.Combine(root, "narrative", "discoveries.json"));
            Assert.Contains("test", saved);
            Assert.Contains("edited file body", saved);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
