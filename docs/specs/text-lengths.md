# Text lengths: a text is stored whole, shortened on purpose, or not taken

Package TEXT-LENGTHS. Decisions: section 8. Port note: [TEXT-LENGTHS](../port-notes/TEXT-LENGTHS.md).

## 1. The problem

The database server is set to store what fits of a text that is longer than its column, without an error (`MiscData.SetSqlMode`). The program showed the whole
text until the window was opened again; then its end was gone: the end of a prescription's directions, of the urgent medical note, of a check number. Where the end
is what makes a text the right one (the last code of a list, a patient's number after the name, a file's extension), the stored text means something else.

The OpenPMS API refuses a text that is too long and names the field and the limit. So the program must stop a person before that, and must shorten, on purpose, what it
puts together itself.

Three rules:

1. **What a person types is never shortened.** The box takes no more than the column; what cannot fit is told, and the window stays open with the text whole.
2. **What the program puts together is made to fit where it is put together,** in the way its kind needs (section 4), before it is written, to the database or to the API.
3. **A text never moves from an internal field to one that prints, is sent, or that a patient sees,** to find room.

## 2. The widths: one table

`OpenPmsDentalBusiness/Misc/TextLengths/column-widths.txt` has every text column of the database with its width. `tools/column_widths.py` writes it from
`db/init/new-database.sql`; run it whenever that file is made again for a migration step. `ColumnWidthsTests` fails when the two differ.

| Column type | Holds | `ColumnWidth` counts |
|---|---|---|
| `varchar(n)`, `char(n)` | n characters | a character beyond U+FFFF (an emoji) as one |
| `text` | 65,535 bytes | UTF-8 bytes: an accented letter two, a typographic quote three |
| `mediumtext`, `longtext` | 16 MB, 4 GB | the same |

`ColumnWidths.Get<RxPat>(nameof(RxPat.Sig))` answers the width of a class's field. No other place in the code holds a column's width.

## 3. What a person types: `TextLimits`

`WpfControlsOD/Logic/TextLimits.cs`, one object per window, for Windows Forms and WPF boxes alike.

- **`Set`**, once per box when the window is made: `_textLimits.Set<RxPat>(textSig,nameof(RxPat.Sig))`. The box takes no more than the column (`MaxLength`).
- **A paste that does not fit** pastes what fits and shows one short line under the box for a few seconds: "The pasted text did not fit: its end was left out. At most 255
  characters." No message box, nothing while typing.
- **`IsTooLong`**, first in the window's Save. An auto note, a quick paste note, dictated text and other texts set by the program go past a box's limit, and a `text` column counts bytes,
  so Save looks at the texts themselves: "'Sig' is too long to save: it can have 255 characters and has 281. Please shorten it." The box gets the focus, nothing was changed or
  saved, the window stays open. The name is the text of the box's label.
- **A text that is in no box** (a list of codes a window puts together, an input box) is asked for with the static `IsTooLong<T>`.
- A box that takes less than its column on purpose keeps its own limit.
- A box never gets a limit below what is stored: what is stored fits its column. An old record can always be opened and saved.
- **Boxes of `text` columns** have no limit while typing; only Save looks.

`TextLimitSourceTests` reads the source of every window for boxes that are stored in a `varchar` column and have no limit from it. Those few without one are in `tests/UiRefreshTests/Data/text-limits-left.tsv`, with the reason; the list only gets shorter.

## 4. What the program puts together: `TextFit`

`OpenPmsDentalBusiness/Misc/TextLengths/TextFit.cs`.

