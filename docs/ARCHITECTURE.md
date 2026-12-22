# Architecture

## Overview

```
┌────────────────────────── Qrionic.CalendarWidget.App (WinUI 3) ──────────────────────────┐
│ Program/App (composition root, single instance, tray, autostart)                         │
│ Views: WidgetWindow · SettingsWindow · SourceDialog        Themes/Default.xaml (tokens)  │
│ ViewModels: WidgetViewModel → DayViewModel → Event/NowMarker items · SettingsViewModel   │
│ Interop: DesktopPinner (z-order) · TrayIcon (Shell_NotifyIcon) · GlassBackdrop (acrylic) │
│ Theming: AppTheme (light/dark) · ThemeApplier (theme values → Widget.* tokens)           │
│ Services: SettingsService · UpdateService (Velopack) · ReminderService (toasts)          │
│           AppInfo · Loc · DemoMode                                                       │
└──────────────────────────────────────────┬───────────────────────────────────────────────┘
                                           │ plain .NET API, no UI types
┌──────────────────────────── Qrionic.CalendarWidget.Core (net10.0) ───────────────────────┐
│ Sync: CalendarSyncService ─► IcsFetcher (HTTP) ─► CalendarCache (DPAPI)                  │
│ Ics: IcsCalendar (Ical.Net wrapper, recurrence expansion, COLOR) · CssColor              │
│ Agenda: AgendaBuilder (occurrences → days/entries, multi-day parts, now marker)          │
│ Links: GoogleCalendarLinks (event → web UI) · WebsiteLinks · Collections: ListMerge      │
│ Reminders: ReminderPlanner (alarms → due reminders) · ReminderStateStore (JSON)          │
│ Settings: AppSettings · SettingsStore (atomic JSON) · SettingsNormalizer                 │
│ Theming: ThemeTokens (whitelist) · ThemeParser (safe XML) · ThemeLibrary (built-in+user) │
│ Security: SecretProtector (DPAPI) · IcsUrlValidator · AiEndpointValidator · Redaction    │
│ Formatting: DisplayFormatter (culture/12h/24h) · TextSanitizer                           │
│ Localization: Localizer + Strings.resx / .de / .fr · Logging: FileLoggerProvider         │
└──────────────────────────────────────────────────────────────────────────────────────────┘
```

**Core** contains every rule that can be tested without a UI: parsing, recurrence, agenda
layout, sync, security, formatting and settings. It is covered by
`tests/Qrionic.CalendarWidget.Core.Tests` (xUnit v3). **App** is a thin WinUI shell: views,
view models and Win32 interop.

## Data flow

1. `SettingsService` loads `settings.json` and decrypts calendar addresses on demand
   (`BuildSourceDefinitions`).
2. `CalendarSyncService.Configure(definitions, interval)` diffs the sources: new ones are
   loaded from the encrypted cache immediately, removed or changed addresses drop their cache.
3. A single background loop syncs all enabled sources every *n* minutes, or when woken by
   `RequestRefresh()` (button, network back, resume from sleep). `IcsFetcher` does conditional
   GETs (ETag/Last-Modified), retries transient errors with backoff, and validates the content.
4. Each successful download is parsed into an `IcsCalendar`, cached encrypted, and published
   as an immutable `SyncSnapshot` (`SnapshotChanged` event, read-latest semantics).
5. `WidgetViewModel` expands occurrences for the visible window (cached per snapshot, window
   and time zone), runs `AgendaBuilder.Build` and applies the result to the
   observable collections **in place** (`Core/Collections/ListMerge`): days and rows are matched
   by key; rows whose content is unchanged only get their live values updated (now line,
   progress, past/ongoing). Nothing is re-created when only time passes, so the list does not
   flicker or lose its scroll position. A 30-second clock re-renders "now".

6. `ReminderService` (App) re-plans reminders when a snapshot or the settings change and every
   10 minutes: `IcsCalendar` maps `VALARM`s (display/audio; relative to start or end, or
   absolute) onto `CalendarEventInfo.Alarms`; `ReminderPlanner` turns occurrences into reminder
   moments (with the default reminder for timed events without alarms) and, on a 20-second
   clock, decides which are due against `ReminderStateStore`. Due reminders are shown with the
   Windows App SDK `AppNotificationManager` (reminder scenario, Snooze/Dismiss, reminder sound)
   and marked done at once; Snooze stores the time to come back. Keys are SHA-256 hashes of
   source, UID, occurrence start and alarm, so moving an event reminds again.

## Time model

Occurrences are converted to **wall-clock time in the local time zone** (`DateTimeKind.Unspecified`)
right after recurrence expansion. All agenda logic (day buckets, "now", multi-day parts) works
on wall-clock values; end times are exclusive. All-day events keep their date semantics and are
never shifted by time-zone conversion.

