using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace WinIsland.UI.Services;

/// <summary>
/// Resolves surface and card colors for MatteBlack, Wallpaper, Device, and Custom modes.
/// </summary>
public static class ThemeHelper
{
    public static Color ResolveSurfaceColor(string colorMode, string customHex)
    {
        return colorMode switch
        {
            "Wallpaper" => GetWallpaperSurfaceColor(),
            "Device" => GetDeviceSurfaceColor(),
            "Custom" => ParseColor(customHex, Color.FromRgb(0x05, 0x05, 0x05)),
            _ => Color.FromRgb(0x05, 0x05, 0x05)
        };
    }

    public static Color ResolveCardColor(Color surface)
    {
        // Slightly lighter neutral/tinted card surface for contrast against primary surface
        byte r = (byte)Math.Min(255, surface.R + 30);
        byte g = (byte)Math.Min(255, surface.G + 30);
        byte b = (byte)Math.Min(255, surface.B + 30);
        return Color.FromRgb(r, g, b);
    }

    private static Color GetWallpaperSurfaceColor()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
            var path = key?.GetValue("WallPaper")?.ToString();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return Color.FromRgb(0x05, 0x05, 0x05);

            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];

            // Scale down to 16x16 to sample average color quickly
            double scaleX = 16.0 / Math.Max(1, frame.PixelWidth);
            double scaleY = 16.0 / Math.Max(1, frame.PixelHeight);
            var small = new TransformedBitmap(frame, new ScaleTransform(scaleX, scaleY));
            var converted = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);

            int stride = converted.PixelWidth * 4;
            byte[] pixels = new byte[stride * converted.PixelHeight];
            converted.CopyPixels(pixels, stride, 0);

            long sumR = 0, sumG = 0, sumB = 0;
            int count = pixels.Length / 4;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                sumB += pixels[i];
                sumG += pixels[i + 1];
                sumR += pixels[i + 2];
            }

            if (count == 0) return Color.FromRgb(0x05, 0x05, 0x05);

            // Blend 32% of wallpaper dominant color into deep matte #050505 so white text remains crisp
            byte r = (byte)Math.Clamp((sumR / count) * 0.32 + 5 * 0.68, 5, 70);
            byte g = (byte)Math.Clamp((sumG / count) * 0.32 + 5 * 0.68, 5, 70);
            byte b = (byte)Math.Clamp((sumB / count) * 0.32 + 5 * 0.68, 5, 70);
            return Color.FromRgb(r, g, b);
        }
        catch
        {
            return Color.FromRgb(0x05, 0x05, 0x05);
        }
    }

    private static Color GetDeviceSurfaceColor()
    {
        try
        {
            using var dwm = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            var val = dwm?.GetValue("AccentColor") ?? dwm?.GetValue("ColorizationColor");
            if (val is int raw)
            {
                uint c = unchecked((uint)raw);
                // AccentColor in DWM is ABGR; ColorizationColor is ARGB, both carry R/G/B
                byte r = (byte)(c & 0xFF);
                byte g = (byte)((c >> 8) & 0xFF);
                byte b = (byte)((c >> 16) & 0xFF);

                byte sr = (byte)Math.Clamp(r * 0.28 + 5 * 0.72, 5, 65);
                byte sg = (byte)Math.Clamp(g * 0.28 + 5 * 0.72, 5, 65);
                byte sb = (byte)Math.Clamp(b * 0.28 + 5 * 0.72, 5, 65);
                return Color.FromRgb(sr, sg, sb);
            }
        }
        catch { }
        return Color.FromRgb(0x05, 0x05, 0x05);
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            if (ColorConverter.ConvertFromString(hex) is Color c)
                return c;
        }
        catch { }
        return fallback;
    }
}
