# READS-ACCOUNTPAY: the Account's payment windows read through the API

Status: begun, **switched off** (`ApiRouting.AreasReadInThisBuild` is empty). The database is still read, and the windows look and work as before.

These windows read through [the OpenPMS API](../specs/api-reads.md) once the area Ledger is switched on. What was compared first is in [READS-PAYMENTS](READS-PAYMENTS.md).

## The windows

| Window | Operations | Calls | State |
|---|---|---|---|
| Edit Adjustment (`FormAdjust`), stored and new | `getAdjustmentEdit`, `getNewAdjustmentEdit` | 1; another 1 when a procedure is chosen | built |
| Recurring Charges History (`FormRecurringChargesHistory`) | `listRecurringChargeHistory` | 1 for each page; a filter within what is there: none | built |
| Recurring Charges (`FormCreditRecurringCharges`) | the list came from the API before; its names are now those of its rows | none more | built |
| Finance Charges, Late Charges | the runs are the API's already; the names of the patients whose charge an undo left come with `getBillingChargeRun` | none more | built |
| Charges Not Finished (`FormChargeRun`) | the same; for the names of the other rows `listPatients` | 1 for each 500 patients | built |
| Payment Plan, Dynamic Payment Plan | `getPayPlanEdit`, `getNewPayPlanEdit`, `getAccountCharges` | | to come |
| Income Transfer Manager | `getAccountCharges` | | to come |
| Edit Payment | `getPaymentEdit`, `getNewPaymentEdit` | | to come |

**In the code:** the questions and answers are `Api/Ledger/AdjustmentReads.cs` and `Api/Ledger/RecurringChargeReads.cs`; each window's part is its `.Reads.cs` file.

**What the windows do with an answer**

- Edit Adjustment is there at once, says "Loading..." after a moment, and nothing in it can be used until the answer has come. An adjustment that does not exist any more is said, and the window closes.
- What somebody typed stays. A payment or an adjustment that another computer enters meanwhile changes the figures of the procedure, and what may be done with the adjustment.
- The figures of the procedure are the API's; the amount typed in the window is taken off them here, as before.
- The history asks for the days and clinics chosen. The other filters look in what is there. Refresh reads it again.

## What is different from the database

| | With the API |
|---|---|
| Edit Adjustment, opened from a list that is older than the adjustment | shows it as it is stored now; from the database, as the list had it |
| An adjustment on a dynamic payment plan made negative, with the saves through the API too | the API refuses it when it is saved, after the window's own questions; from the database the window refuses it first |
| The list of the patients whose charge an undo left | counts the patients that the user may not see, in place of naming them, and names the first 500; from the database it names all |

## Not read through the API

- Choosing a procedure for an adjustment (`FormProcSelect`, and whether the procedure is on an ortho case).
- "Open payment" in the history opens Edit Payment, which reads from the database until it is built here.

## Tests

`AdjustmentReadTests` and `RecurringHistoryReadTests` open each window with a scratch database and a stand-in of the API over the same rows. They compare all texts and the picture both ways, count the calls, and see that the window asks the database nothing. [The trial](READS-G10.md) compares the same reads for each kind of user.
