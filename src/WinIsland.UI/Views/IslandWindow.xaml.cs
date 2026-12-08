using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WinIsland.UI.Models;
using WinIsland.UI.Services;
using WinIsland.UI.ViewModels;

namespace WinIsland.UI.Views;

public partial class IslandWindow : Window
{
    private readonly IslandViewModel _viewModel;
    private bool _isExpanded;
    private bool _isAnimating;
    private IntPtr _hwnd;

    private const double NormalCompactWidth = 44;
    private const double NormalCompactHeight = 230;
    private const double AiCompactWidth = 44;
    private const double AiCompactHeight = 210;
    private const double MusicCompactWidth = 54;
    private const double MusicCompactHeight = 245;

    private const double EdgeMargin = 0;
    private const double ExpandedWidth = 430;
    private const double ExpandedHeight = 230;
    private static readonly TimeSpan AnimDuration = TimeSpan.FromMilliseconds(300);

    [DllImport("user32.dll")] private static extern bool AddClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    public IslandWindow()
    {
        InitializeComponent();
        _viewModel = new IslandViewModel();
        DataContext = _viewModel;

        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        _viewModel.RequestCompactDock += OnRequestCompactDock;
        _viewModel.RequestApplyAppearance += ApplyAppearance;
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IslandViewModel.CompactMode))
        {
            Dispatcher.Invoke(UpdateCompactView);
        }
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var (w, h) = GetCurrentCompactSize();
        PositionWindow(w, h);

        _hwnd = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(_hwnd);
        source?.AddHook(WndProc);
        AddClipboardFormatListener(_hwnd);

        ApplyAppearance(_viewModel.SettingsVM.CurrentSettings);

        await _viewModel.InitializeAsync();
        UpdateCompactView();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_CLIPBOARDUPDATE = 0x031D;
        if (msg == WM_CLIPBOARDUPDATE)
        {
            _viewModel.OnClipboardChanged();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private PositionSettings Pos => _viewModel.SettingsVM.CurrentSettings.Position;
    private bool IsHorizontal => Pos.Orientation.Equals("Horizontal", StringComparison.OrdinalIgnoreCase);

    private (double Width, double Height) GetCurrentCompactSize()
    {
        var (w, h) = _viewModel.CompactMode switch
        {
            CompactMode.AI => (AiCompactWidth, AiCompactHeight),
            CompactMode.Music => (MusicCompactWidth, MusicCompactHeight),
            _ => (NormalCompactWidth, NormalCompactHeight)
        };
        return IsHorizontal ? (h, w) : (w, h);
    }

    private double DockLeft(double w)
    {
        var wa = SystemParameters.WorkArea;
        if (IsHorizontal)
        {
            return Pos.DockSide switch
            {
                "Left" => wa.Left + EdgeMargin,
                "Right" => wa.Right - w - EdgeMargin,
                _ => wa.Left + (wa.Width - w) / 2
            };
        }

        return Pos.DockSide.Equals("Left", StringComparison.OrdinalIgnoreCase)
            ? wa.Left + EdgeMargin
            : wa.Right - w - EdgeMargin;
    }

    private double DockTop(double h)
    {
        var wa = SystemParameters.WorkArea;
        if (IsHorizontal)
        {
            return wa.Top + EdgeMargin;
        }
        return wa.Top + (wa.Height - h) / 2;
    }

    private CornerRadius GetCornerRadius(double r)
    {
        if (IsHorizontal)
            return new CornerRadius(0, 0, r, r);

        return Pos.DockSide.Equals("Left", StringComparison.OrdinalIgnoreCase)
            ? new CornerRadius(0, r, r, 0)
            : new CornerRadius(r, 0, 0, r);
    }

    private void PositionWindow(double width, double height)
    {
        Width = width;
        Height = height;
        Left = DockLeft(width);
        Top = DockTop(height);
    }

    private void ApplyAppearance(AppSettings settings)
    {
        var surfaceColor = ThemeHelper.ResolveSurfaceColor(settings.Theme.ColorMode, settings.Theme.SurfaceColor);
        var cardColor = ThemeHelper.ResolveCardColor(surfaceColor);

        if (Application.Current != null)
        {
            Application.Current.Resources["SurfacePrimaryBrush"] = new SolidColorBrush(surfaceColor);
            Application.Current.Resources["SurfaceCardBrush"] = new SolidColorBrush(cardColor);
        }

        double radius = Math.Clamp(settings.Theme.CornerRadius, 8, 22);
        IslandBorder.CornerRadius = GetCornerRadius(radius);
        IslandBorder.Opacity = Math.Clamp(settings.Theme.Opacity, 0.7, 1.0);

        if (_isExpanded)
        {
            AnimateDimensions(ExpandedWidth, ExpandedHeight);
        }
        else
        {
            var (w, h) = GetCurrentCompactSize();
            AnimateDimensions(w, h);
        }
    }

    private void UpdateCompactView()
    {
        if (_isExpanded) return;
        var (targetW, targetH) = GetCurrentCompactSize();
        AnimateDimensions(targetW, targetH);
    }

    private void AnimateDimensions(double targetW, double targetH, Action? onCompleted = null)
    {
        _isAnimating = true;
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

        var wAnim = new DoubleAnimation(targetW, AnimDuration) { EasingFunction = easing };
        var hAnim = new DoubleAnimation(targetH, AnimDuration) { EasingFunction = easing };
        var leftAnim = new DoubleAnimation(DockLeft(targetW), AnimDuration) { EasingFunction = easing };
        var topAnim = new DoubleAnimation(DockTop(targetH), AnimDuration) { EasingFunction = easing };

        hAnim.Completed += (_, _) =>
        {
            _isAnimating = false;
            onCompleted?.Invoke();
        };

        BeginAnimation(WidthProperty, wAnim);
        BeginAnimation(HeightProperty, hAnim);
        BeginAnimation(LeftProperty, leftAnim);
        BeginAnimation(TopProperty, topAnim);
    }

    // ── Expand / Collapse ───────────────────────────────────
    private void OnIslandClick(object sender, MouseButtonEventArgs e)
    {
        if (_isAnimating) return;

        if (!_isExpanded && e.ChangedButton == MouseButton.Right)
        {
            _viewModel.CycleCompactMode();
            return;
        }

        if (!_isExpanded && _viewModel.CompactMode == CompactMode.Normal)
        {
            ExpandToHome();
        }
    }

    private void OnAiLogoClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (_isAnimating) return;
        if (!_isExpanded)
        {
            ExpandToHome();
        }
    }

    private void OnRequestCompactDock(CompactMode mode)
    {
        if (_isAnimating) return;
        _viewModel.CompactMode = mode;
        if (_isExpanded)
        {
            CollapseToCompact();
        }
        else
        {
            UpdateCompactView();
        }
    }

    private void ExpandToHome()
    {
        if (_isExpanded) return;
        _isExpanded = true;
        _viewModel.NavigateToHome();

        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(100)) { EasingFunction = easing };
        var fadeIn = new DoubleAnimation(1, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = easing,
            BeginTime = TimeSpan.FromMilliseconds(100)
        };

        CompactView.BeginAnimation(OpacityProperty, fadeOut);
        CompactView.IsHitTestVisible = false;
        ExpandedView.Visibility = Visibility.Visible;
        ExpandedView.BeginAnimation(OpacityProperty, fadeIn);
        ExpandedView.IsHitTestVisible = true;

        var r = Math.Clamp(_viewModel.SettingsVM.CurrentSettings.Theme.CornerRadius, 12, 20);
        IslandBorder.CornerRadius = GetCornerRadius(r);

        AnimateDimensions(ExpandedWidth, ExpandedHeight);
    }

    private void CollapseToCompact()
    {
        if (!_isExpanded) return;
        _isExpanded = false;

        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(100)) { EasingFunction = easing };
        var fadeIn = new DoubleAnimation(1, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = easing,
            BeginTime = TimeSpan.FromMilliseconds(100)
        };

        ExpandedView.BeginAnimation(OpacityProperty, fadeOut);
        ExpandedView.IsHitTestVisible = false;
        CompactView.Visibility = Visibility.Visible;
        CompactView.BeginAnimation(OpacityProperty, fadeIn);
        CompactView.IsHitTestVisible = true;

        var r = Math.Clamp(_viewModel.SettingsVM.CurrentSettings.Theme.CornerRadius, 8, 18);
        IslandBorder.CornerRadius = GetCornerRadius(r);

        var (targetW, targetH) = GetCurrentCompactSize();
        AnimateDimensions(targetW, targetH, () =>
        {
            if (!_isExpanded)
                ExpandedView.Visibility = Visibility.Collapsed;
        });
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (_isExpanded && !_isAnimating)
        {
            _viewModel.NavigateToHome();
            CollapseToCompact();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        RemoveClipboardFormatListener(_hwnd);
        _viewModel.Dispose();
        base.OnClosed(e);
    }
}
