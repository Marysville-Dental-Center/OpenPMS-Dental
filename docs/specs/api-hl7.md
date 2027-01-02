# HL7 messages through the OpenPMS API (design)

Status (2027-01-01): step 1 is built ([HL7-GUARD](../port-notes/HL7-GUARD.md)), and the program's reader of medical labs is put right ([BUGS-MEDLAB](../port-notes/BUGS-MEDLAB.md)). Steps 2 to 6 are being built (owner,
2027-01-01), the medical labs first; the program's windows for them are built ([HL7-WINDOWS](../port-notes/HL7-WINDOWS.md)) and wait for a server that lists the features. Written on 2026-12-24 and corrected on 2027-01-01 against the program's version 1.0.5 and the specification at `5cd2f957`: since version 1.0 the program has no access to the database, the API checks every right, and
people sign in with their Windows accounts. Numbers of lines in section 8 are those of 2026-12-24. Part of
[api-migration.md](api-migration.md); it closes the rows about HL7 in the parity tables of [setup lists](../port-notes/MA-ROUTE-1.md#parity), [procedures](../port-notes/MA-ROUTE-PROC.md#parity),
[patients](../port-notes/MA-ROUTE-PAT.md#parity) and [appointments](../port-notes/MA-ROUTE-APPT.md#parity).

Paths: `B/` is `OpenPmsDentalBusiness/`, `DI/` is `B/Data Interface/`, `S/` is `OpenPmsDentalHL7/`, `F/` is `OpenPmsDental/Forms/`, `MM/` is `OpenPmsDental/Main Modules/`. **Parser** is
`B/HL7/MessageParser.cs`, **Lab parser** is `B/HL7/MessageParserMedLab.cs`.

## 1. Goal

A practice that exchanges HL7 messages with a medical or practice system, or gets results from a medical lab, keeps doing so when its records are saved by the API, with one writer for every table and no
message lost, taken twice or taken by half. A practice without HL7 notices nothing and waits for nothing.

**The recommendation:** the API runs the interface itself, as a job of its workflow, and the program's HL7 service goes away. The first step is a small one in the program and makes every area free to be
switched on at practices without HL7 (section 5).

## 2. Today

### 2.1 Who sends and receives

A Windows service, `S/ServiceHL7.cs` (`StartManually`), signs in to the database from the program's configuration file. No setup installs it ([owner-questions.md](../decisions/owner-questions.md), "The side
programs are not shipped"): only who builds it from source can have it, and since version 1.0 it stops at its start (step 1). Until then it worked by the enabled definition (`hl7def`; one ordinary, and one for medical labs):

| Way | In | Out |
|---|---|---|
| Folder | every file, each 5 s (`TimerCallbackReceiveFiles`), deleted once taken | one pending `hl7msg` row each 1.8 s, a file each (`TimerCallbackSendFiles`) |
| TCP | listens on the port for anyone, one connection at a time; answers each with an acknowledgement (`CreateIncomingTcpListener`, `OnDataReceived`) | each 6 s, waits for the acknowledgement, gives up after five refusals (`Send`) |
| SFTP | each minute (`TimerCallbackSftpGetFiles`) | none: outgoing messages stay pending (bug 14) |
| Older eClinicalWorks, without a definition | a folder (`S/EcwOld.cs`) | a folder, the file named by the appointment's number |

The service writes `hl7def` or eClinicalWorks' properties at start when the server or service name is blank, and once a day blanks the text of messages older than four months (`HL7Msgs.DeleteOldMsgText`).

### 2.2 Incoming messages

`Parser.Process` finds the patient (our number, our number among the identifiers, chart number, name with birth date, then `oidexternal`), makes a missing one, and works through the segments the definition names.
Each segment saves by itself.

| Message | Reader | Tables written |
|---|---|---|
| Every one | `Process` | `hl7msg` (text, state, note, patient, appointment); not by the older eClinicalWorks reader |
| ADT, patient | `ProcessPID`, `ProcessPV1`, `ProcessGT1` | `patient` (the patient and the guarantor), `patientrace`, `oidexternal`, `securitylog`, phone index |
| ADT, clinical | `ProcessAL1`, `ProcessOBX`, `ProcessPR1` | `allergy`; `medicationpat`; `procedurelog`, `procnote`, `claimproc`, `toothinitial`, `encounter`, `orthocase` rows, `oidexternal`, `securitylog` |
| PPR, problems | `ProcessPRB` | `disease`, `oidexternal` |
| SIU, an appointment of the other system | `ProcessSCH`, `ProcessAIGorAIP`, `ProcessAIL`, `ProcessPV1` | `appointment`, `histappointment`, per visit procedures, `patient` (primary provider), `provider` (eClinicalWorks only: made or renamed, `FieldParser.ProvProcessEcw`), `oidexternal` |
| SRM, a request about ours | `ProcessARQ`, `ProcessNTE` and the four above | `appointment`, `oidexternal`; an SRR answer in `hl7msg` |
| ORU, lab results | `Lab parser.Process` | `medlab`, `medlabresult`, `medlabspecimen`, `medlabfacility`, `medlabfacattach`, `oidexternal`, `document` with its PDF; the message's file in the image folder |
| Older eClinicalWorks ADT and SIU | `B/HL7old/EcwADT.cs`, `EcwSIU.cs`, `EcwSegmentPID.cs` | `patient`, `patientrace`, `provider`, `appointment`, `securitylog` |

**Windows' event log** (`B/HL7/Hl7EventLog.cs`, the one writer, also for the service): numbers, codes and identifiers, never a name or a text of the message, and an entry that the log refuses goes to the program's own log without stopping the message. The path of a file that can't be read, filed or deleted is
written as it is, whatever the sender called it, as staff must find the file.

Insurance (IN1) is read by none, no commlog is written, and nobody's permission is asked. The Audit Trail has the source HL7 and no user (`S/ServiceHL7.cs:114` signs in a user without a number).

### 2.3 Outgoing messages

Until version 1.0 a row of `hl7msg`, pending, was inserted after the save by the window or method that saved, when a definition is enabled and sends that kind. The code is still there, twice where a window has a way through
the API (`*.Routed.cs`, `AppointmentL.SendSiu`), and writes nothing: `HL7Msgs.IsToBeSent` and `CanBeWritten` are false without a database, and log one line of numbers.

| Message | Written by |
|---|---|
| ADT A04, A08 | `Patients.SendAdtHL7` (Edit Patient), `FrmPatientAddAll` |
| SIU S12 to S15, S17 | `AppointmentL` (`SendSiu`, the break, the Unscheduled List), `Appointments` (`SendSiuModified` and three saves), `FormApptEdit`, `FormApptsOther`, `ControlAppt`, `ControlChart` (Set complete) |
| DFT P03 with `hl7procattach` | Finish and Send and Notes PDF (`FormApptEdit.butComplete_Click`, `butPDF_Click`), a saved treatment plan's PDF (`ControlTreat.FinishSavedTP`), the Chart's HL7 button (`ControlChart.Tool_HL7_Click`), `Bridges/ECW.cs` for the older format |
| SRR, ACK | the service, in answer to an SRM or any TCP message |

The API writes none, for its own appointments (website, tablet, jobs) neither. The immunization, syndromic and lab exports of the EHR windows (`EhrVXU`, `EhrADT_A01`, `EhrORU`) are files a person makes; they are
not part of the interface and stay as they are.

### 2.4 What the API has

- **Served:** the definitions (`saveHL7Def`, `deleteHL7Def`, `getHL7DefWhole`), the list of messages and their note; whether an appointment's message waits or was sent (`getAppointmentEdit`, `IsHL7MessageSent`) and whether a procedure
  was (the chart's `IsHL7Sent`); a medical lab's message (`importMedLabMessage`), the one-time reading (`reconcileMedLabs`) and everything Medical Labs shows and saves; and the four saves the program's reader was to call one after
  another: `importHl7Patient`, `importHl7Appointment`, `importHealthHistory` and `createProcedures` with the source `Hl7`.
- **Refused:** turning on a definition, or eClinicalWorks without one, that nobody would exchange (409 `hl7_not_exchanged`, by `saveHL7Def` and `saveProgramLink`).
- **Missing:** the fetching of a lab's files, every outgoing message, any reading of HL7 text but a lab's. `createHL7Msg`, `updateHL7Msg` and the writes of `hl7procattach` are out of the specification.
- **Of use:** a client of the kind Service with a user it acts as; jobs that follow the practice's own setup (`HieExport`, `EmailInbox`); shared folders the server may write to (`API_FILE_SHARES`); SFTP with
  checked host keys; alerts that name records.

## 3. The ways weighed

| | 1. The program's service calls the routed saves | 2. The service hands each message to one operation | 3. The API runs the interface |
|---|---|---|---|
| One message | four to ten calls; a refusal in the middle leaves half | one call, all or nothing | one step, all or nothing |
| Reader | stays in the program and reads the database for as long as that lasts | in the API | in the API |
| Outgoing | made in the program, so apart from the save | the API must make them, so it has the definitions anyway | the same |
| Parts to keep running | service, its database account, its API sign-in, API | service, its sign-in, API | API |
| Standing rules | breaks "one save, one call" and "periodic work runs in the API" | breaks the second | keeps both |
| Work | least, all of it thrown away later | nearly that of 3 | the readers and writers (about 6,000 lines of C#), and the three ways of transport |

**Recommended: 3.** Outgoing messages decide it: they can be written with the save that causes them only by whoever saves, so the API needs the definitions and the message writer in any case, and the reader is the
other half of the same thing. Then the service would carry files from a folder to the API and nothing else, a component without a function of its own. Way 1 would be quicker, but there is no hurry to buy: no
release ships the service, and step 1 frees all other practices at once. The owner's answer to the setup lists' question 4 says the same (a job of the API, designed on its own); it replaces the earlier one to the
appointments' question 4 (keep the service, calling the API).

## 4. How it works

### 4.1 The job

- Job type **`Hl7Interface`**, made by the server for each enabled definition (the ordinary one, the lab one, the older eClinicalWorks setup) and gone with it, as `HieExport` follows HIE Setup. No definition
  enabled: no job, no open port, no message made, no alert, nothing to set.
- It reads the folder or the SFTP server, listens on the port, and sends, at today's intervals. These become its settings, with today's values: folder 5 s, SFTP 60 s, five refusals before a message fails, text
  kept four months, and new: alert after 10 minutes without a connection, message size 10 MB.
- **Where files are:** a folder must be on a share the API's server reaches, as for the HIE export; a folder on a computer's own disk is refused in the window with that reason. **TCP:** the setup names the
  addresses that may connect; none named, nobody may.
- The definitions stay as they are, in HL7 Defs. The built-in ones exist only in C# (`B/HL7/Internal*.cs`, `MedLabv2_3.cs`): the API's side makes one data file of them from that code ([built-in-definitions.tsv](hl7/built-in-definitions.tsv)), and a
  test in the program builds them and fails when they differ. Server and service name have no use then and leave the window (U12).

### 4.2 One incoming message

1. **Store.** The text goes into `hl7msg` as failed, before anything else, with the time it came.
2. **Read, as untrusted input.** Size, number of segments (5,000), character set (MSH-18, else UTF-8), no control characters but line ends, MSH first. A message that fails is refused whole.
3. **Decide everything.** Patient, guarantor, appointment, providers, procedures, allergies, medications, problems and external numbers are looked up and checked, with the inner functions of the four operations of
   2.4. What must be there and is not refuses the message; nothing has been written.
4. **Write**, under the locks of the patient, the family and the appointment, in the program's order, each step noted in the service's own database first. After a crash the job goes on at the step it had
   reached: what is found by number (our number, an external one, the step's note) is not made again.
5. **Close:** the row's state, patient, appointment and note; the acknowledgement; only then the file is deleted (one the server keeps is known by its text). The lab's archive in the image folder stays.

**Exactly once.** A message is known by its text (a hash, which outlives the four months). One that was **taken** is acknowledged again and changes nothing; one that **failed** is read again.
**Order.** One message at a time for each definition: TCP as they come, folder and SFTP by the file's time, then name; outgoing by number. A refused message does not stop the next one, as today.
**When something is away.** While the API or the database is down nothing is taken: files stay, a TCP sender gets no acknowledgement and keeps its message, outgoing rows wait. Afterwards all of it runs, in
order. That a database is down never marks a message as failed.

### 4.3 User, permission, Audit Trail

The writes are entered under a user of the service, **`openpms-hl7`**: hidden, with a password nobody holds, made as `openpms-workflow` is, when a definition is first enabled. Its group has only what the messages do
(PatientEdit, AppointmentCreate, AppointmentEdit, ProcComplCreate, ImageCreate), so an administrator finds it in Security and can take a part away. Lock dates are not asked, as in the program. The lines keep their words and the
source HL7. Who may let another program write is decided where the definition is enabled (Setup).

What a person does is checked by the API as every save is; a window only hides what its user cannot do:

| Who does what | Right |
|---|---|
| Sees and changes definitions, sees HL7 Messages, Process Again, Send Again | Setup |
| Turns on eClinicalWorks | SecurityAdmin, as Program Links |
| Finish and Send, Notes PDF | the right of the appointment's save; Revise has `EcwAppointmentRevise` |
| The Chart's HL7 button; a treatment plan's PDF | the Chart module; the Treatment Plan module, as today |
| Medical Labs | the Chart module; to move a lab to a patient also SheetEdit |

### 4.4 A message refused, or taken in part

- **Staff** get an alert in the Open PMS bell, one for each message: "A message from the other program could not be taken" with the reason and, when known, the patient and appointment as references that are named when
  read. It opens **HL7 Messages** at that message, where **Process Again** reads it once more; the alert closes when it was taken, or by hand. The window needs Setup, so the alert goes to the holders of Setup (section 10, 4).
- **A medical lab's message** has no row in HL7 Messages. One that is refused is archived, not deleted unread, and its alert gives the reason and the archive's name, which the service makes from the text: never the name the lab gave the file.
- **A part left out** (an allergy, medication, problem or procedure the practice has no entry for) leaves the message taken, with the parts listed in its note and in an alert of the same kind. Today only the
  Windows log knows.
- **An outgoing message that failed** has the same alert, with **Send Again**. **No connection** for 10 minutes: one alert for the interface, closed by itself.
- Logs have the message's number, the patient's number and a reason code: never text of the message or a name.

### 4.5 Outgoing messages

- Each save that the program follows with a message **writes the message itself** (5.1). The practice's tables roll nothing back, so the service notes in its own database, before the save's first statement, which
  message is owed and with which control number; the row of `hl7msg` is the save's last write and clears the note. A note left by a crash is made good by the job; the control number shows whether the row is there.
- This holds for every writer of the API: an appointment booked on the website, checked in on the tablet or changed by a job is told to the other system too.
- A folder file is written under another name and renamed, named by the message's number, so a crash cannot send it twice. Over TCP a message whose acknowledgement was lost is sent again with the same control
  number, by which a receiver knows it; nothing better is possible there.

### 4.6 The older eClinicalWorks formats

Without a definition the older reader and writer work (`B/HL7old`), with rules of their own: the appointment's note is replaced, relationship "1" means self, the file has the appointment's number, no row for incoming
messages. Nothing is cut: they become a definition of the service that nobody edits, `EcwOlder`, chosen as today (eClinicalWorks enabled, no definition enabled), and incoming messages get their row too.
One thing stays as it is although it surprises: a cancellation (S15) changes the note and leaves the appointment scheduled; only a definition's reader sets it broken.

## 5. Steps

Each lands switched off and leaves `main` releasable. **Order (2027-01-01): 1, 6, then 2, 3 and 4 together, then 5.** The labs need nothing that is sent, and of step 4 only the SFTP part, the definition's job and the alert.

| Step | What | Frees |
|---|---|---|
| **1. The guard** (program, small) | The HL7 service takes and sends nothing when the build routes an area it writes: at start it says why in the Windows log and stops, leaving files, connections and rows as they are; `KeepDirect` goes from `Parser.Process`, `EcwADT` and `EcwSIU`. Enabling a definition, or eClinicalWorks without one, is refused with the same reason while the server does not list the feature `Hl7Interface`. The update asks before it changes anything: with one enabled and the feature missing it stops and says so. The adoption runbook says what becomes of an HL7 service. **Built** ([HL7-GUARD](../port-notes/HL7-GUARD.md)) | **every area, at every practice without HL7**, as far as HL7 holds it back: setup lists, patients with insurance, procedures with appointments and treatment plans, chart, images. No work of the API is needed for it |
| **2. Outgoing** (service) | The built-in definitions as data, the writers of ADT, SIU, SRR, ACK and DFT, the notes of owed messages, `sendHl7Charges`. In the program: the three windows of a charge call it, and its own inserts go (section 6) | the program's own inserts of `hl7msg` and `hl7procattach` (section 6) |
| **3. Incoming** (service) | The reader with every definition but the lab's, `retryHL7Msg` | reading and testing messages without a connection |
| **4. The job** (service), windows (program) | Folder, TCP, SFTP, settings, alerts; HL7 Defs, HL7 Messages; the feature `Hl7Interface` on `/hl7msgs` listed, and `getCapabilities` answered before a sign-in (5.1) | the same areas **at practices with a definition** |
| **5. Older eClinicalWorks** (service) | 4.6; the feature `Hl7EcwOlder` | the same areas at practices with that setup |
| **6. Medical labs** (service) | The lab reader (`importMedLabMessage`) and the job's call of it, with the chart's lab part and images; the feature `Hl7MedLab` | the lab part of the chart, and images, at practices with a lab interface |
| **7. Clean-up** (program) | What 6.2 names goes, and what it keeps stays; `DirectWriters.tsv` has no `hl7*` or `medlab*` writer | |

Each of the three has a feature of its own, because they come one after another: with one alone, the guard would let a practice with the older formats or a lab through at step 4.
The steps of the database can also be applied by the API's own deploy, before any computer has the new version: that deploy must ask the same question (service).

Until step 4, 5 or 6 (whichever it uses), a practice with HL7 stays on the release before the areas moved, 0.5. A practice with both a definition and a lab's waits for both features.

### 5.1 Operations needed

Two new ones, by the rule of few operations (owner, 2026-12-29); the design of 2026-12-24 had five. What became of the other three stands under the table.

| Operation | Fields | Rules |
|---|---|---|
| **`importMedLabMessage`** (served) | A medical lab's message, whole. Answers its orders and how many files inside it could not be stored | What the job of step 6 does with each file it fetches. It checks the whole message, archives it in the image folder under a name made from its text, so the same text is taken in once, and logs one line. The one-time reading of old messages is **`reconcileMedLabs`** ([chart](api-chart-clinical.md), 4.11), called by Medical Labs: it checks all messages before the first write, and an order whose own message cannot be read stays. Both read as the program does (section 8, bugs 16, 17, 22 to 41, 45 and 46) |
| **`retryHL7Msg`** `POST /hl7msgs/{HL7MsgNum}/Retry` | none. Answers the row as it is now, and for an incoming one `LeftOut[]` (`Segment`, `Sequence`, `Reason`, `Code`) | `Setup`; a failed message: an incoming one is read again (4.2), an outgoing one waits again. 409 `not_failed`, `text_gone`. Why an operation: reading again is an action, and a plain change of `HL7Status` would let anybody mark a message as taken |
| **`sendHl7Charges`** `POST /hl7msgs/Charges` | `Kind` (`Procedures`, `AppointmentNotes`, `TreatmentPlan`), `PatNum`, `AptNum`, `ProcNums`, `PdfBase64`, `Description`, `CountsAsSent` (Finish and Send: its button becomes Revise). Answers `HL7MsgNum` | DFT with its `hl7procattach` rows in one save. The program's checks and words (duplicates, missing notes and signatures); 409 `no_message_defined` with today's text |
| ADT and SIU | no operation, and no call of the program: `savePatientEdit`, `updatePatient`, `createPatient`, `addFamily`; `saveAppointmentEdit`, `createAppointment`, `moveAppointment`, `schedulePlannedAppointment`, `breakAppointment`, `completeAppointment`, the unschedule and delete operations | each writes what the program sends after the same save, with the same event (S12 to S15, S17; the deletion only if one was sent before) |
| `saveHL7Def` | server and service name no longer required; `AllowedAddresses` for TCP, kept by the service; a folder must be on a share. Its answer, and that of `getHL7DefWhole`, have `Exchange`: `IsRunning`, `DateTLastContact`, `Problem` (`folder_not_reached`, `port_taken`, `sign_in_refused`, `host_key_changed`, ...) with its words | the save tries the connection once and answers what it found; a connection that fails does not refuse the save, since the other side may be off at the moment. The program says so after the save, and shows the state when the definition is opened. The columns of `hl7def` stay as they are |
| `getCapabilities` | the features `Hl7MedLab`, `Hl7Interface`, `Hl7EcwOlder` on `/hl7msgs` | also answers a registered computer that sends its certificate and no token: the update asks before anyone is signed in. Until then it refuses that with 401, which the program takes as "not listed" |
| Withdrawn | `createHL7Msg`, `updateHL7Msg`, `createHL7ProcAttach`, `deleteHL7ProcAttach` (done: any signed-in user could have sent any text to the other system); after step 4 `importHl7Patient` and `importHl7Appointment` as operations of their own | none has a caller |

- **`importHl7Message`** (reading a message by hand): no window would call it. The job reads by an inner function, which the service's tests call.
- **`processHL7Msg` and `resendHL7Msg`**: one, `retryHL7Msg`; the message's direction says which.
- **`checkHl7Connection`**: part of the save and of the definition's read.

Until these are served, a program without access to the database writes no HL7 message: `HL7Msgs` and `HL7ProcAttaches` leave one line of numbers in the log instead, so that a save that went through never ends in an error; it is only the safety net, because `Hl7InterfaceGuard` keeps a practice with an enabled definition on the version before.

The database account needs INSERT on `hl7msg`, `hl7procattach` and the lab tables. Events: `hl7msg.created` and `.updated`, as specified.

## 6. The program's side

### 6.1 Each window, with what it reads and saves

| Window | Reads, in order | Saves |
|---|---|---|
| **HL7 Defs** | the lists (`hl7def` with its messages, segments and fields); the built-in trees from the program | Copy, Duplicate: `saveHL7Def`; sending application: the plain save of `forksetting` |
| **HL7 Def Edit** with Message, Segment and Field | `getHL7DefWhole` for what the save compares with; **new:** its `Exchange` | `saveHL7Def` whole, `deleteHL7Def`. Server and service name go; the folders' Browse asks for a share; TCP gets the allowed addresses |
| **HL7 Messages**, **HL7 Message Edit** | `listHL7Msgs`, patients' names, `getHL7Msg` | `setHL7MsgNote`; **new:** `retryHL7Msg` |
| **eClinicalWorks** (Program Links) | the lists (`program`, `programproperty`, user groups, `hl7def`) | `saveProgramLink` with its two preferences. HL7 server and service name go; the folders are on a share |
| **eClinicalWorks' diagnostic** | eClinicalWorks' own database, over a connection of its own | none (section 10, 5) |
| **Edit Appointment** | `getAppointmentEdit` (`IsHL7MessageSent`) | Save: `saveAppointmentEdit`. Finish and Send: the same, then the notes as a PDF from what was saved, then **new:** `sendHl7Charges`. Notes PDF: `sendHl7Charges` alone |
| **Chart**, HL7 button | the chart's own rows | **new:** `sendHl7Charges` |
| **Treatment Plan**, Save in the tight and full modes | the saved plan | the plan's save, then `sendHl7Charges` with its PDF |
| **Edit Patient, Add Family, Schedule, Other Appointments** | as today | their own saves; the message is written by the API with them |
| **Medical Labs** and its windows | `listMedLabOrders`, `getMedLabReport`, `getMedLabMessage` | `setMedLabProvider`, `moveMedLabsToPatient`, `deleteMedLabReport`, `reconcileMedLabs`: unchanged |

- **A charge without an answer:** the save of the appointment stands, the window says that the message was not sent, and the button still offers it. The call has an idempotency key, so a second try sends no second message.
- **Alerts** of 4.4 open HL7 Messages at the message (an action of its own beside `OpenMedLab`, [alert-open-targets.md](alert-open-targets.md)).
- **Both windows that change** keep their places, with a gallery and a how-to guide.
- **Starting from eClinicalWorks:** the name it hands over picks the user, who must be linked to the Windows account that runs the program; its password hash is not accepted, and no user is made of an unknown name ([api-reads.md, 8.1](api-reads.md#81-who-is-it)).
  So **Default User Group** has no use and leaves the eClinicalWorks window.
- **Untrusted input:** the program reads no HL7 from outside any more. What it still shows of a message (HL7 Message Edit, Show HL7) is text in a box, with hidden values masked; nothing in it is opened, followed or run. The bounds of 4.2 are the service's.

### 6.2 What goes, and when

| Goes | Lines of C# | When |
|---|---|---|
| The HL7 service `OpenPmsDentalHL7/`, its place in both solution files and its names in `ProgramNames` | 1,400 | after steps 4, 5 and 6; it stops at its start until then |
| The readers: Parser, Lab parser, `EcwADT`, `EcwSIU`, `EcwSegmentPID` and the two one-time readings (`MedLabs.Reconcile`, `ReconcileOld`) | 4,500 | each once the same messages have run through both (section 9) |
| The writers: `MessageConstructor`, `FieldConstructor`, `EcwDFT`, `Bridges.ECW.SendHL7`, `SendSiu`, `SendAdtHL7` and about 20 inserts after saves | 2,000 | after step 2, by the same comparison |
| `HL7Msgs` but for the list, the single message and the note; `HL7ProcAttaches`; the direct writes of `HL7Defs` and its three children | 400 | with the writers and readers |
| `Hl7InterfaceGuard` | 260 | not removed: shorter once all three features are served, since a practice's server can be older than the program |

**Stays**, at every practice: the built-in definitions and the lists of HL7 Defs; the reading of a stored message into segments for what is shown (`MessageHL7`, `SegmentHL7`, `FieldHL7`, `FieldParserMedLab`, `MedLabPatientCheck`); `HL7PatientFinder`, which
`EhrCCD` uses; `Hl7SendingApplication` and the EHR exports (`EhrVXU`, `EhrADT_A01`, `EhrORU`); Medical Labs; which modules a definition or eClinicalWorks hides. **A practice without HL7** keeps what it has: no definition is enabled, so no button, no message, no question.

## 7. Parity

The verdicts are those of [api-migration.md](api-migration.md#8-checks): a bug of the program (its number in section 8), the owner's (section 10), or the same to staff and in the database.

| # | Difference | Verdict |
|---|---|---|
| 1 | A message that failed is read again; the program takes the second copy for one it had | BUG 1 |
| 2 | A message is taken whole or not at all | BUG 2 |
| 3 | What could not be taken is told to staff; the program writes it to the Windows log | BUG 3 |
| 4 | An empty field leaves what is stored | the owner's: "Keep ours" (section 10, 1; bug 4) |
| 5 | Escapes, accents, several messages in one block, a message without a time, a segment before the appointment's: read right | BUGS 5, 6, 7, 8, 9 |
| 6 | A user in the Audit Trail and in the appointment's history, where there was none | same rows, now with a user (4.3) |
| 7 | An appointment is written once, with all segments, not once for each: one history row | same result; accepted in [api-appointments.md](api-appointments.md) (one row for each operation) |
| 8 | Files are taken by time; the program takes them as the folder lists them, which is by name | BUG 10 |
| 9 | Folders must be on a share the server reaches; TCP senders must be named | same messages; as the HIE export, and untrusted input |
| 10 | Changes made on the website, the tablet and by jobs are sent too | to close by the API (step 2): the program has no such writers |
| 11 | Procedure codes of any CDT year | BUG 11 |
| 12 | The older eClinicalWorks messages get a row in HL7 Messages | same records; staff can see them |
| 13 | A lab result whose name or birth date is not that of the patient with its number | no difference: into the chart of the patient with the number, as the program (the owner's, section 10, 2) |
| 14 | Guarantors, the provider's log line, short segments, tooth ranges and surfaces, length under five minutes, future dates, a PR1's estimate | decided in the areas' designs: [patients](api-patients.md) bugs 35, 36, 41; [procedures](api-procedures.md) 10, 23, 28, 29; [appointments](api-appointments.md) 33 |

Kept on purpose: an SIU without a provider sets the patient's primary one; no overlap or double booking check; a cancelled appointment keeps its procedures; the practice's default provider and billing type for new
patients; how a patient is found; races and marital states by the same words; no commlog.

## 8. Bugs found

All read in the code. **All are fixed in the API** and, but for 8, 47 and 51, not in the program, whose readers and writers are replaced and in no release; those of the **medical lab reader** (16, 17, 22 to 41, 45 and 46) are fixed in the program too, because the one-time reading of old messages in Medical Labs uses it, and so are 42 to 44, which put data into the wrong chart. The rule each names is the API's as well. **D** marks those that lose or falsify data.

1. **D** Parser:30-36 with `DI/HL7Msgs.cs:164`: a message counts as "already in the db" also when the stored one **failed** (`GetOneExisting` asks for the text alone). So the next try, five seconds later in a folder,
   returns without doing anything; `S/ServiceHL7.cs:538` then deletes the file, and over TCP the sender gets "accepted" (801). Any passing error, such as a database restart, loses the message for good.
2. **D** Parser:398-486: each segment saves at once. An error in a later one leaves a new patient, a moved appointment or half of the procedures, and bug 1 keeps the rest away. A patient without a name is
   inserted first and refused afterwards (403, 470). An error that is not an `ApplicationException` leaves not even a note (452).
3. **D** Parser:747-775, 1349-1375, 1731-1863, 1990-2030: an allergy, medication, procedure or problem that is not taken is written to the Windows log of the service's computer, while the message is stored as
   processed without a note. Nobody at the practice learns that clinical information is missing.
4. **D** Parser:1417-1575 and `B/HL7old/EcwSegmentPID.cs:29-58`: a field the message leaves empty clears the stored one (address, birth date, gender, SSN, work phone, fee schedule). In HL7 an empty field means
   "not said", and `""` means "delete"; `""` is stored as two quotation marks. Rule: an empty field keeps what is stored, `""` clears it (section 10, 1).
5. **D** `B/HL7/ComponentHL7.cs:25`: the escapes of HL7 are read as letters: `Smith \T\ Sons` (an ampersand) becomes `Smith T Sons`; the same for `\F\`, `\S\`, `\R\`, `\E\`. Outgoing (`B/HL7/FieldConstructor.cs:812`,
   `gConcat`) nothing is escaped but line ends, so a `|`, `^`, `&` or `~` in a name or note moves everything after it into other fields.
6. **D** `S/ServiceHL7.cs:700-703`: TCP text is decoded in blocks of 256 bytes. An accented letter adds a NUL character for each extra byte and is broken when it lies across two blocks; in the last block the end mark is not found, and
   the message is never complete. Outgoing TCP is sent as ASCII (970): accented letters become `?`.
7. **D** `S/ServiceHL7.cs:713-735`: two messages that arrive in one block are read as one. The second is not stored, and its allergies, procedures and problems (repeating segments, Parser:433) go to the first
   message's patient.
8. **D** Parser:2286 and `B/HL7old/EcwSIU.cs:59`: a message whose start time is missing or not readable sets the appointment to the year 1; it disappears from the schedule. `importHl7Appointment` keeps the time already. **Fixed in the program too** ([MA-ROUTE-APPT](../port-notes/MA-ROUTE-APPT.md)): the appointment keeps its time, and a new one without a time is refused.
9. Parser:342-347: the appointment's number is looked for in the segment at the definition's **position**, not in the one named SCH or ARQ. With another segment before it the appointment is not found, the reader
   inserts it again with its number, the database refuses, and the change is lost (bug 1).
10. **D** `S/ServiceHL7.cs:502`: files are taken in the order the folder lists them, not by time, so an older state can overwrite a newer one. Outgoing: `HL7Msgs.GetOnePending` has no order (16), and the files' names
    begin with six random letters (`ODFileUtils.CreateRandomFile`).
11. **D** Parser:1730: a procedure is taken only when its CDT version is `2014`; one coded with any later year is left out (bug 3: silently). `FieldConstructor.cs:900` also sends 2014 for every code. Rule: any year is taken, and the year sent is that of the procedure's date.
12. **D** `B/HL7old/EcwADT.cs:49, 73` and `EcwSegmentPID.cs:86, 107`: a patient or guarantor found by name gets the other system's number, and the copy to compare with is made **after** that, so the number is never
    saved. Once the name changes in the other system, a second chart is made.
13. `B/HL7/MessageConstructor.cs:282`: the answer to a request that names no patient or appointment reads the missing appointment (`GenerateSRR` with null, from Parser:296, 369) and ends in an error, so the answer
    is never sent. With no SRR in the definition, Parser:506 fails after the change was saved, and the sender hears it was refused.
14. `S/ServiceHL7.cs:230`: with SFTP nothing is sent; outgoing messages pile up as pending, and nobody is told. The API makes none for such a definition, and HL7 Defs says that it only receives.
15. **D** `DI/HL7Msgs.cs:152`: the text of messages older than four months is blanked whatever their state: one that was still waiting (the service was off) is then sent empty and marked sent.
16. **D** Lab parser, `ProcessORC`: when the lab's first entry of the ordering provider has no first name, the first name of the next one is stored as the **last** name. Rule: as the first name, as `ProcessOBR` does. **Fixed.**
17. **D** Lab parser: a message without any result ends in an error after its orders are written (`MedLabResults.Update(null)`), and every other error also leaves what was written before it. If the lab's server still has the file it is read
    again each minute and its orders are added again. Rule: such a message gives its orders, and the lab's window opens for them (it asked the database for no numbers, an SQL error);
    what cannot be read is refused before the first write (24, 28). **Fixed.** Left to the API: a check for a copy (the same text is taken in once), and
    telling staff of a message that was refused; the program only writes that to the log, and the message stays in the image folder.
18. `FieldConstructor.cs:932`: the code system of a race is never added (the assignment inside `ForEach` has no effect), so the receiver, this program too (Parser:1540), reads the code as "other".
19. Parser:396, 747, 1731 (and about 40 more, many of them only with verbose logging) and `B/HL7old/EcwSIU.cs:50`: patients' names go into the Windows log.
20. `S/ServiceHL7.cs:501-506`: an error while listing the folder (a share away for a moment) is not caught in the timer's thread and ends the service.
21. `S/ServiceHL7.cs:144`: the older reader runs only when eClinicalWorks is enabled. Mountainside, whose setup names a folder and nothing else reads it, has never been read.

22. **D** Lab parser: the reader keeps the current result when the next order begins. A note at the level of a result, in an order without one (after its file), goes to the result of the **order before it**, or ends in an error when there is none;
    a file after an order's `OBR`, or after any note, is dropped without a word. Rule: a **note** of an order without a result is the order's (`NoteLab`). A **file** goes to the result before it in its own order; when there is none, or that has a file
    already, it gets a `medlabresult` row of its own under its order: `DocNum`, `ResultStatus` F, `ObsSubType` PDF, all texts empty. Move and Delete find it like any other. Nobody sees a line: `MedLabFacilities.GetFacilityList` leaves such a row out,
    so it takes neither the heading of its order nor the place of a result. **Fixed.**
23. Lab parser: the second and later of several notes, files or specimens in a row are looked at again when they run up to the first `ZPS`. Nothing is doubled with the built-in definition, which has no place for a note after a note; a definition of the
    practice's own that has one doubles them. Rule: each segment once. **Fixed.**
24. Lab parser: a message without a `ZPS`, which the definition requires, ends in an error of the program (an index), after the patient's outside number may have been stored. Rule: refused, in the reader's words. **Fixed.**
25. **D** Lab parser, `GetPatFromPID`: of two patients with the same name and birth date the first the database gives gets the lab. Rule: neither; the lab waits without a patient in Medical Labs, where a person attaches it. **Fixed.**
26. **D** `B/HL7/FieldParserMedLab.cs`: an impossible date (month 13, day 0) stops the message after rows are written; one in the birth date also stops the window that attaches a lab to a patient. Rule: stored blank; with a day that exists, an hour that does
    not is midnight, and a minute that does not is 0. Medical Labs lists an order without a reported date whatever dates are asked for; it was in no list. **Fixed.**
27. **D** Lab parser: an order whose `OBR` ends before its status, or that has no `OBR`, is stored as Corrected, because 0 is C. Rule: F, final, as `ResultStatusParse` says of itself. **Fixed.**
28. **D** Lab parser: `OBR`, `OBX`, `ZEF` or `SPM` before the first `ORC` are dropped without a word; a message without any `ORC` becomes one order, however many it has; and after a second `MSH` or `PID` the orders go to the **first** patient. Rule: refused before
    anything is written. **Fixed.**
29. Lab parser: a file inside a message that is no PDF by its content is stored as a `.pdf` nobody can open. Rule: not stored, counted (`Process` says how many) and logged with the reason, as are files with a missing part or that cannot be decoded; the
    message's own file has them. When the message is **not archived** (images kept in the database) they would be the last copy, so they are kept: a file that is no PDF as it came, as a `.bin` document; of a damaged one its `ZEF` segments, as a `.txt` document.
    Each has a line in the security log with its MedLabNum and DocNum, and is not counted as not stored. **Fixed.**
30. `DI/MedLabs.cs`: the one-time reading leaves the files of the documents it replaces in `MedLabEmbeddedFiles`. Rule: deleted with the document; a file that another document of the same patient (or of none) names stays, also when a report is deleted. **Fixed.**
31. **D** Lab parser, `GetPatFromPID`: a chart that was **merged** into another is archived, not deleted, and a lab with its number goes into it. Rule: the patient it was merged into, whatever the old chart's status, following further merges
    (`PatientLinks.GetPatNumMergedInto`); charts merged in a circle (damaged links) are nobody's, and the lab waits without a patient, whatever else the message says; the name of either chart counts as a match. Without a merge archived and deceased patients get their labs as before; a **deleted** one counts as not found. **Fixed.**
32. **D** `DI/MedLabs.cs`, `Reconcile`: a message that is refused stops the reading half way: the labs read before it are there twice, and the next attempt ends at the same message. Rule: all messages are read and checked before the first write; one that is refused
    is counted, and its labs stay. **Fixed.**
33. **D** Lab parser: a note after an `ORC` or an `SPM` is dropped. Rule: the order's `NoteLab`. A segment the reader does not know, between a segment and its note, changes nothing. **Fixed.**
34. **D** Lab parser: a specimen (`SPM`) directly after an `OBR` is dropped. Rule: kept, wherever it is in its order. **Fixed.**
35. **D** Lab parser: what is being read is kept in static fields. The service reads one message after another, but a middle tier server can be asked for two one-time readings at once, which would mix two messages. Rule: one message at a time. **Fixed** (a lock).
36. **D** Lab parser, by name and birth date (25): a clone has those of its original, so a practice with clones would find two patients for each of them. Rule: a clone and its original count as one, and the original gets the lab, unless it is archived or deleted.
    A number that names the clone decides, as always. **Fixed** (`B/HL7/HL7PatientFinder.cs`, which all readers use).
37. **D** Lab parser: a second `OBR` under one `ORC` overwrites the first one's test, date and status, and the results of both are one order's. Rule: each further `OBR` is an order of its own, with the fields of the same `MSH`, `PID` and `ORC` (the specimen's numbers, the
    provider); what follows it is its own. A note between the `ORC` and its first `OBR` stays with the first order. Nothing is refused for it. **Fixed.**
38. `F/FormMedLabs.cs:49`, `DI/MedLabs.cs`, `Reconcile`: when the image folder cannot be reached every message counts as failed, and the one-time reading is marked as done and never tried again. Rule: it stops before anything is written, says so in plain
    words, and stays to be done (the API: 503 `store_unavailable`); so also when no HL7 definition is on. A single file missing in a folder that is there counts as failed. The labs whose message could not be read are logged by MedLabNum, in one line. **Fixed.**
39. `DI/MedLabFacilities.cs`: a result of two laboratories (two `ZPS` with its footnote number) stops the lab's window and report with an error. Rule: both are listed, and the result shows both numbers. **Fixed.**
40. **D** Lab parser, `F/FormMedLabEdit.cs`, with cloud storage: the PDF of a lab without a patient stays in the temporary folder of the computer that read the message; and attaching or moving a lab moves **every** file of the folder, those of other labs or all
    images of the patient it is moved from, and renames the document whatever happened. Rule: the PDF is put into the storage, or counted as not stored; one file is moved, with its new name, and a document whose file was not moved stays as it is. **Fixed.**
41. `F/FormMedLabEdit.cs`, `B/SheetFramework/SheetDataTableUtil.cs`: when the first result of an order is one the report leaves out (final or cancelled, and empty), the order's heading is left out with it. Rule: the heading is on the first line that is shown. **Fixed.**
42. **D** Parser, `ProcessGT1`, and `B/HL7old`: a message with the number of a **merged** chart (ours, another program's, the chart number) changes the archived chart. One with the number of a **deleted** chart fills it, where nobody sees it (its status stays), and
    makes a deleted guarantor the head of the family. Rule: the patient it was merged into, as 31, who keeps their own chart number; the number of a deleted chart, or of one of several merged in a circle, as patient or guarantor, refuses the whole message before anything is written, with
    the reason in its row. **Fixed.**
43. **D** `B/HL7/FieldParser.cs`, `EcwSegmentPID.DateParse`: an impossible date stops the message half way (bug 2). Rule: blank, as 26; a birth date that is missing or impossible never replaces a stored one, and `""` clears it (section 10, 1); an impossible date of a
    problem does not replace its stored one. The time of an appointment is still refused. **Fixed**; the other empty fields of bug 4 are not.
44. **D** Parser, `ProcessGT1`, `EcwADT`, `EcwSegmentPID`, `B/Misc/EhrCCD.cs`: of two patients, or guarantors, with one name and birth date the first gets the message's number and all its data. Rule: when no number in the message decides, it is refused whole before
    anything is written, and no third patient is made; clones as 36. The message stays in HL7 Messages as failed, with a reason that has the PatNums; the same text again finds that row. The older eClinicalWorks reader, which has no rows otherwise, makes one for a
    message it refuses, and the file is deleted as after any other. A summary of care that comes by e-mail (`EhrCCD`) stays without a patient, for a person to attach. **Fixed.**
45. Lab parser: a lab that goes into a chart by the number in its message, which gives another name or birth date, is noticed by nobody. Rule (owner, 2026-12-24: "Yes, an alert"; section 10, 2): the lab stays in the chart, and staff get one alert:
    - *When:* the patient was found by our own number (PID.2). An outside number (PID.4) is only trusted with the same name and birth date, so it raises none; nor does a patient a person chose.
    - *The same patient:* `IsMatchNameBirthdate`; else names compared by their letters and digits, without case and accents, so that spaces, hyphens and apostrophes make no difference, a first name without the middle initial after it, the chart's preferred name
      as a first name, a name as long as the laboratory sends (25 and 15 characters) as the beginning of the chart's; and the names and birth dates of the charts that stand for this patient after a merge (31: not one in use again because another chart was merged into it later, nor charts merged in a circle). A name or birth date that only the message or only the chart has is another one.
    - *Once for each message*, also after the alert was read or deleted: none when every order of the message is in the same chart already from the same patient segment, with the same status and reported time; orders that staff moved to another chart since do not count.
    - *Text:* "A medical lab for Example, Jane has another birth date. Check that it belongs in this chart.": the patient of the chart, and which of the two differs; never what the message has, in the alert or a log. That is seen in the lab's window.
    - *Who:* everybody who gets the program's general alerts and may open the Chart (`ChartModule`), in the patient's clinic; it opens the lab (`FormType` 103). The API's own alert has the same door.
    - The **one-time reading** of old messages raises none; its message says how many differ (the API: `MessagesDiffering`). **Fixed** (`B/HL7/MedLabPatientCheck.cs`).
46. Lab parser: a reading that stops after the last order is stored and before the alert of 45 (the service or the database gone) leaves all orders in the chart. The next reading of the same file finds them "there already", and staff are never told. Rule: a stopped
    reading never counts as one that told staff. The program raises the alert before the last order gets its data, so when all orders of a message are there the alert was raised, also with images in the database, where a row has no file name. A stop in between
    gives a second alert, never none. **Fixed.** What a stopped reading stored stays, and the next one adds the orders again: that is 17.
47. `B/HL7/FieldConstructor.cs`, `GenerateField`: once a message of an eClinicalWorks definition was written, every later message of another definition had eClinicalWorks' formats (marital status, race, phones, tooth numbers) until the program was closed. Rule: the
    definition of the message decides. **Fixed.**
48. `FieldConstructor.cs`, `pat.site`: the school in PV1.11 has its "S" one component too far, in the seventh instead of the sixth, where HL7 and this program's own reader look for it. Rule: the sixth.
49. `FieldConstructor.cs`, `gDTM`: a birth date that is not known is sent as `00010101`, the patient's and a guarantor's or subscriber's. Rule: an empty field.
50. Parser, before the segments are read: the answer that refuses a request (SRR), because the appointment is another patient's, has no number of the request in MSA.2, so the sender can't tell which one was refused. Rule: the request's MSH.10.
51. `F/FormApptEdit.cs`, `MM/ControlTreat.cs`: the PDF of the notes and of a treatment plan was sent with the rest of the memory it was made in, many zeros after its end. Rule: the PDF alone. **Fixed.**

## 9. Tests

Synthetic messages only: fictional patients, 555-01xx phones, example.com addresses.

- **The comparison set** ([docs/specs/hl7](hl7/records.sql)) is made by the program's own readers and writers while they are there (`Hl7SetDbTests`), in the form of the service's own fixtures, and the service holds its messages against it at a pinned commit:
  - `records.sql`: a made-up practice, the same before every case, also the numbers that new rows get.
  - [cases.json](hl7/cases.json): every message kind of every definition from those records, `Program` being the program's text; [cases-ecw-older.json](hl7/cases-ecw-older.json) the same in the older eClinicalWorks format.
  - [incoming.json](hl7/incoming.json): messages for every definition but the lab's, each with the rows it became, the error, and what only the Windows log was told.
  - A case where the program is wrong names the bugs of section 8 in `Bugs`; there `Here` has the text that the API sends, made from the program's by the rules of section 8, and `Why` the reason. The program's tests fail when it does anything else than the files say; they go when the C# goes, and the set stays with
    the service.
- **Any other difference** has a number of section 7 or fails. A lab's messages are not in the set: both readers have tests of their own for each bug.
- **Each bug** of section 8: a test with its number.
- **Crash and order:** the service stopped at each step of 4.2 and 4.5 and started again: one patient, one appointment, one message. Database gone: nothing marked failed. The same message twice; failed, then again.
- **Transport:** split blocks, two messages in a block, no end mark, 10 MB and one more byte, a sender not named, no acknowledgement, a wrong one, five refusals; folder away and back; an SFTP host key that changed.
- **Program:** no direct writer left (`DirectWriters.tsv`); no place builds a message; each charge is one call with its fields, and a refusal or no answer is said in the window; the guard of step 1 (the service with a routed area takes nothing and leaves the file); an update with a definition enabled stops; without one there is no question,
  no job and no message.

## 10. Questions for the owner

**Answered (owner, 2026-12-23)** ([decision](../decisions/owner-questions.md#hl7-messages-and-the-orthodontic-charts-trace-2026-12-23)):

1. **When the other program leaves something empty: "Keep ours".** It is cleared only when the message says "delete" (`""`).
2. **Lab results whose name or birth date do not match the patient with the number: "Into the chart anyway"**, as the program does. Recommended was to leave them for staff to assign.
3. **The API takes over, and the separate HL7 program goes** once the API does all of its work: **"Yes"**. A practice that exchanges HL7 messages stays on the version before the areas move until then; everyone else goes ahead.

Decided here: one hidden user for the interface; folders on a shared folder; TCP senders named; alerts to everyone, as all of the workflow's (owner, 2026-11-29); limits and intervals are settings with today's values.

**Open (2027-01-01):**

4. **Who hears of a message that was refused?** HL7 Messages needs Setup. *Recommended:* the holders of Setup get the alert about the message; when something of a known patient was left out (an allergy, a medication), everybody who may open the Chart gets one
   that opens the patient. It changes "alerts to everyone" for this interface only.
5. **eClinicalWorks' diagnostic** signs in to eClinicalWorks' own database with a name and password that stand in the source code. It stays as it is: the owner deferred these logins on 2026-11-28 ([roadmap](../roadmap.md)). Asked again whether the window shall ask for both and keep
   neither. *Recommended:* yes.
6. **Folders on a computer's own disk** stop working: the API's server must reach them. *Recommended:* as designed (4.1), a share; the window says so when a definition is turned on.
