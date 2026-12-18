using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Qrionic.CalendarWidget.App.ViewModels;

namespace Qrionic.CalendarWidget.App.Views;

/// <summary>Picks the row template: timed event, all-day event or the "now" marker.</summary>
public sealed partial class AgendaItemTemplateSelector : DataTemplateSelector
{
    public DataTemplate? TimedTemplate { get; set; }

    public DataTemplate? AllDayTemplate { get; set; }

    public DataTemplate? NowTemplate { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item) => item switch
    {
        NowMarkerViewModel => NowTemplate,
        EventItemViewModel { IsAllDay: true } => AllDayTemplate,
        _ => TimedTemplate,
    };

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}
