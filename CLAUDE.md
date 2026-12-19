# CLAUDE.md

Guidance for Claude Code (and other AI assistants) working in this repository.

## Project

**ql Calendar Widget** by **qrionic labs**. The brand is ALWAYS lowercase: "qrionic labs", "ql".
It is a Windows 10/11 desktop agenda widget: WinUI 3 (Windows App SDK 2.x), .NET 10,
unpackaged and self-contained, MIT licensed, open source. The UI is English, German and
French. Code, comments, docs and the changelog are in English.

The name is deliberately provider-neutral ("Calendar", not "Google"), because more calendar
providers will follow.

## Commands

```powershell
dotnet build ql-calendar-widget.slnx
dotnet test --project tests/Qrionic.CalendarWidget.Core.Tests      # MTP runner (global.json); VSTest syntax does not work
dotnet run --project src/Qrionic.CalendarWidget.App -- --demo      # sample calendars, separate settings
dotnet run tools/count-claude-tokens.cs                            # update token ledger + README line
dotnet run tools/generate-icon.cs                                  # regenerate icon/logos
```

To stop a test instance: `Get-Process ql-calendar-widget | Where-Object Path -like "$PWD\*" | Stop-Process` (from the repo root).
A second start of the exe only signals the running instance, which opens its settings.

## Architecture rules

- `Core` (net10.0, no UI types) holds all logic and is unit-tested. `App` holds views, view
  models and Win32 interop only. New logic goes to Core and gets tests.
- Time model: occurrences are local **wall-clock** `DateTime` (Kind Unspecified), with exclusive
  end. Don't mix in `DateTimeOffset` in agenda code.
- `CalendarSyncService` publishes immutable `SyncSnapshot`s; UI reads the latest one.
- UI strings: add every key to `Strings.resx`, `Strings.de.resx` AND `Strings.fr.resx` (a test
  enforces parity).
  XAML: `{svc:Loc Key=…}`.
- Visual values come from tokens in `Themes/Default.xaml` (`Widget.*`), never literals.
- Interop is hand-written (`LibraryImport`, `UnmanagedCallersOnly`). Don't add packages for it.

## Security & privacy rules (non-negotiable)

- A calendar address is a secret. Never log it: use `Redaction.ForLog` (scheme and host only).
  Never show it in clear text (`Redaction.ForDisplay`). Store it only via `ISecretProtector`
  (DPAPI).
- Never log event titles, descriptions or exception messages. The file logger writes exception
  type and stack only.
- HTTPS only. Validate with `IcsUrlValidator`. Open links only via `AppInfo.TryOpenWebLink`
  (http/https).
- Calendar text is untrusted: pass it through `TextSanitizer`. Never render it as HTML.
- No telemetry and no network calls except calendar downloads (and later, explicit
  user-configured APIs).
- Don't put personal data of the maintainer into code, docs, commits or external requests.

## Code quality

- `TreatWarningsAsErrors` with `AnalysisLevel latest-recommended`. Fix warnings. Disable a rule
  only in `.editorconfig`, with a reason.
- Nullable enabled, file-scoped namespaces, C# latest. CommunityToolkit.Mvvm partial
  properties for `[ObservableProperty]`.
- Tests: xUnit v3, plain `Assert`. No FluentAssertions (commercial licence since v8).

## Licensing

Only dependencies and assets that allow commercial use and redistribution (MIT, Apache-2.0,
BSD, CC0). No copyleft and no non-commercial licences. Record each one in
`THIRD-PARTY-NOTICES.md`. The look is inspired by modern agenda widgets but must stay original:
don't copy other products' designs, assets or code.

## Process

- Update `CHANGELOG.md` (Keep a Changelog, *Unreleased*) for user-visible changes.
- Versions are CalVer like Home Assistant: `YEAR.MONTH.PATCH` (no leading zero), pre-releases
  `-beta.N`. Set only in `Directory.Build.props`. Rules in `docs/DEVELOPMENT.md#versioning`.
- Update docs in `docs/` when behaviour or settings change.
- Ask the maintainer before architectural decisions (new dependencies, new projects, storage
  format changes, OAuth or AI integration design).
- Commit only when asked.

## Roadmap context

Next steps: Google OAuth (system browser + PKCE + loopback, minimal scopes, DPAPI-stored
tokens), event colours via the API, creating/duplicating events, reminders, and an AI
prompt button against an OpenAI-compatible endpoint (the maintainer uses IONOS AI Model Hub).
For AI, drafts are always confirmed by the user before an event is created.
