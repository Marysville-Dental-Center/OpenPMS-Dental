# READS-DEPOSITS: deposits and ERAs, what an answer must carry

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Before the windows for deposits and for electronic remittance advice (ERA, X12 835) read through [the OpenPMS API](../specs/api-reads.md#154-the-measure): what they read today, what one answer has to bring in its place, and what is missing in the specification.
Nothing is switched on. The windows for deposits are built ([READS-INSPAY](READS-INSPAY.md)), and those for ERAs ([section 10](#10-the-era-windows-as-built)).

**Compared:** the program at `e5c67076f` with OpenPMS-Dental-API's specification of 2026-12-27. By reading only: the service's code was not read, and nothing was run or measured. How the ERA windows save through the API is in [claims-move-program.md](../specs/claims-move-program.md); what they do is in [B-ERA.md](B-ERA.md) and [M2-ERA.md](M2-ERA.md). Insurance payments and their windows have their own paper, READS-RD6, and are not repeated here.

FDS is `Forms/FormDeposits.cs`, FDE `Forms/FormDepositEdit.cs`, D `Data Interface/Deposits.cs`, CP `Data Interface/ClaimPayments.cs`, FES `Forms/FormEtrans835s.cs`, FEE `Forms/FormEtrans835Edit.cs`, FCP `Forms/FormEtrans835ClaimPay.cs`, FCS `Forms/FormEtrans835ClaimSelect.cs`, FAP `Forms/FormRpEraAutoProcessed.cs`, EL `Logic/EtransL.cs`, X `X12/X835.cs`.

**In short, as compared** ([what is published since](#published-since)). Deposits need two answers more (the list, a new deposit), and `getDepositWhole` needs the facts that its window shows.
ERAs are further away: today the program reads the payer's message and works out everything itself, on each computer. **From now on the service reads the message and answers what is in it, with the claims it matched.** That is one answer for the window, one for the list, one for the report, and more facts in `previewEraClaim`.
Two things a window writes while it only reads end with it: the ERA summaries that the list makes, and the status that the window writes when it closes.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (main at `fc134d6`, 2026-12-27), compared with them; where the two differ, this section holds.

**Deposits**

| | In the specification | What the program takes from it, or does |
|---|---|---|
| The list | `getDepositList`, `GET /deposits/List`: `ClinicNums`, `Unattached`, `ItemsBefore`; the clinics of all payments and `TransactionNum` in each row. The newest 1,000, counted back by whole days, **oldest first** | shows them as they come; asks with `ItemsNext` when somebody scrolls up |
| Rights | `DepositSlips`; with `Unattached` the accounting window's right is enough (P3) | |
| One deposit | `getDepositWhole`: every payment with what the window and the slip show, the patients in `People`, `AccountingDate`, `AccountingAmt`, `IsDraft`, `DeleteRefusal` | reads nothing more for the window, the slip, the PDF and the e-mail |
| A new one | `getNewDepositEdit`, `GET /deposits/NewEdit`: `DateFrom`, `ClinicNum`, `PayTypes`, `InsPayTypes`; the bank account with it | sends the types that are chosen. Left out they mean every type, so with none chosen it asks nothing and shows nothing |
| P4 | `deposit.updated` is sent also when a payment on it or its accounting transaction changes, so the list follows `deposit.*` alone | |
| P5, decided (owner, [2026-12-27](../decisions/owner-questions.md#privacy-on-screens-clinics-blockouts-forms-and-lists-2026-12-27-second-round)) | "All" is the clinics that the user may use and payments without a clinic | |
| P6 | `saveDeposit` names all three, `deleteDeposit` the list and the new one | |

**ERAs**

| | In the specification | What the program takes from it, or does |
|---|---|---|
| The list | `getEraList`, `GET /etrans835s/List`: the parameters of section 5, named `CarrierName` and `TransRefNum`; `ItemsBefore`; **oldest first** | shows it so, with its end in sight, as the lists of deposits and insurance payments |
| R2, decided (the same day) | without `ClinicNums` the ERAs of the clinics that the user may use, those of none, and those without a matched claim. The report without `ClinicNums` answers all ERAs | sends the user's clinics for the report where it is to show only these |
| R3, R6 | summaries are made by the service, and the status is right without the window | no `addMissingEraSummaries`, no status at closing |
| R4 | a received ERA is `etrans.created` and `etrans835.created`; every change in it is `etrans.updated` and `etrans835.updated` | |
| One ERA | `getEraEdit`, `GET /etranss/{EtransNum}/Era`: `Message`, `Choices` when the message has several payments, the match of each claim (`MatchKind`: `None`, `Found`, `Attached`, `Detached`), `IsEntered`, `CarcHolds`, `SplitWith`, `DoNamesDiffer`, and why it can't be deleted, posted automatically or in a batch. `Parts=Sums` for the report. What could not be read is named in `NotRead` | |
| By hand | `getEraClaimChoices`, `GET /etranss/{EtransNum}/ClaimChoices`. "Same fee" is equal to the cent | |
| Of a claim | `getErasOfClaims`, `POST /etranss/OfClaims`, for up to 1,000 claims | |
| The report | `getEraAutoProcessedReport`, `GET /etrans835s/AutoProcessed` | |
| The payment | `previewEraClaim` has the facts of section 7. It writes nothing, but asks its questions as 409 and takes a key like a save, so it is not marked as a read (R8) | |
| R9 | `Opened=true` writes the line that the window was opened; `updateEtransNote` with `EraWindowClosed` the line that it was closed, with or without a changed note | sends `Opened` when the window opens, never when it refreshes |

**Rights of an ERA.** Its window is opened from several places, each with a right of its own, so any of these shows it: `ClaimView`, `InsPayCreate`, `ClaimSend`, `Reports`. A deposit can be read from the insurance payment that is on it. Both are agreed; the specification names `ClaimView` and `DepositSlips` alone so far.

**Still missing, asked for:**

- In `getEraEdit`: beside a procedure of the payer our own (code, tooth, surface, date), and that it is gone; the likely claim also for one that was detached.
- In `previewEraClaim`, for each row: our own fee, the date of a write-off, and the adjustments and other write-offs that count against the fee.
- `getClaimProcEditData` for a row that is not saved yet (READS-RD6, A15).
- In `getNewDepositEdit` the payments of a draft that the window reopens; in the list, that a deposit is a draft.
- A part of `getEraEdit` for the printed explanation of benefits.

# Part 1. Deposits

## 1. The list: `getDepositList`

`GET /deposits/List`, permission `DepositSlips`. Parameters: `ClinicNums`, `Unattached`, `Next`.

**Each deposit:** its row (date, amount, bank account text, batch, memo), whether it is attached to an accounting transaction, and the clinics of its payments, each once. The program writes the abbreviation, "(None)" or "(3)" from them.

**Which:** with clinics on, the deposits with a payment of one of the clinics asked for, plus those that have no payment at all (P2). Left out, `ClinicNums` means all of the user's clinics and the payments without a clinic. The clinics named in a row are all the deposit has, not only those asked for.

**Order and how much:** the newest 1,000 by date and then `DepositNum`, older ones by day. The window shows the newest at the bottom, and loads older ones when somebody scrolls up. Today all deposits ever made are read, with clinics on by going through all payments and all insurance payments, at each opening and after each window closed over it. The service starts from the deposits of the page and asks for their payments by `DepositNum`, which both tables have an index for; it does not start from the payments.

**The accounting window** (Attach in Edit Transaction) opens the same list with `Unattached`. It asks for no deposit permission today, only for the accounting window's own. The answer allows a user with that right when `Unattached` is asked for (P3).

**What makes it old:** `deposit.*`; `payment.*` and `claimpayment.*` only where `DepositNum` or the clinic changed; the accounting transaction's events for the unattached ones. So these events have to say it (P4).

## 2. One deposit: `getDepositWhole`

The operation is there and holds the deposit together for the save: one `ETag` over the slip, its payments and its accounting transaction, and `DeleteRefusal`. When compared, it had of each payment the key and the amount only. The window needs:

| | What | Today |
|---|---|---|
| Patient payments | date, patient's name, type, check number, bank and branch, amount, clinic | `Payments.GetForDeposit`, `Patients.GetMultPats` |
| Insurance payments | date, carrier as written on the payment, type, check number, bank and branch, amount, clinic | CP `GetForDeposit` |
| Accounting | date and amount of the entry beside the account | `Transactions.GetAttachedToDeposit`, `JournalEntries.GetForTrans` |
| QuickBooks | whether it has been sent there | the settings in memory |

Order: patient payments by date and key, then insurance payments by date and key, as today. **All** payments of the deposit are in it, also those whose type has since been set to "not on the deposit slip" (P1): they were in the amount when it was made. Payment types are definitions in memory.

**The slip on paper, as PDF and by e-mail** reads the deposit, the payments and then each patient alone once more (`SheetFiller.FillFieldsForDepositSlip`). With the facts above it reads nothing. A slip printed before it is saved is saved as a draft first, as today; the save answers the deposit whole.

`getDeposit` stays for the windows that show only the date and amount of a payment's deposit.

**Rights:** `DepositSlips` by the deposit's date. Without it for that date the window still shows the deposit, and Save and Delete are off: that is the program's, from the rights in memory, and the service checks it again when saving.

## 3. A new deposit: `getNewDepositEdit`

`GET /deposits/NewEdit`, permission `DepositSlips`, `DateFrom` (the window proposes `DateDepositsStarted`), `ClinicNum` (left out: all), `PayTypes`, `InsPayTypes`.

**What may go on the slip:** payments without a deposit, dated `DateFrom` or later, of the types chosen. A type whose definition says "not on the deposit slip" is not offered. Insurance payments also not when they are partial or 0.00. Each with the facts of section 2, in the same order. All of them come: no page, as the window marks all of them and adds them up. The bank account text of the practice, or of the clinic, comes with it.

"All" means every clinic today, also those that the user is not assigned to, and it is the only way to see payments without a clinic. By the rule for lists it means all of the user's clinics and the payments without a clinic (P5).

**What makes it old:** while the window is open, a payment somebody else enters or puts on another deposit. The window has marks that somebody set, so it is not refilled: it says "changed since", and Refresh asks again and keeps the marks of rows that are still there. `saveDeposit` refuses already what is taken or changed meanwhile (`already_deposited`, `payments_changed`), so the program's own two checks before saving end.

# Part 2. ERAs

## 4. Who reads the message

Today the text of an ERA goes to the computer, which parses it (X), looks for the claims, and computes each status. Three windows and a report do so, and the service does it once more for its own work (`autoProcessEra`, `finalizeEraPayment`, `previewEraClaim`). Two readers of one message must never differ. So:

- **the service reads it, and its answers have what is in it, by name.** The program shows, prints and asks;
- the raw text comes only for the window that shows it (`getEtransMessageText`, as today);
- before that, the service's reading and X are held side by side on synthetic messages and on every stored one of the trial: each field, match, status and "not entered yet" hint (R1).

`EraReading` in [tests/BERATests](../../tests/BERATests/EraReading.cs) writes down everything that X reads of a message, and what it steps over. `EraReadingTests` does so for each `*.835` file of the folder in `OPMS_ERA_READING_FOLDER` and compares it with the `.json` file beside it; with `OPMS_WRITE_ERA_READING=1` it writes these files anew. Without the folder the tests are skipped. Only synthetic messages belong in it.

## 5. The list: `getEraList`

`GET /etrans835s/List`. The button in Manage needs `InsPayCreate`, so that is its permission.

| Parameter | Today |
|---|---|
| `DateFrom`, `DateTo` | the window proposes the last seven days |
| `Status` | several; where the practice does not show statuses: finalized ones or not. "Finalized" brings the two detached kinds with it |
| `Carrier`, `CheckTrace` | contained in the payer's name, in the number |
| `AmountFrom`, `AmountTo`, `ControlId` | |
| `ClinicNums` | |
| `AutomatableOnly` | only carriers that the practice lets post automatically |
| `Next` | |

The carrier's name and the check number are not a patient's data and may stand in the address. A date range is always there, so the search inside it is allowed.

**Each ERA:** its summary row (payer, patient's name or how many, status, date, amount, payment method, check number, control ID), the note, and the clinics of the claims matched with it. The program writes "Unassigned" and "(Multiple)".

**Order:** by date and then key, newest first, 1,000 and `Next`. Today it has no order of its own; the grid can be sorted by its columns.

**Clinics (R2).** Today a clinic is only looked at when one is chosen and the practice shows statuses and clinics. With "All" everything comes: ERAs without any matched claim, and those of clinics the user is not assigned to. Recommended: all of the user's clinics, plus ERAs in which no claim is matched yet, as somebody has to match them.

**Reading writes nothing (R3).** Before each fill the program has the missing summaries made (`addMissingEraSummaries`). An ERA that the service imports has its summary from then on; those without one are ERAs that the program brought in. The service makes these once, by itself, and the call before the list ends.

**What makes it old:** `etrans.*` for ERAs, `etrans835.updated`, `etrans835attach.*`. The first of these lacks "created for a received ERA" (R4). The window is filled when it is opened only where the practice wants that (`EraRefreshOnLoad`); that stays, and an answer kept from before is shown then.

## 6. One ERA: `getEraEdit`

`GET /etranss/{EtransNum}/Era`, with any of the rights that [the window can be opened with](#published-since): it is also opened from Edit Claim, Batch Insurance, the history in Send Claims and the report of section 9. `TransactionSet` when an old message has several and the record does not say which; without it the answer is then the list to choose from (payer, payee, amount, number, claims of each), which is the window Select EOB today.

### 6.1 Always in it

| | What |
|---|---|
| Header | payer with number, address and contact; payee with kind and number; handling, payment method, amount with its sign, last digits of the account, effective date, check or trace number; the note; the record's `ETag` |
| Claims, in the order of the message | everything the claims grid and both windows of details show: patient and subscriber as the payer wrote them, payer's claim number, control number of ours, dates of service, status code, fee, paid, patient's share, allowed, deductible, adjustments with group, reason, remark and amount, the procedures with the same. As in the message, and for a code its description |
| The match of each | the claim that is attached, or that the payer means and is not attached yet, or detached. With `ClaimNum`, `PatNum`, the patient's name as we have it, clinic, claim type and status, and whether it is a split one with its siblings |
| Its state | entered, detached or open, and "may have been entered already" with the reason; supplemental or not; the practice's rule by reason code that would hold it (`EraCarcRules`) |
| Adjustments of the provider | NPI, period, reason with description, reference, amount |
| Figures | sums of the claims, status of the ERA, whether it may be deleted and if not why, whether Auto Process and Batch may be used and if not why |

The dates, codes and amounts are facts; "X", "N/A" and the messages are the program's.

**The names differ** when the payer's patient is not the claim's (`EL`, the question before a claim is opened): the answer says that they do, as the service compares them already, and the program asks.

### 6.2 Matching

Opening the window looks for a claim for each entry without one: by our control number, then by dates, fee, names and subscriber, over the claims of the message's dates (`Claims.GetClaimFromX12`). It is a guess that is not stored until somebody works with it. The answer says for each claim which it is: attached or found. Looking is part of the answer and must keep its cost: one question for all entries together, on indexed columns, never one for each (R5).

### 6.3 Before and after a save

`attachEraClaim`, `detachEraClaim`, `receiveEraClaim`, `splitEraClaim`, `autoProcessEra`, `finalizeEraPayment`, `updateEtransNote` and `deleteEra` name this screen and get it back, or the part of it that changed. Today each is followed by reading all matches of all claims and all claim procedures again (`RefreshAttachesAndClaimProcsFromDb`).

**Closing the window (R6).** It writes each time, even after a look only: the acknowledgement code, the summary and a line in the audit trail. The status is a figure of the service: it is made new with each save that changes it, in whatever window. Then closing writes only a note that was changed, and the line in the audit trail that the window was closed goes with the read, as other windows' reads that are recorded.

**What makes it old:** `etrans.updated`, `etrans835attach.*` for this ERA; `claim.*`, `claimproc.*` and `claimpayment.*` for the claims it names. `Covers` names the ERA and its claims.

### 6.4 ERAs of a claim

From Edit Claim (View ERA) and Batch Insurance: `listEtrans835Attaches` by `ClaimNums`, then the records. Without a match the program searches the texts of all ERAs since the date of service for the control number (`Etranss.GetErasOneClaim`). That reads every message from end to end. So one question, `getErasOfClaims` with `ClaimNums` (by POST with `x-reads-only`, as they can be many), permission `ClaimView`: the matched ones, else those that name the claim, each with payer, date, note. For the second the service keeps which control numbers an ERA names when it imports it (R7).

## 7. The payment window: `previewEraClaim`

It has the rows with their amounts already. The window reads beside them, in eight questions: the claim procedures as stored, all procedures of the patient, plans, subscriptions and coverages of the family, and the names of the procedures. The answer has to add:

| | Why |
|---|---|
| per row: `ETag`, date, provider, code, tooth or area, description, claim, payment tracking, whether a payment is attached, whether the row is a preauthorization | the grid |
| the fee and the allowed amount of the ERA for a row, and which procedure of the ERA it belongs to | clicking a row marks the procedure of the payer |
| the values as stored beside those proposed | a changed allowed amount or write-off is written into the audit trail |
| whether the plan has a schedule of allowed fees | that column then comes first |
| whether write-offs are left out for this type of plan (`EraIncludeWOPercCoPay`) | the check box |
| the procedures' fees less what is credited to them already | the check that credits are not larger than the fee, before a row's window opens and before saving |
| the patient's name, claim's date, carrier and order of the coverage | the heading |

The remarks and reason codes come whole. The program makes them fit their columns when it takes the rows over, as it does with its own (`TextFit`), so Save refuses only a remark that somebody typed.

What the payer wrote comes from `getEraEdit`, which the window was opened from. The program's rights over write-offs and for the payment's date stay with it; the service checks them when saving.

Opening one row (Edit Claim Procedure) is that window's own answer; it works on the unsaved row, as from Edit Claim (READS-RD6).

## 8. Finding a claim by hand: `getEraClaimChoices`

`GET /etranss/{EtransNum}/ClaimChoices` with the entry's place in the message and `PatNum`, permission `InsPayCreate`. Without `PatNum` the service looks for the patient by the name in the message, as the window does; it answers a patient only when there is exactly one.

**Each claim of the patient:** date of service, carrier, status, clinic, fee, order of the coverage, and which of these agree with the entry (fee, date, plan and order); its procedures with code, fee and whether the entry has them. Order: newest first, then key. Today the carrier is asked for claim by claim, and the procedures with each click.

## 9. The report of what was posted automatically: `getEraAutoProcessedReport`

`GET /etrans835s/AutoProcessed`, permission `Reports` for this report. Parameters as in section 5, with `AutoProcessed` (several), `Acknowledged`, and whether preauthorizations and payments of 0.00 are shown (the program remembers these two for the user).

**Each ERA** as in section 5, with what was estimated and paid and written off on its claims: seven sums, one source. **The claims of the ERA that is chosen** are `getEraEdit`, with for each claim the same sums and the unsent claims of the next insurance on the same procedures. These two are a part of their own, `Parts=Sums`, as the ERA window does not show them.

"Acknowledge" (`acknowledgeEras`) and "Process Unsent Claims" name the report and get the rows back.

## 10. The ERA windows as built

Off in this build (`InsurancePaymentReads.IsOn`), where the database is read and X takes the message apart. The windows are filled by the same code either way: `X12/X835.FromApi.cs` makes an X835 of the answer, and what became of a claim
(entered, a part missing, supplemental, the claim itself, its patient) is in `Hx835_Claim.StateOfApi`, which the rules of the program ask before they look at rows.

| Window | Reads | |
|---|---|---|
| Electronic EOBs - ERA 835s | `getEraList` | the newest 1,000 first and the older ones by themselves after them; follows the events. The amount of an ERA is empty when it cannot be read. With `Opened` in the first question the API enters the opening of the window in the Audit Trail |
| ERAs Automatically Processed | `getEraAutoProcessedReport`; `getEraEdit` with `Sums` for the ERA that is chosen | with no kind chosen it shows all that were posted automatically; from the database it shows every ERA then |
| ERA | `getEraEdit` | there at once, with "Loading..." over it until the answer is drawn, or why there is none; after that nothing covers it any more (`EraWindowCoverTests`); a claim that a colleague enters is marked by itself; the note that somebody types stays. Which payment it is, when a message has several, is asked in the window |
| Find Claim Match | `getEraEdit` with `FindFor` | |
| Raw message | `getEtransMessageText`, when somebody asks for it | masked on the screen, whole on paper |
| Print and preview, of the ERA, a claim or a procedure | `getEraEdit` with `Print` | the numbers of the persons whole, for the paper only. An answer with `PrintEntered` true has the print in the Audit Trail already, and the program writes no line; else it writes its own, as before |
| Claim and procedure of an ERA (EOB) | nothing more | the names of the procedures are in the answer |
| View ERA in Edit Claim and in the insurance payment | `getErasOfClaims` | |
| The claims that a claim can be matched with | `getEraClaimChoices` | one question for a patient; the API looks for the patient by the name in the ERA |
| Entering a payment | `previewEraClaim` | nothing more to open it. Before the first row is opened in its own window `getClaimEdit` is asked, for the other columns of the rows and the coverages |

Whether the credits are larger than the fee is asked when the payment is saved or split (the question of `receiveEraClaim` and `splitEraClaim`), and no longer before a row is opened or the deductible is moved as well. The program writes the
entry that the list was opened, as before; `Opened` is not sent.

**The trial** ([READS-G10](READS-G10.md)) compares the list and the report with what the program reads, by filter and clinic, and each ERA of its data: every value that a window shows, the match and what is entered, the claims to match one with and the ERAs of a claim (`EraWindowReads.cs`). `EraEditReadTests` compares what a window shows of the message and of the answer without a service; `EraWindowCoverTests` opens the ERA and the report with a stand-in of it.

# Part 3. For the service

The verdicts: **BUG** the program is wrong; **OWNER** a choice for the owner, with our recommendation; **CLOSE (API)** the service adds it; **CLOSE (program)** the program adapts.

| | What | Verdict |
|---|---|---|
| P1 | **A deposit has all its payments,** whatever has become of their type since. `getDepositWhole` answers and adds up all of them | BUG, with the move |
| P2 | **The list has every deposit of the clinics asked for,** those without a payment too, and names all clinics of each | BUG, with the move |
| P3 | **`getDepositList`** with section 1; with `Unattached` also for a user who may open the accounting window | CLOSE (API) |
| P4 | **`payment.updated` and `claimpayment.updated` say that the deposit changed,** with the old and the new one; the accounting transaction's events name its deposit | CLOSE (API) |
| P5 | **"All" clinics in a new deposit:** every clinic of the practice, as today, or all of the user's. Recommended: the user's, with the payments without a clinic, as in every other list. A practice with one deposit for all clinics gives the person who makes it all clinics | [decided](#published-since) |
| P6 | **`getDepositWhole`** with the facts of section 2 and **`getNewDepositEdit`** with section 3; `saveDeposit` and `deleteDeposit` name them | CLOSE (API) |
| R1 | **One reader of the ERA:** the service's, shown to be equal to X before the program's ends | CLOSE (API) |
| R2 | **Whose clinics' ERAs** the list and the report show with "All". Recommended: all of the user's clinics, and those without a matched claim | [decided](#published-since) |
| R3 | **Summaries missing for ERAs that the program brought in** are made once by the service, not when somebody opens the list. `addMissingEraSummaries` is then no longer called by the program | CLOSE (API) |
| R4 | **`etrans.created` for a received ERA,** and what `etrans835.updated` and `etrans835attach.*` name: the ERA, the claim, the day | CLOSE (API) |
| R5 | **`getEraList`, `getEraEdit`, `getEraClaimChoices`, `getEraAutoProcessedReport`** with `x-changed-by`, `Covers`, `ETag` and `AsOf` where they can be shown again; the saves of 6.3 name them. Matches for all entries in one question | CLOSE (API) |
| R6 | **The status of an ERA is right without its window:** it is made new by each save that touches one of its claims. Closing the window writes a changed note and nothing else | BUG, with the move |
| R7 | **`getErasOfClaims`,** and which control numbers an ERA names, kept from the import on | CLOSE (API) |
| R8 | **`previewEraClaim`** with the facts of section 7, and marked as a read (`x-reads-only`), as it writes nothing | CLOSE (API) |
| R9 | **The record that an ERA was looked at or closed** is written by the service with the read that says so, not by a write of its own | CLOSE (API) |

**The size.** A deposit has some tens of payments, a new one some hundreds; an ERA can have several hundred claims with several procedures each. That is the answer to measure first, with the largest message of the trial. No budget is written here before that. The windows ask once to be filled, and not again after a save.

# Part 4. The program's own bugs

All are in code that the move replaces. They are fixed with it, each with its test. Fixed in the program already (`EraSegmentOrderTests`, `EraNotReadTests`, `EraAutoProcessDbTests`), and to be read the same way by the service:

- the payer's name, address, contact and the trace number are taken by the names of their segments, not by their place, so nothing else is taken for one that is missing;
- the segments of the payment's head, of a claim and of a line are taken by their names in whatever order they come. An address and a contact belong to the payer or payee (N1) before them, and a claim behind a provider adjustment is read too. So one out of the guide's order costs nothing that follows it. One that is not expected is stepped over and named (below);
- **each payment of a file is found.** All groups (GS) with `HP` of all interchanges (ISA) are read, each interchange with its own separators. ST02 may repeat in a file: `etrans.TranSetId835` then has "0002", "0002 (2)", counted over the whole file (`EraTransactions`). Rows stored before that all have the plain number. They are taken in the order of their keys when there is one for each payment and keys are not random; otherwise the ERA says that it can't be told which payment it is, and nothing of it is processed automatically. A file that has other groups too is also kept as a report;
- **what can't be read is never 0 or gone without a word** (`EraNotRead`): an amount, a date, an amount or number of the payment that is missing, a segment that is not expected. The rest is read. What is in a claim leaves that claim to staff; what is in the payment itself (BPR, TRN, PLB, or a segment outside the claims) leaves the whole ERA to staff. The sentences are the same in the service. A procedure code without its type is read as the code, and said, but holds nothing back. The sentences stand in a strip above the list in the ERA window and above the procedures in the window of the claim (`NoticeStrip`, `EraNotReadWindowTests`). The value itself, and what is worked out from it, also a total of the claim or of the ERA (InsPaid Sum, Pay Amount Calc, Ins Paid Calc), is empty in the windows and on paper (`EraShown`, `EraShownTests`), so no difference is shown that isn't real. It is not compared with the claim of the practice. Empty means that it can't be told; nothing is decided by the text of these boxes;
- an amount is digits with one sign, before or behind them, and one decimal point. Empty is 0. With a comma it can't be read, as that can be either mark. A date is CCYYMMDD; empty, zeros and the year 1 say that there is none, and any other before 1880 or in 9999 can't be read;
- what can be in a claim once (a name of one kind, MIA, MOA) counts the first time; a second one is not expected;
- our own number of a line (REF 6R) that is no number is left out, and the procedure is found by its code, fee and date;
- each provider adjustment (PLB) has its own reference;
- the date on which the payer received the claim (DTM 050) is read wherever it stands among the claim's dates;
- the provider of a group (TS3) goes to all of its claims, up to the next LX or TS3;
- a service line with one day (DTM 472) ends on that day, whatever the claim's dates are;
- in the payer's contact (PER) a number with the qualifier EX is the extension of the number before it.

| | Bug | Place |
|---|---|---|
| PB1 | Insurance payments vanish from a stored deposit and from its slip when their type is later set to "not on the deposit slip". The rows then no longer add up to its amount | CP `GetForDeposit(depositNum)` |
| PB2 | With clinics on, a deposit without payments, or with only such insurance payments, is not in the list, so it can be neither opened nor deleted | D `GetForClinics` |
| PB3 | "(2)" in the clinic column counts only the clinics chosen above: a deposit of three clinics shows one clinic's name when only that one is chosen | D `GetForClinics` |
| PB4 | Deposits of the same day change places between two fills | D `Refresh`, `GetForClinics` |
| PB5 | ERAs come in the order the database happens to give | `Etrans835s.GetFiltered`, `Etranss.GetMany` |
| PB6 | The status in the list of ERAs stays old when a claim is received in Edit Claim, until its payment is finalized or somebody opens the ERA and closes it | FEE `FormClosing`; `Etrans835s.UpdateStatusesForPayment`, which only the payment windows call |
| PB7 | The search for a claim's ERAs puts the control number into a pattern as it is. A character with a meaning in patterns (a full stop, a plus) finds others, or nothing | `Etranss.GetErasOneClaim` |
| PB8 | Slow: the range of the ERA list is compared with the day of each row (`DATE()`), so no index helps; one question for each claim's carrier; one for each patient on a slip | `Etrans835s.GetFiltered`; FCS; `SheetFiller.FillFieldsForDepositSlip` |
| PB9 | Open: the list of ERAs and the auto-processed report show 0.00 for a payment that can't be read, and the list's filter by amount takes it as 0. `etrans835.InsPaid` is stored as 0, and the table has no place to say more. It needs a mark for each ERA in a table of the program's own, written with the summary (`Etrans835s`) and once for the rows stored before, or the same in the answer of the list (section 5) | `Etrans835s`; FormEtrans835s; FormRpEraAutoProcessed |

# Part 5. Not read

The service's code; the import of reports from the clearinghouses and the job that posts ERAs; the windows for tracking a claim's status; the QuickBooks connections; the ERA's sheet, which prints what section 6 has.
