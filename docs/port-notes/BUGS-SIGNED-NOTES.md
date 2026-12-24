# Port note: BUGS-SIGNED-NOTES, tools that changed signed notes, zero dates, a sheet deleted from the Chart

Four bugs of the program, found while the OpenPMS API's operations for the same tools were built, and two more found with them. All are Open Dental's own and are fixed in the program; the exact rules for the API are
in section 9 of the areas' documents: [tasks and commlogs](../specs/api-tasks-commlog.md#9-bugs-found) 48 to 51, [procedures](../specs/api-procedures.md#9-bugs-found) 35,
[images and forms](../specs/api-images-forms.md#9-bugs-found) 39 and 40. No fork step, no layout change.

| Bug | What changed | Files | Test |
|---|---|---|---|
| Notes White Space trimmed signed procedure notes and commlogs, whose signature then showed as invalid | A signed note stays as it is; the log names it: `procnote.Note: 2 signed, left as they are: ProcNoteNum 5, 9` | `DatabaseMaintenances.cs` | `NotesWhiteSpace_LeavesASignedNoteAsItIs_AndNamesIt` |
| Spec Char removed the character 0 from them, with the same result | The same; the window shows and files the log when there are such notes. The check `SpecialCharactersInNotes` counts only what the tool will change, and names the signed ones | `DatabaseMaintenances.cs`, `FormDatabaseMaintenance.cs` | `SpecialCharacters_LeavesASignedNoteAsItIs_AndNamesIt` |
| `DatesNoZeros` never repaired some columns: it set the column's default, which is itself `0000-00-00` | `0001-01-01` there (`GetValueForZeroDate`). A signed row keeps its date where the signature is made over it, and is named in the log (`GetSignedDateCondition`) | `DatabaseMaintenances.cs` | `DatesNoZeros_RepairsAlsoWhereTheDefaultIsAZeroDate`, `ValueForAZeroDate`, `DatesNoZeros_LeavesTheDateOfASignedRow_AndNamesIt` |
| Spec Char never removed symbols like ☀ from appointment notes and patients' address notes, and the check found them again each time: the character was changed on its way into the query | It is sent as it is | `DatabaseMaintenances.cs` | `SpecialCharacters_RemovesASymbolThatPOutChanges` |
| A referral letter kept as a PDF was deleted from the Chart without Sheet Delete and whatever the lock date | The Chart asks what the sheet's own window asks: Sheet Delete for the sheet's date, with the exception its layout may have. Counted and said as skipped | `ControlChart.cs` | `ALetterKeptAsPdf_NeedsSheetDelete_AndTheLockDate` |
| The Delete key in the progress notes deleted **any** sheet, without a permission, and the monitoring report entries the program says cannot be deleted; the menu's Delete is off for them. The last planned procedures of a preauthorization were deleted too | Skipped, with a message: "Not a kind of item that is deleted from here.", or the preauthorization's own | `ControlChart.cs` | `AnotherSheet_IsNotDeletedWithTheDeleteKey` |

## What a signature covers

A signature is encrypted with a key made of what was signed, so any change of that text makes it show as "Invalid Signature". Of the columns these tools change, two are signed:

| Column | Signed when | The key |
|---|---|---|
| `procnote.Note` | `Signature` is not empty, or `Signature2` (a group note's second signer) is not | the note and its user; for a group note also its dates and the numbers of its attached procedures |
| `commlog.Note` | `Signature` is not empty | user, date and time, mode, sent or received, note |

Each `procnote` row is one version of a procedure's note with the signature of that version, so the row alone says whether it is signed. An older version stays as it is too when it is signed, also when the version that
is shown now is not. The conditions are in one place, `DatabaseMaintenances.GetInvalidCharTargets`, which the Invalid Characters (GDI+) tool has used since it was made.

Not covered by any signature: the other columns of the three lists, among them `appointment.Note` and `ProcDescript`, `procedurelog.Surf`, `patient.AddrNote`, `insplan.PlanNote` and `securitylog.LogText` (the log's hash is
gone). Treatment plans, payment plans, sheets, eForms, orthodontic charts, prescriptions and images have signatures over their own tables, which these tools do not change.

**A signed note with the character 0 in it is valid today**: the text the database gives back has the character, as the text that was signed did, and the key of a mouse signature is a hash of all of it. The program's own
windows cannot make one, as they remove the character before they store a note; it comes from Sign Notes on a note that had it already, or from another program. A signature pad gets the text itself; whether its library reads past
the character was not tried, but it reads the same at every check. So leaving the note is right in both cases.

## Signatures already broken

Nothing is repaired. A signature made with the mouse, or a digital one, can be checked by a query, as the program checks it; the queries below only read. They list signed notes whose signature does not fit the text as it is
now. **Not each of them was broken by a tool**: a note can also have been changed by another program, or signed on a computer with other date formats. The commlog and group note queries expect the date format of a US
computer. A signature of a pad cannot be checked this way: open the note, which shows it. What the text was before is only in a backup.

For commlogs, `DateTStamp` is when the row last changed: several with the same time are one run of a tool.

Commlogs:

```sql
SELECT CommlogNum,PatNum,CommDateTime,DateTStamp
FROM (
	SELECT CommlogNum,PatNum,CommDateTime,DateTStamp,FROM_BASE64(Signature) AS Sig,
		UNHEX(MD5(CONVERT(CONCAT(UserNum,DATE_FORMAT(CommDateTime,'%c/%e/%Y %l:%i:%s %p'),
			ELT(Mode_+1,'None','Email','Mail','Phone','InPerson','Text','EmailAndText','PhoneAndText','Fax'),
			ELT(SentOrReceived+1,'Neither','Sent','Received'),Note) USING utf8mb4))) AS SigKey
	FROM commlog
	WHERE Signature!='' AND SigIsTopaz=0
) signed
WHERE IFNULL(CONVERT(AES_DECRYPT(CONCAT(LEFT(Sig,16),AES_ENCRYPT('',SigKey)),SigKey) USING latin1) REGEXP '^-?[0-9]+[.,][-0-9.,;]*$',0)=0
ORDER BY DateTStamp;
```

The notes of procedures, the version that is shown:

```sql
SELECT ProcNoteNum,PatNum,ProcNum,EntryDateTime
FROM (
	SELECT procnote.ProcNoteNum,procnote.PatNum,procnote.ProcNum,procnote.EntryDateTime,FROM_BASE64(procnote.Signature) AS Sig,
		UNHEX(MD5(CONVERT(CONCAT(REPLACE(procnote.Note,'\r\n','\n'),procnote.UserNum) USING utf8mb4))) AS SigKey
	FROM procnote
	INNER JOIN procedurelog ON procedurelog.ProcNum=procnote.ProcNum
	INNER JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum AND procedurecode.ProcCode!='~GRP~'
	WHERE procnote.Signature!='' AND procnote.SigIsTopaz=0
		AND NOT EXISTS(SELECT * FROM procnote later WHERE later.ProcNum=procnote.ProcNum
			AND (later.EntryDateTime>procnote.EntryDateTime OR (later.EntryDateTime=procnote.EntryDateTime AND later.ProcNoteNum>procnote.ProcNoteNum)))
) signed
WHERE IFNULL(CONVERT(AES_DECRYPT(CONCAT(LEFT(Sig,16),AES_ENCRYPT('',SigKey)),SigKey) USING latin1) REGEXP '^-?[0-9]+[.,][-0-9.,;]*$',0)=0
ORDER BY ProcNoteNum;
```

Group notes, the first signature of the version that is shown:

```sql
SELECT ProcNoteNum,PatNum,ProcNum,EntryDateTime
FROM (
	SELECT procnote.ProcNoteNum,procnote.PatNum,procnote.ProcNum,procnote.EntryDateTime,FROM_BASE64(procnote.Signature) AS Sig,
		UNHEX(MD5(CONVERT(REPLACE(CONCAT(DATE_FORMAT(procedurelog.ProcDate,'%c/%e/%Y'),DATE_FORMAT(procedurelog.DateEntryC,'%c/%e/%Y'),procnote.UserNum,procnote.Note,
			IFNULL((SELECT GROUP_CONCAT(procgroupitem.ProcGroupItemNum ORDER BY procgroupitem.ProcNum SEPARATOR '') FROM procgroupitem
				WHERE procgroupitem.GroupNum=procnote.ProcNum),'')),'\r\n','\n') USING utf8mb4))) AS SigKey
	FROM procnote
	INNER JOIN procedurelog ON procedurelog.ProcNum=procnote.ProcNum
	INNER JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum AND procedurecode.ProcCode='~GRP~'
	WHERE procnote.Signature!='' AND procnote.SigIsTopaz=0
		AND NOT EXISTS(SELECT * FROM procnote later WHERE later.ProcNum=procnote.ProcNum
			AND (later.EntryDateTime>procnote.EntryDateTime OR (later.EntryDateTime=procnote.EntryDateTime AND later.ProcNoteNum>procnote.ProcNoteNum)))
) signed
WHERE IFNULL(CONVERT(AES_DECRYPT(CONCAT(LEFT(Sig,16),AES_ENCRYPT('',SigKey)),SigKey) USING latin1) REGEXP '^-?[0-9]+[.,][-0-9.,;]*$',0)=0
ORDER BY ProcNoteNum;
```

The first block of the signature is decrypted alone: with the right key it is the first points of the signature, digits and commas; with another it is anything. The queries need the server's own
`block_encryption_mode`, `aes-128-ecb` (`SELECT @@block_encryption_mode`, where the server has that variable).

## The columns with a zero default

`commlog.CommDateTime`, `emailmessage.MsgDateTime`, `payment.PayDate`, `payplan.PayPlanDate`, `paysplit.ProcDate`, `perioexam.ExamDate`, `refattach.RefDate`, `rxpat.RxDate`, `schedule.SchedDate`, `screen.Birthdate`,
`screengroup.SGDate` and `securitylog.LogDateTime` have a zero date as their default; `anestheticrecord.AnestheticDate`, `anesthmedsintake.IntakeDate` and `anesthmedsinventoryadj.TimeStamp` have none, and one
zero date there ended the whole Fix with an error. The test holds the list against the schema. A column with a proper default gets it, as before; `NOW()` is for a timestamp without one, of which the schema has none.

**Dates under a signature.** `commlog.CommDateTime` of a signed entry; `procedurelog.ProcDate` and `DateEntryC` of a group note (`~GRP~`) with a signed version; `treatplan.DateTP` with either signature;
`orthochartrow.DateTimeService` of a signed row. These rows keep a zero date, and the log names them: `commlog.CommDateTime: 1 signed, left as they are: CommlogNum 5`. In the program it would make no difference: it reads a zero
date as `0001-01-01`, so the key is the same before and after a repair (the test checks a commlog both ways). `securitylog.LogDateTime` is repaired: nothing computes or checks the log's hash any more
([remove-security-log-hash.md](../specs/remove-security-log-hash.md)). No other signature or check has a date in it.

## Tests

`SignedNotesDbTests` (7, in `BDBMTests`) and `ChartSheetDeleteTests` (2, in `FB2Tests`, with the Chart module itself), on scratch databases. The tests of the four bugs and of the Delete key were run on the code before and
failed; the one of the symbols failed in the first gate, as another test's symbol that stayed. The queries above are run by a test from this page, on signatures the program accepts and on ones it refuses. The tools were
not run in their window, and no signature pad was tried.

Gate of 2026-12-23, a full build with analyzers and 12 suites: 5,270 tests, 5,239 passed, 30 skipped, 1 failed (that symbol). After the change of the signed dates and of Spec Char, the suites these touch: `BDBMTests` 37,
`UnitTests` 1,722, 3 skipped of 1,725, `MiddleTierMockTests` 152, `ProjectFileTests` 171, 1 skipped of 172, `NoHqTests` 147, none failed at the end. From the first run: `FB2Tests` 433, 2 skipped of 435; `OpenPmsApiTests` 2,212,
24 skipped of 2,236; `BPROCTests` 160; `BSHELLTests` 91; `SignatureTests` 55; `BMEDTests` 31; `SheetTests` 31.
