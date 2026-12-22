# Development

## Prerequisites

- Windows 10 1809+ or Windows 11 (x64 or ARM64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.10`)
- Optional IDE:
  - **Visual Studio 2026 Community** with the *WinUI application development* workload
    (XAML designer/hot reload, debugger), or
  - **VS Code** with the *C# Dev Kit* extension.

Git is needed for contributing. Nothing else is required: NuGet restores the Windows App SDK.

## Build, run, test

```powershell
# from the repository root
dotnet build ql-calendar-widget.slnx
dotnet test --project tests/Qrionic.CalendarWidget.Core.Tests
dotnet run --project src/Qrionic.CalendarWidget.App               # your real settings
dotnet run --project src/Qrionic.CalendarWidget.App -- --demo     # sample data, separate settings
```

Tests run on **Microsoft Testing Platform** (configured in `global.json`). Use
`dotnet test --project …`, not the old VSTest syntax.

Warnings are errors (`TreatWarningsAsErrors`, `AnalysisLevel latest-recommended`). Fix them
rather than suppress them. Project-wide exceptions live in `.editorconfig`, each with a reason.

## Demo mode

`--demo` starts the app with:
- two generated calendars ("Personal", "Work"), relative to *today*. They include all-day,
  multi-day, recurring, ongoing and past events, an event colour (`COLOR`) and a long
  description with a link;
- an in-process HTTP handler (`https://demo.invalid/…`), so there is no network access;
- separate settings and cache under `%LOCALAPPDATA%\qrionic labs\ql Calendar Widget\demo`.

Use it for screenshots, UI work and manual testing. Your real settings are never touched, the
autostart entry is never modified, and the demo has its own single-instance slot, so it runs
next to your normal widget. `--raise` additionally keeps the widget above other windows and
the hover toolbar visible, so both can be captured.

## Releasing

Releases are built by GitHub Actions (`.github/workflows/release.yml`) with
[Velopack](https://velopack.io): portable ZIP (`…-Portable.zip`), full and delta update packages,
published as a GitHub release. The app checks these releases for updates.

1. Set `<Version>` in `Directory.Build.props` (see [Versioning](#versioning)) and move the
   *Unreleased* changelog entries under that version.
2. Commit, then tag and push: `git tag 2027.1.0` and `git push origin main 2027.1.0`.
3. The workflow checks that tag and `<Version>` match, runs the tests, publishes, packs and
   uploads. The release text is the version's section of `CHANGELOG.md` (the workflow stops if
   there is none). Pre-release versions (`-beta.N`) become GitHub pre-releases and are only offered to
   installed pre-release versions.

The repository must be **public** for the app to see new releases (the app queries GitHub
without a token).

**Test package without publishing:** run the *Release* workflow manually (*Actions → Release →
Run workflow*). It builds and packs the current branch and attaches the portable ZIP and
the update packages as a workflow artifact (kept 14 days). It creates no tag and no release.
Test copies will not find updates while the repository is private.

Local packaging test (needs `dotnet tool install -g vpk`):

```powershell
dotnet publish src/Qrionic.CalendarWidget.App -c Release -r win-x64 -o publish/win-x64
vpk pack --packId ql-calendar-widget --packVersion 2026.12.0-beta.3 --packDir publish/win-x64 `
  --mainExe ql-calendar-widget.exe --packTitle "ql Calendar Widget" --packAuthors "qrionic labs" `
  --icon assets/app.ico --noInst --outputDir releases
```

Updates only run in a packed copy (portable ZIP). Dev builds (`dotnet run`) and `--demo` never check for
updates and never change the autostart entry.

## Versioning

Calendar versioning like Home Assistant: **`YEAR.MONTH.PATCH`**.

| Version | Meaning |
| --- | --- |
| `2026.12.0` | Feature release, published in December 2026 |
| `2026.12.1`, `2026.12.2` | Bug-fix releases of that feature release |
| `2027.1.0-beta.1` | Pre-release of the next feature release |

- The month has no leading zero (`2027.1.0`, not `2027.01.0`), as in Home Assistant.
- The version names the month of the **feature release**. Fixes keep that month even when
  published later (`2026.12.3` may come out in January).
- At most one feature release per month. Without new features, no new month version.
- Pre-releases use `-beta.N` instead of Home Assistant's `b0`, because .NET/NuGet and Windows need
  SemVer-compatible suffixes.
- Changes that require action from users (for example a settings migration or a removed option)
  are listed under **Breaking changes** in the changelog.
- The only place to change the version is `<Version>` in `Directory.Build.props`. Git tags use
  the same format (`2026.12.0`).

## Repository layout

```
src/Qrionic.CalendarWidget.Core   UI-free logic (net10.0) – everything testable
src/Qrionic.CalendarWidget.App    WinUI 3 app (views, view models, Win32 interop)
tests/…Core.Tests                 xUnit v3 tests for Core
tools/                            generate-icon.cs, count-claude-tokens.cs, token-ledger.json
.github/workflows/                ci.yml (build + test), release.yml (Velopack release on tag)
assets/                           app.ico, app logos (generated), qrionic labs logo (original artwork)
docs/                             documentation
```

## Tools

| Command | Purpose |
| --- | --- |
| `dotnet run tools/generate-icon.cs` | Re-renders `assets/app.ico`, the logo PNGs and `assets/logo.svg` from flat shapes. After a change, also rename `app-icon-N.png` (csproj, `AppInfo`, `SettingsWindow.xaml`): Windows caches the taskbar and notification icon by path |
| `dotnet run tools/count-claude-tokens.cs` | Updates `tools/token-ledger.json` and the token line in `README.md` |

The token ledger keeps the highest count seen per Claude Code session, because Claude Code
deletes old transcripts after about 30 days. Run it before each release and commit the ledger.
The About page shows the total from the embedded ledger.

## Localisation

Strings live in `src/Qrionic.CalendarWidget.Core/Localization/Strings.resx` (English, neutral),
`Strings.de.resx` and `Strings.fr.resx`. Every key must exist in all of them, with the same
placeholders. A test checks this. Use them in XAML with
`{svc:Loc Key=Some_Key}` and in code with `localizer["Some_Key"]` / `localizer.Format(…)`.
Key prefixes group strings by screen (`Agenda_`, `Settings_`, `Source_`, `SyncError_`, …).

## Manual test checklist (before a release)

- First start without settings → settings window opens; add a Google secret address, a published
  Outlook calendar (ICS link) and a public iCloud calendar; test each connection.
- Install the previous version, publish the new one → the app updates itself.
- Widget: today/tomorrow labels, all-day and multi-day, "now" line moves, refresh button,
  details flyout with link.
- <kbd>Win</kbd>+<kbd>D</kbd> keeps the widget visible; clicking another app sends it back down.
- Restart Explorer (Task Manager) → tray icon comes back.
- Switch light/dark, high contrast, language, 12/24 h, text size, glass tint.
- Lock/unlock, move/resize, restart → placement restored. Unplug a monitor.
- Offline start → cached agenda plus a status hint. Network back → refresh.
- Sleep/resume → agenda refreshes.
- Second start → settings of the running instance open.
