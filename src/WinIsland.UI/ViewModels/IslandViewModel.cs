using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WinIsland.UI.Models;
using WinIsland.UI.Services;

namespace WinIsland.UI.ViewModels;

public enum CompactMode { Normal, AI, Music }

public class IslandViewModel : BaseViewModel, IDisposable
{
    // ── Services & timers ───────────────────────────────────
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _noteSaveTimer;
    private readonly WebSocketClient _wsClient;
    private readonly AudioService _audioService;
    private readonly MediaService _mediaService;

    private bool _isVolumeFromPoll;
    private int _pollCounter;

    public SettingsViewModel SettingsVM { get; } = new();

    public event Action<CompactMode>? RequestCompactDock;
    public event Action<AppSettings>? RequestApplyAppearance;

    // ╔════════════════════════════════════════════════════════╗
    // ║                   COMPACT MODE                        ║
    // ╚════════════════════════════════════════════════════════╝
    private CompactMode _compactMode = CompactMode.Normal;
    public CompactMode CompactMode
    {
        get => _compactMode;
        set
        {
            if (SetProperty(ref _compactMode, value))
            {
                OnPropertyChanged(nameof(CompactMode));
                OnPropertyChanged(nameof(IsCompactNormal));
                OnPropertyChanged(nameof(IsCompactAi));
                OnPropertyChanged(nameof(IsCompactMusic));
            }
        }
    }

    public bool IsCompactNormal => CompactMode == CompactMode.Normal;
    public bool IsCompactAi => CompactMode == CompactMode.AI;
    public bool IsCompactMusic => CompactMode == CompactMode.Music;
    public bool IsHorizontalDock => SettingsVM.CurrentSettings.Position.Orientation.Equals("Horizontal", StringComparison.OrdinalIgnoreCase);

    public RelayCommand SetCompactModeCommand { get; }
    public RelayCommand SwitchToNormalCommand { get; }
    public RelayCommand SwitchToAiCommand { get; }
    public RelayCommand SwitchToMusicCommand { get; }
    public RelayCommand OpenAiDockCommand { get; }
    public RelayCommand OpenMusicDockCommand { get; }

    // ╔════════════════════════════════════════════════════════╗
    // ║                   NAVIGATION                          ║
    // ╚════════════════════════════════════════════════════════╝
    private string _currentPage = "home";
    public string CurrentPage
    {
        get => _currentPage;
        set
        {
            if (SetProperty(ref _currentPage, value))
            {
                PendingPower = "";
                OnPropertyChanged(nameof(IsOnHomePage));
                OnPropertyChanged(nameof(PageTitle));
                OnPropertyChanged(nameof(HeaderIcon));
            }
        }
    }
    public bool IsOnHomePage => CurrentPage == "home";
    public string PageTitle => CurrentPage switch
    {
        "controls" => "Control",
        "clipboard" => "Clipboard",
        "notes" => "Notes",
        "gaming" => "Gaming",
        "weather" => "Weather",
        "ai" => "AI",
        "settings" => "Settings",
        _ => "NEXA"
    };

    public RelayCommand NavigateCommand { get; }
    public RelayCommand NavigateHomeCommand { get; }
    public RelayCommand OpenUrlCommand { get; }
    public RelayCommand ExitAppCommand { get; }

    // ╔════════════════════════════════════════════════════════╗
    // ║                   CLOCK                               ║
    // ╚════════════════════════════════════════════════════════╝
    private string _currentTime = "--:--";
    private string _currentDate = "";
    public string CurrentTime { get => _currentTime; set => SetProperty(ref _currentTime, value); }
    public string CurrentDate { get => _currentDate; set => SetProperty(ref _currentDate, value); }

    // ╔════════════════════════════════════════════════════════╗
    // ║                SYSTEM MONITOR                         ║
    // ╚════════════════════════════════════════════════════════╝
    private double _cpuUsage, _ramUsage, _ramUsedGb, _ramTotalGb;
    private bool _isConnected;

