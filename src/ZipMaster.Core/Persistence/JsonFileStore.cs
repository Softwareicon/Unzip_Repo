using System.Text.Json;
using System.Text.Json.Serialization;
using ZipMaster.Core.Services;

namespace ZipMaster.Core.Persistence;

/// <summary>Loads and saves an object as JSON. Writes are atomic; a damaged file is backed up and replaced by defaults.</summary>
public sealed class JsonFileStore<T> where T : class, new()
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true,
    };

    private readonly object _gate = new();

    public JsonFileStore(string filePath)
    {
        FilePath = filePath;
    }

    public string FilePath { get; }

    public T Load()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    return new T();
                }

                var json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<T>(json, Options) ?? new T();
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                AppLog.Warn($"Could not read {FilePath}: {ex.Message}. Defaults will be used.");
                TryBackup();
                return new T();
            }
        }
    }

    public void Save(T value)
    {
        lock (_gate)
        {
            try
            {
                var folder = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
                File.Move(temp, FilePath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Warn($"Could not save {FilePath}: {ex.Message}");
            }
        }
    }

    private void TryBackup()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                File.Copy(FilePath, FilePath + ".damaged", overwrite: true);
            }
        }
        catch (Exception)
        {
            // Best effort only.
        }
    }
}
