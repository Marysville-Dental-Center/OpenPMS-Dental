# Clearinghouse automation, the program's part (CH-AUTO)

**Status: designed 2026-12-16; the owner answered section 8 the same day. Parts A and B are built (CH-AUTO-1,
[port note](../port-notes/CH-AUTO-1.md)); part C is built (CH-AUTO-2, [port note](../port-notes/CH-AUTO-2.md)), its attachment entries
opening part D's window; part D is built (CH-AUTO-3, [port note](../port-notes/CH-AUTO-3.md)); part E is not built (the claims move ships in this release);
part F is built (CH-AUTO-4, [port note](../port-notes/CH-AUTO-4.md)); part G is built (CH-AUTO-5, [port note](../port-notes/CH-AUTO-5.md)).**

The effort's design is the API's: OpenPMS-Dental-API-Service `docs/clearinghouse-automation.md` (e24d341), decided by the owner on
2026-12-16, with `docs/report-import.md` and `docs/claims-move.md`. Its goal, in the owner's words: "Our high level goal is to be as
automatic as possible", and for each setting, "ask why it should be setting?". This document is the program's part of it (that design's
part 5, item 4): what changes in Open PMS - Dental, what the API must serve for it, and what the owner still decides.

| Part | What | Waits for |
|---|---|---|
| A | Reports the API imports itself: Get Reports, the report thread and the event stream leave them to it | built (CH-AUTO-1); the program checks the API's `ReportImport` feature |
| B | The Clearinghouses window for the OpenPMS API connection: only what it uses, its fixed values read-only | built (CH-AUTO-1) |
| C | One work list for everything that needs a person (the owner's decision 11): the Alerts window, grown | built (CH-AUTO-2) |
| D | The attachment prompt when a procedure is completed | built (CH-AUTO-3), on the API's `ProcedureAttachments` (specification `adece29`, OpenPMS-Dental-API-Service `1e672f8`) |
| E | A delivery the API retried by itself and confirmed: the claim marked Sent by the program's Sent rule | not built: the claims move ships in this release (section E) |
| F | The mailings marked mailed when every packet printed (the API's C5) | built (CH-AUTO-4), on `markClearinghouseMailingMailed` (CH-MAIL's) |
| G | A failure's kind and what it waits for, in Claims to Send (the API's C2) | built (CH-AUTO-5), on the delivery part's `FailureClass` and `WaitingFor` (specification `f3cf0ed`) |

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
- **The report thread and the event stream** (`FormOpenDentalThreads`, `FormOpenDentalEvents`) go through `RetrieveReports`, so they too
  leave these reports to the API: with both features served they list the waiting reports and fetch none, so no report computer is needed
  for this connection. Other clearinghouses are unchanged, and the report computer still retrieves theirs.
- **Get Reports** (`FormClaimReports.butRetrieve_Click`) no longer requires a report folder for the OpenPMS API connection, which has none
  (the setup window blanks it). Before, the button said "Clearinghouse report path is invalid" for that connection, so its reports could not
  be picked up by hand (the API's defect D3). With both features served, the button says "The OpenPMS API imports this clearinghouse's
  reports itself." and fetches nothing.
- **The report computer's settings** (Clearinghouses: the report computer, its interval or time, and "Receive Reports by Service") are the practice's, not one connection's. They still serve the other clearinghouses, so they stay.
  With both features served, Clearinghouses says under them: "The OpenPMS API imports its own reports; these settings are for the other
  clearinghouses." (the API's D4 asked to hide them for this connection; they belong to none, so the line takes that place, as the
  clearinghouse session accepted on 2026-12-16. With the claims setting of section 6 off and the API serving claims, only the OpenPMS API
  connection is offered, and they are hidden then: [claims-move-program.md](claims-move-program.md), section 5.) The window asks the API in the background when it opens, so it never waits for it.
- **Ships with the API's job**: a program older than this release still imports what it lists, and the job and that program could both
  import a report listed between the program's list and its acknowledgement, so the two ship together, as `EraPosting` did.

