using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiotaUiClient.Core.Application.Interfaces;
using KiotaUiClient.Core.Application.Models;

namespace KiotaUiClient.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly IKiotaService _kiotaService;
    private readonly IUpdateService _updateService;
    private readonly ISettingsService _settingsService;
    private readonly IUiService _uiService;
    private CancellationTokenSource? _operationCancellationSource;
    private bool _isApplyingProfile;

    public const string RecentProfilesKey = "Kiota.RecentProfiles";
    public const string ThemeKey = "App.Theme";
    public const int MaxRecentProfiles = 10;

    private static readonly HashSet<string> _commandPreviewInputs =
    [
        nameof(Url), nameof(Namespace), nameof(ClientName), nameof(Language), nameof(AccessModifier),
        nameof(DestinationFolder), nameof(IncludePathsText), nameof(ExcludePathsText)
    ];

    public MainWindowViewModel(
        IKiotaService kiotaService,
        IUpdateService updateService,
        ISettingsService settingsService,
        IUiService uiService)
    {
        _kiotaService = kiotaService;
        _updateService = updateService;
        _settingsService = settingsService;
        _uiService = uiService;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneratorButtonEnabled))]
    [NotifyPropertyChangedFor(nameof(UrlValidationError))]
    [NotifyPropertyChangedFor(nameof(HasUrlValidationError))]
    [NotifyPropertyChangedFor(nameof(IsInputValid))]
    private string _url = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUrlMode))]
    [NotifyPropertyChangedFor(nameof(UrlValidationError))]
    [NotifyPropertyChangedFor(nameof(HasUrlValidationError))]
    [NotifyPropertyChangedFor(nameof(IsInputValid))]
    [NotifyPropertyChangedFor(nameof(IsGeneratorButtonEnabled))]
    private bool _isFileMode;

    public bool IsUrlMode => !IsFileMode;

    [ObservableProperty]
    private string _namespace = string.Empty;

    [ObservableProperty]
    private string _clientName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAccessModifierVisible))]
    private string _language = "";

    [ObservableProperty]
    private string _accessModifier = "";

    // One pattern per line (or separated by commas), e.g. /users/** or /orders/{id}#GET
    [ObservableProperty]
    private string _includePathsText = string.Empty;

    [ObservableProperty]
    private string _excludePathsText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLockInfo))]
    private string _lockInfo = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanOpenOutputFolder))]
    private string _lastOutputFolder = string.Empty;

    [ObservableProperty]
    private GenerationProfile? _selectedRecentProfile;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KiotaVersionText))]
    private string _kiotaVersion = string.Empty;

    [ObservableProperty]
    private string _themeMode = "System";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneratorButtonEnabled))]
    [NotifyPropertyChangedFor(nameof(IsUpdateButtonEnabled))]
    [NotifyPropertyChangedFor(nameof(IsRefreshButtonEnabled))]
    [NotifyPropertyChangedFor(nameof(DestinationValidationError))]
    [NotifyPropertyChangedFor(nameof(HasDestinationValidationError))]
    [NotifyPropertyChangedFor(nameof(IsDestinationValid))]
    [NotifyPropertyChangedFor(nameof(IsInputValid))]
    private string _destinationFolder = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(LogLines))]
    [NotifyPropertyChangedFor(nameof(HasStatusMessage))]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(LogLines))]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneratorButtonEnabled))]
    [NotifyPropertyChangedFor(nameof(IsUpdateButtonEnabled))]
    [NotifyPropertyChangedFor(nameof(IsRefreshButtonEnabled))]
    [NotifyPropertyChangedFor(nameof(CanDownloadAppUpdate))]
    [NotifyPropertyChangedFor(nameof(IsLoading))]
    [NotifyPropertyChangedFor(nameof(CanCancelOperation))]
    [NotifyPropertyChangedFor(nameof(CanOpenOutputFolder))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCancelOperation))]
    [NotifyPropertyChangedFor(nameof(CancelButtonText))]
    [NotifyPropertyChangedFor(nameof(IsCanceling))]
    private bool _isCancellationRequested;

    // App update related
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownloadAppUpdate))]
    [NotifyPropertyChangedFor(nameof(UpdateBannerText))]
    private string _latestVersion = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownloadAppUpdate))]
    private bool _isUpdateAvailable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownloadAppUpdate))]
    [NotifyPropertyChangedFor(nameof(IsLoading))]
    private bool _isCheckingUpdate;

    [ObservableProperty]
    private double _downloadProgress; // 0..1

    public bool CanDownloadAppUpdate => IsUpdateAvailable && !IsCheckingUpdate && !IsBusy;
    public bool CanCancelOperation => IsBusy && !IsCancellationRequested;
    public bool IsCanceling => IsBusy && IsCancellationRequested;
    public string CancelButtonText => IsCancellationRequested ? "Canceling..." : "Cancel Current Operation";
    public bool IsLoading => IsBusy || IsCheckingUpdate;
    public bool HasLockInfo => !string.IsNullOrWhiteSpace(LockInfo);
    public bool CanOpenOutputFolder => !IsBusy && Directory.Exists(LastOutputFolder);
    public bool HasRecentProfiles => RecentProfiles.Count > 0;
    public ObservableCollection<GenerationProfile> RecentProfiles { get; } = [];
    public IReadOnlyList<string> ThemeModes { get; } = ["System", "Light", "Dark"];
    public string AppVersion => _updateService.GetCurrentVersionString().Split('+')[0];
    public string KiotaVersionText => string.IsNullOrWhiteSpace(KiotaVersion) ? "Kiota: not detected" : $"Kiota {KiotaVersion}";
    public string UpdateBannerText => $"Version {LatestVersion} is available.";

    public string CommandPreview => _kiotaService.BuildGenerateCommandPreview(
        Url, Namespace, ClientName, Language, AccessModifier, DestinationFolder,
        SplitPatterns(IncludePathsText), SplitPatterns(ExcludePathsText));
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);
    public string StatusText => BuildStatusText();

    /// <summary>The log split into lines; lines from an error message are always shown as errors.</summary>
    public IReadOnlyList<LogLine> LogLines
    {
        get
        {
            var lines = new List<LogLine>();
            foreach (var line in SplitLines(StatusMessage))
            {
                lines.Add(new LogLine(line, LogLine.Classify(line)));
            }

            foreach (var line in SplitLines(ErrorMessage))
            {
                lines.Add(new LogLine(line, LogLineKind.Error));
            }

            return lines;
        }
    }

    private static string[] SplitLines(string text)
        => string.IsNullOrEmpty(text)
            ? []
            : text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
    public string UrlValidationError => ValidateUrl();
    public bool HasUrlValidationError => !string.IsNullOrWhiteSpace(UrlValidationError);
    public string DestinationValidationError => ValidateDestinationFolder();
    public bool HasDestinationValidationError => !string.IsNullOrWhiteSpace(DestinationValidationError);
    public bool IsDestinationValid => !HasDestinationValidationError;
    public bool IsInputValid => !HasUrlValidationError && !HasDestinationValidationError;

    public ObservableCollection<string> Languages { get; } = new(["", "C#", "Dart", "Go", "HTTP", "Java", "PHP", "Python", "Ruby", "TypeScript"]);
    public ObservableCollection<string> AccessModifiers { get; } = new(["","Public", "Internal", "Protected"]);
    public bool IsAccessModifierVisible => Language == "C#";
    public bool IsGeneratorButtonEnabled =>
        !IsBusy && IsInputValid;

    public bool IsUpdateButtonEnabled =>
        !IsBusy && IsDestinationValid;

    public bool IsRefreshButtonEnabled =>
        !IsBusy && IsDestinationValid;

    /// <summary>Loads persisted state (recent profiles, theme) and checks Kiota and app versions in the background.</summary>
    public async Task InitializeAsync()
    {
        try
        {
            var theme = await _settingsService.GetStringAsync(ThemeKey);
            if (!string.IsNullOrWhiteSpace(theme) && ThemeModes.Contains(theme))
            {
                ThemeMode = theme;
            }

            _uiService.ApplyTheme(ThemeMode);
            await LoadRecentProfilesAsync();
        }
        catch (Exception)
        {
            // Persisted state is a convenience; never block startup on it.
        }

        await RefreshKiotaVersionAsync();
        await CheckForAppUpdateQuietlyAsync();
    }

    partial void OnThemeModeChanged(string value)
    {
        _uiService.ApplyTheme(value);
        _ = PersistThemeAsync(value);
    }

    private async Task PersistThemeAsync(string value)
    {
        try
        {
            await _settingsService.SetStringAsync(ThemeKey, value);
        }
        catch (Exception)
        {
            // Theme still applies for this session.
        }
    }

    partial void OnSelectedRecentProfileChanged(GenerationProfile? value)
    {
        if (value is not null)
        {
            ApplyProfile(value);
        }
    }

    partial void OnDestinationFolderChanged(string value)
    {
        _ = LoadLockInfoAsync(value);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not null && _commandPreviewInputs.Contains(e.PropertyName))
        {
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(CommandPreview)));
        }
    }

    public void ApplyProfile(GenerationProfile profile)
    {
        _isApplyingProfile = true;
        try
        {
            IsFileMode = profile.IsFileMode;
            Url = profile.Url;
            Namespace = profile.Namespace;
            ClientName = profile.ClientName;
            Language = Languages.Contains(profile.Language) ? profile.Language : string.Empty;
            AccessModifier = AccessModifiers.Contains(profile.AccessModifier) ? profile.AccessModifier : string.Empty;
            IncludePathsText = string.Join(Environment.NewLine, profile.IncludePaths);
            ExcludePathsText = string.Join(Environment.NewLine, profile.ExcludePaths);
            DestinationFolder = profile.DestinationFolder;
        }
        finally
        {
            _isApplyingProfile = false;
        }
    }

    public GenerationProfile CaptureProfile() => new()
    {
        Url = Url,
        IsFileMode = IsFileMode,
        Namespace = Namespace,
        ClientName = ClientName,
        Language = Language,
        AccessModifier = AccessModifier,
        DestinationFolder = DestinationFolder,
        IncludePaths = SplitPatterns(IncludePathsText),
        ExcludePaths = SplitPatterns(ExcludePathsText),
        LastUsed = DateTimeOffset.Now
    };

    private async Task LoadRecentProfilesAsync()
    {
        var json = await _settingsService.GetStringAsync(RecentProfilesKey);
        if (string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        var profiles = JsonSerializer.Deserialize<List<GenerationProfile>>(json) ?? [];
        RecentProfiles.Clear();
        foreach (var profile in profiles.OrderByDescending(p => p.LastUsed).Take(MaxRecentProfiles))
        {
            RecentProfiles.Add(profile);
        }

        OnPropertyChanged(nameof(HasRecentProfiles));
    }

    private async Task RememberProfileAsync(GenerationProfile profile)
    {
        var existing = RecentProfiles.FirstOrDefault(p => p.IsSameTarget(profile));
        if (existing is not null)
        {
            RecentProfiles.Remove(existing);
        }

        RecentProfiles.Insert(0, profile);
        while (RecentProfiles.Count > MaxRecentProfiles)
        {
            RecentProfiles.RemoveAt(RecentProfiles.Count - 1);
        }

        OnPropertyChanged(nameof(HasRecentProfiles));

        try
        {
            await _settingsService.SetStringAsync(RecentProfilesKey, JsonSerializer.Serialize(RecentProfiles.ToList()));
        }
        catch (Exception)
        {
            // Not critical: the profile stays in memory for this session.
        }
    }

    [RelayCommand]
    private async Task ForgetRecentProfiles()
    {
        RecentProfiles.Clear();
        SelectedRecentProfile = null;
        OnPropertyChanged(nameof(HasRecentProfiles));
        await _settingsService.SetStringAsync(RecentProfilesKey, "[]");
    }

    public async Task LoadLockInfoAsync(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            LockInfo = string.Empty;
            return;
        }

        var lockFile = await _kiotaService.ReadLockAsync(folder);
        if (!string.Equals(folder, DestinationFolder, StringComparison.Ordinal))
        {
            // The destination changed while the file was being read.
            return;
        }

        if (lockFile is null)
        {
            LockInfo = string.Empty;
            return;
        }

        var languageLabel = _kiotaService.GetLanguageLabel(lockFile.Language) ?? lockFile.Language;
        LockInfo = $"Existing client found (kiota-lock.json): {lockFile.ClientClassName} · {languageLabel} · " +
                   $"{lockFile.DescriptionLocation}. Update and Refresh will use it.";

        if (_isApplyingProfile)
        {
            return;
        }

        // Fill only what the user has not typed, so nothing they entered is overwritten.
        if (string.IsNullOrWhiteSpace(Url))
        {
            IsFileMode = !Uri.TryCreate(lockFile.DescriptionLocation, UriKind.Absolute, out var uri)
                         || uri.Scheme is not ("http" or "https");
            Url = lockFile.DescriptionLocation;
        }

        if (string.IsNullOrWhiteSpace(Namespace))
        {
            Namespace = lockFile.ClientNamespaceName;
        }

        if (string.IsNullOrWhiteSpace(ClientName))
        {
            ClientName = lockFile.ClientClassName;
        }

        if (string.IsNullOrWhiteSpace(Language) && Languages.Contains(languageLabel))
        {
            Language = languageLabel;
        }

        if (Language == "C#" && string.IsNullOrWhiteSpace(AccessModifier) &&
            AccessModifiers.Contains(lockFile.TypeAccessModifier))
        {
            AccessModifier = lockFile.TypeAccessModifier;
        }

        if (string.IsNullOrWhiteSpace(IncludePathsText) && lockFile.IncludePatterns.Count > 0)
        {
            IncludePathsText = string.Join(Environment.NewLine, lockFile.IncludePatterns);
        }

        if (string.IsNullOrWhiteSpace(ExcludePathsText) && lockFile.ExcludePatterns.Count > 0)
        {
            ExcludePathsText = string.Join(Environment.NewLine, lockFile.ExcludePatterns);
        }
    }

    private async Task RefreshKiotaVersionAsync()
    {
        try
        {
            KiotaVersion = await _kiotaService.GetKiotaVersionAsync() ?? string.Empty;
        }
        catch (Exception)
        {
            KiotaVersion = string.Empty;
        }
    }

    private async Task CheckForAppUpdateQuietlyAsync()
    {
        try
        {
            var latestResult = await _updateService.GetLatestReleaseAsync();
            if (latestResult is { IsSuccess: true, Value: not null })
            {
                LatestVersion = latestResult.Value.TagName;
                IsUpdateAvailable = _updateService.IsUpdateAvailable(latestResult.Value.Version);
            }
        }
        catch (Exception)
        {
            // Offline or rate limited: the user can still check from the Help menu.
        }
    }

    public static IReadOnlyList<string> SplitPatterns(string text)
        => string.IsNullOrWhiteSpace(text)
            ? []
            : text.Split(['\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Handles a file or folder dropped on the window.</summary>
    public void HandleDroppedPath(string path)
    {
        if (Directory.Exists(path))
        {
            DestinationFolder = path;
            return;
        }

        if (File.Exists(path))
        {
            IsFileMode = true;
            Url = path;
        }
    }

    [RelayCommand]
    private async Task OpenOutputFolder()
    {
        if (!await _uiService.OpenFolderInFileManagerAsync(LastOutputFolder))
        {
            ErrorMessage = $"Could not open folder: {LastOutputFolder}";
        }
    }

    [RelayCommand]
    private async Task CopyCommand() => await _uiService.CopyToClipboardAsync(CommandPreview);

    [RelayCommand]
    private async Task CopyLog() => await _uiService.CopyToClipboardAsync(StatusText);

    [RelayCommand]
    private void ClearLog()
    {
        StatusMessage = string.Empty;
        ErrorMessage = string.Empty;
    }

    [RelayCommand]
    private void SetTheme(string mode) => ThemeMode = mode;

    [RelayCommand]
    private async Task ChooseEndpoints()
    {
        if (HasUrlValidationError)
        {
            ErrorMessage = UrlValidationError;
            return;
        }

        if (IsBusy)
        {
            return;
        }

        OperationResult<IReadOnlyList<EndpointNode>> result;
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            StatusMessage = "Reading paths from the OpenAPI description...";
            result = await _kiotaService.ShowEndpointsAsync(Url);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Could not read the OpenAPI description: {ex.Message}";
            return;
        }
        finally
        {
            IsBusy = false;
        }

        if (!result.IsSuccess || result.Value is null)
        {
            ErrorMessage = string.IsNullOrWhiteSpace(result.Details) ? result.Message : $"{result.Message}\n{result.Details}";
            return;
        }

        StatusMessage = result.Message;
        var selection = await _uiService.PickEndpointsAsync(result.Value,
            new EndpointSelection(SplitPatterns(IncludePathsText), SplitPatterns(ExcludePathsText)));
        if (selection is null)
        {
            return;
        }

        IncludePathsText = string.Join(Environment.NewLine, selection.IncludePaths);
        ExcludePathsText = string.Join(Environment.NewLine, selection.ExcludePaths);
        StatusMessage = (selection.IncludePaths.Count, selection.ExcludePaths.Count) switch
        {
            (0, 0) => "All paths selected: no filter.",
            (var i, 0) => $"{i} include pattern(s) set from the endpoint picker.",
            (0, var e) => $"{e} exclude pattern(s) set from the endpoint picker.",
            var (i, e) => $"{i} include and {e} exclude pattern(s) set from the endpoint picker.",
        };
    }

    [RelayCommand]
    private async Task BrowseOpenApiFile()
    {
        var file = await _uiService.OpenFilePickerAsync("Select OpenAPI specification", ["*.json", "*.yaml", "*.yml"]);
        if (file is not null)
        {
            Url = file;
        }
    }

    [RelayCommand]
    private async Task BrowseFolder()
    {
        var folder = await _uiService.OpenFolderPickerAsync("Select destination folder");
        if (folder is not null)
        {
            DestinationFolder = folder;
        }
    }

    [RelayCommand]
    private async Task GenerateClient()
    {
        if (!IsInputValid)
        {
            ErrorMessage = "Please fix validation errors before generating the client.";
            return;
        }

        var profile = CaptureProfile();
        var succeeded = await RunBusyOperationAsync("Generating client...", ct =>
            _kiotaService.GenerateClient(Url, Namespace, ClientName, Language, AccessModifier, DestinationFolder,
                clean: false, profile.IncludePaths, profile.ExcludePaths, ct));
        if (succeeded)
        {
            await RememberProfileAsync(profile);
        }
    }

    [RelayCommand]
    private async Task UpdateClient()
    {
        if (!IsDestinationValid)
        {
            ErrorMessage = DestinationValidationError;
            return;
        }

        await RunBusyOperationAsync("Updating client...", ct => _kiotaService.UpdateClient(DestinationFolder, ct));
    }

    [RelayCommand]
    private async Task RefreshClient()
    {
        if (!IsDestinationValid)
        {
            ErrorMessage = DestinationValidationError;
            return;
        }

        await RunBusyOperationAsync("Refreshing from kiota-lock.json...", ct =>
            _kiotaService.RefreshFromLock(DestinationFolder, Language, AccessModifier, ct));
    }

    [RelayCommand]
    private void CancelCurrentOperation()
    {
        if (!IsBusy || _operationCancellationSource is null || _operationCancellationSource.IsCancellationRequested)
        {
            return;
        }

        // Update state before cancelling: Cancel() may run the operation's
        // continuation synchronously, which sets the final "Operation canceled." status.
        IsCancellationRequested = true;
        ErrorMessage = string.Empty;
        StatusMessage = "Cancellation requested...";
        _operationCancellationSource.Cancel();
    }

    [RelayCommand]
    private async Task CheckForAppUpdate()
    {
        if (IsBusy || IsCheckingUpdate)
        {
            return;
        }

        try
        {
            IsCheckingUpdate = true;
            ErrorMessage = string.Empty;
            StatusMessage = "Checking for app updates...";
            var latestResult = await _updateService.GetLatestReleaseAsync();
            if (!latestResult.IsSuccess || latestResult.Value is null)
            {
                ErrorMessage = string.IsNullOrWhiteSpace(latestResult.Details)
                    ? latestResult.Message
                    : $"{latestResult.Message}\n{latestResult.Details}";
                IsUpdateAvailable = false;
                LatestVersion = string.Empty;
                return;
            }

            var latest = latestResult.Value;
            LatestVersion = latest.TagName;
            IsUpdateAvailable = _updateService.IsUpdateAvailable(latest.Version);
            StatusMessage = IsUpdateAvailable
                ? $"Update available: {latest.TagName} (asset: {latest.AssetName})."
                : "You're on the latest version.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Update check failed: {ex.Message}";
            IsUpdateAvailable = false;
        }
        finally
        {
            IsCheckingUpdate = false;
        }
    }

    [RelayCommand]
    private async Task DownloadAndRunUpdate()
    {
        if (IsBusy || IsCheckingUpdate)
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            StatusMessage = "Preparing download...";
            var latestResult = await _updateService.GetLatestReleaseAsync();
            if (!latestResult.IsSuccess || latestResult.Value is null)
            {
                ErrorMessage = string.IsNullOrWhiteSpace(latestResult.Details)
                    ? latestResult.Message
                    : $"{latestResult.Message}\n{latestResult.Details}";
                return;
            }

            var latest = latestResult.Value;
            if (!_updateService.IsUpdateAvailable(latest.Version))
            {
                StatusMessage = "Already up to date.";
                return;
            }

            var progress = new Progress<double>(p => { DownloadProgress = p; });
            var downloadResult = await _updateService.DownloadAssetAsync(latest.AssetDownloadUrl, progress);
            if (!downloadResult.IsSuccess || string.IsNullOrWhiteSpace(downloadResult.Value))
            {
                ErrorMessage = string.IsNullOrWhiteSpace(downloadResult.Details)
                    ? downloadResult.Message
                    : $"{downloadResult.Message}\n{downloadResult.Details}";
                return;
            }

            StatusMessage = "Download complete. Extracting...";
            var extractResult = _updateService.ExtractToNewFolder(downloadResult.Value, latest.TagName);
            if (!extractResult.IsSuccess || string.IsNullOrWhiteSpace(extractResult.Value))
            {
                ErrorMessage = string.IsNullOrWhiteSpace(extractResult.Details)
                    ? extractResult.Message
                    : $"{extractResult.Message}\n{extractResult.Details}";
                return;
            }

            var extractedDir = extractResult.Value;
            // Hand off to external updater which will copy files into current app folder and relaunch
            var launchedResult = _updateService.StartUpdaterAndExit(extractedDir, () =>
            {
                (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
            });
            if (launchedResult.IsSuccess)
            {
                StatusMessage = "Updater launched. The application will close and restart after updating.";
            }
            else
            {
                ErrorMessage = string.IsNullOrWhiteSpace(launchedResult.Details)
                    ? launchedResult.Message
                    : $"{launchedResult.Message}\n{launchedResult.Details}";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Update failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<bool> RunBusyOperationAsync(string pendingStatus, Func<CancellationToken, Task<OperationResult>> operation)
    {
        if (IsBusy)
        {
            return false;
        }

        using var cts = new CancellationTokenSource();
        _operationCancellationSource = cts;

        try
        {
            IsBusy = true;
            IsCancellationRequested = false;
            ErrorMessage = string.Empty;
            StatusMessage = pendingStatus;
            var result = await operation(cts.Token);
            SetResultState(result);
            if (result.IsSuccess)
            {
                LastOutputFolder = DestinationFolder;
                _ = LoadLockInfoAsync(DestinationFolder);
            }

            return result.IsSuccess;
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = string.Empty;
            StatusMessage = "Operation canceled.";
            return false;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            return false;
        }
        finally
        {
            _operationCancellationSource = null;
            IsCancellationRequested = false;
            IsBusy = false;
        }
    }

    private void SetResultState(OperationResult result)
    {
        if (!result.IsSuccess)
        {
            ErrorMessage = string.IsNullOrWhiteSpace(result.Details)
                ? result.Message
                : $"{result.Message}\n{result.Details}";
            return;
        }

        StatusMessage = string.IsNullOrWhiteSpace(result.Details)
            ? result.Message
            : $"{result.Message}\n{result.Details}";
    }

    private string BuildStatusText()
    {
        if (string.IsNullOrWhiteSpace(StatusMessage))
        {
            return ErrorMessage;
        }

        if (string.IsNullOrWhiteSpace(ErrorMessage))
        {
            return StatusMessage;
        }

        return $"{StatusMessage}\n{ErrorMessage}";
    }

    private string ValidateUrl()
    {
        if (string.IsNullOrWhiteSpace(Url))
        {
            return "OpenAPI URL or file path is required.";
        }

        if (IsFileMode)
        {
            return File.Exists(Url) ? string.Empty : "Selected OpenAPI file does not exist.";
        }

        if (!Uri.TryCreate(Url, UriKind.Absolute, out var uri))
        {
            return "OpenAPI URL must be an absolute URL.";
        }

        return uri.Scheme is "http" or "https"
            ? string.Empty
            : "OpenAPI URL must start with http:// or https://.";
    }

    private string ValidateDestinationFolder()
    {
        if (string.IsNullOrWhiteSpace(DestinationFolder))
        {
            return "Destination folder is required.";
        }

        return Directory.Exists(DestinationFolder)
            ? string.Empty
            : "Destination folder does not exist.";
    }
}
