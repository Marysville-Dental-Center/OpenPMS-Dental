# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.4 until it is released; the release renames it to `v<version>.md`. The notes of
0.4 are [v0.4.md](v0.4.md).

Releases are not code-signed yet: how to check this release's files is in the [code signing policy](../code-signing-policy.md), and what
the program sends, and when, in the [privacy statement](../privacy.md).

## So far

### The staff's requests (FB-4)

- **Group notes look the same typed or not** (owner, 2026-12-16): a click in a group note's text types right there and nothing moves; a
  click on its top line selects it with its procedures, which are now listed right above it. A new group note opens the Group Note
  window again (Auto Note, the procedures) ([how-to](../how-to/type-notes-in-progress-notes.md)).
- **A larger tooth chart:** the columns on its right get narrower as it grows, down to what they need; the treatment entry date shows
  its whole year.
- **Claim attachments as pictures:** Add in Edit Claim's attachments shows the patient's pictures as thumbnails under their folders, each
  dated with its tooth numbers, a mount's films one by one; select several and attach them at once. Each image folder's edit window says
  whether it shows there (none checked: every folder) ([how-to](../how-to/attach-images-to-a-claim.md)).
- **Fixes:** the Account module no longer shows empty until a restart after a module moves, and a module chosen for the right side
  shows there; Enhance no longer flashes the X-ray's unfiltered look; Edit Insurance Plan's employer suggestions show every match; the
  Delete key works while typing in a group note (a hidden list took it) ([port note FB-4](../port-notes/FB-4.md)).
- **Each X-ray in its slot while capturing** (owner, 2026-12-18): the capture session's slot map shows each X-ray in its slot the moment
  it is taken, instead of turning the slot green. Once every slot is taken, keep exposing: the extras (already saved to the unmounted bar
  since 0.4) now show in a strip under the slots, with the next one in yellow ([how-to](../how-to/take-x-rays.md);
  [port note IMG-SLOTPIC](../port-notes/IMG-SLOTPIC.md)).
- **The image viewer maximised with an enhance bar; a single image dragged into a mount** (owner, 2026-12-18): a double-click on an image
  in Imaging opens it maximised, with zoom and the Enhance controls in a bar on its right side, each change saved to the image as Enhance
  saves it ([how-to](../how-to/show-images-on-a-second-monitor.md)). Drag a single image from the image list onto a slot of the mount
  shown: an empty slot takes it; on a filled one the old image moves to the unmounted area
  ([how-to](../how-to/take-images-out-of-and-into-mounts.md); [port note IMG-VIEW2](../port-notes/IMG-VIEW2.md)).
- **Any period on every report** (owner, 2026-12-18): every report with a date range has one period row, **[&larr;] [period] [&rarr;]**:
  Today, Yesterday, this or last week, month, quarter or year, or any From and To; the arrows step by the same length. Reports > Standard
  has the box **Every report opens with this period**, and each report opened from it starts with that period
  ([how-to](../how-to/run-a-report-for-any-period.md); [port note RPT-PERIOD](../port-notes/RPT-PERIOD.md)).

### Claims through the OpenPMS API

