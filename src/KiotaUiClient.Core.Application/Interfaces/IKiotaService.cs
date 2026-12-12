using KiotaUiClient.Core.Application.Models;
using KiotaUiClient.Core.Domain.Models;

namespace KiotaUiClient.Core.Application.Interfaces;

public interface IKiotaService
{
    Task<OperationResult> GenerateClient(
        string url,
        string ns,
        string clientName,
        string language,
        string accessModifier,
        string destination,
        bool clean,
        IReadOnlyList<string>? includePaths = null,
        IReadOnlyList<string>? excludePaths = null,
        CancellationToken ct = default);

    Task<OperationResult> GenerateKiotaClient(
        string url,
        string ns,
        string clientName,
        string language,
        string accessModifier,
        string destination,
        bool clean,
        IReadOnlyList<string>? includePaths = null,
        IReadOnlyList<string>? excludePaths = null,
        CancellationToken ct = default);

    Task<OperationResult> UpdateClient(string destination, CancellationToken ct = default);

    Task<OperationResult> RefreshFromLock(
        string destination,
        string language = "",
        string accessModifier = "",
        CancellationToken ct = default);

    /// <summary>Reads kiota-lock.json from the folder, or returns null when it is missing or invalid.</summary>
    Task<KiotaLock?> ReadLockAsync(string destination, CancellationToken ct = default);

    /// <summary>Maps a language value as stored in kiota-lock.json (e.g. "CSharp") to the UI label (e.g. "C#").</summary>
    string? GetLanguageLabel(string lockLanguage);

    /// <summary>Builds the kiota command line equivalent to a generate call, for preview and copy.</summary>
    string BuildGenerateCommandPreview(
        string url,
        string ns,
        string clientName,
        string language,
        string accessModifier,
        string destination,
        IReadOnlyList<string>? includePaths = null,
        IReadOnlyList<string>? excludePaths = null);

    /// <summary>Runs <c>kiota show</c> and returns the API path tree.</summary>
    Task<OperationResult<IReadOnlyList<EndpointNode>>> ShowEndpointsAsync(string url, CancellationToken ct = default);

    /// <summary>Returns the installed Kiota version, or null when Kiota is not installed.</summary>
    Task<string?> GetKiotaVersionAsync(CancellationToken ct = default);

    Task EnsureKiotaInstalled(CancellationToken ct = default);
    Task EnsureKiotaUpdated(CancellationToken ct = default);
}
