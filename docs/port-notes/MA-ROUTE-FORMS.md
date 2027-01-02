# Port note: MA-ROUTE-FORMS, sheets, eForms, layouts, chart letters, EOBs and screenings through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-images-forms.md](../specs/api-images-forms.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the
fork's own. Specification: OpenPMS-Dental-API `fe8ef7e`. The API does not serve these operations yet: the specification alone says what they do.
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.Images` was not in `ApiRouting.AreasInThisBuild`, so every save below still ran the program's own code. It is one area for the whole of images: documents, mounts and captures
add their operations to `ImagesOperations`, and it is switched on whole. Changed with the area off too: bugs 24, 60, 61 and 62 ([section 9](../specs/api-images-forms.md#9-bugs-found)) and who may delete the EOB of
an insurance payment.

Routed, a save makes no direct write of these tables, signals nothing and writes no log line. A refusal is shown and nothing is saved; the window stays open with what was typed and signed.

## Tables and saves

DI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, MM/ `OpenPmsDental/Main Modules/`, Frm/ `WpfControlsOD/Frms/`, IS `OpenPmsDentalBusiness/Imaging/ImageStore.cs`. The code is in
`OpenPmsDentalBusiness/Api/Images`; the tests are in `tests/OpenPmsApiTests`: **S** `SheetsRouteTests`, **E** `EFormsRouteTests`, **L** `LayoutsRouteTests`, **F** `LettersAndEobsRouteTests`.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| `sheet`, `sheetfield`: OK, Save, Print, PDF, E-mail, To Kiosk, Restore, the kiosk; signed with a pen, a pad, electronically, after Change User | F/FormSheetFillEdit (`.Routed.cs`), `SheetWindowSave` | `getSheetWhole`, `saveSheet` | S |
| a referral letter with a chart or a table of procedures | the same: its PDF is filed first | `saveSheet` with `DocNum` | not driven |
| sheets sent to the kiosk without opening them | F/FormPatientForms | `createSheets`, one call | S |
| letters kept by Treatment Finder | DI/`Sheets.SaveNewSheetList` | `createSheets`, 200 a call | S |
| the kiosk's queue | DI/`Sheets.ClearFromTerminal` | `clearKioskSheets` | S |
| a sheet deleted: Fill Sheet, the Chart, a screening group | DI/`Sheets.Delete` | `deleteSheet` | S |
| "pdf was created"; the kiosk's copy that failed | F/FormSheetFillEdit | `logSheetOutput`, in the background | S |
| `eform`, `eformfield`: Save, Save Image | Frm/FrmEFormFillEdit (`.Routed.cs`), `EFormWindowSave` | `getEFormWhole`, `saveEForm` | E |
| an eForm deleted | DI/`EForms.Delete` | `deleteEForm` | E |
| `sheetdef`, `sheetfielddef`: the designer | F/FormSheetDefEdit, `SheetDefWindowSave` | `getSheetDefWhole`, `saveSheetDef` | L |
| copied, duplicated, imported, dashboards | DI/`SheetDefs.InsertOrUpdate` | `saveSheetDef` | L |
| deleted; an old dashboard at sign-in | DI/`SheetDefs.DeleteObject`; MM/FormOpenDental | `deleteSheetDef`; `convertUserDashboard` | L |
| `eformdef`, `eformfielddef` with their `languagepat` rows: the designer, Add, Duplicate, Delete | Frm/FrmEFormDefs (`.Routed.cs`), `EFormDefWindowSave`, `EFormDefDraft` | `getEFormDefWhole`, `saveEFormDef`, `deleteEFormDef` | L |
| Import; the built-in forms at the first opening | `EFormDefImport`; DI/`EForms.InsertInternalToDb` | `createEFormDefs` | L |
| chart letters: made, each save in the word processor, an edit found later | DI/`ChartLetters` | `createChartLetter`, `saveChartLetterVersion`, `recoverChartLetterEdit` | F |
| their properties with the signature; deleted; a file changed outside | Frm/FrmChartLetterProperties; DI/`ChartLetters` | `getChartLetter`, `updateChartLetter`, `deleteChartLetter`, `logChartLetterMismatch` | F |
| `eobattach`: scanned, imported, pasted, deleted | IS `ImportEobAttach`, `DeleteEobAttach` | `attachEob`, `getEobAttach`, `deleteEobAttach` | F |
| `screengroup`, `screenpat`: opened new, saved, a patient added, deleted | F/FormScreenGroupEdit, DI/`ScreenGroups`, `ScreenPats` | `getScreenGroupWhole`, `saveScreenGroup`, `deleteScreenGroup` | F |
| `screen`: typed in, changed, deleted, taken from its sheet | F/FormScreenEdit, DI/`Screens` | `getScreen`, `createScreen`, `updateScreen`, `deleteScreen`, `saveScreenFromSheet` | F |
| Database Maintenance: 6 checks | DI/`DatabaseMaintenances` (Fix; Check only reads) | `runImagesMaintenanceCheck` | F |

12 tables are the API's then, beside those of documents: `sheet`, `sheetfield`, `sheetdef`, `sheetfielddef`, `eform`, `eformfield`, `eformdef`, `eformfielddef`, `eobattach`, `screen`, `screengroup`, `screenpat`.
Every method that writes one of them is routed or starts with `ImagesCalls.CheckDirect` and stops when the area is on (F, `EveryWriterOfTheFormsTables_AsksWhetherTheAreaIsRouted`).

- **A signature is valid after the save exactly where it is today.** The API is sent the pen strokes and seals them over the values as it stores them; a pad encrypts here, over the values in the order the API
  will store them, and its fingerprint goes with it. Tested both ways: signed by the program and saved through the API, signed through the API and shown by the program's own box.
- **A signed form stays as it is to the letter.** Line ends a text box gives back as its own are no change. A form that was signed when its window opened says `ClearSignatures` only once Unlock was pressed in that window, never because its
  answers happen to be enabled; without it the API refuses a changed answer (`signed`) and stores nothing. In the kiosk it is never said.
- **Only what differs is sent.** An existing field goes by its number, which never changes.
- **A save whose answer was lost** is finished first when Save is pressed again, so that no second form is made and what was typed since is saved.
- **The eForm designer edits a draft.** New fields have numbers of the designer's own and translations stay in the window until Save.
- **An edited chart letter** needs nothing kept beside it: the key of its save is made of the version and the content, so the same edit sent again is the same version.
- **A new chart letter** whose save got no answer keeps its key and its time until the day ends or the program is closed. The program merges a `.docx` into the same bytes every time (`DocxMailMerge`), so it is recognized.

## Not routed

| Part | Tables | What is missing |
|---|---|---|
| The EOBs of a new insurance payment that is cancelled, while the claims are not the API's (`ImageStore.DeleteEobAttachesOfCancelledPayment`) | `eobattach` | the API does it with the payment's delete (`ClaimPaymentsRouted.DeleteCancelled`), and without the claims area that delete is the program's. The one marked block |
| eForm import rules | `eformimportrule` | nothing: no import reads them and their window is not opened. They stay direct |
| The Central Manager's transfer to another office | `sheet`, `sheetfield` of the other office's database | nothing: it is [designed anew](../specs/api-images-forms.md#10-questions-for-the-owner); it has a writer of its own (`SaveNewSheetListOtherOffice`) |
| Merging image categories (`Defs`), renaming a patient field, deleting an auto note | columns of these tables | nothing: the API does it with those saves. They stop, or write beside it, when their own area is still off (see the last section) |
| Lists and reads | none written | they move with [the reads](../specs/api-migration.md#7-reads) |

## Mixed saves

| Save | Written directly | If the other part fails |
|---|---|---|
| A referral letter kept as a PDF | before it: the PDF (`ImageStore.Import`, with the documents' half routed too) | refused: the PDF is deleted again. No answer: it is kept and used by the next try, unless the letter was changed |
| The copy of a sheet or an eForm in Images | after it: the document | said, and made again when the user wants it ("What follows a save"); the form is saved |
| A new eForm with answers that import by themselves | after it: the chart, by the areas those belong to | said, and tried again by itself for half an hour |
| A screening from its sheet | after it: the procedures ticked | the user is told which ones are not in the chart |

## What follows a save

A form, a sheet or a payment plan is saved, and something after it fails. The record stays saved, and the window says so:

- **The copy in the Imaging module** of a sheet, an eForm or a signed payment plan (`ImageCopyL`): the message says that the record is saved and its copy is not, with the reason, and asks whether to make the copy again. It is the same file with the
  same date at each try, so a copy whose answer was lost is found and not doubled. In a kiosk nobody is asked; the failure is in the Audit Trail, as before.
- **The answers of a new eForm that import by themselves** (`EFormImportLater`): when they can't be read or compared right after the save, the program tries again every half minute for half an hour, while it is open and the user is
  still signed in from then: every call of a try is of that sign-in, and with its end the tries end, too. What an earlier try has done (the patient's fields, allergies and problems, each insurance) is not done
  again: somebody may have corrected it in the chart. Of a try whose answer was lost nobody knows that, so the next one sends the same request with its key. A field of the patient that somebody has entered since stays
  as it is. An API that then says `idempotency_mismatch` knows the first request, but not that it is stored: the chart tells that, and when it doesn't have the form's values, staff read that something may be missing. A
  request that is still running (`idempotency_in_progress`) and a record that is just being saved (`record_busy`) are tried again, too. Before each try the form is read: when it was saved again or deleted since, the tries end, and the program says so. After the half
  hour the form is imported with Import in Patient Forms, and the program says so.
- **By itself an import only fills gaps and adds** (owner, 2027-01-01: "Only fill gaps and add", and for the program: "Yes, the same rule"; `EFormImport.KeepWhatTheChartHas`, `GetDeniedTexts`). A field of the patient in which the
  chart has something else stays as it is and is named. An address (address, city, state, zip) and an emergency contact (name, phone) are one thing each: when one part waits, all of it waits and nothing of it is filled, also when the practice did not set
  that part to import by itself and the chart doesn't have its answer. What the chart lacks beside a street that it has, or beside a contact's name, is filled only when the form gives that street or name too; left blank there, it waits.
  Where the chart has no street, or no name, the form has to give all parts that are there. A Social Security number is stored without dashes and blanks. Of two fields for one thing the first counts, as in the import window. An answer that can't be
  read, such as a birth date that is none, is named. The cases are in `tests/EFormTests/Data/eform-gap-cases.json`, which the OpenPMS API goes by as well.
- **A Yes or a No to an allergy or a problem** is read by the field's own choices (`EFormYesNo`): the stored value's choice, in its English words where the form has them, and the value itself have to say the same, as x, y, yes or n, no in any case.
  The OpenPMS API reads the same way. An answer that is neither, a contradiction, and a None that is no check mark are never passed over: nothing goes in or is stopped by them, None beside one stops nothing, and they are named after the save.
  In the import window such an answer is a row without a tick, "(the form says: Ja)". A tick, or staff's own answer with a double-click, decides it; as long as one is open, Import asks, beginning at No.
  When nothing is ticked and nothing is open, Import asks whether to mark the form as imported, and does only that: else the form would wait for ever. The question names what the patient said and nobody ticked.
- **Typed allergies and problems** are read from every field with the link that showed (`HealthImportMatch.GetTyped`), and medications from every list that showed (`EFormMedList.GetFirst`), each name once. Open Dental reads the first field, also when it was hidden.
  A hidden field holds what was filled in from the chart; it contradicts no None.
- **A typed name whose own box or question is on the form too** is left to that one only when it says Yes (`HealthImportMatch.ReadOwnBox`). Beside an empty box, or a question without an answer, it counts as any typed name. A No that the patient chose
  contradicts it: a row without a tick, and a line after the import by itself (`IsNoAndTyped`, asked before whether the chart has the name). Open Dental went by the box alone.
- **A None alone** ticks all that the chart has to be set inactive, as in Open Dental. Import names them and asks once, beginning at No (`IsNoneWanted`); with No nothing of the form is imported. Staff's own answer to a row asks nothing more.
  The chart must not say one thing and the form another without anybody having decided it (owner, 2027-01-01): where an entry stays active against the None, Import names it and asks "Is the form wrong?", beginning at No, and the Audit Trail has a line of it
  (`GetKeptAgainstNone`), which is written without the API only so far: through the API the save that marks the form will take the answer. A form that says None and names one too contradicts itself: that is a row of its own, as before.
- **A choice without a stored value** (As Stored in Db is empty) is stored as its visible word (`EFormFields.GetRadioStored`), as the web forms do; Open Dental stores nothing for it, which is no answer. Its follow-up questions show as before. In the import
  window its row shows the word and has nothing to import (`SetRowsWithoutStored`). By itself the import names such a field as one whose answer can't be read. A form that stored nothing shows no choice, and still shows the follow-ups of such a choice, so
  that no stored answer disappears.
- **In the import window** staff choose each part. A new street beside the chart's old city, state or ZIP, or a new emergency contact beside the old number, has a warning above it (`FormImportMix`), and Import asks once more; nothing is refused.
- **An allergy or problem that the practice's list lacks** (owner, 2027-01-01), typed or a box's, goes into the chart as "Other" in the patient's words, and waits for a person, who puts it under its right name with Convert: then the entry becomes that one.
  Nothing is added to the practice's list by itself, not even "Other". Where the list has none, or the practice doesn't want it (eForm Setup), it is not in the chart and is named after the save and in the Audit Trail. What is almost a name of the list is
  the same, with the likely name. "Other" alone, without saying which, is only named. In the import window of an eForm or a medical history sheet staff decide: such a name goes in as "Other" too, unless they tick it in the column **Add to List**, which starts empty
  (`FormSheetImport.Unlisted.cs`). Where the practice doesn't want unlisted names as "Other" (eForm Setup), none is ticked, and Import asks about those that are left out. Without "Other" in the list Import says so and sends nothing, and the tick is the way to take it over. A name that is in the chart as "Other" already is not added again: a tick puts that entry under the name, which the
  list then has. The cases are `Window` in the same file.
  None and a No stop
  no allergy and no problem, and neither does a question whose Yes the patient took away without saying No: it is named as an entry taken off the typed list is, where the form is known to have shown it. Gender "Unknown" and a contact method "None" are empty; the position, which every chart has, is never replaced. What differs only in capitals, blanks or a number's punctuation is the same and waits for nobody. What waits is told after the save and in the Audit Trail, and chosen with Import on the form. Open Dental's
  Auto Import replaced and stopped: this leaves it on purpose.
- **Where the server imports** (EFORM-SERVER: the feature `ImportsUnasked` on `/eforms`) the program imports nothing (`EFormImportLater.ImportByWhoDoesIt`). Each try asks the capabilities anew, so that after an update, or a step back, of the server one of the two imports, and one only. When they can't be read, nobody knows who does it, and it is tried again. Where the server imports, the program asks once what waits, with `FromForm` of `importPatientForm` (`EFormImport.ImportFromForm`),
  and says it after the save in the words of its own import; whoever comes first does the import, and the answer is the same. Without an answer nothing is said: the server imports all the same, and an alert tells what waits. A refusal is said, and the next try asks again who imports. A server with
  `ImportsByItself` alone imports when it is asked, so the program asks it, for half an hour when no answer comes. The server goes by the program version in the computer's
  heartbeat, which every heartbeat has since. The server reads the form as it is stored when it imports it: answers that staff changed after the save go in as changed, where the program stops and says so. As only gaps are filled, nothing of the
  chart is replaced by it. A medication of the chart that is not on the form's list is named without a reason, as the server does not tell whether the form had shown it.
- **A chart letter saved in Word** while the server doesn't answer is sent again every minute as long as the program is open. It is said once. The edit is kept in its working copy, as before.
- **A merged letter** that is saved in the Imaging module and can't be opened from there stays open in Word.

Tests: `AfterSaveTests`, `FormImportReadTests` and `LettersAndEobsRouteTests` in `tests/OpenPmsApiTests`.

## Parity

Every difference from the program, each a **BUG** the move fixes (its number in section 9 of the [design](../specs/api-images-forms.md#9-bugs-found)), **OWNER**, a decision of the owner, **CLOSED (API)** (its
number in the list below), or **CLOSE (program)**.

| # | What | The program | Routed | Verdict |
|---|---|---|---|---|
| 1 | The API does not answer | (the database is there) | the save is refused, the answers stay on the screen, in the kiosk too | OWNER ("Unavailable until back", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| 2 | A layout, an eForm layout or a letter's properties someone else changed since the window opened | the last save wins | refused, with a message | OWNER ("Refuse with a message", the same day) |
| 3 | A sheet or an eForm someone else saved between the question and the save | written over | refused, and the next save asks | OWNER, as 2 |
| 4 | Audit Trail, every line | words in the computer's language | English | OWNER ([2026-12-23](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23)) |
| 3a | A signed form, open and locked, that someone else changed and had signed again; then Save and Yes to the question | the old answers are written back, with the old signature | what is not locked (its description, note, date) is written; the answers and the new signature stay | BUG: the locked window changed none of them |
| 5 | A sheet signed on another computer while it is filled in the kiosk | after the question the answers are written over, and the signature with them | refused: a signed sheet can only be signed in the kiosk | OWNER (2026-12-22, bug 19) |
| 6 | An eForm's save | all answers deleted and inserted again | updated in place | BUG 15 |
| 7 | Save of an exam sheet, Print and E-mail, with a change | no line in the Audit Trail | a line | BUG 21 |
| 8 | A copied, duplicated or imported sheet layout | other computers do not see it | they do | BUG 22 |
| 9 | Duplicate of an eForm layout | loses the translations | keeps them | BUG 16 |
| 10 | Translations typed in the eForm designer, and new fields, after Cancel or a stop | stay in the database | nothing was stored | BUG 63 |
| 11 | Sheets sent to the kiosk or kept by Treatment Finder | no line in the Audit Trail | one each | BUG 64 |
| 12 | A referral letter kept as a PDF | its signature is also stored on the sheet, without the fields it was made over, so it can never be valid | on the PDF alone | BUG 65 |
| 13 | An eForm deleted elsewhere while it is filled in | saved into nothing, without a word | refused | BUG 66 |
| 14 | An EOB whose file is in use, deleted | the row goes, the file stays for good | refused, and it stays whole | BUG 67 |
| 15 | A signature cleared by a changed answer | no word in the Audit Trail | with the save's line | OWNER (section 10 of the design, "Decided, not asked") |
| 16 | A chart letter saved in the word processor after the user who opened it signed off | a version by that user | the same: sent in their name (below) | none |
| 17 | A referral letter deleted in the Chart | no permission | Sheet Delete | BUG (fixed in the program by another track: the Chart asks Sheet Delete) |
| 18 | The EOB of an insurance payment that stays, deleted | Insurance Payment Edit for the payment's date, and a line | the same | OWNER (2026-12-24) |
| 19 | The EOBs of a new payment that is cancelled | deleted with it, files too, without a permission of their own | the same, in one request; the payment's line says how many went; a file in use stops it, and the message says so | closed, 1 |
| 20 | A file over 16 MB: a scanned EOB of many pages, a letter with pictures | saved | saved, up to what the server's store takes (1,024 MB unless it is set otherwise) | closed, 4 |
| 21 | A layout that is used, deleted | the program's words for each use | the API's words with the names | CLOSED (API), 5: the refusal has each kind of use with its count, and the program makes its sentences of them (`GetTextInUse`) |
| 22 | Sheets sent to the kiosk: the order of their rows | fields, then parameters | parameters first, as in Fill Sheet | no effect: the signature is made later, over the order stored |
| 23 | An empty signature box of an eForm | stored as `0` | stored empty; both read as not signed | Decision of the move's lead (2026-12-26), on the list of intended differences that the owner sees before the release |
| 24 | Save of an eForm nobody changed, the first time after it was made | written again without the seconds of its date, with a line that it was edited | read, and nothing is saved or logged | BUG 68 |
| 25 | A chart letter's version when who opened it may no longer edit it (hidden, locked out, the permission or its date limit gone since) | stored: the permission is asked at opening alone | refused, and the edit is kept | BUG 69 |
| 26 | A screening group saved on one computer after another one added a patient to it, or removed one | the added patient stays, the removed one stops nothing | the added one was taken off the list, a removed one kept the group from being saved | closed by the program: what this window added, changed and removed is put on top of the list as it is stored |
| 27 | A sheet that gets a number in "Show Order In Kiosk" by hand | the kiosk shows it at once | not before the patient is loaded there again | CLOSED (API), 9 |
| 28 | The second Save of a new exam sheet by a user without Sheet Edit | saved | refused | CLOSED (API), 10: who made the sheet may save it again for 12 hours (one hour until the next build of the service) |
| 29 | A layout from which every field was removed | saved | refused | no effect |
| 30 | A Social Security number on an eForm outside of the United States | not checked | checked as one of the United States | CLOSED (API), 11 |
| 31 | A new chart letter made again after a lost answer | (the database is there) | there were two letters | closed by the program: the same letter made again on that day is found. One that the word processor merges (`.doc`, `.dot`) is another file each time, and there are two |
| 32 | A sheet that is deleted: `DateTSheetEdited` | stays, so who has it open is not told | the time of the delete | BUG 60 |
| 33 | OK in a sheet that nobody changed | writes `DateTSheetEdited`, so who has it open is asked about a change that nobody made, and a line in the Audit Trail | nothing is written, and there is no line | BUG 94 |
| 34 | A screening group that is deleted: its list of patients | stays in the database for good | goes with it | BUG 95 |
| 35 | A copy of a signed sheet: the date of a signature box that the copy has empty | that of the original's signature | none | BUG 96 |
| 36 | An eForm layout that is duplicated, imported or deleted, and a dashboard made from one of the old kind | other computers do not see it, or not its translations | they do | BUG 97 |
| 37 | The kiosk is done with a patient's sheets | other computers are not told: the Kiosk Manager lists them until it reads its list again | they are | BUG 98 |
| 38 | A sheet that puts its copy into Imaging: the order of the two lines in the Audit Trail | the copy, then the sheet | the sheet, then the copy | Decision of the move's lead (2026-12-26), on the list of intended differences that the owner sees before the release |
| 39 | `eform.Status` of a form of an earlier version, when it is saved | written as 2 where it was 3 or 4; the program reads all three as filled in | stays | Decision of the move's lead (2026-12-26), on the list of intended differences that the owner sees before the release |
| 40 | `screen.Birthdate` that was never entered, stored as 0000-00-00 | written as 0001-01-01, which the program also reads as none | stays | Decision of the move's lead (2026-12-26), on the list of intended differences that the owner sees before the release |
| 41 | A sheet layout whose delete is refused, because it is in use | other computers read the layouts again, though nothing changed | they do not | Decision of the move's lead (2026-12-26), on the list of intended differences that the owner sees before the release |
| 42 | To Kiosk in a sheet, or UnDelete of a deleted one, by somebody without Sheet Edit | nothing is saved and the kiosk gets nothing, but the Audit Trail got the line of a change | the same, without the line | BUG 101, fixed in the program |

42 rows: 19 bugs of the program, 7 of the owner, 5 decisions of the move's lead, 4 closed by the API (2026-12-29), 3 without effect, 4 closed, two of them by the program.

The same, although it is done another way:

- **OK on a sheet that was not changed** sends nothing, and the Audit Trail has no line of it (row 33).
- **The question** "There have been changes to this sheet since it was loaded. ..." is asked at the same moment, before the save.
- **The revision of a layout** is the API's, by the same rule.
- **Deleting a sheet or an eForm** asks what it asked, and the queue of the kiosk closes up.

## To close by the API

**All of these are closed** (2026-12-29, the service's code read once more). The list stays for what each one asked and for the numbers in the table.

1. **`deleteClaimPayment`: take the EOBs of a new payment that is cancelled along**, files too, all checks (the deposit) before anything is deleted, without Insurance Payment Edit: a parameter for that cancel. The
   delete of a payment that stays goes on refusing one with EOBs.
2. ~~`saveChartLetterVersion`: a version by a user who has signed off.~~ Closed, 2026-12-24, agreed with the API's session: it is sent in the name of who opened the letter. While they are signed in, in their
   session; after that, or when it timed out, in a short one of theirs (`createAuthSession` without `LogSignIn`, so no line says that they logged on), which sends that save alone and is signed out whatever became
   of it (`ChartLetterSaves.SendVersion`, private). Who opened it is kept in memory with the open letter (`ChartLetterOpener`, made from the sign-in of that moment), never read from the edited file's folder; an edit
   of an earlier run is of whoever is signed in when it is found, as before. Refused, the edited file stays, and staff are told in which folder and how to store it.
3. **`deleteEobAttach` of an insurance payment** (owner, 2026-12-24): Insurance Payment Edit with its date limit against the payment's `CheckDate`, not Insurance Payment Create; and a line under it that names the payment
   and the file, by number and file name: `Insurance payment #<n> EOB deleted: <file>`.
