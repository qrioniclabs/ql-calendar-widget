using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Qrionic.CalendarWidget.App.Interop;
using Qrionic.CalendarWidget.App.Services;
using Qrionic.CalendarWidget.App.Theming;
using Qrionic.CalendarWidget.App.ViewModels;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Settings;
using Windows.Graphics;
using Windows.UI;

namespace Qrionic.CalendarWidget.App.Views;

/// <summary>
/// The desktop widget: borderless, acrylic, pinned to the desktop layer, movable via its header
/// and resizable at its edges unless locked.
/// </summary>
public sealed partial class WidgetWindow : Window
{
    private const int DefaultWidthDip = 360;
    private const int DefaultHeightDip = 560;

    private readonly SettingsService _settings;
    private readonly Localizer _loc;
    private readonly nint _hwnd;
    private readonly GlassBackdrop? _backdrop;
    private readonly DesktopPinner _pinner;
    private readonly DispatcherTimerLike _placementDebounce;

    private bool _dragging;
    private Win32.POINT _dragStartCursor;
    private PointInt32 _dragStartWindow;
    private bool _allowClose;

    internal WidgetWindow(WidgetViewModel viewModel, SettingsService settings, Localizer loc)
    {
        ViewModel = viewModel;
        _settings = settings;
        _loc = loc;
        InitializeComponent();

        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var appWindow = AppWindow;
        appWindow.Title = AppInfo.ProductName;
        appWindow.IsShownInSwitchers = false; // no taskbar button, not in Alt+Tab
        if (File.Exists(AppInfo.IconPath))
        {
            appWindow.SetIcon(AppInfo.IconPath);
        }

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = false;
        }

        if (GlassBackdrop.IsSupported)
        {
            _backdrop = new GlassBackdrop();
            SystemBackdrop = _backdrop;
        }

        RoundCorners();
        RestorePlacement();

        _placementDebounce = new DispatcherTimerLike(DispatcherQueue, TimeSpan.FromMilliseconds(600), SavePlacement);
        appWindow.Changed += OnAppWindowChanged;
        appWindow.Closing += OnAppWindowClosing;
        Root.ActualThemeChanged += (_, _) => ApplyGlass();

