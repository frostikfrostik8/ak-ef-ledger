using System.Diagnostics;
using System.IO;
using System.Text;
using AefAccount.Localization;

namespace AefAccount.Services;

public sealed record UpdateResult(
    bool Ok,
    int ExitCode,
    string Output,
    string Error,
    TimeSpan Duration,
    string? FailureCode = null);

public sealed class UpdateService
{
    /// <summary>
    /// Жёсткий предохранитель на зависший процесс. Обычный снимок занимает
    /// секунды; VPN и техработы Skport могут растянуть его до нескольких
    /// минут, поэтому запас большой и не мешает штатной работе.
    /// </summary>
    private static readonly TimeSpan HardTimeout = TimeSpan.FromMinutes(10);

    private readonly string _repoRoot;
    private readonly string _dbPath;

    public UpdateService(string repoRoot, string dbPath)
    {
        _repoRoot = repoRoot;
        _dbPath = dbPath;
    }

    public async Task<UpdateResult> RunAsync(bool cacheArt, CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.StartNew();
        var script = Path.Combine(_repoRoot, "scripts", "snapshot.py");
        if (!File.Exists(script))
        {
            return new UpdateResult(false, -1, "", L.T("update_script_missing", script), started.Elapsed, "script_missing");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = "python",
            WorkingDirectory = _repoRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        startInfo.ArgumentList.Add(script);
        startInfo.ArgumentList.Add("--db");
        startInfo.ArgumentList.Add(_dbPath);
        if (!cacheArt) startInfo.ArgumentList.Add("--no-art-cache");
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(HardTimeout);

        try
        {
            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                return new UpdateResult(false, -1, "", L.T("update_python_failed"), started.Elapsed, "python_missing");
            }

            var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                TryKill(process);
                return new UpdateResult(false, -1, "", L.T("update_timeout"), started.Elapsed, "timeout");
            }
            catch (OperationCanceledException)
            {
                // Внешняя отмена (закрытие приложения/смена профиля) должна
                // остановить Python, а не оставить его работать в фоне.
                TryKill(process);
                return new UpdateResult(false, -1, "", L.T("update_cancelled"), started.Elapsed, "cancelled");
            }

            string output;
            string error;
            try
            {
                output = await outputTask;
                error = await errorTask;
            }
            catch (OperationCanceledException)
            {
                output = "";
                error = L.T("update_timeout");
            }

            return new UpdateResult(
                process.ExitCode == 0,
                process.ExitCode,
                output,
                error,
                started.Elapsed,
                process.ExitCode == 0 ? null : "crash");
        }
        catch (OperationCanceledException)
        {
            return new UpdateResult(false, -1, "", L.T("update_cancelled"), started.Elapsed, "cancelled");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return new UpdateResult(false, -1, "", L.T("update_python_failed"), started.Elapsed, "python_missing");
        }
        catch (Exception exception)
        {
            return new UpdateResult(false, -1, "", exception.Message, started.Elapsed, "unknown");
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Процесс уже завершился — ничего страшного.
        }
    }
}