    public double CpuUsage
    {
        get => _cpuUsage;
        set
        {
            if (SetProperty(ref _cpuUsage, value))
            {
                OnPropertyChanged(nameof(CpuUsageText));
                OnPropertyChanged(nameof(CpuDecimal));
                OnPropertyChanged(nameof(CpuRing));
                OnPropertyChanged(nameof(CompactStatus));
                OnPropertyChanged(nameof(IsCpuHigh));
            }
        }
    }
    public double RamUsage
    {
        get => _ramUsage;
        set
        {
            if (SetProperty(ref _ramUsage, value))
            {
                OnPropertyChanged(nameof(RamUsageText));
                OnPropertyChanged(nameof(RamDecimal));
                OnPropertyChanged(nameof(RamRing));
                OnPropertyChanged(nameof(IsRamMed));
            }
        }
    }
    public double RamUsedGb { get => _ramUsedGb; set => SetProperty(ref _ramUsedGb, value); }
    public double RamTotalGb { get => _ramTotalGb; set => SetProperty(ref _ramTotalGb, value); }
    public bool IsConnected { get => _isConnected; set => SetProperty(ref _isConnected, value); }

    public bool IsCpuHigh => CpuUsage >= 80;
    public bool IsRamMed => RamUsage >= 50;

    public string CpuUsageText => IsConnected ? $"{CpuUsage:F0}%" : "0%";
    public string RamUsageText => IsConnected ? $"{RamUsage:F0}%" : "0%";
    public double CpuDecimal => Math.Clamp(CpuUsage / 100.0, 0, 1);
    public double RamDecimal => Math.Clamp(RamUsage / 100.0, 0, 1);

    // Cincin 56px, stroke 5: keliling = π·(56−5)/5 satuan StrokeThickness = 32.04
    // Cincin 28px, stroke 2.5: keliling = π·(28−2.5)/2.5 = 32.04
    private const double RingUnits = 32.04;
    public DoubleCollection CpuRing => new() { CpuDecimal * RingUnits, RingUnits };
    public DoubleCollection RamRing => new() { RamDecimal * RingUnits, RingUnits };

    public string CompactStatus
    {
        get
        {
            if (_hasActiveMedia && _isMediaPlaying) return "♪";
            return CpuUsageText;
        }
    }

    // ╔════════════════════════════════════════════════════════╗
    // ║                   MEDIA                               ║
    // ╚════════════════════════════════════════════════════════╝
    private string _mediaTitle = "Not Playing";
    private string _mediaArtist = "Nexo Player";
    private bool _isMediaPlaying;
    private bool _hasActiveMedia;
    private ImageSource? _mediaThumbnail;
    private bool _isSpotifySource = true;
    private bool _isYouTubeSource;

    public string MediaTitle
    {
        get => _mediaTitle;
        set { if (SetProperty(ref _mediaTitle, value)) OnPropertyChanged(nameof(CompactStatus)); }
    }
    public string MediaArtist
    {
        get => _mediaArtist;
        set { if (SetProperty(ref _mediaArtist, value)) OnPropertyChanged(nameof(CompactStatus)); }
    }
    public bool IsMediaPlaying
    {
        get => _isMediaPlaying;
        set { if (SetProperty(ref _isMediaPlaying, value)) { OnPropertyChanged(nameof(PlayPauseIcon)); OnPropertyChanged(nameof(CompactStatus)); } }
    }
    public bool HasActiveMedia { get => _hasActiveMedia; set => SetProperty(ref _hasActiveMedia, value); }

    public ImageSource? MediaThumbnail
    {
        get => _mediaThumbnail;
        set
        {
            if (SetProperty(ref _mediaThumbnail, value))
            {
                OnPropertyChanged(nameof(HasMediaThumbnail));
                OnPropertyChanged(nameof(NoMediaThumbnail));
            }
        }
    }

    public bool HasMediaThumbnail => MediaThumbnail != null;
    public bool NoMediaThumbnail => MediaThumbnail == null;

    public bool IsSpotifySource
    {
        get => _isSpotifySource;
        set => SetProperty(ref _isSpotifySource, value);
    }

    public bool IsYouTubeSource
    {
        get => _isYouTubeSource;
        set => SetProperty(ref _isYouTubeSource, value);
    }

    // Pause ⏸ : Play ▶
    public string PlayPauseIcon => IsMediaPlaying ? "\uE769" : "\uE768";

    public RelayCommand PlayPauseCommand { get; }
    public RelayCommand NextTrackCommand { get; }
    public RelayCommand PrevTrackCommand { get; }
    public RelayCommand FocusPlayerCommand { get; }

