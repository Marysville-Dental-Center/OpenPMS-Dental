# The preferences the program writes, for one operation of the OpenPMS API (API-MIGRATE)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0. Inventory and requirements (2026-12-24); the operation is specified (`savePreferences`, OpenPMS-Dental-API `1c86bf4`) and served since the service `527b3abb`; the program saves through it (5.5; [port note MA-ROUTE-PREFS](../port-notes/MA-ROUTE-PREFS.md)). The bugs of the program found on the way are fixed in it, or their rule for the API is written (section 6; [port note](../port-notes/BUGS-PREFERENCES.md)). It gives the API the exact list for an operation that saves a set of named preferences at once, for Setup, Preferences first. The same list as data, one row per key, from which the API's registry and log lines are generated: [api-preferences.tsv](api-preferences.tsv).

The columns of the list:

| Column | What it holds |
|---|---|
| `PrefName`, `OwnerArea`, `Kind` | the key; the area it moves with; `window` (section 2), `other` (section 3) or `program` (section 4.2) |
| `Permission` | names of `EnumPermType`, joined by " and " or by "\|" (or); `any`: any signed-in user. A condition is in `Notes`. Where the tables below say it in other words ("the codes SecurityAdmin", "its menu"), this column holds. Empty: the operation takes the key from nobody (the 25 the program writes, and `CentralManagerPassHash`) |
| `Type`, `Allowed`, `Default` | the value; `secret` is never shown, answered or logged |
| `WrittenBy`, `ThenAtOnce`, `OtherWriters` | an operation of the API that writes it; what follows a change; the windows and code that write it |
| `Notes` | the page of the Preferences window, conditions, how it is stored |
| `Words` | what the window calls the setting, as staff read it, for a log line or a question: at most 100 characters, no two alike. Empty for the 25 keys the program writes and for `CentralManagerPassHash`, `MedLabReconcileDone`, `SupplementalBackupEnabled` and `UpdateInProgressOnComputerName`, which nobody sets in a window. |
| `Reversed` | 1 when the box is stored the other way round (its tick is 0; 12 keys): `Words` are of the box, so a log line turns on and off round. `Notes` says it too |

Read against the program at `bda6a28dc` (the lists, counts and line numbers; the words of sections 1 and 6 are of the program after the fixes) and the specification at `fe8ef7e`. Plan and rules: [api-migration.md](api-migration.md): "`preference` is one table with many owners: each key moves with the area whose behaviour it
sets, and what is left moves with M-K". Paths: `F/` is `OpenPmsDental/Forms/`, `FR/` `OpenPmsDental/Forms Reports/`, `UC/` `OpenPmsDental/User Controls/` (the window's pages are in its `Preferences/`), `MM/`
`OpenPmsDental/Main Modules/`, `O/` another place in `OpenPmsDental/`, `DI/` `OpenPmsDentalBusiness/Data Interface/`, `B/` another place in `OpenPmsDentalBusiness/`, `Frm/` `WpfControlsOD/Frms/`, `WPF/` another place in `WpfControlsOD/`,
`CM/` `CentralManager/`, which has left the source since ([central-manager-removal.md](central-manager-removal.md)). "Signal X" is `InvalidType.X`; "log" is a line of the security log.

## The numbers

| | |
|---|---|
| Calls of `Prefs.Update...` in the program | 893: 879 name the key (690 keys), 14 take it from a variable |
| SQL that changes `preference`, conversions of old databases left out | 44 statements, five of them in one-time steps |
| **Keys found, all of these together** | **783**, written at 1,000 places |
| Keys the Preferences window saved when this list was made (section 2) | 358: 17 of them in its synced list, 40 in their own windows since [SETTINGS-PLACES](../port-notes/SETTINGS-PLACES.md), 10 with no row in a new database |
| Keys only other windows save (section 3) | 400 |
| Keys only the program itself writes (section 4.2) | 25 |
| **Keys in the tables of this document** | 358 + 400 + 25 = **783** |

The list was made by script from the source: every `Prefs.Update...` and `Prefs.RemoveFlagNoCache`, `PrefName.X.Update`, the helpers that write a row by name (`PrefC.UpsertRaw`, `OdOptions`, `SecuritySettings`, `ForkVersions.SetMarker` and
others), and every `UPDATE`, `INSERT` and `DELETE` on `preference`. Left out: the conversions of old databases (`ConvertDatabases*.cs`, 2,248 statements), the seeds and one-time steps of `B/Misc/ForkMigrations`, `tools/`, the tests and
`PluginExample`. `Prefs.RemoveFlagNoCache`, `MiscData.InsertPreferences` and `ClinicPrefHelper` have no caller. A value of one clinic is a row of `clinicpref`, another table: not here.

**What the API has today.**

| Operation | What it takes | Keys of this document it has |
|---|---|---|
| `updateProgramSettings` (`POST /preferences/UpdateProgramSettings`) | up to 20 settings of the table **`forksetting`**, each with its permission, value check and log line known to the API; `ValueOld`; all or nothing | **none**: it does not write `preference`. The window saves five settings through it (2.3) |
| `updatePreference` (`PUT /preferences/{PrefNum}`) | one key a call, `If-Match`; Setup, and SecurityAdmin for a security preference; a credential is refused (403) | specified for any key; no use for a window that saves many |
| `saveProgramLink` | a link with its settings and the keys of the link's own window (`Preferences`, feature `LinkPreferences`) | 8: marked in the tables |
| Operations of an area that write a key with their own rows | | 14 keys of section 3 and 6 of section 2: marked in the tables |

## 1. How the window saves today

### 1.1 Steps

| Step | What happens | Where |
|---|---|---|
| Open | Setup, Preferences; and from an alert (Account, Family or Treat Plan page). Permission **Setup**. Nothing else is asked for the window | `MM/FormOpenDental.cs:4609, 5013` |
| Fill | All 28 pages are filled at once from **this computer's cache**. An exception: "An error has occurred while attempting to load preferences.  Run database maintenance and try again.", and the window closes | `F/FormPreferences.cs:115, 698` |
| Enterprise | The six Enterprise pages are in the tree only with `ShowFeatureEnterprise`. Without it they are **filled, checked and saved all the same** | 666 |
| Synced keys | 17 keys are in one list, because another page looks at them while the window is open or because two pages had them (each has one page since [SETTINGS-PLACES](../port-notes/SETTINGS-PLACES.md)). The list is saved last | 698-800, 916 |
| Remember | Each page's settings are read from its boxes once, right after the fill: what the box shows, and what is stored | `B/Logic/PrefEdits.cs` |
| Save | The preferences are read again. Then the 28 pages one after another, each checks its own fields and then writes **what the user changed**: a box that shows something else than when the window opened. The first page that refuses stops the rest; what earlier pages wrote stays (bug 9). Order: section 2's | 470-503 |
| Conflicts | A setting the user changed, and another computer as well, is not written by its page. After the last page, one question for all of them: "Another computer changed these settings while this window was open, and you changed them as well:", the list as "page: setting", "Save your values over the other computer's? No keeps the other computer's." No values are shown | `B/Logic/PrefEdits.cs` |
| One key | `UPDATE preference SET ValueString=... WHERE PrefName=...`, **only when the value differs from this computer's cache**; then the cache. A key outside `PrefName` gets its row the first time | `DI/Prefs.cs:288-460`, `B/Cache/PrefC.cs:419` |
| Close | Signal **Prefs** when anything was written, also when the window is cancelled after a refused Save | `F/FormPreferences.cs:514` |
| After | The main window sets its signal timer (off when the interval is 0), fills the patient again and refreshes the module. Log, Setup: `Preferences`, only after OK. Opened from the menu or from an alert, the same | `MM/FormOpenDental.cs:4614-4631, 5019-5038` |

### 1.2 What stops a save

The window stays open on the page that is shown, which need not be the one that refuses.

| Page | When | Words |
|---|---|---|
| Main Window | days or time of the popups' time span | "Popups Disable Timespan is invalid." |
| Main Window: Miscellaneous | a number out of its range | "Please fix data entry errors first." |
| Appointment - General | the same | "Please fix data entry errors first." |
| Appointment: Appearance | note length no number; below 0 | "Max appointment note length is invalid. Please enter a valid number to continue."; "Max appointment note length cannot be a negative number." |
| | font size no number; not 1 to 40 | "Appt Font Size invalid."; "Appt Font Size must be between 1 and 40." |
| | bar width; waiting room time | "Please fix data errors first."; "Waiting room alert time is invalid." |
| Family - General | snapshot time | "Service Snapshot Run Time must be a valid time value." |
| Family: Insurance | a per visit code not in the list; both the same | "Please enter a valid 'Patient copay procedure code'."; "Please enter a valid 'Insurance procedure code'."; "'Per Visit' Procedure Codes must be different." |
| Account: Adjustments | sales tax | "Sales Tax percent is invalid.  Please enter a valid number to continue."; "Sales Tax percent must be from 0 to 100." (when it was changed); "Please enter a valid 'Sales Tax procedure code', or leave it blank." |
| Account - General | aging time | "Automated Aging Run Time must be blank or a valid time of day." |
| Account: Claim - Receive | minutes of a claim's lock | "Edit Claim: the minutes must be a whole number from 1 to 60." |
| Account: Payments | plan time | "Payment plan time must be a valid time." |
| Account: Recurring and Repeating Charges | a time, while its box is ticked | "Recurring charge time must be a valid time."; "Repeating charge time must be a valid time." |
| Treat Plan - General | discount | "Procedure discount percent is invalid. Please enter a valid number to continue."; "Procedure discount percent must be from 0 to 100." (when it was changed) |
| Chart - General | stop days | "Days until medication order stop date entered was is invalid. Please enter a valid number to continue."; "Days until medication order stop date cannot be a negative number." |
| Imaging - General | scale; photo mount not chosen | "Please fix data entry errors first."; "Pick the photo mount layout the Camera button opens."; and "The Camera button setting was not saved:" with the reason, after the page's keys were written |
| Manage - General | days; reason codes | "Show claims received after days must be a positive integer (max 50,000) or blank."; the words of `EraCarcRules.IsValid` |
| Manage: Billing Statements | a number out of its range | "Please fix data entry errors first." |
| Ortho | months | "Default months treatment must be between 0 and 255 months." |
| Enterprise - General | one or more | "Please fix the following errors:" and "The patient select number of characters before filling the grid must be a valid number."; "The patient select number of milliseconds to wait before filling the grid must be a valid number."; "The number of phone digits for exact match searching must be between 1 and 25." |
| Server Connections | delays | "Replication delays must be whole numbers from 0 to 60000 milliseconds." |

### 1.3 Questions, and what follows a key at once

The marks W1 to W27 are used in section 2. "At the click" happens **before** Save and stays when the window is cancelled.

| Mark | Key | What happens, in its words | In the API |
|---|---|---|---|
| W1 | `ProcessSigsIntervalInSecs` | At Save, blank while it was set: "Disabling the process signal interval prevents the use of kiosks." / "This should not be done if there are multiple workstations in the office." / "Proceed?" No puts the old number back and stops the save. After OK this computer's timer changes at once, the others' when they start | question: program |
| W2 | `SignalInactiveMinutes` | At Save, not 0 and the interval is 5 + 60 × the minutes or more: "The inactive signal time is less than or equal to the signal refresh time." / "This could inadvertently cause signals to not correctly refresh.  Continue?" No stops the save | question: program |
| W3 | `AppointmentTimeIsLocked` | At the click that ticks it: "Would you like to lock appointment times for all existing appointments?" Yes writes every appointment | `lockAllAppointmentTimes` |
| W4 | the three status triggers | At Save, for each of the three that was **changed**, the dismissed one first: the new status is added to the nine `ApptConfirmExclude...` lists, once (the dismissed one is taken out of `...GeneralMessage` instead), and the arrived one to `ApptConfirmByodEnabled`; none (0) adds nothing, and a `0` in a list goes. The old status **stays** in them: a patient whose appointment still has it gets no reminder | with the save |
| W5 | `PatientPhoneUsePhonenumberTable` | At the click that ticks it: "When enabling the use of the phonenumber table a one-time sync of patient phone numbers needs to take place.  This could take a couple minutes.  Continue?" OK builds the table, then "Done"; Cancel, or a sync that fails, takes the tick off: "The patient phone number sync failed with the message:" ... "Please try again." | `rebuildPatientPhoneIndex` ([patients and family](api-patients.md)) |
| W6 | `InsDefaultAssignBen` | At the click, with InsPlanChangeAssign (without it nothing is asked): "Would you like to immediately change all plans to use assignment of benefits?" / "Warning: This will update all existing plans to render payment to the provider on all future claims.", or "... to not use ..." / "... to the patient ...". Yes writes every subscriber; "Plans affected:" n. Log, InsPlanChangeAssign: "The following count of plan(s) had their assignment of benefits updated in the Family tab in Module Preferences:" n | `setAllInsSubsAssignBen` |
| W7 | `InsDefaultShowUCRonClaims` | At the click that ticks it: "Would you like to immediately change all plans to show the office's standard provider fees on claims?" Yes; "Plans affected:" n | `setAllInsPlans` |
| W8 | `InsDefaultCobRule` | At the choice: "Would you like to change the COB rule for all existing insurance plans?" | `setAllInsPlans` |
| W9 | `PasswordsMustBeStrong` | At the click that unticks it: "Warning.  If this box is unchecked, the strong password flag on all users will be reset.  If strong passwords are again turned on later, then each user will have to edit their password in order to cause the strong password flag to be set again." At Save the users' marks are taken off (`userod`) | with the save |
| W10 | six security keys | Saved only with **SecurityAdmin**, else silently left. Log, SecurityAdmin, for each that changed: `<words> (<PrefName>) changed from '<old>' to '<new>'.` | with the save |
| W11 | `TreatmentPlanNote` | At Save, changed, and unsaved plans have the old text: "Unsaved treatment plans found with default notes: " n / "Would you like to change them now?" Yes changes the plans, then the key; Cancel stops the save | `replaceTreatPlanNotes`, then the save |
| W12 | `ProcLockingIsAllowed` | At the click, ticked: "This option is not normally used, because all notes are already locked internally, ... Continue anyway?"; unticked: "Turning off this option will not affect any procedures that are already locked or invalidated." | program |
| W13 | `ClaimProcsAllowedToBackdate` | At the click that ticks it: Security Admin is asked for, then a warning with Yes and No, No the default; without either the box is off again | program |
| W14 | `ShowAccountFamilyCommEntries`, `TreatPlanSortByTooth`; `ShowFeaturePatientClone` | "You will need to restart the program for the change to take effect." at the click; "You will need to restart Open PMS - Dental for this change to take effect." at Save | program |
| W15 | `RigorousAccounting`, `RigorousAdjustments` | Log, Setup: "Rigorous accounting changed from " old " to " new "."; "Rigorous adjustments changed from ..." | with the save |
| W16 | `IncomeTransfersLimitToPatPayments` | Log, Setup: "'Limit manual income transfers to the amount of patient payments' changed to on." or "off." | with the save |
| W17 | `EnterpriseNoneApptViewDefaultDisabled` | Signal **Views** | with the save |
| W18 | the page Main Window: Miscellaneous | Signals **Prefs** and **Computers** at once, in the middle of the save, and this computer's `computerpref` row is written | signal Prefs once; the row is not needed |
| W19 | `InsHistPerioScalingCode`, `ClaimUpdateFeeForSecondary` | Log, Setup, as W10's: "Insurance History perio scaling procedure code (...)"; "Update the fee on unsent secondary claims when a procedure fee changes (...)" | with the save |
| W20 | the six `ReadOnlyServer...` | Any of them changed: signal **ConnectionStoreClear** (every computer makes its connections anew); log, Setup: "Read-Only Server settings have been changed." | with the save |
| W21 | the five `ReportingServer...` | The same signal; the six (with `ReportingServerSslCa`) are one setting. Log, Setup: "Server Name changed from ... to ...", "Database changed from ...", "MySQL User changed from ...", "MySQL Password changed", "URI changed from ...", "SSL CA certificate changed", one line for each that changed, and a second entry "Report settings have been changed." | with the save |
| W22 | the two charge times | On leaving a box, both runs automatic and Repeating not earlier: "Recurring charges run time is currently set before Repeating charges run time." / "Consider setting repeating charges to automatically run before recurring charges." Only a hint | program |
| W23 | keys the API's jobs read | The next run takes the new value: aging, statements, billing charges, claim snapshots, ERAs, radiology alerts. Nothing else follows | the API reads its own table |
| W24 | `AccountingSoftware` | At the choice of QuickBooks Online while its link is off: "QuickBooks Online must be enabled in Program Links before it can be selected as your Deposit Software.", and the choice goes back | check it in the save too |
| W25 | the page's eight code lists | Before anything of the page is written, for a changed list with an unknown code: "These lists have procedure codes that do not exist:" the lists with their codes "Save everything but these lists? They stay as they were." Yes saves the rest; No stops the save there | refuse the save, naming the codes |
| W26 | `EnterpriseManualRefreshMainTaskLists` | Changed: the main window's Tasks list starts anew when the window closes | program |
| W27 | the two `ReplicationWriteReadDelay...` | Log, Setup: "Replication read delay after write changed from " old " to " new " ms" | with the save |

### 1.4 A stop half way, and another computer

| Case | Today |
|---|---|
| A page refuses, then Cancel | The pages before it are saved, with their log lines; that page and those after it are not, and **no synced key is**. The signal is sent |
| The connection fails in the middle | The same: MyISAM, and no transaction. This computer's cache has the keys that were written |
| Two computers change **different** keys, and the second one's cache has not heard of the first's change | Both changes stay |
| Another computer changes a key while the window is open that the user did not change here | The other computer's value stays |
| Both change the same key while the window is open | The question of 1.1, unless both chose the same value |
| Two computers change the same key, one window after the other | The last save wins |

## 2. The keys the window saves

**How to read the tables.** Type: `bool` is stored as `0` or `1`; the words in quotation marks are the box's, ticked = 1 unless said otherwise. "Key" is a primary key of the table named; 0 is none unless said otherwise. A number or date "as text" is
written as typed or in its own format. "New database" is the value in `db/init/new-database.sql`, empty when blank. "At once" names the mark of 1.3. "Permission" is today's; `Setup` is the window's. "Area" is a letter of the list below. "Others that write it" gives the
other windows and code with their lines, and in bold or code an operation of the API that writes it as well. **°** after a name: no document of an area names the key.

| Letter | Area | Letter | Area | Letter | Area |
|---|---|---|---|---|---|
| A | setup lists (M-A) | G | chart and clinical (M-G) | CL | claims (routed) |
| B | procedures (M-B) | H | images, sheets, forms (M-H) | ST | statements and aging (routed) |
| C | patients and family (M-C) | I | tasks, commlog, alerts (M-I) | RC | recalls (routed) |
| D | appointments (M-D) | J | the ledger, charges, cards (M-J) | CM | e-mail, texts, confirmations |
| E | treatment plans (M-E) | K | security and practice (M-K) | RP | reports (with M-K) |
| F | insurance setup (M-F) | L | accounting, time clock (M-L) | HL | HL7 |

The area is the one whose behaviour the key sets, by the areas' documents where they name it ([insurance setup](api-insurance-setup.md), [tasks](api-tasks-commlog.md), [time clock](api-accounting-time-supplies.md)) and otherwise proposed here.

### 2.1 Page by page, in the order they are saved

A page's table leaves out its synced keys: they are in the last table.

#### Main Window - General (10 keys)

`UC/UserControlMainWindow.cs`, lines 121 to 136.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `MainWindowTitle` ° | text | any; the main window's title | `Open PMS - Dental` |  | Setup | K |  |
| `ShowIDinTitleBar` ° | int | 0 none, 1 patient number, 3 birthdate; a stored 2 (chart number) shows as 1 and is saved as 1 | `1` |  | Setup | K |  |
| `TitleBarShowSpecialty` ° | bool | "Show patient specialty in main title bar and Account, Select Patient area" | `0` |  | Setup | K |  |
| `TitleBarShowSite` ° | bool | "Show Site (public health must also be turned on)" | `0` | the site in the main window's title | Setup | K |  |
| `TitleBarClinicUseAbbr` ° | bool | "Use clinic abbreviation in main title bar (clinics must be turned on)" | `0` |  | Setup | K |  |
| `PatientSelectUsesSearchButton` ° | bool | stored the other way round: "New computers default to 'Refresh while typing'" ticked = 0 | `0` |  | Setup | C |  |
| `PatientSelectUseFNameForPreferred` ° | bool | "Search for preferred name in first name field in Select Patient window" | `0` |  | Setup | C |  |
| `PatientSelectShowInactive` ° | bool | "Show Inactive patients by default" | `1` |  | Setup | C |  |
| `PatientSelectWindowShowGetAll` ° | bool | "Show Get All button in Select Patient window" | `1` |  | Setup | C |  |
| `PopupsDisableTimeSpan` | time span | blank = none, else `d.hh:mm:ss` |  |  | Setup | C |  |

#### Main Window: Miscellaneous (10 keys)

`UC/UserControlMainWindowMisc.cs`, lines 191 to 212.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `AlertCheckFrequencySeconds` | int | 1 to 1,000,000 seconds; blank = 0 = off | `180` | W18 | Setup | I |  |
| `AlertInactiveMinutes` | int | 1 to 1,000,000 minutes; blank = 0 = never | `0` | W18 | Setup | I |  |
| `ImeCompositionCompatibility` ° | bool | "Text boxes use foreign language Input Method Editor (IME) composition" | `0` | W18 | Setup | K |  |
| `CentralManagerSyncCode` ° | text | of Open Dental's Central Manager; no window shows it any more ([central-manager-removal.md](central-manager-removal.md)) |  | – | Setup | K |  |
| `WebServiceServerName` ° | text | a computer's name; blank = none |  | W18 | Setup | K |  |
| `ClinicTrackLast` | text | `None`, `Workstation`, `User`, in English; shown with clinics | `Workstation` | W18 | Setup | K |  |
| `AuditTrailEntriesDisplayed` ° | int as text | 1 to 10,000 | `500` | W18 | Setup | K |  |
| `BackupIndexesDisabled` ° | bool | "Disable indexes to speed up automatic backups" | `1` | W18 | Setup | K |  |
| `BlurModuleOnLoad` ° | bool | "Blur when switching between modules to prevent accidental clicking"; no row = 0 | no row | W18 | Setup | K |  |
| `AuditTrailUseReportingServer` ° | bool | "Audit Trail uses Reporting Server"; saved only while a reporting server is set | `0` | W18 | Setup | K |  |

#### Appointment - General (19 keys)

`UC/UserControlApptGeneral.cs`, lines 132 to 156.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `BrokenApptAdjustment` | bool | "Make broken appointment adjustment" | `0` |  | Setup | D |  |
| `BrokenApptCommLog` | bool | "Make broken appointment commlog" | `0` |  | Setup | D |  |
| `BrokenApptProcedure` | enum | `BrokenApptProcedure`: 0 None, 1 Missed (needs D9986), 2 Cancelled (needs D9987), 3 Both (needs both) | `0` |  | Setup | D |  |
| `AppointmentSearchBehavior` ° | enum | `SearchBehaviorCriteria`: 0 ProviderTime, 1 ProviderTimeOperatory | `0` |  | Setup | D |  |
| `AppointmentTimeIsLocked` ° | bool | "Appointment time locked by default" | `0` | W3 | Setup | D |  |
| `AppointmentClinicTimeReset` ° | bool | "Reset calendar to today on Clinic select" | `0` |  | Setup | D |  |
| `ApptModuleAdjustmentsInProd` ° | bool | "Add daily adjustments to net production" | `0` |  | Setup | D |  |
| `ApptModuleProductionUsesOps` ° | bool | "Appointments Module production uses operatories" | `0` |  | Setup | D |  |
| `ApptAllowFutureComplete` | bool | "Allow setting future appointments complete" | `0` |  | Setup | D |  |
| `ApptAllowEmptyComplete` | bool | "Allow setting appointments without procedures complete" | `1` |  | Setup | D |  |
| `AppointmentWithoutProcsDefaultLength` ° | int as text | 5 to 600 minutes; blank = 30 | `30` |  | Setup | D |  |
| `ApptModuleProviderPrompt` | enum | `EnumApptProvPrompt`: 0 PromptDefaultYes, 1 PromptDefaultNo, 2 NoPromptChange, 3 NoPromptNoChange | `0` |  | Setup | D |  |
| `ApptAutoRefreshRange` | int as text | -1 (all) to 600 days | `4` |  | Setup | D |  |
| `ApptPreventChangesToCompleted` | bool | "Prevent changes to completed appointments with completed procedures" | `0` |  | Setup | D |  |
| `ApptsAllowOverlap` | bool | "Appointments allow overlap" | `1` |  | Setup | D |  |
| `ApptMirrorSecondary` | bool | "New appointments mirror into the secondary provider's operatory" | `0` |  | Setup | D |  |
| `BrokenApptRequiredOnMove` | bool | "Force users to break scheduled appointments before rescheduling" | `0` |  | Setup | D |  |
| `BrokenAppointmentAdjustmentType` | key | `definition` AdjTypes, one that adds; none chosen: not saved | `14` |  | Setup | D |  |
| `ScheduleProvUnassigned` ° | key | `provider`, not hidden; a hidden one stays until another is chosen | `1` |  | Setup | D |  |