**Tests:** the list with each feature served or not, and with neither (`ReportImportTests`); the Clearinghouses line
(`ClearinghouseApiSetupTests`). **Gallery:** Clearinghouses with the line, at 100% and 150% (G-CH-AUTO).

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
- **The layout stays:** the band ISA02 and ISA04 leave at the top of the X12 group stays blank, as the other areas this connection leaves
  blank did in the approved CH-API gallery; moving the group's rows up for one connection and back for another is more layout code than a
  blank band is worth.

**Tests:** which controls are shown, hidden and read-only for the connection and for another one, and a clinic's edit
(`ClearinghouseApiSetupTests`). **Gallery:** Edit Clearinghouse with the OpenPMS API connection, before and after, at 100% and 150%
(G-CH-AUTO).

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

**Decided (owner, 2026-12-16, question 1: "Grow Alerts (Recommended)"):** the work list *is* the Alerts window, grown. The specification
(`f3cf0ed`) gives each `WorkflowAlert` an `Action` (`OpenDelivery`, `OpenMailing`, `OpenClaim`, `OpenEra`, `OpenTask`,
`CompleteAttachments`, and the existing `OpenIntervention`, `OpenPayer`), its numbers in `ActionKeys` (`DeliveryNum`, `MailingNum`,
`ClaimNum`, `EtransNum`, `TaskNum`, `ProcNum`, `PatNum`; the alert's own `TaskNum` means something else), and `For` (`ProvNum` and/or
`UserNum`); `listWorkflowAlerts` filters by `ProvNum`. The new codes: `clearinghouse_delivery.<DeliveryNum>`,
`clearinghouse_mailing.<MailingNum>`, `era_not_posted.<EtransNum>`, `unpaid_claim.<ClaimNum>`, `attachments_needed.<ProcNum>`,
`report_waiting.<adapter>.<reason>`, `clearinghouse_worker_down`, `site_down.<adapter>` (kind `ProviderDown`),
`report_import_failed.<ReportNum>` and `clearinghouse_unset`.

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

The other way (question 1, B), a new **Work List** window with its own feed, was not chosen.

**Built (CH-AUTO-2, [port note](../port-notes/CH-AUTO-2.md)), on the specification `adece29`, with no feature flag:**