- **The update sets up the OpenPMS API clearinghouse** (owner, 2026-12-14): a database without one gets **OpenPMS API**, and the update
  makes OpenPMS API the dental and eligibility clearinghouse (the medical default and each clinic's own defaults stay). A practice that
  already had one keeps it as it is, now as its default.
- **Choosing OpenPMS API in Edit Clearinghouse sets what it needs**: the receiver `ZZ` / `OPENPMSAPI`, ISA15 `P` and a 5010 format, over
  the values there, and the practice as the sender when none is set. It is first in the Comm Bridge list
  ([how-to](../how-to/send-claims-through-the-openpms-api.md#set-it-up)).
- **The OpenPMS API imports its clearinghouse's reports itself**: when the API serves its report import and ERA posting, no computer
  retrieves this connection's reports; Get Reports says so, and Clearinghouses says the report computer's settings are for the other
  clearinghouses. Get Reports no longer asks for a report folder for this connection, which has none.
- **Edit Clearinghouse shows the OpenPMS API connection's own fields only**: ISA02, ISA04, the delimiters, Modem Port, Payors and the ERA
  list are hidden for it; the receiver, GS03, ISA15 and the format, which the connection sets, are read-only; a clinic's edit of the
  connection is read-only ([how-to](../how-to/send-claims-through-the-openpms-api.md#set-it-up)).
- **The Alerts window is the one work list** (owner, 2026-12-16): what the OpenPMS API's claims and clearinghouse need from a person (a held
  or failed claim, a mailing to print, an ERA not posted, an unpaid claim to follow up, a procedure waiting for its provider's attachments)
  is listed there with the other alerts, and leaves the list by itself when its cause clears. **Open** goes to the one window that settles
  it: Claims to Send on the claim or the mailing, Edit Claim, the ERA, the task or Attachments for the Claim. The **For** column names the provider or user an entry
  waits for, and **Mine** lists only yours ([how-to](../how-to/use-the-workflow-window.md#work-through-the-work-list)).
- **Who makes the claims: Legacy Open Dental claims** (owner, 2026-12-16): Setup > Family / Insurance > Clearinghouses has a **Claims**
  group with the setting **Legacy Open Dental claims** and the time the OpenPMS API makes each day's claims (7:00 PM). Off, as the update
  writes it, the API makes, sends and receives claims once it serves the claims area (a later release of the API); until then nothing
  changes. On, Open PMS keeps doing it with every clearinghouse, as before. With the API serving claims, Clearinghouses lists only the
  OpenPMS API connection ([how-to](../how-to/send-claims-through-the-openpms-api.md#who-makes-the-claims-legacy-open-dental-claims);
  [design](../specs/claims-move-program.md); [port note CLAIMS-MOVE-1](../port-notes/CLAIMS-MOVE-1.md)). With the API serving claims, Edit
  Claim's save, Split, the Claim Procedure window, the payment entry (By Total, By Procedure, Supplemental and payments typed into the
  grid), Finalize Payment, Create Check and the insurance payment windows go through it
  ([port note CLAIMS-MOVE-7](../port-notes/CLAIMS-MOVE-7.md)). New
  Claim and the Primary menu item work for a patient with a secondary or tertiary plan too: the lead claim first, the later ones after Edit
  Claim's OK, as before ([port note CLAIMS-MOVE-4](../port-notes/CLAIMS-MOVE-4.md)). A claim sent or printed is received as no payment when
  the practice auto-receives claims without assignment, and the question about the next insurance's claims is asked as before, also by the
  automatically processed ERAs report's Process Unsent Claims of the Next Insurance
  ([port note CLAIMS-MOVE-5](../port-notes/CLAIMS-MOVE-5.md)). In the ERA window, Batch and Auto Process go through the API, and a claim
  picked by hand takes the ERA's claim identifier; the ERA claim payment window opens on the rows the API previews (its questions first,
  nothing saved until Save) and saves and splits through it, the medical EOB prompt after its save asked as before
  ([port note CLAIMS-MOVE-6](../port-notes/CLAIMS-MOVE-6.md)). Edit Claim saves the correction type, the claim identifier, the payer's
  claim number and the attachment counts through the API, and recalculates estimates only with Recalculate; Edit Deposit and a tracking
  entry's status change go through it too ([port note CLAIMS-MOVE-7](../port-notes/CLAIMS-MOVE-7.md)). The estimates the Treatment Plan,
  Edit Procedure and the other windows show before anything is saved are the API's preview, and the saved ones take each window's plans,
  history and the procedures before them, as before ([port note CLAIMS-MOVE-8](../port-notes/CLAIMS-MOVE-8.md)). The writers outside
  the claim windows go through the API too: merging plans, carriers, providers and referrals, a subscriber's plan change or delete, a
  deleted procedure's estimates, insurance history, multi-visit groups, income transfers, the family balancer's insurance overpayments, a
  payment plan's delete, Database Maintenance's claim fixes, Ortho Auto Claims, repeat charges' claims and Edit All Procedures' save
  ([port note CLAIMS-MOVE-9](../port-notes/CLAIMS-MOVE-9.md)). Edit Claim's Delete, Overpaid/Underpaid and To Supplemental, the
  Insurance Plan window's adjustment Delete and the Treatment Plan module's saved estimates go through the API as well; with it keeping the
  claims, the program retrieves no clearinghouse reports (the API imports them)
  ([port note CLAIMS-MOVE-10](../port-notes/CLAIMS-MOVE-10.md)). The last ones follow: Edit Procedure's Add Estimate, adding and changing
  an insurance adjustment, eligibility requests and their Delete, a scheduled procedure's treatment plan estimate as of its appointment,
  the secondary claims' update after a fee change, Set Complete's provider on the estimates and a medical EOB's paperwork flag; each call
  is checked against the permission the program checks in its window, and when a merge's claims update fails the program offers Retry
  ([port note CLAIMS-MOVE-11](../port-notes/CLAIMS-MOVE-11.md)). Checked step by step against Open PMS's own code: when the API does not
  answer or refuses, each window ends as Open PMS ends on its own failure, with the API's words, and nothing half-written; the provider and
  referral merges and a subscriber's delete ask the API first, Retry is offered only when asking again can help, and a carrier combine keeps
  the carriers whose transactions were not moved. Edit Procedure's estimates stay as shown after a change, Do Not Bill to Ins saves its
  estimates at once, a new insurance payment stays on its automatic deposit, Claims to Send's Retry is never sent twice, and Request
  Benefits' Cancel stops at once; Canadian Reverse is not offered while the API keeps the claims ([port note CLAIMS-MOVE-12](../port-notes/CLAIMS-MOVE-12.md)).
  With the specification's answers built, a payment entered in Edit Claim keeps every change made in its windows (the Deductible move, a
  provider, the total row's date), Mark All Received and Edit Procedure's own claim procedure changes are saved as Open PMS saves them, a
  new insurance payment goes onto its deposit in one step, Resend asks the next insurance's question, Retry retries the delivery shown,
  and an outage in the Claim Procedure window or insurance history ends with one message. Fixed on every computer: the pay-as-total
  transfer's unearned payment now has the claim's clinic, not its number ([port note CLAIMS-MOVE-13](../port-notes/CLAIMS-MOVE-13.md)).
- **Claims to Send says what kind of failure a claim had**: a failed claim's reason starts with its kind (the payer's site was down, the
  payer refused it, it may be with the payer, the site needs a person, the OpenPMS API could not work the site) and whether it goes again
  by itself, before the OpenPMS API's own reason; Retry's question says the same, and a held claim waiting for its attachments says so
  ([how-to](../how-to/send-claims-through-the-openpms-api.md#retry-a-failed-claim); [port note CH-AUTO-5](../port-notes/CH-AUTO-5.md)).
- **A printed mailing is marked mailed**: in Claims to Send's To mail, answering Yes to "Did every packet print?" now records the packets
  as mailed that day too, each claim printed in its history, so they need no Mark Mailed; Mark Mailed stays for another date or a tracking
  number ([how-to](../how-to/send-claims-through-the-openpms-api.md#print-the-claims-to-mail); [port note CH-AUTO-4](../port-notes/CH-AUTO-4.md)).
- **The provider is asked for a procedure's claim attachments when completing it**: when the OpenPMS API serves them and the user
  completing a procedure is its provider, **Attachments for the Claim** opens for the procedures billed to insurance whose payers need
  pictures or a narrative, with what each payer needs, the patient's pictures (the API's suggestions ticked: the newest bitewing,
  periapical and panoramic of the tooth from the last 12 months) and an empty narrative box: **Complete**, **Save Draft** or **Later**.
  Anyone else is asked nothing; the procedure waits for its provider. A claim made afterwards carries the completed pictures as its
  attachments and the narratives as its narrative
  ([how-to](../how-to/send-claims-through-the-openpms-api.md#attachments-chosen-when-the-procedure-is-completed)).
- **A claim retried from Claims to Send is marked Sent** (fix): Retry and Retry by Fax now mark the claim Sent, dated the retry day, as
  Send Claims does, with a Claim Send log; before, a claim set back to Unsent in Edit Claim stayed Unsent after the API sent it again
  ([how-to](../how-to/send-claims-through-the-openpms-api.md#retry-a-failed-claim)).

### Printed claims

- **The Enclosures box says Y when the claim has anything attached** (owner, 2026-12-16): box 39 of the ADA claim forms now also counts
  the images attached in Edit Claim and an attachment ID, so a claim with its images attached no longer needs a radiograph count typed to
  print Y ([port note CLAIM-ENCLOSURES](../port-notes/CLAIM-ENCLOSURES.md)).
- **Attached radiographs are sent as radiographs** (owner, 2026-12-16): for the OpenPMS API, an image attached in Edit Claim from a
  radiograph tells the payer radiographs, without a count typed, and the "Payer requires radiographs" warning counts it
  ([port note CLAIM-ENCLOSURES-2](../port-notes/CLAIM-ENCLOSURES-2.md)).
- **Send Claims asks before sending attachments by mail to a payer that takes them electronically** (owner, 2026-12-16): the claims are
  named, so they can be set to Electronically first
  ([how-to](../how-to/send-claims-through-the-openpms-api.md#attachments)).
- **A new table for this:** the update adds `claimattachkind` (step 2026121601), empty.

### Updates and the release key

- **A release key made over Remote Desktop now signs.** 0.4 recorded the Remote Desktop client's name as the key's computer and as the
  release's publisher, so the update server never signed and Help > Update showed the client as the publisher. The program now records
  the computer's own name. A key made over Remote Desktop with 0.4: on the update server, **Replace Release Key** in Help > Update >
  Setup once. Help > Update marks a publisher name that is this Remote Desktop session's client.
- **Sign and Publish.** On the update server that holds the release key, Help > Update offers **Sign and Publish** when the published
  release (this computer's build) is not signed with the key, for example one published before the key was made; Create Release Key
  asks **Sign the published release now?** Before, only Update Setup's Recopy signed it. How a workstation installs an unsigned
  release is unchanged ([how-to](../how-to/update-the-program.md#sign-releases-with-the-office-release-key)).
### Patient portal invitations

- **The portal invitation settings are set in Open PMS.** How many days a portal invitation can be sent for (default 60) and how often the
  patient website looks for invitations to send (default 15 minutes) were the website's own settings; the OpenPMS API now keeps them, and
  **Setup** > **eForms**, **Patient App** tab, lists them under **Patient portal** (Patient Services Setup changes them;
  [how-to](../how-to/set-up-patient-forms-and-the-patient-app.md)).

### The look

- **Every message box in the program's theme** (owner, 2026-12-16): the questions and notices the program, its tools (Service Manager,
  the database settings, the updater) and its libraries show are the program's own box, not Windows': its title band, fonts and colours,
  a Fluent icon in the theme's colour, and the buttons Windows' box had, in English, with its default button filled (Claims to Send's
  Retry asks with the warning icon and No as the default when the payer may already have the claim). Keys, Esc, the close box, Ctrl+C and
  the sounds work as in Windows' box; the open windows wait for the answer. Windows' own dialogs (open, save, print, colour, font) keep
  Windows' look ([design](../specs/themed-message-box.md); [port note THEMED-MSGBOX](../port-notes/THEMED-MSGBOX.md)).
- **For scripts and remote-support tools that answer message boxes:** the box is no longer Windows' dialog class `#32770` with `Static`
  and `Button` children. It is a Windows Forms window with the window property `OpenPmsDental.MessageBox`; its text and buttons answer
  `WM_GETTEXT`, the buttons `BM_CLICK`, and the window `WM_COMMAND` with Windows' ids (IDOK, IDCANCEL, IDYES, IDNO and the others) as
  Windows' box did.

### The OpenPMS API connection

- **The weekly signal purge runs in the OpenPMS API.** The program deleted old refresh signals and acknowledged messages at the first
  start-up of each week, so that start-up waited for it, and a practice whose computers stayed open never purged. The API's workflow
  job **Signal purge** (`SignalPurge`) now does it once a week, by the same rules; the program no longer does
  ([design](../specs/signal-purge-api.md); [port note SIGNAL-PURGE](../port-notes/SIGNAL-PURGE.md)).
- **The API says how a session ended.** When the OpenPMS API refuses to renew a session, it now says why: after the practice's
  log-off-after-inactivity or the 12 hours, the program reconnects at the user's next key press or mouse move, as 0.4 did when it could be
  sure by its own clock, and now also when it could not; after a sign-out, a revocation or a copied token, the user logs off and signs in
  again. The event stream's reconnect on an unattended computer no longer keeps its session open
  ([how-to](../how-to/set-up-the-openpms-api.md)).
- **The OpenPMS API this version needs:** the API service OpenPMS-Dental-API-Service `08cfb12` or later (the weekly signal purge;
  `65dfd01` for the rest), deployed alongside it
  (specification OpenPMS-Dental-API `b258ec8`, the program's pin). With an older service the program behaves as 0.4: it decides by its
  own clock how a refused session ended. The **Patient portal** rows of the Patient App tab appear once the service has `83419fb`.

## Before you install this version

**From 0.4.** The program runs this version's database steps itself (2026121401, the OpenPMS API clearinghouse; 2026121601, the claim
attachment kinds; 2026121651, the setting Legacy Open Dental claims, written off): only the update server does, when it first starts on this version, after its backup; the OpenPMS API's `db apply`
records steps the same way, so it finds them done later. Do it at a quiet time: once the update server has run the steps, the computers still on 0.4 stop at the
version check (the database holds a step they do not know) until this version is published. In this order:

1. **Back up** the practice database.
2. **Check the setup** on a computer with the GitHub CLI: its SHA-256 against `SHA256SUMS.txt`, and `gh attestation verify` as in
   [installing.md](../admin/installing.md#workstations), step 2, which must end with "Verification succeeded!"; otherwise do not install it.
3. **Install this version on the update server** and start the program there: it shows the step to run, makes its backup and runs it.
   Other computers cannot run it: they wait for the update server.
4. **Publish:** **Help** > **Update**, **Publish This Build**, which signs it with the release key; for a release published unsigned,
   **Sign and Publish**. A release key made over Remote Desktop with 0.4 is replaced first (**Replace Release Key**, "Updates and the
   release key" above).
5. **The workstations update** at their next start.
6. **Then the OpenPMS API:** the API service at `08cfb12` or later, its `db/` pinned to this release's commit, deployed with its
   `openpms-api-deploy`; its `db apply` finds the program's steps already applied and runs the API's grants, which now include the weekly signal
   purge's `signalod` `SELECT, INSERT, DELETE` and `sigmessage` `SELECT, DELETE` (the service refuses to start without them). Until then the
   API service of 0.4 keeps working with this version, which decides by its own clock how a refused session ended, but nothing purges
   old signals; the new service's first run deletes everything old.

## To do before the release

- Re-render the how-to picture of **Setup** > **eForms**, **Patient App** tab (`howto-eforms-patient-app.png`, EFormsWindowGallery
  `HowToScreenshots_EForms`) on a connected desktop, so it shows the **Patient portal** rows; the release renames this file without
  this section.
