namespace Zalohovac.Models;

/// <summary>Trvale nastaveni aplikace (%AppData%\Klenba\settings.json).</summary>
public sealed class AppSettings
{
    public List<SourceEntry> Sources { get; set; } = [];
    public List<string> IgnoredFolders { get; set; } = [];
    public string? LastDriveRoot { get; set; }
    public CollisionPolicy CollisionPolicy { get; set; } = CollisionPolicy.OverwriteIfNewer;
    public bool RemapProfile { get; set; } = true;

    /// <summary>
    /// Vyjimky z explorera zavislosti: absolutni cesta slozky -> true = preskocit, false = zalohovat.
    /// Maji prednost pred pravidly podle nazvu (chranene polozky se nikdy nepreskakuji).
    /// </summary>
    public Dictionary<string, bool> PathOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Jednotlive soubory vyloucene v prohlizeci zdroju (absolutni cesty).</summary>
    public HashSet<string> ExcludedFiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Vlastni cilova slozka zalohy pro kazdy disk: koren disku (E:\) -> slozka (E:\Zalohy\Klenba).</summary>
    public Dictionary<string, string> TargetFolders { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Vlastni obrazek pozadi (kopie v %AppData%\Klenba\backgrounds). Null = vychozi lesni motiv.</summary>
    public string? CustomBackgroundPath { get; set; }

    /// <summary>Jazyk rozhrani: "cs" nebo "en".</summary>
    public string Language { get; set; } = "cs";

    /// <summary>Uzivatel uz prosel pruvodcem prvniho spusteni.</summary>
    public bool OnboardingCompleted { get; set; }

    /// <summary>Ztmaveni pozadi 0..1 (citelnost karet).</summary>
    public double BackgroundDim { get; set; } = 0.5;

    public static readonly string[] DefaultIgnoredFolders =
    [
        // JS / TS / React / Next.js
        "node_modules", ".next", "dist", "build", ".turbo", ".vercel", ".cache", "out",
        // .NET / C#
        "bin", "obj", ".vs", "packages", "TestResults",
        // Flutter / Dart
        ".dart_tool", ".pub-cache", "ephemeral",
        // Obecne / Python
        "__pycache__", ".pytest_cache", "tmp", "temp",
    ];

    /// <summary>Soubory a slozky, ktere se nikdy neignoruji (podpora * zastupnych znaku).</summary>
    public static readonly string[] ProtectedPatterns =
    [
        ".git", ".env", ".env.*", "*.csproj", "*.sln", "package.json", "package-lock.json",
        "pubspec.yaml", "pubspec.lock", "appsettings*.json",
    ];

    public static AppSettings CreateDefault()
    {
        var profile = Zalohovac.Services.AppPaths.UserProfile;
        string P(params string[] parts) => Path.Combine([profile, .. parts]);

        return new AppSettings
        {
            IgnoredFolders = [.. DefaultIgnoredFolders],
            Sources =
            [
                new(P("Desktop", "projekty"), true),
                new(P("Desktop", "Prace"), true),
                new(P("source"), true),
                new(P("Desktop", "škola"), true),
                new(P("Desktop", "skola"), true),
                new(P("Desktop", "Spotify"), true),
                new(P("Documents"), true),
                new(P("Pictures"), true),
                new(P(".claude"), true),
                new(P(".claude.json"), false),
                new(P("AppData", "Roaming", "Claude"), true, "Claude (AppData)"),
                new(P(".ssh"), true),
                new(P(".gitconfig"), false),
            ],
        };
    }
}

public sealed class SourceEntry
{
    public SourceEntry()
    {
    }

    public SourceEntry(string path, bool isDirectory, string? displayName = null, bool isSelected = true)
    {
        Path = path;
        IsDirectory = isDirectory;
        DisplayName = displayName;
        IsSelected = isSelected;
    }

    public string Path { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public string? DisplayName { get; set; }
    public bool IsSelected { get; set; } = true;
}

public enum CollisionPolicy
{
    OverwriteIfNewer,
    OverwriteAll,
    SkipExisting,
}
