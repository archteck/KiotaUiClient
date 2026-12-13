using KiotaUiClient.Core.Application.Models;

namespace KiotaUiClient.Core.Application.Interfaces;

public interface IUiService
{
    Task<string?> OpenFilePickerAsync(string title, string[] extensions);
    Task<string?> OpenFolderPickerAsync(string title);
    Task<bool> OpenFolderInFileManagerAsync(string path);
    Task CopyToClipboardAsync(string text);

    /// <summary>
    /// Shows the endpoint picker, ticked from the current include/exclude patterns; returns the new patterns,
    /// or null when cancelled.
    /// </summary>
    Task<EndpointSelection?> PickEndpointsAsync(IReadOnlyList<EndpointNode> tree, EndpointSelection current);

    /// <summary>Applies the theme: "System", "Light" or "Dark".</summary>
    void ApplyTheme(string themeMode);
}
