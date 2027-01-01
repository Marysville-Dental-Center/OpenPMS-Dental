# READS-RD6: the Account and the claim windows, what an answer must carry

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Before piece RD-6 of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure) is built: what the Account module shows and works out today, what one answer has to bring in its place, and what is missing in the specification.
Nothing is switched on by this note, and no code of a screen came with it. Part 1 is the Account module, part 2 the claim windows: Edit Claim, Enter Payment, Insurance Claims and the insurance payments.

**Compared:** the program's `AccountModules.GetAll` with all it calls, `ControlAccount.cs`, `ControlAccount.ClaimDelivery.cs` and `ControlAccount.ServiceDateView.cs`, and the claim windows named in part 2 with what they call, at `c289e7e5f`; OpenPMS-Dental-API at `f416ca6`. By reading only: the service's code was not read, and nothing was run or measured.

AM is `Db Multi Table/AccountModules.cs`, CA `Main Modules/ControlAccount.cs`.

**In short.** The specification has no screen for the Account. It has four operations that each answer a part (`getAccountAging`, `getAccountLedger`, `getAccountPatientBalances`, `getAccountServiceDateView`), none of them with `x-changed-by`, and no save names one.
Their ledger has 10 facts for a row where the program's grid needs about 40, and it has no claims. So one operation is needed, here called **`getAccountModule`**, in the form of `getFamilyModule`.

# Part 1. The Account module

## 1. The answer

### 1.1 The question

`GET /accountmodules/{PatNum}`, permission `AccountModule`, with

| Parameter | Today |
|---|---|
| `IsFamily` | "Entire Family" is chosen. The program then puts the guarantor's number in place of the patient's for everything it reads (AM `GetAll`). The answer must keep both numbers: the audit line, the notes and the insurance are the chosen patient's |
| `DateFrom`, `DateTo` | the date range of the main tab. It cuts the rows after the running balance was worked out over all of them; what lies before comes as one amount (`BalanceForward`) |
| `Parts` | 1.4 |

A deleted or merged patient is answered; the program says so and clears the screen (CA `ModuleSelected`). An archived one without `ArchivedPatientSelect` is refused, as decided for S3 (B4).

### 1.2 Always in it

