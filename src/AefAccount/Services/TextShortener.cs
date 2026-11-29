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
        if (words.Length > 1)
        {
            // Сначала пробуем сократить только длинные слова, сохранив
            // остальные: «Вылазка в Гравирпространство» →
            // «Вылазка в Грав-ство». Это адаптивно: бюджет приходит из
            // фактической ширины контрола, а не из конкретного перевода.
            foreach (var wordBudget in new[] { 9, 7, 5, 4 })
            {
                var candidate = string.Join(" ", words.Select(word =>
                    word.Length > wordBudget ? AbbreviateWord(word, wordBudget) : word));
                if (candidate.Length <= maxLength) return candidate;
            }

            // Совсем узкое место: оставляем первое и последнее слово,
            // середину сокращаем до узнаваемых краёв.
            var first = AbbreviateWord(words[0], Math.Min(7, maxLength / 2));
            var last = AbbreviateWord(words[^1], Math.Min(7, maxLength - first.Length - 2));
            var fallback = $"{first} {last}";
            if (fallback.Length <= maxLength) return fallback;

            // Последний резерв — обрезать по границе символов, не ломая
            // Unicode-строку.
            return value[..Math.Max(2, maxLength - 1)] + "…";
        }

        // Одно слово: «Эндминистратор» → «Энд-тор».
        if (maxLength >= 7) return $"{value[..3]}-{value[^3..]}";
        return AbbreviateWord(value, maxLength);
    }

    private static string AbbreviateWord(string word, int budget)
    {
        if (word.Length <= budget) return word;
        if (budget >= 9) return $"{word[..4]}-{word[^4..]}";

        var head = Math.Max(1, budget / 2);
        var tail = Math.Max(1, budget - head - 1);
        return $"{word[..head]}-{word[^tail..]}";
    }

    /// <summary>Приблизительный бюджет символов под ширину и кегль.</summary>
    public static int Budget(double availableWidth, double fontSize)
    {
        if (double.IsNaN(availableWidth) || double.IsInfinity(availableWidth) || availableWidth <= 0) return 0;
        var averageGlyph = Math.Max(4.5, fontSize * 0.52);
        return Math.Max(4, (int)Math.Floor(availableWidth / averageGlyph));
    }
}