    // ╔════════════════════════════════════════════════════════╗
    // ║                   VOLUME                              ║
    // ╚════════════════════════════════════════════════════════╝
    private double _volume;
    private bool _isMuted;

    public double Volume
    {
        get => _volume;
        set
        {
            if (SetProperty(ref _volume, value))
            {
                OnPropertyChanged(nameof(VolumeText));
                OnPropertyChanged(nameof(VolumeIcon));
                if (!_isVolumeFromPoll && _audioService.IsAvailable)
                    _audioService.SetVolume((float)(value / 100.0));
            }
        }
    }
    public bool IsMuted
    {
        get => _isMuted;
        set { if (SetProperty(ref _isMuted, value)) { OnPropertyChanged(nameof(VolumeIcon)); } }
    }

    public string VolumeText => $"{Volume:F0}%";
    public string VolumeIcon => IsMuted || Volume < 1 ? "\uE74F" : Volume < 33 ? "\uE993" : Volume < 66 ? "\uE994" : "\uE995";

    public RelayCommand ToggleMuteCommand { get; }

    // ╔════════════════════════════════════════════════════════╗
    // ║                   WEATHER                             ║
    // ╚════════════════════════════════════════════════════════╝
    private string _weatherCity = "", _weatherTemp = "", _weatherStatus = "";
    private Geometry? _weatherIcon;
    public string WeatherCity { get => _weatherCity; set => SetProperty(ref _weatherCity, value); }
    public string WeatherTemp { get => _weatherTemp; set => SetProperty(ref _weatherTemp, value); }
    public string WeatherStatus { get => _weatherStatus; set => SetProperty(ref _weatherStatus, value); }
    public Geometry? WeatherIcon { get => _weatherIcon; set => SetProperty(ref _weatherIcon, value); }
    public ObservableCollection<ForecastItem> WeatherForecast { get; } = new();

    private static Geometry? IconFor(string key) => Application.Current.TryFindResource("WeatherIcon_" + key) as Geometry;

    private void ApplyWeather(WeatherData w)
    {
        if (!w.Ok) { WeatherStatus = w.Error ?? "Weather unavailable"; return; }
        WeatherStatus = "";
        WeatherCity = w.City;
        WeatherTemp = $"{w.Temp}°";
        WeatherIcon = IconFor(w.Icon);
        WeatherForecast.Clear();
        foreach (var f in w.Forecast)
            WeatherForecast.Add(new ForecastItem { Time = f.Time, Temp = $"{f.Temp}°", Icon = IconFor(f.Icon) });
    }

    private async Task RequestWeather()
    {
        if (!IsConnected) { WeatherStatus = "Backend not connected"; return; }
        if (WeatherCity == "") WeatherStatus = "Loading…";
        try { await _wsClient.SendAsync(new { type = "get_weather" }); }
        catch { WeatherStatus = "Backend not connected"; }
    }

    // ╔════════════════════════════════════════════════════════╗
    // ║                GAMING PROFILES                        ║
    // ╚════════════════════════════════════════════════════════╝
    private string? _activeProfile = "default";
    private string _profileError = "";
    public string? ActiveProfile
    {
        get => _activeProfile;
        set
        {
            if (!SetProperty(ref _activeProfile, value)) return;
            OnPropertyChanged(nameof(IsPerformance));
            OnPropertyChanged(nameof(IsQuality));
            OnPropertyChanged(nameof(IsSaving));
            OnPropertyChanged(nameof(IsDefault));
        }
    }
    public string ProfileError { get => _profileError; set => SetProperty(ref _profileError, value); }
    public bool IsPerformance => ActiveProfile == "performance";
    public bool IsQuality => ActiveProfile == "quality";
    public bool IsSaving => ActiveProfile == "saving";
    public bool IsDefault => ActiveProfile == "default" || string.IsNullOrEmpty(ActiveProfile);
    public RelayCommand SetProfileCommand { get; }

    // ╔════════════════════════════════════════════════════════╗
    // ║                   POWER                               ║
    // ╚════════════════════════════════════════════════════════╝
    private string _pendingPower = "";
    public string PendingPower { get => _pendingPower; set { if (SetProperty(ref _pendingPower, value)) OnPropertyChanged(nameof(IsPowerPending)); } }
    public bool IsPowerPending => PendingPower != "";
    public RelayCommand ConfirmPowerCommand { get; }
    public RelayCommand CancelPowerCommand { get; }

