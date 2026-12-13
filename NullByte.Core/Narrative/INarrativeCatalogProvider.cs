namespace NullByte.Core.Narrative;

/// <summary>Loads validated authored narrative content into Core-owned immutable models.</summary>
public interface INarrativeCatalogProvider
{
    NarrativeCatalog Load();
}