- **Open** goes by the alert's `Action` and the number it needs from `ActionKeys`: `OpenDelivery` to Claims to Send on the delivery's row
  (looked for in Held, then in Failed), `OpenMailing` to To mail on the mailing, `OpenClaim` to Edit Claim (with `ClaimView`), `OpenEra` to the ERA's window,
  `OpenTask` to the task (`ActionKeys.TaskNum`, not the alert's own `TaskNum`); `OpenIntervention` and `OpenPayer` by `Resource`, as
  before. An alert with no `Action`, one this build does not know, or one without its number keeps the Open it had. An entry that no
  longer waits in Claims to Send is said so there. `CompleteAttachments` (`ProcNum`, with `PatNum` or else the procedure's patient) opens
  part D's window, Attachments for the Claim (`FormProcedureAttachments.ShowForProcedures`), where anyone may save a draft and the
  procedure's provider completes them.
- **For** is a column between From and Description: the provider's abbreviation, the user's name, or both; blank for anyone and for the
  program's alerts.
- **Mine**, under Resolve, shown with an OpenPMS API address and unticked when the window opens: only the workflow alerts for the signed-in
  user (`For.UserNum`) or the user's provider (`For.ProvNum` = the user's `ProvNum`); the provider's are read with `listWorkflowAlerts`'
  `ProvNum` and joined with the list read for everyone, each checked again in the program. The program's alerts and the update notice
  name nobody and are not in Mine.

## D. The attachment prompt when a procedure is completed

The owner decided (2026-12-16): the program asks at completion, in the chart, when the provider completes a procedure whose code needs
X-rays or a narrative by the payer's rules, with the suggested pre-op images of that tooth and an empty box for the narrative; anything
skipped goes to the work list; and the claim cannot be sent until the provider completes them (the API refuses with `409
attachments_incomplete`, for every send, with no "send anyway").

**Decided (owner, 2026-12-16):** question 2 "Provider only", question 3 "Newest, last 12 months (Recommended)", question 4 "Both
(Recommended)". The specification (`f3cf0ed`) serves it as the feature `ProcedureAttachments` on `/procedurelogs`:
`getProcedureAttachments`, `putProcedureAttachments` and `completeProcedureAttachments` under `/procedurelogs/{ProcNum}/Attachments`, the
state `NotNeeded`, `Needed`, `Draft` or `Completed`, the event `procedureattachments.updated`; completing is refused with
`403 not_procedure_provider` unless the user's provider is the procedure's; `retryClearinghouseDelivery` and `sendClearinghouseDelivery`
refuse with `409 attachments_incomplete`, naming the procedures; a batch's waiting claim is accepted, its parts held, and goes by itself
once completed; several narratives go into one claim in the claim's procedure order.

- **When:** after a procedure is set complete in the Chart module (Set Complete, Edit Procedure's Complete, an appointment set complete),
  **only when the user completing it is the procedure's treating provider** (`userod.ProvNum` = the procedure's `ProvNum`, each procedure
  on its own), for each completed procedure with insurance whose code the patient's primary or secondary payer needs attachments or a
  narrative for (`getClearinghousePayerAttachmentRequirements`, CH-ATTACH; the API's B10 fills its rules), both payers' needs asked once.
  A procedure someone else completes goes straight to the work list, for its provider. Nothing is asked when no code needs anything, when
  the API cannot be reached (the claim then waits in the work list), or for a procedure without insurance.
- **The window: Attachments for the Claim** (one window, the procedures completed together in it):
  - each procedure needing something, with what its payer needs ("Radiographs", "Narrative", "Periodontal chart"...), in the API's words;
  - the patient's pictures as Attach Images shows them (FB-4c's `ThumbnailPicker` and `ClaimAttachPictures`: dated, with their tooth
    numbers); ticked as suggestions, the newest of each kind (bitewing, periapical, panoramic) of the procedure's teeth, taken before its
    date and within the last 12 months; the provider changes the choice. **The API picks them** (`SuggestedDocNums` of
    `getProcedureAttachments`: the kind from the picture's description, then its mount's, then its folder's name, anything else a
    periapical), and the window ticks exactly those while nothing is chosen, so the window and the API agree; the program classifies no
    picture itself;
  - the narrative box, empty: the provider writes it; nothing is generated, and nothing leaves the office;
  - **Complete**, **Save Draft** and **Later**.
  - Changed by PROC-ATTACH-UX ([procedure-attachments-flow.md](procedure-attachments-flow.md), built): the procedures on one tooth (or
    area) with one date and provider that wait for the provider share one row, one choice and one narrative (separable); the procedures
    that need nothing are not listed; a preview of the picture, ticks, what the payers need with the choice on screen, the line and
    **Refresh** when no X-ray is suggested, the narrative with spell check and Quick Paste. The API's suggestions are of the last 12 months
    up to now (today included), whatever the procedure's date (the specification's answer of 2026-12-19).
- **Who completes:** only the user linked to the procedure's treating provider, who is the only one asked. From the work list, anyone may
  open the window and **Save Draft** (an assistant may pick the images and type a draft); **Complete** is the provider's (the API refuses
  anyone else with `403 not_procedure_provider`).
- **Kept by the API:** the choice, the narrative, who completed it and when (the claims area is the API's in this effort, and a procedure
  has no claim yet when it is completed). The claim made for the procedure carries them (its `claimattach` rows and narrative), copied once,
  as the program makes the claim; the API writes the completion's security log (ProcComplEdit, under the provider), the program none.
- **Later, or a draft:** the procedure goes to the work list as "Waiting for the provider's attachments", for that provider; Open opens
  the same window.
- **Edited after completion:** the attachments or the narrative changed in Edit Claim reopen the gate until the provider completes them
  again (the API's rule); Edit Claim says so above its attachments (not built yet: with the claims move, the API's gate).

**As built (CH-AUTO-3):**

