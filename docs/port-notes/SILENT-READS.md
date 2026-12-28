# Port note: SILENT-READS, a failed question is no answer

Places where the program caught a failed read (of the database, the OpenPMS API or a file) and went on as if there were nothing there: an empty list, 0, a default. Fixed where something was then saved,
sent, charged, deleted, printed for a patient or allowed. Display only, a clean-up, or a file that may be missing stays as it was.

**The rule:** in doubt the action stops with a plain sentence, and a line in the program's log (IDs only); nothing is half done. What runs in the background writes the log and tries again the next time.

## Card payments whose payment can't be stored

After a card company approved a sale, a refund or a void, a database that failed at that moment left the card charged, the payment without it, and at best an error message; the next click charged again.

| Step | What the program does now (ledger saved by the program) |
|---|---|
| The approval | Written down before anything else is done with the answer (`CardApproval`, `FormPayment.TakeApproval`): one line in the Audit Trail (`CreditCardTerminal`, `FKey` the payment), and in the program's log, folder CardApprovals. Kind, amount and the company's number; never a card number, a token or a name. If the Audit Trail can't be written and the payment can, the payment is stored |
| The payment | Stored as before. If that fails, the approval is said with its number ("The card was charged. The payment is not recorded yet. Do not run the card again."), and "Try to record it again now?" stores it: nothing twice, also when only a part had been stored. With No the number is shown to copy |
| The same window | While an approval is open its card buttons and Save offer to store it; closing the window asks, with the number. No card is run by that click |
| Another window, another day | Before a card is run, the patient's approvals of the last 30 days without a payment (`CardApproval.GetOpen`, `DAYS_OFFERED`) are offered: save it now, with the day it is saved, or it is taken care of. They are told by the company's number in the payments' notes, never by amount and day; for a void the amount and the direction have to be right too, because some companies answer it with the number of the sale. A payment that was saved and deleted later is not offered, and nothing that version 0.5.3 or older wrote is. A refund or void of it since closes it. If the database can't say, no card is run |
| Voids and refunds | The same, also the void made as the window closes, and X-Web's void and return (`CardNotStoredException`). A Global Payments V1 web refund, void or capture whose answer was lost is asked about before the next one, as a sale is |
| The ledger saved through the OpenPMS API | The attempts in the API are the record, so nothing is written into the Audit Trail for it and `listOpenCardApprovals` is asked in place of it, by the same 30 days ([api-ledger.md](../specs/api-ledger.md), "Asked before a card is run"). Approvals of every clinic are listed, and whoever gets one in the list may settle it. When a payment typed by hand has the company's number, the API names it and a person says whether it is the one. Nothing has to be carried over at the switch: no installed version writes an open line into the Audit Trail before it, since this record and saving through the API come with the same release |
| What comes after the approval | A signature, a receipt or a saved card that fails no longer loses the charge: PayConnect's and PaySimple's windows say it and go on |

When it is stored, a second line in the Audit Trail ends in "Recorded: " and the payment. No table is new or changed. With the ledger saved through the OpenPMS API the API's record of the attempt does the
same ([api-ledger.md](../specs/api-ledger.md), 4.2), and staff read the same words.

Also: X-Charge's debit return was stored as money received, now as a refund; an expiry date in X-Charge's answer that can't be read no longer loses the charge.

X-Charge's void run from Edit Payment: the program doesn't know which transaction was picked in X-Charge's own window. If the sale of it has no payment either, the sale is asked about; No settles it.

**An insurer's card** in the insurance payment's window: the approval is in the Audit Trail and the window gets the answer, as before; its payment is stored with that window's Save.

## Recurring charges

The program's own run (`RecurringChargerator.SendCharges`) could charge a card and leave no payment, and would have charged it again at the next run. No window calls it: the OpenPMS API's workflow runs the
practice's recurring charges. It refuses to run now outside the tests that hold the workflow to it. For a practice that ran them in an earlier version, this counts what may be left of it. It changes
nothing and shows no patient; run it only when the practice's owner asks for it:

```sql
SELECT 'PaySimple payments of 0.00 by a recurring charge' AS What, COUNT(*) AS HowMany, MIN(PayDate) AS FirstDay, MAX(PayDate) AS LastDay
FROM payment WHERE IsRecurringCC=1 AND PayAmt=0 AND PaymentSource IN (6,7)
UNION ALL
SELECT 'Failed charges whose message has a transaction number or an approval', COUNT(*), MIN(DATE(DateTimeCharge)), MAX(DATE(DateTimeCharge))
FROM recurringcharge WHERE ChargeStatus=2 AND PayNum=0 AND (ErrorMsg LIKE '%TRANSACTIONID%' OR ErrorMsg LIKE '%Ref Number%' OR ErrorMsg LIKE '%APPROV%')
UNION ALL
SELECT 'X-Charge failures after the card was run', COUNT(*), MIN(DATE(DateTimeCharge)), MAX(DATE(DateTimeCharge))
FROM recurringcharge WHERE ChargeStatus=2 AND PayNum=0 AND ErrorMsg LIKE 'XCharge error:%'
UNION ALL
SELECT 'Charges that were started and never finished', COUNT(*), MIN(DATE(DateTimeCharge)), MAX(DATE(DateTimeCharge))
FROM recurringcharge WHERE ChargeStatus=0 AND DateTimeCharge<CURDATE();
```

Look up what it counts at the card company before anything is changed.

## Settings read while the settings are being read again

