namespace NullByte.Services;

public interface ISettingsStore
{
    AppSettings Load();
    void Save(AppSettings settings);
}
