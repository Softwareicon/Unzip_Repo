namespace ZipMaster.Core.Persistence;

/// <summary>Holds the current settings and persists every change immediately.</summary>
public sealed class SettingsService
{
    private readonly JsonFileStore<AppSettings> _store;

    public SettingsService(string dataFolder)
    {
        _store = new JsonFileStore<AppSettings>(Path.Combine(dataFolder, "settings.json"));
        Current = _store.Load();
    }

    public AppSettings Current { get; private set; }

    public string FilePath => _store.FilePath;

    public event EventHandler? Changed;

    public void Save()
    {
        _store.Save(Current);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Update(Action<AppSettings> change)
    {
        change(Current);
        Save();
    }

    public void ResetToDefaults()
    {
        Current = new AppSettings();
        Save();
    }
}
