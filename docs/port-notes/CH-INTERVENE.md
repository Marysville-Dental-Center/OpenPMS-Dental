# CH-INTERVENE: a payer's site that needs a person (built)

Design: [clearinghouse-followups.md](../specs/clearinghouse-followups.md), section 6 (the owner's answers of 2026-12-10, section 11,
question 3: the request is answered with **Respond...** from its workflow alert). The API's operations are in the specification the
program is pinned to (OpenPMS-Dental-API `a42e536`, `openapi/clearinghouse.yaml`); the pin does not move. It follows
[CH-PAYERS](CH-PAYERS.md). How-to: [See and set up the practice's workflow](../how-to/use-the-workflow-window.md), "Answer a payer's site
that needs a person".

## Done

- **The client** (`Api/Clearinghouse/ClearinghouseApiClient`): `GetIntervention(num)` (`getClearinghouseIntervention`),
  `RespondIntervention(num,request,key)` (`respondClearinghouseIntervention`, with `Idempotency-Key`), both in their own set in
  `/capabilities` (`OperationIdsInterventions`; an API without them says so), and `ListInterventions(state)`
  (`listClearinghouseInterventions`, page by page, its own set: no window uses it, an intervention is opened from its alert).
  `operations.txt` lists the three; `ApiModels.g.cs` regenerated (additions only).
- **The logic** (`Eclaims/OpenPmsApiInterventions`): the alert recognised by its `Resource` alone
  (`/clearinghouse/interventions/{n}`, with or without `/api/v1`; `GetInterventionNum`); the view (`GetView`: the payer's name, the
  prompt bounded to 500 characters, how much work waits, when it expires or that it has; an answered, done, dismissed or expired one
  says so); `Load` (the intervention, then its payer's name; a payer that cannot be read leaves the name out); `Respond` with exactly one
  of `Response`, `Done` and `Dismiss`, key `opms-int{n}` (one per intervention, so a second Send after a dropped connection replays). The
  code is checked before any call (1 to 100 characters after trimming, no control characters), sent once, cleared from the request
  afterwards, and never logged or kept: the log gets the intervention's number and the kind of answer only. `409` (no longer waiting)
  and `503` (the site worker cannot be reached; the request stays open) in the API's words.
- **The Workflow window** (`FrmWorkflow`, Alerts): **Respond...** beside Acknowledge, Resolve and Open job, enabled for an alert that is
  not resolved and whose resource is an intervention. Claim Send is checked before the window opens (the API's permission; Acknowledge
  and Resolve keep needing Workflow Setup); the alerts are read again when it closes.
- **Payer Site Needs a Person** (`FrmClearinghouseIntervention`, WPF, new): the payer, the prompt, the work waiting and the expiry; with
  `ExpectsResponse`, **What the site asked for** (a password box: masked, cleared after each Send) and **Send**; **Done on the site**;
  **Dismiss...** (asks first). The calls run off the UI thread; an answered or expired request says so and closes. Claim Send is checked
  again before each answer.
- The element inventory (`UI-13-inventory.tsv`), [ui-organization.md](../specs/ui-organization.md) #39 and the entry points' payers row
  (`entry-points.tsv`, the CH-PAYERS wording) have the change.

## Choices where the design left one

- **The code box has no length limit of its own** (the program's password box has none): a code over 100 characters is refused before
  any call, with the reason.
- **Respond... is enabled only for an alert that is not resolved**; a resolved alert's request is closed anyway.
- **The list operation is in the client but no window uses it**: the design names three operations; an intervention is reached by its
  alert, so nothing lists them yet.

## Tests

`OpenPmsApiTests`, `InterventionsApiTests` (10), against the fake API's interventions (`FakeClearinghouseApi.Interventions`): the
alert recognised by its resource only; the load with its payer and without; the view of an answered, expired or long one; each answer's
body with exactly one field and its key, and the replay; the code never in the log; a code that is empty, too long or has control
characters refused before any call; `409` and `503`; not served, `403`, `404` and not answering; the list by state, page by page.
`WorkflowWindowGallery`'s layout audit covers the Alerts tab with Respond... and the new window's states.

## Gallery

G-CH-INTERVENE, 100% and 150%, drawn by `WorkflowWindowGallery` (`OPMS_API2_GALLERY`, a connected desktop): the Alerts tab with a payer
site's alert selected and Respond... (`workflow-alerts-respond`), the Alerts tab with another alert selected and Respond... disabled
(`workflow-alerts`), and Payer Site Needs a Person with the code box (`workflow-intervention-code`) and without it
(`workflow-intervention-done`). The before pictures are the two Alerts states drawn from the tree before this package, with the same alert
added to its gallery for the picture. The alert and the window are drawn at a fixed moment, so the pictures do not change between drawings.
The how-to's screenshot is `howto-workflow-intervention.png` (`HowToScreenshots_Workflow`). Approved by the owner on 2026-12-10
(`approved.tsv`, 8 pictures at ccaa24a4b).
