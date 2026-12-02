using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using VinsorIsland.App.ViewModels;
using VinsorIsland.Core.Abstractions;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Point = System.Windows.Point;

namespace VinsorIsland.App;

public partial class SettingsWindow : Window
{
    private readonly bool _reducedMotion;
    private readonly TranslateTransform _translate = new(0, 0);
    private readonly Effect? _windowShadow;
    private bool _closing;

    public SettingsWindow(ISettingsService settings, IWeatherService weather)
    {
        InitializeComponent();
        _reducedMotion = settings.Current.ReducedMotion;
        _windowShadow = RootBorder.Effect;
        DataContext = new SettingsViewModel(settings, weather, CloseAnimated);

        RenderTransform = _translate;
        RenderTransformOrigin = new Point(0.5, 0.1);

        Loaded += (_, _) =>
        {
            if (!_reducedMotion) AnimateIn();
            ScrollToTop();
        };

        if (_reducedMotion) return;
        Opacity = 0;
        _translate.Y = 12;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // WindowStyle=None drops WS_MINIMIZEBOX, which stops the taskbar button from
        // minimizing the window. Restore the bit so clicking the taskbar icon minimizes.
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var style = VinsorIsland.Infrastructure.Win32.NativeMethods.GetWindowLongPtr(
            hwnd, VinsorIsland.Infrastructure.Win32.NativeMethods.GWL_STYLE);
        VinsorIsland.Infrastructure.Win32.NativeMethods.SetWindowLongPtr(
            hwnd,
            VinsorIsland.Infrastructure.Win32.NativeMethods.GWL_STYLE,
            style | VinsorIsland.Infrastructure.Win32.NativeMethods.WS_MINIMIZEBOX);
    }

    private void ScrollToTop()
    {
        // Focus restoration or layout timing can leave the tab scrolled part-way down;
        // always start the visible page at the top.
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (Tabs.SelectedContent is DependencyObject content)
                FindScrollViewer(content)?.ScrollToTop();
        }), DispatcherPriority.Loaded);
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer viewer) return viewer;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var found = FindScrollViewer(VisualTreeHelper.GetChild(root, i));
            if (found != null) return found;
        }
        return null;
    }

    private void AnimateIn()
    {
        // The blurred drop shadow is software-composited on a transparent window;
        // keeping it off during the transition is what makes the pop-in feel instant.
        RootBorder.Effect = null;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(170);

        var fade = new DoubleAnimation(0, 1, duration) { EasingFunction = ease };
        fade.Completed += (_, _) => RootBorder.Effect = _windowShadow;
        BeginAnimation(OpacityProperty, fade);
        _translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, duration) { EasingFunction = ease });
    }

    private void CloseAnimated()
    {
        if (_closing) return;
        _closing = true;

        if (_reducedMotion)
        {
            Close();
            return;
        }

        RootBorder.Effect = null;

        var ease = new QuadraticEase { EasingMode = EasingMode.EaseIn };
        var duration = TimeSpan.FromMilliseconds(120);

        var fade = new DoubleAnimation(Opacity, 0, duration) { EasingFunction = ease };
        fade.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, fade);
        _translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, 6, duration) { EasingFunction = ease });
    }

    public void PlayOpenAnimation()
    {
        if (_reducedMotion) return;
        Opacity = 0;
        _translate.Y = 12;
        AnimateIn();
    }

    private void OnHeaderMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        try { DragMove(); } catch (InvalidOperationException) { }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseAnimated();
        }
    }
}
