namespace KiotaUiClient.Core.Application.Models;

/// <summary>One segment of the API path tree printed by <c>kiota show</c>.</summary>
public sealed class EndpointNode
{
    public EndpointNode(string name, string path)
    {
        Name = name;
        Path = path;
    }

    public string Name { get; }

    /// <summary>Full path from the root, e.g. /pets/{id}.</summary>
    public string Path { get; }

    public List<EndpointNode> Children { get; } = [];
}
