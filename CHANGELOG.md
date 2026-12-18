# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow the calendar
scheme `YEAR.MONTH.PATCH` used by Home Assistant (for example `2026.12.0`, then `2026.12.1` for
fixes and `2027.1.0` for the next feature release). Changes that need action from users are listed
under **Breaking changes**. See [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md#versioning).

## [Unreleased]

### Added
- Installer and automatic updates (Velopack + GitHub Releases): updates download in the
  background and are installed at the next start or via *Restart now*. Can be turned off in
  *About*. Uninstalling removes the autostart entry.
- About page: update status, *Check for updates*, link to the source code on GitHub.
- Right-click on the toolbar: refresh, lock, settings and *Exit*.
- Subtle hover highlight on appointment cards.
- GitHub Actions: CI for every push and a release workflow for version tags.
- Right-click menu on appointments: *Open in Google Calendar* (opens the event, or its day for
  invitations imported from other systems), open the event's link, copy, details.
- AI assistant button in the toolbar with a prompt field (preview: nothing is sent yet).
- **+** buttons for new appointments: in the toolbar (today, next full hour) and on each day
  heading on hover (09:00). They open Google Calendar's "new event" form with the date filled in.
  A pencil on an appointment (on hover) opens it in Google Calendar for editing. Shown only for
  Google calendars.
- Settings → Calendars: *Google account* card, marked "coming soon".
- Settings: hint that changes are saved automatically. After adding a calendar a confirmation
  with *Show widget* appears, and the widget is shown once for the first calendar.

### Changed
- The "now" line is softer, with the time centred in a small pill.
- More compact layout: the month header and the date column are gone; the date is shown next to
  the day name ("Tomorrow  Sat, 19 Dec"). The toolbar moved to the bottom and appears on hover.
  The widget can be dragged by the toolbar or a day heading.
- Text is about 10 % smaller at 100 % text size.
- The executable is now `ql-calendar-widget.exe`. Windows shows "ql Calendar Widget" as its
  name. An existing autostart entry is updated automatically on the next start.
- Demo mode (`--demo`) can run next to the normal instance and never touches the autostart entry.
- Smaller download: only the WinUI and Foundation parts of the Windows App SDK are shipped
  (the unused AI/ML runtimes are gone; about 60 MB less).

### Fixed
- No more permanently empty strip at the bottom of the agenda (the room for the toolbar is now
  only added after the last day).
- The agenda no longer flickers every minute when the "now" line or a progress bar updates:
  rows are now updated in place instead of being rebuilt.

## [2026.12.0] - 2026-12-18

First public preview (MVP).

### Added
- Desktop agenda widget (WinUI 3, unpackaged, self-contained) that stays behind other windows
  and remains visible with *Show desktop*.
- Calendars from secret/private iCalendar addresses (`https://` and `webcal://`), several
  calendars with individual colours, and event colours from the RFC 7986 `COLOR` property.
- Agenda grouped by day: all-day and multi-day events, a "now" line, progress of running
  events, dimmed past events (optional), and a details flyout with sanitized descriptions.
- Recurring events with exceptions (overridden and cancelled occurrences), time zones,
  cancelled events hidden.
- Background sync (default every 10 minutes) with conditional requests (ETag/Last-Modified),
  retry with backoff, timeouts, size limit, and detection of HTML error pages.
- Encrypted offline cache (DPAPI) and encrypted storage of calendar addresses.
- Settings window (calendars, appearance, general, about) with connection test.
- English and German UI, switchable at runtime. Region-aware date and time formats with
  overrides for format culture and 12/24-hour clock.
- Light/dark/high-contrast themes following Windows, adjustable glass tint and text size,
  and theme tokens for future visual themes.
- Tray icon, single-instance handling, optional start with Windows (per user), lockable
  position and size, remembered window placement.
- Resilient settings storage: atomic writes, backup, quarantine of corrupt files.
- Local log files without URLs or event contents. No telemetry.
- Demo mode (`--demo`) with generated sample calendars.
- Tooling: icon generator and Claude token counter.
