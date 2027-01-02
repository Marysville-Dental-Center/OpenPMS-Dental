# READS-FORMS: sheets, eForms, their lists, the kiosk and the import, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

The comparison before the building: what each window reads, which operation of the OpenPMS API has it, and what is missing.
It takes up [READS-IMAGES, part 2](READS-IMAGES.md#part-2-forms-letters-and-labels), whose missing operations (`getPatientForms`, `fillSheet`,
`fillSheets`, `fillEForm`, the pictures of `getSheetWhole`) are in the specification since. The saves are built
([api-images-forms.md](../specs/api-images-forms.md)); the rules for reading are those of [api-reads.md](../specs/api-reads.md).

Compared with the specification of 2026-12-29 and by reading the program's code. Nothing was tried against the service.

**Not here:** the practice's own files (pictures of a layout, letter templates, blank forms, claim forms' backgrounds) and Letter Merge, which are
a piece of their own; statements, treatment plans, payment plans, deposit slips, checks, ERAs and results of a medical laboratory, whose
figures belong to their areas; the setup windows of layouts; screening groups with their sheets; the patient dashboard, whose values come from the module that shows it.

## 1. The windows

"Any module" is the permission of any one of the modules, which these windows need today at most.

| Window | Reads today | Operation | Missing |
|---|---|---|---|
| Patient Forms | patient, list (sheets, eForms, documents), when each was submitted | `getPatientForms` (any module) | nothing |
| Patient Forms: Add, Pre-Fill, Copy | layout from memory, then the filling of section 2; the last place in the kiosk's queue | `fillSheet` with `FromSheetNum`, `fillEForm`; the place is given by `saveSheet` (`ToKiosk`) | nothing |
| A sheet (`FormSheetFillEdit`) | whether somebody changed it, fields, pictures, the rows of its grids | `getSheetWhole` with its `ETag`, `Grids` and `Pictures`; pictures through `getDocumentView`, `getMountView` and their files with `SheetNum` | the picture of a layout: section 4 |
| A sheet: Print, E-mail | patient's name and e-mail address; of a lab slip the laboratory's address; of a referral slip or letter the referral's | `getPatient`; `getLabCase` and `listLaboratories`; referrals are in memory | M5 |
| A sheet: tooth chart (referral letter) | tooth marks, procedures, ortho hardware | `getChartModule`, `listToothInitials`, `listOrthoHardwares`: all need `ChartModule` | M4 |
| Procedures for a consent form (`FormSheetProcSelect`) | all procedures of the patient | `listProcedures` (four modules) | M6 |
| Appointment for a letter or consent form (`SetApptProcParamsForSheet`) | the patient's appointments, then the window Other Appointments | `listAppointments` (`AppointmentsModule`) | M6 |
| A sheet that was kept as a PDF (`ShowSheet`) | the document, its file in the folder | `getDocumentFile` with `SheetNum` | nothing |
| An eForm (`FrmEFormFillEdit`) | whether somebody changed it, fields; the birth date, for what only a minor's guardian sees | `getEFormWhole`, `getPatient` | nothing |
| An eForm: insurance, family | coverage of the family and pending insurance to choose, the words for the one chosen; members of the family, and the name of the one chosen | `getInsPlansToChoose` (any module) has the subscriptions; `listInsPendings` needs `FamilyModule` | M2 |
| Exam Sheets | the patient's exam sheets with all their fields, for the small preview | `listSheets`, and `getSheetWhole` of the one that is chosen: section 11 | nothing |
| Import (`FormSheetImport`) | patient, emergency contact, family's addresses, coverage with plans and carriers, allergies, problems, medications, referral, patient fields, vital signs, pending insurance, scanned insurance cards | `getPatientFormImport` (M1): section 9 | `DateTStamp` of the medical history |
| Kiosk (`FormTerminal`) | its own row, the forms in the queue | `getFrontdeskKiosk`, after each `frontdesk.kiosk.updated`; each form with `getSheetWhole` | the kiosk that opens from Patient Forms: M3 |
| Kiosk Manager | all kiosks, the patient of each, the forms in the queue | `listFrontdeskKiosks` (`Forms`) | the queue of a patient who is on no kiosk yet: M3 |
| Questionnaire (`FormFormPatEdit`) | the row, its answers, a list of questions that nothing uses | `getFormPat` with `Questions` (Chart or Account, the two that open it) | nothing; the unused question goes |