    public RelayCommand LockCommand { get; }
    public RelayCommand SleepCommand { get; }
    public RelayCommand RestartCommand { get; }
    public RelayCommand ShutdownCommand { get; }

    // ╔════════════════════════════════════════════════════════╗
    // ║                 CLIPBOARD                             ║
    // ╚════════════════════════════════════════════════════════╝
    private bool _isSettingClipboard;
    public ObservableCollection<ClipboardItem> ClipboardHistory { get; } = new();

    public RelayCommand PasteClipboardItemCommand { get; }
    public RelayCommand TogglePinCommand { get; }
    public RelayCommand ClearClipboardCommand { get; }

    // ╔════════════════════════════════════════════════════════╗
    // ║                   NOTES                               ║
    // ╚════════════════════════════════════════════════════════╝
    private string _noteText = "";
    public string NoteText
    {
        get => _noteText;
        set
        {
            if (SetProperty(ref _noteText, value))
            {
                _noteSaveTimer.Stop();
                _noteSaveTimer.Start();
            }
        }
    }

    // ╔════════════════════════════════════════════════════════╗
    // ║                 CONSTRUCTOR                           ║
    // ╚════════════════════════════════════════════════════════╝
    public IslandViewModel()
    {
        // --- Services ---
        _wsClient = new WebSocketClient();
        _wsClient.OnSystemDataReceived += OnSystemData;
        _wsClient.OnProfileReceived += r => Application.Current.Dispatcher.BeginInvoke(() =>
        {
            ActiveProfile = r.Profile;
            ProfileError = r.Ok ? "" : r.Error ?? "Failed";
        });
        _wsClient.OnWeatherReceived += w => Application.Current.Dispatcher.BeginInvoke(() => ApplyWeather(w));
        _wsClient.OnConnectionChanged += c =>
            Application.Current.Dispatcher.BeginInvoke(() => IsConnected = c);

        _audioService = new AudioService();
        _audioService.VolumeChanged += OnAudioVolumeChanged;

        _mediaService = new MediaService();
        _mediaService.OnMediaChanged += OnMediaChanged;

        SettingsVM.SettingsApplied += s =>
        {
            OnPropertyChanged(nameof(IsHorizontalDock));
            RequestApplyAppearance?.Invoke(s);
        };

        // --- Timers ---
        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _clockTimer.Tick += (_, _) => OnClockTick();

        _noteSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _noteSaveTimer.Tick += (_, _) => { _noteSaveTimer.Stop(); SaveNotes(); };

        if (_audioService.IsAvailable)
        {
            _volume = Math.Round(_audioService.GetVolume() * 100);
            _isMuted = _audioService.GetMute();
        }

        // --- Compact Commands ---
        SetCompactModeCommand = new RelayCommand(p =>
        {
            if (p is string s && Enum.TryParse<CompactMode>(s, true, out var m))
                CompactMode = m;
        });
        SwitchToNormalCommand = new RelayCommand(() => CompactMode = CompactMode.Normal);
        SwitchToAiCommand = new RelayCommand(() => CompactMode = CompactMode.AI);
        SwitchToMusicCommand = new RelayCommand(() => CompactMode = CompactMode.Music);

        OpenAiDockCommand = new RelayCommand(() => RequestCompactDock?.Invoke(CompactMode.AI));
        OpenMusicDockCommand = new RelayCommand(() => RequestCompactDock?.Invoke(CompactMode.Music));

        // --- Navigation Commands ---
        NavigateCommand = new RelayCommand(p =>
        {
            CurrentPage = p?.ToString() ?? "home";
            if (CurrentPage == "weather") _ = RequestWeather();
        });
        NavigateHomeCommand = new RelayCommand(() => CurrentPage = "home");

        PlayPauseCommand = new RelayCommand(() => { _ = SafeMedia(_mediaService.PlayPauseAsync, SystemService.MediaPlayPause); });
        NextTrackCommand = new RelayCommand(() => { _ = SafeMedia(_mediaService.NextAsync, SystemService.MediaNext); });
        PrevTrackCommand = new RelayCommand(() => { _ = SafeMedia(_mediaService.PreviousAsync, SystemService.MediaPrevious); });
        FocusPlayerCommand = new RelayCommand(() =>
        {
            bool useYt = HasActiveMedia
                ? IsYouTubeSource
                : SettingsVM.CurrentSettings.Shortcuts.DefaultMusicPlayer.Contains("YouTube", StringComparison.OrdinalIgnoreCase);
            _mediaService.FocusOrLaunchPlayer(useYt);
        });

        SetProfileCommand = new RelayCommand(async p =>
        {
            if (!IsConnected) { ProfileError = "Backend not connected"; return; }
            try { await _wsClient.SendAsync(new { type = "set_profile", profile = p?.ToString() }); }
            catch { ProfileError = "Backend not connected"; }
        });

        OpenUrlCommand = new RelayCommand(p =>
        {
            try { Process.Start(new ProcessStartInfo(p?.ToString() ?? "") { UseShellExecute = true }); }
            catch { /* browser default start failure */ }
        });

        ExitAppCommand = new RelayCommand(() =>
        {
            Application.Current?.Shutdown();
        });

        ToggleMuteCommand = new RelayCommand(() =>
        {
            IsMuted = !IsMuted;
            if (_audioService.IsAvailable) _audioService.SetMute(IsMuted);
        });

        LockCommand = new RelayCommand(SystemService.Lock);
        SleepCommand = new RelayCommand(SystemService.Sleep);
        RestartCommand = new RelayCommand(() => PendingPower = "Restart");
        ShutdownCommand = new RelayCommand(() => PendingPower = "Shutdown");
        CancelPowerCommand = new RelayCommand(() => PendingPower = "");
        ConfirmPowerCommand = new RelayCommand(() =>
        {
            var action = PendingPower;
            PendingPower = "";
            if (action == "Restart") SystemService.Restart();
            else if (action == "Shutdown") SystemService.Shutdown();
        });

        // --- Clipboard Commands ---
        PasteClipboardItemCommand = new RelayCommand(p =>
        {
            if (p is ClipboardItem item)
            {
                _isSettingClipboard = true;
                try { Clipboard.SetText(item.Content); } catch { }
                _isSettingClipboard = false;
            }
        });

        TogglePinCommand = new RelayCommand(p =>
        {
            if (p is ClipboardItem item) item.IsPinned = !item.IsPinned;
        });

        ClearClipboardCommand = new RelayCommand(() =>
        {
            var pinned = ClipboardHistory.Where(i => i.IsPinned).ToList();
            ClipboardHistory.Clear();
            foreach (var p in pinned) ClipboardHistory.Add(p);
        });
    }

