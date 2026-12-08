using System;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using Microsoft.Win32;
using WinIsland.UI.Models;

namespace WinIsland.UI.ViewModels;

public class SettingsViewModel : BaseViewModel
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private static readonly (string Hex, string Name)[] CustomPalette =
    {
        ("#050505", "Matte Black"),
        ("#10131C", "Midnight Blue"),
        ("#101A14", "Forest Dark"),
        ("#1C1014", "Deep Crimson"),
        ("#181510", "Warm Slate"),
        ("#16101C", "Deep Violet")
    };

    private readonly string _settingsPath;

    private AppSettings _currentSettings = new();
    private AppSettings _draftSettings = new();
    private string _activeCategory = "Appearance";
    private string _toastMessage = "";
    private DispatcherTimer? _toastTimer;

    public event Action<AppSettings>? SettingsApplied;

    public AppSettings CurrentSettings
    {
        get => _currentSettings;
        set => SetProperty(ref _currentSettings, value);
    }

    public AppSettings DraftSettings
    {
        get => _draftSettings;
        set => SetProperty(ref _draftSettings, value);
    }

    public string ActiveCategory
    {
        get => _activeCategory;
        set
        {
            if (SetProperty(ref _activeCategory, value))
            {
                OnPropertyChanged(nameof(IsAppearanceSelected));
                OnPropertyChanged(nameof(IsPositionSelected));
                OnPropertyChanged(nameof(IsShortcutsSelected));
                OnPropertyChanged(nameof(IsSystemSelected));
            }
        }
    }

    public bool IsAppearanceSelected => ActiveCategory == "Appearance";
    public bool IsPositionSelected => ActiveCategory == "Position & Behavior";
    public bool IsShortcutsSelected => ActiveCategory == "Shortcuts & Media";
    public bool IsSystemSelected => ActiveCategory == "System & Gaming";

    public string CustomColorLabel
    {
        get
        {
            foreach (var (hex, name) in CustomPalette)
            {
                if (hex.Equals(DraftSettings.Theme.SurfaceColor, StringComparison.OrdinalIgnoreCase))
                    return name;
            }
            return DraftSettings.Theme.SurfaceColor;
        }
    }

    public string ToastMessage
    {
        get => _toastMessage;
        set => SetProperty(ref _toastMessage, value);
    }

    public RelayCommand SelectCategoryCommand { get; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand CycleColorModeCommand { get; }
    public RelayCommand CycleCustomColorCommand { get; }
    public RelayCommand CycleCornerRadiusCommand { get; }
    public RelayCommand CycleOpacityCommand { get; }
    public RelayCommand ToggleOrientationCommand { get; }
    public RelayCommand CycleDockSideCommand { get; }
    public RelayCommand ToggleAutoHideCommand { get; }
    public RelayCommand CycleMusicPlayerCommand { get; }
    public RelayCommand ToggleRunOnStartupCommand { get; }
    public RelayCommand CycleGamingProfileCommand { get; }

    public SettingsViewModel()
    {
        _settingsPath = ResolveSettingsPath();
        LoadSettings();

        SelectCategoryCommand = new RelayCommand(p =>
        {
            if (p is string cat) ActiveCategory = cat;
        });

        SaveCommand = new RelayCommand(() =>
        {
            SaveSettings();
            ShowToast("Pengaturan tersimpan");
        });

        ResetCommand = new RelayCommand(() =>
        {
            DraftSettings = CurrentSettings.Clone();
            RefreshDraftBindings();
            ShowToast("Perubahan dibatalkan");
        });

        CycleColorModeCommand = new RelayCommand(() =>
        {
            DraftSettings.Theme.ColorMode = DraftSettings.Theme.ColorMode switch
            {
                "MatteBlack" => "Wallpaper",
                "Wallpaper" => "Device",
                "Device" => "Custom",
                _ => "MatteBlack"
            };
            RefreshDraftBindings();
        });

        CycleCustomColorCommand = new RelayCommand(() =>
        {
            int idx = 0;
            for (int i = 0; i < CustomPalette.Length; i++)
            {
                if (CustomPalette[i].Hex.Equals(DraftSettings.Theme.SurfaceColor, StringComparison.OrdinalIgnoreCase))
                {
                    idx = (i + 1) % CustomPalette.Length;
                    break;
                }
            }
            DraftSettings.Theme.SurfaceColor = CustomPalette[idx].Hex;
            DraftSettings.Theme.ColorMode = "Custom";
            RefreshDraftBindings();
        });

        CycleCornerRadiusCommand = new RelayCommand(() =>
        {
            DraftSettings.Theme.CornerRadius = DraftSettings.Theme.CornerRadius switch
            {
                <= 10 => 14,
                <= 14 => 18,
                _ => 10
            };
            RefreshDraftBindings();
        });

        CycleOpacityCommand = new RelayCommand(() =>
        {
            DraftSettings.Theme.Opacity = DraftSettings.Theme.Opacity switch
            {
                >= 0.99 => 0.92,
                >= 0.90 => 0.85,
                _ => 1.0
            };
            RefreshDraftBindings();
        });

        ToggleOrientationCommand = new RelayCommand(() =>
        {
            if (DraftSettings.Position.Orientation == "Vertical")
            {
                DraftSettings.Position.Orientation = "Horizontal";
                DraftSettings.Position.DockSide = "Center";
            }
            else
            {
                DraftSettings.Position.Orientation = "Vertical";
                if (DraftSettings.Position.DockSide == "Center")
                    DraftSettings.Position.DockSide = "Right";
            }
            RefreshDraftBindings();
        });

        CycleDockSideCommand = new RelayCommand(() =>
        {
            if (DraftSettings.Position.Orientation == "Horizontal")
            {
                DraftSettings.Position.DockSide = DraftSettings.Position.DockSide switch
                {
                    "Center" => "Right",
                    "Right" => "Left",
                    _ => "Center"
                };
            }
            else
            {
                DraftSettings.Position.DockSide = DraftSettings.Position.DockSide == "Left" ? "Right" : "Left";
            }
            RefreshDraftBindings();
        });

        ToggleAutoHideCommand = new RelayCommand(() =>
        {
            DraftSettings.Position.AutoHideFullscreen = !DraftSettings.Position.AutoHideFullscreen;
            RefreshDraftBindings();
        });

        CycleMusicPlayerCommand = new RelayCommand(() =>
        {
            DraftSettings.Shortcuts.DefaultMusicPlayer =
                DraftSettings.Shortcuts.DefaultMusicPlayer.Equals("YouTube Music", StringComparison.OrdinalIgnoreCase)
                    ? "Spotify"
                    : "YouTube Music";
            RefreshDraftBindings();
        });

        ToggleRunOnStartupCommand = new RelayCommand(() =>
        {
            DraftSettings.System.RunOnStartup = !DraftSettings.System.RunOnStartup;
            RefreshDraftBindings();
        });

        CycleGamingProfileCommand = new RelayCommand(() =>
        {
            DraftSettings.System.DefaultGamingProfile = DraftSettings.System.DefaultGamingProfile switch
            {
                "default" => "performance",
                "performance" => "quality",
                "quality" => "saving",
                _ => "default"
            };
            RefreshDraftBindings();
        });
    }

    private void RefreshDraftBindings()
    {
        OnPropertyChanged(nameof(DraftSettings));
        OnPropertyChanged(nameof(CustomColorLabel));
    }

    private static string ResolveSettingsPath()
    {
        var cwdPath = Path.Combine(Directory.GetCurrentDirectory(), "config", "settings.json");
        if (File.Exists(cwdPath)) return cwdPath;

        var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        for (int i = 0; i < 6 && dir != null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "config", "settings.json");
            if (File.Exists(candidate)) return candidate;
        }

        var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nexo");
        Directory.CreateDirectory(appDataDir);
        return Path.Combine(appDataDir, "settings.json");
    }

    public void LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                CurrentSettings = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts) ?? new AppSettings();
            }
            else
            {
                CurrentSettings = new AppSettings();
            }
        }
        catch
        {
            CurrentSettings = new AppSettings();
        }

        // Normalize legacy values
        if (CurrentSettings.Position.DockSide == "RightEdge")
            CurrentSettings.Position.DockSide = "Right";
        if (string.IsNullOrWhiteSpace(CurrentSettings.Position.Orientation))
            CurrentSettings.Position.Orientation = "Vertical";
        if (string.IsNullOrWhiteSpace(CurrentSettings.Theme.ColorMode))
            CurrentSettings.Theme.ColorMode = "MatteBlack";

        DraftSettings = CurrentSettings.Clone();
    }

    public void SaveSettings()
    {
        try
        {
            CurrentSettings = DraftSettings.Clone();
            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            var json = JsonSerializer.Serialize(CurrentSettings, JsonOpts);
            File.WriteAllText(_settingsPath, json);

            ApplyRunOnStartup(CurrentSettings.System.RunOnStartup);
            SettingsApplied?.Invoke(CurrentSettings);
        }
        catch { }
    }

    private static void ApplyRunOnStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (key == null) return;
            if (enable)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                    key.SetValue("NexoDynamicIsland", $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue("NexoDynamicIsland", false);
            }
        }
        catch { }
    }

    private void ShowToast(string message)
    {
        ToastMessage = message;
        _toastTimer?.Stop();
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _toastTimer.Tick += (_, _) =>
        {
            ToastMessage = "";
            _toastTimer.Stop();
        };
        _toastTimer.Start();
    }
}
