# Security & privacy

ql Calendar Widget handles one real secret, the calendar address, and personal data, your
appointments. This document describes how both are protected, what was reviewed, and what
remains out of scope.

## Reporting a vulnerability

Please do not open a public issue for security problems. Write to info@qrioniclabs.com and allow
reasonable time for a fix.

## Threat model in short

| Asset | Threat | Protection |
| --- | --- | --- |
| Secret iCal address (equivalent to read access to the calendar) | Leaks via settings file, backups, cloud sync, logs, screenshots, network | DPAPI encryption, never logged, masked in UI, HTTPS only |
| AI service key (optional) | Leaks via settings file, backups, logs, screenshots | DPAPI encryption, never logged, never shown again after saving |
| Appointment contents | Leaks via cache, logs, crash reports | Encrypted cache, no content in logs, no telemetry |
| The PC | Malicious calendar content (huge files, crafted HTML, links) | Size/time limits, text sanitising, only http(s) links opened, only on click |

Out of scope: malware running as the same Windows user (it can read anything the user can,
including DPAPI-protected data), and a compromised calendar provider.

## Authentication & authorisation

- Version 2026.12 has **no accounts and no sign-in**. Access to a calendar is granted solely by
  the provider's secret address ("capability URL"). Whoever holds it can read the calendar,
  so the app treats it like a password.
- The app needs **no administrator rights** (`asInvoker` manifest). Autostart uses the per-user
  `Run` key.
- The single-instance mutex and the activation event live in the per-session `Local\` namespace.
  The only thing the event can trigger is opening the settings window.
- A future Google sign-in (OAuth) will use the system browser with PKCE and a loopback redirect
  (no embedded web view), the narrowest possible scopes, and refresh tokens stored with DPAPI.

## Secret handling

- **Encryption at rest:** calendar addresses are encrypted with Windows DPAPI
  (`CurrentUser` scope plus app-specific entropy) before they are written to `settings.json`
  (prefix `dpapi1:`). Copying the settings file to another PC or user account does not expose
  the address.
- **AI key:** encrypted the same way. The password box is emptied as soon as the key is saved, and
  the stored key is never decrypted into the form. *Remove key* deletes it.
- **In the UI:** addresses are shown masked (`calendar.google.com/…••••/basic.ics`). The last part
  is only shown if it is a generic file name, because iCloud and Nextcloud put the secret there. The input
  is a password box. When you edit a calendar, the stored address is never decrypted into the
  form: leave it empty to keep it.
- **In logs:** only scheme and host (`https://calendar.google.com`) are ever written. The
  file logger writes exception *types and stack traces only*, because exception messages can
  contain URLs.
- **On the network:** `https://` only. `http://` is refused, and .NET refuses HTTPS→HTTP
  redirects. Addresses with embedded credentials (`user:pass@`) are refused. No cookies are
  stored. The User-Agent names only the app and its version.

## Input validation

