# Birth dates and Social Security numbers on screens (PII-MASK)

Owner, 2026-12-27: "Yes, every screen (Recommended)" and, for paper, "No, print in full (Recommended)" ([decisions](../decisions/owner-questions.md)). Built: [port note PII-MASK](../port-notes/PII-MASK.md).

## 1. The rule

One rule, that of Edit Patient, for every screen that shows a patient's birth date or Social Security number:

| User | Preference "Mask patient ..." | Shown | View |
|---|---|---|---|
| without the right (View Patient Birthdate, View Patient SSN) | either | masked | no |
| with it | on | masked | yes |
| with it | off | whole | - |

- Masked: `xx/xx/xxxx` in the computer's date format, and `xxx-xx-1234`. An age stays shown.
- **View** shows that one value of that patient, in that window, until it closes or shows somebody else. Each look is a line in the patient's Audit Trail with the window's name; when the line cannot be written, the value stays masked.
- **A mask is never saved.** A box that can be typed in is read-only while its value is masked, and the window saves the value it was opened with.
- **Paper and files are whole:** printing, PDF, letters, labels, claims, and Export of a list.

## 2. How it is built

- `Patients.IsBirthdateHidden()` and `IsSsnHidden()` (`Patients.FieldMask.cs`) are the rule. They read the rights and the preferences in memory, so a list can ask for each row.
- `PatientFieldShown` is one value of one patient on one screen: `Text` for the screen, `TextFull` for paper, files and saving, `View()`.
- In a grid, `GridCellPatientField` shows it, and `PatientFieldView.AddToGrid` puts **View DOB** or **View SS#** into the row's right-click menu, as in the Family module: greyed without the right. `GridOD.Export` writes `TextFull`;
  `PatientFieldView.PrintPage` draws a page with the whole values.
- In a text box, `PatientFieldBox` puts **View** inside the box at its right end. It is there only for a user who may see the value, and gone once it shows.
- `AuditTrailText` masks the stored lines that name a date or a number, by their fixed wording. What is stored stays.
- `MessageTextShown` masks the text of a message or a report (section 2a); `MsgBoxCopyPaste.TextPrint` is what that window prints.

## 2a. The text of a message or a report

Raw Message, Send Claims' history, eligibility, the HL7 windows and a collection agency's history show a text as it was sent or received. By the right alone, as in the Audit Trail: there is no View. No text is withheld.

- **By its fields**, with the separators the message names. X12: what follows the qualifier 34 or SY, the same number elsewhere in the message, and the birth date (DMG). HL7: the birth date and the number of the patient (PID-7, PID-19, an identifier of the
  type SS), the insured (IN1-18, IN1-49, IN2-2), the guarantor (GT1-8, GT1-12) and the next of kin (NK1-16, NK1-37), and the same number elsewhere. An account placed with a collection agency: by the names of its fields.
- **By pattern: every other text**, such as a clearinghouse's plain report, an acknowledgment, or an X12 message that was cut off. Whoever sends claims must be able to read why one was refused, also without these rights, and nobody can say by fields what such a
  text holds; so it is shown, and what looks private in it is masked: `###-##-####`; nine digits after a word such as SSN, Social, Subscriber ID or Member ID, on the line or in the column below it; a date after DOB, Birth or Date of birth, likewise; and
  the same number elsewhere. This can miss a number that no word names, and mask another one that looks the same.
- **The patient's own values:** where the transaction names a claim or a patient (Send Claims' history, eligibility), the numbers and birth dates of that patient and of the subscribers, and those of the other claims in the same message or with the same answer, are masked wherever they stand, also in a CDAnet message, and
  however they are written: 000-45-1234, 000 45 1234 or 000.45.1234; 3/17/1984, 84-03-17, 031784, Mar 17, 1984 or 17 March 1984.
- **An acknowledgment, a claim status response or a report** names nobody: the persons are the patients and the subscribers of the claims that it answers (`Etranss.GetPersons`). So with an ERA: those of the claims its payments were matched with, also of the other payments in the same message. Without any, by pattern alone. The window opens at once: persons and text are read and masked behind it, once for each message (`MessageShown`), and a text that could not be masked is not shown. A text that comes through the OpenPMS API comes as the user may see it: it is shown so, and nobody is looked up; for a print it is asked for once more, at the click.
- **A message that was cut off** within a number or a birth date: what is there of it is masked whole. One that is also wrapped, at 80 characters for example, is shown in one line, as a whole one is.
- **The sign-in for the clearinghouse** in a message (ISA02, ISA04, and REF with the qualifier 4A) is the practice's own: shown as x's to everybody, on the screen and on paper (`HideSignIn`). What is stored and sent has it.
- **A page** (the benefits page of a clearinghouse, HTML): by pattern and by the patient's own values, in what the page shows alone: its text, the value of an input or a button, and the texts of title, alt, placeholder and label. No other attribute, address, style or script changes. A value is found with tags or entities within it (000-45-`<b>`1234`</b>`), beside its
  word, below the heading of its column, or in the line below its word. **Print** (and Ctrl+P) prints the page itself, from a browser that no window shows (`FormWebView.FuncGetHtmlPrint`, `ODWebView2.PrintHtmlAsync`). A user with both rights sees and prints the page as before.
