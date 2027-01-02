# OS-VENDOR: Podium, CareCredit, PaySimple ACH and Transworld through the OpenPMS API; HL7 names Open PMS (built)

Design: [od-service-jobs-api.md](../specs/od-service-jobs-api.md), section 5. The owner's answers (2026-12-12):
[CareCredit's connection](../decisions/owner-questions.md#carecredits-connection-and-two-os-data-answers-2026-12-12) ("Whole connection in
API"), [the program links in the OpenPMS API](../decisions/owner-questions.md#the-program-links-in-the-openpms-api-three-answers-2026-12-12)
(the practice's own identifiers; Transworld's staff actions through the API) and
[desk card charges stay in the program](../decisions/owner-questions.md#desk-card-charges-stay-in-the-program-open-dentals-name-no-longer-sent-2026-12-12)
(PaySimple's desk charges keep the program's own encrypted credentials; HL7 names Open PMS, CDAnet as is). The API part is the
specification OpenPMS-Dental-API `081468b`, `9abcae8`, `7d9e965`, `f89e5e4`, `b14c88d`, with the answers its build gives (`54b174d`, `6e4caae`,
`0eeea33`, and `bb690c5` with a failed test's `FailureCode`; the pin is `bb690c5`), and the service's design
OpenPMS-Dental-API-Service `docs/program-links.md` (`a253c20`, `0bce656`, `df7994b`, `9ee3152`), whose section 11 is the table this
package built.

## Done

- **The jobs retire from the program.** Podium's invitation thread (`FormOpenDentalThreads`; `Podium` keeps only its property names and
  the integration name's row), the vendor job host's CareCredit poll and batch jobs and PaySimple's ACH status job, and CareCredit's
  session poller are gone. The API runs `PodiumInvitations`, `CareCreditResults`, `CareCreditQuickScreen` and `PaySimpleAchStatus`, and
  Transworld's account updates (`TransworldSync`, new work). With OS-BILLING's `EdgeExpressReconcile` in the API too, the vendor job
  host has no job left and starts no thread; CATCHUP-PROG removed it ([port note](CATCHUP-PROG.md)).
- **Credentials are the API's, write-only.** Podium's API token, CareCredit's client ID and secret and Transworld's SFTP password (per
  clinic) are sent with `setSystemProgramLinkCredentials` on Save and never kept or shown by the program: each box is empty and the text
  beside it says "Set" (with the date) or "Not set" from `getSystemProgramLink`. Changing one needs Manage High Security Program Properties
  and is written to the security log. PaySimple keeps its own encrypted user name and key for the desk charges (owner, 2026-12-12) and
  also sends them to the API on Save.
- **Tests go to the API.** Test connection in CareCredit and PaySimple Setup, and the new **Test connection** in Transworld Setup, call
  `testSystemProgramLink` with the typed values (or the stored ones). Podium's "use the service" box and computer name, and CareCredit's
  job computer and **Run on this computer**, are removed; each window says the OpenPMS API does the work.
- **The practice's own identifiers.** Podium's new **Integration name** and CareCredit's **Partner code** are required, with no default;
  blank, Open Dental's (`opendental`, `1065`) or unprintable is refused and never shown as the practice's (`ProgramLinkRules`).
- **CareCredit:** every page (QuickScreen, Apply, Lookup, Purchase, Refund, the admin and report pages, the self-service link) is opened
  from `openCareCreditPage`'s `PageUrl` (refused unless it is on the hosted-page host); closing the page pulls the result back
  (`pullbackCareCreditResponse`); the payment window takes the purchase's note and fee from the answer and clears an unused payment with
  `clearCareCreditResponsePayment`; CareCredit Transactions' Reprocess and Acknowledge call `reprocessCareCreditBatches` and
  `acknowledgeCareCreditErrors`. The Synchrony client (`CareCreditApiClient`, `ICareCreditApiClient`), the jobs (`CareCreditJobs`), the
  credentials, the tested-settings fingerprint and the job rows of `CareCreditSettings` moved to the API with their tests; the program keeps
  the reads (merchant numbers, the stored results, the location rule) and the destination check for a user without the permission.
- **Where a refund comes from:** the request for a refund's page says which window asks (`Source`: `TransactionList` from CareCredit
  Transactions, `Payment` from the payment window), so that the API can ask the permission that window asks. It is sent only to an API that
  lists the feature `CareCreditPageSource` on `/carecredit/pages`; an older one gets the request without it (`CareCreditPageSource.cs`).
- **PaySimple:** desk transactions (sale, authorization, void, return, saved cards, the missing customer) are unchanged. **Check ACH
  statuses now** starts `checkPaySimpleAchPayments` and shows the run's summary when it ends (up to 90 seconds; otherwise Workflow, Runs);
  the payment window's **Check ACH status** calls `checkPaySimpleAchPayment`; the webhook review lists and deletes through the API.
  `PaySimpleAchStatusSync` moved to the API with its tests.
- **Transworld:** the A/R Manager's **Send** calls `sendTransworldPlacements` (with the question about accounts that were placed before, `sent_before`) and **Update Status** `updateTransworldAccountStatus`
  (`ArManager`); a payment plan for a placed account in the Account module sends the suspend message with `updateTransworldAccountStatus`
  (`SS`, `AccountModule`). The connection checks (opening the A/R Manager, before a send) test each clinic through the API; a host key
  refusal still offers Setup, SSH Host Keys. A refusal is known by the test's `FailureCode` `host_key_refused` (specification `bb690c5`,
  `ProgramLinkRules.IsHostKeyRefused`), never by the wording of its `Message`; an answer without a `FailureCode` is a generic failure, its
  `Message` shown as it is. `TsiTransLogs.ValidateClinicSftpDetails` checks only that the link is filled in, and
  `SuspendGuar` is gone. The program makes no SFTP connection to Transworld.
- **A feature the API does not list** (`Podium`, `CareCredit`, `PaySimple`, `PaySimpleAchStatus`, `Transworld` on `/programlinks`)
  refuses that link's moved actions with a message to update the API; there is no fallback (owner, 2026-12-05).
- **The API's answers staff act on** are shown as the API words them: credentials missing or refused (`credentials_missing`,
  `credentials_rejected`, CareCredit's also during its refusal cooldown), Transworld's missing collection billing type, and the
  link not usable; any other refusal is shown after the action's name (`ProgramLinkRules.GetRefusalText`).
- **Alerts:** the Alerts window's Open learns `/carecredit/responses` (CareCredit Transactions), `/payments/<n>` (the payment) and
  `/programlinks/<n>` (the program link's setup).
- **HL7's sending application** (MSH-3 of the HL7 definitions' messages, and MSH-3 and PID-3.4 of the EHR messages) is a setting,
  `Hl7SendingApplication` in the program's settings, defaulting to "Open PMS"; **Setup > Advanced Setup > HL7** edits it (Setup
  permission), so an interface that expects Open Dental's name can keep it. CDAnet's software ID "OD1" stayed then; since 2027-01-01 the practice types in the one its network gives it ([CANADA-LS7](CANADA-LS7.md)).

