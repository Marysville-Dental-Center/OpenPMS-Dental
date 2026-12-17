# CH-AUTO-1: reports the OpenPMS API imports itself, and its connection's setup (program part, built)

The design: [clearinghouse-automation-program.md](../specs/clearinghouse-automation-program.md), parts A and B; the owner's answers:
[owner-questions.md](../decisions/owner-questions.md#ch-auto-the-work-list-the-attachment-prompt-its-images-and-payers-2026-12-16).
The API's part: the effort's design OpenPMS-Dental-API-Service `docs/clearinghouse-automation.md` and `docs/report-import.md`; the
specification OpenPMS-Dental-API `f3cf0ed` (the feature `ReportImport` on `/workflow/jobs`).

## Done

- **Report import left to the API:** `ClearinghouseApiClient.IsReportImportServed()` reads the feature `ReportImport` with the
  capabilities, once per client (`BillingCharges.IsReportImportServed`), and `IsEveryReportImportedByApi()` is true when both
  `ReportImport` and `EraPosting` are served. With `ReportImport` served, `OpenPmsApiClearinghouse.RetrieveReports` keeps only the 835s
  in its list, and none when `EraPosting` already leaves them to the API, and logs how many reports it left to the API. Get Reports, the
  report thread and the event stream all go through it.
- **Get Reports for the OpenPMS API connection** (`FormClaimReports`): no report folder is required for it (the API's defect D3: the button
  said "Clearinghouse report path is invalid"). With every report imported by the API, it says so and fetches nothing; other clearinghouses
  still need their folder.
- **Clearinghouses:** with every report imported by the API, a line under Automatic Report Settings says the settings are for the other
  clearinghouses (the API's D4, as the clearinghouse session accepted). The window asks the API in the background when it opens.
- **Edit Clearinghouse for the OpenPMS API connection** (`ShowOpenPmsApi`): ISA02, ISA04, the delimiters with ISA16, Modem Port, Payors
  and the ERA list hidden; ISA07, ISA08, GS03, ISA15 and the format read-only; a clinic's edit of the connection read-only, with "One
  OpenPMS API connection serves every clinic." Other clearinghouses unchanged. The band ISA02 and ISA04 leave stays blank (design, part B).
- **Tests:** `OpenPmsApiTests.ReportImportTests` (6: the list with each feature served or not, the 835s kept, the log line);
  `UiRefreshTests.ClearinghouseApiSetupTests` (3: hidden, read-only and shown controls for the connection and another one, a clinic's
  edit, the Clearinghouses line). Gallery G-CH-AUTO (Edit Clearinghouse and Clearinghouses, before and after, 100% and 150%;
  `ChAutoGallery`), approved by the owner on 2026-12-16; its pictures are rows of `approved.tsv`.

## Not done here

- Parts C (the work list, the Alerts window grown) and D (the attachment prompt): next, on the specification's operations once the API
  serves them. Part E: not built (the claims move ships in this release).
- Hiding the report settings when the legacy claims setting is off: built with the claims move ([port note CLAIMS-MOVE-1](CLAIMS-MOVE-1.md)).
