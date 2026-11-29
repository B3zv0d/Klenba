namespace Zalohovac.Services;

/// <summary>
/// Cesty uzivatelskeho profilu. Pro demo/screenshoty jde profil presmerovat promennymi prostredi:
/// KLENBA_PROFILE (skutecna slozka s ukazkovymi daty) a KLENBA_PROFILE_DISPLAY (jak se cesta zobrazi).
/// </summary>
public static class AppPaths
{
    public static string UserProfile { get; } =
        Environment.GetEnvironmentVariable("KLENBA_PROFILE") is { Length: > 0 } p
            ? p.TrimEnd('\\')
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static string UserProfileDisplay { get; } =
        Environment.GetEnvironmentVariable("KLENBA_PROFILE_DISPLAY") is { Length: > 0 } d ? d : UserProfile;

    /// <summary>Dalsi aliasy zobrazeni: KLENBA_DISPLAY_ALIAS="C:\skutecna\cesta=E:\;..." (jen pro demo).</summary>
    private static readonly (string From, string To)[] Aliases =
        (Environment.GetEnvironmentVariable("KLENBA_DISPLAY_ALIAS") ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(a => a.Split('=', 2))
            .Where(a => a.Length == 2)
            .Select(a => (a[0].TrimEnd('\\'), a[1]))
            .ToArray();

    /// <summary>Prevede skutecnou cestu na zobrazovanou (v demo rezimu nahradi koren profilu a aliasy).</summary>
    public static string ToDisplay(string path)
    {
        foreach (var (from, to) in Aliases)
        {
            if (path.StartsWith(from, StringComparison.OrdinalIgnoreCase))
                return to.TrimEnd('\\') + path[from.Length..];
        }

        return path.StartsWith(UserProfile, StringComparison.OrdinalIgnoreCase)
            ? UserProfileDisplay + path[UserProfile.Length..]
            : path;
    }
}