The settings are cleared and read again whenever somebody changes one. Read in that moment, some settings gave their default: a save that compared with it did nothing or wrote the wrong value, and a sales tax
could be left out. `PrefC.GetRawFilled` reads them first, and fails when the database does. `PrefC.GetRawOrDefault` stays for what must work before there is a database.

## Other money

| Where | Was | Is |
|---|---|---|
| Edit Repeating Charge, Add Manual (`RepeatCharges.AddProcForRepeatCharge`) | "Procedure added." when it could not be stored | the error |
| Fee Schedule Tools, Update Fees (`Procedures.GlobalUpdateFees`) | "Done." when a part of the planned procedures could not be read or changed; after a failure at its start the tool said it was running until the program was restarted | says that not all were changed, and how many; can be run again |

## Claims

| Where | Was | Is |
|---|---|---|
| Canada: the secondary claim made when the primary one is sent (`Canadian.TryCreateSecondaryClaim`) | nothing was said when it could not be made, and one that was stored only in part was sent | said, with the reason; one stored in part is not sent, and staff are told to delete it. If the secondary insurance's answer came with the primary's, that is said too |
| Canada: a claim form that the carrier wants on paper (`FormClaimPrint.PrintCdaClaimForm`) | a failed print said nothing | said |
| Canada: the carrier list | "Done." whatever failed, and the list was not imported again | says how many were not saved, and the list is imported again at the next check |
| Canada: outstanding reports | silent | the log; asked for again the next time |
| Claims that go to EDS (`EdsClaimValidation`) | a claim that could not be read counted as checked | it can't be sent until it is checked; another failure of the check is a warning |
| A DICOM picture attached from a file (`ClaimAttachDicomL`) | without the crop, the turn and the brightness it is stored with, when those could not be looked up | the picture isn't attached, with the reason |
| Attachments' narrative at DentalXChange (`FormClaimAttachHistory`) | the window closed, and the narrative stayed as it was | says so, and asks before closing |
| DentalXChange's validation in the claim's history | silent | the log |
| A new claim's attachments that the provider chose, read from the OpenPMS API (`ProcedureAttachmentsClaim`, `ClaimL`) | the claim was made without them when the API didn't answer or refused the read, with a line in its log only | the claim is still made, and that is said once for all the claims of the action, before Edit Claim opens (New Claim: the later claims are announced in the same message); New Claims in Procedures Not Billed says it once at the end, with the count and the patients; a line for each claim in the log |

A person who cancels the reading of a new claim's attachments isn't told again, and an API that is known not to serve them has nothing to say.

What runs where nobody can be told is in the program's log, folder Failures (`FailureLog`): the kind of the failure and its place, never its message.

## Medical

| Where | Was | Is |
|---|---|---|
| The patient's allergies on a sheet (`SheetFiller`) | an allergy whose name is gone was left out | "(an allergy without a name in the list)"; when the database fails, the sheet isn't filled |
| A prescription and its medication (`MedicationPats.InsertOrUpdateMedOrderForRx`, `FormRxEdit`) | when the two could not be tied together nothing was said, the medication never reached eRx, and the next save added it a second time | said; the medication is taken back, and saving again adds it once. The prescription isn't added twice |
| The number of a new lab order (`EhrLabs.GetNextOrderNum`) | 1 | the error |
| The problems in use (`DiseaseDefs.ValidateDeleteList`; nothing calls it today, the window asks `IsDiseaseDefInUse`, which always failed as it should) | those that could be looked up | all, or the error |

## E-mail

A message downloaded from Gmail or Microsoft 365 counts as downloaded only once it is stored, as with POP3. Before, its ID was remembered although storing it had failed, and nobody ever saw it. One that is no
readable message is remembered, with a line in the log. With e-mail served by the OpenPMS API the program downloads nothing.

For Gmail, Microsoft 365 and POP3 alike (`EmailMessages.ProcessRawEmailMessageIn`, `InsertReceived`):

- A message is stored with all its attachments or not at all. When an attachment can't be stored, the message is taken back and comes whole with the next check. When it can't be taken back, it stays as it is and
  is remembered: one incomplete copy, not one more with every check.
- What fails after the message is stored (the summary of care of a Direct message, its acknowledgement) goes into the log, and the message is remembered.
- The files of the attachments of a message that was not stored are deleted again, only those that this try wrote. So a message that can never be stored leaves nothing behind at each check.
- A cancel stops before a message or after it, never between the message, its attachments and its ID.

Found beside it: the summary of care of a received Direct message was stored without the number of its attachment, so it stayed with the first patient when the message was given to another one. It has the number now.

## May this server update

`ReplicationServers.ServerIsBlocked` took any failure for "no". Only a database that is too old for the question means no now; any other failure stops the update, which says so.

## Tests

`tests/BPAYTests` (`NotStoredCardTests`, `CardApprovalTests`), `tests/M2INSPLANTests` (`InsuranceFixes2DbTests`, `NewClaimAttachmentsDbTests`), `tests/M2RECURTests` (`BackdatingTests`, `RecurUnitTests`), `tests/BSERVERTests`
(`ReplicationDelayDbTests`). For claims `NotStoredClaimTests`,
`tests/BCLAIMTests` (`NotStoredClaimDbTests`), `CanadianCarrierListDbTests` and `tests/CLAIMDCMTests` (`WiringTests`). Medical: `tests/BPROCTests` (`ClinicalBugsDbTests`,
`LabOrderBugsDbTests`) and `tests/SheetTests` (`SecondaryInsStaticTextDbTests`). E-mail: `tests/LibraryUpdateTests`
(`DirectMessagingDbTests`). The database refuses with a trigger or a table that is away.
