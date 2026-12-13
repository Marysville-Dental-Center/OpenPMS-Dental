# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.3.1 until it is released; the release renames it to `v<version>.md`. The notes of
0.3.1 are [v0.3.1.md](v0.3.1.md).

Releases are not code-signed yet: how to check this release's files is in the [code signing policy](../code-signing-policy.md), and what
the program sends, and when, in the [privacy statement](../privacy.md).

## So far

- **Periodic work catches up.** With claim reports retrieved at a set time of day, the computer that receives them now retrieves at that
  time every day while someone is signed in (before, only when someone signed in after the time), and once at sign-in when a day was
  missed. A task reminder that came due while the computer was idle now pops up once when it is used again. The program's empty
  per-minute job scheduler is removed, with the lease rows its jobs left in the program links' properties (fork migration step
  2026121351). A predetermination the provider decided that was still waiting for its quiet time when Open PMS closed is now made and
  sent at the next sign-in, on one computer at a time (it needs the OpenPMS API's list of what is due, `listDueWorkflowPredeterminations`;
  before, it waited until someone opened that patient's Treatment Plan again). ([Port note](../port-notes/CATCHUP-PROG.md).)
- **A dynamic payment plan shows the charges the OpenPMS API will make.** The charges to come of a saved dynamic payment plan are now the
  API's schedule, so the window, its totals and its printout match what is charged, including plans on the nth weekday of the month
  (the 2nd Tuesday, for example), which the program's own calculation put on the wrong dates. When the API cannot give the schedule, the
  plan lists the charges already made with a note, and Add Charge and printing wait until it is back. A plan being charged at the moment
  it opens, and a charge in doubt that cannot be settled yet in Recurring Charges, are told to staff in plain words.
  ([How-to](../how-to/run-billing-charges-through-the-openpms-api.md#dynamic-payment-plans), [port note](../port-notes/PAYPLAN-PROJ.md).)
- **Card answers that say nothing are not approvals.** When the card processor's answer has no response code, an X-Web void, return or
  card deletion, and an EdgeExpress void, return or capture, now stop with "The card processor gave no clear answer ... Check the
  transaction in the card processor's portal before trying again." instead of being recorded as done. An EdgeExpress decline is saved as
  settled, an approval keeps the amount the processor approved, and a card on file that can't be saved no longer sets the payment back to
  pending. The Decline Minimizer no longer writes a blank or made-up (1880) expiry onto a card, and a PaySimple validation error in
  recurring charges is reported without marking the card declined or posting a $0 payment. ([Port note](../port-notes/CARD-DESK.md).)
- **No false "Open Dental Service" alarm, and POP3 mail in the Inbox.** The program no longer watches for Open Dental's service (which
  Open PMS does not run) and no longer raises the "Open Dental Service is down" alert; the E-mail Inbox downloads POP3 addresses' mail
  itself, as it already did for Gmail and Microsoft 365. ([Port note](../port-notes/OD-MONITOR.md).)
- **Patient Services Setup.** A new permission of Open PMS's own, in place of eServices Setup, for setting up what patients do on their own
  (online booking, the forms they owe, the patient app) through the OpenPMS API. It sits under Setup in Security, and the upgrade gives it
  to every user group that has Setup (fork migration step 2026120701). ([Design](../specs/api-practice-settings.md#6-permission-patient-services-setup).)
- **Patient forms and Patient App settings in Setup > eForms.** With the OpenPMS API, Setup > eForms has **Settings** and **Patient App**
  tabs beside the list of forms: the minor age and remote signing, where signed documents are filed, and what the Patient App does with
  feedback, registration and the health history. Saving needs Patient Services Setup. Without an API address the window is unchanged.
  ([How-to](../how-to/set-up-patient-forms-and-the-patient-app.md), [design](../specs/api-practice-settings.md).)
- **The OpenPMS API's settings from its catalog.** Setup > CRM, Front Desk Devices' Settings tab, the Workflow window's Settings and
  maintenance's work days now show what the API lists for each part, so a newer server's setting appears without a new version. Values
  the API fixes (the lockout rules, the CRM's closed days) are no longer listed; a value set in Open PMS's own setup is shown with where to
  change it. The hidden Setup > OpenPMS API menu is gone. ([Design](../specs/api-practice-settings.md#3-the-settings-catalog-the-owner-2026-12-07-we-might-add-more-in-the-future-think-about-a-design-thats-more-extensible).)
- **Forms due by rule, and minors in the form.** With the OpenPMS API, Setup > eForms has a **Due Rules** tab: each rule makes a form
  due for every patient, for visits of some appointment types, for planned treatment by procedure code, or on joining a discount plan,
  how often and at which ages, with a task for staff when it is signed; **Edit Due Rule** sets one, and the Forms tab's **Due when** column
  sums up each form's rules. In the eForm designer, **Patient is a minor** shows a field only for a patient younger than the minor age,
  and **Used as** marks the signer's name and relationship. Saving a rule needs Patient Services Setup.
  ([How-to](../how-to/set-up-patient-forms-and-the-patient-app.md#make-a-form-due), [design](../specs/api-practice-settings.md).)
- **Online scheduling's rule sets in Setup > Appointments.** With the OpenPMS API, **Setup > Appointments > Online Scheduling** lists the
  booking rule sets the API keeps, and **Edit Rule Set** says who may book online, which visits, on which days and hours, and what happens
  when a patient cancels. Saving needs Patient Services Setup.
  ([How-to](../how-to/set-up-online-scheduling.md), [design](../specs/api-practice-settings.md).)
- **E-mail through the OpenPMS API.** The OpenPMS API sends and receives every address's mail and keeps its password or Gmail and
  Microsoft 365 sign-in, so every computer sends the same way and the inboxes are checked even when no program is open. Edit Email Address
  signs in through the system browser; Register Certificate puts Direct certificates in the practice's key store for every computer
  (import them once more). The Recall and Confirmation Lists list the patients they skip and why, and send no e-mail until the practice
  sets its unsubscribe page (Setup > CRM). Edit Patient's Exclude from is kept by the API. Statements and the recurring charges' failure
  e-mail can no longer be opted out. ([How-to](../how-to/set-up-email-through-the-openpms-api.md), [design](../specs/od-service-jobs-api.md#6-e-mail-the-inbox-checked-on-a-schedule).)
- **Claims, reports and eligibility through the OpenPMS API.** A clearinghouse can now be the practice's OpenPMS API: choose **OpenPMS API**
  as its connection in the clearinghouse setup, with no login or password. Send Claims, Get Reports and eligibility from the insurance plan
  then go through the API, with the screens staff know; a slow payer's eligibility answer can be waited for or picked up later with Get
  Reports. Batch insurance verification is the API's own while it is the eligibility clearinghouse.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md), [design](../specs/clearinghouse-openpms-api.md).)
- **Held claims.** A claim the OpenPMS API would enter on a payer's website waits until staff send it: **Held Claims** (now Claims to Send) in Manage > Send
  Claims lists them, with **Send**, **Send by Mail** and **Send by Fax** (for a payer that takes claims by fax, once the OpenPMS API
  sends faxes), and the claims that failed with their reason. Each payer's **Send Claims
  Automatically** (Setup > Family/Insurance > Clearinghouses > Payers) lets its claims go on their own once the practice trusts it.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md#claims-to-send), [design](../specs/held-claims.md).)
- **Claims to Send, and the claims to mail.** Held Claims is now **Claims to Send**, with **Show** > **To mail**: the claims the OpenPMS
  API has ready to mail. **Print** opens the packets (with their address labels, on each packet or on a label sheet) in a print preview,
  never saved to disk, then records them as printed; **Mark Mailed...** records the date and tracking number and the claim's history shows
  it printed; **View** shows one again and **Cancel Mailing...** drops one that will not be mailed.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md#print-the-claims-to-mail), [design](../specs/clearinghouse-followups.md).)
- **Payers: Add and Edit.** In Setup > Family/Insurance > Clearinghouses > Payers, **Edit** sets a payer's carriers, claims fax number,
  claims mailing address (its carriers' or, with none, its own), the order the ways to reach it are tried, its tax ID and notes, kept by the OpenPMS
  API; **Add** adds a payer the clearinghouse does not know, reached by fax or mail. Both need Carrier Edit.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md#payers), [design](../specs/clearinghouse-followups.md).)
- **One payer list.** With the OpenPMS API as the dental clearinghouse, **Setup > Family/Insurance > Payer IDs** opens Clearinghouse
  Payers, and Insurance Plan's **Search IDs** picks the electronic ID from it (a payer with several IDs asks which); the names beside the
  ID come from the API's payers. Clearinghouse Payers has a **Search** box, a **Medicaid** column, and Edit Payer a **Medicaid payer**
  box (the claims then carry the providers' Medicaid IDs). Open Dental's Payer IDs list stays for other clearinghouses (**Other
  clearinghouses' payer IDs...**). Without the API as the dental clearinghouse nothing changes.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md#payers), [design](../specs/consistency-fixes.md#5-f10-one-payer-list-clearinghouse-payers-payers-one).)
- **A payer's address and tax ID come from its carriers.** With the OpenPMS API as the dental clearinghouse, Edit Payer shows the
  claims mailing address and tax ID of a payer with carriers read only, as its carriers have them, each with **Edit Carrier...**; lines
  under Carriers say that claims follow the electronic ID on each claim and which carriers' claims are printed in the office. Only a payer
  with no carrier has them typed in Edit Payer (choosing carriers for one asks first, then clears them). The address and tax ID shown are
  the ones the OpenPMS API uses, as it reports them; after choosing other carriers they are shown once the payer is saved. **Edit
  Carrier** gets a **Tax ID** box (nine digits, logged) and, under Send Electronically, a line on where its electronic claims go with **Payer...**.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md#payers), [design](../specs/consistency-fixes.md#2-f2-the-carrier-is-the-one-place-for-a-payers-address-and-tax-id-ch-payercarrier).)
- **A payer's site that needs a person.** When the OpenPMS API reaches a payer through its website and the site needs a person (a
  one-time code, new terms, a sign-in that stopped working), its workflow alert's **Open** in the Alerts window opens
  **Payer Site Needs a Person**: send what the site asked for (hidden, never kept), say it was done on the site, or dismiss it. Needs Claim
  Send.
  ([How-to](../how-to/use-the-workflow-window.md#answer-a-payers-site-that-needs-a-person), [design](../specs/clearinghouse-followups.md).)
- **One alert list.** **Alerts (n)** in the main menu now counts the OpenPMS API's workflow alerts with the program's own, and the
  **Alerts** window lists both (**From** says which): a workflow alert's detail shows under the list, **Open** goes where it points (a
  failed claim delivery to Claims to Send on Failed, a payer to Edit Payer, a job's run to Workflow on Runs), and **Acknowledge** and
  **Resolve** take an optional note and need Workflow Setup. The toolbar's **Workflow alerts (n)** and the Workflow window's **Alerts** tab
  are gone; the daily Workflow window opens on **Runs**.
  ([How-to](../how-to/use-the-workflow-window.md#see-what-failed), [design](../specs/consistency-fixes.md#4-f9-one-alert-list-in-the-alerts-menu-alerts-one).)
- **The insurance check at the practice's times.** With the OpenPMS API as the eligibility clearinghouse, the API's insurance check runs
  daily at the **Ins Verify Batch** times of **Setup** > **Advanced Setup** > **Scheduled Processes**, which says so and shows the check's
  last run; **Create Adjustments** and **Change Ins History** are greyed there while the API does not do them. The check's form in Workflow
  Setup shows those times read only, with **Scheduled Processes...**; with no time set it runs only with Run now, and a workflow alert says
  so. Scheduled Processes also says that Open PMS does not run Statements.
  ([How-to](../how-to/use-the-workflow-window.md#the-insurance-check-runs-at-the-practices-times), [design](../specs/consistency-fixes.md#3-f6-the-insurance-check-at-the-time-set-in-scheduled-processes-inscheck-time).)
- **Recalls kept by the OpenPMS API.** Every computer now changes recalls, recall types and their triggers through the OpenPMS API,
  which keeps the one recall rule: after a completed procedure or an appointment change it adds and recalculates the patient's recalls, and
  its **Recall Sync** job goes over every patient daily at the **Recall Sync** times of **Scheduled Processes** (which says so and shows its
  last run). **Sync** in **Recall Types** runs that job now and shows its progress; **Automatically switch between the Prophy and Perio
  recall** is the API's setting. Database Maintenance's two recall checks are done by the API. The program needs the API for recalls: when
  it cannot be used, recall changes are refused with the reason. **Removed:** Procedure Code Tools' **Recall Types** reset (recall types are
  the practice's own list). Needs the OpenPMS API version that serves the recalls area, with its database grants applied.
  ([How-to](../how-to/use-the-workflow-window.md#recall-sync-runs-in-the-openpms-api), [design](../specs/scheduled-processes-api.md#3-recall-sync).)
- **Claim snapshots and the HIE export run by the OpenPMS API.** Claim snapshots at a set time and the export of summaries of care (CCDs)
  to an HIE, which Open Dental's service did, are the OpenPMS API's jobs. **Setup** > **Preferences** > **Family - General** (and
  **Enterprise** > **Family**) always shows the Claim Snapshot group, now with an editable **Claim Snapshot Enabled** box, and a line on
  who takes the snapshots with the API's last run. **Setup** > **Advanced Setup** > **HIE** asks the API at Save whether it can write into
  the export folder (which must be a share the API's server reaches) instead of checking this computer, and says when the API exports.
  In Workflow Setup both jobs show their times read only, with **Preferences...** or **HIE Setup...**.
  ([How-to](../how-to/take-claim-snapshots-and-export-to-the-hie.md), [design](../specs/od-service-jobs-api.md#4-data-jobs-claim-snapshots-the-hie-export-the-itrans-carrier-list).)
- **Eligibility in 5010 through the OpenPMS API.** With the OpenPMS API as the clearinghouse, the eligibility request (270) is now sent in
  the current X12 version, 5010, and its answer read in the same version; other clearinghouses keep the 4010 request they accept. Nothing
  changes on screen. ([Design](../specs/clearinghouse-followups.md#8-ch-270-the-programs-270-in-5010).)
- **Claim images through the OpenPMS API.** With the OpenPMS API as the clearinghouse, the images attached in Edit Claim's Attachments
  tab go to the payer with the claim; Open PMS makes the attachment ID itself, and refuses a PDF or TIFF the API cannot print. Send
  Claims warns when a payer requires an attachment for the claim's procedures (radiographs, a narrative, perio charts) that the claim does
  not show; the warning never stops the send.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md#attachments), [design](../specs/clearinghouse-followups.md#9-ch-attach-claim-attachments).)
- **Changes from the OpenPMS API show at once.** When the API offers its event stream, the computer that retrieves claim reports picks
  up each report as soon as the API has it, Claims to Send and Clearinghouse Payers show the API's changes while open, and **Workflow
  alerts (n)** counts a new alert at once. The interval, Get Reports and Refresh stay for when the stream is down. Fixed with it: an
  OpenPMS API clearinghouse with no report folder was never retrieved automatically.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md#every-day), [design](../specs/clearinghouse-followups.md).)
- **The payer's claim number on the claim.** When a claim acknowledgement or status (277) or an ERA from any clearinghouse names the
  payer's claim number, Open PMS puts it in the claim's **Original Reference Num** (Edit Claim), where staff typed it by hand before,
  and a correction, replacement or void sends it. A number the claim already has is never replaced. Fixed with it: a 277 that did not
  carry the claim's own identifier never found the claim by the patient's name. ([Design](../specs/payer-claim-number.md).)
- **A claim's delivery in Edit Claim and the outstanding claims.** With the OpenPMS API as the clearinghouse, Edit Claim's **Delivery**
  row says where a sent claim is: held in Claims to Send, failed (with the reason), to mail, sending, delivered, mailed or cancelled, with
  **Claims to Send** to open the list holding it and **Send Again** on a failed claim, which asks first and puts the claim back to Waiting
  to Send. Setting a held, to-mail or sending claim back to Waiting to Send, Resend and Send ask first, so the payer does not get two
  copies. Outstanding Insurance Claims has a **Delivery** column (Held, Failed, To mail). Fixed with it: Claims to Send's advice for a
  failed claim (print it from Insurance Claims) did not work for a claim marked Sent; a failed claim sent again since shows **Sent again**.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md#a-claims-delivery), [design](../specs/consistency-fixes.md#1-f1-a-claims-delivery-state-in-edit-claim-and-the-outstanding-claims-ch-delivery).)
- **Retry a failed claim from Claims to Send.** With the OpenPMS API as the clearinghouse, Claims to Send's **Failed** has **Retry...**,
  **Retry by Mail...** and **Retry by Fax...** (shown when the payer's fax channel takes claims). Each reads the claim's delivery again and
  asks first, with the reason in the API's words and every part of the delivery; when the payer may already have the claim, the question
  warns "The payer may already have this claim. Sending it again could reach the payer twice. Check the payer's site first." and answers
  No by default. Needs Claim Send. ([How-to](../how-to/send-claims-through-the-openpms-api.md#retry-a-failed-claim),
  [design](../specs/clearinghouse-followups.md#10-ch-retry-retrying-a-failed-delivery).)
- **Initial or Replacement kept on the procedures.** A crown, bridge or denture marked Initial or Replacement in Edit Claim's **Crown,
  Bridge, or Denture** box is now saved on each of the claim's prostheses, so the electronic claim no longer asks again for what was chosen
  on the claim; the paper claim prints what the procedures say. **No** is offered only for a claim without one. A claim made before this
  sends as it was chosen. ([How-to](../how-to/choose-initial-or-replacement-on-a-claim.md), [design](../specs/claim-prosthesis-choice.md).)
- **Declined treatment options.** When the provider saves several treatment plans as options and the patient signs one in the patient
  portal or on the tablet, the Treatment Plan module shows the others as declined, in their own Declined and Chose columns; nothing is
  deleted, and a declined option cannot be signed. A plan's responsible party moved from under its heading to a Resp Party column.
  ([How-to](../how-to/see-declined-treatment-options.md).)
- **Find a patient by a claim number.** **Select Patient** has a **Claim Number** box: type the payer's claim number from a letter or
  website, or the claim number Open PMS sent, and the patient is found. ([How-to](../how-to/find-a-patient-by-claim-number.md).)
- **Scheduling releases.** With the OpenPMS API, a planned appointment's window has a **Scheduling** tab beside the Comm Log, where the
  provider decides how the visit gets scheduled: the patient books it online within the options the provider gives (with a count of the
  open times they leave in the next three weeks), or staff schedule it with an urgency that is also the appointment's ASAP. The Chart's
  Planned Appts tab shows each release, Treatment Plan's **Plan + Release** makes the planned appointment and opens its release, and the
  Planned Appointment Tracker's **Released** box lists the open releases for staff.
  ([How-to](../how-to/release-a-planned-appointment.md), [design](../specs/scheduling-releases.md).)
- **Release settings and each provider's defaults.** The online booking rule set's window (Setup > Appointments > Online Scheduling) has a
  **Releases** tab: releases on or off, how long a release stays open, what Soon means, the messages and tasks, and **automatic releases**
  that release routine work by procedure code with no one deciding. The provider's window (Lists > Providers) has an **Online Scheduling**
  tab for the provider's defaults (operatories, times, days out): one set, written into every rule set that covers the provider. A release
  made without them takes them, by hand or by an automatic rule, the latest date too. Saving needs Patient Services Setup.
  ([How-to](../how-to/release-a-planned-appointment.md#set-a-providers-defaults), [design](../specs/scheduling-releases.md).)
- **"Any time" for one release.** A planned appointment's Scheduling tab offers **Patient books online, any time**: the patient may book
  any open time in the provider's schedule, the provider's defaults set aside for that release. Offered when the OpenPMS API offers it.
  ([How-to](../how-to/release-a-planned-appointment.md), [design](../specs/scheduling-releases.md).)
- **Predeterminations decided by the provider.** With the OpenPMS API, the Treatment Plan module has a **Predet** column: the provider
  ticks the procedures that need a predetermination (a click, or Space for the selected rows), and Open PMS makes the preauthorization
  and sends it through the clearinghouse by itself once the provider moves on. The column then shows when it was sent and the payer's
  answer (plan pays / patient pays), and a sent one can be withdrawn with a task. The `[PreAuth]` marker, the Chart reminder and the
  appointment tag follow the decision and count the same codes as the column, the practice's own list included; a code only a secondary
  carrier lists is still marked `[PreAuth]` (its predetermination is made by hand). A procedure that only treatment options the patient
  declined hold shows `Declined` with the date in the column, is not flagged, and gets no predetermination. Deciding needs the new **Predetermination Decision** permission; the codes, the quiet time and
  the follow-up tasks are set in Setup > Family / Insurance > **Predeterminations**. While the answer is out, **Edit Appointment**
  says when it is expected (booked before then, the patient's portion is an estimate), shows the payer's figures once answered, and warns
  in red when the payer's estimate lapses before the visit. When something stops the preauthorization (no clearinghouse, a "Do not bill
  to ins" procedure, a claim that cannot be sent), the OpenPMS API raises a workflow alert with the reason, shown in the Workflow window,
  which clears by itself once the predetermination is sent.
  ([How-to](../how-to/decide-predeterminations.md), [design](../specs/predetermination-decision.md).)
- **Billing runs in the OpenPMS API.** Repeating Charges, Recurring Charges, the Family Balancer and a dynamic payment plan's charges now
  run in the OpenPMS API: each window asks the API, shows its progress, and can stop the run (the run goes on if Repeating Charges is
  closed). The API runs them on schedule too, in order before aging and statements, and posts the OpenPMS API clearinghouse's ERAs itself.
  A recurring charge whose outcome is unknown is never charged again by itself: Recurring Charges highlights it, and **Send** asks
  whether it was charged. The card processors' setup windows also send changed credentials to the API, and **Test** runs the API's test.
  Desk card charges, refunds, voids and saved cards stay in the program. Database Maintenance's Family Balance no longer asks for a fixed
  password; Security Admin is the check. Without an API that runs a job, its window says so and runs nothing.
  ([How-to](../how-to/run-billing-charges-through-the-openpms-api.md), [design](../specs/od-service-jobs-api.md#7-billing-jobs-repeating-payment-plan-and-recurring-charges-the-family-balancer-automatic-era-posting).)
- **Statements and aging through the OpenPMS API.** Statements, their documents, e-statement accounts, dunning messages and every aging
  run now go through the API, on every computer (fork migration step 2026121240). Create List and Send work as before, with a progress
  window and Cancel in place of Pause; the API e-mails from the clinic's or practice's statement address and sends the electronic ones; the
  mail and in-person statements come back as one print batch, printed from a preview, and **Print Batches** in the Billing List reopens one
  that waits. Print and Preview show the API's PDF, drawn from the practice's layouts. Electronic Billing's sign-ins are kept in the
  API's key store and never shown again. Preferences > Account - General no longer has **Clear aging lock**. Statements sent from the
  Billing List now record what they billed, as statements printed one at a time always did, so **Late Charges** may now reach them.
  ([How-to](../how-to/send-statements-and-age-accounts.md), [design](../specs/scheduled-processes-api.md#4-statements).)
- **Merge Patients through the OpenPMS API.** Tools > Misc Tools > Merge Patients asks its questions as before, the patient fields
  included, then the API does the merge and moves the image files; the window says when files stayed on the merged chart. The recalls
  stay on the merged chart, as before, and the kept chart's recalls are brought up to date. The EHR record now moves to the kept patient
  when only the merged one had it (Open Dental meant to move it but did not). ([How-to](../how-to/send-statements-and-age-accounts.md#merge-patients).)
- **Notes are typed in group notes** (staff request). A click in a group note's note line puts the cursor exactly there without moving the
  list, and the box is just the note's lines. A procedure's own note is no longer typed in the list: its double-click opens Procedure
  Info, whose note is read-only, and **Group Note** is second on the right-click menu, for one procedure or several. The setting
  "Double-click a procedure to edit its note" is gone. ([How-to](../how-to/type-notes-in-progress-notes.md), [design](../specs/fb3-revisions.md#2-fb-3a-chart-notes-are-group-notes).)
- **Default notes go into the visit's group note** (owner's request). When procedures are set complete, their codes' default notes (the
  treatment-planned one, then the completed one) go into the visit's group note, made if the visit has none, ready to fill in; procedures
  no longer get them as notes of their own, and planned procedures get none. Procedure Info says where the visit's note is.
  ([How-to](../how-to/type-notes-in-progress-notes.md#default-notes), [design](../specs/fb3g-default-notes.md).)
- **The tooth chart resizable** (staff request). Drag the grip at the tooth chart's lower right corner to make it larger; treatment entry
  and Progress Notes move right and the parts under it move down. The size is kept per user; it goes back to the usual size while a
  module is shown beside Chart. Treatment entry is now as wide as Progress Notes. ([How-to](../how-to/resize-the-tooth-chart.md).)
- **The Family module narrower** (staff request). Recall is under Family Members, with its Notes in the rest of the width; Insurance Plans
  is as wide as its plans; beside another module, Family needs 600 px. ([Design](../specs/fb3-revisions.md#4-fb-3c-the-family-module).)
- **Delete in the Treatment Plan module** (staff request). Select planned procedures and click **Delete** or press the Delete key; Yes is
  the default. The Chart's Delete asks the same Yes/No question. ([How-to](../how-to/delete-procedures-from-the-treatment-plan.md).)
- **Visits on procedure buttons** (staff request). Edit Procedure Button shows each code's abbreviation and a Visit; a plan made with
  several buttons continues the visits (an implant at 1 to 4, then a crown at 5 and 6), as Tx Plan priorities. A new fork table keeps the
  visits (fork migration step 2026121101). ([How-to](../how-to/set-visits-on-procedure-buttons.md).)
- **">" on menu items with a submenu** (staff request), in Setup and every other menu.
- **Removed: importing prescription templates from a file.** Rx Setup no longer has **Import...** (added in 0.3). A practice's reference
  data, its prescription templates included, is kept as reviewed SQL and applied to the database outside the program; Rx Setup's Add New
  and editing are unchanged. ([Owner decision](../decisions/owner-questions.md#rx-setups-import-removed-2026-12-07).)
- **Fixed: CRM contact window stopping the program when placing a call** (staff report): resting the mouse on the Call button
  (or Send, Picture or Add to Open PMS) stopped the program with "Window must be the root of the tree". A button's tooltip is now
  an ordinary tooltip, as WPF expects.
- **Every window in the new look** (owner report). Graphic Reports' charts (Edit Cell, the dashboard's cells) draw in the program's fonts
  and colours, each cell with one thin frame, and the print windows' preview in the program's grey; printed and exported charts are
  unchanged. The imaging capture notice and acquisition status window, the Topaz signing window, the camera windows, the mobile sheet
  preview and Eligibility Response's print preview have the program's title bar and controls, and the dashboard's and other small windows
  take the office's title bar colours. ([Design](../specs/dash-theme.md).)
- **Maintenance, stock, clock and radiology alerts from the OpenPMS API.** Maintenance reminders, low stock and expiring lots, the
  database server's clock check, scheduled radiology procedures without an order and the database connections alert are raised by the
  OpenPMS API and appear in the **Alerts** menu of the users they are for: a maintenance item's assignee (or one alert for its group),
  the holders of Inventory Adjust for stock, everyone for the clock and the connections. Acknowledging a group's alert acknowledges it
  for all of them; maintenance and stock alerts go away by themselves once the work is done. **Open** goes to the maintenance board on
  the item, Supply Inventory on the supply or the Radiology Order List. Program computers no longer run these checks.
  ([Design](../specs/od-service-jobs-api.md#3-alerts-the-api-raises).)
- **Podium, CareCredit, PaySimple's ACH checks and Transworld through the OpenPMS API.** The API sends Podium's invitations, opens
  CareCredit's pages and checks their results and QuickScreen batch, checks PaySimple's ACH payments, and sends Transworld's placements,
  status changes and account updates; the program's timers for them are gone. Their passwords and keys are kept by the API only: the
  setup windows say whether each is set. Podium's integration name and CareCredit's partner code are the practice's own and required.
  Transworld Setup has **Test connection**. PaySimple's charges at the desk are unchanged. HL7 messages name Open PMS as their sending
  application, a setting in Setup > Advanced Setup > HL7. ([How-to](../how-to/connect-podium-carecredit-paysimple-and-transworld.md),
  [design](../specs/od-service-jobs-api.md#5-outside-vendors-podium-carecredit-paysimple-transworld-other-clearinghouses-reports).)
- **Updates install themselves again.** Since 0.1 a workstation's update closed the program and copied nothing, because of how the
  folder was passed to the copier on .NET 10; until this version is published, update workstations with the setup. Now each computer
  updates from the database without asking: at startup and when it becomes active again after the idle time. While someone works, Alerts
  says "A new version is available" (checked every 30 minutes; Setup > Update Setup changes it, 0 turns it off). **Help > Update** shows
  this computer's version, the published one and the update server, with **Update** or **Publish This Build**; Open Dental's download
  controls are gone. The copier stops only the programs running from its own folder. Logs go to `C:\ProgramData\OpenPMS-Dental\Logger`,
  one folder per computer. ([How-to](../how-to/update-the-program.md), [design](../specs/update-check.md).)
- **Updates without an administrator.** A new service, Open PMS - Dental Updater, installs a release signed with the office's release
  key, so the other computers update without asking for an administrator. The update server makes the key once (Help > Update > Setup,
  **Create Release Key**, Security Admin) and signs what it publishes; each computer's administrator confirms the key's fingerprint once.
  Unsigned releases update as before, with an administrator. Each release's setup now has a GitHub attestation, checked with
  `gh attestation verify`. ([How-to](../how-to/update-the-program.md#sign-releases-with-the-office-release-key),
  [design](../specs/update-service.md).)
- **Update Setup is shorter.** Open Dental's update-server address, website path, web proxy, msi buttons and "Simultaneously update
  other databases" are gone from it: nothing used them. Their values stay in the database. Notification Time, Recopy and the check
  interval stay; the update server is named in Setup > Preferences > Main Window - General > Miscellaneous, as before.
  ([Design](../specs/update-setup.md).)
