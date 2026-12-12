using KiotaUiClient.Core.Application.Models;

namespace KiotaUiClient.Infrastructure.Services;

/// <summary>
/// Parses the tree that <c>kiota show</c> prints, for example:
/// <code>
/// /
///  ├─pets
///  │  └─{id}
///  └─stores
/// </code>
/// Each level is indented by three characters.
/// </summary>
public static class KiotaShowParser
{
    private const int IndentWidth = 3;

    public static IReadOnlyList<EndpointNode> Parse(string output)
    {
        var roots = new List<EndpointNode>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return roots;
        }

        var lines = output.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
        var start = Array.FindIndex(lines, l => l.Trim() == "/");
        if (start < 0)
        {
            return roots;
        }

        // Stack of the last node seen at each depth.
        var stack = new List<EndpointNode>();
        for (var i = start + 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
            {
                break;
            }

            var marker = IndexOfConnector(line);
            if (marker < 0)
            {
                break;
            }

            var depth = Math.Max(0, (marker - 1) / IndentWidth);
            var name = line[(marker + 2)..].Trim();
            if (name.Length == 0)
            {
                continue;
            }

            if (depth > stack.Count)
            {
                // Malformed indentation: attach to the deepest known parent.
                depth = stack.Count;
            }

            var parent = depth == 0 ? null : stack[depth - 1];
            var node = new EndpointNode(name, (parent?.Path ?? string.Empty) + "/" + name);
            if (parent is null)
            {
                roots.Add(node);
            }
            else
            {
                parent.Children.Add(node);
            }

            if (stack.Count > depth)
            {
                stack.RemoveRange(depth, stack.Count - depth);
            }

            stack.Add(node);
        }

        return roots;
    }

    private static int IndexOfConnector(string line)
    {
        var a = line.IndexOf("├─", StringComparison.Ordinal);
        var b = line.IndexOf("└─", StringComparison.Ordinal);
        if (a < 0)
        {
            return b;
        }

        return b < 0 ? a : Math.Min(a, b);
    }
}
