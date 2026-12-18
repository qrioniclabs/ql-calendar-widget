# Configuration

Everything can be configured in the settings window: tray icon → **Settings…**, the gear in
the widget's toolbar (appears at the bottom on hover), or simply start `ql-calendar-widget.exe` a
second time. There is no save button: like in Windows Settings, every change applies and is saved
immediately.

## Calendars

| Setting | Notes |
| --- | --- |
| Name | Shown in the details flyout. Up to 100 characters. |
| Address | `https://…` or `webcal://…` iCalendar address. Stored encrypted; shown masked (`calendar.google.com/…••••/basic.ics`). When you edit a calendar, leave the field empty to keep the current address. |
| Colour | Bar colour for events without their own colour. Choose from 12 swatches. |
| Enabled | Disabled calendars are neither downloaded nor shown. |

**Test connection** downloads the address once and reports how many events it contains,
without saving anything.

Accepted addresses:
- `https://` only. Plain `http://` is refused, because the address (and so access to the
  calendar) would travel unencrypted. `webcal://` is treated as `https://`.
- No user name or password inside the address (`https://user:pass@…`).
- For Google: the *secret address in iCal format* (`…/private-…/basic.ics`). The public
  embed link (`/calendar/embed?…`) and the page link (`calendar.google.com/calendar/u/0/r`)
  are recognised and refused with an explanation.

At most 50 calendars. Each download is limited to 25 MB and 30 seconds.

## Appearance

| Setting | Default | Range |
| --- | --- | --- |
| Colour mode | Use Windows setting | Windows / Light / Dark. High contrast is always honoured. |
| Glass tint | 60 % | 0–100 %: how much the background is tinted. Lower values let more wallpaper through. |
| Text size | 100 % | 80–150 % |
| Days to show | 14 | 1–90 |
| Show past events of today | on | Past events stay visible, dimmed. |

## General

| Setting | Default | Notes |
| --- | --- | --- |
| Language | System default | English or German. If Windows uses neither, English. |
| Date format | System default | Any specific culture (for example *Deutsch (Deutschland)*, *English (United Kingdom)*). Controls weekday/month names and date order. |
| Time format | Regional default | Regional default / 24-hour / 12-hour |
| Refresh every | 10 minutes | 1–1440 minutes. Also refreshes after the PC wakes from sleep, when the network comes back, and on demand. |
| Start with Windows | off | Per user (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `ql Calendar Widget`). No admin rights needed. |

### About

| Setting | Default | Notes |
| --- | --- | --- |
| Check for updates automatically | on | Installed app only. Checks GitHub Releases shortly after start and every 12 hours, downloads in the background, installs at the next start. *Check for updates* and *Restart now* work regardless. |

The widget's position and size are remembered. **Lock** (widget toolbar or tray menu) prevents
moving and resizing by accident.

## Files and folders

| What | Where |
| --- | --- |
| Settings | `%APPDATA%\qrionic labs\ql Calendar Widget\settings.json` (+ `settings.json.bak`) |
| Calendar cache | `%LOCALAPPDATA%\qrionic labs\ql Calendar Widget\cache\` (encrypted) |
| Logs | `%LOCALAPPDATA%\qrionic labs\ql Calendar Widget\logs\app-YYYYMMDD.log` (2 MB per day, 7 days) |

`settings.json` is plain JSON and may be edited while the app is **not** running. Invalid
values are corrected on the next start, and the corrections are noted in the log. If the file cannot
be read at all, it is moved aside as `settings.corrupt-<timestamp>.json` and the backup is
used, or the defaults if there is no backup.

Example (abbreviated):

```json
{
  "schemaVersion": 1,
  "language": "de",
  "formatCulture": "system",
  "clockFormat": "H24",
  "theme": "System",
  "visualTheme": "default",
  "daysAhead": 14,
  "refreshMinutes": 10,
  "glassOpacity": 0.6,
  "fontScale": 1.0,
  "showPastEventsToday": true,
  "locked": false,
  "checkForUpdates": true,
  "window": { "x": 1500, "y": 80, "width": 360, "height": 640 },
  "sources": [
    {
      "id": "3f8c…",
      "kind": "IcsUrl",
      "name": "Personal",
      "color": "#10B981",
      "enabled": true,
      "protectedUrl": "dpapi1:AQAAANCMnd8BFdER…"
    }
  ]
}
```

`protectedUrl` is encrypted for the current Windows user. It cannot be written by hand, and
it cannot be decrypted on another PC or by another user (see [SECURITY.md](SECURITY.md)).
Copy everything else freely.

## Command-line options

| Option | Effect |
| --- | --- |
| `--autostart` | Set by the autostart entry. Suppresses the first-run settings window. |
| `--demo` | Demo mode with generated sample calendars and separate settings. See [DEVELOPMENT.md](DEVELOPMENT.md). |
| `--raise` | Development aid: keeps the widget above other windows and the toolbar visible, for screenshots. |

Starting the app while it already runs opens the settings of the running instance.
