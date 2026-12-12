using ArchTeck.AppKit.Updates;
using KiotaUiClient.Core.Application.Interfaces;
using Microsoft.Extensions.Logging;
using ReleaseInfo = KiotaUiClient.Core.Application.Interfaces.ReleaseInfo;

namespace KiotaUiClient.Infrastructure.Services;

/// <summary>App updates from GitHub releases, through the shared AppKit updater.</summary>
public partial class UpdateService : IUpdateService
{
    private static readonly UpdateOptions s_options = new(
        RepoOwner: "archteck",
        RepoName: "KiotaUiClient",
        AppName: "KiotaUiClient",
        UpdaterName: "KiotaUIUpdater",
        MainExecutableName: "KiotaUiClient");

    private readonly GitHubReleaseUpdater _updater;
    private readonly ILogger<UpdateService> _logger;

    public UpdateService(HttpClient http, ILogger<UpdateService> logger)
    {
        _updater = new GitHubReleaseUpdater(s_options, http);
        _logger = logger;
    }

    public string GetCurrentVersionString() => AppVersion.CurrentString();

    public async Task<OperationResult<ReleaseInfo>> GetLatestReleaseAsync(CancellationToken ct = default)
    {
        try
        {
            var latest = await _updater.GetLatestReleaseAsync(ct);
            if (latest is null)
            {
                return new OperationResult<ReleaseInfo>(false, default, "No suitable release asset found for your platform.");
            }

            var release = new ReleaseInfo(latest.TagName, latest.Name, latest.Version, latest.AssetName,
                latest.AssetDownloadUrl);
            return new OperationResult<ReleaseInfo>(true, release, "Latest release retrieved successfully.");
        }
        catch (Exception ex)
        {
            LogGetLatestReleaseFailed(ex);
            return new OperationResult<ReleaseInfo>(false, default, "Failed to query latest release.", ex.Message);
        }
    }

    public bool IsUpdateAvailable(Version latest) => GitHubReleaseUpdater.IsUpdateAvailable(latest);

    public async Task<OperationResult<string>> DownloadAssetAsync(string url, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        try
        {
            var file = await _updater.DownloadAssetAsync(url, progress, ct);
            return new OperationResult<string>(true, file, "Update package downloaded successfully.");
        }
        catch (Exception ex)
        {
            LogDownloadAssetFailed(ex, url);
            return new OperationResult<string>(false, default, "Failed to download update package.", ex.Message);
        }
    }

    public OperationResult<string> ExtractToNewFolder(string zipPath, string? versionLabel = null)
    {
        try
        {
            var target = GitHubReleaseUpdater.ExtractToNewFolder(zipPath, versionLabel);
            return new OperationResult<string>(true, target, "Update package extracted successfully.");
        }
        catch (Exception ex)
        {
            LogExtractUpdateFailed(ex, zipPath);
            return new OperationResult<string>(false, default, "Failed to extract update package.", ex.Message);
        }
    }

    public OperationResult StartUpdaterAndExit(string extractedDir, Action? shutdownAction = null)
    {
        try
        {
            var launch = _updater.StartUpdater(extractedDir);
            if (!launch.Started)
            {
                return OperationResult.Failure(launch.Message);
            }

            shutdownAction?.Invoke();
            return OperationResult.Success("Updater launched successfully.");
        }
        catch (Exception ex)
        {
            LogStartUpdaterFailed(ex, extractedDir);
            return OperationResult.Failure("Failed to start updater process.", ex.Message);
        }
    }

    [LoggerMessage(EventId = 2002, Level = LogLevel.Error,
        Message = "Failed to start updater process from {ExtractedDir}")]
    private partial void LogStartUpdaterFailed(Exception ex, string extractedDir);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Error,
        Message = "Failed to query latest release metadata")]
    private partial void LogGetLatestReleaseFailed(Exception ex);

    [LoggerMessage(EventId = 2005, Level = LogLevel.Error,
        Message = "Failed to download update asset from {Url}")]
    private partial void LogDownloadAssetFailed(Exception ex, string url);

    [LoggerMessage(EventId = 2006, Level = LogLevel.Error,
        Message = "Failed to extract update package {ZipPath}")]
    private partial void LogExtractUpdateFailed(Exception ex, string zipPath);
}
