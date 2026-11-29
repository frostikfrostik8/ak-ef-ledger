using System.Windows;
using System.Windows.Media;

namespace AefAccount.Controls;

/// <summary>Шесть звёзд редкости: заполненные — уровень, пустые — остаток.</summary>
public sealed class RarityStars : FrameworkElement
{
    public static readonly DependencyProperty RarityProperty = DependencyProperty.Register(
        nameof(Rarity), typeof(int), typeof(RarityStars),
        new FrameworkPropertyMetadata(4, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StarSizeProperty = DependencyProperty.Register(
        nameof(StarSize), typeof(double), typeof(RarityStars),
        new FrameworkPropertyMetadata(9.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(RarityStars),
        new FrameworkPropertyMetadata(1.5, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowEmptyProperty = DependencyProperty.Register(
        nameof(ShowEmpty), typeof(bool), typeof(RarityStars),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public RarityStars()
    {
        SnapsToDevicePixels = true;
        IsHitTestVisible = false;
    }

    public int Rarity
    {
        get => (int)GetValue(RarityProperty);
        set => SetValue(RarityProperty, value);
    }

    public double StarSize
    {
        get => (double)GetValue(StarSizeProperty);
        set => SetValue(StarSizeProperty, value);
    }

    public double Gap
    {
        get => (double)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public bool ShowEmpty
    {
        get => (bool)GetValue(ShowEmptyProperty);
        set => SetValue(ShowEmptyProperty, value);
    }

    private const int MaxStars = 6;

    protected override Size MeasureOverride(Size availableSize)
    {
        var count = ShowEmpty ? MaxStars : Math.Clamp(Rarity, 0, MaxStars);
        var width = count * StarSize + Math.Max(0, count - 1) * Gap;
        return new Size(width, StarSize);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        var filled = TryFindResource(Rarity >= 6 ? "Brush.Rarity.6" : Rarity == 5 ? "Brush.Rarity.5" : "Brush.Rarity.4") as Brush
                     ?? Brushes.Gainsboro;
        var empty = TryFindResource("Brush.Line.Strong") as Brush ?? Brushes.DimGray;

        var count = ShowEmpty ? MaxStars : Math.Clamp(Rarity, 0, MaxStars);
        var geometry = BuildStar();
        geometry.Freeze();

        for (var index = 0; index < count; index++)
        {
            var brush = index < Rarity ? filled : empty;
            drawingContext.PushTransform(new TranslateTransform(index * (StarSize + Gap), 0));
            drawingContext.PushTransform(new ScaleTransform(StarSize / 10.0, StarSize / 10.0));
            drawingContext.DrawGeometry(index < Rarity ? brush : null, index < Rarity ? null : new Pen(empty, 1.1), geometry);
            drawingContext.Pop();
            drawingContext.Pop();
        }
    }

    private static StreamGeometry BuildStar()
    {
        // Пятиконечная звезда в квадрате 10×10.
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        var center = new Point(5, 5.3);
        var outer = 4.7;
        var inner = 2.05;
        for (var index = 0; index < 10; index++)
        {
            var angle = Math.PI / 2 + index * Math.PI / 5;
            var radius = index % 2 == 0 ? outer : inner;
            var point = new Point(
                center.X + radius * Math.Cos(angle),
                center.Y - radius * Math.Sin(angle));
            if (index == 0) context.BeginFigure(point, true, true);
            else context.LineTo(point, true, false);
        }
        context.Close();
        return geometry;
    }
}
