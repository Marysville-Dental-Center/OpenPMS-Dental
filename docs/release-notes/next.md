# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

These are the notes of the version after 0.5.3 until it is released; the release renames this file to `v<version>.md`. The notes of 0.5.3 are [v0.5.3.md](v0.5.3.md).

Releases are not code-signed yet: how to check this release's files is in the [code signing policy](../code-signing-policy.md), and what the program sends, and when, in the [privacy statement](../privacy.md).

1. [What changes for everybody](#what-changes-for-everybody)
2. [New, by module](#new-by-module)
3. [Who may do what, and rules](#who-may-do-what-and-rules)
4. [Corrected faults](#corrected-faults)
5. [For administrators](#for-administrators): before the update, the update, and what to look at afterwards

## What changes for everybody

### You sign in with your Windows account

- **Open PMS has no passwords of its own any more.** Where you use Windows under your own account, Open PMS opens without asking. Elsewhere, choose your name, or type your Windows account, and type your Windows password.
- **Only a user who is linked to a Windows account gets in.** An administrator links them ([how](../how-to/link-users-to-windows-accounts.md)).
- **A badge works while its owner's Windows account is active.** Open PMS asks the practice's domain at every swipe.
- **The log-on window says why Windows refuses:** the account is switched off, its password has expired, or it is locked.
- **A practice needs a Windows domain of its own** (Active Directory). Without one it stays on the version before.

### The program works through the OpenPMS API server

- **Everything is read and saved through the practice's own OpenPMS API server.** Without it this version does not work. The server is not available to the public yet; a practice that does not have it stays on the version before.
- **When the server is away, nothing can be saved,** and nobody can sign in, so don't log off. What is open stays on the screen, with a line that says from when it is. What you typed stays in its window.
- **These go on without it:** the [copy of the schedule](../how-to/schedule-copy.md) of today and the next open day, X-rays and photos (they wait on the computer and are filed later; a new mount can't be started), and the time clock.
- **When an answer gets lost,** the program says that something may have been saved or sent, and where to look first. It never sends or charges again by itself.
- **A payment without an answer is not entered again:** press the same button once more, or look again in a minute. The server finishes it by itself, and nothing is saved twice. What it can't finish is in Card Transactions, under To settle, with an
  alert ([how it works](../specs/unfinished-ledger-saves.md#what-every-window-says)).
- **An insurance plan or a new carrier whose Save got no answer:** press Save again. It finishes the first one, and nothing is there twice.

### Two people, one record

- **When somebody else changed the same thing meanwhile, you are told,** and nothing is written over. Before, the later save won without a word.
- **When you save over such a change,** the window often shows what is stored now and asks whether to replace it with yours: for statements, recalls, reactivations, a patient's Auto Ortho setup, fee schedule groups, the notes in Medical, the Chart's treatment note and
  group notes (there in Procedure Note Merge), the note of a perio exam and the note under a treatment plan. What the other person changed beside it stays: a statement that was sent while its window was open stays sent.
- When another computer is saving the same record, the program says `Someone else is saving this right now. Nothing was saved. Please try again.` What you typed stays.
- **What somebody else has deleted meanwhile** is said to be gone when you open or use it, and the list is read again. In many windows this was an error, and Invoice, Payment, Set Complete and Edit on a payment plan's charge ended the program.

### What you type is not lost

- **A note that can't be saved stays in its box** until it is: the treatment note and group notes in the Chart, the financial note in the Account, the note of a perio exam. Before, some were lost without a word. The Perio Chart asks before it closes, and shows no other exam until then.
- **When it can't stay there, a window shows it to be copied:** a note that somebody else has deleted, signed or locked, one that is not saved when you log off or close the program, and a text that you typed on an image.
- **A financial note** can also be shown to you at your next sign-in on the same computer, as long as Open PMS stays open there. Nobody else gets your notes.
- **When Open PMS logs you off by itself** while a payment or an adjustment waits for its answer, you read there which window it was. Its question could keep you signed in, or go without a word.
- **A commlog that could not be saved when the program was closed for you** is kept on that computer and offered when you sign in there again.
- **An open e-mail that can't be saved** stops the log-off and stays open. Before, it closed after the message.
- **The CRM's contact window** asks before it closes over a note that you typed and did not save. A task that somebody else changed says that Refresh replaces the description you typed.
- **Print, Email and Save TP** in Treatment Plan take the note as you have just typed it.
- **Windows whose settings were changed can be closed also when the server is away.** Some stayed open with an error.

### What you see

- **Birth dates and Social Security numbers are hidden on the screens** without the permission to see them (View Patient Birthdate, View Patient SSN). With it, click **View**; each look is in the Audit Trail. Ages stay. Letters, claims, printouts and the fixed reports have them as before ([the places](../specs/private-fields-on-screens.md#3-the-places)).
  The window of a clinical document (CCD) and the texts on X-ray mounts and images hide them too; printed, exported or sent they are complete.
- **An e-mail template that names a birth date or Social Security number** can be sent only by who may see it. For others Open PMS says so, and doesn't send the e-mail.
- **"All" in a clinic box means the clinics that you may see,** in every list and report. What has no clinic is shown to everybody, and hidden clinics count as yours.
- **Reports count everything.** What has no provider or clinic stands under "Unassigned". So some totals are higher than on the same report printed earlier ([which](#reports-with-other-totals)).
- **Cancel really cancels,** also in windows that kept something all the same. A new procedure, task or accounting entry that you cancel leaves no trace.
- **The Audit Trail is in English on every computer** and has more lines.

### What ends

| Ends | Instead |
|---|---|
| Passwords of Open PMS, start passwords, rules for strong passwords | the Windows account |
| User Query, saved queries, Query Monitor, report files of your own | the built-in reports, [for any period](../how-to/run-a-report-for-any-period.md) |
| Backups made by the program | the server makes them. Manage > Backup shows the last one and can ask for one |
| Claims in the format 4010 | 5010 |
| Settings for a report server, a read-only server, replication and an archive server | they are set up on the server |
| The wiki: its pages, lists and search, and the links to pages in tasks and notes (`[[Page]]` is plain text now) | nothing in the program. Copy what you still need before the update, into a document or a site of your own: the pages stay in the database, but the program no longer shows them |

**Not in this version:** messages with other programs by HL7, eClinicalWorks, claims to Canadian networks and the printed form of a Canadian payer's answer, the calculation of the EHR quality measures (Measure Calc), and signing a payment plan on a tablet. A practice that needs one of the first three stays on the version before.

## New, by module

### Main window and Setup

- **The Setup menu is in groups:** 15 entries instead of 40. No window is gone or renamed, and the permissions are the same. Where to find what moved:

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

- **A setting is in one place.** No setting is gone, and none has another value. The Enterprise pages of Preferences no longer repeat what another page has:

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

  These are in the window of their subject. The page they left has a line with a button that opens it, and the search of Preferences still finds the page by a setting's old words:

  | Setting | In Setup |
  |---|---|
  | Automatic logoff time, typing the user name to log on, "Lock includes administrators" | Users and Security > Security, Global Security Settings |
  | How strictly payments and adjustments are tied to procedures, hide paysplits by default; default unearned type, unearned income to providers and the prompt to allocate it; the settings of income transfers | Account > Allocations |
  | When clearinghouse reports are received | Family / Insurance > Clearinghouses |
  | Show all transactions since zero balance | the Billing window's Defaults |
  | Super Families, Patient Clone, Fee Schedule Groups, Google Maps in Edit Patient | Advanced Setup > Show Features |
  | First day of week for overtime, ADP export includes employee name, paid 30 minute breaks, time cards use local time | Manage > Time Cards |
  | "Tasks, 'Main' and 'Reminders' tabs require manual refresh" | Manage > Tasks |
  | Make Recall searches for openings, no recall appointments on the Unscheduled List | Appointments > Recall |
  | Claim attachment export path, the folders for image import and automatic import | Advanced Setup > Data Paths |
  | Deposit Software, accounting invoice attachments in the database | the Accounting window, Setup |

  These windows save with their own Save (Time Cards at each click) and ask their own permission.
- **Preferences has no Experimental page.** Its one setting, "Transactions attached to a procedure offset each other before aging", is on Account - General.
- **Preferences saves only what you changed.** When somebody else changed the same setting meanwhile, it asks whose value to keep.
- **Windows Accounts** (Setup > Users and Security > Security): every user with their Windows account, whether it is active, and when it last signed them in ([how](../how-to/link-users-to-windows-accounts.md)).
- **Select Patient sorts by a column:** click PatNum, LastName, First Name, Age, Status or a phone column, again to reverse it. All patients found are sorted, not only the page ([how](../how-to/sort-the-select-patient-list.md)).
- **Inbox (n)** on the main toolbar shows how many contacts wait in the CRM's follow-up inbox.
- **Print Preview opens at once,** and reports open faster: the printer is asked for its paper once, and in the background.
- **A box takes no more text than can be stored.** When a pasted text does not fit, a line under the box says that its end was left out. Before, the end was lost without a word.
- **Symbols stay as you typed them** (a tick, a telephone). An emoji still becomes a question mark in a diamond.

### Appointments

- **Search for an opening** leaves out more times that can't be used. This holds for Advanced Appointment Search and the search beside the schedule:
  - A holiday of the practice closes the day, even when hours are entered on it. A clinic's holiday closes that clinic's operatories.
  - A provider who has an appointment in an operatory or clinic that you don't search is busy.
  - When you move an appointment, the time it has now counts as free.
  - An appointment whose type belongs to blockouts (crowns, for example) is offered only inside such a blockout.
  - Nothing is offered inside a blockout marked "Do Not Schedule".
  - A long search can be cancelled; the openings found until then stay.
- **Set Complete in the Chart** does the same as on the schedule.
- **An operatory of a clinic that you may not see** says "Not shown to you", and nothing can be booked there.
- **Double booking** is checked for the provider the appointment gets where you drop it, over that provider's whole day, also for appointments your view does not show.
- **Delete Blockout and Cut Blockout** ask first when the blockout is also in operatories that your view does not show, and name them. A paste that would meet one there pastes nothing and says where it is.
- **Arrived, seated and dismissed in the Confirmation List** record the time and make the visit's group note, as on the schedule.
- **The visit's group note when the patient arrives:** an auto note can have **Procedure codes**. When the patient is marked arrived, the group note is made with the auto notes of the appointment's procedures ([how](../how-to/type-notes-in-progress-notes.md#the-visits-group-note-when-the-patient-arrives)).

### Family and insurance

- **A limit can be marked "Separate from the yearly maximum",** for plans that pay for implants, for example, up to an amount of its own. Plans that are entered already keep their estimates until somebody ticks or unticks the box ([how](../how-to/say-whether-a-limit-uses-up-the-yearly-maximum.md)).
- **When a patient gets insurance and the discount plan is dropped,** its subscriber note is kept as a commlog.
- **A benefits request the payer has not answered** says that it can take some hours. The server keeps asking a slow payer's site for up to half a day.

### Account and card payments

- **The Account says whether a claim arrived:** **Delivered**, with the payer's claim number, **Failed**, or **Waiting to Send (last try failed)** ([how](../how-to/send-claims-through-the-openpms-api.md#in-the-account)). Statements keep Sent.
- **An approved card is on the account at once,** with its amount and splits, not when you click Save. Cancel voids it, and both stay on the account.
- **A declined card leaves no payment of $0.** The try is in Tools > Card Transactions. You can go on with another payment type.
- **Card Transactions lists every card that was run,** and under **To settle** those that nobody knows the end of. The same amount can't be run again for the patient until it is settled ([how](../how-to/settle-a-card-transaction.md)).
- **You can stop waiting for a card.** The transaction goes on. If it is approved later, the payment is entered by itself, and an alert says so until somebody has seen it. An insurance company's card is only told: a person enters it.
- **The program asks before a card is charged the same amount twice in a day:** "This patient already has a card payment of this amount today. Charge again?"
- **When an approved card could not be saved as a payment,** the program offers it again at the patient's next card run, for 30 days.
- **A void has the day of the void,** so a closed month does not change. Where the payment is in Accounting, the void makes the opposite entry.
- **A void never guesses.** When a payment's note names two card transactions, none is voided by itself, and the program says what to do.
- **With several clinics,** a card transaction goes through the account of the payment's clinic, one on a saved card through that of the clinic where the card was saved, and a refund or void to the account that made the charge.
- **Card numbers typed into a note are cut to the last four digits** when it is saved: in payments, saved cards, adjustments, payment plans, commlogs, tasks, appointment notes, the family's financial notes and accounting entries. Numbers of insurance, bank accounts and suppliers stay.
- **Work that was paid ahead is owed again when the money is given back,** from that day on. Before you delete or refund, the program says which work it is.
- **No statement is made for a guarantor who has another guarantor.** An alert names these accounts, so that they can be corrected.
- **A charge of a payment plan that you delete stays deleted,** also on the day it is dated. The plan ends one period later.

### Treatment plans

- **The estimates of a plan follow the practice's setting** (Preferences, Treat Plan - General, Sort procedures by), on every computer. The Sort tab only moves the rows. Before, what the patient owes could change with whoever opened the plan last.
- **Discount:** the percentage is taken from the fee that the plan shows, the fee times the units.
- **When the patient signs a plan at the desk,** it becomes the active one, and the other open options are declined.
- **A saved plan signed by the practice alone is locked,** like one that the patient signed.

### Chart

- **Dictate a chart note** ([how](../how-to/dictate-a-note.md)): speak, check the text, add it to the note. The text is made on the practice's own transcription computer. Dictations not reviewed yet wait in **Dictations (n)** on the main toolbar. Click in the text to [hear that place again](../how-to/dictate-a-note.md#play-start-over-throw-away).
- **Chart perio by voice** ([how](../how-to/chart-perio-by-voice.md)): call the readings out, and they go in as you speak. The panel shows where the next ones go.
- **Chart an exam by voice** ([how](../how-to/chart-an-exam-by-voice.md)): each finding becomes a line and a half-strength mark on its tooth. Nothing is saved before **Add to Chart**.
- **Dictate treatment** ([how](../how-to/dictate-treatment.md)), and **next steps, a lab case or medical history** ([how](../how-to/dictate-next-steps.md)): each becomes a line for you to check. Allergies, medications and problems are never entered for you, and prescriptions are not dictated.
- **Drafts by a language model,** each to be read before it is used: a [summary or a filled auto note](../how-to/dictate-a-note.md#a-summary-or-an-auto-note-filled-in), a [claim narrative](../how-to/write-a-claim-narrative.md), a [referral letter](../how-to/write-a-referral-letter.md), a [visit summary](../how-to/write-a-visit-summary.md). Each sentence shows the words it rests on.
- **Record a visit** ([how](../how-to/record-a-visit.md)): a consultation is recorded and becomes a note, section by section. The patient agrees first, and everybody in the room is asked.
- **All of this is off** until the practice turns it on in Setup > Chart > Dictation ([how](../how-to/set-up-dictation.md)), and each user needs the new permission **Dictate**. Drafts are turned on apart: then texts are sent to the language model, those of a dictated treatment, next step, lab case or medical history at once. The window says what leaves the practice.
- **An auto note that lists the visit's procedures:** the built-in prompt **Completed Procedures** is replaced by the procedures completed at the visit, one per line ([how](../how-to/type-notes-in-progress-notes.md#list-the-visits-procedures-with-an-auto-note)).
- **A lingual Class V surface:** the **L5** button in Enter Treatment and Edit Procedure. The facial one is now labelled **B5** (F5 on front teeth). Claims still send L, and B or F ([how](../how-to/chart-a-lingual-class-v.md)).
- **A chosen surface's button is tinted,** as before the new look.
- **Notes run across the whole row in Progress Notes,** on the printouts too.
- **Perio Chart saves the readings every minute** while you chart (Perio Setup, Save readings every). If somebody else changed the exam meanwhile, yours are saved as a new one.
- **Importing a form points out names that look almost alike,** so that nothing is entered twice, and stops by itself only what the form had shown the patient. What the patient took off the form is named, and you decide.

### Images, sheets and eForms

- **X-rays load in the background,** several at once. Another patient or image can be chosen meanwhile.
- **Images in a category that was hidden in Setup** stay in the patient's list, with "(hidden)". Nothing new can be filed there.
- **Move to Patient and Paste** keep what is on the image: teeth, provider, date, note, drawings. Move keeps the signature too.
- **Export of a DICOM X-ray** offers a JPEG first, or PNG, TIFF, BMP or DICOM.
- **A photo or X-ray that cannot be saved is kept on the computer:** file it from Camera, Unsaved photos, or from Setup, Imaging, Devices, Unassigned captures.
- **With the images in the database, a file that is too large is refused** (an EOB of more than 48 KB, another file of more than 12 MB), and the message says what to do. Before, its end was lost.
- **A value that was hidden since stays,** shown with "(hidden)", until you choose another. Before, windows took it away with the next Save, or would not save at all.

### Claims

- **A claim that may be with the payer is never sent or printed again without a question.** It says **May be with the payer: don't send it again**, and to ask the payer first ([how](../how-to/send-claims-through-the-openpms-api.md#a-claim-that-may-be-with-the-payer)).
- **A claim that is not sent says why:** which earlier send it waits for, what is missing, or that the carrier takes no e-claims.
- **A preauthorization made by hand is no longer sent by itself.** Only what the provider ticked in the Predet column is.
- **A predetermination of which nobody knows whether it went** shows **Sent?** in the Predet column ([how](../how-to/decide-predeterminations.md)).
- **With Legacy Open Dental claims on,** the server makes and keeps the claims, and the program sends them through the practice's own clearinghouse ([how](../how-to/send-claims-through-your-own-clearinghouse.md)).
- **Insurance Claims reads the selected claims again before it prints or sends.** One that somebody else printed or sent meanwhile is named and not done twice.
- **A printed claim that can't be marked as sent** is tried again by itself for a while. What is still not marked is named at the end of the print.
- **An electronic EOB is finished only when all of its money is entered.** The payment window names the lines that have no row, and why ([older ones](#money-and-insurance) can show as open again).

### Manage: time cards, supplies, reports

- **Every change of a time card is in the Audit Trail,** with the old and the new times, and so is who locked a reconcile or took its lock off.
- **A supplier's website password is hidden.** **Show** shows it, with the permission Supplier Edit, and each look is in the Audit Trail.
- **Alerts name a supply by its description,** and **Open** goes to it.
- **A printer that prints into a file** writes into the export folder set in Data Paths. Without one the program asks where.

### E-mail, tasks and commlogs

- **An e-mail that may have been sent is called that,** not failed. Send Again asks first.
- **When one address of an e-mail is refused, nobody gets it** until you have corrected the address.
- **Two people at one draft:** the second one is told, and the text stays in the window.
- **Deleting a sent or received e-mail asks for the new permission Email Delete.** The update gives it to every user group.
- **An empty date box in the inbox means no limit on that side.**
- **Changing a task's description** marks it unread and pops up for the people who follow it. The earlier text of a changed commlog is kept.
- **A repeating task** can't be sent to a list that does not repeat.

## Who may do what, and rules

**An administrator looks through this list before the update,** in Setup > Users and Security > Security, and gives the permission to whoever does the work today. Two permissions are new: **Dictate**, which nobody has by itself, and **Email Delete**, which the update gives to every group.

### Users, clinics and settings

| Who does this | Needs |
|---|---|
| Changes an administrator's name or badge, deletes old Audit Trail entries (the last 12 months always stay), uses Set All in Dashboard Setup, changes settings of signing in and logging off | Security Admin |
| Takes a [risky step](../port-notes/RISKY-STEPS.md): clinics on or off, images in the database, estimates for completed procedures with an earlier date, some repairs of Database Maintenance. Each shows a warning and is in the Audit Trail | Security Admin |
| Changes the time server, the default folder for image import, Scheduled Processes, the kiosk's closing password, the Internal OID Registry, or opens Email Addresses from an alert | Setup |
| Moves providers up or down | Provider Add or Provider Edit |
| Changes X-Charge's Auth Key | Manage High Security Program Properties |

- **Users who are limited to clinics** work with exactly the clinics that are ticked for them on their Clinics tab. Without a chosen clinic they see what has no clinic.
- **Nobody locks everybody out by mistake.** Open PMS asks before the last administrators with a Windows account lose it, or lose Security Admin. Global Security Settings refuses an empty path of the domain and one where no domain answers, and asks before another domain.
- **Adding a user without Security Admin:** without a provider, and only with clinics that whoever adds them can use.
- **A badge number belongs to one user,** and the whole number counts. It is not shown again after it is saved; to take a badge away, use Setup > Users and Security > Security Badges.
- **Hiding a user** that other programs or shared devices work as asks first.
- **Tasks:** for users who are limited to clinics, lists, search, pop-ups, reminders and the numbers show the tasks of their clinics and those without a clinic.
- **After a log-off** the next user starts in their own clinic.

### Patients, appointments and chart

| Who does this | Needs |
|---|---|
| Moves family members, Set as Guarantor, super families, clones; marks "OK to text"; adds a family member from a form; makes a chart from a CRM contact | Patient Edit |
| Changes a patient's referral or its place in the list | Referral, Add to Patient |
| Reads or changes the communication entries of a referral source | Referral Edit |
| Deletes a planned appointment in the Chart | Appointment Delete |
| Uses Req or changes a custom field in Edit Appointment | Appointment Edit, or Completed Appointment Edit |
| Changes the note of a saved treatment plan | Treatment Plan Edit |
| Deletes a referral letter from the Chart | Sheet Delete |
| Completes procedures in a screening | the same as in the Chart |
| Changes or deletes an EHR measure event | EHR Measure Event Edit |
| Draws on an image, unmounts, remounts, retakes, changes a mount's text, brightness, category or Mount Info | Image Edit, and Signed Image Edit for a signed image |
| Drops files on the image list | Image Create |
| Ticks DoseSpot Consent in Edit Patient, while the computers and not the server contact DoseSpot | Rx Create |

- **A patient who has images or eForms can't be deleted.** The message says how many there are. Pending insurance goes with the patient.
- **A signed treatment plan** can be deleted only after its signature is cleared.
- **A read-only task** can be marked done only by its author, by the person whose inbox it is in, or with Edit Read Only Tasks.
- **A sheet that the practice signed first** can't be unlocked or changed in the kiosk; a signature box that is still empty can be signed there.
- **An orthodontic chart row that another person signed** can't be changed with Ortho Chart Edit (same user, signed).
- **AI findings** can't be deleted or changed in their words by hand; their place and colors can.

### Money, claims and insurance

| Who does this | Needs |
|---|---|
| Opens Online Payments or CC Recurring Charges with its history, deletes a pending charge, settles a card transaction | Payment Create |
| Changes or deletes an unfinished insurance payment that was opened from a claim, or its EOB | Insurance Payment Create or Insurance Payment Edit |
| Deletes the EOB of a finished insurance payment | Insurance Payment Edit, by the payment's date |
| Uses a claim's attachments by right-click, Ortho Auto Claims, Claims to Send, the lists of what a clearinghouse found | Claim View |
| Releases a claim that is held for its seat, or keeps it waiting | Send Claims |
| Uses Hide Unused in Insurance Plans, Import Ins Plans 834, or converts pending insurance | Insurance Plan Edit (and Carrier Create for a new carrier) |
| Imports the Canadian carrier list | Carrier Create |
| Changes a reconcile, the chart of accounts, Accounting's Setup or QuickBooks | Accounting Edit Entry. Accounting alone still opens all of it to read |
| Changes the note of another employee's pay period | Edit All Time Cards |

- **Whoever may open the list of insurance payments** can open a payment in it.
- **The accounting lock date** holds for deposits and payments that would change an entry in the locked time. The global lock date holds for finance, billing and late charges too, and for undoing them.
- **The lock by days** goes by the server's date on every computer.
- **Changing the provider of an adjustment** needs the right to change every payment on it.
- **An adjustment type is denied to a user** only when all the user's groups deny it.

### Reports

| Report | Needs |
|---|---|
| Production and Income under Standard Favorites; Outstanding Claims and Procs Not Billed in Insurance Claims; All for day (Routing Slips); Eligibility File and Encounter File | the same permission as the report in Reports > Standard. An administrator finds the two files in Report Setup |
| A file with birth dates (Eligibility File, Encounter File, UDS+) | Patient Birthdate View as well |
| A raw report with a birth date or a Social Security number as a column or condition; Social Security numbers in Capitation Utilization | the permission to see them; else they aren't offered, or are masked |
| Net Production Detail for all providers | the permission for all providers; else your own only |
| Dental Sealant Measure, and the graph of accounts receivable | a user of all clinics, since they are one sum for the practice |
| Evaluation Report (dental schools) for everybody | Admin Dental Evaluations; else your own evaluations |

- **Reports without a clinic box, and Graphic Reports,** follow the clinics of a user who is limited to some of them ([which clinic decides](../port-notes/REPORTS-ALL.md#reports-without-a-clinic-box-and-the-graphs)).

## Corrected faults

Most of these were in Open Dental, too. What an administrator or staff should look at because of one is in [What to look at after the update](#what-to-look-at-after-the-update).

### Insurance estimates and benefits

- **A deductible is taken once.** A single code's own was asked for with every procedure of the year, and a lifetime deductible every year again. *Example:* $100 general and $50 for D2740: the second crown took the $50 again.
- **A deductible that is partly used** counts with what is left. Of $100 with $60 used, the next estimate took $0; now $40.
- **What the insurance paid comes off the right limit:** of a code group, of the person beside a family limit, of a yearly beside a lifetime limit, and of a family limit over its own period.
- **A limit on one kind of service** no longer hides the plan's yearly maximum, or takes its place in the Account, the Treatment Plan, sheets and Treatment Finder.
- **Two maximums,** one without a category and one on General, both count, and the one with less left decides.
- **An empty limit or deductible** no longer hides the real one.
- **A patient's own maximum, deductible or percentage replaces the plan's** everywhere for the same procedures and period.
- **Orthodontics with a limit of its own** stays out of the general maximum in the estimates and the boxes alike.
- **The insurance boxes, Insurance Remaining and Treatment Finder** show what the estimates go by. Treatment Finder also takes off what is pending on sent claims, and counts everybody of the family.
- **An adjustment to insurance benefits** uses up a lifetime deductible for good.
- **Edit Benefits:** Save no longer deletes a second benefit of the same kind, Delete takes the one that is selected, and a waiting period in years stays as long as it is.
- **An estimate that you typed in** counts for the second coverage too.
- **A plan shown for another date** has the whole insurance box as of that date, and the discount plan's box, too.
- **A limit or deductible whose coverage level is "None"** is shown. A deductible for a code group or a code names it.
- **Canada:** the estimates of a procedure with labs count what was paid this year, and each lab once.

### Appointments and schedule

- When Open PMS stays open overnight, the small calendar beside the schedule marks the new day as today. It went on marking the day before until the mouse moved over it. The schedule itself stays on the day you left it at; click **Today**.
- A move that is refused or cancelled no longer changes the appointment's procedures, breaks it, or changes the patient's status or first visit date.
- Edit Appointment asks its questions before it saves; No leaves everything as it was. Deleting asks missed or cancelled first.
- Saving an appointment that starts under another one keeps its length and place. It was cut to five minutes. Sending one to the Unscheduled List keeps its length too.
- A new procedure in Edit Appointment gets the clinic, provider and hygienist that the window shows, with their fee.
- "Est. Patient Portion" follows one rule, that of the schedule. It jumped after a click on a procedure.
- Missing an appointment with several prepayments no longer moves too much to unallocated prepayments.
- A new planned hygiene appointment keeps the provider you chose. Another provider chosen on the pinboard goes to the procedures too.
- Remove Procedures deletes only planned appointments that are left with no procedure.
- Blockouts: a paste that meets an overlap pastes none; an edit with wrong times no longer deletes others; one that is also in other operatories can be dragged and resized; one whose type was just added on another computer no longer ends the program.
- Schedule: a holiday stays when a user who is limited to clinics uses Paste or Repeat; two people with the same name or abbreviation have lines of their own; the day you chose stays chosen; a note or holiday keeps its clinic.
- The search finds a provider who changes the operatory during the day in the right one, and no longer stops at an appointment that runs past midnight.
- The week view shows another computer's change on any of its days at once.
- The production of the day and the providers' time bars leave out an appointment of another day on the pinboard.
- The mark [V] checks the enrollment also when no appointment shown has a plan. The bubble colors the insurance by the plan's own carrier.
- Unscheduled List, Planned Appointment Tracker and ASAP List: the status by its name, the hygienist of a hygiene appointment, no disabled recalls, appointments that never had a date, and the same row selected after an edit.
- Lab Cases: a last day that is not a date is refused; the day after the last one is no longer listed.
- Update Provs on Future Appts goes on after one that it can't change, and names it. For an operatory that was only just added it says so; it stopped with an error.
- Combining operatories moves completed patient notes too. A recall appointment refused for the specialty is no longer left in the unscheduled list.
- An appointment from the Unscheduled List no longer keeps the "asked to arrive" time of its old day.
- Edit Day: No to "Overlapping provider schedules detected" and then Cancel leave the day as it was; the refused times were saved with it. When the day can't be saved as you choose another clinic, the window stays with the first one; a note or holiday added then went to the other clinic. It opens also when an employee on that day no longer exists.
- Set Appointment Type no longer adds procedures the appointment already has.

### Patients, family and recall

- **Select Patient:** Enter after the last letter searches first and then opens. The pages skip no one and show no one twice, and Next 40 works without "Refresh while typing".
- **A Social Security number or birth date shown as a mask** never replaces the patient's own, from a form, an import file or a window.
- **Letter merge** no longer mixes two referrals or two treatment plans of one patient, or the data of two computers.
- **Postcards, labels, e-mails and texts** of the Recall, Confirmation and Reactivation lists come in the order of the rows on the screen, and the rows you chose stay chosen.
- **Recall List:** the number of reminders and the choice of the letter agree; each day and way counts once. A recall without an appointment is listed. Carrier Name shows the primary insurance first.
- **Reactivation List:** contacts since the last visit count, days between contacts are whole days, a broken appointment no longer keeps a patient off, and "All" shows patients who were contacted before too.
- **Confirmation List:** each e-mail comes from the patient's own clinic, not from that of the first one chosen. An appointment that somebody else has just deleted no longer puts a family's appointments into the next family's message. Each stands in the list once and is marked
  as e-mailed or texted only when its own message was sent; when it was sent and the mark could not be saved, Open PMS names the patients.
- **Merge Providers** no longer changes the referral on claims. **Merge Referrals** also moves claims, procedures and commlogs, and counts each patient once.
- A new family member no longer gets the patient's e-mail address, or in Add Family the member's before secondary provider. Add Family says when somebody has only one name and would not be added; they were left out without a word.
- Clones can be made and synchronized for a patient who has an e-mail address. Imports no longer stop halfway at an address that another patient has.
- Moving a guarantor to their own family, Set as Guarantor and combining two families keep the family's notes.
- Saving a note no longer puts back an older copy of the patient's other notes.
- Setting a patient to Deceased deletes the future appointments only when the save goes through. Cancel also undoes a changed relationship.
- A popup that is on pops up. A family that leaves a super family sees each popup once.
- Provider setup, Reassign: a patient keeps the provider they saw most.
- Referrals opened for one procedure use the row that is shown. A referral that is a claim's referring provider can no longer be deleted.
- Paperless Technology: what a patient filled in is kept when it can't be saved, and an import no longer changes the birth date or gender.
- The Family module opens for a patient whose discount plan, field definition or super family's head no longer exists. A discount plan ends as soon as the patient is opened with insurance.
- Two patients without a birth date and with the same name are no longer taken for one another.
- Messages that name a place in the menu name the right one.

### Treatment plans and procedures

- Opening Sign TP and saving no longer invalidates or erases a signature, and one that the patient made elsewhere meanwhile stays. On a computer that writes decimals with a comma, signatures no longer show as invalid.
- Make Active followed by Cancel no longer leaves two active plans. Setting a priority no longer takes procedures off a plan.
- Near the annual maximum, a discount plan's discounts follow the order that the plan shows.
- A plan opens also when its presenter, or the priority of a procedure, no longer exists.
- Email with no treatment plan chosen says so, as Print does. It ended with an error.
- Saving the active plan no longer marks a completed visit of a multi-visit procedure as inactive, which let its claim go early.
- **When the date box of the Chart holds no valid date,** the program says so, and nothing is entered or set complete. It took today's date.
- **The fee of a new procedure** is that of the visit's clinic, of the provider entered, and of the day it was done. A missing provider is replaced by the default one, where the entry ended with an error.
- Edit Procedure: Cancel puts back Do Not Bill to Ins, an adjustment that was there before, payments, claim dates and the first visit date.
- Edit Procedure opens for a procedure without a code, or with an old tooth range, and a save keeps its tooth, surfaces and range.
- Old entries whose clinic is stored as a number below 0 open again.
- Set Complete in the Chart sets the first visit date; a broken appointment does not.
- Orthodontic cases: estimates use the case's own schedule, and a debond no longer changes the banding date. A bracket, wire or elastic whose specification is gone is drawn in gray, where the Chart stopped with an error.
- Screenings: a planned sealant that is completed gets its default note and estimate.
- Grouping procedures of several visits no longer sets claims to In Process when nothing is in process.
- The sales tax of a completed appointment has the right date and clinic, and Apply Sales Tax adds it once.
- The Chart opens for a patient with an old procedure whose code is gone.

### Claims

- **Edit Claim:** OK no longer undoes what happened to the claim while the window was open, such as Sent, Received or the payer's claim number, and Mark All Received no longer sets a payment that has just arrived back to 0.00. The window says so, shows the claim as it is now, and
  keeps what you typed. Edit Claim Procedure, Edit Insurance Payment and an insurance adjustment do the same. When a claim could not be sent, nothing says it was.
- **Entering a payment** on a claim that somebody changed since you opened it, with another payment for example, shows the payments that are stored beside what you typed. For By Total and Supplemental you say whether yours is another one. An ortho auto procedure that was just paid is not set to 0.00.
- Mark All Received leaves a Canadian lab that is received or supplemental as it is, with the date of its payment.
- **Attachments** are added, cleared or commented without saving the whole claim. From the Account, Select Image lists the images of the claim's patient. When they can't be saved after the clearinghouse took them, the program says so.
- **A filled-in PDF form** attached to a claim has what was typed or ticked in it. A text file is taken too, and a PDF that can't be attached says why.
- **A claim is held, with the reason,** when a name, a procedure code or an address that the payer needs is missing, or a tooth range names no tooth. An old range such as "1-4" goes out with its teeth.
- After the first insurance's claim was received, the estimates of the next insurance are worked out again.
- A payment row keeps its dates, and its allowed amount can be cleared.
- The UB04 counts what another coverage paid once. The 1500 form no longer breaks at a range of primary teeth.
- A claim form leaves an unknown date empty. It printed 01/01/0001. Its background prints whatever the ending of the file's name is.
- DentalXChange's check gets the teeth, surfaces, diagnoses and marital status, and each claim is checked with its own clearinghouse and clinic.
- Automatic ortho claims take the provider and clinic of the first banding. A refused one names the patient and takes back its procedure, and each procedure has one estimate.
- Edit Insurance Payment asks before it closes without Save when a card was run in it. The card company's answer was lost with the note.
- Insurance Payment (EOB): several claims moved up or down together keep their order. An order that can't be saved is said.
- Splitting a claim keeps the totals of both claims right. A payment that you typed into one of the selected procedures has to be saved first, and the program says so.
- The perio chart attached to a claim marks the implants of the claim's patient.
- Attachments through EDS go with the claim's own subscriber, also a secondary claim's.
- Refusals and questions show all their lines.

**Sending with Legacy Open Dental claims on:**

- **Every connection:** a claim is marked sent only when it went. When the answer is lost or unclear, the program says that nobody knows, and asks before it sends again.
- **Renaissance:** claims can be sent again; the program stopped with an error for every one.
- **MercuryDE and Denti-Cal:** the next send no longer sends a failed batch's claims a second time, and no report is imported twice.
- **ChangeHealthcare (WebMD)** with one export folder for several computers: one computer sends at a time.
- **Clearinghouses whose own program picks up the claim file:** a file that could not be written whole is removed, and claims without a file stay waiting.
- **What is sent:** no empty license numbers, telephones or addresses; the place of service of the claim itself; the code and the amounts that belong together in medical and institutional claims.

**Electronic EOBs (ERAs):**

- An ERA with several payments in one file, or made of several parts, shows each payment.
- An amount or a date that can't be read is empty and named, never 0.00. Such a payment is not posted by itself.
- Nothing is lost behind a part of the file that Open PMS does not expect.
- A payment typed by hand no longer makes an ERA with another amount count as entered. A second payment for a claim is a supplemental payment.
- A procedure without a line in the ERA begins with a blank allowed amount, not with $0.00. A $0.00 that the ERA tells stays.
- The claim's totals are right when you type another amount into the row of a transfer. They kept the difference.
- A blank allowed amount no longer counts as -$1.00 when an ERA is compared with the claim. So an older one whose payment was typed by hand can show as entered now, where it was open.
- Lines for a claim that was split off are not posted to the first claim, and a claim that the payer split counts once all its parts are entered.
- A claim is marked as matching only when its fee is equal to the ERA's.
- The columns are in view at every zoom.
- The payment window begins in **Allowed** or **InsPay**. It began one column too early, so that a number typed at once stood in **Deduct** or **Allowed**. Include Writeoffs keeps what you typed.
- The claims keep the order you sorted them in. A note that can't be saved keeps the ERA open.
- When Batch has made a payment that it can't open, it says so, and where to finish it.

### Insurance plans and fees

- **Edit Insurance Plan:** picking or making a plan no longer changes, empties or deletes another person's plan. A new plan keeps the benefits, substitution codes and "bill to insurance" overrides. Cancel leaves nothing behind.
- Insurance Carriers can be searched by name and electronic ID again.
- Combining plans keeps the overrides. One that somebody else just combined or deleted is named.
- **Global Update Fees** uses each plan's own exclusions, and a procedure completed while it runs keeps its fee. **Fee Tools, Copy** no longer leaves a schedule without fees when it is cancelled.
- **Allowed fees saved with an insurance payment:** only what was allowed for a procedure is saved. A total payment put $0.00 there, and a payment taken back put amounts below zero.
- **Fees in Procedure Codes:**
  - Clearing a fee while a provider is chosen no longer deletes the clinic's fee for all providers.
  - With "Fees as of" another day, a fee you clear ends on that day. It was gone for the days before, too.
  - One duplicate fee no longer costs you the others you typed.
  - When Edit Fee Schedules hides the schedule that is shown, the fees of the next one are there. Its column was empty.
- **History of electronic benefits, Import** takes only the family's benefits from another dependent's answer.
- **834 import:** nothing is changed when the group number, filing code or employer differs, and the result lists it. A file without a group number no longer empties the plan's, and deleted patients are not taken for a member.
- **Trojan:** a line without an ID no longer takes patients off their insurance, incomplete lines are skipped and counted, and the report of plans about to be deleted names the patients.
- Dropping insurance numbers the plans that stay again. Insurance Verification List shows plans and patients that were never verified.
- Hiding a fee schedule says so when plans use it. Edit Fee Schedule Group stays open when you answer No to deleting the group. An eligibility answer with a date that is none opens.
- Plans of a patient who no longer exists can be saved and dropped.

### Account, statements and card payments

- **Late charges** count adjustments, whole payment plan charges and every family on a super family's statement. A plan between two families gets one late charge.
- **Repeating charges** that are quarterly are charged every three months; it was every four. Quarterly and yearly ones end with their stop date.
- **A dynamic payment plan takes off the account exactly what it charges,** also with payments of another family, on adjustments, and with a guarantor of another family.
- Recalculating a plan with a down payment spreads the rest over the right number of payments. Printing before OK no longer adjusts the account twice.
- **Overcharged Payment Plans** lists only plans that charged too much, and Fix no longer takes back a charge that was right. **Close Payment Plans** closes a plan that is paid to the cent, with its recurring card charge.
- **Edit Multiple Repeating Charges** does nothing when an amount or a date is mistyped. Such an amount counted as 0, and every charge of the code could become free. The question before it now names the number of charges and the amount before and after.
- **A mistyped amount, number or date is refused** in more places, where it counted as 0 or as no date: Billing/Finance Charges, Update in Add Multiple Adjustments, a card run from the payment window, Amount Override in a payment plan, Ortho Auto Fee in Edit Insurance Plan, Send QB in a deposit, and the ortho placement
  date in the Account.
- Edit Payment Plan, Create Schedule: when the plan's date is in locked time, the old schedule stays in the window. It was gone after the message.
- **Edit Multiple Repeating Charges** does nothing with an amount or a date that is mistyped. Such an amount counted as 0, so every charge of the code could become free. The question before it now says how many charges change, and from which amount to which.
- Billing/Finance Charges does not start with a billing charge or a number of days that is mistyped. The charge counted as 0.
- A payment plan's charge that somebody else has just deleted: Edit in the Account says so. The program ended.
- Edit Payment Plan, Create Schedule: when the plan's date is in locked time, the old schedule stays. It was gone from the window after the message.
- **Edit Payment asks before it saves** when more would be paid on a procedure, an adjustment or a payment plan charge than is left on it, for example since a payment for it was entered on another computer meanwhile.
- **Money that is on no charge** pays the same open charges on every computer.
- **A second card charge or a refund** is a payment of its own. It replaced the first one.
- **A card company's error is no longer taken for a no,** and an approval of a part of the amount no longer for a decline.
- **PaySimple** gives back the whole payment and says so first. A void or refund never changes a saved card.
- **A saved card's new expiration date** is saved only when the card processor has taken it.
- **A payment that is marked for a recurring charge later** counts for the card you choose. The card was charged again for the month.
- **Voids stay out of old deposits.** An insurance payment that is refused leaves no stray deposit, and a deposit is no longer made twice.
- **Statements:** dunning messages set up for "All" clinics are on them again. The balance and the amount in the e-mail are those of the statement. End dates stay when several are changed at once.
- **Cancel while statements are made or sent** stops the run on the server also in its first moments. The window said that it had not started, and the run could go on.
- A statement that was e-mailed and could not be marked as sent: the window says so and stays open for Save. A receipt or walkout that could not be made is not left in the account as sent. Closing the Billing List says how many unsent statements still wait to be printed.
- **Export as CSV:** a quotation mark no longer breaks the row, and each export is an entry of its own in Images.
- An amount typed with a comma counts, in Billing Options and in finance and late charges.
- The Account lists a completed lab fee whose procedure was deleted. "(split)" stands only where a part went elsewhere.
- **A payment, a statement or another command that waits for the family's aging** is not done when another patient was chosen meanwhile. It opened for that other patient.
- Edit Payment and other windows open when a plan's procedure or its code no longer exists.
- Add Multiple Adjustments, Detach, CareCredit's errors, X-Charge's reconciliation and Credit Card Manage each act on the right ones.
- Add Multiple Adjustments stays open when Save has nothing to add, for example after No to a remaining amount below zero. It closed as if it had saved.

### Chart, medical and forms

- **Importing a form** stops the right medication, allergy or problem, keeps problems with a comma in their name, and adds nothing twice. A form that says both None and an entry stops nothing.
- **A Yes on a medical history sheet** is stored also when the allergy or problem is hidden, renamed or removed in your list.
- **Reconcile** finds what comes without a code by its name and lists what it doesn't know. Such an entry went on another medication, allergy or problem, or was left out.
- **The summary of care** has every allergy, problem and medication of the chart, also without a code, each with its own status, and says "None recorded" where the chart has none.
- **Lab Orders:** a result keeps up to eight decimal places, has only its own notes, and an order no longer replaces another with the same number. A newer result replaces the older one.
- **Clinical decision support:** "at least" and "at most" work, and a rule with several conditions asks for all of them.
- **Prescriptions:** one that was not printed is not marked as printed. One deleted or ended at DoseSpot ends here too. Directions that are too long are whole in Patient Instructions.
- **Signatures stay valid** when the text has an emoji, and on a group note with one procedure twice.
- **Signed notes and commlogs** are no longer changed by Database Maintenance.
- Editing an allergy whose definition is hidden keeps it. Save keeps a smoking status that is not one of the box's eight.
- Progress Notes: no line is cut at 125%, 150% or another zoom; eForms stand with the sheets; the search finds a clinic by its name; a lab case or lab fee whose laboratory or procedure is gone is shown.
- Planned appointments are looked up for the patient shown. "Broken Appts" counts the same in every view.
- Perio Chart: "skip" on an older exam keeps its skipped teeth, and a new exam after a conflict has all readings.
- Referral letters name the provider who did each procedure. A consent form for chosen procedures lists only those.
- Screenings: Delete in a new one no longer deletes the one before, and each person has a sheet of their own.
- Dental school: a deleted course's evaluations are back, new students get a fee schedule, and changing the group for students moves the existing ones when you say so.

### Images, sheets and eForms

- A patient whose image folder can't be used no longer shows the last patient's pictures. Images in a very long path, or with a long name or a symbol in it, open.
- An X-ray taken without the capture window that comes after an automatic log-off is kept for the patient it was taken of. It was lost, or could go to the patient shown by then.
- A scan of several pages that can't be saved is no longer deleted. It stays on the computer until you close the program, and the message says from where to import it.
- A note or signature on an image that could not be saved no longer looks as if it were when you cancel.
- An image that could not be deleted stays on the screen and in its slot. A mount shown on a sheet can't be deleted.
- Two files whose names differ only in capitals are one image. Deleting the second took the file of the first.
- AI findings stay on their teeth when an X-ray is moved, turned, flipped or retaken.
- Text, lines and the Eraser find only what is on the screen. A text with a semicolon shows whole.
- Texts and measurements have the right size at 125% and 150%, and the toolbar at every zoom.
- DICOM X-rays outside a mount print in letters, forms and e-mails, and go to a claim with the filters saved for them. An ordinary image is no longer darkened on a claim.
- eForms: a form signed after a phone number was typed no longer opens with "Invalid Signature", a form in the patient's language has their name in it, and a deleted field no longer comes back.
- eForms: a form with a label or a medication list that can't be read opens, and can be filled and saved; the label shows as plain text. The window ended with an error and could not be closed. An address or a name with "&" in a label was enough.
- Sheets: Print, PDF, E-mail and To Kiosk ask before writing over changes of another computer. A clinic's own picture shows on the screen.
- Edit Points, letters that quote an exam sheet, lab slips of a deleted lab case, and layouts with a changed slot work as shown.
- Letter Merge: when Word refuses to open, print, save or close a letter or a template, the window says so and stays; the program ended. A letter that was printed has its commlog, also when Word could not close it.
- Sheet setup: Cancel on a check box with a value such as Male or Female leaves the value as it was. The one clicked last was saved with the sheet.

### E-mail, tasks and alerts

- Hiding an e-mail that was sent or received works again. One whose sending failed can be changed, saved and sent again.
- A message that could not be saved is downloaded again, whole.
- A reply quotes the received message as it was written, and a plain e-mail stays as it was typed. A picture has to be in the e-mail pictures: bring it in with the picture button, Import.
- Names, addresses and texts with special signs are filled in as they are. A field without a value leaves nothing in its place, such as `[DueDate]` for a patient without a recall.
- Without the image folder no attachment is written beside the program.
- Tasks: a refused save loses nobody's marks, a reminder on the 31st goes back to that day, a finished repeating task is not made again, and one task pops up once.
- A task about a patient or appointment that no longer exists opens and says so. Two lists that are each other's parent no longer close the program.
- Several equal alerts, shown as one, count as read only when all of them are.

### Time cards and accounting

- **Overtime Adjustment typed by hand** was counted a second time by Calc Weekly. *Example:* 46 hours worked, 5 moved to overtime by hand: the program paid 11 hours of overtime, and now 6.
- **Rate 2 and Rate 3** hours of days with three or more clock events, and of days with long breaks, are right.
- The last day of a pay period that begins a new work week is no longer counted in the week before.
- Export ADP: a comma in a name no longer moves the hours by a column.
- Manage Time Cards: after a calculation or Clear the same employees stay selected. When somebody else had added or hidden one meanwhile, others were.
- Editing a rule of a hidden employee no longer makes it a rule for All Employees.
- Edit Employee: after the message that a name is missing, the next Save saves everything you typed. It was lost without a word.
- Print All prints every page of a long time card. Clocking in at another place after a break works.
- A transaction needs a date and at least two entries. The journal and Edit Reconcile keep the order of entry.
- Edit Transaction opens when the reconcile, deposit, payment or invoice is gone.
- Balance Sheet and General Ledger: the result of earlier years is always there, and the opening balance has the right date.

### Reports with other totals

- **"All" providers and "All" clinics:** Adjustments, Write-offs, Appointments, Broken Appointments, Hidden Payment Splits, Outstanding Insurance Claims, Payment Plans Overcharged, Procedures Overpaid, Incomplete Procedure Notes, Treatment Finder, Insurance Payment Plans Past Due, Referral Analysis, Procedures, Presented Treatment Production, Aging of A/R, Insurance Aging.
- **Rows whose patient, code, plan, provider or clinic no longer exists** count, with a blank or "Unassigned", in the reports with an amount.
- **Production and Income:** a day counts the same as in the month. Scheduled production stands under the clinic of the procedure. Preauthorizations attached to a check by mistake are left out.
- **Provider Payroll and Net Production Detail** count the whole write-off that was entered "by total", and a procedure once.
- **Write-offs from claim snapshots** are taken off once where a claim line has two.
- **Payment Plans, Unearned Income and Receivables Breakdown** use the plans' own amounts, taxes and credits.
- **Insurance Aging** no longer takes a payment dated after today off twice. **Custom Aging** and the graphs follow the same rules as the aging.
- **Capitation Utilization** takes the fee of all units, so the co-pay is right.
- **Eligibility File, Encounter File and Raw Population Data** have other contents than before: finished procedures only, the whole last day, and the race in words.

### Reports, other corrections

- Names are whole for patients without a middle initial, and rows that are equal always stand in the same order.
- A search text with an apostrophe works. A line break in a cell no longer breaks the row in an exported file.
- Patients - Raw: several conditions all count, "<>" leaves out all the values, and a patient without a birth date meets no condition on it.
- Laser Labels include the last insurance company of a range, and patients without a middle initial.
- Birthdays: a patient born on February 29 is listed on February 28.
- A report has as many pages from a screen at 125% or 150% as from any other.
- Statistics and Dental Sealant Measure keep people of one name apart.

### Setup and the program itself

- A failure of the server while you sign in no longer closes the Patient Dashboard for good.
- A setup list or the Chart that is only opened no longer saves the order of its rows. A setting changed in one window reaches the other computers at once.
- **Automations:** Insurance Not Effective is met only when the primary coverage has not begun or is over. "Equals" no longer tells capitals apart. A patient without a birth date is no longer 0 years old.
- Recall Types, Podium Setup, Preferences and Time Card Setup open or close again where something they name is gone.
- Auto Notes: Import with a file that is something else says so; the program closed. Insert puts a prompt where the cursor is, also right before the last character.
- Hidden clinics of a user, a provider or an alert subscription stay when the window is saved. A new clinic's own settings are the new clinic's.
- Program Links: Hide for Clinics works on a link that is only being added, and an empty Location ID stays empty.
- Quick Paste Notes stay where you put them. A renamed patient field keeps its column. A county's name can be corrected.
- **When the program stays open all day,** closed windows give back what they took from Windows.
- **Screens at 125% or more:** frames, scroll bars, the last column of lists, menus and explanations are whole.
- **A computer that goes off in the middle of an update** gets the files of its release back at the next start.
- **The setup renews the updater** also on a computer that got its version by an update. The old one stayed there, and only the setup's log said so.
- The Audit Trail has one line for one thing, none for what nobody changed, and the lines of one second in their order.
- **Other programs:** DemandForce's file is written whole and in the practice's time, TigerView and Trophy no longer file an image in another chart, and a label for a plan without a carrier says so.
- On a computer in another time zone than the practice, insurance payments can be entered, and times are the practice's.

### Smaller corrections, by window

**Appointments and lists**

- Other Appointments and the pick list of unscheduled appointments: the status by its name; the chosen appointment stays chosen. Communications of one day are in the order of their time.
- Closing Edit Appointment without a change no longer loads the whole schedule again. A custom field that was stored twice shows its first value.
- Recall List: one recall that somebody else deleted no longer keeps the others from getting their status. Commlog for several patients enters nothing when you delete the entry. The list's report shows a year as 12 months. E-Cards say when they can't be sent.
- Reactivation letters set the status of patients who had none. ASAP List shows the carriers.
- A/R Manager: History shows the message and the account of the line you click, with the guarantor's clinic and hidden clinics. Restricting several accounts restricts all of them. An account that was placed with the agency already is not placed again without a question.
- Database Maintenance keeps the order of planned appointments that shared a place.

**Family, referrals and insurance**

- Edit Referral Attachment keeps the note, dates and status you typed when you change the referral, and lists the slips of the referral that is shown.
- The row Guardians has no stray comma. View DOB and View SS# are in the right-click menu once.
- The super family's list leaves out patients who were merged into somebody else, and turning it off keeps the patient shown.
- Discount plans: a subscription without an end counts, and of two the first one made is used. Unused Auto Deposit Accounts, Task Categories and Operatory Types can be deleted in Definitions.
- Insurance Remaining opens for every plan and lists every limit by a number of services. Insurance Plans with more than 200 plans shows the first 200 in the order chosen.
- Edit Insurance Plan: a changed carrier keeps its tax ID and ERA settings, "last verified" can be set for the first time and is no longer that of the plan before, and a removed plan is said to be gone.
- Edit Insurance Plan, Pick from List: a plan picked for a patient who already has one keeps its own filing code and orthodontic procedure; those of the plan before went into it. The plan you chose stays chosen when you change what is searched for.
- Edit Insurance Plan: saving no longer empties a RxBIN or orthodontic fields that the window does not show, and a carrier picked from the suggestions no longer replaces an address or phone typed after it.
- An insurance company needs a name. Two companies or categories at the same place keep their order. A deleted clearinghouse is no longer the one for eligibility checks.
- Appointments show the right plan at once after a plan is changed, picked, imported, moved or dropped. Changing plan types in bulk removes their blue book data.
- Insurance Verification List: "Assigned to" always names the user, and the hours available go by the right number of days.
- Request Electronic Benefits says what is missing. The request for a dependent has no empty group number, and the older DentalXChange request has the right subscriber and relationship.
- 834 import: the filing code is kept, importing twice makes no second plan, a company without a name is not imported, and a member without a birth date no longer stops it.
- Insurance History: a date that an eligibility answer changes is in the Audit Trail.

**Procedures and treatment plans**

- Manual on an orthodontic repeating charge links the procedure to the ortho case. Auto Ortho Claims shows the practice's months for a new chart. Edit Ortho Case lists visits by their days.
- Procedure Codes, Import: a code listed twice is added once, and one with a text that is too long is left out and listed.
- The columns Declined and Chose show for every patient with a declined plan. A plan's note is gone when no patient is selected. Procedures of a white priority are written in black.
- The plan of unassigned procedures is known in a translated program. Dropping a discount plan brings the insurance columns back.
- Group Note shows a lingual Class V as L5 and the fee of all units. A tooth range is named whole in the Audit Trail.
- Canada: a procedure that may not be deleted keeps its lab fees.
- The Patient Dashboard says when it could not be refreshed, and shows nothing of the patient before.

**Claims and ERAs**

- A new procedure no longer makes second estimates for the planned ones. Send dates and "Claim sent" are written only when a claim went, and a claim sent from the list gets its first date of sending.
- Edit Claim: qualifiers of dates are listed once, a row whose procedure is gone no longer stops the window, and a claim that somebody deleted or whose patient is gone is said to be so. Two people's changes of one claim both stay.
- Deleting a procedure, an ERA or a filing subtype no longer ends with "Not found" or a like message.
- Finalize Payment finds carriers typed in small letters. A payment whose type is gone asks for another. Attached claims keep their order.
- New Claims says which attachments could not be put on a claim, and New Claim, Other opens when a family member's plan is gone. Procedures Not Billed names the patient of an error, counts all claims it will make, and makes the secondary claim of a patient who has the primary one.
- Printing: claims printed before a printer failed no longer show as waiting, all mailings are recorded, and the Audit Trail names the print first.
- A claim that could not be checked is not sent, and neither is a DICOM picture whose crop can't be read put on one. A narrative that could not be changed at DentalXChange is said.
- ERAs: a preauthorization is found for its ERA, Auto split leaves what is unclear to staff, a missing payer's address stays empty, each provider adjustment has its own reference, and Auto Process names whose claims were not entered.
- An ERA's long check number is whole in the payment's note. Remarks that you type are never saved without their end when they are longer than 255 characters; the payer's own are shortened at a word.
- Medical claims name an outside laboratory as the purchased service's provider. Trojan's newest benefits are kept.

**Account, payments and accounting**

- Go To, a payment, a plan or an alert of a patient who no longer exists says so.
- A card is never run for a payment that can't be saved: the lock dates and the date limit are checked first. A void is recorded also when its payment can't be saved yet, and a debit return at X-Charge is a refund.
- A PayConnect or PaySimple charge is not lost when its receipt can't be printed or its card can't be saved. The receipt of a saved card shows the card's last four digits. Amounts read as money.
- Saved cards: one that the processor refuses to delete stays, one with the same last four digits and another year is another card, and one of Global Payments V2 can be changed where another card program is on. An insurance company's card is not offered for saving.
- Edit Repeating Charge saves for a patient without a billing cycle day, and a charge without a stop date counts as active. Changing an amount for many patients includes charges without a start date.
- Payment plans: printing an unsaved dynamic plan stores nothing, removing production keeps charges that are paid, a plan in locked time stays locked, and a new plan suspends an account that Transworld collects.
- Unearned Income counts everybody's payments. A completed procedure with a quantity of 0 counts with its fee. Service Date View has the write-off of a capitation claim, and each person's own part of a plan.
- An adjustment of $0 can be saved by who may enter it. Several adjustments of one day keep their order. The Audit Trail names the plan and charge that was changed, and no longer has the text of a repeating charge's note.
- Statements: the stored copy can be deleted, and the reason is said when it can't. Several statements stand in the order in which they were made.
- A deposit slip with one insurance check and patient payments is not treated as the check's own deposit. A saved card belongs to the clinic whose account at PaySimple knows it. CareCredit's payment type can't be hidden.
- Electronic Billing: Clear takes a clinic's stored sign-in away. "Show completed payment plans" leaves "Entire Family" selected.
- A payment linked to a locked reconcile can't be moved to another account. A moved one is named with the new account. A payment on a deposit keeps its accounting entry.
- The graph of accounts receivable computes the running month each time.

**Chart and medical**

- The Delete key in Progress Notes deletes only what the menu offers. The first patient after the start is shown as the first chart view says.
- Exam Sheets, Add takes one at a time. Dates that fill themselves in at Amendments are saved. A wrong tooth number of an ortho prescription is named.
- Tobacco use: a medication to stop smoking stands under Documentation. An order, encounter or prescription needs a date.
- Prescriptions made from a template are in the patient's medications also after Cancel. When one can't be written into the medications, the program says so. A clinic's new DoseSpot ID is kept.
- Medical Labs: a clinic without a lab account number has no labs of its own, and account numbers can have letters. A lab without results can be deleted. One without a status is shown without one. A result that two laboratories worked on shows both.
- Reconcile: "Other" entries show their text, and one taken off the list can be put back. A medication that is marked completed, or has no start date, says so.
- Summary of care: allergy types have their own codes, vaccines that were refused are not "Completed", height and weight have their decimals, and it is made also when a list entry is gone.
- EHR Settings: a default encounter or pregnancy code that is not one of the recommended ones is shown, and Save keeps it. The window showed "none", and the next Save stored that.
- EHR patient list: the first and last day belong to a range, medications of electronic prescriptions are found, and nothing without a date is in a range. Measure Events has the events of the last day.
- Vaccines whose list entry is gone are shown and can be corrected. Importing medications skips none.
- Screening groups list the patients in the order they were added, and save only what was changed.
- Dental schools: a typed overall grade is saved, and a requirement or a grading scale in use stays right.

**Images, forms and e-mail**

- Mounts: a slot stays inside the mount when it is dragged, one that was deleted elsewhere is said to be gone, and pictures of the same time keep their order.
- Pearl gets every X-ray of its category, as an ordinary picture. AI findings without a place no longer stop the others.
- A lab's PDF without a patient is kept with the practice's images. A PDF or letter whose save fails leaves no empty document.
- eForms: a list stored as plain text can be opened, a required box is not asked for after None, two page breaks in a row are not saved, and Add in a medication list works.
- With images in the database or in cloud storage, sheets, blank forms and e-mail pictures work.
- E-mail: the search looks through the dates typed and in the chosen mailbox only. A picture in a folder of its own is the one sent, and missing ones are named. A template inserted over an HTML message is sent as it shows. From can't be typed in for a sent message.
- Direct messages: a summary of care goes along when the message is moved. One whose patient could be two people waits for you to attach it.
- Native Hawaiian or Other Pacific Islander is named as that in files, messages and exam sheets.

**Tasks and commlogs**

- A filter keeps the list you chose, a refused Reply sends nothing later, Delete of a new task leaves no copies, and a task history opens for tasks without a priority.
- A closed Tasks window no longer goes on reading. A finished repeating reminder of an archived list leaves no copy. A yearly reminder of February 29 comes back in leap years.
- Audit Trail: a deleted task has its list's name, and lines name patients by number.
- Closing the program saves only the commlogs you changed. A referral that is not added leaves no commlogs behind.

**Time cards, supplies and maintenance**

- Edit Clock Event refuses hours it can't read and more overtime than was clocked. Pay periods can't lie inside another. Printed cards show the week of January 1 as one.
- Supply Orders: a quantity you type no longer undoes a price that somebody else has just changed. After a click on Show Received the items of the order before are gone from the list. They could still be changed and printed, which ended with an error.
- Supply counts: resuming an interrupted count sets the number on hand. Repair Stock from Ledger corrects an older one. An order that is not placed is printed as "pending".
- Raising an adjustment of the stock, or copying a schedule, twice within ten minutes after a lost answer does it once.

**Reports**

- Receivables Breakdown and Service Date View have old entries without a date. Totals of old amounts with parts of a cent are rounded once.
- Production and Income has the clinics in their order. Net Production Detail has no Clinic column without clinics.
- Reports name all carriers, providers and codes of a row; turn on Wrap Text to see them. Custom Aging has names without empty quotes.
- Outstanding Insurance Claims with a blank last day shows the claims until today. New Patients lists a patient once. Payment Plans Past Due counts capitation payments.
- Graphic Reports: a new patient counts once, only completed procedures count as broken appointments, and periods end on their last day.
- Incomplete Procedure Notes finds procedures and appointments that it left out. "First" and "Last" in Treatment Presentation Statistics are the plans made first and last.
- An end date before the start date, or nothing chosen in a list, is said.

**Setup**

- Combining, hiding and deleting in lists: new entries go last, two entries at one place keep their order, and a filing code, a county or a tracking status in use can't be deleted.
- The default procedure buttons and auto codes have the right codes after a reset. A required field's condition is kept when its second value is refused.
- Preferences: Hide Due Now stays ticked, codes that don't exist are asked about before the save, and Lock Date is empty when there is no global lock.
- Edit User: DoseSpot IDs of clinics that the window does not show stay, and one of a user who no longer exists can be used again. A refused save of a provider keeps the future schedule.
- Users hidden, shown, unlocked and copied, user groups and each change in Global Security are in the Audit Trail. What was printed is named there with its patient, once.
- Audit Trail: with an empty or wrong date it asks for the date. Long texts can be typed in Edit Setting. A progress window that can't be stopped closes when its task is done.
- The setup of PDMP (LogiCoy) and of the card companies says what went wrong, and which stored credentials could not be read.

## For administrators

### Before the update

- **The server:** the OpenPMS API server of this version runs, and every computer has its address and a certificate ([set up the OpenPMS API](../how-to/set-up-the-openpms-api.md)).
- **Windows accounts:** every user who signs in is linked to an active account of their own, and two administrators have started Open PMS once in their own Windows session ([how](../how-to/link-users-to-windows-accounts.md#show-that-it-works)).
- **Permissions:** go through [Who may do what, and rules](#who-may-do-what-and-rules). Look at the clinics that are ticked for each user who is limited to some.
- **Clearinghouses:** no connection is set to the format 4010.
- **User Query and report files:** write down which ones staff use, and which built-in report takes their place. Run the queries that [the list below](#what-to-look-at-after-the-update) links to before the update; they change nothing. Later only whoever looks after the server can run them.
- **Other programs and plug-ins** that read the database or use the program's own way into it: ask their makers. Some stop.
- **Quarterly repeating charges** are charged every three months from now on, so four times a year in place of three. Tell the patients who agreed to every four months, or change their amount ([query](../port-notes/BUGS-LEDGER-2.md#afterwards-number-88)). The first run adds at most one charge.
- **Adopting an Open Dental database:** Adopt Database first lists the patients who share an e-mail address. Correct them in Open Dental, then restore a new copy ([runbook, step 0.2.1](../admin/adoption-runbook.md#0-preparation-the-week-before)).

### The update

- **Close Open PMS at every computer, and make a backup right before.** The version before does not open the updated database. The way back is that backup.
- **Some steps can't be undone.** They take minutes in a large practice; don't stop them. The log says how many entries each one changed:
  - Card numbers and card tokens are taken out of older payment notes, receipts and Audit Trail entries. The Audit Trail names each text that could not be read: look at those.
  - The Audit Trail keeps "SSN changed" of an imported form, without the numbers.
- **Three settings that were stored without a clinic are removed:** Default Billing Type, Always Assign Benefits to the Patient, and Auto receive claims with no assignment of benefits. The practice's own settings hold there again. The Audit Trail names each one. Look at the three if you use clinics.
- **Show Site** (Preferences, Main Window - General) is ticked once where Public Health is on and patients have sites. The title shows the site only with that box.
- **New tables** of the program's own: `autonoteproccode`, `proclingualclassv`, `payplanperiodskipped`, `benefityearlymax`. Open Dental's tables keep their columns.
- **This update asks for an administrator once at each computer,** as it brings a new updater. Later ones don't, on a computer that trusts the practice's release key, unless the updater changes again.
- **When an administrator's password allowed the update, Open PMS doesn't start by itself afterwards.** The window says so: close it and start Open PMS from the desktop. It would be open under the administrator's Windows account otherwise.
- The setup no longer has `Whisper.net.dll` and `Microsoft.Extensions.AI.Abstractions.dll`, and deletes them from an earlier version.

### What to look at after the update

Nothing in these lists is changed by itself, unless it says so.

#### Patients' records

- **Medications of patients whose eForm with a medication list was imported.** When one was left out on the form, another could be stopped in its place. Compare the form with the chart; Show Discontinued Medications in Medical shows what was stopped ([query](../port-notes/BUGS-CHART.md#what-the-import-of-a-form-stopped-106-to-115)).
- **Problems with a comma in their name** ("Diabetes, type 2") were set inactive by each eForm import.
- **Allergies and problems of patients whose eForm said both None and an entry:** the import set all of them inactive.
- **Medical history sheets:** a Yes to an allergy or problem that is hidden, renamed or removed in your list was not stored. Compare the sheets' boxes with your lists, and ask those patients again.
- **Reconciled medications, allergies and problems:** what came without a code could go on another entry, or be left out ([query](../port-notes/BUGS-CHART.md#allergies-of-a-received-summary-94)).
- **Two allergies or problems of one name in your lists:** merge them, so that prescription alerts appear.
- **Summaries of care that you sent:** some allergies, problems, medications and results without a code were missing. Send them again where another office relies on one.
- **Lab results:** some may have a note of another order ([query](../port-notes/BUGS-CHART.md#notes-of-other-orders-on-a-lab-result-91)). A typed or imported number was rounded to two decimal places: compare a small number that matters with the laboratory's report. Labs that could be in the wrong chart: [lists](../port-notes/BUGS-MEDLAB.md).
- **Prescriptions** whose directions or notes are exactly 255 characters long may have lost their end ([query](../specs/text-lengths.md#7-stored-texts-that-were-cut-before)). From NewCrop: older ones may stand under a provider without an NPI who did not write them.
- **Consent forms made for chosen procedures** could also list other planned ones with the same code. **Referral letters** with the list of completed procedures could name the wrong provider.
- **Paperless Technology:** check the birth date and gender of patients whose forms came in before.
- **Masked Social Security numbers** (xxxxx1234) that an eForm stored: enter them again.
- **Signed notes and commlogs** whose signature shows as invalid after Database Maintenance: [query](../port-notes/BUGS-SIGNED-NOTES.md#signatures-already-broken).

#### Money and insurance

- **Overtime:** time cards that are calculated already stay as they are. To correct one, run Calc Daily and then Calc Weekly for its pay period.
- **Time card rules for All Employees:** some may have been meant for one employee, above all Overtime Exempt and weekend Rate 3.
- **Waiting periods in Edit Benefits** that look like years: one year could become twelve.
- **Limits for single teeth** of a plan where Database Maintenance removed duplicate benefits, and benefits of a dependent that look like a brother's or sister's ([query](../port-notes/BUGS-INSURANCE-4.md)).
- **Trojan:** whether patients lost an insurance that is not from Trojan ([query](../port-notes/BUGS-INSURANCE-3.md)).
- **Global Update Fees:** its first run can change fees on treatment plans, in clinics that were left out before.
- **Allow estimates to be created for backdated completed procedures:** check that it is still on if you use it and have moved subscribers.
- **Sales tax and the default treatment plan discount** must be from 0 to 100 now. A wrong one stays until you change it.
- **Balances of families with payment plans** can change with the first aging. **Late charges of super families** become higher; your maximum still holds.
- **Quarterly and yearly repeating charges with a stop date:** one could be charged after it. **Payments whose recurring charge was ticked later:** the card could be charged again ([queries](../port-notes/BUGS-LEDGER-2.md#afterwards-numbers-87-and-90)).
- **Prepayments given back before this release** are not put right by themselves ([query](../port-notes/BUGS-LEDGER-2.md#afterwards-number-89)).
- **Saved cards of patients whose PaySimple payment was voided or refunded:** compare the card's number with the payment.
- **Unsent statements that show the end date 1/1/0001:** correct it before they go out.
- **Exclude if Balance is less than** (Billing Options): if it was typed with a comma, press Save as Default once more.
- **ERAs that show as Unprocessed or Partial again:** a payment was typed by hand, and the ERA's own is not in the claim. If the payment is right, enter the ERA's number as the **Check #** of the insurance payment, or correct the amounts, or click **Detach Claim**.
- **Claims received before with estimates of the next insurance left as they were:** open the next claim and press Recalculate Estimates.
- **Claims that were split in the ERA payment window** and show an amount below zero: enter the payment again.
- **Attachments** that were added from the Account to a claim of another family member, and claims that were mailed or faxed with a filled-in PDF form since 0.5.3: look at what went out.
- **RAMQ:** claims that Open PMS marked sent were not sent by it. Check them with RAMQ.
- **Claims that name a referring provider,** if providers were merged before (Audit Trail, Provider Merge).

#### Setup

- **Dental schools, the right for decision support:** the headings `Show i` and `Edit CDS` were exchanged. Look at who has which.
- **Rules for eForms at check-in,** if Database Maintenance's `EClipboardOrphanedSheetDefRow` was run.
- **Medical history sheets** whose Yes boxes are not each followed by the No box of the same medication.
- **Summary of care:** it warns when no OID is set up for patients (Setup, Chart, EHR, Internal OID Registry).
- **EHR Settings:** the default encounter code and the default pregnancy code, if you had chosen one that is not recommended. Look whether they still stand there: "none" may have been stored.

### Database Maintenance

- The checks run on the server. Each run is listed with its counts.
- **New:** `TransactionsNotBalanced` lists accounting entries that don't add up, and `PayPlanLinkWithInvalidPayPlanNum` takes items off payment plans that no longer exist.
- **Changed, so that nothing good is lost:** `AuditTrailDeleteDuplicateApptCreate` only counts. `BenefitsWithExactDuplicatesForInsPlan`, `EClipboardOrphanedSheetDefRow`, `FeeDeleteDuplicates`, `ProcedurelogFixInvalidToothranges`, Spec Char and Notes White Space leave alone what is right or signed.
- **Pay Plan Payments and Conversion Payment Dates** bring the balances of the families they changed up to date.
- Dates of zeros are repaired everywhere, and a breakdown names the right patient and guarantor.
- An appointment that it deletes no longer leaves its lab cases, fields and links behind.