    private void OnAudioVolumeChanged(float vol, bool muted)
    {
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            _isVolumeFromPoll = true;
            Volume = Math.Round(vol * 100);
            IsMuted = muted;
            _isVolumeFromPoll = false;
        });
    }

    // ╔════════════════════════════════════════════════════════╗
    // ║                 INITIALIZATION                        ║
    // ╚════════════════════════════════════════════════════════╝
    public async Task InitializeAsync()
    {
        UpdateClock();
        _clockTimer.Start();

        LoadNotes();

        _ = Task.Run(() => _wsClient.ConnectAsync());

        try { await _mediaService.InitializeAsync(); }
        catch { /* SMTC unavailable */ }
    }

    public void NavigateToHome() => CurrentPage = "home";

    public void CycleCompactMode()
    {
        CompactMode = CompactMode switch
        {
            CompactMode.Normal => CompactMode.AI,
            CompactMode.AI => CompactMode.Music,
            CompactMode.Music => CompactMode.Normal,
            _ => CompactMode.Normal
        };
    }

    public Geometry? HeaderIcon => CurrentPage switch
    {
        "controls" => Application.Current.TryFindResource("ControlIcon") as Geometry,
        "gaming" => Application.Current.TryFindResource("GamingIcon") as Geometry,
        "settings" => Application.Current.TryFindResource("SettingsIcon") as Geometry,
        "weather" => Application.Current.TryFindResource("WeatherIcon") as Geometry,
        "clipboard" => Application.Current.TryFindResource("ClipboardIcon") as Geometry,
        "notes" => Application.Current.TryFindResource("NotesIcon") as Geometry,
        "ai" => Application.Current.TryFindResource("AiIcon") as Geometry,
        _ => null
    };

    // ╔════════════════════════════════════════════════════════╗
    // ║               CLOCK & POLLING                         ║
    // ╚════════════════════════════════════════════════════════╝
    private void OnClockTick()
    {
        UpdateClock();
        if (_audioService.IsAvailable && ++_pollCounter % 4 == 0)
            PollVolume();
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        CurrentTime = now.ToString("HH:mm");
        CurrentDate = now.ToString("dddd, MMMM d");
    }

    private void PollVolume()
    {
        try
        {
            var vol = Math.Round(_audioService.GetVolume() * 100);
            if (Math.Abs(vol - Volume) > 0.5)
            {
                _isVolumeFromPoll = true;
                Volume = vol;
                _isVolumeFromPoll = false;
            }
            var muted = _audioService.GetMute();
            if (muted != IsMuted) IsMuted = muted;
        }
        catch { }
    }

    // ╔════════════════════════════════════════════════════════╗
    // ║             SYSTEM DATA (from Python)                 ║
    // ╚════════════════════════════════════════════════════════╝
    private void OnSystemData(SystemData data)
    {
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            CpuUsage = data.Cpu;
            RamUsage = data.Ram;
            RamUsedGb = data.RamUsed;
            RamTotalGb = data.RamTotal;
        });
    }

    // ╔════════════════════════════════════════════════════════╗
    // ║                    MEDIA                              ║
    // ╚════════════════════════════════════════════════════════╝
    private void OnMediaChanged(MediaInfo info)
    {
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            HasActiveMedia = !string.IsNullOrEmpty(info.Title);
            MediaTitle = HasActiveMedia ? info.Title : "Not Playing";
            MediaArtist = string.IsNullOrEmpty(info.Artist) ? "Nexo Player" : info.Artist;
            IsMediaPlaying = info.State == PlaybackState.Playing;
            IsSpotifySource = info.IsSpotify;
            IsYouTubeSource = info.IsYouTube;

            if (info.ThumbnailBytes != null && info.ThumbnailBytes.Length > 0)
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = new MemoryStream(info.ThumbnailBytes);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    MediaThumbnail = bmp;
                }
                catch
                {
                    MediaThumbnail = null;
                }
            }
            else
            {
                MediaThumbnail = null;
            }
        });
    }

    private static async Task SafeMedia(Func<Task> primary, Action fallback)
    {
        try { await primary(); }
        catch { try { fallback(); } catch { } }
    }

    // ╔════════════════════════════════════════════════════════╗
    // ║               CLIPBOARD                               ║
    // ╚════════════════════════════════════════════════════════╝
    public void OnClipboardChanged()
    {
        if (_isSettingClipboard) return;
        try
        {
            if (!Clipboard.ContainsText()) return;
            var text = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(text)) return;

            var recent = ClipboardHistory.FirstOrDefault(i => !i.IsPinned);
            if (recent != null && recent.Content == text) return;

            var item = new ClipboardItem { Content = text, CopiedAt = DateTime.Now };
            ClipboardHistory.Insert(0, item);

            var unpinnedCount = ClipboardHistory.Count(i => !i.IsPinned);
            while (unpinnedCount > 50)
            {
                var last = ClipboardHistory.LastOrDefault(i => !i.IsPinned);
                if (last != null) { ClipboardHistory.Remove(last); unpinnedCount--; }
                else break;
            }
        }
        catch { }
    }

    // ╔════════════════════════════════════════════════════════╗
    // ║                  NOTES                                ║
    // ╚════════════════════════════════════════════════════════╝
    private static string NotesFilePath
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nexo");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "notes.txt");
        }
    }

    private void LoadNotes()
    {
        try
        {
            if (File.Exists(NotesFilePath))
            {
                _noteText = File.ReadAllText(NotesFilePath);
                OnPropertyChanged(nameof(NoteText));
            }
        }
        catch { }
    }

    private void SaveNotes()
    {
        try { File.WriteAllText(NotesFilePath, NoteText); }
        catch { }
    }

    public void Dispose()
    {
        _clockTimer.Stop();
        _noteSaveTimer.Stop();
        SaveNotes();
        _wsClient.Dispose();
        _audioService.Dispose();
        _mediaService.Dispose();
    }
}
