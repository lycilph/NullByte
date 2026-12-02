using NullByte.Content;

namespace NullByte.Core.Narrative;

public static class NarrativeContentFactory
{
    private static readonly string ContentPath = Path.Combine("Content", "content.json");

    public static NarrativeContentCatalog CreateDefault()
    {
        var path = Path.Combine(AppContext.BaseDirectory, ContentPath);
        if (!File.Exists(path))
            throw new FileNotFoundException("The narrative content project could not be found.", path);

        return new NarrativeContentLoader().Load(Path.GetDirectoryName(path)!);
    }
}
