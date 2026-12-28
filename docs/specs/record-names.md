# Records named the way staff know them (NAMES)

Package **NAMES**. **Date:** 2026-12-19. **Status:** built in the program (the owner's go, "Build it", 2026-12-19; port note
[NAMES](../port-notes/NAMES.md); section 10 says how it was built); the OpenPMS API's part is in the specification (a88010b; the names,
9411f13 and 59ea637; a name withheld on purpose, 78577c9; the program's client is pinned to 78577c9 since 0.5.1) and the implementation's design (OpenPMS-Dental-API-Service
`docs/record-references.md`), which that repository's session builds.

NAMES-2 ([record-names-2.md](record-names-2.md), design) carries this to every window, message box and stored text: the Audit Trail,
tasks and task history name the references the program stores (`<kind> #<number>`) when they show them.

## 1. Why

The owner, 2026-12-19: "program refers to claim numbers, but it's hard for staff to figure out which claim it actual is. Fix this UX",
then "in alerts", then "not limited to alerts, look broarder. Make it easier for staff to connect things. based on ID is not ideal".

Asked on cards (2026-12-19), the owner chose:

- a claim is named by **the patient, the date of service, the carrier and which insurance, the amount and the status**;
- the internal number shows **in the details only** (the Alerts window's details and View Details), for support; lists and messages show
  the name;
- a named claim, patient or appointment **opens on a double-click**;
- **build it** (no mocks first); a before/after gallery for approval.

An internal number (`ClaimNum`, `PatNum`, `TaskNum`, ...) is the database's key. No window shows a claim's or a task's number, so staff
cannot find the record it names; a patient's number shows only in Select Patient and the title bar.

## 2. Where staff see internal numbers today

1. **Alerts** (the Alerts window, the one work list): the OpenPMS API's workflow alerts name records by number in their title and detail,
   for example "Click Open to follow up claim 1234 in Edit Claim: it is unpaid", "Click Open to fix claim 1234 in Edit Claim", "There is at
   least one unsent claim for the next insurance on the received procedures: claims 1240, 1241", "12 claims had not gone at the end of
   the day (claims 1201, 1205, ...)", "work follow-up task 88 of claim 1234", "the payer's claim 99887 (what the site said is kept as
   transaction 5) ... (claims 1190, 1192)". The program's own alerts: "Procedure Note Changed for PatNum: 2".
2. **The OpenPMS API's refusals** shown in message boxes (`ClaimsAreaRouted.GetUserText` and the other areas' equivalents): about 25
   kinds of number, for example "Claim 1234 does not exist", "procedure 55 is attached to claim 12", "plan 7", "appointment 301",
   "payment 40", "user 3".
3. **The Workflow window's runs**: an item's Detail says "delivery 12 failed", "unsent in Open PMS", and the row has no column for the claim
   it is about, though the item carries `ClaimNum` and `AptNum`.
4. **The program's own texts**:
   - the ERA auto split's notes, saved on the claims and the ERA ("claim #1234: D2740 moved to new unsent claim #1250");
   - statements skipped by a run ("PatNum: 2"), e-mail recipients skipped ("Patient 2"), a recurring charge's patient not found
     ("Unable to find patient 2"), an e-mail address on another chart ("(PatNum 2)");
   - Predetermination Setup's task list ("Task list #3"), a predetermination not sent ("clearinghouse 3"), Supply Stock's "Order item 45",
     the plan merge warning's "PlanNum 7";
   - the camera session's bar ("PatNum 2" when the patient has no chart number), CRM's patient match ("Sampleton, Alex #2").

Not in scope: database maintenance's logs and the support-facing columns of the database tools (their reader is support), the logs
(`ApiLog`, `Logger`), which keep numbers only (the common rule: logs carry IDs only).

## 3. The rule

