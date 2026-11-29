using System.Globalization;
using AefAccount.Localization;

namespace AefAccount.Services;

/// <summary>
/// Подписи счётчиков. Ключи стабильные (<c>bp.level</c>, <c>ship.room.0.level</c>),
/// поэтому переводим по ключу, а не по русской подписи, сохранённой в БД.
/// </summary>
public static class CounterLabelResolver
{
    public static string Resolve(string? key, string? fallback)
    {
        if (string.IsNullOrWhiteSpace(key)) return fallback ?? "";

        var direct = key switch
        {
            "stamina.current" => L.T("resource_sanity"),
            "stamina.max" => L.T("counter_sanity_max"),
            "credit.current" => L.T("resource_credits"),
            "credit.max" => L.T("counter_credit_max"),
            "credit.has_today" => L.T("counter_credit_today"),
            "seek.current" => L.T("resource_seek"),
            "seek.max" => L.T("counter_seek_max"),
            "bp.level" => L.T("counter_bp"),
            "bp.max" => L.T("counter_bp_max"),
            "daily.current" => L.T("counter_daily"),
            "daily.max" => L.T("counter_daily_max"),
            "weekly.current" => L.T("counter_weekly"),
            "weekly.max" => L.T("counter_weekly_max"),
            "achieve.count" => L.T("counter_achieve_count"),
            "attendance.signed_days" => L.T("counter_attendance_signed"),
            "attendance.has_today" => L.T("counter_attendance_today"),
            "collection.char_num" => L.T("counter_char_num"),
            "collection.weapon_num" => L.T("counter_weapon_num"),
            "collection.doc_num" => L.T("counter_doc_num"),
            "player.level" => L.T("counter_player_level"),
            "player.exp" => L.T("counter_player_exp"),
            "player.world_level" => L.T("counter_world_level"),
            "inventory.weapons" => L.T("counter_inventory_weapons"),
            "inventory.equips" => L.T("counter_inventory_equips"),
            "inventory.equip_copies" => L.T("counter_inventory_equip_copies"),
            "inventory.tactical_items" => L.T("counter_inventory_tactical"),
            "ship.rooms" => L.T("counter_ship_rooms"),
            _ => "",
        };
        if (direct.Length > 0) return direct;

        if (key.StartsWith("ship.room.", StringComparison.OrdinalIgnoreCase) &&
            key.EndsWith(".level", StringComparison.OrdinalIgnoreCase))
        {
            var middle = key["ship.room.".Length..^".level".Length];
            if (int.TryParse(middle, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
                return L.T("counter_ship_room_level", index + 1);
        }

        if (key.StartsWith("domain.", StringComparison.OrdinalIgnoreCase))
        {
            var region = DomainName(fallback);
            if (key.EndsWith(".money_count", StringComparison.OrdinalIgnoreCase))
                return region is null
                    ? L.T("counter_domain_money_count")
                    : L.T("counter_domain_money_count_named", region);
            if (key.EndsWith(".money_total", StringComparison.OrdinalIgnoreCase))
                return region is null
                    ? L.T("counter_domain_money_total")
                    : L.T("counter_domain_money_total_named", region);
        }

        if (key.StartsWith("event.", StringComparison.OrdinalIgnoreCase))
            return ResolveEvent(key, fallback);

        return fallback ?? key;
    }

    private static string? DomainName(string? fallback)
    {
        if (string.IsNullOrWhiteSpace(fallback)) return null;
        var text = fallback.Trim();
        foreach (var prefix in new[] { "Регион ", "Домен ", "Домен. " })
        {
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                text = text[prefix.Length..];
                break;
            }
        }
        var separator = text.IndexOf(" — ", StringComparison.Ordinal);
        if (separator > 0) text = text[..separator];
        text = text.Trim();
        return text.Length == 0 ? null : text;
    }

    private static string ResolveEvent(string key, string? fallback)
    {
        var suffix = key.Split('.').LastOrDefault() ?? "";
        var label = suffix switch
        {
            "highest" => L.T("counter_event_highest"),
            "challenge" => L.T("counter_event_challenge"),
            "weekly" => L.T("counter_event_weekly"),
            "weekly_total" => L.T("counter_event_weekly_total"),
            "indicator" => L.T("counter_event_indicator"),
            "indicator_total" => L.T("counter_event_indicator_total"),
            "stage" => L.T("counter_event_stage"),
            "stage_total" => L.T("counter_event_stage_total"),
            "stars" => L.T("counter_event_stars"),
            "weeks" => L.T("counter_event_weeks"),
            "total" => L.T("counter_event_total"),
            "normal_passed" => L.T("counter_event_normal_passed"),
            "hard_passed" => L.T("counter_event_hard_passed"),
            _ => "",
        };
        if (label.Length == 0) return fallback ?? key;

        // Оставляем название события из БД, но переводим хвост подписи.
        if (!string.IsNullOrWhiteSpace(fallback))
        {
            var separator = fallback.LastIndexOf(": ", StringComparison.Ordinal);
            if (separator > 0) return fallback[..(separator + 2)] + label;
        }
        return label;
    }
}
