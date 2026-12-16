using System.Diagnostics;
using System.Text;
using ReType.Core.Logging;

namespace ReType.Converters;

/// <summary>Locates and runs external tool executables (ffmpeg, pandoc).</summary>
public static class ToolRunner
{
    public sealed record ToolResult(int ExitCode, string StandardOutput, string StandardError);

    /// <summary>Keeps log lines bounded when a tool spews diagnostics.</summary>
    private const int MaxLoggedOutput = 2000;

    /// <summary>
    /// Resolves a tool executable by name. Search order: the thirdparty\bin folder
    /// next to the running app, then the PATH environment variable.
    /// </summary>
    public static string? Locate(string executableName)
    {
        var local = Path.Combine(AppContext.BaseDirectory, "thirdparty", "bin", executableName);
        if (File.Exists(local))
        {
            return local;
        }

        foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
        {
            if (entry.Length == 0)
            {
                continue;
            }

            try
            {
                var candidate = Path.Combine(entry.Trim(), executableName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (Exception)
            {
                // Malformed PATH entries are skipped.
            }
        }

        return null;
    }

    public static async Task<ToolResult> RunAsync(
        string executable,
        string arguments,
        TimeSpan? timeout,
        CancellationToken cancellationToken,
        IProgress<string>? stdoutLines = null)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        Log.Info($"Tool: {Path.GetFileName(executable)} {arguments}");
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start {executable}");

        Task<string> stdoutTask = stdoutLines is null
            ? process.StandardOutput.ReadToEndAsync(cancellationToken)
            : ReadAndReportAsync(process.StandardOutput, stdoutLines, cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout is not null)
        {
            timeoutCts.CancelAfter(timeout.Value);
        }

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            Log.Error($"Tool timed out: {Path.GetFileName(executable)} {arguments}");
            throw new TimeoutException($"{Path.GetFileName(executable)} timed out");
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }

        var result = new ToolResult(process.ExitCode, await stdoutTask, await stderrTask);
        if (result.ExitCode != 0)
        {
            Log.Error($"Tool failed (exit {result.ExitCode}): {Path.GetFileName(executable)} {arguments}\n{Truncate(result.StandardError)}");
        }

        return result;
    }

    private static string Truncate(string text) =>
        text.Length <= MaxLoggedOutput ? text : text[..MaxLoggedOutput] + "...";

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static async Task<string> ReadAndReportAsync(StreamReader reader, IProgress<string> lines, CancellationToken cancellationToken)
    {
        var all = new StringBuilder();
        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken)) is not null)
        {
            all.AppendLine(line);
            lines.Report(line);
        }

        return all.ToString();
    }
}
