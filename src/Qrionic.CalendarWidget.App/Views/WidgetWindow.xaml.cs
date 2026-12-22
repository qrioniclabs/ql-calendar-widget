using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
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
/// The desktop widget: borderless, acrylic, pinned to the desktop layer, movable via the toolbar
/// and the day headers, and resizable at its edges unless locked.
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
    private UIElement? _dragElement;
    private bool _keepToolbarVisible;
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
        AppTheme.SystemThemeChanged += OnSystemThemeChanged;

        _pinner = new DesktopPinner(_hwnd);
        Closed += (_, _) =>
        {
            AppTheme.SystemThemeChanged -= OnSystemThemeChanged;
            _pinner.Dispose();
        };
    }

    public WidgetViewModel ViewModel { get; }

    /// <summary>Applies all settings that affect the window itself.</summary>
    internal void ApplySettings()
    {
        var s = _settings.Current;
        Root.RequestedTheme = AppTheme.Resolve(s.Theme);

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = !s.Locked;
        }

        ApplyGlass();
    }

    // Windows switched light/dark (or the accent colour): re-resolve the theme and the glass.
    private void OnSystemThemeChanged(object? sender, EventArgs e) => ApplySettings();

    /// <summary>Shows the widget above other windows until the user clicks elsewhere.</summary>
    internal void ShowTemporarily() => _pinner.RaiseTemporarily();

    /// <summary>The window handle, for Win32 services that need one (global shortcut).</summary>
    internal nint Handle => _hwnd;

    /// <summary>Global shortcut: brings the widget to the front, or sends it back if it is already there.</summary>
    internal void ToggleFromShortcut()
    {
        if (_pinner.IsShownTemporarily && Win32.GetForegroundWindow() == _hwnd)
        {
            _pinner.ReturnToDesktop();
            return;
        }

        _pinner.RaiseTemporarily();

        // Keyboard focus in the agenda: arrow keys scroll, Esc sends the widget back.
        AgendaScroller.Focus(FocusState.Programmatic);
    }

    private void OnRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape && _pinner.IsShownTemporarily)
        {
            e.Handled = true;
            _pinner.ReturnToDesktop();
        }
    }

    /// <summary>Asks briefly whether to quit. Shown in the widget, which is raised for it.</summary>
    internal async Task<bool> ConfirmExitAsync()
    {
        ShowTemporarily();
        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = Root.ActualTheme,
            Title = _loc["Exit_ConfirmTitle"],
            PrimaryButtonText = _loc["Tray_Exit"],
            CloseButtonText = _loc["Common_Cancel"],
            DefaultButton = ContentDialogButton.Primary,
        };

        try
        {
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        catch (InvalidOperationException)
        {
            // Another dialog is already open in this window.
            return false;
        }
    }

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

    /// <summary>Screenshot aid (<c>--raise</c>): keeps the hover toolbar visible.</summary>
    internal bool KeepToolbarVisible
    {
        get => _keepToolbarVisible;
        set
        {
            _keepToolbarVisible = value;
            Toolbar.Opacity = value ? 1 : 0;
        }
    }

    private void OnRootPointerEntered(object sender, PointerRoutedEventArgs e) => Toolbar.Opacity = 1;

    private void OnRootPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (!ViewModel.NeedsSetup && !_keepToolbarVisible)
        {
            Toolbar.Opacity = 0;
        }
    }

    // --- Dragging via toolbar and day headers (physical pixels, DPI-independent) ---

    private void OnDragPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not UIElement element || _settings.Current.Locked
            || e.Pointer.PointerDeviceType is not (PointerDeviceType.Mouse or PointerDeviceType.Pen or PointerDeviceType.Touch))
        {
            return;
        }

        var point = e.GetCurrentPoint(element);
        if (!point.Properties.IsLeftButtonPressed || e.OriginalSource is DependencyObject source && IsInsideButton(source))
        {
            return;
        }

        if (Win32.GetCursorPos(out _dragStartCursor))
        {
            _dragStartWindow = AppWindow.Position;
            _dragging = element.CapturePointer(e.Pointer);
            _dragElement = _dragging ? element : null;
            e.Handled = _dragging;
        }
    }

    private void OnDragPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_dragging && ReferenceEquals(sender, _dragElement) && Win32.GetCursorPos(out var cursor))
        {
            AppWindow.Move(new PointInt32(
                _dragStartWindow.X + cursor.X - _dragStartCursor.X,
                _dragStartWindow.Y + cursor.Y - _dragStartCursor.Y));
        }
    }

    private void OnDragPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_dragging && ReferenceEquals(sender, _dragElement))
        {
            _dragging = false;
            _dragElement?.ReleasePointerCapture(e.Pointer);
            _dragElement = null;
            _placementDebounce.Restart();
        }
    }

    private void OnDragPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (ReferenceEquals(sender, _dragElement))
        {
            _dragging = false;
            _dragElement = null;
        }
    }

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
        if (sender is not FrameworkElement { DataContext: EventItemViewModel item } element
            || e.OriginalSource is DependencyObject source && IsInsideButton(source))
        {
            return;
        }

        ShowDetails(item, element);
        e.Handled = true;
    }

    private void OnEventRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: EventItemViewModel item } element)
        {
            return;
        }

        var menu = new MenuFlyout();
        if (item.WebLink is { } webLink)
        {
            menu.Items.Add(MenuItem(_loc["Menu_OpenInGoogle"], "\uE774", () => AppInfo.TryOpenWebLink(webLink)));
        }

        if (item.Url is { } url)
        {
            menu.Items.Add(MenuItem($"{_loc["Details_OpenLink"]} ({url.IdnHost})", "\uE71B", () => AppInfo.TryOpenWebLink(url)));
        }

        if (menu.Items.Count > 0)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
        }

        menu.Items.Add(MenuItem(_loc["Menu_Copy"], "\uE8C8", () =>
        {
            var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
            package.SetText(item.ToClipboardText());
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
        }));
        menu.Items.Add(MenuItem(_loc["Menu_Details"], "\uE946", () => ShowDetails(item, element)));

        menu.ShowAt(element, e.GetPosition(element));
        e.Handled = true;
    }

    private void OnToolbarRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement element)
        {
            return;
        }

        var locked = _settings.Current.Locked;
        var menu = new MenuFlyout();
        menu.Items.Add(MenuItem(_loc["Tray_Refresh"], "\uE72C", () => ViewModel.RefreshCommand.Execute(null)));
        menu.Items.Add(MenuItem(_loc[locked ? "Toolbar_Unlock" : "Toolbar_Lock"], locked ? "\uE785" : "\uE72E", () => ViewModel.ToggleLockCommand.Execute(null)));
        menu.Items.Add(MenuItem(_loc["Tray_Settings"], "\uE713", () => ViewModel.OpenSettingsCommand.Execute(null)));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(MenuItem(_loc["Tray_Exit"], "\uE7E8", () => ViewModel.ExitCommand.Execute(null)));
        menu.ShowAt(element, e.GetPosition(element));
        e.Handled = true;
    }

    // Very light hover feedback on appointment cards.
    private void OnCardPointerEntered(object sender, PointerRoutedEventArgs e) => SetHover(sender, 1);

    private void OnCardPointerExited(object sender, PointerRoutedEventArgs e) => SetHover(sender, 0);

    private static void SetHover(object sender, double opacity)
    {
        if (sender is not Panel panel)
        {
            return;
        }

        foreach (var child in panel.Children)
        {
            if (child is FrameworkElement { Tag: "hover" or "edit" } element)
            {
                element.Opacity = opacity;
            }
        }
    }

    // The day "+" appears while the pointer is anywhere over that day.
    private void OnDayPointerEntered(object sender, PointerRoutedEventArgs e) => SetDayAddOpacity(sender, 1);

    private void OnDayPointerExited(object sender, PointerRoutedEventArgs e) => SetDayAddOpacity(sender, 0);

    private static void SetDayAddOpacity(object sender, double opacity)
    {
        if (sender is DependencyObject root && FindTagged(root, "dayadd", depth: 5) is { } button)
        {
            button.Opacity = opacity;
        }
    }

    private static FrameworkElement? FindTagged(DependencyObject parent, string tag, int depth)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is FrameworkElement element && tag.Equals(element.Tag))
            {
                return element;
            }

            if (depth > 0 && child is not ItemsControl && FindTagged(child, tag, depth - 1) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private void OnDayAddClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: DayViewModel day })
        {
            ViewModel.NewEventOn(day.Date);
        }
    }

    private void OnEditClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: EventItemViewModel { WebLink: { } link } })
        {
            AppInfo.TryOpenWebLink(link);
        }
    }

    private static MenuFlyoutItem MenuItem(string text, string glyph, Action action)
    {
        var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
        item.Click += (_, _) => action();
        return item;
    }

    private void ShowDetails(EventItemViewModel item, FrameworkElement anchor) =>
        new Flyout { Content = BuildDetails(item), Placement = FlyoutPlacementMode.Bottom }.ShowAt(anchor);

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

        if (item.WebLink is { } webLink)
        {
            var google = new HyperlinkButton { Content = _loc["Menu_OpenInGoogle"], Padding = new Thickness(0) };
            google.Click += (_, _) => AppInfo.TryOpenWebLink(webLink);
            panel.Children.Add(google);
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

    // --- AI prompt (UI only; the assistant itself is not implemented yet) ---

    private void OnAiFlyoutOpening(object sender, object e)
    {
        AiTitle.Text = _loc["Ai_Title"];
        AiPrompt.PlaceholderText = _loc["Ai_Placeholder"];
        ToolTipService.SetToolTip(AiSend, _loc["Ai_Send"]);
        AutomationProperties.SetName(AiSend, _loc["Ai_Send"]);
        AutomationProperties.SetName(AiPrompt, _loc["Ai_Title"]);
        AiNotice.Visibility = Visibility.Collapsed;
        AiPrompt.Text = string.Empty;
    }

    private void OnAiPromptKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            OnAiSend(sender, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void OnAiSend(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(AiPrompt.Text))
        {
            return;
        }

        AiNotice.Text = _loc["Ai_ComingSoon"];
        AiNotice.Visibility = Visibility.Visible;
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
