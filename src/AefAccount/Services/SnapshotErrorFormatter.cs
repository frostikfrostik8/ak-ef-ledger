using AefAccount.Localization;

namespace AefAccount.Services;

public sealed record SnapshotFailureInfo(string Message, string Detail);

/// <summary>
/// Превращает вывод упавшего snapshot.py в короткую понятную плашку.
/// Полный traceback остаётся в Detail и не показывается Primary-текстом.
/// </summary>
public static class SnapshotErrorFormatter
{
    public static SnapshotFailureInfo Format(string? output, string? error, string? failureCode = null)
    {
        var combined = string.Join("\n", new[] { output, error }.Where(value => !string.IsNullOrWhiteSpace(value)));
        var detected = DetectCode(combined);
        var code = failureCode is null or "crash" or "unknown"
            ? (detected != "unknown" ? detected : failureCode ?? "unknown")
            : failureCode;
        var message = code switch
        {
            "script_missing" => L.T("snapshot_error_script_missing"),
            "python_missing" => L.T("snapshot_error_python_missing"),
            "timeout" => L.T("snapshot_error_timeout"),
            "cancelled" => L.T("snapshot_error_cancelled"),
            "token" => L.T("snapshot_error_token"),
            "server" => L.T("snapshot_error_server"),
            "network" => L.T("snapshot_error_network"),
            _ => L.T("snapshot_error_unknown"),
        };

        return new SnapshotFailureInfo(message, LastMeaningfulLine(combined));
    }

    private static string DetectCode(string text)
    {
        if (text.Length == 0) return "unknown";

        var marked = text.Split('\n')
            .Select(line => line.Trim())
            .FirstOrDefault(line => line.StartsWith("SNAPSHOT_ERROR:", StringComparison.OrdinalIgnoreCase));
        if (marked is not null)
        {
            var code = marked["SNAPSHOT_ERROR:".Length..].Split(':', 2)[0].Trim();
            if (code.Length > 0) return code.ToLowerInvariant();
        }

        var lower = text.ToLowerInvariant();
        if (lower.Contains("timed out") || lower.Contains("timeout") || lower.Contains("не ответил вовремя")) return "timeout";
        if (lower.Contains("нет токена") || lower.Contains("no token")) return "token";
        if (lower.Contains("http error 5") || lower.Contains("http error 401") || lower.Contains("http error 403") ||
            lower.Contains("service unavailable") || lower.Contains("maintenance")) return "server";
        if (lower.Contains("getaddrinfo") || lower.Contains("urlerror") || lower.Contains("ssl") ||
            lower.Contains("name or service not known") || lower.Contains("connection refused") ||
            lower.Contains("no route to host")) return "network";
        return "unknown";
    }

    private static string LastMeaningfulLine(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith("Traceback", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var marked = lines.LastOrDefault(line => line.StartsWith("SNAPSHOT_ERROR:", StringComparison.OrdinalIgnoreCase));
        var candidate = marked ?? lines.LastOrDefault() ?? "";
        if (marked is not null)
        {
            var body = marked["SNAPSHOT_ERROR:".Length..];
            var separator = body.IndexOf(':');
            candidate = separator >= 0 ? body[(separator + 1)..].Trim() : body.Trim();
        }
        if (candidate.Length > 400) candidate = candidate[..400] + "…";
        return candidate;
    }
}
