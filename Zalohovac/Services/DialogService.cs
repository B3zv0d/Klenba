using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Zalohovac.Services;

/// <summary>Nativni dialogy pro vyber slozek a souboru (vlastnik = hlavni okno).</summary>
public static class DialogService
{
    public static TopLevel? Owner { get; set; }

    public static async Task<IReadOnlyList<string>> PickFoldersAsync(string title, string? startPath = null, bool allowMultiple = true)
    {
        if (Owner?.StorageProvider is not { CanPickFolder: true } sp)
            return [];

        IStorageFolder? start = null;
        try
        {
            if (!string.IsNullOrEmpty(startPath) && Directory.Exists(startPath))
                start = await sp.TryGetFolderFromPathAsync(startPath);
        }
        catch (Exception)
        {
            // vychozi umisteni dialogu
        }

        var result = await sp.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = allowMultiple,
            SuggestedStartLocation = start,
        });
        return result.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
    }

    public static async Task<string?> SaveFileAsync(string title, string suggestedName)
    {
        if (Owner?.StorageProvider is not { CanSave: true } sp)
            return null;
        var file = await sp.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }],
        });
        return file?.TryGetLocalPath();
    }

    public static async Task<IReadOnlyList<string>> PickFilesAsync(string title)
    {
        if (Owner?.StorageProvider is not { CanOpen: true } sp)
            return [];

        var result = await sp.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = true,
        });
        return result.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
    }
}