4. **The largest file** `attachEob`, `createChartLetter`, `saveChartLetterVersion` and `recoverChartLetterEdit` take: name it in the specification. Scanned EOBs of many pages can be larger than 16 MB.
5. **`deleteSheetDef`, `in_use`:** a `Kind` for each use (referral, automation, laboratory, default, clinic, shared device), so that the program can say its own sentence.
6. **`saveScreenGroup`: a new group without a description.** The program stores the group as its window opens, and its screenings need the number; only Save asks for the description.
7. An operation for the **file of an amendment** (`ehramendments`): the specification only deletes it.
8. The capabilities do not name the area's feature yet: the program expects `ImagesArea` on `/documents`.
9. **`saveSheet` of a sheet with `ShowInTerminal` above 0**: the signal for the kiosk, as with `ToKiosk`.
10. **`saveSheet` of a sheet that the same user made a moment ago**: without Sheet Edit, as `updateDocument` does it. An exam sheet, Print and E-mail save a new sheet and leave its window open.
11. **`saveEForm`: the check of a Social Security number, and of a phone number,** only for a practice in the United States.

To confirm when they are served, no difference expected: a field's `FontSize` with half points; a `PatImage` field without an image (`FieldValue` ""); a sheet of a layout that was deleted; `saveSheet` of a new sheet
with `PatNum` null (an anonymous screening); the lines of `deleteScreenGroup` for the sheets it takes along (the program writes none); a chart letter whose `DateCreated` has seconds.

