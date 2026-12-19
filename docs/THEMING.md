# Theming

Every visual decision of the widget is a **token**. The standard values live in
`src/Qrionic.CalendarWidget.App/Themes/Default.xaml`. Views never use literal colours, sizes or
radii; they reference a `Widget.*` resource or read it through `TypographyViewModel`.

A **visual theme** (*Settings → Appearance → Style*) overrides some or all tokens. It does not
replace the light/dark *Colour mode*: every theme has a light and a dark variant. High contrast
always uses the system colours, whatever the theme.

| Style | Look |
| --- | --- |
| Standard | Segoe UI Variable, soft glass, rounded cards (`Default.xaml`, no theme file) |
| Hacker | Graphite with cyan and magenta, Cascadia Mono, nearly square corners |
| Matrix | Phosphor green on black (light: pale mint), Consolas, square corners |
| Desert | Sand and amber by day, warm dusk by night, Bahnschrift, round shapes |

The built-in themes are XML files in `src/Qrionic.CalendarWidget.Core/Theming/BuiltIn/`, embedded
into the Core assembly. They use exactly the format of user themes.

## Your own themes

1. *Settings → Appearance → Style → Open themes folder*. This creates the folder
   `%APPDATA%\qrionic labs\ql Calendar Widget\themes\` (next to `settings.json`) with a
   `README.txt` and the built-in themes in `examples\`.
2. Copy an example up into `themes\`, rename the file and change its `name` attribute.
3. Close and reopen the settings window: the theme appears in the *Style* list. Edits to the
   theme that is in use also show when the settings window opens again.

Only `*.xml` files directly in `themes\` are read (at most 50, each up to 64 KB). The settings
store the choice as `user:` plus the file name, for example `"visualTheme": "user:night"`. If
the file disappears, the widget falls back to the standard look and keeps the setting.

### File format

```xml
<?xml version="1.0" encoding="utf-8"?>
<theme name="Night shift" author="you" format="1">
  <shared>
    <token name="Font" value="Cascadia Mono, Consolas" />
    <token name="CardCornerRadius" value="2" />
    <token name="EventTintOpacity" value="0.1" />  <!-- per-mode token in <shared>: both modes -->
  </shared>
  <light>
    <token name="Today" value="#0E7490" />
  </light>
  <dark>
    <token name="Today" value="#22D3EE" />
    <token name="CardBackground" value="#0D22D3EE" />
  </dark>
</theme>
```

- Root `<theme>` with optional `name` (shown in the list, up to 60 characters), `author` and
  `format` (currently `1`).
- Sections `<shared>`, `<light>` and `<dark>`, each with `<token name="…" value="…" />`.
- *Per-mode* tokens (colours, opacities) go into `<light>` and `<dark>`. In `<shared>` they apply
  to both modes unless a mode sets its own value. *Shared* tokens (font, sizes, shapes) go into
  `<shared>` only.
- Every token you leave out keeps the standard value. A bad value or unknown token skips just
  that entry (see the log, `%LOCALAPPDATA%\qrionic labs\ql Calendar Widget\logs\`); a file that is
  not a theme is skipped as a whole.

### Value formats

| Kind | Format | Example |
| --- | --- | --- |
| Colour | `#RGB`, `#RRGGBB` or `#AARRGGBB` (alpha **first**, as in XAML) | `#22D3EE`, `#2622D3EE` |
| Number | Decimal with a dot, within the token's range | `0.15`, `12.5` |
| Thickness | One number, or `left,top,right,bottom` | `0,6,10,6` |
| Corner radius | One number, or `topLeft,topRight,bottomRight,bottomLeft` | `10` |
| Font | Comma-separated names of **installed** fonts, first match wins | `Bahnschrift, Segoe UI` |

### Tokens

Per mode (in `<light>` / `<dark>`):