| Input | Validation |
| --- | --- |
| Calendar address | Length limit; absolute URI; scheme `https` (or `webcal` → `https`); no user info; known-wrong Google links (embed/page) refused with an explanation |
| AI service address | `https` only; no user info, query or fragment; at most 500 characters. Anything else is not saved |
| Calendar download | 30 s timeout, 25 MB limit enforced on the *decompressed* stream (protects against decompression bombs), HTML error pages detected, parser errors contained per calendar |
| Calendar content | Event text is plain text: HTML is converted to text, control and bidirectional-override characters are removed, length is capped. Nothing is rendered as HTML or executed. |
| Links in events | Only `http`/`https` are opened, only on an explicit click, and the target host is shown on the button. `file:`, `javascript:` and custom protocols are ignored. |
| Google Calendar links | Built from the calendar id (the account address in the feed's path) and the event UID. The secret part of the feed address is never put into the link (unit-tested). |
| Colours | Parsed strictly (`#RGB`, `#RRGGBB`, `#RRGGBBAA`, CSS colour names). Anything else falls back to the calendar colour. |
| Recurrences | Expansion is limited to the visible window and to 5000 occurrences |
| `settings.json` | Strict JSON. Values are clamped to valid ranges; at most 50 calendars; corrupt files are quarantined and the backup is used |
| Cache files | Bound to the address via a hash; unreadable or foreign cache files are ignored |
| Theme files (`themes\*.xml`) | Not XAML: a fixed whitelist of tokens with typed, range-checked values. DTDs and external entities are prohibited (no XXE, no entity expansion), 64 KB and 50 files at most, font values must be plain font names (no `ms-appx:`, paths or `#`), names are stripped of control characters. Bad entries are skipped and logged without their values. Details in [THEMING.md](THEMING.md#security). |

## Privacy

- **No telemetry**, no analytics, no crash upload. Network traffic: the download of your
  configured calendars and, in the installed app, an update check against the project's GitHub
  Releases (shortly after start, then every 12 hours). The update check sends nothing but a
  normal HTTPS request (IP address and user agent are visible to GitHub). It can be turned off
  under *General → Check for updates automatically*.
- **Updates** come only from the project's own GitHub Releases over HTTPS and are applied by
  Velopack. Releases are built by GitHub Actions from the tagged source. Code signing is planned
  (see accepted risks).
- The **cache** (last successful download, for offline use) is DPAPI-encrypted in
  `%LOCALAPPDATA%`.
- **Reminders** are shown by Windows on this PC only. Their text (title, time, place, calendar
  name) is plain text, never markup. `reminders.json` stores only hashed keys and times, no
  calendar text. Whether reminder text appears on the lock screen follows the Windows
  notification settings.
- **AI assistant:** planned. Its settings are visible but locked, and this version makes no request
  to any AI service.
- **Support links** (*About*: PayPal, Ko-fi) only open the respective page in your browser; the
  app itself makes no request to these services.
- **Logs** stay local, are rotated (7 days, 2 MB/day) and contain no URLs, event titles or
  descriptions.
- Removing a calendar deletes its cache. Uninstalling (Windows *Installed apps*) removes the app and
  the autostart entry; for the portable version, delete its folder. The two data folders stay
  until you delete them (see [CONFIGURATION.md](CONFIGURATION.md)).

## Review log

### 2026.12.0-beta.2 (2026-12-21)

- Fixed: the masked address in the settings showed the end of its last path segment. For iCloud and
  Nextcloud that segment is the secret. Only generic file names are shown now (unit-tested).
- Checked before publishing the repository: the full Git history (contents, images, commit messages,
  author data) contains no keys, passwords, real calendar addresses or local paths.

### 2026.12.0-beta.1 (2026-12-18)

The review covered authentication/authorisation, input validation, secret ("password")
handling and privacy across `Core` and `App`. Findings and fixes:

- Fixed: the handler for unhandled UI exceptions logged `Exception.Message`, which could contain
  a URL or event text. It now logs type and stack only, like every other log site.
- Fixed: the HTTP client kept cookies in memory. They are now disabled (stateless downloads).
- Hardened: the "Open link" button in event details shows the target host and the full link as
  a tooltip, so links in shared invitations cannot disguise their destination.
- Added: a refresh after waking from sleep, so the widget does not show a stale agenda.
- Verified: no URL or event content reaches a log call. The validator rejects
  `http:`, `file:`, `javascript:` and user-info URLs (unit-tested). The size limit is applied
  after decompression. Autostart quotes the executable path. No admin rights are required.

Accepted risks:
- DPAPI protects against offline copies, not against malware running as the same user.
- Releases are not yet code-signed (SmartScreen warning; integrity relies on the download
  source).
- The secret iCal address itself is a long-lived bearer secret by design of the provider. If
  it leaks, reset it in Google Calendar, or stop publishing the calendar in Outlook or iCloud.
