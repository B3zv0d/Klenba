<div align="center">

<img src="design/logo/klenba-app-icon-256.png" width="112" alt="Logo Klenba">

# Klenba

**Záloha, která drží celý systém.**

Open-source desktopová aplikace pro Windows, která zálohuje projekty, dokumenty a konfigurace na externí disk – bez gigabajtů `node_modules`, `bin` a dalších závislostí – a po přeinstalaci vrátí přesně to, co si vyberete.

*An open-source Windows backup &amp; restore app that skips dependency folders and restores selectively.*

[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Avalonia](https://img.shields.io/badge/Avalonia-11.3-8B5CF6)](https://avaloniaui.net/)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)](#stažení)
[![License: MIT](https://img.shields.io/badge/licence-MIT-3E7977)](LICENSE)

[Funkce](#funkce) · [Sestavení ze zdrojů](#sestavení-ze-zdrojů) · [Landing page](landing/index.html)

<img src="docs/screenshots/zaloha.jpg" alt="Hlavní okno Klenby" width="100%">

</div>

---

## Proč Klenba

Při záloze vývojářského počítače tvoří většinu dat závislosti, které si stejně stáhnete znovu. Na jednom reálném PC s 13 zdrojovými složkami:

| | |
|---|---|
| **29.6 GB** | vlastních dat k záloze |
| **71 GB** | závislostí, které se nekopírují |
| **1 309** | nalezených složek závislostí |
| **121 625** | souborů v záloze |

Klenba je kopíruje jen tam, kde je opravdu chcete – a zbytek zálohuje jako obyčejné složky, které otevřete i bez aplikace.

## Funkce

<table>
<tr>
<td width="50%" valign="top">

### Záloha jedním kliknutím
Připojený disk se rozpozná sám, ukáže se volné místo a záloha se uloží do kořene disku nebo do vámi zvolené složky. Během kopírování vidíte rychlost, ušetřené místo i soubor, který se právě přenáší. Zamčené soubory se přeskočí a zapíšou do logu. Po dokončení disk jedním tlačítkem bezpečně odeberete.

</td>
<td width="50%"><img src="docs/screenshots/vyber-disku.jpg" alt="Výběr cílového disku a složky"></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/explorer.jpg" alt="Explorer závislostí"></td>
<td width="50%" valign="top">

### Explorer závislostí
Najde `node_modules`, `.next`, `bin`, `obj`, `.dart_tool`, `.venv`, `target` a další podle technologií (Node.js, Next.js, .NET, Flutter, Python, Rust, Java/Android, iOS, PHP). Rozhodnete pro celou technologii, typ složky, nebo jen jeden projekt.

</td>
</tr>
<tr>
<td width="50%" valign="top">

### Procházení a výběr obsahu
Každou zdrojovou složku otevřete jako strom s velikostmi a detekcí projektů. Co odškrtnete, do zálohy nepůjde. Chráněné položky (`.git`, `.env`, `*.csproj`, `package.json`…) se zálohují vždy.

</td>
<td width="50%"><img src="docs/screenshots/prochazet.jpg" alt="Prohlížeč zdrojové složky"></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/obnova.jpg" alt="Selektivní obnova"></td>
<td width="50%" valign="top">

### Selektivní obnova
Zálohy na připojených discích se najdou samy. Ve stromu vyberete projekty nebo jednotlivé soubory, cesty z původního účtu se přepíšou na nový (`C:\Users\puvodni` → aktuální profil) a zvolíte chování při kolizi: přepsat jen novější, vždy přepsat, nebo přeskočit.

</td>
</tr>
<tr>
<td width="50%" valign="top">

### Čeština i angličtina, nastavení a vzhled
Jazyk přepnete za běhu. Zdroje, filtry, výjimky, cílové složky a vzhled si uložíte do souboru a nahrajete na jiném počítači. Z vlastního pozadí se spočítá celé barevné schéma včetně ikony na hlavním panelu; výchozí mlhavý les vrátíte jedním tlačítkem. Při prvním spuštění vás provede průvodce.

</td>
<td width="50%"><img src="docs/screenshots/nastaveni.jpg" alt="Nastavení jazyka, zálohy nastavení a vzhledu"></td>
</tr>
</table>

Další obrazovky: [průvodce prvním spuštěním](docs/screenshots/onboarding.jpg) · [anglická verze](docs/screenshots/zaloha-en.jpg) · [filtry závislostí](docs/screenshots/filtry.jpg) · [log operací](docs/screenshots/logy.jpg)

## Bezpečnost

- **Nic nemaže.** Zdrojový disk se nikdy nemění, závislosti se jen nekopírují.
- **Nic neposílá.** Žádný účet ani cloud – data jdou jen z počítače na váš disk.
- **Nic nezahodí potichu.** Každý přeskočený soubor je v logu i v `backup_log.txt`.
- **Žádný proprietární formát.** Záloha jsou obyčejné složky plus `backup_manifest.json`.

```text
E:\Zalohy\Backup_2026-11-29_14-05-00\
├── 01_projekty\          (bez node_modules, .next, bin, obj…)
├── 07_Documents\
├── 10_.claude.json
├── 12_.ssh\
├── backup_manifest.json
└── backup_log.txt
```

## Sestavení ze zdrojů

Potřebujete [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/B3zv0d/Klenba.git
cd Klenba
dotnet build Klenba.slnx
dotnet run --project Zalohovac
```

Samostatný single-file `.exe` (~46 MB, .NET je uvnitř, Windows 10/11 x64):

```powershell
dotnet publish Zalohovac -c Release -o publish
```

### Parametry příkazové řádky

| Parametr | Co dělá |
|---|---|
| `--page=backup\|restore\|explorer\|filters\|logs\|appearance` | otevře danou obrazovku |
| `--open="E:\Backup_…"` | načte zálohu ze složky a otevře obnovu |
| `--scan` | otevře explorer závislostí a rovnou prohledá zdroje |
| `--browse=projekty` | otevře prohlížeč zadané zdrojové složky |
| `--background="C:\obrazek.jpg"` | nastaví vlastní pozadí a dopočítá paletu |

### Demo režim (screenshoty bez osobních dat)

| Proměnná | Význam |
|---|---|
| `KLENBA_SETTINGS_DIR` | vlastní složka nastavení místo `%AppData%\Klenba` |
| `KLENBA_PROFILE` | složka, která se použije jako uživatelský profil |
| `KLENBA_PROFILE_DISPLAY` | jak se profil zobrazí (např. `C:\Users\demo`) |
| `KLENBA_DISPLAY_ALIAS` | další aliasy zobrazení cest `skutečná=zobrazená;…` |

## Technologie a struktura

**.NET 10 · C# 14 · Avalonia 11.3 (Fluent) · CommunityToolkit.Mvvm · System.Text.Json**

```text
Zalohovac/
├── Assets/        ikony (vektorové StreamGeometry), logo, výchozí pozadí
├── Controls/      StrokeIcon, FileIconBadge
├── Converters/    FilePathToIconConverter
├── Models/        BackupSourceItem, BackupManifest, RestoreNode, ThemePalette…
├── Services/      BackupService, RestoreService, DependencyScanner, ThemeService…
├── Themes/        FoggyForestTheme.axaml (skleněné karty, scrollbary, tlačítka)
├── ViewModels/    MVVM logika obrazovek
└── Views/         Avalonia XAML obrazovky
design/logo/       logo Klenba (SVG) a koncepty
landing/           statická landing page
docs/screenshots/  screenshoty z demo profilu
```

## Licence

[MIT](LICENSE)