| Token | Resource key | Purpose |
| --- | --- | --- |
| `GlassTint` | `Widget.AcrylicTintColor` | Tint of the glass background |
| `GlassFallback` | `Widget.AcrylicFallbackColor` | Glass colour when Windows turns transparency off |
| `SolidBackground` | `Widget.SolidBackgroundBrush` | Background when acrylic is unavailable |
| `TextPrimary` / `TextSecondary` / `TextTertiary` | `Widget.Text…Brush` | Titles; times and meta lines; dates and footer |
| `CardBackground` / `CardBorder` / `CardHover` | `Widget.Card…Brush` | Event card surface, outline, hover overlay |
| `Divider` | `Widget.DividerBrush` | Line between days |
| `ToolbarBackground` | `Widget.ToolbarBackgroundBrush` | Hover toolbar at the bottom |
| `Today` / `TodayForeground` | `Widget.Today…Brush` | Heading of today |
| `Sunday` | `Widget.SundayBrush` | Heading of Sundays (`Today` wins if today is a Sunday) |
| `Now` / `NowPill` | `Widget.Now…Brush` | "Now" line and its time pill |
| `Warning` | `Widget.WarningBrush` | Sync problems in the status line |
| `NowLineOpacity` | `Widget.NowLineOpacity` | 0–1 |
| `EventTintOpacity` | `Widget.EventTintOpacity` | 0–1, how strongly the event colour tints its card |
| `ProgressTrackOpacity` | `Widget.ProgressTrackOpacity` | 0–1, the not-yet-elapsed part of the stripe |
| `ProgressFillOpacity` | `Widget.ProgressFillOpacity` | 0–1, the elapsed part with progress style *Card fills up* |

Shared (in `<shared>`):

| Token | Resource key | Range | Purpose |
| --- | --- | --- | --- |
| `Font` | `Widget.TextFontFamily` | up to 200 characters | Font of the whole widget |
| `DayLabelSize` / `TitleSize` / `MetaSize` | `Widget.Size.DayLabel` / `.Title` / `.Meta` | 8–24 / 8–24 / 7–20 | Font sizes at 100 % (scaled by *Text size*) |
| `TimeColumn24h` / `TimeColumn12h` | `Widget.Size.TimeColumn…` | 20–120 / 30–160 | Width of the time column |
| `CardCornerRadius` | `Widget.CardCornerRadius` | 0–16 | Event cards (0 also squares the stripe) |
| `PillCornerRadius` | `Widget.PillCornerRadius` | 0–16 | "Now" time pill |
| `StripeWidth` | `Widget.StripeWidth` | 1–8 | Colour stripe at the left of each event |
| `CardPadding` / `CardPaddingCompact` | `Widget.CardPadding…` | 0–24 each | Padding of timed cards, normal and compact view |

The code-side whitelist is `ThemeTokens` in Core; a test checks that every token exists in
`Default.xaml`.

## Security

Theme files are untrusted input: anyone can share one. The format is therefore deliberately not
XAML. The parser (`ThemeParser`) accepts only the tokens above, checks every value's type and
range, prohibits DTDs and external entities (no XXE, no entity expansion), limits the file size,
allows only plain font names (no `ms-appx:`, paths or `#` references), strips control characters
from the name, and never loads images, styles or code. A theme can change how the widget looks,
nothing else.

## How it works

`ThemeApplier` (App) remembers the standard values at start-up and writes the theme's values over
them: brush colours are set in place (every element updates at once), colours and opacities are
replaced in the light/dark dictionaries, and shared values are served from a small lookup that
`TypographyViewModel` reads (WinUI does not accept fonts and strings written into resource
dictionaries at runtime). Then the widget re-reads its tokens and rebuilds its rows, so a theme
change needs no restart.

## Design principles

- Calm hierarchy: one strong element per day (the day heading), everything else quiet. No chrome
  that is only decoration: controls appear on hover.
- Text sizes are deliberately compact (titles 12 px, meta 10.5 px at 100 %). Windows'
  *Accessibility → Text size* setting scales them on top, and the widget's own *Text size*
  setting goes up to 150 %.
- The event colour is information, so it appears as a stripe plus a subtle tint, never as a full
  saturated background. Themes should keep calendar colours readable.
- Running events show their progress in the stripe (or, if chosen, as a light fill of the card),
  not as an extra bar.
- Must work at 80–150 % text size, 100–200 % display scaling, light, dark and high contrast.
