# Clearinghouse automation, the program's part (CH-AUTO)

**Status: designed 2026-12-16. Parts A, B and E are being built; parts C and D wait for the API's operations and for the owner's answers
(section 8).**

The effort's design is the API's: OpenPMS-Dental-API-Service `docs/clearinghouse-automation.md` (e24d341), decided by the owner on
2026-12-16, with `docs/report-import.md` and `docs/claims-move.md`. Its goal, in the owner's words: "Our high level goal is to be as
automatic as possible", and for each setting, "ask why it should be setting?". This document is the program's part of it (that design's
part 5, item 4): what changes in Open PMS - Dental, what the API must serve for it, and what the owner still decides.

| Part | What | Waits for |
|---|---|---|
| A | Reports the API imports itself: Get Reports, the report thread and the event stream leave them to it | the API's `ReportImport` feature (built there; nothing to wait for here: the program checks the feature) |
| B | The Clearinghouses window for the OpenPMS API connection: only what it uses, its fixed values read-only | nothing |
| C | One work list for everything that needs a person (the owner's decision 11) | the owner's choice of window (question 1); the API's work items as alerts (section 7) |
| D | The attachment prompt when a procedure is completed | the API's attachment gate and its operations (section 7); the owner's answers (questions 2 to 4) |
| E | A delivery the API retried by itself and confirmed: the claim marked Sent by the program's Sent rule | the delivery's new field (section 7) |

The claims area's move to the API (`docs/claims-move.md` in the API's repository) is the next brief; section 6 has the program's notes on
its setting.

## A. Reports the API imports itself (REPORT-IMPORT)

The API's `ReportImport` job imports every waiting report of its clearinghouse but the ERAs, which `EraPosting` already imports (OS-BILLING).
Until now these reports waited for the one computer named in `ClaimReportComputerName`, and a new database names none, so they waited for
nobody. The program's part, as the API's design lists it:

- **`ClearinghouseApiClient.IsReportImportServed()`**: the feature `ReportImport` on `/workflow/jobs`, read with the capabilities once per
  client, as `IsEraPostingServed` is.
- **`OpenPmsApiClearinghouse.RetrieveReports`**: with it served, the list keeps no type the API imports (every type but `Remittance835`);
  with `EraPosting` also served, nothing is left, and no report is fetched. The log says how many reports were left to the API.
- **The report thread and the event stream** (`FormOpenDentalThreads`, `FormOpenDentalEvents`) skip the OpenPMS API clearinghouse when the
  API serves both features, so no report computer is needed for it. Other clearinghouses are unchanged, and the report computer still
  retrieves theirs.
- **Get Reports** (`FormClaimReports.butRetrieve_Click`) no longer requires a report folder for the OpenPMS API connection, which has none
  (the setup window blanks it). Before, the button said "Clearinghouse report path is invalid" for that connection, so its reports could not
  be picked up by hand (the API's defect D3). With both features served, the button says "The OpenPMS API imports this clearinghouse's
  reports itself." and fetches nothing.
- **The report computer's settings** (Clearinghouses: the report computer, its interval or time, and "Receive Reports by Service"; Setup's
  Enterprise page: the same check box) are the practice's, not one connection's. They still serve the other clearinghouses, so they stay.
  With both features served, Clearinghouses says under them: "The OpenPMS API imports the OpenPMS API clearinghouse's reports itself; these
  settings are for the other clearinghouses." (the API's D4 asked to hide them for this connection; they belong to none, so the line takes
  that place. With the claims setting of section 6 off, only the OpenPMS API connection is offered, and they are hidden then.)
- **Ships with the API's job**: a program older than this release still imports what it lists, and the job and that program could both
  import a report listed between the program's list and its acknowledgement, so the two ship together, as `EraPosting` did.

**Tests:** the list with each feature served or not; the thread's and the stream's skip; Get Reports without a folder for the connection,
and its line with both features served. **Gallery:** Clearinghouses with the line, at 100% and 150%.

## B. The Clearinghouses window for the OpenPMS API connection (the API's part 4 F)

Edit Clearinghouse already hides the login, password, folders, client program and location for this connection, and names this computer's
API connection in their place (CH-API). Now:

- **Hidden, for this connection only:** ISA02, ISA04, ISA16, the data and segment separators, Modem Port, Payors, the ERA Behavior list
  (nothing reads it for this connection: the API's ERA posting follows the practice's policy), and the clinics' overrides of the row.
- **Shown read-only:** the receiver ID and its qualifier (ISA07, ISA08), GS03, ISA15 and the claim format. They are set by the update's
  step (2026121401) and by choosing the connection (`OpenPmsApiClearinghouse.ApplySetup`); a value typed over them only breaks the
  connection.
