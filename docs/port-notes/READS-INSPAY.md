# READS-INSPAY: insurance payments and deposits read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: built, in version 1.0. Until then it was switched off, the database was read, and the windows worked as before but for the two [corrected bugs](#corrected-bugs-of-today).

The windows for insurance payments and deposits read through [the OpenPMS API](../specs/api-reads.md) once their areas are switched on: the insurance payments with the area Claims, the deposits with the area Ledger. What was compared first is in [READS-RD6](READS-RD6.md) and [READS-DEPOSITS](READS-DEPOSITS.md).

## The windows

| Window | Operations | Calls |
|---|---|---|
| Insurance Payments (`FormClaimPayList`) | `listInsurancePayments` | 1, and 1 for each older page |
| Insurance Payment (`FormClaimPayBatch`) | `getClaimPaymentEdit`; for a payment that is not finished also `listOutstandingClaims` | 1 or 2. Closing: 1 more. After a save: none, the save brings the payment |
| Edit Insurance Payment (`FormClaimPayEdit`) | `getClaimPaymentEdit`, for its deposit and what its claims come to | none for a new payment, one without a deposit, or one opened from the window above; else 1. A changed amount: 1 at Save |
| Deposits (`FormDeposits`) | `getDepositList` | 1, and 1 for each older page |
| Edit Deposit Slip (`FormDepositEdit`), stored | `getDepositWhole` | 1; printing, PDF and e-mail 1 for the slip as it is stored now |
| Edit Deposit Slip, new | `getNewDepositEdit` | 1 for each question |
| Insurance Payment Fix (`FormInsPayFix`) | `fixInsurancePayments`, a save | 1 in all: it finds the claims, makes the payments and names the claims it leaves |

Everything in these windows that is no list of their own (types, clinics, accounts, providers) comes from the lists in memory.

**In the code:** the questions and answers are `Api/Claims/InsurancePaymentReads.cs` and `Api/Ledger/DepositReads.cs`; each window's part is its `.Reads.cs` file. New for all windows: `ApiPagedScreen` (the newest page is drawn at once, the older ones come after it in the background; the Account uses it too), `ReadsPagedGrid` (a list by date over it) and `ReadsNotice` (what a window or a list shows while it waits, and why when there is no answer).

**What a window does with an answer**

- Until the first answer the window is there, says "Loading..." after a moment, and nothing in it can be used. Without an answer it says why, and goes on asking.
- A list whose older rows are still on their way says so in its title. The rows are kept when the list is read again by itself, until the new list is whole.
- What comes by itself changes neither the selection nor the place in the list. The selection is that of the payment or claim, not of the row number.
- At closing, the amount, the total and the claims to a further insurance are read once anew. Without that answer nothing is finished: the window says so and closes, and the payment stays as it is.

## What is different from the database

| | With the API |
|---|---|
| Opening an insurance payment | writes nothing. From the database it closes gaps in the numbers of its rows (READS-RD6) |
| Clinic of a claim on a payment | the claim's own; from the database that of the claim's procedures |
| Claims to a further insurance, named at closing | each patient once a day, as "last name, first name" |
| Outstanding claims | of the clinics that the user may use, and those without one. The name and the claim identifier that are searched for are never sent: the window looks in what it has |
| Deposits without a payment | always listed. From the database they are missing when clinics are on, so nobody could open or delete them |
| Clinic of a deposit in the list | counts all clinics of its payments, also when one clinic was asked for, and also insurance payments whose type is marked as not deposited or does not exist any more, which the database's way leaves out |
| A stored deposit | is shown as it is stored now, also from Edit Insurance Payment with an amount that is typed there and not saved |
| A new deposit | a payment that is entered or changed meanwhile is said in the title of its list; the marks stay. Refresh marks all but what was unmarked before; from the database it marks all |
| The bank account of a new deposit | comes with its payments, when the window opens and with Refresh, and is saved as it came; a bank account that nobody changed is saved as it is stored ([a deposit](MA-ROUTE-LEDGER.md#card-data-in-notes)) |
| Saving or deleting a deposit | with the saves through the API too, the API alone checks the payments and the accounting transaction, and its reason is shown |
| Payments that somebody else has put on a deposit, changed or deleted | with the saves through the API too, the save is refused; the payments are marked in the list and named by date, patient and amount. Refresh, then Save |
| Insurance Payment Fix | names the claims it leaves by patient and day of service, not by patient number |

## Corrected bugs of today

- **Attach** gave the first attached claim the number of the last claim on the payment, so it could stand before it. It is the last one now.
- **Outstanding claims:** several claims of one patient with the same carrier had no fixed order. They are in the order in which they were made.

## Not read through the API

- `FormClaimPayEditOld` is reached from no button; it stays as it is.
- Edit Claim, which is opened from both lists, reads as before; it has [its own part](READS-RD6.md).
- The EOB window (`FormImages`) has [its own part](READS-PAYMENTS.md#p9-the-eob-and-amendment-window).

## Tests

`InsurancePaymentReadTests` and `DepositReadTests` open each window with a scratch database and a stand-in of the API over the same rows. They compare all texts and the picture both ways, count the calls, and see that opening asks the database nothing. A deposit is saved through the API there too: what is stored, and what the window does when the save is refused. The stand-in is no service: that the real one answers the same is for [the trial](../specs/api-trial.md), whose [reads](READS-G10.md#the-reads-so-far) have these too.
