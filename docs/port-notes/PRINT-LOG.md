# Port note: PRINT-LOG, every line of the audit trail for a print from one place

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

## Design

Whoever prints hands `PrinterL` a `PrintedItem` with the pages: a kind (`PrintedKind`, the names of the OpenPMS API's `logPrinting`) and the record's number, or a day, or a report's name; never a sentence. `PrinterL` hands it to
`PrintLog.Write` once for each print, as soon as the printer is chosen. That is the only place that writes under Printing:

- **Today, into the database** (`SecurityLogs.MakeLogEntry`), with the sentence that `PrintedItem` makes from its one table.
- **When the audit trail goes through the API** (`AuditTrails.IsOpeningRecordedByApi`, as in every version since 1.0), `logPrinting` with the body from the same table: only what the kind takes, and the API writes the sentence. The line is sent in the
  background (`PrintLogQueue`), so that printing waits for nothing; while the API cannot store it, it is sent again with the same Idempotency-Key, for up to 23 hours, and only while the user who printed is signed in. The end of the sign-in waits for it, 10 seconds at most; a line that is lost is in the
  program's log by its kind and number.

`CodeBase` doesn't know `PrintedItem`, so `ODprintout` carries it as an object. `PrintedReports` has the reports' names in the API for the names that their windows give them, so that no report's window has to know about it.

## Differences from Open Dental

| Print | Before | Now |
|---|---|---|
| All | The words in the language of the computer | English, as the API writes them |
| An image or a mount in the Imaging module | Two lines, one of them "Image printed." without the patient; both also when only a preview was opened | One line with the patient, the description and the date, when it is printed |
| All images of a category | No line | A line for each image and PDF, once they are printed |
| A PDF opened to print in the Imaging module | "printed" | "previewed": the viewer prints by itself and doesn't say whether it did |
| An amendment's file without a description | The file's name | The day on which the amendment was asked for |
| Claims printed for the next insurance, each claim of a batch, the procedure of an electronic EOB, a dynamic plan's production, a plan's credits, the medical information, the ortho chart | No patient | The claim's, procedure's, plan's or chart's patient |
| Several claims with the same printer settings | A line for the first claim only | A line for each |
| A sheet sent to a printer chosen by its number | No line | A line |
| A perio chart | The date with a time | The date |
| A treatment plan | "Treatment plan for printed" | Its heading, and its date when it is saved |
| The stored PDF of a signed treatment plan, opened by Print TP | No line | "previewed": the viewer prints by itself and doesn't say whether it did |
| Payment plan credits, past due insurance payment plans | "Outstanding insurance report printed" | What they are |
| A report that has no name (Capitation, PPO Write-offs, Presented Treatment Production, Presented Procedure Totals, the terms of a payment plan) | "Report printed" | Its title too |
| The result of a query | The title that somebody typed, or "User Query printed" | "Report printed Query results" |
| A practice's own report file | The file's whole path | The file's name |

## Without a kind of its own in the API

Both go as `CustomReport`, with a name:

- The result of a query is "Query results"; the title above it is typed by whoever runs it and stays out of the line. A report of the program that opens in the query window gives its own fixed title, without the dates (`FormQuery.PrintedTitle`); the lists of X-Charge Reconcile do.
- The terms of a payment plan and the results of X-Charge Reconcile are entered by their title, as a practice's own report is, and without a patient.

## Tests

`tests/BPRINTTests/PrintedItemTests.cs` (each kind's words and body, and that no other place writes such a line), `PrintDbTests.cs` (the line in the database), `tests/OpenPmsApiTests/AuditTrailTests.cs` (which way a print goes), `tests/OpenPmsApiTests/PrintLogQueueTests.cs`, `tests/ImagingTests/EobAmendmentFilesDbTests.cs`.