## Tests

- `tests/OpenPmsApiTests/ProgramLinksTests.cs` (new, 16) against the fake API's program links (`FakeProgramLinksApi.cs`): the identifier
  rule, credentials sent write-only and their states, tests with typed or stored values, a host key refusal by `FailureCode` and never by
  `Message`, the status line, a feature not listed refused
  without a request, the API's refusal text, CareCredit's page request, purchase, pullback, clear, acknowledge and reprocess, PaySimple's
  ACH run and one payment's check, the webhooks, Transworld's placements, status updates and summary.
- `AlertListTests.OpenTarget_ProgramLinkResources` (new): the three resources, and malformed ones refused whole.
- `tests/EhrTests/Hl7SendingApplicationTests.cs` (new, 3): the default and the fallback, what HL7 cannot carry, every site reading the
  setting, CDAnet unchanged, HL7 Defs saving it.
- Adjusted: `CareCreditFacadeTests` (the reads and the destination check), `CareCreditConfigTests` (the partner code's problem), the
  CareCredit database tests (no credential rows; the merchant numbers and the one-payment claim kept), `PaymentWindowRulesTests`
  (CareCredit's button follows the link), the PaySimple tests, `FoundationLayoutTests`, `BridgesDllRemovedTests`, the SSH host key tests
  (Transworld's tests are the API's) and `ProgressWinCancelMessageTests`.
- Moved to the API with the code (the service's design, section 12, ports them): `CareCreditApiClientTests`, `CareCreditJobsTests`, the
  facade's prefill, pullback and connection tests, the database tests of the secret, the batch day, the job computer, the batch's
  merchant numbers and two pollers' payment, and `PaySimpleAchStatusSyncTests`.
- Layout: the snapshot rewritten for the four windows; the grid rules pass. Gallery G-OS-VENDOR: Podium, CareCredit, PaySimple and
  Transworld Setup and HL7 Defs, before and after at 100% and 150%, and the windows filled with fictional values (`OsVendorGallery`,
  `OPMS_UI_OSVENDOR_GALLERY_STATE=filled`). Approved by the owner (2026-12-12, "Approve"; the after pictures are rows of
  [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).

How-to: [Connect Podium, CareCredit, PaySimple and Transworld](../how-to/connect-podium-carecredit-paysimple-and-transworld.md).
