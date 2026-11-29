using System.Text.RegularExpressions;
using Zalohovac.Models;

namespace Zalohovac.Services;

/// <summary>
/// Pravidla preskakovani dependencies. Nic se nemaze - ignorovane slozky se jen nekopiruji.
/// Poradi: chranene polozky (.git, .env, *.csproj ...) se nikdy nepreskakuji,
/// pak vyjimka pro konkretni cestu z explorera, pak pravidlo podle nazvu slozky.
/// </summary>
public sealed class IgnoreRules
{
    private static readonly Regex[] Protected =
        AppSettings.ProtectedPatterns.Select(ToRegex).ToArray();

    private readonly HashSet<string> _folders;
    private readonly Dictionary<string, bool> _overrides;
    private readonly HashSet<string> _excludedFiles;

    public IgnoreRules(
        IEnumerable<string> folders,
        IReadOnlyDictionary<string, bool>? overrides = null,
        IEnumerable<string>? excludedFiles = null)
    {
        _folders = new HashSet<string>(
            folders.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim()),
            StringComparer.OrdinalIgnoreCase);
        _overrides = overrides is null
            ? new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, bool>(overrides, StringComparer.OrdinalIgnoreCase);
        _excludedFiles = new HashSet<string>(excludedFiles ?? [], StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Soubor rucne vyloucen v prohlizeci zdroju (chranene soubory se nikdy nevylucuji).</summary>
    public bool IsExcludedFile(string fullPath) =>
        _excludedFiles.Count > 0 && _excludedFiles.Contains(fullPath) && !IsProtected(Path.GetFileName(fullPath));

    public IReadOnlyCollection<string> Folders => _folders;
    public IReadOnlyDictionary<string, bool> Overrides => _overrides;

    public bool IsIgnoredDirectory(string name, string? fullPath = null)
    {
        if (IsProtected(name))
            return false;
        if (fullPath is not null && _overrides.Count > 0 &&
            _overrides.TryGetValue(fullPath.TrimEnd('\\', '/'), out var skip))
            return skip;
        return _folders.Contains(name);
    }

    public static bool IsProtected(string name) => Protected.Any(r => r.IsMatch(name));

    private static Regex ToRegex(string pattern) =>
        new("^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
