# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow the calendar
scheme `YEAR.MONTH.PATCH` used by Home Assistant (for example `2026.12.0`, then `2026.12.1` for
fixes and `2027.1.0` for the next feature release). Changes that need action from users are listed
under **Breaking changes**. See [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md#versioning).

## [Unreleased]

## [2026.12.1] - 2026-12-23

### Added
- Global shortcut to bring the widget to the front (*Settings → General*, off by
  default). Press it again or <kbd>Esc</kbd> to send the widget back;
  arrow keys scroll the agenda meanwhile. The settings show when another program already uses
  the combination.

## [2026.12.0] - 2026-12-22

First stable release. It contains everything from the betas below. In short:

- **Your calendars on the desktop:** an agenda of the coming days that sits on the wallpaper
  behind your windows and stays visible with *Show desktop* (<kbd>Win</kbd>+<kbd>D</kbd>).
- **Google Calendar, Outlook, iCloud and others** through their private calendar address (iCal),
  several calendars with their own colours. *Settings → Calendars* shows where to find the address.
- **Reminders** as Windows notifications, with snooze.
- **Looks:** light and dark, glass background, four styles (*Standard*, *Hacker*, *Matrix*,
  *Desert*) and your own themes, compact view.
- **English, German and French.**
- **Private by design:** calendar addresses and the offline copy are stored encrypted, no
  account, no telemetry. The app only contacts your calendars and GitHub (for updates).
- **Portable:** unzip and start, updates itself from GitHub Releases.

### Changed
- Update packages for betas are now small delta packages, as for stable releases.

## [2026.12.0-beta.3] - 2026-12-22

### Changed
- Releases on GitHub show the changes of their version, taken from this changelog.

## [2026.12.0-beta.2] - 2026-12-22

### Added
- *Where do I find the address?* (*Settings → Calendars*) now has steps for Google Calendar, Outlook,
  iCloud and other calendars, and a link to the new help page.
- Help page on the website (English, German, French), linked from *About*.
- Reminders: Windows notifications with the reminder sound at the reminder times set in the
  calendar (`VALARM`). They stay on screen until you choose **Snooze** (5, 10 or 15 minutes) or
  **Dismiss**, survive a restart, and reminders missed while the PC was asleep show once
  afterwards. New settings page *Reminders*: switch all reminders off, set a default reminder
  for events without one (15 minutes; 0 or empty for none), show a test reminder. The state is
  kept in `reminders.json` (anonymous keys and times only).
- Compact view (*Settings → Appearance*): one line per event with time and title only; end time
  and place stay available in the details.

- Setting *General → Show icon in the notification area*: the tray icon can be switched off;
  the widget's toolbar menu offers the same entries.

- Visual themes (*Settings → Appearance → Style*): fonts, colours and shapes, each with a light
  and a dark variant. Built in: *Standard*, *Hacker* (graphite and cyan, monospace), *Matrix*
  (phosphor green on black) and *Desert* (sand and amber). Your own themes are small XML files
  in the themes folder (*Open themes folder* creates it with a README and examples); see
  [docs/THEMING.md](docs/THEMING.md). Switching applies at once, without a restart.
- Setting *Appearance → Progress of running events*: colour stripe fills up (default), card
  fills up, or off.
- French user interface (*Settings → Appearance → Language*).
- Sundays have a reddish day heading. Themes can set the colour with the new token `Sunday`.
- Settings page *AI*: shows the planned assistant (any OpenAI-compatible service) greyed out. Nothing
  can be entered and nothing is sent yet.
- Exit button in the widget toolbar, next to settings.
- *About*: small PayPal and Ko-fi buttons that open the maintainer's
  pages in the browser. The GitHub repository shows a matching "Sponsor" button.

### Changed
- The app is portable: releases are a ZIP without an installer. Updates still install themselves.
- *About* starts with who is behind the project: the qrionic labs logo with links to the website,
  the help and the source code, plus the support buttons. The note on AI and tokens moved down.
- New app icon in the style of the qrionic labs logo: a calendar page with a blue header on a dark
  tile, sharp down to 16 px.
- Running events no longer show a thin progress bar at the bottom of the card; the colour stripe
  shows the progress instead (see the new setting).
- Day headings read "Today, Saturday" and "Tomorrow, Sunday" with the date next to them, in the
  same style as the other days.
- The AI button in the toolbar stays hidden until the assistant is ready.
- Exiting (toolbar, widget menu, tray) asks for confirmation, so the widget does not disappear by
  accident.
- *Compact view* is the first setting on the *Appearance* page.
- *About* now says briefly "Vibecoded with …" (models and token count) above the list of
  technologies.
- Language, date format and time format moved from *General* to *Appearance* ("Language and
  format").

### Fixed
- The widget no longer sometimes disappears behind the desktop after *Show desktop*
  (<kbd>Win</kbd>+<kbd>D</kbd>).
- With the theme set to *System*, the glass background now follows a Windows light/dark switch
  (for example after resuming from sleep). Before, the cards turned light while the glass stayed
  dark.
- The taskbar and notifications show the new app icon instead of a cached old one.

### Security
- The masked calendar address in the settings no longer shows the end of the address when that part
  could be the secret (iCloud, Nextcloud).

## [2026.12.0-beta.1] - 2026-12-18

First beta, for private testing. Not published as a release yet.

### Added
- Desktop agenda widget (WinUI 3, unpackaged, self-contained) that stays behind other windows
  and remains visible with *Show desktop*. Compact layout: the date sits next to the day name
  ("Tomorrow  Sat, 19 Dec"); the toolbar appears at the bottom on hover. The widget can be
  dragged by the toolbar or a day heading.
- Calendars from secret/private iCalendar addresses (`https://` and `webcal://`), several
  calendars with individual colours, and event colours from the RFC 7986 `COLOR` property.
- Agenda grouped by day: all-day and multi-day events, a "now" line with the time in a small
  pill, progress of running events, dimmed past events (optional), a subtle hover highlight and
  a details flyout with sanitized descriptions. Rows update in place (no flicker).
- Recurring events with exceptions (overridden and cancelled occurrences), time zones,
  cancelled events hidden.
- Google Calendar shortcuts (browser, no sign-in needed): **+** in the toolbar (today, next full
  hour) and on each day heading (09:00) opens the "new event" form with the date filled in; a
  pencil on an appointment opens it for editing; right-click an appointment for *Open in Google
  Calendar* (the event, or its day for invitations from other systems), its link, copy, details.
- Right-click on the toolbar: refresh, lock, settings and *Exit*.
- AI assistant button with a prompt field (preview: nothing is sent yet).
- Background sync (default every 10 minutes) with conditional requests (ETag/Last-Modified),
  retry with backoff, timeouts, size limit, and detection of HTML error pages. Refresh after
  resume from sleep.
- Encrypted offline cache (DPAPI) and encrypted storage of calendar addresses.
- Settings window (calendars, appearance, general, about) with connection test. Changes are
  saved automatically. After adding the first calendar the widget is shown once. *Google
  account* card marked "coming soon".
- English and German UI, switchable at runtime. Region-aware date and time formats with
  overrides for format culture and 12/24-hour clock.
- Light/dark/high-contrast themes following Windows, adjustable glass tint and text size,
  and theme tokens for future visual themes.
- Tray icon, single-instance handling, optional start with Windows (per user), lockable
  position and size, remembered window placement.
- Installer and automatic updates (Velopack + GitHub Releases): updates download in the
  background and are installed at the next start or via *Restart now*. Can be turned off in
  *General*. Uninstalling removes the autostart entry. *About* shows the update status and links
  to the source code.
- Resilient settings storage: atomic writes, backup, quarantine of corrupt files.
- Local log files without URLs or event contents. No telemetry.
- Demo mode (`--demo`) with generated sample calendars; it runs next to the normal instance and
  never touches the autostart entry.
- GitHub Actions: CI for every push, a release workflow for version tags, and a manual
  installer build for testing that publishes nothing.
- *About → How this app is made*: open statement that the app is written by AI (Claude Code)
  under the maintainer's direction, with the models used, the token count and the technology.
- Tooling: icon generator and Claude token counter (now also records which Claude models were
  used).
