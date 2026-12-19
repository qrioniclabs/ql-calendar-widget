# Contributing

Thanks for your interest in ql Calendar Widget!

- **Bugs and ideas:** open an issue. For bugs include the Windows version, the app version (About
  page) and, if relevant, the log file from `%LOCALAPPDATA%\qrionic labs\ql Calendar Widget\logs`.
  Logs contain no calendar addresses or event contents, but please check them before posting
  anyway.
- **Never post your secret calendar address** in an issue. For parsing problems, reduce the
  `.ics` to a minimal anonymised example.
- **Security issues:** see [docs/SECURITY.md](docs/SECURITY.md). Report them privately.

## Pull requests

1. Read [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).
2. Keep logic in `Core` and add tests there. `App` stays a thin UI layer.
3. `dotnet build` must pass without warnings, and `dotnet test --project tests/Qrionic.CalendarWidget.Core.Tests` must pass.
4. Add every new UI string to **all** of `Strings.resx`, `Strings.de.resx` and `Strings.fr.resx`.
5. Update `CHANGELOG.md` (section *Unreleased*) and the docs if behaviour changes.
6. Only add dependencies whose licence allows commercial use and redistribution (MIT, Apache-2.0,
   BSD, …). List them in `THIRD-PARTY-NOTICES.md`. No copyleft (GPL/LGPL/AGPL) and no
   "free for non-commercial use" licences.
7. Only add original artwork or artwork under a permissive licence (for example CC0 or MIT).

By contributing you agree that your contribution is licensed under the MIT license of this
project.

Code style: see `.editorconfig`. C# latest, nullable enabled, file-scoped namespaces, comments
and docs in English. The brand is always written in lowercase: **qrionic labs**.
