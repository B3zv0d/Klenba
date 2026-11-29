namespace Zalohovac.Services;

/// <summary>Znamy typ slozky se zavislostmi / build artefakty.</summary>
public sealed record DependencyRuleInfo(string Name, string Description);

/// <summary>Technologie a jeji typicke slozky, ktere jde pri zaloze bezpecne vynechat.</summary>
public sealed record TechGroupInfo(string Name, string IconSample, IReadOnlyList<DependencyRuleInfo> Rules);

/// <summary>Katalog technologii pro explorer zavislosti.</summary>
public static class DependencyCatalog
{
    public static IReadOnlyList<TechGroupInfo> Groups { get; } =
    [
        new("JavaScript / Node.js", "a.js",
        [
            new("node_modules", "Balíčky npm / yarn / pnpm – obnovíte příkazem npm install"),
            new("bower_components", "Starší balíčky Bower"),
            new(".pnpm-store", "Lokální úložiště pnpm"),
            new(".yarn", "Cache a PnP data Yarnu (pozor: Yarn Berry v něm může mít releases)"),
            new(".npm", "Cache npm"),
        ]),
        new("Next.js / React / frameworky", "a.tsx",
        [
            new(".next", "Build a cache Next.js"),
            new(".nuxt", "Build Nuxt"),
            new(".svelte-kit", "Generované soubory SvelteKit"),
            new(".angular", "Cache Angular CLI"),
            new(".turbo", "Cache Turborepo"),
            new(".vercel", "Lokální výstupy Vercel CLI"),
            new(".parcel-cache", "Cache bundleru Parcel"),
            new(".expo", "Lokální data Expo"),
            new("storybook-static", "Sestavený Storybook"),
        ]),
        new("Build výstupy (obecné)", "a.zip",
        [
            new("dist", "Distribuční build"),
            new("build", "Výstup sestavení (Flutter, CRA, Gradle…)"),
            new("out", "Exportovaný výstup"),
            new("coverage", "Reporty pokrytí testy"),
            new(".cache", "Obecná cache nástrojů"),
        ]),
        new(".NET / C#", "a.csproj",
        [
            new("bin", "Zkompilované binárky"),
            new("obj", "Mezivýstupy MSBuildu"),
            new(".vs", "Lokální stav Visual Studia"),
            new("packages", "Staré NuGet balíčky (packages.config)"),
            new("TestResults", "Výsledky testů"),
        ]),
        new("Flutter / Dart", "a.dart",
        [
            new(".dart_tool", "Cache nástrojů Dartu"),
            new(".pub-cache", "Cache balíčků pub"),
            new("ephemeral", "Generované platformní soubory"),
            new(".fvm", "Lokální verze Flutter SDK (FVM)"),
        ]),
        new("Python", "a.py",
        [
            new("__pycache__", "Kompilovaný bytecode"),
            new(".pytest_cache", "Cache pytest"),
            new(".mypy_cache", "Cache mypy"),
            new(".ruff_cache", "Cache ruff"),
            new(".tox", "Prostředí tox"),
            new(".venv", "Virtuální prostředí – obnovíte z requirements"),
            new("venv", "Virtuální prostředí – obnovíte z requirements"),
        ]),
        new("Rust", "a.rs",
        [
            new("target", "Build Cargo (pozor: Maven používá stejný název)"),
        ]),
        new("Java / Kotlin / Android", "a.java",
        [
            new(".gradle", "Cache Gradle"),
            new(".kotlin", "Cache kompilátoru Kotlin"),
            new(".cxx", "Nativní build Android NDK"),
        ]),
        new("iOS / macOS", "a.swift",
        [
            new("Pods", "Závislosti CocoaPods"),
            new("DerivedData", "Build Xcode"),
        ]),
        new("PHP", "a.php",
        [
            new("vendor", "Balíčky Composeru (pozor: Go/Ruby jím mohou mít i vlastní kód)"),
        ]),
        new("Dočasné soubory", "a.log",
        [
            new("tmp", "Dočasné soubory"),
            new("temp", "Dočasné soubory"),
        ]),
    ];

    public static IEnumerable<string> AllNames => Groups.SelectMany(g => g.Rules).Select(r => r.Name);
}
