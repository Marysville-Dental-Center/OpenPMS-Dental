# What the web app has and this program lacked (PARITY-WEB)

The owner, 2027-01-01: the program and the [web app](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-Web) are at parity. What a person can do in one, they can do in the other; it may look
different. The web app keeps the list of both ([parity.md](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-Web/blob/main/docs/parity.md), "New features, and which program lacks one").
This page says what each of its additions does here and where it sits, by the rules of [ui-organization.md](ui-organization.md). None has a window, menu or setting of its own: each goes into the window where that work is done (U12).

Nothing here needs an operation of the OpenPMS API that the released server lacks.

## 1. Small additions

| What | Where | What it does |
|---|---|---|
| An entry of the Audit Trail opens | Tools > Audit Trail, double click on a row | The entry's values, one on each line, and its whole text, in the window for texts that are copied or printed. A User Query opened this way before; now every entry does. It is the text that the list got, so what is masked for this user in the list is masked here. |
| Copy to Today says what it copies | Chart, Ortho tab | The question names how many pieces are entered for today, and of which day: "Copy the 3 selected items for 12/1/2026 to today?" The pieces of that day stay as they are. |
| Copying and clearing schedules says first what comes and goes | The Schedules window | Section 2 |
| A screening begins without the findings of the one before | Public health screening, a group | Section 3 |
| The notes of an evaluation | Dental school, an evaluation | A field for `evaluation.Notes`, which the program stored and never showed. |
| Who has a discount plan leads to the patient | Discount Plans, a plan | **List** is there for any number of patients. A double click on a name closes the windows and goes to that patient in the Family module, where the plan is. |
| The last look into the monitoring service | Rx Manage, below the list | Who looked last, and when. Nobody yet: it says so. It stands there only when PDMP or Bamboo is on in Program Links. It comes from the records of these looks; the service is not asked. |
| What was asked of the server | Help > About, Diagnostics | Section 4 |

## 2. Schedules: how many entries come and go

Paste, Repeat and Clear Week asked only for how many providers, and when only employees or notes were chosen, Clear Week asked nothing at all. Now there is one question before each, with the numbers:

- **Clear:** how many entries are deleted, and on how many days; holidays stay.
- **Paste and Repeat:** how many entries are made and on how many days; with Replace Existing how many are deleted first, and how many of the chosen providers and employees have nothing to copy, so that they only lose; how many holidays stay as they are.

The numbers are counted from the read that fills the calendar (`getScheduleMonth`), for the days copied from and the days copied to, by a class without a window (`ScheduleCounts`). They follow the rules of the server's save: the days of the view
(work week, full week, weekend), no entry made on a holiday, a holiday never deleted. What the question has said, the server doesn't ask again. An overlap it still asks. When the days can't be read, the window says why, and nothing is
copied. Without the notes a holiday doesn't go along, and its day gets hours: that is said too. When there is nothing to do, it says so instead of asking.

## 3. Screenings

The next screening of a group took over everything of the one before: the findings, the urgency and the comments, and for somebody without a name also the birth date. A finding nobody looked for could stay on the next child. Now only what a class has in common is
taken over: the grade, and for a person without a name the age. With a sheet, the same two stay and all other fields begin as the sheet's layout has them.

## 4. What was asked of the server

The program remembers the last 200 requests to the OpenPMS API: when, the operation's name, how long it took, and how it ended (the status, or that no answer came). Nothing else: no address, no query, no body, no name, because those can carry a patient. It is kept in memory only,
until the program closes. Diagnostics shows it as its last section, so that it goes along when the text is copied for support.

## 5. Larger additions

| What | Where | What it does |
|---|---|---|
| Undo in the perio chart | Perio Chart, Ctrl+Z and **Undo** | Section 6 |
| The teeth through time, played | Chart, beside the date under the tooth chart | **Play** goes through the days from the first to today, or on from the day shown, in about twelve seconds. **Stop**, or a hand on the slider, ends it there. Nothing is asked of the server. |
| The history of a verification | Insurance Verification List, right click on a row | **History** lists who verified the coverage and its plan, when, with status and note (`listInsVerifyHists`), and what the server read from the payer about limits, and when (`listWorkflowFrequencyChecks`). |
| A rule of decision support loses one condition | Setup of EHR, CDS triggers, a rule | **Remove Condition** under the list takes out the condition that is chosen. Save stores the rule without it. |
| The rules that hold now | Medical, with the EHR features on | **Decision Support** shows the rules that hold for the patient's active problems, medications and allergies, in the window that shows them as something is entered (`matchEhrTriggers`). |

## 6. Undo in the perio chart

- **One Undo takes back what one key or one click did:** a number in one place, a mark on all teeth chosen for it, a number that was cleared. The cursor and the direction go back to where they were. A cursor that only moved is not a step. Again takes back the step before,
  500 at most. There is no Redo: the number is typed again.