- **The clinics' overrides:** with clinics on, the connection is the practice's one row: a clinic's edit opens the headquarters row
  read-only, with the line "One OpenPMS API connection serves every clinic." The sender is the practice (the API's part 4 F, "Derived").
- **Other clearinghouses are unchanged.**

**Tests:** which controls are shown, hidden and read-only for the connection and for another one; the window on the layout grid at 100% and
150% (`GridRulesTests`). **Gallery:** Edit Clearinghouse with the OpenPMS API connection, before and after, at 100% and 150%.

## C. One work list for everything that needs a person (decision 11)

The owner decided: "One work list in the program ... Yes, in this release". Each entry gives its reason and the one action that settles
it, and leaves the list when its cause clears. What it gathers:

- Claims to Send's Held, Failed and To mail;
- the clearinghouse's alerts that need a person (a payer's site, a payer's values);
- the ERAs not posted;
- the unpaid-claim follow-up tasks;
- claims waiting for their provider's attachments (part D).

**The program already has one such list: the Alerts window** (ALERTS-ONE, owner 2026-12-11: "one alert list, in the Alerts menu"). It
holds the API's alerts beside the program's, each with **Open**, which goes to the window that settles it, and an API alert resolves itself
when its cause clears. The rule "one window for one job" (ui-organization U12) argues against a third list beside it and Claims to Send.

**Proposed (question 1):** the work list *is* the Alerts window, grown:

- The API raises one alert, `NeedsPerson`, for each thing that needs a person, and resolves it when its cause clears. The held and
  failed deliveries, the mailings to print, the ERAs not posted, the unpaid claims to follow up and the claims waiting for attachments
  become alerts, beside the ones the API raises already. No new list in the program and no second feed: the program lists what
  `listWorkflowAlerts` returns, as now.
- Each alert names its action (section 7), and **Open** goes there: Claims to Send on the delivery's row, Edit Claim, the ERA,
  the task, the attachment prompt. One action per entry, as the owner asked.
- The window gets a **For** column (the provider or user an entry waits for; blank when anyone may act) and a **Mine** filter, so a
  provider sees what waits for them.
- **Alerts (n)** counts them, as it counts the API's alerts now.
- **Claims to Send stays** as the place where Held, Failed and To mail are acted on, in bulk (several mailings printed at once, a payer's
  held claims sent together). The work list leads to it; it does not copy its buttons.

The other way (question 1, B) is a new **Work List** window with its own feed, and the Alerts window left for the program's own alerts.
It needs a new list operation, and a person then has two lists to watch. Not recommended.

## D. The attachment prompt when a procedure is completed

The owner decided (2026-12-16): the program asks at completion, in the chart, when the provider completes a procedure whose code needs
X-rays or a narrative by the payer's rules, with the suggested pre-op images of that tooth and an empty box for the narrative; anything
skipped goes to the work list; and the claim cannot be sent until the provider completes them (the API refuses with `409
attachments_incomplete`, for every send, with no "send anyway").

**Proposed:**

- **When:** after a procedure is set complete in the Chart module (Set Complete, Edit Procedure's Complete, an appointment set complete),
  for each completed procedure with insurance whose code the patient's primary payer needs attachments or a narrative for
  (`getClearinghousePayerAttachmentRequirements`, CH-ATTACH; the API's B10 fills its rules). Nothing is asked when no code needs anything,
  when the API cannot be reached (the claim then waits in the work list), or for a procedure without insurance.
- **The window: Attachments for the Claim** (one window, the procedures completed together in it):
  - each procedure needing something, with what its payer needs ("Radiographs", "Narrative", "Periodontal chart"...), in the API's words;
  - the patient's pictures as Attach Images shows them (FB-4c's `ThumbnailPicker` and `ClaimAttachPictures`: dated, with their tooth
    numbers), those of the procedure's teeth taken before its date ticked as suggestions; the provider changes the choice;
  - the narrative box, empty: the provider writes it; nothing is generated, and nothing leaves the office;
  - **Complete**, **Save Draft** and **Later**.
- **Who completes:** only the user linked to the procedure's treating provider (`userod.ProvNum` = the procedure's provider). Anyone else
  sees **Save Draft** and **Later** only: an assistant may pick the images and type a draft, and the provider completes it.
- **Kept by the API:** the choice, the narrative, who completed it and when (the claims area is the API's in this effort, and a procedure
  has no claim yet when it is completed). The claim made for the procedure carries them (its `claimattach` rows and narrative), and the
  security log gets the completion.
- **Later, or a draft:** the procedure goes to the work list as "Waiting for the provider's attachments", for that provider; Open opens
  the same window.
- **Edited after completion:** the attachments or the narrative changed in Edit Claim reopen the gate until the provider completes them
  again (the API's rule); Edit Claim says so above its attachments.

## E. A delivery the API retried by itself (the API's C2)

Since f86a7954f a Retry from Claims to Send marks the claim Sent, as the send path does ([clearinghouse-followups.md](clearinghouse-followups.md),
section 10). With the API's C2, a failure that never reached the payer is retried by the API itself; the claim stays the program's to write.

**Proposed:**

- When the program reads a confirmed delivery the API retried by itself (its event `clearinghouse.delivery.updated`, and the catch-up on
  every connect), it marks the claim Sent by the same rule: unless Received or Hold for In Process, `S` and `DateSent` the day the API's
  retry went (the delivery's own time, not the day the program reads it), `DateSentOrig` kept.
- **Once, whichever computer reads it first:** the update is a compare-and-set (only a claim not already at that status and date), and the
  Claim Send security log ("Claim sent again by the OpenPMS API (automatic retry).", user 0) is written only by the computer whose update
  changed the row. Every computer that is signed in hears the event, so it cannot be one computer's job.
- **Catch-up after downtime:** a computer that connects lists the confirmed deliveries the API retried since the oldest one not yet
  marked, so a retry confirmed while no computer was running is marked at the next start.
- With the claims setting of section 6 off, the API writes the claim itself and this part is not used.

## 6. The claims move's setting: the program's notes

The next brief moves the claims area to the API whole, with a new preference, **Legacy Open Dental claims** (`ClaimsLegacyProgram`,
default off): off, the API owns the area and every claims, payment and estimate writer calls it; on, the program keeps it with its other
connections. Notes for that design, not built here:

1. **It meets a standing rule.** "An area moved to the API switches with its release ... with no setting or switch" (owner, 2026-12-05;
   CLAUDE.md). The owner's words in the claims-move design ask for a setting, so the owner's decision supersedes that rule for the claims
   area; the claims-move brief records it in owner-questions.md and changes the rule's line in CLAUDE.md, in the same piece of work.
2. **Part E is short-lived.** If the claims move ships in this effort's release, the API writes the claim itself (with the setting off),
   and part E serves only a practice with the setting on, where the API's own claims jobs do nothing. Part E is worth building only if the
   move ships later than this effort.
3. **Switching while work is in flight**: the design refuses it (`409 claims_in_flight`). The program's Setup shows that refusal in the
   API's words and keeps the old value.
4. **One owner per database, read on every request**: the program reads the preference from its cache, so a changed value reaches every
   computer through the preference's signal, as other preferences do; the API reads it from the database itself.

## 7. What the program needs from the API

| For | Shape (the specification decides the names) |
|---|---|
| A | the feature `ReportImport` on `/workflow/jobs` in the capabilities |
| C | the new alert kinds raised and resolved by the API, each with: its reason (words for staff), its **action** (one of a fixed list: `OpenDelivery`, `OpenMailing`, `OpenClaim`, `OpenEra`, `OpenTask`, `CompleteAttachments`, and the existing `OpenIntervention`, `OpenPayer`), the numbers the action needs (`DeliveryNum`, `MailingNum`, `ClaimNum`, `EtransNum`, `TaskNum`, `ProcNum`, `PatNum`), and **For** (`ProvNum` or `UserNum`, or none) on `listWorkflowAlerts`, filterable by `ProvNum` |
| D | **read** the attachments a procedure needs and holds: `getProcedureAttachments(ProcNum)` → what the payer needs for its code, the images chosen (`DocNum`s), the narrative, the state (`Needed`, `Draft`, `Completed`) and who completed it when; **save** a draft: `putProcedureAttachments(ProcNum, {DocNums, Narrative})`; **complete**: `completeProcedureAttachments(ProcNum)`, refused (`403`) unless the signed-in user is linked to the procedure's treating provider; the claim's gate `409 attachments_incomplete` naming the procedures; an event when an entry changes |
| E | on a delivery part: whether the API retried it by itself (`RetriedBy: Api`) and when it went; `listClearinghouseDeliveries` filterable by `State=Confirmed`, `RetriedBy=Api` and `ConfirmedSince` for the catch-up |

## 8. Questions for the owner

1. **The work list: grow the Alerts window (A, recommended), or a new Work List window (B)?** Section C.
2. **The attachment prompt: at every completion in the chart, or only when the user completing is the treating provider** (an assistant
   completing it would then see nothing, and the procedure would go straight to the work list)? Recommended: at every completion, with
   Complete only for the provider.
3. **The suggested images: those of the procedure's teeth taken within how long before the procedure** (no limit, a year, the last
   exam's)? Recommended: the newest of each kind (bitewing, periapical, panoramic) for those teeth, from the last 12 months.
4. **The payer whose rules count: the primary only, or also the secondary** (a secondary claim goes after the primary is paid)?
   Recommended: both, asked once at completion.

## Build plan

- **Part A and B** (one package, CH-AUTO-1): the code above, its tests, the Edit Clearinghouse gallery, the how-to's setup section and
  Get Reports, the release notes. A targeted run (`M2CLAIMFORMTests`, `OpenPmsApiTests`, the window checks).
- **Part E** (CH-AUTO-2), once the delivery's field is in the specification, and only if the claims move ships later (section 6, note 2).
- **Parts C and D** (CH-AUTO-3, CH-AUTO-4), after the owner's answers and the API's operations; each with its gallery and how-to.