        _pinner = new DesktopPinner(_hwnd);
        Closed += (_, _) => _pinner.Dispose();
    }

    public WidgetViewModel ViewModel { get; }

    /// <summary>Applies all settings that affect the window itself.</summary>
    internal void ApplySettings()
    {
        var s = _settings.Current;
        Root.RequestedTheme = s.Theme switch
        {
            ThemeMode.Light => ElementTheme.Light,
            ThemeMode.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = !s.Locked;
        }

        ApplyGlass();
    }

    /// <summary>Shows the widget above other windows until the user clicks elsewhere.</summary>
    internal void ShowTemporarily() => _pinner.RaiseTemporarily();

    /// <summary>Allows the next close (app exit). Normal closes are cancelled: the widget lives in the tray.</summary>
    internal void CloseForExit()
    {
        _allowClose = true;
        _placementDebounce.Flush();
        Close();
    }

    private void ApplyGlass()
    {
        var isDark = Root.ActualTheme == ElementTheme.Dark;
        if (_backdrop is null)
        {
            Root.Background = new SolidColorBrush(LookupColor("Widget.AcrylicFallbackColor", isDark ? Colors.Black : Colors.White));
            return;
        }

        Root.Background = new SolidColorBrush(Colors.Transparent);
        var tint = LookupColor("Widget.AcrylicTintColor", isDark ? Color.FromArgb(255, 27, 28, 34) : Color.FromArgb(255, 244, 245, 248));
        var fallback = LookupColor("Widget.AcrylicFallbackColor", tint);
        _backdrop.Apply(GlassParameters.Create(isDark, tint, fallback, _settings.Current.GlassOpacity));
    }

    private Color LookupColor(string key, Color fallback)
    {
        // Theme dictionaries are resolved for the element's actual theme.
        var themeKey = Root.ActualTheme == ElementTheme.Dark ? "Dark" : "Light";
        foreach (var dictionary in Application.Current.Resources.MergedDictionaries)
        {
            if (dictionary.ThemeDictionaries.TryGetValue(themeKey, out var themed)
                && themed is ResourceDictionary rd && rd.TryGetValue(key, out var value) && value is Color color)
            {
                return color;
            }
        }

        return fallback;
    }

    private unsafe void RoundCorners()
    {
        var preference = Win32.DWMWCP_ROUND;
        _ = Win32.DwmSetWindowAttribute(_hwnd, Win32.DWMWA_WINDOW_CORNER_PREFERENCE, &preference, sizeof(uint));
    }

    private void RestorePlacement()
    {
        var saved = _settings.Current.Window;
        if (saved is not null)
        {
            var rect = new RectInt32(saved.X, saved.Y, saved.Width, saved.Height);
            if (DisplayArea.GetFromRect(rect, DisplayAreaFallback.None) is not null)
            {
                AppWindow.MoveAndResize(rect);
                return;
            }
        }

        // Default: top-right corner of the primary work area.
        var scale = Win32.GetDpiForWindow(_hwnd) / 96d;
        if (scale <= 0)
        {
            scale = 1;
        }

        var work = DisplayArea.Primary.WorkArea;
        var width = (int)(DefaultWidthDip * scale);
        var height = (int)Math.Min(DefaultHeightDip * scale, work.Height - 48 * scale);
        var margin = (int)(24 * scale);
        AppWindow.MoveAndResize(new RectInt32(work.X + work.Width - width - margin, work.Y + margin, width, height));
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidPositionChange || args.DidSizeChange)
        {
            _placementDebounce.Restart();
        }
    }

    private void SavePlacement()
    {
        var p = AppWindow.Position;
        var s = AppWindow.Size;
        if (s.Width > 0 && s.Height > 0)
        {
            _settings.UpdatePlacement(new WindowPlacement { X = p.X, Y = p.Y, Width = s.Width, Height = s.Height });
        }
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        // Alt+F4 on the widget must not silently end the app; exit is available in the tray.
        if (!_allowClose)
        {
            args.Cancel = true;
        }
    }

    private void OnRootPointerEntered(object sender, PointerRoutedEventArgs e) => Toolbar.Opacity = 1;

    private void OnRootPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (!ViewModel.NeedsSetup)
        {
            Toolbar.Opacity = 0;
        }
    }

    // --- Dragging via the header (physical pixels, DPI-independent) ---

    private void OnHeaderPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_settings.Current.Locked || e.Pointer.PointerDeviceType != PointerDeviceType.Mouse && e.Pointer.PointerDeviceType != PointerDeviceType.Pen
            && e.Pointer.PointerDeviceType != PointerDeviceType.Touch)
        {
            return;
        }

        var point = e.GetCurrentPoint(HeaderBar);
        if (!point.Properties.IsLeftButtonPressed || e.OriginalSource is DependencyObject source && IsInsideButton(source))
        {
            return;
        }

        if (Win32.GetCursorPos(out _dragStartCursor))
        {
            _dragStartWindow = AppWindow.Position;
            _dragging = HeaderBar.CapturePointer(e.Pointer);
        }
    }

    private void OnHeaderPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_dragging && Win32.GetCursorPos(out var cursor))
        {
            AppWindow.Move(new PointInt32(
                _dragStartWindow.X + cursor.X - _dragStartCursor.X,
                _dragStartWindow.Y + cursor.Y - _dragStartCursor.Y));
        }
    }

    private void OnHeaderPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_dragging)
        {
            _dragging = false;
            HeaderBar.ReleasePointerCapture(e.Pointer);
            _placementDebounce.Restart();
        }
    }

    private void OnHeaderPointerCaptureLost(object sender, PointerRoutedEventArgs e) => _dragging = false;

    private static bool IsInsideButton(DependencyObject element)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is ButtonBase)
            {
                return true;
            }
        }

        return false;
    }

    // --- Event details ---

    private void OnEventTapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: EventItemViewModel item } element)
        {
            return;
        }

        var flyout = new Flyout
        {
            Content = BuildDetails(item),
            Placement = FlyoutPlacementMode.Bottom,
        };
        flyout.ShowAt(element);
        e.Handled = true;
    }

    private StackPanel BuildDetails(EventItemViewModel item)
    {
        var panel = new StackPanel { Spacing = 8, MaxWidth = 300 };
        panel.Children.Add(new TextBlock
        {
            Text = item.Title,
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.WrapWholeWords,
            IsTextSelectionEnabled = true,
        });
        panel.Children.Add(DetailRow("\uE823", item.DetailWhen));
        if (item.Location is { } location)
        {
            panel.Children.Add(DetailRow("\uE707", location, selectable: true));
        }

        var calendarRow = DetailRow("\uE787", string.IsNullOrEmpty(item.CalendarName) ? _loc["Details_Calendar"] : item.CalendarName);
        ((FontIcon)calendarRow.Children[0]).Foreground = item.ColorBrush;
        panel.Children.Add(calendarRow);

        if (item.Description is { } description)
        {
            panel.Children.Add(new ScrollViewer
            {
                MaxHeight = 180,
                Content = new TextBlock
                {
                    Text = description,
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true,
                    Opacity = 0.85,
                },
            });
        }

        if (item.Url is { } url)
        {
            // Show the target host so links from shared invitations cannot hide where they lead.
            var button = new HyperlinkButton { Content = $"{_loc["Details_OpenLink"]} ({url.IdnHost})", Padding = new Thickness(0) };
            ToolTipService.SetToolTip(button, url.GetLeftPart(UriPartial.Path));
            button.Click += (_, _) => AppInfo.TryOpenWebLink(url);
            panel.Children.Add(button);
        }

        return panel;
    }

    private static StackPanel DetailRow(string glyph, string text, bool selectable = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 13, Opacity = 0.75, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) });
        row.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 270, IsTextSelectionEnabled = selectable });
        return row;
    }
}

/// <summary>Small restartable one-shot timer on the UI dispatcher.</summary>
internal sealed class DispatcherTimerLike
{
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _timer;
    private readonly Action _action;
    private bool _pending;

    public DispatcherTimerLike(Microsoft.UI.Dispatching.DispatcherQueue dispatcher, TimeSpan delay, Action action)
    {
        _action = action;
        _timer = dispatcher.CreateTimer();
        _timer.Interval = delay;
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => Flush();
    }

    public void Restart()
    {
        _pending = true;
        _timer.Stop();
        _timer.Start();
    }

    public void Flush()
    {
        _timer.Stop();
        if (_pending)
        {
            _pending = false;
            _action();
        }
    }
}
