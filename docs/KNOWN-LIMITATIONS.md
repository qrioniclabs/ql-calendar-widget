# Known limitations

Version 2026.12 is the first preview (MVP). These are the known gaps, most of them planned to be addressed.

## Calendar data

- **No per-event Google colours.** Google's iCal export does not contain the colours you assign
  to single events in Google Calendar. Events use their calendar's colour, unless the feed
  carries the standard `COLOR` property (some providers and tools do). Real event colours
  need the Google API, which is planned with sign-in.
- **Reminders come from the feed.** Only reminders that the calendar's iCal feed carries
  (`VALARM`) are known to the widget; providers differ in what they include. Events without one
  get the default reminder (*Settings → Reminders*). Changes to reminders arrive with the next
  refresh, and the widget must be running to remind you.
- **Read-only.** Creating, editing and duplicating appointments inside the widget need
  sign-in and are planned (*Settings → Calendars → Google account*, shown as "coming soon"). Until
  then, the **+** buttons open Google Calendar's "new event" form for the chosen day in the browser,
  and the pencil on an appointment opens it there for editing. These buttons only appear for
  Google calendars.
- **Google updates the secret address feed with a delay.** It can take from several minutes to a
  few hours for changes to show up, independent of the widget's refresh interval. This is a
  Google-side behaviour.
- **Workspace accounts:** administrators can disable secret addresses. Then the widget cannot
  read that calendar until sign-in is supported.
- **Open in Google Calendar** works for events created in Google. For invitations that were
  imported from other systems (Outlook, iCloud, …), Google uses an internal id that the iCal
  feed does not contain. For those the day view opens instead. With several Google accounts
  signed in, links of shared (group) calendars open in the browser's default account.
- **Attendee status** (accepted/declined) and conferencing details are not shown.
- Floating times (without a time zone) are shown as local time, as the standard specifies.

## AI assistant

- **Not working yet.** The settings page (*Settings → AI*) already stores an API address, a model
  and a key, and shows the AI button in the toolbar. Nothing is sent to the service so far.

## Desktop integration

- **Stays on the desktop layer by keeping itself at the bottom of the window stack.** With
  *Show desktop* (<kbd>Win</kbd>+<kbd>D</kbd>) it briefly raises itself so it stays visible.
  Third-party shell replacements and virtual-desktop tools may behave differently.
- The widget appears on **one virtual desktop** at a time, per Windows' normal rules for windows.
- **The tray icon's menu** is a classic Win32 menu. It follows the system's light/dark
  setting only partly.
- **Windows 10:** no rounded window corners, and the acrylic effect may fall back to a solid
  colour when *Transparency effects* are off or in battery saver mode. That is expected.
- Multi-monitor setups with different scaling work, but if a monitor is removed the widget
  is moved back onto a visible screen only on the next start.

## Security & distribution

- **The calendar address is bound to the Windows user and PC (DPAPI).** After moving to a new
  PC or restoring `settings.json` elsewhere, re-enter the address. Name, colour and the other
  settings are kept.
- **Not code-signed yet.** Windows SmartScreen shows a warning on first start.
- No auto-update. Check the releases page for new versions.
- Builds are x64 and ARM64 only (no 32-bit).
- The self-contained build is relatively large, because the .NET runtime and Windows App SDK
  are bundled so nothing has to be installed.

## Localisation

- UI languages: English, German and French. Date and time formats support any Windows culture.
