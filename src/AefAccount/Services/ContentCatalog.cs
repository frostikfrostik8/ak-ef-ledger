using System.IO;
using System.Text;
using System.Text.Json;
using AefAccount.Localization;

namespace AefAccount.Services;

public sealed record AchievementTranslation(
    string Title,
    string Description,
    string Condition,
    string Group,
    string? Short = null,
    string DescriptionEn = "",
    string ConditionEn = "");

public sealed record WeaponTranslation(string Title, string? Short = null);
public sealed record MissionTranslation(string Title);

/// <summary>
/// Названия и описания игрового контента (достижения, оружие, миссии, группы).
/// RU-текст и EN-описания лежат отдельно от UI-строк: исходник —
/// <c>content/ru.json</c> рядом с exe, резерв — встроенный ресурс.
/// Ключ — точное имя из API/БД.
/// </summary>
public static class ContentCatalog
{
    private sealed class Catalog
    {
        public Dictionary<string, AchievementTranslation> Achievements { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, WeaponTranslation> Weapons { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, MissionTranslation> Missions { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Groups { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Dictionary<string, Catalog> Catalogs = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();
    private static bool _loaded;

    public static string? Directory => Path.Combine(AppContext.BaseDirectory, "content");

    public static void Initialize()
    {
        lock (Gate)
        {
            Catalogs.Clear();
            LoadEmbedded();
            LoadExternal();
            _loaded = true;
        }
    }

    private static void EnsureLoaded()
    {
        if (!_loaded) Initialize();
    }

    public static bool IsRussian =>
        LocalizationService.Instance.CurrentLanguage.StartsWith("ru", StringComparison.OrdinalIgnoreCase);

    public static AchievementTranslation? Achievement(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        EnsureLoaded();
        return Current().Achievements.GetValueOrDefault(Normalize(name));
    }

    public static WeaponTranslation? Weapon(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        EnsureLoaded();
        return Current().Weapons.GetValueOrDefault(Normalize(name));
    }

    public static string AchievementTitle(string? name)
    {
        var entry = Achievement(name);
        if (!IsRussian || entry?.Title is not { Length: > 0 } title)
            return string.IsNullOrWhiteSpace(name) ? "" : name;
        return title;
    }

    public static string AchievementDescription(string? name)
    {
        var entry = Achievement(name);
        if (entry is null) return "";
        return IsRussian ? entry.Description : entry.DescriptionEn;
    }

    public static string AchievementCondition(string? name)
    {
        var entry = Achievement(name);
        if (entry is null) return "";
        return IsRussian ? entry.Condition : entry.ConditionEn;
    }

    public static string AchievementGroup(string? group)
    {
        if (string.IsNullOrWhiteSpace(group) || !IsRussian) return group ?? "";
        EnsureLoaded();
        return Current().Groups.GetValueOrDefault(Normalize(group)) ?? group;
    }

    public static string WeaponTitle(string? name)
    {
        var entry = Weapon(name);
        if (!IsRussian || entry?.Title is not { Length: > 0 } title)
            return string.IsNullOrWhiteSpace(name) ? "" : name;
        return title;
    }

    public static MissionTranslation? Mission(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        EnsureLoaded();
        return Current().Missions.GetValueOrDefault(Normalize(name));
    }

    public static string MissionTitle(string? name)
    {
        var entry = Mission(name);
        if (!IsRussian || entry?.Title is not { Length: > 0 } title)
            return string.IsNullOrWhiteSpace(name) ? "" : name;
        return title;
    }

    private static Catalog Current()
    {
        var language = LocalizationService.Instance.CurrentLanguage;
        var code = language.Split('-', '_')[0];
        if (Catalogs.TryGetValue(code, out var catalog)) return catalog;
        if (Catalogs.TryGetValue("ru", out var russian)) return russian;
        return new Catalog();
    }

    private static void LoadEmbedded()
    {
        var assembly = typeof(ContentCatalog).Assembly;
        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            if (!resourceName.EndsWith(".content.ru.json", StringComparison.OrdinalIgnoreCase)) continue;
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null) continue;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            Parse("ru", reader.ReadToEnd());
        }
    }

    private static void LoadExternal()
    {
        var directory = Directory;
        if (directory is null || !System.IO.Directory.Exists(directory)) return;

        foreach (var file in System.IO.Directory.EnumerateFiles(directory, "*.json"))
        {
            var code = Path.GetFileNameWithoutExtension(file);
            if (string.IsNullOrWhiteSpace(code) || code.StartsWith('_')) continue;
            try
            {
                Parse(code, File.ReadAllText(file, Encoding.UTF8));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                // Битый внешний каталог не должен ломать приложение.
            }
        }
    }

    private static void Parse(string code, string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object) return;

        var catalog = Catalogs.TryGetValue(code, out var existing) ? existing : new Catalog();
        foreach (var property in document.RootElement.EnumerateObject())
        {
            switch (property.Name)
            {
                case "groups" when property.Value.ValueKind == JsonValueKind.Object:
                    foreach (var item in property.Value.EnumerateObject())
                    {
                        if (item.Value.ValueKind == JsonValueKind.String)
                            catalog.Groups[Normalize(item.Name)] = item.Value.GetString() ?? "";
                    }
                    break;

                case "achievements" when property.Value.ValueKind == JsonValueKind.Object:
                    foreach (var item in property.Value.EnumerateObject())
                    {
                        if (item.Value.ValueKind != JsonValueKind.Object) continue;
                        var title = ReadString(item.Value, "title");
                        if (string.IsNullOrWhiteSpace(title)) continue;
                        catalog.Achievements[Normalize(item.Name)] = new AchievementTranslation(
                            title,
                            ReadString(item.Value, "description"),
                            ReadString(item.Value, "condition"),
                            ReadString(item.Value, "group"),
                            ReadString(item.Value, "short"),
                            ReadString(item.Value, "description_en"),
                            ReadString(item.Value, "condition_en"));
                    }
                    break;

                case "weapons" when property.Value.ValueKind == JsonValueKind.Object:
                    foreach (var item in property.Value.EnumerateObject())
                    {
                        var title = item.Value.ValueKind == JsonValueKind.String
                            ? item.Value.GetString() ?? ""
                            : ReadString(item.Value, "title");
                        if (string.IsNullOrWhiteSpace(title)) continue;
                        var shortName = item.Value.ValueKind == JsonValueKind.Object
                            ? ReadString(item.Value, "short")
                            : null;
                        catalog.Weapons[Normalize(item.Name)] = new WeaponTranslation(title, shortName);
                    }
                    break;

                case "missions" when property.Value.ValueKind == JsonValueKind.Object:
                    foreach (var item in property.Value.EnumerateObject())
                    {
                        var title = item.Value.ValueKind == JsonValueKind.String
                            ? item.Value.GetString() ?? ""
                            : ReadString(item.Value, "title");
                        if (string.IsNullOrWhiteSpace(title)) continue;
                        catalog.Missions[Normalize(item.Name)] = new MissionTranslation(title);
                    }
                    break;
            }
        }

        Catalogs[code] = catalog;
    }

    private static string ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>
    /// Ключ сравнения: кавычки, регистр и лишние пробелы не должны мешать
    /// точному совпадению имени из БД.
    /// </summary>
    private static string Normalize(string value)
    {
        var builder = new StringBuilder(value.Length);
        var lastSpace = true;
        foreach (var character in value.Trim())
        {
            var c = character switch
            {
                '“' or '”' or '„' or '«' or '»' => '"',
                '\u00A0' => ' ',
                _ => character,
            };
            if (char.IsWhiteSpace(c))
            {
                if (lastSpace) continue;
                c = ' ';
                lastSpace = true;
            }
            else
            {
                lastSpace = false;
            }
            builder.Append(c);
        }
        return builder.ToString().Trim();
    }
}
