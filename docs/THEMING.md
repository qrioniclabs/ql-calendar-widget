# Theming

All visual decisions of the widget are **tokens** in
`src/Qrionic.CalendarWidget.App/Themes/Default.xaml`. Views never use literal colours, sizes or
radii. They reference a `Widget.*` resource, so a new look is a new token dictionary rather
than a code change.

## Token reference

| Token | Type | Purpose |
| --- | --- | --- |
| `Widget.AcrylicTintColor` / `Widget.AcrylicFallbackColor` | Color | Glass tint, and the solid colour when transparency is off |
| `Widget.SolidBackgroundBrush` | Brush | Background when acrylic is unavailable |
| `Widget.TextPrimaryBrush` / `…Secondary…` / `…Tertiary…` | Brush | Text hierarchy (titles, meta lines, past events) |
| `Widget.CardBackgroundBrush` / `Widget.CardBorderBrush` | Brush | Event card surface |
| `Widget.EventTintOpacity` | Double | How strongly the event colour tints its card |
| `Widget.DividerBrush` | Brush | Line between days |
| `Widget.ToolbarBackgroundBrush` | Brush | Background of the hover toolbar at the bottom |
| `Widget.TodayBrush` / `Widget.TodayForegroundBrush` | Brush | Today's date tile |
| `Widget.NowBrush` | Brush | "Now" line and dot |
| `Widget.WarningBrush` | Brush | Sync problems in the status line |
| `Widget.CardCornerRadius` / `Widget.DayBadgeCornerRadius` | CornerRadius | Shapes |
| `Widget.StripeWidth` | Double | Colour bar at the left of each event |
| `Widget.DisplayFontFamily` / `Widget.TextFontFamily` | FontFamily | Headline and body fonts |
| `Widget.Size.DayLabel`, `.Title`, `.Meta` | Double | Font sizes at 100 % (multiplied by the *Text size* setting) |
| `Widget.Size.TimeColumn24h`, `.TimeColumn12h` | Double | Width of the time column |

Colour tokens are defined three times in `ThemeDictionaries`: `Light`, `Dark` and
`HighContrast`. The high-contrast variant maps to system colours (`SystemColorWindowColor`, …)
and must stay that way for accessibility.

## Creating a theme (today)

1. Copy `Default.xaml` to `Themes/<Name>.xaml` and change token values only. Keep every key.
2. Swap the merged dictionary in `App.xaml`.

## Planned

`AppSettings.VisualTheme` (default `"default"`) is already persisted. The plan is to load
`Themes/<VisualTheme>.xaml` at start-up and offer the available themes in *Appearance*, and later
to support user themes from the settings folder. A theme will only be able to change tokens,
never logic, so themes stay safe to share.

## Design principles

- Calm hierarchy: one strong element per day (the day heading), everything else quiet. No chrome
  that is only decoration: controls appear on hover.
- Text sizes are deliberately compact (titles 12 px, meta 10.5 px at 100 %). Windows'
  *Accessibility → Text size* setting scales them on top, and the widget's own *Text size*
  setting goes up to 150 %.
- The event colour is information, so it appears as a bar plus a subtle tint, never as a full
  saturated background.
- Use system typography (Segoe UI Variable), Fluent spacing (4-px grid) and Windows' own materials.
- Must work at 80–150 % text size, 100–200 % display scaling, light, dark and high contrast.