| Kind | Way | Method |
|---|---|---|
| A text people read: remarks, a description, a note | cut at the end of a word, with "..." after it | `AtWord` |
| A note the program adds lines to (Trojan's benefits) | the oldest lines go, with "..." before the rest | `Newest` |
| A name whose end must stay: a number, "(Copy)" | the beginning is shortened, the end stays | `WithEnd` |
| The name of a stored file | see below | `FileName`, `FileNameWithEnd`, `FileNameLetters` |
| A name or number that is compared with stored ones: a plan's group name and number from an import | the beginning, as the database always stored it, on both sides of the comparison | `Start` |
| A list of codes or keys a person makes | **never cut:** the window says that the list is too long and stays open | `TextLimits.IsTooLong<T>` |
| A list an import brings (adjustment reason codes of an ERA) | the items that fit, whole | `WholeItems` |
| A whole row of another system: a lab message, a processor's file | each text that is too long is cut at a word | `FitRow` |

**Stored file names.** A character that the column cannot hold (beyond U+FFFF, or half of one) would be in the file's name but stored as another sign, so the record would lead to no
file; it becomes `_`, as a character does that Windows does not take. Of the name a file came with, at most 120 bytes in UTF-8 are taken, its ending kept (a dot and up to 20 characters);
the OpenPMS API takes the same. With the date, time and letters before it, the name fits its column, the 255 characters of a file name on Windows, the 255 bytes on other systems, and a path in
its folder. The displayed name stays the sender's. Names that are stored already are never changed.

**The patient's image folder** is the letters of the name and the patient's number. The letters are shortened to what is left of the column, never the number: without it, two
patients could share a folder. A folder that a patient has stays.

**Through the API.** `ApiRowAdapter`, which most areas send their rows through, checks each text it sends against the table and refuses before sending, with the field and the limit, as the API would. A
text that got there too long is one of a person's (its window has no limit yet) or one that was not made to fit: both are to be seen, not cut in silence.
The API's own refusal, `too_long` at a field, is said in the same words for every window, with the field's name in words and the limit: `ApiTransport.GetFieldErrors` puts them there. An API that lists the feature `LongTextRefused` refuses;
one that does not shortens a typed text, and refuses only lists, directions and passwords.

## 5. Prescriptions

- **Edit Rx and the templates:** the boxes have their limits, so what is printed is what is stored.
- **From an e-prescribing service** (`ErxTexts`; through the API, `syncErxPrescriptions` does the same):
  - Directions over 255 characters are cut at the end of a word and end with "... (see Patient Instructions)". The whole directions go in front of **Patient Instructions**, under "Directions:", once: the
    next sync finds the same row and changes nothing, and changed directions replace the ones in front. The medication list gets the whole directions.
  - **Notes** never print and are the staff's or for the pharmacist. Over 255 characters they are cut with "..." and go nowhere else.
  - The drug, the amount, the refills and the pharmacy are cut with "...", never refused.
  - NewCrop's "prescription notes" are its box of additional directions for the patient, joined to the directions as before. A message to the pharmacist that it may send is not read.
- Edit Rx's Patient Instructions, a pharmacy, a procedure and staff's own notes on a prescription stay when the service sends the prescription again.

## 6. Numbers

- **An ERA's check or trace number** has up to 50 characters, the insurance payment's 25. The payment keeps the first 25, as before, so that it matches what is stored; when it is longer, the payment's note has the
  whole number, to find it at the bank. The program compares ERAs by the whole number of the ERA itself, never by the payment's.
- **A referral's SSN or tax number** is stored without dashes, so that nine digits fit.

## 7. Stored texts that were cut before

They cannot be found for certain: a text that fills its column exactly was cut, or just has that length. For prescriptions:

```sql
-- Prescriptions whose directions, notes, amount or drug may have been cut: exactly as long as the column. Reads only.
SELECT RxNum, PatNum, RxDate,
       CHAR_LENGTH(Sig)=255 AS SigFull, CHAR_LENGTH(Notes)=255 AS NotesFull, CHAR_LENGTH(Disp)=255 AS DispFull,
       CHAR_LENGTH(Drug)=255 AS DrugFull, CHAR_LENGTH(Refills)=30 AS RefillsFull
FROM rxpat
WHERE CHAR_LENGTH(Sig)=255 OR CHAR_LENGTH(Notes)=255 OR CHAR_LENGTH(Disp)=255 OR CHAR_LENGTH(Drug)=255 OR CHAR_LENGTH(Refills)=30
ORDER BY RxDate DESC;
```

Compare those with the printed prescription or with the service that sent them.

## 8. Decisions

- Open Dental's columns keep their widths (standing rule).
- The box stops at the width and a paste says that it did not fit; a counter while typing was left out (the least that still tells).