- **After an automatic save** it goes on as before. What is taken back is an unsaved change like any other, and the next save, automatic or not, stores it. The audit trail has both saves, as for a number typed over.
- **After a colleague's change** to the exam, the program keeps what the chart shows as a new exam of its own, as without Undo. The steps stay and act on the new exam; the colleague's exam is never changed by an Undo.
- **Another exam chosen, the exam read again, or a new one begun:** the steps are forgotten. Undo never reaches an exam that isn't shown, nor beyond what the exam had when it was opened.
- **Skipped teeth** are not a step: they are stored by themselves at the click, and a second click takes them back.
- **Without the permission** for the exam's date nothing can be typed, and Undo is off. It is off too while there is no step.
- **Voice charting** types the same way, so what was heard wrongly is taken back in the same way.

## 7. Whose signature box it is, on an eForm

The server takes a signature box of an eForm as the practice's only when its Reportable Name ends in `_dentist_signature`, `_witness_signature` or `_staff_signature`, without regard to capitals: such a box is shown and taken only with staff
present. Every other box the patient is asked to sign. The program knows the endings in one place (`EFormSignatureRules`).

- **Edit Signature Box** has the field **Reportable Name**, as the other fields' windows have, with a line that says what the endings do. Without it nobody could set the name.
- **Saving a layout** with two or more signature boxes, none of them the practice's, says: "Two or more signature boxes, and none is the practice's: the patient will be asked to sign all of them.", and how to set it. It is a word, no refusal, and it
  comes only when something about the boxes changed since the window opened.
- **Sheets** have no such rule.

## 8. Beside it: the grade of an evaluation

The overall grade is made from the rows that are not a category and whose scale is of the same type as the evaluation's own. A category is a heading; it counted as a row with the grade 0. A row that nobody has graded yet counts as 0, as before, and when no
row counts the result is 0, for a pick list the entry nearest to it. Stored grades are not calculated anew: an earlier evaluation shows its own as an override until somebody empties that field and saves.

## 9. An attachment of an e-mail goes to the patient's images

In the list of a received e-mail's attachments, a right click has **Save to Images**. It asks for the category, in a window that names the file and the patient of the e-mail; an e-mail that belongs to no patient yet asks for the patient first. The file is then
imported as **Import** in the Imaging module imports one: the permission Image Create, the same checks of its type and size, the line in the audit trail, and the upload to a linked program where the category has one. Its description is the name that the sender
gave the file. The e-mail keeps its attachment.

## 10. What the server says beside a save

Both are said only when the server's answer has the field; server 1.0.0 leaves them out.

- **Edit Patient, "Same for family":** after the save a message names the family members who kept an address of their own (`MembersNotChanged`).
- **Merge Patients, when both had insurance:** the patient who stays keeps the order of their own insurances, and the merged one's come behind (`CoveragesToOrder`). The window's last message names them by their carriers, and Yes leads to the patient in the
  Family module.

## 11. The earlier texts of a commlog

With each change of a commlog the server keeps the entry as it was, in a table of its own; the practice's database has none, and the program never looks there. The window of an entry that is stored reads these versions in the background (`listCommlogHists`), and **History** shows only when there are some; an older server, or none that answers, leaves
the button out and the entry usable. The window lists when each version was changed and whose entry it was, the newest first, with its text beside it. A double click opens that version in the commlog's own window, to read only: there, Save would have put the
earlier text over today's. Whoever may open the commlog sees its history. The columns for a customer's number and for what caused the version are gone: they served Open Dental's own office. A server may leave out what caused it (`HistSource`), which has one value only (`ApiLeftOut`).

## 12. Smaller things that a practice meets each day

- **Confirmation List, Text and E-Mail:** one window before anything goes out, in place of the questions. It lists each message as it will read, with the patient and the number or address, and below them who is left out and why. The text stands above the list and
  can be changed **for this once**; the list follows. The practice's own text in Setup stays. Grouped by family, the text for a family has a box of its own. Text messages show their length, and one of more than 160 characters isn't sent.
- **Recall List, E-Mail:** the question names the patients, twenty at most and then how many more, and those who are left out. Its texts go by the number of reminders, so they aren't changed here.
- **An eForm:** Save names all required fields that are empty, with the page of each when the form has several, and goes to the first. Before, it named one after another, each with another Save.
- **A voicemail or the recording of a call** has **Pause** beside Play and Stop while it plays, with where it is, how long it is, and a slider to go to a place.
- **Recalls for Patient** says for as long as it is so that the patient has more than one prophy or perio recall. The question when the window closes stays.
- **Claim Form Edit** has **Sample Claim**: a made-up claim in the fields, without their boxes, as a claim prints. Print prints it, to lay it over a printed form.

## 13. Already there, and waiting

- **The schedules of several months at once:** the Schedules window has From Date and To Date, twelve months at first and up to 1,100 days.
- **An import that only fills what is empty**, and **one page with what each person may choose**: each gets a design of its own.
