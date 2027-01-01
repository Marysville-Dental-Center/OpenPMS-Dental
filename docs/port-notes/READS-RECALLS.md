# READS-RECALLS: recall and reactivation lists, statements, e-mail, what an answer must carry

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Before the windows of piece RD-2 of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure) are built: what the Recall List with its three tabs, the billing windows and the e-mail windows read today, what one answer has to bring in its place, and what is missing in the specification.
The windows were built later: [what they do](#the-windows). They are off (`ApiRouting.AreasReadInThisBuild`), so the database answers in this build.

**Compared:** the program at `e5c67076f` with OpenPMS-Dental-API's specification of 2026-12-27. By reading only: the service's code was not read, and nothing was run or measured. The recalls on the ASAP list are in READS-APPT, part 2 (F3), and are not repeated here.
The A/R Manager, the Patient Status Setter, the receivers of postcards and the export of patients were compared later: [part 7](#part-7-lists-of-accounts-and-patients).

FRL is `Forms/FormRecallList.cs`, R `Data Interface/Recalls.cs`, RE `Data Interface/Reactivations.cs`, FB `Forms/FormBilling.cs`, FBO `Forms/FormBillingOptions.cs`, FSO `Forms/FormStatementOptions.cs`, S `Data Interface/Statements.cs`, FEI `Forms/FormEmailInbox.cs`, FEM `Forms/FormEmailMessageEdit.cs`, EM `Data Interface/EmailMessages.cs`.

**In short, as compared** ([what is published since](#published-since)). The saves of all three areas are the API's already. For reading, `listRecallList` is near to what the first tab needs. The other lists have no operation: reactivations, reminders sent, billing, a mailbox. **Five answers are new, one is extended,** and the windows for one record have what they need but for a few names.
Two faults hid patients or messages (LB1, MB1); they are fixed in the program already.

## The windows

Each draws its rows with the same code whether the database or the API answers. The tests read each window both ways and compare the cells.

| Window | How it reads | Code, tests |
|---|---|---|
| Recall List, its three tabs | a list each (`ApiListWindow`): in the background, all pages before the first row is drawn; it does not move under the hands of who works it down, its title says that something changed, and Refresh brings it. After a save the list comes with the answer, once also after a status for many. Letters and e-mails read the addresses of the rows chosen again (`Parts=Addresses`), under a progress window | `FormRecallList.Reads.cs`, `RecallListReads`; `RecallListWindowTests` |
| Undo | the count for the day chosen | `FormRecallListUndo` |
| Billing List | a list of the same kind. All are chosen when it first comes, then what staff chose stays chosen. After Send and after printing a batch it is read again, as the run saves after its answer. The signal `BillingList` is not listened to | `FormBilling.Reads.cs`, `BillingReads`; `BillingListWindowTests` |
| Billing button | one question, `Limit=0`, for the clinic | `ControlManage` |
| Statement, for one | `getStatementEdit` from the Billing List. From the Account the window still asks the database who heads the family | `FormStatementOptions.Reads.cs` |
| Statement, for many | `Parts=Options`; saved by one `updateStatements` with only what was chosen. "Since the balance was zero" is worked out by the service | the same |
| A/R Manager, Patient Status Setter, receivers of postcards, export | staff press a button and wait: all pages under a progress window, the list whole or not at all | `PatientListCalls`; `PatientListWindowTests` |

**Still read from the database there:** a record that is opened or saved whole (a recall, a family for its appointments), the user's own query for postcards with the guarantors of its patients, and Billing Options.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (main at `ddba988`, 2026-12-27), compared with them; where the two differ, this section holds.

**The lists of recalls, reminders and reactivations have `Count` and `Covers`, and are not told of a row that newly belongs in them** (`NewRows` in `x-changed-by`). So opening one and Refresh always ask the service; an answer kept from before is never shown alone.

**The Recall List**

| | In the specification | What the program takes from it, or does |
|---|---|---|
| Recalls: `listRecallList`, `GET /recalls/List` | the rows of 1.1 and 1.2, one for each recall also when grouped, by the preferences named there; `NumReminders` (6 for six and more), `ConflictingTypesOnly`, `CodeFrom`, `CodeTo`, `RecallNums`, `Parts=Addresses`; `Order`: `DueDate`, `Name`, `BillingType` | `DateStart` and `DateEnd` left out are the practice's proposed days. An open end is said: `0001-01-01` and `9999-12-31` |
| Conflicting types | the child's Prophy type counts too | |
| Reminders sent: `listRecallReminders`, `GET /recalls/Reminders` | section 2, with `DateFrom`, `DateTo`, `ClinicNums` | |
| Reactivations: `listReactivationList`, `GET /reactivations/List` | section 3, with `DateLastSeenBefore` (that day not included), `NumContacts` (6 for six and more), `PatNums`, `Parts=Addresses`; `ReactivationNum` and `ETag` are null without a record | |
| L3, decided (owner, [2026-12-27](../decisions/owner-questions.md#privacy-on-screens-clinics-blockouts-forms-and-lists-2026-12-27-second-round)) | only contacts since the patient was last seen count, and only a scheduled appointment hides a patient (or a complete one of today) | |
| L2, decided (the same day) | "All" is the clinics that the user may use and patients without a clinic | |
| Statuses for many | `setRecallStatuses` answers `Set`, `Unchanged` and `NotSet` with the reasons. It writes no entry in the commlog | the commlog's entries are `createCommlogs`, which names both lists; one a day for each patient and way |
| Undo | `getRecallUndoCount` for `ExpectedCount` of `undoRecallCommlogs` | |
| A family's appointments | `createFamilyRecallAppointments`: one for each member who is due, for the prophy or perio recall, on the unscheduled list. `Skipped` names the others with the reason. Not all or nothing | sends a call without an answer again with its key, else the family gets second appointments |
| A commlog entry of today | `listCommlogs` with `PatNum`, `CommType`, `DateStart` and `Limit=1` | |

**How reminders are counted** (`NumReminders`, LB3): a day and a source. An automatic text and a postcard of one day are two, in the list as in the letters. The program's own count goes the same way.

**Statements**

| Point | In the specification |
|---|---|
| S1 | `getBillingList`, `GET /statements/BillingList`: section 4, with `StatementNums`, `Parts=Options` for the Statement window for many, and `Limit=0` for the count alone. `getStatementEdit`, `GET /statements/{StatementNum}/Edit`: section 5. `getStatement`, `listStatements` and `getStatementEdit` also for a user with `Billing` alone |
| S3 | `patient.balances_updated`: one for each family whose stored figures changed; after the aging of all families one without a patient, which concerns every list |
| S4 | `deleteStatements` with `UnsentOnly` |
| S5 | `getStatementRun` names `StatementNumsForEmail`; `previewStatementEmail` has the e-mail's text |
| S6 | `updateStatements`, `POST /statements/UpdateMany`, for the Statement window opened for many: writes what was chosen into each, and leaves out what differs between them. `IsSinceBalZero` is worked out for each statement by itself. `NotUpdated` names those that are gone or refused. It names the billing list and the account |
| 5 | `updateStatement`, `createStatementDocument` and `deleteStatementDocument` name `getStatementEdit` |

**E-mail**

| Point | In the specification | What the program takes from it, or does |
|---|---|---|
| M1 | the mailbox is `searchEmailMessages` (`POST /emailmessages/Search`, reads only): with nothing searched for it is the mailbox itself. `Box` is `Inbox` or `Sent`; messages whose sending failed are in it with `FailReason`; `HideIn` and `MsgType` are in the row; `Offset`, `Limit`, `HasMore`. `WithoutHidden`, `WithoutFailed` and `MsgTypes` (for what was sent only) leave out what the window's boxes leave out, so a page is full. Another mailbox than the caller's is refused (403 `another_mailbox`) | sends the state of its boxes |
| M1 | without `EmailAddressNum` it is the user's first mailbox: the answer says which one, and `EmailAddressNums` names them all in the order of section 6 | opens with one call. The names are in the list in memory. The window works out no list of its own |
| M1 | the saves of a message (read, patient, change, delete, decrypt, send) and `receiveEmailMessages` name the mailbox | marking or hiding gets the box back. Not while a word or an address is searched for: these must not stand in a header, so the program then asks once more |
| M2 | events name the mailboxes (`EmailAddressNums`), not the box | asks again for the box that is shown |
| M4 | `listEmailContacts` (by POST): the addresses of the last 365 days, those in most messages first; with `Text` of all days | |
| M3 | `getEmailMessage` with `WithRaw=false` leaves the raw text out; without the parameter it is there | always sends `WithRaw=false`, and asks for the raw text when a picture inside the message or "show raw" needs it. The `ETag` is the same for both, so the one is never kept for the other |

**What the message's window needs beside it** (`Parts=Window` of section 7 is not needed): in the inbox the row has the attachments' names, the patient's name and the trust in the signer, so a message is one call. It is two, with `listEmailAttaches`, for one with attachments, for one that can still be changed (its save sets all its files, and the row can be older than a file that somebody else attached), and for one opened from the Chart or the Account. The next appointment is asked for when a template that names it is chosen.

**Web mail has no inbox of its own,** in the answer as in the window: `EmailAddress.WebmailProvNum`, which would choose it, is set by nothing in the program. Web mail that was sent is in the Sent box of its address.

**Never built on:** `BodyStart` in a row of a mailbox (always empty) and `Birthdate` in the lists of reactivations and reminders (always left out). Both are deprecated.

# Part 1. The Recall List

One window, three tabs. Each is filled when it is opened or chosen, on Refresh, and after each save. It listens to nothing. It is worked down like the lists of READS-APPT, so its rule holds: **an open list does not fill again by itself.** An event only shows that something changed, beside Refresh; rows that the window's own save changed come with the save's answer.

**Rights:** `AppointmentsModule`, from which the window is opened. **Clinics:** `ClinicNum` left out means all of the user's clinics and patients without one, 0 the patients without a clinic. One rule for the three tabs (L2). With `EnterpriseApptList` the first tab does not offer "All"; that stays the program's.

## 1. Recalls: `listRecallList`

### 1.1 Which rows

| Rule | Today | `listRecallList` |
|---|---|---|
| Patient | status Patient | the same |
| Recall | not disabled; due in the range, each end may be open (`RecallDaysPast`, `RecallDaysFuture` are proposed) | the same |
| Not scheduled | no date scheduled; with `RecallExcludeIfAnyFutureAppt` instead: no scheduled appointment after today's midnight, of any kind | does not name the preference |
| Types | those of `RecallTypesShowingInList`, and of these the ones chosen | the same, but it leaves out "types appended to other appointments"; the program does not |
| Disabled until | a date after today: left out. A balance: left out while the family's is higher, less the insurance estimate unless `BalancesDontSubtractIns` | not described |
| Provider | primary **or** secondary | the same |
| Number of reminders | all, 0 to 5, 6 and more | missing |
| Reminded recently | hidden for `RecallShowIfDaysFirstReminder` days after the first and `RecallShowIfDaysSecondReminder` after a later one (-1: for good), and above `RecallMaxNumberReminders`; shown with "Include Reminded" | the filter is there, the three preferences are not named |
| Conflicting types | "Show conflicting types": only prophy and perio recalls of patients whose future appointment has all procedures of the other type (R `GetConflictingPatNums`) | missing: `ConflictingTypesOnly` |

**A reminder** is an entry in the commlog of the type Recall after the recall's previous date. Each day and way (`CommSource`) counts once: a text of the program and a postcard on the same day are two. The list and the letters counted differently (LB3, fixed): **one count, in the row,** and the letters use it.

**Grouped by family** the list still has one row for each recall; the members only stand together. The specification has "one row per family, on the guarantor". The program's holds: staff call, tick and schedule each (L1).

### 1.2 A row

As in the specification, and: age in place of the birth date, billing type, recall interval, all carriers in the order of the patient's plans, the guarantor's name and e-mail, the family's latest due date, the patient's language, `ETag`. The program shows the contact by the preferred method, with `RecallUseEmailIfHasEmailAddress`, and colours the family.

### 1.3 Order

By due date, name, or billing type (its **name**); grouped: by the family's latest date, the guarantor's name, or the billing type. Then guarantor, due date and `RecallNum`, written into the description. Today rows that are equal are in chance order (LB4).

### 1.4 How much

A range with open ends can have several thousand recalls. 1,000 rows and `Next`, in the order chosen; the program draws the first and fetches the rest in the background, and Select all, Print and the letters wait for them. The count under the list is that of all rows, so it comes with the answer.

The service starts from the recalls due in the range, over the index that begins with `DateDue`, and asks for reminders by patient. Without dates it reads all recalls that are open, which is the list itself.

### 1.5 Beside the rows

| | Today | From now on |
|---|---|---|
| Labels, postcards, e-mails | the address of each selected recall once more, with the family's (R `GetAddrTable`); for each e-mail the recall's clinic by itself | `Parts=Addresses` with `RecallNums`: address of patient and guarantor. The e-mail address, the clinic, the names and the number of reminders are in the row |
| Who would be left out of an e-mail | `checkEmailRecipients` | the same |
| Edit Recall, and the question for a commlog afterwards | the recall; then **all** commlog entries of the patient, to see whether there is one of today | the recall is in the Family's answer; whether there is an entry of today comes with `updateRecall` |
| Schedule patient, schedule family | family, subscriptions, plans, restrictions, recalls: 5 to 10 reads | `createRecallAppointment` works that out. For the family it takes the guarantor and answers what was made, and who was skipped and why |
| The Report button | the list's keys go to `FormRpRecall` | goes with the reports (RD-8) |

**Saves:** `setRecallStatuses`, `updateRecall`, the commlog entries for many and `createRecallAppointment` name the list and get the changed rows back. A status for many is one call (`setRecallStatuses`): a recall that was deleted meanwhile is named in the answer, the list says whose it was, and the others are set.

**Undo** asks how many entries there are for a day, by a search through the whole commlog. `undoRecallCommlogs` wants that figure as `ExpectedCount`, but no operation gives it: a read `getRecallUndoCount`, permission `SecurityAdmin`, over the index of the entry's time (L5).

## 2. Reminders sent: `listRecallReminders`

`GET /recalls/Reminders`, `DateFrom`, `DateTo` (the last month is proposed), `ClinicNums`.

**Each reminder:** time sent, patient's number and name, age, way (e-mail, text, mail, phone, or the online scheduling, by itself or by hand), and, where a reminder names a recall, its type, due date and status. It comes from two tables (`webschedrecall` and the commlog). Of several for one patient on one day from one source there is one row, the one that names a recall with the latest due date. Order: time, then name, then key. The range is always set, and both tables have an index for it.

**Whose clinic:** that of the reminder where it has one, else the patient's.

## 3. Reactivations: `listReactivationList`

`GET /reactivations/List`, with `DateLastSeenFrom`, `DateLastSeenTo`, `ProvNum` (primary only), `ClinicNum`, `SiteNum`, `BillingType`, `NumContacts`, `IncludeInactive`, `IncludeDoNotContact`, `GroupByFamily`, `Order`, `Next`.

**Which patients:** status Patient or Prospective (Inactive too if asked for), whose last completed procedure is in the range (D9986 and D9987, missed and cancelled appointments, do not count), without a scheduled appointment from today on and without a completed one of today; last contacted `ReactivationContactInterval` days ago or longer; contacted less often than `ReactivationCountContactMax`, where "no limit" means no limit (LB1).

**A contact** is a commlog entry of the reactivation type. Only those since the day the patient was last seen count, and only a scheduled appointment hides a patient, not a broken one (L3, owner, 2026-12-27).

**A row:** `PatNum`, name, age, last seen, primary provider, clinic, site, billing type, number of contacts and the last one's time, the contact facts as in 1.2, `ReactivationNum` or null, status, note, "do not contact", guarantor with name, `ETag`. **The key of a row is the patient,** as most have no reactivation record yet (LB2).

**Order:** last seen, name, billing type or last contact; then name and `PatNum`.

**Cost.** Today the query goes through all completed procedures of all patients and all contacts ever made, and only then looks at the range. That is a table read from end to end (api-reads 5.4). The service goes the other way: patients of the status, clinic and provider first, then for each the last completed procedure and the next appointment by the indexes that begin with the patient. If that is still too slow on the trial's data, it is kept as a worklist that the service brings up to date.

**One reactivation** (`FormReactivationEdit`): the row has all of it, with the patient's name and the last contact. Nothing is asked: the list follows every change by itself, and the save says when the reactivation is gone. **Built.** From the
database the row gives the name and the last contact, and a reactivation that was deleted meanwhile is said; it stopped with an error (`RecallListWindowTests.EditReactivation_TakesWhatTheRowShows`).

`setReactivationStatus` takes many already; it and `createReactivation`, `updateReactivation`, `deleteReactivation` name the list.

## 3a. The recalls of one patient: `listRecalls`

`Forms/FormRecallsPat.cs`, from the Family module and Other Appointments. `GET /recalls?PatNum=`, a plain list that is specified already. The window lists the recalls, has them synchronized, and lists them again, in the background; until they
are there Set Perio is off, because it goes by them. `Recalls.GetList` of one patient asks the same for whoever else needs it. Recalls by number and those of several patients are read the same way
([PLAIN-READS](PLAIN-READS.md)).

# Part 2. Statements and billing

## 4. The Billing List: `getBillingList`

`GET /statements/BillingList`, permission `Billing`. `IsSent`, `DateFrom`, `DateTo`, `ClinicNums` (left out: the user's), `Order` (billing type or name), `Next`.

**Each statement:** its row's facts (kind, mode, sent or not, date, super family, limited or not, `ETag`); the patient's number, name, clinic and billing type; when the family's last statement was sent (without those given in person, if `BillingIgnoreInPerson`); total balance, insurance estimate and what is due on payment plans. For a statement of a super family the sums over its families with super billing, those with a credit left out. Amount due is the program's subtraction, and blank with `BalancesDontSubtractIns`, as today.

**The balances** are those of the family's aging, one source with the Account (READS-RD6, A4).

**Order:** by the place of the billing type in its definitions, then name, then key; or by name, then key. The program put what is due on payment plans before the key; it orders as the service does now.

**How much.** A billing run makes several thousand statements. Selecting is what the window is for, and everything is selected at first. So the program needs all keys before staff press Send: pages of 1,000, the rest fetched at once in the background, Send waits. Unsent ones by the index of `IsSent`. Sent ones must have a date range, and need an index of the date (S2). The window's own note says that reading the last statement for each row apart from the rest makes it many times quicker; so the service does. The super families are asked for one by one today.

**What makes it old.** Today about 40 places send the signal `BillingList` after any change of an account, and each fills the whole list anew, on every computer that has it open. From now on:

- `statement.created`, `statement.updated`, `statement.deleted`: a row comes, changes or goes;
- the family's balances: `patient.updated` when the aging of a guarantor in the list changed, or an event of its own for it (S3). The events of procedures, payments, adjustments, claims and plans are **not** listed: what they change in this list is the balance, and nothing else;
- `patient.updated` for a name, a clinic or a billing type;
- `workflow.statementmailing.*` for the button of the print batches.

The list is a list one works in: rows that changed are exchanged in place, the selection stays, new ones come at their place. During a run of `createBillingStatements` or of the monthly aging, thousands of events come together; then the list is asked for once, at the end of the run (`getStatementRun`).

**Closing the window** offers to delete the unsent ones. It deletes what the list says is unsent. With `Unsent` in `deleteStatements` the service leaves out what somebody sent in the meantime (S4).

**Is anything unsent?** The Billing button asks one or two questions to choose between the list and Billing Options. `getBillingList` with `Limit=0` answers the count for the clinic and for all; one question.

## 5. Billing Options and Statement

- **Billing Options** reads the dunning messages of the clinics chosen (`listDunnings`, a small table, may be kept in memory with its events) and the preferences. `createBillingStatements` does the rest, and its run says which statements it made. For the e-mail statements among them the window reads all statements again; the run should say the mode of each, or how many are for e-mail (S5).
- **The Statement window for one:** the statement, the patient's name, clinic and e-mail address, whether the family and the super family have super billing and who heads it, whether there is a document. An answer `getStatementEdit`, permission `Billing` or `AccountModule`. Today `getStatement` allows `AccountModule` only, while the Billing List needs `Billing` (S1).
- **The Statement window for many:** the rows of `getBillingList` lack notes, dates and options. `Parts=Options` with the `StatementNums` selected. Setting "since the balance was zero" for many needs the date for each family: today the program works the aging out for whole billing types to find it. It belongs into the save (S6).
- **View, Print, E-mail:** `getStatementPdf` with the choices of the window, as today. The program no longer reads the account for it.
- **Print batches:** `listStatementMailings` fits.

# Part 3. E-mail

How the mailbox and the message are to be built, with their tests: [the plan in READS-TASKS](READS-TASKS.md#part-6-the-plan-for-the-build), pieces B7 and B8.

## 6. A mailbox

Published as [`searchEmailMessages`](#published-since). A POST with `x-reads-only`, as the search has words and addresses in it, which must not stand in the address of a call. Permission `EmailSend` or `ChartModule`, as the other operations for messages.

**Whose mailboxes.** A mailbox belongs to its users. The window offers: the user's own address first, the practice's default, those of the user's clinics, and those that belong to no user and no clinic. The service works out the same list, answers it with the mailbox, and answers messages of these only (M1).

**The question:** `EmailAddressNum`, `Box` (Inbox or Sent), `DateFrom`, `DateTo` (the last 31 days are proposed; empty means no end), `Hidden`, `Failed`, `MsgTypes`, and to search: `PatNum`, `Address` (in from, to, copy, blind copy and recipient), `Words` (subject and body), `HasAttachments`, `Next`.

**Each message:** number, `ETag`, from, to, subject, time, state (read or not, secure, web mail), source, by itself or by a person, hidden where, reason of a failure, the patient it is about (for web mail the subject's patient) with the name, whether it has attachments, whether it is signed and whether the signer is trusted (the service has the certificates; `getEmailTrust` once for all rows is what the window would need otherwise). **Not the text:** the program takes the first 50 characters of each body today and shows them nowhere in the list.

**Rules:** an inbox has the received messages whose recipient is the address; for the address of web mail, those of its provider. Sent has those from the address or from its sender address, failed ones only if asked for.

**Order:** newest first, then key; the grid can sort by its columns. 200 at first, and `Next`: a page is what fits on some screens, and today a busy month is read whole.

**Fetching new mail** is not a read: the service does it by its job, and the window asks for it on opening and on Refresh (`receiveEmailMessages`), **after** the mailbox is shown and without waiting. New ones come by `emailmessage.received`.

**What makes it old:** `emailmessage.*`, `emailaddress.*`, `emailattach.*`, for the address and box shown. So the events name both (M2). Only one of the two boxes is asked for; the other when its tab is chosen. An own save (read, unread, hide, patient, delete) names the mailbox and gets the row back; today hiding a message, giving it to a patient or deleting it sends a signal that has every open mailbox read both boxes again.

**Searching** asks the service, also without words. Today a search without words looks only through the messages that are loaded, whatever dates are typed (MB2).

## 7. One message: `getEmailMessage`

The operation is there, with the body. For the preview and for FEM the answer needs beside it: the attachments with their names (`listEmailAttaches`), the patient's name, e-mail address, clinic and language, their next appointment (for templates), who wrote it, who signed and whether that is trusted. These become `Parts=Window`.

- **The raw text** (`RawEmailIn`) can be many megabytes and is needed only to show pictures inside a message and for "show raw". It is a part of its own and never comes unasked (M3).
- **Marking as read** happens when a message is clicked: `setEmailMessageRead`, sent after the message is shown. It is a save and needs no read after it.
- **Addresses to choose from** when writing: the program reads the addresses of every message this mailbox ever sent or received (EM `GetHistoricalEmailAddresses`), or takes those of the loaded ones. An operation `listEmailContacts`: the addresses used most by this mailbox in the last year, up to 500, each once; and as one types, the service searches (by POST) (M4).
- **Templates, autographs, addresses** are lists in memory with events, as now. The attachments of a template are read when it is chosen.
- **A reply or forward** quotes the message that is open. The signature of the user's address is in memory.

# Part 4. For the service

The verdicts: **BUG** the program is wrong; **OWNER** a choice for the owner, with our recommendation; **CLOSE (API)** the service adds it; **CLOSE (program)** the program adapts.

| | What | Verdict |
|---|---|---|
| L1 | **`listRecallList`** by the rules of 1.1: a row for each recall also when grouped, types appended to others not left out, the preferences named, `NumReminders`, `ConflictingTypesOnly`; the fields of 1.2, the orders of 1.3, `Parts=Addresses` | CLOSE (API) |
| L2 | **"All" clinics in recalls and reactivations:** the user's clinics and patients without one (owner, 2026-12-27). **Done in the program** | [decided](#published-since) |
| L3 | **Reactivations:** contacts since the patient was last seen count, and only a scheduled appointment hides a patient, not a broken one; a completed one of today does too (owner, 2026-12-27). **Done in the program** | [decided](#published-since) |
| L4 | **`listReactivationList`** and **`listRecallReminders`** by sections 2 and 3; `setRecallStatus` for many; the saves name the lists | CLOSE (API) |
| L5 | **`getRecallUndoCount`** | CLOSE (API) |
| S1 | **`getBillingList`** by section 4 and **`getStatementEdit`** by section 5; both also for a user with `Billing` alone | CLOSE (API) |
| S2 | **Sent statements by date:** no index begins with the date. A range is always asked for; whether the filter over `IsSent` is enough is measured, else an index is a step of the service | CLOSE (API) |
| S3 | **An event for a family whose balances changed,** once for each family and save, with the guarantor; after an aging of all families one event for all | CLOSE (API) |
| S4 | **`deleteStatements` with `Unsent`:** what has been sent meanwhile is left alone and named in `NotDeleted` | CLOSE (API) |
| S5 | **`getStatementRun`** names the statements for e-mail among those made | CLOSE (API) |
| S6 | **"Since the balance was zero" for many statements** is worked out by `updateStatement`, for the families given, not by the program | CLOSE (API) |
| M1 | **A mailbox** by section 6, with the mailboxes the signed-in user has | CLOSE (API) |
| M2 | **`emailmessage.*` events name the address and the box** | CLOSE (API) |
| M3 | **`getEmailMessage`** without `RawEmailIn` unless asked for, and `Parts=Window` | CLOSE (API) |
| M4 | **`listEmailContacts`** | CLOSE (API) |

**The size.** No budget is written here before a measure: the recall list with open dates, a billing list of 3,000 and a reactivation list over five years are the three to measure, on the trial's data. The calls: one to fill each window, one for a chosen message, none after a save.

# Part 5. The program's own bugs

All are in code that the move replaces. Those marked **Fixed** are fixed in the program already, each with its test (`ListBugsDbTests`, `RecallListRulesDbTests`); the others with the move.

| | Bug | Place |
|---|---|---|
| LB1 | With no limit for the number of contacts (the box in Reactivation Setup left empty, stored as -1) and "All" chosen, the reactivation list shows only patients never contacted: the query asks for fewer than -1 contacts. **Fixed** | RE `GetReactivationList`, the branch for `All` |
| LB2 | The reactivation list looks for the rows that were selected by the number of the reactivation record, which is 0 for most patients. Without effect today: `EndUpdate` of the grid clears the selection, so after every refresh no row is selected, in the recall list too. **Fixed:** the rows chosen stay chosen, in both lists, and are found by patient. Refresh still clears the choice | FRL `FillReactivationGrid`, the last lines of the loop |
| LB3 | The number of reminders in the list and the one that chooses the first, second or third letter differ: the list counts every entry, the letters count days for each source; both also count an entry on the very day of the previous recall. The rule is each day and source after the day of the previous recall. **Fixed** | R `GetRecallList`, `GetAddrTableRaw` |
| LB4 | Rows that are equal in the order chosen change places; grouped by name, two families whose guarantors have the same name are mixed. **Fixed:** in the end by guarantor, due date and `RecallNum`, or by name and `PatNum`, as the service does | R `RecallComparer`; RE `GetReactivationList` |
| LB5 | Two insurances are named in chance order in the carrier column. **Fixed:** the primary first | R `GetRecallList` |
| LB6 | The last contact in the reactivation list is shown as the database writes it, not as the computer's settings say. **Fixed** | FRL `FillReactivationGrid`; RE `GetReactivationList` |
| LB7 | "Show conflicting types" shows every patient with a fitting appointment when the other type has no procedures set up. **Fixed** | R `GetConflictingPatNums` |
| LB8 | The recalls of the ASAP list have no cell for the column Carrier Name: when a practice shows it, it is empty and the columns after it move one to the left. **Fixed** | `Forms/FormASAP.cs` `FillGridRecalls` |
| LB9 | The days between two contacts (`ReactivationContactInterval`) are counted from the hour of the contact: a patient contacted in the morning came back to the reactivation list a day later than one contacted at midnight, and than the service says. **Fixed:** whole calendar days | RE `GetReactivationList` |
| MB1 | After Clear the date boxes of the inbox are empty, and the next refresh, also one that comes by itself with new mail, asks for messages of the year 1: the mailbox is empty. **Fixed:** an empty box is no limit | FEI `butClear_Click`, `RefreshInboxEmailList`, `RefreshSentEmailList`, `RefreshLists` |
| MB2 | A search without words finds nothing older than what is loaded, without saying so. **Fixed** | FEI `FillSearch` |
| MB3 | A message that somebody else deleted stays in the inbox after the program said that it is gone: only the Sent box is read again. **Fixed** | FEI `FillInboxOrSent` |
| MB4 | Slow: a search with words reads whole messages, with raw text, of all mailboxes, and the attachments of each by itself; the window then shows those of one | EM `GetBySearch` |

# Part 6. Not read

The service's code; texts and calls (their windows read through the API); mass e-mail and its lists; the setup windows for recall types, e-mail addresses and certificates, whose lists are in memory; finance and late charges, which are runs of the service (what their windows show before a run is in [12](#12-billing-finance-and-late-charges)); `FormPatienteBill` and the old ways of sending statements, which end with the move; the reports.

# Part 7. Lists of accounts and patients

Four windows that stand in no other of these papers, compared with the specification at `22ba9e5` (2026-12-27). Each fills with 1 call, more when there are over 1,000 rows; Select All waits for the last page.

FAR is `Forms/FormArManager.cs`, FPS `Forms/FormPatientStatusTool.cs`, FPL `Forms/FormAdvertisingPatientList.cs`, FPX `Forms/FormEhrPatientExport.cs`.

## 8. A/R Manager: `listReceivableAccounts`

`GET /accountmodules/Receivables`, after `runAging` as today. Unsent, Sent and Excluded are told apart by `BillingType`, and all filters and sums of the three tabs can be made from the row. Every column has its field.

| | Today | With the answer |
|---|---|---|
| Birth date and address | in the row, only to say whether they will do | `IsAdult` and `HasAddress`; the names of the missing parts are not shown today either. The window asks the account itself (`PatAging.IsAdult`, `PatAging.HasAddress`), never the date or the address, which the list does not have |
| Entries of the collection agency | all of an account's | the last one, the last that changed the status, the last suspension and the service of the last placement: all that the window uses |
| Order | the database's | last name, first name, number |
| "There are outstanding claims" before Send | every family and every claim is read, one question for each member (FAR, Send) | `HasUnreceivedClaim`, capitation claims included, as Send asks today. `HasInsPending` leaves them out and is for the filter |
| Restricting appointments after Send | | `restrictFamilySchedules` takes the guarantors; the family is not read |
| Another computer's change | not noticed until Refresh | the same: no event names the list |

**A fault of the window:** the search for outstanding claims ends at the first family that has some. When staff then say that the patients with outstanding claims shall be restricted from scheduling, only this one family is (FAR, Send, `listFamiliesOutstanding`). **Fixed:** every selected account that has them (`Claims.GetGuarantorsWithOutstanding`, capitation claims included), with its test.

### The messages to the agency: `listTransworldHistory`

The A/R Manager's button History (`FormTsiHistory`, built, switched off). `TransworldHistoryReads` asks for the days and filters chosen; the program reads every message ever sent and filters them itself. The message of a row is asked for when the row is clicked (`getTransworldMessage`).

| | From the database | With the answer |
|---|---|---|
| A number or birth date that the user may not see, in a message | masked but for its last four digits | masked whole |
| The family beside Patient | its members are read | the server finds the family by the patient; the name is asked for |
| Another computer's change | not noticed until Refresh | the same for new messages; a name that changed is told in the list's title |

**Corrected on the way,** both ways, each with its test:

- With a filter that leaves rows out, a click showed the message of another row, and Go to Account opened another account.
- A message without a clinic of its own was shown as unassigned, while the clinic filter took it as its guarantor's. It shows the guarantor's.
- "All" clinics left out the messages of a clinic that is hidden by now.
- Messages of the same second stand in a fixed order, by their number.

## 9. Patient Status Setter: `listPatientsForStatus`

`GET /patients/ForStatus`. The three options are `Without`, the day is `Since` with the same limits (a procedure from the day after, an appointment from that day on), merged patients are left out by the service. `setPatientStatuses` says who was refused; then the list is asked for again.

**The birth date** is left out for a user without the right to see it and where the practice hides it from everybody. Today the window shows it to everybody who can open it.

## 10. Receivers of postcards: `listPatientsForMailing`

`GET /patients/ForMailing`. The filters are the window's: "hide patients seen since" is `NotSeenSince`, "hide patients not seen since" is `SeenSince`. "All" billing types is left out. The window goes on splitting `Email` into its addresses and leaving out addresses that will not do.

| | Today | With the answer |
|---|---|---|
| Birth date | shown to everybody; "1/1/0001" for a patient without one | left out as in 9; empty for a patient without one |
| Own query | chooses the receivers | goes with the user queries (owner) |
| **One card for each household** | the card is addressed to the guarantor: `AdvertisingPostcards.GetGuarantorsByPatNum` reads the patients chosen, then their guarantors | the row names them: `Guarantor`, `GuarantorLName`, `GuarantorFName` and `GuarantorPreferred` (the patient themselves when they are their own; `Guarantor` null when that record is gone), so nothing more is asked for |
| Addresses that the vendor calls wrong | the names are read | they are in the rows |

## 11. Exporting patients: `listPatientsForExport`

`POST /patients/ForExport`, which only reads: names are never in an address. The columns, filters and the order are the window's; provider, clinic and site come from the lists in memory. `HasMore` says whether to ask on, there is no `Count`. The operation left out patients without a primary provider, whom the window lists; since `cca80c9` it lists them, with `PriProv` 0, unless a provider is asked for. What the export of one patient reads is not part of this comparison.

## 12. Billing, finance and late charges

No window shows whom a run will concern. Billing/Finance Charges (`Forms/FormFinanceCharges.cs`) and Late Charges (`Forms/FormLateCharges.cs`) have filters and Run, and after it the number of charges made; no list and no number of accounts stands there before. Nothing has to be read for it. Those whose charges could not be deleted are named after Undo, from the run.
