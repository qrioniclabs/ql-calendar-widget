using Qrionic.CalendarWidget.App.Theming;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Qrionic.CalendarWidget.App.Interop;
using Qrionic.CalendarWidget.App.Services;
using Qrionic.CalendarWidget.App.ViewModels;
using Qrionic.CalendarWidget.Core.Input;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Settings;
using Windows.Graphics;

namespace Qrionic.CalendarWidget.App.Views;

/// <summary>Settings: calendars, appearance, general options and about. Changes apply live.</summary>
public sealed partial class SettingsWindow : Window
{
    private readonly Localizer _loc;
    private readonly SettingsService _settings;

    internal SettingsWindow(SettingsViewModel viewModel, SettingsService settings, Localizer loc, string? initialPage)
    {
        ViewModel = viewModel;
        _settings = settings;
        _loc = loc;
        InitializeComponent();

        AppWindow.Title = $"{loc["Settings_Title"]} – {AppInfo.ProductName}";
        TitleText.Text = AppWindow.Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        if (File.Exists(AppInfo.IconPath))
        {
            AppWindow.SetIcon(AppInfo.IconPath);
        }

        SystemBackdrop = MicaController.IsSupported() ? new MicaBackdrop() : new DesktopAcrylicBackdrop();
        SizeAndCenter();
        ApplySettings();

        var page = initialPage ?? "calendars";
        Nav.SelectedItem = Nav.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(i => (string)i.Tag == page) ?? Nav.MenuItems[0];
        AppTheme.SystemThemeChanged += OnSystemThemeChanged;
        AppWindow.Closing += OnClosing;
        Closed += (_, _) =>
        {
            AppTheme.SystemThemeChanged -= OnSystemThemeChanged;
            ViewModel.Dispose();
        };
    }

    public SettingsViewModel ViewModel { get; }

    private void OnHotkeyRecorderClick(object sender, RoutedEventArgs e) => ViewModel.StartHotkeyRecording();

    private void OnHotkeyRecorderLostFocus(object sender, RoutedEventArgs e) => ViewModel.StopHotkeyRecording();

