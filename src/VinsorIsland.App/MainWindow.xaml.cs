using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using VinsorIsland.App.Services;
using VinsorIsland.App.ViewModels;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Animation;
using VinsorIsland.Core.Models;
using VinsorIsland.Core.Settings;
using VinsorIsland.Infrastructure.Win32;
using VinsorIsland.Infrastructure.Windows;
using WinForms = System.Windows.Forms;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using ComboBox = System.Windows.Controls.ComboBox;
using ScrollBar = System.Windows.Controls.Primitives.ScrollBar;
using TextBoxBase = System.Windows.Controls.Primitives.TextBoxBase;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;

namespace VinsorIsland.App;

public partial class MainWindow : Window
{
    private static readonly Dictionary<IslandState, (double Width, double Height)> StateSizes = new()
    {
        [IslandState.Compact] = (300, 42),
        // Hover is a glance, not a dashboard: a 640-wide card is half the screen on a
        // 1600px display and lands under the cursor whenever it crosses the top edge.
        [IslandState.Hover] = (380, 64),
        [IslandState.Expanded] = (760, 380),
        [IslandState.Music] = (500, 150),
        [IslandState.Notification] = (500, 92),
        [IslandState.Focus] = (480, 96),
        [IslandState.Volume] = (420, 48),
        [IslandState.Clipboard] = (500, 78)
    };

    private readonly IslandViewModel _vm;
    private readonly ISettingsService _settings;
    private readonly IslandMorph _morph = new();
    private readonly List<Border> _haloRings = new();
    private const int HaloRingCount = 30;
    private const double HaloRingSpacing = 1.0;
    private const double HaloFalloff = 7.0;
    private bool _morphActive;
    private AppSettings _cfg;
    private FullscreenWatcher? _watcher;
    private HwndSource? _source;
    private IntPtr _hwnd;
    private DateTime _lastFrame;
    private bool _hiddenForFullscreen;
    private readonly DispatcherTimer _hoverPoll;
    private bool _pollInside;
    private bool _pollCandidateInside;
    private int _pollCandidateTicks;
    private bool _pollLeftDown;
    private int _pollDownTicks;
    private bool _nativeInputSeen;
    private DateTime _insideSince;
    private bool _hoverSignaled;
    private bool _islandOnScreen;
    private bool _hideAnimating;
    private bool _showHideActive;
    private DoubleAnimation? _floatAnimation;