#### Appointment: Appearance (32 keys)

`UC/UserControlApptAppearance.cs`, lines 164 to 235.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `AppointmentBubblesNoteLength` ° | int | 0 or more characters; 0 = no limit | `0` |  | Setup | D |  |
| `AppointmentBubblesDisabled` ° | bool | "Default appointment bubble to 'disabled' for new appointment views" | `0` |  | Setup | D |  |
| `ApptBubbleDelay` ° | bool | "Appointment bubble popup delay" | `0` |  | Setup | D |  |
| `SolidBlockouts` ° | bool | "Use solid blockouts instead of outlines on the Appointments Module" | `0` |  | Setup | D |  |
| `ApptExclamationShowForUnsentIns` ° | bool | "Show ! on appts for ins not sent, if added to Appt View (might cause slowdown)" | `0` |  | Setup | D |  |
| `ApptModuleRefreshesEveryMinute` ° | bool | "Refresh every 60 seconds" | `1` |  | Setup | D |  |
| `WaitingRoomAlertColor` ° | color (int) | ARGB | `-16777216` |  | Setup | D |  |
| `AppointmentTimeLineColor` ° | color (int) | ARGB | `-65536` |  | Setup | D |  |
| `ApptModuleDefaultToWeek` ° | bool | "Appointments Module defaults to week view" | `0` |  | Setup | D |  |
| `ApptWeekViewStartDay` ° | int | 0 Sunday, 1 Monday | `0` |  | Setup | D |  |
| `FormClickDelay` ° | double | 0 to 1.0 seconds by 0.1, with a point in every culture | `0.2` |  | Setup | D |  |
| `ApptFontSize` ° | float as text | 1 to 40 | `8` |  | Setup | D |  |
| `ApptProvbarWidth` ° | int | 0 to 20 | `11` |  | Setup | D |  |
| `WaitingRoomFilterByView` ° | bool | "Filter the waiting room based on the selected appointment view" | `0` |  | Setup | D |  |
| `WaitingRoomAlertTime` ° | int | 0 or more minutes; 0 = off | `0` |  | Setup | D |  |
| `ApptSchedEnforceSpecialty` | enum | `ApptSchedEnforceSpecialty`: 0 DontEnforce, 1 Warn, 2 Block; shown with clinics | `0` |  | Setup | D |  |
| `ReplaceExistingBlockout` | bool | "Allow 'Block appointment scheduling' blockouts to replace conflicting blockouts" | `0` |  | Setup | D |  |
| `ApptProvbarShowOnOps` ° | bool | "Show provider time on the operatory background in the provider's color"; no row = 0 | no row |  | Setup | D |  |
| `ApptUseSecProvTimeIfEmpty` ° | bool | "No provider time set: show the secondary provider color in the time bar"; no row = 0 | no row |  | Setup | D |  |
| `AppointmentTimeArrivedTrigger` | key | `definition` ApptConfirmed, not hidden; 0 = none | `22` | W4 | Setup | D |  |
| `AppointmentTimeSeatedTrigger` | key | `definition` ApptConfirmed, not hidden; 0 = none | `25` | W4 | Setup | D |  |
| `AppointmentTimeDismissedTrigger` | key | `definition` ApptConfirmed, not hidden; 0 = none | `246` | W4 | Setup | D |  |
| `ApptConfirmExcludeEConfirm` ° | list of keys | `definition` ApptConfirmed; written by the save, not shown | `21,290,291,22,246,25` | of W4 | Setup | CM |  |
| `ApptConfirmExcludeESend` ° | list of keys | `definition` ApptConfirmed; written by the save, not shown | `21,290,291,22,246,25` | of W4 | Setup | CM |  |
| `ApptConfirmExcludeERemind` ° | list of keys | `definition` ApptConfirmed; written by the save, not shown | `22,246,25` | of W4 | Setup | CM |  |
| `ApptConfirmExcludeEThankYou` ° | list of keys | `definition` ApptConfirmed; written by the save, not shown | `22,246,25` | of W4 | Setup | CM |  |
| `ApptConfirmExcludeEclipboard` ° | list of keys | `definition` ApptConfirmed; written by the save, not shown | `22,246,25` | of W4 | Setup | CM |  |
| `ApptConfirmExcludeArrivalSend` ° | list of keys | `definition` ApptConfirmed; written by the save, not shown | `22,246,25` | of W4 | Setup | CM |  |
| `ApptConfirmExcludeArrivalResponse` ° | list of keys | `definition` ApptConfirmed; written by the save, not shown | `22,246,25` | of W4 | Setup | CM |  |
| `ApptConfirmExcludeNewPatThankYou` ° | list of keys | `definition` ApptConfirmed; written by the save, not shown | `22,25,246` | of W4 | Setup | CM |  |
| `ApptConfirmExcludeGeneralMessage` ° | list of keys | `definition` ApptConfirmed; written by the save, not shown | `22,25` | of W4 | Setup | CM |  |
| `ApptConfirmByodEnabled` ° | list of keys | `definition` ApptConfirmed; a changed arrived status is added | `22` | of W4 | Setup | CM |  |

#### Family - General (15 keys)

`UC/UserControlFamilyGeneral.cs`, lines 174 to 192.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `TextMsgOkStatusTreatAsNo` ° | bool | "Text Msg OK, assume default is 'No' for patients with no selection" | `0` |  | Setup | CM |  |
| `TextOptOutSendNotification` ° | bool | "Text the patient once to confirm it when staff change 'Text OK' from 'Yes' to 'No'" | `0` | the API reads it (coming): one text with the save; greyed until the API saves patients and lists the feature `OptOutText` | Setup | CM |  |
| `FamPhiAccess` ° | bool | "Allow guarantor access to family health information in the Patient Portal" | `1` |  | Setup | C |  |
| `PriProvDefaultToSelectProv` | bool | "Pri Prov defaults to 'Select Provider' in Patient Edit and Add Family windows" | `0` |  | Setup | C |  |
| `SuperFamSortStrategy` ° | enum | `SortStrategy`: 0 NameAsc, 1 NameDesc, 2 PatNumAsc, 3 PatNumDesc; saved only while super families are on | `2` |  | Setup | C |  |
| `PatientAllSuperFamilySync` ° | bool | "Allow syncing patient information to all super family members"; saved only while super families are on | `0` |  | Setup | C |  |
| `SuperFamNewPatAddIns` | bool | "Copy super guarantor's primary insurance to all new super family members"; saved only while super families are on | `0` |  | Setup | C |  |
| `ShowPreferedReferrals` ° | bool | "In Select Referral window, only show preferred referrals by default" | `0` |  | Setup | C |  |
| `AddFamilyInheritsEmail` ° | bool | "Autofill patient's email with the guarantor's when adding many new patients"; the box is disabled | `1` | nothing reads it (4.3) | Setup | C |  |
| `ClinicAllowPatientsAtHeadquarters` | bool | "Allow new patients to be added with an unassigned clinic" | `0` |  | Setup | C |  |
| `PatientSSNMasked` ° | bool | "Mask patient Social Security Numbers" | `1` |  | Setup | C |  |
| `PatientDOBMasked` ° | bool | "Mask patient date of birth" | `0` |  | Setup | C |  |
| `SameForFamilyCheckboxesUnchecked` ° | bool | "In Patient Edit window, checks for "Same for Entire Family" default to unchecked" | `0` |  | Setup | C |  |
| `ShowPreferredPronounsForPats` | bool | "Show Preferred Pronouns for Patients" | `1` |  | Setup | C |  |
| `AddressVerifyWithUSPS` ° | bool | "Verify Addresses with USPS" | `1` |  | Setup | C |  |

#### Family: Insurance (19 keys)

