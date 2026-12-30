# READS-BILLING: billing windows read through the API

Status: built, **switched off** (`ApiRouting.AreasReadInThisBuild` is empty). The database is still read, and the windows look and work as before.

These windows are read through [the OpenPMS API](../specs/api-reads.md) once the areas Ledger and Statements are switched on. The Billing List is in [READS-RECALLS](READS-RECALLS.md).

## The windows

| Window | From where | Calls |
|---|---|---|
| Repeating Charge (`FormRepeatChargeEdit`) | the patient, the billing day and the other charges are in the Account's answer | none |
| Statement (`FormStatementOptions`), stored | `getStatementEdit`: who heads the family and the super family, and the patient for the e-mail | 1 |
| Statement, not stored yet | the family is the Account's; the head of the super family is read when it is somebody of another family (`getPatient`) | 0 or 1 |
| Statement: Print, Preview, E-mail | `getStatementPdf`. The document is no longer looked for in the images folder, and the e-mail attaches what the API gives | 1 |
| Statement: "since the balance was zero" | `IsSinceBalZero` with the save: the API works out the first day | none more |
| Finance Charges (`FormFinanceCharges`), Billing Defaults (`FormBillingDefaults`) | nothing to do: the runs are the API's, and the settings are lists in memory | none |

`FormPatienteBill` is left as it is: nothing in the program opens it. The lines that did are commented out in `FormBilling.cs`.

**In the code:** `FormRepeatChargeEdit.Reads.cs`, `FormStatementOptions.Reads.cs`, `ControlAccount.Reads.cs` (`SetReads`), and `ApiStatements.Create` and `Update`.

## Not read through the API

- **The text of a statement's e-mail.** `previewStatementEmail` has it, but with the autograph of the statements that are sent together, and without the choice to leave out transfers. Until it takes both, the program
  fills in the text; only the balance and the insurance estimate in it are asked of the database.
- **The statement as a CSV file** (Export CSV): there is no operation for it.

## To come

- **Outstanding claims in the list of accounts for collection** (`FormArManager`). Before accounts are sent, the program asks when one of them has claims that are not received. From the database it counts every such
  claim but pre-authorizations, so capitation claims too. Through the API it goes by `HasInsPending`, which is what the filter needs and leaves capitation claims out. The question will use `HasUnreceivedClaim` of
  `listReceivableAccounts` once the client has it, and `HasInsPending` with a server that does not send it. The filter boxes keep `HasInsPending`.

## Tests

`BillingWindowReadTests` opens the windows with a scratch database and with a stand-in of the API over the same rows: the same texts and picture, the calls counted, nothing asked of the database.
`StatementsApiTests` holds what goes with "since the balance was zero".
