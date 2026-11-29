namespace AefAccount.Services;

/// <summary>
/// Сокращение длинных подписей для узких карточек. Это не перевод:
/// текст берётся готовый, меняется только форма отображения.
/// </summary>
public static class TextShortener
{
    /// <summary>
    /// Короткая форма для узкого места. Одно длинное слово получает
    /// «голова-хвост» (Эндминистратор → Энд-тор), фраза — первые/последние
    /// слова, если они помещаются в бюджет.
    /// </summary>
    public static string Shorten(string? text, int maxLength = 10)
    {
        var value = (text ?? "").Trim();
        if (value.Length == 0 || maxLength < 4 || value.Length <= maxLength) return value;

        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 2)
        {
            var first = words[0];
            var last = words[1];
            if (first.Length + last.Length + 1 <= maxLength) return $"{first} {last}";
            if (maxLength >= 7) return $"{first[..3]}-{last[^3..]}";
            return first.Length <= maxLength - 1 ? first + "…" : first[..Math.Max(2, maxLength - 1)] + "…";
        }
        if (words.Length > 2)
        {
            var builder = new System.Text.StringBuilder();
            foreach (var word in words)
            {
                if (builder.Length + word.Length + 1 > maxLength - 1) break;
                if (builder.Length > 0) builder.Append(' ');
                builder.Append(word);
            }
            if (builder.Length > 0) return builder + "…";
            return words[0].Length <= maxLength - 1 ? words[0] + "…" : words[0][..Math.Max(2, maxLength - 1)] + "…";
        }

        // Одно слово: «Эндминистратор» → «Энд-тор». Для обычного бюджета
        // держим по три символа с каждого края; для очень узкого места
        // укладываемся в maxLength ровно.
        if (maxLength >= 7) return $"{value[..3]}-{value[^3..]}";
        var head = Math.Max(1, maxLength / 2);
        var tail = Math.Max(1, maxLength - head - 1);
        return $"{value[..head]}-{value[^tail..]}";
    }

    /// <summary>Приблизительный бюджет символов под ширину и кегль.</summary>
    public static int Budget(double availableWidth, double fontSize)
    {
        if (double.IsNaN(availableWidth) || double.IsInfinity(availableWidth) || availableWidth <= 0) return 0;
        var averageGlyph = Math.Max(4.5, fontSize * 0.52);
        return Math.Max(4, (int)Math.Floor(availableWidth / averageGlyph));
    }
}
