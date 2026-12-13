using System.Diagnostics;
using ArchTeck.AppKit.Tools;
using KiotaUiClient.Core.Application.Interfaces;

namespace KiotaUiClient.Infrastructure.Services;

public class ProcessRunner : IProcessRunner
{
    public async Task<ProcessExecutionResult> ExecuteAsync(string file, CancellationToken ct = default, params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = file,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            // Read the raw bytes and pick the encoding afterwards: on Windows kiota may write the OEM code page.
            StandardOutputEncoding = ConsoleOutputDecoder.ByteEncoding,
            StandardErrorEncoding = ConsoleOutputDecoder.ByteEncoding,
        };

        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        // Finds dotnet/kiota when the app's PATH lacks them (opened from Finder, or kiota installed just now).
        DotnetTools.Prepare(psi);

        var outputBuilder = new System.Text.StringBuilder();
        var errorBuilder = new System.Text.StringBuilder();

        Process? started;
        try
        {
            started = Process.Start(psi);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            return new ProcessExecutionResult(-1, string.Empty,
                $"Could not start '{file}': {ex.Message}. Is the .NET SDK installed?");
        }

        using var proc = started;
        if (proc is null)
        {
            return new ProcessExecutionResult(-1, string.Empty, $"Failed to start process '{file}'.");
        }

        var outputTask = Task.Run(() =>
        {
            using var reader = proc.StandardOutput;
            while (!reader.EndOfStream)
            {
                ct.ThrowIfCancellationRequested();
                var line = reader.ReadLine();
                if (line != null)
                {
                    outputBuilder.AppendLine(line);
                }
            }
        }, ct);

        var errorTask = Task.Run(() =>
        {
            using var reader = proc.StandardError;
            while (!reader.EndOfStream)
            {
                ct.ThrowIfCancellationRequested();
                var line = reader.ReadLine();
                if (line != null)
                {
                    errorBuilder.AppendLine(line);
                }
            }
        }, ct);

        try
        {
            await Task.WhenAll(outputTask, errorTask, proc.WaitForExitAsync(ct));
        }
        catch (OperationCanceledException)
        {
            if (!proc.HasExited)
            {
                proc.Kill(true);
            }

            throw;
        }

        return new ProcessExecutionResult(proc.ExitCode, ConsoleOutputDecoder.Decode(outputBuilder.ToString()),
            ConsoleOutputDecoder.Decode(errorBuilder.ToString()));
    }
}
