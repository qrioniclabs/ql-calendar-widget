using Microsoft.UI.Xaml.Markup;

namespace Qrionic.CalendarWidget.App.Services;

/// <summary>
/// XAML markup extension for static UI strings: <c>Text="{svc:Loc Key=Nav_About}"</c>.
/// Values are resolved when the view is created; views are recreated after a language switch.
/// </summary>
[MarkupExtensionReturnType(ReturnType = typeof(string))]
public sealed partial class Loc : MarkupExtension
{
    public string Key { get; set; } = string.Empty;

    protected override object ProvideValue() => App.Current.Localizer[Key];
}
