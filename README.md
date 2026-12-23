# ql Calendar Widget

A calm, glassy agenda for your Windows desktop. ql Calendar Widget shows your upcoming
appointments grouped by day, right on the desktop, behind your windows, the way a paper
planner sits on a real desk.

<p align="center">
  <img src="docs/images/widget-dark.png" alt="ql Calendar Widget in dark mode showing today's and tomorrow's appointments" width="360">
</p>

*by qrionic labs · MIT licensed · no telemetry*

## Features (2026.12)

- **Agenda view**: the next 1 to 90 days (default 14), grouped by day. All-day events, multi-day
  events ("Day 2/3"), a live "now" line, and running appointments fill their colour stripe as
  time passes. A compact view shows one line per appointment.
- **Google, Outlook and iCloud calendars** through their iCal address. Any other calendar that
  publishes an `https://` or `webcal://` iCalendar (`.ics`) feed works too, for example Nextcloud.
- **Right-click an appointment** to open its link or copy it, or to open it in Google Calendar.
- **New appointments and edits** open Google Calendar in the browser (with the day already set),
  until sign-in with Google arrives. These buttons only show for Google calendars.
- **Reminders** as Windows notifications with a sound, at the reminder times set in your
  calendar, with Snooze (5/10/15 minutes) and Dismiss. A default reminder (15 minutes) covers
  events without one; all reminders can be switched off.
- **Several calendars**, each with its own colour. Event colours from the feed (the
  `COLOR` property) are respected.
- **Native Windows 10/11 look**: translucent acrylic glass, light and dark mode follow Windows,
  high-contrast support.
- **Styles**: *Standard*, *Hacker*, *Matrix* and *Desert*, each light and dark, plus your own
  themes as small XML files (fonts, colours, shapes). See [docs/THEMING.md](docs/THEMING.md).
- **Lives on the desktop**: stays behind your windows, stays visible with *Show desktop*
  (<kbd>Win</kbd>+<kbd>D</kbd>), and has a tray icon (can be hidden). An optional keyboard shortcut brings it to the
  front. It can be locked in place and started with Windows.
- **English, German and French**, switchable at any time. Date and time formats follow your region
  or can be overridden (12/24-hour clock).
- **Works offline**: the last successful download is kept encrypted on disk.
- **Private by design**: the calendar address is encrypted with Windows DPAPI. There is no
  telemetry and no account. The only network requests are the calendar downloads and the update
  check against GitHub Releases (can be turned off).

## Install

The app is portable: there is no installer and no admin rights are needed.

