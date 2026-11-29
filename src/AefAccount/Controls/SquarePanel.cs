using System.Windows;
using System.Windows.Controls;

namespace AefAccount.Controls;

/// <summary>
/// Раскладывает содержимое в квадрат по меньшей доступной стороне.
/// Нужен для арта оперативника: картинка остаётся квадратной при любой
/// ширине окна, DPI и масштабировании, без привязки к конкретным пикселям.
/// </summary>
public sealed class SquarePanel : Decorator
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var side = double.IsInfinity(availableSize.Width)
            ? (double.IsInfinity(availableSize.Height) ? 320 : availableSize.Height)
            : availableSize.Width;
        if (!double.IsInfinity(availableSize.Height)) side = Math.Min(side, availableSize.Height);
        side = Math.Max(1, side);

        Child?.Measure(new Size(side, side));
        return new Size(side, side);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var side = Math.Min(finalSize.Width, finalSize.Height);
        if (side <= 0) side = Math.Max(1, Math.Min(finalSize.Width, finalSize.Height));
        Child?.Arrange(new Rect(0, 0, side, side));
        return new Size(side, side);
    }
}
