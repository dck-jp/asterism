using Asterism.Models;
using Asterism.ViewModels;
using SkiaSharp;

namespace Asterism.ViewModels;

public interface IAppShell
{
    Task<string?> PickOpenFileAsync();
    Task<string?> PickFolderAsync();
    Task<string?> PickSaveAsync(string title, string suggestedName, string extension);
    Task AlertAsync(string message);
    Task SetClipboardTextAsync(string text);
    Task SetClipboardImageAsync(SKBitmap bitmap);
    Task<bool> EditConfigAsync(ConfigViewModel editor);
    void ShowAbout();
    void ShowRaw(HeatmapDocument document);
    void CloseRaw();
    void ShowDocument(HeatmapDocument? document);
    void ShowBitmap(SKBitmap? bitmap);
    void ShowColorBar(SKBitmap? bitmap);
    void ShowSelection(int x, int y);
    void RefreshProfiles();
    void RefreshViewOptions();
}