Wherever the program shows staff a record of the practice, it names it the way staff know it (section 4). The internal number is shown only
in the details of an alert and in View Details, after the text, for support ("Numbers: claim 1234, patient 2"). **The OpenPMS API names
them** (owner, 2026-12-19, section 8): each reference of an alert, a run item or a refusal carries its `Name`, and the program shows it
without reading the practice database; the program puts a name together itself (from the practice database, `RecordNames`) only where the
API sends neither a name nor `Withheld`: an older API, a reference without a name; a name the API withheld on purpose shows the record by
its kind alone, and the program reads none of its own. Texts that are stored or logged (the API's alerts, its refusals, the logs) keep numbers only, and a reference's name is never logged or stored with them (the common rule on
patient data), so no patient's name is written where the rules keep patient data out.

## 4. How each record is named

One function per kind (`RecordNames` in OpenPmsDentalBusiness, tested without a window; its reads in one class, `RecordNameReader`), as
built (the kinds of `RecordKind`):

| Kind | Named as | Example |
|---|---|---|
| Claim | the patient, the date of service, the carrier and which insurance, the amount, the status (and its date); in a list's row the patient, the date of service and the carrier | the claim of Sampleton, 'Al' Alex J, 06/10/2026, Example Dental Benefits (primary), $412.00, Sent 06/12/2026 |
| Preauthorization (a claim of type PreAuth) | as a claim, "the preauthorization of", without which insurance (and without a date of service when it has none) | the preauthorization of Sampleton, 'Al' Alex J, 12/01/2026, Example Dental Benefits, $1,260.00, Sent 12/02/2026 |
| Patient | as Open Dental's lists name one (`Patient.GetNameLF`): last, 'preferred' first, middle initial | Sampleton, 'Al' Alex J |
| Procedure | its code, tooth and surfaces, date, patient | the procedure D2391 #30 O, 06/30/2026, Sampleton, 'Al' Alex J |
| Appointment | the patient, the date and time (an appointment without a date, the patient alone) | the appointment of Sampleton, 'Al' Alex J, 12/21/2026 10:00 AM |
| Task | its text's first line, up to 60 characters ("a task with no text" without one) | the task "Call the payer about the crown" |
| Task list | its description | Insurance follow-up |
| Delivery | the claim it sends, when the alert or run item gives the claim; else its kind | the delivery of the claim of Sampleton, 'Al' Alex J, ...; the delivery |
| Mailing | the claim it mails, when the alert or run item gives the claim; else its kind | the mailing of the claim of Sampleton, 'Al' Alex J, ...; the mailing |
| ERA (electronic transaction) | the payer and the date it came (the check number and amount are inside the 835, not read for a name) | the ERA from Example Dental Plan of 12/18/2026 |
| Payment | the patient, the amount, the date | the payment of Sampleton, 'Al' Alex J, $120.00, 12/01/2026 |
| Insurance plan | the carrier and the group: the group's name with its number in brackets, or its number alone | Example Dental Benefits, group Example Co (EX100) |
| Carrier, clearinghouse, provider, user | their name: the carrier's name, the clearinghouse's description, the provider's abbreviation, the user's name ("a carrier with no name" when it is empty) | Example Dental Benefits; DDEV |
| Supply (since 2026-12-25) | its description | Gloves, medium |

A record that is gone is named by its kind ("a deleted claim"); a record the user may not see (section 8: the permission its window checks,
or a clinic the user is restricted from) is named by its kind only ("the claim"), and so is one whose name the OpenPMS API withheld. Dates
and amounts are formatted for the person reading (the current culture).

The design also named an insurance payment, a clinic, a statement, an image, a supply order item, a job and its run, and a payer site's
answer; they are not kinds of `RecordKind`, so a text keeps their words. Where the program's own texts named them by number (Supply Stock's
order, section 2.4), the text itself now names them (section 10).

## 5. Naming the numbers in a text

