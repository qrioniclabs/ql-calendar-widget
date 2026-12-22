# Configuration

Everything can be configured in the settings window: tray icon → **Settings…**, the gear in
the widget's toolbar (appears at the bottom on hover), or simply start `ql-calendar-widget.exe` a
second time (unpacked release: `ql Calendar Widget.exe`). There is no save button: like in Windows Settings, every change applies and is saved
immediately.

## Calendars

| Setting | Notes |
| --- | --- |
| Name | Shown in the details flyout. Up to 100 characters. |
| Address | `https://…` or `webcal://…` iCalendar address. Stored encrypted; shown masked (`calendar.google.com/…••••/basic.ics`, or only the host if the last part could be the secret). When you edit a calendar, leave the field empty to keep the current address. |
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
- For Outlook: the *ICS link* of a published calendar. The HTML link next to it does not work.
- For iCloud: the `webcal://…` address of a calendar with *Public Calendar* switched on.

*Where do I find the address?* below the list explains the steps for each provider.

At most 50 calendars. Each download is limited to 25 MB and 30 seconds.

## Appearance

| Setting | Default | Range |
| --- | --- | --- |
| Colour mode | Use Windows setting | Windows / Light / Dark. High contrast is always honoured. |
| Style | Standard | Fonts, colours and shapes: *Standard*, *Hacker*, *Matrix*, *Desert*, or your own themes from the themes folder (*Open themes folder*). Each style has a light and a dark variant. New theme files appear when the settings window is opened again. See [THEMING.md](THEMING.md). |
| Progress of running events | Colour stripe fills up | *Colour stripe fills up*: the elapsed part of the stripe is solid, the rest faded. *Card fills up*: the elapsed part of the card is lightly tinted. *Off*. |
| Glass tint | 60 % | 0–100 %: how much the background is tinted. Lower values let more wallpaper through. |
| Text size | 100 % | 80–150 % |
| Days to show | 14 | 1–90 |
| Show past events of today | on | Past events stay visible, dimmed. |
| Compact view | off | One line per event: time and title. End time and place are left out; click an event to see them. |

**Language and format** (same page):

| Setting | Default | Notes |
| --- | --- | --- |
| Language | System default | English, German or French. If Windows uses none of them, English. |
| Date format | System default | Any specific culture (for example *Deutsch (Deutschland)*, *English (United Kingdom)*). Controls weekday/month names and date order. |
| Time format | Regional default | Regional default / 24-hour / 12-hour |

## Reminders

| Setting | Default | Notes |
| --- | --- | --- |
| Show reminders | on | Shows a Windows notification with the reminder sound at the reminder times set in the calendar (`VALARM`, display and sound reminders). Switch off to silence all reminders. |
| Default reminder (minutes before) | 15 | 0–10080. For timed events without a reminder of their own; 0 or empty means none. Never used for all-day events. |

A reminder stays on screen until you act: **Snooze** brings it back after 5, 10 or 15 minutes
(10 preselected), **Dismiss** ends it. Clicking the reminder itself shows the widget. Reminders
missed while the PC was off or asleep appear once afterwards, as long as the event is not over
and the reminder is less than 24 hours old. After a long absence at most five show at once.
Windows' *Do not disturb* is respected: reminders then go quietly to the notification centre.
*Show a test reminder* shows what to expect. If Windows blocks notifications for the app, the
page says so and links to the Windows settings.

## AI

The assistant is planned and **not available yet**. The page shows its settings greyed out; nothing
can be entered and nothing is sent. The table describes how they will work.

| Setting | Default | Notes |
| --- | --- | --- |
| Use the AI assistant | off | Shows the AI button in the widget's toolbar. While it is off, the button is hidden and the fields below cannot be edited; values entered before are kept. |
| API address | empty | Base address of a service with an OpenAI-compatible API, for example `https://api.example.com/v1`. `https://` only, without user name, password, query or fragment. |
| Model | empty | The model name exactly as the provider spells it. Up to 200 characters. |
| API key | empty | Stored encrypted and never shown again. Enter a new one to replace it; *Remove key* deletes it. |

## General

| Setting | Default | Notes |
| --- | --- | --- |
| Refresh every | 10 minutes | 1–1440 minutes. Also refreshes after the PC wakes from sleep, when the network comes back, and on demand. |
| Start with Windows | off | Per user (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `ql Calendar Widget`). No admin rights needed. |
| Show icon in the notification area | on | Off removes the tray icon. The widget's toolbar menu (right-click the bar at the bottom) offers the same entries, and the toolbar has an exit button. Starting the app again opens the settings. |
| Shortcut to show the widget | off | Global shortcut: brings the widget to the front from anywhere, with keyboard focus (arrow keys scroll). Press it again or <kbd>Esc</kbd> to send it back. Click the button and press a combination (for example <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>C</kbd>); *Off* removes it. Letters, digits and other typing keys need <kbd>Ctrl</kbd>, <kbd>Alt</kbd> or <kbd>Win</kbd>; <kbd>F1</kbd>–<kbd>F24</kbd>, <kbd>Pause</kbd> and <kbd>Scroll Lock</kbd> also work alone. If another program already uses the combination, the settings say so: choose another one. |
| Check for updates automatically | on | Version from GitHub Releases only. Checks GitHub Releases shortly after start and every 12 hours, downloads in the background, installs at the next start. *About → Check for updates* and *Restart now* work regardless. |

The widget's position and size are remembered. **Lock** (widget toolbar or tray menu) prevents
moving and resizing by accident.

## Files and folders

| What | Where |
| --- | --- |
| Settings | `%APPDATA%\qrionic labs\ql Calendar Widget\settings.json` (+ `settings.json.bak`) |
| Calendar cache | `%LOCALAPPDATA%\qrionic labs\ql Calendar Widget\cache\` (encrypted) |
| Logs | `%LOCALAPPDATA%\qrionic labs\ql Calendar Widget\logs\app-YYYYMMDD.log` (2 MB per day, 7 days) |
| Reminder state | `%LOCALAPPDATA%\qrionic labs\ql Calendar Widget\reminders.json`: which reminders were shown or snoozed, as anonymous keys (hashes) and times only. Entries are removed two days after their event. Deleting the file is safe: at most a reminder of the last 24 hours shows again. |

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
  "compactView": false,
  "progressStyle": "Stripe",
  "locked": false,
  "checkForUpdates": true,
  "showTrayIcon": true,
  "hotkey": "",
  "remindersEnabled": true,
  "defaultReminderMinutes": 15,
  "ai": {
    "enabled": false,
    "endpoint": "https://api.example.com/v1",
    "model": "model-name",
    "protectedApiKey": "dpapi1:AQAAANCMnd8BFdER…"
  },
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

`protectedUrl` and `protectedApiKey` are encrypted for the current Windows user. They cannot be
written by hand, and they cannot be decrypted on another PC or by another user (see [SECURITY.md](SECURITY.md)).
Copy everything else freely.

## Command-line options

| Option | Effect |
| --- | --- |
| `--autostart` | Set by the autostart entry. Suppresses the first-run settings window. |
| `--demo` | Demo mode with generated sample calendars and separate settings. See [DEVELOPMENT.md](DEVELOPMENT.md). |
| `--raise` | Development aid: keeps the widget above other windows and the toolbar visible, for screenshots. |

Starting the app while it already runs opens the settings of the running instance.
