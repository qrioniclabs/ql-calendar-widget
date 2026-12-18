using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Qrionic.CalendarWidget.App.ViewModels;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Security;
using Qrionic.CalendarWidget.Core.Settings;

namespace Qrionic.CalendarWidget.App.Views;

/// <summary>
/// Add / edit a calendar. The stored address is never shown again (it is a secret); when editing,
/// an empty address field keeps the existing one.
/// </summary>
public sealed partial class SourceDialog : ContentDialog
{
    private readonly SettingsViewModel _viewModel;
    private readonly Localizer _loc;
    private readonly bool _isEdit;
    private CancellationTokenSource? _testCts;

    internal SourceDialog(SettingsViewModel viewModel, Localizer loc, CalendarSourceSettings? existing, string defaultColor)
    {
        _viewModel = viewModel;
        _loc = loc;
        _isEdit = existing is not null;
        InitializeComponent();

        Title = loc[_isEdit ? "Source_DialogEditTitle" : "Source_DialogAddTitle"];
        PrimaryButtonText = loc["Common_Save"];
        CloseButtonText = loc["Common_Cancel"];
        NameBox.Header = loc["Source_Name"];
        NameBox.PlaceholderText = loc["Source_NamePlaceholder"];
        NameBox.Text = existing?.Name ?? string.Empty;
        UrlBox.Header = loc["Source_Url"];
        UrlBox.PlaceholderText = "https://calendar.google.com/calendar/ical/…/basic.ics";
        ColorLabel.Text = loc["Source_Color"];
        TestButton.Content = loc["Source_Test"];
        if (_isEdit)
        {
            UrlHint.Text = loc["Source_UrlKeep"];
            UrlHint.Visibility = Visibility.Visible;
        }

        foreach (var hex in Palette.Default)
        {
            var swatch = new Ellipse
            {
                Width = 26,
                Height = 26,
                Fill = new SolidColorBrush(EventItemViewModel.ToColor(hex)),
                Tag = hex,
            };
            ToolTipService.SetToolTip(swatch, hex);
            ColorGrid.Items.Add(swatch);
        }

        var selected = ColorGrid.Items.OfType<Ellipse>().FirstOrDefault(e => string.Equals((string)e.Tag, defaultColor, StringComparison.OrdinalIgnoreCase));
        ColorGrid.SelectedItem = selected ?? ColorGrid.Items[0];
        ResultColor = defaultColor;
        Closed += (_, _) =>
        {
            _testCts?.Cancel();
            _testCts?.Dispose();
            _testCts = null;
        };
    }

    public string ResultName { get; private set; } = string.Empty;

    public string ResultColor { get; private set; }

    /// <summary>The new address, or <c>null</c> to keep the existing one.</summary>
    public Uri? ResultUrl { get; private set; }

    private void OnUrlChanged(object sender, RoutedEventArgs e)
    {
        UrlError.Visibility = Visibility.Collapsed;
        TestResult.IsOpen = false;
    }

    private UrlValidationResult? ValidateUrl(bool allowEmptyForEdit)
    {
        if (allowEmptyForEdit && _isEdit && string.IsNullOrWhiteSpace(UrlBox.Password))
        {
            return null;
        }

        var result = IcsUrlValidator.Validate(UrlBox.Password);
        if (!result.IsValid)
        {
            UrlError.Text = _loc["UrlError_" + result.Error];
            UrlError.Visibility = Visibility.Visible;
        }

        return result;
    }

    private async void OnTestClick(object sender, RoutedEventArgs e)
    {
        var validation = ValidateUrl(allowEmptyForEdit: false);
        if (validation is not { IsValid: true, Url: { } url })
        {
            return;
        }

        _testCts?.Cancel();
        _testCts?.Dispose();
        _testCts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        TestButton.IsEnabled = false;
        TestRing.IsActive = true;
        TestResult.IsOpen = false;
        try
        {
            var result = await _viewModel.Sync.TestConnectionAsync(url, _testCts.Token);
            if (result.Success)
            {
                TestResult.Severity = InfoBarSeverity.Success;
                TestResult.Message = result.CalendarName is { } name
                    ? _loc.Format("Source_TestOk", name, result.EventCount)
                    : _loc.Format("Source_TestOkNoName", result.EventCount);
                if (string.IsNullOrWhiteSpace(NameBox.Text) && result.CalendarName is { } calendarName)
                {
                    NameBox.Text = calendarName;
                }
            }
            else
            {
                TestResult.Severity = InfoBarSeverity.Error;
                TestResult.Message = _loc["SyncError_" + result.Error];
            }

            TestResult.IsOpen = true;
        }
        catch (OperationCanceledException)
        {
            // Dialog closed or timed out.
        }
        finally
        {
            TestButton.IsEnabled = true;
            TestRing.IsActive = false;
        }
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var validation = ValidateUrl(allowEmptyForEdit: true);
        if (validation is { IsValid: false })
        {
            args.Cancel = true;
            return;
        }

        ResultUrl = validation?.Url;
        var name = NameBox.Text.Trim();
        ResultName = name.Length > 0 ? name : _loc["Source_DefaultName"];
        ResultColor = (ColorGrid.SelectedItem as FrameworkElement)?.Tag as string ?? ResultColor;
    }
}
