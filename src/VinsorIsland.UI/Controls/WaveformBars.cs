using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace VinsorIsland.UI.Controls;

/// <summary>Lightweight animated EQ bars. Ticks at ~30 FPS only while playing or settling.</summary>
public sealed class WaveformBars : FrameworkElement
{
    public static readonly DependencyProperty IsPlayingProperty = DependencyProperty.Register(
        nameof(IsPlaying), typeof(bool), typeof(WaveformBars),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, OnIsPlayingChanged));

    public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(
        nameof(BarBrush), typeof(Brush), typeof(WaveformBars),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BarsProperty = DependencyProperty.Register(
        nameof(Bars), typeof(int), typeof(WaveformBars),
        new FrameworkPropertyMetadata(4, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty BarWidthProperty = DependencyProperty.Register(
        nameof(BarWidth), typeof(double), typeof(WaveformBars),
        new FrameworkPropertyMetadata(3.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty BarGapProperty = DependencyProperty.Register(
        nameof(BarGap), typeof(double), typeof(WaveformBars),
        new FrameworkPropertyMetadata(2.5, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private readonly double[] _levels = new double[16];
    private DispatcherTimer? _timer;
    private double _time;
    private bool _animating;

    public WaveformBars()
    {
        SnapsToDevicePixels = true;
    }

    public bool IsPlaying
    {
        get => (bool)GetValue(IsPlayingProperty);
        set => SetValue(IsPlayingProperty, value);
    }

    public Brush BarBrush
    {
        get => (Brush)GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    public int Bars
    {
        get => (int)GetValue(BarsProperty);
        set => SetValue(BarsProperty, Math.Clamp(value, 2, 16));
    }

    public double BarWidth
    {
        get => (double)GetValue(BarWidthProperty);
        set => SetValue(BarWidthProperty, value);
    }

    public double BarGap
    {
        get => (double)GetValue(BarGapProperty);
        set => SetValue(BarGapProperty, value);
    }

    private static void OnIsPlayingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (WaveformBars)d;
        if ((bool)e.NewValue) control.Start();
        else control.StopWhenSettled();
    }

    private void Start()
    {
        _animating = true;
        _timer ??= new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        if (!_timer.IsEnabled)
        {
            _timer.Tick -= OnTick;
            _timer.Tick += OnTick;
            _timer.Start();
        }
    }

    private void StopWhenSettled()
    {
        _animating = false;
        // Keep ticking until the bars have fallen back down.
        if (_timer == null || _timer.IsEnabled) return;
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _time += 0.033;
        var settled = true;
        for (var i = 0; i < _levels.Length; i++)
        {
            var target = 0.12;
            if (_animating)
            {
                var phase = _time * (2.6 + i * 0.37) + i * 1.7;
                var wave = 0.5 + 0.5 * Math.Sin(phase);
                var secondary = 0.5 + 0.5 * Math.Sin(_time * 1.3 + i * 0.9);
                target = 0.22 + 0.78 * (wave * 0.65 + secondary * 0.35);
            }

            _levels[i] += (target - _levels[i]) * 0.28;
            if (Math.Abs(_levels[i] - target) > 0.01) settled = false;
        }

        InvalidateVisual();

        if (!_animating && settled)
        {
            _timer?.Stop();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var count = Math.Clamp(Bars, 2, 16);
        var width = count * BarWidth + (count - 1) * BarGap;
        var height = double.IsInfinity(availableSize.Height) ? 14 : availableSize.Height;
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var count = Math.Clamp(Bars, 2, 16);
        var w = BarWidth;
        var gap = BarGap;
        var total = count * w + (count - 1) * gap;
        var startX = (ActualWidth - total) / 2;
        var height = ActualHeight;
        if (height <= 0) height = 14;

        var brush = BarBrush ?? Brushes.White;
        for (var i = 0; i < count; i++)
        {
            var level = _levels[i % _levels.Length];
            var barH = Math.Max(w, height * level);
            var x = startX + i * (w + gap);
            var y = (height - barH) / 2;
            dc.DrawRoundedRectangle(brush, null, new Rect(x, y, w, barH), w / 2, w / 2);
        }
    }
}
