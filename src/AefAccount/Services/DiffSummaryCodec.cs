using System.Globalization;
using System.Text;
using AefAccount.Localization;

namespace AefAccount.Services;

public enum DiffTokenKind
{
    Unknown,
    FirstSnapshot,
    NoChanges,
    NewOperators,
    RemovedOperators,
    Potentials,
    Levels,
    Evolve,
    Weapons,
    Skills,
    Talents,
    Gear,
    AchievementsAdded,
    AchievementsRemoved,
    AchievementsPlated,
    AchievementLevels,
    Resources,
    Regions,
    Outposts,
    Collections,
}

public sealed record DiffToken(DiffTokenKind Kind, int Count, string Raw);

/// <summary>
/// Разбирает сводку изменений, сохранённую в БД старыми версиями
/// (<c>+2 оп.</c>, <c>пот ×3</c>, <c>домены</c>), и собирает её заново
/// на языке интерфейса. Неизвестные токены остаются как есть, числа не
/// теряются.
/// </summary>
public static class DiffSummaryCodec
{
    public static string Format(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var tokens = Parse(raw);
        if (tokens.Count == 0) return raw;

        var parts = new List<string>(tokens.Count);
        foreach (var token in tokens)
        {
            var text = FormatToken(token);
            if (!string.IsNullOrWhiteSpace(text)) parts.Add(text);
        }
        return parts.Count == 0 ? raw : string.Join("; ", parts);
    }

    public static IReadOnlyList<DiffToken> Parse(string raw)
    {
        var result = new List<DiffToken>();
        foreach (var part in raw.Split("; ", StringSplitOptions.RemoveEmptyEntries))
        {
            var token = ParseToken(part.Trim());
            if (token is not null) result.Add(token);
        }
        return result;
    }

    private static DiffToken? ParseToken(string value)
    {
        if (value.Length == 0) return null;

        var normalized = value.Replace('−', '-').Replace('–', '-').Replace('—', '-').Trim();
        if (Matches(normalized, "первый снимок", "first snapshot")) return new(DiffTokenKind.FirstSnapshot, 0, value);
        if (Matches(normalized, "без изменений", "no changes")) return new(DiffTokenKind.NoChanges, 0, value);

        var (name, count, sign) = SplitCount(normalized);
        var key = NormalizeName(name);

        if (key is "оп" or "оп." or "operators")
        {
            return new(sign < 0 ? DiffTokenKind.RemovedOperators : DiffTokenKind.NewOperators, count, value);
        }

        var kind = key switch
        {
            "пот" or "потенциалы" or "potential" or "potentials" => DiffTokenKind.Potentials,
            "ур" or "ур." or "уровни" or "level" or "levels" => DiffTokenKind.Levels,
            "e" or "evolve" or "повышения" => DiffTokenKind.Evolve,
            "оружие" or "weapons" => DiffTokenKind.Weapons,
            "скиллы" or "навыки" or "skills" => DiffTokenKind.Skills,
            "таланты" or "talents" => DiffTokenKind.Talents,
            "гир" or "снаряжение" or "gear" => DiffTokenKind.Gear,
            "достиж" or "достиж." or "достижения" or "achievements" => sign < 0
                ? DiffTokenKind.AchievementsRemoved
                : DiffTokenKind.AchievementsAdded,
            "плашки" or "медали" or "plates" => DiffTokenKind.AchievementsPlated,
            "ур. достиж" or "ур достиж" or "уровни достижений" or "achievement levels" => DiffTokenKind.AchievementLevels,
            "ресурсы" or "ресурсы и прогресс" or "resources" => DiffTokenKind.Resources,
            "домены" or "регионы" or "domains" or "regions" => DiffTokenKind.Regions,
            "поселения" or "аванпосты" or "settlements" or "outposts" => DiffTokenKind.Outposts,
            "коллекции" or "collections" => DiffTokenKind.Collections,
            _ => DiffTokenKind.Unknown,
        };

        if (kind == DiffTokenKind.Unknown) return new(DiffTokenKind.Unknown, count, value);
        return new(kind, count, value);
    }