- **A date that is masked** in a claim status response or an eligibility response is shown as it stands (xxxxxxxx); no date is made of it (`X12Parse.IsMasked`).

## 2b. A clinical document

A CCD or CCR opens in a window of its own (`FormEhrSummaryOfCare.DisplayCCD`, for a document that was received and for one that the program makes). For a user without the right it is shown without the birth date or the Social Security number (`HealthRecordShown`): in the places that the document has for them, where the page says "Masked", and wherever the same values stand in its texts and in Show XML, there and in the three windows that make a document (`FormEhrSummaryOfCare.MakeXmlBox`). One that is too large or not well-formed is shown as text and masked by pattern.
**Print** (and Ctrl+P) prints the whole page, from a browser that no window shows. What is stored, e-mailed or saved as a file is whole, and the reconcile buttons read the document itself.

## 2c. The texts on a mount and on an image

The mount's own texts, with their fields, and what somebody wrote onto a mount or an image can hold both values. For a user without the right they are masked on the screen (`PictureTextMask`), by the right alone: a picture has no View.

- **A field** ([Birthdate], [SSN]) has the mask in its place. **A typed text** is masked by the patient's own values, however they are written, and by pattern (DOB: ..., SSN ...), as the text of a message is (section 2a). Another date, a tooth number or a measurement stays, and so do the words of an image analysis service.
- **Where:** the Images module with its magnifier and the image viewer, Mount Layout, the pictures to choose from for an e-mail, a sheet or a claim, a sheet that is filled in, and the scan beside Import Form.
- **Editing:** a text with a mask is read-only, in Edit Mount Item and in Edit Text; Save keeps the stored text and stores what else was changed.
- **Whole:** what is stored, and what is printed, copied, exported, e-mailed, put on a printed sheet or attached to a claim. The small picture of a list is made of the whole mount; at its size no text can be read.
- **With the OpenPMS API** such a user's program does not know the values. A typed text is masked by shape then (`PrivateShapes`), besides a value after a word such as DOB or SSN: every full date, with day, month and year, in any usual spelling and also with a year
  of two digits; 3-2-4 digits, nine digits in a row, and four digits after SSN or SS#. Tooth numbers, measurements, single years, a month with its year, times and capture settings stay. So a date that somebody wrote for another reason, such as the day of the X-ray, is
  hidden too, and so are three tooth numbers written like a date (3-14-19).
- With the API a mount's field is filled in on paper; in a copy, a file, an e-mail or a claim attachment that such a user makes it stays as it is written, until the API has an answer for that.

## 3. The places

| Screen | Masked | View |
|---|---|---|
| Edit Patient, Family, Chart, Select Patient (before) | both, or the birth date | right-click or button |
| Family and Select Patient, the number in the lists | masked by the preference and without the right | as before |
| Edit Appointment, the patient's grid | birth date | right-click |
| Appointments, the boxes of the schedule | birth date | no: Edit Appointment has it |
| Insurance Verification List | the subscriber's birth date and number, the patient's birth date | in the box |
| Import Form | the patient's own value; what the patient wrote is shown | right-click |
| Outstanding Insurance Claims | nothing: both birth dates are whole for whoever may run the report, in the list and below it (owner, 2026-12-28) | - |
| Advertising patient list, Patients Sharing an E-mail Address, Patient Status Setter, the EHR's patient lists | birth date | right-click |
| MedLab Edit, Infobutton, Edit Screening, Add Clone | birth date | in the box |
| MedLab Edit, its window that chooses the patient, and Import of a lab order: what the laboratory's message says | birth date, by the right alone (section 2a). The window that chooses the patient says beside the mask whether it is the chosen patient's: "same" or "different", or "not sent" | no |
| Edit Referral of a patient | number | button beside the box |
| The title bar, when it shows the birth date | left out | no |
| The message that an e-mail address is another patient's | birth date left out | no |
| The message of what a clone's synchronization changed | both | no |
| Patient dashboards | both | no |
| Audit Trail, the audit trail of one item, the orthodontic chart's, and their prints | the lines "birthdate changed from ... to ..." and "SSN changed from ... to ...", by the right alone | no |
| The windows, lists and messages of electronic EOBs (ERAs): the person's identification with the qualifier 34, a Social Security number | number, for everybody, also with the right | no: the message may have no patient whose Audit Trail could take the look |
| A message or a report as its text: Raw Message of an ERA and of a claim status answer, Send Claims' history, Show Request and Show Response of eligibility, the benefits page of a clearinghouse, HL7 Message Edit, MedLab's Show HL7, TSI Message History | both, by the right alone (section 2a) | no |
| A clinical document (CCD, CCR), and its Show XML | both, by the right alone (section 2b) | no |
| The texts of a mount, and those written onto a mount or an image | both, by the right alone (section 2c) | no |
| Central Manager's lists of patients | both | no: the look would be in the Audit Trail of the wrong database |

