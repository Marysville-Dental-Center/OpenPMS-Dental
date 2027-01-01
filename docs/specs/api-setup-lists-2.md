# Setup lists, part 2: inventory and design for the move to the OpenPMS API (track M-A, A2)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0; the program's side was built on 2026-12-22 ([port note MA-ROUTE-2](../port-notes/MA-ROUTE-2.md)): every table and save of this document but the wiki, which has [left the program](wiki-removal.md), and what section 7.1 lists.
The bugs of section 9 are fixed, in the program or, where the entry says so, in the API that replaces its saving code (owner, 2026-12-22), and the API builds the fixed behaviour. The questions of section 10 are answered (owner, 2026-12-22): as recommended.

Program links, HL7 setup, auto codes, procedure buttons, prescription templates, questionnaire, mount layouts, imaging devices, patient and appointment
field definitions, message buttons, saved queries, scheduled processes, the wiki and the program's own settings (`forksetting`).
Read from the program's source at `bb3c95a45`. Plan and rules: [api-migration.md](api-migration.md).

Short names used below: `DI/` = `OpenPmsDentalBusiness/Data Interface/`, `B/` = `OpenPmsDentalBusiness/`, `F/` = `OpenPmsDental/Forms/`, `W/` = `WpfControlsOD/Frms/`,
`MM/` = `OpenPmsDental/Main Modules/`. "Signal X" = `InvalidType.X`. "Log" = a security-log line.

## 1. Summary

