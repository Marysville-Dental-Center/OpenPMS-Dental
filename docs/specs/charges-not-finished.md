# Charges Not Finished: a run of finance, billing or late charges that did not get to its end

Status (2026-12-25; specification 8f77b3a): built, and shown once the ledger is saved through the OpenPMS API. Part of [the ledger's move to the OpenPMS API](api-ledger.md), 4.14
([port note](../port-notes/MA-ROUTE-LEDGER.md)). For staff: [Run billing charges through the OpenPMS API](../how-to/run-billing-charges-through-the-openpms-api.md#finance-billing-and-late-charges-that-are-not-finished).

**The job.** Billing/Finance Charges and Late Charges charge many families in one run. Somebody stopped it, the server went away, or one family's account was busy. Staff ask: "Who was not charged, and how do I finish it without charging anybody
twice?"

![Charges Not Finished: 118 charges made, two patients who could not be charged and why, with Go On and Undo; fictional patients](../screenshots/howto-charges-not-finished.png)

## Where it is

A window of its own, **Charges Not Finished**, which stays open beside the program. It opens:

- after a run or an undo in **Billing/Finance Charges** or **Late Charges** that did not get to its end or left patients out; the charge window closes;
- when either window is asked for a new run while an earlier one of the same kind and date, or an undo of it, is not finished: nothing new is started, and the message says so;
- by **Open** on the API's alert of such a run (code `charges_stopped.<run>`), with the permission of the two windows, Setup. A run that can't be read opens in the Workflow window, as any run.

**Why not in the two windows themselves:** they are modal, so nobody could look at an account and come back to the list, and each of them works out the aging of every family when it opens, which somebody who follows an alert has no use for.
They stay the place where charges are started and undone. **Why not the Workflow window:** its Runs show every job for whoever sets the API up; it can neither go on nor undo.

## What it shows

| | |
|---|---|
| The first line | "The finance charges of 12/01/2026 are not finished.", or, for an undo, "The late charges of 12/01/2026 were not all deleted." |
| How far | how many were made or deleted, how many could not be, how many were not made because nothing is owed any more (`PaidSince`), and whether somebody stopped it |
| The list | the patients by name, and why, in the API's words (`Failures`); an X where the charge was saved only in part. After an undo also those whose charge stays, because something is paid on it or it is on a payment plan (`SkippedPatNums`); of a run that went on also those who owed nothing any more, "so no charge was made" (`PaidSincePatNums`) |

| Button | What it does |
|---|---|
| **Go On** | `ContinueRunNum`: the charges that are missing, with the run's own settings. No family is charged twice. Each amount is the one that the first run worked out, also when a part was paid since; who owes nothing any more is left out. The box says so. Not for an undo, nor for a run that went on or was undone since (`CanContinue`) |
| **Undo**, **Undo Again** | asks "Undo all finance charges for 12/01/2026?", with the global lock as in the charge windows. After an undo that stopped, no new charges can be made with that date and the run it undid can't go on, until it is undone again |
| **Go to Account** | the selected patient's account; a double-click does it too |
| **Open Unfinished Save** | Card Transactions on the charge that was saved only in part ([unfinished-ledger-saves.md](unfinished-ledger-saves.md)); once it is finished or settled there, Go On does the rest |

When Go On or Undo finishes everything, a message gives the counts and the window closes. It also closes when some owed nothing any more: they are no failure, nobody has to do anything about them, and the message counts them. After an
undo it stays open for the charges that stay, because somebody may want to look at those accounts.

**Balances that are still aged** (`Failures` with the code `aging_unfinished`): the charge is made or deleted, and the server ages the balances by itself. Such an entry is not listed, not counted as missing, and alone it doesn't make a run
unfinished: the charge windows say that the server is still working out some balances, and close.

**The amounts** go to the API as the two windows have them: Charge at least and Only if over may be below 0, a late charge's percentage may be above 100.

## Built

`ChargeRunText` has the words, the rows and what can be done, without a window; `FormChargeRun` shows them; `AccountChargeRunL` starts and watches a run and opens the window (`ShowIfUnfinished`, `TryOpen`). `AlertList` knows the alert by its
code, because its resource is the run, as of any job. The API's list is untrusted: at most 1,000 patients, each reason one line of at most 500 characters. Tests: `ChargeRunTextTests`, `ChargeRunWindowTests` (the windows against the fake API),
`AlertOpenTests`. Pictures: `FitGallery`, states `chargerun-stopped`, `chargerun-paidsince` and `chargerun-undo`.
