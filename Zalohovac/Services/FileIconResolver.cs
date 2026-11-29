using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Media;
using Zalohovac.Models;
using Zalohovac.Themes;

namespace Zalohovac.Services;

/// <summary>
/// VS Code / Material Icon Theme styl: pro soubor nebo slozku vrati vektorovou geometrii a barvu.
/// Geometrie se berou z Assets/FileIcons.axaml.
/// </summary>
public static class FileIconResolver
{
    private static readonly ConcurrentDictionary<string, FileIconInfo> Cache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, FileIconInfo> FolderCache = new(StringComparer.OrdinalIgnoreCase);

    private const string AccentHex = "#B9DAE0";
    private const string MistHex = "#8DBFC5";

    private static readonly Dictionary<string, (string Key, string Hex, string? Label)> ByExtension =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".cs"] = ("IconFileCSharp", "#A855F7", "C#"),
            [".csproj"] = ("IconFileDotNet", "#818CF8", ".NET"),
            [".sln"] = ("IconFileDotNet", "#818CF8", ".NET"),
            [".slnx"] = ("IconFileDotNet", "#818CF8", ".NET"),
            [".axaml"] = ("IconFileDotNet", "#818CF8", "AXAML"),
            [".xaml"] = ("IconFileDotNet", "#818CF8", "XAML"),
            [".props"] = ("IconFileDotNet", "#818CF8", "MSBUILD"),
            [".targets"] = ("IconFileDotNet", "#818CF8", "MSBUILD"),
            [".tsx"] = ("IconFileReact", "#38BDF8", "TSX"),
            [".jsx"] = ("IconFileReact", "#38BDF8", "JSX"),
            [".ts"] = ("IconFileTypeScript", "#38BDF8", "TS"),
            [".mts"] = ("IconFileTypeScript", "#38BDF8", "TS"),
            [".cts"] = ("IconFileTypeScript", "#38BDF8", "TS"),
            [".js"] = ("IconFileJavaScript", "#FACC15", "JS"),
            [".mjs"] = ("IconFileJavaScript", "#FACC15", "JS"),
            [".cjs"] = ("IconFileJavaScript", "#FACC15", "JS"),
            [".html"] = ("IconFileHtml", "#FB923C", "HTML"),
            [".htm"] = ("IconFileHtml", "#FB923C", "HTML"),
            [".css"] = ("IconFileCss", "#60A5FA", "CSS"),
            [".scss"] = ("IconFileCss", "#60A5FA", "SCSS"),
            [".sass"] = ("IconFileCss", "#60A5FA", "SASS"),
            [".less"] = ("IconFileCss", "#60A5FA", "LESS"),
            [".tailwind"] = ("IconFileCss", "#60A5FA", "TW"),
            [".dart"] = ("IconFileFlutter", "#22D3EE", "DART"),
            [".json"] = ("IconFileJson", "#EAB308", "JSON"),
            [".jsonl"] = ("IconFileJson", "#EAB308", "JSONL"),
            [".jsonc"] = ("IconFileJson", "#EAB308", "JSONC"),
            [".pub"] = ("IconFileSshKey", "#34D399", "SSH"),
            [".pem"] = ("IconFileSshKey", "#34D399", "KEY"),
            [".sql"] = ("IconFileDatabase", "#38BDF8", "SQL"),
            [".db"] = ("IconFileDatabase", "#38BDF8", "DB"),
            [".sqlite"] = ("IconFileDatabase", "#38BDF8", "SQLITE"),
            [".sqlite3"] = ("IconFileDatabase", "#38BDF8", "SQLITE"),
            [".md"] = ("IconFileMarkdown", "#94A3B8", "MD"),
            [".mdx"] = ("IconFileMarkdown", "#94A3B8", "MDX"),
            [".txt"] = ("IconFileMarkdown", "#94A3B8", "TXT"),
            [".log"] = ("IconFileMarkdown", "#94A3B8", "LOG"),
            [".pdf"] = ("IconFilePdf", "#F87171", "PDF"),
            [".doc"] = ("IconFileDocument", "#60A5FA", "DOC"),
            [".docx"] = ("IconFileDocument", "#60A5FA", "DOCX"),
            [".odt"] = ("IconFileDocument", "#60A5FA", "ODT"),
            [".rtf"] = ("IconFileDocument", "#60A5FA", "RTF"),
            [".xls"] = ("IconFileDocument", "#4ADE80", "XLS"),
            [".xlsx"] = ("IconFileDocument", "#4ADE80", "XLSX"),
            [".csv"] = ("IconFileDocument", "#4ADE80", "CSV"),
            [".ppt"] = ("IconFileDocument", "#FB923C", "PPT"),
            [".pptx"] = ("IconFileDocument", "#FB923C", "PPTX"),
            [".png"] = ("IconFileImage", "#4ADE80", "PNG"),
            [".jpg"] = ("IconFileImage", "#4ADE80", "JPG"),
            [".jpeg"] = ("IconFileImage", "#4ADE80", "JPEG"),
            [".webp"] = ("IconFileImage", "#4ADE80", "WEBP"),
            [".gif"] = ("IconFileImage", "#4ADE80", "GIF"),
            [".bmp"] = ("IconFileImage", "#4ADE80", "BMP"),
            [".ico"] = ("IconFileImage", "#4ADE80", "ICO"),
            [".heic"] = ("IconFileImage", "#4ADE80", "HEIC"),
            [".svg"] = ("IconFileImage", "#4ADE80", "SVG"),
            [".mp3"] = ("IconFileAudio", "#22C55E", "MP3"),
            [".wav"] = ("IconFileAudio", "#22C55E", "WAV"),
            [".flac"] = ("IconFileAudio", "#22C55E", "FLAC"),
            [".ogg"] = ("IconFileAudio", "#22C55E", "OGG"),
            [".m4a"] = ("IconFileAudio", "#22C55E", "M4A"),
            [".py"] = ("IconFileGeneric", "#60A5FA", "PY"),
            [".rs"] = ("IconFileGeneric", "#F97316", "RS"),
            [".java"] = ("IconFileGeneric", "#F87171", "JAVA"),
            [".kt"] = ("IconFileGeneric", "#A855F7", "KT"),
            [".swift"] = ("IconFileGeneric", "#FB923C", "SWIFT"),
            [".php"] = ("IconFileGeneric", "#818CF8", "PHP"),
            [".go"] = ("IconFileGeneric", "#22D3EE", "GO"),
            [".zip"] = ("IconFileArchive", "#D97706", "ZIP"),
            [".7z"] = ("IconFileArchive", "#D97706", "7Z"),
            [".rar"] = ("IconFileArchive", "#D97706", "RAR"),
            [".tar"] = ("IconFileArchive", "#D97706", "TAR"),
            [".gz"] = ("IconFileArchive", "#D97706", "GZ"),
            [".tgz"] = ("IconFileArchive", "#D97706", "TGZ"),
        };

    private static readonly Dictionary<string, (string Key, string Hex, string Label)> ByFileName =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".gitconfig"] = ("IconFileGit", "#F97316", "GIT"),
            [".gitignore"] = ("IconFileGit", "#F97316", "GIT"),
            [".gitattributes"] = ("IconFileGit", "#F97316", "GIT"),
            [".gitmodules"] = ("IconFileGit", "#F97316", "GIT"),
            [".git"] = ("IconFileGit", "#F97316", "GIT"),
            ["id_ed25519"] = ("IconFileSshKey", "#34D399", "SSH"),
            ["id_rsa"] = ("IconFileSshKey", "#34D399", "SSH"),
            ["id_ecdsa"] = ("IconFileSshKey", "#34D399", "SSH"),
            ["known_hosts"] = ("IconFileSshKey", "#34D399", "SSH"),
            ["known_hosts.old"] = ("IconFileSshKey", "#34D399", "SSH"),
            ["authorized_keys"] = ("IconFileSshKey", "#34D399", "SSH"),
            ["pubspec.yaml"] = ("IconFileFlutter", "#22D3EE", "PUBSPEC"),
            ["pubspec.lock"] = ("IconFileFlutter", "#22D3EE", "PUBSPEC"),
            [".claude.json"] = ("IconFileJson", "#EAB308", "JSON"),
        };

    private static readonly Dictionary<string, (string Key, string Hex, string Label)> ByFolderName =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["projekty"] = ("IconFolderCode", AccentHex, "Kód"),
            ["source"] = ("IconFolderCode", AccentHex, "Kód"),
            ["repos"] = ("IconFolderCode", AccentHex, "Kód"),
            ["src"] = ("IconFolderCode", AccentHex, "Zdroje"),
            ["prace"] = ("IconFolderWork", "#38BDF8", "Práce"),
            ["práce"] = ("IconFolderWork", "#38BDF8", "Práce"),
            ["škola"] = ("IconFolderSchool", "#FBBF24", "Škola"),
            ["skola"] = ("IconFolderSchool", "#FBBF24", "Škola"),
            ["documents"] = ("IconFolderDocs", "#60A5FA", "Dokumenty"),
            ["dokumenty"] = ("IconFolderDocs", "#60A5FA", "Dokumenty"),
            ["pictures"] = ("IconFolderImages", "#34D399", "Obrázky"),
            ["obrázky"] = ("IconFolderImages", "#34D399", "Obrázky"),
            ["screenshots"] = ("IconFolderImages", "#34D399", "Screenshots"),
            ["snímky obrazovky"] = ("IconFolderImages", "#34D399", "Screenshots"),
            ["wallpapers"] = ("IconFolderImages", "#34D399", "Obrázky"),
            ["spotify"] = ("IconFolderMusic", "#22C55E", "Hudba"),
            ["music"] = ("IconFolderMusic", "#22C55E", "Hudba"),
            ["hudba"] = ("IconFolderMusic", "#22C55E", "Hudba"),
            [".claude"] = ("IconFolderClaude", "#FB923C", "Claude Code"),
            ["claude"] = ("IconFolderClaude", "#FB923C", "Claude"),
            [".ssh"] = ("IconFolderSsh", "#3FB973", "SSH klíče"),
            [".git"] = ("IconFolderGit", "#F97316", "Git"),
        };

    /// <summary>Ikona pro soubor podle nazvu / pripony.</summary>
    public static FileIconInfo ResolveFile(string? pathOrName)
    {
        var name = GetName(pathOrName);
        if (name.Length == 0)
            return Get("IconFileGeneric", MistHex, "FILE");

        if (ByFileName.TryGetValue(name, out var byName))
            return Get(byName.Key, byName.Hex, byName.Label);

        if (name.StartsWith(".env", StringComparison.OrdinalIgnoreCase))
            return Get("IconFileEnv", AccentHex, "ENV");

        if (name.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase) &&
            name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return Get("IconFileDotNet", "#818CF8", "CONFIG");

        var ext = Path.GetExtension(name);
        if (ext.Length > 0 && ByExtension.TryGetValue(ext, out var byExt))
            return Get(byExt.Key, byExt.Hex, byExt.Label ?? ext.TrimStart('.').ToUpperInvariant());

        var label = ext.Length > 1 && ext.Length <= 7 ? ext.TrimStart('.').ToUpperInvariant() : "FILE";
        return Get("IconFileGeneric", MistHex, label);
    }

    /// <summary>
    /// Chytra ikona slozky: nejdrive podle nazvu, potom detekce projektu
    /// (next.config.* / package.json, pubspec.yaml, *.csproj / *.sln).
    /// </summary>
    public static FileIconInfo ResolveFolder(string? path, bool detectProject = true, string? displayName = null)
    {
        var name = displayName ?? GetName(path);
        if (ByFolderName.TryGetValue(name, out var known))
            return Get(known.Key, known.Hex, known.Label);

        if (detectProject && !string.IsNullOrEmpty(path))
        {
            var key = path!;
            if (FolderCache.TryGetValue(key, out var cached))
                return cached;
            var detected = DetectProject(path!);
            FolderCache[key] = detected;
            return detected;
        }

        return Get("IconFolderGeneric", MistHex, "Složka");
    }

    public static FileIconInfo Resolve(string? path, bool isDirectory, bool detectProject = true) =>
        isDirectory ? ResolveFolder(path, detectProject) : ResolveFile(path);

    /// <summary>Vrati nazev detekovaneho projektu (Next.js, Flutter, .NET, Node.js) nebo null.</summary>
    public static string? DetectProjectKind(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
                return null;

            bool package = false, pubspec = false, dotnet = false, next = false;
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                var n = Path.GetFileName(file);
                if (n.StartsWith("next.config.", StringComparison.OrdinalIgnoreCase)) next = true;
                else if (n.Equals("package.json", StringComparison.OrdinalIgnoreCase)) package = true;
                else if (n.Equals("pubspec.yaml", StringComparison.OrdinalIgnoreCase)) pubspec = true;
                else if (n.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
                         n.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) ||
                         n.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase)) dotnet = true;
            }

            if (next) return "Next.js";
            if (pubspec) return "Flutter";
            if (dotnet) return ".NET";
            if (package) return "Node.js";
        }
        catch (Exception)
        {
            // nepristupna slozka - bez detekce
        }

        return null;
    }

    private static FileIconInfo DetectProject(string directory) =>
        DetectProjectKind(directory) switch
        {
            "Next.js" => Get("IconFileReact", "#38BDF8", "Next.js"),
            "Node.js" => Get("IconFileReact", "#38BDF8", "Node.js"),
            "Flutter" => Get("IconFileFlutter", "#22D3EE", "Flutter"),
            ".NET" => Get("IconFileDotNet", "#A855F7", ".NET"),
            _ => Get("IconFolderGeneric", MistHex, "Složka"),
        };

    private static string GetName(string? pathOrName)
    {
        if (string.IsNullOrWhiteSpace(pathOrName))
            return string.Empty;
        var trimmed = pathOrName.TrimEnd('\\', '/');
        var idx = trimmed.LastIndexOfAny(['\\', '/']);
        return idx >= 0 ? trimmed[(idx + 1)..] : trimmed;
    }

    private static FileIconInfo Get(string key, string hex, string label)
    {
        var cacheKey = string.Concat(key, "|", hex, "|", label);
        return Cache.GetOrAdd(cacheKey, _ =>
        {
            var color = Color.Parse(hex);
            return new FileIconInfo(
                key,
                LookupGeometry(key),
                Palette.Solid(color),
                Palette.Tint(color, 0.14),
                Palette.Tint(color, 0.28),
                label);
        });
    }

    private static Geometry? LookupGeometry(string key)
    {
        var app = Application.Current;
        if (app is null)
            return null;
        if (app.TryGetResource(key, null, out var value) && value is Geometry g)
            return g;
        return app.TryGetResource("IconFileGeneric", null, out var fallback) ? fallback as Geometry : null;
    }
}
