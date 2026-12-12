namespace KiotaUiClient.Core.Application.Interfaces;

public interface IUiService
{
    Task<string?> OpenFilePickerAsync(string title, string[] extensions);
    Task<string?> OpenFolderPickerAsync(string title);
    Task<bool> OpenFolderInFileManagerAsync(string path);
    Task CopyToClipboardAsync(string text);

    /// <summary>Applies the theme: "System", "Light" or "Dark".</summary>
    void ApplyTheme(string themeMode);
}