- Every completion path reaches the prompt: the business layer raises `InventoryTracking.ProcCompleted` for every procedure completed in
  the program (Procedures.Insert and Update, the Middle Tier's appointment paths), inventory tracking on or off; `MaterialsUsedL` collects
  the user action's procedures and, after the Materials used panel, calls `ProcedureAttachmentsPromptL`, which reads off the UI thread and
  opens the window once per patient, only for the signed-in user's own procedures billed to insurance whose state is `Needed` or `Draft`.
  The payers' needs are the API's (each payer's `Required` and `Recommended` in the procedure's read), not read again from CH-ATTACH's
  operation.
- **Later** closes the window; closing with an unsaved change asks whether to keep it as a draft (Yes saves, No drops it, Cancel stays).
  The API's suggestions count as unsaved until Save Draft or Complete, but closing without touching them asks nothing.
- The claim's copy (`ClaimL.CreateClaim`, right after `AccountModules.CreateClaim`, before the missing-data check): each Completed
  procedure's images, each once, as Attach Images writes them, and the narratives joined by a line break in the claim's line order. A
  preauthorization and a Canadian secondary claim made by CDAnet (`Canadian.cs`, straight into `AccountModules.CreateClaim`) carry
  nothing. An image the API names that is not the claim's patient's is refused, and staff are told how many were not attached.
  Attachments that can't be read from the API are not on the claim, which is made all the same; staff are told so once for all the claims of
  the action.

## E. A delivery the API retried by itself (the API's C2)

**Not built (decided by the clearinghouse session, 2026-12-16):** the claims move ships in this release. With the legacy claims setting
(section 6) off, the API owns the claim and marks it Sent itself; with it on, the API does not retry a delivery by itself, so nothing is
left for the program to mark. The proposal is kept below for the record.

Since f86a7954f a Retry from Claims to Send marks the claim Sent, as the send path does ([clearinghouse-followups.md](clearinghouse-followups.md),
section 10). With the API's C2, a failure that never reached the payer is retried by the API itself; the claim stays the program's to write.

**Proposed (not built):**

- When the program reads a confirmed delivery the API retried by itself (its event `clearinghouse.delivery.updated`, and the catch-up on
  every connect), it marks the claim Sent by the same rule: unless Received or Hold for In Process, `S` and `DateSent` the day the API's
  retry went (the delivery's own time, not the day the program reads it), `DateSentOrig` kept.
- **Once, whichever computer reads it first:** the update is a compare-and-set (only a claim not already at that status and date), and the
  Claim Send security log ("Claim sent again by the OpenPMS API (automatic retry).", user 0) is written only by the computer whose update
  changed the row. Every computer that is signed in hears the event, so it cannot be one computer's job.
- **Catch-up after downtime:** a computer that connects lists the confirmed deliveries the API retried since the oldest one not yet
  marked, so a retry confirmed while no computer was running is marked at the next start.
- With the claims setting of section 6 off, the API writes the claim itself and this part is not used.

## F. The mailings marked mailed when every packet printed (the API's C5)

The API's design (C5) leaves printing and its answer to staff, and makes the mailing follow the answer: "Marking mailed follows the answer,
dated that day, unless staff type another date." Before, staff answered "Did every packet print?" and then marked the same packets mailed
with **Mark Mailed...**, a second step for the same act.

- **Yes** to "Did every packet print?" records each printed packet as printed (`markClearinghouseMailingPrinted`), then as mailed that day
  with no tracking number (`markClearinghouseMailingMailed`), and its claim as printed in its history, as Mark Mailed does
  (`OpenPmsApiClaimsToSend.MarkPrintedAndMailed`). A packet whose print the API refused (a cancelled one) is not mailed; the API's words
  are shown.
- **No** records nothing, as before.
- **Mark Mailed...** stays, unchanged, for a packet left Printed (printed before this release, or its mailing refused) and for another date
  or a tracking number on such a one. A packet marked mailed leaves To mail, so a tracking number for a packet printed by Print is not
  recorded: for one, staff answer No and use Mark Mailed with it (it takes a waiting packet too).
- The window looks the same (its buttons and its line under them are unchanged), so there is no gallery.

## G. A failure's kind and what it waits for (the API's C2)

The API decides what kind of failure an electronic part had from what it saw (`ClearinghouseFailureClass`: `SiteDown`, `WorkflowFault`,
`WorkerFault`, `Undecided`, `NeedsPerson`, `PayerRefused`, `MayBeWithPayer`) and says what the part waits for before it goes again by itself
(`WaitingFor`: `Site`, `WorkflowFix`, `WorkerRestart`; for a held part `Attachments` or `Person`). `RecentClaimsCheck` is no retry (below). Software retries only
while the API owns the claims area; then `WaitingFor` says so, and staff need do nothing for that claim. While the program owns the area
(Legacy Open Dental claims on, or no `ClaimsLegacyProgram` row, or the owner unreadable), the API never sets `Site`, `WorkflowFix` or
`WorkerRestart` and clears them on every failed part (confirmed by the clearinghouse session, 2026-12-16; OpenPMS-Dental-API-Service
`c8c54d2`), so the program's words never promise a retry that will not come.

- **Claims to Send's Reason** (Held and Failed) starts with the class in the program's words, then what the part waits for, then the API's
  own reason as before (`OpenPmsApiClaimsToSend.GetReasonText`). The part is the first failed one, else a held one waiting for its
  attachments. A class or wait this build does not know, `Person` (the Held state says it), and a failure recorded before the field
  existed add nothing, so such a row reads as before.
- **Retry's "Why it failed"** says the same.
- The words are the program's, translated; the API's reason is not. Values are matched exactly against the known ones.
- **A claim that may be with the payer** (2026-12-24; specification `51261e6`; port note
  [MAY-BE-WITH-PAYER](../port-notes/MAY-BE-WITH-PAYER.md)): `RecentClaimsCheck` is several looks over some days, and a claim that is not found
  is not known to be missing, so such a claim is never sent again by software. The reason says that it may be with the payer, that it is
  being looked for and when the next look is, or that it was not found, and to ask the payer first; every way to send it again warns.
- `FailureEvidence`, `WorkerVersion` and `AutoRetries` are for the developer's alert and the API's own decisions; the program does not show
  them.

## 6. The claims move's setting: the program's notes

The claims move ([claims-move-program.md](claims-move-program.md), CLAIMS-MOVE) moves the claims area to the API whole, with one setting,
**Legacy Open Dental claims** (`ClaimsLegacyProgram`, a row of the program's `forksetting`, written off by step 2026121651): off, the API
owns the area and every claims, payment and estimate writer calls it; on, the program keeps it with its other connections. The notes
below were taken up there (the setting, its Setup and the Clearinghouses list in CLAIMS-MOVE-1):

1. **It meets a standing rule.** "An area moved to the API switches with its release ... with no setting or switch" (owner, 2026-12-05;
   CLAUDE.md). The owner's words in the claims-move design ask for a setting, so the owner's decision supersedes that rule for the claims
   area; the claims-move brief records it in owner-questions.md and changes the rule's line in CLAUDE.md, in the same piece of work.
2. **Part E is not needed.** The claims move ships in this effort's release: the API writes the claim itself with the setting off, and
   does not retry by itself with it on (section E).
3. **Switching while work is in flight**: the design refuses it (`409 claims_in_flight`). The program's Setup shows that refusal in the
   API's words and keeps the old value.
4. **One owner per database, read on every request**: the program reads the setting from its cache, so a changed value reaches every
   computer through the preferences' signal, as other settings do; the API reads it from the database itself.

## 7. What the program needs from the API

The specification has these since OpenPMS-Dental-API `f3cf0ed` (CH-AUTO; the claims move's stage 1 is `6631242`), with the shapes in
sections C and D; the table is the request as it was made.

| For | Shape (the specification decides the names) |
|---|---|
| A | the feature `ReportImport` on `/workflow/jobs` in the capabilities |
| C | the new alert kinds raised and resolved by the API, each with: its reason (words for staff), its **action** (one of a fixed list: `OpenDelivery`, `OpenMailing`, `OpenClaim`, `OpenEra`, `OpenTask`, `CompleteAttachments`, and the existing `OpenIntervention`, `OpenPayer`), the numbers the action needs (`DeliveryNum`, `MailingNum`, `ClaimNum`, `EtransNum`, `TaskNum`, `ProcNum`, `PatNum`), and **For** (`ProvNum` or `UserNum`, or none) on `listWorkflowAlerts`, filterable by `ProvNum` |
| D | **read** the attachments a procedure needs and holds: `getProcedureAttachments(ProcNum)` → what the payer needs for its code, the images chosen (`DocNum`s), the narrative, the state (`Needed`, `Draft`, `Completed`) and who completed it when; **save** a draft: `putProcedureAttachments(ProcNum, {DocNums, Narrative})`; **complete**: `completeProcedureAttachments(ProcNum)`, refused (`403`) unless the signed-in user is linked to the procedure's treating provider; the claim's gate `409 attachments_incomplete` naming the procedures; an event when an entry changes |
| E | on a delivery part: whether the API retried it by itself (`RetriedBy: Api`) and when it went; `listClearinghouseDeliveries` filterable by `State=Confirmed`, `RetriedBy=Api` and `ConfirmedSince` for the catch-up |

## 8. Questions for the owner

Answered by the owner on 2026-12-16 (relayed by the clearinghouse session): 1 "Grow Alerts (Recommended)", 2 "Provider only", 3 "Newest,
last 12 months (Recommended)", 4 "Both (Recommended)" ([owner-questions.md](../decisions/owner-questions.md)). The questions as asked:

1. **The work list: grow the Alerts window (A, recommended), or a new Work List window (B)?** Section C.
2. **The attachment prompt: at every completion in the chart, or only when the user completing is the treating provider** (an assistant
   completing it would then see nothing, and the procedure would go straight to the work list)? Recommended: at every completion, with
   Complete only for the provider.
3. **The suggested images: those of the procedure's teeth taken within how long before the procedure** (no limit, a year, the last
   exam's)? Recommended: the newest of each kind (bitewing, periapical, panoramic) for those teeth, from the last 12 months.
4. **The payer whose rules count: the primary only, or also the secondary** (a secondary claim goes after the primary is paid)?
   Recommended: both, asked once at completion.

## Build plan

- **Part A and B** (one package, CH-AUTO-1, built): the code above, its tests, the gallery G-CH-AUTO, the how-to's setup section and Get
  Reports, the release notes. A targeted run (`OpenPmsApiTests`, `UiRefreshTests`, `NoHqTests`).
- **Part E**: not built (section E).
- **Part G** (CH-AUTO-5, built): the code above, `FailureClassTests`, the gallery G-CH-AUTO-5 (Claims to Send's Failed at 100% and 150%,
  the two Retry questions), the how-to's "Claims to send" and "Retry a failed claim" and its picture, the release notes. A targeted
  run (`OpenPmsApiTests`, `UiRefreshTests`, `NoHqTests`).
- **Part F** (CH-AUTO-4, built): the code above, its tests in `MailingsApiTests`, the how-to's "Print the claims to mail", the release
  notes. A targeted run (`OpenPmsApiTests`, `UiRefreshTests`, `NoHqTests`).
- **Part C** (CH-AUTO-2, built): the code above, its tests (`WorkListTests`, `AlertsWorkListTests`), the gallery G-CH-AUTO-2, the how-to's
  "Work through the work list", the release notes; Open on an attachment entry opens part D's window.
- **Part D** (CH-AUTO-3, built): the window, the prompt, the claim's copy, their tests (`ProcedureAttachmentsTests`,
  `ProcedureAttachmentsWindowTests`, `ProcedureAttachmentsClaimDbTests`), the gallery G-CH-AUTO-3, the how-to's "Attachments chosen when
  the procedure is completed", the release notes. A targeted run (`OpenPmsApiTests`, `UiRefreshTests`, `BCLAIMTests`, `InventoryTests`,
  `ImagingTests`, `M2CLAIMRCVTests`, `BINBTests`, `NoHqTests`, `AttributionTests`).
