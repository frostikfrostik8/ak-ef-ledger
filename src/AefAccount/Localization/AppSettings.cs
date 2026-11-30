using System.IO;
using System.Text.Json;
using AefAccount.Services;

namespace AefAccount.Localization;

/// <summary>
/// Небольшие пользовательские настройки в %LOCALAPPDATA%\AkEfLedger\settings.json.
/// Файл переживает переустановку приложения и не требует прав на папку exe.
/// Настройки хранятся как «ключ → строка», чтобы новые ключи не стирали старые.
/// </summary>
internal static class AppSettings
{
    private const string LanguageKey = "language";
    private const string ArtDirectoryKey = "artDir";
    private const string AutoArtKey = "autoArtDownload";

    private static readonly object Gate = new();

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AkEfLedger",
        "settings.json");

    public static string? LoadLanguagePreference() => Read(LanguageKey);

    public static bool SaveLanguagePreference(string code) => Write(LanguageKey, code);

    public static string? LoadArtDirectory() => Read(ArtDirectoryKey);

    public static bool SaveArtDirectory(string? path) => Write(ArtDirectoryKey, path);

    /// <summary>По умолчанию выключено: приложение не ходит в сеть без согласия.</summary>
    public static bool LoadAutoDownloadArt() =>
        string.Equals(Read(AutoArtKey), "true", StringComparison.OrdinalIgnoreCase);

    public static bool SaveAutoDownloadArt(bool value) =>
        Write(AutoArtKey, value ? "true" : null);

    private static string? Read(string key)
    {
        lock (Gate)
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                using var document = JsonDocument.Parse(File.ReadAllText(FilePath));
                return document.RootElement.ValueKind == JsonValueKind.Object &&
                       document.RootElement.TryGetProperty(key, out var value) &&
                       value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                or JsonException or ArgumentException or NotSupportedException)
            {
                return null;
            }
        }
    }

    private static bool Write(string key, string? value)
    {
        lock (Gate)
        {
            try
            {
                var values = LoadAll();
                if (values is null) return false;
                if (string.IsNullOrWhiteSpace(value)) values.Remove(key);
                else values[key] = value;

                var directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

                var temporary = FilePath + ".tmp";
                using (var stream = File.Create(temporary))
                using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
                {
                    writer.WriteStartObject();
                    foreach (var (name, text) in values.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                        writer.WriteString(name, text);
                    writer.WriteEndObject();
                }
                File.Move(temporary, FilePath, true);
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                or ArgumentException or NotSupportedException)
            {
                // Настройка не критична: при следующем запуске снова сработает автоопределение.
                return false;
            }
        }
    }

    private static Dictionary<string, string>? LoadAll()
    {
        if (!File.Exists(FilePath))
            return new Dictionary<string, string>(StringComparer.Ordinal);

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            var text = File.ReadAllText(FilePath);
            if (string.IsNullOrWhiteSpace(text))
                return values;

            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return PreserveCorrupt() ? values : null;

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                    values[property.Name] = property.Value.GetString() ?? "";
            }
            return values;
        }
        catch (JsonException)
        {
            // Битый JSON сохраняем рядом и начинаем с чистых настроек.
            return PreserveCorrupt() ? values : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            // Не перезаписываем нечитаемый файл: иначе потеряем остальные настройки.
            return null;
        }
    }

    private static bool PreserveCorrupt()
    {
        try
        {
            var backup = FilePath + ".bad";
            File.Move(FilePath, backup, true);
            AppLog.Error("settings", new InvalidDataException($"settings.json was corrupt; moved to {backup}"));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
