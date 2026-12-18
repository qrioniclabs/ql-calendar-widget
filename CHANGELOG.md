# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow the calendar
scheme `YEAR.MONTH.PATCH` used by Home Assistant (for example `2026.12.0`, then `2026.12.1` for
fixes and `2027.1.0` for the next feature release). Changes that need action from users are listed
under **Breaking changes**. See [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md#versioning).

## [Unreleased]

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
