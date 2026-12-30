# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.5.3 until it is released; the release renames it to `v<version>.md`. The notes of
0.5.3 are [v0.5.3.md](v0.5.3.md).

Releases are not code-signed yet: how to check this release's files is in the [code signing policy](../code-signing-policy.md), and what
the program sends, and when, in the [privacy statement](../privacy.md).

## So far

- **The Setup menu is in groups:** 15 entries instead of 40. No window is gone or renamed, and the permissions are the same
  ([SETUP-MENU](../specs/setup-menu.md)). Where to find what moved:

  | In Setup, open | For |
  |---|---|
  | Appointments | Schedules |
  | Family / Insurance | Insurance Verification, Required Fields |
  | Account | Fee Schedules, Fee Schedule Groups |
  | Chart | Auto Codes, Auto Notes, Code Groups, Dictation, Laboratories |
  | Manage | Automation, Reports, Softphone, Tasks |
  | Forms and Notes | eForms, Letters, Questionnaire, Quick Paste Notes, Sheets, Spell Check |
  | Users and Security | Alert Categories, Front Desk Devices, Security, Security Add User, Security Badges |
  | Advanced Setup | Data Paths, Dental Schools, Requirements Needed, SSH Host Keys |

- **A setting is in one place** ([SETTINGS-PLACES](../specs/settings-places.md)). No setting is gone, and none has another value. The Enterprise pages of Preferences no longer repeat what another page has:

  | Setting | In Preferences, only on |
  |---|---|
  | Process signal interval, inactive minutes | Main Window - Miscellaneous |
  | Hide patients from restricted clinics, refresh while typing | Main Window - General |
  | Phone numbers in a separate table, claim snapshots, new clones in a super family | Family - General |
  | Automated aging run time | Account - General |
  | Clinic of patient payments, prompt for the payment type | Account - Payments |
  | Claim ID prefix | Account - Claim - Send |
  | Max number of statements per batch | Manage - Billing Statements |
  | Appointments require procedures | Appointment - General |
  | Force op's hygiene provider as secondary provider | Appointment - Appearance |

  Settings with a window of their own are only there. The Preferences page they were on has a line with a button that opens the window, and the search of Preferences still finds the page by a setting's old words:

  | Setting | In Setup | Button in Preferences |
  |---|---|---|
  | Strong passwords, automatic logoff time, typing the user name to log on, "Lock includes administrators" | Users and Security > Security, Global Security Settings | Enterprise - General |
  | How strictly payments and adjustments are tied to procedures, hide paysplits by default | Account > Allocations | Enterprise - Account |
  | When clearinghouse reports are received | Family / Insurance > Clearinghouses | Enterprise - Account |
  | Show all transactions since zero balance | The Billing window's Defaults | Enterprise - Account |
  | The separate reporting server | Manage > Reports, the Report Server tab | Enterprise - Reports |
  | Super Families, Patient Clone | Advanced Setup > Show Features | Enterprise - Family, Ortho |

  These were only in Preferences, and are with their subject now, with the same line and button on the page they left:

  | Setting | Now in Setup | Button in Preferences |
  |---|---|---|
  | First day of week for overtime, ADP export includes employee name, paid 30 minute breaks, time cards use local time | Manage > Time Cards | Manage - General |
  | "Tasks, 'Main' and 'Reminders' tabs require manual refresh" | Manage > Tasks | Enterprise - Manage |
  | Default unearned type, unearned income to providers, the prompt to allocate unearned income; income transfers: negative production as income, limit to patient payments, the provider income transfer window | Account > Allocations | Account - Payments, Claim - Receive |
  | Make Recall searches for openings, no recall appointments on the Unscheduled List | Appointments > Recall | Appointment - General |
  | Fee Schedule Groups, Google Maps in Edit Patient | Advanced Setup > Show Features | Enterprise - Family, Family - General |
  | Claim attachment export path, the folders for image import and automatic import | Advanced Setup > Data Paths | Claim - Send, Imaging - General |
  | Deposit Software, accounting invoice attachments in the database | not in the Setup menu: the Accounting window, Setup | Manage - General |

  These windows save by themselves when you press their own Save (Time Cards at each click), and ask their own permission: Security Admin for Global Security Settings, Billing for Billing's Defaults, Show Features for Show Features, Accounting Edit for the Accounting window's Setup.
- Clearinghouses: saving the window on another day with nothing changed no longer writes the time to receive reports again, and turning "Receive Reports by Service" off reaches the other computers at once.