**Answered in the specification at 92ac81f** (2026-12-24; not served, and this program's client is older): 1, as `DeleteEobs`, for a payment the same user just made with Finalize Payment, Create Check or the ERA
window's Batch, which are all the ways the program takes EOBs along; 3; 4, as `MaxFileBytes` of `getDocumentStore`; 5, as `UsedBy`; 6; 7, as three operations on `/ehramendments/{num}/File`; 8, listed once the API
serves everything about images. The program takes 5 up already: a layout in use is refused with the program's sentence for each kind of use and how many there are, and with "in use elsewhere" for a kind it does not know (`LayoutSaves.DeleteSheetDef`), and 6 needs
nothing: the window stores the group as it opens already, and the program sends it so. **To close by the program**, before the area is switched on:

- ~~4~~: closed with [MA-ROUTE-IMAGES](MA-ROUTE-IMAGES.md): a file of any size is sent, and the server says when its store does not take it. An answer is still 16 MB at most.
- ~~7~~: closed with the routing of the EHR's records ([MA-ROUTE-CHART](MA-ROUTE-CHART.md)).
- ~~1~~: closed: with images and claims routed, a cancelled payment is one `deleteClaimPayment` with `DeleteEobs`.

**Served at `b716e25c`** and read against the program on 2026-12-25 (not run; `crates/api/src/routes/core/stored_files.rs`, `claims_pay.rs`): 1, 3, 7, and `attachEob` with `getEobFile`. The same: whose EOB it is, the date it has, the words in the
Audit Trail, no permission of its own for the pre-authorization's, a file that is gone already is no failure, an amendment's earlier file goes after the new one has its place. The payment's EOBs go with it for who made it, for 24 hours or
as long as they stay signed in; after that it is deleted like any other, and refused while it has EOBs. The refusal names the EOBs alone, so the program says itself that the time has passed, how long it is
(`Workflow.ClaimPayments.CancelHours`, where the user may read it) and that the EOBs are to be deleted first (`ClaimPaymentsRouted.GetTextDeleteTimeOver`).

## Before the area is switched on

- A practice that keeps its images in the database: as in [MA-ROUTE-IMAGES](MA-ROUTE-IMAGES.md#before-the-area-is-switched-on); sheets, letters and EOBs are the same area.
- With the documents' half, and with or after **setup lists** (auto notes, languages, image categories) and **patients** (a patient field renamed): with those off, deleting an auto note that a layout uses and renaming a
  patient field stop with an error, and a merged image category is written beside the API.
- Every operation of `ImagesOperations` served, and the list to close. `DirectWriters.tsv`: the tables above become `routed`.
- **To try against the real service**; the tests' stand-in is not the service:
  1. A sheet and an eForm signed with a mouse, a pad and electronically, by the program and through the API, each opened, printed and unlocked by the other.
  2. A signed sheet in the kiosk: the second signature, and nothing else.
  3. Two computers on one sheet, one eForm, one layout.
  4. The API stopped in the middle of a save, then Save again; a chart letter saved in the word processor meanwhile.
  5. Each kind of save by the program and by the API, the rows compared.

## Tests

The gate (Debug, x64, 2026-12-24): the full build with analyzers, then 22 suites, 6,488 tests: 6,358 passed, 129 skipped (galleries, and tests of a signature pad, the password vault or a recorded build), 1 failed.

| Suite | Total | Passed | Skipped | Suite | Total | Passed | Skipped |
|---|---|---|---|---|---|---|---|
| OpenPmsApiTests | 2,346 | 2,322 (run again) | 24 | EFormTests | 77 | 77 | 0 |
| UnitTests | 1,725 | 1,722 | 3 | BPRINTTests | 71 | 71 | 0 |
| UiRefreshTests | 599 | 506 | 93 | SignatureTests | 55 | 55 | 0 |
| ImagingTests | 223 | 223 | 0 | M2SHEETSTests | 53 | 53 | 0 |
| ODOPTSTests | 219 | 219 | 0 | M2EFTests | 46 | 46 | 0 |
| ProjectFileTests | 172 | 171 | 1 | ChartLetterTests | 45 | 45 | 0 |
| BPROCTests | 161 | 161 | 0 | S0FTests | 36 | 36 | 0 |
| BCLAIMTests | 159 | 158 | 1 | SheetTests | 31 | 31 | 0 |
| MiddleTierMockTests | 152 | 152 | 0 | BDBMTests | 30 | 30 | 0 |
| NoHqTests | 147 | 147 | 0 | FormatParityTests | 21 | 21 | 0 |
| BINBTests | 107 | 100 | 7 | EFormPrintTests | 13 | 13 | 0 |

The one failure was `ProceduresSignerTests.OperationsThatTakeNoSigner_AreNeverSentOne`: its list of the operations that take a signer lacked `saveSheet`, which the client of this specification has. The list was
corrected and OpenPmsApiTests run again whole: 2,322 passed, 24 skipped, none failed. The other suites were not run again; only that test and documents changed.

New: 54 tests of the four classes above, and those of the program's own path, in the next table.

The versions of a chart letter in the name of who opened it came after that gate: `LettersAndEobsRouteTests`, `SheetsRouteTests` and the signers' tests 53 of 53, `ChartLetterTests` (the program's own path) 45 of 45.

### The tests of the bugs fixed in the program, on the old code

Each was run on the program as it was before its fix (68d2d0f15) and on the fixed one, 2026-12-24. All failed on the old code, for the bug itself, and pass on the fixed code.

| Bug | Test | On the old code |
|---|---|---|
| 24 | `ImagingTests/EobAmendmentFilesDbTests`: `CancelledPayment_TakesItsEobsAlong_FilesToo` | the file of the EOB was still there |
| 24 | `CancelledPayment_ThatCannotBeDeleted_KeepsItsEobs` | nothing was refused: the EOB went although the payment could not |
| 24 | `EobAmendmentWindowSourceTests.CancelledPayment_DeletesItsEobsThroughImageStore` | Edit Claim did not call it |
| 60 | `BPROCTests/SheetFillWindowDbTests.ASheetDeletedElsewhere_IsAskedAbout_AndNotBroughtBackUnnoticed` | no question |
| 61 | `BPROCTests/EFormWindowsDbTests.AnEFormSavedElsewhereMeanwhile_IsAskedAbout_AndNotWrittenOver` | the other computer's save was written over |
| 62 | `BPROCTests/EFormWindowsDbTests.TwoPageBreaksInARow_StopTheDesignersSave` | the designer closed with OK |
| 101 | `BPROCTests/SheetFillWindowDbTests.ToKioskAndUnDelete_WithoutPermission_SaveNothing_AndAreNotLogged` (2026-12-27) | two lines in the Audit Trail for nothing |
| who may delete an EOB (owner) | `EobAmendmentFilesDbTests`: `DeleteEob_OfAPayment_NeedsInsurancePaymentEdit_ForThePaymentsDate` | a user past the date limit was let through |
| the same | `DeleteEob_AtoZ_FileAndRowGone_PreAuthLogsImageDelete_EvenWhileItShows` | no line in the Audit Trail |
| the same | `EobAmendmentWindowSourceTests.Window_UsesTheImagingModulesParts` | the window did not ask |

"Old code" is the whole old `FormImages.cs` and `FormClaimEdit.cs`, and in the other files the old lines alone: the tests of 24 and of the EOB rule call methods that did not exist before, so these had the old
behaviour put into them. The proof changed two tests: the window part of 61 only compared places in the source and would have passed on the old code, so it and 62 open the windows now; and the test of 24 stopped
before it looked for the file, so it is two.

### What reading the API's side found (parity rows 26 and 31)

Built and tested with the images' part 4 ([MA-ROUTE-IMAGES](MA-ROUTE-IMAGES.md#tests)): the full build with analyzers and 35 suites, 10,390 tests, none failed. Each new test failed with the old behaviour put back:

| Row | Test | With the old behaviour |
|---|---|---|
| 26 | `LettersAndEobsRouteTests.AGroupThatTwoComputersChange_KeepsWhatEachDid` | the list was sent as this window had it: the patient whom the other computer added was gone, with the permission it had entered for another, and the one it had removed was back |
| 26 | `LettersAndEobsRouteTests.APatientThatBothComputersAdd_IsInTheGroupOnce` | the stored patient was replaced by a new one, without the permission |
| 31 | `LettersAndEobsRouteTests.ANewLetterMadeAgainAfterALostAnswer_IsTheSameLetter` | another key and another time |
| 31 | `ChartLetterTests/DocxMailMergeTests.Merge_TheSameLetterAgain_IsTheSameFile` | the two files differed |