## Desktop integration

- **Window:** a borderless `OverlappedPresenter` window, hidden from the taskbar and Alt+Tab.
- **Desktop layer:** `DesktopPinner` subclasses the window and rewrites `WM_WINDOWPOSCHANGING`
  so the window always stays at `HWND_BOTTOM`. A `WinEvent` hook on foreground changes detects
  *Show desktop*, which lifts the shell's `WorkerW`/`Progman` window above all others. The widget
  is then raised until another app is activated. Focus events arrive in no reliable order, so the
  real window stack is read on each event and again up to 1.2 seconds later;
  `Core/Desktop/DesktopLayerPolicy` decides, and never leaves the widget below the desktop.
  *Why not re-parent into `WorkerW`?* It is undocumented, breaks with Explorer restarts and
  WinUI's composition, and offers no benefit for an agenda widget.
- **Glass:** a custom `SystemBackdrop` with `DesktopAcrylicController` and an input-active
  configuration forced to `true`, so the acrylic does not turn opaque while the widget is not
  focused (which is always the case for a desktop widget).
- **Shortcut:** `HotkeyListener` registers the global shortcut with `RegisterHotKey` and receives
  `WM_HOTKEY` through a second subclass of the widget window. `HotkeyService` keeps it in step
  with the settings and reports a combination that another program already holds. Parsing and
  validation (`Core/Input/Hotkey`) are unit-tested.
- **Tray:** a minimal own `Shell_NotifyIcon` implementation (version 4) with a message-only
  window. It re-registers after Explorer restarts (`TaskbarCreated`).

## Settings & persistence

- JSON with a source-generated `System.Text.Json` context (trimming/AOT-friendly).
- Writes are atomic (`*.tmp` + `File.Replace` with `.bak`). The UI debounces saves (500 ms).
- `SettingsNormalizer` repairs out-of-range values instead of failing; schema version for
  future migrations.

## Localisation

`Localizer` wraps resx resources (neutral = English, `de`, `fr`). XAML uses the `{svc:Loc Key=…}`
markup extension. When the language changes, the widget re-renders and the settings window is
recreated, which keeps the XAML simple, with no binding to every string. Date/time formatting is
separate (`DisplayFormatter`) and follows the *format culture*, which can differ from the UI
language.

## Decisions (ADR-style, short)

| Decision | Reason |
| --- | --- |
| WinUI 3, unpackaged, self-contained | Native Fluent look (acrylic, Mica), no runtime installation, simple ZIP distribution; MSIX can be added later |
| Ical.Net for parsing/recurrence | Mature, MIT, handles RRULE/EXDATE/RECURRENCE-ID and time zones |
| iCal secret address first, OAuth later | Works without registering an app with Google and without consent screens; OAuth needs verification for public distribution |
| DPAPI (CurrentUser) for secrets | Built into Windows, no key management, protects copies/backups of settings |
| Core library without UI | Testability, possible future frontends (e.g. other widget hosts) |
| Own tray/z-order interop instead of packages | Small, auditable, no extra dependencies or licences |
| Velopack + GitHub Releases for the portable ZIP and updates | MIT, no admin rights, portable copies update themselves, an installer can be switched on again (`--noInst`), delta updates, works with unpackaged self-contained WinUI apps, release pipeline fully on GitHub; MSIX/Store remain possible as extra channels |
| Windows notifications for reminders | Native look, stays until acted on, respects Do not disturb and the notification centre, part of the Windows App SDK already used (no new package); an own popup would duplicate all of that |
| Reminder state in its own `reminders.json` (LocalAppData) | Changes often and belongs to this PC, unlike the roaming settings; tiny, readable, no database package |
| Visual themes as a small XML token format, not XAML files | User themes are shareable and therefore untrusted: loading XAML from disk could pull in arbitrary objects, resources and URIs. A validated whitelist keeps themes to looks only, and the same format serves built-in themes |
| No DI container | The composition root is ~100 lines; a container adds no value yet |

## Extension points (planned)

- `CalendarSourceKind` is an enum so that new source types (Google API, CalDAV, Microsoft
  Graph) can sit next to `IcsUrl`; `SourceDefinition` is what the sync service consumes.
- Visual themes: more tokens can be added to `ThemeTokens` (Core) and `Default.xaml`; built-in
  and user themes pick them up without format changes (see [THEMING.md](THEMING.md)).
- The AI prompt feature will live in Core (`IEventDraftService` against any OpenAI-compatible
  endpoint), with the API key protected by DPAPI and explicit confirmation before an
  appointment is created.
