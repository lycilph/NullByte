namespace NullByte.Presentation.Settings;

public interface ISettingsService
{
    PresentationSettings Load();

    void Save(PresentationSettings settings);

    PresentationSettings Update(Func<PresentationSettings, PresentationSettings> update);
}
