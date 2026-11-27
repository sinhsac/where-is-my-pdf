using System.Text.Json;

namespace WhereIsMyPdf.Core.Services;

public sealed class AppSettings
{
    public string Language { get; set; } = "en";
    public bool LiveSearch { get; set; } = true;
    public bool ShowPreviewPane { get; set; } = true;
    public bool IncludeSubfolders { get; set; } = true;
    public int WindowWidth { get; set; } = 1280;
    public int WindowHeight { get; set; } = 780;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static AppSettings Load(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                string json = File.ReadAllText(filePath);
                return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
        }
        catch
        {
            // Fall back to defaults on corrupted config
        }

        return new AppSettings();
    }

    public void Save(string filePath)
    {
        try
        {
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(filePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Non-fatal if settings path is read-only
        }
    }
}

public static class AppPaths
{
    /// <summary>
    /// Uses a portable <c>data/</c> directory next to the executable if writable;
    /// otherwise falls back to <c>%LocalAppData%/WhereIsMyPdf</c>.
    /// </summary>
    public static string GetDataDirectory()
    {
        string portableDir = Path.Combine(AppContext.BaseDirectory, "data");
        if (TryEnsureWritable(portableDir))
        {
            return portableDir;
        }

        string appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WhereIsMyPdf");
        Directory.CreateDirectory(appData);
        return appData;
    }

    public static string GetDatabasePath() => Path.Combine(GetDataDirectory(), "where-is-my-pdf.db");
    public static string GetSettingsPath() => Path.Combine(GetDataDirectory(), "settings.json");

    private static bool TryEnsureWritable(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            string probe = Path.Combine(directory, $".write_test_{Guid.NewGuid():N}");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