A text that names records (an alert, a run item's detail, a refusal) is shown with each named record replaced by its name
(`RecordNameText.Render`, tested without a database). The program knows which words name which record from:

1. **The text's references**, when the OpenPMS API sends them (section 8): each reference gives the kind, the number and the exact words
   in the text that name it ("claim 1234", "claims 1240, 1241"). This is the one way that never mistakes another number (a payer's claim
   number, an amount, a count) for a record.
2. **Until then, the record's own keys** (an API that does not send references yet): an alert's `ActionKeys` (`ClaimNum`, `PatNum`,
   `AptNum`, `TaskNum`, `DeliveryNum`, `MailingNum`, `EtransNum`, `ProcNum`) and its `Resource` (`/claims/{n}`, `/patients/{n}`, ...);
   a run item's `ClaimNum`, `AptNum` and `PatNum`. Only the words "<kind> <that number>" (or "<kind> #<that number>") are replaced, for
   the number the key gives; any other number in the text stays.

The grid's Description and a message box show the names; the details and View Details show the names and end with "Numbers:" and each
named record's kind and number.

## 6. Where it changes

- **Alerts window** (`FormAlerts`, `AlertList.GetRows`, `AlertList.GetDetail`): Description and the details named; the details' named
  records open on a double-click (below). The program's own "Procedure Note Changed" alert names the patient when it is shown (its stored
  text keeps the number).
- **Workflow window, Runs and a patient's history** (`WorkflowView.GetItems`): the Detail named; a new column **About** names the item's
  claim or appointment (`ClaimNum`, `AptNum`) beside Patient; a double-click on a row opens it (the claim, else the appointment, else the
  patient), as Open on an alert does.
