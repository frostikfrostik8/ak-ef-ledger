using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AefAccount.Controls;

/// <summary>
/// Рисует арт оперативника без обрезки и без привязки к конкретному файлу:
/// находит видимые границы (alpha bbox), масштабирует содержимое по меньшей
/// стороне контейнера и центрирует его. Поэтому портретные и широкие
/// иллюстрации не уезжают в угол и не режутся по краям.
/// </summary>
public sealed class OperatorArtView : FrameworkElement
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(ImageSource), typeof(OperatorArtView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnSourceChanged));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(bool), typeof(OperatorArtView),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>Заполнять контейнер с обрезкой (для портретов) вместо вписывания.</summary>
    public bool Fill
    {
        get => (bool)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    private ImageSource? _preparedSource;
    private BitmapSource? _cropped;
    private Int32Rect _crop;

    public OperatorArtView()
    {
        IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    private static void OnSourceChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e) =>
        ((OperatorArtView)dependencyObject).Prepare();

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (ActualWidth <= 0 || ActualHeight <= 0) return;

        Prepare();
        if (_cropped is null || _crop.Width <= 0 || _crop.Height <= 0) return;

        var scale = Fill
            ? Math.Max(ActualWidth / _crop.Width, ActualHeight / _crop.Height)
            : Math.Min(ActualWidth / _crop.Width, ActualHeight / _crop.Height);
        if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0) return;

        var width = _crop.Width * scale;
        var height = _crop.Height * scale;
        drawingContext.DrawImage(_cropped, new Rect(
            (ActualWidth - width) / 2,
            (ActualHeight - height) / 2,
            width,
            height));
    }

    private void Prepare()
    {
        var source = Source;
        if (ReferenceEquals(_preparedSource, source)) return;
        _preparedSource = source;
        _cropped = null;
        _crop = default;

        if (source is not BitmapSource bitmap) return;

        var converted = bitmap.Format == PixelFormats.Bgra32
            ? bitmap
            : new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);

        var width = converted.PixelWidth;
        var height = converted.PixelHeight;
        if (width <= 0 || height <= 0) return;

        var stride = width * 4;
        var pixels = new byte[stride * height];
        converted.CopyPixels(pixels, stride, 0);

        var minX = width;
        var minY = height;
        var maxX = -1;
        var maxY = -1;
        var hasTransparency = false;
        for (var y = 0; y < height; y++)
        {
            var row = y * stride;
            for (var x = 0; x < width; x++)
            {
                var alpha = pixels[row + x * 4 + 3];
                if (alpha <= 8) { hasTransparency = true; continue; }
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        // Полностью непрозрачный файл (или странный alpha) — показываем целиком.
        if (!hasTransparency || maxX < minX || maxY < minY)
        {
            minX = 0;
            minY = 0;
            maxX = width - 1;
            maxY = height - 1;
        }

        _crop = new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        _cropped = _crop.X == 0 && _crop.Y == 0 && _crop.Width == width && _crop.Height == height
            ? converted
            : new CroppedBitmap(converted, _crop);
        if (_cropped.CanFreeze) _cropped.Freeze();
    }
}
