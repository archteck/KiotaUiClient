using KiotaUiClient.Core.Application.Interfaces;
using KiotaUiClient.Core.Application.Models;
using KiotaUiClient.Core.Domain.Models;
using KiotaUiClient.ViewModels;
using Xunit;

namespace KiotaUiClient.Tests;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public async Task GenerateClientWithInvalidInputSetsValidationError()
    {
        var services = new TestServices();
        var vm = CreateViewModel(services);

        vm.Url = string.Empty;
        vm.DestinationFolder = string.Empty;

        await vm.GenerateClientCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.Contains("Please fix validation errors", vm.ErrorMessage);
        Assert.Equal(0, services.Kiota.GenerateClientCalls);
    }

    [Fact]
    public async Task GenerateClientWithServiceFailureUsesErrorMessageAndDetails()
    {
        var services = new TestServices
        {
            Kiota =
            {
                GenerateClientResult = OperationResult.Failure("Generation failed.", "Bad request")
            }
        };

        var vm = CreateViewModel(services);
        vm.Url = "https://example.com/openapi.json";
        vm.DestinationFolder = CreateTempDirectory();

        await vm.GenerateClientCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.Contains("Generation failed.", vm.ErrorMessage);
        Assert.Contains("Bad request", vm.ErrorMessage);
        Assert.Equal(1, services.Kiota.GenerateClientCalls);
    }

    [Fact]
    public async Task CheckForAppUpdateWithServiceFailureSetsErrorAndClearsAvailability()
    {
        var services = new TestServices
        {
            Update =
            {
                LatestReleaseResult = new OperationResult<ReleaseInfo>(false, default, "Release query failed.", "403")
            }
        };

        var vm = CreateViewModel(services);

        await vm.CheckForAppUpdateCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.False(vm.IsUpdateAvailable);
        Assert.Equal(string.Empty, vm.LatestVersion);
        Assert.Contains("Release query failed.", vm.ErrorMessage);
    }

    [Fact]
    public async Task DownloadAndRunUpdateWithSuccessfulFlowSetsLaunchedStatus()
    {
        var tempZip = Path.Combine(Path.GetTempPath(), $"update-{Guid.NewGuid():N}.zip");
        var extractedDir = CreateTempDirectory();
        var latest = new ReleaseInfo("v9.9.9", "Latest", new Version(9, 9, 9), "linux.zip", "https://example.com/linux.zip");

        var services = new TestServices
        {
            Update =
            {
                LatestReleaseResult = new OperationResult<ReleaseInfo>(true, latest, "ok"),
                IsUpdateAvailableResult = true,
                DownloadResult = new OperationResult<string>(true, tempZip, "downloaded"),
                ExtractResult = new OperationResult<string>(true, extractedDir, "extracted"),
                LaunchResult = OperationResult.Success("launched")
            }
        };

        var vm = CreateViewModel(services);

        await vm.DownloadAndRunUpdateCommand.ExecuteAsync(null);

        Assert.False(vm.HasError);
        Assert.Contains("Updater launched", vm.StatusMessage);
    }

    [Fact]
    public async Task CancelCurrentOperationCancelsInFlightGenerateOperation()
    {
        var services = new TestServices
        {
            Kiota =
            {
                BlockGenerateUntilCanceled = true
            }
        };

        var vm = CreateViewModel(services);
        vm.Url = "https://example.com/openapi.json";
        vm.DestinationFolder = CreateTempDirectory();

        var generateTask = vm.GenerateClientCommand.ExecuteAsync(null);

        var operationStarted = await WaitUntilAsync(() => vm.CanCancelOperation, timeoutMs: 2000);
        Assert.True(operationStarted);

        vm.CancelCurrentOperationCommand.Execute(null);
        await generateTask;

        Assert.False(vm.HasError);
        Assert.Equal("Operation canceled.", vm.StatusMessage);
        Assert.True(services.Kiota.GenerateClientCancellationObserved);
    }

    [Fact]
    public async Task CancelCurrentOperationCancelsInFlightUpdateOperation()
    {
        var services = new TestServices
        {
            Kiota =
            {
                BlockUpdateUntilCanceled = true
            }
        };

        var vm = CreateViewModel(services);
        vm.DestinationFolder = CreateTempDirectory();

        var updateTask = vm.UpdateClientCommand.ExecuteAsync(null);

        var operationStarted = await WaitUntilAsync(() => vm.CanCancelOperation, timeoutMs: 2000);
        Assert.True(operationStarted);

        vm.CancelCurrentOperationCommand.Execute(null);
        await updateTask;

        Assert.False(vm.HasError);
        Assert.Equal("Operation canceled.", vm.StatusMessage);
        Assert.True(services.Kiota.UpdateClientCancellationObserved);
    }

    [Fact]
    public async Task CancelCurrentOperationCancelsInFlightRefreshOperation()
    {
        var services = new TestServices
        {
            Kiota =
            {
                BlockRefreshUntilCanceled = true
            }
        };

        var vm = CreateViewModel(services);
        vm.DestinationFolder = CreateTempDirectory();

        var refreshTask = vm.RefreshClientCommand.ExecuteAsync(null);

        var operationStarted = await WaitUntilAsync(() => vm.CanCancelOperation, timeoutMs: 2000);
        Assert.True(operationStarted);

        vm.CancelCurrentOperationCommand.Execute(null);
        await refreshTask;

        Assert.False(vm.HasError);
        Assert.Equal("Operation canceled.", vm.StatusMessage);
        Assert.True(services.Kiota.RefreshClientCancellationObserved);
    }

    [Fact]
    public async Task SuccessfulGenerateRemembersProfileAndPassesIncludePaths()
    {
        var services = new TestServices();
        var vm = CreateViewModel(services);
        vm.Url = "https://example.com/openapi.json";
        vm.ClientName = "PetsClient";
        vm.Language = "C#";
        vm.IncludePathsText = "/pets/**\n/stores/{id}#GET";
        vm.DestinationFolder = CreateTempDirectory();

        await vm.GenerateClientCommand.ExecuteAsync(null);

        Assert.Equal(["/pets/**", "/stores/{id}#GET"], services.Kiota.LastIncludePaths);
        var profile = Assert.Single(vm.RecentProfiles);
        Assert.Equal("PetsClient", profile.ClientName);
        Assert.True(vm.HasRecentProfiles);
        Assert.True(vm.CanOpenOutputFolder);
        Assert.Contains("PetsClient", services.Settings.Strings[MainWindowViewModel.RecentProfilesKey]);
    }

    [Fact]
    public async Task FailedGenerateDoesNotRememberProfile()
    {
        var services = new TestServices { Kiota = { GenerateClientResult = OperationResult.Failure("boom") } };
        var vm = CreateViewModel(services);
        vm.Url = "https://example.com/openapi.json";
        vm.DestinationFolder = CreateTempDirectory();

        await vm.GenerateClientCommand.ExecuteAsync(null);

        Assert.Empty(vm.RecentProfiles);
        Assert.False(vm.CanOpenOutputFolder);
    }

    [Fact]
    public async Task InitializeLoadsRecentProfilesAndTheme()
    {
        var services = new TestServices();
        var first = CreateViewModel(services);
        first.Url = "https://example.com/a.json";
        first.ClientName = "AClient";
        first.Language = "Go";
        first.DestinationFolder = CreateTempDirectory();
        await first.GenerateClientCommand.ExecuteAsync(null);
        services.Settings.Strings[MainWindowViewModel.ThemeKey] = "Light";

        var vm = CreateViewModel(services);
        await vm.InitializeAsync();

        var profile = Assert.Single(vm.RecentProfiles);
        Assert.Equal("AClient", profile.ClientName);
        Assert.Equal("Light", vm.ThemeMode);
        Assert.Equal("Light", services.Ui.LastTheme);
        Assert.Equal("Kiota 1.0.0", vm.KiotaVersionText);
    }

    [Fact]
    public void SelectingRecentProfileFillsForm()
    {
        var services = new TestServices();
        var vm = CreateViewModel(services);
        var folder = CreateTempDirectory();
        var profile = new GenerationProfile
        {
            Url = "https://example.com/openapi.json",
            Namespace = "My.Ns",
            ClientName = "MyClient",
            Language = "C#",
            AccessModifier = "Internal",
            DestinationFolder = folder,
            ExcludePaths = ["/admin/**"]
        };

        vm.SelectedRecentProfile = profile;

        Assert.Equal("https://example.com/openapi.json", vm.Url);
        Assert.Equal("My.Ns", vm.Namespace);
        Assert.Equal("MyClient", vm.ClientName);
        Assert.Equal("C#", vm.Language);
        Assert.Equal("Internal", vm.AccessModifier);
        Assert.Equal(folder, vm.DestinationFolder);
        Assert.Equal("/admin/**", vm.ExcludePathsText);
    }

    [Fact]
    public async Task LockFileFillsOnlyEmptyFields()
    {
        var services = new TestServices
        {
            Kiota =
            {
                LockToReturn = new KiotaLock
                {
                    DescriptionLocation = "https://example.com/openapi.json",
                    ClientNamespaceName = "Lock.Ns",
                    ClientClassName = "LockClient",
                    Language = "CSharp",
                    TypeAccessModifier = "Internal",
                    IncludePatterns = ["/pets/**"]
                }
            }
        };
        var vm = CreateViewModel(services);
        vm.ClientName = "TypedByUser";
        var folder = CreateTempDirectory();
        vm.DestinationFolder = folder;

        await vm.LoadLockInfoAsync(folder);

        Assert.True(vm.HasLockInfo);
        Assert.Equal("https://example.com/openapi.json", vm.Url);
        Assert.False(vm.IsFileMode);
        Assert.Equal("Lock.Ns", vm.Namespace);
        Assert.Equal("TypedByUser", vm.ClientName);
        Assert.Equal("C#", vm.Language);
        Assert.Equal("Internal", vm.AccessModifier);
        Assert.Equal("/pets/**", vm.IncludePathsText);
    }

    [Fact]
    public async Task CopyCommandCopiesPreview()
    {
        var services = new TestServices();
        var vm = CreateViewModel(services);
        vm.Url = "https://example.com/openapi.json";

        await vm.CopyCommandCommand.ExecuteAsync(null);

        Assert.Equal("kiota generate -d https://example.com/openapi.json", services.Ui.LastClipboardText);
    }

    [Fact]
    public void DroppedFileSwitchesToFileModeAndDroppedFolderSetsDestination()
    {
        var vm = CreateViewModel(new TestServices());
        var folder = CreateTempDirectory();
        var file = Path.Combine(folder, "openapi.yaml");
        File.WriteAllText(file, "openapi: 3.0.0");

        vm.HandleDroppedPath(file);
        vm.HandleDroppedPath(folder);

        Assert.True(vm.IsFileMode);
        Assert.Equal(file, vm.Url);
        Assert.Equal(folder, vm.DestinationFolder);
    }

    [Fact]
    public void SplitPatternsAcceptsLinesAndCommas()
    {
        Assert.Equal(["/a/**", "/b", "/c#GET"], MainWindowViewModel.SplitPatterns(" /a/** \r\n/b, /c#GET\n\n"));
        Assert.Empty(MainWindowViewModel.SplitPatterns("   "));
    }

    [Fact]
    public async Task ChooseEndpointsWritesPickedPatterns()
    {
        var tree = new List<EndpointNode> { new("pets", "/pets") };
        var services = new TestServices
        {
            Kiota = { ShowResult = new OperationResult<IReadOnlyList<EndpointNode>>(true, tree, "1 path") },
            Ui = { PickerResult = new EndpointSelection(["/pets", "/pets/**"], []) }
        };
        var vm = CreateViewModel(services);
        vm.Url = "https://example.com/openapi.json";
        vm.IncludePathsText = "/old";
        vm.ExcludePathsText = "/old/admin/**";

        await vm.ChooseEndpointsCommand.ExecuteAsync(null);

        Assert.Equal(["/old"], services.Ui.PickerReceived!.IncludePaths);
        Assert.Equal(["/old/admin/**"], services.Ui.PickerReceived.ExcludePaths);
        Assert.Equal($"/pets{Environment.NewLine}/pets/**", vm.IncludePathsText);
        Assert.Equal(string.Empty, vm.ExcludePathsText);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task ChooseEndpointsCanWriteExcludePatterns()
    {
        var tree = new List<EndpointNode> { new("pets", "/pets") };
        var services = new TestServices
        {
            Kiota = { ShowResult = new OperationResult<IReadOnlyList<EndpointNode>>(true, tree, "1 path") },
            Ui = { PickerResult = new EndpointSelection([], ["/admin", "/admin/**"]) }
        };
        var vm = CreateViewModel(services);
        vm.Url = "https://example.com/openapi.json";
        vm.IncludePathsText = "/old";

        await vm.ChooseEndpointsCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, vm.IncludePathsText);
        Assert.Equal($"/admin{Environment.NewLine}/admin/**", vm.ExcludePathsText);
        Assert.Contains("2 exclude", vm.StatusMessage);
    }

    [Fact]
    public async Task ChooseEndpointsShowsKiotaError()
    {
        var services = new TestServices
        {
            Kiota = { ShowResult = new OperationResult<IReadOnlyList<EndpointNode>>(false, null, "kiota failed", "bad spec") }
        };
        var vm = CreateViewModel(services);
        vm.Url = "https://example.com/openapi.json";

        await vm.ChooseEndpointsCommand.ExecuteAsync(null);

        Assert.Contains("bad spec", vm.ErrorMessage);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public void LogLinesAreClassified()
    {
        var vm = CreateViewModel(new TestServices());
        vm.StatusMessage = "info line\nwarn: something\nGeneration completed successfully";
        vm.ErrorMessage = "boom";

        Assert.Equal(
            [LogLineKind.Info, LogLineKind.Warning, LogLineKind.Success, LogLineKind.Error],
            vm.LogLines.Select(l => l.Kind));
    }

    private static MainWindowViewModel CreateViewModel(TestServices services)
    {
        return new MainWindowViewModel(services.Kiota, services.Update, services.Settings, services.Ui);
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"kiota-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> predicate, int timeoutMs)
    {
        var started = DateTime.UtcNow;
        while ((DateTime.UtcNow - started).TotalMilliseconds < timeoutMs)
        {
            if (predicate())
            {
                return true;
            }

            await Task.Delay(25);
        }

        return predicate();
    }

    private sealed class TestServices
    {
        public FakeKiotaService Kiota { get; } = new();
        public FakeUpdateService Update { get; } = new();
        public FakeSettingsService Settings { get; } = new();
        public FakeUiService Ui { get; } = new();
    }

    private sealed class FakeKiotaService : IKiotaService
    {
        public int GenerateClientCalls { get; private set; }
        public bool GenerateClientCancellationObserved { get; private set; }
        public bool BlockGenerateUntilCanceled { get; set; }
        public bool BlockUpdateUntilCanceled { get; set; }
        public bool UpdateClientCancellationObserved { get; private set; }
        public bool BlockRefreshUntilCanceled { get; set; }
        public bool RefreshClientCancellationObserved { get; private set; }
        public OperationResult GenerateClientResult { get; set; } = OperationResult.Success("Client generated.");

        public KiotaLock? LockToReturn { get; set; }
        public IReadOnlyList<string>? LastIncludePaths { get; private set; }

        public Task<OperationResult> GenerateClient(string url, string ns, string clientName, string language, string accessModifier,
            string destination, bool clean, IReadOnlyList<string>? includePaths = null,
            IReadOnlyList<string>? excludePaths = null, CancellationToken ct = default)
        {
            GenerateClientCalls++;
            LastIncludePaths = includePaths;
            if (!BlockGenerateUntilCanceled)
            {
                return Task.FromResult(GenerateClientResult);
            }

            return WaitForCancellationAsync(ct);
        }

        private async Task<OperationResult> WaitForCancellationAsync(CancellationToken ct)
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                return GenerateClientResult;
            }
            catch (OperationCanceledException)
            {
                GenerateClientCancellationObserved = true;
                throw;
            }
        }

        public Task<OperationResult> GenerateKiotaClient(string url, string ns, string clientName, string language, string accessModifier,
            string destination, bool clean, IReadOnlyList<string>? includePaths = null,
            IReadOnlyList<string>? excludePaths = null, CancellationToken ct = default)
            => Task.FromResult(OperationResult.Success("Generated."));

        public Task<KiotaLock?> ReadLockAsync(string destination, CancellationToken ct = default)
            => Task.FromResult(LockToReturn);

        public string? GetLanguageLabel(string lockLanguage) => lockLanguage == "CSharp" ? "C#" : null;

        public string BuildGenerateCommandPreview(string url, string ns, string clientName, string language,
            string accessModifier, string destination, IReadOnlyList<string>? includePaths = null,
            IReadOnlyList<string>? excludePaths = null)
            => $"kiota generate -d {url}";

        public Task<string?> GetKiotaVersionAsync(CancellationToken ct = default) => Task.FromResult<string?>("1.0.0");

        public OperationResult<IReadOnlyList<EndpointNode>> ShowResult { get; set; } =
            new(false, null, "not configured");

        public Task<OperationResult<IReadOnlyList<EndpointNode>>> ShowEndpointsAsync(string url, CancellationToken ct = default)
            => Task.FromResult(ShowResult);

        public Task<OperationResult> UpdateClient(string destination, CancellationToken ct = default)
        {
            if (!BlockUpdateUntilCanceled)
            {
                return Task.FromResult(OperationResult.Success("Updated."));
            }

            return WaitForUpdateCancellationAsync(ct);
        }

        public Task<OperationResult> RefreshFromLock(string destination, string language = "", string accessModifier = "", CancellationToken ct = default)
        {
            if (!BlockRefreshUntilCanceled)
            {
                return Task.FromResult(OperationResult.Success("Refreshed."));
            }

            return WaitForRefreshCancellationAsync(ct);
        }

        public Task EnsureKiotaInstalled(CancellationToken ct = default) => Task.CompletedTask;

        public Task EnsureKiotaUpdated(CancellationToken ct = default) => Task.CompletedTask;

        private async Task<OperationResult> WaitForUpdateCancellationAsync(CancellationToken ct)
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                return OperationResult.Success("Updated.");
            }
            catch (OperationCanceledException)
            {
                UpdateClientCancellationObserved = true;
                throw;
            }
        }

        private async Task<OperationResult> WaitForRefreshCancellationAsync(CancellationToken ct)
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                return OperationResult.Success("Refreshed.");
            }
            catch (OperationCanceledException)
            {
                RefreshClientCancellationObserved = true;
                throw;
            }
        }
    }

    private sealed class FakeUpdateService : IUpdateService
    {
        public OperationResult<ReleaseInfo> LatestReleaseResult { get; set; } =
            new(false, default, "No release.");

        public bool IsUpdateAvailableResult { get; set; }

        public OperationResult<string> DownloadResult { get; set; } =
            new(false, default, "Download not configured.");

        public OperationResult<string> ExtractResult { get; set; } =
            new(false, default, "Extract not configured.");

        public OperationResult LaunchResult { get; set; } =
            OperationResult.Failure("Launch not configured.");

        public string GetCurrentVersionString() => "1.0.0";

        public Task<OperationResult<ReleaseInfo>> GetLatestReleaseAsync(CancellationToken ct = default)
            => Task.FromResult(LatestReleaseResult);

        public bool IsUpdateAvailable(Version latest) => IsUpdateAvailableResult;

        public Task<OperationResult<string>> DownloadAssetAsync(string url, IProgress<double>? progress = null, CancellationToken ct = default)
            => Task.FromResult(DownloadResult);

        public OperationResult<string> ExtractToNewFolder(string zipPath, string? versionLabel = null)
            => ExtractResult;

        public OperationResult StartUpdaterAndExit(string extractedDir, Action? shutdownAction = null)
            => LaunchResult;
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public Task<double> GetDoubleAsync(string key, double defaultValue) => Task.FromResult(defaultValue);

        public Task SetDoubleAsync(string key, double value) => Task.CompletedTask;

        public Dictionary<string, string> Strings { get; } = [];

        public Task<string?> GetStringAsync(string key)
            => Task.FromResult(Strings.TryGetValue(key, out var value) ? value : null);

        public Task SetStringAsync(string key, string value)
        {
            Strings[key] = value;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUiService : IUiService
    {
        public Task<string?> OpenFilePickerAsync(string title, string[] extensions) => Task.FromResult<string?>(null);

        public Task<string?> OpenFolderPickerAsync(string title) => Task.FromResult<string?>(null);

        public string? LastClipboardText { get; private set; }
        public string? LastTheme { get; private set; }

        public Task<bool> OpenFolderInFileManagerAsync(string path) => Task.FromResult(true);

        public Task CopyToClipboardAsync(string text)
        {
            LastClipboardText = text;
            return Task.CompletedTask;
        }

        public void ApplyTheme(string themeMode) => LastTheme = themeMode;

        public EndpointSelection? PickerResult { get; set; }
        public EndpointSelection? PickerReceived { get; private set; }

        public Task<EndpointSelection?> PickEndpointsAsync(IReadOnlyList<EndpointNode> tree,
            EndpointSelection current)
        {
            PickerReceived = current;
            return Task.FromResult(PickerResult);
        }
    }
}
