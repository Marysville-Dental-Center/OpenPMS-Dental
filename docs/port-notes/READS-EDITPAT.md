# READS-EDITPAT: Edit Patient and its referral windows, read through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Of package RD-3 of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure). **Switched off,** as all reading through the API is: `ApiRouting.AreasReadInThisBuild` stays empty, and the windows read the database as before. The nearest example is [the Family module](READS-S3.md).

## What the windows read today

Counted by a test on made-up data, after everything that is read once per start is in memory:

| Window | Reads of the database | Which |
|---|---|---|
| Edit Patient, a family of three | 14 | The family, the patient's note, restriction, EHR data (2), races, opt-outs, referral attachments, specialty and responsible party, and the relationships: one for each member, and the patient's once more |
| The patient's referrals | 1 | The attachments |
| Edit Referral Attachment | 1 | The slips that name the referral |
| Edit Referral | 4 | Its clinics, who came from it and who was sent to it, its commlogs |
| Edit Referral, a new one made of a patient | 4 | The patient's family, and the same without the commlogs |
| Select Referral | 1 at opening, and 1 again at each letter typed | All referrals |

Edit Patient's 14 are one question when it is read through the API, however large the family is.

## The plan

| | Piece | State |
|---|---|---|
| 1 | Edit Patient opens with one question (`getPatientEdit`), and its save goes with that answer | built |
| 2 | The windows that open it (the three modules, Select Patient, a new family member, alerts, screenings) take the patient from it | built |
| 3 | Edit Referral (`getReferralWhole` with `listRecordUses`) and Select Referral (the list in memory, the clinic links read once) | built |
| 4 | The patient's referrals and Edit Referral Attachment (`getPatientReferrals`) | built |
| 5 | The next chart number (`getNextChartNumber`), who has a taken one, the times of future appointments | built |
| 6 | The counties, from their list in memory | built |

## How Edit Patient does it

- **`PatientEditParts` is everything the window opens with,** in one piece: from the database as before (`FromDatabase`), or from one answer (`FromAnswer`). `FormPatientEdit.FillWindow` fills the fields from it by the same code either way.
- **While the answer is on its way** the window stands, empty, and takes neither click nor key; after 150 ms it says "Loading...". Without an answer it says why and closes; for a new patient that is Cancel, as before.
- **It does not follow what changes.** The save goes with the version of the answer the window opened with. When that is old, the patient is read anew, and only what this window and somebody else both changed is refused, by the name of the field.
- **Only the parts of the save go back:** what the answer has besides (the names of races, the family, the attachments) is never sent.
- **Referral attachments** are read again by themselves (`getPatientReferrals`) after the windows that change them.
- **What is asked before a save** (another patient of the same name, future appointments, a taken chart number or e-mail address, a merged chart) is asked by the save itself.

- **A chart number that is taken** is said with the name of who has it, from the refusal's `References`. The name is shown and never logged. The question about future appointments has their times from the refusal too.
- **Auto, beside the chart number,** asks `getNextChartNumber`. What was typed meanwhile stays.

## How the referral windows do it

- **Each has one object with all that it shows** (`ReferralEditParts`, `PatientReferralsParts`), from the database as before or from the answers, and one method that fills the window.
- **`FrmLoad`** is for these windows what `ScreenNoticePanel` is for Edit Patient: empty and not to be clicked until the answer is there, "Loading..." when that takes longer, and closed with the reason when there is none. After a change the content stays while it is read again.
- **Edit Referral** asks two questions at once: the source with its clinics and commlogs, and who came from it and was sent to it. A new source asks nothing, and one made of a patient asks for the patient. The save goes with what the window opened with.
- **The patient's referrals** ask one question: the attachments, the procedures they name, the slips, and the providers a new one is given.
- **Select Referral** filters the list in memory. It asks for the clinics of the sources once, when it opens, and only with clinics on; typing asks nothing.

## What a user may not see

- **A birth date** that is hidden is left out of the answer, with the age beside it. The window shows xx/xx/xxxx and the age. It is not known, and so never compared and never sent.
- **A Social Security number** comes masked. The mask is shown, read-only, and never sent.
- **View** asks `showPatientField`, which writes the line in the audit trail. What it shows is from then on what the window opened with: saving it unchanged sends nothing, and clearing it clears it.
- **A referral source whose number the API doesn't tell** has "(not shown)" in the box, and a save leaves the number as it is.
- **A referral source that is a patient** shows the number masked in the same way, and View names the source (`Place` `ReferralEdit`). A new source made of a patient whose number is masked is saved with `SSNFromPatient`: the service takes the number from the patient, and the mask is never sent.
- **Messages to other systems** carry the whole values: the program reads the patient from the database for them, and never into a window (`PatientRows.WithHiddenValues`, [PLAIN-READS](PLAIN-READS.md): the HL7 ADT message, and DoseSpot's patient). The ADT message goes with [the HL7 step](../specs/api-hl7.md#51-operations-needed), in which the service writes it itself; until then this is one of the direct reads that remain.

## What is different then

| | Today | Read through the API |
|---|---|---|
| Order of questions and refusals | another patient of the same name, future appointments, chart number and e-mail are asked first | after the window's own checks, by the save |
| Default relationships, and required fields with a condition on age | from the birth date | for a hidden birth date by the age that is told; for somebody who died that is the age at death |
| The title bar after a save | the patient read anew | as the window has it, with the masks of a user who may not see them |
| Used By Patients, in Edit Referral | names in no order; two patients of the same name are one line with (2) | by last and first name; two patients of the same name are two lines, and (2) is one patient, twice |
| A slip in Edit Referral Attachment | has its fields before it is opened | is read when it is opened; when somebody deleted it meanwhile, the window says so |
| A screening of the patient, after an edit | gets birth date and age | keeps its own when the birth date is hidden |

## What still reads the database

- **A referral slip** when it is opened (`Sheets.GetSheet`): with the sheets.
- **The summary of care** that a referral can send: with the EHR windows.
- **The whole patient for HL7 and DoseSpot** (above): with the HL7 step.
