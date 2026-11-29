using System.Text.Json;
using System.Text.Json.Serialization;
using Zalohovac.Models;

namespace Zalohovac.Services;

/// <summary>Nacitani a ukladani nastaveni do %AppData%\LesVault\settings.json.</summary>
public sealed class SettingsService
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>%AppData%\Klenba, pripadne slozka z promenne KLENBA_SETTINGS_DIR (oddeleny profil, testy).</summary>
    public static string SettingsDirectory { get; } =
        Environment.GetEnvironmentVariable("KLENBA_SETTINGS_DIR") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Klenba");

    /// <summary>Puvodni umisteni nastaveni (pracovni nazev aplikace) - jednorazova migrace.</summary>
    private static readonly string LegacySettingsPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LesVault", "settings.json");

    public string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath) && File.Exists(LegacySettingsPath))
            {
                Directory.CreateDirectory(SettingsDirectory);
                File.Copy(LegacySettingsPath, SettingsPath);
            }

            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings is not null)
                {
                    if (settings.Sources.Count == 0)
                        settings.Sources = AppSettings.CreateDefault().Sources;
                    if (settings.IgnoredFolders.Count == 0)
                        settings.IgnoredFolders = [.. AppSettings.DefaultIgnoredFolders];
                    settings.PathOverrides = new Dictionary<string, bool>(settings.PathOverrides, StringComparer.OrdinalIgnoreCase);
                    settings.ExcludedFiles = new HashSet<string>(settings.ExcludedFiles, StringComparer.OrdinalIgnoreCase);
                    settings.TargetFolders = new Dictionary<string, string>(settings.TargetFolders, StringComparer.OrdinalIgnoreCase);
                    return settings;
                }
            }
        }
        catch (Exception)
        {
            // poskozene nastaveni -> vychozi hodnoty
        }

        return AppSettings.CreateDefault();
    }

    /// <summary>Nacte nastaveni z libovolneho souboru (import). Vrati null, pokud soubor neni platny.</summary>
    public static AppSettings? TryRead(string path)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions);
            return settings is { Sources.Count: > 0 } ? settings : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static void WriteTo(AppSettings settings, string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(settings, JsonOptions));

    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            var tmp = SettingsPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(tmp, SettingsPath, overwrite: true);
        }
        catch (Exception)
        {
            // ulozeni nastaveni neni kriticke
        }
    }
}