- **Preferences has no Experimental page:** "Transactions attached to a procedure offset each other before aging" is on Account - General, an ordinary box, checked until somebody unchecks it. Aging works as before.
- **Messages that name a place in the menu name the right one:** some sent staff to Setup > Miscellaneous, Setup > Providers or Setup > Email, which the menu does not have.
- **The Account says whether a claim arrived:** in place of Sent, a claim sent through the OpenPMS API shows **Delivered** with the payer's claim number (Edit Claim says it with the same words), or **Failed** and whether to check with the payer first; one set
  back after a failure shows **Waiting to Send (last try failed)**, or that the payer may have it. On the screen only: statements keep Sent
  ([how-to](../how-to/send-claims-through-the-openpms-api.md#in-the-account); [ACCT-DELIVERY](../specs/account-claim-delivery.md)).
- **A claim the payer may already have is not sent twice:** when a payer's site stops answering, the claim is looked for there for some days, and a site can take a day or more to list it. Open PMS said that
  such a claim is tried again by itself, or that it did not arrive. It now says **May be with the payer: don't send it again**, and then to ask the payer; and every way to send or
  print it again (Edit Claim, Insurance Claims, Claims to Send) warns first, with No as the default
  ([how-to](../how-to/send-claims-through-the-openpms-api.md#a-claim-that-may-be-with-the-payer); [MAY-BE-WITH-PAYER](../port-notes/MAY-BE-WITH-PAYER.md)).
- **A claim that is sent already and is not sent again says why:** which send it is about, for example that its letter still waits to be printed and mailed. Before, only that the claim was sent.
- **With Legacy Open Dental claims on:** if the program or the computer stopped while a batch was being handed to the clearinghouse, its claims waited as if they had never gone, and could go twice. They now
  have the warning "May have been sent", and Open PMS asks before they are sent again ([MAY-BE-WITH-PAYER](../port-notes/MAY-BE-WITH-PAYER.md)).
  And when nobody knows whether claims went out, the message no longer says to send them again if the clearinghouse does not list them: a claim can be listed late. It says to ask the clearinghouse first (in Canada the carrier or
  the network), and the question before a send asks the same. The claim's warning in Send Claims says so too.
- **A preauthorization made by hand is no longer sent by itself.** Open PMS sends by itself only what the provider ticked in the Predet column.
  One that somebody made with the PreAuthorization button waits in Insurance Claims until a person sends it.
  A predetermination that may have been sent is left alone, and its alert no longer counts again each time the treatment plan is opened.
- **A predetermination of which nobody knows whether it went** is no longer reported as one that the clearinghouse did not take, which could make staff send it twice. The Treatment Plan's Predet column shows **Sent?** and
  says to ask first, and the alert says it too once the API knows the reason ([how-to](../how-to/decide-predeterminations.md)).
- **Database Maintenance and balances:** **Pay Plan Payments** and **Conversion Payment Dates** left the balances of the families they changed as they were until the next aging. They are brought up to date at the
  end now. Three checks are right too: insurance payment plans without a guarantor and saved cards without a payment plan are no longer logged as fixed, and splits without a payment are named, not an error, when every payment
  type is hidden ([bugs 81 to 84](../specs/api-ledger.md#9-bugs-found)).
- **The Audit Trail names the computer again** for what goes through the OpenPMS API (claims, recalls, statements, e-mail, for example): it named the API, the same for every computer. This needs the API of this
  release.
- **Notes across the whole row in Progress Notes:** a procedure's or group note's text wrapped under the Amount column, leaving the rest
  of the row empty. It now runs to the last column, open or closed, and on the printouts of Progress Notes and of an appointment's
  procedures ([FB-4k](../specs/fb4-revisions.md#14-fb-4k-a-note-across-the-whole-row)).
- **An auto note that lists the visit's procedures:** Setup > Chart > Auto Notes has a built-in prompt, **Completed Procedures**, first in Available
  Prompts. In a group note it is replaced by the note's completed procedures, one per line, as the appointment shows them (`#4-MO-Comp2`).
  Written while they are still planned, it fills itself in when they are set complete. A code's default note can carry it: the group
  note the program makes for default notes now takes every procedure completed at the visit, so it lists them all
  ([how-to](../how-to/type-notes-in-progress-notes.md#list-the-visits-procedures-with-an-auto-note);
  [AUTONOTE-PROCS](../specs/autonote-completed-procedures.md)).
- **The visit's group note made when the patient arrives:** Auto Note Edit has a **Procedure codes** box (codes and ranges, as in a code
  group). When a patient is marked arrived, the visit's group note is made with the auto notes of the appointment's procedures, each once,
  their questions left for **Edit Auto Note**; the procedures are attached, so a Completed Procedures prompt fills at completion
  ([how-to](../how-to/type-notes-in-progress-notes.md#the-visits-group-note-when-the-patient-arrives);
  [AUTONOTE-ARRIVE](../specs/autonote-on-arrival.md)). A new table of the program's own, `autonoteproccode` (step 2026122101).
- **Sort Select Patient by a column:** click the header of PatNum, LastName, First Name, Age, Status or a phone column to list the patients in
  its order, again to reverse it. It sorts every patient the search matches, not only the page, and Next and Previous follow it
  ([how-to](../how-to/sort-the-select-patient-list.md); [PATSELECT-SORT](../specs/patient-select-sort.md)).
- **Select Patient's pages skip no one:** with phone numbers searched through the phone number table, each page after the first left out one
  patient, and the pages came in no fixed order; and two patients of the same name at a page's edge could show twice or not at all. Both
  were Open Dental's ([PATSELECT-SORT](../port-notes/PATSELECT-SORT.md)).
- **A lingual Class V surface:** Enter Treatment and Edit Procedure have an **L5** button beside L, for a Class V at the lingual gum line, and
  the tooth chart paints it as a band there. The facial Class V button V is now labelled **B5** (shown as F5 on front teeth; in Canada it stays
  5). Surfaces read B5, F5 and L5 everywhere they are shown; claims still send L, and B or F
  ([how-to](../how-to/chart-a-lingual-class-v.md); [LINGUAL-V](../specs/lingual-class-v.md)). A new table of the program's own,
  `proclingualclassv` (step 2026122201).
- **Chosen surfaces show again:** in Enter Treatment and Edit Procedure a chosen surface's button is tinted in the accent colour. Since the new
  look, a chosen surface's button looked like the others ([SURF-CHOSEN](../port-notes/SURF-CHOSEN.md)).
- **Dictate a chart note** ([how-to](../how-to/dictate-a-note.md)): **Dictate** beside Auto Note in the Group Note and Append Note windows, and on the
  right-click menu of a group note typed in Progress Notes. In Edit Procedure it opens the visit's group note and records into it. Speak, press Stop and Send, check the text, add it to the note. Dictations not
  reviewed yet wait in **Dictations (n)** on the main toolbar. A provider's worn microphone and buttons start and stop it without touching the
  screen. The text is made on the practice's own transcription computer; nothing leaves the practice unless it turns on drafts (below). Off until the practice turns it on in
  Setup > Chart > Dictation, and each user needs the new **Dictate** permission (Security, Chart Module). It needs an OpenPMS API that serves its speech part.
- **Setup > Chart > Dictation** ([how-to](../how-to/set-up-dictation.md)): turn dictation on and name its folder, test a computer's microphone, choose a shortcut key and whether you press or hold
  Dictate, assign each provider's microphones and buttons, and see how the transcription computer is.
- **Chart perio by voice** ([how-to](../how-to/chart-perio-by-voice.md)): with dictation on, **Start Voice Charting** in the Perio Chart takes the place of the
  microphone button. Call the readings out, with bleeding, recession, mobility, furcation and "skip", and they go in as you speak, read by the practice's own
  transcription computer. The panel shows in large where the next readings go, and what was heard; when a phrase was not caught, or an option of the chart was changed, nothing more is
  entered until the tooth and side are said or a cell is clicked. A worn microphone's **Perio** button opens the chart, adds today's exam when there is none, and
  starts it. It pauses itself after 5 minutes without a reading, or the minutes set for the computer in Setup > Chart > Dictation. The window's own speech
  recognition stays, for practices without dictation and for when the transcription computer is off. It needs an OpenPMS API that serves live phrases.
- **Chart an exam by voice** ([how-to](../how-to/chart-an-exam-by-voice.md)): the Chart has a **Dictation** tab while dictation is on for the practice. Press **Voice Charting** and call the
  exam out ("missing one and sixteen", "MO amalgam on three", "watch nineteen occlusal"): each becomes a line in the list and a half-strength mark on its tooth. Check the lines,
  correct them, and press **Add to Chart**; nothing is saved before, and what was not understood is listed as said. **Dictate** > **Exam** does the same from one recording. A worn
  microphone's **Observations** button opens the tab and starts it. PFM, ceramic and metal bridges each get their own codes. **Setup > Chart > Dictation, Words**
  ([how-to](../how-to/set-up-dictation.md#7-check-the-words-for-kinds-of-work)) has your procedure code for every kind of work, filled in beforehand from your Auto Codes, buttons and code
  list for you to check. It needs an OpenPMS API that serves live phrases ([SCRIBE-2b](../port-notes/SCRIBE-2b.md)).
- **Dictate treatment** ([how-to](../how-to/dictate-treatment.md)): **Dictate** > **Treatment** on the Chart's Dictation tab, or a worn microphone's **Treatment** button. Say what you plan and what you did; each
  becomes a line that says what it will do: plan it, set the planned procedure complete with its fee, or record existing work that is not billed. Correct the lines, tick what is right, and press **Add to
  Chart**: nothing is planned, completed or billed before. A completed line is ticked for you only when your words say plainly that it was done; one dictated on another day waits, names that day and is
  entered with it; what you said that is in no line is listed. Working lengths of a root canal become lines for the visit's note. It needs drafts turned on and an OpenPMS API that makes
  them ([SCRIBE-4b](../port-notes/SCRIBE-4b.md)).
- **Dictate next steps, a lab case or medical history** ([how-to](../how-to/dictate-next-steps.md)): each becomes a line with **Open**, which opens the planned appointment, the task, the
  referral, Edit Lab Case or Medical with your words filled in or beside it; you check and save that window as always. Edit Lab Case and Medical have **Dictate** of their own. Allergies, medications
  and problems are never entered for you, and prescriptions are not dictated ([SCRIBE-6](../port-notes/SCRIBE-6.md)).
- **What turning drafts on means has grown:** the text of a dictated treatment, next step, lab case or medical history is sent to the language model as soon as it is transcribed, not
  only when a summary is asked for. Setup > Chart > Dictation says so where drafts are turned on.
- **A summary of a dictation, or an auto note filled from it** ([how-to](../how-to/dictate-a-note.md#a-summary-or-an-auto-note-filled-in)): the Dictation window's new
  list **Show** has As Dictated, Summary and Filled Template. A draft is made by the practice's OpenPMS API with a language model when the user asks for it, or by itself as soon as the text is
  ready for a user who chose to see one of the two first (**Show first**, asked once); what was not found in the dictation is marked, and nothing goes into the note before it is read and added. Off until the practice turns it on in Setup > Chart > Dictation, which says what then
  leaves the practice ([SCRIBE-3](../port-notes/SCRIBE-3.md)). Any dictated note can be filled into an auto note, also one dictated before drafts were turned on, and what was taken out of the text before it was sent is named
  (a birth date, a phone number); both need a current OpenPMS API ([SCRIBE-API](../port-notes/SCRIBE-API.md)).
- **Hear a place of a dictation again** ([how-to](../how-to/dictate-a-note.md#play-start-over-throw-away)): click in its text and the recording plays from that passage, which is underlined; in a summary or a filled template, from
  where those words were said. It needs a current OpenPMS API ([SCRIBE-API](../port-notes/SCRIBE-API.md)).
- **Claim narratives, referral letters and visit summaries written from the chart:** with drafts on, **Write Narrative...** in Edit Claim ([how-to](../how-to/write-a-claim-narrative.md)),
  **Write Letter...** in the patient's Referrals ([how-to](../how-to/write-a-referral-letter.md)) and **Visit Summary** in the Chart's Print menu and Edit Appointment
  ([how-to](../how-to/write-a-visit-summary.md)) draft a text from the notes, findings and procedures you tick. Each sentence shows the words it rests on, and what is not in the notes is marked until it is confirmed or written anew. A text with a blank in brackets left is not used.
  Nothing is saved, printed, sent or filed without your button. A summary's aftercare is read and ticked before it goes out, every medicine, dose and time in it is confirmed or taken
  out, and the practice can keep its own aftercare text for its procedures, without medicines. It needs an OpenPMS API that makes drafts, and for visit summaries one that marks general
  aftercare; an older one is named where the button is ([SCRIBE-7](../port-notes/SCRIBE-7.md)). **Write Again** changes the draft as you have it ([SCRIBE-API](../port-notes/SCRIBE-API.md)).
- **Record a visit** ([how-to](../how-to/record-a-visit.md)): at the appointment types the practice chooses, **Record Visit** in Edit Appointment and the Chart's Print menu records a consultation and
  makes a note of it, section by section, for the visit's group note. The patient agrees to the practice's own text first, the announcement is read aloud at each recording, and
  everyone in the room is asked: with a No, or no answer, the recording is deleted at once. While it records, a red bar with **Pause** and **Stop** stands on every window of Open PMS on that
  computer, in a second copy of it too; a computer that is locked or asleep pauses it. A sentence that was not found in the conversation is marked, and nothing goes into the note before each
  section is ticked. A recording sent on a later day still goes into the note of the day it was recorded. Medical shows the patient's answer and takes a new one.
  Off until the practice turns it on in Setup > Chart > Dictation; recording laws differ by state. It needs drafts, and an OpenPMS API that keeps the patients' answers
  ([SCRIBE-8](../port-notes/SCRIBE-8.md)).
- **Long texts in the OpenPMS API's settings** (over 200 characters, or of several lines) can be typed in Edit Setting.
- **Inbox (n)** on the main toolbar shows how many contacts wait in the CRM's follow-up inbox; the number was never drawn before.
- **The setup no longer carries an unused library:** `Whisper.net.dll` and `Microsoft.Extensions.AI.Abstractions.dll` are gone, and running the setup
  over an earlier version deletes them ([SCRIBE-0](../port-notes/SCRIBE-0.md)).
- **Why a claim is still Waiting to Send:** Edit Claim's Delivery line says when the claim waits for its earlier delivery, which the OpenPMS API is still
  working on, and when an earlier delivery was cancelled because the claim goes out new. It goes with the API's change that never sends a claim
  twice by itself.
- **Permissions nobody could be given:** seven checks asked for a permission that is only for the audit trail, so everybody was refused but the groups that once had
  Set All. Now: releasing a claim held for its seat, or keeping it waiting, needs **Send Claims**; adding a family member from a form and making a chart from a CRM
  contact need **Patient Edit**; converting pending insurance needs **Insurance Plan Edit** (and Carrier Create for a new carrier); a card terminal and saving the card
  in Global Payments need nothing beyond the payment itself. The claims and the CRM ones also need the OpenPMS API's matching change.
- **A benefits request the payer has not answered** says that it can take some hours and need not be asked again: the OpenPMS API keeps asking a slow payer's
  site for up to half a day.
- **Less waiting for the database:** each question the program asks the database takes one trip over the network, not two. Staff notice it most over Wi-Fi or
  between buildings: opening Edit Appointment waited for 78 trips, now for 39 ([SPEED](../specs/speed.md)).
- **Reports open faster:** a printer is asked for its paper and its settings once, not four times for each report. That saves the better part of a second for every report after the first, more with a slow printer. It is asked
  again to print, when the default printer is another one and after Printer Setup ([SPEED](../port-notes/SPEED.md)).
- **Print Preview opens at once** (labels, postcards, prescriptions, claims and all others): it waited three seconds and more for the printer. The printer is asked now while the window is open, so a network printer that takes
  long doesn't hold the program. The pages are the same. Reports and printing ask the printer less too ([SPEED](../port-notes/SPEED.md#print-preview-shows-first-built)).
- **Graphic Reports opens faster** for a user who has not saved tabs: the default ones are built and read once, not up to three times.
- **Edit Appointment opens and closes faster:** closed without saving, it no longer loads the whole schedule again when nothing was changed; changes of other computers show in the
  schedule at once, also behind the open window. The program also starts with fewer questions, and another patient in Images reads the list of images once, not twice.
- **X-rays load in the background,** several at once: a mount or a large image opens at once, its pictures appear in their places as they are ready, and another patient or image can be
  chosen meanwhile. The buttons that work on a picture are grey until it is there. The Chart's strip of small pictures no longer holds the Chart up.
- **After a lost connection** a task in the background that waited goes on as soon as the program is connected again; before, it never heard of it and tried by itself.

- **Windows Accounts** (Setup > Users and Security > Security, in its menu): every user with the Windows account they are linked to, whether that account is active, and when it last signed them in by itself. Users who have an account
  of the same name are linked together with one click; whoever has an account that is switched off, or one that another user has too, is marked ([how to](../how-to/link-users-to-windows-accounts.md)).
- **The Audit Trail** has a line when a user is linked to a Windows account or no longer linked, also from Edit User. Before, it had none.

## Who may do what, and rules

### Patients and appointments

([design](../specs/inventory-answers.md); [port note](../port-notes/RULES-A.md))

- **Birth dates and Social Security numbers are masked on every screen** for a user without the right to see them (Setup > Security: View Patient Birthdate, View Patient SSN), not only in Edit Patient, the Family module, the Chart and
  Select Patient. With the right, **View** (in the box, or in a list's right-click menu) shows one where your practice masks them for everybody, and each look is in the Audit Trail. In the windows of electronic EOBs a payer's Social Security number is masked for everybody, and in the text of a message or a report (Raw Message, Send Claims' history, eligibility, HL7, collections) numbers and birth dates are masked without the right; the rest of the text stays readable. Ages stay shown. The fixed reports show birth dates to whoever may run them, as before; so does the window of Outstanding Insurance Claims. Printing, letters, claims and exported lists have
  them in full, as before ([where, and what stays as it was](../specs/private-fields-on-screens.md#3-the-places)). The benefits page of a clearinghouse hides them like every other window; its Print has them. The sign-in for the clearinghouse within a message is shown as x's, on paper too.
- **Claim Status Response** leaves the receipt and the process date empty when the answer has none. It showed 1/1/0001.
- **"All" in a clinic box means the clinics that you may see** (owner, 2026-12-27). For users who are limited to clinics this is now so in: Unscheduled List, Track Planned
  Appointments, ASAP List, Confirmations, Recalls, Reactivations, Batch Insurance Payments, a new deposit, ERAs and ERAs Automatically Processed, X-Web Transactions, Payment Plan Templates, Select Referral,
  Insurance Payment Fix, and the reports Insurance Payment Plans Past Due, Broken Appointments, Provider Payroll, Treatment Plan Presentation Statistics and Custom Aging.
- **What has no clinic is shown to everybody,** and hidden clinics count as yours, in every report too (owner, 2026-12-27). For users who are limited to clinics these showed no such rows: Send Claims with Claims to Send, Deposits, Recall Reminders, Billing List, CareCredit and Card
  Transactions, Recurring Charges History, TSI Message History, Online Payments, Lab Cases, Medical Labs, and the two aging reports. For users who are not limited, and without clinics, nothing changes.
  Where a list has no "All", they can now choose "Unassigned": CC Recurring Charges, the Insurance Verification List, and, with the preference Enterprise Appointment Lists, Unscheduled List, Track Planned Appointments, ASAP List, Confirmations and Recalls.
- **Tasks of users who are limited to clinics:** "All" in the Task Filter shows the tasks of your clinics and those without a clinic, as a list without a filter already did. Search, Open Tasks, Patient Tasks and Tasks of an appointment follow the lists.
  So do pop-ups, reminders, the number beside Tasks and the numbers of new tasks beside the lists: a task of another clinic no longer comes up because you follow its list (owner,
  2026-12-28). This holds whatever the Task Filter's default is, also when it is Disabled; staff who are not limited to clinics, and practices without clinics, see everything as before.
- **Reactivation list:** only contacts since the patient was last seen count, also for the choice of the letter; those of an earlier reactivation counted for ever. Only a scheduled appointment (or today's
  completed one) keeps a patient off the list, not a broken one.
- **Edit Patient, DoseSpot Consent** (DoseSpot may share the patient's medication history): once the Chart's clinical records go through the OpenPMS API, ticking it needs the permission Rx Create, because this computer then has to be given the
  practice's keys. Without the permission the box is disabled and names it. Turning on "The server contacts DoseSpot (keys stay on the server)" in eRx Setup, DoseSpot, ends the limit: whoever may edit the patient can record the consent, as before.
- Medical Labs: a clinic without a lab account number has no labs of its own. Before, choosing it showed the labs of every clinic.
- Family: moving family members, Set as Guarantor, super families and clones need the Patient Edit permission, and each leaves a line in the Audit Trail.
- Chart: deleting planned appointments needs the Appointment Delete permission and is in the Audit Trail.
- Changing a patient's referral, or its place in the list, needs the Referral, Add to Patient permission. Without it staff can still look.
- Double booking is checked for the provider the appointment gets where you drop it, against that provider's whole day, also appointments your view does not show.
- Confirmation List: setting a patient to arrived, seated or dismissed there records the time and makes the visit's group note, as on the schedule. Clicking the same status again keeps the first time.
- A patient who has images or eForms can no longer be deleted; the message says how many there are. Pending insurance is deleted with the patient.
- HL7: a message with another patient's e-mail address is no longer refused; the address is left out and the message's note says so.

### Treatment plans, insurance and setup

([design](../specs/inventory-answers.md); [port note](../port-notes/RULES-B.md))

- Scheduled Processes: adding, changing and deleting a time needs the Setup permission; everyone can still look.
- Insurance Plans, Hide Unused, and Import Ins Plans 834 need the Insurance Plan Edit permission.
- **A yearly limit for a code group, such as implants, is no longer shown as the plan's annual maximum.** It took the place of the real one wherever the insurance maximum and what remains of it are shown: Account, the
  insurance boxes of the Treatment Plan and its printed form, Insurance Remaining, sheets, and the report Treatment Finder.
- **Insurance estimates: a limit for a code group is used up by what was paid.** When the plan's annual maximum stands on the category General, as many do, what the insurance had paid for the group's procedures was not taken off
  the group's own limit, so the next one was estimated too high. The same was true of a family limit for a code group or a code outside the category General, such as orthodontics.
- **Insurance estimates: a deductible is taken once.** A single code's own was asked for with every procedure of the year. Example: $100 general and $50 for D2740; the first crown took the $50, and the estimate of a
  second one took $50 again; now it takes nothing. In a plan whose deductible stands on a category, the category General included, one that was partly used was taken for used up. Example: $100 on General or on Major, $60 of
  it used; the next estimate took $0; now it takes the $40 that are left.
- **Insurance boxes and Treatment Finder: orthodontics without a limit of its own is left out where the estimate leaves it out.** A maximum on the category General isn't used up by orthodontics, and in Treatment Finder
  the family's maximum never is. Example: $1,000 on General, $700 paid for orthodontics; the estimate had $1,000 left and the box $300, and now both have $1,000.
- **Insurance estimates: a lifetime deductible is taken once in a lifetime.** Only what was paid in the benefit year was looked at, so it was asked for again every year. Example: $50 for life, paid two years ago; the next
  estimate took $50 again, and now takes nothing.
- **Insurance estimates: a family limit doesn't hide what a person used.** With a yearly maximum for the person and another one for the family on the category General or on the same procedures, what the insurance had paid
  never came off the person's. Example: $1,000 for the person, $3,000 for the family; $700 were paid this year; the next crown was still estimated at up to $1,000, and now at up to the $300 that are left. The insurance
  boxes of the Treatment Plan, Insurance Remaining and the report Treatment Finder left it out too when the family limit is for some procedures only.
- **Insurance estimates and boxes: with two maximums, one of them without a category, a limit on a category keeps what was paid under it.** Example: $1,500 a year and $5,000 for life without a category, $800 for crowns, $700 paid for a
  crown; the next filling was estimated at up to $800, and now at up to $1,500. The insurance boxes took the crown off too when there was a maximum without a category beside one on General.
- **Edit Benefits: Delete takes the benefit that is selected.** With a maximum without a category and a limit on a category in the full list, such as $1,500 and $800 for crowns, it could take the other one. The same when a benefit was deleted in its
  own window, and in the window of an eligibility answer.
- **Insurance estimates: an adjustment to insurance benefits uses up a lifetime deductible for good.** With the deductible on the category General, "Deductible Used" of an adjustment from an earlier year was left out, and the deductible was asked
  for again. Without a category it was right. Example: $50 for life on General, an adjustment of $20 two years ago; the next procedure took $50, and now $30. The family's deductible goes the same way. With one deductible on General beside
  another without a category, an adjustment now comes off both.
- **Insurance estimates: a family limit is counted over its own period.** It took the period of the person's limit. Example: orthodontics, $5,000 a year for the person and $2,000 for life for the family, $1,500 of which
  were paid two years ago; the estimate went up to $2,000, and now up to the $500 that are left. The other way round, a yearly family limit beside a lifetime one for the person was reduced by the payments of all years.
  The estimate's note now says "Over family lifetime max" or "Over family annual max" by the family limit's period.
- **Insurance estimates: a yearly and a lifetime limit on the same procedures both count.** What the insurance had paid came off neither of them, and only one was looked at. Example: $1,500 a year and $5,000 for life on the
  category General; $700 were paid this year and $4,000 before; the estimate went up to $1,500, and now up to the $300 that are left for life.
  With as much left of both, the note says "Over lifetime max", since the next year has nothing left either.
- **Insurance estimates and boxes: a limit without an amount no longer hides the real one.** With an empty or 0.00 limit beside one of the same kind that has an amount, the order of the benefits decided which one counted;
  for a code group it was always the empty one, and the estimate had no limit. The insurance boxes showed no maximum, or 0.00. Now the one with an amount counts and is shown.
- **Insurance estimates: a deductible or a limit that was left empty no longer switches off the real one.** An empty deductible on crowns beside $50 on General made the estimate take no deductible for crowns, and an empty limit
  on crowns left them without the general maximum. A limit of 0.00 is read as before.
- **Insurance estimates and boxes: a maximum without a category and another one on the category General both count,** and the one with less left decides. The estimates used the one on General only, the boxes and Treatment
  Finder the one without a category. Example: $1,000 without a category and $1,500 on General; the estimates went up to $1,500, and now up to $1,000. An empty or 0.00 one on General no longer hides the other. For a deductible
  the boxes show the lower of the two, which is what the estimates take, and an empty one no longer hides a real one.
- **Insurance estimates and boxes: a patient's own maximum or deductible replaces the plan's.** It depended on how it was entered: on a category the patient's own counted, without a category or for a single code the plan's,
  for a code group the lower limit and the higher deductible. The box showed the lower maximum and the higher deductible. Now the patient's own counts everywhere for the same procedures, person or family, and period (a year
  or life), a deductible of 0.00 too. The plan's limits for other procedures, such as $500 for crowns, still hold. Example: the plan's maximum is $1,500 and the patient's own $2,000; the estimates went up to $1,500, and now
  up to $2,000.
- **Edit Benefits: a second benefit of the same kind is no longer deleted.** The simplified view has one box for each kind, such as the annual maximum. With two of them (one without a category and one on the category General)
  it showed the last, and Save deleted the other without a word. Now such a plan opens with the full list, and turning on Simplified View names the two.
- **Edit Benefits: a waiting period that was entered in years stays as long as it is.** The simplified view shows it in months, and Save took the months for years: one year became twelve years. Plans that were saved
  this way keep the wrong number until it is corrected in Edit Benefits.
- **Insurance estimates: orthodontics with a limit for a code group stays out of the general maximum,** as it does with a limit for the category or a single code. Example: $1,000 without a category, a limit for a group of
  orthodontic codes, $960 paid for orthodontics; the next filling was estimated at up to $40, and now at up to $1,000. The insurance boxes already left it out.
- **Insurance boxes: a maximum or a deductible whose coverage level is "None" is shown.** The estimates took it for the person's, and the boxes, the sheets and Treatment Finder left it out.
- **Treatment Finder, "Remaining above":** what is pending on sent claims is taken off, as in the column with what remains. A patient whose maximum is used up by a claim that waits for its payment was still listed.
- **Insurance boxes: what is left of the yearly maximum is what the estimates go by.** For some limits on one kind of service the two differed. A limit on a code group beside a maximum without a category: the estimate took
  what was paid for the group off the yearly maximum, and the boxes and Treatment Finder did not. A limit on a category that the office made itself: the other way round. Now both show what the estimate uses. Example: $1,000 a year,
  $800 for a code group of implants, $600 paid for one; the estimate had $400 left for a filling, and the boxes showed $1,000. Treatment Finder also takes what was paid under a family limit for one kind of service off the
  family's maximum, as the estimate does. No estimate changes.
- **A limit can be marked as separate from the yearly maximum.** Some plans pay for one kind of service, such as implants, up to an amount of its own. In most of them that also uses up the yearly maximum; in others it doesn't. The program
  had no place to say which, and went by the way the limit was entered: by code, code group or category. Now Edit Benefit has the box **Separate from the yearly maximum**, and Edit Benefits the column **Yearly Max**. The
  estimate, the insurance boxes, Treatment Finder and the family's yearly maximum all go by it. Ticked: what the insurance pays under this limit doesn't use up the yearly maximum. Not ticked: it does, and a used-up yearly maximum
  also leaves nothing for this limit. **Plans that are entered already keep their estimates** until somebody decides; the window says what the estimate does with the limit today. A limit that you add starts not ticked
  ([how-to](../how-to/say-whether-a-limit-uses-up-the-yearly-maximum.md)).
- **Insurance estimates: a patient's own percentage for a single code counts.** The plan's percentage for the same code could be taken instead, for example with a second insurance.
- Family, insurance: a deductible for a code group or a single code names it; it looked like the plan's general deductible. The sheet fields insPercentages and ins2Percentages name the code group or the code too; there was only
  a percentage.
- Import Ins Plans 834: when the file has another group number, filing code or employer than the patient's plan, nothing is changed, and the result lists the patients and what differs.
- X-Charge setup: changing the Auth Key needs Manage High Security Program Properties, and the key no longer shows.
- XDR setup: a user restricted to clinics no longer sees Headquarters.
- Treatment plans: a saved plan signed by the practice alone is locked, as one the patient signed, and Clear Signature shows for it.
- Treatment plans: changing the note of a saved plan needs the Treatment Plan Edit permission, and is in the Audit Trail.
- Treatment plans: a signed plan can be deleted only after its signature is cleared.
- **Risky steps ask for the Security Admin permission and show a clear warning** ([list](../port-notes/RISKY-STEPS.md)): turning clinics on or off (in the Setup Wizard too), insurance estimates for completed procedures with an earlier date,
  adding patients beside an HL7 interface, images in the database, and in Database Maintenance Spec Char, redundant indexes and fixes that are not safe with replication. Each is in the Audit Trail. Turning the backup reminder off shows a warning too.
- Check Insurance Plan Fees and Database Maintenance's plan type tools no longer ask for a password; they say how many plans will change, or which.
- When a patient gets insurance and the discount plan is dropped, its subscriber note is kept as a commlog.
- Definitions: unused Auto Deposit Accounts, Task Categories and Operatory Types can be deleted.

### E-mail

- **Without the image folder no attachment is made.** When a computer lost its connection to the image folder, a receipt, a statement or another file for an e-mail or a claim was written into a folder beside the program and stayed there. Now
  a message says that the folder can't be reached, and nothing is written. New e-mail is not affected: the OpenPMS API receives it, whatever this computer reaches.
- **Hiding an e-mail that was sent or received works again.** It ended with an error in the Email Inbox (the list of places to show it in, and Delete for a message of a patient) and in the message's window (Delete, and Save), and when the program was closed with such a message open.
- An e-mail whose sending failed can be changed, saved and sent again from the same window. The second Send ended with an error, and Save kept the text as it was when sending failed.
- **An e-mail that may have been sent is called that, not failed**, when the mail server took it without a clear end, or refused one of several recipients. Its window says so and
  closes the text; New Message takes the text along, and Send Again asks first. Before, Send could send it twice.
- The window of a sent or received e-mail: From can no longer be typed in, like the other addresses, and the names beside Username and Sent/Received are not cut below.
- **Two people at one draft: nobody's change is lost without a word.** When somebody else changed, sent or deleted the draft since you opened it, Save and Send say which and do neither. Your text stays in the window, and
  a new message can take it along. Before, the later one wrote over the other.
- What the OpenPMS API refuses for an e-mail, or no answer from it, is said in the Email Inbox and in the message's window, which stays open. Without an answer the inbox opens too, with a question mark in the column Sig of signed messages.
- **Deleting an e-mail asks for a permission of its own, Email Delete** (Setup, Users and Security, Security, under Main Toolbar, after Email Send). The update gives it to
  every user group, so nothing changes until an administrator takes it from a group. It is asked in the Email Inbox and in the message's own window, for messages that were
  sent or received, web mail included. Reading, answering and hiding a message need no permission, and neither does deleting one that was never sent.
  ([design](../specs/openpms-api-permissions.md))

### Six permissions to check before the update

([port note](../port-notes/ANS-ACCESS.md#six-permissions))

**An administrator checks before the update** (Setup, Users and Security, Security) that whoever does these has the permission. No permission is new.

- Edit Referral: the communication entries of a referral source ask for the permission Referral Edit, to read them and to add, change or delete one.
- Account and Treatment Plan: Snip, Select Image, Paste and History of a claim's attachments, by right-click, ask for the permission Claim View, as opening the claim does.
- Edit Appointment: Req asks for the permission Appointment Edit, or Completed Appointment Edit when the appointment is completed.
- Edit Appointment: changing a custom field asks for the same permission as the window's Save, Appointment Edit, or Completed Appointment Edit when the appointment is completed.
- Carriers: the import of the Canadian carrier list asks for the permission Carrier Create.
- EHR: changing or deleting a measure event asks for the permission EHR Measure Event Edit, in the event's own window and in the lists of the EHR windows. Everybody can still look.
- **Online Payments** and **CC Recurring Charges**, with its history, need the permission Payment Create, from the menu and from an alert. Before, everybody could open them. Look at your user groups if somebody without it uses them.
- Insurance payments: changing or deleting an unfinished (partial) payment that was opened from Edit Claim asks for the permission Insurance Payment Create or Insurance Payment Edit. Looking at it asks for Claim View only.
- Reports, Unfinalized Insurance Payments: Delete EOB of an unfinished (partial) payment asks for the same, Insurance Payment Create or Insurance Payment Edit. A finished payment asks for Insurance Payment Edit, as before.
- Reports: the Production and Income entries in Reports > Standard Favorites ask the same as those in Reports > Standard.
- Insurance Claims: Outstanding Claims and Procs Not Billed ask for the permission of the same reports in Reports > Standard (owner, 2026-12-27).
- Reports, Net Production Detail: without the permission for all providers in Production and Income a user sees only their own provider, as in Provider Payroll.
- Reports without a clinic box, and Graphic Reports, for users who are limited to clinics: they are about your clinics, hidden ones too, and what has no clinic (owner, 2026-12-27; [which clinic decides](../port-notes/REPORTS-ALL.md#reports-without-a-clinic-box-and-the-graphs)). Dental Sealant Measure and
  the accounts receivable graph are one sum for the whole practice, so they are for users of all clinics. The graph also asks for "Production and Income - View All Providers".
- Insurance payments: opening a finished payment to look at it no longer saves the numbers of its claims' rows, unless the user has Insurance Payment Edit for its date.
- Imaging: a double click on a text of a mount asks for Image Edit for the mount's date, and for Signed Image Edit when one of its images is signed, as Mount Info, Layout does. Before, it asked for nothing.

### Reports

([port note](../port-notes/BUGS-REPORTS-2.md))

**An administrator checks before the update** that whoever does these has the permission.

- The Evaluation Report follows the list of evaluations: without Admin Dental Evaluations it has the user's own.
- **Eligibility File and Encounter File** (Arizona Primary Care) ask for the permission of the report. A practice that uses them finds the two in Report Setup now, in Security Permissions and in Display
  Settings, under a row of their own.
- **All for day**, under Print Routing Slips in the schedule's print window, asks for the permission of the report Routing Slips.
- **A file with patients' birth dates** (Eligibility File, Encounter File, and Export of UDS+ Dental Services) is only written by somebody with the permission Patient Birthdate View. The window says so
  before it writes anything.

## Fixes

Found while the program's saves were listed for their move to the OpenPMS API, most of them in Open Dental's own code.

### Saving when the OpenPMS API's answer cannot be read

- When something was saved and the program could not use the OpenPMS API's answer, the message said only that the answer could not be read, or that it could not be saved. It now says that it was saved,
  and to look at what was saved before doing it again.
- When the OpenPMS API can't say whether something was saved or sent, the message says so, and where to look first: the patient's sent e-mails, the account's collection entries, the list of the runs. It is
  never sent again by itself. The A/R Manager no longer says that accounts have to be sent again when they may have reached Transworld.
- **A/R Manager, Send:** an account that was placed with Transworld earlier the same day, or in a file of which nobody knows whether it arrived, is not placed again without a question. The question names the
  accounts and when each was sent: Yes sends all that are selected, No leaves these out and sends the others, Cancel sends none.
- An adjustment of the stock, a copied schedule or another save without a window of its own that got no answer is not made twice when the same is pressed again within ten minutes, before anything else is saved.

### When the OpenPMS API can't be reached

- Open PMS says plainly that the OpenPMS API is not available right now and to try again in a minute. If the API has an error of its own, the message ends with one short line for your administrator.

### Two people saving the same record

- When another computer is saving the same record for longer than the OpenPMS API waits, Open PMS says `Someone else is saving this right now. Nothing was saved. Please try again.` What you typed stays in the window,
  and pressing the button again saves it once.

### Computers in another time zone than the practice

([port note](../port-notes/API-CLOCK.md))

If all your computers have the practice's time zone in Windows, nothing changes. On one that has another (a laptop from elsewhere, or a zone that was set wrongly):

- **Insurance payments can be entered again.** Each was refused with "Another user changed this claim's procedures since you started typing".
- **E-mails** that were written or changed there have the right time. Before, they were stored some hours early or late, and Remove Old Data could delete e-mails of a few hours more or fewer than asked. Times stored before are not changed.
- Times that come from the OpenPMS API (claims to send, statements, seat visits, card transactions, calls and texts) are shown in the practice's time everywhere.

### Patients and family

([port note](../port-notes/BUGS-PATIENTS.md))

- **Select Patient, Enter:** pressed right after the last letter, before the list had followed, Enter opened the first patient of the list for the letters before. It searches now, and the next Enter opens.
- **Select Patient, Next 40 and Previous 40** work without "Refresh while typing" too, where they did nothing. Next 40 is no longer lit when there is no next page. With phone numbers searched through the
  phone number table, no patient stands on two pages any more, and the page after those with exactly the number typed doesn't go on with longer numbers.
- **Select Patient of New York's mental health offices:** a discharged patient is black whether or not the list has the discharge date's column.
- **Social Security numbers out of the Audit Trail.** Importing a patient form wrote the old and the new number there. It no longer does: the line now says only "SSN changed". The update also changes the lines already
  stored, once; the date, the user, the patient and the rest of each entry stay. That cannot be undone except from a backup. Copies kept elsewhere are not changed: backups, and an archive database made when old data
  was removed or archived (step 2026122220, [AUDIT-SSN](../port-notes/AUDIT-SSN.md)).
- **The Social Security number in the family's list and in Select Patient** follows the user's right as well as the practice's setting, as in Edit Patient.
- **Reports whose fields you choose** (Patients - Raw, Referrals - Raw, and the reports of the Recall and Confirmation lists): the fields a user may not see aren't offered, neither as a column nor for a condition (View Patient Birthdate, View Patient SSN).
- **A birth date shown as a mask is never read back:** the Infobutton window read its own box into the patient it was opened for; Edit Screening and the referral of a patient keep the stored value the same way.
- **Merge Providers no longer changes the referral on claims.** A claim whose referral had, by chance, the same number as the provider merged away got another referral. If providers were merged before (Audit Trail, Provider
  Merge), look at the claims that name a referring provider.
- **A masked Social Security number (xxx-xx-1234) never replaces the patient's own.** A form, HL7 message or import file that shows the number or the birth date as a mask leaves the stored one, and Edit Patient refuses
  a typed mask. An eForm imported by itself stored it as xxxxx1234. Numbers stored that way before stay as they are: enter them again.
- Moving a guarantor to their own family no longer erases the family's notes.
- Paperless Technology: what a patient filled in is no longer lost when it cannot be saved. The file is kept, and Open PMS says where.
- Paperless Technology: an import no longer erases the birth date, and no longer makes a female patient male. **Check the birth date and gender of patients whose Paperless Technology forms came in before.**
- Provider setup, Reassign: a patient who already has the provider they saw most is no longer moved to the one they saw second most.
- Provider setup, Reassign: of providers a patient saw equally often, their present one stays.
- Notes: saving a financial, treatment or medical note no longer puts back an older copy of the patient's other notes, or frees or locks an orthodontic chart.
- Edit Patient: setting a patient to Deceased deletes the future appointments only when the save goes through.
- Family, Add: the new member no longer gets the patient's e-mail address, and Edit Patient knows the family from the start.
- Clones can be made and synchronized for a patient who has an e-mail address; each chart keeps its own.
- Sheet, eForm and 834 imports, and the Patient Status tool, no longer stop halfway at an e-mail address another patient has.
- Sheet and eForm import: Cancel in the address check no longer leaves the insurance imported.
- Add Family: a member with no secondary provider no longer gets the previous member's.
- Merge Referrals also moves claims, procedures and commlogs; a referral that is a claim's referring provider can no longer be deleted.
- Popups: a family that leaves a super family sees each popup once, and a disbanded super family keeps them.
- Combining two families puts the joined urgent note on the guarantor only.
- Reactivation letters and e-mails set the status of patients who had none.
- **Letter merge mixed two people.** For a patient with two referrals the letter could have the last name of one with the first name or the address of the other. All fields come from one referral now, the first one the
  patient came from. The same for two treatment plans of one day with different responsible parties.
- **Recall, Confirmation and Reactivation lists: postcards, labels and e-mails (and the Confirmation list's texts) come in the order of the rows on screen,** in the Recall and Reactivation lists
  also after a click on a column header. The Recall list followed only its Sort box, the Confirmation list with families grouped the numbers of the guarantors, the Reactivation list the numbers of
  the patients. Grouped by family, a family stands where its first selected patient stands, its patients in the list's order; the Confirmation list shows a family's appointments by their time.
- Reactivation list: with no limit for the number of contacts (Reactivation Setup), "All" shows patients who were contacted before too. Before, it showed only those never contacted.
- **Recall list: the number of reminders and the choice of the first, second or third letter now agree.** Each day and way counts once: a text and a postcard on the same day are two reminders. Before, the list counted every entry, so one letter noted twice on a day counted twice, and both also counted an entry on the day of the last recall visit.
- ASAP list, recalls: the column Carrier Name (Display Fields) shows the carriers. Before, it was empty, and the columns after it stood under the wrong headings.
- Cancel in Edit Patient also undoes a changed or deleted relationship.
- Family: a discount plan ends as soon as the patient is opened with insurance, with its message; it stayed on the screen beside the insurance until the patient was left or refreshed ([port note](../port-notes/READS-S3.md)).
- Family: the row Guardians no longer begins with a comma when the first relationship is no guardian.
- Family: the screen also opens when a patient field in the super family's list has no definition any more, or when the chart of the super family's head is gone.
- Marking a patient "OK to text" from the text button needs the Patient Edit permission.
- **A patient's Referrals, opened for one procedure,** could select and use another referral of the patient than the row that was shown. It now takes the row itself.
- **Edit Referral Attachment** still listed the slips of the former referral after Change Referral. It now lists those of the referral that is shown.

### Old rows without a date

([port note](../port-notes/EMPTY-DATES.md))

An old database can hold an empty date in another form than Open PMS writes today. The windows read both alike, but some lists and steps looked for today's form only and left the old rows out. All of these were Open Dental's.

- **Claims:** a claim sent from the list gets its first date of sending, which the Outstanding Insurance Claims report shows and filters by. Until now only saving it in Edit Claim filled it in.
- **ERAs:** a preauthorization is found for the ERA that answers it.
- **Recall List:** a recall without an appointment is listed. It was missing when Recall Setup says "Exclude from list if recall scheduled", though the Family module showed it as not scheduled.
- **Recall List and Reactivation list: rows that are alike keep their places.** Recalls with the same due date and name, and patients last seen on the same day, could change places at each refresh. Grouped by family, two families whose guarantors have the same name are no longer mixed.
- **Recall List:** the primary insurance is named first in the column Carrier Name. "Show conflicting types" no longer shows patients only because no procedures are set up for the other recall type.
- **Recall List, Set Status for several patients:** a recall that another computer deleted meanwhile no longer keeps the others from getting their status. A message names the patient.
- **Recall List and Reactivation list: the rows you chose stay chosen** after a status, a letter or an edit. Before, nobody was chosen any more. Refresh still clears the choice.
- **Reactivation list:** the days between two contacts (Reactivation Setup) are whole days. A patient contacted in the morning came back to the list a day later than one contacted at midnight. The last contact is shown as Windows is set to show dates and times.
- **A/R Manager, History** (messages to Transworld):
  - With a filter that leaves messages out, a click on a line shows that line's message, and Go to Account opens its account. Before, both could be another one's.
  - A message without a clinic of its own shows its guarantor's clinic, as the clinic filter takes it.
  - "All" clinics includes the messages of clinics that are hidden by now.
- **A/R Manager:** when several of the accounts sent to collection have outstanding claims, and you choose to restrict them from scheduling, all of them are restricted. Before, it was only the first.
- **Billing List by billing type:** statements of patients with the same name stand in the order in which they were made, not by what is due on payment plans.
- **Edit Statement for several statements at once:** without an end date the box stays empty, as for one statement. It showed 1/1/2200.
- **Claims that the program sends through its own connections** ([port note](../port-notes/CLAIM-GOLDEN.md)):
  - **Renaissance:** claims can be sent again. The program stopped with an error for every one.
  - **Renaissance and Dutch claims:** a claim without procedures, or with one that has been deleted, is refused with its name, and nothing of the batch is sent. It was marked sent, though nothing or an empty line went.
  - In a batch, a claim treated in the practice no longer gets the hospital or other site of the claim before it.
  - What the other insurance paid is stated for the code that was sent. In medical and institutional claims it is marked as a medical code, and institutional ones have the revenue code there too.
  - Medical claims with an outside laboratory name it as the purchased service's provider, not as a second treating provider.
  - Medical and institutional claims whose procedure has a treating provider without a state license are sent without a license number for them. They had an entry for it with nothing in it, which a payer can refuse.
  - The same for a missing telephone, attachment number or pay-to address, and for a number made of signs only: nothing is sent in its place. A line break in the note of a claim or a procedure is sent as a space; words ran together there, and in a claim's note some characters could go twice.
  - A medical procedure with ICD-9 diagnoses, which aren't sent, points to the claim's first diagnosis. The original date of a replaced prosthesis goes with dental claims only.
  - Send Claims warns when the name of the insurance company, the pay-to zip or a hospital procedure's code is missing, and says what is sent in its place. It warns of a procedure that is marked as a replacement but is no prosthesis, too.
  - A claim is held, with the reason, when the last name of the subscriber, the patient or a provider, the code of a dental or medical procedure, or the first line of a clinic's billing address is missing, and when a subscriber ID has no letter or digit.
  - A clinic's pay-to address longer than 55 characters is cut, as the format asks. In the Dutch file, the prefix of a last name has no space before it.
- **Sheets, treatment plans and letters with the 2D tooth chart:** the numbers of the teeth are of the same size from every computer. They were larger where Windows enlarges the screen (125%, 150%).
- **When the program stays open all day:** closed windows leave fonts and pictures behind, which could be cleared away too late. At 10,000 of them Windows ends a program, with "Parameter is not valid". They are now cleared in time.
- **The red bar while a visit is recorded, on a screen at 125%:** in the title bar of a window that fills the screen it covered one row of pixels below the title bar. It no longer does.
- **Screens at 125% or more:** the frame of every text box is whole again (its right and lower edge were missing), scroll bars reach to the end, the text of radio buttons, number boxes and date filters is as large as the rest, and the menu of the Security window is no longer cut. Most explanations of several lines show their last line again.
- **The perio exam as a picture:** saved to Images or attached to a claim, it is now the same from every computer. From a screen at 125% or 150% the chart in it was too small, or the picture had an empty edge. The graphical chart's picture has smooth text from a remote desktop too.
- **A computer that goes off in the middle of an update** gets the files of its release back when it starts again. Until now it could be left with files of two releases, and somebody had to run the setup.
- **Scroll bars** no longer show Windows' own arrows now and then until the mouse comes over them.
- **Medical labs follow the same rule for birth dates:** Edit Medical Lab, the window that chooses a lab's patient, and the import of a lab order show the birth date in the laboratory's message with the permission View Patient Birthdate. Without it, the window that chooses the patient says whether the birth date is the same or different.
- **Automatic ortho claims:** the list takes the provider and the clinic of the first completed banding, as it does the date. With a second banding by another provider or in another clinic, the claim could be made for the wrong one. Rows of the Ortho Chart with the same date and time keep their order.
- **Reports are as long on every computer:** on a screen scaled to 125% or 150% the rows were too high, and a report had more pages, on the screen and on paper. The last line of a cell with several lines is no longer cut.
- **HL7:** a message is processed also when Windows' event log takes no entries, as on a computer without the HL7 service. Before, some messages stopped there. The entries name a patient by number, no longer by name.
- **Popups:** a popup that is on pops up. Its window showed it as on, but it never did.
- **Audit Trail:** lines written in the same second stand in the order in which they were written, also behind the audit buttons. Before, the last one mostly stood first.
- **Task Search:** tasks made in the same second always stand in one order, the newest number first.
- **Names of records in messages and alerts:** a procedure for a quadrant shows "UL" and no longer "L", and one for a sextant shows its number. A payment plan is named with its amount too, and a clinic without an abbreviation by its description.
- **A task or an alert whose patient or appointment no longer exists** says so when you go to it. It ended in an error.
- **Trophy (enhanced):** a folder whose name has a _ or % is no longer taken for another patient's because of a similar name.
- **DemandForce:** the file has its name only once it is whole. A write that stopped left half a file under it. When the file can't be made, the message says why and the other program isn't started; it said "Export complete" and started it. From the late afternoon on (by the difference to Greenwich) the file lacked the appointments of the same day; it has them now, and a patient's appointments stand in the order of their times. One procedure whose code is no longer in the list doesn't stop the file any more. The times in the file go by the practice's time zone where the OpenPMS API names it; on a computer set to another zone they were wrong by the difference.
- **TigerView:** an image whose number is that of a deleted chart stays in the folder, with a line in the log. It was filed in the deleted chart, where nobody saw it.
- **Tasks:** Go To of a task whose patient no longer exists says so. In a Tasks window of its own it ended in an error.
- **Tasks:** a done task without a finish date is listed with Show Done, and Database Maintenance finds and corrects it.
- **Referred Procedure Tracking** lists every procedure that isn't complete.
- **Insurance Verification List:** a plan or patient that was never verified is listed.
- **Service Date View:** an adjustment without a procedure date is shown at its own date, not without one.
- **Advertising:** the patient list has the patients without a birthdate whatever the ages, as it was meant to.
- **Patients by name and birthday**, for messages from other programs and for finding duplicates: two patients without a birthdate and with the same name count as the same. So a message that fits two such charts is no longer put into the one
  that happened to be found.
- **Repeating charges:** a repeating charge without a stop date counts as active when another one is added, so the patient's billing cycle day stays as it is. It was set to today. The charges themselves always ran.
- **Discount plans:** a subscription without an end counts as current when the program asks for the plan of a certain day. The discount itself was always right, and no fee changes.
- Discount plans: an old patient with two subscriptions always has the first one that was made; it could be either.
- **Database Maintenance:** an image without a date that can't be deleted is found and corrected.
- **Central Manager:** a permission granted long ago can be taken back.
- **Edit Repeating Charge saves for a patient without a billing cycle day.** The program gives every patient day 1, but a patient added by another program can have 0. Then a repeating charge the patient already had could not be saved: the
  window said "Please fix data entry errors first", and where charges don't follow the billing cycle day, as is usual, the box in question isn't even shown. 0 is now read as the 1st, there and in the Account
  ([port note](../port-notes/EMPTY-DATES.md#a-billing-cycle-day-of-0)).

### Appointments and schedule

([port note](../port-notes/BUGS-APPTS.md))

- Missing an appointment that has several prepayments no longer moves too much to unallocated prepayments.
- A move that is refused or cancelled on the schedule no longer changes the appointment's procedures, breaks the appointment, or changes the patient's status or first visit date.
- Edit Appointment asks about insurance frequencies, and for a procedure, before it saves; answering No leaves everything as it was.
- Deleting an appointment asks missed or cancelled first; cancelling there no longer leaves a "Deleted" entry and a saved note.
- A new planned hygiene appointment keeps the provider you chose and gets the patient's second provider as its hygienist.
- Remove Procedures in Edit Appointment deletes only the planned appointments left with no procedure.
- Blockouts: a paste that meets an overlap pastes none; an edit with wrong times no longer deletes the blockouts it overlaps; an edit keeps the blockout in other clinics' operatories.
- A blockout that is also in operatories your view does not show can be dragged and resized; it was refused as "changed on another computer". Cut and Delete name all of its operatories in the Audit Trail. Pasting a copied
  day or week tells you when a blockout is in the way in an operatory that your view does not show; it put one on top of the other. **With Replace it does too, and nothing is pasted or deleted:** Replace only
  deletes blockouts in the operatories of your view.
- **Delete Blockout and Cut Blockout ask first when the blockout is also in operatories that your view does not show,** and name them. It is taken out of those too. The question before a blockout is replaced by dragging
  names them as well. Paste Blockout does not replace such a blockout: it says where else the blockout is, and nothing is pasted.
- **Schedule, for a user limited to clinics:** Paste and Repeat leave a holiday of the practice alone and say so, as for everybody else. They put the hours on the holiday without a word. The message about holidays no longer
  comes over "Please Wait...".
- **Schedule:** two people with the same first name, abbreviation or place in the list no longer share a line in the calendar, and their hours are no longer mixed. The day you chose stays chosen, also when today is not
  among the days shown; opening the window chooses none by itself. Resizing the window no longer forgets the day or week you copied. A day saved with Back or Forward in Edit Day is in the calendar at once
  ([port note](../port-notes/READS-APPT.md#y-faults-of-schedule-fixed-in-both-ways-to-read)).
- **Search for an opening:** a provider who works in one operatory until 10:00 and in another from then on is offered in the right one at each time; the same for a blockout. An appointment that runs past midnight no longer stops
  the search with an error. Times that are taken are no longer offered when the other appointment names no clinic, or one from before clinics were turned off.
  A blockout is no longer passed over because an appointment without a provider stands in another operatory. It offers the clinics and views that the user may use, as the schedule does, and says so when there is no view to search in; it stopped with an error. New rules, for Advanced Appointment Search and the search beside the schedule alike:
  - A holiday of the practice closes the day, even when hours are entered on it. The holiday of a clinic closes that clinic's operatories.
  - A provider who has an appointment in an operatory or clinic that you don't search is busy, and isn't offered at that time.
  - When you move an appointment, the time it has now counts as free, so it can go 15 minutes later on the same day.
  - An appointment whose type belongs to blockouts (for example crowns) is offered only inside such a blockout by the search beside the schedule too, also in an operatory that has a dentist and a hygienist.
  - Nothing is offered inside a blockout marked "Do Not Schedule", also when the practice searches by provider time alone.
  - By provider time, a blockout in another provider's operatory is no longer offered when you search for a blockout type and a provider.

  The server searches. While it does, the window says so and has Cancel, which keeps the openings found until then.
- Recall List, Reactivations: opening a reactivation that another computer deleted meanwhile says so; it stopped with an error.
- Lab Cases: going to an appointment that was deleted meanwhile says so; it stopped with an error. Edit Lab Case no longer opens a lab slip that another computer deleted meanwhile; it says so.
- Unscheduled List and Planned Appointment Tracker: with the first date left empty, they also have the appointments of an old database that never had a date. They were missing.
- When you pick one of a patient's unscheduled appointments, the list shows the name of the status instead of a number. In Other Appointments, the appointment you chose stays chosen when the list is drawn again.
- **Edit Schedule shows and keeps the clinic of a note or holiday.** It showed the clinic chosen in the main window, and OK stored that one.
- Confirmation List: an appointment is marked as e-mailed or texted only when its own message was sent.
- Combining operatories moves completed patient notes too.
- The automation Set Appointment Type no longer adds procedures the appointment already has.
- Update Provs on Future Appts no longer stops at each appointment, and names those it could not update by patient, date and time.
- A recall appointment refused for the patient's specialty is no longer left in the unscheduled list.
- Saving Edit Appointment for an appointment that starts under another one no longer cuts it to five minutes: it keeps its length and place, and the program says that its start is taken.
- Sending an appointment to the Unscheduled List from the Chart's or the patient's appointments no longer shortens it when it overlapped another one.
- Database Maintenance: planned appointments that shared a place keep the order you gave them; an appointment it deletes no longer leaves its lab cases, fields, callback alert and planned links behind.
- HL7 messages: an appointment without a time, or with one that is not a time, is refused with the reason in the message, where it was stored on the year 1; a very short one gets the shortest length instead of none; a cancellation without a
  time keeps the appointment's.
- An appointment of the Unscheduled List that is put on the schedule with Make Appointment no longer keeps the "asked to arrive" time of its old day.
- The week view shows another computer's change on any of its days at once, not only one on the day selected.
- The production of the day and the bars of the providers' time no longer count an appointment of another day that is on the pinboard. In the week view such an appointment no longer adds a weekday
  ([port note](../port-notes/READS-S2.md)).
- The mark [V], insurance to verify: the enrollment is checked also when no appointment shown has an insurance plan, and is no longer passed over because its number happens to be that of a plan. Medicaid's own number of days is
  used also when its plan is on none of the appointments shown.
- The appointment bubble colors the insurance by the plan's own carrier: with two carriers of one name, or in another language, it could be the wrong color or none.
- Edit Appointment closed with Cancel after its procedures were changed: the schedule, here and on the other computers, shows the procedures the appointment has now.
- Of two notes of a procedure saved in the same second, Edit Appointment shows the later one, as Edit Procedure does.
- **Edit Appointment, another clinic, provider or hygienist chosen before Save:** a procedure that is then added (Quick Add, Add, the appointment type) gets the clinic, the provider and the hygienist that the window
  shows, with their fee and the clinic's place of service. It got the fee of the clinic before and, with Add and the appointment type, of the provider before. Procedures that were on the appointment already get the new clinic with Save and keep their fee, as before.
- **Edit Appointment** ([port note](../port-notes/READS-APPT.md#v-faults-of-edit-appointment-fixed-in-both-ways-to-read)):
  - "Est. Patient Portion" follows one rule, that of the schedule. After a click on a procedure it left out discounts, a discount plan and Canadian lab fees, so the amount jumped. Attach All works it out too.
  - Communications of one day are in the order of their time, e-mails among them.
  - A custom field that was stored twice shows the first value each time.
  - It opens with fewer questions to the database when the patient has several insurance plans.
  - An appointment that somebody else deleted meanwhile: after "Appointment no longer exists." the window closes. An error followed.
- **The lists beside the schedule** ([port note](../port-notes/READS-APPT.md#o-faults-of-the-program-fixed-in-both-ways-to-read)):
  - Confirmation List: an appointment whose creation is twice in the Audit Trail stands once in the list, not twice. One at exactly 0:00 on the first day chosen is no longer missing.
  - Unscheduled List: in the order of the status, it goes by the status's name, as the Planned Appointment Tracker does; it went by a number that says nothing. A hygiene appointment shows its hygienist, not the dentist. A patient who is gone is "UNKNOWN", not blank.
  - Unscheduled List and Planned Appointment Tracker: with procedure codes chosen, the dates count for the appointment only. An appointment was missing when its procedure had another date.
  - ASAP List: a recall that is disabled is no longer listed, as on the Recall List.
  - Unscheduled List and ASAP List: after Edit Appointment, the same appointment is selected. It was the row at the same place, which can be another patient's.
  - Lab Cases: a last day that is not a date is refused with a message; the list was empty without a word. A planned appointment of the day after the last day is no longer in it. After Edit Lab Case, the same lab case is selected.

### EHR measure events and patient list

- The EHR patient list shows no day for a problem, a medication or an allergy that has none; it said 1/1/0001. With a lab result as the first condition, a click on Full Name sorts by the name, and one on a numeric Lab Value by the number.
- The EHR window opens for a patient with a problem that is no longer in the list of problems, or whose provider no longer exists; its summary stopped with an error. Such a problem counts as one without a code.
- Measure Events, opened from the EHR windows, has the events of the last day chosen too. It left out all of that day but midnight, so a list up to today had nothing of today. The EHR window's summary counts an explanation or a patient list of December 31, likewise.

### A database server that tells upper and lower case apart

- On a database server that tells upper and lower case apart (MariaDB on Linux, unless it is set otherwise) some windows stopped with an error, because their queries wrote the name of a table with a capital letter that the table does not have.
  They work now: vaccines, clinical decision support (its rights and its alerts), two EHR measures (signed procedure notes, lab orders), the EHR patient list (with a condition on a medication too), the PPO Writeoffs report by the date of the claim's first estimate, deleting a clinic
  or a vaccine definition, the procedure code list with a third fee schedule, statements through PatientBill, eligibility checks through DentalXChange for a dependent, and the reports of the income allocation by provider. On a Windows server nothing changes.

### Setup, wiki and lists

([port note](../port-notes/BUGS-SETUP.md))

- **Recall Types** opens when the procedure code of a trigger is gone from the procedure codes, and shows "(missing code)" in its place; the trigger can be taken away in Edit Recall Type. Both windows stopped with "Missing codenum".
- **Adopt Database looks for patients who share an e-mail address before it begins,** and lists them with Print and Export. The adoption stopped half-way before, with a copy that could not be used. Correct them in Open Dental, then restore a new copy
  ([runbook, step 0.2.1](../admin/adoption-runbook.md#0-preparation-the-week-before)).
- **Hiding a fee schedule** now also says so when insurance plans use it as their out of network or manual blue book fee schedule. Before, such a fee schedule was hidden without a word.
- **Merge Referrals** counts each patient once, also one who was referred several times.
- The lock by days goes by the server's date on every computer.
- **Discount Plans** counts each patient once, also one who had the plan twice.
- **Repeating charges, changing an amount for many patients:** without a start date every charge of that amount is changed. Before, an old charge that has no start date was left out.
- **Edit Medication** names each patient once, by name, also one who has the medication or the allergy several times in the chart.
- **Settings of a clinic that were stored without a clinic are removed by the update** (owner, 2026-12-25). When a clinic was added, three of its settings could be stored for everything that has no clinic: **Default Billing Type**, **Always Assign
  Benefits to the Patient** and **Auto receive claims with no assignment of benefits**. From now on the practice's own settings hold there again: new patients without a clinic get the Default Billing Type of Setup, Practice; for claims without a clinic
  the box "Auto receive claims with no assignment of benefits" counts (Setup, Preferences, Account - General, Claim - Receive), and the assignment of benefits is that of the insurance plan (new plans follow "Insurance plans default to assignment of
  benefits": Preferences, Family - General, Insurance). The Audit Trail names each setting that was removed, with its value. Look at these three if you use clinics.
- Opening a setup list (also appointment views, filing codes, supplies, problems and the ortho lists) or the Chart, or closing Definitions, no longer saves the order of the rows, or a NewCrop provider record; only
  a change to the list does.
- Combining insurance plans, carriers or discount plans that somebody else has just combined or deleted says so, and the list is read again. Before, Combine Plans stopped with an error, and a carrier was left out without a word.
- Two insurance categories at the same place in Insurance Categories are always in the same order, on every computer: a new plan's percentages and deductibles go to the first one of a kind.
- A new insurance filing code and a new procedure button, or a button moved to another category, always go last in their list. After another one had been deleted, they could get the place of one that was there.
- XDR setup: a clinic without a location ID of its own is no longer saved with a blank one, and Save no longer puts back IDs changed on another computer.
- An old allergy, problem or lab case whose entry in the setup lists is gone no longer stops the program with "Object reference not set to an instance of an object": in Reconcile Allergies and Reconcile Problems when they are
  saved, at a click on its info button, in the alert before a prescription (which says "an allergy without a name in the list") and on a routing slip with the laboratory's name.
- Deleting an auto note no longer deletes the form fields of other auto notes.
- PaySimple: a card of an insurance company that is only authorized, without a patient, is no longer put under the customer of the payment before it.
- HL7 messages: a procedure sent as completed for a day to come is not taken; a patient record that ends before the phone number no longer stops the message.
- HL7 messages: saving a note no longer sends a message a second time that the HL7 service sent while its window was open.
- **Automations:** the condition Insurance Not Effective was also met by coverage without a last day, so the automation happened for nearly everybody with insurance. Now it is met only when the primary
  coverage has not begun or is over. "Equals" no longer tells capitals apart for sheets, problems, medications, allergies and lab results. A patient without a birth date
  no longer counts as 0 years old for the condition Age.
- Cancel in Edit Automation and in Quick Paste Notes now really cancels; new quick paste notes stay where you put them.
- A renamed patient field keeps its column in the super family list.
- Closing Appointment Fields no longer undoes what another computer just added or changed.
- A required field's condition is kept when the second date or age is refused.
- Merging two image categories: letters, mounts and forms now save to the category that stays.
- A claim tracking status that is in a claim's history can no longer be deleted.
- A county's name can be corrected in upper and lower case, and must not be blank.
- Wiki: renaming a page keeps a colleague's latest edit; reverting a list brings back its pick lists and hidden columns, and needs the wiki list setup permission, as renaming does.
- A program link's protected settings stay protected after they are edited, a new link keeps this computer's path, and X-Charge's Auth Key is stored encrypted.
- **Lists on screens over 100%:** when a window moved to a screen of another scale, when the zoom changed, or after a list was printed, the end of its last column lay under the scroll bar (the last digit of an amount, for example) until the
  list was filled again. The columns now end at the scroll bar, and a list printed from such a screen has the same column widths as one printed from a 100% screen ([port note](../port-notes/UI-COLS.md#8-the-scroll-bar-at-another-scale)).
- **Account:** on screens over 100%, the two small lists that show while the mouse is over the unearned amount and over the insurance estimate had a scroll bar over the end of their amounts. They are now as high as their rows. At any scale,
  their rows could be twice as high as they need to be for the first patient looked at; they are one line now.
- Cancel in a progress window no longer freezes it for a second when the work was just reporting its progress.
- XDR setup opens on your own clinic.
- Requirements Needed: Delete in the window of a requirement that was just added gives it up. Before, the list stopped with an error.
- XDR Setup: a clinic without a Location ID of its own no longer gets an empty one when the window is saved with the box empty. If you clear the ID that the box shows, the clinic has none, as before.
- Podium Setup opens for a user who is limited to clinics when their clinic has no Location ID yet; it stopped with an error. The box shows the practice's, as for everybody else.
- The default procedure buttons and auto codes had three wrong codes and, in Canada, no Amalgam button; a reset now gives the right ones.

### Setup, Preferences

([port note](../port-notes/BUGS-PREFERENCES.md))

- Save writes only what you changed in the window. Before, it could put an old value back over a setting that someone changed on another computer while the window was open, also on pages you never opened. When
  you both changed the same setting, the window names it and asks whose value to keep.
- **Check your sales tax and the default treatment plan discount** (Account - General, Adjustments; Treat Plan - General): any number was accepted, also below 0 or above 100. Now it must be from 0 to 100. A wrong one saved
  earlier stays until you change it.
- **Moving subscribers to another plan** no longer turns off "Allow estimates to be created for backdated completed procedures" for the whole practice while it runs. If you use that setting and have moved subscribers, check that it is still on.
- Settings shown on two pages (automated aging's time, the signal interval, the claim ID prefix, the default clinic of payments, for example) take effect on the other computers at once, not only after some other change.
- Turning off the separate reporting server turns it off; before, with Preferences, reports still went to it. A Middle Tier address is shown as one, and no longer makes every computer connect anew with each Save. Check
  Setup > Manage > Reports if you ever turned the server off.
- "Store patient phone numbers in a separate table": Cancel, or a sync that fails, leaves it off. Before, it was turned on without its numbers, and a search by phone missed patients.
- Treat Plan, Frequency Limitations: with a code that does not exist, the question comes before anything is saved and says what Yes does: everything is saved but the lists with such codes.
- Appointment - General: Save no longer stops with an error when the code of the chosen broken appointment procedure was removed; the choice stays.
- Payment plans: "Hide Due Now in Payment Plans Grid" stays ticked when you change something on another page, and is kept while another plan version is chosen.
- Appointment, Appearance: the statuses that get no reminder follow the arrived, seated and dismissed statuses only when you change one; the time line's color opens on its own color.
- "Tasks, 'Main' and 'Reminders' tabs require manual refresh" works on your computer as soon as the window closes.
- The Audit Trail has no line "Preferences" any more when the window was cancelled, no empty line for the reporting server, and "Allocations Setup" for a change made there, which said "Auto Codes".
- Settings changed in other windows (appointment printing, the A to Z folder, the archive, language, perio colors, EHR, confirmations, pay periods, insurance plan import) reach the other computers at once. Before, they went on with
  the old value until they were started again: with the A to Z folder, they stored images in the old one.
- Time Card Setup: an ADP company code that is refused is no longer saved.
- Time Card Setup closes again, or says what to correct, when a rule belongs to an employee who no longer exists. Together with a contradicting rule for All Employees, the window could not be closed, and nothing said why.
- When "Passwords must be strong" is turned off, the other computers read the users again at once. Before, they kept each user's old mark of a strong password until something else about users changed.
- Saving Preferences, Main Window - Miscellaneous no longer makes every computer read the list of computers again.
- Signing in with a domain account: the identifier of the domain is stored when a user with Security Admin signs in; until then each computer finds it by itself.
- On a computer that writes decimals with a comma, a setting stored with a point (a sales tax percentage from another computer, for example) is read as that number; it was read as 0.
- Running billing charges no longer changes the two pending insurance filters among the defaults of statements.
- **Three settings of the practice ask for Setup where they did not:**
  - Time Synchronization, opened from an alert: without Setup it measures and shows the clocks, and no longer stores the time server that was typed.
  - The alert that an email address needs to sign in to Microsoft 365 again opens Email Addresses with Setup only. Without Setup, a user can still sign in the address of their own from it.
  - Images, import automatically: "Set as default?" is asked while the practice has no default folder, or with Setup. Before, somebody who emptied the box could replace the practice's folder.
- **Show Site counts** ([port note](../port-notes/THREE-SETTINGS.md)): the patient's site is in the main window's title only with the box "Show Site" (Setup, Preferences, Main Window - General) on and Public Health on. It showed for every patient
  with a site, whatever the box said. The update ticks the box once where Public Health is on and patients have sites, so nothing disappears there; with Public Health off, the site no longer shows.
- The box about a text when Text OK goes from Yes to No (Family - General) says what it is for, and is greyed: no text was ever sent. It needs the OpenPMS API and comes with a later release.
- The box "In eClipboard and ODTouch, save signed Payment Plans as PDF" (Account - Payments) is gone until patients can sign a payment plan on a tablet or at home. A plan signed at the desk is saved to Images as before.
- Enterprise, General: Lock Date and Lock Days are empty when there is no global lock. They showed 1/1/0001 and 0 until Change was pressed.
- **An amount typed with a comma counts.** "Exclude if Balance is less than" in Billing Options, for the practice and for a clinic, was stored as typed. The statements that the OpenPMS API makes by itself read "1,000" as 0 and included every
  balance above 0. It is stored as 1000 now, and so are the amounts of Billing/Finance Charges and Late Charges. If your default was typed with a comma, press Save as Default once more.

### Procedures and treatment plans

([port note](../port-notes/BUGS-PROCS.md))

- The Audit Trail's line of a changed procedure names every tooth of a tooth range, not only one, also of a range that an old row has in another form ("1-4").
- Manual, on a repeating charge for an orthodontic code, links the procedure to the patient's ortho case, with the case's fee.
- Procedure Codes, Import (XML): a code the file lists twice is added once.
- Treatment plans: opening Sign TP and saving no longer invalidates or erases a signature, and signing for the practice no longer invalidates the patient's.
- Treatment plans: a note or a change made at the desk no longer erases a signature the patient made on a tablet or the website meanwhile; the program says when a plan was signed while it was open.
- Treatment plans: a cleared signature no longer shows a signing date.
- Tooth chart: a bracket, wire or elastic whose specification no longer exists is drawn in gray. The Chart, the Treatment Plan module and a printed chart of such a patient stopped with an error,
  and so did the list of ortho prescriptions when one had lost its specification.
- **Treatment plans: the estimates no longer depend on the Sort tab.** Near the annual maximum, the procedures use it up in the order of the practice's preference (Setup > Preferences, Treat Plan - General, Sort procedures by: Order Entered or Tooth), on every computer, also when a plan is printed. The Sort
  tab moves the rows only. Before, each computer stored the estimates in its own order, so what the patient owes could change with whoever opened the plan last. A plan's estimates follow the preference as soon as the plan is shown again.
- **A procedure dictated as completed on an earlier day gets the fee of that day**, as in the Chart. Before, it got the fee of today, which differs when a fee has a new amount since then. The same in the Chart when it saves through the OpenPMS API.
- **A new procedure when a provider is missing:** when today's visit has no provider, or the provider of the visit or of the patient no longer exists, the default provider of the patient's clinic or of the practice is entered. Before, the entry ended with
  an error. A missing hygienist leaves the procedure to the provider of the visit or of the patient.
- **Practices with clinics, the fee of a new procedure** from the Chart, Add Procedures of the treatment plan or dictation:
  - The patient has a visit today in another clinic than their own: the procedure is entered in the visit's clinic and now gets that clinic's fee. Before, it got the fee for all clinics, even when the clinic had its own.
  - The patient's provider, or the one of today's visit, is hidden: the default provider of the patient's clinic is entered, and now the fee is of that provider's fee schedule. Before, the fee was 0.00, unless another provider of the patient or of the visit had the same fee schedule.
- **Treatment plans, Discount: the percentage is taken from the fee that the plan shows**, the fee times the units, and is rounded to the cent. Before, a procedure with several units got the discount of one unit. Discounts already saved stay as they are.
- **Setup > Preferences** opens again when the allergy chosen on its page Chart as "Indicator patient has no allergies" was deleted; that box is empty then. Before, the window broke off with an error until Database Maintenance was run.
- **Treatment plans: an insurance estimate that you typed in counts for the second coverage as for the first.** On a procedure over the plan's frequency limit, with "Use Ins Max and Deduct" not checked, the first coverage showed what was typed and the second showed 0,
  so the patient's part was too high, also on the printed plan and in a plan saved that way. Plans saved before stay as they are.
- **Treatment plans shown for another date: all of the insurance box is as of that date.** Only what the first coverage has used and has pending was; its remaining deductible, and everything of the second coverage, was as of today. Example: 300 used and the deductible of 50 met this year, the plan shown for next
  January: the box said 1000 remaining and 0 of the deductible, and says 1000 and 50 now; a second coverage that paid 120 this year said 880 remaining, and says 1000 now.
- Treatment plans and Account: the box of the discount plan shows its figures on the last day of the subscription too; it was empty that day. In a treatment plan it is as of the plan's date.
- Dashboard: the insurance box no longer takes the claims of the patient shown before into what is used and pending.
- Treatment plans: a saved plan whose presenter is not a user of the program any more opens again, with "(unknown)" as its presenter. Saving it keeps the presenter's number unless you pick another.
- Treatment plans: on a computer whose region writes decimals with a comma, signatures made on the website or a tablet no longer show as invalid.
- Treatment plans: saving the active plan no longer marks a completed visit of a multi-visit procedure as inactive, which let its claim go before the last visit.
- Treatment plans in a translated program: the plan of unassigned procedures is known as such in every window, and Make Active gives it its new name.
- Chart: Make Active followed by Cancel no longer leaves two active plans; setting a priority no longer takes procedures off a plan; New TP follows the patient's discount plan.
- Dropping a discount plan brings the insurance columns back in the Treatment Plan module, and the discount amounts near the annual maximum follow the plan's order.
- **Discount plans:** near the annual maximum the stored discounts follow the order that the treatment plan shows also when a priority was hidden later. Its procedures came last, so another procedure could get their discount. This corrects itself when the patient's treatment plan is opened.
- Set Complete in the Chart sets the patient's first visit date; a broken appointment does not.
- Edit Procedure: Cancel after clicking Do Not Bill to Ins now puts it back, with the estimates; the procedure stayed unbilled before.
- Edit Procedure: Cancel in the window of a new procedure no longer deletes an adjustment that was there before and was put on it with Add Existing Adj; it is of no procedure again.
- Procedure Codes, Import: a code with a text too long for the database is left out and listed; it was imported with the text cut off.
- **Old entries whose clinic is stored as -1 (or another number below 0) open again**: procedures, patients, appointments, claims, payments, payment splits, insurance payments, adjustments, payment plans with their charges and templates, prescriptions, clock events, operatories,
  dunning messages and payment terminals. The window shows no clinic, and the stored value stays until you choose one. A new payment plan, prescription or payment of such a patient gets no clinic (0) instead of that number.
- Edit Procedure no longer breaks on an old tooth range that is no plain list of teeth. "1-4" selects teeth 1 to 4, "332" 3 and 32, and an entry that names no tooth ("33") or can be read in two ways ("112") selects none. While you leave the teeth alone, a save keeps the range as it was stored.
- Edit Procedure: a refused or cancelled save no longer leaves changed payments, adjustments, claim dates or a first visit date behind.
- An insurance payment on a claim from an earlier version: Date Finalized is filled in when it is empty in any form. One stored as 0000-00-00 or NULL was left as it was.
- Set as Guarantor keeps the family's financial note when nobody had opened the new guarantor's chart yet; it was lost.
- Auto Ortho Claims shows the practice's months of treatment for a patient whose chart nobody had opened yet, not none.
- Edit Procedure on a procedure without a code, or whose code is gone, keeps its tooth, surfaces and range; a save emptied them.
- An appointment set complete on the schedule logs its procedures in the order they were entered; before, the order was left to the database.
- Another provider chosen for a planned appointment on the pinboard goes to its procedures too, and the length offered for the new provider is that of these procedures.
- Edit Procedure closed with Cancel no longer makes every computer read the Billing List again.
- The Billing List, closed with "delete all unsent bills", no longer deletes one that a colleague sent since the list was read. With the OpenPMS API this needs a version of it that serves the Billing List
  (`getBillingList`); before that, the statements of the list are deleted as they were.
- Grouping procedures of several visits no longer sets claims and preauthorizations to In Process when nothing is in process, and ungrouping no longer holds a preauthorization.
- Update Fees gives the discount plan's amounts of the new fees at once.
- The Audit Trail no longer says that a procedure's date changed to the same date when the status of a completed procedure of an appointment is changed in the Chart.
- The sales tax of a completed appointment has the right date and clinic, and none is left when the broken appointment procedure is cancelled.
- Deleting procedures from an appointment no longer deletes a planned appointment that still has procedures.
- Screenings: a planned sealant that is completed gets its default note and estimate, and completed procedures are logged as completed.
- Orthodontic cases: estimates use the case's own schedule, and a debond on the schedule no longer changes the banding date.
- Canada: a procedure that may not be deleted keeps its lab fees.
- **Canada: the estimates of a procedure with labs.** Setting an appointment complete with a procedure and its lab estimated the procedure without what insurance has paid this year, so the estimate could go over the annual maximum, and counted the lab twice
  for the procedures after it. A plan that is only looked at (as of another day, for example) no longer changes the labs' stored estimates. Open the Treatment Plan module, or save the procedure again, to correct one.

### Claims

([port note](../port-notes/CLAIMS-MOVE-8.md))

- Adding a procedure for a patient who already has planned procedures no longer makes second insurance estimates for them, which stopped their claim.
- **A payment row's allowed amount can be cleared again** in the payment windows of a claim and of an ERA: a cell that was emptied is saved as empty.
- **A payment row keeps its dates:** when the Claim Procedure window is opened from a payment window, an emptied procedure date or payment date is asked for ("Please enter a date.").
- A claim with an old tooth range that is no plain list of teeth goes out with the teeth it names: "1-4" was sent as one tooth of that name. A tooth named twice in a range counts once. A range with an entry that names no tooth ("33", "112") is shown in Send Claims with the procedure and the entry, as a blank range is, and
  the claim is not sent: choose the teeth in Edit Procedure. DentalXChange's claim check gets the numbers of the teeth of a range; it got none.
- DentalXChange's claim check gets the tooth of a filling, with its surface when it has only one, and the teeth of a quadrant or arch code that has teeth too; it got none of them. A filling with several surfaces is checked without them.
- A claim form leaves a birth date and a date of service empty when they are not known. It printed 01/01/0001.
- The UB04 counts what another coverage paid once for each procedure. After a supplemental payment on the claim it counted the payment twice, and after a payment in total on the claim it added payments
  in total of the patient's other claims, so the amount due was too low.
- Printing a 1500 claim form no longer breaks at a range of primary teeth (A-D), or, in an international tooth numbering, at a range of upper right teeth (18-16).
- Edit Claim: OK no longer undoes what the program did to the claim while the window was open, such as marking it Sent or Received or filing the payer's claim number.
  When you changed the same field, it says so and saves nothing.
- Edit Claim: when a claim could not be sent, the window stays open and nothing says it was sent; when the OpenPMS API's answer is lost, Open PMS looks whether the claim went and tells you ([port note](../port-notes/LEGACY-LS0.md)).
- **Attachments (DentalXChange, EDS, a medical EOB on the dental claim):** adding, clearing or commenting on them changes only the claim's attachments, attachment ID and narrative. Before, the window saved the whole claim as
  it had read it, so what somebody else had changed meanwhile was lost: that the claim was sent, a note, another attachment. When they cannot be saved after the clearinghouse took them, Open PMS says so with the
  attachment ID and offers to try again. For EDS the claim is saved first: when that fails, Open PMS says that nothing was sent.
- **Attachments from the Account, for a claim of another family member:** Select Image lists the images of the claim's patient, and the copies of what was attached are kept in that patient's folder. Before, both were those of
  the patient selected in the Account. Look over what was attached from there to a claim of somebody else in the family.
- **Insurance Claims: Print reads the selected claims again first.** A claim that somebody printed or sent on another computer after your list was read is not printed a second time ([port note](../port-notes/READS-RD6.md)).
- **Insurance Claims says when a selected claim is not waiting any more,** because somebody sent, received or held it on another computer meanwhile. On Send E-Claims it disappeared without a word. When the OpenPMS API finds one while the claims are being sent, the message names it, nothing goes, and the others stay selected, so that Send E-Claims sends them.
- Insurance Claims: after a preview the same claim stays selected. When it was printed and left the list, the next claim in the list was selected in its place. Claims of one patient and one day keep their order each time the list is read.
- Edit Claim: the qualifiers of the date of illness and of the other date are listed once each, also after a split or a resend. They were added again each time.
- Finalize Payment: carriers whose names begin with what you type come first also when you type small letters.
- Insurance Payments: whoever may open the list can open a payment in it. With the right to edit insurance payments but not to create them, the list opened and none of its payments did.

### Sending claims with Legacy Open Dental claims on

([port note](../port-notes/LEGACY-LS0.md))

- **MercuryDE and Denti-Cal:** after a failed send, the next one no longer sends the failed batch's claims a second time. Old claim files found in the export folder are moved to its NotSent folder and named: look whether their claims still wait.
- **ClaimConnect:** when DentalXChange took the claims but its answer was lost or unclear, Open PMS says that it does not know, instead of "Error sending", and does not count an unclear answer as sent. ERAs already fetched are kept when the
  connection breaks off.
- **WebMD (ChangeHealthcare):** claims are marked sent only when its program ends well.
- **EDS and Emdeon Medical:** the same when an answer is lost.
- **Renaissance:** a claim whose file could not be saved is no longer marked sent.
- **Lantek and Vyne Dental:** when their program was running already and took the claims, Open PMS says that it does not know whether they went, instead of "Error sending" ([port note](../port-notes/LEGACY-LS4.md)).
- **Clearinghouses whose own program picks up the claim file:** a file that could not be written whole, on a full disk for example, is removed. It stayed there to be sent, and its claims waited to be sent again.
  One that cannot be removed, because another program has it open, is no longer called not sent.
- **Clearinghouses with a file for each claim (Dutch claims):** when one file of a batch could not be saved, those before it stayed to be picked up, while all the batch's claims waited to be sent again. They are taken back now.
- **Claims sent through the OpenPMS API's connection, with Legacy Open Dental claims on:** when the connection broke, Open PMS said "Error sending" although the API may have had the claims, and they could go twice. It now asks
  again for a few minutes whether the API has them. If there is no answer, it says that nobody knows. Before they are sent again Open PMS asks the API whether it has them, marks them as sent if it does, and asks you only when the API can't say. The same holds when the program or the computer
  stopped while they were being sent ([port note](../port-notes/LEGACY-LS4.md)).
- **ChangeHealthcare (WebMD) with one export folder for several computers:** one computer sends at a time; another is asked to try again. Two at once could send each other's claims.
  Getting reports waits the same way: by hand, Open PMS asks to try again; the automatic retrieval tries again at its next turn. And when a batch's file is gone from the folder before it was sent, Open PMS says that it is not known
  whether the claims went.
- **Checking a claim with DentalXChange no longer writes to it:** with Legacy Open Dental claims off, making the claim's file for the check wrote the claim's fee again, and with it the rest of the claim as this computer had read it.
- **Use Claim Export Path off:** a clearinghouse whose program picks up a file got none, and the claims were marked sent. Open PMS no longer sends them then: they stay waiting to be sent, and the message says what to turn on
  in Setup, Family / Insurance, Clearinghouses. EDS and the OpenPMS API need no file, and with a plug-in that does the sending all is as before.
- **When the claims setting cannot be read** from the practice's database, no claim is sent, and Open PMS says so. It took the setting for on. Other work with claims (saving, receiving, printing) is refused too until it can be read.
- **RAMQ:** Open PMS cannot upload to RAMQ, and says so now. It makes the file for you to upload, and the claims wait until you set them to Sent. **Claims it marked sent before were not sent by it: check them with RAMQ.**
- **CDAnet:** when no answer comes, the claim's message is taken back and Open PMS says that it does not know whether it went; a rejected reversal is told.
- **MercuryDE and Denti-Cal reports:** one that fails to download is fetched the next time, and none is imported twice because of it.
- **Every connection:** a claim that may have been sent has a warning in Send Claims, and Open PMS asks before it is sent again.
- **Edit Claim:** the log says "Claim sent" only when it was, and a resent claim gets its new dates only then. It gets them also when you may send the claim but no longer change it (a limit of days).
- **The next insurance's estimates after a payment:** after the first insurance's claim was received, Edit Claim could not work out the next insurance's claim again; it said "Only the recalculation is saved in this context", and the
  estimates stayed as they were before the payment, also in version 0.5.3. They are worked out again now. **Claims received like this before:** open the next insurance's claim, as long as it is not received, and press Recalculate
  Estimates.
- **A refusal says why:** when something of a claim or an insurance payment could not be saved or deleted, only the first line of the reason was shown, "The insurance payment cannot be deleted" for example. Now also: "Not allowed to delete
  a payment attached to a deposit."
- **A question about a claim, a procedure or a payment that has more than one line** shows its lines again. They ran together: "...to this claim.Continue?"
- **Request Electronic Benefits in the insurance plan** says again what is missing, for example "Please fix the following errors first: SubscriberID". With the OpenPMS API it said only "The eligibility request cannot be made", also in
  version 0.5.3.
- **A claim that the OpenPMS API does not send says why:** that the carrier takes no e-claims, that the claims are for different clinics, which procedures' attachments the provider has to complete, or how a claim that
  waits for its seat goes. Also in version 0.5.3 it said only "The claim cannot be sent", for example.
- **Delete in Edit Procedure** ended with "A procedure is not one of the patient's" from the OpenPMS API, also in version 0.5.3, although the procedure was deleted. The message is gone.
- **A claim set to Sent in Edit Claim** that is received at once, because the patient gets the benefits (Auto receive claims with no assignment of benefits), asks about the claims of the next insurance again, as Print
  and Send do. This needs the API of this version; before, the claims of the next insurance stayed as they were.
- **A claim that somebody else deleted while it was open:** Edit Claim said only "Not found" and stayed open. It says what happened now, closes, and the list behind it is filled again.
  A claim that you deleted yourself, with the connection to the OpenPMS API lost before its answer came, counts as deleted.
- **ERAs:** deleting one no longer ends with "Not found". The question about a supplemental payment is asked once, not a second time at Save. After Auto Process the message says again which claims were split by themselves.
- **Split Procs in the ERA payment window** asks for the procedures' Ins Pay to be 0 first, as Split in Edit Claim does. Before, the amounts of the ERA were taken off the first claim although it did not have them yet, and a split
  followed by closing the window without Save left that claim with a payment, a write-off or a deductible below zero. Now each claim's totals are those of its own procedures, saved or not. **A claim split like this before:** enter its
  payment; Save works its totals out again.
- **A procedure split off in the ERA payment window** in the very second in which the ERA was attached: the ERA could take the new claim for the one that it pays. It keeps the original claim, as with a split by Auto Process.
- **Two ERAs of one file for the same claim:** the second one is a supplemental payment now. Auto Process left it to staff ("The ERA should be providing the initial payment"), and if the first payment had been typed in Edit Claim, the second ERA could count as entered although its payment was not in the claim. Of ERAs that came at the same time, the one with the lower number is the earlier.
- **Auto Process and payments typed by hand:** an ERA with a further payment is not posted by itself any more when the claim has a payment that was not entered from an ERA, because that one may already include it. This is also so when that payment is 0.00 with a deductible. The message says so, and staff enter it from the ERA if it is missing.
- **ERAs whose payment is missing in the claim:** when a payment had been typed by hand, an ERA with another amount or a second payment counted as entered, and nobody saw the money that was missing. It is Unprocessed now, unless the claim shows its amount or its check number. **Older ERAs can turn to Unprocessed or Partial too,** however old they are. The list shows it as soon as their status was worked out again: when the ERA is opened and closed, or its insurance payment is saved, or, for all of them at once, when the OpenPMS API has gone through the stored ones. Nothing is posted by this, and **Auto Process** leaves such a claim to staff and makes no insurance payment for its ERA; it also looks at the claims that staff split off from the ERA's now, so a payment entered there is seen. Such a payment could be posted a second time, to the procedure left on the claim, when both procedures have the same code and fee and the ERA has no procedure numbers; now the message asks staff to check both claims. It does so too when a line of the ERA may be for the claim that was split off, because it has that procedure's number, or no number and its code and fee: before, it was posted to the first claim. **When the payment in the claim is right after all,** for example typed by hand with another split, there are three ways, the easiest first:
  1. open the insurance payment (check) and enter the ERA's Check# or Reference# as its **Check #**; the list of ERAs then shows the new status when it is refreshed;
  2. correct the amounts in the claim, and open and close the ERA once more for its status in the list;
  3. in the ERA window, select the claim and click **Detach Claim**.

  When that number is removed from the insurance payment, or the claim is detached from it, or the payment is deleted, the ERA is open again in the list. Such an ERA cannot be deleted while its claim is received, as before.
- **Selecting the claim of an ERA by hand:** a claim is marked as matching only when its fee is equal to the ERA's. Before, a claim of $1,100.00 was marked for an ERA claim of $100, and then neither of the two was selected for you.
- **The ERA payment window says which lines of the ERA have no row, and why:** the procedure is received already, is on a claim that was split off, may be on either claim, or is not on the claim. It shows the line's code, fee and paid amount, and how much of the ERA's payment is not entered yet. Before, such a line could be put on another procedure with the same code and fee, or replace a payment that was entered already.
- **An ERA is finished only when all of its payment is entered:** when a line is for a procedure on a claim that was split off, and its money was entered nowhere, the ERA stays Unprocessed or Partial. The empty Recd cell and a double click on the claim say how much is missing and what to do: enter it on the other claim, put the ERA's check number on the insurance payment that has it, or click Detach Claim. Before, the ERA counted as finished as soon as the rest was saved.
- **ERA payment window, a paid amount that can't be read:** the window names the line with the ERA's own text, its cells are blank instead of 0.00, and Save always asks about the totals. A total below the rows stays empty too until the amount is entered, and the window says so; before, it was the sum of the others and looked like the whole. The Total Payment row and the Audit Trail don't show 0 for such an amount either. No allowed amount is worked out from it for the allowed fee schedule. The ERA stays open until the amount is entered: what is missing is worked out from the claim's payment, and when that can't be read either, enter what was paid for the line in its procedure's row, 0 too. A Total Payment row settles it only with an amount above 0. A claim that was set to Received by hand with 0.00 doesn't count as this payment; the tool tip of the empty Recd cell says how to settle it.
- **List of ERAs, a payment whose amount can't be read:** it is listed whatever amounts you ask for, and its Amount is empty, in ERAs Automatically Processed too. Before, it counted as 0.00 and was not listed when you asked for a smallest amount.
- **ERA payment window, a claim that the payer split:** two lines for one procedure are added up in its row. Before, the row was 0.00 and the money was in the Total Payment row.
- **Auto split of denied procedures** leaves a claim to staff when two of its procedures have the same code and fee and the ERA doesn't say which of them was denied. The wrong one could be moved to the new claim. When only one of the two lines has the procedure's number, the other line is taken for the other procedure; this holds for posting too.
- **An ERA without the payer's address:** the ERA window showed parts of the payee's address, or of the first claim, as the payer's address, and could lose the payee, the payer's contact or the first claim. The address stays empty now, and all the rest is read. The same goes for an ERA without the payer or without a trace number.
- **An ERA with a segment that Open PMS does not expect:** all claims and provider adjustments behind it were missing in the ERA window without a word, and Auto Process could finalize the payment without them. They are read now. Auto Process leaves the claim with that segment to staff, or all claims of the ERA when it stands outside the claims, and says so. Segments that are known but come in another order than usual no longer cost the procedures behind them.
- **An ERA with an amount or a date that can't be read** (a letter O for a zero, a month 13, a decimal comma): the amount counted as 0 without a word, and a date like that could keep the ERA from opening. The rest is read now, and the ERA window and its claim windows say what can't be read. The value itself is empty there and on the printed ERA, never 0.00 or 1/1/0001, and so is a total that it belongs to (InsPaid Sum, Pay Amount Calc, Ins Paid Calc): they no longer show a difference that isn't real. Auto Process leaves that claim to staff. When it is the payment's own amount, date, check number or a provider adjustment, or the payment has no amount or no check number, nothing of the ERA is processed automatically, and its payment is not finalized by itself. **Show $0 Payments** no longer hides an ERA whose amount can't be read.
- The headings of **Claims Paid** in the ERA window are no longer broken inside a word ("Rec d", "Identifi"), however narrow the columns are set in Display Fields.
- **ERA files with several payments:** when two payments of a file had the same number inside, both ERAs opened the first one, and the second payment was seen by nobody. Each opens its own now, also the ones received before. Where it can't be told any more, because one of them was deleted, the ERA says so and is left to staff.
- **ERA windows with a larger zoom:** at 150% the last columns were outside the list in the ERA window and in the windows of its claims and procedures. The amounts of the provider adjustments could not be seen. All columns are in view now, and a provider adjustment without a date no longer shows 1/1/0001.
- **ERA files made of several parts** (more than one group or interchange) were stored as a plain report, and their payments were not among the ERAs. They are now. Reports stored before stay as they are; where staff open one, the window says that it holds payments that were not listed.
- **The ERA window** shows for each provider adjustment its own reference; from the second one of a segment on, it was the first one's. In the ERA's claim window, the date on which the payer received the claim is no longer empty, and the provider's NPI is there for every claim of its group, not only for the first. A procedure done on one day is no longer shown as lasting to the end of the claim's dates, and an extension stands behind the payer's phone number it belongs to.
- **A claim that the payer split into several parts of one ERA:** when its procedures are on two claims here, each part counts as entered once the payments of all parts are there. Before, a part stayed Unprocessed when its procedure had been split off from another part.
- **The message after Auto Process** says again whose claims were not entered. With the claims in the OpenPMS API it gave only the reason.
- **Ortho Auto Claims:** each automatic procedure kept a second estimate that belonged to no claim, since version 0.5. It has one now. The claims and the balances were right, but the Account said "(unsent)" beside the procedure, and New Claim without a selection could stop with "Not allowed to send a procedure to the same insurance company twice." Database Maintenance removes the old ones ("Duplicate ClaimProc estimates for the same InsPlan").
- **Ortho Auto Claims, when a claim is refused:** the message at the end names each patient with the reason. The completed procedure made for the refused claim is taken back; before, it stayed on the account, and each
  new try added another one. When nobody knows whether the claim was made (the OpenPMS API's answer was lost), the message says so, and generating it again makes nothing twice. A procedure that an earlier version
  left without its claim is used for the claim when it is generated.
- **Ortho Auto Claims** (Tools) needs the permission to view claims, as other windows that open claims do.
- **Two people on one claim:** when a payment or a split in Edit Claim was refused because somebody else had just changed the claim, the next Save no longer writes over what the other person saved, such as Received, or No at Crown, Bridge, or Denture after
  the crown was split off. A note that somebody saves in the very moment in which a payment is entered on the same claim stays, too.
  A payment or Batch refused for that reason says that the claim was changed on another computer, and then why it was refused. This needs an API that compares the claim's procedures; with an older one only the reason is shown.
- **A claim whose patient no longer exists**, as imports or other programs may leave one: opening, previewing or printing it (Claims to Send, the ERA windows, alerts) ended in an error. A message says so now;
  Database Maintenance can give the claim back to the patient of its procedures.
- **Edit Insurance Payment** saved with required fields missing: the line in the Audit Trail names the payment and is entered once the payment is saved.
- **Insurance Payment (EOB)**, the window with a payment's claims: closing it after only looking no longer writes a line in the Audit Trail under Insurance Payment Edit. The line comes when something was changed there.
- **Edit Insurance Payment** whose payment type no longer exists: Save asks for another type; it ended in an error.
- **A claim that somebody else deleted while Edit Claim was open,** on a computer that works without the OpenPMS API: Save says so and closes the window, as it does with the API. It ended in an error.
- **A printed claim that can't be marked as sent** (its record was being saved elsewhere, or the OpenPMS API did not answer): the message didn't say that it was printed nor which claim it was, and
  the claim stayed Waiting, so it could be sent electronically as well. The program now tries again by itself for a while. What is still not marked is said once at the end of the print, with patient,
  date of service, carrier and the reason; Retry there marks the claims without printing them again. Closing the program and logging off wait for it ([port note](../port-notes/CLAIMS-MOVE-12.md)).
- A printed claim whose question about the next insurance was cancelled stayed Waiting without a word. The same message names it now.
- Insurance Claims, Print: when the printer failed at one of several claims, the list was not read again, so those printed before it still showed as waiting.
- **Claims to Mail:** when one claim could not be marked as sent, the mailings after it were not recorded as mailed. All are recorded first now, and each mailing or claim that could not be is named.
- **A claim printed from its preview**: the Audit Trail names the print first, then what follows from it, such as the claim received without a payment.
- **Claims to Send with clinics:** a user who is limited to certain clinics sees the claims of these clinics there, and those without a clinic, in every list, as in Insurance Claims. Opened by an alert on another clinic's claim, the window says so.
- **Claims to Send, the alerts, and the lists of what EDS and DentalXChange found in the claims** ask for the permission to view claims, as the other ways to a claim do.

### Insurance plans and fees

([port note](../port-notes/BUGS-INSURANCE.md))

- Select Insurance Plan opens again for a family with a subscriber whose insurance plan no longer exists. That row has no carrier and can't be chosen ([port note](../port-notes/READS-INS.md)).
- **Lists, Insurance Carriers finds a carrier by its name and by its electronic ID again.** Typing in these two search boxes changed nothing, as in Open Dental
  24.3.63; only the phone number was searched.
- **Trojan:** a line without a Trojan ID in Trojan's list of deleted plans no longer takes patients off their insurance. Before, such a line dropped the insurance of every patient whose plan is not from Trojan. If you use Trojan, an administrator can check whether it happened ([how](../port-notes/BUGS-INSURANCE-3.md)).
- **Trojan:** a line that is not complete no longer stops the list; the program says how many lines it skipped. Plans that you do not have no longer add insurance companies to your list.
- **834 import:** an employer in the file is added only with its member. Before, members who were not imported left their employers in the list of employers.
- **834 import:** the import of insurance members no longer takes a deleted patient for the member.
- **834 import:** a member without a birth date whose name the list has already, also without one, no longer stops the import, and a patient chosen by hand who was added after the file was opened is imported.
- **834 import:** an insurance company without a name in the file is not imported; the result says so, and its patients stay in the file.
- An insurance company needs a name: spaces alone are refused.
- **Setup, Insurance Filing Codes:** a deleted subtype leaves the list at once, without "Not found", when insurance setup is saved through the OpenPMS API.
- **Insurance plan, History of electronic benefits:** Import no longer gives this patient another family member's deductible, maximum or percentages. From another dependent's answer it takes only the family's benefits, and says whose plan to open for the rest.
  **Please check** plans where a dependent has individual benefits of their own that look like a brother's or sister's: the estimates use them. An administrator can list them ([how](../port-notes/BUGS-INSURANCE-4.md)).
- **Insurance history:** when an eligibility answer changes a date of a patient's insurance history, the Audit Trail says so, as it does for a change made in the Insurance History window.
- Import Ins Plans 834: a file without a group number no longer empties the plan's.
- **Global Update Fees** uses the plans' own exclusions. It looked up the wrong ones, so where a plan's rule for excluded procedures is the UCR fee, some planned procedures kept the plan's fee, or got the UCR fee by
  chance. **The first run after this release can change fees on treatment plans**, those of inactive plans too, in clinics that were left out.
- **Database Maintenance, `AuditTrailDeleteDuplicateApptCreate`:** it only counts the appointments with more than one "appointment created" entry. Fix no longer deletes entries of the Audit Trail (owner, 2026-12-25).
- **Database Maintenance, `BenefitsWithExactDuplicatesForInsPlan`:** Fix no longer deletes a benefit that differs from another only in its teeth. Where it was run before, check the plans' limits for single teeth.
- **Database Maintenance, `ProcedurelogFixInvalidToothranges`:** Fix changes a tooth range only where its text has one reading: "332" becomes 3 and 32, but "112" is no longer made 1 and 12, because 11 and 2 can be meant too, and "189" stays too: 18 and 9, or 1, 8 and 9. It no longer breaks a good range beside a bad one
  ("1-16" became "1-,16"). Ranges with an entry that names no tooth, which no claim is sent with, are counted and listed in the breakdown: choose their teeth in Edit Procedure.
- **Insurance Remaining** opens again for a plan that has no renewal month and a number of services by service year: its year begins in January, as in the estimates. It also opens for a patient with such a limit of their own.
- **Insurance Remaining** lists every limit by a number of services, also one that nothing was used of. A coverage without a completed procedure in the last year was missing from the list.
- **Database Maintenance, `EClipboardOrphanedSheetDefRow`:** a check-in rule for an eForm is no longer counted as orphaned, and Fix no longer deletes it. Where Fix was run before, check the eForms at check-in.
- **Database Maintenance, `AutoCodeItemsWithNoAutoCode`:** Fix gives the items without a number the auto code that it makes for them. Before, each Fix made one more "UNKNOWN" auto code.
- **Database Maintenance, breakdowns:** `PayPlanChargeProvNum` names the guarantor and the patient of the plan the right way round. The list of procedures that are not complete shows each lab fee under its procedure, once, where it repeated one or broke off, and calls a payment split's number what it is.
- **Database Maintenance, tools:** *Etrans* no longer deletes a transaction's text that another computer is just receiving. *Remove Nulls* passes over the column that the database computes itself, so its count is right.
- **Database Maintenance, `TransactionsWithFutureDates`:** a procedure or an adjustment on a dynamic payment plan is listed once, not twice.
- **Database Maintenance, `FeeDeleteDuplicates`:** with fee schedule groups on, Fix no longer deletes the fee that is to stay and the other clinics' fees.
- Edit Insurance Plan: "Create new plan if needed" now also gives the patient their own plan when only benefits or substitution codes were changed; the other subscribers' plan stays as it was.
- Edit Insurance Plan: picking a plan that one other person has no longer changes, or deletes, that person's plan.
- Edit Insurance Plan: "Blank Plan" after picking another plan no longer deletes that plan's benefits.
- Edit Insurance Plan: a patient's own benefits are saved together with a new plan, and a changed Rx BIN is saved.
- Edit Insurance Plan: a new plan keeps the substitution codes and the "bill to insurance" overrides of the plan it was made from.
- Edit Insurance Plan: Substitution Codes are saved with the plan, so Cancel leaves them as they were.
- Edit Insurance Plan: when another user removes the plan while it is being saved, the program says so. Before, it showed "Error Code 1".
- Edit Insurance Plan: Cancel at a question no longer leaves a new carrier, employer or fee schedule behind.
- Edit Insurance Plan: changing a carrier's address, phone, name or ID keeps its tax ID, preauthorization codes, ERA settings and group on the new carrier.
- Edit Insurance Plan: the "last verified" date can be saved for a plan that has none yet.
- **Electronic benefits:** an answer with a date that is none opens, and the date is shown as the payer sent it. Before, the window stopped with an error. Such a date is not taken over into the insurance plan.
- **Trojan's report of plans that are about to be deleted** also names the patients when the practice has no employers in its list, or the plan's employer is gone. Before, the report was empty, and the patients lost their insurance unannounced. A birth date that is not known is left empty; it printed 1/1/0001.
- Insurance Verification List: "Assigned to" names the user also when they may no longer work with the list or work in other clinics; before, it was empty. Lines of the same time and carrier stand in a fixed order.
- Edit Insurance Plan: a plan picked from the list that was never verified no longer shows the "last verified" date of the plan before it ([port note](../port-notes/READS-INS.md)).
- Edit Insurance Plan, the older DentalXChange eligibility request (used only with the preference CustomizedForPracticeWeb): it names the plan's subscriber instead of the family's guarantor, sends the relationship chosen (self, spouse or child) instead of "other" for everybody, and no longer has the receiving provider's first and last name in each other's place.
- Appointments show the right insurance plan after a plan is changed, picked or deleted, for every family member on it.
- Combine insurance plans: "bill to insurance" overrides are kept, and a merge that fails no longer blocks the other computers.
- Changing plan types in bulk also removes the plans' Blue Book data, which other plans' estimates were using.
- The insurance verification list counts the hours available with the right number of days.
- Import Ins Plans 834: the filing code is kept, dropping a plan edited in the program works, and importing again no longer makes the same plan again.
- Importing insurance from a sheet: Cancel leaves nothing behind.
- Procedure Codes: one duplicate fee no longer costs you the other fees you typed.
- A deleted clearinghouse is no longer kept as the one for eligibility checks.
- When a patient gets insurance, the discount plan's discounts are taken off the treatment plan.
- The Audit Trail's line for a fee imported in the Setup Wizard no longer has a stray comma.
- The Audit Trail names what was printed: for the credits of a payment plan (now with the patient) and for the report Insurance Payment Plans Past Due it said "Outstanding insurance report", and for a treatment plan "Treatment
  plan for printed".
- **Plans that a patient who no longer exists is still on**, which old databases can have: such a plan can be saved, verified and dropped, and its subscribers moved. It stopped with an error, with only part of it stored
  ([port note](../port-notes/BUGS-INSURANCE-5.md)).
- **Dropping insurance** numbers the plans that stay 1, 2, 3 again, also where old data had two primary plans or a gap. It could stop with an error after the plan was dropped, or leave a patient without a primary plan.
- **Family module:** it opens for a patient whose discount plan, or the plan's adjustment type, no longer exists, and says which was not found. The plan can be dropped there.
- **Carriers, ITRANS 2.0 import:** a carrier in the list without an address, versions or a French name no longer stops the import halfway. What the list lacks stays as you have it, and the other carriers are brought up to date.

### Insurance and fees: copies, global updates and appointments

([port note](../port-notes/BUGS-INSURANCE-2.md))

- **Fee Tools, Copy:** a copy that is cancelled or fails no longer leaves the fee schedule without fees. The fees that are the same keep their place and are not in the Audit Trail.
- **Fee Tools, Global Updates:** a procedure completed while the tool runs keeps its fee and its estimate.
- **Appointments** show the right insurance plans at once after insurance comes from a sheet, a pending insurance, an 834 file or a clone's sync, and after Move Subscribers and plans dropped by Trojan.
- **Trojan:** a plan whose drop was interrupted is dropped at the next try.

### Signing in, users and security

([port note](../port-notes/BUGS-ACCESS.md))

- **A user who is limited to clinics, and for whom no clinic is chosen,** starts without a clinic. Until now they started in their default clinic, which is not one of theirs anywhere else. They see what has no clinic, as
  everybody does: in Appointments the operatories without a clinic. Their clinics are chosen in Setup > Security, on the user's Clinics tab.
- **After the update, an administrator goes through a short list:** badge numbers, users restricted to clinics, users who can no longer log on, and who has Security Admin
  ([the list](../port-notes/BUGS-ACCESS.md#after-the-update-an-administrator-checks)).
- Security: a badge signs in only a user who is shown, not locked, and the only one with that number.
- **A user who is locked while at work stays signed in.** When somebody enters wrong passwords for a user on another computer, and the connection to the OpenPMS API times out in these few minutes, the program says until about when the user is
  locked, keeps the windows as they are, and goes on by itself after that. It told the user to log off and sign in again, which was refused too.
- Security: domain log-on at start signs in only the Windows user who runs the program, also from the Central Manager.
- **Domain login says why Windows refuses** ([port note](../port-notes/SIGNIN-1.md)): the account is switched off, the password has expired, or the account is locked in Windows. Before, each was "Invalid domain user name or password" and counted as a wrong
  attempt. A wrong name, a wrong password and an account that is linked to nobody have one text, and the domain is not asked about the last. At the start, an account that is switched off, expired or locked in Windows gets the log-on window.
- **Several clinics, one computer:** after a log-off the next user no longer goes on in the clinic that the user before had chosen in the menu. They start in their own, as Setup says; it could be a clinic they may not see.
- Security: a restricted user sees only the clinics chosen for them, also without a default clinic; Database Maintenance keeps the restriction.
- **A new clinic's own settings** (default billing type, benefits always to the patient, receive claims automatically) are the new clinic's. They were stored for Headquarters: the new clinic did not get them, and claims and patients without a clinic did.
- **The global lock set by the Central Manager** cannot be changed from Preferences, Enterprise - General either, as in Global Security: Change is off there, and the page says why.
- **The Central Manager's push of users** writes only what its own Edit User sets: the user name, the password and its rules, and whether the user is hidden (the domain user too, while its domain login is on). A user's badge,
  pin, clinics, inbox, popups and last log-on stay as the practice has them, and so does a membership in one of the practice's own user groups. A group's permissions are written only where they differ. With a deleted group
  its memberships go too, and the result names the practice's users who are in no group any more. The lock date is stored as the program stores it.
- Dashboard Setup: Set All needs Security Admin, as a click on Allowed does, and opening the window no longer changes which dashboards a group may use.
- Setup Wizard, Clinics: shows a user who is limited to certain clinics only these, as the Clinics window does.
- Edit Clinic: when the specialties cannot be saved, the message says that the clinic was saved without that change.
- Edit Provider: a provider's hidden clinics stay with a save, and a user restricted to clinics no longer takes a provider out of clinics they don't see.
- Dental school: the user name and password of a student or an instructor with Security Admin are changed only by a user with Security Admin.
- Dental school: adding a student, and changing a student or an instructor, leaves a line in the Audit Trail, as for other providers.
- Security, Edit User: a user's clinics stay when some of them are hidden, or when clinics are turned off. Taking away a restricted user's last clinic asks first, because the user then sees every clinic.
- Security: a user whose stored password cannot be read needs a new one from an administrator.
- Security: the password settings need Security Admin wherever they are opened from; the kiosk's closing password needs Setup.
- Editing a student or an instructor with an empty password box keeps the password.
- A password you must change at log-on is stored in one step; Cancel closes the program and changes nothing.
- Edit User saves only what you changed, Unlock only unlocks, and clearing a user's DoseSpot ID keeps those of the clinics.
- **Edit User, Windows account "None"** takes the link away. It left the domain's identifier behind, and the user counted as somebody with a Windows account: their badge signed them in without a password while domain login was on, and an administrator
  without any way to log on seemed to have one. Users stored like that count as not linked now.
- Edit User: blanks around a DoseSpot User ID are removed.
- Edit User, the DoseSpot User IDs for each clinic: OK keeps those of clinics the window does not show, which are hidden or not the administrator's. It deleted them.
- Adding a user without Security Admin: that a DoseSpot User ID is another user's is checked again when it is stored.
- Edit User: a DoseSpot User ID that a user who no longer exists still has can be given to another user. The window stopped with an error, and nobody had the ID afterwards. The question and the Audit Trail name that user as "(unknown)".
- A user's automatic logoff time and DoseSpot IDs, a provider's supplemental IDs and the colours of dental students reach the other computers when they are changed. Before, those kept the old ones until Open PMS was started again.
- The Audit Trail shows changed passwords (never the password), users hidden, shown, unlocked and copied, user groups added, renamed and deleted, Set All, Set None, and every change in Global Security.
- Turning strong passwords on reaches the other computers at once, and saving Global Security no longer puts off the backup reminder.
- A refused save in Edit Provider no longer removes the provider's future schedule.
- Setting colours for students changes the selected ones; a clinic's specialties are saved from the Setup Wizard and the DoseSpot window too.
- Dental school: a new student gets the first fee schedule and specialty of the lists, as other new providers do. Before, they had none, and Database Maintenance named them.
- Dental School Setup: **Update all existing students to this user group?** (and the instructors') now does so, with a line in the Audit Trail for each user. Before, only the group for new ones was stored.
  When one of them can't be moved, every computer shows those moved before
  ([port note](../port-notes/MA-ROUTE-SECURITY.md#fixed-in-the-program-with-it)).
- Security, Edit User: a user's alert subscriptions at clinics that are hidden stay when the user is saved.
- Security, the permission tree: the default user group for new users can't get Security Admin; choose another default group in Global Security Settings first. In a practice where it has it already, a user is added by somebody
  with Security Admin.
- Security, the permission tree: giving Fee Schedule Edit to a group that already had the permission that comes with it stored that one twice.

### Signing in: start passwords, badges and old Audit Trail entries

([port note](../port-notes/ANS-ACCESS.md))

- **After the update, an administrator checks** passwords, badges and permissions ([the list](../port-notes/ANS-ACCESS.md#after-the-update-an-administrator-checks)).
- New users get a random start password, shown once, which they must change at the first log on.
- Every user needs a password. The program opens by itself, as the first administrator, only in a new database: no passwords, no Windows accounts, no patients. In every other an administrator without a password is let in only while
  no administrator has a way to log on, and must choose one at once. Database Maintenance lists users without one.
- Badges: the whole number of the card must be entered. Swipe the card in Edit User to fill the box.
- A new password can't be the same as the user name. Passwords in use keep working.
- Who signs in with a badge alone and must change their password types the current one first. An administrator gives a new one to somebody who doesn't know it.
- **An administrator's badge** is changed only by a user with Security Admin. For everybody else's, Badge ID Edit is enough.
- **Changing one's own password** always asks for the current one first, also in Edit User, Edit Provider and Student Edit.
- **Adding a user without Security Admin:** no provider, no DoseSpot User ID that another user has, and only clinics that whoever adds them can use.
- A badge no longer signs in a user who has no password yet; an administrator gives the first one. With a Windows account and domain login on, or with eClinicalWorks in tight or full mode, the badge
  works as before.
- **A badge stops with the person's Windows account.** For a user who is linked to a Windows account, with domain login on, Open PMS asks the practice's domain at every swipe whether that account is active. Whoever is switched off in
  Windows can't use the badge any more, and when the domain doesn't answer, these badges don't work: log on with user name and password. Badges of users without a Windows account work as before.
  **They end together with the passwords, in the release after which everybody signs in with a Windows account.** Link every user who has a badge before that release ([how to](../how-to/link-users-to-windows-accounts.md)).
- **A badge number belongs to one user.** One that another user has is refused where it is entered.
- Provider Setup: Up and Down need Provider Add or Provider Edit.
- Edit User: the Badge ID box stays under the name when the window is enlarged.
- **What was printed, in the Audit Trail:** a print of an image has one line, with the patient, the image's description and its date, and only once it is printed; it had two, also for a preview that was closed. Printing all images of a category has a line
  for each; it had none. Claims for the next insurance, each claim of a batch, ortho charts, medical information, payment plan credits and the production of a dynamic payment plan name the patient. Several claims printed with the same printer settings
  each have a line; only the first had one. A PDF opened in Images to print is "previewed", since its viewer doesn't say whether it was printed.
  The result of a query is "Report printed Query results": the title typed above it, which can name a patient, stays out of the line.
- Deleting old Audit Trail entries needs Security Admin, keeps the last 12 months, and is itself logged.
- Audit Trail: choosing another user, permission or patient while a date is empty or wrong asks for the date, as Refresh does. It showed an empty list.
- Screenings: completing procedures needs the same permission as in the Chart.

### When the database does not answer

([port note](../port-notes/SILENT-READS.md))

- **A card that was charged is never charged again because the payment could not be saved.** When a card company has approved a sale, a refund or a void and the database fails at that moment, Edit Payment
  says so with the company's number, and saves the payment when you click Yes. Until it is saved no other card is run from that window, and for 30 days the next card run for the patient offers to save it first. This holds for PayConnect, PaySimple, X-Charge, Global Payments V1 and V2, and X-Web. The approval is in the Audit Trail even when the payment is not.
- PaySimple and PayConnect: a receipt that could not be printed, or a card that could not be saved, no longer loses a charge that was approved.
- X-Charge: a debit return is saved as a refund. Before, it was saved as money received.
- Global Payments V1: a web refund or void whose answer was lost is no longer only an error; the program asks before it is run again.
- Edit Repeating Charge: Add Manual no longer says "Procedure added." when the procedure could not be saved.
- Fee Schedule Tools: Update Fees says when it could not change all planned procedures. Before, it said it was done.
- A setting changed at the moment another computer changed one is always saved. Before, it could be skipped without a word.
- Canada: when the claim to the secondary insurance can't be made, or a claim form can't be printed, the program says so. A secondary claim that was stored only in part is no longer sent.
- Canada: the import of the carrier list says when carriers could not be saved.
- EDS: a claim that could not be checked isn't sent until it is.
- A DICOM picture whose crop and rotation can't be read isn't attached to a claim without them.
- Claim attachments at DentalXChange: a narrative that could not be changed is no longer lost without a word when the window closes.
- New claims: when the attachments that the provider chose for the procedures can't be read, the claim is made and the program says that they are not on it. Before, only the log knew. Several claims made in one go get one message.
- Sheets: an allergy whose name was deleted from the list is shown as "(an allergy without a name in the list)". Before, it was left out.
- Edit Rx: when the prescription can't be written into the patient's medications, the program says so, and saving again adds it once.
- E-mail Inbox: a message of Gmail or Microsoft 365 that could not be saved is downloaded again. Before, it was lost. A message whose attachments could not be saved comes again whole, also with POP3.
- **E-mail Inbox: an empty date box means no limit on that side,** so Clear shows the whole mailbox. Before, the list was empty after Clear, as soon as it was read again.
- E-mail Inbox: a search without words (by patient, address or attachment) looks through the dates typed. Before, it looked only through the messages already loaded.
- E-mail Inbox: a message that somebody else deleted goes from the list when staff click it. Before, it stayed in the inbox. A box that has to be read again is read when its tab is chosen, also when the other one was read in between.
- Audit Trail: deleting a web mail names the message and the patient by number. The names stay in older lines.
- Direct messages: the summary of care in a received message goes along when the message is moved to another patient. Before, it stayed with the first one.
- Update: when the database can't say whether this server may be updated, the update isn't started, and the program says so.

### Card payments: voids, approvals and declines

([port note](../port-notes/ANS-LEDGER.md))

- **Voided card payments have the day of the void**, for every card company, not the payment's: a month that is closed doesn't change. A payment in locked time can be voided too, today.
- **An approved card charge is on the account at once**, with its amount and splits, not when Save is clicked. Cancel voids it, and both stay on the account.
- **A declined card leaves no $0 payment.** The try is in the Audit Trail, and for Global Payments V1's web page in X-Web Transactions. After a decline you can select another payment type and save the
  payment with its amount; before, it was saved as $0, and a stored payment of $50.00 became one of $0.
- **A card is never run for a payment that can't be saved:** the lock date, the date limit of Payment Create and the accounting lock are checked first. If the books are locked while the card is run, the
  payment is saved without its accounting transaction, and you are told to enter it by hand.
- **Voids by X-Charge, PaySimple and Global Payments of a payment opened from the account have its whole amount.** Before, the void was a payment of $0 with splits of -$50.00.
- **The void of a card payment is in the books.** Where the payment has a transaction in Accounting, the void now makes the opposite one, with the day of the void. If it can't (today is locked, the
  payment's transaction was changed, or an account is inactive), the void is saved and you are told to enter it by hand.
- **A card charged and then voided in the same window** shows both; a PayConnect refund is negative; a void that Global Payments V1 refuses is not recorded; a PayConnect surcharge goes back with its
  void.
- **Audit Trail:** changes of installment plans, and of saved cards and their recurring charges wherever they are made, have a line. Delete Pending Charge needs the Payment Create permission. Card
  tokens in older entries, and in X-Web's answers for cards that were deleted, are removed by the update (step 2026122310).
- **Prescription monitoring (LogiCoy):** when the service refuses a request, the message is the service's own; when no secure connection can be made, it says that. Both said that a client certificate was rejected, which LogiCoy doesn't have.
- **X-Charge Token Tool** (Database Maintenance): the check shows how far it is and can be cancelled. When it stops by an error, it says after how many cards; the cards that it didn't reach were shown as invalid.
- **Card processor setup:** a saved credential that this computer can't read shows as blank, and saving the window said nothing of it. Now the window says which ones were not sent to the OpenPMS API, that the recurring charges go on
  with the ones it has, and that they change when you type them again (PayConnect, EdgeExpress, X-Charge, Global Payments V2).
- **A card's token is no longer written into a payment's note** (X-Charge and PaySimple). The update removes it from the older notes (step 2026122420).
- **A card number typed into a note is masked** when a payment, an insurance payment, a saved card, an adjustment, a payment plan or an installment plan is saved: only its last four digits stay, and the security code beside it goes. The processors' transaction
  numbers, telephone numbers, dates and amounts stay as typed. The update does the same to older notes and receipts. In an insurance payment's older note a number alone stays, unless something beside it says
  that it is a card's.
- **The same now in commlogs, tasks, appointment notes and the family's financial note**, also the urgent one, and in notes on calls ([port note](../port-notes/TYPED-NOTES.md)). The program asks nothing: after saving, only the last four digits
  show. Member IDs and group numbers of the patient's insurance stay. Clinical notes, text messages and e-mails are not changed, and neither are notes written before.
- **And in accounting entries** (memo, payee, notes and check number; [port note](../port-notes/TYPED-NOTES.md#accounting-entries)), also in the entries made by themselves for deposits and payments. The practice's own bank account numbers and its
  customer numbers at suppliers stay as typed. Entries saved before are not changed.
- **A void never guesses.** When a payment's note names two different card transactions, none is voided by itself; you are told to void it at the card company or from the payment it belongs to. Before, the last one in
  the note was taken. In a program in another language the numbers in the note are found now.
- **X-Charge reconciliation:** the check of the batches counts the whole last day of the chosen dates. Before, it left that day out.
- **CareCredit Transactions:** the acknowledged errors are the chosen patient's only, as the other errors are.
- **For the administrator:** the update changes those older notes, receipts and Audit Trail entries once, and this can't be undone: only a backup from before the update still has the old texts. The log of the
  update says how many it changed. **This part of the update takes minutes:** about five with 200,000 payments. Don't stop it. Meanwhile nobody can save a payment or anything the
  Audit Trail records, so close Open PMS at every computer first, and make a backup right before. If the log says that texts could not be read and may still hold a card number, the
  Audit Trail names each of them, from the time of the update: look at those notes and take out any card number.

### Payments, deposits and payment plans

([port note](../port-notes/BUGS-LEDGER.md))

- **A payment plan with a procedure whose code is no longer in the list of codes** opens again, without the code; the dynamic payment plan, what can be put on it and the credits of an older plan stopped with "Missing codenum".
- **A card charge without an answer is no longer taken for a decline:** when PayConnect, PaySimple, X-Charge or Global Payments V1 gives no result, the amount stays on the payment, the note and the Audit
  Trail say the processor, the amount and the reference number, and the program asks before the card is run again in that window. An approved PayConnect charge is stored on the payment at once.
- **Closing a payment window after a card charge** voids the charge itself, whatever the note says; a void X-Charge refuses no longer makes a void payment, a void of another amount is stored with that
  amount, and a voided refund is no longer deducted twice. PayConnect's window can't be closed on a charge its page has made.
- **Global Payments:** voiding an insurer's card at the terminal no longer adds a payment that belongs to no patient; when its web page approves less than the amount typed, the payment has the approved amount.
- **PayConnect's payment form:** if it charges a card but its confirmation does not arrive, the program asks PayConnect before closing, and keeps the window open when the card was charged.
- **Voids stay out of old deposits:** a void or return of a payment that is deposited already goes on its own deposit, so the old one still adds up.
- **CareCredit:** a payment whose result could not be read is kept when its window is closed.
- **Deposits:** when an insurance payment is refused while a deposit is saved, saving again goes on with the same deposit instead of making a second one. A payment someone else changed or deleted
  meanwhile stops the deposit before it is stored, and saving a deposit no longer undoes changes others made to its payments.
- **Late charges count adjustments and whole payment plan charges:** with a 10% late charge, a statement with an adjustment of $40.00 and a plan charge of $35.00 ($30.00 principal, $5.00 interest) now
  gets $7.50; before, the adjustment and part of the plan charge were left out. Earlier late charges are adjustments too: check **Exclude existing late charges** to leave them out.
- **Late charges of super families become higher:** a late charge for a super family's statement now counts what every family on it still owes. Before, only the first family's part counted. *Example:* with a 10% late charge and $40.00 and
  $25.00 owed by two families, the charge is $6.50; before, it was $4.00. Your maximum still holds, and the head of the super family is still the one charged. Statements of a single family don't change.
- **A payment plan between two families** gets one late charge: when a charge of it was on both families' statements, each of the two got one before.
- **Undo of late charges** finds the charges of an earlier date also after a later run charged the same adjustment or payment plan charge again.
- **A dynamic payment plan takes off the account exactly what it charges.** Before, the two could differ, so a balance was too low or too high, or changed with the last aging:
  - *Another family's payment:* a crown of $100.00 is on a plan, and a grandparent with an account of their own paid $40.00 of it. The plan charges $60.00, but the account showed a credit of $100.00. Now it is $60.00.
  - *A payment on an adjustment that is on a plan already:* $100.00 goes on the plan, then $10.00 is paid on the adjustment itself. When the plan is paid too, the account now shows $10.00 in the patient's favor; before, it showed $0.00.
  - *A plan that somebody of another family answers for:* a child's work of $100.00 is on it, and $30.00 is due. The credit of $100.00 is in the child's account only. Before, the other family's account and statement had it too and
    could end at -$70.00 instead of $30.00. A plan with the work of two family members is divided by the work. The same holds for payment plans that are not dynamic.
  - The Account, statements, the service date view, the aging reports and Payment Plans all use the plan's own amounts now. Balances of families with such plans can change with the first aging after the update.
- **View Tx Credits of an older payment plan** refuses a procedure that is on a dynamic payment plan also when that plan has not charged anything for it yet. Before, both plans took it off the account.
- **Super family statements:** a charge of a payment plan between two families of the super family is on the part of the family that pays it. Before, it was on both parts, so the total was too high. *Example:* $30.00 is due on such
  a plan; the statement asked for $60.00.
- **Payment Plans report:** the principal of planned work has the sales tax that the plan charges, when sales tax is calculated automatically. It left the tax out.
- **Overcharged Payment Plans** lists only plans that charged more than they were to charge, by the plan's own calculation. Before, it could list a plan because of a later payment on an adjustment or another provider's adjustment, and **Fix**
  took back a charge that was right. A plan with an item that is no longer in the database is measured by what is left on it. Before, an amount typed over for that item could hide what was overcharged.
- **Receivables Breakdown** has the same credits of payment plans as the balances. It took only one for each day, and planned work too, which the balances don't have until it is done. The receivables of
  earlier months can change with it.
- **The Service Date View** shows a payment plan with the right person: what the plan takes off with the patient whose work it is, and what is due with the guarantor who pays it, also when they are of two
  families. The write-off of a capitation claim has a line there now; the balance was too high by it.
- **Unearned Income** counts everybody's payments on a procedure, and what a capitation claim paid and wrote off, before it says how much of the procedure is left.
- **A completed procedure with a quantity of 0** (damaged data) counts with its fee in the balance, as the account shows it. Database Maintenance finds such procedures.
- **Recalculating a payment plan with a down payment** spreads what is left over the right number of payments: $1,000.00 in 10 payments with one paid leaves 9 of $100.00, not 8 of $112.50. Interest
  that a recalculation adds is in whole cents.
- **Payment plan printing:** printing before OK no longer adjusts the account twice, and printing an unsaved dynamic plan stores nothing. A new plan that is printed and then cancelled takes its
  adjustments with it.
- **Money that is on no charge** pays the same open charges on every computer: insurance payments by total first, in the order they were entered, then payments by patient, in the order they were
  entered. Before, the order was left to the database, so Auto Split and what is left on each charge could differ from one time to the next.
- **Removing production from a dynamic plan** no longer deletes charges that are paid or belong to another plan, and is in the Audit Trail; a plan whose procedure was deleted no longer bills or holds back
  the other procedures by the wrong status.
- **Saved cards:** a card X-Charge refuses to delete stays; two cards with the same last four digits and month but another year are two cards.
- **Audit Trail:** card tokens and patients' names are no longer written in payment and card lines; offsets of overcharged plans and voids of stored payments are.
- **Overcharged Payment Plans report:** one plan whose procedure is no longer in the database doesn't stop it any more.
- **Adjustment of $0:** no "Not authorized" message for users who may create adjustments.
- **Names in reports:** a patient whose middle initial or first name was never filled in, as in some old records, has their name in every report. It was blank in Adjustments, Aging of A/R, Insurance Aging,
  Appointments, Claims Not Sent, Payments, Production and Income of a day, Procedures, Write-offs and others; the same holds for a provider or a referral source without a first name.
  Insurance Aging stopped with an error when one of its patients had no middle initial filled in.
- **Names in lists:** the same holds for the lists that are not reports (claims and their history, card transactions, recurring charges, recent recalls, a super family's invoice, who has a medication, an
  allergy, an employer, a carrier, a plan or a referral), for the breakdowns of Database Maintenance and for the names and city lines in letters.
- **Reports with an amount count rows whose patient no longer exists**, as old databases can have. The row stays with its money, its name is blank, and it goes by its own clinic. Such rows, and their money, were
  left out of Adjustments, Outstanding Insurance Claims, Claims Not Sent, Broken Appointments (by adjustment and by procedure), Capitation Utilization, Finance Charges, Hidden PaySplits, Insurance Overpaid,
  Pending Supplementals, Patient Portion Uncollected, Payment Plans, PPO Write-offs of each patient, Procedures, Procedures Not Billed (where New Claims leaves them out and says so), Procedures Overpaid and Unearned Income (Line Items and Unearned Accounts). The same holds for an adjustment whose type
  no longer exists, and in Outstanding Insurance Claims, Claims Not Sent and Unfinalized Insurance Payments for a claim whose insurance plan does. Opening such a claim, or Go to Account, says that the patient no
  longer exists; before, it ended in an error or showed an empty account.
- **Reports with an amount also count procedures whose code no longer exists:** Procedures, Procedures Overpaid, Patient Portion Uncollected, Capitation Utilization and Claims Not Sent have them without a code, and
  Production by Procedure has a row "Unassigned" for them, the first one. With all clinics chosen, what was done in a clinic that no longer exists is there too, for a user who is not limited to clinics (Procedures,
  Procedures Overpaid, Procedures Not Billed, Patient Portion Uncollected, Payment Plans Overcharged, Claims Not Sent, Pending Supplementals and Outstanding Insurance Claims); Aging of A/R and
  Insurance Aging have a patient whose clinic no longer exists, and Net Production Detail has what was done there; its rows of one patient and day are always in the same order.
- **Production and Income** and **Monthly Production Goal** by clinic, with all clinics chosen: what was done in a clinic that no longer exists has a table "Unassigned" of its own, after the other clinics. It was in
  the totals only, and in the daily report nowhere. In the daily report the clinic of what has none reads "Unassigned" also when a hidden clinic has no description (it read "(hidden)"), and rows of the same
  patient and day are always in the same order. Patients stand there in the order of every other list: last name, then first name, and O'Brien before Oates.
- **Production and Income** and **Monthly Production Goal:** a total of old amounts with half a cent is no longer a cent less than its parts add up to.
- **Payment Plans, Production and Income, Monthly Production Goal, Provider Payroll, Receivables Breakdown and Custom Aging:** the sum under a column adds the amounts as they are stored and is rounded once. With old amounts that have
  parts of a cent it added the rounded rows, so it could be some cents off, and Payment Plans had two different sums for one clinic.
- **Net Production Detail** has no column "Clinic" in a practice without clinics; it showed the names of old clinics there.
- **Payment Plans Overcharged** opens also when the code of a procedure on a dynamic payment plan no longer exists.
- **Recall List, E-Cards (Divvy):** in a practice without clinics, or without a key in the program link, the button says that these postcards cannot be sent yet; it ended in an error.
- **Receivables Breakdown:** old payments, charges and adjustments that were stored without a date (0000-00-00) are in the balance of every day, as in the aging. They were left out.
- **Hidden PaySplits:** two splits of one patient and day always stand in the same order.
- **Procedures Not Billed to Insurance, New Claims:** with automatic groups, a patient who has the primary claim already gets the secondary one also when another patient of the list has none yet; that depended on the last patient.
  "Clicking OK will create up to" also counts a claim for procedures of two places of service while Public Health is hidden, and of two clinics in a practice without clinics. Such a claim was made, but the question said 0.
  An error always names its patient.
- **Daily Payments:** the parts of one check or payment that is split over clinics or providers always stand in the same order: by clinic, then by provider.
- **Birthdays, Insurance Plans, Insurance Aging, Active Patients, Appointments, Claims Not Sent and Unearned Allocation:** rows that are equal by what the report sorts by always stand in the same order; birthdays of one day and
  the insured of one last name by their names. In Insurance Aging, O'Brien stands before Oates, as in every other list.
- **Laser Labels:** the patients whose middle initial was never filled in have their labels. They were left out.
- **Payment Plans** report: a guarantor without a middle initial or a preferred name had those of the patient in their name.
- **Eligibility File and Encounter File** (Arizona Primary Care): the address of a patient whose second line was never filled in, as in some old records, is written. It was empty.
- **Aging of A/R and Insurance Aging** open for a user who is limited to clinics and has none yet. The windows stopped with an error.
- **Aging of A/R and Insurance Aging:** for a user who is limited to several clinics, "All" now has all of these clinics and the patients without one. Before, it had only the one they were working in, so the totals were too low.

### The Account

([port note](../port-notes/READS-RD6.md))

- **Go To for a patient who no longer exists** says so: in the Billing List, the A/R Manager, Online Payments and the payment plan's windows. A statement, an account sent for collection, a payment or a plan can outlive its patient's row,
  and the program stopped with an error there. A double-click on such a payment in Online Payments says the same. From an alert, a named record or a payer's mark in the schedule it is said too: the module opened on
  nobody there. In a practice with clinics, a task of a patient who no longer exists says that, and not that the patient belongs to another clinic.
- With a date range, the message about incomplete procedures on claims also named completed ones, when the claim is in the range and its procedure is not. It names only those that are not complete.
- The super family's list no longer shows the patients of other families who were merged into somebody else.
- With the super family's list turned off again, the patient shown stays the patient of the whole program; it had become the head of the family.
- "Show completed payment plans" leaves "Entire Family" selected.
- A new payment plan of an account that Transworld collects suspends that account, also when you go on to another patient from the payment plan's window.
- **Edit Ortho Case** lists the completed visits by their days. One that was entered late could stand before earlier ones ([port note](../port-notes/READS-ORTHO.md#part-6-the-programs-own-faults)).

### Statements

- **Export as CSV and the CSV file of a statement's e-mail:** a quotation mark in a description or a name, such as 14", is doubled, as spreadsheets expect. Before, the rest of its row could fall into the wrong
  columns. Amounts are to the cent; a
  total that comes to nothing could be written as "-1.11E-16". And a statement without income transfers has none in its file either.
- **Each export of a statement as CSV is an entry of its own in Images,** at once, when statements are read through the OpenPMS API: two exports show two entries. The second wrote over the first before, and the entry
  came when somebody opened Images. An export that fails is said ([port note](../port-notes/READS-BILLING.md)).
- **Setup, Electronic Billing:** Clear, beside the user name, takes a stored sign-in away with Save; the clinic then uses the one of the default. Blank boxes keep it, as before.
- **Dunning messages of "All" clinics are on the statements again:** in a practice with clinics, Create List with "All" clinics left out the dunning messages set up for "All" clinics, since statements are made through the
  OpenPMS API (0.4). Messages set up for one clinic were not affected. A user who is limited to some clinics gets the messages for "All" clinics on their statements when the OpenPMS API has the feature `DunningAllClinics`;
  until then those are left out for such a user. Statements that were sent without the message stay as they are ([port note](../port-notes/SP-STMT.md)).
- **The stored copy of a statement can be deleted in Imaging again:** since the same version the answer was "The document still exists", and nothing was deleted.
- **A statement that could not be deleted says why in words:** its stored copy is referenced by sheets, its file is open somewhere, or the images folder cannot be reached.
  For any other reason it says only that it could not be deleted; the reason is in the log. Before, a code was shown.
- **The balance in a statement's e-mail is the one on the statement:** when an account had changed since its balances were last calculated, `[StatementBalance]` in the e-mail named the older amount. The balances
  are now calculated first, for a super family's statement those of every family on it. When the OpenPMS API cannot calculate them, it makes no statement and says so. Statements sent from the Billing List keep the balances
  of the list. This needs the API of this release ([port note](../port-notes/SP-STMT.md#the-balance-on-a-statements-row)).
- **The e-mail of a statement for part of an account names that statement's amount:** for a limited statement, an invoice or a statement of a single patient, `[StatementBalance]` named the balance of the whole family, while the
  statement attached showed its own total. It names the statement's now (of an invoice, what remains to be paid), and `[StatementInsuranceEst]` the estimate that belongs to it. Statements for the whole family or a super family are as
  before ([port note](../port-notes/SP-STMT.md#the-amount-in-the-e-mail-of-a-statement-for-part-of-an-account)).
- **Changing several statements at once keeps their end dates:** when the statements chosen in the Billing List had the same start date and different end dates, every save, also of a note only, removed all the end dates. When their start dates differed, an end date typed for all of them was not saved. An unsent statement changed that way shows the end date 1/1/0001 when it is opened: correct it before it goes out.

### Card charges, deposits, adjustments and payment plans

([port note](../port-notes/BUGS-LEDGER-2.md))

- **Several adjustments of one day** are always listed in the order in which they were entered: in Edit Procedure, in the choice of an adjustment, and in the reports Adjustments, Broken Appointments and daily Production and Income.
- **Credit Card Manage** selects the card that was just added. It selected the last one of the list, which is another card when the patient has several, so Up, Down or Move To Patient could be used on the wrong one.
- **Edit Adjustment:** Detach stays off, as Attach does, when a payment or a payment plan is on the adjustment. It could be used, and the payment was then on an adjustment without its procedure.
- **The Account and statements list a completed lab fee** whose procedure was deleted or is not completed any more, as a line of its own. Before, the fee was left out: the balance under the lines was lower than the aging, which counted it.
- **Payment, and other windows that list what a family owes,** open when a payment plan's procedure was deleted and an adjustment on it was left. Before, with a dynamic payment plan the window ended in an error, and with any other plan the
  adjustment was taken for the procedure.
- **CC Recurring Charges:** when a charge that nobody is sure about was moved to another clinic, or its card was deleted, after the list was read, the window says that it isn't in your clinics any more and reads the list again. Before, it said only
  that the run could not be done: Not found.
- **A second card charge or a refund no longer replaces the first payment.** When a payment already has an approved card transaction, the new one is saved as a payment of its own, dated today, and the program says so. Before, with
  the card buttons left on for completed payments, $50.00 charged and then refunded became one payment of -$50.00, and the charge was gone from the account.
- The amount in PayConnect's window reads as money: 137.50, not 137.5.
- **A card company's error is no longer taken for a no.** When PayConnect, PaySimple, X-Web or Global Payments answers with an error of its own, with an answer that has no payment in it, or says that the
  transaction is still running, nobody knows whether the card was charged. The program says so, keeps the amount on the payment and asks you to check with the card company first; it looks the
  transaction up at PayConnect and PaySimple by itself. Before, it said "declined" or "not voided", and a second try could charge the card twice. A real decline still reads as one.
- **PayConnect's payment form, closed before it says what happened:** when PayConnect doesn't say clearly whether the card was charged, the payment window treats it as a charge nobody is sure about and asks you to
  check. Before, any error of PayConnect's was taken for "not charged".
- **A card company that approves only a part of the amount:** the program names the approved amount, in the payment window, in Credit Card Transactions and in the alert about a payment page that was closed. Before,
  it was taken for a decline, although that part had been charged.
- **A card saved with Global Payments V2 can be deleted and changed** also where X-Charge or Global Payments V1 is turned on. Before, one of them was asked about a card it doesn't know, and the card stayed.
- **An insurance company's card, charged with PayConnect from the insurance payment:** the window no longer offers to save the card, to authorize only or to sign. A saved one belonged to no patient. Void and Refund
  stay, for a card that was charged by mistake.
- PayConnect's window no longer offers Save Card after a change of the transaction type when the practice turned the saving of cards off.
- **PaySimple gives back the whole payment, and says so first.** A void or return in PaySimple's window always gives back all of the payment, whatever amount you entered. The question before it now says how much that is
  when it is another amount than yours. Before, a return of $50.00 for a payment of $120.00 became one of $120.00 without a word.
- **A void or refund never changes a saved card.** In PaySimple's window it wrote the card or bank account of the payment that was given back onto the saved card that was selected; when they were not the same, the
  next charge on the saved card went to the other one. X-Charge's void did it for a saved card without a token of its own. Open the saved cards of a patient whose PaySimple payment was voided or refunded this way
  and compare the card's number with the payment if you are in doubt.
- **A saved card's new expiration date is saved only when the card processor has taken it.** When Global Payments V1 refused it, Open PMS showed a message and saved the new date all the same, and the next charge on the
  card was refused. Now the card stays as it was, and the message says so. X-Charge's refusal has a message too, and any other change of the card is saved without asking the processor.
- **A void or return in PaySimple's window needs only the Ref Number.** Before, it asked for a card number, an expiration date and a name too, and with a saved bank account selected it could not be made at all.
- **The receipt of a PaySimple payment with a saved card or bank account shows the last four digits of that card or account.** Before, it showed four digits of the number that PaySimple uses for it.
- **A saved card belongs to the clinic whose PaySimple account knows it.** A card that one clinic wrote down and another clinic charged first stayed with the first clinic: deleting it asked the wrong PaySimple account.
  A bank account that is entered on such a card is now saved as a bank account. The same holds for a saved card that is used at one of PayConnect's terminals.
- A saved card or bank account stays usable when PaySimple's answer to a payment leaves out its number. Before, the number 0 was saved for it, and the next charge failed.
- **Global Payments V1's terminal waits up to 190 seconds for the patient,** as PayConnect's does. Before, Open PMS gave up after 100 seconds, while the terminal could still charge the card.
- **Voids, refunds and saved cards without this computer:** where the OpenPMS API offers it, the server itself sends voids and refunds at X-Web, PaySimple and Global Payments, and charges to cards and bank accounts that are saved at PaySimple. The
  computer needs no key of the card company for them. You can stop waiting: the transaction goes on, and Tools, Card Transactions, says what became of it.
- **With several clinics, a card transaction is sent with the right clinic's account.** Global Payments V1's web page charges the card on the account of the payment's clinic, and its refunds and voids, as X-Web's,
  go to the account that made the charge. Before, they went to the account of the patient's clinic: a refund or void of another clinic's charge was refused, or the money went to the wrong clinic's account.
- **A void is recorded** also when the payment it belongs to can't be saved yet, for example because its splits don't add up.
- **A PaySimple payment is recorded as PaySimple's** also when the saved card has a token of another card company.
- **A payment on a deposit keeps its accounting transaction** when someone tries to delete it.
- **Insurance checks on a deposit slip.** With "Insurance payments create auto deposit" on, a deposit slip with one insurance check and patient payments is no longer treated as the check's own deposit: editing the
  check doesn't change the slip's amount, and the check can't be deleted together with the slip. Checks on slips with several payments can be saved again.
- **No stray automatic deposits.** The automatic deposit of an insurance payment is stored only when the payment is; before, answering Cancel to a question left a deposit without a payment, and the next Save made
  a second one. A change of its amount is in the Audit Trail.
- **Apply Sales Tax adds the tax once.** Procedures that have it already are named and left alone.
- **A payment moved to another account in Accounting** is named with the new account in the income account too; it went on showing the old one.
- **The program asks before a card is charged the same amount twice in a day,** for every card company: "This patient already has a card payment of this amount today. Charge again?". Before, only Global
  Payments V2 asked.
- **A whole card number is never stored.** Edit Credit Card keeps only the last four digits of a number typed there, and says so; before, it stored the number and only showed it masked. Payment notes,
  statement e-mails, the Audit Trail and the recurring charges' log never show a whole number either, also for cards saved earlier.
- An adjustment of a discount plan's type on a dynamic payment plan is refused as negative, like every other one that subtracts.
- **Changing the provider of an adjustment** needs the right to change the payment of every split on it, not only of the first; a payment in a locked month doesn't change.
- **Add Multiple Adjustments** asks about Transworld for each kind of adjustment type in the list, and keeps to the global lock date also for amounts of $0.00.
- **Payment plans in locked time.** A payment plan whose date is in the locked time can no longer be saved or deleted by typing a newer date first.
- **Overcharged Payment Plans report.** A procedure on two plans is compared with each plan's own charges, and a procedure whose adjustment was paid too is listed once, so Fix offsets it once.
- **Close Payment Plans** closes a plan that is paid to the cent, and removes the recurring charge of the saved card with it, as closing the plan in its own window does. Before, a card could be charged on for a
  closed plan.
- **Finance, billing and late charges** keep to the global lock date: a run dated in the locked time is refused, and so is the undo of one.
- **The Audit Trail no longer has the text of a repeating charge's note,** only whether there is one.
- **An adjustment of $0.00 on an older day** can be saved by everyone who has Adjustment Edit Zero, not only by users without Adjustment Create.
- **Adjustment types denied to a user group** are denied to a user only when all the user's groups deny them.
- **The Audit Trail names the payment plan and the charge** that was added, changed, set to zero or deleted, with the amounts, one line for each charge. Before, it said only "Deleted.", once for several.
- **Together with the OpenPMS API's next version: a payment plan's charge that you delete on the day it is dated stays deleted.** The API makes the charges of dynamic payment plans, so until it is updated too, the charge is made again as
  before, with the plan's terms of that moment. With both, the amount is still owed and the plan ends one period later; to have the charge back, use Add Charge. The same holds for a charge whose date you change: it is then no longer made
  a second time for the old date.
- **Repeating charges that are quarterly or yearly end with their stop date.** Before, only monthly ones did: a quarterly or yearly charge could be billed once more, up to three months after its stop date. The OpenPMS API runs the repeating
  charges, so this too needs its next version. **What to look at:** quarterly and yearly repeating charges with a stop date, and a procedure of theirs that is dated after it. An administrator finds them with the first query in the
  [port note](../port-notes/BUGS-LEDGER-2.md#afterwards-numbers-87-and-90); nothing is changed by itself.
- **Quarterly repeating charges are charged every three months.** Until now it was every four, so these patients are charged more often: four times a year instead of three. The three months are counted from each patient's last charge. Nothing
  is charged twice, and older months are not made up for: the first run adds at most one charge, for a date up to one month and 20 days back. Example: the last charge was on September 1. A first run on December 28 adds the charge of
  December 1, and the next one is dated March 1. This needs both this release, whose update marks the database (step 2026122520), and the OpenPMS API's next version. **What to do:** before the update, tell the patients who agreed to a charge every four months, or change their amount. An administrator finds
  the quarterly charges with the query in the [port note](../port-notes/BUGS-LEDGER-2.md#afterwards-number-88).
- **Work that was paid ahead is owed again when the money is given back.** Example: a patient pays $80 ahead for a planned crown, the crown is completed, and later the $80 is voided, refunded or deleted. Before, the account still said that
  the crown was paid. Now it is owed again from that day on, and the older month doesn't change. Before you delete or refund, Open PMS says which work it is. The same goes for a prepayment that you lower in Edit Payment later. This is for
  offices whose unearned type for treatment plan prepayments is hidden on the account. **What to look at:** money given back before this release is not put right by itself; the [port note](../port-notes/BUGS-LEDGER-2.md#afterwards-number-89)
  has a query that finds these families.
- **Apply to Recurring Charge works on a payment that was saved before.** Before, checking the box on such a payment didn't tell the recurring charges which card it was for, so the card was charged again for the same month. Now the payment
  counts for the card you choose, and that card isn't charged again. If you clear the box, the card is due again. **What to look at:** payments on which the box was checked later. An administrator finds them with the second query in the
  [port note](../port-notes/BUGS-LEDGER-2.md#afterwards-numbers-87-and-90), which also says how to put them right before the next run.

### Reports

([port note](../port-notes/BUGS-REPORTS.md))

- **Export of Outstanding Insurance Claims, Unfinalized Insurance Payments and Insurance Payment Plans Past Due:** a line break in a cell, such as in a claim's note, no longer breaks the row in the file.
- **Export of the other reports:** a line break or a tab in a cell is a blank in the file. It was left out, so that two words ran together.
- **A search text with an apostrophe works** (can't, O'Test) in Patient Notes, Patients - Raw, Referrals - Raw, Insurance Aging, the laser labels for insurance companies and the EHR patient list. % and _ stand for any text and any
  character, as before.
- **Production and Income, daily,** has the clinics in the order of their numbers, what has no clinic first. Clinic 10 came before clinic 2.
- **Custom Aging,** printed, has the preferred name and the middle initial in the patient's name. It had an empty pair of quotes for everyone: Example, '' Ada. No other list writes empty quotes for a patient of whom it read only some fields.
- **Payment Plans** show the cents of the family balance in the total of a clinic: 12.50, not 12.5.
- **Unearned Income, line items,** in a practice without clinics show the date without a time.
- **Laser Labels** with "All" off and no provider chosen say that one must be chosen. The query failed.
- **The query windows,** readable, leave the relationship empty for a patient without insurance (Confirmations - Raw, Recalls - Raw, Patients - Raw). It said "Self".
- **Production and Income, daily and by provider,** count an adjustment without a provider, and procedures, adjustments and insurance payments whose provider is no longer in the database, as the monthly and the annual report do.
  They were left out, so a day could differ from the same day in the month. Payments of capitation claims count too, and with write-offs by "both" the estimates of amounts entered "by total". The clinic and the provider are those
  of the amount itself, and a patient's payment has the date of its split, as in the month.
- **Production and Income, monthly and annual,** count only what an insurance check pays: a preauthorization that was attached to a check by mistake is left out. The income graph of the dashboard does the same.
- **Production and Income by provider,** with all providers, has the amounts of deleted providers too, after the others. Its total is the same as the day's and the month's.
- **Production and Income, monthly, and Monthly Production Goal** show scheduled production under the clinic of the procedure, where its discount and later its production are. It stood under the clinic of the appointment.
- **Provider Payroll** counts a procedure once when it has two capitation lines. It was counted twice.
- **Provider Payroll and Net Production Detail** count the whole write-off that was entered "by total". Where the claim had a snapshot, only the difference from the snapshot was counted, and the net production was too high.
- **Write-off estimates from claim snapshots:** where one line of a claim has two snapshots, only the first counts, in Production and Income, Provider Payroll and Net Production Detail. The write-off was taken off twice.
- **Capitation Utilization** shows the fee of all units of a procedure, and the co-pay from it. It took the fee of one unit, so the co-pay was too low, or below zero, with more units. The rows are in the order of the days. A user without View Patient SSN sees the subscriber's Social Security number masked (xxxxx1234), on the page, on paper and in the exported file (owner, 2026-12-28). Birth dates in reports stay.
- **Unearned Allocation with providers** lists the procedures of a family once below its providers, all since the family's first prepayment. The last provider in the list decided, so procedures could be missing, or all of them.
- **Payments, with online payments shown separately,** has each payment type once in the table of online payments. A type could be there several times, each with a part of its total.
- **Outstanding Insurance Claims** with the last day left blank shows the claims until today. It showed none. A claim without a tracking status has no date in the column for it. It was 1/1/0001.
- **"All" providers and "All" clinics count everything, in every report** (owner, 2026-12-27; [port note](../port-notes/REPORTS-ALL.md)). What has no provider or no clinic says "Unassigned"; hidden and deleted providers and hidden clinics have their names. Until now "All" was what the
  window's list shows, so the totals of these can be higher: Adjustments, Write-offs, Appointments, Broken Appointments, Hidden Payment Splits, Outstanding Insurance Claims, Payment Plans Overcharged, Procedures Overpaid, Incomplete Procedure Notes, Treatment Finder, Insurance
  Payment Plans Past Due, Referral Analysis, and Procedures where a provider is no longer in the database.
- **"Unassigned" clinic** has old rows too that say -1 for no clinic, in every report and list with a choice of clinics. They were left out there, and a user who is limited to clinics did not see them at all.
- **Reports without a clinic box and Graphic Reports** follow the clinics of a user who is limited to some of them (owner, 2026-12-27): Birthdays, New Patients, Prescriptions, Discount Plans, Insurance Plans, Referred Procedure Tracking, Patient Notes, Patients - Raw, Raw Population
  Data, Patients sharing an e-mail address, Laser Labels, Capitation Utilization, Finance Charges, PPO Write-offs, Receivables Breakdown, Referral Analysis, the Eligibility and Encounter Files, the EHR patient list and export, and every graph. For everybody else nothing changes.
- **Laser Labels, "All Providers",** has every patient, and the **EHR Patient Export** has patients without a primary provider. **Referred Procedure Tracking** opens the referral of the row, also with several on one day.
- **Referral Analysis, "All" providers,** says "All Providers" in the heading. It listed every name.
- **Discount Plans:** a plan whose fee schedule or adjustment type is no longer in the database is shown, with that field empty. It was left out.
- **Provider Payroll, in detail,** has the amounts of a patient who is no longer in the database, as "Patient not found". They counted in the summary only.
- **Net Production Detail has one row for a procedure** (owner, 2026-12-27). One on the claims of two insurances was there twice, each time with the whole fee; now the fee counts once, with the write-off estimates of both claims.
- **Net Production Detail** refuses today among other days whenever its write-offs for today do not come from claim snapshots (Report Setup). It noticed only a period that ended today, not one that goes on after it.
- **Monthly Production Goal:** a provider in one clinic until 12:00 and in another from 12:00 is no conflict. Overlapping schedules of a day count each hour once, whatever their order. A schedule without an operatory counts in each clinic of the provider, but once in the total of the practice. Where one line of a claim has two snapshots, only the first counts.
- **Treatment Finder** shows the annual maximum, the amount used and the amount pending as the Treatment Plan does. With the maximum entered on the category General, "used" was always 0 and too much looked left. A limit for one procedure code or for life was taken for the annual maximum; now such a procedure has a limit of its own.
- **Graphic Reports:** broken appointments by procedure count only completed procedures. A new patient counts once, for the provider and the clinic of the first procedure in the practice. Income leaves out prepayments of a type that is hidden from the account, as Production and Income does. "Previous month" and the other periods of that kind end on their last day, and by week the last week is there on a Sunday too. The figures are read for each user anew.
- **Insurance Aging** no longer takes a payment dated after today off the balance twice, and leaves out estimates of procedures that are not completed. **Custom Aging** asks when no billing type, provider or clinic is selected; it was run for all of them.
- **Reports with a list of providers** ask for one when the user has none to choose from: a user without a provider of their own and without the permission for all providers.
- **Laser labels for a range of insurance companies** include the last company. It was compared with the wrong text and could be left out.
- **Treatment Finder:** the family's amounts used and pending count everybody of the family. Only the patients in the list were counted, so too much looked left, and "Amount remaining over" could list families that had no such amount.
- **Treatment Finder, exported file:** where a plan has no maximum for one person, or none for the family, that maximum and what remains of it are empty. They were 0.00, as if nothing were left.
- **Treatment Finder and Procedures Not Billed:** an end date before the start date is said in the window. Treatment Finder left the end date out, and Procedures Not Billed showed an empty list.
- **Treatment Presentation Statistics, net:** the write-off of a completed capitation procedure is taken off once, not twice.
- **Presented Treatment Production, "All" clinics,** has procedures without a clinic too, and those of a clinic that is no longer in the database, as Treatment Presentation Statistics does. For a user who is limited to clinics, a procedure without a clinic also counts when an earlier version stored it with -1. The total was too low.
- **Presented Treatment Production, "All" users,** has hidden users and treatment plans without a user too, as Treatment Presentation Statistics does. The total was too low. A procedure whose treatment plan is not in the database no longer ends the report with an error.
- **Incomplete Procedure Notes** lists a procedure whose code no longer exists, with its date and a blank code: its note is still missing. It was left out.
- **Incomplete Procedure Notes:** with "Include procedures with no notes", a broken or cancelled appointment whose note has a prompt with a space in its name is listed.
- **Incomplete Procedure Notes, by patient,** marks "No Note" when one of the patient's days has no note. It did so only when none of the days in the list had one.
- **Incomplete Procedure Notes** with "All" clinics lists a procedure whose clinic is no longer in the database. It was left out.
- **Prescriptions:** a prescription whose provider is no longer in the database is shown, with no provider. It was left out.
- **Procedure Codes, by category,** follows the order of the categories in Definitions, as Production by Procedure does. For a user who is limited to clinics, the window offers their clinics.
- **Presented Treatment Production and Treatment Presentation Statistics:** when a procedure is on two treatment plans of the same date, "First" is the plan that was made first and "Last" the one made last, in both reports.

### Time cards and accounting

([port note](../port-notes/BUGS-TIME.md))

- **Manage Time Cards, Export ADP: look at the names of your employees.** With a comma in the name ("Smith, Jr.") and the name in the file (Time Card Setup, "ADP export includes employee name"), the hours behind it were one column too
  far to the right. The name is now written with a blank in its place. The names themselves are not changed.
- **Edit Transaction** opens when the reconcile that an old transaction belongs to no longer exists; the reconcile's date is blank. Before, the window ended in an error.
- **Time cards: check your overtime.** Hours entered by hand with "Overtime Adjustment" were counted a second time by Calc Weekly. Example: 46 hours worked, 5 of them moved to overtime by hand: the program paid 11 hours of overtime and
  35 regular, and now 6 and 40. Overtime entered on the clock event itself was right.
- **Time cards: Rate 2 and Rate 3.** With three or more clock events in a day, Rate 2 of the third and later ones included the others' (2:00 instead of 1:30 in a day with 1:30 after 17:00). A long break in the hours before the Rate 2 time was
  not taken off (2:00 instead of 1:40), and with "Calc Daily button makes adjustments if breaks over 30 minutes." off, long breaks still lowered Rate 2 and Rate 3 although they were paid. On weekends, breaks in two clock events of a day were
  not taken off Rate 3.
- These corrections take effect the next time Calc Daily or Calc Weekly is run for a pay period. Time cards already calculated are not changed: to correct one, run Calc Daily, then Calc Weekly, for its pay period.
- Manage Time Cards and the payroll exports: when a pay period ends on the day the work week starts (Monday to Sunday, with weeks from Sunday), its last day is no longer counted in the week before when hours are split by rate.
- **Look at your time card rules** (Time Card Setup): editing a rule of a hidden employee, or of one of another clinic, turned it into a rule for All Employees, and so did Database Maintenance for a rule of a deleted employee. Both are corrected,
  but the program cannot tell such a rule from one you meant: check that each rule for All Employees is right for everyone, above all "Overtime Exempt" and weekend Rate 3.
- Edit Clock Event: an old clock event whose employee is gone can be changed or deleted without an error, and the change has its line in the Audit Trail.
- Edit Time Adjustment: an old adjustment without a date keeps none when something else of it is changed; it was given one minute past midnight of the year 1.
- Edit Clock Event: a clock event that is overtime as a whole can be saved, and more overtime than the time clocked is refused. Rate 2 or Rate 3 hours that cannot be read are refused, and so are hours like 8:75. Adding a note no longer cuts the
  seconds off hours entered by hand.
- Pay periods: one that lies inside another is refused as overlapping, and one with a clock event on its last day cannot be deleted with Delete Selected.
- Printed time cards show the week of January 1 as one week.
- Clocking in at another place (home or office) after a break works also when the time card was corrected to a clock-out during the break; it ended the break with an error, and the employee was not clocked in.
- Edit Clock Event: with hours at Rate 2 typed, an emptied Rate 3 box is stored as 0, and the other way round; the automatic hours of the other rate were added.
- Edit Clock Event: a clock event that is made a break loses the adjustment, overtime, Rate 2 and Rate 3 typed for it. They stayed hidden in the break and came back when it was made a clock event again.
- Calc Weekly that stops with an error no longer takes the period's automatic overtime away.
- **Look at who may set up decision support** (EHR, Decision Support, Setup): the headings `Show i` and `Edit CDS` were exchanged, so a user who was to see the info button may have the right to change the triggers. The
  headings are right now; the marks are as they were stored.
- **Dental school: evaluations of a deleted course are back.** A course could be deleted while evaluation forms and evaluations had it, and they were in no list any more. They show with "(deleted course)", and such a course can
  no longer be deleted.
- A new prescription, encounter, laboratory or radiology order and assessment of tobacco use can no longer be saved with an empty date, which was stored as the year 1. One stored that way before shows an empty date and can still
  be corrected.
- Setup, Chart, EHR: Internal OID Registry needs the Setup permission, as the other buttons that change something there.
- EHR: the explanation of a measure (drug interaction checks, security risk analysis and three more) that was saved unchanged is no longer in the Audit Trail as a changed date.
- EHR: deleting a counted event (a summary, reminder, electronic copy, education or reconciliation) from a list leaves a line in the Audit Trail, as from its own window.
- EHR: a new educational resource must be about a problem, a medication, a smoking status or a lab result, as one that is changed.
- Dental school: in Requirements Needed, changing or deleting a requirement added a moment ago no longer takes another new one. Detaching the patient of a student's requirement detaches the appointment too. A grading
  scale that an evaluation uses can no longer be changed when that evaluation has no rows.
- **Database Maintenance, `SummaryOfCaresWithoutReferralsAttached`:** one referral without a date no longer stops the check with an error. That referral is left out and the others are repaired.
- **Database Maintenance, `TransactionsNotBalanced`** (new): lists the accounting transactions whose debits and credits differ, or that have fewer than two entries, as a save that stopped half-way leaves them. It changes nothing; correct them by hand.
- **Database Maintenance, `PayPlanLinkWithInvalidPayPlanNum`** (new): finds procedures and adjustments that are still on a payment plan that no longer exists. They couldn't be deleted or put on another plan.
  Fix takes them off it; no balance changes.
- Database Maintenance: `ProcedurelogMultipleClaimProcForInsSub` also finds a procedure when one of its claim procedures names another patient, and `ClaimProcAttachedToPatientPaymentPlans` says "patient payment plans", which it looks at, not "insurance payment plans". `TransactionsWithFutureDates` says nothing when it finds nothing, as the other checks.
- Database Maintenance: the whole text above the checks is seen; its last line, about the Explain button, was cut, and at 150% the second line beside None.
- Database Maintenance: the check of clinic numbers below zero looks at clock events, time adjustments, adjustments, payments, payment splits and payment plan charges too.
- Database Maintenance: a date of zeros in an e-mail message is now repaired by the OpenPMS API, which keeps the messages. When its version cannot do that yet, the log says so. What the API refuses or leaves as it is is no longer
  counted as fixed.
- The progress window of a task that can't be stopped could stay open for good when somebody had clicked its X. It closes now when the task is done.
- Accounting: a transaction needs at least two entries. A transaction with any entry on a locked reconcile cannot be deleted, and a payment linked to one cannot be moved to another account. A payment changed to 0.00 and back keeps its debit and
  its credit in their own entries.
- Accounting: a transaction or reconcile needs a date; without one it was stored on 1/1/0001, where no journal shows it. An entry without an amount, or with a debit and a credit, is no longer saved among others.
- Edit Transaction opens when the deposit or the payment it was made from no longer exists. The box is empty, and Detach removes it. It ended in an error.
- Edit Entry opens when the entry's reconcile no longer exists. In Edit Transaction, Open says when the invoice was deleted. Both ended in an error.
- The journal of an account and Edit Reconcile list the entries of one day in the order they were entered. The order, and with it the balance beside each, could change from one opening to the next.
- The receivables graph computes the running month each time. Months that were stored too early by an earlier version are corrected once you use "refresh your AR reports" on that graph.

### Time cards and accounting: who may change what

([port note](../port-notes/ANS-TIME.md))

- **Time cards: every change is in the Audit Trail**, with the old and new times and hours, whose card it is (by employee number) and who changed it. Clear Manual Adjusts leaves a line with what it cleared. That a note changed is logged, not what
  it says.
- **Accounting lock date:** a deposit or payment that would make, change or delete an accounting transaction on or before the lock date is refused with "Locked by Administrator.". Give it a later date, or have an administrator move the lock date.
  Deposits and payments that make no accounting transaction are not affected.
- **Permissions staff now need** (Setup, Users and Security, Security):
  - **Accounting Edit Entry**, for whoever adds, changes, locks, unlocks or deletes a reconcile, adds, changes or deletes an account in the chart of accounts, or uses Accounting's Setup menu (also QuickBooks). QuickBooks Online asks it at Connect and Disconnect too, also when opened from Program Links. Accounting alone was enough before; it
    still opens all of it to read. The date limit of Accounting Edit Entry and the lock date do not matter for these.
  - **Edit All Time Cards**, to change the note of another employee's pay period. One's own note can be changed when one's own time card can be.
- **Reconciles: the Audit Trail shows who locked one or took its lock off, and when**, with the reconcile's date and account. The line is made when Save stores the change.

### Reports: write-offs, payment plans, the ledger and lists

([port note](../port-notes/BUGS-REPORTS-3.md))

- **Write-offs, by claim date:** a patient has one row for each day, provider and clinic, and an estimate made exactly at midnight counts in one period only. A change of the write-off stands on the day of its payment.
- **Write-offs and PPO Write-offs, by claim date:** where one line of a claim has two snapshots, only the first counts. The write-off was counted twice.
- **Reports name everything a row stands for:** the carriers in Write-offs, the providers in PPO Write-offs and Payment Plans, and in Claims Not Sent the code of each procedure, once. Several names can be cut where their column ends; turn on "Wrap Text" in the report's window to see all of them. They showed any one of them, or a code twice. Unfinalized
  Insurance Payments says "(one of 3 patients)" where a payment is for several.
- **PPO Write-offs** has claims without a provider in the list of claims too, as by carrier. Its date is the claim's first one in the period.
- **Payment Plans:** a clinic's total of the family balance is the sum of its rows. The insurance estimates were taken off the rows only. The clinic shown is that of the plan's first charge.
- **Insurance Payment Plans Past Due** says so when no plan is past due, or none in the user's clinics. When there were other open plans it showed an empty list.
- **Insurance Payment Plans Past Due** counts payments of capitation claims. A plan that was paid could be listed.
- **Balance Sheet:** the result of earlier years is there also when the retained earnings account has no entry of its own. It was left out, and the sheet did not balance.
- **General Ledger:** the opening balance has the date of the day before the first day, not December 31 of the year before. Two accounts of the same name are listed apart, the second as "Checking (2)".
- **Active Patients, "All" billing types,** has patients of hidden billing types too.
- **New Patients** lists a patient once who has two "referred from" entries of the same order.
- **Birthdays and birthday labels:** a patient born on February 29 is listed on February 28 in a year without that day. They were in no list.
- **Adjustments** has no comma before the middle initial.
- **Patients - Raw and Referrals - Raw, several values with "<>":** the report leaves out all of them. It left out none. One of several values can be deleted from the list of conditions, also when it is not the last.
- **Patients - Raw:** several conditions on the first or last visit all count, not only the last one added, and a deleted one no longer does. A recall's status together with a condition on a visit gives a row for each recall, as without that condition; the same for referrals.
- **Patients - Raw:** a patient without a birth date meets no condition on the birth date or birthday. "Month of January" listed all of them. A procedure without a date is not a first or last visit.
  A birth date before 1880 counts as none, in the condition on the age too.
- **EHR Patient List, medications:** one that came by an electronic prescription and is not in your list of medications is found by its description. It was never found.
- **EHR Patient List, a range of dates:** the first and the last day belong to it, for medications, problems, allergies and lab results. For lab results only the years were compared, and those of the last year were left out. What has no date is in no
  range, and a patient without a birth date has no age: they were taken for about 2,000 years old.
- **The Recall List's report** shows an interval of one year as 12 months, not 256, and works in other languages than English.

### Supplies

([port note](../port-notes/MA-ROUTE-ACCT.md#a-suppliers-website-password))

- **A supplier's website password is hidden.** Edit Supplier shows dots; **Show** beside the box shows it, for users with the permission Supplier Edit (the one that opens the list), and each look is in the Audit Trail. The list of suppliers no longer shows passwords. Passwords
  stay as they are; nothing has to be entered again.
- **Stock counts:** when posting a count was interrupted at one certain moment, the number on hand could stay the old one although the count was posted. Resuming the count now sets it. A number that is wrong from before is corrected by the
  supply's next movement or by **Repair Stock from Ledger** (Supply Inventory, Inventory).
- **Alerts of the OpenPMS API name a supply by its description**, not by a number. When a change of supplies stopped half way and nothing finished it, an alert says which supplies to count or what to enter; **Open** goes to Supply Inventory on the supply.
- The Dispensary window of dental schools, which no menu opens at present, lists what was dispensed to the student who is clicked. It went by the number typed in the box above.
- **Supply Orders:** an order that is not placed yet is printed as "pending". A date far in the future was printed.
- Supply Orders: when somebody else deleted the item, its supply or the supplier meanwhile, the window says so, and the order can be printed. It ended in an error.
- Supplies: when no supplier is chosen, the list is empty. It ended in an error.
- **Manage Time Cards, Print All and Print Selected:** a time card with more rows than a page holds goes on to another page. The rows after the first page were left out.

### Chart and clinical

([port note](../port-notes/BUGS-CHART.md))

- **Chart, Progress Notes:** on a screen at 125% or more, a description or note could lose its last line. Every line is shown now.
- **Chart, Progress Notes, with a zoom other than 100%:** after printing, or after the zoom was changed, descriptions and notes could lose lines, or have empty space below them, until the list was filled again. The printout has the
  same pages at every zoom.
- **Database Maintenance, Notes White Space and Spec Char** no longer change signed procedure notes and commlogs, which made their signatures show as invalid. The log names the signed ones that were left as they are. Signatures
  an earlier run has broken are not repaired; an administrator can list them ([how](../port-notes/BUGS-SIGNED-NOTES.md#signatures-already-broken)).
- Database Maintenance: zero dates are now repaired everywhere. In commlogs, payments, prescriptions and a dozen other places they came back after each Fix. A signed entry keeps its date and is named in the log.
- Database Maintenance, Spec Char: symbols such as ☀ are now removed from appointment and address notes, instead of being found again with every check.
- Deleting a referral letter from the Chart's progress notes needs Sheet Delete, and respects the lock date, as in the letter's own window.
- The Delete key in the Chart's progress notes no longer deletes other sheets and prescription monitoring entries, which the menu never offered to delete.
- Allergies: editing an allergy whose definition was hidden no longer changes it to another allergy.
- Reconcile Medications no longer stops medications that stay in the list, opens for patients with medications from eRx, and a medication it stops is no longer active the same day.
- Perio Chart: readings are also saved every minute while charting (Perio Setup, Save readings every; 0 is off). If another user changed the exam meanwhile, they are saved as a new exam,
  and a line beside the exam list says so.
- Perio Chart: when another user changed the exam meanwhile, the new exam has all readings, flags and skipped teeth, not only the last ones.
- Perio Chart: the note and the skipped teeth of an exam you may not edit are read only, and an exam keeps a provider who was hidden.
- Perio Chart: closing the window after the last exam was deleted no longer tries to save that exam's note, which through the OpenPMS API ended with "Not found".
- Perio Chart: "skip" by voice on an older exam keeps that exam's skipped teeth.
- Lab import: a newer result replaces the older one, and an older one is refused; it was the other way round.
- Lab Orders: saving an order can no longer replace another one that has the same number. A new order gets the next free number, also when two computers save at the same moment; a typed number that another order has is
  refused, and a message says which order has it.
- Lab Orders: a new result, imported or typed, no longer gets the notes of other lab orders, which could be another patient's. Results stored before may have such notes: compare a note that does not fit with the
  laboratory's report. (How many there may be: [port note](../port-notes/BUGS-CHART.md#notes-of-other-orders-on-a-lab-result-91).)
- Lab Orders: a result that is a number is stored with up to eight decimal places. Before, it was rounded to two when it was typed or imported: 0.004 was stored as 0.00. Results stored before stay as they are: compare a small
  number that matters with the laboratory's report. The EHR patient list compares with the same places.
- Summary of care: a laboratory result that is a very small or very large number is written out, 0.00001 and not 1E-05.
- Lab Orders: Delete in the window of a new order stores nothing; it left an empty order in the chart and counted it as ordered.
- Lab Orders, Import: when a provider imports, the imported order is marked as entered by the provider, not another one of the list.
- Lab import: a message with the number of an order in another patient's chart moves that order to the patient you chose, as before. Now a message says from whose chart it was taken and how many of its images stayed there (look at
  them, and move them in Images or detach them), and the Audit Trail of both patients has a line.
- Chart: a patient with an old procedure whose code is gone opens when the patient information shows Broken Appts. The module stopped with "Missing codenum".
- Medical and EHR, Tobacco Use: the note of a medication to stop smoking stands under Documentation. It stood under Declined, as if the patient had declined the medication.
- Medical and EHR, Tobacco Use: Save keeps a smoking status that is not one of the box's eight, and the box shows it, by its code when the list of codes was not imported. Save wrote "2" over it or cleared it, and wrote "2" for
  every patient without the EHR features. The next Save of Medical takes such a "2" away.
- A medication that is made for an intervention, or while a list of medications is reconciled, is in the other computers' lists at once. Medical no longer reads the whole list of medications each time that it is resized.
- Interventions, Encounters, a rule for clinical decisions and the alerts of a prescription ask the database once for the names of their codes, not once for each row. Medical asks once what the user may see of the rules, not twice for
  each medication, problem and allergy.
- Dictation: the group note of a visit is found by five questions to the database, however much was charted that day; it was several for each procedure.
- Rules for clinical decisions (EHR triggers): "at least" and "at most" for the age, height, weight and BMI are met by more than the exact number; a rule that needs all its conditions can have two on the age or on a vital sign, and
  asks for its problems too; a lab result is found by its second code, and only by a code that the rule names; a lab code that was not imported no longer ends in an error. What is being added counts for a rule that needs several
  things. An age that is not known, and a vital sign that was not taken, meet nothing. The message says what met the rule, also for an allergy, a lab result, a vital sign and a medication without an RxNorm name.
- Medical Labs: the one-time reading of old messages keeps the labs whose message cannot be read; it deleted them.
- Medical Labs: a lab without results can be deleted; it ended with an error.
- Medical Labs: a lab or a result that came without a status is shown without one. It showed as Corrected, and choosing another ordering provider stored that.
- Medical Labs with clinics: a clinic's account number at the laboratory can have letters. One with a letter gave an error in place of the list, and one that begins with 0 also showed the labs of the same number without the 0.
- Medical Labs: a lab whose specimen number has a comma opens.
- **Medical lab messages** ([port note](../port-notes/BUGS-MEDLAB.md), with lists an administrator can make of labs to look at):
  - A note of an order that has no result yet stays with that order; it could be added to a result of the order before it. Its PDF is kept; it was left out. Notes after the order or a specimen, and specimens before the results, are kept too.
  - When two patients have the same name and birth date, neither gets the lab: it waits in Medical Labs without a patient, for you to attach. The first of the two got it.
  - **An alert when a lab has another name or birth date:** a lab still goes into the chart with the patient number in it. When the name or birth date in it is not the patient's, everybody who may open the Chart gets one alert, which opens the lab;
    there you see the name the laboratory sent, and the birth date with the permission View Patient Birthdate. An alert from the OpenPMS API opens the lab the same way. Nicknames kept as the preferred name, middle initials, hyphens and accents raise none. You are told also when the reading was interrupted and the message is read again.
  - A lab for a chart that was merged into another goes to the patient it was merged into; it went into the archived chart. One for a deleted chart, or for charts merged into each other in a circle, waits in Medical Labs.
  - An order that comes without a status is Final, no longer Corrected. The ordering provider's first name no longer replaces the last name.
  - A message without results is read; it ended with an error. A date that does not exist is left blank, and Medical Labs always lists an order without a reported date.
  - A message that is built wrong is refused before anything is stored; it could leave part of its orders, or lose some without a word.
  - A file in a message that is not a PDF is no longer stored as a PDF that does not open; it stays in the message's own file. With images kept in the database, where messages are not kept, it is stored as it came, and the Audit Trail names it.
  - A second test ordered under the same order is an order of its own; it replaced the first one's name and took its results.
  - A patient and their clones count as one: a lab without a number goes to the original.
  - A result two laboratories worked on opens and shows both, and an order whose first result is empty keeps its heading.
  - With images in cloud storage, attaching a lab to a patient moves its own PDF only. It moved the PDFs of all labs without a patient, or all images of the patient it came from.
- Medical Labs: the one-time reading of old messages no longer stops half way at a message that is built wrong, and deletes the old PDFs it replaces. A PDF another document uses stays, also when you delete a lab. When the image folder cannot be reached
  it says so and is done the next time; it counted as done.
- Medical Lab Edit: Gender and Fasting are wide enough for their words, also in Spanish and French, and are shown in the program's language. "Female" showed as "Fema".
- **HL7 messages** ([port note](../port-notes/BUGS-MEDLAB.md)), for a practice that builds the HL7 service:
  - A message with the number of a chart that was merged into another changes the patient it was merged into, not the archived chart.
  - A message with the number of a deleted chart, or whose patient or guarantor could be two patients of one name and birth date, is refused before anything is changed, and HL7 Messages (Setup, HL7) says why. It changed the deleted chart, or the first of
    the two.
  - A birth date that is missing or does not exist no longer clears the one in the chart, and no longer stops the message half way.
- E-mail: a summary of care whose patient could be two of one name and birth date comes in without a patient, for you to attach. The first of the two got it.
- EHR: the measure of lab images in a patient's list counts the lab orders of the last year, as Measure Calc does. It counted every order the patient ever had, so an old one without its image kept the measure
  red.
- EHR, Measure Calc: a lab or radiology order of the last day of the period counts also when it was saved with a time.
- EHR, Measure Calc, Stage 2 and Modified Stage 2: the counts of lab and radiology orders shown for the exclusions are right. They were always 0 (radiology orders entered as procedures were counted), as in Open
  Dental, which looked as if a provider with 100 orders or more could claim the exclusion.
- Problem list: deleting a problem needs the permission, and a code picked and then cancelled is not saved.
- Screenings: Delete in a new screening no longer deletes the one before, and the next child no longer gets the birth date, age or grade of the one before.
- Evaluations: a typed overall grade number is saved, and a cancelled new evaluation is not left in the list.
- **Prescriptions that were not printed are not marked as printed:** when Print in the list of prescriptions stops because one lacks information, or because the layout for several has no room for one, they stay as they were, in the Audit
  Trail too. Before, they were marked as printed, and nothing had come out.
- Prescriptions: saving after printing the patient instructions no longer logs a change from an empty prescription.
- Amendments: the request and answer dates filled in by themselves are saved.
- Orthodontic chart: a user who takes the chart while it is being saved gets the saved chart.
- Orthodontic chart: with only Ortho Chart Edit (same user, signed), a row another person signed can no longer be changed through another row of the same day, or after Change User. A signature made on a
  Topaz pad is recognised as one again.
- Orthodontic chart, Hardware: a prescription for a wire or an elastic without teeth no longer charts hardware on no tooth.
- Reconcile Medications: a medication that comes without an RxNorm code is found by its name, or added; it was charted as another medication. Check the medications of patients whose lists were reconciled with such
  a medication.
- Reconcile Allergies: an allergy that a received summary names without an RxNorm code goes on the medication of that name, or without a medication when it has no name either; it went on the first medication of your list
  that has no code. Check the allergies of patients whose lists were reconciled with a received summary. (How many definitions there may be: [port note](../port-notes/BUGS-CHART.md#allergies-of-a-received-summary-94).)
- Reconcile Allergies: a food, an allergy without a code or one without a reaction no longer stops the list or takes the reaction of the next one, one with two reactions is listed twice, and what the summary says the patient
  does not have is left out.
- Reconcile Medications: two medications of a received summary without a code are both listed; the second was left out.
- Reconcile Allergies: an allergy whose status the received summary does not say, or says in a way the program does not know, is listed as active. It was left out without a word. Look again at summaries you
  received, for allergies that are not in the patient's chart.
- Reconcile Medications and Problems: what a received summary names without a code the program knows is listed by its name; it was left out without a word. A message says how many entries have neither a code nor a name.
- Reconcile Medications, Allergies and Problems: what comes without a code is proposed too, unless the patient has it by that name; it was left out when the patient had any other one without a code.
- Prescription alerts: an allergy or problem that comes in by Reconcile, by a checkbox of an eForm or by converting an "Other" entry goes on the definition your list has by that name, so that its alerts appear when you
  prescribe. It got a second definition of the same name, without the alerts. Check the lists of allergies and problems for two of one name, and merge them.
- Reconcile Problems: a problem that comes without a code is found by its name, or added; it was charted as another problem. Check the problems of patients whose lists were reconciled with such a problem.
- Importing an eForm works for a patient who has an allergy that is hidden in the list.
- A new eForm opens also for a patient who has an allergy or a problem whose name was deleted from the list. It is not on the form, because it has no name: give it one in the patient's Medical window.
- A referral letter with the list of completed procedures names the provider who did each one. Before, the column was empty, or named somebody else: look at the referral letters you sent with that list.
- Treatment Plan: a consent form or a lab slip for chosen procedures lists only those. Before, it also listed the patient's other planned procedures with the same code, such as the crown on 14 when you chose the one on 3, and
  left the dates of the last exam, cleaning and X-rays blank. Look at consent forms made from chosen procedures for patients with more than one of the same kind planned.
- A new eForm in the patient's language fills in the patient's name and other details inside translated texts. Before, the patient saw the word in square brackets, such as [nameF].
- Exam Sheets, Add: choose one exam sheet at a time. Before, you could choose several, but only the last one opened and the others were lost.
- A letter that quotes a list box of an exam sheet no longer stops with an error when nobody selected anything in that box.
- **Importing a medical history sheet:** a Yes to an allergy or problem that is hidden in your list, spelled in another case, or renamed or removed since the sheet was made, is stored in the patient's chart. Nothing was
  stored before, though the window and the Audit Trail said it was. Compare the check boxes of your medical history sheets with your lists of allergies and problems; where one did not match, ask those patients again.
- An allergy typed into an eForm goes on the allergy of that name also when it is hidden in your list, so that its prescription alerts appear.
- Orthodontic chart, Hardware: when a prescription has a tooth number that is not valid, a message says which prescription and which tooth; the message was empty.
- Prescriptions: one made from a template is in the patient's medications also when you print it, or its patient instructions, and then press Cancel.
- eRx Setup: a clinic registered with DoseSpot keeps its new clinic ID and key when its window is closed with Cancel. Saving eRx Setup put the empty ones back.
- DoseSpot: a prescription deleted there no longer comes back in the patient's medications.
- DoseSpot: a prescription that was discontinued, completed or cancelled there ends in the patient's medications too. Before, it stayed active when your medications have no default number of days. A medication the patient reported no longer ends
  because a prescription there has the same number.
- NewCrop: a prescription that comes without a prescriber is shown under ERX UNKNOWN, no longer under a provider who did not write it. Check older prescriptions of providers without an NPI.
- Importing an eForm: an allergy, problem or medication the patient already has stays as it is, also when it is typed in capitals or twice.
- **Importing an eForm stopped the wrong medication.** When a patient has two or more medications that came from electronic prescriptions or an earlier eForm, and left one out on the form, another one was stopped, though the
  form named it, and the one left out stayed active. Now the one left out is stopped. **Check the medications of patients whose eForms with a medication list you imported**: compare the form with the chart, and tick
  Show Discontinued Medications in the Medical window to see what was stopped. How many there may be: [port note](../port-notes/BUGS-CHART.md#what-the-import-of-a-form-stopped-106-to-115).
- **Importing an eForm no longer stops problems that have a comma in their name,** such as "Diabetes, type 2". The form's box for other problems cannot show them, and every import set them inactive. Check the problem lists of
  patients whose eForms you imported.
- Importing a form: a No to a medication, allergy or problem that is in the chart twice stops both. Where the form can't say which one it means (one name with two strengths, or several "Other" entries), nothing is
  stopped by itself: the import window lists them without a tick, and you choose.
- Importing an eForm: the strengths of two medications of one name each go to their own, and a second strength typed for one medication is kept. A medication list that is set not to import column 1, or that nobody filled in, no
  longer stops medications.
- Importing an eForm: you can click the tick of an allergy, medication or problem away, or set it, and a Yes or No you choose by double-click is what is done. A medication that is only spelled differently is listed twice, once
  to be marked inactive and once to be added: look at both before you import.
- Importing a medical history sheet: an old inactive allergy or problem no longer hides the active one, on the sheet and in the import, and the Yes and No boxes of the medications are read correctly wherever they stand on the
  sheet. Check your sheet if its Yes boxes are not each followed by the No box of the same medication: there, a Yes could stop a medication and a No could be missed.
- **Importing a form points out names that look almost alike,** such as "Ibuprofin" when the patient has Ibuprofen, so that nothing is entered twice. The hint stands in the row, below what the row does; it changes nothing. Different
  medicines can look alike too (hydroxyzine and hydralazine): read the names. A name that contains the other one is pointed out too (Penicillin and Penicillin V Potassium), and so is what the patient has as inactive: the hint then
  says so. The Reconcile windows for medications, allergies and problems show the same hints for what comes in with a summary of care. When an eForm is imported by itself, the hint is in the message after you save the form, and in the Audit Trail.
- **Importing an eForm stops by itself only what the form had shown the patient.** When the medication list began empty ("Pre-fill Col 1" of the list is off), the patient's medications that are not on the form are
  listed without a tick: tick the ones that the patient no longer takes. The same goes for a medication, allergy or problem that came into the chart, or was changed there, after the form was filled, and for forms that were not filled
  in the program: what they had shown is not known. A No and a None of the patient are ticked as before. When such an eForm is imported by itself, the message after you save it, and the Audit Trail, name the medications that
  are not on it; it never stopped medications, and still does not.
- **An allergy that the patient erases on an eForm is pointed out.** It stayed active and nothing said so. The import window lists it as "(removed)", without a tick: tick it if the patient no longer has it. When an eForm is imported by
  itself, the message after you save it, and the Audit Trail, name the allergies and problems that the patient erased; they stay active until you stop them.
- **A problem that the patient erases on an eForm is no longer ticked to be marked inactive.** As with allergies, it is listed as "(removed)" and you decide.
- **When an eForm is imported by itself, you are told which medications the patient took off the list.** The message after you save it, and the Audit Trail, name them; they stay active until you stop them.
- Importing a medical history sheet: a medication the patient typed, and that you pick from the list, is no longer added a second time when the patient has it already.
- After you import an eForm, the Audit Trail names each allergy, medication and problem that was added. It said only that something was.
- **An eForm whose medication list is stored as plain text opens and can be imported.** Older copies of forms that were filled outside Open PMS can have one; opening or importing such a form closed the program. The text is
  one entry to add, and nothing is set inactive by it: look at the text and correct the medications by hand where needed.
- An eForm that was signed outside Open PMS no longer shows "Invalid Signature" because of its medication list.
- **An eForm that says both None and an allergy or problem stops nothing.** A form can say both, for example one that was filled outside Open PMS. The import believed None and set all of the patient's allergies or problems inactive.
  Now the allergy or problem counts, and the import window says in red "(the form says both: ask the patient)"; when the form is imported by itself, the message after you save it and the Audit Trail say it. **Check the allergies and
  problems of patients whose eForms said both.**
- eForms: a required box for other allergies or problems is no longer asked for when the patient ticked None. Such a form could not be saved.
- eForms: an allergy or problem that the patient types beside its own empty check box, in another spelling, is no longer set inactive by the box.
- Importing a form: an allergy or problem whose entry in the list was hidden and made anew under the same name is no longer added to the patient a second time, and a No to it stops the one the patient has.
- Reconcile Problems shows the text of a problem that was entered as Other, "Other - Vertigo", so that several of them can be told apart.
- Reconcile Medications, Allergies and Problems: one of several "Other" entries, or one of two entries of a medication, that you take off the list is stopped, and can be put back; it stayed active while another one was on the
  list.
- Importing a form: looking at it no longer adds allergies and problems to the lists, and a medication answered with No is no longer active the same day.
- A result in a message of a laboratory that does not name the laboratory's physician is no longer left out, and a message that leaves out the laboratory or the name of a unit is read.
- A rule of the Clinical Decision Support opens, and can be made for a problem, also when the practice did not import the list of the problem's ICD-9, ICD-10 or SNOMED codes, and it is met by that problem: before, an error
  closed the program when such a rule was made or opened, or when the patient was given the problem, and a rule with several conditions gave no alert.
- The Medical window, a patient's medication and an entry of the medication list open again when a medication, or its generic, is no longer in the list: it is shown as "(medication deleted)". The reminder rules and a patient's
  reminders are shown when what they are about was deleted.
- A patient's vaccines open again when one of them, or its manufacturer, is no longer in the list of vaccines: it is shown as "(vaccine deleted)" until another one is chosen. The summary of care is made with such a vaccine and
  with one that was not given, and the message to a vaccine registry says which vaccine to correct.
- The summary of care no longer says "Completed" of a vaccine that was refused, not given or given in part: it says so, with the reason of a refusal, and a refused vaccine no longer counts as given.
- **The summary of care has every allergy, problem and medication of the chart,** also what has no code: it goes in by its name. The clinical summary, the electronic copy, the patient export and the HIE export are the same
  document. **Missing before, without a word:** allergies whose type was not one of the three for drugs or whose medication has no RxNorm code, so that a patient with a latex allergy could go out with "None"; problems of another type
  than Problem, such as Diagnosis; smoking assessments and encounters in another code system; laboratory results without a code. **Send the summary of care again** when another office relies on one you sent.
- The part of the summary of care that other programs read gives each problem its own status (each had that of the last one), a stopped medication as stopped, no end to what still goes on, a laboratory result its value also when
  it is text, and the laboratory's own abnormal flag ("normal" stood with every result).
- The summary of care says "None recorded" for allergies, medications and problems when the chart has none, since it cannot tell "none" from "never asked". Record "No known allergies" as an allergy to say so. A section
  you leave out says "Not included in this document"; it said "None".
- A summary of care is made when an allergy, medication, problem, vaccine, procedure code or provider in it is no longer in its list; the warnings name it, and what could not go in.
- Allergy types have their own SNOMED codes: a food allergy, a food intolerance, and an allergy and an adverse reaction to a substance had each other's, in what is sent and in what is received. What you chose at an allergy
  stays as it is.
- Reconcile Medications: a medication that a received summary has twice, stopped once and taken again, comes in as taken; only the stopped one was shown.
- Reconcile Medications: a medication that the sender marks as completed, without an end date, says so at its row. It is still listed as taken, because some programs mean the prescription by it: ask the patient.
- Reconcile Allergies: an allergy of a received summary that does not say when it began has no date; the day its entry was written stood there.
- Reconcile Allergies: an allergy that comes with a UNII code is found by it, also when your list has it under another name; the row then shows both names. Look whether they are the same substance before you save.
- The summary of care has height and weight with their decimals; 65.5 inches went out as 66. It no longer calls every encounter an outpatient visit with the code 99212, which the chart does not say.
- The functional status in the summary of care shows a problem's ICD code when it has no SNOMED CT code. It showed the name alone.
- The summary of care warns when no OID is set up for patients, because the receiver then cannot recognize the patient by the patient number: Setup, Chart, EHR, Internal OID Registry. HL7 messages use the same OID, so ask who receives
  yours before you change one.
- The message to a vaccine registry of a refused vaccine no longer asks for a lot number, and a vaccine that was refused or not given has no amount, lot or route in it. The refusal reason "Other" asks for the reason in the note.
- Importing medications no longer skips one whose name, generic and code belong to different medications in the list.
- Screening groups: the patients are listed, and screened one after the other, in the order in which they were added. Before, a new patient could stand in the place of one who was taken off a list.
- **The perio chart attached to a claim marks the implants of the claim's patient.** With another patient in the main window (a claim opened from a report, a list or a payment, or of another family member) the "i" beside the
  tooth numbers was that patient's; the readings were right. Look at pictures attached that way to claims that are not sent yet ([port note](../port-notes/READS-CHART.md#63-the-programs-own-bugs)).
- Perio Chart: the printed chart of a patient without a birth date no longer says "DOB: 1/1/0001".
- Chart, progress notes: eForms and questionnaires stand with the sheets, at the end of their day. They stood above everything else of it.
- Chart, progress notes: a lab case whose laboratory is gone is shown, with "(laboratory not found)", and a Canadian lab fee whose procedure was deleted, with "(procedure not found)". Both were left out without a word.
- Chart, progress notes: the search finds a clinic by its name.
- Chart, progress notes: the column "Signed" is as wide as it needs to be on a screen at 125% or 150%. It was scaled twice.
- Chart, progress notes: the box "Sheets" also hides eForms and questionnaires; and rows of the same moment keep their places at each refresh.
- Chart, patient information: "Broken Appts" counts the broken appointments that are not deleted, whatever the chart view shows. It said 0 for a view without completed procedures, and counted deleted ones in audit mode.
- Chart: the first patient after the start is shown as the first chart view says. A view in audit mode was without deleted procedures and earlier notes until something was refreshed.
- Group Note: the signature of a note with one procedure attached twice always shows as valid. The database chose the order that it was checked in, so it could be called invalid.
- Chart, planned appointments: what a planned appointment became is always looked up for the patient shown. After another patient's notes were read, the row could say that nothing was scheduled.
- Chart, planned appointments: one whose appointment was broken, is unscheduled or completed has that color, whatever its date.
- Chart, patient information: "(pending)" stands at the insurance that is pending; with a medical plan in the first place it was said of the wrong one. A super family whose head cannot be found no longer stops the Chart.
- Chart and Family: View DOB and View SS# are in the right-click menu once; they were added again each time the patient was shown.
- Treatment Plan: the columns Declined and Chose show for every patient with a declined plan, and Sign refuses such a plan. Only the first patient shown since the program was started had them.
- Treatment Plan: the note of a plan no longer stays on the screen when no patient is selected any more.
- Treatment Plan: a plan with a procedure whose priority is no longer in the definitions, as old data can have, opens; that procedure stands with those without a priority. The module failed for such a patient.
- Chart, Treatment Plan and the printed plan: procedures of a priority whose color is white are written in black. They were white on white.
- Group Note: a lingual Class V shows as L5, and the amount is the whole fee when there are several units, as in the Chart.
- The lists of vaccines, manufacturers and units: what is added, changed or deleted reaches the other computers at once. They offered the old list until Open PMS was started again there.
- Screening groups: Save writes only what was changed in the window. Before, it also wrote back what the window had opened with, over what somebody else had saved meanwhile, and it emptied a county or a
  school that is no longer in its list. A group that another computer deleted is named; before, the window closed as if it was saved.
- **Chart and Account: an e-mail that somebody else has deleted meanwhile** is said to be deleted when it is opened from the list. The program showed an error.
- **E-mail templates with `[DueDate]`:** for a patient without a recall, or whose recall has no date, nothing stands in its place. The message said "[DueDate]" itself, or a date of the year 1.
- **E-mail templates and program links with the fields of the referring doctor** (such as `[ReferredFromProvInitialNameF]`): for a patient without one, nothing stands in their place. The message had the field's own name in it. The same for the guarantor's fields and `[FamilyList]` when that record is gone.

### Tasks and commlogs

([port note](../port-notes/BUGS-TASKS.md))

- **A Tasks window that is closed is gone.** Each one opened from the Manage module stayed in memory until the program was closed, and went on reading the patient's tasks at every change of patient.
- A closed Commlog, Sign Image or letter's Properties window gives back everything it took from Windows. Each one opened kept a little until the program was closed; after some thousands Windows refuses the program its next window.
- A finished task about an appointment says "Done:" with its date in the task list and in the reminders of the Appointments module, and one whose appointment was deleted says "(appointment deleted)". The tab for the patient's tasks shows the
  patient's name in each row; it began with a dash.
- Changing a task's description marks it unread and pops up for the people who follow it, as a new note does. The short description does not.
- A read-only task can be marked done only by its author, by the person whose inbox it is in, or with Edit Read Only Tasks: also in the Chart and in the reminders of the Appointments module.
- When saving a task is refused because someone else changed it, nobody's unread marks are lost any more, and a change someone else made to its priority, category, short description or reminder is no longer
  overwritten.
- A monthly reminder on the 29th, 30th or 31st goes back to that day after a short month, and a yearly one of February 29 comes back in leap years. A reminder without a frequency no longer freezes the program.
- Finishing a reminder of an archived task list no longer leaves a new copy of it each time.
- A task that is opened again loses its finished time, and gets a new one when it is finished again.
- With a filter text in the Tasks area, another list is no longer selected after a refresh than the one you chose, and unfolded tasks are no longer counted once more with each refresh.
- Refresh in a task that somebody else changed no longer adds the date types to their list once more.
- Task Search with a task list typed in shows the whole path of each list ("Office/Front desk"), no longer its last part only.
- A refused Reply no longer sends the task to the other person at the next Save, and its note is told to the task's readers.
- Delete in a new task's window no longer leaves copies in the other lists chosen for it.
- A task reaches you once, also when you are subscribed to its list and to a list above it: one pop-up, and the right number on the Tasks button.
- Cancel after adding a note to a finished task no longer saves the other changes made in the window.
- Opening a dated task tab after Cut no longer moves the repeating list.
- A finished repeating task of a dated tab is no longer made again with every refresh of the tab while finished tasks are not shown.
- Task history opens also for tasks that had no priority, and task lists show them when no priority is the default.
- A task about a patient who is no longer in the database opens again; it says "(patient deleted)". The reminders of the Appointments module are shown with such a task too.
- Two task lists that are each other's parent, as an old database can have them, no longer close the program when tasks are shown or sent. Database Maintenance puts such lists right.
- A task attachment whose image was deleted can be saved again.
- A task deleted in its list is in the Audit Trail with the list's name. Until now the line always said that the list no longer exists.
- Done on a task that is done already no longer adds a line to its history, and no longer gives an old task the present time as its finished time.
- A task that gets an appointment somebody deleted meanwhile is saved; the Audit Trail says "(appointment deleted)". Before, Save stopped with an error.
- The Audit Trail's line of a task whose patient or appointment was changed holds the patients' numbers, no longer their names. Lines written before stay as they are.
- Commlogs: when the program closes, only those you changed are saved, and an entry you chose not to save is not kept. An entry of a type that is hidden now keeps its type.
- A commlog that could not be saved when the program was closed for you (all workstations shut down, an automatic log off) is no longer lost: it is kept on that computer and offered when you sign in there again.
- A new referral that is not added after all, because one of the same name exists, no longer leaves its commlogs behind.
- Recall List, Commlog for several patients: nothing is entered for the others when you delete the entry, and a signature is not copied to them.
- **Central Manager:** syncing users no longer deletes alert subscriptions in the practices' databases. Subscriptions lost in an earlier sync have to be set again in Edit User, Alert Subs.
- A new database no longer asks to run a one-time routine when Tasks is opened (step 2026122210).
- **Ticks and other symbols stay as you typed them** (✓, ☎), in every text the program stores. Until now they became a question mark in a diamond. An emoji still becomes that sign, now the newer ones too, which could be stored as "?" or cut the text off.
- **A signature stays valid when the text has an emoji.** Commlogs, procedure notes, eForms, the orthodontic chart, notes of images and typed names on treatment plans were signed as typed, but the program keeps no emoji, so
  the signature showed as invalid when the entry was opened again. Entries signed before are not changed: sign them again where it matters ([port note](../port-notes/SIGNED-TEXTS.md)).
- Alerts: several equal alerts, shown as one, count as read only when all of them are. Before, a new one could stay unnoticed because an older one had been read. Opening an alert twice no longer stores that it was read twice.

### Long texts

A text that was longer than its place in the database lost its end without a word. Now a box takes no more than can be stored. When a pasted text does not fit, one line under the box says that its end was left out. When something is still
too long at Save (an auto note, for example), the window names the box and stays open with the text ([port note](../port-notes/TEXT-LENGTHS.md)). This holds in every window. Where the lost end mattered most:

- **Prescriptions:** directions (Sig), notes, drug, amount and refills, also in the templates. The chart could have less than the printed prescription. **Look at older ones:** a prescription whose directions or notes are exactly 255
  characters long may have lost their end. A query that finds them, and changes nothing, is in [the design](../specs/text-lengths.md#7-stored-texts-that-were-cut-before).
- **Prescriptions from NewCrop and DoseSpot:** directions that are too long end with "... (see Patient Instructions)", and are whole in Patient Instructions and in the medication list. Long notes end with "..." and are nowhere else:
  they never print. What was entered here on such a prescription (pharmacy, procedure, notes, Patient Instructions) stays when the service sends it again.
- **The urgent medical note,** and the check number and bank of a payment.
- **An ERA with a check or trace number of more than 25 characters:** the insurance payment's note has the whole number, to find it at the bank.
- **Insurance from an 834 file, Trojan or an imported form with a very long group number or name** finds its plan again. Before, each import took it for another plan.
- **Lists that got too long** (procedures of a recall type, clinics of a fee schedule group, accounts of automatic payment entries, an appointment type's lists, a tooth range): the window says so. The last code or number was cut, and
  meant another one.
- **An SSN with dashes in Edit Referral** keeps all its digits, also with points or anything else between them. So does the number that a referral source takes from its patient.
- **Remarks of an insurance payment** (By Procedure, Finalize ERA) that are longer than 255 characters are not saved without their end: the window says so.
- **Trojan's benefits** in Edit Insurance Plan: after many fetches the newest were lost. Now the oldest go.
- **Files with long names, or with a character such as an emoji:** an attachment or image could not be opened again, or could not be saved. Its name is shortened now, and keeps its ending. Such a file put into a patient's folder by
  hand is no longer added again each time Imaging opens.
- **A patient with a very long name** always has an image folder of their own.
- **Texts of several lines in equipment maintenance** are stored with the program's line ends, as everywhere else.

### Reports: Lists and Public Health

([port note](../port-notes/BUGS-REPORTS-2.md))

- **Appointments** by the date of the visit ends with the last day; a visit at 12:00 AM of the day after was listed too. In a practice that doesn't use clinics the rows are in the order of the date; appointments with a clinic from before stood apart.
- **Raw Population Data: the exported file differs from earlier ones.** The race is what Edit Patient shows, in words (it was -1 for everybody). The date and the provider belong together: those of the
  patient's first completed procedure in the dates; for a patient who is listed only for a broken appointment, those of its adjustment. They were those of any procedure of the patient, also an old or a
  planned one.
- **Raw Screening Data** has one row for each screening, also when two sites or two counties have the same name.
- **Dental Sealant Measure**: two providers with the same last name have a row each, with their first names. A sealant of January 1 counts for that year, not as one from before.
- **Encounter File** (Arizona Primary Care): only finished procedures count. A procedure that was still planned on a finished appointment was written as done, with its fee in the total; a visit with no finished procedure that the program pays for is left out.
- **Eligibility File and Encounter File**: the last day counts whole. The copay and the amount paid come from the patient's payments of the type NOAH; they were always 0. The date of eligibility is the
  effective date of the subscriber of the NOAH plan, and an apostrophe in an address has no backslash before it. The Encounter File has the provider's licence for the clinic of the visit.
- **Custom Aging**
  - A payment plan's production is taken off the patient's account, as in the aging, not off the account of the plan's guarantor. That shows when the two are in different families, or with every patient by
    themselves.
  - With Writeoffs and Writeoff Estimates both ticked, a write-off received after the day of the report counts once, not twice. Of two snapshots of a claim line the first counts.
  - Accounts in credit are found when they are included, or asked for alone, without aging the credits too.
- **Patient Portion Uncollected**: a procedure whose payment plan no longer exists isn't shown as on a payment plan.
- **Aging of A/R** with aged write-offs, and **Insurance Aging**: a claim line with two snapshots counts its write-off once. The balances of the accounts were right.
- **Native Hawaiian or Other Pacific Islander** as Edit Patient stores it was sent or written as "Other": in the Eligibility File, in HL7 messages (also to eCW and the EHR lab reports), and on exam sheets,
  where the check box "Aboriginal" was ticked. All of them name it now.

### Images, sheets and eForms

([port note](../port-notes/BUGS-IMAGES.md))

- A patient whose image folder cannot be used no longer shows the last patient's picture and list behind the message.
- **Images in a folder with a long path** (more than about 260 characters with the file's name) open, import, print and export, and have their thumbnails. Before, such an image did not show, or was said to be too big or missing.
- The background of a text drawn on an image has the size of the text in a category printed as a PDF, whatever the screen's scaling. Before, it was up to half as large again.
- **Texts and measurements on an image, on a screen at 125% or 150%:** the background of a text, that of a measurement while you drag it and the box with a finding's words are as large as the words. Before, they were up to half as
  large again, and a click well beside a text still colored or erased it. The number in an empty place of a mount is in its middle, and no longer smaller in upright places when the program's zoom is larger.
- **The toolbar of Images and of View EOB with a larger zoom of the program:** its words grow as the zoom says. Before, they grew twice.
- A mount whose picture is there but cannot be opened says so; before, it said that the file was not found.
- A letter that quotes a combo box of an exam sheet by its field name has what is selected. Before, all the box's options came with it. Of two exam sheets with the same time the later added is quoted.
- A lab slip whose lab case was deleted can be e-mailed: the address is empty. Before, an error window came.
- **A sheet or eForm that somebody else has deleted meanwhile:** opening, copying or importing it says so, and Patient Forms fills its list again. Before, an error window came. The same from the Account, the Chart and the kiosk.
- Reconcile Medications shows the chosen image as Images does, turned and cropped. Before, it showed the file as it was scanned.
- Move to Patient keeps everything on the image: teeth, provider, date, note, signature, filters, drawings. It is refused, with the reason, for an image attached to a task or lab order, shown on a
  sheet, or belonging to a statement or a signed treatment plan.
- An image that could not be deleted, because its file is in use or a form shows it, stays on the screen and in its slot; before, it looked deleted.
- Deleting an unmounted image that a form shows, or whose file is in use, says why it cannot be deleted; before, an error window came.
- Mount layouts: a slot that is larger than the mount stays at the mount's edge when it is dragged; before, it jumped outside.
- A file in a patient's folder whose name differs from the stored one only in capitals no longer shows as a second image; deleting that one took the file of the first.
- **A mount that was deleted on another computer:** opened from the list, the Chart or a picker, it is said to be gone, and the list is filled again. Before, an empty mount opened, for which the drawings of every
  patient's single images were read, or an error window came. A sheet leaves the place of such a mount blank, and an e-mail says that it is gone.
- **The images of a category that was hidden in Setup** stay in each patient's list, under its name with "(hidden)", at its place. Before, they were missing without a word. Nothing new can be filed there: a drop on it is refused with
  the reason, and what is imported, scanned, pasted or captured goes to the default category for images, or else to the first of the list. A form, a letter or a lab result whose setting names a hidden category goes there too.
- Item Info of an image in a hidden category shows that category, and leaves the image there unless another one is picked; before, Save moved it to the first category of the list.
- Images of the same time, the drawings that cover each other, the unmounted images of a mount and the answers of a questionnaire stand in the same order each time. Of two patient pictures of the same time the one added last shows.
- **With the images in the database, a file that is too large is refused** when it is scanned, imported or pasted: an EOB of more than 48 KB, another image or document of more than 12 MB. The message says the size, the
  limit and what to do; the other files of an import go on. Before, it was stored without its end and could not be opened. An EOB that was stored that way says so when it is opened: scan it again. Images kept in a
  folder have no such limit.
- AI findings: a finding without a place in the image no longer stops the others, and no longer keeps the X-ray from being drawn.
- AI findings can no longer be deleted by hand in two more places, as with the Eraser: Edit Points with Shift leaves a finding's line of two points as it is, and Edit Text has Delete switched off for a finding. Its words can't be
  changed there either; its place and its colours can.
- Drawings that are hidden are left alone: Text, Line, Edit Points, Measure, Set Scale, Color and the Eraser find only what is on the screen. Before, they moved, coloured or erased drawings and AI findings that nobody saw.
- A text with a semicolon, on an image or on the tooth chart, shows whole and stays whole when it is changed or dragged; before, what followed the semicolon was lost.
- TigerView: an image of its folder that cannot be filed has a line in the log that says why; before, it was passed over without a word.
- Pasting an image or mount copies everything on it but the signature, drawings too (not after Copy without drawings), and also works with images stored in the database.
- Drawing on an image needs Image Edit, and Signed Image Edit on a signed image.
- Unmount and Remount need Image Edit, and Signed Image Edit for a signed image; Remount no longer shifts the drawings made on the image itself.
- Retake of an image in a mount needs Image Edit for the mount's date, and Signed Image Edit for a signed image; it is asked before anything is captured.
- The brightness and contrast slider, dragging an image or mount to another category, and Mount Info need Image Edit and are in the Audit Trail; dropping files on the image list needs Image Create.
- A photo of the Video window or an X-ray that cannot be saved is kept on the computer: file it from Camera, Unsaved photos, or from Unassigned captures in Setup, Imaging, Devices.
- eForms: a form signed after a phone number or SSN was typed no longer opens with "Invalid Signature", and saving a form signed earlier leaves its answers and signature exactly as they are.
- eForms and sheets: Change Patient is saved by itself, and is in the Audit Trail only when it was saved.
- eForm setup: a field that was cut no longer comes back after Save, and keeps its translations when pasted.
- Sheets: a signed sheet cannot be unlocked or changed in the kiosk; a signature box that is still empty can be signed there.
- Sheets: Add Field asks to unlock a signed sheet first; changing a patient image is undone by Cancel; erasing a drawing clears the signature.
- Sheets: Print, PDF, E-mail and To Kiosk ask before writing over changes made on another computer.
- Messages of the OpenPMS API that a computer missed while its connection was away: when the program can't tell what it missed, it reads what it shows again. Until now this could wait for the next one or for Refresh.
- Sheets: To Kiosk or UnDelete by a user without Sheet Edit saves nothing, as before, and no longer leaves a line in the Audit Trail as if the sheet was changed.
- PDFs and letters the program saves to Images no longer leave an empty document behind when the save fails, and are in the Audit Trail.
- A mount shown on a sheet can no longer be deleted.
- **Edit Adjustment:** when the procedure of an adjustment does not exist any more, the payments that belong to no procedure are no longer shown as payments of it.
- **Deleting the EOB of an insurance payment needs Insurance Payment Edit**, with its date limit against the payment's date, and is in the Audit Trail. Nobody was asked before. Give it (Setup, Users and Security, Security) to staff who take
  wrong scans off a payment. Cancelling a new payment still needs no more than entering it, and now deletes the scanned files of its EOBs too, not only their entries.
- Sheets: saving a sheet that was deleted on another computer asks first, instead of bringing it back.
- eForms: saving a form that the patient or another computer saved meanwhile asks first, instead of writing over it.
- eForm setup: a form with two page breaks in a row is no longer saved after the message that it cannot be.
- Lab results: the PDF of a lab without a patient is kept with the practice's images, so it can be attached later.
- AI findings stay on their teeth when an X-ray in a mount is dragged to another slot, swapped, moved or sized, turned, flipped or retaken, when a slot is moved in the mount's layout, and when an image goes into a mount
  or out of one, also a turned, flipped or cropped one. Before, they could show over the empty slot or over another X-ray.
- Screening without patient names, with sheets: each person has a sheet of their own. Before, all persons entered in a row shared one, and only the last one's answers were kept on it.
- An eForm that patients are asked to fill out at check-in can no longer be deleted by mistake; the message names the clinics.
- An ordinary image whose stored brightness and contrast go beyond the scale, as other programs may store them, is no longer darkened on a claim, in its thumbnail and on a sheet.
- A DICOM X-ray attached to a claim has the filters saved for it in Enhance, as it shows in the Imaging module.
- AI findings that arrive after the X-ray was moved are drawn where it is now, and those of an unmounted X-ray no longer show on the picture of the mount sent with a claim or shown on a sheet.
- **DICOM X-rays outside a layout work everywhere:** a letter, referral or form prints them and has them in its PDF and e-mail (the field was empty); Print of a category includes them; a double-click in the
  Chart opens them in Imaging; Copy gives other programs a picture.
- **EHR, images of a laboratory order:** a DICOM X-ray is in the list and shows in the preview. It was left out.
- **Export of a DICOM X-ray** offers a JPEG first, or PNG, TIFF, BMP, as on the screen, or DICOM, the stored file. Before, it was the DICOM file even when it was named `.jpeg`. For every image, a file name
  ending in capitals (`.PNG`) now gives that kind of file.
- The name stored for a file (an image, an attachment, a letter template) is checked before the file is used. When it is not the name of a file, the program says that the file cannot be opened.
- An image whose name has an apostrophe shows in the wiki and in e-mails.
- **An e-mail contains only pictures from its own folder**, the one of the picture button; a web address stays an address. When a message, a template or an autograph names a picture somewhere else, the program says
  so before it sends, with the picture's name; in Billing that message is listed as not sent and the others go on. Bring the picture in once with the picture button, Import.
- E-mail Inbox: its search shows only the messages of the chosen mailbox.
- Backup, Remove Old Data: the deletion of old e-mail stands once in the Audit Trail, not twice (with the OpenPMS API).
- Billing List: that unsent statements were deleted, and that statements went electronically for all dates, stands once in the Audit Trail, not twice (with the OpenPMS API).
- E-mail: a picture in a folder of its own is the one that is sent. Before, a picture of the same file name directly in the e-mail pictures was sent in its place.
- E-mail: Send names the pictures that are missing, and asks before it sends the message without them.
- **The text of a received message is quoted as text** in a reply or a forward, also after Edit HTML or with an autograph in HTML. A quote with characters such as `<`, `[[` or `*` no longer comes out empty or changed.
- **A name filled into an HTML e-mail shows as it is written**, with every character it has: in the templates of the e-mail window and in statements.
- **A plain e-mail stays as it was typed** when it becomes HTML, in Edit HTML or because the autograph is HTML; only the autograph is HTML. A text that is meant to be HTML is a template, a Billing message or a
  dunning message of the type HTML.
- E-mail: a plain autograph in an HTML e-mail shows as it is written, also with an address in `<` and `>`.
- A name that is itself the name of a field, such as `[SSN]`, stays as it is in e-mails, texts, postcards, letters, eForms, mounts and program links. The field's value was put in its place.
- A name, an address, a page title or a report's text with a `$` is filled in as it is, in e-mails, letters, texts, program links, the wiki and reports.
- E-mail: a plain template inserted over an HTML message, and an HTML message changed with Edit Text, are sent as they show. The HTML from before was sent.
- E-mail with the images in cloud storage: the pictures of an HTML message arrive.
- **Pearl gets every X-ray** of an image category set for automatic sending, 16-bit ones too, as an ordinary picture; the 16-bit file never leaves the practice. Send to Pearl from a mount no longer applies
  the brightness and contrast twice.
- **A value that was hidden since is not lost any more.** When a definition, a provider, an employee or another entry of a list was hidden after it was used, windows no longer had it in the list, and Save of anything else
  took it away. It now stays, shown with "(hidden)", until you choose another one ([HIDDEN-VALUES](../port-notes/HIDDEN-VALUES.md), with a query for benefits that lost their category). In these windows:
  - insurance and money: **Edit Benefit** (without its category the benefit was the whole plan's), Edit Repeating Charge (it took from every prepayment), dunning messages (they went to every billing type), Edit Claim (claim
    form), payment tracking in Edit Claim Procedure, By Procedure and the ERA payment window, a payment of 0.00, the saved defaults of Billing Options, Late Charges and the A/R Manager;
  - appointments and treatment: Edit Appointment (the assistant), Edit Blockout (it took the list's first type), Edit Schedule, appointment views, recalls, reactivations (they also got a commlog entry), recall types, Edit
    Procedure and the rows of saved treatment plans;
  - setup: Edit Provider (it took the list's first fee schedule), Practice Info (the first provider), procedure buttons, conditions of required fields, screening groups, alerts of a user, Task Preferences.
- **Windows that would not save because of a hidden value** save now: Edit Payment, Edit Adjustment, discount plans, Edit Clinic, claim custom tracking, Reactivation Setup, mounts, users with a hidden default clinic, fee
  schedule groups, procedure code notes, letter merge, automations, accounting auto pay and three kinds of sheet fields. They asked for another choice without saying why.
- CareCredit's payment type can't be hidden, as those of the other card programs.
- The layout of a mount: a slot that was added, then opened and saved in its own window, is there once, and Delete in that window deletes it.
- **A lost connection to the database is waited for in every list.** Where lists of patients, procedures or claim procedures were read at that moment, the program showed "Object reference not set to an instance of an object" instead of waiting and trying again ([READS-G7](../port-notes/READS-G6-G8.md#a-bug-found-on-the-way)).
- **Attachments through EDS:** a secondary claim's go with its own subscriber and subscriber ID; those of the patient's first insurance were sent. They can also be sent when the patient's coverage has been dropped since, and with a zip code that is written with a dash.
- **Eligibility of a dependent whose plan has no group number** (Medicaid): the request to the clearinghouse no longer has an empty group number, which a payer may refuse.
- **Claims checked online by DentalXChange (XConnect):** the practice's name goes out as it is written; an apostrophe in it had a backslash before it. Amounts are whole cents: a sum could have a tiny fraction, or a co-payment of next to nothing where nothing was left. Each procedure points to its own diagnoses; none ever did. A married or single patient is told as that; every patient was "unknown". When the provider, the subscriber or a procedure of a claim is gone from the database, the check says which; it ended in an error without words.
- **Checking claims before they are sent, with several clinics or several clearinghouses:** each claim is checked with its own clearinghouse, or the one chosen from the menu, and with the settings of its own clinic, as it is sent. Insurance Claims checked all selected claims with the clearinghouse of the first one, and everywhere the settings were those of the clinic chosen in the program. So a claim could be held for something that its own clinic has filled in, or sent although its clinic lacks it. The same for reversing a Canadian claim in Edit Claim.
- **Canada, with the claims kept by the OpenPMS API:** the button on a payer's form that overwrites the claim's amounts says that it can't do that yet. It wrote them past the API. Sending a claim to a Canadian network says so too, before anything is saved or sent.
- **Claims sent by the OpenPMS API, with a connection to ClaimConnect still set up in Clearinghouses:** Edit Claim and Insurance Claims no longer have DentalXChange check them too, which also wrote its answer into the practice's database past the API.
- **Canada, Edit Claim:** a click on a row whose procedure was deleted no longer stops the window with an error.
- **New Claim, Other:** the window did not open when the insurance plan of somebody in the family was gone. The subscriber is listed now, and cannot be chosen.
- **Insurance Payment (EOB), Attach:** a claim that is attached stands last in the list of attached claims. The first one attached could stand before the last ([READS-INSPAY](../port-notes/READS-INSPAY.md#corrected-bugs-of-today)).
- Insurance Payment (EOB): several outstanding claims of one patient always stand in the same order.
- **Lists, Insurance Plans, with more than 200 plans:** the list has the first 200 in the order chosen. It had any 200 of them, so a plan could be missing where it belongs ([READS-INS](../port-notes/READS-INS.md#3-the-lists)).
- Combine Insurance Plans: a plan that is edited from this window shows its new values, and is compared and combined by them.
- **A PDF form attached to a claim:** what was typed or ticked in it is on the pictures that go to the payer, whatever program filled it in. It was missing whenever the PDF's pages went as pictures, which is so for claims
  that the OpenPMS API mails or faxes, and nothing said so: look at those that were sent with a filled-in PDF form since 0.5.3. The small pictures of a scanned EOB in Attach Images have it too
  ([CLAIM-FILES](../port-notes/CLAIM-FILES.md)).
- **A text file attached to a claim from the patient's images** goes through the OpenPMS API too. It was refused as a PDF.
- **A PDF that can't be attached** (it needs a password, or has more than 200 pages) says what to do.
- **A claim form's background** is shown and printed whatever the ending of its name is (`.JPG`, `.jpeg` and `.png` too). It was left out before, and nothing said so.
- **A clinic's own picture on a sheet** is shown on the screen too, not only on paper.
- With the images in cloud storage, the Forms menu of the Images module lists the blank forms again.
- With the images kept in the database, a sheet with the built-in picture of the patient information opens and prints.
- **Letter Merge**: the data of a letter is written into a file of its own on this computer and deleted afterwards. Before, two computers that merged the same letter at the same time could mix their data, and
  the file stayed in the letters' folder. Files that lie there from before are not used any more and can be deleted. **Create Data File** says where it put the file.
- **A printer that prints into a file** writes into the export folder set in Data Paths, not into the folder of the patients' images. Without an export folder, or when it cannot be used, the program asks where to save the file.
- **A patient whose insurance names a plan that is gone:** only the patient's own benefits are read. Those of every other patient who has some of their own were read with them.
- **Audit Trail: one line for one thing.** With saving through the OpenPMS API a new prescription, a web mail that was deleted, the reports that a user group may open, and the credentials sent for Transworld and CareCredit stood twice,
  once in the API's words and once in the program's. The API's line stays.
- **Audit Trail: no line of what nobody changed.** Saving through the OpenPMS API, Save with nothing changed in an adjustment, a saved treatment plan or a row of it, an allergy, a problem, a medication, the family's health or a provider's
  EHR key leaves no line that says "edited", and Sign TP none when nobody signed. OK on a sheet that nobody changed has no line either.
- **Medical and Smoking Status, tobacco use**: a medication code of an imported value set that is not a number is passed over. It stopped the window with an error.
- **Account and payment plans: "(split)"** stands behind a payment only when a part of it went elsewhere. A payment with several parts had it at times although all of them were in its row, because the sum was off by the computer's rounding.
- **Account: a statement, a payment or another command that waits for the family's aging** is not done when another patient was chosen meanwhile. It opened for that other patient.
- **The patient dashboard** says when it could not be refreshed, and shows nothing of the patient before then; it kept the old boxes without a word. A double-click on an appointment opens that appointment also when a completed planned one
  is left out above it. A text with the family's next appointments keeps the whole family when a module is opened, and texts and tooth chart follow a changed appointment. It asks the database for each thing once
  ([READS-CLINICAL](../port-notes/READS-CLINICAL.md#10-the-patient-dashboard)).
- **Program Links, Hide for Clinics** on a link that is only being added: the chosen clinics are saved with the link. Before, they were stored for no link at all, so its button showed in every clinic.
- **Allowed fees saved with an insurance payment** (ERA payment window, Edit Claim): only what was allowed for a procedure goes into the plan's allowed fee schedule. A total payment that was spread over the procedures put $0.00 there, and an ERA that
  takes a payment back put amounts below zero. When nothing is to be saved, the program no longer asks.
- **Label for a carrier** (Edit Insurance Plan, Edit Claim, Send Claims, the main toolbar) of a plan that has no carrier says so. It printed an empty label.
- **Setup, eForms:** Add in the medication list of a layout that has a signature too adds a row. It ended with an error.
