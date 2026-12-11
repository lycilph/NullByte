namespace NullByte.Core.Gameplay;

/// <summary>Loads the authored program catalog and maps it to Core-owned immutable offers.</summary>
public interface IProgramCatalogProvider
{
    ProgramCatalog Load();
}
