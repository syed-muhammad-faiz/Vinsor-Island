using System.Windows;
using System.Windows.Media;

namespace VinsorIsland.UI.Controls;

/// <summary>Small battery glyph with level fill and low-battery colouring.</summary>
public sealed class BatteryGlyph : FrameworkElement
{
    public static readonly DependencyProperty PercentProperty = DependencyProperty.Register(
        nameof(Percent), typeof(int), typeof(BatteryGlyph),
        new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillBrushProperty = DependencyProperty.Register(
        nameof(FillBrush), typeof(Brush), typeof(BatteryGlyph),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LowBrushProperty = DependencyProperty.Register(
        nameof(LowBrush), typeof(Brush), typeof(BatteryGlyph),
        new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0xFF, 0x5D, 0x6C)), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsChargingProperty = DependencyProperty.Register(
        nameof(IsCharging), typeof(bool), typeof(BatteryGlyph),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public int Percent
    {
        get => (int)GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }

    public Brush FillBrush
    {
        get => (Brush)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    public Brush LowBrush
    {
        get => (Brush)GetValue(LowBrushProperty);
        set => SetValue(LowBrushProperty, value);
    }

    public bool IsCharging
    {
        get => (bool)GetValue(IsChargingProperty);
        set => SetValue(IsChargingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(20, 11);

    protected override void OnRender(DrawingContext dc)
    {
        var bodyWidth = 17.0;
        var bodyHeight = 9.0;
        var x = 0.0;
        var y = (ActualHeight - bodyHeight) / 2;
        if (y < 0) y = 0;

        var stroke = new Pen(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), 1);
        dc.DrawRoundedRectangle(null, stroke, new Rect(x + 0.5, y + 0.5, bodyWidth, bodyHeight - 1), 2.5, 2.5);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), null,
            new Rect(bodyWidth + 1, y + bodyHeight / 2 - 2, 2, 4), 1, 1);

        if (Percent < 0) return;

        var innerWidth = (bodyWidth - 4) * Math.Clamp(Percent, 0, 100) / 100.0;
        if (innerWidth < 1) innerWidth = 1;
        var brush = IsCharging ? FillBrush : Percent <= 20 ? LowBrush : FillBrush;
        dc.DrawRoundedRectangle(brush, null,
            new Rect(x + 2, y + 2, innerWidth, bodyHeight - 4), 1.2, 1.2);
    }
}