## 2. Filling: `fillSheet`, `fillSheets`, `fillEForm`

Each place that makes a sheet, and what it hands over:

| From | Kind | With |
|---|---|---|
| Patient Forms, the main toolbar's letters and consent forms, the Chart, Exam Sheets, automations | the layout's | `PatNum`; `AptNum`, `ProcNums` where the layout names them |
| Labels: patient, address, X-ray, text, carrier, referral, appointment | the label's | `fillSheet` one by one, `fillSheets` for a list of carriers, patients or appointments |
| Lab case | lab slip | `LabCaseNum`, `TreatmentPlanProcNums` |
| Referrals of a patient, the main toolbar, automations, dictated letters | referral slip or letter | `ReferralNum`, `ProvNum`; its grid is `ReferralLetterProceduresCompleted` |
| Prescription, several prescriptions, instructions | Rx | `RxNums` |
| Routing slips, treatment finder | slip, letter | `fillSheets` |

Each of these places fills its sheet through `FormOpenL.TryFill`: under the progress window once it goes through the API, and when there is no answer or a refusal it says why, and nothing is opened, printed or
marked as printed. Several in a row (letters, labels, carriers, routing slips) go on without the one that failed and name those left out in one message at the end (routing slips by their number and the reason alone, for only appointments' numbers are known there); prescriptions on one sheet are printed all or not at all.

What each kind needs is a table in the specification (`fillSheet`, "Which records a kind needs"); `FormFillKindsTests` holds it against what the program sends, for every kind and every label. A plan without a
carrier has no label: the program says so and asks nothing (before, the API's refusal was shown, and from the database an empty label was printed).

All of them fit. **What has to be compared before any window leaves the database:** both fillers side by side on made-up patients, each kind, field
by field, and each of the words in brackets (`EnumStaticTextField`) one by one. The values are whole, not masked (READS-IMAGES, Q2).

One thing the specification doesn't say: whether `[ExamSheet:Name;Field]` in a letter, a referral slip or a referral letter is filled from the
patient's latest exam sheet of that name, as the program does (M8).

**An entry under "Other"** is nothing without its words, so `[activeAllergies]` says "Other (kiwi)", from the allergy's reaction; an allergy of its own name stands alone. A problem's words
are in its note, where staff write too, and nothing there tells the two apart. So `[activeProblems]`, the typed box of a new eForm (`problemsOther`) and the summary of care have a problem's note only when it is exactly
what the patient wrote: a problem typed or answered with Yes on one of their eForms that is not waiting for them, or a box or text of a patient form or medical history sheet (`PatientsOwnWords`). Any other note stays
in the chart: the paper says "Other", and the eForm leaves the entry out, which its import then does not take for one that the patient removed.

## 3. What makes a window old

- **The list** (Patient Forms) has its rule in the specification, and the saves bring it along (`x-screens`).
- **An open form is never filled anew by an event.** When `sheet.updated` or `eform.updated` comes with its number, it says that somebody else
  changed it; the save would refuse it by the `ETag`. One without typed text is read again.
- **What is printed, e-mailed or made into a PDF right after a save** is the sheet as the save's own answer has it, with its grids and the laboratory's
  address, and never a new read. Somebody without Sheet Edit may go on saving a sheet that they made: for 12 hours while it isn't signed, for one
  hour once it is (settings of the service). Reading it again needs the right.
- **The kiosk** follows `frontdesk.kiosk.updated` and no longer asks every four seconds. When the connection is gone, it says so as today, and asks
  once when it is back.
- **The import** reads when it opens. What changes meanwhile is refused by the saves, each with its own check.

## 4. The picture of a layout

A picture that belongs to the layout is a file of the practice, not of the patient. Four places ask for one: the sheet on the screen
(`FormSheetFillEdit`), on paper and as a PDF (`SheetDrawingJob`, `SheetPrinting2`), and its size (`SheetUtil`). Each looks for a path of its own today.
They get one method that gives the picture by its name, or nothing: with the clinic's own one first on paper and in a PDF, as today. Through the API
it is `getPracticeFile` with `SheetImages`, `Name` and `ClinicNum`, asked in the background and kept with its `ETag`. The method belongs to the piece
for the practice's files; the forms only call it.

## 5. What the service has to add

Most important first.

| | What | Why |
|---|---|---|
| M1 | **One answer for the import**, for a sheet or an eForm of the patient: the patient with the fields that `importPatientForm` takes, the emergency contact, whether the family has the same address and phone, coverage 1 and 2 with subscriber, plan, carrier and relationship, allergies, problems and medications with their names, stopped ones too, the source of the referral, patient fields, the latest vital signs, pending insurance, and the numbers of the scanned insurance cards. For any module, masked as `getPatientEdit` masks, no opening of the record | The window opens from Patient Forms with the permission of any module. `getPatientEdit` needs `PatientEdit`, `getFamilyModule` needs `FamilyModule` and writes a view, `getChartHealthHistory` needs `ChartModule` and `MedicalInfoViewed` |
| M2 | **Pending insurance of the family** in `getInsPlansToChoose` (number, carrier, subscriber and their name, subscriber's ID), and the names of the family's members in it when they aren't there | An eForm opens with any module's permission, on the kiosk too |
| M3 | **The queue of a patient on the shared device**: the forms with a place in it, of every kind, in its order, also while the patient is on no kiosk. As a filter "above 0" of `listSheets` for any module, or an operation beside the kiosks | Kiosk Manager shows it before "Load"; the kiosk that opens from Patient Forms has no row at all. `getPatientForms` has the places, but not of an exam sheet or a letter |
| M4 | **What a referral letter's tooth chart needs** (tooth marks, procedures, ortho hardware) for whoever may fill or open that letter | `fillSheet` leaves the drawing to the client |
| M5 | **The e-mail address of a lab slip's laboratory**, with `getSheetWhole` or by a question for any module | `getLabCase` needs the appointments, the Chart or the treatment plan |
| M6 | **Procedures and appointments to choose from** for a sheet, for any module | as `getImagesToChoose` does for images |
| M7 | A wish: `listSheets` with the fields (`Include=Fields`), for Exam Sheets | one call instead of two |
| M8 | A sentence on `[ExamSheet:Name;Field]`, and the words if they aren't filled | section 2 |

## 6. The order of building

1. Patient Forms and opening a sheet or an eForm that is there, with its pictures, printing and e-mail.
2. The new ones: `fillSheet` and `fillEForm` for forms, letters and consent forms, then labels, slips and prescriptions; before it, both fillers side by side.
3. The kiosk and its manager (M3).
4. The import (M1).
5. Exam Sheets, questionnaires.

1 and most of 2 wait for nothing. Each part is switched off until the area is on, as the Images module is.

## 7. The kiosk and its manager, as built

`Kiosks` has the calls and `KioskWatch` the reading of both windows (`OpenPmsDentalBusiness/Api/Images`); `FormTerminal.Reads.cs` and `FormTerminalManager.Reads.cs` show the answers. Reading and writing
switch together: with the area on, no kiosk has a row in `terminalactive`, since what one computer writes another reads.

| The program did | Through the API |
|---|---|
| At the start: the rows this Windows session left behind deleted, the name looked for, a row added, a signal sent | `openFrontdeskKiosk`, in one step; `name_in_use` asks for another name, as before |
| Every 4 seconds: its row and the patient's forms | `getFrontdeskKiosk` after `frontdesk.kiosk.updated`, and when the events are connected again. Every 4 seconds only while no events come or the last answer didn't; the line about the lost connection shows as before |
| Its row is gone | 404: an open form closes, and the kiosk with it |
| A patient without forms is taken off | `clearFrontdeskKiosk` with `PatNum` |
| Done: the forms leave the queue, the patient leaves the kiosk, a signal | `clearFrontdeskKiosk` with `PatNum` and `IsDone`, in one step. An answer from before it is not shown any more |
| Closing: the same, and the row deleted | `closeFrontdeskKiosk`, which clears the queue too |
| The password compared with the preference | `checkFrontdeskKioskPassword`. The password comes to no computer. Without an answer nobody can tell whether it is right, and the kiosk stays open and says why |
| The kiosk from Patient Forms, on this computer | `getPatientKioskForms`; it is on no list, as before |
| Manager: every row, each patient's name by a read of its own, the forms of the selected one | `listFrontdeskKiosks` has them all; beside it `getPatientKioskForms` and the name of the patient who is selected in the program, whose name is asked for once |
| Manager: Load, Clear, Delete | `loadFrontdeskKiosk`, `clearFrontdeskKiosk`, `closeFrontdeskKiosk`. A kiosk that somebody else loaded meanwhile is refused (`occupied`), where the program put the second patient over the first |
| Manager: the password in its box | the box is blank and the line beside it says "Saved. Blank keeps it."; **Clear** takes the password away with the next save |

The signal `Kiosk` is not sent any more: each save that sent it goes through the API, whose event takes its place. So a kiosk opens with the signal interval off, too. Account, the Chart and Family ask whether
a patient is on a kiosk "entering info" before they are edited; no kiosk has had that state for years, and through the API nothing is asked (`TerminalActives.PatIsInUse`).

What the service could add: `x-changed-by` of `getFrontdeskKiosk` and `listFrontdeskKiosks` (`frontdesk.kiosk.updated`), so that both windows can stand on the common screen classes; until then they subscribe
to the event themselves.

## 8. What a new sheet is made for, as built

`SheetRecords` (`OpenPmsDentalBusiness/Api/Images`) reads both through `getRecordsForSheet`, each time the one part that is needed.

- **The procedures for its grids** (`FormSheetProcSelect`): the window opens at once and fills when the answer is there. Without one it says why and closes, as with Cancel.
- **The appointment that its texts name** (`SheetUtilL.SetApptProcParamsForSheet`): with none or one there is nothing to choose. With several the window Other Appointments opens, which belongs to the
  appointments and reads for itself. Without an answer no form is made; before, there was always one.
- **The tooth chart of a referral letter** (`LetterToothCharts`, the toolbar's letter and the automation): `getLetterToothChart` with the layout's number has the work of the day, the marks of the teeth and the ortho
  hardware; the program draws it. The table of the day's work comes with the filling.

## 9. The import, as built

`FormImportRecords` (`OpenPmsDentalBusiness/Api/Patients`) has what the patient's records say, for the window that imports a sheet or an eForm (`FormSheetImport.Reads.cs`): from the database as before, or from one
answer of `getPatientFormImport`, in the background. The window makes its rows of it by the same code either way. Without an answer it says why and closes.

- **A birth date or a number that the user may not see** isn't in the answer. The API says whether the form has another one (`BirthdateDiffers`, `SSNDiffers`), and that sets the tick. If the form is blank there and
  the row is imported, the stored value is taken away, as before (`PatientFormSave.HiddenCleared`).
- **Allergies, medications and problems** come with the answer, each with its last change (`DateTStamp`): whether an eForm had shown an entry goes by that, so an answer without it is refused. The practice's list of
  allergies, in which the names on the form are looked up, is read in the same background step.
- **An e-mail address that another patient has** is said before anything is saved, as before: the insurance is saved ahead of the patient. `searchPatients` answers it, only when the form changes the address, and the address is in no
  URL (`PatientEmailRule.GetOtherWithEmail`). Add Family doesn't ask: the family is one save, and the refusal names the patient.
- **Allergies, medications and problems** are read with their own lists still, in the same background step: whether an eForm had shown an entry goes by the entry's last change, which the answer doesn't have. What the
  service should add: `DateTStamp` in its `Allergies`, `Problems` and `Medications`. Marked in the code (`FALLBACK until getPatientFormImport.Allergies.DateTStamp`).
- **What an eForm offers to choose from** (`EFormFamily`, `OpenPmsDentalBusiness/Api/Images`): the persons of the family and its insurance, `getInsPlansToChoose` with `ForForm`. It is asked again each time somebody opens
  one of the two windows to choose from, and once for the words that a form shows of an earlier choice. What is not of the family any more is asked for by itself through the shared plain readers
  ([PLAIN-READS](PLAIN-READS.md)); those of pending insurance are routed here (`listInsPendings`, `getInsPending`).
- **The vital signs** of an eForm go to the API as measures; it finds the codes and the percentile itself, so the birth date isn't asked for.

## 10. A sheet on paper: the patient's images

What is printed, saved as a PDF or sent by e-mail is drawn by the program from the sheet's fields. The pictures of its layout come from `getPracticeFile` ([READS-FILES.md](READS-FILES.md)); an image or a mount of the
patient (`PatImage`) was still read from the database and the images folder.

| Place | Through the API |
|---|---|
| Printing, PDF: an image | `getDocumentView` and its file (`ImageFiles.GetBitmapForPaper`): cropped, turned, with its window and filters. The drawings are on a DICOM image only, as before |
| Printing, PDF: a mount; the window that fills the sheet | `getMountView`, `getDocumentView` with their files. `ImageHelper.GetBitmapOfDocumentFromDb` and `MountHelper.GetBitmapOfMountFromDb` go that way by themselves, for whoever calls them |
| The heights before printing | nothing: the place of a patient's image never changes its height |
| The Chart's layout after somebody signs in again | nothing: the practice's default comes from the lists in memory, which are current. Before, it was read past them |

Each image is asked for as the sheet's (`SheetPictures.UsePatImages`: `For=Sheet` with the patient and the sheet), so that whoever may see the sheet needs no right to the Images module. An image, a mount or a file that is
gone, and a file that is no picture, leave the field blank, as before.

Labels, routing slips and prescriptions, several on one sheet too, are filled by `fillSheet` before they are printed; printing them reads nothing more. Statements and laboratory reports are not of this section: their
grids still come from the database while the sheet is drawn.

**A built-in sheet has this version's places** (`OwnBuiltInLayout`, every one that `fillSheet` fills): the API fills it on its own copy of the built-in layouts, which can be older and have less room. The texts are the API's, and so is the
large VOID of an unused place on Rx Multi. When the two layouts don't have the same fields, by number, kind and name, the sheet stays as the API sent it, and a line goes into the log. A practice's own layout is never touched. The rules are
in [SHEET-FIT](../specs/sheet-fit.md).

Tests: `tests/OpenPmsApiTests/SheetPictureReadTests.cs`, each picture both ways, pixel by pixel.

## 11. Exam Sheets and questionnaires, as built

- **Exam Sheets** (`FormExamSheets.Reads.cs`): the list is one question for all types (`listSheets`), and the types are picked out of it here. The page beside it is that of the sheet that is chosen (`getSheetWhole`), read in
  the background and drawn once. Opening a sheet reads it anew. So the fields of all sheets, which the program read for the one page, aren't needed (M7).
- **A questionnaire** (`FormFormPatEdit.TryRead`, from the Account and the Chart): its row and its answers (`getFormPat`, `listQuestions`). One that was deleted meanwhile is said to be. The list of questions that nothing used isn't read any more.

## 12. The measure

What [api-reads.md, 15.4](../specs/api-reads.md#154-the-measure) asks for. Counted against the stand-in in every run (`ReadBudgetTests.EveryScreen_StaysWithinItsCalls`), with a patient who has 40 sheets of 120 fields each:

| Screen | Budget, cable / Wi-Fi | Calls |
|---|---|---|
| Patient Forms | as Edit Appointment until it is measured, 140 / 160 ms | 1 |
| A sheet | the same | 1, and one for each picture on it |

The times of both ways come with `ReadBudgetTests.MeasureScreens`, on a computer with nothing else to do; they aren't taken yet. The import, Exam Sheets and a questionnaire are opened seldom and have no budget of their own:
the import is one call (two to five for an eForm with a medical history, until the answer has the last change of each entry), Exam Sheets is three (the patient's name, the list, the page), a questionnaire two.