**As they were** (owner, 2026-12-27, and their like; clinical documents and the texts on mounts were among them until 2026-12-30): the banner of an X-ray capture or a camera, merging patients, matching a contact or an insurance company's member, what a patient wrote in a form, a new family's own entries, report pages (but for the number in Capitation Utilization, section 3b) and the window of the report Outstanding Insurance Claims, the laboratory message made for a public health agency, also as text to copy, an e-mail as it was received, a User
Query; and people who are not patients: providers, referral sources that are not patients, contacts, children of a daycare, an anonymous screening.

## 3a. Fields that staff choose

Where staff choose a report's fields, the fields a user may not see aren't offered, neither as a column nor for a condition: birth date and Social Security number in Patients - Raw (there also the birthday, for a condition; an age stays, as every screen shows it), Referrals - Raw, and the reports of the Recall
and Confirmation lists. `RawReportFields` has the list. The window also refuses to run a report, naming the permission, when its SQL uses such a field however it came about. With the OpenPMS API the service refuses the same (403).

A list that sorts a masked column sorts what it shows. The other lists that take an age or a birthday to choose patients by (Birthday, Laser Labels, the advertising and the EHR's patient lists) stay as they were: an age is shown to everybody, and choosing by birthday
is what the first two are for. Select Patient finds a patient by a birth date or a number that the caller gives.

## 3b. Capitation Utilization

The one report page that shows a Social Security number, the subscriber's (owner, 2026-12-28). For a user without the right it is masked in the form in which it is stored (`xxxxx1234`, `xxx-xx-1234`; one of fewer than five characters whole), on the page, on paper and in the exported file, as all three are one table; by the right alone, since a report has no View. Birth dates in fixed reports stay for whoever may run them:
Birthdays, Appointments, Outstanding Insurance Claims (also on the screen), Capitation Utilization, Patient Notes, Raw Population Data and Raw Screening Data (owner, 2026-12-28).

## 4. A new screen

It shows the values through `PatientFieldShown`, or `Patients.GetBirthdateShown` and `GetSsnShown` where no View fits. `PrivateFieldsDbTests.NoScreen_WritesABirthDateByItself` finds a window that writes the date itself; an exception goes on its list with the reason.

## 5. With the OpenPMS API

Showing a value writes its line through `logPatientFieldView` once patients are saved through the API. Its `Place` names the window, so the API takes each place of `PatientImports.FieldViewPlace` before the program sends it: `AppointmentEdit`, `InsVerificationList`,
`FormImport`, `AdvertisingPatientList`, `MedLabEdit`, `Infobutton`, `ScreeningEdit`, `CloneAdd`, `ReferralEdit`, `PatientEmailShared`, `PatientStatusTool`, `EhrPatientList`, beside the four it has. A place it does not know is refused, and the
value stays masked. (`OutstandingInsClaims` was planned as one; that window masks nothing, so the program never sends it, and the API may keep it.) When a screen is read through the API, its answer carries the masked value and View asks `showPatientField` (the same `Place`). A referral and a screening keep a value of their own, which can differ from the patient's: there View sends `ReferralNum` or
`ScreenNum`, and the answer is that row's value.

## 6. Tests

`tests/EhrTests/HealthRecordShownTests.cs`: a clinical document and the page made of it.
`tests/BPROCTests/PictureTextMaskDbTests.cs`: the texts on a mount and an image: on the screen, copied and on paper, point by point, and the two windows that edit them.
`tests/BPROCTests/PrivateFieldsDbTests.cs`: the rule; a grid on the screen, on paper and in a file; the box; each window that saves, opened with a mask and saved without a change; the texts; each wording of the Audit Trail; the sweep of the sources.
`PrivateFieldsGallery.cs` draws the windows that got View.
