# Known limitations

These are the known gaps in version 2026.12. Most of them are planned to be addressed.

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
- **Work and school accounts:** administrators can disable secret addresses (Google Workspace) and
  calendar publishing (Microsoft 365). Then the widget cannot read that calendar until sign-in is
  supported.
- **Outlook and iCloud need a published calendar.** Their address only exists after you publish the
  calendar or make it public. Anyone who has the address can read it. Private access with a sign-in
  is not supported yet.
- **Open in Google Calendar** works for events created in Google. For invitations that were
  imported from other systems (Outlook, iCloud, …), Google uses an internal id that the iCal
  feed does not contain. For those the day view opens instead. With several Google accounts
  signed in, links of shared (group) calendars open in the browser's default account.
- **Attendee status** (accepted/declined) and conferencing details are not shown.
- Floating times (without a time zone) are shown as local time, as the standard specifies.

## AI assistant

- **Planned, not working yet.** The settings page (*Settings → AI*) shows what is coming, greyed out.
  The toolbar has no AI button, and nothing is sent to any service.

## Desktop integration

- **Stays on the desktop layer by keeping itself at the bottom of the window stack.** With
  *Show desktop* (<kbd>Win</kbd>+<kbd>D</kbd>) it briefly raises itself so it stays visible.
  Third-party shell replacements and virtual-desktop tools may behave differently.
- **Shortcuts that Windows or another program already uses** cannot be registered (Windows gives
  each combination to one program only). The settings show this; choose another combination.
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
- Releases are built for x64. On ARM64 PCs they run through the emulation in Windows 11; a native
  ARM64 build is possible from source. There is no 32-bit version.
- The self-contained build is relatively large, because the .NET runtime and Windows App SDK
  are bundled so nothing has to be installed.

## Localisation

- UI languages: English, German and French. Date and time formats support any Windows culture.
