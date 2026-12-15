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
/// Each level is indented by three characters. The parser does not rely on the box-drawing characters
/// themselves: when the output was read with the wrong encoding they show up as "ÃÄ", "?" or "�", so any
/// prefix of spaces, line-drawing or non-ASCII characters is treated as tree drawing.
/// </summary>
public static class KiotaShowParser
{
    private const int IndentWidth = 3;

    /// <summary>Prefix of a root line: one space and a two-character connector, e.g. " ├─".</summary>
    private const int RootPrefixWidth = 3;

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
            var line = NormalizeMojibake(lines[i]);
            if (string.IsNullOrWhiteSpace(line))
            {
                break;
            }

            var prefix = PrefixLength(line);
            if (prefix < RootPrefixWidth)
            {
                // Not a tree line (e.g. the hint kiota prints after the tree).
                break;
            }

            var name = line[prefix..].Trim();
            if (name.Length == 0)
            {
                continue;
            }

            var depth = (prefix - RootPrefixWidth) / IndentWidth;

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

    /// <summary>Number of leading characters that belong to the tree drawing.</summary>
    private static int PrefixLength(string line)
    {
        var i = 0;
        while (i < line.Length && IsTreeChar(line[i]))
        {
            i++;
        }

        // A line must contain a connector, not only indentation.
        if (line.AsSpan(0, i).Trim().Length == 0)
        {
            return 0;
        }

        // The drawing is always three characters per level. A name that starts with a character that looks
        // like drawing ("-beta", "évents") would make the prefix longer: give those characters back.
        return i - (i % IndentWidth);
    }

    private static bool IsTreeChar(char c) =>
        c is ' ' or '\t' or '|' or '+' or '`' or '\\' or '-' or '?' || c > '\u007F';

    /// <summary>
    /// UTF-8 output read as Windows-1252 turns each box character into three characters ("â”œ").
    /// Collapse them back to one so the indentation keeps three characters per level.
    /// </summary>
    private static string NormalizeMojibake(string line)
    {
        if (!line.Contains("â”", StringComparison.Ordinal))
        {
            return line;
        }

        var builder = new System.Text.StringBuilder(line.Length);
        for (var i = 0; i < line.Length; i++)
        {
            if (i + 2 < line.Length && line[i] == 'â' && line[i + 1] == '”')
            {
                builder.Append('\u2500');
                i += 2;
            }
            else
            {
                builder.Append(line[i]);
            }
        }

        return builder.ToString();
    }
}
