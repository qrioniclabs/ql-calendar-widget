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
  events ("Day 2/3"), a live "now" line and progress for running appointments.
- **Google Calendar via its secret iCal address.** Any other calendar that publishes an
  `https://` or `webcal://` iCalendar (`.ics`) feed works too: Outlook.com, Nextcloud, iCloud
  public calendars and others.
- **Right-click an appointment** to open it in Google Calendar, open its link or copy it.
- **Several calendars**, each with its own colour. Event colours from the feed (the
  `COLOR` property) are respected.
- **Native Windows 10/11 look**: translucent acrylic glass, light and dark mode follow Windows,
  high-contrast support.
- **Lives on the desktop**: stays behind your windows, stays visible with *Show desktop*
  (<kbd>Win</kbd>+<kbd>D</kbd>), and has a tray icon. It can be locked in place and started
  with Windows.
- **English and German**, switchable at any time. Date and time formats follow your region
  or can be overridden (12/24-hour clock).
- **Works offline**: the last successful download is kept encrypted on disk.
- **Private by design**: the calendar address is encrypted with Windows DPAPI. There is no
  telemetry and no account, and no data leaves your PC except the calendar download itself.

## Install

1. Download the latest release `.zip` (or build it yourself, see below) and unpack it anywhere,
   for example `%LOCALAPPDATA%\Programs\ql Calendar Widget`.
2. Run `ql-calendar-widget.exe`. Nothing else needs to be installed: the .NET runtime and the
   Windows App SDK are bundled.
3. The settings window opens on first start. Click **Add calendar** and paste your calendar's
   address.

> Windows SmartScreen may warn about an unrecognised app because releases are not code-signed
> yet. Choose *More info → Run anyway* only if you downloaded the file from the official
> repository.

To uninstall, turn off **Start with Windows** (or right-click the tray icon), exit the app and
delete the folder. Settings live in `%APPDATA%\qrionic labs\ql Calendar Widget` and the cache
and logs in `%LOCALAPPDATA%\qrionic labs\ql Calendar Widget`. Delete those folders too if you
want nothing left behind.

### Getting your Google Calendar address

1. Open [Google Calendar](https://calendar.google.com) in a browser and open **Settings**
   (gear icon).
2. Under **Settings for my calendars**, pick the calendar and open **Integrate calendar**.
3. Copy **Secret address in iCal format** (it ends in `/basic.ics`).

Treat this address like a password: anyone who has it can read the calendar. If it leaks, use
*Reset* next to it in Google Calendar and update the widget. Workspace (company) accounts may
have this option disabled by their administrator.

More in [docs/CONFIGURATION.md](docs/CONFIGURATION.md).

## Using the widget

| Where | What |
| --- | --- |
| Toolbar (hover, bottom) | AI assistant (preview), refresh, lock/unlock position, settings |
| Drag toolbar or a day heading | Move the widget (when unlocked). Resize it from the edges. |
| Click an appointment | Details: time, location, description, link |
| Right-click an appointment | Open in Google Calendar, open link, copy, details |
| Tray icon | Show widget, refresh now, settings, lock, start with Windows, exit |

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
access; creating, duplicating and reminding about appointments; an optional AI prompt button
(any OpenAI-compatible endpoint) that turns a sentence into an appointment; more themes and
views. Suggestions are welcome.

## Support

ql Calendar Widget is free and open source. If it makes your day a little calmer, you can
support its development (a donation link will follow).

## License

[MIT](LICENSE) © 2026 qrionic labs. Third-party components are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

<!-- claude-tokens:start -->Crafted with the help of 37 million Claude tokens.<!-- claude-tokens:end -->
