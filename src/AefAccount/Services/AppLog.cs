using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AefAccount.Services;

/// <summary>
/// Minimal crash log. Writes under %LOCALAPPDATA%\AkEfLedger\logs and removes
/// account ids, token-like strings and the current user name before writing.
/// Logging must never throw: it is called from the last-chance handlers.
/// </summary>
public static class AppLog
{
    private const long MaxBytes = 2 * 1024 * 1024;
    private static readonly object Gate = new();

    public static string DirectoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AkEfLedger",
        "logs");

    public static string? LastPath { get; private set; }

    public static string? Error(string source, Exception exception)
    {
        try
        {
            var text = Sanitize(
                $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {source}{Environment.NewLine}" +
                $"{exception}{Environment.NewLine}{Environment.NewLine}");

            lock (Gate)
            {
                Directory.CreateDirectory(DirectoryPath);
                var path = Path.Combine(DirectoryPath, $"app-{DateTime.Now:yyyyMMdd}.log");
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    File.Move(path, path + ".1", true);

                File.AppendAllText(path, text, new UTF8Encoding(false));
                LastPath = path;
                return path;
            }
        }
        catch (Exception)
        {
            // A broken log must not replace the original error with another one.
            return null;
        }
    }

    private static string Sanitize(string text)
    {
        var value = text;

        var user = Environment.UserName;
        if (!string.IsNullOrWhiteSpace(user))
        {
            value = Regex.Replace(
                value,
                @"\b" + Regex.Escape(user) + @"\b",
                "<user>",
                RegexOptions.IgnoreCase);
        }

        value = Regex.Replace(
            value,
            @"(?i)\b(authorization|auth)\s*[:=]\s*(?:bearer\s+)?[^\s&,;""']+",
            "$1=<redacted>");
        value = Regex.Replace(
            value,
            @"(?i)[""']?\b([\w.-]*(?:token|cred|sign|cookie|secret|password)[\w.-]*)\b[""']?\s*[:=]\s*[""']?[^\s&,;""']+[""']?",
            "$1=<redacted>");
        value = Regex.Replace(
            value,
            @"(?i)[""']?\b(uid|user_?id|role_?id|char_?id)\b[""']?\s*[:=]\s*[""']?[A-Za-z0-9_-]+[""']?",
            "$1=<id>");
        value = Regex.Replace(value, @"\d{6,}", "<id>");
        value = Regex.Replace(value, @"[A-Za-z0-9+/_\-]{32,}={0,2}", "<redacted>");
        return value;
    }
}
