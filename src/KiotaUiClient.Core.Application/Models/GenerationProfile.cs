namespace KiotaUiClient.Core.Application.Models;

/// <summary>
/// A set of generation inputs remembered between sessions so a client can be regenerated without retyping.
/// </summary>
public sealed record GenerationProfile
{
    public string Url { get; init; } = string.Empty;
    public bool IsFileMode { get; init; }
    public string Namespace { get; init; } = string.Empty;
    public string ClientName { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
    public string AccessModifier { get; init; } = string.Empty;
    public string DestinationFolder { get; init; } = string.Empty;
    public IReadOnlyList<string> IncludePaths { get; init; } = [];
    public IReadOnlyList<string> ExcludePaths { get; init; } = [];
    public DateTimeOffset LastUsed { get; init; }

    public string DisplayName
    {
        get
        {
            var name = string.IsNullOrWhiteSpace(ClientName) ? "Client" : ClientName;
            var language = string.IsNullOrWhiteSpace(Language) ? "?" : Language;
            var folder = string.IsNullOrWhiteSpace(DestinationFolder)
                ? string.Empty
                : Path.GetFileName(DestinationFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return $"{name} ({language}) → {folder}";
        }
    }

    public bool IsSameTarget(GenerationProfile other)
        => string.Equals(Url, other.Url, StringComparison.OrdinalIgnoreCase)
           && string.Equals(DestinationFolder, other.DestinationFolder, StringComparison.Ordinal);
}
