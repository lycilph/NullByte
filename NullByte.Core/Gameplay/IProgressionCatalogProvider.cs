namespace NullByte.Core.Gameplay;

/// <summary>Loads the authored faction and augmentation catalogues.</summary>
public interface IProgressionCatalogProvider
{
    ProgressionCatalog Load();
}
