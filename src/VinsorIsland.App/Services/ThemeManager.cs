using System.Windows;
using System.Windows.Media;
using VinsorIsland.Core.Settings;
using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace VinsorIsland.App.Services;

/// <summary>Replaces accent + surface brush resources so the whole UI follows the settings live.</summary>
public static class ThemeManager
{
    public static (Color Accent, Color Secondary) Palette(AccentPreset preset) => preset switch
    {
        AccentPreset.Cyan => (Color.FromRgb(0x5E, 0xEB, 0xFF), Color.FromRgb(0x8B, 0x7B, 0xFF)),
        AccentPreset.Iris => (Color.FromRgb(0xA7, 0x8B, 0xFA), Color.FromRgb(0x5E, 0xEB, 0xFF)),
        AccentPreset.Ember => (Color.FromRgb(0xFF, 0x9F, 0x5A), Color.FromRgb(0xFF, 0x5D, 0x7A)),
        AccentPreset.Frost => (Color.FromRgb(0xE3, 0xF2, 0xFF), Color.FromRgb(0x9F, 0xC7, 0xFF)),
        AccentPreset.Aurora => (Color.FromRgb(0xB8, 0xFF, 0x3C), Color.FromRgb(0x5E, 0xEB, 0xFF)),
        _ => (Color.FromRgb(0xE6, 0xE8, 0xEB), Color.FromRgb(0x9B, 0xA1, 0xA8))
    };

    public static void Apply(AppSettings settings)
    {
        var resources = Application.Current?.Resources;
        if (resources == null) return;

        var (accent, secondary) = Palette(settings.Accent);

        Set(resources, "AccentBrush", Brush(accent));
        Set(resources, "AccentSoftBrush", Brush(Color.FromArgb(0x38, accent.R, accent.G, accent.B)));
        Set(resources, "AccentFaintBrush", Brush(Color.FromArgb(0x18, accent.R, accent.G, accent.B)));
        Set(resources, "AccentSecondaryBrush", Brush(secondary));
        Set(resources, "AccentColor", accent);
        Set(resources, "AccentSecondaryColor", secondary);

        var gradient = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        gradient.GradientStops.Add(new GradientStop(Lighten(accent, 0.12), 0));
        gradient.GradientStops.Add(new GradientStop(secondary, 1));
        gradient.Freeze();
        Set(resources, "AccentGradientBrush", gradient);

        var logo = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        // The wordmark stays neutral grey regardless of the chosen accent.
        logo.GradientStops.Add(new GradientStop(Color.FromRgb(0xDD, 0xE1, 0xE7), 0));
        logo.GradientStops.Add(new GradientStop(Color.FromRgb(0x9B, 0xA1, 0xAB), 1));
        logo.Freeze();
        Set(resources, "LogoGradientBrush", logo);

        // The settings window and other chrome always follow the chosen theme.
        // Liquid glass only restyles the on-screen island, never the software UI.
        var dark = settings.Theme == ThemeMode.Dark;
        var window = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.6, 1) };
        window.GradientStops.Add(new GradientStop(dark ? Color.FromRgb(0x26, 0x28, 0x2B) : Color.FromRgb(0x0E, 0x0F, 0x12), 0));
        window.GradientStops.Add(new GradientStop(dark ? Color.FromRgb(0x18, 0x19, 0x1C) : Color.FromRgb(0x08, 0x09, 0x0B), 1));
        window.Freeze();
        Set(resources, "WindowSurfaceBrush", window);

        if (settings.LiquidGlass)
        {
            // Translucent smoky glass: the desktop still reads through it, but the tint
            // stays dark enough that white text remains legible over light wallpapers
            // (a paler mix turned the expanded island into a washed-out slab).
            var glass = new LinearGradientBrush { StartPoint = new Point(0.06, 0), EndPoint = new Point(0.94, 1) };
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(0xD6, 0x23, 0x26, 0x2B), 0));
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(0xDC, 0x1A, 0x1C, 0x20), 0.5));
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(0xE2, 0x10, 0x11, 0x14), 1));
            glass.Freeze();
            Set(resources, "IslandSurfaceBrush", glass);

            var glassStroke = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            glassStroke.GradientStops.Add(new GradientStop(Color.FromArgb(0x96, 255, 255, 255), 0));
            glassStroke.GradientStops.Add(new GradientStop(Color.FromArgb(0x3D, 255, 255, 255), 0.55));
            glassStroke.GradientStops.Add(new GradientStop(Color.FromArgb(0x2E, 255, 255, 255), 1));
            glassStroke.Freeze();
            Set(resources, "IslandStrokeBrush", glassStroke);
        }
        else if (dark)
        {
            // Graphite grey — minimal, soft surfaces instead of pure black.
            var surface = new LinearGradientBrush { StartPoint = new Point(0.15, 0), EndPoint = new Point(0.85, 1) };
            surface.GradientStops.Add(new GradientStop(Color.FromRgb(0x31, 0x33, 0x37), 0));
            surface.GradientStops.Add(new GradientStop(Color.FromRgb(0x25, 0x27, 0x2A), 0.6));
            surface.GradientStops.Add(new GradientStop(Color.FromRgb(0x1B, 0x1C, 0x1F), 1));
            surface.Freeze();
            Set(resources, "IslandSurfaceBrush", surface);

            var stroke = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            stroke.GradientStops.Add(new GradientStop(Color.FromArgb(0x3A, 255, 255, 255), 0));
            stroke.GradientStops.Add(new GradientStop(Color.FromArgb(0x14, 255, 255, 255), 1));
            stroke.Freeze();
            Set(resources, "IslandStrokeBrush", stroke);
        }
        else
        {
            var surface = new LinearGradientBrush { StartPoint = new Point(0.15, 0), EndPoint = new Point(0.85, 1) };
            surface.GradientStops.Add(new GradientStop(Color.FromRgb(0x12, 0x13, 0x16), 0));
            surface.GradientStops.Add(new GradientStop(Color.FromRgb(0x07, 0x07, 0x08), 0.55));
            surface.GradientStops.Add(new GradientStop(Color.FromRgb(0x04, 0x04, 0x05), 1));
            surface.Freeze();
            Set(resources, "IslandSurfaceBrush", surface);

            var stroke = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            stroke.GradientStops.Add(new GradientStop(Color.FromArgb(0x26, 255, 255, 255), 0));
            stroke.GradientStops.Add(new GradientStop(Color.FromArgb(0x0A, 255, 255, 255), 0.5));
            stroke.GradientStops.Add(new GradientStop(Color.FromArgb(0x14, 255, 255, 255), 1));
            stroke.Freeze();
            Set(resources, "IslandStrokeBrush", stroke);
        }
    }

    private static void Set(ResourceDictionary resources, string key, object value) => resources[key] = value;

    private static SolidColorBrush Brush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Color Lighten(Color color, double amount)
    {
        byte Mix(byte c) => (byte)Math.Clamp(c + (255 - c) * amount, 0, 255);
        return Color.FromRgb(Mix(color.R), Mix(color.G), Mix(color.B));
    }
}
