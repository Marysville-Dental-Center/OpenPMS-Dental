# Port note: CRM-2 (texts in the CRM)

Why: package CRM-2 of [the CRM](../specs/crm.md), after [CRM-1](CRM-1.md) and [CRM-1b](CRM-1b.md). Design: [crm.md](../specs/crm.md) section
14, with the owner's answers of 2026-11-30 (14.18): a reply from the inbox opens the contact with the keyboard in the text box; templates are
included; Asked not to be texted? records an opt-out; pictures received are viewed and saved to the chart's images; Open Dental's own
patient text window is replaced by the band; with the send switch off one line says why and who can turn it on. How-to: [text a
contact](../how-to/use-the-crm.md#text-a-contact).

## What it does

- **The pin** moved from `8488901b` to the specification's `main` at `e6e47bc2fb950911889eec6d9592947bf6990a02` (bundle SHA-256 `7ecb2d45...`,
  `tools/api-client/spec-pin.txt`), the commit with the API's answers to the two requests of 14.12: `CommLine.MaxPictureBytes`
  replaces the design's own 900 KB ceiling, and a text sent by `PatNum` or `Phone` is filed under the number's contact (made `Unreviewed`
  when there is none; its `PatNum` stays null until that contact is linked). The same commit changed placed calls and the inbox's
  `LatestInboundAnsweredBy*`; the program lists none of the placed-call operations, so only fields were added to `CommCall`, `CommLiveCall`,
  `CommInboxRow` and `CommTimelineEntry` (CRM-3b's to use). The eight operations of 14.12 are in `operations.txt` (`# CRM-2`) and
  `ApiModels.g.cs` was regenerated (`--check` passes).
- **The transport** learned a `multipart/form-data` call (`ApiTransport.SendMultipart`, `ApiSession.SendMultipart`): the request type as a
  JSON part and one file part whose media type the caller allows (`image/jpeg` here), at most 16 MB, refused before anything is sent
  otherwise; retries keep the Idempotency-Key. `getCommTextMedia` goes through CRM-1's media call with JPEG, PNG and GIF allowed.
- **`CommClient`**: `ListTexts` (by contact or patient, `DateTStamp` for what changed), `GetText`, `CheckTextable`, `SendText` (the draft's
  own key, 150 seconds, JSON or multipart), `GetTextMedia`, `RecordTextOptOut`, `GetOptOutStatus`, `ListLines`, `ListTextTemplates` and
  `FillTemplate` (a chart's `PatNum` only), `GetCalendar`.
- **The logic, out of the windows** (`OpenPmsDentalBusiness/Api/Comm/CrmTexts.cs`, `CommTextPicture.cs`): `CommTextLength` (NFC, code
  points, the GSM 7-bit alphabet and its two-unit signs, 160 or 70, a picture message, too long, control characters refused), `CrmTextBand`,
  `CrmTextDraft`, `CrmTextSendResult`, `CrmTextRows` (conversations by the four-hour rule), `CrmTextMerge` (the refresh and the fast read),
  `CrmQuietHours`, `CrmTextTemplates`, `CommTextPicture` (at most 50 MB read and 100 million pixels, JPEG, PNG, GIF or BMP decoded by WIC from
  memory, turned by its EXIF orientation, at most 1600 pixels, saved anew as a JPEG with no metadata, the quality lowered to the line's
  limit), and the words of 14.4 to 14.6 in `CommFormat`. `CrmPermissions` gains one property per text control; Recently closed's
  `CrmClosedWords` words an item a text closed from the text (`getCommText`).
- **The band** (`CtrlCrmTextBox`, WPF): at the top of the contact window's History and above the Communication window's timeline: the
  title row (To and From, the From combo with several texting lines, the **Template** list), the box (Ctrl+Enter sends; since 1.0.1 six
  lines high or more, it grows with the window), beside it **Send text** (or **Send anyway** in quiet hours) and Picture..., the picture's
  row (the preview, its size and Remove), and the last row (the hint, or the band's message, or the quiet-hours line; the counter; **Asked not to be texted?** at its end, its box in place under the band). A reason takes the place of
  the box, the words kept read only under it; **Open chart** beside the Text OK reason.
- **The contact window**: History draws the timeline's entries with the contact's texts as conversations (head row "3 texts, 1 not sent";
  each text with who, the words, its state, Picture message and its pictures), reads the texts changed since its last read at each
  refresh, and every 10 seconds for two minutes after a send while a text is pending; **Picture** in the strip (or a double-click) opens
  the **Picture** window (`FrmCrmTextPicture`: from memory, Previous and Next, **Save to the chart's images** in an image category for a
  contact linked to a chart, with Image Create). Closing with words in the box asks first. The STOP label's tool tip says since when.
- **The patient's Communication window**: the band and the conversations, by the linked contact, or by `PatNum` for a patient with none
  (the chart's wireless phone); after a send it reads the linked contacts again and keeps reading the contact the text was filed under by
  its `ContactNum`, so the text just sent still shows while that contact is not linked. It refreshes on its own now (the CRM's interval,
  and the fast read after a send).
- **The inbox**: Open on a row with an open text item opens the contact with the keyboard in the box (also for a window already open).
- **Open Dental's own patient text window replaced** (14.18, answer 5): `FormOpenDental.toolButTxtMsg_Click`, the one opening every caller
  goes through (`GlobalFormOpenDental.SendTextMessage`), opens the patient's Communication window, modal, with the keyboard in the box and
  the words given (a confirmation message), when the CRM's texting is there for the user; it returns whether a text went, so the
  appointment's Send Confirmation Text still sets the confirmation status. The entry points show then too: the main toolbar's **Text**,
  the appointment menu's **Send Text** and **Send Confirmation Text**, and Edit Appointment's **Text** (which now goes through the same
  opening). `GlobalFormOpenDental.IsCrmTextingAvailable` tells them.

## Choices the build made where the design left one open

1. **The message line is the band's last row**, shared with the hint and the quiet-hours line (two lines high, the same in every state),
   so the band's height never changes with its state and the entries keep their rows; the hint shows when there is nothing to say.
2. **Send text is Alt+X** (and Send anyway Alt+W, Picture... Alt+I): Alt+S is the contact window's Save note.
3. **A conversation of one text** is its row alone, without a head row.
4. **Add a note** is two lines high with Save note and Put in inbox beside it while the band is shown, the History's strip drops its
   page range ("1-7") when Picture needs the room, and the entries fill down to the strip just above Close, so they keep at least six
   rows at the window's 1040 by 660 (about nine for a lead). The box in place opens above the strip, taking its height from the entries.
5. **Pictures of a text with several**: one Picture window with Previous and Next, not a link per picture.
6. **Templates**: the shared text templates (`JobNum` 0, `Channel` Text) by name; a contact with no chart is offered only templates without
   variables (the API fills variables from a chart only, 14.12 gap 3, and its sample values never go into a real text); a template is put
   in an empty box, or under what is typed.
7. **A line with no `MaxPictureBytes`** takes no pictures (Picture... disabled with the reason); the lines not served hide Picture....
8. **The send switch's line** names Workflow Setup and Setup > Manage > Workflow > Settings, where the program edits it (API-2).
9. **The old window stays where the CRM's texting is not set up** (a CallFire office without the OpenPMS API): there is nothing to open in
   its place. `FormConfirmList`'s batch confirmation texts, which never open the window, are unchanged.
10. **Ctrl+Enter** is the band's own key handling (a control, not a Frm), so UiRefreshTests' reviewed list of Frms that look at Enter does
    not change.

## Tests

- `tests/OpenPmsApiTests/CommTextLogicTests` (35): the counter (160 and 161, a two-unit sign at the edge, Cyrillic and accents to 70, an
  emoji, NFC, 2048 and 2049, control characters, line breaks), the band for each code, quiet hours, permissions, not served, the API down
  and ended, the draft's key through a lost answer and each settled answer, every row of 14.5, the conversations (the four-hour rule, a
  call between, a send not yet on the timeline, notes under their text, each who, each state at its time edges with the server's clock
  ahead, pictures), the merge and the fast read's end, quiet hours across midnight, Recently closed's words, the templates, the picture
  (scaled, turned, its camera and location gone, the quality lowered, a file that is not a picture or is too large refused) and the
  permissions of each control.
- `CommTextClientTests` (14) against `FakeCommApi`'s texts (`FakeCommApi.Texts.cs`): a send from the contact (JSON, the draft's key, the
  inbox item closed), from the patient (filed under a new contact, `PatNum` null), with a picture (the multipart parts), a picture over the
  line's limit (`400` to its words), a lost answer replayed and stored once, each refusal with the words kept, quiet hours then
  `AllowQuietHours`, `DateTStamp` reads and a delivery replacing its row, Recently closed's "texted them at", Asked not to be texted?, the
  pictures, the templates, `403` in display names, and nothing of a text in the log. `FakeApiServer` records a body's bytes and answers
  `image/*` as media.
- `CrmWindowGallery`: the layout audit covers the 30 text states with CRM-1 and CRM-1b's (every control inside, no overlap, no text cut).

## The gallery

`CrmWindowGallery` (`OPMS_CRM1_GALLERY`): every state of 14.16 and the Communication window opened where the old text window opened
(`patient-comm-entry`), at 100% and 150%; "before" is CRM-1b's approved picture of the same place, and Open Dental's patient text window
(`FormTxtMsgEdit`, drawn by UiRefreshTests' `FitGallery` in the program's font) for `patient-comm-entry`; `text-picture-window` is after
only. The audit of the first drawing found and fixed: the History's grid down to four rows (Add a note made two lines with its buttons
beside it), the strip's paging pushed out by Picture (the range label drops first), the Template list shown beside a reason, the head row
of a conversation drawn all in Danger, and the gallery's own data (a picture with stripes, a reminder naming another patient, texts on the
timeline of a user without Text Message View). The coordinator's review (2026-11-30) found the entries list stopping short, with about
70 px (100%) and 100 px (150%) empty above Close: the History's entries are now its fill row, the strip sits one grid gap above the Close
row, and the box in place opens between the entries and the strip (the entries give it their height, so the strip does not move). Every
contact-window state was drawn again (the 26 text states at 100% and 150%; CRM-1b's approved contact states change the same way); the
Communication window's list already filled. The how-to picture is `docs/screenshots/howto-crm-text.png`; `howto-crm-contact.png` was
drawn again with the band.

```powershell
$env:OPMS_CRM1_GALLERY = "$env:TEMP\crm2-gallery\after"    # crm-<state>-100.png and -150.png; OPMS_CRM1_STATE draws one state only
$env:OPMS_UI_DOC_SCREENSHOTS = "docs\screenshots"            # the how-to pictures
vstest.console.exe tests\OpenPmsApiTests\bin\Debug\OpenPmsApiTests.dll /Platform:x64 /TestCaseFilter:"FullyQualifiedName~CrmWindowGallery"
```

The owner approved the gallery on 2026-11-30: its 62 pictures are rows `G-CRM-2` in `tests/WindowChecksTests/UiApproved/approved.tsv`.
The CRM-1b contact-window states it changes (the band above History, the list filling down to its strip) supersede CRM-1b's approved
pictures of those states.

## Results

- Full build of `OpenDental.Local.slnf` (Debug, x64, analyzers on): 0 errors.
- `tools\run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput` (2026-11-30): 129 assemblies, 11,866 tests, 11,725 passed, 139 skipped,
  2 failed: FormatParityTests' `ShippedProjects_HaveNoUnroutedNumberTextOrFractionalTime` (the picture's size in megabytes written from a
  double; fixed with whole tenths, 21 of 21 when run again after a full build) and M2MISCTests' timing test
  `Cancel_RunParallelPool_StartsNoFurtherAction_NoWriteAfterTheCancel_ParentStops`, which this package does not touch (passed three times
  of three when run alone, as in CRM-1b). `OpenPmsApiTests` after the fix: 208, 202 passed, 6 skipped (the opt-in galleries and pictures).
- `element_inventory.py --check` (regenerated), `colour_literals.py --check` and `check_doc_links.py` pass. The `-Mode Full` run 14.15 asks
  for was not run (the migration and adoption suites; nothing of this package touches the database).

## Not done here

- Placed calls by `Phone` and `PatNum` and who answered where (CRM-3b); click to call (CRM-3c); the event stream (14.9); a reply box in the
  inbox itself (14.18, answer 1: the contact's band is the reply).