- 41 tables of ours (39 listed, plus the fork table `procbuttonitemvisit` and the wiki's own `wikilist_<name>` tables, both missed by the count). None is dead.
  Three belong to other tracks: `documentadjust` (images), `hl7msg` and `hl7procattach` (appointments, patients, procedures and the HL7 service).
- Most tables are plain rows: Setup permission checked **only by the menu**, no log line per row, one signal when the window closes.
- **No core operation for these tables is served today.** Served and usable: program link credentials, the claims owner, the maintenance work days, the settings catalog.
- **Hard:** (1) program links: 20 setup windows and the generic Edit Program Link save `program`, `programproperty`, `toolbutitem`, credentials and preferences together, and credentials have four storage forms;
  (2) wiki lists: one real table per list, changed with `ALTER TABLE` by any user, and no operation exists for their rows; (3) `forksetting`: 30 settings, a lease and 4 key families, each with its own rule.
- **The hundreds of SQL lines** in auto codes and procedure buttons are two default lists (US, Canada) and an unreachable Oracle copy. Make them data files in the service, behind two operations (section 3.4).
- **Six windows save inner rows as you work** (auto code, HL7 definition, mount, prescription template, pick list, wiki list columns), so Cancel does not undo them. One save, one call changes that (question 1).
- **Order:** generic plain lists; reorder operations; auto codes and buttons; rx, fields, mounts; wiki pages; `forksetting`; program links; wiki lists; HL7 definitions last.

## 2. Tables

| Table | Verdict | Note |
|---|---|---|
| `program`, `programproperty`, `toolbutitem` | kept | The API already writes three CareCredit values in `programproperty` and blanks credential rows it took over (section 8) |
| `providererx` | kept | Only NewCrop rows (`ErxType` NewCrop) are written; `Sync` and `Delete` have no caller |
| `hl7def`, `hl7defmessage`, `hl7defsegment`, `hl7deffield` | kept | Built-in definitions live in C#; only their `hl7def` row is stored, and only while enabled |
| `hl7msg`, `hl7procattach` | other tracks | Queued inside appointment, patient and procedure saves; sent and received by the HL7 Windows service. Ours: the note edit |
| `autocode`, `autocodeitem`, `autocodecond` | kept | |
| `procbutton`, `procbuttonitem`, `procbuttonquick` | kept | |
| `procbuttonitemvisit` | kept, **missing from the count** | Fork table: `ProcButtonItemNum` (unique), `Visit` 1 to 99; written only in `DI/ProcButtonVisits.cs` |
| `procapptcolor`, `questiondef` | kept | Questionnaire is under Setup, Obsolete, and still reachable (`MM/FormOpenDentalMenus.cs:349`) |
| `rxdef`, `rxalert` | kept | |
| `mountdef`, `mountitemdef`, `mountitemdefguide` | kept | |
| `imagingdevice`, `imagingdevicesetting` | kept | The second is written under a named lock, with a log line the program reads back (3.8) |
| `imageadjustpreset` | kept | Edited in the Images module, not in Setup |
| `documentadjust` | images track (M-H) | One row per patient image, saved with the `document` row, a log line and the thumbnail: `B/Imaging/ImageEnhance.cs:53-80`, `ControlVideoPlayer.cs:341-364` |
| `patfielddef`, `patfieldpickitem`, `apptfielddef` | kept | Renames also change `patfield` / `apptfield` values |
| `sigbutdef`, `sigelementdef` | kept | |
| `userquery` | kept | The specification excludes it (it carries SQL text); see 5.6 |
| `scheduledprocess` | kept | The specification excludes it; the API already reads its rows for its jobs' times |
| `wikipage`, `wikipagehist`, `wikilistheaderwidth`, `wikilisthist` | kept | |
| `wikilist_<name>` | kept, **missing from the count** | One table per wiki list, created, altered and dropped at run time (3.13) |
| `forksetting` | kept, shared | Each key belongs to the area whose behaviour it sets (3.14) |

Dead writers (no caller; leave or remove, never move): `ProviderErxs.Sync`, `ProviderErxs.Delete`, `ToolButItems.Update`, `PatFieldPickItems.DeleteForPatFieldDef`, `ProcButtonItems.Update` and `Delete`,
`AutoCodeConds.Update` and `Delete(AutoCodeCond)`, `AutoCodeItems.Delete(long)`, `PatFieldDefs.Sync`, `HL7Defs.EnableInternalForTests` (tests only), `AutoCodes.SetToDefaultOracle`,
`ProcButtons.SetToDefaultOracle` (throws), and the SQL in `WpfControlsOD/Bridges/Guru.cs:195-255`, which is inside a comment.

## 3. Writers

### 3.1 Permission, log and signal of the setup windows

The rows' own writers check nothing. The menu checks the permission, opens the window, and logs one line when it closes, **whether or not anything changed**.
That line is about the window, so the program keeps writing it; the API adds **no** log line for a row unless this file names one.

| Window | Permission | Menu's log text (type Setup) | Signal, when |
|---|---|---|---|
| Auto Codes `F/FormAutoCode.cs` | Setup | `Auto Codes` | AutoCodes, on close if changed (87) |
| Procedure Buttons `F/FormProcButtons.cs` | Setup | `Procedure Buttons` | ProcButtons, on close if changed (255); a quick button's change alone sends none (it is not cached) |
| Prescriptions `F/FormRxSetup.cs` | Setup; Combine: RxMerge | `Rx` | none (not cached) |
| Questionnaire `F/FormQuestionDefs.cs` | Setup | `Questionnaire` | none |
| Mounts `F/FormMountDefs.cs` | Setup | `Mounts` | ToolButsAndMounts, on close if changed (108) |
| Imaging Devices `F/FormImagingDevices.cs` | Setup | `Imaging Devices` | ToolButsAndMounts, on close if changed (135) |
| Patient Field Defs `F/FormPatFieldDefs.cs` | Setup | `Patient Field Defs` | PatFields, on close if changed (165) |
| Appointment Field Defs `F/FormApptFieldDefs.cs` | Setup | `Appointment Field Defs` | PatFields and Views, on every close (138) |
| Messaging, Messaging Buttons | Setup | `Messaging` (both) | SigMessages, on every close, and as buttons are reordered |
| HL7 `F/FormHL7Defs.cs` | Setup, or read only (29) | `HL7` | HL7Defs, Prefs, ToolButsAndMounts on every close (206); HL7Defs after Copy, Duplicate, Delete |
| Program Links `F/FormProgramLinks.cs` | Setup; eClinicalWorks also SecurityAdmin (83) | `Program Links` | Programs, ToolButsAndMounts, on close if changed (179) |
| Procedure colours `F/FormProcApptColors.cs` | none of its own (opened from Appointment Views) | none | see bug 15 |
| Procedure Code Tools `F/FormProcTools.cs` | SecurityAdmin (`F/FormProcCodes2.cs:1257`) | `New Customer Procedure codes tool was run.` if anything ran (301) | per tool (3.4) |
| Scheduled Processes | anyone may look (`MM/FormOpenDental.cs:5243`); Add, Save, Delete and the five boxes need Setup | none | none |
| Query Favorites `F/FormQueryFavorites.cs` | open: UserQuery; Add, Edit, Delete, Released: UserQueryAdmin | none | UserQueries, after each save |
| Wiki | none; see 3.12 | none | Wiki only from Wiki Setup and list column edit |

### 3.2 Plain rows

Same shape: insert, update by key, delete by key. "Required" gives the window's check and exact message.

| Table | Methods | Callers | Required, and message | Delete |
|---|---|---|---|---|
| `procapptcolor` | `DI/ProcApptColors.cs:64,73,82` | `F/FormProcApptColorEdit.cs:55,74,77` | `CodeRange` not blank: `Code range cannot be blank.` | free; asks `Delete this procedure color range?` |
| `questiondef` | `DI/QuestionDefs.cs:20,29,38` | `F/FormQuestionDefEdit.cs:38,46,49` | none | free, no question asked |
| `sigelementdef` | `DI/SigElementDefs.cs:71,80,89` | `F/FormSigElementDefEdit.cs:154,181,184` | `SigText`: `Please enter a text description first.` | free, even when a button uses it (readers skip a missing element) |
| `sigbutdef` | `DI/SigButDefs.cs:72,81,90` | `F/FormSigButDefEdit.cs:81,113,116` | `ButtonText`: `Please enter a text description first.` | free |
| `imagingdevice` | `DI/ImagingDevices.cs:71,80,89` | `F/FormImagingDeviceEdit.cs:89,107,110` | `Description`: `Please enter a description.` | free; then every `imagingdevicesetting` row of the device |
| `imageadjustpreset` | `DI/ImageAdjustPresets.cs:23,32,41` | `OpenPmsDental/User Controls/ControlImageEnhance.cs:281,501,618,742` | `Description` not blank (the window just stops) | free |
| `procbuttonquick` | `DI/ProcButtonQuicks.cs:109,118,409` | `F/FormProcButtonQuickEdit.cs:54,66,69` | none | free |
| `userquery` | `DI/UserQueries.cs:239,258,248` | `F/FormQueryEdit.cs:46,49`; `F/FormQueryFavorites.cs:112,197` | `Description`: `Please enter a title first.` | free; asks `Delete Item?` |
| `scheduledprocess` | `DI/ScheduledProcesses.cs:25,36,47` | `F/FormScheduledProcessesEdit.cs:89,104,107` | see below | free |

- **`imageadjustpreset`**: permission `ImageAdjustPresets`. New row's `ItemOrder` = highest + 1, or 0. A DICOM image saves windowing 0 and 0. Logs (type ImageAdjustPresets, PatNum 0):
  `Image adjust preset added: <name>`, `Image adjust preset deleted: <name>`, `Image adjust preset renamed: <old> to <new>`,
  `Image adjust preset changed: <name> (<filters>)`. `<filters>` is `ImageEnhance.Describe` (`B/Imaging/ImageEnhance.cs:85`): `none`, or parts joined by commas. No signal (not cached).
- **`sigelementdef` new row**: inserted, then updated with `ItemOrder` = the number of elements of its type before it (`F/FormMessagingSetup.cs:67-79`). One create in the API.
- **`sigbutdef`**: at most 40 buttons a computer (`No more than 40 buttons are allowed.`, `F/FormMessagingButSetup.cs:164`). `ComputerName` blank = all computers. Changing an "all" button while one computer
  is chosen creates a **copy** for that computer (114-119).
- **`imagingdevice`**: the window offers two types; saving a device of type `XDR` makes it `TwainRadiograph` (26, 100). A new device gets `ItemOrder` 0.
- **`scheduledprocess`**: checks in order: `A Scheduled Action must be selected.`, `A Frequency for the action must be selected.`, `A valid time to run must be entered.`; then, unless nothing changed,
  a row with the same action, frequency and `TIME(TimeToRun)` refuses: `There is an identical Action already scheduled for that time and frequency.` (including itself, if only its number matches).
  Actions: `RecallSync`, `InsVerifyBatch`, `Statements`; frequency: `Daily`; stored as text. Nothing in the program writes `LastRanDateTime` any more.
  The list window also saves five preferences on close: `InsBatchVerifyCheckAnnualMax`, `...CheckDeductible`, `...CreateAdjustments`, `...ChangeInsHist`, `...ChangeEffectiveDates` (`F/FormScheduledProcesses.cs:174`),
  for a user with Setup only.

### 3.3 Order changes

Up and Down write two rows (swap). Several windows also renumber the whole list from 0 while **opening or refilling**, one update for each wrong row.

| List | Writers | Renumbers on read |
|---|---|---|
| `procbutton` in a category | `F/FormProcButtons.cs:184-228` | yes (127) |
| `mountdef` | `F/FormMountDefs.cs:69-105` | yes (31) |
| `mountitemdef` in a layout | `F/FormMountDefEdit.cs:229-289`, and Reorder All (248, 433) | yes (627): text items 0, image slots from 1 |
| `imagingdevice` | `F/FormImagingDevices.cs:79-119` | no |
| `patfielddef` | `F/FormPatFieldDefs.cs:97-133` | on close (157) |
| `patfieldpickitem` in a field | `F/FormPatFieldDefEdit.cs:210-264` (several rows at once) | no |
| `apptfielddef` | the rows shown whose order changed (`ApptFieldDefs.UpdateItemOrders`), on fill, on Setup and on every close | yes |
| `questiondef` | `DI/QuestionDefs.cs:50-87` | no |
| `sigelementdef` in a type | `DI/SigElementDefs.cs:105-143` | no |
| `sigbutdef` for a computer | `DI/SigButDefs.cs:100` (`ButtonIndex`, only changed rows) | no |

Design: one operation per list, `reorder<List>`, taking all keys of the list in order (If-Match on the list). The program stops writing while it reads; the server numbers from 0
(mount image slots from 1, text items 0).

### 3.4 Auto codes

- **Row writers**: `DI/AutoCodes.cs:94,103`, `DI/AutoCodeItems.cs:85,94,103`, `DI/AutoCodeConds.cs:68,96`.
- **Edit Auto Code** (`F/FormAutoCodeEdit.cs`): the auto code is inserted before the window opens (`F/FormAutoCode.cs:45`) and deleted if a new one is cancelled (129) or left with no items (139).
  Each item is saved at once by `F/FormAutoItemEdit.cs:48-70`: item row, then all its conditions deleted and inserted again. Removing an item deletes its conditions, then the item (103).
- **Checks on Save**: `The Description cannot be blank`; `Must have at least one item in the list.`
- **An item**: `Code cannot be left blank.`; a code already in **another existing** auto code: `That procedure code is already in use in a different Auto Code.  Not allowed to use it here.` (85).
  An item left by an auto code that no longer exists is deleted instead (89). The same code may be on several items of one auto code.
- **Checks on closing** (145-320), run after the row is already saved; also when an existing auto code's window is closed with Cancel. In this order:
  1. every item has the same number of conditions: `All AutoCode items must have the same number of conditions.`; if that number is 0, stop checking;
  2. no two items with the same conditions: `Cannot have two AutoCode Items with duplicate conditions.`;
  3. categories: *AntPost* = any Posterior; *AntPreMol* = any Premolar or Molar; *NumSurf* = One_Surf to Five_Surf; *FirstEach* = First, EachAdditional; *MaxMand*; *PriPerm*; *PontRet*. AgeOver18 is in none;
  4. AntPost and AntPreMol together: `Cannot have both Posterior and Premolar/Molar categories.`;
  5. Anterior without either: `Anterior condition is present without any corresponding posterior or premolar/molar condition.`;
  6. number of categories differs from the conditions per item: `When using <n> condition(s), you must use conditions from <n> logical categories. You are using conditions from <c> logical categories.`;
  7. number of items = AntPost x2; AntPreMol x3, or x5 with PriPerm; else PriPerm x2; NumSurf x5; FirstEach x2; MaxMand x2; PontRet x2. If not:
     `For the condition categories you are using, you should have <r> entries in your list. You have <n>.`
- **Delete** (`DI/AutoCodes.cs:112`): refused while a `procbuttonitem.AutoCodeNum` of an existing button has it:
  `Not allowed to delete autocode because it is in use.  Procedure buttons using this autocode include <button>; <button>`. Else conditions, items, then the auto code.
- **Maintenance** `AutoCodesDeleteWithNoItems` (`DI/DatabaseMaintenances.cs:1400`): deletes auto codes with no items; one `dbmlog` row each (`Deleted AutoCode:<description> from AutoCodesDeleteWithNoItems`,
  type Delete, key type AutoCode); signal AutoCodes.
- `AutoCondition` numbers, from 0: Anterior, Posterior, Premolar, Molar, One_Surf, Two_Surf, Three_Surf, Four_Surf, Five_Surf, First, EachAdditional, Maxillary, Mandibular, Primary, Permanent,
  Pontic, Retainer, AgeOver18.

**Set to default** (`DI/AutoCodes.cs:203`; Procedure Code Tools, "Auto Codes"). Deletes every row of `autocode`, `autocodecond`, `autocodeitem`, then inserts the default list: Canada's when the
workstation's culture ends in `CA`, else the US one. An auto code is always added; an item only when its procedure code is valid. With auto codes present it asks first (`F/FormProcTools.cs:221-226`):
`This tool will delete all current auto codes and then add in the default auto codes.`, and, unless buttons are reset too,
`Any procedure buttons associated with the current auto codes will be dissociated and will need to be reassociated manually.` Signal AutoCodes. No other log than the tool's.

US list (code: conditions; all with `IsHidden` 0, `LessIntrusive` 0):

| Auto code | Items |
|---|---|
| Amalgam | D2140 One_Surf; D2150 Two_Surf; D2160 Three_Surf; D2161 Four_Surf; D2161 Five_Surf |
| Composite | Anterior with One to Five_Surf: D2330, D2331, D2332, D2335, D2335; Posterior with One to Five_Surf: D2391, D2392, D2393, D2394, D2394 |
| Root Canal | D3310 Anterior; D3320 Premolar; D3330 Molar |
| PFM Bridge / Ceramic Bridge | D6242 Pontic, D6752 Retainer / D6245 Pontic, D6740 Retainer |
| Denture / Immediate Denture | D5110 Maxillary, D5120 Mandibular / D5130 Maxillary, D5140 Mandibular |
| Resin Base / Cast Metal / Flex Base Partial | D5211, D5212 / D5213, D5214 / D5225, D5226 (Maxillary, Mandibular) |
| BU/P&C | D2950 Posterior; D2954 Anterior |
| RCT Retreat | D3346 Anterior; D3347 Premolar; D3348 Molar |

Canada's list (surfaces in the order One to Five; conditions are surface + tooth + dentition):

| Auto code | Items |
|---|---|
| Amalgam-Bonded | 21121-21125: each for Molar and for Anterior, Primary; 21231-21235: each for Anterior and Premolar, Permanent; 21241-21245: Molar, Permanent |
| Amalgam Non-Bonded | the same with 21111-21115, 21211-21215, 21221-21225 |
| Composite | 23111-23115 Anterior Permanent; 23311-23315 Premolar Permanent; 23321-23325 Molar Permanent; 23411-23415 Anterior Primary; 23511-23515 Molar Primary |
| Gold Inlay | 25113 One_Surf; 25112 Two_Surf; 25111 Three_Surf; 25114 Four_Surf; 25114 Five_Surf |
| Porcelain Inlay | 25141, 25142, 25143, 25144, 25144 |
| Open&Drain | 39201 Premolar; 39201 Anterior; 39202 Molar |
| OpenThruCrown | 39212 Molar; 39211 Anterior; 39211 Premolar |
| PFM Bridge | 62501 Pontic; 67211 Retainer |
| RCTDifficult | 33122 Premolar; 33112 Anterior; 33132 Molar (bug 10, fixed) |
| RCTSimple | 33111 Anterior; 33121 Premolar; 33131 Molar |

**Design: one operation over a data file.** `resetAutoCodes` (`CodeSystem` `CDT` or `CDA`, sent by the program from its culture) replaces the list in one call. The list is a JSON file in the service,
made once from the tables above. It stays a product list, not a practice's reference data: it exists today, is kept, and is not extended. The program deletes about 2,200 lines when its own path goes.

### 3.5 Procedure buttons

- **Edit Procedure Button** Save (`F/FormProcButtonEdit.cs:209-265`), in order: the button row; delete the button's visits, then its items; insert each code (`ItemOrder` 1, 2, ...); insert the visits
  (only 1 to 99); insert each auto code (`ItemOrder` **again from 1**). New button: `ItemOrder` = the number of all buttons. Changed category: `ItemOrder` = the number already in that category.
- **Checks**: `You must type in a description.`; `You must pick at least one Auto Code or Procedure Code.`; an auto code with no items:
  `The following AutoCode has no associated Procedure Codes: ` newline `<name>` newline `AutoCode must be setup correctly before it can be used with a Quick Proc Button.`
- **Delete** (`DI/ProcButtons.cs:93`): visits, items, button; free, and asks nothing.
- **Clicking a button in the Chart** can add Treatment Plan priorities (`DI/ProcButtonVisits.cs:163`): `definition` rows named by number, each logged DefEdit
  `Definition created: <name> with category: <category> (FB-3e: a procedure button's visit)`; signal Defs. This belongs to the definitions' track.
- **Maintenance** `ProcButtonItemsDeleteWithInvalidAutoCode` (`DI/DatabaseMaintenances.cs:8183`): deletes items with `CodeNum` 0 whose auto code is gone; signal ProcButtons.

**Set to default** (`DI/ProcButtons.cs:124` and `DI/ProcButtonQuicks.cs:126`; Procedure Code Tools, "Procedure Buttons"). Asks: `This tool will delete all current Procedure Buttons and Quick Buttons from the
Chart Module and add in the defaults. Continue?` Then, in order: delete all `procbutton`; all visits; all `procbuttonitem`; **all `definition` rows of category 26** (procedure button categories);
insert categories, buttons and items; set pictures; delete all `procbuttonquick`; insert the quick buttons. Signals ProcButtons and Defs. It must run after the auto codes' reset, as it finds them by name.
A button is added when any code or auto code of its row exists; each item only when its own does (visible auto codes only).

| US category | Buttons, in order (P = has a picture) |
|---|---|
| General | Amalgam P (auto code Amalgam); Composite P (Composite); Crown-PFM P (D2750, N4118); Crown-Ceramic P (D2740, N4119); Crown-Gold (D2790, N4136); RCT P (Root Canal); RCT BU PFM P (D2750, N4118, Root Canal, BU/P&C); RCT BU Ceramic P (D2740, N4119, Root Canal, BU/P&C); Bridge-PFM (N4127, PFM Bridge); Bridge-Ceramic (N4127, Ceramic Bridge); BU/P&C; Implant Abutment PFM (D6010, D6057, D6059); Implant Abutment Ceramic (D6010, D6057, D6058) |
| Dentures | Denture; Immediate Denture; Resin Base Partial; Cast Metal Partial; Flex Base Partial (each the auto code of its name) |
| Exams/Cleanings | PA P (D0220); SRP-4 Quads (D4341); SRP-1 Quad (D4341); SRP-Limited (D4342), all with `ItemOrder` 0 |

`RCT BU PFM` appears when Root Canal or D2750 exists, `RCT BU Ceramic` when Root Canal or D2740 does.

| Canada category | Buttons: name (code), in order |
|---|---|
| Exams | Complete Prim Exam (01101); Complete Mixed Exam (01102); Complete Perm Exam (01103); Recall Exam (01202); Specific Exam (01204, order 4); Emerg Exam (01205, order 5) |
| Xrays, all P | 1 PA (02111); 2 PA's (02112); 3 PA's (02113); 4 PA's (02114); 1 BW (02141); 2 BW's (02142); 4 BW's (02144); Adult FMS (02102); CBCT (07043); PAN (02601) |
| Hygiene | Scaling 1U-4U (11111-11114), 0.5U (11117); Polish 1U (11101), 0.5U (11107); Root Planing 1U-4U (43421-43424), 0.5U (43427); Fluoride Rinse (12111), Gel/Foam (12112), Varnish (12113); Velscope (04403) |
| Restorative | Composite P (Composite); Amalgam P (Amalgam Non-Bonded; bug 11, fixed); Sealant (13401); Sealant Add'l (13409); Bite Adjustment (16511) |
| Crown & Bridge | PFM Crown P (27211, N4110); Porcelain Crown P (27201, N4140); Full Gold Crown P (27301, N4136); 3/4 Gold Crown P (27311, N4141); PFM Bridge (PFM Bridge, N4112); Gold Inlay (Gold Inlay, 25111); Porcelain Inlay; Gold Onlay (25511); Porcelain Onlay (25531); Vaneer (27602, N4142); Composite Core Buildup (23602); Cast Post (25711); Cast Pin (25721); Post Removal (25781); Crown Removal 1U, 2U (29301, 29302); Crown Recement 1U-3U (29101, 29102, 29303); Bridge Removal 1U-4U (66211-66214); Bridge Recement 1U-4U (66301-66304) |
| Endodontics | Root Canal - Simple P (RCTSimple); - Simple - 4 Canals P (33141); - Difficult Access P (RCTDifficult); - Difficult Access - 4 Canals P (33142); Open & Drain (Open&Drain); Open Through Crown (OpenThruCrown) |
| Periodontics | Flap Approach (42421); Gingivectomy (42311); Gingivoplasty (42201); Disinfection 1U (43521); Disinfection Add'l (43529); Free Gingival Graft (42531); Re-contouring Crown Legthening (42341) |
| Oral & Max Surg | Ext Uncomplicated 71101, Add'l 71109; Ext Complicated 71201, Add'l 71209; Ext Erupted Flap/Bone Section 71211, Add'l 71219; Ext Soft Tissue Coverage 72111, Add'l 72119; Ext Surg Partial Bony 72211, Add'l 72219; Ext Surg Full Bony 72221, Add'l 72229; Ext Root Tip 72311 (these P); Excision of Cyst up to / over 1cm 74631, 74632; Frenectomy Upper / Lower Labial 77801, 77802; Post-op Check 79601; Post-op Check (other dentist) 79602 (bug 10, fixed) |
| Implants | Consultation 01703; Wax-Up 04721; Study Models 04911; Socket Preservation Graft 72421; Bone Graft - Allograft 42552; Allograft/tunnel Block 74402; Ridge Augmentation - Alveoplasty 42561; PFM Implant Crown 27215; Porcelain Implant Crown 27205; Implant 79931; Recement Imp Crn 1U, 2U 29111, 29112; Sinus Lift SA2 79355, SA3 79352, SA4 79352; Implant Pontic 62105; Implant Crown Abutment 67205; Implant Crown Conv 66213; Implant Removal 29331 |
| Dentures & Partials | Comp Denture Max, Mand 51101, 51102; Partial Acryllic Max, Mand 52101, 52102; Denture Adjustment 1U, 2U 54201, 54202; Denture Repair Max, Mand 55101, 55102; Denture Prophy 1U 55501; Hader Clips 55102; Soft Reline CUD, CLD 56211, 56212 |
| Orthodontics | Ortho Consult 01901; Records 93331; Appliance 93334; Observations 80601; Monthly 93332; Appl Repair 80631; Class I Malocclusion Perm 84101, Mixed 85101 |
| Misc | Nightguard 14611; Silver D 20111; Essex Retainer 83101; Watch Tooth Ztoth; Watch Tooth Surface Ztoths |

This table is for review; make the data file from `DI/ProcButtons.cs:161-1864` itself, so names, `ItemOrder` and pictures are exact. In the US list items inserted without `ItemOrder` get 0.
**Pictures**: base64 bitmaps in the SQL text; afterwards the buttons named in `UiIcons.DictProcButtonPictures` (Amalgam, Composite, Crown-PFM, Crown-Ceramic, RCT, RCT BU PFM, RCT BU Ceramic, PA)
get a 20x20 picture drawn by the program (`CodeBase/UI/Icons/UiIcons.Dental.cs:114`), only where `ButtonImage` is not blank. The drawing is stable, so the service's data file holds the finished text.

**Quick buttons, US** (`DI/ProcButtonQuicks.cs:151`; row, order: name code surfaces; each needs its code; a label is a heading):

| Row | Content |
|---|---|
| 0, 1, 2 | label Post. Composite (any of D2392, D2393, D2391); MO D2392 MO, MOD D2393 MOD, O D2391 O, DO D2392 DO, blank label (D1351), Seal D1351; OL D2392 OL, OB D2392 OB, MODL D2394 MODL, MODB D2394 MODB |
| 4, 5 | label Ant. Composite (D2331, D2332 or D2391); DL D2331 DL, MDL D2332 MDL, ML D2331 ML |
| 7, 8, 9 | label Amalgam (D2150, D2160, D2140 or D2161; bug 10, fixed); MO D2150 MO, MOD D2160 MOD, O D2140 O, DO D2150 DO; OL D2150 OL, OB D2150 OB, MODL D2161 MODL, MODB D2161 MODB |

**Canada** (230-400): six groups of a label and up to five buttons `1S` to `5S`: Molar Composite (rows 0, 1; 23321-23325), Biscuspid Composite (2, 3; 23311-23315), Anterior Composite (4, 5; 23111-23115),
Molar Amalgam (6, 7; 21221-21225), Anterior/Bicuspid Amalgam (8, 9; 21211-21215), Watch (label 7, 6; Tooth `Ztoth` at 8, 2; Surface `Ztoths` at 9, 6); then blank labels (380-397), always added.
In a Canadian culture the **US quick buttons are added too**, after Canada's (134-137 has no `else`); without D codes that adds nothing.

`resetProcButtons` takes `CodeSystem` and does all of the above in one call.

### 3.6 Prescription templates

- **Add** and **Duplicate** insert the row before the window opens (`F/FormRxSetup.cs:110,123`; a duplicate does not copy alerts); Cancel deletes it with its alerts (`F/FormRxDefEdit.cs:183`).
- **Save** (155): no required field. In a US culture with `RxCui` 0 it warns (`Warning: RxNorm was not picked.  ...`) and goes on when accepted: a window's question, not the API's.
- **Alerts** are inserted at once when a problem, medication or allergy is picked (102, 117, 131), and changed or deleted in their own window (`F/FormRxAlertEdit.cs:44,49`; no question on delete).
  Exactly one of `DiseaseDefNum`, `AllergyDefNum`, `MedicationNum` is set. Several problems can be picked at once.
- **Delete** (`DI/RxDefs.cs:51`): alerts, then the template; free.
- **Combine** (63; permission RxMerge, one to keep, **any number** merged): for each other template, its alerts move to the kept one, then it is deleted; duplicate alerts stay.
  One log line for each merged template, type RxMerge: `Prescription with name <merged drug> was merged with <kept drug>`.
- `RxHasProc` (a preference) is saved by the list window's box at once (97).
- Other writers of `rxalert`: `AllergyDefs` merge (`DI/AllergyDefs.cs:294`), `DiseaseDefs` merge (`DI/DiseaseDefs.cs:542`), maintenance (`DI/DatabaseMaintenances.cs:10006`). They move with the clinical track.

### 3.7 Mount layouts

- **Add** (`F/FormMountDefs.cs:41`) inserts a `mountdef` (`Mount`, 600 x 400, last `ItemOrder`), then Generate runs; Cancel in Generate deletes the layout (`F/FormMountDefEdit.cs:103`).
- **While the window is open, each of these writes at once**: add a slot (165), drag (508, even a simple click), arrow keys (304-319), up and down, Reorder All (all set to 0, then one update for each
  click), a slot's edit (`F/FormMountItemDefEdit.cs:131,134`), the type of the layout (140), and Generate, which deletes all slots and guides first (`F/FormMountDefGenerate.cs:73`).
- **Save** (552): `Description cannot be blank.`; `mountdef` update; `SetMountType`. A hidden default category only warns.
- **`SetMountType`** (`DI/MountItemDefGuides.cs:52`), for slots with no `TextShowing`. Photos: a slot with no guide gets one (`Intraoral`, blank label, no mirror); a `Radiograph` guide becomes `Intraoral`.
  X-rays: a guide with a blank label is deleted; else `Radiograph`, no mirror. Mounts already made keep their guides.
- **A slot**: rotate in 0, 90, 180, 270 (`Rotate value invalid.`); text needs a font size (`Please enter a font size.`); tooth numbers parsed by `Tooth.ParseRange`, its own messages.
  Its guide is deleted when it is an X-ray slot with a blank label and no mirror, else saved (one per slot; a unique-key clash means another computer added it: update it).
- **Delete** (`DI/MountDefs.cs:87`): layout, guides, slots; free. New layout cancelled: asks `Delete mount?` and deletes.
- `ScaleValue` is text: `<scale> <decimals>` and, when not blank, ` <units>`, invariant format.
- The images track reads these rows to make a patient's mount; it does not write them.

### 3.8 Imaging devices' shared capture settings

`ImagingDeviceSettings.Save` (`DI/ImagingDeviceSettings.cs:77`), called by Capture settings through `ImagingCapture/Settings/DeviceSettingsStore.cs:26`. Already one save; the API must do exactly this:

1. Permission Setup: `Only a user with Setup can save the capture settings of an imaging device.`
2. Checks: device saved (`An imaging device must be saved before its capture settings.`); a log text given; key 1 to 255 characters, value at most 4000 after trimming; no key twice ignoring case
   (`The capture setting <key> is listed twice.`); at most 200 rows (`An imaging device has at most 200 capture settings.`).
3. `GET_LOCK('opms_imagingdevicesetting_<num>', 10)`; not taken: `Another computer is saving the capture settings of this device; try again.` Keep the lock's name: older programs use it.
4. The rows' signature (SHA-256 of number, key, value and `yyyy-MM-dd HH:mm:ss` edit time of each, by number, each followed by a line feed) must equal the caller's, else
   `Another computer changed these settings; reopen Capture settings.` Use this signature as the ETag.
5. Delete rows whose key is gone; update changed ones, insert new ones, all with the server's one time; row `Stored` last and always rewritten.
6. The log line, type Setup, PatNum 0, **FKey = the device**, still under the lock.

The program **compares the rows with this log line** at every capture (`ImagingCapture/Settings/DeviceSettingsLogEntry.cs`), so the text is part of the data. The client sends it whole (`LogText`); the server
refuses one that does not start with `Capture device settings saved (` or names another device in `Device=`, and writes it unchanged. The program recognises steps 3 and 4 by their exact words.

### 3.9 Patient field definitions

- **Add** (`F/FormPatFieldDefs.cs:135`) inserts a blank row so pick items have a parent; Cancel deletes it.
- **Save** (`F/FormPatFieldDefEdit.cs:117-150`), in order: `patfielddef`; if renamed, every `patfield.FieldName` and the super family columns. Checks, for an existing definition: a CareCredit type in use
  (`CareCredit field name currently being used. Cannot rename.`); for a new one or a changed name: blank (`Please enter a field name.`), taken (`Field name currently being used.`); for all: a pick list with no items (`List cannot be blank.`).
- **Pick list items** are saved at once (`W/FrmPatFieldPickItem.xaml.cs`): name unique in the list (`That name already exists in this picklist, please choose a different name.`), abbreviation unique when
  given (`That abbreviation already exists in this picklist, please choose a different abbreviation.`). Renaming one changes the matching `patfield.FieldValue` first.
  Delete refused while a patient has the value: `Cannot delete this item because it's currently associated with the following patients:` and their names.
- **Merge** two items (`F/FormPatFieldDefEdit.cs:291`): the new name is `<A>/<B>`; both patient values become it; A renamed, B deleted. Asks first.
- **Delete** (66-114), checks in order: the CareCredit "last of its type" check (bug 2, fixed); any pick item in use: `Not allowed to delete because the following pick list items are still in use:`
  and the names; any patient with the field (`DI/PatFieldDefs.cs:99`): `Not allowed to delete. Already in use by <n> patients, including` and up to six names; a CareCredit property holding its number:
  `Not allowed to delete. Already in use by CareCredit.` Then the row, then its `fielddeflink` rows of type Patient.
- The API's refusals carry counts and record references, **never patient names in the message**; the program names them from the references.
- The list window also saves the preference `DisplayRenamedPatFields` on close.

### 3.10 Appointment field definitions

- `Insert` and `Update` (`DI/ApptFieldDefs.cs:93,76`) refuse a taken name: `Field name already in use.`; the window says `Field name currently being used.` first. Update also renames every `apptfield.FieldName`.
  A pick list needs text: `List cannot be blank.` (one choice per line in `PickList`).
- `Delete` (106) refused while any appointment has it: `Not allowed to delete. Already in use by <n> appointments, including` and up to six patients with dates; then the row and its `fielddeflink` rows of type
  Appointment.
- `UpdateItemOrders` writes the order of the rows shown, nothing else (bug 5, fixed). `reorderApptFieldDefs` replaces it.

### 3.11 HL7 definitions and messages

- **Copy** (a built-in one) and **Duplicate** (a custom one) insert the whole tree, disabled (`F/FormHL7Defs.cs:117-166`). The built-in trees exist only in C# (`B/HL7/Internal*.cs`, `MedLabv2_3.cs`), so the
  program sends the whole tree.
- **Edit** Save (`F/FormHL7DefEdit.cs:510-611`): messages, segments and fields were saved at once by their own windows, each parent inserted when its first child is added.
  - enabling a built-in one inserts its `hl7def` row (or updates it); **disabling a built-in one deletes the row** (`Disable HL7Def?  Changes made will be lost.  Continue?`); a custom one is updated;
  - folders, ports and SFTP values not used by the chosen mode are blanked; the SFTP password is stored `osd1$` (`Secrets.TryEncrypt`, which stores plain text if it fails).
- **Only one enabled** of the ordinary kind, and one of type `MedLabv2_3` (325): `Only one HL7 process can be enabled.  Another HL7 definition is enabled.` It refuses; the specification says enabling one
  disables the other. The program is right.
- **Checks when enabled** (386-507), exact messages: `HL7 Server may not be blank.`, `HL7 Service Name may not be blank.`; File: `The path for Inbound Folder is empty.`, `The path for Outbound Folder is empty.`;
  TCP/IP: `The Inbound Port is empty.`, `The Outbound IP:Port is empty.`, `The Outbound IP:Port field requires an IP address, followed by a colon, followed by a port number.`, `The Outbound IP address is invalid.`,
  `The Outbound Port must be a valid integer.`, `The Inbound Port must be a valid integer.`; SFTP: `The Sftp Server Address:Port field is empty.`, `The Sftp Username field is empty.`,
  `The Sftp Password field is empty.`, `The Sftp Server Port must be a valid integer.`; one character each: `The field separator must be a single character.` (then repetition, component, subcomponent separator,
  escape character, in those words); an inbound SIU message with the Appointments module shown (not MedLab): `The Appts module should be hidden if there is an inbound SIU message defined.` ...
- **Tree checks**: a message's first segment is MSH (`The first segment in any message must be the MSH - Message Header segment.`); in MSH at order 0, `separators^~\&` at position 1 and `messageType` at position 8
  (`F/FormHL7DefSegmentEdit.cs:125-134`). MedLab definitions' messages and segments cannot be changed; their fields can.
- **Delete**: fields, segments, messages, definition; asks `Delete entire HL7Def?`. Not refused while enabled.
- **The HL7 service writes `hl7def`** at start: an enabled definition with a blank server or service name takes its own (`OpenPmsDentalHL7/ServiceHL7.cs:118-124,178-184`), and the same two values in
  eClinicalWorks' properties (149-154).
- **Sending application**: `B/HL7/Hl7SendingApplication.cs`, a `forksetting` key (3.14).

`hl7msg` and `hl7procattach` writers, for the tracks that own the saves around them:

| Writer | When |
|---|---|
| `DI/Patients.cs:5044`, `W/FrmPatientAddAll.xaml.cs:3288` | Edit Patient saved: ADT A04 new, A08 changed |
| `DI/Appointments.cs:3693,4586,4633,5344`, `F/FormApptEdit.cs:2254`, `F/FormApptsOther.cs:250`, `OpenPmsDental/Logic/AppointmentL.cs:93,347`, `MM/ControlAppt.cs:1167,1791`, `MM/ControlChart.cs:1316` | An appointment made, moved, changed, completed, broken or deleted: SIU S12 to S17 |
| `F/FormApptEdit.cs:1267,1343`, `MM/ControlTreat.cs:2331`, `MM/ControlChart.cs:7874`, `WpfControlsOD/Bridges/ECW.cs:32` | Finish and Send, treatment plan and chart PDFs: DFT P03, with `hl7procattach` rows for the procedures |
| `B/HL7/MessageParser.cs` (about 20 updates), `OpenPmsDentalHL7/ServiceHL7.cs`, `EcwOld.cs` | The HL7 Windows service: messages received, processed, sent, acknowledged; once a day it blanks `MsgText` older than four months (`DI/HL7Msgs.cs:127`) |
| `F/FormHL7MsgEdit.cs:40` | The note of one message. **Ours** |

Each queued row: `OutPending`, the text, `PatNum`, `AptNum` (0 for a PDF only, so the appointment's button does not turn to Revise). A condition is always `HL7Defs.IsExistingHL7Enabled()` and a message of that kind defined.

### 3.12 Wiki pages

No signal, no log. **Any user may add, edit, rename and archive**; a locked page (`IsLocked`) needs `WikiAdmin`, checked by the windows only.

- **Save** `WikiPages.InsertAndArchive` (`DI/WikiPages.cs:174`), all titles compared ignoring case:
  1. `PageContentPlainText` = `MarkupEdit.ConvertToPlainText` (`B/Db Multi Table/MarkupEdit.cs:734`); `IsDraft` = false;
  2. a published page with the title: its old row copied to `wikipagehist` (its own user and time, `IsDeleted` 0), then updated in place with the server's time, **keeping `WikiPageNum`**, which links use;
  3. else an archived page with the title: updated in place with the server's time, no history row (bug 8, fixed);
  4. else inserted.
- **Edit window** (`F/FormWikiEdit.cs:352-415`): `MarkupL.ValidateMarkup` (window); warns when the page is newer than the one opened; offers to create missing linked pages (each an `InsertAndArchive`, its link back added once this page is saved);
  titles in `[[...]]` become `[[WikiPageNum]]`, or `[[0]]` when there is no such page (`ConvertTitlesToPageNums`, 484); `KeyWords` = the text of the first `[[keywords:...]]`; from a draft, the draft row is deleted first.
- **Drafts**: insert with `IsDraft` 1, update only a draft (`Can only use for updating drafts.`), delete only a draft (`Can only use for deleting drafts.`). `You may not save a new Wiki page as a draft.  Save the
  Wiki page, then create a draft.` The program saves open edits itself when it shuts down (341): a new page is published, another becomes a draft.
- **Rename** (407): saves the page as in Save **with the content the window holds**, then renames all rows of both tables, drafts too, then every user's wiki home page (`userodpref`, type WikiHomePage);
  signal UserOdPrefs. Checks (`W/FrmWikiRename.xaml.cs`): `Page title cannot be empty.`; `Page title cannot contain the pound character.`; `Page title cannot start with the underscore character.`;
  `Page title cannot contain double quotes.`; `Page title cannot contain carriage return.`; `Page title already exists.`; the page `Home` cannot be renamed (`Cannot rename the default homepage.`).
  A change of case only is allowed. No link needs changing, as links hold numbers.
- **Archive** (625): two history rows (the page as it was; the same with `IsDeleted` 1, this user, now), `wikipage.IsDeleted` = 1, home pages pointing at it deleted; signal UserOdPrefs. `Home`: `Cannot archive homepage.`
- **Restore** an archived page (160): `IsDeleted` 0, this user, now. **Revert** to a version (`F/FormWikiHistory.cs:137`): a Save with that version's content and its keywords.
- **Links to an archived page** whose title exists again are moved to the new number when clicked (`UpdateWikiPageReferences`, 705): one page's content, no history.
- **A new page made from a missing link** replaces the old title in the open page (`F/FormWiki.cs:109-120`): `Update`, no history.
- **Master page** (`_Master`): Wiki Setup (permission WikiAdmin, `W/FrmWikiSetup.xaml.cs:152`), saved as in Save every time the window is saved; signal Wiki.
- **Wiki Search Fix** (`F/FormDatabaseMaintenance.cs:387`, permission SecurityAdmin): the plain text of every page made again. **Archive tool** (`F/FormBackup.cs:704-711`): deletes `wikilisthist` / `wikipagehist` with
  `DateTimeSaved <= cutoff`; logs, type Backup: `WikiListHist on/before <date> deleted.`, `WikiPageHists on/before <date> deleted.`
- After each change the program rewrites the read-only copy of the wiki in the background (`WikiStaticExport`): files, stays the program's until reads move.

### 3.13 Wiki lists: tables made at run time

A list `name` is a real table `wikilist_name`: first column `nameNum bigint auto_increment` (key), every other column `TEXT NOT NULL`, `DEFAULT CHARSET=utf8`, no `ENGINE` (so the server's default, not MyISAM).
`wikilistheaderwidth` holds one row for each column (`ColWidth`, `PickList` lines joined by CR LF, `IsHidden`); the order of columns is the table's own (`DESCRIBE`).

| Action | Writer | SQL | Permission today |
|---|---|---|---|
| New list | `DI/WikiLists.cs:89`, `F/FormWikiListEdit.cs:39` | `CREATE TABLE`; one header row, width 100 | WikiListSetup |
| Add column | 118 | `ADD COLUMN Column<n>` (first free), header row, width 100 | WikiListSetup |
| Delete column | 163 | `DROP <col>`, header row; refused when a cell is not blank: `Column cannot be deleted because it contains data.` | WikiListSetup |
| Move column | 174, 192 | `MODIFY <col> ... AFTER <other>`; the key stays first | WikiListSetup |
| Names, widths, pick lists, hidden | `DI/WikiListHeaderWidths.cs:109` | all columns to dummy names, then to the new ones, in two `ALTER`s; signal Wiki | WikiListSetup |
| Add, edit row | 210, 220 | `INSERT ... VALUES ()`, then `UPDATE` of every column; Cancel deletes the new row | **none** |
| Delete row | 246 | `DELETE` | WikiListSetup |
| Rename list | 281 | `CREATE TABLE ... AS SELECT`, compare counts, `CHANGE` the key, header rows, `DROP` the old; then `wikilisthist.ListName` | WikiListSetup (bug 7, fixed) |
| Delete list | 256 | `DROP TABLE`, header rows; refused when it has rows: `Cannot delete a non-empty list.  Remove all items first and try again.` | WikiListSetup |
| Revert | `DI/WikiListHists.cs:84` | current state to history; `DROP`, `CREATE`, insert all rows of the version | WikiListSetup (bug 7, fixed) |

- **Names**: lower case, spaces removed. `List name cannot be blank.`; a reserved word: `List name is a reserved word in MySQL.` (rename: `List name is a MySQL reserved word.`);
  must match `^[a-zA-Z_][a-zA-Z0-9_]*$`: `List name cannot start with a number and must only contain alphanumeric characters and underscores.`; taken, on rename: `List name already exists.`
- **Columns** (`F/FormWikiListHeaders.cs:137-184`): `Column widths must only contain positive integers.`; `Duplicate column name detected: <col>`; `Column cannot start with numbers.`; `Column names cannot contain
  spaces.`; `Column names cannot contain special characters.`; `Column name is a reserved word in MySQL: <col>`; table changed meanwhile: `List schema has been altered. Unable to save changes to list.`
- **History**: one `wikilisthist` row for each time the window is open, with the state when it opened, written just before the first change (`SetIsEdited`, 312); none for a new list. `ListContent` is the
  table as .NET `DataTable` XML with its schema; `ListHeaders` is `col,width;col,width` (pick lists and hidden marks are in the XML's schema; bug 9, fixed).
- Nothing but the program knows these tables: they are not in the schema, the reference schema, or the maintenance's lists.

**Design: the API owns the DDL**; the service's database account needs `CREATE`, `ALTER`, `DROP` on `wikilist\_%` only. Names are checked against the expression and the reserved words again on the server, then quoted with
backticks. A caller never sends SQL. Keep the tables as they are (reports and saved queries read them). `ENGINE=MyISAM` is written explicitly, as every other table. The history format stays the XML, so old versions revert;
the service must read and write that XML (schema and rows). A rename uses `RENAME TABLE`, then `CHANGE` of the key column: same result, no moment with two copies.

### 3.14 The program's own settings (`forksetting`)

**`ForkSettings.Save`** (`DI/ForkSettings.cs:209`): at most 20 pairs; permission given by the caller (`Only a user with this permission can save these settings: <permission>`); key 1 to 64 letters and digits starting with a
capital; value at most 4000 characters (EHR record: 60000 bytes), no control character but tab; no key twice. Writes only values that differ (ordinal), upsert, server's time. If any changed: **one** log line under that
permission, and signal **Prefs**. Text: `<prefix>: ` when given, then changes joined by `; `: a listed key as `<display name>: <old> to <new>` (or `<display name>: changed`), others as `<Key> <old or (none)> to <new>`.
**`UpdateValueIfUnchanged`** (258): compare and set of one row; no permission, log or signal.

Owner = the track whose design moves the key. "Listed" keys show a display name (`DI/ForkSettingKeys.cs`).

| Key | What | Permission; log prefix or listed name | Owner |
|---|---|---|---|
| `AuditTrailPatientSelected` | log each patient selected | SecurityAdmin; Patient selected audit | M-K |
| `BillingStatementInserterBarcode` | barcode on statements | Billing; Print inserter barcode on statements | statements (moved) |
| `ImagingCameraButtonOpens` | what the Camera button opens | Setup; `Camera button opens changed from <a> to <b>` | M-H |
| `ClaimAttachImageCats` | folders for claim attachments | Setup; `Image folders shown when attaching images to a claim` | claims (moved; the API reads it) |
| `ClaimCreationTime` | time of Claim Creation | Setup; `Clearinghouses, claims:` | claims (the API reads it) |
| `ClaimEditLockFreeMinutes` | free a claim's lock after | Setup; `Account - Claim Receive preferences` | claims |
| `ClaimsLegacyProgram` | who owns claims | Setup; `Clearinghouses, claims:` | claims: **`setClaimsOwner`, served** |
| `CrmRefreshSeconds`, `CrmPollActiveMinutes` | CRM refresh | Setup; `CRM settings` | program setting |
| `DictationWorkCodes`, `DictationFindingCode` | dictation's codes | Setup; `Dictation words` | speech |
| `DxcPartnerClient`, `DxcPartnerServiceID` | the practice's identifiers | Setup; listed, values not logged | claims |
| `EhrValueSetRelease` | what was imported | Setup; listed; the prefix is the whole import text | M-G |
| `GroupNoteShowSecondSignature` | second signature on group notes | Setup; `Chart - Procedures preferences` | M-B |
| `Hl7SendingApplication` | MSH-3 | Setup; `HL7 sending application`; blank saves `Open PMS`; 4 messages, `B/HL7/Hl7SendingApplication.cs:40` | this area |
| `InventoryTrackingEnabled`, `InventoryExpiryAlertDays` | stock tracking | Setup; listed; turning on the first time also grants permissions (`B/Db Multi Table/InventoryTracking.cs:107`) | M-L |
| `MaintWorkWeekdays` | maintenance days | MaintenanceSetup; `Maintenance work days changed: <a> to <b>` | maintenance: **settings catalog `Maintenance.WorkDays`, served** |
| `PredetCandidateCodes`, `PredetQuietMinutes` | predeterminations | Setup; `Predeterminations setup` | claims |
| `RecallSwitchProphyPerio` | automatic Prophy and Perio switch | the program no longer writes it | recalls: **kept by the API through its settings, served** |
| `ReplicationSignalLookbackMs` | delay for signals | Setup; Write delay for signals | goes away with signals |
| `ReportsIncompleteProcsAllNoNotes` | a report's box | Setup; listed | reports, with reads |
| `StatementSendSetupSaved` | setup was saved here | Setup; listed | statements |
| `TimeSyncMode` | clock check | Setup; listed | M-K (the API reads it) |
| `ToothChartShowCompletedExtractions` | tooth chart | Setup; listed | M-G |
| `UpdateCheckMinutes` | update check | SecurityAdmin; `Update Setup:` | M-K |
| `WikiReadOnlyExportPath`, `WikiReadOnlyAutoExport` | read-only copy | Setup; listed | this area |
| `VisitAftercare<CodeNum>` | aftercare text of a code | Setup; `The practice's aftercare text for <codes>`, then `, taken away`; listed as `Text`, not logged | speech |
| `DictationHoldToTalk<UserNum>`, `DictationShowFirst<UserNum>`, `DictationTemplate<UserNum>` | a user's own | none, no log, no signal (compare and set) | the user's own preference (M-K) |
| `PredetCatchUpLease` | a lease, not a setting | none (compare and set; `takeWorkflowPredeterminationCatchUp`) | claims; goes when the catch-up runs in the API |

**Design.** The rows stay in `forksetting`, and the API becomes their writer at once, not key by key: **`updateProgramSettings`** takes pairs and the values the caller read, and holds a **registry**: for each key (or family)
its permission, its value check, its display name and format, its prefix. An unknown key is refused (`422 unknown_setting`). Dynamic prefixes (camera, aftercare, EHR import) are made by the server from the values, except the EHR
import's, whose text the M-G design moves with the import. A key also in the settings catalog is changed there, and refused here (`409 use_settings_catalog`): one writer. As each owner's area moves, its keys become
catalog entries. `updateUserProgramSetting` changes only the caller's own three keys.

### 3.15 Program links

**Rows.** `ProgramProperties` (`DI/ProgramProperties.cs`): Update 109, 118; Insert 139; `InsertForClinic` 159; `InsertIfMissing` 293; `UpdateValueIfUnchanged` 340; `SetProperty` 370; `InsertOrUpdateLocalOverridePath` 469;
`Sync` 490, 506; Delete 724 (only `ClinicHideButton`). `Programs` (`DI/Programs.cs`): Update 95, Insert 112, `InsertIfMissing` 124, Delete 167 (buttons, then the link; its property rows stay: the API deletes them, bug 6). `ToolButItems` 68, 86, 97.

- **A path override** is a property with a blank description and the computer's name in capitals; at most one for each link and computer.
- **`Sync`** compares with the **cache**, inserts, updates and deletes; it touches only the clinics named in the list (490) or given (506), and never overrides.
- **`InsertIfMissing`** keeps the lowest key when two computers insert at once, and only ever raises `IsMasked` and `IsHighSecurity`.
- **Deleting a link**: only one with a blank `ProgName`: `Not allowed to delete a program link with an internal name.`

**Edit Program Link** (`F/FormProgramLinkEdit.cs`), the generic window:
- a property is saved at once on double-click (`F/FormProgramProperty.cs`): permission ManageHighSecurityProgProperties when `IsHighSecurity`. A description containing `Password`, or a value already encrypted, is stored `osd1$` and offers
  High Security. Logs, type ManageHighSecurityProgProperties, FKey the link: `Security level for <ProgName>'s <desc> was altered.`, `Value for <ProgName>'s <desc> was altered.` (only for high security);
- PDMP and Bamboo have a row for each clinic, made as a copy of the default when first edited (215); a URL that breaks the vendor URL policy is put back (`The address was not saved.`);
- Pearl's log level comes from a list;
- **Hide Button for Clinics** (`F/FormProgramLinkHideClinics.cs:53`): the user's clinics' `ClinicHideButton` rows all deleted and inserted again; signals Programs, ToolButsAndMounts;
- **Save** (449-504): `Dll file not found: <path>` (program's own disk); web links Overjet and IAP need a full https address (`BridgeLinkRows.GetPathSaveProblem`); a discontinued link is never enabled. Writes: path override,
  `program`, all `toolbutitem` of the link deleted, one inserted for each toolbar. No log but the menu's.

**Setup windows.** All end with signal Programs. "HS log" = type ManageHighSecurityProgProperties, FKey the link, `<ProgDesc>'s <desc>[ for Headquarters| for clinic <ClinicNum>] was altered.` for each high security value changed.

| Window | Saves, in order (after its own checks) | Logs and extras |
|---|---|---|
| X-Charge `F/FormXchargeSetup.cs:528` | `program` if changed; path override; `Sync`; other processors' online payments turned off for the clinics where this one is on | HS log; then `setSystemProgramLinkCredentials` |
| EdgeExpress `F/FormEdgeExpressSetup.cs:370` | `program` if changed; `Sync`; others' online payments off | HS log for AuthKey; credentials sent |
| PayConnect `F/FormPayConnectSetup.cs:464` | the same; version set to 2 for the user's clinics | HS log; credentials sent |
| PaySimple `F/FormPaySimpleSetup.cs:546` | the same; key encrypted for every clinic; online payments always 0 | HS log; credentials sent; clinics that matched Headquarters follow it |
| Global Payments V2 `F/FormGlobalPaymentsV2Setup.cs:388` | for each clinic: key, ID, account, options (clinic rows only when they differ); sandbox; `program` | `<ProgDesc>'s <key> was altered for <clinic>.`; Setup `<name> program link enabled.` / `disabled.`; credentials sent |
| CareCredit `F/FormCareCreditSetup.cs:630` | credentials to the API **first**; `program`; `Sync`; preferences `CareCreditBatchProcessDateTime`, `CareCreditBatchPullbackDateTime` | `<ProgDesc>'s credentials were sent to the OpenPMS API: <names>.`; `<ProgDesc>'s connection settings were altered. <changes>` |
| Transworld `F/FormTransworldSetup.cs:401` | passwords to the API first; `program`; `Sync` for the user's clinics (a clinic equal to Headquarters has its rows removed); preferences `TransworldServiceTimeDue`, `TransworldServiceSendFrequency`, `TransworldDateTimeLastUpdated`, `TransworldPaidInFullBillingType` | `<ProgDesc>'s SFTP password ... was sent to the OpenPMS API.`; HS log with the clinic's description |
| Podium `F/FormPodiumSetup.cs:289` | 7 properties, a location ID for each clinic, `program`; then the token to the API | none |
| eRx `F/FormErxSetup.cs:452` | `program`; `Sync`; blank old `clinicerx` keys; `providererx` for each provider changed (signal ProviderErxs) | none |
| eClinicalWorks `F/FormEClinicalWorks.cs:209` | `program`; up to 13 properties by `SetProperty` (every clinic); preferences `HL7FolderOut`, `HL7FolderIn` | also signal Prefs; the diagnostic button saves the server's name at once (312) |
| Mountainside `F/FormMountainside.cs:52` | `program`; `HL7FolderOut` | also signal Prefs |
| XDR `F/FormXDRSetup.cs:146` | buttons deleted and inserted; override; 2 properties; a location ID for each clinic; `program` | none |
| Benco `W/FrmBencoSetup.xaml.cs:55` | `program`; buttons deleted and inserted | none |
| QuickBooks Online `F/FormQuickBooksOnlineSetup.cs:565` | client settings and secret; `program`; three lists; preference `AccountingSoftware` when accepted. Connect and Disconnect save tokens at once | none |
| USPS `F/FormUspsAddressSetup.cs:126` | secret; 2 settings; `program` | `<ProgDesc>'s <secret> was altered.` |
| Clerri `F/FormClerriSetup.cs:155` | client keys; address; toolbar button (only while the link was off); `program` | `<ProgDesc>'s <key> was altered.` |
| PostcardMania `F/FormAdvertisingPostcardsSetup.cs:267` | an account for each clinic; 3 settings; agreement on file and by whom; `program` | `PostcardMania API secret changed for <account>.`; Setup lines for the agreement and on/off |
| Glidewell `F/FormGlidewellSetup.cs:96` | `program`; agreement on file and by whom | Setup `<ProgDesc> enabled.` / `disabled.`; `Glidewell lab cases: business associate agreement ...` |
| Gmail API, Microsoft 365 | client secret to the API (Gmail) first; client ID or settings; `program` | Microsoft 365: Setup `Microsoft 365 email setup saved. Enabled: <yes or no>.` |
| Data Paths `F/FormPath.cs:401` | 4 SFTP properties, then preferences of M-K | not a program link window |
| Bamboo certificate `B/WebBridges/PDMP/PdmpCertificate.cs:250-300` | certificate and its password, or a thumbprint | `<ProgName>[ (<clinic>)]: Client certificate set to ...` / `removed.` |

**Rows made at run time.** Opening Program Links runs `ProgramLinkSetupRegistry.EnsureAllPrograms` (`F/FormProgramLinks.cs:24`): built-in links of later packages and their properties are inserted if missing, disabled.
The same `Ensure...` methods run when their windows open; from **Edit E-mail Address** (`F/FormEmailAddressEdit.cs:62`) and from the **PDMP check in the Chart** (`B/WebBridges/PDMP/PDMP.cs:56`), so users without Setup write too. `IapLink` also turns off a link that holds an old desktop path (55).

**Other writers of `programproperty`**: `Clinics.Delete` (`DI/Clinics.cs:504`, the clinic's rows); Clinics' window closing (`F/FormClinics.cs:444-453`, PayConnect's and X-Charge's rows copied to clinics that have none,
`API Key` left out); merging billing types (`DI/Defs.cs:658`, TrojanExpressCollect `BillingType`) and image categories (695, XVWeb `ImageCategory`); three maintenance checks (`DI/DatabaseMaintenances.cs:9429,9467,9502`).

**Credentials in `programproperty`.** `osd1$` is AES-256 with an HMAC and a synthetic IV, under a key **derived from a constant in the public source** (`CodeBase/Crypto/SecretBox.cs`): it hides, it does not protect.
`MiscUtils` is AES with a constant key and a zero IV (`CodeBase/Utilities/MiscUtils.cs:363`).

| Link | Credential | In the practice database | In the API's key store (served) |
|---|---|---|---|
| Podium | API token | no | `ApiToken` |
| CareCredit | client ID and secret | no (the old token row is blanked on every save) | `ClientId`, `ClientSecret` |
| Transworld | SFTP password, per clinic | no longer read or written | `SftpPassword` |
| Gmail API | client secret | blanked by the API | yes, e-mail area (`SetOAuthClientSecret`) |
| PaySimple | user name; key, per clinic | plain; `osd1$` | `ApiUserName`, `ApiKey` (copy; decision 2026-12-12) |
| PayConnect | API key; Secret, per clinic | `osd1$`, plain text still read | `ApiKey`, `Secret` (copy) |
| EdgeExpress | XWeb ID, Terminal ID; Auth Key, per clinic | plain; `osd1$` | all three (copy) |
| X-Charge | user name; password; XWeb ID, Auth Key, Terminal ID | plain; `MiscUtils`; plain, but the Auth Key `osd1$`, high security (bug 12, fixed; an old plain one is read) | the last three (copy) |
| Global Payments V2 | App ID; App Key, per clinic | plain; `osd1$` | `AppId`, `AppKey` (copy) |
| eRx | DoseSpot subscription key and clinic keys; NewCrop password | `osd1$` | no |
| PDMP, Bamboo | passwords; Bamboo client key (the certificate) and its password | `osd1$` | no |
| QuickBooks Online | client secret, refresh token, realm ID | `osd1$`; the token rotates by compare and set | no |
| USPS, PostcardMania, Clerri | consumer secret; API secret; client key | `osd1$` | no |
| XVWeb, PreXion | password | `osd1$` | no |
| SFTP for the image folder | password | `osd1$` (`EncryptSftp`) | no |

**Credentials the API stores as they were typed, and who reads each** (checked in the code, 2026-12-22). A reader of the program takes both forms now, `osd1$` and plain text (`VendorDirect/ProgramLinks/ProgramLinkSecrets.cs`, tested), so the API
may encrypt them:

| Link | Credential | Read by |
|---|---|---|
| CallFire | `Key From CallFire` | Send a text message (`FormTxtMsgEdit`), either form |
| DemandForce | `Enter your DemandForce license key (required)` | the bridge (`Bridges/DemandForce.cs`), either form |
| DentalTek | `Enter your API Token` | placing a call (`Bridges/DentalTek.cs`), either form |
| Divvy | `API Key`, `Password` | postcards from the Recall List (`FormRecallList`), either form (the password already was) |
| Pearl | `Client Secret` | the Pearl client (`PearlApiClient`), either form; the log's scrubber reads both forms too |
| PayConnect | `Patient Portal Payments Token` | only `ProgramProperties.GetPayConnectPatPortalCreds`, which nothing calls; either form |
| Dropbox | `Dropbox API Token` | **nothing** |

Of the others asked about: DentalStudio's `UserPassword` is read, in either form (`Bridges/DentalStudio.cs`). **Nothing reads** PayConnect's `Password`, Trojan Express Collect's `Password` (a discontinued link), UAppoint's `Password`,
AvaTax's `Password` and EdgeExpress's `EdgeExpressXWebAuthKey`. That last row is the one a new database has; the program reads and writes another, `EdgeExpressAuthKey` (and `EdgeExpressTerminalID`, not `EdgeExpressXWebTerminalID`), which
its setup window adds. The old rows are always empty: they were made so, and no window ever wrote them.

## 4. Saves: one operation each

| Window and button | Writes today | Operation |
|---|---|---|
| Edit Auto Code, Save | auto code, items, conditions (3.4) | **saveAutoCode** |
| Procedure Code Tools, Auto Codes / Procedure Buttons | 3 tables / 5 tables | **resetAutoCodes**, then **resetProcButtons** |
| Edit Procedure Button, Save | button, items, visits | **saveProcButton** |
| Edit Prescription Template, Save | template, alerts | **saveRxDef** |
| Prescriptions, Combine | alerts, templates, logs | **mergeRxDefs**, widened to many |
| Edit Mount, Save | layout, slots, guides (type rule applied by the server) | **saveMountDef** |
| Capture settings, Save | rows, lock, log | **saveImagingDeviceSettings** |
| Edit Patient Field, Save | definition, pick items (with old names, so patients' values follow), patients' names | **savePatFieldDef** |
| Pick items, Merge | patients' values, two items | **mergePatFieldPickItems** |
| Edit Appointment Field, Save | definition, appointments' names | updateApptFieldDef |
| Edit HL7 Definition, Save; Copy; Duplicate | definition and its tree | **saveHL7Def** |
| Wiki, Save (also from a draft, with missing pages) | missing pages; draft deleted; history; page | **createWikiPage**, with `FromDraftNum`, `CreateMissingPages` |
| Wiki list, columns | names, widths, pick lists, hidden, order | **saveWikiListColumns** |
| Any program link's setup, Save | link, properties, buttons, override, others' online payments, credentials | **saveProgramLink**; preferences: section 8 |
| Edit Program Link, Hide Button for Clinics | `ClinicHideButton` rows | **setProgramLinkHiddenClinics** |
| eRx Setup, Save | link, properties, `clinicerx`, `providererx` | **saveProgramLink**, then **setProviderErxEnabled** for each provider changed |

**`saveProgramLink`** in detail: `ProgramNum` (0 = add one of the practice's own); `If-Match` over the link, its properties and buttons; the link's fields; `ToolBars` and `ButtonText` (all buttons replaced); `PathOverride`
(`ComputerName`, `Path`); `Properties` (`PropertyDesc`, `ClinicNum`, `Value`), changed or added; `RemoveClinicNums` (clinics that follow Headquarters again); `TurnOffOnlinePayments` (`ProgramNum`, `ClinicNum`);
`Secrets` (`PropertyDesc`, `ClinicNum`, `Value`), write-only. The server: checks Setup (SecurityAdmin for eClinicalWorks) and, for a high security property or a secret, ManageHighSecurityProgProperties;
seals a secret in the row in that link's form (`osd1$`; `MiscUtils` for X-Charge's password, until question 2) and, where the key store has a credential of that link, in the key store, in the same call;
writes the HS log lines; emits `program.updated`; signals Programs and ToolButsAndMounts. `GET` answers a masked value as null with `IsSet`.

## 5. Operations needed

Status: S = served, P = specified and not served, M = missing or not enough. "Setup" where no permission is given.
About 9 are served, 100 specified and not served (most of them plain rows and reads), and 54 missing.

### 5.1 Already served, used as they are

| Operation | Use |
|---|---|
| listSystemProgramLinks, getSystemProgramLink, setSystemProgramLinkCredentials, testSystemProgramLink (S) | credentials the API keeps |
| getClaimsOwner, setClaimsOwner (S) | `ClaimsLegacyProgram` |
| getSettingsCatalog, getSettingValues, updateSettingValues (S) | `MaintWorkWeekdays`, `RecallSwitchProphyPerio`, and each key that becomes a catalog entry |

### 5.2 Plain rows: list, get, create, update, delete

| Resource | Status | Change to the specification |
|---|---|---|
| procapptcolors, questiondefs, sigelementdefs, sigbutdefs, procbuttonquicks | P | `Description` of a quick button may be blank (spacer labels); `ButtonIndex` 0 to 39 |
| imageadjustpresets | P | add the four log lines |
| imagingdevices | P | delete also removes its capture settings |
| apptfielddefs | P | as is; refusals without patient names |
| wikipagehists, wikilisthists (list, get) | P | as is |
| rxalerts, autocodeitems, autocodeconds, procbuttonitems, mountitemdefs, mountitemdefguides, patfieldpickitems, hl7defmessages, hl7defsegments, hl7deffields, toolbutitems | P | read only: their writes go through the parent's save, or the checks cannot hold |
| userqueries, scheduledprocesses | **M** | 5.6 |

### 5.3 Saves and actions

| Operation | Status | Checks and answers beyond section 3 |
|---|---|---|
| saveAutoCode (`POST /autocodes/Save`; `AutoCodeNum` 0 = new; `Items` with `CodeNum`, `Conditions`) | M | all of 3.4's checks **before** writing; 409 for a code in another auto code |
| deleteAutoCode, resetAutoCodes | P, M | 409 with the buttons' names; reset: SecurityAdmin |
| saveProcButton (`Codes` with `Visit`, `AutoCodeNums`), deleteProcButton, resetProcButtons | M, P, M | the specification has no visits; reset: SecurityAdmin; it also replaces `definition` category 26 |
| saveRxDef (`Alerts`), deleteRxDef, mergeRxDefs | M, P, M | the specification merges two; the program any number (`RxDefNumsFrom`); one log line each |
| saveMountDef (`IsPhotoMount`, `Items` with `Guide`), deleteMountDef | M, M | the specification has only list and get for mount layouts |
| getImagingDeviceSettings, saveImagingDeviceSettings | M, M | table not in the specification |
| savePatFieldDef (`PickItems`), deletePatFieldDef, mergePatFieldPickItems | M, P, M | delete also removes pick items and links |
| saveHL7Def (whole tree; `IsInternal` with `InternalType`), deleteHL7Def, setHL7MsgNote | M, P, P (updateHL7Msg) | enabling refuses, never disables another; built-in: insert on enable, delete on disable; `SftpPassword` write-only |
| reorder for: procbuttons, mountdefs, imagingdevices, patfielddefs, apptfielddefs, questiondefs, sigelementdefs, sigbutdefs (8) | M | all keys of the list; 412 when the list changed |

### 5.4 Wiki

| Operation | Status | Note |
|---|---|---|
| createWikiPage, updateWikiPage (drafts), deleteWikiPage, renameWikiPage, restoreWikiPageHist | P | add `FromDraftNum`, `CreateMissingPages`, If-Match on the published page; rename must not send content; titles checked as in 3.12 (the specification's "allowed punctuation" is stricter than the program); links are numbers, so a rename changes no other page |
| restoreWikiPage, replaceWikiPageLink, rebuildWikiPageText, deleteWikiHistory | M | the last two: SecurityAdmin; Backup log lines |
| saveWikiMasterPage | M | WikiAdmin; `_Master` is refused as a title elsewhere |
| listWikiLists, getWikiList (columns, rows, ETag) | M | |
| createWikiList, renameWikiList, deleteWikiList, addWikiListColumn, deleteWikiListColumn, saveWikiListColumns | M | WikiListSetup; one history row for each change instead of each window (question 1) |
| saveWikiListItem, deleteWikiListItem | M | save: any signed-in user, as today; delete: WikiListSetup |
| revertWikiListHist | P | as specified (WikiListSetup), as the program now asks (bug 7) |

### 5.5 Program links and settings

| Operation | Status | Note |
|---|---|---|
| saveProgramLink, setProgramLinkHiddenClinics, deleteProgram | M, M, P | section 4. createProgram, updateProgram and updateProgramProperty stay for simple clients; delete also removes the link's properties |
| ensureProgramLinks | M | any signed-in user; `ProgNames` or none for all. The server holds the definitions (name, description, default path, buttons, properties and flags) and inserts what is missing, always disabled; it also runs at start |
| rotateProgramLinkSecret | M | `PropertyDesc`, `ValueOld`, `ValueNew`; compare and set; QuickBooks Online's refresh token only |
| setProviderErxEnabled | M | `NationalProviderID`, `IsEnabled`, `ErxType`; inserts a missing row; the specification has update only. Permission SecurityAdmin (the program's own comment, `B/WebBridges/Erx/NewCrop/NewCropConfig.cs:339`) |
| copyProgramPropertiesToClinics | M | the Clinics window, until clinics move |
| runProgramLinksMaintenanceCheck | M | 5 checks: the three of 3.15, `AutoCodesDeleteWithNoItems`, `ProcButtonItemsDeleteWithInvalidAutoCode`; and `MessageButtonDuplicateButtonIndex` (`DI/DatabaseMaintenances.cs:6314`) makes 6 |
| updateProgramSettings, updateUserProgramSetting | M, M | 3.14 |

### 5.6 Two tables the specification excludes

- **`scheduledprocess`**: excluded as "superseded", but its rows are where staff set the times of three API jobs. Until those times are fields of the jobs' own schedules, the API must take the rows:
  list, create, update, delete, permission Setup. `LastRanDateTime` read only.
- **`userquery`**: stays excluded. Saved queries end with the release that moves the program to the API (owner, 2026-12-27; [api-reads.md](api-reads.md#91-user-query-and-report-files-end)), so nothing reads or writes the rows any more and they need no operation.

### 5.7 Where the specification differs from the program (the program is right)

1. HL7: enabling refuses while another is enabled; it does not disable it. Disabling a built-in one deletes its row.
2. `mergeRxDefs`: any number of templates; its log words are the program's.
3. `renameWikiPage`: does not touch other pages; titles may hold any character but `#`, `"`, a line break, and `_` first.
4. `procbuttonquicks`: `Description` is not required.
5. `mountdefs` can be written.
6. `providererxs` rows are also created.
7. `revertWikiListHist` and locked pages are checked on the server in the specification, and only by windows (or not at all) in the program: keep the server's check.

## 6. Generic or by hand

Common to the generic rows: read `[]`, If-Match, events `created/updated/deleted`, no log unless given.

| Table | Write permission | Required | In-use check | Log | Signal | Order |
|---|---|---|---|---|---|---|
| `procapptcolor` | Setup | `CodeRange` | none | none | Views (not sent today, bug 15) | by `CodeRange` |
| `questiondef` | Setup | none | none | none | none | whole list |
| `sigelementdef` | Setup | `SigText` | none | none | SigMessages | in `SigElementType` |
| `sigbutdef` | Setup | `ButtonText` | none | none | SigMessages | `ButtonIndex` in `ComputerName` |
| `procbuttonquick` | Setup | none | none | none | none | `YPos`, `ItemOrder` given by the client |
| `imageadjustpreset` | ImageAdjustPresets | `Description` | none | four texts (3.2) | none | highest + 1 |
| `imagingdevice` | Setup | `Description` | none; hook: delete its settings | none | ToolButsAndMounts | whole list |
| `userquery` | no operation: saved queries end (5.6) | | | | | |
| `scheduledprocess` | Setup | action, frequency, time | hook: no duplicate | none | none | none |
| `apptfielddef` | Setup | `FieldName` | hook: `apptfield.FieldName`; rename; links | none | PatFields, Views | whole list |

By hand: auto codes, procedure buttons, prescription templates, mount layouts, capture settings, patient fields, HL7 definitions, program links with their properties and buttons, `providererx`, the wiki (both), `forksetting`.
The eight `reorder` lists share one generic operation; mount slots are ordered inside `saveMountDef`.

## 7. Program side

- **Where to route.** Plain rows: in the `DI/` class (`Insert`, `Update`, `Delete`). Saves of section 4: a new business method for each window's save, then the windows call it.
- **Windows that change:** `FormAutoCodeEdit` with `FormAutoItemEdit`, `FormMountDefEdit` with `FormMountItemDefEdit` and `FormMountDefGenerate`, `FormRxDefEdit`, `FormPatFieldDefEdit`, `FormHL7DefEdit` with its three children: keep
  the inner rows in memory, save once. They no longer insert a row before opening. `FormApptFieldDefs`: no more `Sync`. Every list in 3.3: renumber on display only.
- **Program link windows (20, and the generic one):** each builds one `ProgramLinkSave` object; `ProgramProperties.Sync`, `SetProperty`, `VendorCredentials.WriteSecret` and `WriteSetting` become its builders.
  `BillingChargesL.SendCredentialChanges` goes away: the same call stores both copies.
- **Caches:** events for `program`, `programproperty`, `toolbutitem`, `autocode...`, `procbutton...`, `hl7def...`, `patfield...`, `apptfielddef`, `sig...`, `mountdef`, `imagingdevice`, `wikilistheaderwidth`, `userquery`, `forksetting`
  refresh the groups of `B/Cache/Cache.cs`; until then the API sends the signals of 3.1. `forksetting` is in the **Prefs** group.
- **Writes at start-up, on a timer or while reading:** `ensureProgramLinks` (Program Links, setup windows, Edit E-mail Address, the Chart's PDMP check), NewCrop's provider row, renumbering of lists, the QuickBooks Online token rotation,
  the predetermination catch-up's lease, the HL7 service (all of it), open wiki edits saved at shutdown.
- **Raw SQL outside the classes:** `DI/Clinics.cs:504`, `DI/Defs.cs:658,695`, `DI/AllergyDefs.cs:294`, `DI/DiseaseDefs.cs:542`, `DI/DatabaseMaintenances.cs` (1420, 6338, 8199, 9452, 9489, 10006),
  `tools/DevDbTool/DevDatabase.cs:145` (makes the new database with the two resets: keep the program's lists there until `db/init/new-database.sql` is the only source).
- **When the API is away:** setup windows open to read and refuse to save. Capture sessions only read settings. Wiki: text kept in the window; the save at shutdown must keep a local copy when the API does not answer.
- **Dictation, camera and tooth chart** read `forksetting` from the cache on hot paths: unchanged.

### 7.1 As built, and what stays direct

- **Editors.** `Api/SetupLists/` has one class for each record saved whole (`AutoCodeEdit`, `ProcButtonEdit`, `RxDefEdit`, `MountDefEdit`, `PatFieldDefEdit`, `HL7DefEdit`). Not routed, it writes each inner row at once, as before; routed, it keeps
  them in memory and saves once. `ProgramLinkSave` collects what a setup window's existing writers write (`Programs`, `ProgramProperties`, `ToolButItems`, `VendorCredentials`) into one `saveProgramLink`; a writer outside a window is a save of its own.
- **A writer this inventory missed, twice:** the capture window's *Always rotate this slot* changes one `mountitemdef`, and *Add standard templates* inserts whole layouts (`ImagingCapture/Templates/StandardTemplateInstaller.cs`). Both are saves of the layout.
- **Not routed:** the wiki; the HL7 Windows service, which
  has no session of the API and does not run once the area is on ([HL7-GUARD](../port-notes/HL7-GUARD.md)); the old `clinicerx` keys eRx Setup blanks (another area); merges of definitions, allergies and problems that touch `programproperty` or `rxalert` (their areas).
- **The super family grid's columns** (`displayfield`) are renamed with a patient field by `savePatFieldDef`; the program's second write finds nothing left to do, and is to go ([parity](../port-notes/MA-ROUTE-1.md#parity)).
- **Part of a clinic's settings cannot be taken away:** `RemoveClinicNums` removes all of a clinic's rows of the link. No window asks for less; a writer that would is refused as a mistake.
- **Setup lines of the log** (a link turned on or off, an agreement on file, a certificate, CareCredit's and Transworld's connection settings) are written by the API, and by the program too, which is to stop
  ([parity](../port-notes/MA-ROUTE-1.md#parity)).
- **Merging two pick items** works on the stored items, at once; while one of them is new or renamed, the window asks to save first.

## 8. Ties to other areas

| Save | Also writes | Until that area moves |
|---|---|---|
| saveProgramLink from CareCredit, Transworld, eClinicalWorks, Mountainside, QuickBooks Online | `preference` | in the same call since the service `842ec40dd` (`Preferences`, feature `LinkPreferences`); without the feature the API call first, then the preferences |
| eRx Setup | `clinicerx` (blank old keys) | after the call |
| Clinics closing; `Clinics.Delete` | `programproperty` | `copyProgramPropertiesToClinics`; the delete stays in the clinic save (M-K), which must tell the API |
| Billing type and image category merges | `programproperty` | the definitions' track (A1) does both when it moves; until then it calls `updateProgramProperty` |
| Allergy and problem merges | `rxalert` | clinical track |
| resetProcButtons; button visits in the Chart | `definition` | the API writes them from the start; A1 must not list category 26's reset as its own |
| Patient and appointment field renames, pick item renames and merges | `patfield`, `apptfield` | the API writes them in the save; the patients' and appointments' tracks keep the rest |
| Field deletes | `fielddeflink` | the API deletes them (A1's table) |
| Wiki rename and archive | `userodpref` (WikiHomePage) | the API writes them and sends signal UserOdPrefs |
| Procedure Code Tools | `procedurecode`, `definition`, `codegroup` | order kept: codes, code groups, auto codes, buttons, quick add, T codes |
| `documentadjust`, `hl7msg`, `hl7procattach` | their tracks | direct |
| CareCredit's pullback in the API | `programproperty` (already the API's) | two writers today; ends with this area |

## 9. Bugs found

Each entry ends with **Fixed** (in the program, and the API does the same), **Fixed in the API** (minor, and only in saving code the API's operation replaces: the program is not changed, and the API must
do what the entry says) or **Not a bug** (owner, 2026-12-22: "avoid fixing bugs twice, but they do need to be fixed in the end"). Port note: [BUGS-SETUP.md](../port-notes/BUGS-SETUP.md).

1. `F/FormProgramProperty.cs:55-61`: for a high security property whose name does not contain `Password`, the hidden High Security box is unticked, so **saving clears `IsHighSecurity`** (and a masked value shows as stored, and is saved
   as plain text). From then on no permission is asked for it.
   **Fixed.** The flag is kept whether the box is shown or not. A property whose stored value is encrypted (`osd1$`) is shown decrypted and stored encrypted whatever its name
   (`ProgramProperties.IsStoredEncrypted`), and its High Security box is shown. A value that cannot be encrypted is not saved.
2. `F/FormPatFieldDefEdit.cs:73-84`: the CareCredit check is inverted: it refuses when **another** field of the type exists and lets the last one be deleted, against its message and comment.
   **Fixed.** Refused only for the last one shown of its type (`PatFieldDefs.IsLastOfCareCreditType`).
3. `F/FormPatFieldDefEdit.cs:141-148`: after a rename, super family grid columns are changed in memory and signalled but never written; they keep the old name.
   **Fixed**, once with 14 of part 1: `DisplayFields.RenamePatField`.
4. `F/FormPatFieldDefEdit.cs:118`: a **new** field with a name already in use, or blank, is not refused. Also, cancelling a new pick list field, or deleting one, leaves its `patfieldpickitem` rows (nothing calls `DeleteForPatFieldDef`).
   The name: **Fixed**, for a new field and a changed name (`PatFieldDefs.GetNameProblem`): "Please enter a field name."; "Field name currently being used.", now without case, as patients'
   values are found by name without case. The rows left behind: **Fixed in the API**: `deletePatFieldDef` deletes the `patfieldpickitem` rows of its `PatFieldDefNum`, and since the pick list is
   saved with the field (question 1), a cancelled new field writes none.
5. `F/FormApptFieldDefs.cs:137` with `DI/ApptFieldDefs.cs:134`: closing the window saves its whole list as it was when opened: another computer's new field is deleted, without an in-use check, and its changes undone.
   **Fixed.** The window writes only `ItemOrder`, of the rows it shows and where it differs (`ApptFieldDefs.UpdateItemOrders`); `ApptFieldDefs.Sync` is gone. A field added meanwhile stays, in the order
   it was given.
6. `F/FormProgramLinkEdit.cs:479-488`: a **new** link's path override is saved before the link, with `ProgramNum` 0, so it is lost. `DI/Programs.cs:167`: deleting a link leaves its properties.
   The override: **Fixed**, it is saved after the link. The properties: **Fixed in the API**: `deleteProgramLink` deletes the `programproperty` rows of its `ProgramNum` with its buttons.
7. `F/FormWikiListEdit.cs:264` and `F/FormWikiListHistory.cs:135`: renaming a list and reverting it (which drops and rebuilds the table) ask for no permission; every other structural change needs WikiListSetup.
   **Fixed.** Both ask WikiListSetup.
8. `DI/WikiPages.cs:197`: saving a page under an archived page's title keeps the archive's time, so the page shows an old date and the "modified since" warning misses it.
   `WikiPages.Rename` (407) and `F/FormWiki.cs:118` write back the content the window loaded earlier: a colleague's later edit is replaced (rename keeps it in the history; the second does not).
   `F/FormWikiEdit.cs:383`: pages created for missing links get a link back to `[[0]]` from a new page, or to a draft that is then deleted.
   **Fixed.** The archived page's row gets the server's time. Rename reads the page again and keeps its present content. A page made from a broken link: `WikiPages.UpdateBrokenLink` reads the linking
   page again and changes that one link; when the page's links are not those shown any more, it changes nothing. Pages made for missing links get their link back after the page is saved, with its own number,
   and a title linked twice is made once.
9. `DI/WikiListHists.cs:77`: a list's history holds no pick lists and no hidden marks, so a revert loses them. `DI/WikiLists.cs:304-313`: the check of a rename compares object references, so row contents are never compared.
   `DI/WikiLists.cs:54`: `_` in a list's name is a wildcard: with `a_b` and `axb` both present, `a_b` counts as missing.
   **Fixed.** `ListContent`'s schema carries each column's pick list and hidden mark, as attributes `msprop:PickList` and `msprop:IsHidden` ("1" or "0") of the column's element (.NET's extended properties),
   for every column, also when it is empty and "0", so that a revert to a time without pick lists clears them; `ListHeaders` is as before. A revert restores them; a revision without them keeps those the column of that name has now. A rename compares every value by key
   (`WikiLists.HasSameRows`), and drops the new table when they differ. `_` is escaped.
10. Default lists: `DI/AutoCodes.cs:2375` adds 33112 where the check is for 33132 (RCTDifficult, Molar); `DI/ProcButtons.cs:1444-1451` gives "Post-op Check (other dentist)" 79601 where the check is for 79602;
    `DI/ProcButtonQuicks.cs:201` checks `D21615` for D2161.
    **Fixed** in the lists: 33132; 79602; D2161. An existing office's rows are not changed; a reset gives the right ones.
11. `DI/ProcButtons.cs:808`: Canada's Amalgam button looks for auto code `Amalgam- Non Bonded`; the list names it `Amalgam Non-Bonded`, so the button is never made.
    **Fixed.** The button looks for `Amalgam Non-Bonded`.
12. `F/FormXchargeSetup.cs:498`: X-Charge's Auth Key is stored as plain text, though `DI/ProgramProperties.cs:553` says the setup window stores it `osd1$`.
    **Fixed.** Save stores the key of every clinic `osd1$` and sets `IsMasked` and `IsHighSecurity`; a plain one is read and compared with Headquarters, and encrypted at the next save. The box shows dots.
    Changing it needs ManageHighSecurityProgProperties, also while the row is not marked yet ([RULES-B](../port-notes/RULES-B.md), B3). Encrypting it is not logged as
    a change of the key. One that cannot be decrypted is left as it is until another is typed for that clinic.
13. `F/FormXDRSetup.cs:42-51`: for a user restricted to clinics, Headquarters is still first in the list but the selection is not moved past it, so the window opens on, and saves, the clinic before theirs (or Headquarters).
    `98`: with no toolbar button left, the window cannot open (index out of range).
    **Fixed.** The window opens on the clinic in use, for every user, and without a toolbar button. A restricted user's list has no Headquarters
    ([RULES-B](../port-notes/RULES-B.md), B4), and Save writes only the location IDs changed in the window; a clinic without one shows the value of Headquarters.
14. `F/FormHL7DefMessageEdit.cs:132`: a new message saved without a segment crashes (no list); `F/FormHL7DefSegmentEdit.cs:126`: the same for a new MSH segment at order 0 without fields.
    **Fixed.** A message without segments: "The first segment in any message must be the MSH - Message Header segment."; a new MSH segment without fields is saved. Delete in either window before
    anything was saved just closes it (it crashed too).
15. `F/FormProcApptColors.cs`: no signal after a change, and Appointment Views, which opens it (`F/FormApptViews.cs:199-218`), signals Views only when a view changed: other computers keep the old colours.
    **Fixed in the API**: every write of `procapptcolor` sends Views (6), whether or not a view changed.
16. Wiki lists: only the column edit signals Wiki. After a column is added on one computer, opening the list on another fails: `GenerateFromName` reads the headers from the stale cache (`DI/WikiListHeaderWidths.cs:101` gives null).
    The failure: **Fixed**: the list, its history and its columns window read the headers from the database. The signal: **Fixed in the API**: every change of a list's columns, name or existence (add, delete, move,
    edit, rename, revert, create, delete list) sends Wiki (55).
17. `DI/ForkSettings.cs` (`GetLogText`) with a prefix that already ends in a colon (`Clearinghouses, claims: `, `Update Setup: `): the log shows two colons.
    **Fixed in the API**: the log text is `<prefix>: <changes>`, a colon and spaces at the end of the caller's prefix dropped first.
18. **A new wiki page whose title another computer has used meanwhile is lost at Save**, though the user answers that it may overwrite: `InsertAndArchive` updated row 0. **Fixed**: the page of that title is
    updated, its old text in the history.
19. **A refused appointment field name stays in the list**: the next rename then looks for appointments' values under a name that was never saved, and they keep the old one; a name that differs from another's only
    in case ends in an unhandled error; a blank name is accepted. **Fixed**: the row changes only when the save went through, the refusal is shown, and a blank name is refused ("Please enter a field name.").
20. **The same in Edit Patient Field**: after "List cannot be blank." and Cancel, the typed name stays in the list, and Up or Down writes it without renaming the patients' values. **Fixed.**
21. **A revert to a revision that cannot be read drops the list first.** **Fixed**: the revision is read before anything changes.
22. `PatFieldPickItems.GetPatFieldPickItemForApi` and `DeleteForPatFieldDef` went on to the database after the Middle Tier call (no `return`). **Fixed.**
23. `F/FormHL7MsgEdit.cs:40`: the message window edits the note alone and wrote the whole row: a message the HL7 service sent while the window was open went back to pending, and was sent again.
    **Fixed**: the note alone (`HL7Msgs.UpdateNote`), directly and through `setHL7MsgNote`.
24. **The other computers are told of a change only when the list window closes** (`SetupListsL.SetInvalid` and `DataValid.SetInvalid` in the windows' `FormClosing`, some forty of them): until then, or for good when the
    program ends first, they work with the old list. **Fixed in the API**, which signals each save. The direct path stays as it is until the area is switched on: every one of those windows would change.
25. **Showing a list wrote rows, whoever looked**: mounts, procedure buttons, patient and appointment fields, certifications and the Chart's views saved their places again when they had a hole or one place twice, and the
    Chart's NewCrop check stored a disabled `providererx` row. **Fixed**: showing writes nothing; a move numbers the whole list (`ListOrder`), a new row goes last, and eRx Setup, which lists every provider itself, stores
    the row it enables. The same was so in lists of other areas, and is **fixed** there in the same way: appointment views, insurance filing codes (through the API too), orthodontic hardware and prescriptions
    and problems ([api-chart-clinical.md](api-chart-clinical.md), 51), supplies; and closing Definitions wrote, and logged, each one whose category had a hole.
26. **Up and Down with one place twice, or a gap**: `DI/QuestionDefs.cs` and `DI/SigElementDefs.cs` (`MoveUp`, `MoveDown`) and `DI/ImagingDevices.cs` (`Move`) raise one place and lower the other. Of three rows on one place,
    the last one moved up becomes the first; with a gap a row lands on the place of another. **Fixed in the API**: `reorderQuestionDefs`, `reorderSigElementDefs` and `reorderImagingDevices` count every place from 0, in the
    order shown (3.3).
27. **`MessageButtonDuplicateButtonIndex`** groups by the computer's name as it is stored: a button with NULL and one with a blank name are both for all computers, and stay on one place. **Fixed in the API**: they count together.
28. **A new appointment field through the API** (`F/FormApptFieldDefs.cs`, Add): it took the number of fields as its place. When the window writes to the database it numbers the fields again; through the API it does not, so after a
    deletion the new field had the place of another. **Fixed**: the highest place + 1, hidden fields too.
29. **A procedure button took the number of buttons as its place** (`ProcButtonEdit.Save`): a new one of all buttons, one moved to another category of those there, so after a deletion it had the place of another. **Fixed**: the
    highest place + 1, of all buttons or of those of the category.

All but the parts marked **Fixed in the API** (4's and 6's leftover rows, 15, 16's signal, 17, 24, 26, 27) are in the program; the API reproduces the program as it is now and adds those.

## 10. Questions for the owner

**The wiki is not moved as it is** (owner, 2026-12-22: "Completely revamp wiki actually"): what this document says of wiki pages and wiki lists describes today's wiki; it stays direct until the new one is
designed and built ([decision](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)).

**Answered (owner, 2026-12-22): as recommended**, all of them that were still open ([decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)).

1. **Cancel undoes everything?** In Edit Auto Code, Mount, Prescription Template, Patient Field (pick list) and HL7 Definition, inner rows are saved as you work, so Cancel keeps them. With one save, Cancel discards all
   changes since the window opened. *Recommended: yes*, and in the wiki list window (whose changes stay immediate) one history version for each change.
2. **Credentials that only the program uses** (eRx, PDMP and Bamboo, QuickBooks Online, USPS, PostcardMania, Clerri, XVWeb, PreXion, image folder SFTP, X-Charge's password) are hidden with a key in the public source. *Recommended:* the
   API keeps them in its key store from this move on, and gives a value only to a signed-in program that needs it for that vendor, over the certificate, never logged; the rows are blanked once every workstation reads them so.
   Until then the API writes the same `osd1$` rows.
3. **Scheduled Processes has no permission check.** Any user can change or delete the times of Recall Sync, the insurance check and statements. *Recommended: Setup.* **Built** in the program ([RULES-B](../port-notes/RULES-B.md), B1).
4. **HL7 Windows service.** It connects to the database, sends and receives messages, and creates patients and appointments from them. *Recommended:* it stays direct until patients, appointments and procedures have moved,
   then becomes a job of the API (periodic work runs in the API), designed on its own.
5. **Headquarters in XDR setup.** A user restricted to clinics can still choose Headquarters in the list and change its location ID, and with it that of every clinic that has the same. The other program link windows leave Headquarters
   out for such a user. *Recommended:* leave it out here too. **Built** in the program ([RULES-B](../port-notes/RULES-B.md), B4).
6. **X-Charge's Auth Key** is stored encrypted and masked now, but not as high security, so whoever may open X-Charge setup can change it; EdgeExpress's asks ManageHighSecurityProgProperties. *Recommended:* the same.
   **Built** in the program ([RULES-B](../port-notes/RULES-B.md), B3).

Decided here: the default lists are data files in the service behind two resets; wiki lists stay real tables, with the API as the only one that alters them; `forksetting` stays one table with one API writer and a registry of keys;
an enabled HL7 definition is never switched off by enabling another; menu lines such as `Auto Codes` stay the program's.

## 11. Tests to keep or add

- **Keep:** `tests/VendorDirectTests` (properties, secrets, compare and set, every link's settings), `tests/VBRIDGE1Tests`, `VBRIDGE2Tests`, `tests/VPEARL2Tests`, `tests/OpenPmsApiTests/ProgramLinksTests.cs`,
  `tests/EhrTests/Hl7SendingApplicationTests.cs`, the capture settings' and `ForkSettings` tests, `tests/UiRefreshTests/DentalIconTests.cs` (the reset's pictures).
- **Add, program:** for each save of section 4, one call with the whole object and none of the old writes; no write while a list window only opens; the stale-list case of bug 5; `F0-1`'s list without these tables.
- **Add, service:** each refusal of section 3 in its words; the auto code checks as a table (each category pair, item counts 2 to 50); **the two resets compared row by row with the program's on a scratch database**, both code systems, with
  all codes present and with none; the settings registry: every key, its permission and its log text; `osd1$` values read by the program; wiki list names (injection attempts, reserved words, `_`), a revert of a version the program wrote,
  and one the service wrote read by the program; capture settings: the lock, the signature, and a session accepting the rows and the log line.
