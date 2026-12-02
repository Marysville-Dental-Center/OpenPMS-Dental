# Port note: CRM-1c (the action strip at the top, and the inbox count after every action)

Why: the owner, 2026-12-02: "UI improvements in CRM: 1. action tool bar on the bottom too hard to find. Move to top 2. count for each
category doesn't get refreshed after action". Design: [crm.md](../specs/crm.md) section 12.16, on [CRM-1b](CRM-1b.md)'s module. How-to:
[work leads and the follow-up inbox in the CRM](../how-to/use-the-crm.md).

## What it does

- **The strips at the top** (`CtrlCrm`): Needs attention's strip (Lead, Patient, Spam, Business | Open | Mark handled, Not a fit) and
  Recently closed's (Reopen, Open) sit under the view row, directly above the list; the contact tabs' **Open** under the filters; Calls' and
  Voicemail's **Open contact**, **Play**, **Stop** under their filter row. Same buttons, same order; the tab order follows the screen.
- **Paging stays under the list** (12.15, answer 3; the website pages under its rows); More stays under Calls and Voicemail.
- **The boxes in place** open in the strip's own row, in its place: the box's label (as wide as its text), its field or fields, Done (Save),
  a new **Cancel**, and a refusal's message to the row's end (whole in its tool tip). The row keeps the strip's height, so nothing below
  moves; the keyboard goes into the field; Done that succeeds, Cancel or Esc brings the strip back. No band is kept under the list: the list
  fills down to the paging row. The first build opened the box in a band kept under the list beside the paging; the coordinator's review of
  the gallery (2026-12-02) found clicking at the top and typing at the bottom disconnected and the band dead space, so it was changed before
  the owner's review.
- **The counts:** the practice's CRM website counts only its Inbox (its bar), so the program keeps that one count (the Inbox tab and the
  toolbar's Inbox) and adds none to the other tabs; no API request was needed. It is now read again right after every action that changed a
  contact: `CrmHost` listens to the CRM's `ContactChanged` (raised by the inbox's actions, the contact window's, the patient's Communication
  window's and the softphone's Add and open; Add a number now raises it too) and asks `CrmCountRefresh`
  (`OpenPmsDentalBusiness/Api/Comm/CrmCountRefresh.cs`) for a read: `countCommInbox` on a background thread, the answer shown on the UI
  thread, rapid actions coalesced (one more read after the one on its way), and each read, the poll's too, holding a ticket so an older
  answer never replaces a newer one. A failed read is logged once and the badge keeps its count. Not sent while the CRM is unavailable or its
  session ended.
- **Not moved:** the contact window's History strip (right under its entries, beside its box, in a smaller window), the On a call now
  band's Open, the Sync tab's Refresh.

## The left bar: the CRM button under the signal lights

The owner, 2026-12-02: "the left side bar has an issue: CRM is sometimes covered by Op1, Op2 etc". The CRM's module button takes a slot only
while the CRM is there (CRM-1, `IsSlotWhenHidden=false`), and `CrmSetAvailable` shows it after sign-in, on a background check, after the main
window's first layout; `LayoutControls` places the signal lights a section gap under `ModuleBar.GetButtonsHeight()`, but nothing ran it
again, so the lights covered the new button until the next resize. Now `ModuleBar.SetVisible` raises **`SlotsChanged`** when a button takes
or gives up its slot (in one place, so any module button the fork adds later is covered), and `FormOpenDental` handles it on the UI thread
with `LayoutControls` (and the lights' height again from their new top, no database call). The top is `ModuleBar.GetTopUnderButtons`, used by
`LayoutControls` and the README screenshots alike. Tests (`CrmModuleBarTests`): the lights are under the eight buttons after the CRM button
appears and back under seven after it goes, nothing is raised when no slot changes, and the main window lays out again on the event. Pictures:
`ModuleBarGallery` (`OPMS_MODULEBAR_GALLERY`), `modulebar-<before|after>-<100|150>.png`.

## Tests

- `CrmCountRefreshTests` (10, against the fake API, which now closes a contact's items on Spam and Business and the "needs a note" item on
  a call's note): the count after Mark handled, a call's note, Not a fit, Spam, Business, Lead, Reopen, Put in inbox, a text sent and Add to
  Open PMS, each read again from the API; four actions while a read is on its way make two reads; an older poll's answer is not shown over
  an action's, nor an action's over a later poll's; a failure is reported and the next action reads again.
- `CrmWindowGallery`'s layout audit passes in every state (also at 760 wide, apart from two older cuts at that width outside this change:
  the Sync tab's note and the banner).

## The gallery

Every module state whose layout changes, before (main) and after, at 100% and 150%: `crm-<state>-<100|150>.png` for `inbox`,
`inbox-live`, `inbox-live-stale`, `inbox-box-handled`, `inbox-box-callnote`, `inbox-box-notafit`, `inbox-empty`, `inbox-closed`,
`inbox-closed-empty`, the six contact tabs' states, `contacts-empty`, `contacts-nomatch`, `calls`, `voicemail` and `sync-down`. The how-to
pictures `howto-crm-inbox.png` and `howto-crm-leads.png` and the project site's `crm-inbox.png` are redrawn. The owner approved the
gallery on 2026-12-02: rows `G-CRM-1c` in `approved.tsv`.

```powershell
$env:OPMS_CRM1_GALLERY = "$env:TEMP\crm-gallery"   # crm-<state>-100.png and -150.png
vstest.console.exe tests\OpenPmsApiTests\bin\Debug\OpenPmsApiTests.dll /Platform:x64 /TestCaseFilter:"Name=Gallery_Crm_At100And150"
```
