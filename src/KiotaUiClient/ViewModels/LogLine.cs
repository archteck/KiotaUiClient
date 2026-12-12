namespace KiotaUiClient.ViewModels;

public enum LogLineKind
{
    Info,
    Success,
    Warning,
    Error
}

/// <summary>One line of the output log, classified so the view can colour it.</summary>
public sealed record LogLine(string Text, LogLineKind Kind)
{
    public bool IsError => Kind == LogLineKind.Error;
    public bool IsWarning => Kind == LogLineKind.Warning;
    public bool IsSuccess => Kind == LogLineKind.Success;

    public static LogLineKind Classify(string line)
    {
        var text = line.TrimStart();
        if (text.StartsWith("crit", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("fail", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("error", StringComparison.OrdinalIgnoreCase) ||
            text.Contains(" error ", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("exception", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("failed", StringComparison.OrdinalIgnoreCase))
        {
            return LogLineKind.Error;
        }

        if (text.StartsWith("warn", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("warning", StringComparison.OrdinalIgnoreCase))
        {
            return LogLineKind.Warning;
        }

        if (text.Contains("successfully", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("Generation completed", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("up to date", StringComparison.OrdinalIgnoreCase))
        {
            return LogLineKind.Success;
        }

        return LogLineKind.Info;
    }
}
