namespace Qrionic.CalendarWidget.Core.Settings;

/// <summary>
/// Features that are visible in the settings but not finished. The UI shows them greyed out until
/// the flag here is switched on.
/// </summary>
public static class PlannedFeatures
{
    /// <summary>The AI assistant sends requests and creates drafts. Until then its settings are locked.</summary>
    public static bool AiAssistantReady => false;
}
