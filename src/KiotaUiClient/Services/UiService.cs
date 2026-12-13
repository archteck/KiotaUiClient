using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using KiotaUiClient.Core.Application.Interfaces;
using KiotaUiClient.Core.Application.Models;
using KiotaUiClient.ViewModels;
using KiotaUiClient.Views;

namespace KiotaUiClient.Services;

public class UiService : IUiService
{
    private static Window? GetMainWindow()
        => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    private static IStorageProvider? GetStorageProvider() => GetMainWindow()?.StorageProvider;

    public async Task<string?> OpenFilePickerAsync(string title, string[] extensions)
    {
        var storage = GetStorageProvider();
        if (storage == null) return null;

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType(title) { Patterns = extensions }
            }
        });

        return files.Count > 0 ? files[0].Path.LocalPath : null;
    }

    public async Task<string?> OpenFolderPickerAsync(string title)
    {
        var storage = GetStorageProvider();
        if (storage == null) return null;

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        });

        return folders.Count > 0 ? folders[0].Path.LocalPath : null;
    }

    public async Task<bool> OpenFolderInFileManagerAsync(string path)
    {
        var launcher = GetMainWindow()?.Launcher;
        if (launcher is null || !Directory.Exists(path))
        {
            return false;
        }

        return await launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
    }

    public async Task CopyToClipboardAsync(string text)
    {
        var clipboard = GetMainWindow()?.Clipboard;
        if (clipboard is not null)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    public async Task<EndpointSelection?> PickEndpointsAsync(IReadOnlyList<EndpointNode> tree,
        EndpointSelection current)
    {
        var owner = GetMainWindow();
        if (owner is null)
        {
            return null;
        }

        var vm = new EndpointPickerViewModel(tree, current.IncludePaths, current.ExcludePaths);
        var window = new EndpointPickerWindow { DataContext = vm };
        var accepted = await window.ShowDialog<bool>(owner);
        return accepted ? vm.BuildSelection() : null;
    }

    public void ApplyTheme(string themeMode)
    {
        if (Application.Current is null)
        {
            return;
        }

        Application.Current.RequestedThemeVariant = themeMode switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }
}