1. Download `ql-calendar-widget-win-Portable.zip` from the
   [latest release](https://github.com/qrioniclabs/ql-calendar-widget/releases/latest).
2. Unpack it into a folder where it can stay, for example `C:\Users\<you>\Apps\ql Calendar Widget`
   (not *Program Files*, because the app updates itself in its folder).
3. Start `ql Calendar Widget.exe`. The settings window opens on first start: click **Add calendar**
   and paste your calendar's address. Nothing else is needed, the .NET runtime and the Windows App
   SDK are included.

Updates are downloaded in the background and installed at the next start (can be turned off in
*General*). For a Start menu entry, right-click `ql Calendar Widget.exe` → *Pin to Start*.

> Windows SmartScreen may warn about an unrecognised app because releases are not code-signed
> yet. Choose *More info → Run anyway* only if you downloaded the file from the official
> repository.

To remove the app, switch off *Start with Windows* in *General*, exit the widget and delete its
folder. Settings stay in `%APPDATA%\qrionic labs\ql Calendar Widget`, the cache and logs in
`%LOCALAPPDATA%\qrionic labs\ql Calendar Widget`. Delete those folders if you want nothing left
behind. "Portable" means without installation: calendar addresses are encrypted for your Windows
account, so they do not travel to another PC.

There is also a [help page](https://qrioniclabs.com/en/calendar-widget/help/).

### Getting your calendar's address

The same steps are in the app under *Settings → Calendars → Where do I find the address?*

**Google Calendar**

1. Open [Google Calendar](https://calendar.google.com) in a browser and open **Settings**
   (gear icon).
2. Under **Settings for my calendars**, pick the calendar and open **Integrate calendar**.
3. Copy **Secret address in iCal format** (it ends in `/basic.ics`).

Workspace (company) accounts may have this option disabled by their administrator.

**Outlook** (Outlook.com and Microsoft 365)

1. Open Outlook in a browser and go to **Settings → Calendar → Shared calendars**.
2. Under **Publish a calendar**, choose the calendar and how much detail to show, then **Publish**.
3. Copy the **ICS link** (not the HTML link).

Administrators of work and school accounts can turn publishing off.

**iCloud**

1. Open [iCloud Calendar](https://www.icloud.com/calendar) in a browser and click the info icon
   next to the calendar in the sidebar.
2. Turn on **Public Calendar** and choose **Copy**.

Treat every one of these addresses like a password: anyone who has it can read the calendar. If
one leaks, use *Reset* next to it in Google Calendar, or stop publishing the calendar in Outlook
or iCloud, and update the widget.

More in [docs/CONFIGURATION.md](docs/CONFIGURATION.md).

## Using the widget

| Where | What |
| --- | --- |
| Toolbar (hover, bottom) | New appointment (Google calendars), refresh, lock/unlock position, settings, exit (asks briefly first) |
| **+** on a day heading (hover) | New appointment on that day (opens Google Calendar) |
| Pencil on an appointment (hover) | Edit it in Google Calendar |
| Drag toolbar or a day heading | Move the widget (when unlocked). Resize it from the edges. |
| Click an appointment | Details: time, location, description, link |
| Right-click an appointment | Open in Google Calendar, open link, copy, details |
| Your shortcut (*Settings → General*, off by default) | Bring the widget to the front; again or <kbd>Esc</kbd> sends it back |
| Tray icon (optional) | Show widget, refresh now, settings, lock, start with Windows, exit |

## Documentation

- [Configuration](docs/CONFIGURATION.md): every setting and where it is stored
- [Known limitations](docs/KNOWN-LIMITATIONS.md)
- [Security & privacy](docs/SECURITY.md)
- [Architecture](docs/ARCHITECTURE.md) and [Theming](docs/THEMING.md)
- [Development](docs/DEVELOPMENT.md): build, test, demo mode
- [Changelog](CHANGELOG.md) · [Contributing](CONTRIBUTING.md) · [Third-party notices](THIRD-PARTY-NOTICES.md)

## Build from source

Requirements: Windows 10 1809+ or Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).
Visual Studio is optional.

```powershell
dotnet test --project tests/Qrionic.CalendarWidget.Core.Tests
dotnet run --project src/Qrionic.CalendarWidget.App -- --demo   # sample calendars, your settings untouched
dotnet publish src/Qrionic.CalendarWidget.App -c Release -r win-x64 -o publish/win-x64
```

## Roadmap

Planned, roughly in this order: Google sign-in (OAuth) for real per-event colours and write
access; creating and duplicating appointments; an optional AI prompt button
(any OpenAI-compatible endpoint) that turns a sentence into an appointment; more
views. Suggestions are welcome.

## Support

ql Calendar Widget is free and open source. If it makes your day a little calmer, you can
support its development via [PayPal](https://paypal.me/janwiemer1) or
[Ko-fi](https://ko-fi.com/qrioniclabs).

## How this was made

ql Calendar Widget is built openly with AI. The maintainer sets the direction (ideas, design
decisions, testing); the code, tests and documentation are written by Claude via
[Claude Code](https://claude.com/claude-code). Guard rails: the rules in [CLAUDE.md](CLAUDE.md),
unit tests, warnings treated as errors, CI on every push and a documented
[security review](docs/SECURITY.md). Technology: .NET 10, WinUI 3 (Windows App SDK), Ical.Net,
CommunityToolkit.Mvvm, Velopack ([architecture](docs/ARCHITECTURE.md)).

## License

[MIT](LICENSE) © 2026 qrionic labs. Third-party components are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

<!-- claude-tokens:start -->Crafted with the help of 215 million Claude tokens (Claude Haiku 5.5, Claude Opus 5.5, via Claude Code).<!-- claude-tokens:end -->
