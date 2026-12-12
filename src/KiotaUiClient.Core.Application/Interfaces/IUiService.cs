using KiotaUiClient.Core.Application.Models;

namespace KiotaUiClient.Core.Application.Interfaces;

public interface IUiService
{
    Task<string?> OpenFilePickerAsync(string title, string[] extensions);
    Task<string?> OpenFolderPickerAsync(string title);
    Task<bool> OpenFolderInFileManagerAsync(string path);
    Task CopyToClipboardAsync(string text);

    /// <summary>Shows the endpoint picker; returns the include patterns, or null when cancelled.</summary>
    Task<IReadOnlyList<string>?> PickEndpointsAsync(IReadOnlyList<EndpointNode> tree, IReadOnlyList<string> currentPatterns);

    /// <summary>Applies the theme: "System", "Light" or "Dark".</summary>
    void ApplyTheme(string themeMode);
}