    public MainWindow(IslandViewModel vm, ISettingsService settings)
    {
        _vm = vm;
        _settings = settings;
        _cfg = settings.Current;
        InitializeComponent();
        BuildShadowHalo();
        DataContext = vm;
        ApplyVisualSettings();
        // First present starts transparent; UpdateVisibility animates the island in on load.
        IslandShell.Opacity = 0;

        ApplySpringProfile();
        _morph.Width.SnapTo(Math.Clamp(_cfg.CompactWidth, 260, 420) * _cfg.IslandScale);
        _morph.Height.SnapTo(StateSizes[IslandState.Compact].Height * _cfg.IslandScale);
        _morph.CornerRadius.SnapTo(_morph.Height.Value / 2);
        IslandHost.Width = _morph.Width.Value;
        IslandHost.Height = _morph.Height.Value;

        Loaded += OnLoaded;
        Closed += OnClosed;
        DpiChanged += (_, _) => Reposition();
        _vm.StateChangedExternally += (_, _) => ApplyTargets(instant: false);
        _settings.Changed += OnSettingsChanged;
        AppState.PausedChanged += OnPausedChanged;
        CompositionTarget.Rendering += OnRendering;

        // Cursor polling keeps hover/expand reliable even for layered, non-activating
        // overlay windows that may not receive regular mouse input on every setup.
        _hoverPoll = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(25) };
        _hoverPoll.Tick += (_, _) =>
        {
            PollPointer();
            UpdateHoverDwell();
            PollClickFallback();
        };
    }

    public bool IslandIsVisible => Visibility == Visibility.Visible;

    public void ShowSettingsRequested() => _vm.OpenSettingsCommand.Execute(null);

    public void Reposition()
    {
        if (_hwnd == IntPtr.Zero || !IsLoaded) return;
        var screen = ResolveScreen();
        var dpi = VisualTreeHelper.GetDpi(this);
        var scale = Math.Clamp(_cfg.IslandScale, 0.7, 1.4);
        var offsetPx = ((_cfg.TopOffset * scale) - 34) * dpi.DpiScaleY;
        var bounds = screen?.Bounds ?? new System.Drawing.Rectangle(
            (int)Left, (int)Top, (int)Math.Max(1, ActualWidth), (int)Math.Max(1, ActualHeight));
        if (!NativeMethods.GetWindowRect(_hwnd, out var rect)) return;

        var margin = 24 * dpi.DpiScaleX;
        var islandWidth = Math.Max(1, IslandHost.ActualWidth) * dpi.DpiScaleX;
        var centerX = _cfg.Alignment switch
        {
            IslandAlignment.Left => bounds.Left + margin + (islandWidth / 2),
            IslandAlignment.Right => bounds.Right - margin - (islandWidth / 2),
            _ => bounds.Left + (bounds.Width / 2.0)
        };
        centerX += _cfg.HorizontalOffset * dpi.DpiScaleX;

        var x = (int)Math.Round(centerX - (rect.Width / 2.0));
        IslandWindowPlacement.PositionAt(_hwnd, x, (int)Math.Round(offsetPx));
        if (_cfg.AlwaysOnTop) IslandWindowPlacement.KeepTopmost(_hwnd);
    }

    private WinForms.Screen? ResolveScreen()
    {
        var screens = WinForms.Screen.AllScreens;
        if (!string.IsNullOrWhiteSpace(_cfg.MonitorDeviceName))
        {
            foreach (var screen in screens)
            {
                if (string.Equals(screen.DeviceName, _cfg.MonitorDeviceName, StringComparison.OrdinalIgnoreCase))
                    return screen;
            }
        }

        return WinForms.Screen.PrimaryScreen ?? screens.FirstOrDefault();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
        IslandWindowPlacement.ApplyIslandStyles(_hwnd);
        IslandWindowPlacement.KeepTopmost(_hwnd);

        _watcher = new FullscreenWatcher(_hwnd);
        _watcher.FullscreenChanged += OnFullscreenChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        ApplyTargets(instant: true);
        if (_cfg.IslandVisible)
        {
            // Startup work runs before the first composed frame; defer the intro briefly
            // so the open animation is actually visible instead of finishing off-screen.
            var intro = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(240) };
            intro.Tick += (_, _) =>
            {
                intro.Stop();
                UpdateVisibility();
            };
            intro.Start();
        }
        else
        {
            UpdateVisibility();
        }
        Reposition();
        _lastFrame = DateTime.UtcNow;
        _hoverPoll.Start();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _hoverPoll.Stop();
        CompositionTarget.Rendering -= OnRendering;
        _settings.Changed -= OnSettingsChanged;
        AppState.PausedChanged -= OnPausedChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _watcher?.Dispose();
        _watcher = null;
        _source?.RemoveHook(WndProc);
        _source = null;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Reposition);

    private void OnFullscreenChanged(object? sender, bool isFullscreen) => Dispatcher.BeginInvoke(() =>
    {
        _hiddenForFullscreen = isFullscreen;
        UpdateVisibility();
    });

    private void OnSettingsChanged(object? sender, AppSettings settings)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _cfg = settings;
            ApplyVisualSettings();
            UpdateFloatingAnimation();
            ApplySpringProfile();
            ApplyTargets(instant: false);
            if (!_cfg.HoverExpand)
            {
                if (_vm.EffectiveState == IslandState.Hover) _vm.NotifyPointerLeave();
            }
            else if (_pollInside)
            {
                _vm.NotifyPointerEnter();
            }
            UpdateVisibility();
            Reposition();
        });
    }

    private void OnPausedChanged(object? sender, EventArgs e)
    {
        if (AppState.AnimationsPaused) ApplyTargets(instant: true);
        UpdateFloatingAnimation();
    }

    private void UpdateVisibility()
    {
        var fullscreenHidden = _cfg.HideInFullscreen && _hiddenForFullscreen;
        var show = _cfg.IslandVisible && !fullscreenHidden;

        if (show)
        {
            Topmost = _cfg.AlwaysOnTop;
            if (_cfg.AlwaysOnTop) IslandWindowPlacement.KeepTopmost(_hwnd);
            Reposition();
            if (Visibility != Visibility.Visible || !_islandOnScreen)
            {
                ShowIslandAnimated();
            }
        }
        else if (Visibility == Visibility.Visible && !_hideAnimating)
        {
            // While the collapse is running _islandOnScreen is already false; hiding the
            // window here would cut that animation short, so leave it to its completion.
            if (_islandOnScreen) HideIslandAnimated();
            else Visibility = Visibility.Hidden;
        }
    }

    private double ShellOpacityTarget => _cfg.LiquidGlass ? 1.0 : Math.Clamp(_cfg.SurfaceOpacity, 0.6, 1.0);

    private double ShadowTarget => Math.Clamp(_cfg.ShadowIntensity, 0, 1);

    private void BuildShadowHalo()
    {
        // Dense, heavily overlapping rings approximate a blurred shadow without any
        // pixel effect. Wide strokes keep the alpha steps below a visible band.
        for (var i = 0; i < HaloRingCount; i++)
        {
            var distance = HaloRingSpacing * (i + 1);
            var weight = 0.13 * Math.Exp(-distance / HaloFalloff);
            var ring = new Border
            {
                BorderThickness = new Thickness(6),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(
                    (byte)Math.Round(255 * weight), 0, 0, 0)),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                SnapsToDevicePixels = false,
                UseLayoutRounding = false,
                IsHitTestVisible = false
            };
            _haloRings.Add(ring);
            ShadowHalo.Children.Add(ring);
        }
    }

    private void UpdateShadowHalo(double width, double height, double radius)
    {
        for (var i = 0; i < _haloRings.Count; i++)
        {
            var offset = HaloRingSpacing * (i + 1);
            var ring = _haloRings[i];
            // Negative margins grow the ring's arrange slot past IslandHost; without them
            // WPF layout-clips each ring to the 300x42 host and only chunks show.
            ring.Margin = new Thickness(-offset);
            ring.Width = width + 2 * offset;
            ring.Height = height + 2 * offset;
            ring.CornerRadius = new CornerRadius(radius + offset);
        }
    }

    private void RevealShadowAnimated()
    {
        _morphActive = false;
        if (!_islandOnScreen) return;

        var target = ShadowTarget;
        if (_cfg.ReducedMotion || AppState.AnimationsPaused)
        {
            ShadowHalo.BeginAnimation(UIElement.OpacityProperty, null);
            ShadowHalo.Opacity = target;
            return;
        }

        // Shadow appears after the island has arrived, easing in instead of popping.
        ShadowHalo.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(ShadowHalo.Opacity, target, TimeSpan.FromMilliseconds(360))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
    }

    // The reveal should start the moment the island visually arrives, not after the
    // spring has decayed through the last invisible sub-pixel of travel.
    private static bool NearlyArrived(Spring spring) =>
        Math.Abs(spring.Value - spring.Target) < 1.5 && Math.Abs(spring.Velocity) < 60;

    private void ShowIslandAnimated()
    {
        _islandOnScreen = true;
        _hideAnimating = false;
        _showHideActive = true;

        var target = ShellOpacityTarget;
        var reduced = _cfg.ReducedMotion || AppState.AnimationsPaused;

        // Prime the window before it is presented: it can still carry last session's
        // fully opaque shell, and showing it first lets one full-size frame flash
        // through before the anim clock applies (the "pop").
        IslandShell.BeginAnimation(UIElement.OpacityProperty, null);
        IslandShell.Opacity = 0;
        ShadowHalo.BeginAnimation(UIElement.OpacityProperty, null);
        ShadowHalo.Opacity = 0;
        ResetShellTransform();

        if (reduced)
        {
            IslandShell.Opacity = target;
            ShadowHalo.Opacity = ShadowTarget;
            Visibility = Visibility.Visible;
            _showHideActive = false;
            UpdateFloatingAnimation();
            return;
        }

        ShellScale.ScaleX = 0.7;
        ShellScale.ScaleY = 0.3;
        ShellTranslate.Y = -6;
        Visibility = Visibility.Visible;

        var duration = TimeSpan.FromMilliseconds(300);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var bloom = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.34 };

        var fade = new DoubleAnimation(0, target, duration) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            // A hide pressed during the intro owns the island now; don't undo it.
            if (!_islandOnScreen) return;
            IslandShell.BeginAnimation(UIElement.OpacityProperty, null);
            IslandShell.Opacity = target;
            ResetShellTransform();
            RevealShadowAnimated();
            _showHideActive = false;
            UpdateFloatingAnimation();
        };
        IslandShell.BeginAnimation(UIElement.OpacityProperty, fade);
        // Maximize: the pill blooms out of the top edge, anchored top-center.
        ShellScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.7, 1, duration) { EasingFunction = bloom });
        ShellScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.3, 1, duration) { EasingFunction = bloom });
        ShellTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6, 0, duration) { EasingFunction = ease });
    }

    private void HideIslandAnimated()
    {
        _islandOnScreen = false;
        _hideAnimating = true;
        _showHideActive = true;
        _pollInside = false;
        _hoverSignaled = false;
        UpdateFloatingAnimation();

        var target = ShellOpacityTarget;

        if (_cfg.ReducedMotion || AppState.AnimationsPaused)
        {
            IslandShell.BeginAnimation(UIElement.OpacityProperty, null);
            IslandShell.Opacity = target;
            ResetShellTransform();
            Visibility = Visibility.Hidden;
            _hideAnimating = false;
            _showHideActive = false;
            return;
        }

        // Collapse from the pose actually on screen (a bloom interrupted by a toggle
        // is mid-scale), otherwise the first frame would snap to full size.
        var fromOpacity = IslandShell.Opacity;
        var fromScaleX = ShellScale.ScaleX;
        var fromScaleY = ShellScale.ScaleY;
        var fromTranslate = ShellTranslate.Y;

        var duration = TimeSpan.FromMilliseconds(240);
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };

        var fade = new DoubleAnimation(fromOpacity, 0, duration) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            _hideAnimating = false;
            if (_islandOnScreen) return;
            Visibility = Visibility.Hidden;
            _showHideActive = false;
            IslandShell.BeginAnimation(UIElement.OpacityProperty, null);
            IslandShell.Opacity = target;
            ResetShellTransform();
        };
        IslandShell.BeginAnimation(UIElement.OpacityProperty, fade);
        ShadowHalo.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(ShadowHalo.Opacity, 0, duration) { EasingFunction = ease });
        // Minimize: the pill collapses back up into the top edge.
        ShellScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(fromScaleX, 0.78, duration) { EasingFunction = ease });
        ShellScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(fromScaleY, 0.32, duration) { EasingFunction = ease });
        ShellTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(fromTranslate, -4, duration) { EasingFunction = ease });
    }

    private void ResetShellTransform()
    {
        ShellScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        ShellScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        ShellTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        ShellScale.ScaleX = 1;
        ShellScale.ScaleY = 1;
        ShellTranslate.Y = 0;
    }

    private void ApplyVisualSettings()
    {
        var shadowTarget = ShadowTarget;
        var surfaceTarget = ShellOpacityTarget;
        GlassLayer.Visibility = _cfg.LiquidGlass ? Visibility.Visible : Visibility.Collapsed;

        if (!IsLoaded || _cfg.ReducedMotion || AppState.AnimationsPaused)
        {
            ShadowHalo.BeginAnimation(UIElement.OpacityProperty, null);
            ShadowHalo.Opacity = shadowTarget;
            IslandShell.BeginAnimation(UIElement.OpacityProperty, null);
            IslandShell.Opacity = surfaceTarget;
            return;
        }

        // Applying settings should ease, not cut: a snapping shadow reads as a flash.
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(380);

        ShadowHalo.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(ShadowHalo.Opacity, shadowTarget, duration) { EasingFunction = ease });
        IslandShell.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(IslandShell.Opacity, surfaceTarget, duration) { EasingFunction = ease });
    }

    private void ApplySpringProfile(double distanceScale = 1.0)
    {
        var speed = Math.Clamp(_cfg.AnimationSpeed, 0.5, 2.0) * distanceScale;
        var bounce = Math.Clamp(_cfg.BounceIntensity, 0, 1);
        // 560 keeps a default morph at roughly 250-300ms perceived settle; the old 420
        // let hover/expand hang for over half a second before the shadow could appear.
        var stiffness = 560 * speed * speed;
        var zeta = _cfg.SpringEffect ? 1.0 - (0.55 * bounce) : 1.0;
        var damping = 2 * Math.Sqrt(stiffness) * zeta;

        _morph.Width.Configure(stiffness, damping);
        _morph.Height.Configure(stiffness, damping);
        _morph.CornerRadius.Configure(stiffness * 1.1, damping * 1.15);
        _morph.ContentOpacity.Configure(stiffness * 1.5, 2 * Math.Sqrt(stiffness * 1.5) * 0.95);
        _morph.PopScale.Configure(stiffness * 1.25, 2 * Math.Sqrt(stiffness * 1.25) * zeta);
    }

    private void ApplyTargets(bool instant)
    {
        var state = _vm.EffectiveState;
        var (baseWidth, baseHeight) = StateSizes[state];
        if (state == IslandState.Compact)
        {
            baseWidth = Math.Clamp(_cfg.CompactWidth, 260, 420);
        }
        else if (state == IslandState.Hover)
        {
            baseHeight = Math.Clamp(_cfg.HoverHeight, 56, 140);
        }
        else if (state == IslandState.Expanded)
        {
            baseWidth = Math.Clamp(_cfg.ExpandedWidth, 640, 960);
            baseHeight = Math.Clamp(_cfg.ExpandedHeight, 300, 560);
        }

        var scale = Math.Clamp(_cfg.IslandScale, 0.7, 1.4);
        var width = Math.Min(baseWidth * scale, Width - 8);
        var height = Math.Min(baseHeight * scale, Height - 34 - 4);
        var radius = state == IslandState.Expanded
            ? Math.Min(_cfg.CornerRadius * scale, height * 0.16)
            : height / 2;

        if (instant || _cfg.ReducedMotion || AppState.AnimationsPaused)
        {
            _morphActive = false;
            ShadowHalo.BeginAnimation(UIElement.OpacityProperty, null);
            ShadowHalo.Opacity = ShadowTarget;
            _morph.Width.SnapTo(width);
            _morph.Height.SnapTo(height);
            _morph.CornerRadius.SnapTo(radius);
            _morph.ContentOpacity.SnapTo(1);
            _morph.PopScale.SnapTo(1);
        }
        else
        {
            var sizeChanging = Math.Abs(_morph.Width.Value - width) > 0.5
                               || Math.Abs(_morph.Height.Value - height) > 0.5;
            // Small glide moves stay snappy; opening the dashboard has a long way to
            // travel, and at hover speed the whole panel lands in ~150ms. That reads
            // as a chunk popping in, so big vertical jumps get a slower spring.
            var heightTravel = Math.Abs(_morph.Height.Value - height);
            var distanceScale = heightTravel >= 200 ? 0.62 : heightTravel >= 100 ? 0.8 : 1.0;
            ApplySpringProfile(distanceScale);
            _morph.Retarget(width, height, radius);

            if (sizeChanging && heightTravel >= 200)
            {
                // Let the dashboard assemble with the unfold instead of appearing fully
                // formed behind the growing shell.
                _morph.ContentOpacity.SnapTo(0.55);
                _morph.ContentOpacity.Retarget(1);
            }
            else
            {
                // No content dim during small morphs: the fade read as a dark flash.
                _morph.ContentOpacity.SnapTo(1);
            }

            if (sizeChanging)
            {
                // The squash accent belongs to resizing only; reapplying settings (for
                // example a visibility toggle) must not bounce the pill under the pointer.
                _morph.PopScale.SnapTo(0.97);
                _morph.PopScale.Retarget(1);
                // The halo only lives outside the pill, so easing it away during the
                // morph and back in after it settles is a pure shadow animation with
                // no change to the surface brightness.
                _morphActive = true;
                ShadowHalo.BeginAnimation(UIElement.OpacityProperty,
                    new DoubleAnimation(ShadowHalo.Opacity, 0, TimeSpan.FromMilliseconds(140))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                    });
            }
        }

        // The bob is an idle affordance: moving an expanded panel or a transient
        // alert up and down under the pointer read as the island drifting.
        UpdateFloatingAnimation();
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        var dt = (now - _lastFrame).TotalSeconds;
        _lastFrame = now;
        if (dt <= 0 || dt > 0.2) return;

        if (!AppState.AnimationsPaused) _morph.Step(dt);

        if (_morphActive && NearlyArrived(_morph.Width) && NearlyArrived(_morph.Height) && NearlyArrived(_morph.CornerRadius))
            RevealShadowAnimated();

        IslandHost.Width = _morph.Width.Value;
        IslandHost.Height = _morph.Height.Value;
        IslandShell.CornerRadius = new CornerRadius(_morph.CornerRadius.Value);
        UpdateShadowHalo(_morph.Width.Value, _morph.Height.Value, _morph.CornerRadius.Value);
        Sheen.CornerRadius = IslandShell.CornerRadius;
        if (GlassLayer.Visibility == Visibility.Visible)
        {
            GlassClip.Rect = new Rect(0, 0, IslandShell.ActualWidth, IslandShell.ActualHeight);
            GlassClip.RadiusX = _morph.CornerRadius.Value;
            GlassClip.RadiusY = _morph.CornerRadius.Value;
        }
        IslandContent.Opacity = _morph.ContentOpacity.Value;
        HostScale.ScaleX = _morph.PopScale.Value;
        HostScale.ScaleY = _morph.PopScale.Value;
    }

    private void UpdateFloatingAnimation()
    {
        var state = _vm.EffectiveState;
        var idle = state == IslandState.Compact || state == IslandState.Hover;
        // The bob is an idle affordance only; running it under the show/hide bloom
        // fights the collapse pose and reads as the island sliding.
        var enabled = _cfg.FloatingEffect && !_cfg.ReducedMotion && !AppState.AnimationsPaused
                      && _islandOnScreen && !_showHideActive && idle;
        if (!enabled)
        {
            if (_floatAnimation == null) return;
            _floatAnimation = null;
            // Settle back instead of snapping: expanding or hovering mid-bob otherwise
            // dropped the island about two pixels in one frame.
            var from = HostTranslate.Y;
            HostTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            if (Math.Abs(from) > 0.05 && !AppState.AnimationsPaused && !_cfg.ReducedMotion)
            {
                var settle = new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut }
                };
                // Re-arm the bob once the offset has reached 0, so a re-enable during
                // the settle continues from the settled pose instead of jumping. The
                // hold-end clock must be cleared or HasAnimatedProperties stays true
                // and the bob would never restart.
                settle.Completed += (_, _) =>
                {
                    HostTranslate.BeginAnimation(TranslateTransform.YProperty, null);
                    HostTranslate.Y = 0;
                    UpdateFloatingAnimation();
                };
                HostTranslate.BeginAnimation(TranslateTransform.YProperty, settle);
            }
            else HostTranslate.Y = 0;
            return;
        }

        // A settle started by a brief disable is still easing out; let it finish and
        // restart the bob from its Completed callback.
        if (_floatAnimation == null && HostTranslate.HasAnimatedProperties) return;

        // A render-time sine stepped only when the island repainted, which read as a
        // stutter. An animation clock repeats forever and drives smooth frames itself.
        var amplitude = 1.6 * Math.Clamp(_cfg.IslandScale, 0.7, 1.4);
        if (_floatAnimation is { To: not null } && Math.Abs((double)_floatAnimation.To - amplitude) < 0.01)
            return;

        _floatAnimation = new DoubleAnimation(0, amplitude, TimeSpan.FromSeconds(2.4))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        HostTranslate.BeginAnimation(TranslateTransform.YProperty, _floatAnimation);
    }

    private void OnIslandMouseEnter(object sender, MouseEventArgs e)
    {
        // The poll owns hover expansion so it can apply the dwell delay; a native
        // enter just riding through the top edge must not pop the glance card.
    }

    private void OnIslandMouseLeave(object sender, MouseEventArgs e) => _vm.NotifyPointerLeave();

    private void OnIslandMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (IsInteractiveElement(e.OriginalSource as DependencyObject)) return;
        _vm.ToggleExpanded();
    }

    private void PollPointer()
    {
        if (!IsLoaded || Visibility != Visibility.Visible) return;
        if (!GetCursorPos(out var cursor)) return;

        bool inside;
        try
        {
            var local = IslandHost.PointFromScreen(new Point(cursor.X, cursor.Y));
            const double pad = 5.0;
            inside = local.X >= -pad && local.Y >= -pad &&
                     local.X <= IslandHost.ActualWidth + pad && local.Y <= IslandHost.ActualHeight + pad;
        }
        catch (InvalidOperationException)
        {
            return;
        }

        if (inside == _pollInside)
        {
            _pollCandidateTicks = 0;
            return;
        }

        // Require two consecutive samples so a brief edge glitch does not flicker the state.
        if (inside != _pollCandidateInside)
        {
            _pollCandidateInside = inside;
            _pollCandidateTicks = 1;
            return;
        }

        if (++_pollCandidateTicks < 2) return;
        _pollInside = inside;
        _pollCandidateTicks = 0;
        if (inside)
        {
            _insideSince = DateTime.UtcNow;
            _hoverSignaled = false;
        }
        else
        {
            _hoverSignaled = false;
            _vm.NotifyPointerLeave();
        }
    }

    // Called from the 25ms poll: a brief crossing of the top edge should not expand
    // the island, only resting on it for a moment.
    private void UpdateHoverDwell()
    {
        if (!_pollInside || _hoverSignaled || !_cfg.HoverExpand) return;
        if ((DateTime.UtcNow - _insideSince).TotalMilliseconds < 150) return;
        _hoverSignaled = true;
        _vm.NotifyPointerEnter();
    }

    private void PollClickFallback()
    {
        var leftDown = (GetAsyncKeyState(0x01) & 0x8000) != 0;
        if (leftDown && !_pollLeftDown)
        {
            _pollLeftDown = true;
            _pollDownTicks = 1;
        }
        else if (leftDown)
        {
            // A real press is held for several polls; a single stray down read must not
            // expand the island under a cursor that merely happens to rest on it.
            _pollDownTicks++;
            if (_pollDownTicks == 2 && !_morphActive && !_nativeInputSeen && _pollInside &&
                Visibility == Visibility.Visible &&
                (_vm.EffectiveState == IslandState.Compact || _vm.EffectiveState == IslandState.Hover))
            {
                _vm.ToggleExpanded();
            }
        }
        else
        {
            _pollLeftDown = false;
            _pollDownTicks = 0;
        }
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    private static bool IsInteractiveElement(DependencyObject? node)
    {
        while (node != null)
        {
            switch (node)
            {
                case ButtonBase:
                case Slider:
                case TextBoxBase:
                case ScrollBar:
                case Thumb:
                case ScrollViewer:
                case ComboBox:
                case TabItem:
                case ListBoxItem:
                    return true;
            }

            node = node is Visual or Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg is 0x0201 or 0x0202) _nativeInputSeen = true; // left button down/up

        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            // Never take foreground focus when clicked. The island still gets its mouse input.
            handled = true;
            return 3; // MA_NOACTIVATE
        }

        if (msg == NativeMethods.WM_NCHITTEST)
        {
            handled = true;
            if (Visibility != Visibility.Visible || _hwnd == IntPtr.Zero)
                return (IntPtr)NativeMethods.HTTRANSPARENT;

            var raw = unchecked((int)(long)lParam);
            var screenPoint = new Point((short)(raw & 0xFFFF), (short)((raw >> 16) & 0xFFFF));
            try
            {
                var local = IslandHost.PointFromScreen(screenPoint);
                const double pad = 5.0;
                var inside = local.X >= -pad && local.Y >= -pad &&
                             local.X <= IslandHost.ActualWidth + pad && local.Y <= IslandHost.ActualHeight + pad;
                return inside ? (IntPtr)NativeMethods.HTCLIENT : (IntPtr)NativeMethods.HTTRANSPARENT;
            }
            catch (InvalidOperationException)
            {
                return (IntPtr)NativeMethods.HTTRANSPARENT;
            }
        }

        return IntPtr.Zero;
    }
}
