using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AefAccount.Services;

namespace AefAccount.Controls;

/// <summary>
/// TextBlock, который сам переключается на короткую форму, когда полный
/// текст не помещается по ширине. Полная строка остаётся в ToolTip.
/// </summary>
public sealed class ShortTextBlock : TextBlock
{
    public static readonly DependencyProperty FullTextProperty = DependencyProperty.Register(
        nameof(FullText), typeof(string), typeof(ShortTextBlock),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnTextChanged));

    public static readonly DependencyProperty ShortTextProperty = DependencyProperty.Register(
        nameof(ShortText), typeof(string), typeof(ShortTextBlock),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnTextChanged));

    public static readonly DependencyProperty AutoShortenProperty = DependencyProperty.Register(
        nameof(AutoShorten), typeof(bool), typeof(ShortTextBlock),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsMeasure, OnTextChanged));

    public string FullText
    {
        get => (string)GetValue(FullTextProperty);
        set => SetValue(FullTextProperty, value);
    }

    public string ShortText
    {
        get => (string)GetValue(ShortTextProperty);
        set => SetValue(ShortTextProperty, value);
    }

    public bool AutoShorten
    {
        get => (bool)GetValue(AutoShortenProperty);
        set => SetValue(AutoShortenProperty, value);
    }

    private bool _updating;
    private object? _originalToolTip;
    private bool _toolTipCaptured;

    public ShortTextBlock()
    {
        Loaded += (_, _) => UpdateText(ActualWidth);
        SizeChanged += (_, e) => UpdateText(e.NewSize.Width);
    }

    private static void OnTextChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e) =>
        ((ShortTextBlock)dependencyObject).ScheduleUpdate();

    private void ScheduleUpdate() =>
        Dispatcher.BeginInvoke(
            new Action(() => UpdateText(ActualWidth > 0 ? ActualWidth : double.NaN)),
            DispatcherPriority.Render);

    private void UpdateText(double availableWidth)
    {
        if (_updating) return;

        var full = FullText ?? "";
        if (full.Length == 0)
        {
            SetDisplayed("");
            return;
        }

        if (!AutoShorten || double.IsNaN(availableWidth) || double.IsInfinity(availableWidth) || availableWidth <= 0)
        {
            SetDisplayed(full);
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var formatted = new FormattedText(
            full,
            CultureInfo.CurrentUICulture,
            FlowDirection,
            typeface,
            FontSize,
            Foreground,
            dpi);

        if (formatted.WidthIncludingTrailingWhitespace <= availableWidth + 0.5)
        {
            SetDisplayed(full);
            return;
        }

        var shortText = ShortText;
        if (string.IsNullOrWhiteSpace(shortText))
            shortText = TextShortener.Shorten(full, TextShortener.Budget(availableWidth, FontSize));

        if (string.IsNullOrWhiteSpace(shortText) || shortText == full)
        {
            SetDisplayed(full);
            return;
        }

        SetDisplayed(shortText);
        if (!_toolTipCaptured)
        {
            _originalToolTip = ToolTip;
            _toolTipCaptured = true;
        }
        ToolTip = full;
    }

    private void SetDisplayed(string value)
    {
        if (Text == value)
        {
            if (value == FullText && _toolTipCaptured)
            {
                ToolTip = _originalToolTip;
                _toolTipCaptured = false;
                _originalToolTip = null;
            }
            return;
        }

        _updating = true;
        try
        {
            Text = value;
        }
        finally
        {
            _updating = false;
        }

        if (value == FullText && _toolTipCaptured)
        {
            ToolTip = _originalToolTip;
            _toolTipCaptured = false;
            _originalToolTip = null;
        }
    }
}
