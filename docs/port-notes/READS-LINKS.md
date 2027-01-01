# READS-LINKS: what a program link sends, read through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

A program link starts another program with the patient, or reads what that program left in a folder. Built: it is on where patients are read through the API (`ApiArea.Patients`), as they are since version 1.0. What each link sends stands in [a table](../specs/api-program-links.tsv).

## Where it is

| Part | What it does |
|---|---|
| `ProgramL.Execute` | the one way in for every link with a button. With the API it asks for the patient by the number; the caller's own reading (`funcGetPatient`) is only for the database |
| `BridgeReads.AskPatient` | the patient's row by `getPatient`; the Social Security number and the birth date by `getPatientForProgramLink` |
| `BridgeReads`, the rest | the referrals, the guarantor, the first coverage, the monthly cards of the tag `[MonthlyCardsOnFile]`; for a file that another program wrote: the patient by number or chart number, and the patient's problem |
| `ProgramL.TryStart` | says why when the API refuses or does not answer. Then nothing is written or started |

- **The two private fields** are asked for at each start, only when the link sends one: its bridge does (`ProgNamesPrivate`, which a test compares with the table), or a text or setting of the link has the tag. They are sent whole, whatever the user may see on the screens, kept nowhere, and in no log or message.
- **A clone:** the server names the original (`PatNum` of the answer). Where the practice uses clones it is asked for every link.
- **A plug-in** gets the patient's number, as before.
- **The guarantor, the referrals and the cards** are asked for only when a tag or the bridge needs them, before a file is begun.

## The bridges with reads of their own

| Bridge | Reads |
|---|---|
| Paperless Technology | sends: the first coverage with plan, carrier and employer, and the referral, now read before the file is begun. Imports: the patient, and the problem whose note grows. A birth date or a Social Security number that the user may not see stays as it is stored; the commlog says so without the value |
| TigerView | the patient of an image in its folder. The patient's own folder is made only when the program stores the image itself |
| PandaPerio, PandaPerioAdvanced | the referrals; the guarantor |
| Dexis Integrator | the next patient, when another is selected while the connection is open. Without an answer the connection is closed and the user told: Dexis would stay with the patient before |
| HouseCalls | the scheduled appointments of the days with their patients, now read before the file is begun. A user who is limited to clinics gets those of their clinics |
| DemandForce (`DemandForceExport`) | the whole practice in one file, by `listPatientsForDemandForce`: all pages in one go, by the cursor of the page before; when the run is over (409 `run_over`) once more from the beginning, then it is said. A user who is limited to clinics is refused, as half of a practice's file would be wrong where it is read |
| Trophy (enhanced) | a patient without a folder: which of the folders another patient has, by `listTrophyFoldersInUse`, all names in one question |
| Dr. Ceph | nothing: the link only says that it is not available, and no code opens its window (`FormDrCeph`) |

## Corrected on the way

| What | Test |
|---|---|
| TigerView filed an image in a deleted chart, where nobody saw it. It stays in the folder, with a line in the log | `TigerViewFolderDbTests` |

| Trophy (enhanced) passed over a folder with a _ or % in its name when a similar one was in use | `TrophyFolderDbTests` |
| DemandForce wrote its file under the name that is read, so a stop left half a file there. It is written under another name and put in place at the end | |
| DemandForce said "Export complete" and started the other program also after the file could not be made | |
| DemandForce went by the day of Greenwich, so from the late afternoon on the file had no appointment of the same day. It goes by the day here. A patient's appointments and an appointment's codes had no fixed order, and one procedure whose code is gone stopped the whole file | `DemandForceFileTests` |
| DemandForce made the UTC times of the file with this computer's zone. They are made with the practice's (`PracticeClock`), and with this computer's only while the API has not named it | `DemandForceFileTests`, `ProgramLinkPatientTests` |

## Tests

`ProgramLinkPatientTests` in `tests/OpenPmsApiTests`, over the stand-in API without a database: what each start asks, a refusal, a clone, the tags. In the trial of the reads: `ProgramLinkReads`. The DemandForce file can't be compared there against the service, as no program link is on in a trial: `DemandForceFileTests` makes it both ways over made-up rows, with answers written by the operation's description.
