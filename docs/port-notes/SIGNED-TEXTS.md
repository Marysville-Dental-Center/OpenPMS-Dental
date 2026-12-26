# Port note: SIGNED-TEXTS, what is signed is what is stored

A signature is sealed over the text beside it and is valid as long as that text is the same to the letter. The database does not keep every sign: an emoji becomes one replacement character ([below](#which-signs-are-kept)), and in a note a
hundred or more blanks in a row become one. In some windows the signature was made over the text as it was typed, so it showed as **invalid as soon as the entry was opened again** when the text had such a sign, for example pasted from a
message. `SignedTexts` (`OpenPmsDentalBusiness/Misc`) puts the text in the form in which it is stored, before it is signed.

| Signed text | Before | Now |
|---|---|---|
| Commlog, its note | as typed | as stored (`FrmCommItem`) |
| Procedure note, group note with both signatures, an appended note | as typed | as stored (`FormProcEdit`, `FormProcGroup`, `FormProcNoteAppend`) |
| Orthodontic chart, the cells of a row | as typed | as stored (`FormOrthoChart`) |
| eForm, its answers | as typed | as stored (`EForms.FinishAnswers`) |
| Sheet, its fields | read back from the database first: right. Through the OpenPMS API as typed | as stored on both ways (`SheetSaves`) |
| Treatment plan: its note and rows | read from the database: right | the same |
| Treatment plan: a typed name | as typed | as stored (`TreatPlanSignBox`) |
| Image, its note | as typed | as stored (`FrmDocSign`) |
| Payment plan | amounts, terms and names, from the database: right | the same |
| Chart letter | the bytes of its file: right | the same |
| Sign Notes; notes signed through the OpenPMS API | over the stored note: right | the same |

Perio exams, prescriptions, laboratory orders and medical orders have no signature of this kind.

## Which signs are kept

The columns and the connection hold every character up to U+FFFF. The program used to replace two sorts and missed a third: ticks, telephones and other symbols (U+2600 to U+27FF), which would have been kept; most emoji; but not the newer emoji and other
characters above U+FFFF, nor half of one, which reached the database as "?" or cut the text off. Now there is one rule (`SOut.String`, `StringNote` and `StringParam`), for everything the program stores and for what it sends to the OpenPMS API, which has the same:

| Sign | Stored as |
|---|---|
| a tick, a telephone and any other symbol up to U+FFFF | itself |
| an emoji, old or new, a mathematical letter: anything above U+FFFF | one replacement character (U+FFFD) |
| half of such a character | one replacement character |
| an emoji joined of several (a family) | one for each, with the joiners between them |

What was stored before stays as it is.

**Signatures stored already stay as they are,** and are checked over the stored text as before: one that shows as invalid today goes on doing so until it is signed again. Nothing looks for them.

## Tests

`SignedTextsDbTests` (`BPROCTests`): each of these texts, as the program's own save stores it, is what `SignedTexts` makes of it; an appended note with an emoji, signed in its window, is valid when it is read. `TaskAndCommlogBugsTests`
(`FB2Tests`): the same for a commlog. The signs of the table, in a parameter and in a query, are in the first of the two. `SheetsRouteTests` (`OpenPmsApiTests`): a sheet through the API, new and changed.

Checked on 2026-12-25: a full build; `OpenPmsApiTests` 2,916, 24 skipped of 2,940; `UiRefreshTests` 507, 98 skipped of 605; `FB2Tests` 446, 2 skipped of 448; `ODOPTSTests` 358, 6 skipped of 364;
`BCLAIMTests` 320, 1 skipped of 321; `BPAYTests` 275; `BPROCTests` 272; `ProjectFileTests` 171, 1 skipped of 172; `MiddleTierMockTests` 152; `NoHqTests` 147; `M2APPTTests` 103; `EFormTests` 77; `BAPPTTests` 61; `FeeTests` 58;
`SignatureTests` 55; `P262BillingTests` 55; `BTPTests` 51, 1 skipped of 52; `BDBMTests` 44; `GoldenOutputTests` 41; `SheetTests` 32; `FormatParityTests` 21. Not run: `WindowChecksTests`, and `-Mode Full`.
