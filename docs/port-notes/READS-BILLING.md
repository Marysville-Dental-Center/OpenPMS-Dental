# READS-BILLING: billing windows read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: built, in version 1.0. Until then it was switched off, and the database was read.

These windows are read through [the OpenPMS API](../specs/api-reads.md) once the areas Ledger and Statements are switched on. The payment windows are in [READS-PAYMENTS](READS-PAYMENTS.md), the Billing List in
[READS-RECALLS](READS-RECALLS.md).

## The windows

| Window | From where | Calls |
|---|---|---|
| Repeating Charge (`FormRepeatChargeEdit`) | the patient, the billing day and the other charges are in the Account's answer | none |
| Statement (`FormStatementOptions`), stored | `getStatementEdit`: who heads the family and the super family, and the patient for the e-mail | 1 |
| Statement, not stored yet | the family is the Account's; the head of the super family is read when it is somebody of another family (`getPatient`) | 0 or 1 |
| Statement: Print, Preview, E-mail | `getStatementPdf`. The document is no longer looked for in the images folder, and the e-mail attaches what the API gives | 1 |
| Statement: the text of the e-mail | `previewStatementEmail`, with `ExcludeTransfers` as the document was drawn and without the autograph, which the e-mail window adds | 1 |
| Statement: Export CSV | `getStatementCsv`, with `ExcludeTransfers` as the document was drawn; then `uploadDocumentFile` and `createDocument` (`Origin` `StatementCsv`). The e-mail attaches the same bytes | 3 |
| Accounts for collection (`FormArManager`): the question about outstanding claims before accounts are sent | `HasUnreceivedClaim` of `listReceivableAccounts`: every claim that is not received but pre-authorizations, so capitation claims too, as from the database. The filter boxes keep `HasInsPending`, which leaves them out | none |
| Billing List, after Send: the names of the patients whose statements did not go | `listPatients` by their numbers, for all of them at once, no longer one by one | 1 |
| Billing Options: the new statements that go by e-mail (Statement Send Setup) | `StatementNumsForEmail` of the run | none more |
| Billing Options, Dunning Setup: the dunning messages | `listDunnings`, all of them. Billing Options reads them when it opens and after they were changed from there, no longer at each choice of clinics | 1 |
| Statement: Sent unticked while a sheet shows its document | the API refuses to delete the document (`on_a_sheet`); the dates of the sheets come from `listSheets` with `ImageDocNum` ([PLAIN-READS](PLAIN-READS.md)) | 1 more |
| The Account's Statement and E-mail Statement (`ControlAccount.PrintStatementThroughApi`) | the PDF is the API's already. "Since the balance was zero" goes with the save (`IsSinceBalZero`), for an account that owes something; one that owes nothing begins as if the setting were off, as today. The e-mail as in the Statement window (`StatementEmailL`) | 0, for the e-mail 2 |
| The inserter barcode on a print batch: where a statement's layout has it | `getStatement` | 1 for each statement, with the barcode only |
| Statement: "since the balance was zero" | `IsSinceBalZero` with the save: the API works out the first day | none more |
| A payment opened from the portal's payments (`PortalPaymentL`) | the rows of the payment, the patient and the family; then Edit Payment's own | 3 |
| Finance Charges (`FormFinanceCharges`), Billing Defaults (`FormBillingDefaults`) | nothing to do: the runs are the API's, and the settings are lists in memory | none |

`FormPatienteBill` is left as it is: nothing in the program opens it. The lines that did are commented out in `FormBilling.cs`.

**No statement is drawn on this computer any more.** Print, Preview and E-mail, the Account's buttons, the Billing List and a receipt for the portal all take the API's PDF, so the grids of a statement
(`SheetDataTableUtil`), its fields (`SheetFiller`) and its data (`AccountModules`) are read by tests alone.

**In the code:** `FormRepeatChargeEdit.Reads.cs`, `FormStatementOptions.Reads.cs`, `ControlAccount.Reads.cs` (`SetReads`), `LedgerL.OpenPayment`, and `ApiStatements.Create` and `Update`.

## Not read through the API

- **The token of a portal payment** that the program itself voids or gives back at the card company. The API never answers a token.

## What is different

- **The CSV file is a document from the start.** It has the name, the category and the rows it always had. Until now the program wrote it into the patient's folder, and it became a document when somebody opened Images;
  an export of the same document wrote over the one before. Through the API each export is a document of its own.
- **An export that fails is said:** "The CSV file was not saved." The statement stays saved.

## Tests

`BillingWindowReadTests` opens the windows with a scratch database and with a stand-in of the API over the same rows: the same texts and picture, the calls counted, nothing asked of the database.
`StatementsApiTests` holds what goes with "since the balance was zero", `StatementFilesTests` the CSV file and the e-mail, and `PatientListReadTests` the outstanding claims.
