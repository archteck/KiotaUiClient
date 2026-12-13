namespace KiotaUiClient.Core.Application.Models;

/// <summary>The --include-path and --exclude-path patterns chosen in the endpoint picker.</summary>
public sealed record EndpointSelection(IReadOnlyList<string> IncludePaths, IReadOnlyList<string> ExcludePaths);
