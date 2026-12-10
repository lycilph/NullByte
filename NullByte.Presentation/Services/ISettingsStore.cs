namespace NullByte.Presentation.Services;

public interface ISettingsStore
{
    AppSettings Load();
    void Save(AppSettings settings);
}
