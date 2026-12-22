namespace NullByte.Presentation.Settings;

public interface ISettingsService
{
    PresentationSettings Load();

    void Save(PresentationSettings settings);
}
