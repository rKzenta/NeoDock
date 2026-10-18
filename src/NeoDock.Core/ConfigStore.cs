using System.Text.Json;

namespace NeoDock.Core;

/// <summary>
/// Loads and saves <see cref="AppConfig"/> to a JSON file using source-generated
/// (reflection-free, AOT-safe) serialization.
/// </summary>
public sealed class ConfigStore
{
    private readonly string _path;

    public ConfigStore(string path)
    {
        _path = path;
    }

    public AppConfig Load()
    {
        if (!File.Exists(_path))
        {
            return new AppConfig();
        }

        using var stream = File.OpenRead(_path);
        return JsonSerializer.Deserialize(stream, ConfigJsonContext.Default.AppConfig)
               ?? new AppConfig();
    }

    public void Save(AppConfig config)
    {
        var directory = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _path + ".tmp";
        using (var stream = File.Create(tempPath))
        {
            JsonSerializer.Serialize(stream, config, ConfigJsonContext.Default.AppConfig);
        }

        File.Move(tempPath, _path, overwrite: true);
    }

    public static string GetDefaultPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return System.IO.Path.Combine(appData, "NeoDock", "config.json");
    }
}