`UC/UserControlFamilyInsurance.cs`, lines 148 to 166.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `InsurancePlansShared` | bool | "InsPlan option at bottom, 'Change Plan for all subscribers', is default" | `0` |  | Setup | F |  |
| `InsDefaultPPOpercent` | bool | "Default new insurance plans to PPO Percentage plan type" | `0` |  | Setup | F |  |
| `CoPay_FeeSchedule_BlankLikeZero` ° | bool | "Copay fee schedules treat blank entries as zero" | `1` |  | Setup | F |  |
| `FixedBenefitBlankLikeZero` ° | bool | "Fixed benefit fee schedules treat blank entries as zero" | `0` |  | Setup | F |  |
| `InsOutOfNetworkBlankLikeZero` ° | bool | "Out of network fee schedules treat blank entries as zero" | `0` |  | Setup | F |  |
| `InsDefaultShowUCRonClaims` | bool | "Insurance plans default to show standard provider fee on claims" | `0` | W7 | Setup | F |  |
| `InsDefaultAssignBen` | bool | "Insurance plans default to assignment of benefits" | `1` | W6 | Setup | F |  |
| `InsPPOsecWriteoffs` ° | bool | "Calculate secondary insurance PPO write-offs" | `0` |  | Setup | F |  |
| `ClaimPrintProcChartedDesc` ° | bool | "Use the description for the charted procedure code on printed claims" | `0` |  | Setup | CL |  |
| `ClaimTrackingRequiresError` ° | bool | "Require error code when adding claim custom tracking status" | `0` |  | Setup | CL |  |
| `InsPlanExclusionsMarkDoNotBillIns` ° | bool | "Ins plans with exclusions mark as Do Not Bill Ins" | `0` |  | Setup | F |  |
| `InsPlanUseUcrFeeForExclusions` ° | bool | "Ins plans with exclusions use standard provider fee (no write-offs)" | `0` |  | Setup | F |  |
| `PatInitBillingTypeFromPriInsPlan` | bool | "Adding new primary insurance plan to patient sets billing type" | `0` |  | Setup | F |  |
| `InsPlansZeroWriteOffsOnAnnualMax` ° | bool | "Ins plans use standard provider fee (no write-offs) when annual max is met" | `0` |  | Setup | F |  |
| `InsPlansZeroWriteOffsOnFreqOrAging` ° | bool | "Ins plans use standard provider fee (no write-offs) at frequency or age limits" | `0` |  | Setup | F |  |
| `InsDefaultCobRule` | enum | `EnumCobRule`: 0 Basic, 1 Standard, 2 CarveOut, 3 SecondaryMedicaid | `0` | W8 | Setup | F |  |
| `ClaimCobInsPaidBehavior` ° | enum | `EclaimCobInsPaidBehavior`: 1 ClaimLevel, 2 ProcedureLevel, 3 Both (0 Default is a carrier's only) | `1` |  | Setup | CL |  |
| `PerVisitPatAmountProcCode` | text | a code of `procedurecode` or blank; the two must differ |  |  | Setup | F |  |
| `PerVisitInsAmountProcCode` | text | a code of `procedurecode` or blank; the two must differ |  |  | Setup | F |  |

#### Account: Adjustments (11 keys)

`UC/UserControlAccountAdjustments.cs`, lines 121 to 142.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `SalesTaxPercentage` ° | double | 0 to 100; not rounded | `0` |  | Setup | J |  |
| `BadDebtAdjustmentTypes` ° | list of keys | `definition` AdjTypes, hidden ones too; blank = none |  |  | Setup | J |  |
| `SalesTaxDefaultProvider` | key | `provider`; 0 = the default | `0` |  | Setup | J |  |
| `SalesTaxDoAutomate` | bool | "Automate Sales Tax" | `0` |  | Setup | J |  |
| `SalesTaxProcCode` ° | text | a code of `procedurecode`; blank = no such procedure; trimmed; no row = blank | no row |  | Setup | J |  |
| `FinanceChargeAdjustmentType` | key | `definition` AdjTypes, one that adds; none chosen: not saved | `170` |  | Setup | J |  |
| `BillingChargeAdjustmentType` | key | `definition` AdjTypes, one that adds; none chosen: not saved | `245` |  | Setup | J |  |
| `LateChargeAdjustmentType` | key | `definition` AdjTypes, one that adds; none chosen: not saved | `307` |  | Setup | J |  |
| `SalesTaxAdjustmentType` | key | `definition` AdjTypes, one that adds; none chosen: not saved | `292` |  | Setup | J |  |
| `PayPlanAdjType` ° | key | `definition` AdjTypes, one that subtracts; none chosen: not saved | `0` |  | Setup | J |  |
| `AdjustmentBlockNegativeExceedingPatPortion` | enum | `EnumAdjustmentBlockOrWarn`: 0 Warn, 1 Block, 2 Allow | `0` |  | Setup | J |  |

#### Account - General (9 keys)

`UC/UserControlAccountGeneral.cs`, `WritePrefs`.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `BalancesDontSubtractIns` | bool | "Balances don't subtract insurance estimates" | `0` |  | Setup | ST |  |
| `ShowAccountFamilyCommEntries` ° | bool | "Show family commlog entries by default" | `1` | W14 | Setup | I |  |
| `CommLogAutoSave` | bool | "Commlogs auto save" | `0` |  | Setup | I |  |
| `AccountShowPaymentNums` ° | bool | "Show payment and claim numbers" | `0` |  | Setup | J |  |
| `InvoicePaymentsGridShowNetProd` ° | bool | "Invoice payments grid shows write-offs" | `1` |  | Setup | ST |  |
| `AgingProcLifo` ° | enum | `YN`: 0 Unknown (= on), 1 Yes, 2 No. The box shows 0 as checked; it stores 1 or 2 only when it is changed | `0` | W23 | Setup | ST |  |
| `FutureTransDatesAllowed` | bool | "Allow future dated transactions" | `0` |  | Setup | J |  |
| `AllowFutureInsPayments` ° | bool | "Allow future dated insurance payments" | `0` |  | Setup | J |  |
| `AccountAllowFutureDebits` | bool | "Allow future dated patient payments" | `0` |  | Setup | J |  |

#### Account: Claim - Send (12 keys)

`UC/UserControlAccountClaimSend.cs`, lines 95 to 108.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `InsPpoAlwaysUseUcrFee` ° | bool | "Use standard provider fee for billed fee even if PPO fee is higher" | `0` |  | Setup | F |  |
| `ClaimFormTreatDentSaysSigOnFile` ° | bool | "Claim form treating provider shows 'Signature On File' rather than name" | `0` |  | Setup | CL |  |
| `EclaimsSeparateTreatProv` ° | bool | "On e-claims, send treating provider info for each separate procedure" | `0` |  | Setup | CL |  |
| `EclaimsSubscIDUsesPatID` ° | bool | "On e-claims, use Optional Patient ID instead of Subscriber ID"; not shown in Canada | `0` |  | Setup | CL |  |
| `ClaimsValidateACN` ° | bool | "Require ACN# in remarks on claims with ADDP group name" | `0` |  | Setup | CL |  |
| `ClaimMedTypeIsInstWhenInsPlanIsMedical` ° | bool | "Set medical claims to institutional when using medical insurance" | `0` |  | Setup | CL |  |
| `InsWriteoffDescript` ° | text | any; blank = "Writeoff" |  |  | Setup | ST |  |
| `ClaimMedProvTreatmentAsOrdering` ° | bool | "On medical e-claims, send treating provider as ordering provider by default" | `1` |  | Setup | CL |  |
| `ClaimZeroDollarProcBehavior` ° | enum | `ClaimZeroDollarProcBehavior`: 0 Allow, 1 Warn, 2 Block | `0` |  | Setup | CL |  |
| `CanadaCreatePpoLabEst` ° | bool | "Canadian PPO insurance plans create lab estimates"; shown in Canada | `1` |  | Setup | F |  |
| `PriClaimAllowSetToHoldUntilPriReceived` ° | bool | "Allow primary claim status to be 'Hold Until Pri Received'" | `1` |  | Setup | CL |  |
| `ClaimEditRequireNoMissingData` ° | bool | "Require claims to have no missing data" | `0` |  | Setup | CL |  |

#### Account: Claim - Receive (18 keys)

`UC/UserControlAccountClaimReceive.cs`, lines 87 to 107.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `AllowProcAdjFromClaim` ° | bool | "Allow procedure adjustments from Edit Claim window" | `0` |  | Setup | CL |  |
| `ClaimProcAllowCreditsGreaterThanProcFee` ° | enum | `ClaimProcCreditsGreaterThanProcFee`: 0 Allow, 1 Warn, 2 Block | `0` |  | Setup | CL |  |
| `ClaimTrackingStatusExcludesNone` ° | bool | "Exclude 'None' as an option on Custom Tracking Status" | `0` |  | Setup | CL |  |
| `InsPayNoWriteoffMoreThanProc` ° | bool | "Disallow write-offs greater than the adjusted procedure fee" | `1` |  | Setup | CL |  |
| `InsPayNoInitialPrimaryMoreThanProc` ° | bool | "Initial primary insurance payment and write-off cannot exceed adjusted proc fee" | `0` |  | Setup | CL |  |
| `PromptForSecondaryClaim` ° | bool | "Prompt for claims of the next insurance" | `1` |  | Setup | CL |  |
| `InsEstRecalcReceived` ° | bool | "Recalculate estimates for received claim procedures" | `0` |  | Setup | CL |  |
| `ClaimEditShowPayTracking` ° | bool | "Show Payment Tracking column in the Edit Claim/Payment windows" | `1` |  | Setup | CL |  |
| `ClaimEditShowPatResponsibility` ° | bool | "Show Patient Responsibility column in the Edit Claim/Payment windows" | `1` |  | Setup | CL |  |
| `ClaimPrimaryRecievedForceSecondaryStatus` ° | bool | "Remove 'Do Nothing' from the next insurance claims prompt" | `0` |  | Setup | CL |  |
| `InsAutoReceiveNoAssign` ° | bool | "Auto receive claims with no assignment of benefits" | `1` |  | Setup | CL |  |
| `ClaimPaymentPickStatementType` ° | bool | "Claim payments prompt for Payment Type" | `0` |  | Setup | CL |  |
| `ClaimFinalizeWarning` ° | bool | "Warn users to finalize payments for received claims" | `0` |  | Setup | CL |  |
| `ClaimPrimaryReceivedRecalcSecondary` ° | bool | "Auto update next insurance claim estimates when a claim is received" | `1` |  | Setup | CL |  |
| `ClaimMedReceivedPromptForPrimaryClaim` ° | bool | "Prompt for primary claims" | `1` |  | Setup | CL |  |
| `ClaimMedReceivedForcePrimaryStatus` ° | bool | "Remove 'Do Nothing' for primary claims with 'Hold Until Pri Received' or 'Unsent'" | `0` |  | Setup | CL |  |
| `ClaimCheckForMedicalEOB` ° | bool | "Prompt for Medical EOB on primary claims"; no row = 0 | no row |  | Setup | CL |  |
| `ClaimUpdateFeeForSecondary` ° | bool | "Update the fee on unsent secondary claims when a procedure fee changes"; no row = 0 | no row | W19 | Setup | CL |  |

#### Account: Payments (13 keys)

`UC/UserControlAccountPayments.cs`, lines 130 to 156.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `PayPlansUseSheets` ° | bool | "Pay Plans use Sheets for printing" | `0` |  | Setup | J |  |
| `PayPlansExcludePastActivity` ° | bool | "Payment Plans exclude past activity by default" | `0` |  | Setup | J |  |
| `PayPlanHideDueNow` ° | bool | "Hide "Due Now" in Payment Plans Grid"; shown and saved only with plan version 2 | `0` |  | Setup | J |  |
| `DynamicPayPlanRunTime` ° | time (datetime) | a valid time, needed; the date is the day it was changed | `2019-01-01 09:00:00` | W23 | Setup | J |  |
| `DynamicPayPlanPrepaymentUnearnedType` ° | key | `definition` PaySplitUnearnedType, a hidden kind | `313` | W23 | Setup | J |  |
| `PayPlanSaveSignedToPdf` ° | bool | "In eClipboard and ODTouch, save signed Payment Plans as PDF"; the box is hidden | `0` | nothing reads it (4.3) | Setup | J |  |
| `PayPlanTermsAndConditions` ° | text | any, with replacement tags | `I agree to the terms of this payment…` |  | Setup | J |  |
| `StoreCCtokens` ° | bool | "Automatically store credit card tokens" | `1` |  | Setup | J |  |
| `AllowEmailCCReceipt` ° | bool | "Allow emailing credit card receipts" | `1` |  | Setup | J |  |
| `PaymentsCompletedDisableMerchantButtons` ° | bool | "Disable merchant buttons for completed payments" | `1` |  | Setup | J |  |
| `OnlinePaymentsMarkAsProcessed` ° | bool | "Mark online payments as processed" | `0` |  | Setup | J |  |
| `PayPlanRequireLockForAPR` | bool | "Require permanent lock to save a Payment Plan if there is an APR entered" | `1` |  | Setup | J |  |
| `PayPlanItemDateShowProc` ° | bool | "Use date of production as date showing" | `0` |  | Setup | J |  |

#### Account: Recurring and Repeating Charges (15 keys)

`UC/UserControlAccountRecAndRepCharges.cs`, lines 136 to 150.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `RecurringChargesUsePriProv` ° | bool | "Recurring charges use primary provider instead of FIFO" | `0` | W23 | Setup | J |  |
| `RecurringChargesUseTransDate` ° | bool | "Recurring charges use transaction date" | `0` | W23 | Setup | J |  |
| `RecurringChargesShowInactive` ° | bool | "Recurring charges show inactive charges by default" | `1` |  | Setup | J |  |
| `RecurringChargesAutomatedEnabled` ° | bool | "Recurring charges run automatically" | `0` | W23 | Setup | J |  |
| `RecurringChargesAutomatedTime` ° | time (datetime) | a valid time, needed while its box is ticked; the date as above | `2018-01-01 09:00:00` | W22, W23 | Setup | J |  |
| `RepeatingChargesAutomated` ° | bool | "Repeating charges run automatically" | `0` | W23 | Setup | J |  |
| `RepeatingChargesAutomatedTime` ° | time (datetime) | a valid time, needed while its box is ticked; the date as above | `2018-01-01 08:00:00` | W22, W23 | Setup | J |  |
| `RepeatingChargesRunAging` ° | bool | "Run aging after posting charges" | `1` | W23 | Setup | J |  |
| `RecurringChargesPayTypeCC` | key | `definition` PaymentTypes; 0 = the card program's own | `0` | W23 | Setup | J |  |
| `RecurringChargesAllowedWhenNoPatBal` ° | bool | "Allow recurring charges to run even if no family balance present" | `1` | W23 | Setup | J |  |
| `RecurringChargesInactivateDeclinedCards` ° | bool | "Automatically inactivate declined cards" | `1` | W23 | Setup | J |  |
| `RecurringChargesFailEmailEnabled` ° | bool | "Email patients when a recurring charge fails" | `0` | W23 | Setup | J |  |
| `RecurringChargesFailEmailSubject` ° | text | any, with tags | `We could not process your recurring…` | W23 | Setup | J |  |
| `RecurringChargesFailEmailBody` ° | text | any, with tags | `Hello [NameF],  The recurring charge…` | W23 | Setup | J |  |
| `RepeatingChargesAllowBackdating` ° | bool | "Allow repeating charges to be backdated" | `1` | W23 | Setup | J |  |

#### Treat Plan - General (8 keys)

`UC/UserControlTreatPlanGeneral.cs`, lines 118 to 126.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `TreatPlanDiscountAdjustmentType` | key | `definition` AdjTypes, one that subtracts; none chosen: not saved | `188` |  | Setup | E |  |
| `TreatmentPlanNote` | text | at most 32,767 characters | `If you have dental insurance, please…` | W11 | Setup | E |  |
| `TreatPlanShowCompleted` ° | bool | "Show completed work on graphical tooth chart" | `1` |  | Setup | E |  |
| `TreatPlanDiscountPercent` ° | double | 0 to 100, 2 decimals | `0` |  | Setup | E |  |
| `TreatPlanItemized` ° | bool | "Show itemized fees" | `1` |  | Setup | E |  |
| `TreatPlanSaveSignedToPdf` | bool | "Save signed Treatment Plans to PDF" | `0` |  | Setup | E |  |
| `TreatPlanSortByTooth` | bool | two radio buttons: Tooth = 1, Order Entered = 0; always 1 with random keys | `1` | W14 | Setup | E |  |
| `TreatPlanPromptSave` | bool | "When saving Treatment Plans, prompt for name change" | `1` |  | Setup | E |  |

#### Treat Plan: Frequency Limitations (9 keys)

`UC/UserControlTreatPlanFreqLimit.cs`, lines 55 to 111.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `InsHistPerioScalingCode` ° | text | one code of the Insurance History lists, at most 15 characters, or blank; no row = blank | no row | W19, W25 | Setup | F |  |
| `InsChecksFrequency` | bool | "Enable Insurance Frequency Checking" | `1` |  | Setup | F |  |
| `DiscountPlanExamCodes` | list of codes | codes of `procedurecode` with commas and no blanks; blank = none |  | W25 | Setup | F |  |
| `DiscountPlanProphyCodes` | list of codes | codes of `procedurecode` with commas and no blanks; blank = none |  | W25 | Setup | F |  |
| `DiscountPlanFluorideCodes` | list of codes | codes of `procedurecode` with commas and no blanks; blank = none |  | W25 | Setup | F |  |
| `DiscountPlanPerioCodes` | list of codes | codes of `procedurecode` with commas and no blanks; blank = none |  | W25 | Setup | F |  |
| `DiscountPlanLimitedCodes` | list of codes | codes of `procedurecode` with commas and no blanks; blank = none |  | W25 | Setup | F |  |
| `DiscountPlanXrayCodes` | list of codes | codes of `procedurecode` with commas and no blanks; blank = none |  | W25 | Setup | F |  |
| `DiscountPlanPACodes` | list of codes | codes of `procedurecode` with commas and no blanks; blank = none |  | W25 | Setup | F |  |

#### Chart - General (19 keys)

`UC/UserControlChartGeneral.cs`, lines 160 to 178.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `AutoResetTPEntryStatus` ° | bool | "Reset entry status to 'TreatPlan' when switching patients" | `1` |  | Setup | G |  |
| `ProblemsIndicateNone` | key | `diseasedef`; blank or 0 = none |  |  | Setup | G | DI/DatabaseMaintenances.cs:8364; DI/DiseaseDefs.cs:602. `mergeDiseaseDefs` moves it |
| `MedicationsIndicateNone` | key | `medication`; blank or 0 = none |  |  | Setup | G | DI/DatabaseMaintenances.cs:8327. `mergeMedications` moves it |
| `AllergiesIndicateNone` | key | `allergydef`, hidden ones too; blank or 0 = none |  |  | Setup | G | DI/DatabaseMaintenances.cs:8230. `mergeAllergyDefs` moves it |
| `UseInternationalToothNumbers` | enum | `ToothNumberingNomenclature`: 0 Universal, 1 FDI, 2 Haderup, 3 Palmer | `0` |  | Setup | G |  |
| `MedicalFeeUsedForNewProcs` ° | bool | "Use medical fee for new procedures" | `0` |  | Setup | B |  |
| `DxIcdVersion` | byte | 9 or 10 | `9` |  | Setup | B |  |
| `ICD9DefaultForNewProcs` | text | an ICD-9 or ICD-10 code or blank; typed text is not checked |  |  | Setup | B |  |
| `ChartNonPatientWarn` ° | bool | "Non-Patient warning" | `1` |  | Setup | G |  |
| `MedDefaultStopDays` | int | 0 or more days | `7` |  | Setup | G |  |
| `UseProviderColorsInChart` ° | bool | "Use provider color in chart" | `0` |  | Setup | G |  |
| `PerioSkipMissingTeeth` | bool | "Perio exams always skip missing teeth" | `1` |  | Setup | G |  |
| `PerioTreatImplantsAsNotMissing` | bool | "Perio exams treat implants as not missing" | `1` |  | Setup | G |  |
| `ScreeningsUseSheets` | bool | "Screenings use Sheets" | `0` |  | Setup | G |  |
| `ProcCodeListSortOrder` ° | enum | `ProcCodeListSort`: 0 Category, 1 ProcCode | `0` |  | Setup | B |  |
| `ElectronicRxClinicUseSelected` ° | bool | "Rx use selected clinic from Clinics menu instead of selected patient's default clinic"; shown with clinics | `0` |  | Setup | G |  |
| `IsAlertRadiologyProcsEnabled` | bool | "OpenPMS API alerts for scheduled non-CPOE radiology procedures" | `0` | W23 | Setup | G | DI/EhrProvKeys.cs:161, 184. `createEhrProvKey` turns it on, `deleteEhrProvKey` off |
| `ShowPlannedAppointmentPrompt` ° | bool | "Prompt for Planned Appointment" | `1` |  | Setup | D |  |
| `ChartOrthoTabAutomaticCheckboxes` ° | bool | "Automatically check and uncheck ortho mode and show grid checkboxes based on selection of Ortho tab" | `1` |  | Setup | G |  |

#### Chart: Procedures (12 keys)

`UC/UserControlChartProcedures.cs`, lines 79 to 90.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `ProcGroupNoteDoesAggregate` | bool | "When creating a Group Note, aggregate procedure notes" | `0` |  | Setup | B |  |
| `SignatureAllowDigital` ° | bool | "Allow digital signatures" | `1` |  | Setup | B |  |
| `ProcNoteConcurrencyMerge` | bool | "Procedure notes merge together when concurrency issues occur" | `0` |  | Setup | B |  |
| `NotesProviderSignatureOnly` ° | bool | "Notes can only be signed by providers" | `0` |  | Setup | B |  |
| `ProcPromptForAutoNote` | bool | "Procedures Prompt For Auto Note" | `1` |  | Setup | B |  |
| `AllowSettingProcsComplete` | bool | "Allow setting procedures complete" | `0` |  | Setup | B |  |
| `ProcLockingIsAllowed` | bool | "Procedure locking is allowed" | `0` | W12 | Setup | B |  |
| `ProcEditRequireAutoCodes` | bool | "Require use of suggested auto codes" | `0` |  | Setup | B |  |
| `ClaimProcsAllowedToBackdate` | bool | "Allow estimates to be created for backdated completed procedures" | `0` | W13; log line under SecurityAdmin | Setup; SecurityAdmin too to turn it on | F |  |
| `ProcFeeUpdatePrompt` | int | 0 no prompt, don't change fee; 1 no prompt, always change fee; 2 prompt when the patient portion changes; 3 prompt always | `0` |  | Setup | B |  |
| `ProcProvChangesClaimProcWithClaim` | bool | "Changing treating provider updates Claim Proc provider" | `1` |  | Setup | B |  |
| `ProcNoteSigsBlockedAutoNoteIncomplete` | bool | "Block procedure note signatures when there are uncompleted auto note prompts" | `0` |  | Setup | B |  |

#### Imaging - General (6 keys)

`UC/UserControlImagingGeneral.cs`, lines 161 to 169.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `PdfLaunchWindow` ° | bool | "PDF files always launch in a separate window" | `0` |  | Setup | H |  |
| `ImageCategoryDefault` | key | `definition` ImageCats, hidden ones too; 0 = the first | `0` |  | Setup | H | DI/Defs.cs:827. `mergeDefinitions` moves it |
| `VideoImageCategoryDefault` | key | `definition` ImageCats, hidden ones too; 0 = none | `0` |  | Setup | H | ImagingCapture/VideoCategoryPref.cs:40; UC/ControlCameraSession.cs:734; DI/Defs.cs:827. `mergeDefinitions` moves it |
| `ImagingDefaultScaleValue` ° | text | `scale decimals units`: scale -100,000,000 to 100,000,000, decimals 0 to 20; blank = none |  |  | Setup | H |  |
| `ImagingOrderDescending` ° | bool | "Sort images by date descending" | `0` |  | Setup | H |  |
| `ImagingAllowPdfJavascript` ° | bool | "Allow JavaScript when viewing PDFs" | `0` |  | Setup | H |  |

#### Manage - General (17 keys)

`UC/UserControlManageGeneral.cs`, lines 130 to 153.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `ClaimsSendWindowValidatesOnLoad` ° | bool | "Claims Send window validate on load (can cause slowness)" | `0` |  | Setup | CL |  |
| `ScheduleProvEmpSelectAll` ° | bool | "Automatically select all providers/employees when loading schedules" | `1` |  | Setup | D |  |
| `EraAllowTotalPayments` ° | bool | "ERA allow total payments" | `1` |  | Setup | CL |  |
| `ClaimPaymentNoShowZeroDate` ° | int | typed as 1 to 50,000 days, stored one less; blank = -1 = off | `1` |  | Setup | CL |  |
| `ClaimPaymentBatchOnly` ° | bool | "Finalize claim payments in Batch Insurance window only" | `0` |  | Setup | CL |  |
| `EraPrintOneClaimPerPage` ° | bool | "ERA prints one page per claim" | `0` |  | Setup | CL |  |
| `EraIncludeWOPercCoPay` ° | bool | "ERA posts write-offs for Category Percentage and Medicaid/Flat Copay" | `1` |  | Setup | CL |  |
| `ShowAutoDeposit` ° | bool | "Insurance payments create auto deposit" | `0` |  | Setup | J |  |
| `EraAutomationBehavior` ° | enum | `EraAutomationMode`: 1 ReviewAll, 2 SemiAutomatic, 3 FullyAutomatic (0 UseGlobal is a carrier's only) | `1` | W23 | Setup | CL |  |
| `RxHideProvsWithoutDEA` ° | bool | "Hide providers without DEA number from making (non-electronic)  prescriptions" | `0` |  | Setup | G |  |
| `EraChkPaymentType` | key | `definition` InsurancePaymentType; 0 = none | `0` | W23 | Setup | CL |  |
| `EraAchPaymentType` | key | `definition` InsurancePaymentType; 0 = none | `0` | W23 | Setup | CL |  |
| `EraFwtPaymentType` | key | `definition` InsurancePaymentType; 0 = none | `0` | W23 | Setup | CL |  |
| `EraDefaultPaymentType` | key | `definition` InsurancePaymentType; 0 = none | `0` | W23 | Setup | CL |  |
| `EraAutoPostWriteOff` ° | enum | `EnumEraAutoPostWriteOff`: 0 PriFromERA, 1 Always, 2 PriFromPlan | `1` | W23 | Setup | CL |  |
| `EraNoAutoProcessCarcCodes` ° | list | claim adjustment reason codes with commas (`EraCarcRules.IsValid`); blank = none | `97,16,252,242,50,251,B7,226,250` | W23 | Setup | CL |  |
| `EraAutoProcessSplitByCarcCodes` ° | bool | "Auto split ERAs with CARC denial codes listed above"; 0 while the list above is blank; no row = 0 | no row | W23 | Setup | CL |  |

#### Manage: Billing Statements (9 keys)

`UC/UserControlManageBillingStatements.cs`, lines 88 to 104.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `StatementShowReturnAddress` ° | bool | "Show return address" | `1` |  | Setup | ST |  |
| `StatementShowNotes` ° | bool | "Show notes for payments" | `0` |  | Setup | ST |  |
| `StatementShowAdjNotes` ° | bool | "Show notes for adjustments" | `0` |  | Setup | ST |  |
| `StatementShowProcBreakdown` ° | bool | "Show procedure breakdown" | `0` |  | Setup | ST |  |
| `StatementAccountsUseChartNumber` ° | bool | a list: PatNum = 0, ChartNumber = 1 | `0` |  | Setup | ST |  |
| `PayPlansBillInAdvanceDays` ° | int | 0 to 255 days | `10` |  | Setup | J |  |
| `IntermingleFamilyDefault` ° | bool | "Account Module statements default to intermingled mode" | `0` |  | Setup | ST |  |
| `PrintStatementsAlphabetically` ° | bool | "Print statements alphabetically"; shown with clinics | `0` |  | Setup | ST |  |
| `StatementsCalcDueDate` ° | int | 0 to 255 days; blank = -1 = none | `-1` |  | Setup | ST |  |

#### Ortho (15 keys)

`UC/UserControlOrtho.cs`, lines 141 to 156.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `OrthoShowInChart` ° | bool | "Show Ortho button and tab in Chart Module" | `1` |  | Setup | G |  |
| `OrthoEnabled` ° | bool | "Show Auto Ortho in Account Module" | `0` |  | Setup | J |  |
| `OrthoCaseInfoInOrthoChart` ° | bool | "Show Auto Ortho information in the Ortho Chart" | `0` |  | Setup | G |  |
| `OrthoClaimMarkAsOrtho` ° | bool | "Mark claims as Ortho if they have Ortho procedures" | `0` |  | Setup | CL |  |
| `OrthoClaimUseDatePlacement` ° | bool | "Use the first ortho procedure date as Date of Placement" | `0` |  | Setup | CL |  |
| `OrthoDebondProcCompletedSetsMonthsTreat` | bool | "Completing Debond procedure overrides months treatment" | `0` |  | Setup | G |  |
| `OrthoDefaultMonthsTreat` | byte | 0 to 255 months; blank = 0 | `24` |  | Setup | G |  |
| `ApptModuleShowOrthoChartItem` ° | bool | "Show Ortho Chart in appointment options" | `0` |  | Setup | D |  |
| `OrthoAutoProcCodeNum` ° | key | `procedurecode` | `612` |  | Setup | F |  |
| `OrthoInsPayConsolidated` ° | bool | "Consolidate Ortho Insurance Payments" | `0` |  | Setup | F |  |
| `OrthoPlacementProcsList` | list of keys | `procedurecode.CodeNum` with commas; one may be there twice |  |  | Setup | G |  |
| `OrthoBandingCodes` | list of codes | codes with commas; not checked |  |  | Setup | B |  |
| `OrthoVisitCodes` | list of codes | codes with commas; not checked |  |  | Setup | B |  |
| `OrthoDebondCodes` | list of codes | codes with commas; not checked |  |  | Setup | B |  |
| `OrthoChartLoggingOn` | bool | "Turn on Logging (only use if instructed)" | `0` |  | Setup | G |  |

#### Enterprise - General (8 keys)

`UC/UserControlEnterpriseGeneral.cs`, lines 307 to 328.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `PatientSelectSearchMinChars` ° | int | 1 to 10 | `1` |  | Setup | C |  |
| `PatientSelectSearchPauseMs` ° | int | 1 to 10,000 ms | `1` |  | Setup | C |  |
| `PatientSelectSearchWithEmptyParams` ° | enum | `YN`: 1 Yes, 2 No; 0 Unknown is left as it is | `0` |  | Setup | C |  |
| `EnterpriseExactMatchPhoneNumDigits` ° | int | 1 to 25 | `10` |  | Setup | C |  |
| `EnterpriseExactMatchPhone` ° | bool | "Only match patients by exact phone number" | `0` |  | Setup | C |  |
| `EnableEmailAddressAutoComplete` ° | bool | "Enable email address auto-complete" | `1` |  | Setup | CM |  |
| `EnterpriseCommlogOmitDefaults` | bool | "Commlog fields blank by default" | `0` |  | Setup | I |  |
| `DatabaseGlobalVariablesDontSet` ° | bool | "Disable setting SQL global variables (Used for hosted databases)" | `0` |  | Setup | K |  |

#### Enterprise: Account (1 key)

`UC/UserControlEnterpriseAccount.cs`, lines 211 to 234.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `AgingCalculateOnBatchClaimReceipt` ° | bool | "Aging calculated on receipt of batch claim payments" | `0` |  | Setup | ST |  |

#### Enterprise: Appts (3 keys)

`UC/UserControlEnterpriseAppts.cs`, lines 72 to 77.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `EnterpriseApptList` ° | bool | "Enterprise Appointment Lists" | `0` |  | Setup | D |  |
| `EnterpriseNoneApptViewDefaultDisabled` ° | bool | "Do not include 'None' Appointment View when other views are available" | `0` | W17 | Setup | D |  |
| `EnterpriseHygProcUsePriProvFee` ° | bool | "Hygiene procedures use primary provider PPO fee" | `0` |  | Setup | B |  |

#### Enterprise: Family (0 keys)

The page is a line that opens Show Features.

#### Enterprise: Manage (3 keys)

`UC/UserControlEnterpriseManage.cs`, lines 46 to 49.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `EraRefreshOnLoad` ° | bool | "ERA 835s window refresh data on load" | `1` |  | Setup | CL |  |
| `EraStrictClaimMatching` ° | bool | "ERA 835s use strict claim date matching" | `0` | W23 | Setup | CL |  |
| `EraShowStatusAndClinic` ° | bool | "ERA 835s window show status and clinic information" | `1` |  | Setup | CL |  |

#### Server Connections - General (8 keys)

`UC/UserControlServerConnections.cs`, lines 220 to 259.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `ReadOnlyServerCompName` ° | text | a server's name or blank |  | W20 | Setup | K |  |
| `ReadOnlyServerDbName` ° | text | a database's name or blank |  | W20 | Setup | K |  |
| `ReadOnlyServerMySqlUser` ° | text | an account's name or blank |  | W20 | Setup | K |  |
| `ReadOnlyServerMySqlPassHash` ° | credential | stored concealed; blank = none |  | W20 | Setup | K |  |
| `ReadOnlyServerURI` ° | text | a Middle Tier address or blank |  | W20 | Setup | K |  |
| `ReadOnlyServerSslCa` ° | text | a CA certificate as PEM text or blank |  | W20 | Setup | K |  |
| `ReplicationWriteReadDelayEnabled` ° | bool | 1 when the delay is above 0; no row = 0 | no row | W27 | Setup | K |  |
| `ReplicationWriteReadDelayMS` ° | int | 0 to 60,000 ms; 0 turns the row above off and leaves this one; no row = 0 | no row | W27 | Setup | K |  |

#### The synced keys: in one list, saved last (17 keys)

`F/FormPreferences.cs`, lines 918 to 958.

| PrefName | Type | Values | New database | At once | Permission | Area | Others that write it |
|---|---|---|---|---|---|---|---|
| `ProcessSigsIntervalInSecs` | int as text | 1 to 1,000,000 seconds; blank = 0 = off. Main Window: Miscellaneous | `10` | W1 | Setup | K |  |
| `SignalInactiveMinutes` ° | int as text | 0 to 1,000,000 minutes; blank = 0 = never. The same page | `0` | W2 | Setup | K |  |
| `PatientPhoneUsePhonenumberTable` | bool | "Store patient phone numbers in a separate table for patient search". Family - General | `0` | W5 | Setup | C |  |
| `PatientSelectFilterRestrictedClinics` ° | bool | "Hide patients from restricted clinics when viewing "All" clinics". Main Window - General (with clinics) | `0` |  | Setup | C |  |
| `EnterpriseAllowRefreshWhileTyping` ° | bool | "Allow Refresh While Typing in Select Patient Window". Main Window - General | `1` |  | Setup | C |  |
| `AgingServiceTimeDue` ° | time (datetime) | a time; blank = no automatic aging. Account - General | `2026-01-01 02:00:00` | W23 | Setup | ST |  |
| `PaymentClinicSetting` | enum | `PayClinicSetting`: 0 SelectedClinic, 1 PatientDefaultClinic, 2 SelectedExceptHQ. Account: Payments | `1` |  | Setup | J |  |
| `PaymentsPromptForPayType` ° | bool | "Payments prompt for Payment Type". The same page | `0` |  | Setup | J |  |
| `ClaimIdPrefix` ° | text | any, with patient tags. Account: Claim - Send | `[PatNum]/` |  | Setup | CL |  |
| `PayPlansVersion` ° | enum | `PayPlanVersions`: 1 DoNotAge, 2 AgeCreditsAndDebits, 3 AgeCreditsOnly, 4 NoCharges. The list is hidden: the stored value is saved back | `1` |  | Setup | J |  |
| `BillingElectBatchMax` ° | int as text | 0 to 255 statements; 0 = no limit. Manage: Billing Statements | `0` | W23 | Setup | ST |  |
| `ApptsRequireProc` | bool | "Appointments require procedures". Appointment - General | `1` |  | Setup | D |  |
| `ApptSecondaryProviderConsiderOpOnly` ° | bool | "Force op's hygiene provider as secondary provider". Appointment: Appearance | `0` |  | Setup | D |  |
| `ClaimSnapshotRunTime` ° | time (datetime) | a valid time, needed, stored on 1881-01-01. Family - General | `1881-01-01 23:30:00` | W23 | Setup | CL |  |
| `ClaimSnapshotTriggerType` ° | enum as text | `ClaimSnapshotTrigger` by name: ClaimCreate, Service, InsPayment. The same page | `ClaimCreate` | W23 | Setup | CL |  |
| `ClaimSnapshotEnabled` ° | bool | "Claim Snapshot Enabled". The same page | `1` | W23 | Setup | CL |  |
| `CloneCreateSuperFamily` | bool | "New patient clones use super family instead of regular family". Family - General | `0` |  | Setup | C |  |

#### In their own windows since SETTINGS-PLACES (40 keys)

The Preferences window no longer saves them ([port note](../port-notes/SETTINGS-PLACES.md)). The first 20 were in both windows, and the page they were on has a
line with a button that opens the window; the other 20 were only in Preferences. The window's own permission is asked: Security Admin for Global Security
Settings, Billing for Billing's Defaults, Show Features for Show Features, Accounting Edit for Accounting's Setup, Setup for the others. "Permission" is the one in
the API's list.

| PrefName | Window | Type | Values | New database | At once | Permission | Area | Written by |
|---|---|---|---|---|---|---|---|---|
| `PasswordsMustBeStrong` ° | Security, Global Security Settings | bool | "Passwords must be strong" | `0` | W9, W10 | SecurityAdmin | K | F/FormGlobalSecurity.cs:228 |
| `PasswordsStrongIncludeSpecial` ° | Security, Global Security Settings | bool | "Strong passwords require special character" | `0` | W10 | SecurityAdmin | K | F/FormGlobalSecurity.cs:205 |
| `PasswordsWeakChangeToStrong` ° | Security, Global Security Settings | bool | "Force password change if not strong" | `0` | W10 | SecurityAdmin | K | F/FormGlobalSecurity.cs:206 |
| `SecurityLogOffAfterMinutes` ° | Security, Global Security Settings | int | 0 or more minutes; blank = 0 = never | `0` | W10 | SecurityAdmin | K | F/FormGlobalSecurity.cs:207 |
| `UserNameManualEntry` ° | Security, Global Security Settings | bool | "Manually enter log on credentials" | `0` | W10 | SecurityAdmin | K | F/FormGlobalSecurity.cs:203 |
| `SecurityLockIncludesAdmin` | Security, Global Security Settings, Change (the global lock) | bool | "Lock includes administrators"; logged (SecurityGlobal) | `0` | W10 | SecurityAdmin | K | CM/CentralSyncHelper.cs:280, 418; CM/FormCentralSecurity.cs:102; F/FormSecurityLock.cs:105 |
| `RigorousAccounting` | Account, Allocations | enum | `RigorousAccounting`: 0 EnforceFully, 1 AutoSplitOnly, 2 DontEnforce | `1` | W15 | Setup | J | F/FormAllocationsSetup.cs:160 |
| `RigorousAdjustments` | Account, Allocations | enum | `RigorousAdjustments`: 0 EnforceFully, 1 LinkOnly, 2 DontEnforce | `1` | W15 | Setup | J | F/FormAllocationsSetup.cs:174 |
| `PaymentWindowDefaultHideSplits` ° | Account, Allocations | bool | "Hide paysplits from payment window by default" | `0` |  | Setup | J | F/FormAllocationsSetup.cs:180 |
| `ClaimReportReceivedByService` | Family / Insurance, Clearinghouses | bool | "Receive Reports by Service" | `0` |  | Setup | CL | F/FormClearinghouses.cs:505 |
| `ClaimReportReceiveTime` | Family / Insurance, Clearinghouses | time (datetime) | needed with "Receive at a set time", else 0001-01-01 |  |  | Setup | CL | F/FormClearinghouses.cs:498, 502 |
| `ClaimReportReceiveInterval` | Family / Insurance, Clearinghouses | int | 5 to 60 minutes with "Receive at an interval", else 0 | `30` |  | Setup | CL | F/FormClearinghouses.cs:494 |
| `BillingShowTransSinceBalZero` ° | Billing, Defaults | bool | "Show all transactions since zero balance" | `0` |  | Setup; Billing (Billing Defaults) | ST | F/FormBillingDefaults.cs:271 |
| `ReportingServerCompName` ° | Manage, Reports | text | a server's name or blank |  | W21 | Setup | K | F/FormReportSetup.cs:242, 253, 261 |
| `ReportingServerDbName` ° | Manage, Reports | text | a database's name or blank |  | W21 | Setup | K | F/FormReportSetup.cs:243, 254, 262 |
| `ReportingServerMySqlUser` ° | Manage, Reports | text | an account's name or blank |  | W21 | Setup | K | F/FormReportSetup.cs:244, 255, 263 |
| `ReportingServerMySqlPassHash` ° | Manage, Reports | credential | stored concealed; blank = none |  | W21 | Setup | K | F/FormReportSetup.cs:245, 256, 264 |
| `ReportingServerURI` ° | Manage, Reports | text | a Middle Tier address or blank |  | W21 | Setup | K | F/FormReportSetup.cs:247, 258, 266 |
| `ShowFeatureSuperfamilies` ° | Advanced Setup, Show Features | bool | "Super Families". Family - General shows its group by it | `0` |  | Setup | C | F/FormShowFeatures.cs:171 |
| `ShowFeaturePatientClone` ° | Advanced Setup, Show Features | bool | "Patient Clone" | `0` | W14 | Setup | C | F/FormShowFeatures.cs:172 |
| `TimeCardOvertimeFirstDayOfWeek` | Manage, Time Cards | int | 0 Sunday to 6 Saturday | `0` |  | Setup | L | DI/DatabaseMaintenances.cs:8393; F/FormTimeCardSetup.cs |
| `TimeCardADPExportIncludesName` | Manage, Time Cards | bool | "ADP export includes employee name" | `0` |  | Setup | L | F/FormTimeCardSetup.cs |
| `ClockEventAllowBreak` | Manage, Time Cards | bool | "Allow paid 30 minute breaks" | `1` |  | Setup | L | F/FormTimeCardSetup.cs |
| `LocalTimeOverridesServerTime` | Manage, Time Cards | bool | "Time Cards use local time" | `0` |  | Setup | L | F/FormTimeCardSetup.cs |
| `EnterpriseManualRefreshMainTaskLists` ° | Manage, Tasks | bool | "Tasks, 'Main' and 'Reminders' tabs require manual refresh" | `0` | W26 | Setup | I | F/FormTaskPreferences.cs |
| `AccountingSoftware` | Accounting, Setup | enum | `AccountingSoftware`: 0 OpenDental (this program's own), 1 QuickBooks, 2 QuickBooksOnline | `0` | W24 | Setup | L | F/FormQuickBooksOnlineSetup.cs:602. **`saveProgramLink`**: QuickBooks Online's own window; F/FormAccountingSetup.cs |
| `AccountingInvoiceAttachmentsSaveInDatabase` | Accounting, Setup | bool | "Save accounting invoice attachments in database" | `1` |  | Setup | L | F/FormAccountingSetup.cs |
| `PrepaymentUnearnedType` | Account, Allocations | key | `definition` PaySplitUnearnedType; none chosen: not saved | `283` |  | Setup | J | F/FormAllocationsSetup.cs |
| `AllowPrepayProvider` | Account, Allocations | bool | "Allow assigning unearned income to providers" | `1` |  | Setup | J | F/FormAllocationsSetup.cs |
| `ShowAllocateUnearnedPaymentPrompt` ° | Account, Allocations | bool | "Prompt user to allocate unearned income after creating a claim" | `1` |  | Setup | J | F/FormAllocationsSetup.cs |
| `IncomeTransfersTreatNegativeProductionAsIncome` | Account, Allocations | bool | "Income transfers treat negative production as income" | `1` |  | Setup | J | F/FormAllocationsSetup.cs |
| `IncomeTransfersLimitToPatPayments` | Account, Allocations | bool | "Limit manual income transfers to the amount of patient payments" | `0` | W16 | Setup | J | F/FormAllocationsSetup.cs |
| `ProviderIncomeTransferShows` | Account, Allocations | bool | "Show provider income transfer window after entering insurance payment" | `0` |  | Setup | J | F/FormAllocationsSetup.cs |
| `AppointmentMakeRecallSearchesOpenings` ° | Appointments, Recall | bool | "Make Recall automatically searches for openings" | `1` |  | Setup | D | F/FormRecallSetup.cs |
| `UnscheduledListNoRecalls` | Appointments, Recall | bool | "Do not allow recall appointments on the Unscheduled List" | `1` |  | Setup | D | F/FormRecallSetup.cs |
| `ShowFeeSchedGroups` | Advanced Setup, Show Features | bool | "Show Fee Schedule Groups" | `0` |  | Setup | F | F/FormShowFeatures.cs |
| `ShowFeatureGoogleMaps` ° | Advanced Setup, Show Features | bool | "Show Google Maps in Patient Edit window" | `1` |  | Setup | C | F/FormShowFeatures.cs |
| `ClaimAttachExportPath` ° | Advanced Setup, Data Paths | text | a folder; not checked | `C:\TempImages\` |  | Setup | CL | F/FormPath.cs |
| `DefaultImageImportFolder` ° | Advanced Setup, Data Paths | text | a folder; not checked |  |  | Setup | H | F/FormPath.cs |
| `AutoImportFolder` ° | Advanced Setup, Data Paths | text | a folder; not checked |  |  | Setup; any signed-in user while it is blank | H | MM/ControlImages.cs:877; F/FormPath.cs |

The five of the reporting server are saved with a sixth, `ReportingServerSslCa` (section 3.1). All six go blank when the server is turned off; with a Middle
Tier address only the address stays.

### 2.2 Keys changed by a window that opens from a page

They save by themselves, before the window's own Save, and stay when it is cancelled. All are in section 3.

| Page, button | Window | Keys |
|---|---|---|
| Main Window: Miscellaneous, languages | `F/FormLanguagesUsed.cs` | `LanguagesUsedByPatients`, `LanguagesIndicateNone`; the page sends signal Prefs |
| the same, language and region | `F/FormLanguageAndRegion.cs` | `LanguageAndRegion`; "Program must be restarted for changes to take full effect." No signal |
| the lines of SETTINGS-PLACES on Enterprise - General, Account, Family, Reports and Ortho | `F/FormGlobalSecurity.cs`, `F/FormBillingDefaults.cs`, `F/FormAllocationsSetup.cs`, `F/FormClearinghouses.cs`, `F/FormShowFeatures.cs`, `F/FormReportSetup.cs` | the 20 keys of 2.1's last table and the others of each window |
| Enterprise - General, Change | `F/FormSecurityLock.cs` | `SecurityLockDate`, `SecurityLockDays`, `SecurityLockIncludesAdmin`, `PayPlansIncludeInGlobalLock`; SecurityAdmin |
| Ortho | three windows of lists | none (rows of [chart and clinical](api-chart-clinical.md)) |

### 2.3 Settings of `forksetting` the window saves with its keys

They are saved by `ForkSettings.Save` (`DI/ForkSettings.cs:209`), which calls **`updateProgramSettings`** once the setup lists are routed ([setup lists, part 2](api-setup-lists-2.md), 3.14). Each is a call of its own in the middle of the save, with its own log line and signal Prefs.
The specification does not list the operation's keys; that the service knows these five is to be confirmed there.

| Setting | Page | Values |
|---|---|---|
| `ClaimEditLockFreeMinutes` | Account: Claim - Receive | 1 to 60 |
| `ToothChartShowCompletedExtractions` | Chart - General | 0, 1; no row = 1 |
| `GroupNoteShowSecondSignature` | Chart: Procedures | 0, 1 |
| `ImagingCameraButtonOpens` | Imaging - General | quick photos, the last session, or a photo mount and its number |
| `ReplicationSignalLookbackMs` | Server Connections - General | 0 to 60,000 |

## 3. Keys other windows save

The same columns, shorter. "Permission" is what the way to the window asks today; `none` is any signed-in user. "Operation": **bold**: in the specification today; `(coming)`: to be taken by that operation; `(designed)`: in an area's document only; `–`: none. **°**: the gap, a key with no operation that no area's document names.

### 3.1 By area

#### Setup lists (M-A) (8 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `LanguagesUsedByPatients` | list | 3-letter language codes and names of the practice's own, with commas | `Declined to Specify` | Setup | F/FormLanguagesUsed.cs:148 | – |
| `LanguagesIndicateNone` ° | text | one of the languages above, or blank | `Declined to Specify` | Setup | F/FormLanguagesUsed.cs:150, 153, 162 | – |
| `DisplayRenamedPatFields` | bool | 0, 1 | `1` | Setup | F/FormPatFieldDefs.cs:156 | – |
| `EasyHidePrinters` | bool | 0, 1 | `0` | PrinterSetup; SetupWizard | F/FormPrinterSetup.cs:168; UC/UserControlSetupWizPrinter.cs:305 | **`useSimplePrinterSetup`** |
| `EnforceMedicaidIDLength` | bool | 0, 1 | `0` | Setup | F/FormRequiredFields.cs:424 | – |
| `SpellCheckIsEnabled` | bool | 0, 1 | `1` | none | F/FormSpellCheck.cs:132; UC/ODtextBox.cs:553; WPF/TextRich.xaml.cs:917 | – |
| `WikiDetectLinks` ° | bool | 0, 1 | `0` | Setup | Frm/FrmWikiSetup.xaml.cs:169 | – |
| `WikiCreatePageFromLink` ° | bool | 0, 1 | `0` | Setup | Frm/FrmWikiSetup.xaml.cs:170 | – |

#### Procedures (M-B) (3 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `DefaultCCProcs` ° | list | procedure codes with commas |  | Setup | F/FormDefaultCCProcs.cs:69 | – |
| `DefaultProcedurePlaceService` | enum | `PlaceOfService`, 0 Office to 17 | `0` | Setup | F/FormPractice.cs:161 | – |
| `ProcCodeListShowHidden` ° | bool | 0, 1 | `1` | none | F/FormProcCodes2.cs:1146 | – |

#### Patients and family (M-C) (13 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `ReactivationEmailSubject` ° | text | any, with tags; saved at once |  | Setup | F/FormReactivationSetup.cs:116 | – |
| `ReactivationEmailMessage` ° | text | any, with tags; saved at once |  | Setup | F/FormReactivationSetup.cs:116 | – |
| `ReactivationEmailFamMsg` ° | text | any, with tags; saved at once |  | Setup | F/FormReactivationSetup.cs:116 | – |
| `ReactivationPostcardMessage` ° | text | any, with tags; saved at once |  | Setup | F/FormReactivationSetup.cs:116 | – |
| `ReactivationPostcardFamMsg` ° | text | any, with tags; saved at once |  | Setup | F/FormReactivationSetup.cs:116 | – |
| `ReactivationPostcardsPerSheet` ° | int as text | 1, 3 or 4 | `3` | Setup | F/FormReactivationSetup.cs:143 | – |
| `ReactivationGroupByFamily` ° | bool | 0, 1 | `0` | Setup | F/FormReactivationSetup.cs:149 | – |
| `ReactivationDaysPast` ° | int | 0 to 10,000; blank = -1 | `1095` | Setup | F/FormReactivationSetup.cs:151, 154 | – |
| `ReactivationContactInterval` ° | int | 0 to 10,000; blank = -1 | `0` | Setup | F/FormReactivationSetup.cs:157, 160 | – |
| `ReactivationCountContactMax` ° | int | 0 to 10,000; blank = -1 | `0` | Setup | F/FormReactivationSetup.cs:163, 166 | – |
| `ReactivationStatusEmailed` | key | `definition` RecallUnschedStatus, needed | `0` | Setup | F/FormReactivationSetup.cs:169 | – |
| `ReactivationStatusMailed` | key | `definition` RecallUnschedStatus, needed | `0` | Setup | F/FormReactivationSetup.cs:170 | – |
| `ShowFeatureReactivations` ° | bool | 0, 1 | `0` | ShowFeatures | F/FormShowFeatures.cs:174 | – |

#### Appointments and schedule (M-D) (13 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `ApptPrintTimeStart` ° | time (datetime) | a time | `2011-01-01 00:00:00` | none | F/FormApptPrintSetup.cs:115 | – |
| `ApptPrintTimeStop` ° | time (datetime) | a time | `2011-01-01 23:00:00` | none | F/FormApptPrintSetup.cs:116 | – |
| `ApptPrintFontSize` ° | int as text | 2 to 50 | `8` | none | F/FormApptPrintSetup.cs:117 | – |
| `ApptPrintColumnsPerPage` ° | int | 1 to 255 | `10` | none | F/FormApptPrintSetup.cs:118 | – |
| `ApptPrintIsLandscape` ° | bool | 0, 1 | `1` | none | F/FormApptPrintSetup.cs:120 | – |
| `ApptPrintColorBehavior` ° | enum | `ApptPrintColorBehavior`: 0 FullColor, 1 LessColor, 2 Grayscale | `0` | none | F/FormApptPrintSetup.cs:122, 126, 130 | – |
| `AppointmentTypeShowPrompt` | bool | 0, 1 | `0` | Setup (menu) | F/FormApptTypes.cs:310 | **`replaceAppointmentTypes`** |
| `AppointmentTypeShowWarning` | bool | 0, 1 | `1` | Setup (menu) | F/FormApptTypes.cs:311 | **`replaceAppointmentTypes`** |
| `AppointmentTimeIncrement` | int | 5, 10 or 15 minutes | `10` | Setup | F/FormApptViews.cs:226 | – |
| `PlannedApptDaysPast` ° | int | 0 to 10,000 days; blank = -1 | `365` | none | F/FormTrackNextSetup.cs:57 | – |
| `PlannedApptDaysFuture` ° | int | 0 to 10,000 days; blank = -1 | `0` | none | F/FormTrackNextSetup.cs:58 | – |
| `UnschedDaysPast` ° | int | 0 to 10,000 days; blank = -1 | `365` | none | F/FormUnschedListSetup.cs:43 | – |
| `UnschedDaysFuture` ° | int | 0 to 10,000 days; blank = -1 | `-1` | none | F/FormUnschedListSetup.cs:44 | – |

#### Insurance setup and fees (M-F) (37 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `ItransImportFields` | flags | 1 Phone, 2 Address, 4 Name, 8 AddMissing | `0` | none | F/FormCarriers.cs:304 | – |
| `DefaultClaimForm` | key | `claimform`, hidden ones too, one of the practice's own | `1` | Setup | F/FormClaimForms.cs:253 | – |
| `SaveDXCSOAPAsXML` | bool | 0, 1 | `0` | Setup | F/FormClearinghouseEdit.cs:799 | – |
| `SaveDXCAttachments` | bool | 0, 1 | `1` | Setup | F/FormClearinghouseEdit.cs:805 | – |
| `SaveEDSAttachments` | bool | 0, 1 | `1` | Setup | F/FormClearinghouseEdit.cs:808 | – |
| `ClearinghouseDefaultEligibility` | key | `clearinghouse`; 0 = none | `23` | Setup | F/FormClearinghouses.cs:387, 412, 431; DI/Clearinghouses.cs:327 | `deleteClearinghouse` clears it |
| `ClearinghouseDefaultDent` | key | `clearinghouse`; 0 = none | `23` | Setup | F/FormClearinghouses.cs:391; DI/Clearinghouses.cs:327 | `deleteClearinghouse` clears it |
| `ClearinghouseDefaultMed` | key | `clearinghouse`; 0 = none | `0` | Setup | F/FormClearinghouses.cs:416; DI/Clearinghouses.cs:327 | `deleteClearinghouse` clears it |
| `ClaimReportComputerName` | text | a computer's name, not localhost or 127.0.0.1; asks to restart |  | Setup | F/FormClearinghouses.cs:490 | – |
| `Ins834ImportPath` ° | text | a folder |  | InsPlanEdit | F/FormEtrans834Import.cs:183 | – |
| `Ins834DropExistingPatPlans` ° | bool | 0, 1 | `0` | InsPlanEdit | F/FormEtrans834Preview.cs:244 | – |
| `Ins834IsPatientCreate` ° | bool | 0, 1 | `1` | InsPlanEdit | F/FormEtrans834Preview.cs:245 | – |
| `Ins834IsEmployerCreate` ° | bool | 0, 1 | `1` | InsPlanEdit | F/FormEtrans834Preview.cs:246 | – |
| `InsBlueBookAnonShareEnable` | enum | `InsBlueBookAnonShareEnable`: 0 Off, 1 OffNoPrompt, 2 On | `0` | Setup | F/FormInsBlueBookRules.cs:212 | **`saveInsBlueBookRules`** |
| `InsBlueBookUsePlanNumOverride` | bool | 0, 1 | `1` | Setup | F/FormInsBlueBookRules.cs:213 | **`saveInsBlueBookRules`** |
| `InsBlueBookAllowedFeeMethod` | enum | `InsBlueBookAllowedFeeMethod`: 0 Median, 1 Average, 2 MostRecent | `2` | Setup | F/FormInsBlueBookRules.cs:214 | **`saveInsBlueBookRules`** |
| `AllowedFeeSchedsAutomate` | enum | `AllowedFeeSchedsAutomate`: 0 None, 1 LegacyBlueBook, 2 BlueBook | `0` | Setup | F/FormInsBlueBookRules.cs:215 | **`saveInsBlueBookRules`** |
| `InsBlueBookUcrFeePercent` | int | 0 to 100 | `80` | Setup | F/FormInsBlueBookRules.cs:216 | **`saveInsBlueBookRules`** |
| `InsVerifyBenefitEligibilityDays` | int | 0 to 99,999 days | `90` | Setup | F/FormInsVerificationSetup.cs:95 | – |
| `InsVerifyPatientEnrollmentDays` | int | 0 to 99,999 days | `30` | Setup | F/FormInsVerificationSetup.cs:96 | – |
| `InsVerifyAppointmentScheduledDays` | int | 0 to 99,999 days | `7` | Setup | F/FormInsVerificationSetup.cs:97 | – |
| `InsVerifyDaysFromPastDueAppt` | int | 1 to 99,999 days | `1` | Setup | F/FormInsVerificationSetup.cs:98 | – |
| `InsVerifyBenefitEligibilityDaysMedicaid` | int | 0 to 99,999 days | `90` | Setup | F/FormInsVerificationSetup.cs:99 | – |
| `InsVerifyPatientEnrollmentDaysMedicaid` | int | 0 to 99,999 days | `30` | Setup | F/FormInsVerificationSetup.cs:100 | – |
| `InsVerifyAppointmentScheduledDaysMedicaid` | int | 0 to 99,999 days | `7` | Setup | F/FormInsVerificationSetup.cs:101 | – |
| `InsVerifyDaysFromPastDueApptMedicaid` | int | 1 to 99,999 days | `1` | Setup | F/FormInsVerificationSetup.cs:102 | – |
| `InsVerifyMedicaidFilingCodes` | list of keys | `insfilingcode` |  | Setup | F/FormInsVerificationSetup.cs:103 | – |
| `InsVerifyExcludePatVerify` | bool | 0, 1 | `0` | Setup | F/FormInsVerificationSetup.cs:104 | – |
| `InsVerifyFutureDateBenefitYear` | bool | 0, 1 | `0` | Setup | F/FormInsVerificationSetup.cs:105 | – |
| `InsVerifyFutureDatePatEnrollmentYear` | bool | 0, 1 | `0` | Setup | F/FormInsVerificationSetup.cs:106 | – |
| `InsVerifyExcludePatientClones` | bool | 0, 1 | `0` | Setup | F/FormInsVerificationSetup.cs:107 | – |
| `InsVerifyDefaultToCurrentUser` | bool | 0, 1 | `0` | Setup | F/FormInsVerificationSetup.cs:108 | – |
| `InsBatchVerifyCheckAnnualMax` | bool | 0, 1 | `0` | Setup | F/FormScheduledProcesses.cs:188 | – |
| `InsBatchVerifyCheckDeductible` | bool | 0, 1 | `0` | Setup | F/FormScheduledProcesses.cs:189 | – |
| `InsBatchVerifyCreateAdjustments` | bool | 0, 1 | `0` | Setup | F/FormScheduledProcesses.cs:190 | – |
| `InsBatchVerifyChangeInsHist` | bool | 0, 1 | `0` | Setup | F/FormScheduledProcesses.cs:191 | – |
| `InsBatchVerifyChangeEffectiveDates` | bool | 0, 1 | `0` | Setup | F/FormScheduledProcesses.cs:192 | – |

#### Chart and clinical (M-G) (29 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `SecurityGroupForStudents` ° | key | `usergroup`; asks to move the users too |  | Setup and SecurityAdmin | F/FormDentalSchoolSetup.cs:53 | – |
| `SecurityGroupForInstructors` ° | key | `usergroup`; asks to move the users too |  | Setup and SecurityAdmin | F/FormDentalSchoolSetup.cs:83 | – |
| `EhrRxAlertHighSeverity` ° | bool | 0, 1 | `0` | Setup; the codes SecurityAdmin | F/FormEhrSettings.cs:395 | – |
| `MeaningfulUseTwo` ° | int | 0 stage 1, 1 stage 2, 2 modified stage 2 | `0` | Setup; the codes SecurityAdmin | F/FormEhrSettings.cs:396 | – |
| `CQMDefaultEncounterCodeSystem` | text | the code system's name or blank |  | Setup; the codes SecurityAdmin; SecurityAdmin | F/FormEhrSettings.cs:397; F/FormEncounterTool.cs:148 | – |
| `PregnancyDefaultCodeSystem` ° | text | the code system's name or blank |  | Setup; the codes SecurityAdmin | F/FormEhrSettings.cs:398 | – |
| `AutomaticSummaryOfCareWebmail` | bool | 0, 1 |  | Setup; the codes SecurityAdmin | F/FormEhrSettings.cs:399 | – |
| `CQMDefaultEncounterCodeValue` | text | a code or `none` | `none` | Setup; the codes SecurityAdmin; SecurityAdmin | F/FormEhrSettings.cs:401, 404; F/FormEncounterTool.cs:147 | – |
| `PregnancyDefaultCodeValue` ° | text | a code or `none` | `none` | Setup; the codes SecurityAdmin | F/FormEhrSettings.cs:407, 410 | – |
| `EhrEmergencyNow` ° | bool | 0, 1 | `0` | Setup | F/FormEhrSetup.cs:102, 106 | – |
| `NistTimeServerUrl` ° | text | a host name that answered | `time.nist.gov` | Setup | F/FormEhrTimeSynch.cs:72 | – |
| `PerioRedProb` ° | int | 0 or more, one step at a time, saved at once | `4` | Setup | F/FormPerio.cs:895 | – |
| `PerioRedMGJ` ° | int | 0 or more, one step at a time, saved at once | `2` | Setup | F/FormPerio.cs:895 | – |
| `PerioRedGing` ° | int | 0 or more, one step at a time, saved at once | `2` | Setup | F/FormPerio.cs:895 | – |
| `PerioRedCAL` ° | int | 0 or more, one step at a time, saved at once | `6` | Setup | F/FormPerio.cs:895 | – |
| `PerioRedFurc` ° | int | 0 or more, one step at a time, saved at once | `1` | Setup | F/FormPerio.cs:895 | – |
| `PerioRedMob` ° | int | 0 or more, one step at a time, saved at once | `1` | Setup | F/FormPerio.cs:895 | – |
| `PerioRedAttGing` ° | int as text | mm or blank; no row = blank; logged | no row | Setup | F/FormPerio.cs:938 | – |
| `PerioColorCAL` ° | color (int) | ARGB | `-16777011` | none | F/FormPerioGraphicalSetup.cs:89 | – |
| `PerioColorFurcations` ° | color (int) | ARGB | `-16777216` | none | F/FormPerioGraphicalSetup.cs:90 | – |
| `PerioColorFurcationsRed` ° | color (int) | ARGB | `-7667712` | none | F/FormPerioGraphicalSetup.cs:91 | – |
| `PerioColorGM` ° | color (int) | ARGB | `-8388480` | none | F/FormPerioGraphicalSetup.cs:92 | – |
| `PerioColorMGJ` ° | color (int) | ARGB | `-29696` | none | F/FormPerioGraphicalSetup.cs:93 | – |
| `PerioColorProbing` ° | color (int) | ARGB | `-16744448` | none | F/FormPerioGraphicalSetup.cs:94 | – |
| `PerioColorProbingRed` ° | color (int) | ARGB | `-65536` | none | F/FormPerioGraphicalSetup.cs:95 | – |
| `PerioRecessionInsteadOfGM` ° | bool | no row = 0; logged | no row | Setup | F/FormPerioSetup.cs:119 | – |
| `PerioDefaultProbeDepths` | text | 192 digits or blank |  | Setup | F/FormPerioSetup.cs:137, 147 | – |
| `RxHasProc` | bool | 0, 1 | `0` | Setup | F/FormRxSetup.cs:98 | – |
| `DirectX11ToothChartUseIfAvail` ° | bool | on for every computer | `1` | GraphicsEdit | WPF/ToothChartRelay.cs:345 | – |

#### Images, sheets and forms (M-H) (19 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `ImageWindowingMin` ° | int | 0 to 255 | `64` | Setup | F/FormImagingSetup.cs:118 | – |
| `ImageWindowingMax` ° | int | 0 to 255 | `192` | Setup | F/FormImagingSetup.cs:119 | – |
| `AtoZfolderUsed` | enum | `DataStorageType`: 0 InDatabase, 1 LocalAtoZ, 2 DropboxAtoZ, 3 SftpAtoZ; log line under SecurityAdmin. Create AtoZ Folder sets it to 1 with only its own line, "Created AtoZ Folder" (Setup): a line of the API for the change is new there | `1` | Setup; SecurityAdmin too for 0 | F/FormPath.cs:428; Frm/FrmAtoZFoldersCreate.xaml.cs:81 | – |
| `DocPath` | text | the image folder: must exist with folders A to Z | `C:\OpenPmsImages\` | Setup | F/FormPath.cs:429; Frm/FrmAtoZFoldersCreate.xaml.cs:80 | – |
| `ExportPath` ° | text | a folder | `C:\OpenDentalExports\` | Setup | F/FormPath.cs:430 | – |
| `LetterMergePath` ° | text | a folder | `C:\OpenDentalLetters\` | Setup | F/FormPath.cs:431 | – |
| `SheetsDefaultInvoice` ° | key | `sheetdef`; 0 = the built-in one | `0` | Setup | F/FormSheetDefDefaults.cs:86 | – |
| `SheetsDefaultReceipt` ° | key | `sheetdef`; 0 = the built-in one | `0` | Setup | F/FormSheetDefDefaults.cs:86 | – |
| `SheetsDefaultLimited` ° | key | `sheetdef`; 0 = the built-in one | `0` | Setup | F/FormSheetDefDefaults.cs:86 | – |
| `SheetsDefaultStatement` ° | key | `sheetdef`; 0 = the built-in one | `0` | Setup | F/FormSheetDefDefaults.cs:86 | – |
| `SheetsDefaultRx` ° | key | `sheetdef`; 0 = the built-in one | `0` | Setup | F/FormSheetDefDefaults.cs:86 | – |
| `SheetsDefaultChartModule` ° | key | `sheetdef`; 0 = the built-in one | `0` | Setup | F/FormSheetDefDefaults.cs:86 | – |
| `SheetsDefaultTreatmentPlan` ° | key | `sheetdef`; 0 = the built-in one | `0` | Setup | F/FormSheetDefDefaults.cs:86 | – |
| `LabelPatientDefaultSheetDefNum` ° | key | `sheetdef`; 0 = the built-in one | `0` | Setup | F/FormSheetDefDefaults.cs:158 | – |
| `EformsSpaceBelowEachField` ° | int | 0 to 100 | `20` | Setup | Frm/FrmEFormSetup.xaml.cs:45 | – |
| `EformsSpaceToRightEachField` ° | int | 0 to 100 | `10` | Setup | Frm/FrmEFormSetup.xaml.cs:46 | – |
| `EFormImportAllergiesAsOther` ° | bool | no row = 1; logged | no row | Setup | Frm/FrmEFormSetup.xaml.cs:49 | – |
| `EFormImportProblemsAsOther` ° | bool | no row = 1; logged | no row | Setup | Frm/FrmEFormSetup.xaml.cs:56 | – |
| `PatientFormsShowConsent` ° | bool | 0, 1 | `0` | Setup | Frm/FrmSheetSetup.xaml.cs:37 | – |

#### Tasks, commlog and alerts (M-I) (9 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `TaskAttachmentCategory` | key | `definition` ImageCats, hidden ones too; 0 = none | `0` | DefEdit; Setup | F/FormDefEditImages.cs:243; F/FormTaskPreferences.cs:140 | `updateSettingValues` (designed); **`updateDefinition`** clears it |
| `TaskListAlwaysShowsAtBottom` | bool | 0, 1 | `0` | Setup | F/FormTaskPreferences.cs:131 | `updateSettingValues` (designed) |
| `TasksUseRepeating` | bool | 0, 1 | `0` | Setup | F/FormTaskPreferences.cs:132 | `updateSettingValues` (designed) |
| `TasksNewTrackedByUser` | bool | 0, 1 | `0` | Setup | F/FormTaskPreferences.cs:133 | `updateSettingValues` (designed) |
| `TasksShowOpenTickets` | bool | 0, 1 | `0` | Setup | F/FormTaskPreferences.cs:134 | `updateSettingValues` (designed) |
| `TaskSortApptDateTime` | bool | 0, 1 | `0` | Setup | F/FormTaskPreferences.cs:135 | `updateSettingValues` (designed) |
| `TasksForApptAllowMultiple` | bool | 0, 1 | `1` | Setup | F/FormTaskPreferences.cs:136 | `updateSettingValues` (designed) |
| `TaskCategoryShow` | bool | 0, 1 | `0` | Setup | F/FormTaskPreferences.cs:138 | `updateSettingValues` (designed) |
| `TasksGlobalFilterType` | enum | `EnumTaskFilterType`: 0 Disabled, 1 Default, 2 None, 3 Clinic, 4 Region | `0` | Setup | F/FormTaskPreferences.cs:139 | `updateSettingValues` (designed) |

#### Ledger, billing charges and card payments (M-J) (54 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `AccountShowCompletedPaymentPlans` ° | bool | a box in the Account module, saved at once for the whole practice | `0` | none | MM/ControlAccount.cs:268 | – |
| `ShowIncomeTransferManager` ° | bool | 0, 1 | `1` | Setup | F/FormAllocationsSetup.cs:181 | – |
| `ClaimPayByTotalSplitsAuto` ° | bool | 0, 1 | `1` | Setup | F/FormAllocationsSetup.cs:182 | – |
| `PrePayAllowedForTpProcs` | enum | `YN`: 0 Unknown (the default), 1 Yes, 2 No | `0` | Setup | F/FormAllocationsSetup.cs:183 | – |
| `IncomeTransfersMadeUponClaimReceived` | enum | `YN`: 0 Unknown (the default), 1 Yes, 2 No | `0` | Setup | F/FormAllocationsSetup.cs:184 | – |
| `TpUnearnedType` | key | `definition` PaySplitUnearnedType | `299` | Setup; DefEdit | F/FormAllocationsSetup.cs:185; O/DefL.cs:541 | **`updateDefinition`**, **`hideDefinition`** move it when it is hidden |
| `TpPrePayIsNonRefundable` | bool | 0, 1 | `0` | Setup | F/FormAllocationsSetup.cs:186 | – |
| `AdjustmentsOffsetEachOther` | bool | 0, 1 | `1` | Setup | F/FormAllocationsSetup.cs:187 | – |
| `ArManagerBillingTypes` | list of keys | `definition` BillingTypes; blank = all |  | Billing; Setup | F/FormArManager.cs:637; DI/Defs.cs:761 | **`mergeDefinitions`** moves a key in it |
| `ArManagerExcludeBadAddresses` ° | bool | 0, 1 | `1` | Billing | F/FormArManager.cs:638 | – |
| `ArManagerExcludeIfUnsentProcs` ° | bool | 0, 1 | `0` | Billing | F/FormArManager.cs:639 | – |
| `ArManagerExcludeInsPending` ° | bool | 0, 1 | `0` | Billing | F/FormArManager.cs:640 | – |
| `ArManagerLastTransTypes` ° | list | names of `TsiTransType` with commas; blank = all |  | Billing | F/FormArManager.cs:641 | – |
| `ArManagerSentAgeOfAccount` ° | text | blank (any), 30, 60 or 90 | `90` | Billing | F/FormArManager.cs:642 | – |
| `ArManagerSentDaysSinceLastPay` ° | int | 0 to 99,999 days | `90` | Billing | F/FormArManager.cs:643 | – |
| `ArManagerSentMinBal` ° | amount as text | -999,999 to 999,999 | `25.00` | Billing | F/FormArManager.cs:644 | – |
| `ArManagerUnsentAgeOfAccount` ° | text | blank (any), 30, 60 or 90 | `90` | Billing | F/FormArManager.cs:645 | – |
| `ArManagerUnsentDaysSinceLastPay` ° | int | 0 to 99,999 days | `90` | Billing | F/FormArManager.cs:646 | – |
| `ArManagerUnsentMinBal` ° | amount as text | -999,999 to 999,999 | `25.00` | Billing | F/FormArManager.cs:647 | – |
| `ArManagerExcludedExcludeBadAddresses` ° | bool | 0, 1 | `1` | Billing | F/FormArManager.cs:648 | – |
| `ArManagerExcludedExcludeIfUnsentProcs` ° | bool | 0, 1 | `0` | Billing | F/FormArManager.cs:649 | – |
| `ArManagerExcludedExcludeInsPending` ° | bool | 0, 1 | `0` | Billing | F/FormArManager.cs:650 | – |
| `ArManagerExcludedAgeOfAccount` ° | text | blank (any), 30, 60 or 90 | `90` | Billing | F/FormArManager.cs:651 | – |
| `ArManagerExcludedDaysSinceLastPay` ° | int | 0 to 99,999 days | `90` | Billing | F/FormArManager.cs:652 | – |
| `ArManagerExcludedMinBal` ° | amount as text | -999,999 to 999,999 | `25.00` | Billing | F/FormArManager.cs:653 | – |
| `CareCreditBatchProcessDateTime` | time (datetime) | a 24-hour time | `0001-01-01 00:00:00` | Setup or SecurityAdmin (its menu) | F/FormCareCreditSetup.cs:721 | **`saveProgramLink`** |
| `CareCreditBatchPullbackDateTime` | time (datetime) | a 24-hour time | `0001-01-01 00:00:00` | Setup or SecurityAdmin (its menu) | F/FormCareCreditSetup.cs:722 | **`saveProgramLink`** |
| `DateDepositsStarted` ° | date as text | the start date typed in a new deposit | `2006-02-13` | DepositSlips | F/FormDepositEdit.cs:852; DI/DatabaseMaintenances.cs:8263 | – |
| `FinanceChargeAPR` ° | number as text | 0 to 255 | `18` | Setup | F/FormFinanceCharges.cs:331 | – |
| `FinanceChargeLastRun` ° | date as text | set by a run |  | Setup | F/FormFinanceCharges.cs:332 | – |
| `FinanceChargeAtLeast` ° | amount as text | up to 100,000,000 either way; "0" or blank = none | `0` | Setup | F/FormFinanceCharges.cs:333 | – |
| `FinanceChargeOnlyIfOver` ° | amount as text | up to 100,000,000 either way; "0" or blank = none | `0` | Setup | F/FormFinanceCharges.cs:334 | – |
| `BillingChargeOrFinanceIsDefault` ° | text | `Finance` or `Billing` | `Finance` | Setup | F/FormFinanceCharges.cs:335, 343 | – |
| `BillingChargeAmount` ° | amount as text | up to 100,000,000 either way; "0" or blank = none | `2` | Setup | F/FormFinanceCharges.cs:341 | – |
| `BillingChargeLastRun` ° | date as text | set by a run | `0001-01-01` | Setup | F/FormFinanceCharges.cs:342 | – |
| `LateChargeDefaultBillingTypes` | list of keys | `definition` BillingTypes |  | Setup | F/FormLateCharges.cs:166; DI/Defs.cs:763 | **`mergeDefinitions`** moves a key in it |
| `LateChargeExcludeAccountNoTil` ° | bool | 0, 1 | `0` | Setup | F/FormLateCharges.cs:167 | – |
| `LateChargeExcludeExistingLateCharges` ° | bool | 0, 1 | `0` | Setup | F/FormLateCharges.cs:168 | – |
| `LateChargeExcludeBalancesLessThan` ° | amount as text | 0.01 to 100,000,000 or blank |  | Setup | F/FormLateCharges.cs:169 | – |
| `LateChargePercent` ° | int as text | 0 to 100,000,000 or blank |  | Setup | F/FormLateCharges.cs:170 | – |
| `LateChargeMin` ° | amount as text | 0 to 100,000,000 or blank |  | Setup | F/FormLateCharges.cs:171 | – |
| `LateChargeMax` ° | amount as text | 0 to 100,000,000 or blank |  | Setup | F/FormLateCharges.cs:172 | – |
| `LateChargeDateRangeEnd` ° | int as text | days ago, 0 to 100,000,000 |  | Setup | F/FormLateCharges.cs:173 | – |
| `LateChargeDateRangeStart` ° | int as text | days ago, 0 to 100,000,000 |  | Setup | F/FormLateCharges.cs:174 | – |
| `LateChargeLastRunDate` ° | date | set by a run |  | Setup | F/FormLateCharges.cs:391 | – |
| `TransworldServiceTimeDue` | time as text | a time or blank |  | SecurityAdmin or Setup (its menu) | F/FormTransworldSetup.cs:470 | **`saveProgramLink`** |
| `TransworldServiceSendFrequency` | text | a number and `FrequencyUnit` |  | SecurityAdmin or Setup (its menu) | F/FormTransworldSetup.cs:470 | **`saveProgramLink`** |
| `TransworldPaidInFullBillingType` | key | `definition` BillingTypes, needed | `0` | SecurityAdmin or Setup (its menu); Setup | F/FormTransworldSetup.cs:474; DI/Defs.cs:757 | **`saveProgramLink`**; **`mergeDefinitions`** moves it |
| `FamilyBalancerEnabled` ° | bool | 0, 1 | `0` | Database Maintenance's | Frm/FrmFamilyBalancerSetup.xaml.cs:82 | – |
| `FamilyBalancerUseFIFO` ° | bool | 1 FIFO, 0 Rigorous | `1` | Database Maintenance's | Frm/FrmFamilyBalancerSetup.xaml.cs:83 | – |
| `FamilyBalancerChangedSinceUseLastDayRun` ° | bool | 0, 1 | `0` | Database Maintenance's | Frm/FrmFamilyBalancerSetup.xaml.cs:84 | – |
| `FamilyBalancerTimeRun` ° | time (datetime) | a valid time | `0001-01-01 00:00:00` | Database Maintenance's | Frm/FrmFamilyBalancerSetup.xaml.cs:85 | – |
| `FamilyBalancerChangedSinceNumDays` ° | int | 0 to 255 days | `0` | Database Maintenance's | Frm/FrmFamilyBalancerSetup.xaml.cs:87 | – |
| `FamilyBalancerDeleteAllTransfers` ° | bool | 0, 1 | `0` | Database Maintenance's | Frm/FrmFamilyBalancerSetup.xaml.cs:89 | – |

#### Security and practice (M-K) (84 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `SecurityLockDate` | date as text | a date; 0001-01-01 = none; logged (SecurityGlobal) | `0001-01-01` | Central Manager: SecurityAdmin; SecurityAdmin | CM/CentralSyncHelper.cs:278, 416; CM/FormCentralSecurity.cs:100; F/FormSecurityLock.cs:103 | – |
| `SecurityLockDays` | int | 0 = none, 1 = today; above 3650 asks; logged (SecurityGlobal) | `0` | Central Manager: SecurityAdmin; SecurityAdmin | CM/CentralSyncHelper.cs:279, 417; CM/FormCentralSecurity.cs:101; F/FormSecurityLock.cs:104 | – |
| `CentralManagerSecurityLock` ° | bool | 0, 1 | `0` | Central Manager: SecurityAdmin | CM/CentralSyncHelper.cs:281, 419; CM/FormCentralSecurity.cs:103 | – |
| `BackupExcludeImageFolder` ° | bool | 0, 1 | `0` | Backup | F/FormBackup.cs:98 | – |
| `ArchiveDoBackupFirst` ° | bool | 0, 1 | `1` | Backup | F/FormBackup.cs:99 | – |
| `BackupFromPath` ° | text | a folder that ends with \ | `C:\mysql\data\` | Backup | F/FormBackup.cs:100 | – |
| `BackupToPath` ° | text | a folder that ends with \ | `D:\Backups\` | Backup | F/FormBackup.cs:101 | – |
| `BackupRestoreFromPath` ° | text | a folder that ends with \ | `D:\` | Backup | F/FormBackup.cs:102 | – |
| `BackupRestoreToPath` ° | text | a folder that ends with \ | `C:\mysql\data\` | Backup | F/FormBackup.cs:103 | – |
| `BackupRestoreAtoZToPath` ° | text | a folder that ends with \ | `C:\OpenDentalData\` | Backup | F/FormBackup.cs:104 | – |
| `ArchiveServerName` ° | text | any |  | Backup | F/FormBackup.cs:105 | – |
| `ArchiveUserName` ° | text | any |  | Backup | F/FormBackup.cs:106 | – |
| `ArchivePassHash` ° | credential | see 4.1 |  | Backup | F/FormBackup.cs:109 | – |
| `ArchiveKey` ° | credential | made by the first archive; see 4.1 |  | Backup | F/FormBackup.cs:680 | – |
| `ArchiveDate` ° | date | a date | `0001-01-01` | Backup | F/FormBackup.cs:758 | – |
| `ConnGroupCEMT` ° | key | `conngroup`; 0 = none | `0` | Central Manager: Setup | CM/FormCentralConnectionGroups.cs:79, 82 | – |
| `CentralManagerIsAutoLogon` ° | bool | 0, 1 | `0` | Central Manager: Setup | CM/FormCentralConnections.cs:205 | – |
| `CentralManagerUseDynamicMode` ° | bool | 0, 1 | `0` | Central Manager: Setup | CM/FormCentralConnections.cs:210 | – |
| `CentralManagerPassHash` ° | credential | see 4.1 |  | the old password | CM/FormCentralPasswordChange.cs:27 | – |
| `DomainLoginPath` ° | text | an LDAP address; logged |  | Central Manager: SecurityAdmin; SecurityAdmin | CM/FormCentralSecurity.cs:224; F/FormGlobalSecurity.cs:208 | – |
| `DomainLoginEnabled` ° | bool | logged | `0` | Central Manager: SecurityAdmin; SecurityAdmin | CM/FormCentralSecurity.cs:225; F/FormGlobalSecurity.cs:209 | – |
| `DomainObjectGuid` ° | text | read from the directory; a domain sign-in finds it while it is blank, and it is stored once a user with SecurityAdmin is signed in |  | Central Manager: SecurityAdmin; SecurityAdmin | CM/FormCentralSecurity.cs:227; F/FormGlobalSecurity.cs:210; B/DomainGuid.cs:57 | – |
| `ClinicListIsAlphabetical` ° | bool | 0, 1 | `0` | ClinicEdit (menu) | F/FormClinics.cs:436 | – |
| `UpdateInProgressOnComputerName` ° | text | a computer's name; blank = none |  | Setup; none (at start) | F/FormDatabaseMaintenance.cs:378; F/FormUpdateInProgress.cs:70; O/PrefL.cs:185, 208, 385, 413; O/ClassConvertDatabase.cs:322; B/MiscData.cs:646, 662 | – |
| `TimecardSecurityEnabled` | bool | logged | `0` | SecurityAdmin | F/FormGlobalSecurity.cs:198 | – |
| `TimecardUsersCantEditPastPayPeriods` | bool | logged | `0` | SecurityAdmin | F/FormGlobalSecurity.cs:199 | – |
| `TimecardUsersDontEditOwnCard` | bool | logged | `0` | SecurityAdmin | F/FormGlobalSecurity.cs:201 | – |
| `SecurityLogOffWithWindows` ° | bool | logged | `0` | SecurityAdmin | F/FormGlobalSecurity.cs:202 | – |
| `SecurityBadgesRequirePassword` ° | bool | logged | `1` | SecurityAdmin | F/FormGlobalSecurity.cs:204 | – |
| `DomainLoginForSigBoxes` ° | bool | no row = 1; logged | no row | SecurityAdmin | F/FormGlobalSecurity.cs:212 | – |
| `DefaultUserGroup` ° | key | `usergroup`; 0 = none; logged by the group's name | `0` | SecurityAdmin | F/FormGlobalSecurity.cs:218, 221 | – |
| `SecurityLogOffAllowUserOverride` ° | bool | logged | `0` | SecurityAdmin | F/FormGlobalSecurity.cs:223 | – |
| `PatientMaintainedOnUserChange` ° | bool | logged | `0` | SecurityAdmin | F/FormGlobalSecurity.cs:224 | – |
| `BackupReminderLastDateRun` ° | date | 9999-11-30 = no reminder; at start the program sets the day it reminded; logged | `2011-04-27` | SecurityAdmin; none for today's date alone, by itself in a save | F/FormGlobalSecurity.cs:234; MM/FormOpenDental.cs:773 | – |
| `LanguageAndRegion` ° | text | a culture's name; asks to restart | `en-US` | Setup | F/FormLanguageAndRegion.cs:52 | – |
| `SupplementalBackupEnabled` ° | bool | only to 0: turned off by the adoption, `0` in a new database, never on | `1` | none | – | – |
| `PracticeIsMedicalOnly` ° | bool | 0, 1 | `0` | Setup | F/FormPractice.cs:130 | – |
| `PracticeTitle` ° | text | any |  | Setup; SetupWizard | F/FormPractice.cs:131; UC/UserControlSetupWizPractice.cs:111 | – |
| `PracticeAddress` ° | text | any |  | Setup; SetupWizard | F/FormPractice.cs:132; UC/UserControlSetupWizPractice.cs:112 | – |
| `PracticeAddress2` ° | text | any |  | Setup; SetupWizard | F/FormPractice.cs:133; UC/UserControlSetupWizPractice.cs:113 | – |
| `PracticeCity` ° | text | any |  | Setup; SetupWizard | F/FormPractice.cs:134; UC/UserControlSetupWizPractice.cs:114 | – |
| `PracticeST` ° | text | any |  | Setup; SetupWizard | F/FormPractice.cs:135; UC/UserControlSetupWizPractice.cs:115 | – |
| `PracticeZip` ° | text | any |  | Setup; SetupWizard | F/FormPractice.cs:136; UC/UserControlSetupWizPractice.cs:116 | – |
| `PracticePhone` ° | text | 10 digits or blank (US and Canada) |  | Setup; SetupWizard | F/FormPractice.cs:137; UC/UserControlSetupWizPractice.cs:117 | – |
| `PracticeFax` ° | text | 10 digits or blank (US and Canada) |  | Setup; SetupWizard | F/FormPractice.cs:138; UC/UserControlSetupWizPractice.cs:118 | – |
| `UseBillingAddressOnClaims` ° | bool | 0, 1 | `0` | Setup | F/FormPractice.cs:139 | – |
| `PracticeBillingAddress` ° | text | any |  | Setup | F/FormPractice.cs:140 | – |
| `PracticeBillingAddress2` ° | text | any |  | Setup | F/FormPractice.cs:141 | – |
| `PracticeBillingCity` ° | text | any |  | Setup | F/FormPractice.cs:142 | – |
| `PracticeBillingST` ° | text | any |  | Setup | F/FormPractice.cs:143 | – |
| `PracticeBillingZip` ° | text | any |  | Setup | F/FormPractice.cs:144 | – |
| `PracticeBillingPhone` ° | text | 10 digits or blank (US and Canada) |  | Setup | F/FormPractice.cs:145 | – |
| `PracticePayToAddress` ° | text | any |  | Setup | F/FormPractice.cs:146 | – |
| `PracticePayToAddress2` ° | text | any |  | Setup | F/FormPractice.cs:147 | – |
| `PracticePayToCity` ° | text | any |  | Setup | F/FormPractice.cs:148 | – |
| `PracticePayToST` ° | text | any |  | Setup | F/FormPractice.cs:149 | – |
| `PracticePayToZip` ° | text | any |  | Setup | F/FormPractice.cs:150 | – |
| `PracticePayToPhone` ° | text | 10 digits or blank (US and Canada) |  | Setup | F/FormPractice.cs:151 | – |
| `PracticeBankNumber` ° | text | any; a bank account's numbers: not in a log line |  | Setup | F/FormPractice.cs:152 | – |
| `BankRouting` ° | text | any; a bank account's numbers: not in a log line |  | Setup | F/FormPractice.cs:154 | – |
| `BankAddress` ° | text | any |  | Setup | F/FormPractice.cs:155 | – |
| `PracticeDefaultProv` ° | key | `provider`, needed, with a fee schedule | `1` | Setup; SetupWizard | F/FormPractice.cs:157; UC/UserControlSetupWizPractice.cs:123; DI/DatabaseMaintenances.cs:8433 | – |
| `PracticeDefaultBillType` | key | `definition` BillingTypes, needed | `40` | Setup | F/FormPractice.cs:159; DI/DatabaseMaintenances.cs:1822; DI/Defs.cs:752 | **`mergeDefinitions`** moves it |
| `InsBillingProv` ° | key | 0 the practice's, -1 the treating provider, else `provider` | `0` | Setup | F/FormPractice.cs:163, 166, 169; DI/DatabaseMaintenances.cs:8296 | – |
| `ReplicationUserQueryServer` ° | key | `replicationserver`; 0 = none | `0` | ReplicationSetup | F/FormReplicationEdit.cs:59, 128, 133 | – |
| `ReplicationFailureAtServer_id` ° | int | only ever set to 0 |  | ReplicationSetup | F/FormReplicationSetup.cs:253 | – |
| `PayPlansIncludeInGlobalLock` | bool | stored the other way round: "Payment plans are not affected by the global lock" ticked = 0; no row = 1; logged (SecurityGlobal) | no row | SecurityAdmin | F/FormSecurityLock.cs:106 | – |
| `EasyNoClinics` ° | bool | the box unticked = 1; a click asks for Security Admin with a warning; saved and signalled before the others; log line under SecurityAdmin; asks to restart | `1` | SecurityAdmin, and ShowFeatures or SetupWizard for the window | O/Logic/RiskyStepL.cs:37 (`UpdateClinics`), for Show Features and the Setup Wizard | – |
| `EasyHideCapitation` ° | bool | the box unticked = 1; asks to restart | `1` | ShowFeatures; SetupWizard | F/FormShowFeatures.cs:160; UC/UserControlSetupWizFeatures.cs:66 | – |
| `EasyHideMedicaid` ° | bool | the box unticked = 1; asks to restart | `1` | ShowFeatures; SetupWizard | F/FormShowFeatures.cs:161; UC/UserControlSetupWizFeatures.cs:67 | – |
| `EasyHidePublicHealth` | bool | the box unticked = 1; asks to restart | `1` | ShowFeatures | F/FormShowFeatures.cs:162 | – |
| `EasyHideDentalSchools` | bool | the box unticked = 1; asks to restart | `1` | ShowFeatures | F/FormShowFeatures.cs:163 | – |
| `EasyHideHospitals` ° | bool | the box unticked = 1; asks to restart | `1` | ShowFeatures | F/FormShowFeatures.cs:164 | – |
| `EasyHideInsurance` ° | bool | the box unticked = 1; asks to restart | `0` | ShowFeatures; SetupWizard | F/FormShowFeatures.cs:165; UC/UserControlSetupWizFeatures.cs:68 | – |
| `EasyHideClinical` ° | bool | the box unticked = 1; asks to restart | `0` | ShowFeatures; SetupWizard | F/FormShowFeatures.cs:166; UC/UserControlSetupWizFeatures.cs:69 | – |
| `EasyBasicModules` ° | bool | asks to restart | `0` | ShowFeatures | F/FormShowFeatures.cs:167 | – |
| `EasyHideRepeatCharges` ° | bool | the box unticked = 1; asks to restart | `1` | ShowFeatures | F/FormShowFeatures.cs:168 | – |
| `ShowFeatureMedicalInsurance` ° | bool | asks to restart | `0` | ShowFeatures; SetupWizard | F/FormShowFeatures.cs:169; UC/UserControlSetupWizFeatures.cs:71 | – |
| `ShowFeatureEhr` | bool | asks to restart |  | ShowFeatures; SetupWizard | F/FormShowFeatures.cs:170; UC/UserControlSetupWizFeatures.cs:72 | – |
| `ShowFeatureEnterprise` ° | bool | asks to restart | `0` | ShowFeatures | F/FormShowFeatures.cs:173 | – |
| `EraShowControlIdFilter` ° | bool | asks to restart | `0` | ShowFeatures | F/FormShowFeatures.cs:175 | – |
| `ShowFeatureLateCharges` ° | bool | asks to restart | `0` | ShowFeatures | F/FormShowFeatures.cs:176 | – |
| `TerminalClosePassword` ° | credential | see 4.1 |  | Setup | F/FormTerminalManager.cs:43 | – |
| `UpdateDateTime` ° | datetime | a time ahead, or 0001-01-01 | `0001-01-01 00:00:00` | UpdateInstall | F/FormUpdateSetup.cs:158 | – |

#### Reports (with M-K) (22 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `AllocatorProvider1_ToolHasRun` ° | bool | rows made by the install button | no row | Setup | O/FormInstallAllocator_Provider.cs:86 | – |
| `AllocatorProvider1_Use` ° | bool | rows made by the install button | no row | Setup | O/FormInstallAllocator_Provider.cs:87 | – |
| `ReportingServerSslCa` ° | text | a CA certificate as PEM text or blank |  | Setup | F/FormReportSetup.cs:246, 257, 265 | – |
| `ReportsPPOwriteoffDefaultToProcDate` ° | int | 0 insurance payment date, 1 procedure date, 2 claim date | `0` | Setup | F/FormReportSetup.cs:301 | – |
| `ReportsShowPatNum` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:302 | – |
| `ReportPandIschedProdSubtractsWO` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:303 | – |
| `ReportPandIhasClinicInfo` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:304 | – |
| `ReportPandIhasClinicBreakdown` ° | bool | 0, 1 | `1` | Setup | F/FormReportSetup.cs:305 | – |
| `ProviderPayrollAllowToday` ° | bool | 0, 1 | `1` | Setup | F/FormReportSetup.cs:306 | – |
| `NetProdDetailUseSnapshotToday` ° | bool | 0, 1 | `1` | Setup | F/FormReportSetup.cs:307 | – |
| `ReportsWrapColumns` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:308 | – |
| `ReportsIncompleteProcsNoNotes` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:309 | – |
| `ReportsIncompleteProcsUnsigned` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:310 | – |
| `TreatFinderProcsAllGeneral` ° | bool | 0, 1 | `1` | Setup | F/FormReportSetup.cs:312 | – |
| `ReportsShowHistory` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:313 | – |
| `OutstandingInsReportDateFilterTab` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:314 | – |
| `ReportsDoShowHiddenTPPrepayments` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:315 | – |
| `UserQueryDefaultRaw` ° | bool | 0, 1 | `0` | Setup | F/FormReportSetup.cs:316 | – |
| `ReportsIncompleteProcsExcludeCodes` ° | list | procedure codes with commas | `D9986,D9987` | Setup | F/FormReportSetup.cs:317 | – |
| `BirthdayPostcardMsg` ° | text | any, with tags | `Dear ?FName,  Happy ?AgeOrdinal Birt…` | Reports | FR/FormRpBirthday.cs:104 | – |
| `ClaimProcsNotBilledToInsAutoGroup` ° | bool | 0, 1 | `1` | none | FR/FormRpProcNotBilledIns.cs:471 | – |
| `UdsPlusDentalLineCodes` ° | JSON | lines of codes; a wrong one is refused; logged |  | Setup | FR/FormRpUdsPlusSetup.cs:118 | – |

#### Accounting, time clock and supplies (M-L) (19 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `AccountingDepositAccounts` | list of keys | `account` |  | AccountingEdit | F/FormAccountingSetup.cs:146 | `saveAccountingSetup` (designed) |
| `AccountingIncomeAccount` | key | `account` |  | AccountingEdit | F/FormAccountingSetup.cs:149 | `saveAccountingSetup` (designed) |
| `AccountingCashIncomeAccount` | key | `account` |  | AccountingEdit | F/FormAccountingSetup.cs:155 | `saveAccountingSetup` (designed) |
| `PayPeriodIntervalSetting` | enum | `PayPeriodInterval`: 0 Weekly, 1 BiWeekly, 2 Monthly, 3 SemiMonthly | `0` | Setup | F/FormPayPeriodManager.cs:528, 531, 534, 537 | `createPayPeriods` (designed) |
| `PayPeriodPayDay` | int | 0 none, 1 Sunday to 7 Saturday | `0` | Setup | F/FormPayPeriodManager.cs:539 | `createPayPeriods` (designed) |
| `PayPeriodPayAfterNumberOfDays` | int | 1 to 200; blank = 0 | `5` | Setup | F/FormPayPeriodManager.cs:540 | `createPayPeriods` (designed) |
| `PayPeriodPayDateExcludesWeekends` | bool | 0, 1 | `1` | Setup | F/FormPayPeriodManager.cs:541 | `createPayPeriods` (designed) |
| `PayPeriodPayDateBeforeWeekend` | bool | 0, 1 | `1` | Setup | F/FormPayPeriodManager.cs:543, 546 | `createPayPeriods` (designed) |
| `QuickBooksCompanyFile` ° | text | a file's path |  | AccountingEdit | F/FormQuickBooksSetup.cs:125, 179, 233 | – |
| `QuickBooksDepositAccounts` ° | list | names of QuickBooks with commas |  | AccountingEdit | F/FormQuickBooksSetup.cs:234 | – |
| `QuickBooksIncomeAccount` ° | list | names of QuickBooks with commas |  | AccountingEdit | F/FormQuickBooksSetup.cs:235 | – |
| `QuickBooksClassRefsEnabled` ° | bool | 0, 1 | `0` | AccountingEdit | F/FormQuickBooksSetup.cs:236 | – |
| `QuickBooksClassRefs` ° | list | names of QuickBooks with commas |  | AccountingEdit | F/FormQuickBooksSetup.cs:237 | – |
| `TimeCardsUseDecimalInsteadOfColon` | bool | 0, 1 | `0` | Setup | F/FormTimeCardSetup.cs:183 | – |
| `TimeCardsMakesAdjustmentsForOverBreaks` | bool | 0, 1 | `0` | Setup | F/FormTimeCardSetup.cs:189 | – |
| `TimeCardShowSeconds` | bool | 0, 1 | `0` | Setup | F/FormTimeCardSetup.cs:195 | – |
| `ADPCompanyCode` ° | text | 2 or 3 letters or digits, or blank |  | Setup | F/FormTimeCardSetup.cs:271 | – |
| `ADPRunIID` ° | text | any |  | Setup | F/FormTimeCardSetup.cs:274 | – |
| `AccountingLockDate` | date as text | a date or blank; logged |  | SecurityAdmin | Frm/FrmAccountingLock.xaml.cs:43 | `setAccountingLockDate` (designed) |

#### Statements and aging (routed) (35 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `BillingEmailSubject` ° | text | at most 200 characters; a clinic can have its own | `Statement for account [PatNum]` | Billing (its list) | B/BillingDefaultsByClinic.cs:153 | – |
| `BillingEmailBodyText` ° | text | any, with tags; a clinic can have its own (`clinicpref`) | `Statement attached for [nameFL], acc…` | Billing (its list) | B/BillingDefaultsByClinic.cs:153 | – |
| `BillingEmailType` ° | enum | `EmailType`: 0 Regular, 1 Html, 2 RawHtml; a clinic can have its own | `0` | Billing (its list) | B/BillingDefaultsByClinic.cs:153 | – |
| `BillingEmailIncludeAutograph` ° | bool | a clinic can have its own | `0` | Billing (its list) | B/BillingDefaultsByClinic.cs:153 | – |
| `BillingDefaultsInvoiceNote` ° | text | any, with tags; a clinic can have its own (`clinicpref`) |  | Billing (its list) | B/BillingDefaultsByClinic.cs:153 | – |
| `BillingDefaultsLastDays` ° | int | 0 to 255 days | `45` | Billing (its list) | F/FormBillingDefaults.cs:264 | – |
| `BillingDefaultsIntermingle` ° | bool | 0, 1 | `0` | Billing (its list) | F/FormBillingDefaults.cs:265 | – |
| `BillingDefaultsSinglePatient` ° | bool | 0, 1 | `0` | Billing (its list) | F/FormBillingDefaults.cs:266 | – |
| `BillingIncludeChanged` ° | bool | 0, 1 | `1` | Billing | F/FormBillingOptions.cs:320 | – |
| `BillingSelectBillingTypes` | list of keys | `definition` BillingTypes; blank = all |  | Billing; Setup | F/FormBillingOptions.cs:321; DI/Defs.cs:762 | **`mergeDefinitions`** moves a key in it |
| `BillingAgeOfAccount` ° | text | blank (any), 30, 60 or 90 |  | Billing | F/FormBillingOptions.cs:322 | – |
| `BillingDaysExcludeInsPending` ° | int | 0 to 50,000 days | `0` | Billing | F/FormBillingOptions.cs:323 | – |
| `BillingExcludeBadAddresses` ° | bool | 0, 1 |  | Billing | F/FormBillingOptions.cs:324 | – |
| `BillingExcludeInactive` ° | bool | 0, 1 | `0` | Billing | F/FormBillingOptions.cs:325 | – |
| `BillingExcludeNegative` ° | bool | the box "Show negative balances" unticked = 1 |  | Billing | F/FormBillingOptions.cs:326 | – |
| `BillingExcludeInsPending` ° | bool | 0, 1 | `0` | Billing | F/FormBillingOptions.cs:327 | – |
| `BillingExcludeIfUnsentProcs` ° | bool | 0, 1 | `0` | Billing | F/FormBillingOptions.cs:328 | – |
| `BillingExcludeLessThan` ° | amount as text | up to 100,000,000 or blank |  | Billing | F/FormBillingOptions.cs:329 | – |
| `BillingIgnoreInPerson` ° | bool | 0, 1 | `0` | Billing | F/FormBillingOptions.cs:330 | – |
| `BillingDefaultsNote` ° | text | any, with tags; a clinic can have its own (`clinicpref`) |  | Billing; Billing (its list) | F/FormBillingOptions.cs:331; B/BillingDefaultsByClinic.cs:153 | – |
| `BillingSelectInsFilingCodes` ° | list of keys | `insfilingcode`; blank = unspecified, -1 = all |  | Billing | F/FormBillingOptions.cs:332 | – |
| `BillingDefaultServiceDateView` ° | bool | 0, 1 | `0` | Billing | F/FormBillingOptions.cs:333 | – |
| `BillingUseElectronic` ° | enum | `BillingUseElectronicEnum`: 0 None, 1 EHG, 2 POS, 3 ClaimX, 4 EDS | `0` | Billing (its list) | F/FormEbillSetup.cs:338 | – |
| `BillingElectVendorId` ° | text | any |  | Billing (its list) | F/FormEbillSetup.cs:339 | – |
| `BillingElectVendorPMSCode` ° | text | any |  | Billing (its list) | F/FormEbillSetup.cs:340 | – |
| `BillingElectCreditCardChoices` ° | list | `MC`, `V`, `D`, `A` | `V,MC` | Billing (its list) | F/FormEbillSetup.cs:341 | – |
| `BillingElectCreatePDF` ° | bool | 0, 1 | `1` | Billing (its list) | F/FormEbillSetup.cs:342 | – |
| `BillingElectStmtUploadURL` ° | text | an address; blank becomes the default | `https://claimconnect.dentalxchange.c…` | Billing (its list) | F/FormEbillSetup.cs:343 | – |
| `BillingElectStmtOutputPathPos` ° | text | a folder that exists; only the chosen kind's is saved |  | Billing (its list) | F/FormEbillSetup.cs:344 | – |
| `BillingElectIncludeClinicNums` ° | bool | 0, 1 | `0` | Billing (its list) | F/FormEbillSetup.cs:345 | – |
| `BillingElectStmtOutputPathClaimX` ° | text | a folder that exists; only the chosen kind's is saved |  | Billing (its list) | F/FormEbillSetup.cs:346 | – |
| `BillingElectStmtOutputPathEds` ° | text | a folder that exists; only the chosen kind's is saved | `C:\EDS\STATEMENTS` | Billing (its list) | F/FormEbillSetup.cs:347 | – |
| `BillingElectIncludeAdjustDescript` ° | bool | 0, 1 | `1` | Billing (its list) | F/FormEbillSetup.cs:348 | – |
| `StatementAutoSendEmail` ° | enum | `StatementAutoSendMode`: 0 Never, 1 Ask, 2 Always; logged | no row | Setup | Frm/FrmStatementSendSetup.xaml.cs:50 | – |
| `StatementAutoSendSMS` ° | enum | `StatementAutoSendMode`: 0 Never, 1 Ask, 2 Always; logged | no row | Setup | Frm/FrmStatementSendSetup.xaml.cs:50 | – |

#### Recalls (routed) (37 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `RecallPostcardsPerSheet` ° | int as text | 1, 3 or 4 | `3` | Setup | F/FormRecallSetup.cs:388 | – |
| `RecallCardsShowReturnAdd` ° | bool | 0, 1 | `1` | Setup | F/FormRecallSetup.cs:393 | – |
| `RecallGroupByFamily` ° | bool | 0, 1 | `0` | Setup | F/FormRecallSetup.cs:394 | – |
| `RecallDaysPast` ° | int | 0 to 10,000; blank = -1 | `1095` | Setup | F/FormRecallSetup.cs:396, 399 | – |
| `RecallDaysFuture` ° | int | 0 to 10,000; blank = -1 | `7` | Setup | F/FormRecallSetup.cs:402, 405 | – |
| `RecallExcludeIfAnyFutureAppt` ° | bool | 0, 1 | `0` | Setup | F/FormRecallSetup.cs:407 | – |
| `RecallAdjustRight` ° | double | -100,000,000 to 100,000,000 | `0` | Setup | F/FormRecallSetup.cs:408 | – |
| `RecallAdjustDown` ° | double | -100,000,000 to 100,000,000 | `0` | Setup | F/FormRecallSetup.cs:409 | – |
| `RecallStatusEmailed` | key | `definition` RecallUnschedStatus, needed | `247` | Setup | F/FormRecallSetup.cs:411 | – |
| `RecallStatusMailed` | key | `definition` RecallUnschedStatus, needed | `142` | Setup | F/FormRecallSetup.cs:412 | – |
| `RecallStatusTexted` | key | `definition` RecallUnschedStatus, needed | `293` | Setup | F/FormRecallSetup.cs:413 | – |
| `RecallStatusEmailedTexted` | key | `definition` RecallUnschedStatus, needed | `294` | Setup | F/FormRecallSetup.cs:414 | – |
| `RecallTypesShowingInList` ° | list of keys | `recalltype` | `1,3` | Setup | F/FormRecallSetup.cs:416 | – |
| `RecallShowIfDaysFirstReminder` ° | int | 0 to 10,000; blank = -1, after "Initial Reminder box should not be blank, or the recall list will be blank." | `90` | Setup | F/FormRecallSetup.cs:418, 421 | – |
| `RecallShowIfDaysSecondReminder` ° | int | 0 to 10,000; blank = -1 | `182` | Setup | F/FormRecallSetup.cs:424, 427 | – |
| `RecallMaxNumberReminders` ° | int | 0 to 10,000; blank = -1 | `4` | Setup | F/FormRecallSetup.cs:430, 433 | – |
| `RecallMaxNumberAutoReminders` ° | int | 0 to 10,000; blank = -1 | `4` | Setup | F/FormRecallSetup.cs:436, 439 | – |
| `RecallUseEmailIfHasEmailAddress` ° | bool | 0, 1 | `0` | Setup | F/FormRecallSetup.cs:441 | – |
| `RecallAgeAdult` ° | int | 0 to 127 | `12` | Setup | F/FormRecallTypeEdit.cs:324 | – |
| `RecallTypeSpecialProphy` ° | key | `recalltype`; 0 = none; one type holds only one of the three | `1` | Setup | F/FormRecallTypeEdit.cs:373, 386, 400, 413 | – |
| `RecallTypeSpecialChildProphy` ° | key | `recalltype`; 0 = none; one type holds only one of the three | `2` | Setup | F/FormRecallTypeEdit.cs:377, 390, 403, 417 | – |
| `RecallTypeSpecialPerio` ° | key | `recalltype`; 0 = none; one type holds only one of the three | `3` | Setup | F/FormRecallTypeEdit.cs:381, 394, 407, 420 | – |
| `RecallEmailSubject` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `Continuing Care Reminder` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallEmailMessage` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `[NameF], you are due for your regula…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallEmailFamMsg` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `You are due for your regular dental…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallPostcardMessage` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `You are due for your regular dental…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallPostcardFamMsg` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `You are due for your regular dental…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallEmailSubject2` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `Continuing Care Reminder` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallEmailMessage2` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `[NameF], you are due for your regula…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallEmailFamMsg2` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `You are due for your regular dental…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallPostcardMessage2` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `You are due for your regular dental…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallPostcardFamMsg2` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `You are due for your regular dental…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallEmailSubject3` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `Continuing Care Reminder` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallEmailMessage3` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `[NameF], you are due for your regula…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallEmailFamMsg3` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `You are due for your regular dental…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallPostcardMessage3` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `You are due for your regular dental…` | Setup | DI/LanguagePats.cs:187 | – |
| `RecallPostcardFamMsg3` ° | text | any, with tags; saved at once in the practice's language, another language goes to `setLanguagePat` | `You are due for your regular dental…` | Setup | DI/LanguagePats.cs:187 | – |

#### E-mail, texts and confirmations (15 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `ConfirmPostcardMessage` ° | text | any, with tags; saved at once | `We would like to confirm your appoin…` | Setup | F/FormConfirmationsSetup.cs:116 | – |
| `ConfirmPostcardFamMessage` ° | text | any, with tags; saved at once | `We would like to confirm your appoin…` | Setup | F/FormConfirmationsSetup.cs:116 | – |
| `ConfirmEmailSubject` ° | text | any, with tags; saved at once | `Appointment Confirmation` | Setup | F/FormConfirmationsSetup.cs:116 | – |
| `ConfirmEmailMessage` ° | text | any, with tags; saved at once | `[NameF], we would like to confirm yo…` | Setup | F/FormConfirmationsSetup.cs:116 | – |
| `ConfirmEmailFamMessage` ° | text | any, with tags; saved at once | `We would like to confirm your appoin…` | Setup | F/FormConfirmationsSetup.cs:116 | – |
| `ConfirmTextMessage` ° | text | any, with tags; saved at once | `[NameF], we would like to confirm yo…` | Setup | F/FormConfirmationsSetup.cs:116 | – |
| `ConfirmTextFamMessage` ° | text | any, with tags; saved at once | `We would like to confirm your appoin…` | Setup | F/FormConfirmationsSetup.cs:116 | – |
| `ConfirmStatusEmailed` ° | key | `definition` ApptConfirmed, hidden ones too; 0 = none | `252` | Setup | F/FormConfirmationsSetup.cs:126 | – |
| `ConfirmStatusTextMessaged` ° | key | `definition` ApptConfirmed, hidden ones too; 0 = none | `255` | Setup | F/FormConfirmationsSetup.cs:127 | – |
| `ConfirmGroupByFamily` ° | bool | 0, 1 | `0` | Setup | F/FormConfirmationsSetup.cs:128 | – |
| `EmailDefaultAddressNum` ° | key | `emailaddress`, not a user's own |  | Setup | F/FormEmailAddresses.cs:119 | – |
| `EmailNotifyAddressNum` ° | key | `emailaddress`, not a user's own | `0` | Setup | F/FormEmailAddresses.cs:135 | – |
| `EmailInboxCheckInterval` ° | int | 1 to 60 minutes | `5` | Setup | F/FormEmailAddresses.cs:171 | – |
| `EmailDisclaimerIsOn` ° | bool | 0, 1 | `1` | Setup | F/FormEmailAddresses.cs:172 | – |
| `EmailMasterTemplate` ° | text | HTML | `<!DOCTYPE HTML PUBLIC "-//W3C//DTD H…` | none | Frm/FrmEmailMasterTemplate.xaml.cs:34 | – |

#### HL7 (3 keys)

| PrefName | Type | Values | New database | Permission | Written by | Operation |
|---|---|---|---|---|---|---|
| `HL7FolderOut` | text | a folder; needed unless an HL7 definition is on |  | SecurityAdmin | F/FormEClinicalWorks.cs:321; F/FormMountainside.cs:77 | **`saveProgramLink`** |
| `HL7FolderIn` | text | a folder; needed unless standalone |  | SecurityAdmin | F/FormEClinicalWorks.cs:322 | **`saveProgramLink`** |
| `MedLabReconcileDone` | bool | set once | `1` | none (at opening) | F/FormMedLabs.cs:50 | – |

### 3.2 The gap list

298 keys of section 3 have no operation and are named by no area's document. Of the others, 41 have an operation (specified, coming or designed) and 61 are named by a document that gives them no operation. In section 2, 240 of the 358 keys
are named by no document; the operation of section 5 is theirs.

| Area | Keys | Which |
|---|---|---|
| Setup lists (M-A) | 3 | `LanguagesIndicateNone`, `WikiCreatePageFromLink`, `WikiDetectLinks` |
| Procedures (M-B) | 2 | `DefaultCCProcs`, `ProcCodeListShowHidden` |
| Patients and family (M-C) | 11 | `ReactivationContactInterval`, `ReactivationCountContactMax`, `ReactivationDaysPast`, `ReactivationEmailFamMsg`, `ReactivationEmailMessage`, `ReactivationEmailSubject`, `ReactivationGroupByFamily`, `ReactivationPostcardFamMsg`, `ReactivationPostcardMessage`, `ReactivationPostcardsPerSheet`, `ShowFeatureReactivations` |
| Appointments and schedule (M-D) | 10 | `ApptPrintColorBehavior`, `ApptPrintColumnsPerPage`, `ApptPrintFontSize`, `ApptPrintIsLandscape`, `ApptPrintTimeStart`, `ApptPrintTimeStop`, `PlannedApptDaysFuture`, `PlannedApptDaysPast`, `UnschedDaysFuture`, `UnschedDaysPast` |
| Insurance setup and fees (M-F) | 4 | `Ins834DropExistingPatPlans`, `Ins834ImportPath`, `Ins834IsEmployerCreate`, `Ins834IsPatientCreate` |
| Chart and clinical (M-G) | 24 | `DirectX11ToothChartUseIfAvail`, `EhrEmergencyNow`, `EhrRxAlertHighSeverity`, `MeaningfulUseTwo`, `NistTimeServerUrl`, `PerioColorCAL`, `PerioColorFurcations`, `PerioColorFurcationsRed`, `PerioColorGM`, `PerioColorMGJ`, `PerioColorProbing`, `PerioColorProbingRed`, `PerioRecessionInsteadOfGM`, `PerioRedAttGing`, `PerioRedCAL`, `PerioRedFurc`, `PerioRedGing`, `PerioRedMGJ`, `PerioRedMob`, `PerioRedProb`, `PregnancyDefaultCodeSystem`, `PregnancyDefaultCodeValue`, `SecurityGroupForInstructors`, `SecurityGroupForStudents` |
| Images, sheets and forms (M-H) | 17 | `EFormImportAllergiesAsOther`, `EFormImportProblemsAsOther`, `EformsSpaceBelowEachField`, `EformsSpaceToRightEachField`, `ExportPath`, `ImageWindowingMax`, `ImageWindowingMin`, `LabelPatientDefaultSheetDefNum`, `LetterMergePath`, `PatientFormsShowConsent`, `SheetsDefaultChartModule`, `SheetsDefaultInvoice`, `SheetsDefaultLimited`, `SheetsDefaultReceipt`, `SheetsDefaultRx`, `SheetsDefaultStatement`, `SheetsDefaultTreatmentPlan` |
| Ledger, billing charges and card payments (M-J) | 42 | `AccountShowCompletedPaymentPlans`, `ArManagerExcludeBadAddresses`, `ArManagerExcludeIfUnsentProcs`, `ArManagerExcludeInsPending`, `ArManagerExcludedAgeOfAccount`, `ArManagerExcludedDaysSinceLastPay`, `ArManagerExcludedExcludeBadAddresses`, `ArManagerExcludedExcludeIfUnsentProcs`, `ArManagerExcludedExcludeInsPending`, `ArManagerExcludedMinBal`, `ArManagerLastTransTypes`, `ArManagerSentAgeOfAccount`, `ArManagerSentDaysSinceLastPay`, `ArManagerSentMinBal`, `ArManagerUnsentAgeOfAccount`, `ArManagerUnsentDaysSinceLastPay`, `ArManagerUnsentMinBal`, `BillingChargeAmount`, `BillingChargeLastRun`, `BillingChargeOrFinanceIsDefault`, `ClaimPayByTotalSplitsAuto`, `DateDepositsStarted`, `FamilyBalancerChangedSinceNumDays`, `FamilyBalancerChangedSinceUseLastDayRun`, `FamilyBalancerDeleteAllTransfers`, `FamilyBalancerEnabled`, `FamilyBalancerTimeRun`, `FamilyBalancerUseFIFO`, `FinanceChargeAPR`, `FinanceChargeAtLeast`, `FinanceChargeLastRun`, `FinanceChargeOnlyIfOver`, `LateChargeDateRangeEnd`, `LateChargeDateRangeStart`, `LateChargeExcludeAccountNoTil`, `LateChargeExcludeBalancesLessThan`, `LateChargeExcludeExistingLateCharges`, `LateChargeLastRunDate`, `LateChargeMax`, `LateChargeMin`, `LateChargePercent`, `ShowIncomeTransferManager` |
| Security and practice (M-K) | 74 | `ArchiveDate`, `ArchiveDoBackupFirst`, `ArchiveKey`, `ArchivePassHash`, `ArchiveServerName`, `ArchiveUserName`, `BackupExcludeImageFolder`, `BackupFromPath`, `BackupReminderLastDateRun`, `BackupRestoreAtoZToPath`, `BackupRestoreFromPath`, `BackupRestoreToPath`, `BackupToPath`, `BankAddress`, `BankRouting`, `CentralManagerIsAutoLogon`, `CentralManagerPassHash`, `CentralManagerSecurityLock`, `CentralManagerUseDynamicMode`, `ClinicListIsAlphabetical`, `ConnGroupCEMT`, `DefaultUserGroup`, `DomainLoginEnabled`, `DomainLoginForSigBoxes`, `DomainLoginPath`, `DomainObjectGuid`, `EasyBasicModules`, `EasyHideCapitation`, `EasyHideClinical`, `EasyHideHospitals`, `EasyHideInsurance`, `EasyHideMedicaid`, `EasyHideRepeatCharges`, `EasyNoClinics`, `EraShowControlIdFilter`, `InsBillingProv`, `LanguageAndRegion`, `PatientMaintainedOnUserChange`, `PracticeAddress`, `PracticeAddress2`, `PracticeBankNumber`, `PracticeBillingAddress`, `PracticeBillingAddress2`, `PracticeBillingCity`, `PracticeBillingPhone`, `PracticeBillingST`, `PracticeBillingZip`, `PracticeCity`, `PracticeDefaultProv`, `PracticeFax`, `PracticeIsMedicalOnly`, `PracticePayToAddress`, `PracticePayToAddress2`, `PracticePayToCity`, `PracticePayToPhone`, `PracticePayToST`, `PracticePayToZip`, `PracticePhone`, `PracticeST`, `PracticeTitle`, `PracticeZip`, `ReplicationFailureAtServer_id`, `ReplicationUserQueryServer`, `SecurityBadgesRequirePassword`, `SecurityLogOffAllowUserOverride`, `SecurityLogOffWithWindows`, `ShowFeatureEnterprise`, `ShowFeatureLateCharges`, `ShowFeatureMedicalInsurance`, `SupplementalBackupEnabled`, `TerminalClosePassword`, `UpdateDateTime`, `UpdateInProgressOnComputerName`, `UseBillingAddressOnClaims` |
| Reports (with M-K) | 22 | `AllocatorProvider1_ToolHasRun`, `AllocatorProvider1_Use`, `BirthdayPostcardMsg`, `ClaimProcsNotBilledToInsAutoGroup`, `NetProdDetailUseSnapshotToday`, `OutstandingInsReportDateFilterTab`, `ProviderPayrollAllowToday`, `ReportPandIhasClinicBreakdown`, `ReportPandIhasClinicInfo`, `ReportPandIschedProdSubtractsWO`, `ReportingServerSslCa`, `ReportsDoShowHiddenTPPrepayments`, `ReportsIncompleteProcsExcludeCodes`, `ReportsIncompleteProcsNoNotes`, `ReportsIncompleteProcsUnsigned`, `ReportsPPOwriteoffDefaultToProcDate`, `ReportsShowHistory`, `ReportsShowPatNum`, `ReportsWrapColumns`, `TreatFinderProcsAllGeneral`, `UdsPlusDentalLineCodes`, `UserQueryDefaultRaw` |
| Accounting, time clock and supplies (M-L) | 7 | `ADPCompanyCode`, `ADPRunIID`, `QuickBooksClassRefs`, `QuickBooksClassRefsEnabled`, `QuickBooksCompanyFile`, `QuickBooksDepositAccounts`, `QuickBooksIncomeAccount` |
| Statements and aging (routed) | 34 | `BillingAgeOfAccount`, `BillingDaysExcludeInsPending`, `BillingDefaultServiceDateView`, `BillingDefaultsIntermingle`, `BillingDefaultsInvoiceNote`, `BillingDefaultsLastDays`, `BillingDefaultsNote`, `BillingDefaultsSinglePatient`, `BillingElectCreatePDF`, `BillingElectCreditCardChoices`, `BillingElectIncludeAdjustDescript`, `BillingElectIncludeClinicNums`, `BillingElectStmtOutputPathClaimX`, `BillingElectStmtOutputPathEds`, `BillingElectStmtOutputPathPos`, `BillingElectStmtUploadURL`, `BillingElectVendorId`, `BillingElectVendorPMSCode`, `BillingEmailBodyText`, `BillingEmailIncludeAutograph`, `BillingEmailSubject`, `BillingEmailType`, `BillingExcludeBadAddresses`, `BillingExcludeIfUnsentProcs`, `BillingExcludeInactive`, `BillingExcludeInsPending`, `BillingExcludeLessThan`, `BillingExcludeNegative`, `BillingIgnoreInPerson`, `BillingIncludeChanged`, `BillingSelectInsFilingCodes`, `BillingUseElectronic`, `StatementAutoSendEmail`, `StatementAutoSendSMS` |
| Recalls (routed) | 33 | `RecallAdjustDown`, `RecallAdjustRight`, `RecallAgeAdult`, `RecallCardsShowReturnAdd`, `RecallDaysFuture`, `RecallDaysPast`, `RecallEmailFamMsg`, `RecallEmailFamMsg2`, `RecallEmailFamMsg3`, `RecallEmailMessage`, `RecallEmailMessage2`, `RecallEmailMessage3`, `RecallEmailSubject`, `RecallEmailSubject2`, `RecallEmailSubject3`, `RecallExcludeIfAnyFutureAppt`, `RecallGroupByFamily`, `RecallMaxNumberAutoReminders`, `RecallMaxNumberReminders`, `RecallPostcardFamMsg`, `RecallPostcardFamMsg2`, `RecallPostcardFamMsg3`, `RecallPostcardMessage`, `RecallPostcardMessage2`, `RecallPostcardMessage3`, `RecallPostcardsPerSheet`, `RecallShowIfDaysFirstReminder`, `RecallShowIfDaysSecondReminder`, `RecallTypeSpecialChildProphy`, `RecallTypeSpecialPerio`, `RecallTypeSpecialProphy`, `RecallTypesShowingInList`, `RecallUseEmailIfHasEmailAddress` |
| E-mail, texts and confirmations | 15 | `ConfirmEmailFamMessage`, `ConfirmEmailMessage`, `ConfirmEmailSubject`, `ConfirmGroupByFamily`, `ConfirmPostcardFamMessage`, `ConfirmPostcardMessage`, `ConfirmStatusEmailed`, `ConfirmStatusTextMessaged`, `ConfirmTextFamMessage`, `ConfirmTextMessage`, `EmailDefaultAddressNum`, `EmailDisclaimerIsOn`, `EmailInboxCheckInterval`, `EmailMasterTemplate`, `EmailNotifyAddressNum` |

### 3.3 The keys `saveProgramLink` takes, and who else writes them

| Key | The link's window | Also written by |
|---|---|---|
| `AccountingSoftware` | QuickBooks Online: set to 2 after a Yes to "You have enabled QuickBooks Online. Would you like to set it as your Deposit Software?" | **the Preferences window**, Manage - General, any of the three values |
| `CareCreditBatchProcessDateTime`, `CareCreditBatchPullbackDateTime` | CareCredit | nobody |
| `TransworldServiceTimeDue`, `TransworldServiceSendFrequency` | Transworld; a change of either also sets `TransworldDateTimeLastUpdated` back to 0001-01-01 (4.2) | nobody |
| `TransworldPaidInFullBillingType` | Transworld | merging billing types (`DI/Defs.cs:755`, **`mergeDefinitions`**) |
| `HL7FolderOut` | eClinicalWorks **and** Mountainside | each other: two links, one key |
| `HL7FolderIn` | eClinicalWorks (blanked in standalone mode) | nobody |

So `AccountingSoftware` needs the check of the shown value in both operations.

## 4. Special keys

### 4.1 Keys that hold a credential

Never in a log line, an answer, an event or an error; not in `ValueOld` of a refusal either. The log says "changed". The specification says so already of `Pref`: "Preferences that hold credentials (passwords, keys, tokens, account secrets) are never returned or written through the API."

| Key | Written by the program today | Note |
|---|---|---|
| `ReadOnlyServerMySqlPassHash`, `ReportingServerMySqlPassHash` | the Preferences window (and Report Setup for the second) | they go **in** only; the page shows whether one is set, not the value |
| `ArchivePassHash`, `ArchiveKey` | Backup | |
| `TerminalClosePassword` | Kiosk Manager | |
| `CentralManagerPassHash` | Central Manager; no window opens the code that writes it | with `CentralManagerPassSalt` (not written) |
| `NewCropPassword` | blanked by the program | 4.2 |
| `CentralManagerSyncCode` | nobody since the Central Manager is gone | a code that decides which databases Central Manager may change: treat it as one |
| `RegistrationKey`, `UpdateStreamLinePassword`, `VoiceMailSMB2Password`, `DistributorKey` | nobody; still read | |
| `BillingElectPassword`, `EmailPassword`, `EHREmailPassword`, `TrojanExpressCollectPassword`, `UpdateWebProxyPassword`, `CanadaODAMemberPass`, `MassEmailSecret`, `HelpKey`, `CustomersHQMySqlPassHash`, `ServicesHqMySqpPasswordObf`, `BroadcasterErrorAlertEmailSecret`, `HQVideoToken` | nobody; not read | an older database may still hold a value |

Not credentials, but not for a log line in full: `PracticeBankNumber`, `BankRouting`; the certificates `ReadOnlyServerSslCa` and `ReportingServerSslCa` are public but long.

### 4.2 Keys the program writes by itself, with no one's choice

No user decides them; the operation of section 5 refuses them. Each belongs to the job or step that sets it.

| PrefName | Type | What sets it, and when | New database | Area | Written by | In the API |
|---|---|---|---|---|---|---|
| `GlobalUpdateWriteOffLastClinicCompleted` | key as text | the last clinic a write-off update finished; blank = done |  | F | DI/FeeScheds.cs:501, 504, 551 | – |
| `InsPlanMergeInProgress` | text | the computer that merges plans; blank = none |  | F | DI/InsPlans.cs:1430, 1455 | `mergeInsPlans` has its own lock |
| `NewCropPassword` | credential | blanked once its value has moved into the program link |  | G | B/NewCropConfig.cs:110 | – |
| `DynamicPayPlanLastDateTime` | datetime | the last run | `0001-01-01 00:00:00` | J | B/PayPlanEdit.cs:1270 | **the job** |
| `DynamicPayPlanStartDateTime` | datetime | lock; the program only clears it |  | J | B/PayPlanEdit.cs:1271 | the job leaves it blank |
| `RecurringChargesBeginDateTime` | datetime as text | lock while recurring charges run |  | J | DI/RecurringCharges.cs:435, 526 | the job leaves it blank |
| `RepeatingChargesBeginDateTime` | datetime as text | lock while repeating charges run |  | J | DI/RepeatCharges.cs:242, 399 | the job leaves it blank |
| `RepeatingChargesLastDateTime` | datetime | the last run | `0001-01-01 00:00:00` | J | DI/RepeatCharges.cs:401 | **the job** |
| `TransworldDateTimeLastUpdated` | datetime | set back to 0001-01-01 when the time or the frequency changes |  | J | F/FormTransworldSetup.cs:471 | **`saveProgramLink`**: follows the two |
| `CorruptedDatabase` | bool | 1 while a conversion runs | `0` | K | O/PrefL.cs:186, 207; O/ClassConvertDatabase.cs:313, 338, 359, 369 | – |
| `DataBaseVersion` | version | set by conversion and adoption | `99.0.0.0` | K | O/ClassConvertDatabase.cs:48; B/ConvertDatabases.cs:124; B/Adoption.cs:267 | the schema steps |
| `DatabaseConvertedForMySql41` | bool | a row made once by a conversion of MySQL 4.0 | `1` | K | DI/Prefs.cs:513 | – |
| `ForkAdoptedFrom` | text | where the database came from | `new=1;source=24.3.63.0;level=2026122…` | K | B/Adoption.cs:251, 291 | – |
| `ForkMigrationInProgress` | text | the schema step that runs |  | K | B/ForkMigrationRunner.cs:183, 195 | the schema steps |
| `ForkMigrationsApplied` | list | the schema steps done | `2026101901,2026101902,2026101903,202…` | K | B/ForkMigrationRunner.cs:193 | the schema steps |
| `ForkProgramVersion` | text | the release published to the practice | no row | K | B/ForkReleases.cs:297 | – |
| `ForkSchemaLevel` | text | the schema's level | `2026122310` | K | B/Adoption.cs:275; B/ForkMigrationRunner.cs:194 | the schema steps |
| `IntrospectionItems` | JSON | testing only; no row in a new database | no row | K | B/Introspection.cs:72 | – |
| `MySqlVersion` | version as text | set at start when it changed | `5.5` | K | O/PrefL.cs:645, 649, 654, 661 | – |
| `OdSchemaCompat` | version | the schema this one is compatible with | `26.2.0` | K | B/Adoption.cs:272; B/ForkMigrationRunnerAdapter.cs:59 | the schema steps |
| `ProgramVersion` | version | set by start-up and adoption | `99.0.0.0` | K | O/PrefL.cs:255; B/Adoption.cs:268 | – |
| `RegistrationKeyIsDisabled` | bool | set from an answer of a web service | `0` | K | O/WebServiceRequest.cs:16, 22 | – |
| `ClaimReportReceiveLastDateTime` | datetime | the last time reports were fetched |  | CL | DI/Clearinghouses.cs:513, 855 | – |
| `AgingBeginDateTime` | datetime as text | lock while aging runs; blank = free |  | ST | DI/RepeatCharges.cs:379, 385; B/Ledgers.cs:191, 197; B/BillingL.cs:569, 573 | `runAging` leaves it blank |
| `DateLastAging` | date as text | the last day all families were aged |  | ST | B/Ledgers.cs:53; B/BillingL.cs:576 | **`runAging`** |

Beside these, a user's key can be written with no user: Database Maintenance puts right `PracticeDefaultBillType`, `PracticeDefaultProv`, `InsBillingProv`, `DateDepositsStarted`, `TimeCardOvertimeFirstDayOfWeek` and the three `...IndicateNone`;
start-up sets `BackupReminderLastDateRun`. Every connection test also blanks `Comments` of the row `DataBaseVersion` (`DataConnectionBase/DataConnection.cs:818`).
The lines `DI/Clearinghouses.cs:513, 855` and those of aging and the charges run only where the API does not do the work. `O/WebServiceRequest.cs`, the one writer of `RegistrationKeyIsDisabled`, has no caller.

### 4.3 Keys the program no longer reads

| Group | Keys |
|---|---|
| **A box of the Preferences window that nothing reads** | `AddFamilyInheritsEmail` (its box is disabled), `PayPlanSaveSignedToPdf` (its box is hidden until patients can sign payment plans: [settings-made-to-work.md](settings-made-to-work.md), section 3) |
| Written by the window's save, read by nothing else | `ApptConfirmByodEnabled`, `ApptConfirmExcludeArrivalSend`, `ApptConfirmExcludeArrivalResponse`, `ApptConfirmExcludeEclipboard`, `ApptConfirmExcludeGeneralMessage` |
| Saved by another window, read by no other code | `ReportsShowHistory`, `RecallMaxNumberAutoReminders` |
| Only written | `TransworldDateTimeLastUpdated`, `SupplementalBackupEnabled`, `RepeatingChargesLastDateTime`, `DynamicPayPlanLastDateTime`, `DatabaseConvertedForMySql41` |
| Read only by the API, by its specification | `AgingServiceTimeDue`, `DynamicPayPlanRunTime`, `IsAlertRadiologyProcsEnabled`, `EmailInboxCheckInterval`, `NistTimeServerUrl`, the times and "enabled" keys of recurring and repeating charges, `TransworldServiceTimeDue`, `TransworldServiceSendFrequency`, all of the Family Balancer's but `FamilyBalancerEnabled` |
| Neither written nor read by the program | 319 names of `PrefName`; listed at the end |

A key of the first three groups is still saved: nothing is cut, and an older program reads some of them.

## 5. What the operation must do

### 5.1 The request

| Point | Requirement |
|---|---|
| Built on | `updateProgramSettings`: a registry of keys, `ValueOld`, everything checked before the first write, one log line for each group |
| Item | `PrefName`, `ValueString`, `ValueOld` (the value the window showed; `null` for no row). The window sends **only the keys the user changed**, compared with what it showed, not with its cache |
| How many | A save can hold all 358 keys, not 20; in use a handful |
| The window's five `forksetting` rows (2.3) | In the same call, so that one Save is one save: an item says which table it is of, or the request has a second list |
| `Idempotency-Key` | as every save |

### 5.2 For each key

| Point | Requirement |
|---|---|
| Registry | name, type, allowed values, permission, log words, "credential", what follows. Tables of sections 2 and 3 are its first content. A key that is not in it: `422 unknown_setting`; one of 4.2, or one an operation of its own writes with other rows: `409 use_other_operation` |
| Permission | the key's own, checked in the API: **Setup**; **SecurityAdmin** for the six of W10 (today they are silently left out without it: the program does not send them); the permission of its window for a key of section 3. One item without permission refuses the whole save |
| Values | as the tables say, in the program's words of 1.2. The same rules for every writer of a key: today `ClaimReportReceiveInterval` or `TaskAttachmentCategory` is checked by one of its windows only |
| Keys (FK) | the row exists, is of the right category and is not hidden, unless it is the value there now |
| Together | `PerVisitPatAmountProcCode` ≠ `PerVisitInsAmountProcCode`; `ClaimReportReceiveInterval` 0 exactly when a time is set; `EraAutoProcessSplitByCarcCodes` 0 while its list is blank; `RecallTypeSpecial...` three different types; `TransworldDateTimeLastUpdated` with the other two |
| Format | as the program stores it: `0`/`1`; whole numbers; `POut.DateT` (`yyyy-MM-dd HH:mm:ss`), of which only the time counts for the times: compare the times, and keep the stored text when the time is the same (bug 6); numbers with a point |
| No row | 10 keys of the window and 12 others have none in a new database: insert it with the value. A missing row reads as the default in the tables, and `ValueOld` is `null` |

### 5.3 The save as a whole

| Point | Requirement |
|---|---|
| All or nothing | Every item is checked before the first write. MyISAM rolls nothing back: a stop in the middle is finished by the same request sent again |
| Another computer | A key whose stored value is neither `ValueOld` nor the new `ValueString` refuses the whole save, `409 changed_elsewhere`, naming the keys with their stored values (not a credential's). The window asks the question of 1.1 for those keys and sends the save again: Yes, with the stored values as `ValueOld`; No, without those keys |
| Log | One line for each permission, Setup or SecurityAdmin, that names every changed key: `<words> (<PrefName>) changed from '<old>' to '<new>'.`, the form of `OdOptions.GetChangeLogText`; exactly: 6.1. The lines of W10, W15, W16, W19 to W21 and W27 are then this line. The program's line `Preferences` at closing stays its own, only after OK (bug 16) |
| Signals | **Prefs** once, when anything changed. **Views** with W17; **ConnectionStoreClear** with W20 and W21, after all keys are written. Event `preference.updated` |
| What must follow in the same operation | W4 (the nine lists), W9 (`userod` marks), `ReplicationWriteReadDelayEnabled` with its milliseconds |
| What stays an operation of its own, before the save, at the user's Yes | W3, W5 to W8, W11. To say in the design: they stay done when the save is refused, as today |
| What the program does after the answer | puts the values into its cache; W1's timer; W14's restart message; W26 |
| When the API is away | the window opens to read and refuses to save, as every setup window |

### 5.4 Not settled here

| Point | Why |
|---|---|
| The two database passwords of W20 and W21 | `Pref` says a credential is never written through the API, yet the window sets them. They are of use only while the program reads the database directly ([api-migration.md](api-migration.md), section 7): either the operation takes them in only, or those pages save them directly until reads move |
| Keys of the servers (`ReadOnlyServer...`, `ReportingServer...`, `ReplicationWriteReadDelay...`, `UpdateInProgressOnComputerName`, the archive's) | They say how the **program** reaches a database. A mistake in them is put right in this window, which then needs the API and not the server it names |
| Central Manager's writes | It writes `SecurityLock...` and its own keys into **other** practices' databases by a direct connection. No area's document covers it |
| Which keys `updateProgramSettings` knows | The specification gives examples, not a list; `getSettingsCatalog` lists the API's own settings |
| `AccountShowCompletedPaymentPlans`, `ProcCodeListShowHidden`, `AutoImportFolder` (while it is blank, bug 29), `SpellCheckIsEnabled`, `ClaimProcsNotBilledToInsAutoGroup`, `DateDepositsStarted`, the days of the planned and unscheduled lists, appointment printing, `EmailMasterTemplate` | Set for the whole practice by any user, or by a permission of daily work. The move keeps that (parity); the registry says "any signed-in user" |

### 5.5 In the program (MA-ROUTE-PREFS, switched off)

`OpenPmsDentalBusiness/Api/Preferences`, `ApiArea.Preferences`; what is routed, the differences and what is to close are in the [port note](../port-notes/MA-ROUTE-PREFS.md).

| Point | How |
|---|---|
| One way in | every writer of a preference asks `PreferenceSave.IsRouted`; the list, in the assembly, says whether the key is the API's |
| One save | a window's save is collected and sent once, `Items` and `ProgramSettings`; `ValueOld` is what the window showed |
| 6.1, one save (9) | the pages run their checks and give their values; the first that refuses ends it and nothing is sent. What the user said Yes to at a click, or for the treatment plans' note, is done before |
| 6.1, the line (16) | the API's; the program writes none for a key of the API |
| Another computer | the question of 1.1, in the words of the list |
| Stay direct | the 28 keys of the servers, the archive and Central Manager, after the request; the 27 of other operations until their area is routed; the 25 of the program or a job |
| With nobody signed in | `DomainObjectGuid`, `BackupReminderLastDateRun`: used at once, sent after the sign-in; `DomainObjectGuid` only when that user has SecurityAdmin (whoever stores it decides which domain the practice trusts), else it stays in memory (`DomainGuid`), with the area off too |
| When the API is away | the program starts and works; a save is refused with the reason, the window stays open or closes without saving |

## 6. Bugs found

Fixed in the program ([port note](../port-notes/BUGS-PREFERENCES.md)) but for 9, 14, 16, 24 and 25. "What happens" is the program as it was read; "Now" is what it does. `F/FormPreferences.cs` and the pages unless said otherwise. A change of the user is kept in the operation as well: "Rule" holds there too.

| # | Where | What happens | Rule | Now |
|---|---|---|---|---|
| 1 | `F/FormPreferences.cs:70, 514, 916-958` | A change of the 21 synced keys alone (signal interval, aging time, claim ID prefix, claim snapshots, clinic of payments, restricted clinics...) sends **no signal**: `_changed` is set and never read. Other computers go on with the old value until some other change of a preference | a changed preference is signalled | **Fixed.** Anything written is signalled |
| 2 | `DI/Prefs.cs:288-460`, `F/FormPreferences.cs:470` | A key another computer changed while the window was open is written back to the old value, although nobody touched it here (1.4) | a save writes only what was changed, and never over another's change | **Fixed.** `PrefEdits`: a save writes only what was changed here; changed on both sides: the user is asked, and No keeps the other computer's (1.1) |
| 3 | `UserControlEnterpriseReports.cs:146-151`, `F/FormPreferences.cs:953-956` | "Use separate reporting server" unticked: database, user and password are blanked, and then the synced list puts the server's name and address **back**. Reports still go to that server, now without an account. The certificate stays as well. Report Setup does it right (`F/FormReportSetup.cs:242-247`) | off is off | **Fixed.** Off, or a change to a Middle Tier, blanks all that is not of it, the certificate too |
| 4 | `UserControlEnterpriseReports.cs:128-138, 154-161, 172-195` | With a Middle Tier address the page always opens on Direct Connection: **every** Save of the window, on any page and with Enterprise hidden, blanks the address, tells every computer to connect anew, writes an **empty** line and "Report settings have been changed." to the log, and then the synced list puts the address back. The empty line also comes when only the password changed | show what is stored; log what changed | **Fixed.** The page opens on what is stored; the server is saved, signalled and logged only when it was changed |
| 5 | `UserControlFamilyGeneral.cs:40-53`, `UserControlEnterpriseGeneral.cs:107-120` | Phone number table: Cancel in the question, or a failed sync, leaves the box ticked, and Save turns the table on without its numbers. Search by phone then misses patients | on only after the sync | **Fixed.** Cancel, or a failed sync, takes the tick off, on both pages |
| 6 | `UserControlAccountPayments.cs:134`, `UserControlAccountRecAndRepCharges.cs:140, 142`, `UserControlEnterpriseAccount.cs:217` | The time boxes are stored with the date of the day, so on any other day they count as changed: each Save writes three or four keys and signals, with nothing changed. (It also hides bug 1 on the first save of a day) | compare the time | **Fixed.** The time is compared; the stored text stays when the time is the same. Automated aging and claim snapshots too |
| 7 | `UserControlApptGeneral.cs:69-83, 134` | `BrokenApptProcedure` names a choice whose code (D9986, D9987) is gone, while another choice is left: nothing is selected, and Save stops with an exception after the two pages before it were saved | keep the stored value | **Fixed.** With nothing selected the stored value stays |
| 8 | `UserControlAccountAdjustments.cs:107-115, 121`, `UserControlTreatPlanGeneral.cs:78-82, 122` | **Money.** The sales tax percent has no upper limit; the treatment plan discount percent has neither limit, so -10 and 1000 are saved. Both take the text "NaN" as a number | 0 to 100 | **Fixed.** 0 to 100, "NaN" and infinity are no numbers, in both. They are the window's only percent boxes. A stored value out of range that was not touched stays and does not stop the save |
| 9 | `F/FormPreferences.cs:470-503` | A page that refuses leaves the pages before it saved; Cancel does not undo them (a comment calls it "ok") | one save | **The API's** (6.1). The program still saves page by page; only what was changed is written |
| 10 | `UserControlTreatPlanFreqLimit.cs:65-81, 100-118` | "Do you want to save anyway?": Yes does not save the wrong lists and does not say so; No has saved the right ones already | the answer does what the question says | **Fixed.** Asked before anything of the page is written, and in words that say what Yes does (W25) |
| 11 | `MM/FormOpenDental.cs:5023-5026` | "Previously" is read after the window has closed, so the two are always equal and the Tasks list is never started anew; the menu's way (4614) has no such code at all | the setting works after OK | **Fixed.** Read before the window opens; the menu and an alert run the same code |
| 12 | `UserControlAccountPayments.cs:133, 160-178` | `PayPlanHideDueNow`: a tick is lost when any synced key changes afterwards, on any page (the box is filled again from the cache), and every Save writes 0 while the plan version is not 2 | a tick stays; a hidden box is not saved | **Fixed.** The box is filled once and saved only while it is shown |
| 13 | `UserControlApptAppearance.cs:66-71, 209-235` | Every Save adds the arrived status to `ApptConfirmByodEnabled` again, also after it was taken out on purpose; the old status is never taken out of the nine lists; two triggers set to none put a `0` into them; the ten keys do not count as changed | only a changed trigger changes the lists | **Fixed.** W4. The old status stays in the lists on purpose: no window shows them, and a patient whose appointment still has that status should get no reminder |
| 14 | section 4.3 | "Show Site", "Send opt-out msg when changing 'Text OK' status from 'Yes' to 'No'" and "save signed Payment Plans as PDF" do nothing: no code reads them. The second leads staff to believe that a patient was told | a setting works, or is not shown | **Show Site: fixed**, with fork step 2026122410. The text: the box is greyed until the API sends it. The PDF: the box is hidden until patients can sign payment plans. Owner, 2026-12-24: "Make them work"; [settings-made-to-work.md](settings-made-to-work.md), [THREE-SETTINGS](../port-notes/THREE-SETTINGS.md) |
| 15 | `UserControlApptAppearance.cs:38` | The time line's colour opens on the waiting room's colour | its own colour | **Fixed.** |
| 16 | `MM/FormOpenDental.cs:4631, 5019-5038` | The log line `Preferences` comes after Cancel too, and never says what changed; of the 358 keys, only those of W10, W15, W16, W19, W21 and W27 are named in the log. Money rules (tax, unearned types, write-offs) change without a trace of the old value | the log names what changed | **The API's** (6.1). In the program, no line after Cancel |
| 17 | `DI/InsSubs.cs:549-562` | **Money.** Moving subscribers turns `ClaimProcsAllowedToBackdate` off in the database for each patient and back on. If the estimates fail, it stays **off for the practice**; a computer that reads its preferences at that moment works without it | a setting is not a switch of one run | **Fixed.** The setting is no longer touched. The estimates made there are of treatment planned procedures only; the setting is read for completed ones |
| 18 | `F/FormApptPrintSetup.cs:115`, `F/FormBackup.cs:680`, `F/FormConfirmationsSetup.cs:116`, `F/FormEhrSettings.cs:395`, `F/FormEncounterTool.cs:147`, `F/FormEtrans834Import.cs:183`, `F/FormEtrans834Preview.cs:244`, `F/FormLanguageAndRegion.cs:52`, `F/FormPayPeriodManager.cs:528`, `F/FormPerioGraphicalSetup.cs:89`, `F/FormProcCodes2.cs:1146`, `F/FormReplicationSetup.cs:253`, `FR/FormRpProcNotBilledIns.cs:471`, `MM/ControlAccount.cs:268`, `Frm/FrmAtoZFoldersCreate.xaml.cs:80` | No signal after a change. The last one changes the **image folder**: other computers store images in the old one until they start again | as 1 | **Fixed.** Each sends the signal when it changed something. Appointment printing compares its times by the time |
| 19 | `F/FormTimeCardSetup.cs:267-275` | An ADP company code that is refused ("Fix or clear before continuing.") is saved all the same | refuse before writing | **Fixed.** Refused before it is written |
| 20 | `F/FormAllocationsSetup.cs:190` | A change of the allocation rules is logged as "Auto Codes" | the log names what changed | **Fixed.** "Allocations Setup"; its values are the API's to log (6.1) |
| 21 | `F/FormFinanceCharges.cs:344-345` | Running billing charges overwrites two filters of the statements' defaults (`BillingExcludeInsPending`, `BillingDaysExcludeInsPending`) with that run's | a run does not change another window's defaults | **Fixed.** The run no longer writes them |
| 22 | `B/Cache/PrefC.cs:202` | In a culture with a decimal comma (fr-CA) a number stored with a point, as `UpdateDouble` rounds it and as a new database has it, is read as 0: the default discount, the postcard's position, the balances of the A/R Manager; an appointment font size stops the module | a stored number is read as the number it is | **Fixed** with MA-ROUTE-PREFS. `PrefC.ParseStoredDouble`; the boxes show it with the comma |
| 23 | `F/FormBillingOptions.cs`, `F/FormFinanceCharges.cs`, `F/FormLateCharges.cs`, `F/FormPodiumSetup.cs` | **Money.** An amount was stored as it was typed. The box and the program take "1,000"; the API's statements read it as 0, for the practice's default and a clinic's own, and `savePreferences` refuses it: in Finance Charges after the charges were made | a stored number is a plain number with a point | **Fixed.** `PrefC.ToStoredDouble`, by `Prefs.UpdateString` and `UpdateRaw` for every key of the type `double`, for a clinic's own and for Podium's minutes; `ToApiValue` the same. A blank APR is stored as the 0 it is charged with. Boxes for whole numbers take no comma. The API reads what is stored with a comma already |
| 24 | `UserControlMainWindowMisc.cs:214` | A change of the page Main Window: Miscellaneous also signals **Computers**, though no computer changed, and writes this computer's own row again as it is (W18) | only what changed is written and signalled | **Fixed in the API**, not in the program: `savePreferences` signals Prefs alone |
| 25 | `DI/Userods.cs:1407` (`ResetStrongPasswordFlags`), called by `Misc/SecuritySettings.cs:30`, W9 | The marks of all users are taken off, and no other computer is told: each goes on with the users as it read them | a changed user is signalled | **Fixed in the API**, not in the program: signals Prefs and Security |
| 27 | `F/FormEhrTimeSynch.cs:72` | The window opens for everybody from an alert of the workflow about a computer's clock, and every valid measurement stored the server in its box for the practice, also without Setup | a setting of the practice is saved with its permission | **Fixed.** Without Setup it measures and shows, and stores nothing |
| 28 | `MM/FormOpenDental.cs`, `menuItemAlerts_Click` | The alert that a mailbox has to sign in to Microsoft 365 again opened Email Addresses without asking Setup, which its other ways ask: the practice's default address, WebMail Notify, the inbox interval and the disclaimer could be changed | the same window asks for the same permission everywhere | **Fixed.** The alert asks Setup. Without it, a user signs in the address of their own again: the alert opens Edit Email Address for it, as File, User Email Address |
| 29 | `MM/ControlImages.cs:875` | Import automatically asked "Set as default?" when its box was empty, not when the practice had no default: whoever emptied the box could replace the practice's folder | one that is there is changed with Setup, as in Data Paths | **Fixed.** Asked while no default is stored, or with Setup |

### 6.1 What only the operation can do (bugs 9 and 16)

**One save (9).**

| Step | Rule |
|---|---|
| Before the request | The program runs the checks of **all** pages and asks all their questions first. The first page that refuses, or a question answered with No, ends the save: nothing is sent. The page that refuses is the one shown |
| The request | One, with every setting the user changed on any page, the synced keys and the `forksetting` rows among them, each with the value the window showed as `ValueOld`. No change at all: no request, no line, no signal; the window closes |
| Refused | Any item that is refused refuses all of them. Nothing is written, logged or signalled, and the answer names **every** refused key with its reason, not the first one only. The window stays open with the user's changes |
| Cancel | Nothing of the window is stored, also after a refused save, but what the user said Yes to at a click (W3, W5 to W8) or in a question that runs an operation of its own (W11) |
| A stop in the middle | The same request with the same `Idempotency-Key` finishes it: the keys already written are not in conflict (the stored value is the new one), and one line and one signal cover the whole save |

**The log line (16).**

| Point | Rule |
|---|---|
| When | Once for a save, after every key is written; never for a save that was refused, cancelled or changed nothing |
| How many | One line for each permission that has a changed key: `Setup`, and `SecurityAdmin` for the six of W10. `PatNum` 0; the user and computer of the request |
| Text | The changed keys in the order of section 2 (then section 3), each `<words> (<PrefName>) changed from '<old>' to '<new>'.`, one blank between two. `<words>` is the column `Words` of the list; a line longer than the column holds goes on in a second one, never cut |
| `<old>` and `<new>` | `bool`: `on`, `off`. A choice from a list: the words of the choice. A number, a text of one line and a time (`HH:mm`): as it is. Blank, 0 for "none", or no row: `blank`. A key of a row: its number and its name, `22 (Arrived)`; a list of keys the same, with commas |
| Only `<words> (<PrefName>) changed.` | A credential, a certificate, `PracticeBankNumber`, `BankRouting`, and a text of more than one line |
| What follows from a key (W4, W9) | Each list that changed is named as a key of its own; the marks of `userod` as "the strong password flag of all users was reset" |
| The program's line `Preferences` | It is written after OK only, and goes when the operation's line comes |
| Other windows' keys (section 3) | The same line, with the words of their window: Allocations Setup (bug 20), for example, names the rule that changed |

## 7. Names of `PrefName` the program neither writes nor reads

For the registry: refuse them. By script: no line of the program names them outside the enumeration and the conversions; the `SheetsDefault...` names are left out, because they are read by a name made at run time (`DI/Prefs.cs:524`).

`ADAComplianceDateTime`, `ADAdescriptionsReset`, `ASAPTextTemplate`, `AccountShowQuestionnaire`, `AccountShowTrojanExpressCollect`, `AdjustmentsForceAttachToProc`, `AdvertisingPostCardGuid`, `AgingIsEnterprise`, `AgingNegativeAdjsByAdjDate`, `ApiPaymentType`, `ApptArrivalAutoEnabled`, `ApptArrivalUseDefaults`, `ApptConfirmEnableForClinicZero`, `ApptConfirmUseDefaults`, `ApptEConfirm2ClickConfirmation`, `ApptGeneralMessageUseDefaults`, `ApptModuleUses2019Overhaul`, `ApptNewPatientThankYouEnabled`, `ApptNewPatientThankYouUseDefaults`, `ApptNewPatientThankYouWebSheetDefID`, `ApptReminderDayMessage`, `ApptReminderEmailMessage`, `ApptReminderHourMessage`, `ApptReminderPremedTemplate`, `ApptReminderSendAll`, `ApptReminderSendOrder`, `ApptReminderUseDefaults`, `ApptThankYouCalendarTitle`, `ApptThankYouUseDefaults`, `ApptsCheckFrequency`, `ArchiveServerURI`, `AsapPromptEnabled`, `AtoZfolderNotRequired`, `AutoCommNumClinicsParallel`, `AutoCommUnder18SendToGuarantor`, `AutoMsgingUseDefaultPref`, `AutoSplitLogic`, `BillingDefaultsSmsTemplate`, `BillingElectClientAcctNumber`, `BillingElectPassword`, `BillingElectUserName`, `BillingShowSendProgress`, `BirthdayPromotionsEnabled`, `BirthdayPromotionsUseDefaults`, `BroadcasterErrorAlertEmailSecret`, `BroadcasterErrorAlertEmailSmtpPort`, `BroadcasterErrorAlertEmailSmtpServer`, `BroadcasterErrorAlertEmailUserName`, `BrokenApptCommLogNotAdjustment`, `BytesPerSmsHeader`, `BytesPerSmsMessagePart`, `CanadaODAMemberNumber`, `CanadaODAMemberPass`, `ChartAddProcNoRefreshGrid`, `ChartQuickAddHideAmalgam`, `CloudAllowedIpAddresses`, `CloudFileWatcherDirectory`, `CloudFileWatcherDirectoryAPI`, `CloudIsAppStream`, `CloudPasswordNeedsReset`, `CloudSessionLimit`, `ColorTheme`, `ConnectionSettingsHQ`, `CropDelta`, `DatabaseIntegritiesWhiteList`, `DatabaseMode`, `DevAutoApproveDevice`, `DoLimitTaskSignals`, `DockPhonePanelShow`, `DoseSpotDateLastAccessCheck`, `EClipClinicalAutoLogin`, `EClipboardAllowPaymentOnCheckin`, `EClipboardAllowSelfCheckIn`, `EClipboardAllowSelfPortraitOnCheckIn`, `EClipboardAppendByodToArrivalResponseSms`, `EClipboardByodSmsTemplate`, `EClipboardClinicalValidationFrequency`, `EClipboardClinicsSignedUp`, `EClipboardCreateMissingFormsOnCheckIn`, `EClipboardDoTwoFactorAuth`, `EClipboardEnableByodSms`, `EClipboardHasMultiPageCheckIn`, `EClipboardImageCaptureDefs`, `EClipboardMessageComplete`, `EClipboardPopupKioskOnCheckIn`, `EClipboardPresentAvailableFormsOnCheckIn`, `EClipboardShowPerioGraphical`, `EClipboardUseDefaults`, `EConfirmExcludeDays`, `EConfirmExcludeDaysUseHQ`, `EConnectorCleanupLoggerIntervalDays`, `EConnectorEnabled`, `EConnectorSmsNotificationFrequency`, `EConnectorStatistics`, `EHREmailFromAddress`, `EHREmailPOPserver`, `EHREmailPassword`, `EHREmailPort`, `ERoutingUseHQDefaults`, `EServiceListenerEnabled`, `EasyHideAdvancedIns`, `EhrProvKeyGeneratorPath`, `EmailAlertMaxConsecutiveFails`, `EmailHostingAlias`, `EmailHostingSignatureHtml`, `EmailHostingSignaturePlainText`, `EmailHostingUseNoReply`, `EmailInboxComputerName`, `EmailPort`, `EmailSMTPserver`, `EmailSecureAlert`, `EmailSecureDefaultClinic`, `EmailSecureDownloadInterval`, `EmailSecureDownloadTimeoutSeconds`, `EmailSecureStatus`, `EmailSendExternalManagerTimeoutMs`, `EmailSendExternalTimeoutMs`, `EmailStatementsSecure`, `EmailUseSSL`, `EnableAnesthMod`, `EserviceLogUploadTimeNext`, `FamilyBalancerDateLastRun`, `FeesUseCache`, `FuchsListSelectionColor`, `FuchsOptionsOn`, `GenericEClaimsForm`, `GsmCharSet`, `GsmExtendedCharSet`, `HQVideoToken`, `ImagesModuleTreeIsCollapsed`, `ImagesModuleUsesOld2020`, `InsBenBWCodes`, `InsBenCancerScreeningCodes`, `InsBenCrownCodes`, `InsBenDenturesCodes`, `InsBenFlourideCodes`, `InsBenFullDebridementCodes`, `InsBenImplantCodes`, `InsBenPanoCodes`, `InsBenPerioMaintCodes`, `InsBenProphyCodes`, `InsBenSRPCodes`, `InsBenSealantCodes`, `JobManagerDefaultBillingMsg`, `JobManagerDefaultEmail`, `LicenseAgreementAccepted`, `MassEmailGuid`, `MassEmailSecret`, `MassEmailStatus`, `MiddleTierCacheFees`, `MobileAutoUnlockCode`, `MobileExcludeApptsBeforeDate`, `MobileSyncDateTimeLastRun`, `MobileSyncIntervalMinutes`, `MobileSyncWorkstationName`, `MobileSynchNewTables112Done`, `MobileSynchNewTables121Done`, `MobileSynchNewTables79Done`, `MobileUserName`, `MobileWebClinicsSignedUp`, `MsgToPaySendThreadFrequency`, `NewCropDateLastAccessCheck`, `NewCropIsLegacy`, `NewCropIsLexiData`, `OCRClinicsSignedUp`, `ODMobileCacheDurationHours`, `ODTouchDeviceLimit`, `OpenDentalHelpCaptureFormName`, `OpenDentalServiceComputerName`, `OpenDentalServiceHeartbeat`, `OpenDentalVendor`, `OracleInsertId`, `PatientPortalInviteEnabled`, `PatientPortalNotifyBody`, `PatientPortalNotifySubject`, `PatientPortalSignedUp`, `PaymentPortalMsgToPayEmailMessageTemplate`, `PaymentPortalMsgToPaySubjectTemplate`, `PaymentPortalMsgToPayTextMessageTemplate`, `PaymentsPromptForAutoSplit`, `PaymentsTransferPatientIncomeOnly`, `PlannedApptTreatedAsRegularAppt`, `PortalWebEmailTemplateType`, `ProblemListIsAlpabetical`, `ProgramAdditionalFeatures`, `ProgramLinksDisabledForWeb`, `ProgramVersionLastUpdated`, `PublicHealthScreeningSheet`, `PublicHealthScreeningUsePat`, `ReactivationStatusEmailedTexted`, `ReactivationStatusTexted`, `RecurringChargesAutomatedLastDateTime`, `RegistrationNumberClaim`, `RenaissanceLastBatchNumber`, `RxSendNewToQueue`, `ScannerResolution`, `ScannerSuppressDialog`, `SendEmailsInDiffProcess`, `SendUnhandledExceptionsToHQ`, `ShortCodeApptReminderTypes`, `ShortCodeOptInClinicTitle`, `ShortCodeOptInOnApptComplete`, `ShortCodeOptInOnApptCompleteOffScript`, `ShortCodeOptInScript`, `ShortCodeOptedOutScript`, `ShowProgressNotesInsteadofCommLog`, `ShowProviderPayrollReport`, `ShowUrgFinNoteInProgressNotes`, `SignalLastClearedDate`, `SmsContractName`, `StatementShowCreditCard`, `StatementSummaryShowInsInfo`, `StatementsUseSheets`, `SupplementalBackupDateLastComplete`, `SupplementalBackupNetworkPath`, `SupplementalBackupUploadMaxByteCount`, `SupplementalBackupUploadTimeoutSeconds`, `TaskAncestorsAllSetInVersion55`, `TasksCheckOnStartup`, `TempFolderDateFirstCleaned`, `TextPaymentLinkAccountBalance`, `TextPaymentLinkAppointmentBalance`, `ThankYouTitleUseDefault`, `ThemeSetByUser`, `ToothChartExternalProcess`, `ToothChartMoveMenuToRight`, `TreatPlanPriorityForDeclined`, `TreatPlanShowGraphics`, `TreatPlanShowIns`, `TreatPlanUseSheets`, `TriageCallsWarning`, `TrojanExpressCollectBillingType`, `TrojanExpressCollectPassword`, `TrojanExpressCollectPath`, `TrojanExpressCollectPreviousFileNumber`, `UpdateMultipleDatabases`, `UpdateShowMsiButtons`, `UpdateWebProxyAddress`, `UpdateWebProxyPassword`, `UpdateWebProxyUserName`, `UpdateWindowShowsClassicView`, `WebFormsAutoFillNameAndBirthdate`, `WebFormsDownloadAlertFrequency`, `WebFormsDownloadAutomcatically`, `WebSchedAggregatedEmailBody`, `WebSchedAggregatedEmailSubject`, `WebSchedAggregatedTextMessage`, `WebSchedAsapEmailSubj`, `WebSchedAsapEmailTemplate`, `WebSchedAsapEmailTemplateType`, `WebSchedAsapTextLimit`, `WebSchedAsapTextTemplate`, `WebSchedAutomaticSendSetting`, `WebSchedExistingPatAllowDisabledRecalls`, `WebSchedExistingPatAllowProvSelection`, `WebSchedExistingPatConfirmStatus`, `WebSchedExistingPatDoAuthEmail`, `WebSchedExistingPatDoAuthText`, `WebSchedExistingPatDoubleBooking`, `WebSchedExistingPatMessage`, `WebSchedExistingPatRecallName`, `WebSchedExistingPatRequestInsurance`, `WebSchedExistingPatSearchAfterDays`, `WebSchedExistingPatWebFormsURL`, `WebSchedManualSendTriggered`, `WebSchedMessage`, `WebSchedMessage2`, `WebSchedMessage3`, `WebSchedMessageText`, `WebSchedMessageText2`, `WebSchedMessageText3`, `WebSchedNewPatAllowChildren`, `WebSchedNewPatAllowProvSelection`, `WebSchedNewPatApptDoubleBooking`, `WebSchedNewPatApptEnabled`, `WebSchedNewPatApptForcePhoneFormatting`, `WebSchedNewPatApptMessage`, `WebSchedNewPatApptProcs`, `WebSchedNewPatApptSearchAfterDays`, `WebSchedNewPatApptTimePattern`, `WebSchedNewPatDoAuthEmail`, `WebSchedNewPatRequestInsurance`, `WebSchedNewPatVerifyInfo`, `WebSchedNewPatWebFormsURL`, `WebSchedRecallAllowProvSelection`, `WebSchedRecallApptSearchAfterDays`, `WebSchedRecallApptSearchMaximumMonths`, `WebSchedRecallDoubleBooking`, `WebSchedRecallEmailTemplateType`, `WebSchedRecallEmailTemplateType2`, `WebSchedRecallEmailTemplateType3`, `WebSchedRecallEmailTemplateTypeAgg`, `WebSchedSendASAPThreadFrequency`, `WebSchedSendThreadFrequency`, `WebSchedService`, `WebSchedSubject`, `WebSchedSubject2`, `WebSchedSubject3`, `WebSchedTextsPerBatch`, `WebSchedVerifyASAPEmailBody`, `WebSchedVerifyASAPEmailSubj`, `WebSchedVerifyASAPText`, `WebSchedVerifyAsapEmailTemplateType`, `WebSchedVerifyExistingPatEmailBody`, `WebSchedVerifyExistingPatEmailSubj`, `WebSchedVerifyExistingPatEmailTemplateType`, `WebSchedVerifyExistingPatText`, `WebSchedVerifyExistingPatType`, `WebSchedVerifyNewPatEmailBody`, `WebSchedVerifyNewPatEmailSubj`, `WebSchedVerifyNewPatEmailTemplateType`, `WebSchedVerifyNewPatText`, `WebSchedVerifyRecallEmailBody`, `WebSchedVerifyRecallEmailSubj`, `WebSchedVerifyRecallEmailTemplateType`, `WebSchedVerifyRecallText`, `WebServiceServerNameCanBeBlank`, `WordProcessorPath`, `XRayExposureLevel`.
