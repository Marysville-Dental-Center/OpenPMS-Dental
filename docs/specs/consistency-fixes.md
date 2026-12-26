# The consistency audit's fixes: delivery state, payer values, the insurance check's time, one alert list, one payer list

Status (2026-12-12): **design, decided** (the owner's answers in section 7); all five built: CH-DELIVERY (section 1), CH-PAYERCARRIER (section 2, the program side), INSCHECK-TIME (section 3, the program side), ALERTS-ONE (section 4) and PAYERS-ONE (section 5) ([port note CH-DELIVERY](../port-notes/CH-DELIVERY.md), [port note CH-PAYERCARRIER](../port-notes/CH-PAYERCARRIER.md), [port note INSCHECK-TIME](../port-notes/INSCHECK-TIME.md), [port note ALERTS-ONE](../port-notes/ALERTS-ONE.md), [port note PAYERS-ONE](../port-notes/PAYERS-ONE.md)). Five packages, one per finding of the consistency audit that the owner decided on 2026-12-11
([owner-questions.md](../decisions/owner-questions.md#the-consistency-audit-eight-answers-2026-12-11)): "all recommended for the fixes".
The findings needing no decision (F3, F5) are fixed already and F8 needs no change; F4's answer (the [PreAuth] marker keeps a code only
the secondary carrier lists) is a change of its own. This document is F1, F2, F6, F9 and F10.

It follows the clearinghouse designs ([CH-API](clearinghouse-openpms-api.md), [HELD-CLAIMS](held-claims.md),
[follow-ups](clearinghouse-followups.md)), the workflow design ([API mode](openpms-api-mode.md) 3.7) and the UI rules
([ui-organization.md](ui-organization.md), U1 to U12). The API's text referred to is the specification OpenPMS-Dental-API `62d1955`, the
commit the program was pinned to when this was written (`tools/api-client/spec-pin.txt`; F7 moved the pin to `0c97d67`).

The rules applied throughout: claims are a database area, so the claim row stays the program's and everything about it stays on the
database path (owner, 2026-12-10); a value has one home and other components derive from it (common rules, "one authoritative home"); one
program designed as a whole (owner, 2026-12-07, U12); an API change is written from here into the specification repository with a design
for the service (owner, 2026-12-04). No package changes the schema: no fork table, no change to Open Dental's tables.

## Contents

1. [F1: a claim's delivery state in Edit Claim and the outstanding claims (CH-DELIVERY)](#1-f1-a-claims-delivery-state-in-edit-claim-and-the-outstanding-claims-ch-delivery)
2. [F2: the carrier is the one place for a payer's address and tax ID (CH-PAYERCARRIER)](#2-f2-the-carrier-is-the-one-place-for-a-payers-address-and-tax-id-ch-payercarrier)
3. [F6: the insurance check at the time set in Scheduled Processes (INSCHECK-TIME)](#3-f6-the-insurance-check-at-the-time-set-in-scheduled-processes-inscheck-time)
4. [F9: one alert list, in the Alerts menu (ALERTS-ONE)](#4-f9-one-alert-list-in-the-alerts-menu-alerts-one)
5. [F10: one payer list, Clearinghouse Payers (PAYERS-ONE)](#5-f10-one-payer-list-clearinghouse-payers-payers-one)
6. [Build plan](#6-build-plan)
7. [Questions](#7-questions)

## 1. F1: a claim's delivery state in Edit Claim and the outstanding claims (CH-DELIVERY)

**The problem.** With the API as the clearinghouse, `Eclaims.SendBatch` marks every claim of a batch Sent as soon as the API takes the batch
(`OpenPmsDentalBusiness/Eclaims/Eclaims.cs:194-200`, then `:222-240`, `Etranss.SetClaimSentOrPrinted`). The API then delivers each claim,
holds it for a person (`Held`), queues it for mail, or fails it with a reason; the program shows that only in Claims to Send
(`OpenPmsDentalBusiness/Eclaims/OpenPmsApiClaimsToSend.cs`). Edit Claim (`OpenPmsDental/Forms/FormClaimEdit.cs`) and the Outstanding
Insurance Claims window (`OpenPmsDental/Forms Reports/FormRpOutstandingIns.cs`) say Sent. Staff who "resend" a held claim by setting it back to
Waiting to Send make a second copy, and the how-to's advice for a failed claim (print it from Insurance Claims,
`docs/how-to/send-claims-through-the-openpms-api.md:69-70`) does not work: a Sent claim is not in Insurance Claims' list.

**The owner (2026-12-11):** "Edit Claim and the outstanding claims show the OpenPMS API's delivery state (Held, Failed, To mail), with
Send again on a failed claim."

**What staff see.**

- **Edit Claim**, for a claim the program sent through the API (its newest Claim Sent history entry was made by a clearinghouse whose
  connection is the OpenPMS API): a **Delivery** row in the status column, under Date Sent and Resend (a fork element inside Open Dental's
  window, U11; placed on the layout grid, the window never shrinks):

  ```
  Claim Status  [Sent              v]
  Date Sent     [12/07/2026] [Resend]
  Delivery      Failed: the payer's site refused the subscriber ID
                [Claims to Send] [Send Later] [Send Now]
  ```

  The text, from the claim's newest delivery: **Held: waiting in Claims to Send**; **Failed:** and the first failed part's reason as the
  API wrote it (shown as text, 300 characters at most); **To mail: waiting in Claims to Send**; **Mailed**; **Sending** (Pending or
  Sent); **Delivered** and the payer's claim number when there is one; **Cancelled**. Not found: **Not known to the OpenPMS API**. The API not
  answering: **Unknown:** and its message. No ClaimSend or ClaimView: the row says which permission is needed (U8). **Claims to Send**
  (one in-context shortcut, U5) opens that window on the view holding the claim (Held, To mail or Failed); shown for those three states.
- **Send Again** (only on Failed; ClaimSend, the click says if it is missing) asks first, quoting the reason: "<reason> If the claim is on the
  payer's site already, do not send it again: the payer would get it twice. Put the claim back to Waiting to Send?" **Yes** sets the
  window's Claim Status to Waiting to Send; OK saves it as any status change is saved (the program's write, database path), with a security
  log line "Delivery <DeliveryNum> failed at the OpenPMS API; set to Waiting to Send to send again." The claim is then in Insurance Claims,
  to send again or print. Send Again does not send by itself: staff choose how (question 1). Renamed **Send Later**, with **Send Now** beside
  it (2026-12-21; [CH-SENDNOW below](#ch-sendnow-send-later-and-send-now-2026-12-21)).
- **A held or queued claim is not resent by accident.** Changing Claim Status from Sent to Waiting to Send, **Resend** and **Send** ask first
  when the newest delivery is Held, To mail or Sending:
  - Held: "This claim waits in Claims to Send. Send it from there: sending it again here gives the payer two copies when the held one is
    sent." **Open Claims to Send** / **Change anyway** / **Cancel**.
  - To mail: "This claim waits to be printed and mailed by the OpenPMS API." **Cancel the mailing and continue** (`cancelClearinghouseMailing`,
    reason "Sent again from Edit Claim", key `opms-mail{MailingNum}-Cancel`, as Claims to Send's Cancel Mailing) / **Cancel**.
  - Sending: "The OpenPMS API is sending this claim now." **Change anyway** / **Cancel**.
  - The state could not be read: "The delivery could not be checked: <message>." **Change anyway** / **Cancel**.
- **Outstanding Insurance Claims** (Reports > Standard, and Insurance Claims' history toolbar, **Outstanding Claims**) gains a display field
  **Delivery** (Open Dental's display fields for the window, category `OutstandingInsReport`): **Held**, **Failed**, **To mail**, blank
  for anything else or a claim not sent through the API, **Unknown** with the reason as the cell's tool tip when the API did not answer.
  It is in the window's default fields; a practice that chose its own adds it in Setup > Display Fields (display field rows are the
  practice's; no step adds one). Sorting by the column brings the claims waiting on a person together.
- **Claims to Send**, Failed: its line changes from "send it another way (a printed claim from Insurance Claims)" to "open the claim
  (double-click) and press Send Again; it is then in Insurance Claims to send again or print". A failed delivery whose claim was sent again
  since shows **Sent again** in its State column (the claim's newest delivery is not this one). (CH-SENDNOW changes the line again.)

**The data.** The one record of "where the claim is" is the API's delivery (the API is the clearinghouse); the claim row stays the program's
(Claim Status, Date Sent, the etrans history), written only by the program. Nothing is stored; nothing changes in the schema.

**The API part.** Existing operations only: `listClearinghouseDeliveries` with `ClaimNum` (newest first, `Limit=1`) and with `State`
(`Held`, `Failed`), `listClearinghouseMailings` (Waiting and Printed), `cancelClearinghouseMailing`; all in the pinned specification and in
`tools/api-client/operations.txt` already. The outstanding window reads three lists once per fill (Held, Failed, mailings; page by page, at
most 2000 each, as CH-MAIL) and matches by `ClaimNum`; for a claim found under Failed it reads that claim's newest delivery
(`ClaimNum`, `Limit=1`, at most 200 such reads a fill, beyond which the cell says Failed) so a claim sent again since is not shown as
Failed. A filter for each claim's newest delivery would make that one call (question A1); not needed to build.

**The program.**

- `OpenPmsDentalBusiness/Eclaims/OpenPmsApiClaimDelivery.cs` (new, business layer, `#nullable enable`): `IsSentThroughApi(listEtrans,
  funcCommBridge)`; `GetState(ClearinghouseDelivery?)` to a `ClaimDeliveryState` (kind, text, `DeliveryNum`, `MailingNum`, reason);
  `GetResendQuestion(state)` (the question and its choices, or none); `GetOutstandingCells(held,failed,mailings,newest)` (ClaimNum to
  the cell text); `MakeSendAgainLogText`. No window code in it.
- `ClearinghouseApiClient.ListDeliveries(state)` gains `claimNum` and `limit` (same operation).
- `FormClaimEdit.cs`: the Delivery row read off the UI thread after load (`Task.Run`, results applied with `BeginInvoke`), read again on
  the event stream's `clearinghouse.delivery.*` and `clearinghouse.mailing.*` while open (API-EVENTS' subscriber); Send Again; the guard in
  `comboClaimStatus_SelectionChangeCommitted`, `butResend_Click` and `butSend_Click`; the log line on save.
- `FormRpOutstandingIns.cs`: the `Delivery` field filled inside the existing `ProgressWin` action; `DisplayFields` lists it for
  `OutstandingInsReport` (available and default).
- `OpenPmsApiClaimsToSend.cs`: `MessageFailedInfo` and the Sent again state.
- The how-to's Failed line, its "Claims to send" section, the release notes.

**Built** (2026-12-11): [port note CH-DELIVERY](../port-notes/CH-DELIVERY.md), with where the build differs from this section.

### CH-SENDNOW: Send Later and Send Now (2026-12-21)

The owner asked why Send Again sent "the old iteration of the claim, instead of the new saved claim". It does not: it only puts the claim
back to Waiting to Send, and the claim goes, as saved, with the next claims sent from Insurance Claims. Claims to Send's **Retry** is what
sends the failed claim file again as it was (CH-RETRY). Asked what Send Again should do, the owner answered: "Can you rename the button to
what it actually does, and add another buttons to trigger immediate send"
([owner-questions.md](../decisions/owner-questions.md#ch-sendnow-send-later-and-send-now-2026-12-21)).

- **Send Later** is Send Again renamed, doing the same. Its question now ends: "Put the claim back to Waiting to Send? Nothing is sent now:
  the claim, as you save it, goes with the next claims sent from Insurance Claims."
- **Send Now** (new, beside it, shown and enabled as Send Later; ClaimSend) asks, quoting the reason: "If the claim is on the payer's site
  already, do not send it again: the payer would get it twice. Save your changes and send the claim now?" **Yes** sets Claim Status to
  Waiting to Send as Send Later does, then sends as the window's **Send** sends: the claim is checked and saved with the window's changes
  (Send Later's log line written after that save), then sent as a new claim file built from what was saved, never the failed batch, and the
  window closes. A check that stops the send (a missing value, a carrier that takes no e-claims) leaves the window open with Claim Status
  Waiting to Send, for Save or Cancel.
- **Claims to Send**, Failed: the line says Retry sends the claim "again as it was sent", and that a claim changed since is opened and sent
  with Send Now, or Send Later to send it from Insurance Claims.
- No new place: the two buttons are in the Delivery row ([ui-organization.md](ui-organization.md), row 53), on one row with Claims to Send.
- Tests: `tests/OpenPmsApiTests` `ClaimDeliveryApiTests` (both questions quote the reason and warn of a second copy; Send Later's says
  nothing is sent now; Claims to Send's line). Gallery G-CH-SENDNOW: Edit Claim's Delivery row, the two questions and Claims to Send's
  Failed line, before and after, at 100% and 150%. Port note [CH-SENDNOW](../port-notes/CH-SENDNOW.md).

**Tests.** `tests/OpenPmsApiTests` (`HeldClaimsApiTests`, `FakeClearinghouseApi.Held.cs`): each state's text, a failed part's reason
bounded, the newest delivery by `ClaimNum`, the guard's question per state, Cancel Mailing's body and key, the outstanding cells from the
three lists and the per-claim read, Sent again, the API not answering, no permission. `tests/BCLAIMTests`: Send Again's status change
saved with its log line and the etrans history kept. **Gallery:** yes: Edit Claim (each state) and Outstanding Insurance Claims at 100% and
150%, audited before the owner sees it.

## 2. F2: the carrier is the one place for a payer's address and tax ID (CH-PAYERCARRIER)

**The problem.** The paper claim the program prints takes the carrier's address (`OpenPmsDental/Forms/FormClaimPrint.cs:342`,
`:537-545`). Edit Payer lets staff untick **Use the carrier's address** and type another, kept only by the API
(`OpenPmsDentalBusiness/Eclaims/OpenPmsApiPayers.cs:82-87`, `:263-276`; `OpenPmsDental/Forms/FormClearinghousePayerEdit.cs:118,167,218`), which
the API's mailings use. The tax ID likewise: `carrier.TIN` (`OpenPmsDentalBusiness/Data Interface/Carriers.cs:686`, filled by 834 imports,
`OpenPmsDental/Logic/EtransL.cs:542`; no box in Edit Carrier) beside Edit Payer's `TaxId` (`OpenPmsApiPayers.cs:91,327-334`). And how a
carrier's claims go is decided twice: Edit Carrier's **Send Electronically** (`OpenPmsDental/Forms/FormCarrierEdit.cs:60-61,285`) and
Edit Payer's channel order (`FormClearinghousePayerEdit.cs:91,124,224`).

**The owner (2026-12-11):** "Edit Carrier is the one place for a payer's address and tax ID (typed in Edit Payer only for a payer with no
carrier); a carrier's Send Electronically and the payer's channels are linked, not merged."

**What staff see.**

- **Edit Payer**, a payer with carriers: the address and tax ID are shown read only, as the carriers have them, each with **Edit
  Carrier...** opening Edit Carrier for the carrier the value comes from (shown again when it closes). **Use the carrier's address** goes.
  A payer with no carrier (one the practice added for fax or mail) types both, as today.

  ```
  Carriers          Sample Dental Plan, Sample Dental Plan PPO        [Carriers...]
                    Sample Dental Plan PPO: claims printed in the office (Edit Carrier: Don't Send Claims Electronically)
  Claims address    PO Box 0000, Springfield, ST 00000                 [Edit Carrier...]
                    A claim is mailed to its own carrier's address.
  Tax ID            00-0000000 (from Sample Dental Plan)               [Edit Carrier...]
  ```

  When the carriers hold different tax IDs, the line says so and names the one used. Adding carriers to a payer that has a typed address
  or tax ID asks first, showing them: "This payer's address and tax ID will come from its carriers in Edit Carrier. Copy anything you still
  need into Edit Carrier." Then they are cleared.
- **Edit Carrier** (Open Dental's window; the owner approved the change, U11): a **Tax ID** box (`carrier.TIN`, nine digits, shown
  `00-0000000`, logged like the carrier's other fields); and, when the API is the dental clearinghouse and this computer has an API address,
  a line under **Send Electronically**: "Claims sent electronically go to the OpenPMS API, which sends each one electronically, by fax or by
  mail as the payer's channel order says." with **Payer...**, opening Edit Payer for the payer that serves this carrier
  (`listClearinghousePayers?CarrierNum=`). None: "No payer serves this carrier yet: the OpenPMS API makes one when a claim with its
  electronic ID is sent; a carrier without one is added in Clearinghouse Payers." Send Electronically itself is unchanged (not merged).

**The data.** `carrier.Address*` and `carrier.TIN` are the one record (the program's, the database); the API derives a payer's mailing
address and tax ID from them for a payer with carriers, and keeps its own only for a payer without. No schema change (`carrier.TIN`
exists).

**The API part** (specification change, OpenPMS-Dental-API `openapi/clearinghouse.yaml`; then a design for the service):

- `ClearinghousePayer` gains, read only: `AddressFrom` (`Carrier`, `Payer`, `None`) and `TaxIdFrom` (same), and `TaxIdInUse`
  (`^[0-9]{9}$` or null). `TaxId` stays the practice's own value (null for a payer with carriers). The `Mail` channel's `Address` is the
  one in use (as today). Feature `CarrierValues` on `/clearinghouse/payers`.
- `createClearinghousePayer` and `updateClearinghousePayer`: a non-null `Address` or `TaxId` for a payer that has carriers after the request
  is `422` with code `from_carrier` ("A payer with carriers takes its claims address and tax ID from its carriers."); null is always taken.
- A mailing (`ClearinghouseMailing.Address`) goes to the claim's own carrier's address when it is complete, else the first of the payer's
  carriers (by `CarrierNum`) with a complete one; with none, the `Mail` channel is `Down` with `StateDetail` "No carrier of this payer has a
  complete address; set it in Edit Carrier." The tax ID in use is the first carrier (by `CarrierNum`) with a nine-digit `TIN`.
- When a payer gains carriers (by an update or by the service's own assignment from electronic IDs), its own `Address` and `TaxId` are
  cleared. When the cleared value differed from the carriers', the service raises a `NeedsPerson` workflow alert, code
  `payer_values_from_carrier.<PayerNum>`, `Resource` `/clearinghouse/payers/{PayerNum}`, its `Detail` the dropped address and tax ID (no
  patient data), so staff copy what is right into Edit Carrier. The same once, at the deploy of the change, for every payer with carriers
  and its own values (question 4).
- The service reads `carrier` as it does for "Use the carrier's address" today; it never writes it.

**The program.** It needs no regenerated client: it computes what Edit Payer shows from the practice database (it has the carriers) and
never sends a typed address or tax ID for a payer with carriers, which today's API already takes as the carriers' (null address; `TaxId`
falls back to the carriers' `TIN`).

- `OpenPmsApiPayers.cs`: `PayerEdit` gains the carriers' address and tax ID and their source; `Validate` refuses typed values for a payer
  with carriers; `MakeUpdate` sends `Address` and `TaxId` as null when carriers are added and never a value while carriers are linked;
  `GetCarrierValues(listCarriers)` (the address used, the tax ID used, whether the carriers differ; replaced in F2b by the API's values in
  use, below) and `GetNotSentElectronically`.
- `FormClearinghousePayerEdit.cs`: the read-only rows, Edit Carrier..., the question on adding carriers, the carriers' Send Electronically
  line. `422 from_carrier` shown in the API's words.
- `FormCarrierEdit.cs`: Tax ID (validation in `Carriers`, compared on digits as `Carriers.cs:686` finds by it); the line and Payer...
  (logic in a business helper: is the API the dental clearinghouse, the payer for a carrier).
- The how-to's payer section, the release notes.

**Tests.** `tests/OpenPmsApiTests` (`PayersApiTests`): no `Address` or `TaxId` sent for a payer with carriers; both cleared when carriers are
added; a practice-added payer keeps its typed ones; the carrier values chosen (complete address, differing tax IDs); `422`. `tests/M2CARRIERTests`:
the Tax ID saved, refused when not nine digits, logged. **Gallery:** yes: Edit Payer (with and without carriers) and Edit Carrier (Tax ID,
the line) at 100% and 150%.

**Built** (2026-12-12, the program side, [port note CH-PAYERCARRIER](../port-notes/CH-PAYERCARRIER.md)), with the choices the code needed:
the address and the tax ID in their boxes, read only, each with a line naming the carrier it comes from; the lines under Carriers always there (claims follow the electronic ID, A2; the carriers with
another electronic ID; those printed in the office); Edit Carrier's line read off the UI thread after Load, **Payer...** shown only when a
payer serves the carrier and hidden when Edit Carrier is opened from Edit Payer; a tax ID Edit Carrier did not change kept as stored. The
client was regenerated at the specification's `0f4313d`. **F2b** (2026-12-12, same port note): at the specification's `9b81d96` Edit Payer
shows the address and tax ID in use as the API gives them (`AddressInUse`, `TaxIdInUse`, the carrier each comes from, `AddressesDiffer`,
`TaxIdsDiffer`; service `503604e`), and the program's own copy of the rule is gone; carriers chosen and not yet saved show "shown after
Save", and a service without the feature `CarrierValuesInUse` "shown once the OpenPMS API is updated", never a value worked out by the program.

## 3. F6: the insurance check at the time set in Scheduled Processes (INSCHECK-TIME)

**The problem.** Setup > Advanced Setup > **Scheduled Processes** schedules **Ins Verify Batch** and edits its five options
(`OpenPmsDental/Forms/FormScheduledProcesses.cs:17-22,78-83`; `OpenPmsDentalBusiness/TableTypes/ScheduledProcess.cs:41-42`). With the API as
the eligibility clearinghouse the program's batch does nothing (`OpenPmsDentalBusiness/Data Interface/InsVerifies.cs:614-620`): the API's
`InsuranceCheck` job verifies on its own schedule, and does not do **Create adjustments** or **Change insurance history**
([CH-API](clearinghouse-openpms-api.md) section 5). Moving the time or ticking those boxes changes nothing, with no word in the window.
(Nothing in this program runs the window's rows anyway: Open Dental's service, which ran them, is not shipped; question 5.)

**The owner (2026-12-11):** "the API runs its daily insurance check at the time set in Scheduled Processes."

**What staff see.** With the API as the default eligibility clearinghouse and an API address on this computer:

```
Scheduled Processes
  The OpenPMS API runs Ins Verify Batch at the times set here (Workflow Setup turns it on or off).
  Scheduled Action    Frequency to Run   Time To Run   Time of Last Run
  Ins Verify Batch    Daily              5:00 AM       12/11/2026 5:00 AM   (the API's last run)
  ...
  [x] Check annual max   [x] Check deductible   [ ] Change effective dates
  [ ] Create adjustments   [ ] Change insurance history   (greyed)
      The OpenPMS API does not do these two yet.
```

- **Time of Last Run** of the Ins Verify Batch rows is the API job's `LastRunAt` (`listWorkflowJobs?JobType=InsuranceCheck`; Workflow
  Setup; without it the cell is blank and the line says Workflow Setup shows it). Add, Edit and Delete of rows are unchanged: several rows
  are several times a day.
- No Ins Verify Batch row: the line says "No time is set: the OpenPMS API runs no insurance check until one is added." (question 2).
- **Create adjustments** and **Change insurance history** are disabled with that line while the API does not list them as features (below);
  each comes back when it does.
- The API not serving the feature yet (`PracticeSchedule`): the line says "The OpenPMS API runs Ins Verify Batch on its own schedule
  (Setup > Manage > Workflow)." and nothing else changes.
- In **Workflow Setup**, the InsuranceCheck job's schedule is read only, "Set in Setup > Advanced Setup > Scheduled Processes", with a
  button opening that window (the link back, U12).

**The data.** The `scheduledprocess` rows are the one record of when (the program's, written only by the program); the API reads them.
No schema change.

**The API part** (specification change, `openapi/workflow.yaml`; then a design for the service):

- The `InsuranceCheck` job type's description: its schedule is the practice's: daily at the time of day of each `scheduledprocess` row with
  `ScheduledAction` `InsVerifyBatch` and `FrequencyToRun` `Daily`, practice time, read from the practice database before each scheduling
  decision (a change applies within a minute); with no such row it does not run on a schedule (`NextRunAt` null; `runWorkflowJob` still
  runs it). It never writes `scheduledprocess` (one writer; `LastRanDateTime` stays the program's column, unused by it). Feature
  `PracticeSchedule` on `/workflow/jobs`.
- `WorkflowJob` gains read-only `TriggerFrom` (`Job`, `Practice`; default `Job`). For `Practice`, `Trigger.Schedule` shows the derived
  schedule; `createWorkflowJob` and `updateWorkflowJob` with a `Trigger` carrying a `Schedule` for such a job are `422` code
  `trigger_from_practice` ("This job runs at the times set in the program's Scheduled Processes.").
- With no row, a `NeedsPerson` alert, code `insurance_check_no_time`, "The insurance check has no time: set one in Setup > Advanced Setup >
  Scheduled Processes.", resolved on its own when a row appears (question 2).
- Features `InsBatchVerifyCreateAdjustments` and `InsBatchVerifyChangeInsHist` on `/workflow/jobs`, listed only once the job does what
  that preference asks.
- `docs/coverage.md`'s `scheduledprocess` row: read by the InsuranceCheck job for its times; written by the program.

**The program.**

- `OpenPmsDentalBusiness/Api/Workflow/InsuranceCheckSchedule.cs` (new): `GetView(isApiEligibility,hasAddress,capabilities,job,rows,canSeeJobs)`
  returns the line, the last-run cells and which boxes are enabled; no window code.
- `FormScheduledProcesses.cs`: the line, the cells, the boxes (the read of the job off the UI thread).
- `FrmWorkflow` job form (WpfControlsOD): the schedule read only for `TriggerFrom` `Practice`, with the button.
- The client regenerated at the new pin (`TriggerFrom`); `listWorkflowJobs` is in `operations.txt` already.
- The how-to [Use the Workflow window](../how-to/use-the-workflow-window.md) and the clearinghouse how-to's eligibility section; the release
  notes; CH-API section 5's sentence on the schedule.

**Tests.** `tests/INSVERIFYTests` (`ClearinghouseApiDbTests`): `GetView` for each case (API or not, the feature served or not, no row, two
rows, no Workflow Setup, the two features). `tests/OpenPmsApiTests` (`WorkflowFormTests`): the job form's read-only schedule and the `422`.
**Gallery:** yes: Scheduled Processes (with and without the API, no row) and the job form at 100% and 150%.

**Built** (2026-12-12, the program side, [port note INSCHECK-TIME](../port-notes/INSCHECK-TIME.md)), with the choices the code needed:
lines for the cases not named here (no API address, the API not reached, while reading, no job, the job off), and "Open PMS does not run
Recall Sync or Statements." in every case (question 5); the window 56 px taller, the line at its top; the job form's schedule line and
**Scheduled Processes...** under the fields, the trigger taken out of the form (nothing of it drawn or sent), and a settings schema that
names no setting drawing no `{}` box; the last run in practice time; `GetView`'s tests in their own class without the database. The pin was
already at the specification's `0f4313d` (moved by CH-PAYERCARRIER), so the client was not regenerated. The job form is gated on the job's
`TriggerFrom` (an older service's job keeps its schedule editor), Scheduled Processes on the feature `PracticeSchedule`.

## 4. F9: one alert list, in the Alerts menu (ALERTS-ONE)

**The problem.** Two homes for "something needs a person": the **Alerts (n)** menu (Open Dental's `alertitem`: maintenance due and
overdue, `OpenPmsDentalBusiness/Misc/Maintenance/MaintAlerts.cs:18,49-80`; low stock and expiry; PREDET-2's alerts still being cleared,
`OpenPmsDentalBusiness/Data Interface/PredetPreAuths.cs:241`) and the toolbar's **Workflow alerts (n)** opening the Workflow window's Alerts
tab (the API's: a predetermination not sent, a failed delivery, a payer's site that needs a person; [ui-organization.md](ui-organization.md)
#7, `OpenPmsDental/Main Modules/FormOpenDentalWorkflow.cs:106-136`). The split follows the technology, not the job (U7, U12).
[API mode](openpms-api-mode.md) 3.7.1 kept them apart because the two kinds behave differently; this design keeps those differences on
the row and joins the list.

**The owner (2026-12-11):** "one alert list, in the Alerts menu."

**Built** (2026-12-11): [port note ALERTS-ONE](../port-notes/ALERTS-ONE.md).

**What staff see.**

- **Alerts (n)** counts both: the user's unread program alerts, as today, plus the API's open (not acknowledged) alerts, the same for every
  user (owner, 2026-11-29: "All see, Setup acknowledges"). Red when n is above 0, as today. When the API's alerts cannot be read, the
  count is the program's followed by "?" ("Alerts (2?)") and the window says why; after the session ended, "sign in again". It is read at
  the program's alert interval and at once on `workflow.alert.*` (API-EVENTS), as the toolbar count is today.
- **The toolbar's Workflow alerts (n) goes** (U4: one of the program's three counts freed).
- **The Alerts window** (Open Dental's `FormAlerts`, changed with the owner's approval, U11) lists both:

  ```
  Alerts
  +--------+------+----------+-------------------------------------------------+
  | Alert# | Read | From     | Description                                     |
  |   41   |  X   | Program  | Maintenance due: sterilizer spore test          |
  |   W7   |      | Workflow | Claim delivery failed (Error, 3 times)          |
  |   W9   | Ack  | Workflow | A payer's site needs a person (Warning)         |
  +--------+------+----------+-------------------------------------------------+
  [detail of the selected alert]
  [Open] [Mark Read] [View Details] [Delete] [Acknowledge] [Resolve]
  ```

  **From**: Program or Workflow. A workflow row's **Read** says **Ack** once acknowledged (it stays listed until resolved, as the API
  lists it). The buttons act on the selected row as its kind allows:

  | Button | Program alert | Workflow alert |
  |---|---|---|
  | Open | Open Dental's target, as today | What it points to: a payer's site needing a person opens **Payer Site Needs a Person** (CH-INTERVENE's Respond); a failed delivery opens **Claims to Send** on Failed; a payer (`/clearinghouse/payers/{n}`) opens **Edit Payer**; a job or run opens **Workflow** on Runs (or **Workflow Setup** on the job) |
  | Mark Read, Acknowledge | Marked read for this user | `acknowledgeWorkflowAlert`, with an optional note, for everyone (Workflow Setup; the click says if it is missing) |
  | View Details | As today | The alert's detail, as the Workflow window shows it |
  | Delete | As today | Disabled (a workflow alert is resolved, not deleted) |
  | Resolve | Disabled | `resolveWorkflowAlert` with an optional note (Workflow Setup) |

- **The Workflow window's Alerts tab goes**; the daily Workflow window keeps Runs and History (Manage > Workflow, the Family module's
  Workflow history). [ui-organization.md](ui-organization.md) #6, #7 and #39 change with it (the Respond entry moves to the Alerts window).

**The data.** Each alert stays where it is kept: the program's in `alertitem` and `alertread`, the API's in the API (its owner). The list
joins them on screen only. No schema change.

**The API part.** Existing operations only: `listWorkflowAlerts`, `getWorkflowAlert`, `acknowledgeWorkflowAlert`, `resolveWorkflowAlert`, and
CH-INTERVENE's intervention operations. No change; one question on what a failed delivery's alert points to (A4).

**The program.**

- `OpenPmsDentalBusiness/Api/Workflow/AlertList.cs` (new): `GetMenuText(programUnread,WorkflowAlertStatus)`; `GetRows(listAlertItems,
  listAlertReads,listWorkflowAlerts)` (one row type with its kind, number, read or acknowledged, description, severity); `GetActions(row,
  WorkflowAccess)`; `GetOpenTarget(WorkflowAlert)` from its `Kind` and `Resource` (intervention, failed deliveries, payer, run, job, none),
  using `OpenPmsApiInterventions.GetInterventionNum`. Text from the API bounded as `WorkflowView.Clean` does.
- `FormOpenDental.cs` (`AddAlertsToMenu`, `menuItemAlerts_Click`, `FormAlerts_Click`): the sum, the "?" state, the workflow rows' actions.
  `FormOpenDentalWorkflow.cs`: the poll stays (`WorkflowAlertMonitor`, same thread and interval) but feeds the menu; the toolbar button and
  its click go.
- `FormAlerts.cs`: the From column, the detail box, Resolve, the buttons enabled per row (`GetActions`).
- `FrmWorkflow` (WpfControlsOD) and `WorkflowEntry.GetTabs`: the Alerts tab removed; the API mode design's 3.7.1 paragraph on the toolbar
  count rewritten.
- The how-to [Use the Workflow window](../how-to/use-the-workflow-window.md) (alerts move to the Alerts menu), the clearinghouse how-to's
  Respond steps, the release notes, `entry-points.tsv`.

**Tests.** `tests/OpenPmsApiTests` (`WorkflowEntryTests`, a new `AlertListTests`): the menu text (counts, "99+", "?", sign in again), the rows
merged and ordered, each button per kind and permission, the open target from each `Resource`, acknowledge and resolve against
`FakeWorkflowApi`, the Alerts tab gone. `tests/WindowChecksTests` and `tests/UiRefreshTests` (layout, the main toolbar without the count).
`-Mode Full` at the gate (UI). **Gallery:** yes: the menu, the Alerts window with both kinds, the main toolbar, the Workflow window without
Alerts, at 100% and 150%.

## 5. F10: one payer list, Clearinghouse Payers (PAYERS-ONE)

**The problem.** **Setup > Family / Insurance > Payer IDs** (`OpenPmsDental/Main Modules/FormOpenDentalMenus.cs:275`, `FormElectIDs`, table
`electid`) lists the payer IDs carriers pick their electronic ID from (Insurance Plan's **Search IDs**, `OpenPmsDental/Forms/FormInsPlan.cs:1319`,
and the payer names beside the ID, `:773`). **Clearinghouses > Payers** (`FormClearinghousePayers`, the API's) lists the payers the API
reaches, with their IDs and carriers. A payer added to one is not in the other; staff have two payer lists.

**The owner (2026-12-11):** "one payer list, Clearinghouse Payers, when the API is the clearinghouse." (The question: "Payer IDs stays for
other clearinghouses and links to it.")

**What staff see.** When the API is the default dental clearinghouse and this computer has an API address (local facts at sign-in, U8):

- **Setup > Family / Insurance > Payer IDs** opens **Clearinghouse Payers**, the one list (U12; Open Dental's menu item keeps its name and
  place, U11 with the owner's approval). Clearinghouses > Payers stays as its shortcut (U5).
- **Clearinghouse Payers** gains a **Medicaid** column, and **Other clearinghouses' payer IDs...**, opening Open Dental's Payer IDs window,
  shown when a clearinghouse other than the API is set up (the medical default, for example).
- **Edit Payer** gains **Medicaid payer** (the 837's Medicaid provider ID, `ElectIDs.IsMedicaid`, `OpenPmsDentalBusiness/X12/X837_5010.cs:2340,2997`):
  saved to the program's `electid` rows of the payer's IDs (a row added for an ID that has none: payer ID, the payer's name, the API's
  connection), with CarrierEdit, as the payer's other fields; the storage follows its owner, the window follows the job (U9).
- **Insurance Plan > Search IDs** opens Clearinghouse Payers to pick from (Payer, Payer IDs, Carriers; a search box sends `Q`); a payer with
  several IDs asks which. The names beside the electronic ID come from the API's payers (`listClearinghousePayers?PayerId=`, read off the
  UI thread when the ID changes), and from `electid` when the API does not answer. A new ID can still be typed: the API makes a payer for
  it when its first claim is sent.
- **Payer IDs** (Open Dental's window), opened another way while the API is the dental clearinghouse, says at the top: "Claims go through the
  OpenPMS API: carriers pick their payer from Clearinghouse Payers. This list is for other clearinghouses." with **Clearinghouse Payers**.
- Without the API as the dental clearinghouse, everything is Open Dental's, as today.
- The API not answering: Clearinghouse Payers says so when opened (as today); its picker also offers **Use the Payer IDs list**, so a
  plan can still be entered.

**The data.** The payers (names, IDs, carriers, channels) are the API's; `electid` stays the program's record of what the 837 needs per ID
(Medicaid), edited from Edit Payer. No schema change; no rows added by a step (a row is added only by staff's edit).

**The API part.** Existing operations only: `listClearinghousePayers` (`Q`, `PayerId`, `CarrierNum`), `getClearinghousePayer`. No change.

**The program.**

- `OpenPmsApiClaimsToSend.cs` / `OpenPmsApiPayers.cs`: `IsApiDentalClearinghouse()`; the Medicaid value per payer from `electid`;
  `SaveMedicaid(payerIds,name,isMedicaid)` (the `electid` writes, through `ElectIDs`); the picker's rows and the ID chosen.
- `FormOpenDentalMenus.cs` / `FormOpenDental.cs` (`menuItemPayerIDs_Click`): which window opens.
- `FormClearinghousePayers.cs`: the column, the select mode, the other clearinghouses' button. `FormClearinghousePayerEdit.cs`: Medicaid
  payer. `FormElectIDs.cs`: the line and the button. `FormInsPlan.cs`: Search IDs and the names.
- [ui-organization.md](ui-organization.md) #39 and a new row; the how-to's payer section; the release notes.

**Tests.** `tests/OpenPmsApiTests` (`PayersApiTests`): which window the menu opens (API default or not, no address), the picker's rows and the
chosen ID, the names from the API and from `electid` when it does not answer. `tests/M2CARRIERTests` or `BCLAIMTests`: Medicaid saved to
`electid` and read by `ElectIDs.IsMedicaid` for the 837. **Gallery:** yes: Clearinghouse Payers (the column, the button, the picker), Edit
Payer, Payer IDs with its line, Insurance Plan at 100% and 150%.

**Built** (2026-12-11, [port note PAYERS-ONE](../port-notes/PAYERS-ONE.md)), with the choices the code needed: Payer IDs' line shows
whenever the API is the dental clearinghouse, and its **Clearinghouse Payers** goes back to that window when Payer IDs was opened from it
(every way to Payer IDs then is through Clearinghouse Payers); Insurance Plan's window itself does not change (its picker is Clearinghouse
Payers).

## 6. Build plan

Each package is one track (CLAUDE.md, "Parallel tracks"): a port note, its tests, its gallery, the gate. Those that regenerate the API client
run one at a time.

| Order | Package | Needs | Client regenerated | Changes Open Dental windows |
|---|---|---|---|---|
| 1 | **CH-DELIVERY** (F1) | Nothing: existing operations | No | Edit Claim, Outstanding Insurance Claims |
| 2 | **ALERTS-ONE** (F9) | Nothing: existing operations | No | Alerts menu and window, main toolbar |
| 3 | **PAYERS-ONE** (F10) | Nothing: existing operations | No | Payer IDs menu and window, Insurance Plan |
| 4 | **CH-PAYERCARRIER** (F2) | Program: nothing; released with the service's change (below) | No | Edit Carrier |
| 5 | **INSCHECK-TIME** (F6) | The specification's change and the service's build (`PracticeSchedule`) | Yes (`TriggerFrom`) | Scheduled Processes |

- **Can start now, in parallel:** the specification changes for F2 and F6, in one piece of work in OpenPMS-Dental-API by its rules, with one
  design for OpenPMS-Dental-API-Service (built by that repository's session). They do not block 1 to 4.
- **Program alone:** 1, 2 and 3 can run side by side in their own worktrees (they touch different windows); 3 and 4 both change Edit Payer
  and `OpenPmsApiPayers`, so 4 follows 3. 4 is built alone but released only once the service clears typed values (its migration and alert),
  so a mailing never keeps an old typed address.
- **After the service:** 5 moves the pin to the specification commit with `TriggerFrom` and the features, then regenerates the client.
- Galleries are collected for one review (owner, 2026-11-21: build all, review at the end); each audited before the owner sees it.

## 7. Questions

**For the owner** (each with the recommended answer):

1. **F1, Send Again:** put the failed claim back to Waiting to Send, or send it at once? *Recommended: back to Waiting to Send*, so staff
   choose in Insurance Claims to send it again or print it (the how-to's advice then works), and nothing is sent without a person.
2. **F6, no time set:** with no Ins Verify Batch row, should the API run no scheduled check? *Recommended: no check, and a workflow alert
   saying the time is missing* (one place for the time; the alert keeps it from stopping unnoticed).
3. **F9, alert categories:** should the API's alerts follow each user's alert subscriptions (Setup > Users and Security > Alert Categories)? *Recommended: no,
   every user sees them*, as decided 2026-11-29 ("All see, Setup acknowledges"); categories would need rows added to Open Dental's tables.
4. **F2, values dropped:** when a payer's typed address or tax ID gives way to its carriers', tell staff? *Recommended: one workflow alert
   per payer, with the dropped values,* so a newer address typed in Edit Payer is copied into Edit Carrier rather than lost.
5. **Scheduled Processes' other rows** (Recall Sync, Statements): nothing in Open PMS runs them (Open Dental's service is not shipped). Say so
   in the window? *Recommended: yes, a line in INSCHECK-TIME's change,* and a roadmap item for where those jobs belong.

**The owner's answer (2026-12-11):** "all recommended": the five recommended answers above are decided
([owner-questions.md](../decisions/owner-questions.md#the-consistency-fixes-design-five-answers-2026-12-11)).

**For the API's session** (with the specification changes of sections 2 and 3):

- A1. A filter for each claim's newest delivery (`listClearinghouseDeliveries?Latest=true`), so a failed delivery of a claim sent again
  since drops out of Failed lists in one call. Optional; the program reads per claim meanwhile.
- A2. A carrier assigned in Edit Payer to another payer (`CarrierNums`) whose 837 still carries its own electronic ID: is its claim routed
  by the carrier or by the payer ID? Edit Payer will say which.
- A3. Which of the five batch verification preferences does `InsuranceCheck` honour today (in particular **Change effective dates**)? The
  window disables only those it does not.
- A4. What `Resource` does a `DeliveryFailed` alert carry (a delivery, a payer, none), so **Open** goes to the right place?

**The API session's answers (2026-12-11, service main cb3ee1f):**

- A1: yes, an additive query parameter (each ClaimNum's newest delivery, after the other filters); added with F2/F6, or sooner if needed.
- A2: a claim is routed by its 837's payer ID (2010BB NM109; the payer holding that ID), not by the carrier; that payer's channels give the
  route, its address and its Held/Automatic. A carrier moved in Edit Payer to another payer while its electronic ID names the first still goes
  by the first. CH-PAYERCARRIER's "a mailing goes to the claim's own carrier's address" is therefore a change in the service's channels and
  batch planning, which it builds once the package is approved; Edit Payer says that claims follow the electronic ID.
- A3: `InsuranceCheck` honours Check annual max, Check deductible and Change effective dates (it writes the plan's dates from the 271's);
  it reads but does not act on Create adjustments and Change insurance history. INSCHECK-TIME disables exactly those two until the API lists
  them as features.
- A4: a `DeliveryFailed` alert's `Resource` is `/clearinghouse/deliveries/{n}` (a site entry or fax that failed),
  `/clearinghouse/batches/{n}` (a batch not planned or sent), `/workflow/runs/{n}` (the claims check's unsent claims, a retry unresolved too
  long) or `/workflow/jobs/{n}` (a retry job's own failure). ALERTS-ONE's **Open**: a delivery or batch opens **Claims to Send** on Failed;
  a run or job opens it in the Workflow window's Runs.
