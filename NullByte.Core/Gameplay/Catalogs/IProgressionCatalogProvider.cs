namespace NullByte.Core.Gameplay.Catalogs;

/// <summary>Loads the authored faction and augmentation catalogues.</summary>
public interface IProgressionCatalogProvider
{
    ProgressionCatalog Load();
}
