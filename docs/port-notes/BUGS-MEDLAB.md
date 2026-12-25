# BUGS-MEDLAB: the bugs of the medical lab reader, and whose an HL7 message is

The bugs of the reader of medical lab messages (`OpenPmsDentalBusiness/HL7/MessageParserMedLab.cs`), found with the OpenPMS API's reader and settled on 2026-12-24: the program and the API do the same. What each bug
did and its rule are in [api-hl7.md](../specs/api-hl7.md#8-bugs-found), section 8, 16, 17 and 22 to 46. The reader is used by the HL7 service and by the one-time reading of old messages in Medical Labs.

## Fixed

`B/` is `OpenPmsDentalBusiness/`, `DI/` is `B/Data Interface/`. The tests are in `BPROCTests`, `MedLabReaderDbTests`, and `Hl7PatientDbTests` for 42 to 44: a message of its own for each bug, read into a scratch database and image folder. Each failed before the fix,
but `ARowWithOnlyAFile_IsNotShown`, which proves that the new rows are not seen.

| Bug | What changed | Where | Test |
|---|---|---|---|
| 16 | The ordering provider's first name | `ProcessORC` | `OrderingProvider_WhoseFirstEntryHasNoFirstName_...` |
| 17 | A message without results, and the lab's window for one | `ProcessMessage`, `DI/MedLabFacAttaches.cs` (`GetAllForResults`) | `AMessageWithoutResults_...` |
| 22 | Notes and files of an order without a result; every file kept, no line for a row that only has a file | `SaveResult`, `ProcessNTE`, `InsertResultForFile`, `DI/MedLabFacilities.cs` | `AnOrderWithoutAResult_...`, `EveryFileOfAnOrder_IsKept`, `ARowWithOnlyAFile_...` (2) |
| 23 | Each segment read once | `ProcessMessage` | `SegmentsThatRepeatToTheEnd_...` |
| 24, 28 | The whole message checked before the first write | `GetRefusal` | `AMessageBuiltWrong_...` |
| 25, 31, 36 | Whose lab it is: two of one name, merged and deleted charts, clones | `GetPatFromPID`, `B/HL7/HL7PatientFinder.cs` (new), `DI/PatientLinks.cs` (`GetPatNumMergedInto`, taken from the X-ray recovery, which now calls it) | `TwoPatients...`, `TheNumberOfAMergedChart_...`, `ADeletedPatient_...`, `AClone_...` |
| 26 | Impossible dates; orders without a reported date are listed | `B/HL7/FieldParserMedLab.cs`, `FormMedLabPatSelect`, `DI/MedLabs.cs` (`GetOrdersForPatient`) | `AnImpossibleDate_...` |
| 27 | No status is Final | `ProcessMSH`, `ProcessOBX` | `AnOrderWithoutAStatus_IsFinal` |
| 29 | A file that is no PDF | `ProcessZEF` | `AFileThatIsNoPdf_...` |
| 30 | Files deleted with their document, not another's | `DI/MedLabs.cs`, `DI/Documents.cs` (`IsFileOfAnother`) | `Reconcile_DeletesTheOldFiles_...`, `DeleteOfAReport_...` |
| 32 | The one-time reading checks all messages first | `DI/MedLabs.cs` (`Reconcile`) | `Reconcile_AMessageBuiltWrong_...` |
| 33, 34 | Notes after `ORC` and `SPM`, specimens after `OBR` | `GetSegDefForNote`, `ProcessMessage` | `ANoteAfterTheOrder...`, `ASpecimenAfterTheOrder_...` |
| 35 | One message at a time | `Process` | `TwoMessagesAtOnce_...` |
| 37 | A second test under one `ORC` | `ProcessMessage` | `ASecondTestOrder_...` |
| 38 | The image folder out of reach | `DI/MedLabs.cs` (`Reconcile`), `FormMedLabs` | `MedicalLabs_WithoutTheImageFolder_...` |
| 39 | Two laboratories of one result | `DI/MedLabFacilities.cs` | `AResultOfTwoLaboratories_...` |
| 40 | Cloud storage | `StoreFile`, `DeleteEmbeddedFile`, `FormMedLabEdit` | `CloudStorage_...` (2) |
| 41 | The heading of an order | `FormMedLabEdit`, `SheetDataTableUtil` | `AnOrderWhoseFirstResultIsEmpty_...` |
| 42 | Merged and deleted charts, the ordinary and the older reader | `B/HL7/MessageParser.cs`, `B/HL7old/`, `HL7PatientFinder` | `OurNumberOfAMergedChart_...`, `AnotherProgramsNumber...`, `TheChartNumber...`, `ADeletedChart_...`, `OlderReader_Merged...` |
| 43 | Impossible dates, and birth dates | `B/HL7/FieldParser.cs`, `EcwSegmentPID` | `AnImpossibleBirthDate_...`, `OlderReader_Merged...` |
| 44 | Two patients of one name and birth date | as 42, `B/Misc/EhrCCD.cs` | `TwoPatients...` (2), `TwoGuarantors...`, `ACloneAndItsOriginal_...`, `OlderReader_TwoPatients...`, `ASummaryOfCare_...` |
| 45 | An alert for a lab with another name or birth date, and the name in the lab's window | `B/HL7/MedLabPatientCheck.cs` (new), `ProcessMessage`, `ProcessOld`, `DI/AlertItems.cs`, `DI/MedLabs.cs` (`ReconcileOld`), `FormOpenDental` (`OpenMedLab`), `FormMedLabEdit`, `FormMedLabs` | `ALabForAnotherName_...`, `ALabWithTheNameOfTheChart_...`, `AChartInUseAgain_...`, `ALabThatStaffMovedAway_...`, `TheAlert_...`, `TheOneTimeReading_...`, `TheLabsWindow_...` |
| 46 | The alert also after a reading that stopped halfway | `ProcessMessage`, `DI/MedLabs.cs` (`IsMessageThereAlready`) | `AReadingThatStopped_...` |

The alert is of the type Generic, which every user with all alerts gets, so no setup or database step is needed; the window it opens is the program's own `FormType` 103 ([FORK-ENUMS](FORK-ENUMS.md)). `AlertItems.GetAlertsItemsForUser`
leaves it out for a user without the Chart. Gallery G-LAB-NAME (`tests/UiRefreshTests/MedLabNameGallery.cs`): Medical Lab Edit at 100% and 150%, with the longest name a laboratory sends.

The Gender box of Medical Lab Edit cut "Female" to "Fema", and Fasting the end of "Yes". The Patient group and the boxes under it are 40 px wider, and the three boxes on the right 16 px narrower; both words are translated (`enumPatientGender`, `enumYN`), as the Family
module does it. `GridRulesTests` sets the words of `grid-runtime-texts` in a text box too now, and fails when one does not fit at 100% or 150%: a text box is measured only when it has rows there, because what staff type is of any length.

The cloud storage of 40 was tried with one that takes nothing (Dropbox, which was removed from the program): a file that is not taken is counted, and a document whose file is not moved stays. Uploading and moving one file over SFTP was not
tried: the tests have no SFTP server.

`Process` keeps its signature; a second one says how many files were not stored. A line in the Windows log that cannot be written (the log's source is made by the HL7 service) no longer stops a message.

## Why a row of its own for a file

A document has no link to an order, only `medlabresult.DocNum` has one, and Medical Lab Edit moves and deletes files by it. Without a row the file would be in the database and nowhere on the screen. The row is not shown: its
texts are empty and its status is F, a kind of row the report has always skipped, and the list the window and the report share leaves it out before that.

## Labs already stored

The reader cannot tell afterwards what it left out or put in the wrong place, but these queries find where to look. They only read, and give numbers and dates. **Show HL7** in the lab's window shows its message, unless images are kept in the
database.

Orders without a result that came after a result in the same message: the note of `ResultBefore` may have lines of this order, and a PDF of this order may be missing (bug 22):

```sql
SELECT m.MedLabNum,m.PatNum,DATE(m.DateTimeReported) AS DateReported,MAX(r.MedLabResultNum) AS ResultBefore
FROM medlab m INNER JOIN medlab b ON b.FileName=m.FileName AND b.MedLabNum<m.MedLabNum INNER JOIN medlabresult r ON r.MedLabNum=b.MedLabNum
WHERE m.FileName<>'' AND NOT EXISTS (SELECT * FROM medlabresult x WHERE x.MedLabNum=m.MedLabNum)
GROUP BY m.MedLabNum,m.PatNum,DateReported ORDER BY DateReported DESC;
```

Orders whose provider has only a last name, or the same first and last name: the last name may be the first name (bug 16):

```sql
SELECT MedLabNum,PatNum,ProvNum,DATE(DateTimeReported) AS DateReported FROM medlab WHERE OrderingProvLName<>'' AND OrderingProvFName IN ('',OrderingProvLName) ORDER BY DateReported DESC;
```

Labs in a chart that was merged into another (bug 31), with the patient it was merged into. The lab's window, Medical Lab Edit, moves them (the **...** button of its Patient box):

```sql
SELECT m.MedLabNum,m.PatNum,l.PatNumTo,DATE(m.DateTimeReported) AS DateReported FROM medlab m INNER JOIN patientlink l ON l.PatNumFrom=m.PatNum AND l.LinkType=1 ORDER BY DateReported DESC;
```

Labs of patients who share name and birth date with another one (bug 25):

```sql
SELECT m.MedLabNum,m.PatNum,DATE(m.DateTimeReported) AS DateReported FROM medlab m INNER JOIN patient p ON p.PatNum=m.PatNum
WHERE EXISTS (SELECT * FROM patient o WHERE o.LName=p.LName AND o.FName=p.FName AND o.Birthdate=p.Birthdate AND o.PatNum<>p.PatNum AND o.PatStatus NOT IN (3,4)) ORDER BY DateReported DESC;
```

## Left as they are

- **A lab read again after its reading stopped is in the chart twice** (17): what the first reading stored stays, with an order without data that waits in Medical Labs. The check for a copy is the API's. Before the last order gets its data its row has no patient, so an
  alert of a reading that stopped just there opens an empty lab; the alert of the next reading opens the right one.
- **The rest of the ordinary HL7 reader** (`B/HL7/MessageParser.cs`, `B/HL7old/`): the other bugs of section 8 are fixed in the API, which replaces it ([api-hl7.md](../specs/api-hl7.md)). So the same text sent again after a refusal is still answered as taken
  (bug 1), and the row stays failed; the next message, with a new text, is read.
- With eClinicalWorks tight or full, the other program gives the patient's number, so a name is never looked for.

## Gate (2026-12-24)

For 16, 17 and 22 to 35, full build, and passed: `BPROCTests` 196, `ImagingTests` 239, `ImagingCaptureTests` 1,032, 9 skipped of 1,041, `EhrTests` 328, 2 skipped of 330, `MiddleTierMockTests` 152, `NoHqTests` 147, `ProjectFileTests` 171, 1 skipped of 172,
`UnitTests` 1,722, 3 skipped of 1,725.

For 36 to 44: full build, and passed: `BPROCTests` 215, `ImagingTests` 239, `EhrTests` 328, 2 skipped of 330, `MiddleTierMockTests` 152, `NoHqTests` 147, `OpenPmsApiTests` 2,287, 24 skipped of 2,311, `ProjectFileTests` 171,
1 skipped of 172, `UnitTests` 1,722, 3 skipped of 1,725.

For 45, and 31 and 42 with charts merged in a circle: full build, and passed: `BPROCTests` 237, `EhrTests` 328, 2 skipped of 330, `BDBMTests` 40, `P262ToolsTests` 40, `RegistryTests` 53, `ODOPTSTests` 267, `InventoryTests` 87, `ImagingCaptureTests` 1,032, 9 skipped of 1,041,
`OpenPmsApiTests` 2,348, 24 skipped of 2,372, `MiddleTierMockTests` 152, `NoHqTests` 147, `ProjectFileTests` 171, 1 skipped of 172, `UnitTests` 1,722, 3 skipped of 1,725, `UiRefreshTests` 506, 93 opt-in or skipped of 599.