- **Message boxes with the API's refusals**: the text named, from its references (section 8); without references, as today.
- **The program's own texts** (section 2.4): written with the names. The ERA auto split's notes are saved on the claims and the ERA of the
  same patient, so they name the claims by their insurance, date and amount ("D2740 moved to a new unsent claim, 06/10/2026, Example
  Dental Benefits (secondary)"); a note written before stays as it is.

**Double-click opens** (the owner's choice): in the alert's details box, a double-click on a named record opens it: a claim in Edit Claim,
a patient in the Account module, an appointment in the Appointments module on its day, a procedure in the patient's Chart, a task in the task,
a payment in its window, an ERA in its ERA window, a delivery or a mailing in Claims to Send. Each opening checks the permission its menu
checks, as `FormOpenDentalWorkflow.OpenWorkflowAlert` does, and says so when the record is gone. The named records are underlined in the
box so it shows they open. A message box opens nothing (it is closed by any click); its names are plain.

## 7. UI homes and the Alerts window's other change

No new button or menu (ui-organization.md: the details box and the row are the element's home); the Workflow window gets one column.
ALERT-OPEN ([alert-open-targets.md](alert-open-targets.md)) also changes the Alerts window (tabs, line breaks kept); its build and this one
touch `FormAlerts` in different places, and whichever lands second rebases on the other.

## 8. The OpenPMS API's part

Additive within `v1` (OpenPMS-Dental-API, by its rules): a shared schema **`RecordReference`** `{Kind, Num, Text}` (`Kind` one of the
kinds in section 4; `Text` the exact words in the text that name the record, which a client replaces), and an array of them:

- `WorkflowAlert.References` (for `Title` and `Detail`);
- `WorkflowRunItem.References` (for `ReasonDetail`);
- `Problem.references` (for `detail` and `question.text`), in the problem's lowercase style.

The texts stay as they are (numbers only, no patient data); a client that does not read references shows them as today. The
implementation adds the reference wherever it puts a record's number into one of these texts, and a test fails when a text holds
"<kind> <digits>" without a reference for it. The implementation's own session builds it; until it is deployed the program uses the keys
(section 5.2).

**The API names the records** (owner, 2026-12-19: "No patient names leave the API: this is unnecessary. We'll replace db with all API
eventually."; confirmed in this repository's session with "Yes, with the permission rule (Recommended)"; refusals: "Confirm: names in
refusals"). Specification `9411f13` and `59ea637`: `RecordReference` gains an optional `Name` (`Problem.references[].name` in the
problem's style), the record named as section 4's table names it, put together by the API when the alert, run item or refusal is read,
from the record as it is then, in US formats. It is absent when the user may not see the record under the permission its window checks
(a patient or an account: the Account module; a claim's delivery: ClaimSend; a setup window's record: Setup or that window's own
permission), and a record that is gone is named by its kind ("a deleted claim"). The program shows `Name` in place of `Text`; without
it, the program's own name (section 4), or the kind alone where the program's rules hide the record. Double-click opens are unchanged
(by `Kind` and `Num`). The program never logs or stores a reference's name. With release 0.5.1.

**A name withheld on purpose** (specification `78577c9`, with 0.5.1): `RecordReference.Withheld` (`Problem.references[].withheld`),
boolean, default false, true when the implementation leaves `Name` out for this caller on purpose: the caller may not see the record under
the permission its window checks, the record is in a clinic the caller is restricted from, or the caller is a patient's token or a shared
device. The program then shows the record by its kind alone ("the claim"), reads no name of its own for it and does not open it from its
name; a double-click by `Kind` and `Num` elsewhere is unchanged (the opening checks its own permission). A reference with neither `Name`
nor `Withheld` comes from an older API, and the program names it by its own rules.

**The clinic rule** of the program's own names: a user restricted to clinics (`ClinicIsRestricted`, with or without a default clinic)
sees by name only the records of the clinics chosen for them (their userclinic rows, hidden clinics too, `Clinics.GetAllForUserod`; a default clinic
that is not among these does not count, as in the API); a claim, a patient, a
procedure, an appointment or a payment of another clinic is named by its kind, and a delivery or a mailing by its claim's clinic. A
record of clinic 0 is everyone's. With clinics off (`EasyNoClinics`, or no clinic) or a user not restricted, nothing is hidden by clinic.

## 9. Tests and gallery

- `RecordNames` for each kind on the synthetic data, a gone record, a culture's dates and amounts.
- `RecordNameText.Render`: references replace exactly their words; the key fallback replaces only "<kind> <that number>"; a payer's claim
  number, an amount and a count are never touched; several claims in one list.
- The Alerts window's rows and details, the Workflow grid's About column, the double-click targets (`AlertList`, `WorkflowView`, without a
  window).
- Window checks (the program on the synthetic dump): an alert about a claim named in the list and the details; a double-click on the claim
  in the details opens Edit Claim.
- Gallery G-NAMES at 100% and 150%, before and after: the Alerts window with claim, task and delivery alerts and the details of one;
  the Workflow window's Runs; a refusal's message box.

## 10. As built

- **Where:** `RecordNames`, `RecordNameBook`, `RecordName` (`OpenPmsDentalBusiness/Logic/RecordNames.cs`); `RecordNameText` and
  `RecordNameOpen` (`RecordNameText.cs`); `RecordNameReader` (`RecordNameReader.cs`: the reads in batches of at most 500 records, each kind's
  read failing alone, logged with the kind only).
- **Alerts window:** the row's Description is the title with the names (short) and ": " and the alert's subject (the first named record, by
  its short name without its leading words). The details are a read-only rich text box: the detail with the full names, then an
  "About: <name>" line for each record the alert is about whose words are not in its text (its patient left out when a name shown already
  names the patient), the recipient and Raised lines, then "Numbers: claim 1234, patient 2." A name that opens is underlined in the
  theme's accent colour. Every whole occurrence of a reference's words is replaced; a sentence's first word is capitalized ("The claim
  of ..."). The names are read off the UI thread after the alerts are shown, so the window opens as fast as before.
- **The program's own alerts** that name a record by a key's label ("PatNum: 2", "ClaimNum 1234", "AptNum: 301"; the
  "Procedure Note Changed" and "Group Note Changed" alerts) show the name in the row and the details; the stored text is unchanged.
- **Workflow window:** the About column on Runs' items and a patient's history, the detail named; a double-click opens the item's claim,
  else its appointment, procedure, task, payment, delivery or mailing, else its patient.
- **Refusals:** `ClaimsAreaRouted.GetUserText` names the records a problem's `references` name, with the Numbers line; until the API sends
  references a refusal reads as before. `ApiException.ToLogLine` and the logs keep numbers only.
- **References from the API** are untrusted: a known kind, a positive number, words of at most 200 characters that occur in the text, at
  most 50 an answer; then the keys they do not cover, found by their words. The generated client's schema is `ApiRecordReference` (the
  program's own `RecordReference` has the name).
- **The program's own texts (section 2.4):** the ERA auto split's notes name the claims by date, carrier and which insurance ("the claim of
  06/10/2026, Example Dental Benefits (primary): D2740 moved to a new unsent claim"); the statement run's and Billing's skipped patients by
  name ("Would you like to see the skipped patients?"); the e-mail rule's other chart by name and birth date; the capture recovery's patient
  line by birth date, patient number and status (CHART-PATNUM: [patient-number-shown.md](patient-number-shown.md)); Predetermination Setup's list not offered by its description; Supply Stock's ledger by the
  order's date ("Order of 12/02/2026", "Pending order"); the plan merge warning's plan by carrier and group; the camera bar shows the patient
  number (CHART-PATNUM); CRM's patient match by name, birth date and status. Kept with a number: a recurring charge's patient
  that is not found (there is no name to show) and an e-mail recipient the caller gave no name (the caller's lists always give one).
- **The API names the records (0.5.1, section 8):** the client is pinned to the specification 1751e4f, so a reference carries the API's
  `Name` (`ApiRecordReference.Name`, `ProblemReferencesItem.Name`), kept on the program's `RecordReference.Name` when it is at most 400
  characters with no control character (else the reference has none). `RecordNameText.ReadNames` puts each named record in the screen's
  `RecordNameBook` as it is (`RecordNames.GetFromApi`: the same name in the list and the details, the subject without its leading words, "a
  deleted ..." not opened) and reads only the others, so a list the API names reads nothing from the practice database. The others are read
  by `RecordNameReader.ReadAsSeen`: the program's names, with a record the user may not see named by its kind alone ("the claim", not opened;
  `RecordNames.GetPermissionsToSee` and `HideUnseen`), with the OpenPMS API's permissions, any one of which is enough (its `record_names`,
  API-Service e7af1a5): a claim or an ERA, ClaimView; a patient or a payment, the Account module; a procedure, the Chart, Treatment Plan or
  Account module; an appointment, the Appointments module; a delivery, ClaimSend or ClaimView; a mailing, ClaimSend; an insurance plan, the
  Family module, ClaimView or the Treatment Plan module; a carrier, the Family module or ClaimView; a task, a task list, a provider, a user,
  a clearinghouse or a supply, any user. A double-click opens by `Kind` and
  `Num` as before (a procedure the API named finds its patient when it opens).
- **A withheld name and the clinic rule (0.5.1, section 8):** the client is pinned to the specification 78577c9, so a reference carries
  `Withheld` (`ApiRecordReference.Withheld`, `ProblemReferencesItem.Withheld`), kept as `RecordReference.IsWithheld`, which drops any name
  beside it. `RecordNames.GetFromApi` names a withheld record by its kind (`GetKindOnly`, counted as the API's, so it is not read, not hidden
  again and not opened from its name); `RecordNameText.FromApi` keeps a withheld reference whose words are not in the text without words, so
  the record's key (an alert's `ActionKeys`, a run item's `ClaimNum`) never brings the program's own name back, and in `ReadNames` a withheld
  reference wins over another reference to the same record. The program's own names carry their record's clinic (`RecordName.ClinicNum`:
  the claim's, patient's, procedure's, appointment's and payment's `ClinicNum`; a delivery's or a mailing's its claim's), and
  `RecordNames.HideUnseen` takes the clinics the user sees (`RecordNames.GetClinicNumsSeen`, pure; `RecordNameReader.GetClinicNumsSeen` reads
  the signed-in user, `PrefC.HasClinicsEnabled` and `Clinics.GetAllForUserod`), naming a record of another clinic by its kind; clinic 0 is
  everyone's, and null (clinics off, a user not restricted) hides nothing by clinic.
- **Never logged or stored:** the named texts are shown only. A refusal's message for staff (`ClaimsAreaRouted.GetUserText`) names the
  records; an exception's message, which a crash report and the logs write, keeps the API's words with numbers
  (`ClaimsAreaRouted.GetPlainText`: the claims area's writers' `ApplicationException`, `ClaimsAreaFailedException`, whose `GetUserText()`
  names them for a message box, `ODException` and `Exception`; `ClaimsRoutedCreate.ErrorTextPlain`). As NAMES was first built (never
  released), those messages were the named text, so an eligibility answer's skipped insurance history line (`EB271`, the InsHistory log)
  could have logged a patient's name; it no longer can. `RecordNamesTests.NoNamedText_InAnExceptionMessage_OrALogLine` fails when a named text reaches an exception's message or a
  log line.
