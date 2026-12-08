using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace WinIsland.UI.Models;

public class ClipboardItem : ViewModels.BaseViewModel
{
    public string Content { get; set; } = "";
    public DateTime CopiedAt { get; set; } = DateTime.Now;

    private bool _isPinned;
    public bool IsPinned
    {
        get => _isPinned;
        set { SetProperty(ref _isPinned, value); OnPropertyChanged(nameof(PinIcon)); }
    }

    public string Preview
    {
        get
        {
            var clean = Content.ReplaceLineEndings(" ");
            return clean.Length > 55 ? clean[..55] + "…" : clean;
        }
    }

    public string TimeText => CopiedAt.ToString("HH:mm");
    public string PinIcon => IsPinned ? "\uE840" : "\uE718";
}

public class AppSettings
{
    public ThemeSettings Theme { get; set; } = new();
    public PositionSettings Position { get; set; } = new();
    public ShortcutSettings Shortcuts { get; set; } = new();
    public SystemSettings System { get; set; } = new();

    public AppSettings Clone()
    {
        return new AppSettings
        {
            Theme = new ThemeSettings
            {
                ColorMode = this.Theme.ColorMode,
                SurfaceColor = this.Theme.SurfaceColor,
                AccentColor = this.Theme.AccentColor,
                Opacity = this.Theme.Opacity,
                CornerRadius = this.Theme.CornerRadius
            },
            Position = new PositionSettings
            {
                Orientation = this.Position.Orientation,
                DockSide = this.Position.DockSide,
                Margin = this.Position.Margin,
                Trigger = this.Position.Trigger,
                AutoHideFullscreen = this.Position.AutoHideFullscreen
            },
            Shortcuts = new ShortcutSettings
            {
                AiLaunchers = new List<string>(this.Shortcuts.AiLaunchers),
                DefaultMusicPlayer = this.Shortcuts.DefaultMusicPlayer
            },
            System = new SystemSettings
            {
                RunOnStartup = this.System.RunOnStartup,
                DefaultGamingProfile = this.System.DefaultGamingProfile
            }
        };
    }
}

public class ThemeSettings
{
    public string ColorMode { get; set; } = "MatteBlack"; // MatteBlack, Wallpaper, Device, Custom
    public string SurfaceColor { get; set; } = "#050505";
    public string AccentColor { get; set; } = "#FFFFFF";
    public double Opacity { get; set; } = 1.0;
    public double CornerRadius { get; set; } = 14;
}

public class PositionSettings
{
    public string Orientation { get; set; } = "Vertical"; // Vertical, Horizontal
    public string DockSide { get; set; } = "Right";       // Right, Left, Center
    public double Margin { get; set; } = 0;
    public string Trigger { get; set; } = "Click";
    public bool AutoHideFullscreen { get; set; } = true;
}

public class ShortcutSettings
{
    public List<string> AiLaunchers { get; set; } = new() { "Claude", "ChatGPT", "Gemini" };
    public string DefaultMusicPlayer { get; set; } = "Spotify";
}

public class SystemSettings
{
    public bool RunOnStartup { get; set; } = false;
    public string DefaultGamingProfile { get; set; } = "default";
}

public class ForecastItem
{
    public string Time { get; set; } = "";
    public string Temp { get; set; } = "";
    public Geometry? Icon { get; set; }
}