| | What | Today, and who works it out from now on |
|---|---|---|
| Family | the members with their ages and whether they were merged, each one's specialty when the practice shows it (`TitleBarShowSpecialty`), the guarantor's notes, `OtherPatients` (payers and plan guarantors outside the family, subscribers) | `Patients.GetFamily`, read twice. The schemas of `FamilyModule` fit |
| Aging | the four ages, the total, insurance and write-off estimate, balance after insurance of the family and of this patient, unearned, payment plans' amount due | From the guarantor's stored columns, worked out anew after the screen is shown. **The service answers the figures of now** (`getAccountAging` does). The window's own sums end: total less estimate, and the patient's stored `EstBalance` less their estimates (CA `FillAging`) |
| Estimates in parts | expected payments and write-offs of claims that are not received, by claim, and how much of them is on claims not yet sent | `ClaimProcs.GetClaimProcEstimatesForPatients`, a read of its own at each fill, though the total comes from another place. **One source, so that the parts always add up to the total** |
| Unearned in parts | by unearned type, hidden types left out; of the family (the program reads its super family's too and shows none of it) | `PaySplits.GetUnearnedForAccount`, summed in the window |
| Balances | for each member, and for the family | the table "patient" (AM `GetPatientTable`), the sums of the rows. They must be the sums of the rows of this answer |
| Entries | the rows of the main grid, 1.3 | AM `GetAccount` |
| Balance forward | the balance before `DateFrom` | AM, a row of its own |
| Payment plans | for each plan: patient, guarantor, kind (patient, dynamic, insurance, installment), category, date, closed or not, principal, total cost, paid, principal paid, balance, due now, accumulated due, whether it was charged too much | AM `GetPayPlans`; `PayPlans.GetOverChargedPayPlans` (nine reads); `PayPlans.GetOne` for each row of the grid. Which are shown (closed ones without a balance are hidden) stays with the program |
| Repeating charges | the patient's, with `IsEnabled` | `RepeatCharges.Refresh` |
| Problems | the claims of the entries that hold a procedure that is not completed, with the procedure's date, code, tooth and status | CA `ModuleSelected`, by a search in the rows; see D1 |

### 1.3 The entries

**All of the program's rule, none of its words.** The answer has one entry for each row that the grid has, in its order, with the facts from which `AccountModules` builds the text. The rule is `AccountModules.GetAccount`, which the service has as a port for statements ([api-reads.md, 3.1](../specs/api-reads.md#31-a-screens-operation)).

Every entry: `Kind`, its keys, `PatNum`, `Date`, `ProvNum`, `ClinicNum`, `Charge`, `Credit`, and `Balance`, the running balance over **all** rows of the account, whatever the range or the page.

| Kind | How rows are made of records | Facts beyond those |
|---|---|---|
| Procedure | completed ones. The amount is the fee times units, at least 1, less the write-off of a capitation. A Canadian lab fee follows its procedure | code, tooth, range, surface; `ProcNumLab`; billing note; invoice; signed or not; "do not bill"; not sent; in process (several visits); the breakdown: paid by patient, adjustments, paid by insurance, estimate, patient's portion |
| Claim payment | one row for each claim, date, state, overpayment and supplemental payment. Transfers of claim payments are hidden, except those by total | claim, carrier, paid, write-off, finalized or not, payment plan, its procedures, supplemental or not, overpaid or underpaid |
| Adjustment | one each | type, note, procedure, what was paid on it, invoice, whether it is sales tax |
| Payment | one row for each date, payment plan, payment, patient and clinic. A payment whose money went to other families only has a row of 0.00. Hidden unearned types are left out; splits of payment plans by the version of payment plans | who paid, type, check number, the payment's own total, split or not, unearned type, transfer or not, note, its procedures and adjustments, whether it is attached to a payment plan |
| Claim | every claim but preauthorizations; its amounts are not in the balance | type, status, carrier, date sent and received, fee, estimate, paid, write-off, deductible, patient's portion, reason for underpayment, its procedures, claim identifier |
| Statement, invoice | the family's; with super family billing also those of the super family | kind, sent or not, mode, note, document. No amount: the grid shows none, of an invoice neither |
| Payment plan, installment plan | by the version of payment plans: 1 a credit of the completed amount, 2 the charges and credits that are due, 3 credits only, 4 none | plan, charge, kind, principal and interest, note |

**Order:** by date; within a date the kinds as in the table: procedures, adjustments, payments, claims, claim payments, payment plans, statements; within a kind by key, or by the time of entry when the practice uses random keys (`AccountLineComparer`); sales tax last in its date. A client cannot make this order from what it gets, so the service's order counts and has to be written down.

**The program words it:** the description with its lines, the colour, abbreviations of clinic and provider, the first name or preferred name, "(unsent)", "In Process", the payment number when the practice shows it. `Description` of `getAccountLedger` is not used.

### 1.4 Parts, only when asked for

| Part | When the program asks |
|---|---|
| `Commlog` | when the screen is loaded; not beside a save that changed no commlog. Commlogs of the family, e-mails (without Direct's acknowledgements), forms of the patient, sheets that are not deleted and are no prescriptions; newest 1,000, the rest in the background. Whether automated entries are shown is a filter of the program |
| `Insurance` | the insurance figures at the right: maximum, deductible, used, pending, remaining, for the first and second coverage and the family. The program shows them and no longer works them out from the claim history (CA `FillSummary`); discount plans too |
| `HiddenSplits` | the tab of hidden unearned splits: the splits with their payment's note and date and their procedure |
| `Ortho` | orthodontics are on: the first treatment day, months of treatment, last claim of the coverage, orthodontic cases with their procedures |
| `SuperFamily` | super families are on: members, heads, custom fields, merged or not |
| `PatFields` | a field is among the display fields of the Account |
| `Breakdown` | "show breakdown" is on. It needs all payments, adjustments and claim rows of each procedure |
| `ServiceDateView` | that view is chosen, in place of the entries: `getAccountServiceDateView` as a part, by the same rule as the report |
| `PopUps` | as decided for every module (S3, B1) |

### 1.5 How much

- **Everything of the account is needed to work out one running balance.** So the service reads all of the family's rows each time, and only the answer can be small.
- **An estimate, not a measurement:** a family of four, 20 years, two visits a year each with three procedures, a claim, two claim payments and a payment: about 1,100 entries. With 300 to 500 bytes each that is about 0.5 MB, and far less compressed.
- **The newest 1,000 entries, with the figures of all.** `Next` brings the older ones in the background; `AsOf` of the pages must be compared, and a page of another state makes the program ask from the start. The grid is scrolled to the newest at first, so nobody waits for the old ones.
- The budget stays that of [api-reads.md, 1.1](../specs/api-reads.md): one call, 90 ms by cable and 130 ms by Wi-Fi, of these at most 60 ms in the service. **It is measured on an account of this size first,** before the operation is fixed; the breakdown is what may not fit, therefore it is a part.

### 1.6 What makes it old

| Events | By |
|---|---|
| `procedure`, `claimproc`, `claim`, `claimpayment`, `payment`, `paysplit`, `adjustment`, `statement`, `payplan`, `payplancharge`, `payplanlink`, `installmentplan`, `repeatcharge`, `patient`, `patientnote`, `patplan`, `inssub`, `discountplansub`, `patfield`, `patientlink`; for the parts `commlog`, `emailmessage`, `sheet`, `formpat`, `document`, `orthocase`, `orthoproclink`, `orthoplanlink` | `PatNum` |
| `insplan`, `benefit`, `carrier`, `definition`, `procedurecode`, `displayfield`, `deflink`, `patfielddef`, `discountplan` | all |

Also the **date** (charges of payment plans that become due, ages of balances), **rights**, and the **preferences** `PayPlansVersion`, `BalancesDontSubtractIns`, `AgingCalculatedMonthlyInsteadOfDaily`, `ShowFeatureSuperfamilies`, `OrthoEnabled`, `OrthoDefaultMonthsTreat`, `OrthoClaimUseDatePlacement`.

`Covers` must have more than the family: a payment by somebody else for a member, a payment of a member for another family, the patient or guarantor of a payment plan who is outside the family, and with super family billing or unearned money the super family.

### 1.7 Rights

- The program asks for `AccountModule` only and shows everything, also other clinics' rows. That stays ([api-reads.md, section 7](../specs/api-reads.md#7-permission)).
- A user without `ClaimView` sees the claims' rows but cannot open one. That stays: the row is part of the balance's story.
- Whoever may read the Account hears when it changes, as `system.screens_changed` with `PatNum`, also of a record they may not see.
- **Opening is written to the audit trail** (AM `GetAll`), first and by the service. Not for `Openpms-Background`, an answer to a save, or Refresh.

## 2. For the service

The verdicts: **BUG** the program is wrong; **OWNER** a choice for the owner, with our recommendation; **CLOSE (API)** the service adds it; **CLOSE (program)** the program adapts.

| | What | Verdict |
|---|---|---|
| A1 | **`getAccountModule`** with the answer of section 1, `Covers`, `x-changed-by`, ETag and `AsOf` | CLOSE (API) |
| A2 | **The entries' rule is `AccountModules.GetAccount`**, with claims, the grouping of payments and claim payments, the rows of 0.00, the versions of payment plans, Canadian lab fees and sales tax. `getAccountLedger` then answers from the same rule | CLOSE (API) |
| A3 | **The order** is written into the description, oldest first; a page counts from the newest. `getAccountLedger` says only "newest first" | CLOSE (API) |
| A4 | **One source for each figure:** the total after insurance, the estimate and its parts, the members' balances and the entries come from one reading. The stored `patient.EstBalance` is in none of them: nobody writes it any more once the Account's reads and saves are the API's | CLOSE (API) |
| A5 | **The saves of the ledger and of claims name the screen** (`x-screens`), those of [4.2](../specs/api-reads.md#42-the-saves-answer-brings-the-screen) first. Payments, adjustments, claims made, received, split and deleted, claim payments, payment plans, repeating charges, statements, completed procedures from the Account, `updateAccountAging`. Those that can touch two families answer the one that was asked for | CLOSE (API) |
| A6 | **Events:** a payment for a member of another family, and one taken away from it, must name both families' patients; `paysplit` has only `updated`. `stmtlink` has none: say which event an invoice sends for the procedures on it. `formpat` has only `deleted` | CLOSE (API) |
| A7 | **Due today:** payment plan charges are issued by a job. The entries show what was issued; the plans' amounts due count to today. An answer of yesterday is old by `Date` | CLOSE (API) |
| A8 | **Payment plans:** what `PayPlanEdit` expects for dynamic plans (total cost, not only what was issued), and whether a plan was charged too much, by `PayPlans.GetOverChargedPayPlans`, for all plans in one reading | CLOSE (API) |
| A9 | **Insurance figures** by `InsPlans.GetInsUsedDisplay` and `GetPendingDisplay`, shown to be equal on the trial's data; each with the coverage it is for, `null` where the plan has no maximum | CLOSE (API) |
| A10 | **Deliveries of claims:** the state of a claim's last delivery beside each claim's entry, in place of a call of its own after the screen is shown (CA `ClaimDelivery`) | CLOSE (API) |
| A11 | **Aging that is due when the account is opened:** the program asks `updateAccountAging` today after the screen is shown, and buttons wait for it. With A4 nothing on the screen needs it. It is then needed only for what is stored for reports and billing, and the daily run does that | CLOSE (program), when A4 is there |
| A12 | **`getAccountServiceDateView`** needs what a row of the program's view has and it lacks: clinic, procedure code, tooth and surface, the parent (payment, claim, plan) and expected insurance | CLOSE (API) |

No question for the owner came up in this part.

## 3. What the program does

- `AccountModuleReads` turns the answer into the tables that `AccountModules.GetAll` gives, so the module fills the same grids either way (section 14). The words of a row are one piece of code for both, `AccountEntryWords`, which takes the API's facts; `AccountModules` fills these facts from its rows. The parts of `AccountModules` that sum and sort stay as the other side of the comparison until the release, and for statements until those come from the service only.
- Choosing "Entire Family", a date range or the breakdown is a new question with the same screen; Refresh too. A click on a row, the filter of the commlog, closed payment plans and the selection for New Claim ask nothing.
- **New Claim, Limited Statement and the like** take the numbers of the selected entries (`CreateClaimItem`) from the answer. With nothing selected they mean all rows: the program waits for the older pages first, or it would leave out old procedures without a word.
- Windows that are opened from the Account read for themselves, as in S3.
- The specialty in the title bar and the check of the terminal (`TerminalActives`) are no part of the Account.
- Loading runs in one call, so the four threads of AM `GetAll` end, and D3 with them.

## 4. The program's own bugs

| | Bug | Place | Fixed |
|---|---|---|---|
| D1 | With a date range, the warning "The following procedure(s) are incomplete and attached to claim(s)" also named completed procedures, when a claim is within the range and its procedure is not | CA `ModuleSelected` | now, with a test |
| D2 | The super family's list names patients who were merged into others: the links are read for the patient's own family only | CA `GetCellTextSuperFamName`, AM `GetAll` | now, with a test |
| D3 | Two of the parallel threads add their tables to the same `DataSet`, which is not made for that | AM `GetAll`, lines 118, 135 and 159 | with the move: there is one call |
| D4 | The patient's portion on a claim's row takes the fee times units without "at least 1", which the procedure's own row has. A procedure with 0 units counts as 0 there | AM 1643 | with the move (A2) |
| D5 | The family's estimate comes from the aging and its parts from the claim procedures, read at another moment: after a colleague's save they can differ until the next refresh | CA `FillInsEstBreakdown` | with the move (A4) |
| D6 | With "Entire Family" the notes, insurance figures, discount plan, custom fields, repeating charges and orthodontics are read of the guarantor and shown as the chosen patient's | AM `GetAll` | with the move: they stay the chosen patient's |
| D7 | A new payment plan with "go to" another patient: Transworld was told to suspend the guarantor of the patient gone to, not the one who was asked about | CA `PayPlanHelper` | now, with a test |
| D8 | "Show completed payment plans" went back from "Entire Family" to one patient in the list, with the family's entries still shown | CA `checkShowCompletePayPlans_Click` | now, with a test |
| D9 | The super family's list turned off again: the main window was told the head of the family while the module showed the patient, so its next command worked on somebody else | CA `checkUseSuperFam_CheckedChanged` | now, with a test |

## 5. Slow today, or read twice

46 trips for a change of patient with SPEED's changes, 92 to 120 ms by cable. Of these:

- **Twice:** the family; the payment plans' charges, for the table and for the rows; the estimates, once more after the aging.
- **For each row:** a payment plan (`PayPlans.GetOne`) to know whether it is dynamic, though the table has it; a payment for each hidden split; the name of each payer outside the family; the specialty of each member when the title bar shows it.
- **For nothing:** the plans, benefits and claims of the family again after a save that changed only a payment or an adjustment; the discount plan of a patient who has insurance.
- **Whole tables of a family where a sum is needed:** all claim procedures for the insurance figures, all charges of all payment plans.

# Part 2. The claim windows

CE is `Forms/FormClaimEdit.cs` with its parts, CS `FormClaimsSend.cs` (Insurance Claims), PB `FormClaimPayBatch.cs`, PL `FormClaimPayList.cs`, PE `FormClaimPayEdit.cs`, PT `FormClaimPayTotal.cs` (Enter Payment).

**In short.** The specification has the saves of these windows and lists of single tables, but no answer for a window. Four operations are needed: one for Edit Claim, two for Insurance Claims (what waits, and the history), and one for an insurance payment with its claims; two lists are joined ones that `listClaimPayments` and `listClaims` cannot give.

**The order of building** (2026-12-28; everything lands switched off, [15.4](../specs/api-reads.md#154-the-measure)):

| | Windows | State |
|---|---|---|
| 1 | Edit Claim with Enter Payment (Total, By Procedure, in the grid, preauthorization's estimates) | read through the API: [13](#13-edit-claim-as-built) |
| 2 | Edit Claim Procedure | read through the API: [15](#15-edit-claim-procedure-as-built) |
| | The lock of Edit Claim | through the API: [13](#13-edit-claim-as-built) |
| | Which procedure is seated; a medical claim's EOB for the dental claims | through the API: the parts `SeatProcedures` and `MedicalEob` |
| | Preview and Print, of one claim and of several | read through the API: [16](#16-a-claims-form-as-built) |
| 3 | Insurance Claims | read through the API: [18](#18-insurance-claims-as-built) |
| | Insurance payments | open |
| 4 | Deposits, then ERAs ([READS-DEPOSITS.md](READS-DEPOSITS.md)) | open |

## 6. Edit Claim: `getClaimEdit`

`GET /claims/{ClaimNum}/Edit`, permission `ClaimView`. The window is opened from more than 20 places, each of which reads the claim, the patient and the family first; all of them give the number only from now on.

### 6.1 What it carries

| | What | Today |
|---|---|---|
| Claim | the row whole, with `SeatHold` and `LegacySend` as in `getClaim`, and **its ETag, the one that `saveClaimEdit` takes**; condition codes, value codes, attachments with their kinds | the opener's `Claims.GetClaim`; `ClaimEdit.GetLoadData`; `ClaimAttachKinds` |
| Patient and family | reference, clinic, missing or hidden teeth (Canada); of the family the names that the plans' description needs | `Patients.GetFamily`; `ToothInitials.GetPatientData` whole |
| Both coverages | plan and subscription of the claim and of its second insurance: type (percentage, PPO, capitation), carrier, claim form, allowed fee schedule, blue book or not, order of the coverage, whether it is still the patient's | three reads for the whole family's plans. **A claim whose plan is gone is answered** with that fact: the program names the repair and closes |
| Rows | the claim's claim procedures, labs too, each with its procedure: code, code sent, description facts, tooth, range, surface, fee with units, state, date, date of entry, site, provider, whether it is complete | `ClaimProcs.Refresh` and `Procedures.Refresh`: all of the patient, all years |
| Rows beside them | the other claim procedures of the same procedures, of any coverage | from the same two reads. They are needed for Split, supplemental payments and what the other insurance paid |
| Totals | fee, deductible, allowed, estimate, paid, write-off, patient's portion, of what is stored | summed while the grid is drawn (CE `ClaimProcRowHelper`), for a capitation claim 0. **The service's from now on;** what is typed in the grid and not saved is added up by the program (`ClaimPayEntry`), which has no other source |
| Payments | each insurance payment on the claim: date, type, the amount **on this claim**, number, bank, note, partial or not, EOB there or not | `ClaimPayments.GetForClaim`; EOBs when the button is pressed |
| Status history | entries with their user, newest first | `ClaimTrackings.RefreshForClaim` |
| Sending | the clearinghouse the claim would go to with the clinic's overrides that concern the window (attachments allowed, kind of connection; **never its passwords**), whether it goes electronically, warnings of a send of which nobody knows; the last delivery and mailing; an ERA there or not | `Claims.GetQueueList` for one claim, in fact asked for the clearinghouse only; `Clearinghouses.OverrideFields` with the whole row; `ReadStateFromDb`, `LegacyOpenSends` and `getClaim` once more, after the window is shown |

**Order of the rows,** to be stated: by line number, so the rows without one (0, as those by total) come first; a transfer directly behind the row of its procedure, or first when it has none; a lab behind its procedure, with the same status (and for supplemental payments the same date).

**Parts, only when asked for:** `PaymentEntry` (6.3), `Narrative`, `OrthoBanding` (the claim that Ortho Payment goes to). Images to attach, perio exams and the claim form come with their own windows.

### 6.2 Old, rights, amount

- **Events by `ClaimNum`:** `claim`, `claimproc`, `claimpayment`, `claimattach`, `claimtracking`, `claimcondcodelog`, `claimvalcodelog`, `etrans`, `eobattach`, the claim's delivery, mailing, seat hold and legacy send; `procedure` by the procedures in the answer; `patplan`, `inssub` by `PatNum`; `insplan`, `carrier`, `definition`, `clearinghouse`: all.
- **While somebody types, nothing is filled again,** and the window does not say so either: the save's ETag decides and tells it, as today (`ClaimSeen`, `ClaimProcsSeen`). Delivery and seat strip are read again at once, as today: nobody types there.
- **Rights:** `ClaimSentEdit` or `PreAuthSentEdit` by the date sent, `ClaimDelete` by the date of entry, `InsPayCreate`, and `InsWriteOffEdit` by the oldest date of entry of the claim's procedures: the program needs these dates, all are in the rows. A claim of a clinic that is hidden from the user stays read-only and says so ([api-reads.md, section 7](../specs/api-reads.md#7-permission)).
- **The lock of the window** ("one person at a time") is no part: taking it writes. It stays a call of its own, sent at the same moment as the question and not after it.
- **Amount:** a claim has 1 to 30 procedures, so 5 to 40 KB, in place of all procedures and claim procedures of the patient. The budget of [1.1](../specs/api-reads.md) is not measured yet; until then 140 ms by cable and 160 ms by Wi-Fi, as Edit Appointment. It has about 18 reads today with the opener's, one after the other, so one call should be well below.
- **After each action** (Total, By Procedure, Supplemental, Split, Finalize, Resend, attachments) the window reads the claim procedures again, all of the patient's, at some 20 places in CE. In future the save's answer brings the window's new state (A13).

### 6.3 Enter Payment (By Procedure), Total, Supplemental, preauthorization's estimates, Edit Claim Procedure

- They open with the rows Edit Claim has, and **ask nothing of their own.** PT reads all of the patient's procedures again today for the fees.
- `PaymentEntry` carries what they need beyond: the blue book's rules and history for these plans and codes, valid insurance payment plans (`PayPlans.GetValidInsPayPlans`), snapshots of the estimates. It is asked for when a button of Enter Payment is pressed, or by itself in the background when the claim is sent and not received and the user may enter payments: then the button opens at once.
- **Dividing a total among the procedures** (`ClaimProcs.ApplyAsTotalPayment`) is of typed amounts, so it stays the program's. What is saved goes through `receiveClaimPayment`, which works out what follows from it.
- Edit Claim Procedure (`FormClaimProc`) has seven reads of its own when it is opened: what the other insurance paid and wrote off (from the rows beside them), the fees that apply, blue book log, insurance payment plans, orthodontic link. They come in one answer, also for a row that is not saved ([15](#15-edit-claim-procedure-as-built)).

## 7. Insurance Claims: `getClaimsToSend` and `getClaimHistory`

`GET /claims/ToSend`, permission `ClaimSend`:

- **Each claim that is waiting or probably sent** (`W`, `P`): claim, patient's name and number, date of service, carrier, clinic, provider, dental, medical or institutional, clearinghouse, electronic or paper and why, order of the coverage, codes of its procedures, custom tracking, whether it has old diagnosis codes, the warning of an open or doubtful send, last change. That is `ClaimSendQueueItem`; four reads today, and one more for the open sends.
- **Order:** date of service, last name, first name, then the claim's number (E7). All are answered; the program filters by clinic, tracking, carrier, provider and code without asking again, and counts by clinic from it.
- **Missing information is not part of it.** Checking stays an operation of its own (`validateClaims`), on opening only when the practice wants that (`ClaimsSendWindowValidatesOnLoad`). The program keeps its result by claim **and drops it when the claim's last change is another one** (E2).
- Old by `claim`, `claimproc`, `claimattach`, `etrans`, legacy sends and deliveries, `patient`, `patplan`, `insplan`, `carrier`, `procedurecode`, `clearinghouse`: all, for every clinic the user may see. When a colleague sends a claim it leaves the list by itself.
- 50 to 300 claims, up to about 100 KB. Budget as a worklist.

`GET /claims/History`, permission `ClaimSend`, `DateFrom` (the program asks for the last 7 days), `DateTo`, `Types`: one entry for each transaction with patient, carrier (or the names the payer sent), clearinghouse, time, type, state of the acknowledgement, user, note, office number, number of carriers, ERA's number. Sorted by time, oldest first; the newest 1,000, the rest by `Next`. Canada's undone transactions are left out. It is asked beside the first, not after it.

**On opening, the window fetches reports from the clearinghouses first,** and staff wait for it (CS `Load`, `FormClaimReports` by itself). That is no reading of a screen. For claims that the API sends, its workflow fetches them; for the program's own connections it stays, but behind the list and not before it.

## 8. Insurance payments

`GET /claimpayments/{ClaimPaymentNum}/Edit`, **`getClaimPaymentEdit`**, for PB and PE. Permission `InsPayCreate` or `InsPayEdit`; from Edit Claim `ClaimView`.

- The payment with its ETag, whether an EOB is there, an ERA there, its deposit (date, account, amount, batch, whether it was made by itself and may still be changed: `ClaimPayments.HasAutoDeposit`).
- **Its claims in their order,** each with date, clinic, status, carrier, patient, fee, amount on this payment; **and the sum of the amounts.** Whether the payment is complete (sum equal to the check) is worked out from it; the save checks it once more.
- **The numbers of the rows 1, 2, 3 are the service's.** Today opening the window writes them when there is a gap (E3).
- With `SecondaryClaims`, asked for when the payment is finished: the claims of the next insurance, with date and patient. The window reads each patient by itself for the message.

`GET /claims/Outstanding`, **`listOutstandingClaims`**, `CarrierName` (part of it): claims that are sent, or have an amount without a payment, or (with the preference `ClaimPaymentNoShowZeroDate`) received ones without a payment since that date. The rule is `Claims.GetOutstandingClaims`, and the warning in it is part of the rule: the date is the one of receiving, never the date of service. Order: carriers that begin with the text first, then carrier, patient. Without a carrier this is every claim that is outstanding, so newest 1,000 and `Next`; staff look for the name or the claim's number, for which the service gets two filters when there is a `Next`.

`GET /claimpayments/List`, **`listInsurancePayments`** for PL: by date of the check (10 days back), clinic and group; with EOB or not. `listClaimPayments` lacks the last. Sorted by date.

Insurance Payment Fix (Database Maintenance) has its save (`fixInsurancePayments`) and needs its list: `Claims.GetInsPayNotAttachedForFixTool`. The old window for a payment (`FormClaimPayEditOld`) is reached from no button.

## 9. For the service

| | What | Verdict |
|---|---|---|
| A13 | **`getClaimEdit`** as in 6.1, and the saves of Edit Claim name it in `x-screens`: `saveClaimEdit`, `receiveClaimPayment`, `splitClaim`, `resendClaim`, `saveClaimProc`, `createSupplementalClaimProc`, `setPendingSupplementalClaimProc`, `createClaimPaymentBatch`, `attachClaimsToClaimPayment`, `detachClaimsFromClaimPayment`, `finalizeClaimPaymentDates`, `releaseClaimSeatHold`, `waitClaimSeatHold`, the attachments', `createClaimTracking` and `createClaimsFromProcedures` (which opens it). When the Account is open behind it, it is asked for with the same save | CLOSE (API) |
| A14 | **ETag:** the claim's own (for the save) and the answer's (for "nothing changed") are two values and have to be told apart. A new status entry or a delivery must not make the save fail | CLOSE (API) |
| A15 | **`PaymentEntry`,** and `previewClaimEstimates` for a claim procedure that is not saved, with all that `FormClaimProc` reads | CLOSE (API) |
| A16 | **`getClaimsToSend`** and **`getClaimHistory`** as in 7. `sendClaims`, `markClaimsPrinted`, `undoClaimSends`, `beginLegacyClaimSend`, `finishLegacyClaimSend`, `settleLegacyClaimSend` and `deleteClaimWithProcedures` name them | CLOSE (API) |
| A17 | **A claim that was received or printed meanwhile** must be refused too. `sendClaims` refuses one that was sent (`already_sent`), but says of a received one that it keeps its status, so it would go again; `beginLegacyClaimSend` names only sent ones as well. The window reads the claims again just before a send (E1), so only a change within those seconds gets there. Settled: from Insurance Claims (`Context` `SendClaims`) both answer `409`: `claim_received` for a received one, `already_sent` for one that was sent or printed, `claim_not_waiting` for one that was held or set to unsent; they name the claims and send nothing of the batch; from Edit Claim all stays. The program says which window sends, names the claims, and keeps the others selected | CLOSE (API); the program's part: done, with tests |
| A18 | **`getClaimPaymentEdit`, `listOutstandingClaims`, `listInsurancePayments`** and the list for Insurance Payment Fix, as in 8 | CLOSE (API) |
| A19 | **Events:** `claimpayment` with the numbers of its claims and patients; `eobattach` with payment or preauthorization; `etrans` with its claim; `claimcondcodelog`, `claimvalcodelog` and `claimtracking` with the claim | CLOSE (API) |
| A20 | **Row numbers of a payment** are kept without a gap by the saves, and an answer numbers them without writing | CLOSE (API) |
| A21 | **Who may open a payment from the list** (PL): the list opens with `InsPayCreate` or `InsPayEdit`, but a double click asks for `InsPayCreate` only, also to look. Somebody who has only `InsPayEdit` sees the list and can open nothing. The owner: whoever may open the list may open a payment ([owner-questions.md](../decisions/owner-questions.md), 2026-12-27). What they may change stays as decided for finished and unfinished ones. `getClaimPaymentEdit` asks for either permission already | DECIDED |
| A22 | **Clinics:** Insurance Payments with "All", the outstanding claims, the history and Insurance Payment Fix show rows of clinics that the user may not use; Insurance Claims does not. The owner: "All" means the user's clinics and rows without a clinic, in every list ([owner-questions.md](../decisions/owner-questions.md), 2026-12-27). The program takes one function for all its lists. A payment that is opened shows all its claims, or its sum would be wrong. Insurance Payment Fix makes payments, and names the claims it left, for the claims of its list only | DECIDED |

## 10. What the program does

- One answer in place of `ClaimEdit.LoadData`; the grid's words, colours, "Not Final", descriptions (`Procedures.GetClaimDescript`), the identifier of the claim and the preselected status stay the program's.
- The window opens with its frame and fills; Save, Send and Enter Payment are grey until the answer and the lock are there.
- The openers' reads of claim, patient and family end, and the sentences for "claim deleted" and "patient gone" are said in one place.
- The incomplete procedures that stop a new claim are in the rows; the read after the window is shown ends.
- A claim's form is filled by the service and drawn by the program ([16](#16-a-claims-form-as-built)). The attachments' files: [19](#19-the-files-of-a-claims-attachments-as-built).

## 11. The program's own bugs in these windows

| | Bug | Place | Fixed |
|---|---|---|---|
| E1 | A claim that a colleague sent or received meanwhile disappeared from the selection without a word on Send E-Claims: the claims are read again, but were judged by the old list, and only the list that is read after the check dropped it. It was not sent a second time. After Validate a paper claim stayed in the list | CS `RefreshAndValidateSelections` | now, with a test: a message says it |
| E2 | The list keeps a claim's old row at every refresh, to keep the missing information: another carrier, clinic, date or tracking entered meanwhile is not shown until the claim is validated or the window opened again. The missing information stays too when it was corrected | CS `FillGrid` | with the move, with a test ([18](#18-insurance-claims-as-built)) |
| E3 | Looking at an insurance payment writes: the rows' numbers are saved when there is a gap, by opening it, without Save | PB `FillGrids` | with the move (A20) |
| E4 | The lists of qualifiers for the date of illness and the other date have each entry twice after Split, Resend, or a seat date's change, and once more each time | CE `FillForm` | now, with a test |
| E5 | Outstanding claims: a carrier typed in small letters is found, but does not come first | `Claims.GetOutstandingClaims` | now, with a test |
| E6 | After a preview in Insurance Claims the row at the same place is selected, not the same claim: when the claim was printed and left the list, it is the next one | CS `gridMain_CellDoubleClick` | now, with a test |
| E7 | Claims of one day and one name, as a patient's two for two plans, stood in no fixed order, in the list and in the file that is sent | `Claims.GetQueueList` | now, with a test |
| E8 | **A claim that a colleague printed or sent meanwhile is printed again** by Print in Insurance Claims: nothing is read again before it. While the API has the claims it refuses to record it, but the paper is out | CS `toolBarButPrint_Click` | now, with a test: the claims are read again first |

## 12. Slow today, or read twice

- Edit Claim: the whole family's plans, and all procedures and claim procedures of the patient, to show a few rows; the procedures once more after the window is shown; the claim's list row with four reads to find the clearinghouse; the claim itself up to three times (opener, delivery, seat hold).
- Insurance Claims: waits for the clearinghouses' reports; reads its list again after every preview, and all of it for one claim.
- An insurance payment: all outstanding claims again after every claim that is opened, although only one can have changed; the numbers of rows saved one by one, two calls for each step up or down; one patient by itself for each line of the message about secondary claims.

## 13. Edit Claim as built

The window's own code fills it either way (`LoadClaim`, `FillForm`, `FillGrids`): only where the rows come from is another (`FormClaimEdit.Reads.cs`; `Api/Claims/ClaimEditReads.cs` makes the program's rows of the answer, `ClaimEditScreen.cs` asks and keeps).

- **Opening:** one call. Until the claim is there everything in the window is grey and a notice says "Loading..." or why it cannot be shown; closing asks nothing.
- **A later answer** (an event, or after a save) changes the Delivery row, the warning of an open send and the seat strip, nothing that somebody may have typed over.
- **After a save or a dialog** the claim, its rows, its payments and its history come with one answer: the one that the save brought with it, while this program has written nothing since (a print or a send does), else one call. Around a save the program looks at the claim several times (`ClaimSeen`, `ClaimProcsSeen`): it asks once before and at most once after.
- **When reading again fails,** what is shown stays and a message says so. No answer never means "deleted".
- **Another coverage chosen for "other coverage"** is named from the choice, carrier and subscriber, until the claim is saved; before, the whole patient's plans were read for that text. The words can differ a little (the subscriber's last name first).
- **"(other fam):" before a plan** that the family doesn't have, as from the database: the answer has the claim's plan in any case, so the window looks whether the subscriber is a member or the patient is covered by it (`InsPlans.IsOfFamily`; in Edit Claim Procedure too, when it is opened from there). Edit Procedure and an ERA's payment have all plans of the family, so there the words stand as before. `FALLBACK` until the answers say it (`IsOfFamily`, as `getPayPlanEdit` does): a plan of another family's subscriber that covers only a brother or sister of the patient gets the words here, and doesn't from the database.
- **A row whose procedure was deleted:** the answer has that procedure, the program's list of a patient's procedures never had. The window shows such a row without a tooth and with a procedure fee of 0.00, as from the database; the patient's responsibility, the warning of a payment above the fee and the right to a write-off go by that too (`ClaimEditData.ListProcsDeleted`).
- **What it reads in place of the whole patient:** the procedures of the claim with their labs, the rows of these procedures, the coverages that the patient has or the claim names. Enter Payment and the preauthorization's estimates get them from the window and ask nothing of their own, but for the insurance payment plans (`PaymentEntry`).

- **One person at a time** (`FormClaimEdit.LockReads.cs`): the claim is taken when the window has filled itself (`takeClaimEditLock`), kept as often as the answer says and given back when the window closes, also when it closes before the answer. A window that only shows the claim (no right to a sent one, another or a hidden clinic) doesn't take it, as from the database, and one that is refused it (403) shows the claim only, without a message. Nobody waits for it; without an answer the claim is edited without a hold, as before without the table. Whoever waits hears by the event that the claim is free, and asks from time to time as well; it is never taken without the person. The holds of both ways are the same rows, so computers with and without this see each other.

**How long it takes to open,** without the network: measured with `ClaimEditReadTests.Measure_Opening` (`OPMS_CLAIMEDIT_MEASURE` names the file for the times, `OPMS_CLAIMEDIT_ROUNDS` how often), which opens the window over the stand-in and stops the time of each stage. Milliseconds, debug build, 31 openings, before and after one directly after the other, with three other test programs on the same computer; the stages are those of the fastest openings:

| Through the API | Constructor | Shown | Filled | Drawn | All, fastest | All, median |
|---|---|---|---|---|---|---|
| Claim, before | 50 | 119 | 92 | 34 | 294 | 377 |
| Claim, after | 53 | 115 | 68 | 31 | 266 | 320 |
| Preauthorization, before | 49 | 125 | 94 | 30 | 297 | 417 |
| Preauthorization, after | 49 | 108 | 63 | 26 | 246 | 314 |

From the database it is as it was (about 190 to 250). What was changed:

- **Everything was disabled when the window opened and enabled when the claim was there, one control after the other on the screen,** and each drew itself anew both times. They are disabled before they have handles, and enabled and filled while the window isn't drawn (`DrawPause`), which draws it once.
- **`listClearinghouses` is not asked for any more:** what the clinic's own row says about attachments comes with the claim (`Sending`). The window waited for it at each opening; it is not in the times above.

What was tried and left out: moving the controls of every window into `PanelClient` before they have handles (`FormODBase`) saves 12 to 15 ms of a claim through the API, 5%, and nothing from the database. A tab control makes its handle while `InitializeComponent` runs (`TabControl.LayoutTabs`, to measure the tabs' texts), and with it each control that is added to it afterwards; without that the constructor takes about 40 ms less, but the controls on its pages load when the window opens and not before: a grid there would begin to take the window's keys while the mouse is over it, and a date that a window's constructor gives a date picker there would be lost.

**Before it is switched on:**

1. `AttachedImages` and `AttachedModels` must be in the answer's claim. They are numbers of the paper form of 2006 that `saveClaimEdit` takes. An answer without them is refused as a broken one, so the window does not open; so a missing number is never shown, or saved, as 0 (`ClaimEditReadTests.AFieldIsMissing_...`).
2. The openers give the number only (6); today they read the claim first, so a claim costs two calls.
3. Which claims go where before Send, Resend and Preview (`Claims.GetQueueList` of claims that are named) is `getClaimsToSend` with `ClaimNums`. The blue book's rows of the claim are brought up to date by the API with every save and delete of the claim and its rows, so the windows do nothing for them when they are closed (`InsBlueBooks.SynchForClaimNums` stays for claims that are read from the database). The payments with a scanned EOB, whether an ERA was matched with the claim, the primary's payments for Attach Images and what else is credited to a procedure when a payment is entered come through the API; when a payment can't be checked it is not taken, which is said, and what was typed stays.

**The Delivery row** says as today whether a claim went through the API and what became of it: `Delivery` with `DeliveryState` (`NotThroughApi`, `Known`, `NotFound`, `Unknown`). What is missing or unknown there never keeps the claim from being shown.

## 14. Built: the Account

Switched off: `ApiRouting.IsReadInThisBuild(ApiArea.Ledger)` is false in the program, and nothing below is used by it yet.

| Piece | What | Tests |
|---|---|---|
| 1. Question, answer, rows | `Api/Account/`: `AccountModuleQuestion`, `AccountModuleData` (the tables "account", "patient", "payplan" and "misc", the family with the figures of now, notes, repeating charges, older pages), `AccountEntryWords`, `AccountModuleTables` | `AccountModuleCompareTests`: an account with every kind of row, both ways, column by column; also run against `AccountModules` as it was before the words were taken out |
| 2. The other parts | `AccountModuleData.Parts`: the communication log, the insurance rows, unearned money shown and hidden, orthodontics, super family, fields, pop-ups, the service date view; a part that was asked for and is missing refuses the answer; a member's age and specialty are the answer's | `AccountModulePartsTests`: the log with every kind of row, and the service date view both ways, against what the program reads from the database |
| 3. The open account | `AccountModuleScreen` over `ApiScreen`: one call for a patient, none for the same again, the save's answer brings the account; a long account draws its newest entries at once and reads the older pages after that, which are put before them only when they are of the same state (`ApiScreenRefresh.IsSameState`), else the account is read from the start; `Openpms-Background` says `reread` when a person asks for the same once more (`ApiCall.IsReread`) | `AccountModuleScreenTests`, without a database: the calls of each step, pages with a change between them, pages that do not come, another patient or user meanwhile |
| 4. The module | `ControlAccount.Reads.cs`, and branches in `ControlAccount.cs`, `ControlAccount.ServiceDateView.cs` and the main window: asks in the background and draws what comes; while an account is on its way no command has the one before; the pop-ups come with it; every save of the module brings the account with its answer (`SavesOfAccount`); a window that shows or changes the patient gets the whole patient (`GetPatientWhole`). `GridPlace`: the selected rows and the place in a list stay when a change arrives | `AccountModuleWindowTests`, with a scratch database: every list, box and button the same both ways for a patient, a child, the entire family and a long account; no question to the database; waiting, no answer, deleted, archived; a change that arrives while somebody types, selects or has a dialog open; older entries |

Where the two ways differ on purpose:

- The guarantor's ages, total and estimate, and each member's balance are the answer's, not those stored last.
- `MobileAppDeviceNum` of a payment plan is not in the answer; nothing shows it.
- The columns that only sort (`dateTimeSort`) are not filled: the answer is sorted.
- A long account shows its newest entries at once, with "(older entries are being loaded)" in the list's title. What means the whole account when no row is selected (New Claim) waits for the older ones and then goes on by itself; an old claim opened from another window is selected once it is there.
- Somebody chosen in the module's own list is loaded first and then told to the main window, as a row of that list is not a whole patient.
- What changes elsewhere arrives by itself and leaves a typed note, the selected rows and the place in the list as they are. While a dialog is open over the module nothing is drawn, so its command goes on with the rows it began with.
- A refresh of what is shown costs no call when nothing changed; the Refresh buttons always ask. While an area whose saves the account shows is still saved past the API on this computer (`AccountModuleReads.IsSavedPastApi`), each refresh asks.
- The insurance history that the procedure's window works with is read when that window opens, not with every account.

**What a click in the module needs besides:**

- **Limited Statement, custom,** lets somebody choose from the entries of the family or the super family: `getAccountModule` for each family, with all its pages (`AccountModuleReads.ReadEntriesForStatement`), shown with last names and with the notes that the practice's statements have. The window with it takes the guarantors' names from there.
- **Whether a procedure belongs to an ortho case** (Add Adjustment, Sales Tax) is in the module's answer for the patient. For somebody else in the family, and in a practice without orthodontics, `getAccountCharges` of that patient says it, one call at the click.
- **Edit Payment Plan Charge** of a dynamic plan reads the plan with `getPayPlanEdit`.
- **Still read from the database:** for Print Statement, since when the balance is not 0 (`Statements.GenerateStatement`, where the practice's statements begin there); before attachments are added at DentalXChange, what a claim lacks (`Claims.GetQueueList`, `Eclaims.GetMissingData`); the fee of a quick procedure (`Procedures.GetProcFee`).

## 15. Edit Claim Procedure as built

`FormClaimProc.Reads.cs`; `Api/Claims/ClaimProcEditReads.cs`. The row itself is the opener's, who may have changed it already; the answer is what is shown beside it.

- **Opening:** two questions at once, `getClaimProcEditData` (for a row that is not stored yet `getNewClaimProcEditData`) and `previewClaimEstimates`: the program always worked the estimate out again when the window opened. A row by total has no estimate, so it asks one. Several opened one after another cost two each; the window asks the database nothing.
- **While somebody types,** leaving a field asks `previewClaimEstimates` with `OnlyRow` in the background: one procedure with its one row, the status as typed. Nobody waits; the newest question counts, and the answer changes only what is estimated, never a field that is typed in.
- **Save waits for the estimate** of what was typed. If it cannot be had, a message says so, nothing is saved and the window stays open.
- **History:** from Edit Procedure the benefits that were used count, from a claim or a payment they do not, as before.
- **Written by the API with the row:** the blue book's log, and the blue book's rows of the claim.
- **When too much is credited to a procedure** is asked once: a row that Enter Payment saves is judged there, not when Edit Claim Procedure is closed as well.
- A row by total and the row of a lab procedure (Canada) are not estimated here, as before.

## 16. A claim's form as built

`FormClaimPrint.Reads.cs`; `Api/Claims/ClaimFormFills.cs`. `fillClaimForms` answers the claim's form with the place and size of its items and, page by page, the text of each; the program draws it with the code that it always had, the amounts at the right as before. No picture of the form comes from the service, so a computer's printer and offsets work as today.

- **One claim** (Edit Claim, Insurance Claims, a Canadian claim that has to be mailed): one question. The preview opens at once with "Loading...", and Print is grey until the form is there. What is printed from the preview is what it shows.
- **Several claims** (Print in Insurance Claims and in the question for the next insurance): one question for all, before the first is printed. An answer that would be too large is asked for in halves.
- **What cannot be filled** is said for the claim, and nothing is printed: the claim or its patient does not exist any more, or there is no claim form.
- **The security log:** `logClaimFormOutput` enters the preview and the print. When that fails the paper is out, so the claim is marked all the same and the failure stands in the program's log.
- **Deviation:** the pictures of a form are drawn first, as on the paper that the service mails. The program draws the items in their order, so a picture that somebody put after a text covers it.

**The trial** ([READS-G10](READS-G10.md)) compares every text of the form with what the program fills in, claim by claim, once the service has the operation.

**Before it is switched on:** the pictures are still read from the A to Z folder (`getPracticeFile` has them), and a blank form from the list that the program holds. The file for the program's own connections (Renaissance) is filled by the program as before.

## 17. The files of the program's own connections, recorded

[CLAIM-GOLDEN](CLAIM-GOLDEN.md) has them: X12 5010, Renaissance and the Dutch format, each beside what it was made of, and the faults that were corrected. X12 4010 is no longer written (`Eclaims/ClaimFormat4010.cs`).

## 18. Insurance Claims as built

The window's own code fills both grids either way (`FormClaimsSend.Reads.cs`; `Api/Claims/ClaimsToSendReads.cs` makes the program's rows of the answers).

- **Opening:** one call for each list, side by side. The window is there at once; each grid says "Loading..." or why its list cannot be shown. The reports of the program's own connections are fetched when the list is there, not before it, and so are the checks for a practice that wants them on opening.
- **Both lists follow the events:** a claim that a colleague sends leaves the list, and the open sends of the program's own connections show with it. The rows selected and the place stay (`GridPlace`). While a message or another window is open over this one, nothing is drawn: a send that goes through the rows finds them where they were. It is drawn when that window is closed.
- **Before Send, Print, Validate and Labels** the claims are read once more and waited for. When they cannot be read, nothing is sent or printed, and the selection stays.
- **What the checks found** is kept for a claim as long as nobody changed it (E2). A changed claim shows "(validated when sending)" again, with its new carrier, date or tracking.
- **The history** has the newest 1,000 transactions of the days asked; **Show Older**, beside the dates, is there only while there are more. After Undo or a change of a transaction the place stays; a claim just sent is selected as soon as the history has it.

What staff will see differently once it is switched on: the lists come a moment after the window; they change by themselves; Show Older; one message for claims that left the list, whether they were sent, received, held or deleted; and the history has the transactions of the clinics that the user may use, and of no clinic, where today it has those of all.

**The clinics of both lists** (owner, 2026-12-27): "All" is the clinics that the user may use, and what has no clinic is everybody's. The trial compares both lists for a user limited to clinics with the direct answer cut to that.

The labels are printed for the insurance companies that the list has (`CarrierNum`); a claim whose plan or insurance company is gone gets none.

Still read from the database: what follows.

**The program's own connections** (Legacy Open Dental claims on). The API has the one maker of the claims' files and checks the claims for it (owner, 2026-12-28), with the feature `ClaimsLegacyFiles`. The program then
reads no claim to check it or to write its file ([legacy-claims-sending.md](../specs/legacy-claims-sending.md)). Built and switched off; an API without the feature gets the program's own road: read, check and write, as today.

| Step | With the feature | Where |
|---|---|---|
| The checks of Insurance Claims | one `validateClaims` for the selection | `FormClaimsSend.ValidateClaimsRouted` |
| The check of one claim, in every other window (Edit Claim, the Account, the Treatment Plan module, predeterminations) | `validateClaims`; a provider's term date holds no claim there, as today, for a claim may be sent again after its provider left | `ClaimsSendRouted.CheckOne`, from `Eclaims.GetMissingData`; the claims that an answered question sends in one call, `CheckAll` |
| EDS's validation window | its rows are the findings of `validateClaims`: those of EDS's own rules (kind `Connection`) with their place and what to do, all others as one row "Claim data". Only the check that repeats EDS's last answer about a narrative stays the program's, since this computer alone knows that answer. A sign-in that is not known here counts as there | `EdsClaimValidation.ValidateLocal`, `ClaimSendQueueItem.ListFindings` |
| The batch | `beginLegacyClaimSend` with `WithFiles` answers the number and the finished files; a format that the API does not make, or a claim that lacks something, is refused in its words | `LegacySender`, `LegacyClaimFiles` |
| Saving and uploading | the program's: folder, names, a connection that takes no line ends, the upload. An answer without the files of every claim of the batch is not sent | `Eclaims.MakeFile` |
| ClaimConnect's validation of a claim | `beginLegacyRequest` with `WithFiles` | `ClaimConnect.ValidateClaim` |

The files are in no log and not in the note that this computer keeps of a send. The recorded files of [CLAIM-GOLDEN](CLAIM-GOLDEN.md) are what the API's are compared with.

**The warnings about attachments** of a batch through the connection to the OpenPMS API (what the payer requires for a code, attachments set to By Mail for a payer that takes them electronically) are made of the claims as Edit Claim
reads them (`getClaimEdit`): one call for each claim that passed the checks, four at once. When they cannot be read, there is no warning, as when the payers cannot be read.

What stays the program's to ask: whether to send without the ICD-9 codes, TesiaLink not started, Use Claim Export Path off, and the online checks of XConnect and EDS. EDS is asked only while this program sends the claims (Legacy Open Dental claims): the ones that the API sends don't go through its connection (`EdsValidationL.IsEds`). **Still read from the database:** the program's own note of sends whose end is not known from before the API kept the claims.

The window does not use the lists of [READS-APPT](READS-APPT.md) that only say that something changed: today it already fills itself when an open send is settled, and what it does with claims goes by the claim and reads them again first.

## 19. The files of a claim's attachments, as built

`Api/Claims/ClaimAttachStore.cs` gives the API a file (`uploadClaimAttach`) and gets one (`getClaimAttachFile`, `getEobFile`); `Api/Claims/ClaimAttachPictureReads.cs` has the images to choose from; the windows use both through
`ClaimAttachL`. Off in this build, where the attachments folder and the images folder are used as before. The files follow the claims' reading, the images to choose from follow the images'.

- **A new attachment** is given to the API at once, before the claim is saved, and the claim gets the name that the API answers: Attach Images (images, a DICOM file's 8-bit copy, a text as a PDF, pages as pictures, the first
  insurance's EOB pages), the perio chart, the narrative, a medical EOB. When the claim is not saved, the API takes the file away after some days; in the folder it stays for ever.
- **Until the claim is saved** the window opens and exports a new file from its own memory: no claim names it yet. A claim's attachments have new numbers after each save, so one that is not found under its number is looked for by its stored name.
- **Attach Images** reads its list for this claim (`getImagesToChoose` with `Claim`): the permission to see the claim is enough, no right to the Images module is needed. It shows "Loading..." or why there is no list. An image is
  read whole when it is previewed or attached, with its crop, rotation, brightness and filters, as the Images module shows it.
- **Open, Export, and the attachments of a Canadian claim** read the file into the program's temporary folder. What was sent to a clearinghouse and kept with the patient's images is found there by its name.

- **Select Image, for DentalXChange** (`FormImagePickerDXC`): the same list for this claim, with the mounts, and the picture of what is chosen; both are read behind a notice, as in the image picker of the e-mails and sheets
  (`ImagePickerReads` serves both windows). What is sent is read again when it is sent: a picture with its crop and drawings, a DICOM X-ray as its 8-bit copy, a PDF as it is, a mount; a mount with an X-ray that cannot be read is
  not sent, as before. One call for the image and one for each file that this computer does not have yet.
- **A DICOM file that is chosen from a folder or pasted** gets the crop and brightness of the patient's document of that name. Until now it had to lie in the patient's folder; the program does not see that folder any more, and the
  stored names have a number of their own.
- **An import into the patient's images** does not look for the patient's folder any more: the API keeps the files. The EDS attachment window takes the patient from Edit Claim, which opens it.

What staff will see differently once it is switched on: "Storing the file..." and "Reading the file..." for a moment; Attach Images works on a computer that cannot reach the images folder, and where images are kept in the database.

Still read from the database: which insurance payments of the first claim have EOB scans (`PrimaryEobs.GetPayments`), and the attachments that procedures carry onto a new claim while the claims area is the database's.

## 20. A transaction, as built

`Api/Claims/EtransEditReads.cs` reads one transaction with its acknowledgement, both messages, what names the claim, and whether a report holds ERAs that are not listed: one call, `getEtransEdit`. It is the same for every window that a
history opens: Edit Transaction (`FormEtransEdit`), the claim status response (`FormEtrans277Edit`), and the benefit requests with their own piece. Each window opens with "Loading..." and says when the transaction is gone, or why it
cannot be read, and closes.

- **The messages** come as the user may see them: the window shows them so and looks nobody up (`MessageShown`, `isAsItCame`), and prints them whole, as before. The text for a print is read for it, at the click on Print (`EtransEditReads.ReadForPrint`; an ERA's Raw Message by `EraReads.ReadMessageText`): the API enters the print in the Audit Trail before it answers, so the program writes no line of its own, and without the answer nothing is printed, which is said.
- **A note** is saved only when it was changed, with the version it was read with. When somebody else saved it meanwhile, that is said and nothing is written over; until now the last one to save won.
- **History in Edit Claim** finds the newest time the claim was sent or printed (`listEtrans` of the claim) and opens it.

## Not read

The service's code. What the windows opened from the Account read (payments, payment plans, statements, adjustments): each comes with its own piece. Printing of statements and claims, EDI files, ERAs' windows, the clearinghouses' reports. Plug-ins.
