# Port note: CRM-1 (the CRM module: contacts, the timeline and the inbox)

Why: package CRM-1 (API-3 in [the API mode's packages](../specs/openpms-api-mode.md), section 8) of [the CRM](../specs/crm.md), on API-0's
connection. Design: [crm.md](../specs/crm.md), section 11; reviewed once by a read-only reviewer (17 findings, applied before the code: section
11.9). The owner's answers of 2026-11-29 (polling only while the user is active; NAudio) and the API's answers to CRM-1's six questions
(section 11.8) are applied. How-to: [work leads and the follow-up inbox in the CRM](../how-to/use-the-crm.md).

## What it does

- **The CRM module** (`EnumModuleType.Crm`, after Manage, so the other modules' numbers stay): a WPF control (`CtrlCrm`, WpfControlsOD) in a
  WinForms host of one `ElementHost` (`ControlCrm`), with Contacts, Inbox, Calls and Voicemail tabs and a status banner. It is there only when
  the computer has an OpenPMS API address, the server serves the core communication operations, and the user has Communication Contacts;
  otherwise nothing of it shows and nothing is sent. Its module-bar button takes no slot while hidden, so the bar and the signal grid stay
  where they were. A user whose last module was the CRM logs back on to the first module they may open.
- **The windows** (WPF, `WpfControlsOD/Frms/Crm`): the contact window (card and timeline; one per contact; can be minimised, maximised
  and resized), patient matches (Link, Other patient, Make new patient), the patient's Communication window (from the Family and Chart
  modules' toolbars), the note (with its earlier versions), the inbox actions (Handled, Not a fit, Put in inbox), Add contact, the merge
  picker, and Setup > CRM (the two refresh settings, Setup permission). Every API call runs off the UI thread with the window disabled;
  writes are disabled while the API is not answering or the session ended; the contact for callers with no caller ID is read only.
- **The main window** (`FormOpenDentalCrm.cs`, `CrmHost`): at each sign-in the check runs on a background thread; a sign-in generation drops
  any result of an earlier sign-in; the host stops before the API session ends at log off and exit. The toolbar's **Inbox (n)** shows the
  count of contacts waiting, in its text (until 2026-12-21 the count was in the button's `NotificationText`, which the toolbar draws for
  drop-down buttons alone, so it was never seen), and opens the module's Inbox tab. The refresh is behind one seam (`ICrmRefreshTrigger`, today
  `PollingRefreshTrigger`): every 60 seconds by default (`CrmRefreshSeconds`), and only while the user was active in the last 10 minutes
  (`CrmPollActiveMinutes`), so an idle computer lets its API session end (owner, 2026-11-29). CRM-1 kept the two settings as the preference
  rows `ForkCrmRefreshSeconds` and `ForkCrmPollActiveMinutes`; since [FORKSET](FORKSET.md) they are rows of the program's own settings table
  `forksetting`, read once per refresh.
- **Playback** (`NAudioSoundOutput`, behind `ICommSoundOutput`): NAudio.Wasapi 3.3.0 (MIT; with NAudio.Core and System.Numerics.Tensors
  9.0.0) decodes a recording or voicemail with Media Foundation from memory and plays it through WASAPI, on its own device. Nothing is written
  to a file. The packages are in the offline package folder and `Directory.Packages.props`; the lock files of the program and of the 35
  projects that reference it were written again by the lane's restore (additions only); THIRD-PARTY-NOTICES.txt names them.
- **The API's answers, read before the pin moves** (`CommExtras`, hand-written partial declarations with `[JsonExtensionData]` beside the
  generated file): the derived Contacted and Booking facts and the Source (their columns and filter appear when the server sends them), a
  call's or voicemail's ContactName, and a list item's own ETag (a contact opened from the list is then not read twice). When the pin moves,
  `CommExtras` is the one place that changes.
- **The client layer** (from the first CRM-1 commits): the 27 communication operations generated at API-0's pin, `CommClient` (the window's
  own ETag on every update, a client bound to its user), media answers, the CRM's messages, and the logic out of the windows.

## Tests

- `tests/OpenPmsApiTests`: the fake API's communication part and `CommClientTests` (availability, the client refused after a user switch,
  list and search, create, update with only changed fields and cleared ones as null, the window's own ETag and 412, classify, merge, the
  timeline's paging and refresh, notes, make and link patient, the inbox with the server's SeenAt and the clocks apart, recordings and
  voicemail, the log); `CommLogicTests` (the card's checks, the update's JSON, the settings and the activity gate, the badge, permissions,
  audio checks and the player, the words, the extras read when the server sends them and not otherwise, the status banner, the 403 text);
  `CrmWindowGallery`: the layout audit of the module and every window in 19 states (every control inside its container, no overlap, no text
  cut), everywhere; the gallery and the how-to pictures opt-in.
- `tests/UiRefreshTests/CrmModuleBarTests`: the module bar's height with the CRM hidden is the seven modules' height, as before; shown, one
  more slot; another hidden module keeps its slot. `ControlCrm` is on the layout grid's list (slice 16, laid out by code).

## The gallery

Drawn on 2026-11-29 on the connected desktop, one state after another, at 100% and 150%: `crm-<state>-<100|150>.png` (19 states: the
module's four tabs and its contacts with the derived facts; the contact window as a lead, a linked patient and the contact for callers with
no caller ID; patient matches; the Communication window with contacts and with none; a new and an edited note; the three inbox actions; Add
contact; the merge picker; Setup > CRM), kept outside the repository for the owner's review. The windows are new, so there is no "before".
The audit of the first drawing found: the dialogs had a band of empty space above their buttons (each made 8 px, as the grid says); with
the derived facts the contacts' columns were wider than a narrow module and the last column was squeezed (fixed widths and a horizontal
scroll bar then); and the grids' dynamic columns were drawn before their sizing timer ran (the gallery now lets it run, as the screen does).
The second drawing has none of these. The how-to pictures are `docs/screenshots/howto-crm-inbox.png`, `howto-crm-contact.png` and
`howto-crm-make-patient.png`, at 100% (CRM-1b drew them again and replaced the last with `howto-crm-add-to-open-pms.png`).

```powershell
$env:OPMS_CRM1_GALLERY = "$env:TEMP\crm1-gallery"     # crm-<state>-100.png and -150.png; OPMS_CRM1_STATE draws one state only
$env:OPMS_UI_DOC_SCREENSHOTS = "docs\screenshots"     # the how-to pictures
vstest.console.exe tests\OpenPmsApiTests\bin\Debug\OpenPmsApiTests.dll /Platform:x64 /TestCaseFilter:"FullyQualifiedName~CrmWindowGallery"
```

No approval was added to `tests/WindowChecksTests/UiApproved/approved.tsv`: the owner reviews the gallery first.

## Not done here

- Texts (CRM-2); the softphone, who is calling and placed calls (CRM-3a, CRM-3b); click to call (CRM-3c: the contact window's **Call**
  button is the seam, disabled until it passes a dial action).
- The event stream: when the API serves it, an event-stream `ICrmRefreshTrigger` replaces the timer (crm.md 11.5, 11.8).
- Moving the pin to the API's next specification: the lead regenerates once at merge; `CommExtras` then reads the generated properties.