    private static (string Name, int Count, int Sign) SplitCount(string value)
    {
        // «пот ×3», «достиж. +1», «+1 оп.»
        var separator = value.LastIndexOf(" ×", StringComparison.Ordinal);
        if (separator > 0 && TryCount(value[(separator + 2)..], out var count))
            return (value[..separator].Trim(), count, 1);

        var plus = value.LastIndexOf(" +", StringComparison.Ordinal);
        if (plus > 0 && TryCount(value[(plus + 2)..], out var added))
            return (value[..plus].Trim(), added, 1);

        var minus = value.LastIndexOf(" -", StringComparison.Ordinal);
        if (minus > 0 && TryCount(value[(minus + 2)..], out var removed))
            return (value[..minus].Trim(), removed, -1);

        // «+1 оп.» / «-1 оп.»
        var trimmed = value.TrimStart('+', '-');
        var sign = value.Length > trimmed.Length && value[0] == '-' ? -1 : 1;
        var firstSpace = trimmed.IndexOf(' ');
        if (firstSpace > 0 && TryCount(trimmed[..firstSpace], out var leading))
            return (trimmed[(firstSpace + 1)..].Trim(), leading, sign);

        return (value, 0, 1);
    }

    private static bool TryCount(string value, out int count)
    {
        value = value.Trim().TrimEnd('.', ',');
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count);
    }

    private static string NormalizeName(string value) =>
        value.Trim().TrimEnd('.').ToLowerInvariant() switch
        {
            "оп" => "оп",
            "оп." => "оп",
            var other => other,
        };

    private static bool Matches(string value, params string[] variants) =>
        variants.Any(variant => value.Equals(variant, StringComparison.OrdinalIgnoreCase));

    private static string FormatToken(DiffToken token) => token.Kind switch
    {
        DiffTokenKind.FirstSnapshot => T("summary_first", token),
        DiffTokenKind.NoChanges => T("summary_no_changes", token),
        DiffTokenKind.NewOperators => L.T("summary_new_operators", token.Count),
        DiffTokenKind.RemovedOperators => L.T("summary_removed_operators", token.Count),
        DiffTokenKind.Potentials => L.T("summary_potentials", token.Count),
        DiffTokenKind.Levels => L.T("summary_levels", token.Count),
        DiffTokenKind.Evolve => L.T("summary_evolve", token.Count),
        DiffTokenKind.Weapons => L.T("summary_weapons", token.Count),
        DiffTokenKind.Skills => L.T("summary_skills", token.Count),
        DiffTokenKind.Talents => L.T("summary_talents", token.Count),
        DiffTokenKind.Gear => L.T("summary_gear", token.Count),
        DiffTokenKind.AchievementsAdded => L.T("summary_achievements_added", token.Count),
        DiffTokenKind.AchievementsRemoved => L.T("summary_achievements_removed", token.Count),
        DiffTokenKind.AchievementsPlated => L.T("summary_achievements_plated", token.Count),
        DiffTokenKind.AchievementLevels => L.T("summary_achievement_levels", token.Count),
        DiffTokenKind.Resources => L.T("summary_resources", token.Count),
        DiffTokenKind.Regions => token.Count > 0 ? L.T("summary_regions_count", token.Count) : T("summary_regions", token),
        DiffTokenKind.Outposts => token.Count > 0 ? L.T("summary_outposts_count", token.Count) : T("summary_outposts", token),
        DiffTokenKind.Collections => token.Count > 0 ? L.T("summary_collections_count", token.Count) : T("summary_collections", token),
        _ => token.Raw,
    };

    private static string T(string key, DiffToken token)
    {
        var translated = L.T(key);
        return translated == key ? token.Raw : translated;
    }
}