    private void OnHotkeyRecorderPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!ViewModel.IsRecordingHotkey)
        {
            return;
        }

        e.Handled = true;
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            ViewModel.StopHotkeyRecording();
            return;
        }

        var key = (int)e.Key;
        if (Hotkey.IsModifierKey(key))
        {
            return; // Wait for the actual key.
        }

        var modifiers = HotkeyModifiers.None;
        if (IsDown(Windows.System.VirtualKey.Control))
        {
            modifiers |= HotkeyModifiers.Control;
        }

        if (IsDown(Windows.System.VirtualKey.Menu))
        {
            modifiers |= HotkeyModifiers.Alt;
        }

        if (IsDown(Windows.System.VirtualKey.Shift))
        {
            modifiers |= HotkeyModifiers.Shift;
        }

        if (IsDown(Windows.System.VirtualKey.LeftWindows) || IsDown(Windows.System.VirtualKey.RightWindows))
        {
            modifiers |= HotkeyModifiers.Win;
        }

        ViewModel.RecordHotkey(new Hotkey(modifiers, key));
    }

    private static bool IsDown(Windows.System.VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    /// <summary>Raised when the user asks to see the widget (it normally sits behind all windows).</summary>
    internal event EventHandler? ShowWidgetRequested;

    /// <summary>Tag of the visible page; used to restore it after a language switch.</summary>
    internal string CurrentPage => (Nav.SelectedItem as NavigationViewItem)?.Tag as string ?? "calendars";

    internal void ApplySettings()
    {
        Root.RequestedTheme = AppTheme.Resolve(_settings.Current.Theme);
    }

    private void OnSystemThemeChanged(object? sender, EventArgs e) => ApplySettings();

    internal void BringToFront()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
        Win32.SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
    }

    internal void ShowPage(string page)
    {
        Nav.SelectedItem = Nav.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(i => (string)i.Tag == page) ?? Nav.SelectedItem;
    }

    private void SizeAndCenter()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var scale = Math.Max(1, Win32.GetDpiForWindow(hwnd)) / 96d;
        var work = DisplayArea.Primary.WorkArea;
        var width = (int)Math.Min(880 * scale, work.Width * 0.9);
        var height = (int)Math.Min(660 * scale, work.Height * 0.9);
        AppWindow.MoveAndResize(new RectInt32(work.X + (work.Width - width) / 2, work.Y + (work.Height - height) / 2, width, height));
    }

    private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var tag = (args.SelectedItem as NavigationViewItem)?.Tag as string;
        CalendarsPage.Visibility = tag == "calendars" ? Visibility.Visible : Visibility.Collapsed;
        AppearancePage.Visibility = tag == "appearance" ? Visibility.Visible : Visibility.Collapsed;
        RemindersPage.Visibility = tag == "reminders" ? Visibility.Visible : Visibility.Collapsed;
        AiPage.Visibility = tag == "ai" ? Visibility.Visible : Visibility.Collapsed;
        GeneralPage.Visibility = tag == "general" ? Visibility.Visible : Visibility.Collapsed;
        if (tag == "reminders")
        {
            ViewModel.RefreshNotificationState();
        }
        AboutPage.Visibility = tag == "about" ? Visibility.Visible : Visibility.Collapsed;
    }

    // The key goes straight into the encrypted settings and out of the UI.
    private void OnAiKeyLostFocus(object sender, RoutedEventArgs e) => CommitAiKey();

    private void CommitAiKey()
    {
        ViewModel.SaveAiKey(AiKeyBox.Password);
        AiKeyBox.Password = string.Empty;
    }

    // Text boxes commit when they lose focus, which closing the window does not trigger.
    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        ViewModel.AiEndpoint = AiEndpointBox.Text;
        ViewModel.AiModel = AiModelBox.Text;
        CommitAiKey();
    }

    private async void OnAddSource(object sender, RoutedEventArgs e)
    {
        var dialog = new SourceDialog(ViewModel, _loc, existing: null, defaultColor: ViewModel.NextFreeColor())
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = Root.ActualTheme,
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            var wasFirst = ViewModel.HasNoSources;
            ViewModel.SaveSource(null, dialog.ResultName, dialog.ResultColor, dialog.ResultUrl);
            AddedInfo.IsOpen = true;
            if (wasFirst)
            {
                // First calendar: show where the agenda lives right away.
                ShowWidgetRequested?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private void OnShowWidget(object sender, RoutedEventArgs e) => ShowWidgetRequested?.Invoke(this, EventArgs.Empty);

    private async void OnEditSource(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not Guid id || _settings.Current.Sources.FirstOrDefault(s => s.Id == id) is not { } source)
        {
            return;
        }

        var dialog = new SourceDialog(ViewModel, _loc, source, source.Color)
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = Root.ActualTheme,
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            ViewModel.SaveSource(id, dialog.ResultName, dialog.ResultColor, dialog.ResultUrl);
        }
    }

    private async void OnRemoveSource(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not Guid id || _settings.Current.Sources.FirstOrDefault(s => s.Id == id) is not { } source)
        {
            return;
        }

        var confirm = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = Root.ActualTheme,
            Title = _loc.Format("Calendars_RemoveConfirm", source.Name),
            PrimaryButtonText = _loc["Calendars_Remove"],
            CloseButtonText = _loc["Common_Cancel"],
            DefaultButton = ContentDialogButton.Close,
        };

        if (await confirm.ShowAsync() == ContentDialogResult.Primary)
        {
            ViewModel.RemoveSource(id);
        }
    }

    private void OnOpenLogs(object sender, RoutedEventArgs e) => AppInfo.OpenInExplorer(AppInfo.LogDirectory);

    private void OnOpenData(object sender, RoutedEventArgs e) => AppInfo.OpenInExplorer(_settings.SettingsDirectory);

    private void OnOpenNotices(object sender, RoutedEventArgs e)
    {
        var path = Path.Combine(AppInfo.AppDirectory, "THIRD-PARTY-NOTICES.md");
        if (File.Exists(path))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe") { ArgumentList = { path } });
        }
    }
}
