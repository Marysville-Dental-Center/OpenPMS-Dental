# TEXT-LENGTHS: a text is stored whole, shortened on purpose, or not taken

Date: 2026-12-25. Design: [text-lengths.md](../specs/text-lengths.md). No schema change, no setting, no layout change.

The database cut a text that is longer than its column without a word. This package has two parts: the texts where the lost end matters most, and the boxes of all windows.

## Built

| Piece | Where |
|---|---|
| The columns' widths, from `db/init/new-database.sql` | `tools/column_widths.py`, `OpenPmsDentalBusiness/Misc/TextLengths/column-widths.txt`, `ColumnWidths` |
| Boxes that take no more, the line under a box, the check at Save | `WpfControlsOD/Logic/TextLimits.cs` |
| Texts the program puts together, names of stored files | `OpenPmsDentalBusiness/Misc/TextLengths/TextFit.cs` |
| Prescriptions of an e-prescribing service | `OpenPmsDentalBusiness/WebBridges/Erx/ErxTexts.cs` |
| The refusal before a row is sent to the OpenPMS API | `Api/Rows/ApiRows.cs`, `ApiRowAdapter.ToSend` |

## Part 1: what changed

| What | Before | Now |
|---|---|---|
| Edit Rx, Edit Rx Template: drug, Sig, disp, refills, dosage code, notes | the chart lost the end, the printed prescription had it | the boxes stop; Save says what is too long |
| NewCrop, DoseSpot | long directions and notes lost their end, and the prescription counted as changed at every sync; a sync emptied the pharmacy, the procedure, the days of supply, the clinic and Patient Instructions, NewCrop's also staff's notes | [section 5](../specs/text-lengths.md#5-prescriptions); what was entered here stays |
| Medical, urgent note | the end was lost | the box stops |
| Edit Payment, check number and bank/branch | the same | the boxes stop |
| An ERA's trace number over 25 characters | the payment had its beginning only | the payment's note has the whole number |
| Remarks and reason codes of an ERA | cut anywhere, the last reason code within | cut at a word with "..."; whole codes only |
| Group number and name from an 834 file, Trojan, pending insurance, an imported sheet | the plan had the first 50 characters, the import compared all of them: another plan, or an edit of the plan at each import | compared as they are stored. The blue book rule for a group number too, whose column has 25 |
| Recall type, fee schedule group, automatic payment entry, appointment type, a procedure's tooth range | the last code or number of a long list was cut and meant another one | the window says that the list is too long and stays open |
| Edit Referral | an SSN with dashes lost its last two digits; the other boxes had no limit | nine digits are stored; the boxes stop |
| A patient's image folder | the number could be lost, so two patients could share a folder | the letters are shortened. Folders that exist keep their names |
| Attachments of e-mails, documents, letters, sheet images, TigerView | a long name was stored cut, or could not be written; a character the column cannot hold was stored as another sign: the record led to no file | shortened before the file is written, with its ending; such a character is `_` |
| A file somebody put into a patient's folder whose name cannot be stored | it was added to Imaging again each time the module opened | it is renamed, then added once |
| An invoice linked by its path | a path that cannot be stored led to no file | the window says why |
| A treatment plan's row text | cut in the database; the API would have refused the whole plan | cut at a word with "..." |
| Default claim notes joined, estimate notes, the note of a repeating charge, a referral that is a patient | cut anywhere | cut at a word with "..."; a referral's narrower boxes as before |
| Lab messages, X-Charge's file | each long text was cut | cut at a word with "..." |
| Copies of sheets, eForms, alert categories, evaluations | a long name lost the "(Copy)" | the name is shortened |
| Every row saved through the row adapter | would be refused by the API | refused before it is sent, with the field and the limit |
| The API's refusal of a long text | its message alone | the field in words and the limit, in every window |

## Part 2: the boxes of all windows

About 740 boxes of 224 windows have their limit from the column's width, and the Save of each window looks at them: varchar columns stop the typing, notes (`text`) are looked at when saving, in bytes. A box that takes less than its column
on purpose keeps its own limit. Beside the boxes:

- the Remarks column where a claim's payment is entered (By Procedure, in Edit Claim, Finalize ERA, and the estimates of a predetermination), a file's name in the attachments, the name of an image preset, a questionnaire's answer;
- Trojan's benefits in Edit Insurance Plan: each fetch adds all of them, so the oldest lines go when there is no more room; before, the newest were lost.

`TextLimitSourceTests` (`UiRefreshTests`) reads the source of every window: a new box of a varchar column without its limit fails, and so does a window that sets limits and does not ask at Save.

[IMG-NAMES](IMG-NAMES.md) checks a stored name before the file is used; this package makes the names that are stored. Names stored before are not changed.

## Tests

`UiRefreshTests`: `TextLimitSourceTests` (every window's boxes). `FormatParityTests`: `TextLengthsTests` (the widths against the SQL file; every way of fitting; file names; directions and notes). `OpenPmsApiTests`: `TextLimitWindowTests` (paste, Save, the real windows over a scratch database) and
`ApiRowsTests.ATextLongerThanItsColumn_IsRefused_NotCut`. `BPROCTests`: the two services' syncs, twice, with what staff typed in between. `M2INSPLANTests`: the 834's long group number. `ImagingTests`: attachments, folders and
files with long names and with characters the column cannot hold.

## Not here

- Texts that were cut before cannot be brought back; [section 7](../specs/text-lengths.md#7-stored-texts-that-were-cut-before) has a query that finds prescriptions to look at.
- `syncErxPrescriptions` gets directions and notes cut to 255 characters until the pinned specification takes them whole.
- A few boxes without a limit, each with its reason: `tests/UiRefreshTests/Data/text-limits-left.tsv`.
