# READS-EDITPAT: Edit Patient and its referral windows, read through the OpenPMS API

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
| 3 | Edit Referral (`getReferralWhole`) and Select Referral (the list in memory, the clinic links read once) | waits for the generated client |
| 4 | The patient's referrals and Edit Referral Attachment (`getPatientReferrals`) | waits for the generated client |
| 5 | The next chart number (`getNextChartNumber`), who has a taken one, the times of future appointments, the counties | waits for the generated client |

## How Edit Patient does it

- **`PatientEditParts` is everything the window opens with,** in one piece: from the database as before (`FromDatabase`), or from one answer (`FromAnswer`). `FormPatientEdit.FillWindow` fills the fields from it by the same code either way.
- **While the answer is on its way** the window stands, empty, and takes neither click nor key; after 150 ms it says "Loading...". Without an answer it says why and closes; for a new patient that is Cancel, as before.
- **It does not follow what changes.** The save goes with the version of the answer the window opened with. When that is old, the patient is read anew, and only what this window and somebody else both changed is refused, by the name of the field.
- **Only the parts of the save go back:** what the answer has besides (the names of races, the family, the attachments) is never sent.
- **Referral attachments** are read again by themselves after the windows that change them.
- **What is asked before a save** (another patient of the same name, future appointments, a taken chart number or e-mail address, a merged chart) is asked by the save itself.

## What a user may not see

- **A birth date** that is hidden is left out of the answer, with the age beside it. The window shows xx/xx/xxxx and the age. It is not known, and so never compared and never sent.
- **A Social Security number** comes masked. The mask is shown, read-only, and never sent.
- **View** asks `showPatientField`, which writes the line in the audit trail. What it shows is from then on what the window opened with: saving it unchanged sends nothing, and clearing it clears it.
- **Messages to other systems** carry the whole values: the program reads the patient from the database for them, and never into a window (`PatientEditReads.WithHiddenValues`: the HL7 ADT message, and DoseSpot's patient). The ADT message goes with [the HL7 step](../specs/api-hl7.md#51-operations-needed), in which the service writes it itself; until then this is one of the direct reads that remain.

## What is different then

| | Today | Read through the API |
|---|---|---|
| Order of questions and refusals | another patient of the same name, future appointments, chart number and e-mail are asked first | after the window's own checks, by the save |
| Default relationships, and required fields with a condition on age | from the birth date | for a hidden birth date by the age that is told; for somebody who died that is the age at death |
| The title bar after a save | the patient read anew | as the window has it, with the masks of a user who may not see them |
| A screening of the patient, after an edit | gets birth date and age | keeps its own when the birth date is hidden |
