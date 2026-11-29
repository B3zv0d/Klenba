using System.ComponentModel;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace Zalohovac.Services;

/// <summary>
/// Lokalizace. Klicem je cesky text (vychozi jazyk), pro anglictinu se hleda preklad ve <see cref="StringsEn"/>.
/// Jazyk jde prepnout za behu - texty v XAML (pres <see cref="TrExtension"/>) se aktualizuji okamzite.
/// </summary>
public static class Loc
{
    public const string Czech = "cs";
    public const string English = "en";

    public static string Language { get; private set; } = Czech;

    public static bool IsEnglish => Language == English;

    /// <summary>Vyvolano po zmene jazyka.</summary>
    public static event Action? LanguageChanged;

    public static void SetLanguage(string? language)
    {
        var lang = language == English ? English : Czech;
        if (lang == Language)
            return;
        Language = lang;
        CultureInfo.CurrentUICulture = new CultureInfo(lang == English ? "en-US" : "cs-CZ");
        LanguageChanged?.Invoke();
    }

    /// <summary>Prelozi cesky text do aktualniho jazyka (bez prekladu vrati original).</summary>
    public static string T(string czech) =>
        IsEnglish && StringsEn.Map.TryGetValue(czech, out var en) ? en : czech;

    /// <summary>Prelozi formatovaci retezec a doplni argumenty ({0}, {1}...).</summary>
    public static string F(string czechFormat, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, T(czechFormat), args);
}

/// <summary>Zivy prelozeny text pro binding (meni se se zmenou jazyka).</summary>
public sealed class LocText : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs ValueArgs = new(nameof(Value));
    private readonly string _key;

    public LocText(string key)
    {
        _key = key;
        WeakLanguageListener.Add(this);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Value => Loc.T(_key);

    internal void Refresh() => PropertyChanged?.Invoke(this, ValueArgs);
}

/// <summary>Slabe reference na LocText, aby texty zavrenych pohledu nedrzely pamet.</summary>
internal static class WeakLanguageListener
{
    private static readonly List<WeakReference<LocText>> Items = [];

    static WeakLanguageListener() => Loc.LanguageChanged += RefreshAll;

    public static void Add(LocText text)
    {
        lock (Items)
        {
            if (Items.Count % 256 == 0)
                Items.RemoveAll(w => !w.TryGetTarget(out _));
            Items.Add(new WeakReference<LocText>(text));
        }
    }

    private static void RefreshAll()
    {
        List<LocText> alive = [];
        lock (Items)
        {
            foreach (var w in Items)
            {
                if (w.TryGetTarget(out var t))
                    alive.Add(t);
            }
        }

        foreach (var t in alive)
            t.Refresh();
    }
}

/// <summary>XAML: Text="{l:Tr 'Zdrojové složky'}" - prelozeny text, ktery se meni se zmenou jazyka.</summary>
public sealed class TrExtension : MarkupExtension
{
    public TrExtension()
    {
    }

    public TrExtension(string text) => Text = text;

    public string Text { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding(nameof(LocText.Value)) { Source = new LocText(Text), Mode = BindingMode.OneWay };
}
