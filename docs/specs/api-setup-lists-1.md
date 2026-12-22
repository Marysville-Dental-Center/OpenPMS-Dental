# Setup lists, part 1, onto the OpenPMS API (API-MIGRATE, track M-A, part A1)

Status (2026-12-22): inventory and design from the code, nothing built. The bugs of section 9 are fixed, in the program or, where the entry says so, in the API that replaces its saving code (owner, 2026-12-22), and the API builds the fixed behaviour. The questions of section 10 are answered (owner, 2026-12-22): as recommended.

Inventory and design, from the program's code of 2026-12-22 (`bb3c95a45`). The service reproduces the program's behaviour from this file. Nothing here is built.

Paths are repo-relative. Short forms: **BI/** = `OpenPmsDentalBusiness/Data Interface/`, **F/** = `OpenPmsDental/Forms/`, **W/** = `WpfControlsOD/Frms/` (its files end in `.xaml.cs`), **MM/** =
`OpenPmsDental/Main Modules/`. Messages in quotes are exact. "Signal" is `InvalidType` (name and number); "log" is the security log (permission type: text).

## 1. Summary

- 39 tables: 37 kept, 1 whose writer has no caller (`dispsupply`), 1 written only by other areas' saves (`deflink`). About 125 reachable writer methods, raw SQL included.
- The specification has 179 operations for 38 of them (`autonoteproccode` has none). The service serves 2: `listDefinitions` and `getDefinition`.
- **Most tables are plain rows** and fit one generic layer (section 6). Only definitions, chart views, quick paste, auto note import and Setup > Computers write a log line with
  the write itself.
- **Hard 1: definitions.** One table, 58 categories, each with its own value, hide and delete rule; 20 source files insert or change them, most outside this area.
- **Hard 2: saves of several tables** that must become one call: automation with its conditions, chart view with its columns, quick paste (two lists), a dashboard group, letter
  merge with its fields.
- **Hard 3: writes with no user action:** the workstation's row and heartbeat (before sign-in today), workstation settings, untranslated phrases, chart view order, eForm
  translation repair.
- **The specification asks for permissions the program does not** (5.3). One, `RequiredFields`, is an audit-only type nobody can be granted: as specified, no one could edit
  that list.
- Build order: plain rows (contact, site, equipment, then the rest), replace-the-list (quick paste, field links), definitions, the composite saves, computers last.

## 2. Tables

| Table | State | Note |
|---|---|---|
| `definition` | kept | the shared list table; section 3.1 |
| `deflink` | **other areas' saves** | written only by Clinics (M-K), Recall Type (already routed), Edit Patient and Clone (M-C), Operatories (M-D); one shared operation here |
| `site`, `zipcode`, `stateabbr`, `county`, `contact` | kept | rows |
| `letter`, `lettermerge`, `lettermergefield` | kept | `lettermergefield` is the child list of a letter merge |
| `displayfield`, `chartview` | kept | lists saved whole; the ortho chart's fields are saved with `orthocharttablink` (M-G) |
| `displayreport` | kept | a fixed set of rows; only name, order, hidden and submenu change |
| `automation`, `automationcondition` | kept | one save |
| `autonote`, `autonotecontrol`, `autonoteproccode` | kept | `autonoteproccode` is a fork table, **missing in the specification** |
| `quickpastecat`, `quickpastenote` | kept | one save of two lists |
| `dictcustom` | kept | |
| `dashboardlayout`, `dashboardcell` | kept | the Graphic Reports window, not the patient dashboards |
| `cert`, `certemployee` | kept | |
| `equipment` | kept | |
| `dispsupply` | **dead writer** | `DispSupplies.Insert` (BI/DispSupplies.cs:23) has no caller but a test (`tests/InventoryTests/LedgerTests.cs:137`); F/FormDispensary.cs:75 only reads. A provider merge changes `ProvNum` |
| `computer`, `printer`, `computerpref` | kept | per workstation; `computer` and `printer` share one signal |
| `pharmacy`, `pharmclinic` | kept | `pharmclinic` is the child list of a pharmacy, also added to by a prescription (M-G) |
| `requiredfield`, `requiredfieldcondition` | kept | |
| `fielddeflink` | kept | list saved whole; also cleared by the field definitions' delete (part A2) |
| `insplanpreference` | kept | keyed by plan; opened from Procedure Code Edit |
| `language`, `languageforeign`, `languagepat` | kept | `languagepat` rows of eForm fields are written by the eForm editors (M-H) |

Not counted as writers: schema steps and seeds (`ConvertDatabases*`, `Misc/ForkMigrations/*`, which also reorder `displayreport`), `db/init/new-database.sql`, test tools.

**Unreachable writer methods** (no caller in the program; leave them, never give them an operation): `DefLinks.SetFKeyForDef`, `UpdateDefWithFKey`, `InsertDefLinksForFKeys`,
`Sync`, `DeleteAllForDef` (both); `InsPlanPreferences.Insert`, `Update`, `Delete`; `PharmClinics.Update`, `Delete`; `QuickPasteCats.Update`, `Delete`; `QuickPasteNotes.Insert`,
`Update`, `Delete`; `LanguagePats.Update`; `RequiredFields.Update`; `RequiredFieldConditions.Update`, `Delete`; the window `FormAutoNoteControls` (never opened: prompts are
edited from Auto Note Edit).

## 3. Writers

### 3.0 What every writer shares

- `Crud.Insert` and `Crud.Update(row)` write every column. `Crud.Update(new,old)` writes only changed columns and says whether any changed.
- `Crud.Sync(listNew,listOld)` compares by primary key: all inserts, then updates (changed columns only), then deletes; true when anything changed. "Old" is normally the list
  the window loaded, so a row another computer added meanwhile is untouched.
- Strings: null is stored as `""`. `StringScrub` (DataConnectionBase/SOut.cs:310) removes emoji and symbol characters. `definition.ItemName` alone here is a `CleanText` column:
  CR, LF and CRLF become CRLF, a run of 100 or more white-space characters becomes one space, NUL is removed (SOut.cs:245).
- Keys: `AUTO_INCREMENT`, or a random key when the preference `RandomPrimaryKeys` is on (`ReplicationServers.GetKey`).
- Colours are ARGB integers; "no colour" is 0.
- Most signals are sent when the **list window closes**, once, if anything was saved. The API sends the signal with each write: other computers see the change sooner. That is
  the only visible difference.
- **Lines written when a setup window closes** (Setup: "Sites", "Counties", "Automation", "Computers", "Display Fields", "Required Fields", "Translations"; PrinterSetup:
  "Printers"; DefEdit: "Definitions"; AutoNoteQuickNoteEdit: "Auto Notes Setup"; Setup: "StateAbbrs" at Add and Edit) only say that a window was opened, changed or not. They
  **stay the program's**; the API does not write them.

### 3.1 Definitions

#### 3.1.1 The categories

Setup > Definitions (F/FormDefinitions.cs) lists every category except those marked not used (5 to 9, 14, 15, 19), 45 (job priorities, `HqOnly`), and 42, 51, 53 (their features
were removed; the rows stay). The rules come from `DefL.GetOptionsForDefCats` (OpenPmsDental/Logic/DefL.cs:16-292). A category without a case has the defaults: add, rename,
hide and reorder allowed; no value, colour or delete.

"Fixed" = the rows are the program's own: only the colour changes; no add, rename, hide or reorder. In MiscColors `ItemOrder` is the row's identity (`DefCatMiscColors`).

| No. | Category | Fixed | Hide | Delete button | Colour | `ItemValue` and its rule |
|---|---|---|---|---|---|---|
| 0 | AccountColors | yes | no | | yes | |
| 1 | AdjTypes | | yes | | | `+`, `-` or `dp`; **cannot change after creation**; `Supp` = default percent |
| 2 | ApptConfirmed | | yes | | yes | abbreviation, any text |
| 3 | ApptProcsQuickAdd | | yes | | | procedure codes with commas, each may have one `#tooth` |
| 4 | BillingTypes | | yes | | | blank, `E`, `C` or `CE` (any case; stored as typed) |
| 10 | PaymentTypes | | yes | | | any text (`N` = not selected for deposit) |
| 11 | ProcCodeCats | | yes | | | |
| 12 | ProgNoteColors | yes | no | | yes | |
| 13 | RecallUnschedStatus | | yes | | | at most 7 characters |
| 16 | Diagnosis | | yes | | | any text |
| 17 | AppointmentColors | yes | no | | yes | |
| 18 | ImageCats | | yes | | | letters, its own window (3.1.4) |
| 20 | TxPriorities | | yes | | yes | the window writes `ItemOrder` into it, as text |
| 21 | MiscColors | yes | no | | yes, or none | kept as it is |
| 22 | ChartGraphicColors | yes | no | | yes | |
| 23 | ContactCategories | | yes | | | |
| 24 | LetterMergeCats | | yes | | | |
| 25 | BlockoutTypes | | yes | | yes | blank, `DC`, `NS` or `DC,NS`; its own window |
| 26 | ProcButtonCats | | yes | | | |
| 27 | CommLogTypes | | yes | | yes, or none | blank or one of the usage codes (3.1.3) |
| 28 | SupplyCats | | no | **yes** | | |
| 29 | PaySplitUnearnedType | | yes | | | blank or `X` (any case) |
| 30 | Prognosis | | yes | | | |
| 31 | ClaimCustomTracking | | yes | **yes** | | whole number, 0 or more (days suppressed) |
| 32 | InsurancePaymentType | | yes | **yes** | | blank or `N`; a new one starts as `N` |
| 33 | TaskPriorities | | yes | | yes | any text (`D` default, `R` reminder) |
| 34 | FeeColors | yes | no | | yes | |
| 35 | ProviderSpecialties | | yes, refused in use | | | |
| 36 | ClaimPaymentTracking | | yes | | | |
| 37 | AccountQuickCharge | | yes | **yes** | | procedure codes with commas, no tooth |
| 38 | InsuranceVerificationStatus | | yes | | | |
| 39 | Regions | | no | | | |
| 40 | ClaimPaymentGroups | | yes | | | |
| 41 | AutoNoteCats | | no | **yes** | | the parent category's `DefNum` as text, or blank |
| 43 | ClaimErrorCode | | no | **yes** | | description, any text |
| 44 | ClinicSpecialty | | yes | | | |
| 46 | CarrierGroupNames | | yes | | | |
| 47 | PayPlanCategories | | yes | | | |
| 48 | AutoDeposit | | yes | yes | | account number, any text |
| 49 | InsuranceFilingCodeGroup | | yes | | | |
| 50 | TimeCardAdjTypes | | yes | | | |
| 52 | CertificationCategories | | yes | | | |
| 54 | TaskCategories | | yes | yes | yes, or none | |
| 55 | OperatoryTypes | | yes | yes | | |
| 56 | EmployeeTitles | | yes | **yes** | | |
| 57 | CommLogReferralTypes | | yes | | yes, or none | |

#### 3.1.2 Which categories may be deleted, and what is checked

`Defs.Delete(def)` (BI/Defs.cs:316-380), called only by the Delete button of F/FormDefEdit.cs:149-180. **Any count other than zero refuses with "Def is in use.  Not allowed to
delete."** (two spaces).

| Category | Counted in `Defs.Delete` | Checked first by the window |
|---|---|---|
| 31 ClaimCustomTracking | `securitylog.DefNum`; `claim.CustomTracking` | not the last one |
| 43 ClaimErrorCode | `claimtracking.TrackingErrorDefNum` | |
| 32 InsurancePaymentType | `claimpayment.PayType` | not the last one |
| 28 SupplyCats | `supply.Category` | not the last one |
| 37 AccountQuickCharge | nothing (nothing refers to it) | |
| 41 AutoNoteCats | `autonote.Category`, **after** the clean-up below | asks when an auto note is in it |
| 56 EmployeeTitles | `employee.Title` | |
| 48 AutoDeposit | `deposit.DepositAccountNum` | |
| 54 TaskCategories | `task.Category` | |
| 55 OperatoryTypes | `operatory.OperatoryType` | |
| 42, 51 Web Sched types | more than one of the category must exist, else "NOT Allowed to delete the last def of this type." | not listed in the window: unreachable |
| 53 EClipboardImageCapture | `eclipboardimagecapturedef.DefNum`; `eclipboardimagecapture.DefNum` | not listed in the window: unreachable |
| **every other** | refused: "NOT Allowed to delete this type of def." | no Delete button |

- The last one of 28, 31 or 32, hidden ones counted: "Cannot delete the last definition from this category."
- AutoNoteCats with an auto note in it asks "Deleting this Auto Note Category will uncategorize some auto notes.  Delete anyway?" (Yes/No).
- AutoNoteCats writes before it deletes: `UPDATE autonote SET Category=0 WHERE Category=n`; then every definition of category 41 whose `ItemValue` is the deleted key gets
  `ItemValue=""`, each with the log line DefEdit: "Definition edited: {ItemName} with category: Auto Note Categories".
- Then `DELETE FROM definition WHERE DefNum=n`, then `UPDATE definition SET ItemOrder=ItemOrder-1 WHERE Category=c AND ItemOrder>{its order}`.
- **No log line for the deletion itself** (bug 2: the API writes it). Signals: Defs 14 when the window closes; AutoNotes 42 at once when auto notes were uncategorized.
- `deflink` rows of the deleted definition are not removed (none of the deletable categories uses them).

#### 3.1.3 Adding, editing, hiding, ordering

**Add** (`DefL.AddDef`, DefL.cs:459): `ItemOrder` = the category's highest + 1, or 0 when it is empty. **Save** (F/FormDefEdit.cs:182-354) checks and writes in this order:

1. An existing row with Hidden ticked: the hide rules below.
2. Name empty: "Name required."
3. The category's value rule:

| Category | Refused with |
|---|---|
| AccountQuickCharge, ApptProcsQuickAdd | the texts of `ProcedureCodes.ValidateProcedureCodeEntry` (BI/ProcedureCodes.cs:626), below |
| AdjTypes | "Valid values are +, -, or dp."; the percent: "Default % must be blank, or a number from 0 to 1000 with at most 2 decimal places." |
| BillingTypes | "Valid values are blank, E, C, or CE." |
| ClaimCustomTracking | "Days Suppressed must be a valid non-negative number." |
| CommLogTypes | "Valid values are:" and the list `APPT, FIN, RECALL, MISC, TEXT, REACT, FHIR` |
| InsurancePaymentType | "Valid values are blank or N." (upper case only) |
| PaySplitUnearnedType | "Valid values are blank or 'X'" |
| RecallUnschedStatus | "Maximum length is 7." |

- Code lists: "Definition contains no valid code(s)"; "Definition contains multiple tooth numbers. Only 1 default tooth number per procedure code is allowed."; "Definition
  contains invalid tooth number: " + it; "Definition contains invalid procedure code: " + it (the code is tried as typed, then trimmed; a blank entry is refused so);
  "Definition contains treatment area mismatch. If adding a tooth number, the treatment area for the procedure code must be tooth." The tooth is in the practice's own
  numbering.

4. `Supp`: only adjustment types set it, as an invariant decimal (`Adjustments.TryGetSuppFromPercentInput`); every other category keeps what the row holds.
5. PaySplitUnearnedType, when the row is the preference `TpUnearnedType` and is being hidden: the preference moves to the first shown other type whose value contains `x`, else
   to the first shown other type.
6. The write, with its log line **before** it:

| Action | Log (DefEdit, PatNum 0) |
|---|---|
| Insert | "Definition created: {ItemName} with category: {category description}" |
| Update | "Definition edited: {ItemName} with category: {category description}" |
| Hide button, or a merge | "Definition hidden: {ItemName} with category: {category description}" |

The category description is `DefCat`'s Description text, for example "Treat' Plan Priorities", "Proc Code Categories", "Diagnosis Types"
(OpenPmsDentalBusiness/TableTypes/Def.cs:69-246).

**Hide** (`DefL.CanHideDef`, DefL.cs:523-611), by the Hide button and by ticking Hidden in F/FormDefEdit.cs, in this order. A row already hidden passes.

| Check | Text | Kind |
|---|---|---|
| A fixed category, or one that cannot be hidden | "Definitions of this category cannot be hidden." | refuse |
| `NeedOneUnhidden(category)` and only one is shown | "You cannot hide the last definition in this category." | refuse |
| ProviderSpecialties: `provider.Specialty` | "You cannot hide a specialty if it is in use by a provider." | refuse |
| ProviderSpecialties: `referral.Specialty` | "You cannot hide a specialty if it is in use by a referral source." | refuse |
| In use (below) and named by a preference of list A | "You cannot hide a definition if it is in use within Preferences." | refuse |
| In use and one of the four `RecallStatus...` preferences | "You cannot hide a definition that is used as a status in the Setup Recall window." | refuse |
| In use and `PracticeDefaultBillType` | "You cannot hide a billing type when it is selected as the practice default billing type." | refuse |
| In use and a clinic's `PracticeDefaultBillType` (`clinicpref`) | "You cannot hide a billing type when it is selected as a clinic's default billing type." | refuse |
| In use and a payment program's default (`Defs.IsPaymentTypeInUse`) | "You cannot hide a payment type when it is the default payment type for PayConnect, PaySimple, EdgeExpress, or XCharge." | refuse |
| In use otherwise | "Warning: This definition is currently in use within the program." | OK/Cancel |
| PaySplitUnearnedType: the only shown one with a blank value | "Must have at least one definition that shows in Account" | refuse |
| BillingTypes and `Patients.IsBillingTypeInUse` | "Warning: Billing type is currently in use by patients, insurance plans, or preferences." | OK/Cancel |

- List A: `BrokenAppointmentAdjustmentType`, `AppointmentTimeArrivedTrigger`, `AppointmentTimeSeatedTrigger`, `AppointmentTimeDismissedTrigger`,
  `TreatPlanDiscountAdjustmentType`, `BillingChargeAdjustmentType`, `FinanceChargeAdjustmentType`, `LateChargeAdjustmentType`, `PrepaymentUnearnedType`,
  `SalesTaxAdjustmentType`, `RecurringChargesPayTypeCC`, `EraChkPaymentType`, `EraAchPaymentType`, `EraFwtPaymentType`, `EraDefaultPaymentType`.
- `NeedOneUnhidden` (BI/Defs.cs:406): 1, 2, 3, 4, 10, 11, 13, 16, 18, 20, 23, 24, 25, 26, 27, 29, 30, 31, 33, 35, 36, 40, 49.

"In use" is `Defs.IsDefinitionInUse` (BI/Defs.cs:460-580): any count above zero, or any preference that names it.

| Category | Columns | Preferences |
|---|---|---|
| AdjTypes | `adjustment.AdjType` | `BrokenAppointmentAdjustmentType`, `TreatPlanDiscountAdjustmentType`, `BillingChargeAdjustmentType`, `FinanceChargeAdjustmentType`, `LateChargeAdjustmentType`, `SalesTaxAdjustmentType`, `RefundAdjustmentType` |
| ApptConfirmed | `appointment.Confirmed` | the three `AppointmentTime...Trigger`; `WebSchedNewPatConfirmStatus`, `WebSchedRecallConfirmStatus`; `ApptEConfirmStatus` + `Sent`, `Accepted`, `Declined`, `SendFailed` |
| AutoNoteCats | `autonote.Category` | |
| BillingTypes | | `PracticeDefaultBillType`, also per clinic |
| ContactCategories | `contact.Category` | |
| Diagnosis | `procedurelog.Dx` | |
| ImageCats | `document.DocCategory`; `sheetfielddef.FieldName` where `FieldType` = PatImage; `mountdef.DefaultCat` | `TaskAttachmentCategory` |
| PaymentTypes | `payment.PayType` | `RecurringChargesPayTypeCC`, `AccountingCashPaymentType`; `programproperty.PropertyValue` where `PropertyDesc` is `PaymentType`, `PaySimple Payment Type CC`, `PaySimple Payment Type ACH` or `EdgeExpressPaymentType` |
| InsurancePaymentType | `claimpayment.PayType` | the four `Era...PaymentType` |
| PaySplitUnearnedType | `paysplit.UnearnedType` | `TpUnearnedType` |
| Prognosis | `procedurelog.Prognosis` | |
| RecallUnschedStatus | `appointment.UnschedStatus`; `recall.RecallStatus` | `RecallStatusMailed`, `RecallStatusTexted`, `RecallStatusEmailed`, `RecallStatusEmailedTexted` |
| TaskPriorities | `task.PriorityDefNum` | |
| TxPriorities | `procedurelog.Priority` | |
| CommLogTypes | `commlog.CommType` | |
| CommLogReferralTypes | `commlog.CommType` where `ReferralNum`<>0 | |
| EmployeeTitles | `employee.Title` | |

`Patients.IsBillingTypeInUse` (BI/Patients.cs:3762): `patient.BillingType` where `PatStatus`<>Deleted, `insplan.BillingType`, and the 15 preferences listed there, some of them
comma lists.

**Order.** Up and Down swap two rows' `ItemOrder` and update both: two log lines. Alphabetize asks "Alphabetizing does not have an 'undo' button.  Continue?" and rewrites the
whole category by name, a log line for every row. **Closing** Setup > Definitions (FormDefinitions.cs:135), and leaving the Setup Wizard's Definitions page
(`UserControlSetupWizDefinitions.cs:139`), renumbers every category 0 to n-1, hidden rows included: one update and one log line for each row that moves. Signal Defs 14.

**Permission: DefEdit**, checked where the window is opened (nine places). The Setup Wizard leaves its page out without it (bug 3, fixed).

#### 3.1.4 Two categories with their own window

- **BlockoutTypes** (F/FormDefEditBlockout.cs:45): "Name required."; the value from two boxes, `DC` first, then `NS`; colour; Hidden with the hide rules of 3.1.3 (bug 4, fixed).
- **ImageCats** (F/FormDefEditImages.cs:215-297), in order:
  1. The row is the preference `TaskAttachmentCategory` and Task Attachments is unticked: asks "This image category is currently being used to store task attachments. You will
     have to select a new image category in Setup->Tasks to continue using task attachments. Continue?". Yes sets the preference to 0 once the checks below pass; the API sends Prefs (bug 5).
  2. Hidden newly ticked: the hide rules of 3.1.3 (bug 4, fixed).
  3. "Name required."
  4. The value: letters in the order `X M F L P S T R A C B U Y N`. At most one of `P S T R A C B U Y N` (each box unticks the others); `X M F L` are free.
  5. Insert or update, then `ClaimAttachImageCats.SaveShown` (BI/ClaimAttachImageCats.cs:68): the fork setting `ClaimAttachImageCats`, a sorted comma list of at most 500 keys,
     with its own log line from `ForkSettings.Save` (Setup, "Image folders shown when attaching images to a claim"). A failure there says "The folder was saved, but whether it
     shows when attaching images to a claim was not:" and the reason.

#### 3.1.5 Everyone else who inserts or changes definitions

| Where | What | Log and signal | Area |
|---|---|---|---|
| `Defs.GetByExactNameNeverZero` (BI/Defs.cs:108) | the category is empty: inserts one named as asked. Callers: F/FormProvEdit.cs:547 (specialty), BI/Procedures.cs:5591 ("Adjunctive General Services"), BI/RecurringCharges.cs:1310 ("Credit Card"), BI/DatabaseMaintenances.cs:8583 ("Never Used") | created; no signal | the caller's |
| F/FormAutoNotes.cs:205 | drag a category under another (`ItemValue`); DefEdit | edited; Defs | A1 |
| F/FormBillingTypeMerge.cs:63 | merge two billing types (S3) | hidden, plus its own line | A1, with B, C, F, K |
| F/FormImageCatMerge.cs:70 | merge two image categories (S4) | hidden, plus its own line | A1, with H, A2 |
| F/FormPerio.cs:974, 995, 1016, 1037 | four perio colours of MiscColors; DefEdit | edited; Defs when the window closes | A1 |
| ImagingCapture/Settings/CaptureSettingsStore.cs:80 | "New..." image category while setting up capture, `ItemOrder` = the count; asks Setup and DefEdit | created; Defs | A1 |
| WpfControlsOD/Bridges/TigerView.cs:276 | the image category "Xray" (`X`), when an image arrives and none has that name | created; **no signal** (bug 6: the API sends it) | A1 |
| F/FormCareCreditSetup.cs:453, 459 | the payment type "CareCredit": added at the end, or shown again | created or edited; Defs | A2 (program links) |
| BI/ProcButtons.cs:124 (`SetToDefault`) | deletes the whole category 26 by SQL and inserts three categories (Canada: twelve) by raw SQL | **none**; ProcButtons, Defs | A2 (buttons) |
| BI/ProcButtonVisits.cs:163 (`AddPrioritiesUpTo`) | adds TxPriorities named by number | created, with the suffix " (FB-3e: a procedure button's visit)"; Defs (MM/ControlChart.ButtonVisits.cs:48) | A2 |
| BI/ProcedureCodes.cs:853, 867, 887 (`TcodesClear`) | hides or adds "Obsolete", hides "Never Used" | edited or created; Defs | M-B |
| BI/ProcedureCodes.cs:896, 953 (`ResetApptProcsQuickAdd`, `...CA`) | deletes the whole category 3 by SQL, inserts the default list where every code exists | created for each, none for the deletion; Defs | M-B |
| F/FormProcCodes2.cs:1246 | code import: a missing ProcCodeCats category, `ItemOrder` = the count | created; Defs, by the caller | M-B |
| BI/ProcCodeImports.cs:716, BI/ProcCodesOther.cs:594 | a ProcCodeCats category for an import | created or edited | M-B |

So the service needs one inner function, "find or add a definition by category and name", with the log line above, for the operations of the other areas.

### 3.2 Plain rows

No in-use check, log line or linked row unless said; the whole row is written.

| Table | Methods (BI/) | From | Permission | Checks and exact messages | Signal |
|---|---|---|---|---|---|
| `zipcode` | ZipCodes.cs:73, 82, 91 | W/FrmZipCodes, W/FrmZipSelect, W/FrmZipCodeEdit.cs:101; also opened from Edit Patient, Add Family, Site | **none** | digits, city or state empty: "City,State, or Zip Cannot be left blank". Delete asks in the list, not in the picker. Duplicates allowed | ZipCodes 24 |
| `stateabbr` | StateAbbrs.cs:71, 80, 89 | F/FormStateAbbrEdit.cs | Setup | "Description cannot be blank."; "Abbrevation cannot be blank." (sic); "Medicaid ID length is invalid.". `MedicaidIDLength` changes only while the preference `EnforceMedicaidIDLength` is on (blank = 0) | StateAbbrs 64 |
| `letter` | Letters.cs:66, 75, 84 | F/FormLetterEdit.cs:32, F/FormLetters.cs:175 | **none** | none; a blank description is saved | **none** (bug 7) |
| `contact` | Contacts.cs:24, 33, 42 | F/FormContactEdit.cs | **none** | "Last Name cannot be blank."; category from the shown ContactCategories | none (not cached) |
| `dictcustom` | DictCustoms.cs:73, 82, 91 | F/FormSpellCheck.cs; `SpellCheckL.AddCustomWord` (right click in a text box) | **none** | 3.3 | DictCustoms 54, at once |
| `site` | Sites.cs:93, 102, 111 | W/FrmSiteEdit.cs:187, 204 | Setup (the picker hides Add without it) | "Description cannot be blank."; delete: 3.3 | Sites 29 |
| `county` | Counties.cs:56, 65, 84 | W/FrmCountyEdit.cs:50, F/FormCounties.cs:68 | Setup | 3.3 | none (not cached) |
| `equipment` | Equipments.cs:42, 51, 60 | F/FormEquipmentEdit.cs | EquipmentSetup to open the list; delete: EquipmentDelete, dated | 3.3 | none (not cached) |
| `languageforeign` | LanguageForeigns.cs:92, 101, 110 | F/FormTranslationEdit.cs:49 | Setup | translation and comment both empty: the row is deleted after "This translation is blank and will be deleted.  Continue?". One row for a class, English text and culture, by the window only | **none** (bug 7) |
| `certemployee` | CertEmployees.cs:67-90 | F/FormCertEmployee.cs | CertificationEmployee | "Please enter a valid date."; "Date can not be greater than today."; `UserNum` = the user, on every save. One row for a certification and employee, by the window only | none (not cached) |
| `autonotecontrol` | AutoNoteControls.cs:72, 100, 108 | F/FormAutoNoteControlEdit.cs | AutoNoteQuickNoteEdit | 3.3 | **none** by itself (bug 7: the API sends it) |

### 3.3 Rows with a rule

**`site` delete** (Sites.cs:111). Refused while any `patient.SiteNum` has it: "Site is already in use by patient(s). Not allowed to delete. " + every patient's first and last
name, separated by ", ". The API answers 409 with the count and `RecordReference`s, no names in the text; the adapter builds the program's words from the references' names.

**`county`** is keyed by its **name** everywhere. Insert, when the name exists: "County name already exists. Duplicate not allowed.". Update: the same check, only when the name
changed; then `UPDATE county SET CountyName, CountyCode WHERE CountyName={old}` and **`UPDATE patient SET County={new} WHERE County={old}`**, always, with no log and no patient
signal. Delete is refused while `patient.County` has it: "Cannot delete County because it is already in use by the following patients: \r" + "Last, First" lines. Nothing else
is checked. The case of a name can be corrected; a blank name is refused, and the patients are updated only when the old name was not blank (bugs 8 and 25, fixed).

**`dictcustom`**. The window strips the word with the regular expression `[\s]|[\p{P}\p{S}-['-]]` (white space, punctuation and symbols except `'` and `-`). Empty box: "Please
enter a custom word first."; already there: "The word {word} is already in the custom word list." (add compares without case, edit with case). Edited to empty: the row is
deleted. A word without a letter or digit is refused as an empty one (bug 9, fixed). `AddCustomWord` stores the word as it stands, unchecked (only a word marked wrong can be added). Closing the
window also saves the preference `SpellCheckIsEnabled` (signal Prefs 5).

**`equipment`**. Save: "Please fix data entry errors first."; "Please enter a description."; "Please enter date purchased."; a future purchase date asks "Date is in the
future.  Continue anyway?" (the window's own question); a serial number that is not empty and is another row's: "Serial number already in use.  Please enter another.". A new
row gets `DateEntry` = today and a random, unused serial number of 4 characters from `1`-`9` and `A`-`Y` (`GenerateSerialNum`, Equipments.cs:71); the user may clear it, and an
empty one is saved. `ProvNumCheckedOut`, `DateCheckedOut`, `DateExpectedBack` and `DispenseNote` are not in the window and are kept. Delete: **EquipmentDelete with the row's
`DateEntry` as the date** (`Security.IsAuthorized(perm,date)`: the grant's `NewerDate` and `NewerDays`).

**`autonotecontrol`**. "Please make sure that the Description and Type are not blank"; "The description can only contain letters, numbers, underscore, and space."
(`^[a-zA-Z_0-9 ]*$`); the name of the built-in prompt, "Completed Procedures" without case, when new or renamed to it: "Completed Procedures is a built-in prompt.".
`ControlType` is `Text`, `OneResponse` or `MultiResponse`. Renaming does not change the notes that name it. Delete checks nothing ("Completely delete this prompt?  It will not
be available from any AutoNote.").

**`cert`** (Certs.cs:54-75; F/FormCertificationEdit.cs, F/FormCertificationSetup.cs; CertificationSetup; no signal, not cached). "Description cannot be blank.". New, or moved
to another category: `ItemOrder` = the number of certifications there. Delete is refused while `certemployee.CertNum` has it: "Certificiation is still in use, remove
Certification from all applicable employees first." (sic). Up and Down swap two rows. **Filling the setup list renumbers it** (FormCertificationSetup.cs:43), so opening a
category can write.

**Letter merge** (BI/LetterMerges.cs:236-254, BI/LetterMergeFields.cs:65, 100; F/FormLetterMergeEdit.cs:269-332; **no permission**; signal LetterMerge 25 when the list closes).
"Please enter a description"; "Filenames cannot be left blank."; "Please select a category"; "Please select at least one field." (patient or referral fields; the "other" list
alone is not enough). Writes the row, deletes its `lettermergefield` rows, inserts one for each selected field; referral fields as `referral.{name}`. Delete removes only the
row; its fields stay (bug 10: the API deletes them).

**`pharmacy`** (BI/Pharmacies.cs:90-113, BI/PharmClinics.cs:58, 82; F/FormPharmacyEdit.cs:46-108; **no permission**: any user, also from a prescription's pharmacy picker;
signal Pharmacies 30). "Store name cannot be blank."; en-US only, when not empty: "Phone number must be in a 10-digit format.", "Fax number must be in a 10-digit format.".
`PharmID` is always saved as `""`. Then the clinic links by `Crud.Sync` against those loaded. Delete checks nothing; the clinic links stay (bug 11: the API deletes them), prescriptions keep the
number. **Saving a prescription** (F/FormRxEdit.cs:302) adds the pharmacy-clinic link when it is missing, `ClinicNum` 0 included.

**`displayreport`** (BI/DisplayReports.cs:123; F/FormReportSetup.cs:327; Setup). `Crud.Sync` of the whole list against the cache, without the removed `ODWebSchedAppointments`.
Rows are never added or removed; only `Description`, `ItemOrder` (moved within its category, which is renumbered from 0), `IsHidden` (turning it on clears `IsVisibleInSubMenu`)
and `IsVisibleInSubMenu` (turning it on clears `IsHidden`) change (OpenPmsDentalBusiness/Logic/ReportSetupLayout.cs:78-112). Signal DisplayReports 83 when changed; no log line.

**`insplanpreference`** (BI/InsPlanPreferences.cs:85, 119; F/FormInsPlansOverrides.cs:145-185; no permission of its own; opened from Procedure Code Edit). For the selected
plans and one procedure code, `FKeyType` ProcCodeNoBillIns: insert or update `ValueString`, or delete. No signal, no log.

**`fielddeflink`** (BI/FieldDefLinks.cs:70, 80; F/FormFieldDefLink.cs:215; Setup, from Appointment Field or Patient Field setup). `Crud.Sync` against **the whole table read at
that moment**: the last to save wins. Links whose field no longer exists are dropped. Hiding an appointment field that an appointment view uses (`apptviewitem.ApptFieldDefNum`)
is refused at the button: `Unable to hide field "{name}".`, "It is currently in use in the following Appointment Views:", a line for each. Signal PatFields 37, always. Deleting
a patient or appointment field definition (part A2) deletes its links by `FieldDefNum` and `FieldDefType`.

### 3.4 Computers, workstation settings, printers

**`computer`** (BI/Computers.cs)

| Method | When | What |
|---|---|---|
| `EnsureComputerInDB` (83), from every refresh of the Computers cache | also **at program start, before sign-in** | the name is missing: inserts the row; then a remote-desktop client (its name differs from the host's) copies the host's `printer` rows; else, with the preference `EasyHidePrinters`, a Default printer row, blank name, prompt on |
| `UpdateHeartBeat` (180) | MM/FormOpenDental.cs:784 at start; MM/FormOpenDentalThreads.cs:283 **every 3 minutes** | start: `LastHeartBeat`=`NOW()`; timer: only when it is older than 3 minutes. Errors are swallowed |
| `ClearHeartBeat` (203) | MM/FormOpenDental.cs:7413, closing | `0001-01-01` |
| `ClearAllHeartBeats` (212) | MM/FormOpenDental.cs:6055, Shutdown Workstations (Setup) | every other computer's to `0001-01-01`, after inserting the ShutDownNow signal (46); log Setup: "Shutdown all workstations." |
| `Delete` (148) | F/FormComputers.cs:75 (Setup), **asks nothing** | deletes its `printer` rows, then the row; `computerpref` stays; signal Computers 10 |

**`computerpref`**, one row for each `ComputerName` (no unique key). `GetForComputer` (BI/ComputerPrefs.cs:43): a missing row is **inserted on read**, copied from the row of
the DNS host name if there is one, else the defaults (`SensorType` "D", `SensorExposure` 1, `TaskX` 900, `TaskY` 625, `ScanDocResolution` 150, `ScanDocQuality` 40, the rest 0
or blank). `Update(pref)` writes only the columns that differ from the copy this computer last read. `ComputerOS` is stored as the text of `Environment.OSVersion.Platform`
("Win32NT").

| Writer | Columns | Permission |
|---|---|---|
| Start-up, `UpdateLocalComputerOS` (MM/FormOpenDental.cs:844) | `ComputerOS`, when different | none |
| Task dock moved (MM/FormOpenDental.cs:2109); Setup > Tasks (F/FormTaskPreferences.cs:163) | `TaskDock`, `TaskX`, `TaskY`; also `TaskKeepListHidden` | none; the window's |
| Appointment view chosen (MM/ControlAppt.cs:4765); a view moved to another clinic (F/FormApptViewEdit.cs:769) | `ApptViewNum`, `ClinicNum` | none |
| Sign-out with `ClinicTrackLast` = "Workstation" (BI/Clinics.cs:282) | `ClinicNum` | none |
| Patient Select's search box (W/FrmPatientSelect:429); Zoom (W/FrmZoom:231); currency warning (W/FrmDecimalSettings:41); language warning (F/FormLanguageAndRegion.cs:56) | `PatSelectSearchMode`; `Zoom`; `NoShowDecimal`; `NoShowLanguage` | none; the last Setup |
| Imaging setup (F/FormImagingSetup.cs:122); Setup Wizard printers (`UserControlSetupWizPrinter.cs:296`) | the six `ScanDoc...` | the window's |
| Data paths (F/FormPath.cs:426); video window closing (F/FormVideo.cs:117); a card terminal used (`UpdateCreditCardTerminalId`, from F/FormPayConnect2.cs:153 and F/FormGlobalPaymentsV2.cs:283) | `AtoZpath`; `VideoRectangle`; `CreditCardTerminalId` (over 255 characters: not saved) | the window's |
| Graphics (F/FormGraphics.cs:147), also for another computer | `GraphicsSimple`, `GraphicsUseDirectX11` | GraphicsEdit. Another computer: log GraphicsRemoteEdit: "Edited graphical settings for {computer}", **when the window opens** |
| Setup > Computers: simple graphics (ComputerPrefs.cs:210); reset zoom (220) | `GraphicsSimple`=1 and `GraphicsUseDirectX11`=No; `Zoom`=0; by computer name | GraphicsEdit (the button); **Setup only** for the zoom |

The last row's log lines are GraphicsEdit: "Set the graphics for computer {name} to simple" and "Reset zoom for computer {name} to 0.". No signal carries a `computerpref`: it
is not in the cache. `UserControlMainWindowMisc.cs:217` also calls `Update`, with nothing of its own changed.

**`printer`** (BI/Printers.cs). `PutForSit` (123): the computer by name (unknown: nothing happens); a row is kept only when the printer name is not empty, or prompt or virtual
is on (`PrintSituationRules.IsRowNeeded`), else it is deleted; one row for a computer and situation. F/FormPrinterEdit.cs:115 writes at once, not at the setup window's Save.
PrinterSetup. Signal Computers 10. `ClearAll` (165): deletes **every computer's** rows, then one Default row each (blank, prompt on). It runs when Save turns the simple
interface on, after Yes to a long warning (F/FormPrinterSetup.cs:132), followed by this computer's Default row with prompt on and the preference `EasyHidePrinters` (S11).

### 3.5 Auto notes

`autonote`, `autonoteproccode` (BI/AutoNotes.cs:83-128, 212; BI/AutoNoteProcCodes.cs:68, 84; F/FormAutoNoteEdit.cs:134, 156; F/FormAutoNotes.cs:147, 253).
AutoNoteQuickNoteEdit; signal AutoNotes 42 at once; no log line for a row.

- **Save.** The code list is tidied by `ProcCodeRanges.Normalize` (white space and repeats removed, BI/CodeGroups.cs:465): "The start of this range is after its end: {entry}";
  over 4,000 characters "The list of procedure codes is too long: at most 4000 characters.". The name is **not checked** (blank and duplicates accepted). Then `autonote`, then
  `autonoteproccode` (insert or update by the unique `AutoNoteNum`; empty: deleted).
- **Delete.** Finds `sheetfielddef` rows of type InputField whose `FieldValue` is `AutoNoteNum:{n}` (bug 1, fixed). Any: asks "There are sheet field definitions associated
  with this autonote. Delete this autonote and the associated fields?" and deletes them. None: asks "Delete this autonote?". Then the note, then its `autonoteproccode` row. No
  Sheets signal.
- **Drag** to another category: `Category` alone (0 at the root), after a question. Dragging a note needs AutoNoteQuickNoteEdit (bug 12, fixed); dragging a category needs DefEdit and edits its
  definition; a category cannot go under itself or its descendants.
- **Import** (a JSON file of notes and prompts): a prompt with the name, type and options of an existing one is skipped; one with the same name but different is renamed
  `{name}_{1,2,...}` and the notes' `[Prompt:"..."]` follow (`RemoveDuplicatesFromList`, BI/AutoNoteControls.cs:185). Notes are added with `Category` 0 and never compared with
  existing ones. Log AutoNoteQuickNoteEdit: "Auto Note Import. {n} new Auto Notes, {m} new Prompts".

### 3.6 Automation

BI/Automations.cs:71-96, BI/AutomationConditions.cs:72-106; F/FormAutomation.cs, F/FormAutomationEdit.cs, F/FormAutomationConditionEdit.cs. Setup; signal Automation 49 when the
list closes; no log line. Conditions are read from the database each time, not from a signalled cache.

The conditions are written with the automation at Save (`Automations.SaveWithConditions`); Cancel writes nothing, for a new automation as for an existing one (bug 13, fixed).

Save checks, in order:

| Check | Text |
|---|---|
| Description empty; no action | "Description not allowed to be blank."; "Action not allowed to be blank." |
| A PatientProcedureClinicMismatch condition with another trigger than ProcedureComplete | `The condition "Procedure Clinic Differs From Patient Clinic" only works with the ProcedureComplete trigger. Change the trigger or delete the condition.` |
| A CarriersMatch condition with another trigger than DoNotBillInsuranceCheck | `The condition "Carriers Match" only works with the DoNotBillInsuranceCheck trigger. Change the trigger or delete the condition.` |
| Triggers ProcedureComplete and ProcSchedule: the codes | "Procedure codes cannot contain any spaces."; "Please enter valid procedure code(s) first."; "The following procedure code(s) are not valid: {codes}" |
| CreateCommlog | "A commlog type must be selected." |
| PopUp, PopUpThenDisable10Min | "The message cannot be blank." |
| PrintPatientLetter, PrintReferralLetter, ShowExamSheet, ShowConsentForm, PrintRxInstruction | "A sheet definition must be selected." The sheet's type matches: PatientLetter, ReferralLetter, ExamSheet, Consent, RxInstruction |
| SetApptType | "An appointment type must be selected." ("none", 0, is accepted) |

Allowed actions: SetApptASAP and SetApptType only with ApptCreate and ApptNewPatCreate; PrintRxInstruction only with RxCreate. `PatStatus` may not be Deleted. Columns that do
not belong to the trigger or action are cleared: `ProcCodes` and `MessageContent` to `""`, `SheetDefNum`, `CommType`, `AppointmentTypeNum` to 0, `AptStatus` to None.
**`PatStatus` keeps its old value.**

| Condition's field | Stored | Refused with |
|---|---|---|
| InsuranceNotEffective, IsProcRequired, IsControlled, IsPatientInstructionPresent, PatientProcedureClinicMismatch | text `""`, comparison None | |
| ClaimContainsProcCode | the code, None | "Procedure codes cannot contain any spaces."; "Please enter a valid procedure code first."; "Procedure code is not valid" |
| CarriersMatch | the `CarrierNum` as text, None | "Please pick a carrier first." |
| the others | the text and a comparison | "Text not allowed to be blank."; "Comparison does not make sense with chosen field." (GreaterThan and LessThan only for Age, and Age must be a whole number); Gender: "Allowed gender values are M or F." |

Other writers: combining carriers (BI/Carriers.cs:558, BI/AutomationDoNotBillIns.cs:82) rewrites `CompareString` of CarriersMatch conditions to the kept carrier (M-F). Database
maintenance `AutomationTriggersWithNoSheetDefs` (BI/DatabaseMaintenances.cs:1446) deletes automations whose sheet definition is gone; their conditions stay.

### 3.7 Chart views and display fields

**Chart views** (BI/ChartViews.cs; F/FormChartView.cs:365-460; MM/ControlChart.cs:249-454). ChartViewsEdit. Signal DisplayFields 36. "View description cannot be blank.";
nothing changed: nothing written. Save writes the view, then its columns: `DELETE FROM displayfield WHERE ChartViewNum=n`, then one row each with `ItemOrder` from 0 and
`ChartViewNum` (Category None). A new view is stored with `ItemOrder` 2147483647 and put last by the renumbering that follows. Delete ("Delete this chart view?"): the view,
then its columns.

Log lines, ChartViewsEdit, `FKey` = the view, no previous date (ChartViews.cs:105-157):

- "Chart view '{description}' added." and "Chart view '{description}' deleted."
- "Chart view '{description}' moved from position {a} to {b}." (1-based)
- "Chart view '{new description}' edited: {changes, joined by "; "}.", only when something differs. Each change is `{setting} {old} to {new}`, in this order: `description
  '{old}' to '{new}'`; `procedure statuses`; `show`; `dates`; `procedure notes`; `audit mode`; `selected teeth only`; `treatment plan charting`; `Orion statuses`; `columns`.
  Flags are the enum names joined by ", ", or "none"; booleans "on" and "off"; columns are `{InternalName}[ ({Description})] {ColumnWidth}` joined by ", ", or "default" when
  there are none.

Up and Down swap two views and log one line. **`SyncChartViewItemOrders`** (ControlChart.cs:443) renumbers the views whenever the Chart module fills them, for any user, with no
permission and no log.

**Display fields of a category** (BI/DisplayFields.cs:1143; F/FormDisplayFields.cs:197). Setup; signal DisplayFields 36. A description used twice, or equal to a field's own
name: "Display Fields cannot have duplicate descriptions or descriptions matching FieldName. Fix all entries before saving.". Some columns cannot be removed: "These fields
can't be removed: {names}". Then the category's rows are deleted; when the list equals the program's default (same count, no descriptions, same names and widths in order)
**nothing is inserted**, else every row with `ItemOrder` from 0. Category None (0) is never saved here: it holds the chart views' columns, and a delete by category would remove
them all. The Central Manager uses the same window on **its own** database (CentralManager/FormCentralManager.cs:485): never route it there.

**Ortho chart fields** (F/FormDisplayFieldsOrthoChart.cs:437-518; Setup). "Only one display field can be a signature field.  Fields that have the signature field checkbox
checked: {names}". Inserts new fields, updates all others, deletes the fields taken off every tab, then `OrthoChartTabLinks.Sync`. Signals OrthoChartTabs 69, DisplayFields 36.

**Renaming a patient field** (F/FormPatFieldDefEdit.cs) renames its Super Family column too (`DisplayFields.RenamePatField`; bug 14, fixed).

### 3.8 Quick paste

BI/QuickPasteCats.cs:76, 145; BI/QuickPasteNotes.cs:122; W/FrmQuickPaste.cs. AutoNoteQuickNoteEdit (without it the window only shows). Only Save writes
(`QuickPasteCats.SaveWithNotes`): new categories inserted, their notes given the key, both lists numbered by position, then `Crud.Sync` of categories and of notes. Cancel, the
picker any text box opens and a user without the permission write nothing. Anything written: log AutoNoteQuickNoteEdit: "Quick Paste Notes/Cats Changed", signal QuickPaste 18. A note's `ItemOrder` is its position in the list of all notes, not
within its category.

- "Description cannot be blank" (category).
- "Question mark not allowed in abbreviation.  Use the question mark later when trying to insert a quick note."
- "Asterisk character not allowed in abbreviation.  Use the asterisk later when trying to insert a quick note."
- An abbreviation another note has **asks** and may be saved: "The abbreviation '{abbr}' is in use in the categories:", the names, "Do you wish to continue?". It is not unique,
  whatever the specification says.
- `DefaultForTypes` holds `EnumQuickPasteType` numbers with commas. Line ends are CRLF. Deleting a category removes its notes, after a question (bugs 15 and 16, fixed).

Database maintenance `QuickPasteNoteWithInvalidCatNum` (BI/DatabaseMaintenances.cs:9742) adds a category "DBM GENERATED" and moves the notes with category 0 into it.

### 3.9 Required fields

BI/RequiredFields.cs:106, 124; BI/RequiredFieldConditions.cs:72, 89; F/FormRequiredFields.cs, F/FormReqFieldCondEdit.cs. **Setup.** Everything is written as the user clicks;
signal RequiredFields 65 when the window closes, always; no log for a row.

- **Add:** one row for each selected name not yet required, by `FieldType` (PatientInfo or InsPayEdit). `FieldName` is stored as the enum's text.
- **Remove:** asks once when any has conditions: "Do you want to delete the selected required fields and any conditions from the list?"; deletes the conditions, then the row.
  Removing MedicaidState unticks the box of the preference `EnforceMedicaidIDLength`, saved when the window closes.
- **A condition is all rows of one `ConditionType`** of the field: Save deletes them and inserts the new ones. "Please select a condition type." when none.

| Condition type | Rows | Refused with |
|---|---|---|
| Birthdate (an age), AdmitDate, DischargeDate, DateTimeDeceased (a date) | one or two; `>`, `<`, `>=` or `<=`; two are joined by And or Or, on both rows; one has None | "Please enter a condition value."; "Please select an operator from the drop down list."; "Please enter a valid integer."; "Please enter a valid date."; "Please select 'And' or 'Or'." |
| BillingType, Clinic, PrimaryProvider | one for each value, the key as text (clinic 0 = unassigned); Equals or NotEquals | "Please select 'Is' or 'Is not'."; "Please select a condition value." |
| StudentStatus, PatientStatus, Position, Gender, Language, MedicaidID, MedicaidState | one for each value, the shown text; Equals or NotEquals | "Please select 'Is' or 'Is not'."; "Please select a value." |

A date is stored as typed, in the computer's culture. The old rows are replaced only when every value passed (bug 17, fixed).

### 3.10 Dashboards (Graphic Reports)

`DashboardLayouts.SetDashboardLayout` (BI/DashboardLayouts.cs:29) from Save in OpenPmsDentalGraph/Dashboard/FormDashboardEditTab.cs:146. **GraphicalReports** opens the window;
**GraphicalReportSetup** turns editing on, logged then as GraphicalReportSetup: "Accessed graphical reports setup controls.". The whole group (by `DashboardGroupName`, without
case) is deleted, cells then tabs, and inserted again with new keys. `UserNum` and `UserGroupNum` are kept from the loaded rows, 0 for new ones. No check, signal or log for the
save. `CellSettings` is JSON the program owns: opaque to the API. Nothing in the program reads or writes `LastQueryTime` and `LastQueryData` but the row itself.

### 3.11 Languages

- **`language`**: `Lans.ConvertString` (BI/Lans.cs:106) **inserts every phrase shown for the first time**, one row at a time, at any moment, also before sign-in; never for
  en-US. `DeleteItems` (163) from F/FormTranslation.cs:98, 111 (Setup; the selected rows, or those with no translation in this language), without a question, matched by class
  and English text. No signal.
- **`languagepat`, a message preference**: `UpsertPrefTranslation` (BI/LanguagePats.cs:179) from Setup > Recall (F/FormRecallSetup.cs:315). For the practice's own language the
  **preference** is updated instead. Else the row for `PrefName` and `Language` is inserted or updated, an empty text included. Signal Languages 41, always.
- **`languagepat`, an eForm field**: `SaveTranslationEFormField` (240) from the field editors (`W/FrmEForm*Edit`), written as each closes: empty text deletes the row, equal
  text writes nothing. The language is the 3-letter code of a language in the preference `LanguagesUsedByPatients`; unknown: nothing is saved, silently.
  `SyncRadioButtonTranslations` (316) pads or cuts a radio button's translations to its number of buttons when the editor closes, **even after Cancel**
  (W/FrmEFormDefEdit.cs:278), and while filling a form (`CtrlEFormFill.xaml.cs:2452`). Deleting an eForm field deletes its rows (BI/EFormFieldDefs.cs:134). Signal Languages 41
  from the eForm editor.

### 3.12 Definition links

| Link type | Written by | How | Permission |
|---|---|---|---|
| 0 ClinicSpecialty (`FKey` = clinic) | F/FormClinics.cs:167, 207, 215 | adds and removes the difference, after the clinic is saved | ClinicEdit |
| 1 Patient (`FKey` = patient, at most one) | BI/Patients.cs:5053-5067 (Edit Patient); F/FormCloneAdd.cs:241 (clone) | delete, change `DefNum`, or insert | the patient window's |
| 3 Operatory | BI/Operatories.cs:258, 266 | the difference (nothing in practice: the lists come from the database); rows of deleted operatories | the operatory window's |
| 5 RecallType (`FKey` = recall type) | F/FormRecallTypeEdit.cs:446 | only when changed: deletes all, inserts the chosen blockout types | the recall type window's |
| 2, 4, 6 | nobody | | |

Nothing is logged, and `deflink` is not cached: the parent's signal covers it.

## 4. Saves

One operation each. A question the server asks is described in 5.2.

| No. | Save | Writes, in the program's order | Operation |
|---|---|---|---|
| S1 | Definition OK (add, edit, blockout, image) | [preference `TpUnearnedType` or `TaskAttachmentCategory`]; log; `definition`; [fork setting `ClaimAttachImageCats` and its log] | `createDefinition`, `updateDefinition` |
| S2 | Definition Delete | category 41: `autonote`, the child categories and their logs; then `definition`; the order of the rest | `deleteDefinition` |
| S3 | Merge Billing Types | below | `mergeDefinitions` |
| S4 | Merge Image Categories | below | `mergeDefinitions` |
| S5 | Definitions: Up, Down, Alphabetize, closing | `definition.ItemOrder`, a log line each | `setDefinitionOrder` |
| S6 | Automation OK | `automationcondition` rows (today at once), `automation` | `createAutomation`, `updateAutomation`, with `Conditions` |
| S7 | Chart view OK | `chartview`, `displayfield`, log | `createChartView`, `updateChartView`, with `DisplayFields` |
| S8 | Display Fields OK | `displayfield` of the category | `setDisplayFields` |
| S9 | Ortho chart fields OK | `displayfield` inserts, updates, deletes; `orthocharttablink` | `setOrthoChartFields` |
| S10 | Quick Paste OK, and closing | `quickpastecat`, `quickpastenote`, log | `setQuickPasteNotes` |
| S11 | Printer Setup OK, turning the simple interface on | every computer's `printer` rows; this one's Default; preference `EasyHidePrinters` | `useSimplePrinterSetup` |
| S12 | Auto Note OK; Delete | `autonote`, `autonoteproccode`; [`sheetfielddef`] | `createAutoNote`, `updateAutoNote`, with `ProcCodes`; `deleteAutoNote` |
| S13 | Auto Note import | `autonotecontrol`, `autonote`, log | `importAutoNotes` |
| S14 | Letter merge OK | `lettermerge`, `lettermergefield` | `createLetterMerge`, `updateLetterMerge`, with `FieldNames` |
| S15 | Pharmacy OK | `pharmacy`, `pharmclinic` | `createPharmacy`, `updatePharmacy`, with `ClinicNums` |
| S16 | Graphic Reports Save | `dashboardcell`, `dashboardlayout` of a group | `setDashboardGroup` |
| S17 | Required fields: add, remove; condition OK | `requiredfield`; `requiredfieldcondition` | `addRequiredFields`, `removeRequiredFields`, `setRequiredFieldConditions` |
| S18 | Field links OK | `fielddeflink`, the whole table | `setFieldDefLinks` |
| S19 | Report Setup OK | 17 settings; the reporting server's settings and log; `grouppermission` of reports; `displayreport` | `setDisplayReports` for the last; the rest stays direct until M-K |
| S20 | Computer first seen; heartbeat; shutdown | `computer`, `printer` | `recordComputerHeartbeat`, `clearComputerHeartbeats` |

**S3, Merge Billing Types** (menu: Setup; button: DefEdit; F/FormBillingTypeMerge.cs:51, BI/Defs.cs:602). In order: `dunning.BillingType`, `insplan.BillingType`,
`patient.BillingType`, `procedurelog.BillingTypeOne`, `procedurelog.BillingTypeTwo`; preferences `PracticeDefaultBillType` and `TransworldPaidInFullBillingType` where equal;
the comma lists `ArManagerBillingTypes`, `BillingSelectBillingTypes`, `LateChargeDefaultBillingTypes` (the old key replaced, or dropped when the new one is there); `clinicpref`
of `PracticeDefaultBillType` and the list `BillingSelectBillingTypes`; `programproperty` `BillingType` of TrojanExpressCollect; then the old type is hidden (its log line), then
log DefEdit: "Billing Type Merge from {name} to {name}". Signals Defs 14, ClinicPrefs 75, Prefs 5, Programs 20. Same type twice: "Cannot merge the same Billing Type. Please
update either the merge into field or the merge From field.". Asks "Are you sure? The results are permanent and cannot be undone.".

**S4, Merge Image Categories** (the same permissions; F/FormImageCatMerge.cs:55, BI/Defs.cs:668). In order: `document.DocCategory`, `mount.DocCategory`, the defaults that file images in it (bug 18, fixed: its list), `sheetfielddef.FieldName` and `sheetfield.FieldName` of PatImage fields, `programproperty` `ImageCategory` of XVWeb; the old one is hidden; log **Setup**: "Image
Category Merge from {name} to {name}". Signals: bug 18. "Cannot merge the same Image Category. Please update either the merge Into field or the merge From field.". The From
category is the preference `TaskAttachmentCategory`: asks "The 'From' image category is currently being used to store task attachments. Images will continue to be stored in
this image category but the category will be marked hidden by this tool. Continue Anyway?" and leaves the preference.

Neither merge applies the hide rules.

## 5. Operations needed

### 5.1 The list

"Exists" = in the specification, not served by the service. Reads (`list...`, `get...`) exist for every table but `autonoteproccode`.

| Operation | State | What must change |
|---|---|---|
| `listDefinitions`, `getDefinition` | **served** | the list also answers an `ETag` for one `Category` |
| `createDefinition`, `updateDefinition` | exists | the rules of 3.1; `IsShownForClaimAttach` (image categories); `Confirm` (5.2). `Category`, and an adjustment type's `ItemValue`, never change; `ItemOrder` is not taken (a new row goes last) |
| `hideDefinition` `POST /definitions/{DefNum}/Hide` | **missing** | `Confirm`; the log line "Definition hidden:" |
| `deleteDefinition` | exists | the rules of 3.1.2; `Confirm` |
| `setDefinitionOrder` `POST /definitions/SetOrder` | **missing** | `Category`, `DefNums` (all, hidden included), `If-Match` of the category's list; fixed categories refused; a log line for each row that moved |
| `mergeDefinitions` `POST /definitions/Merge` | **missing** | `DefNumFrom`, `DefNumInto`, `Confirm`; categories 4 and 18 only |
| `setDefLinks` `POST /deflinks/Set` | **missing** | `LinkType`, `FKey`, `DefNums`: the links become exactly these; the permission by link type (3.12) |
| create, update, delete of `Site`, `ZipCode`, `StateAbbr`, `Letter`, `Contact`, `DictCustom`, `Equipment`, `LanguageForeign`, `CertEmployee`, `AutoNoteControl` | exists | the permissions of 5.3, the checks of 3.2 and 3.3 |
| `createCounty`, `updateCounty`, `deleteCounty` | exists | the rename reaches `patient.County`; the delete checks `patient` only |
| `createCert`, `updateCert`, `deleteCert` | exists | `ItemOrder` by the server |
| `setCertOrder` `POST /certs/SetOrder` | **missing** | `CertCategoryNum`, `CertNums` |
| `createLetterMerge`, `updateLetterMerge`, `deleteLetterMerge` | not enough | `FieldNames` in the body and the answer |
| `createPharmacy`, `updatePharmacy`, `deletePharmacy` | not enough | `ClinicNums` |
| `createPharmClinic` | exists | no permission (a prescription's save); an existing link is answered with 200, not 409 |
| `createAutomation`, `updateAutomation`, `deleteAutomation` | not enough | `Conditions`, the whole list; the single conditions' operations stay unused |
| `createAutoNote`, `updateAutoNote`, `deleteAutoNote` | not enough | `ProcCodes`; the delete's `Confirm`, with the sheet fields it would delete |
| `importAutoNotes` `POST /autonotes/Import` | **missing** | `AutoNotes` (name, text), `AutoNoteControls` (name, type, label, options); answers the two counts |
| `createChartView`, `updateChartView`, `deleteChartView` | not enough | `DisplayFields`; the log lines |
| `setChartViewOrder` `POST /chartviews/SetOrder` | **missing** | all `ChartViewNums`, and `MovedChartViewNum` for the log line |
| `setDisplayFields` `PUT /displayfields/Categories/{Category}` | **missing** | the rows in order, or `IsDefault`: only the program knows its default lists |
| `setOrthoChartFields` | **missing** | with M-G |
| `setDisplayReports` `PUT /displayreports` | **missing** | the rows shown; `updateDisplayReport` stays unused |
| `setQuickPasteNotes` `PUT /quickpastecats` | **missing** | categories in order, each with its notes in order; a new one has no key; answers the saved lists |
| `setDashboardGroup` `PUT /dashboardlayouts/Groups/{DashboardGroupName}` | **missing** | the tabs with their cells |
| `addRequiredFields` `POST /requiredfields/Add`, `removeRequiredFields` `POST /requiredfields/Remove` | **missing** | several at once |
| `setRequiredFieldConditions` `PUT /requiredfields/{RequiredFieldNum}/Conditions/{ConditionType}` | **missing** | an empty list removes the condition |
| `setFieldDefLinks` `PUT /fielddeflinks` | **missing** | the whole list |
| `setInsPlanPreferences` `POST /insplanpreferences/Set` | **missing** | `PlanNums`, `FKeyType`, `FKey`, `ValueString`, or null to delete |
| `createLanguages` `POST /languages/Add`, `deleteLanguages` `POST /languages/Delete` | **missing** | up to 500 phrases a call; those already there are skipped |
| `setLanguagePat` `POST /languagepats/Set` | **missing** | one of `PrefName` and `EFormFieldDefNum`; `Language`; `Translation` (empty deletes an eForm field's row, and is kept for a preference) |
| `recordComputerHeartbeat` | not enough | `CopyPrintersFrom` (the host's name) for a remote-desktop client; the Default printer row under `EasyHidePrinters` |
| `clearComputerHeartbeats` `POST /computers/ClearHeartbeats` | **missing** | `ExceptCompName`; writes the ShutDownNow signal and "Shutdown all workstations." |
| `deleteComputer` | exists | deletes its printers too |
| `createComputerPref`, `updateComputerPref` | exists | create answers the row when the name is there; the defaults of 3.4; another computer's row needs GraphicsEdit and takes only the two graphics columns |
| `simplifyComputerGraphics`, `resetComputerZoom` `POST /computerprefs/{ComputerPrefNum}/...` | **missing** | the two log lines |
| `setPrinter` `POST /printers/Set`, `useSimplePrinterSetup` `POST /printers/UseSimple` | **missing** | by `CompName` and `PrintSit`; the row is deleted when none is needed; S11 |

Counts: 179 specified for these tables, of which 2 served; 25 to add; 16 of the existing not enough as they are.

### 5.2 Questions, lists and refusals

- **A question that depends on the server's data.** The first call answers 409 with code `confirm_required` and a `Reason`; the program shows its own text and repeats the call
  with `Confirm: [Reason]`. Reasons: `definition_in_use`, `billing_type_in_use`, `auto_notes_uncategorized`, `task_attachment_category`, `sheet_fields_deleted`,
  `abbreviation_in_use`. A question the window can ask by itself ("Delete Site?", a future date) stays in the window.
- **A list replaced whole** needs the version it was read at. The read answers an `ETag` over the rows of that list, the write needs `If-Match`, a stale one answers 412. The
  specification does this already (`listSpeechDevices`, `setSpeechDevices`). So a row missing from an old list is never deleted by mistake; the program reloads and says so.
- **Codes for refusals:** `required`, `invalid`, `too_long`, `in_use`, `duplicate`, `last_one`, `not_allowed_for_category`, each with the program's words and no patient names.

### 5.3 Where the specification differs from the program (the program is right)

| Resource | Specification | Program |
|---|---|---|
| `requiredfields`, `requiredfieldconditions` | RequiredFields | **Setup**. RequiredFields (98) is an audit type with no box in Security: nobody can hold it |
| `dashboardlayouts`, `dashboardcells` | DashboardWidget | read GraphicalReports; write GraphicalReportSetup |
| `zipcodes`, `letters`, `lettermerges`, `lettermergefields`, `pharmacies` | Setup | **none**, any signed-in user (ZIP codes are added while entering a patient) |
| `pharmclinics` | Setup | none (a prescription's save adds one) |
| `dictcustoms`, update and delete | Setup | none |
| `insplanpreferences` | ProcCodeEdit or InsPlanEdit | none of its own; keep the specification's |
| `deflinks` | Setup, no update | by link type (3.12) |
| `equipments`, delete | EquipmentDelete | the same, **dated by `DateEntry`** (the service has `Caller::require_dated`) |
| `equipments`, create | an empty serial number gets a new one | an empty one is saved; the program proposes one |
| `quickpastenotes.Abbreviation` | unique | a repeat is allowed after a question |
| `counties`, delete | refused also for a screening group | `patient.County` only |
| `definitions` | "only a few categories allow deleting an unused one" | exactly the table of 3.1.2 |
| `computerprefs` | any user, own workstation | also another workstation's graphics and zoom |
| `languagepats` | one for a text and language, else 409 | insert or update |
| `languages` | no delete | deleted from Setup > Translations |

## 6. Generic, or by hand

### 6.1 The layer

A table enters the layer as one record of parameters. The generic create, update and delete take these steps, in this order:

1. The caller's permission for the operation (a list, any one; empty = signed in). A dated one takes the row's date column.
2. `If-Match` on update and delete (412).
3. Known fields only; server-set fields refused.
4. String clean-up (3.0) and column lengths (`too_long`; the program relies on its text boxes' limits).
5. Required fields and patterns, with the program's words.
6. The unique rule.
7. The table's hook, if it has one.
8. The write. Create: defaults, `ItemOrder` last. Delete: every in-use check first, then the children, then the row.
9. The log line, if any.
10. The signal.
11. The event `{noun}.created`, `.updated` or `.deleted`.

An update that changes nothing answers 200 and writes no row, signal or event. (The program writes the same row again; nobody sees a difference. A definition's update logs
"edited" all the same: its hook keeps that.)

| Parameter | Holds |
|---|---|
| `permission`, `dated_by` | for read, create, update, delete; the date column |
| `required`, `pattern` | field, rule, the program's words |
| `unique` | columns, with or without case, blank ignored or not, words |
| `order` | the order column and its scope (all, or one column's value) |
| `in_use` | table, column, filter, words, whether the answer carries references |
| `children` | table, parent key, how they are matched (replaced, or by difference) |
| `server_sets`, `fixed` | fields the server fills; fields an update may not change |
| `log`, `signal`, `hook` | permission type and text; `InvalidType` numbers; code |

### 6.2 Tables the layer serves whole

| Table | Permission: create / update / delete | Required | Unique | In use on delete | Signal | Else |
|---|---|---|---|---|---|---|
| `contact` | none | `LName` | | | none | |
| `zipcode` | none | `ZipCodeDigits`, `City`, `State` (one message) | | | 24 | |
| `stateabbr` | Setup | `Description`, `Abbr` | | | 64 | `MedicaidIDLength` 0 or more |
| `letter` | none | | | | 17 (new, bug 7) | |
| `site` | Setup | `Description` | | `patient.SiteNum`, with references | 29 | |
| `dictcustom` | none | `WordText` | `WordText`, without case on create, with case on update | | 54 | |
| `equipment` | EquipmentSetup / EquipmentSetup / EquipmentDelete dated by `DateEntry` | `Description`, `DatePurchased` | `SerialNumber`, blank ignored | | none | `DateEntry` = today on create, then fixed |
| `languageforeign` | Setup | `ClassType`, `English`, `Culture`, and one of `Translation`, `Comments` | `ClassType`, `English`, `Culture` | | 41 (new, bug 7) | the three key fields fixed |
| `certemployee` | CertificationEmployee | `CertNum`, `EmployeeNum`, `DateCompleted` | `CertNum`, `EmployeeNum` | | none | `UserNum` = the user, on every save; `DateCompleted` not after today |
| `cert` | CertificationSetup | `Description` | | `certemployee.CertNum` | none | order within `CertCategoryNum`; moved to another category: last there |
| `autonotecontrol` | AutoNoteQuickNoteEdit | `Descript`, `ControlType` | | | 42 (new, bug 7) | the pattern of `Descript`; the built-in name (a small hook) |
| `insplanpreference` | ProcCodeEdit or InsPlanEdit | `PlanNum`, `FKeyType`, `FKey` | the same three (upsert) | | none | many plans in one call |
| `pharmclinic` | none | `PharmacyNum` | `PharmacyNum`, `ClinicNum` (an existing one is answered) | | none | |

None of these has a log line. The unique rules of `languageforeign` and `certemployee` are new on the server: the windows never offer a second row, and the rule covers two
computers at once.

### 6.3 A parent with one child list

| Parent | Child | Matched | Permission | Signal | Hook |
|---|---|---|---|---|---|
| `lettermerge` | `lettermergefield` | replaced, by `FieldNames` | none | 25 | |
| `pharmacy` | `pharmclinic` | difference, by `ClinicNum` | none | 30 | `PharmID` = `""`; the phone format, en-US |
| `requiredfield` | `requiredfieldcondition` | replaced, for one `ConditionType` | Setup | 65 | the checks of 3.9 |
| `autonote` | `autonoteproccode` | one row or none | AutoNoteQuickNoteEdit | 42 | the code list; the sheet fields on delete |
| `automation` | `automationcondition` | replaced | Setup | 49 | the checks of 3.6 |
| `chartview` | `displayfield` | replaced | ChartViewsEdit | 36 | the log text of 3.7 |

Write the parent, then the children (insert, update, delete); on delete, the children first. MyISAM rolls nothing back: a repeat with the same `Idempotency-Key`, or a second
save, completes one that stopped half way.

### 6.4 Replace the list

| List | Scope | Keys kept | Order | Permission | Log | Signal |
|---|---|---|---|---|---|---|
| `quickpastecat` with `quickpastenote` | all | yes | position | AutoNoteQuickNoteEdit | "Quick Paste Notes/Cats Changed", when anything changed | 18 |
| `fielddeflink` | all | yes | | Setup | | 37 |
| `displayfield` | a category, never None | no | position | Setup | | 36 |
| `displayreport` | the rows sent; never an insert or delete | yes | `ItemOrder` as sent | Setup | | 83 |
| `dashboardlayout` with `dashboardcell` | a group name | no | `DashboardTabOrder` as sent | GraphicalReportSetup | | none |
| `deflink` | a link type and `FKey` | yes | | by link type | | none |
| order only: `definition`, `cert`, `chartview` | a category; a category; all | yes | position | DefEdit; CertificationSetup; ChartViewsEdit | a line for each row moved; none; one line | 14; none; 36 |

The algorithm is `Crud.Sync`'s (3.0) against the database, under `If-Match` of the list.

### 6.5 By hand

`definition` (create, update, hide, delete, merge), `county` (keyed by name, reaches patients), `importAutoNotes`, `computer`, `computerpref`, `printer`, `language` (batch),
`languagepat` (upsert; the practice's own language goes to a preference), `setOrthoChartFields` (with M-G). They still use the layer's pieces: permission, clean-up, version,
log, signal, event.

### 6.6 The tables that prove the layer

Build these five together, in this order; between them they use every parameter.

| Table | Proves |
|---|---|
| **`contact`** | the **plain** row: one required field, no permission, signal or cache |
| **`site`** | a permission, a signal, an **in-use check** with patients named by reference and not in the text |
| **`equipment`** | unique with blanks ignored, a server-set date, a **dated** delete permission |
| **`quickpastecat` with `quickpastenote`** | **`Crud.Sync`**: two lists in one call, new rows without a key, order by position, one log line, a question |
| **`lettermerge` with `lettermergefield`** | a parent with a child list, and its cascade on delete |

If only three: `contact`, `site`, quick paste. Definitions come right after, as the first table with a hook on every step.

## 7. Program side

**Area.** One `ApiArea.SetupLists` for all of M-A (parts A1 and A2), with a feature `SetupListsArea` listed on `/definitions`; it lands switched off.

**The routing goes in the business method**, one line after the Middle Tier check, for `Sites`, `ZipCodes`, `StateAbbrs`, `Letters`, `Contacts`, `Counties`, `DictCustoms`,
`Equipments`, `LanguageForeigns`, `Certs`, `CertEmployees`, `AutoNoteControls`, `InsPlanPreferences`, `FieldDefLinks.Sync`, `DisplayReports.Sync`,
`DisplayFields.SaveListForCategory`, `DashboardLayouts.SetDashboardLayout`, `Computers`, `ComputerPrefs` and `Printers`.

**Windows that must change**, where a chain of calls becomes one:

| Window | Change |
|---|---|
| F/FormAutomationEdit, F/FormAutomationConditionEdit, F/FormAutomation | no insert at Add; conditions kept in memory; one save (bug 13) |
| F/FormAutoNoteEdit; F/FormAutoNotes | save with the codes; the delete's question from the server's answer; import in one call; Import and dragging need the permission (bug 12) |
| F/FormChartView | view, columns and log in one call: a new `ChartViews.Save(view,listDisplayFields)` |
| F/FormLetterMergeEdit, F/FormPharmacyEdit | the same, with their children |
| W/FrmQuickPaste | Add Category in memory; one save at OK; closing writes nothing (bugs 15, 16) |
| F/FormReqFieldCondEdit | one call for a condition (bug 17) |
| F/FormDefEdit, FormDefEditImages, FormDefEditBlockout; OpenPmsDental/Logic/DefL.cs | the log line and the preference move to the server; `CanHideDef` shows what the server answers. New `Defs.Save`, `Defs.Hide`, `Defs.SetOrder` |
| F/FormDefinitions, `UserControlSetupWizDefinitions` | on closing, `setDefinitionOrder` only for a category that is out of order |
| F/FormBillingTypeMerge, F/FormImageCatMerge | one call |
| F/FormPrinterSetup, `UserControlSetupWizPrinter` | `useSimplePrinterSetup`; the wizard's other `PutForSit` calls, one for each situation, stay single |

**Caches and signals.** Every cached table here keeps its cache, refreshed by today's signal, which the API writes. After its own write the program refreshes that cache at
once, as `DataValid.SetInvalid` does. The windows' `SetInvalid` calls for these types only refresh locally when the area is routed, so the signal is not written twice. Later
the events replace the signals.

**Written with no user action, or before sign-in:**

| What | Today | Routed |
|---|---|---|
| The `computer` row and its printers | in the cache's own read, before sign-in | the cache read stops writing; `recordComputerHeartbeat` right after sign-in adds the row; until then the workstation has no `ComputerNum` and prints to the Windows default |
| Heartbeat, every 3 minutes and at closing | errors swallowed | `recordComputerHeartbeat`; skipped while nobody is signed in; `Stopping` at closing, before the session ends |
| The `computerpref` row, inserted on read | at first use, also on the sign-in screen (zoom) | defaults in memory until sign-in, then `createComputerPref` |
| `ComputerPrefs.Update`, from 17 places | at once | one queue, sent in the background, the last value wins; a failure is logged and dropped: a zoom or a dock position never stops work |
| `ClinicNum` at sign-out (BI/Clinics.cs:282) | direct | before the session is closed |
| `language` phrases (not en-US) | one insert for each phrase shown | collected and sent as `createLanguages`, every 30 seconds while signed in |
| Chart view and certification renumbering when a list is filled | a write | removed: the server keeps the order whole |
| eForm radio button translations, on closing or filling a form | a write | with M-H; until then `setLanguagePat` |

**Written outside the class that owns the table:** `lettermerge` (BI/Defs.cs:681); `definition` (BI/ProcButtons.cs:134 and 15 inserts from 167 to 1820;
BI/ProcedureCodes.cs:901, 958); `automation`, `computerpref`, `quickpastenote` (BI/DatabaseMaintenances.cs:1467, 4065, 9761); `automationcondition`
(BI/AutomationDoNotBillIns.cs:94); `printer` (BI/Computers.cs:121, 154); `dashboardcell` (BI/DashboardLayouts.cs:41-61); `dispsupply` and `equipment` (BI/Providers.cs:958, 962:
the merge builds its statements from a list of columns, so a search for `UPDATE equipment` misses them). F/FormTranslationCat.cs:60 writes such statements only **into a file**
the user exports: not a writer.

**Never routed:** the Central Manager's display fields (its own database). The area is routed only in a process that has a practice session.

## 8. Ties to other areas

| Save here | Other area's tables | Until that area has moved |
|---|---|---|
| S1 with `TpUnearnedType` or `TaskAttachmentCategory`; S11 with `EasyHidePrinters` | `preference` (M-K) | the API writes these three keys in those saves from the first day; Setup > Tasks and the payment preferences, which also set the first two, then write them through the API too |
| S1, image categories | `forksetting` (A2) | the same release: both are M-A |
| S3, billing types | `patient` (M-C), `procedurelog` (M-B), `insplan` (M-F), `preference`, `clinicpref` (M-K), `programproperty` (A2); `dunning`, **already the API's** and written directly today | **the API writes them all in `mergeDefinitions`** from the start: a merge is rare, one short statement for each table, and splitting it could leave half moved. A recorded exception to one writer per table |
| S4, image categories | `document`, `mount`, `sheetfielddef`, `sheetfield` (M-H), `programproperty` (A2) | the same |
| `updateCounty` | `patient.County` (M-C) | the same: one statement, no other rule |
| `deleteAutoNote` | `sheetfielddef` (M-H) | the same, with the Sheets signal (31) |
| S9, ortho chart fields | `orthocharttablink` (M-G) | stays direct, whole, until M-G, because a new field's key is needed for its link: the one part of `displayfield` not routed here |
| S19, report setup | `preference`, `grouppermission` (M-K) | `setDisplayReports` first; the program's own writes after it, and it says what was not saved |
| `deflink` | clinics (M-K), patients (M-C), operatories (M-D) | the parent must exist first, so `setDefLinks` follows the program's own save; each area then takes the links into its save. Recall types are routed already: add `BlockoutDefNums` to `createRecallType` and `updateRecallType` |
| `fielddeflink`, cleared by a field definition's delete | `patfielddef`, `apptfielddef` (A2) | part of A2's delete operations |
| `pharmclinic`, added by a prescription | `rxpat` (M-G) | `createPharmClinic` after the save |
| `languagepat` of eForm fields | `eformfielddef` (M-H) | `setLanguagePat`; a deleted field clears its rows in M-H's operation |
| Combine carriers (M-F); provider merge (M-K) | `automationcondition`; `equipment`, `dispsupply` | these merges stay whole in their own areas. Until those move, the service offers nothing and the program's one statement stays, listed by F0-1 as a known direct writer |
| Database maintenance (three methods, 3.4, 3.6, 3.8) | | not run while the area is routed; the server's checks prevent new cases, and it refuses a second row for a `ComputerName` |
| Definitions added by others (3.1.5) | | by that area's operation; until it moves, `createDefinition` before the program's own write |

## 9. Bugs found

Each entry ends with one of three (owner, 2026-12-22: "avoid fixing bugs twice, but they do need to be fixed in the end"): **Fixed** (in the program, and the API does the
same), **Fixed in the API** (minor, and only in saving code the API's operation replaces: the program is not changed, and the API must do what the entry says), or **Not a
bug**. Port note of the fixes: [BUGS-SETUP.md](../port-notes/BUGS-SETUP.md).

1. **Deleting an auto note can delete other notes' sheet fields.** F/FormAutoNoteEdit.cs:135 looks for a `FieldValue` that contains "AutoNoteNum:1", which "AutoNoteNum:12" also
   does. Compare the whole number. It also sends no Sheets signal.
   **Fixed.** The whole number is read (`AutoNotes.GetNumFromFieldValue`: the value is exactly `AutoNoteNum:{n}`), and the Sheets signal (31) is sent when fields were deleted.
   The API: delete the `sheetfielddef` rows of type InputField whose `FieldValue` is exactly `AutoNoteNum:{n}`.
2. **Deleting a definition writes no log line** (F/FormDefEdit.cs:170, BI/Defs.cs:316), though adding, editing and hiding do. Proposed: "Definition deleted: {ItemName} with
   category: {category description}". After a refusal the window also closes as if it had deleted (`IsDeleted=true`, FormDefEdit.cs:172-179: no `return`).
   The window: **Fixed**, a refused delete shows the reason and stays open; the list keeps the row. The log line: **Fixed in the API**: `deleteDefinition` writes, after a
   successful delete only, DefEdit: "Definition deleted: {ItemName} with category: {category description}".
3. **Definitions can be edited without DefEdit** in the Setup Wizard (`RemoveUnauthorizedWizClasses`, F/FormSetupWizard.cs:250, does not check that page), and an image category
   added from capture setup with Setup alone (ImagingCapture/Settings/CaptureSettingsModel.cs:441). The server asks DefEdit in both.
   **Fixed.** The Setup Wizard leaves its Definitions page out without DefEdit, naming the permission, as it does for its other pages. "New..." in Capture settings asks Setup, then
   DefEdit: "Not authorized for {permission}: no category was created.".
4. **The hide rules are skipped in two windows:** blockout types (no check, FormDefEditBlockout.cs:45) and image categories (only the warning, FormDefEditImages.cs:228). The
   last shown one can be hidden there, though not with the Hide button.
   **Fixed.** Both windows use the hide rules of 3.1.3 when Hidden is newly ticked on an existing row. An image category that is hidden already no longer asks again.
5. **Preferences changed without a Prefs signal:** `TaskAttachmentCategory` (FormDefEditImages.cs:221) and `TpUnearnedType` (FormDefEdit.cs:300). Other computers keep the old
   one.
   **Fixed in the API**: the definition save, and the Hide, that change `TpUnearnedType` or `TaskAttachmentCategory` send Prefs (5) with Defs (14). Also **Fixed** in the image
   category window: the preference is cleared only when the save goes through, not before the name and hide checks.
6. **An image category added by the TigerView bridge is not signalled** (WpfControlsOD/Bridges/TigerView.cs:286 refreshes only its own computer).
   **Fixed in the API**: `createDefinition` sends Defs (14) whoever calls it, the bridge included.
7. **No signal after changing** letters (F/FormLetters.cs), translations (F/FormTranslationEdit.cs) and auto note prompts (F/FormAutoNoteControlEdit.cs; only if the note itself
   is then saved). Other computers keep the old text.
   **Fixed in the API**: every create, update and delete sends its signal: `letter` Letters (17), `languageforeign` Languages (41), `autonotecontrol` AutoNotes (42).
8. **The case of a county's name cannot be corrected:** "smith" to "Smith" is refused as a duplicate (W/FrmCountyEdit.cs:61, `DoesExist` with a case-insensitive column). A
   blank name is accepted.
   **Fixed.** `Counties.GetNameProblem`: a name is refused only when another row (by `CountyNum`) has it, without case or accents, as the column compares; blank or white space:
   "Please enter a county name.".
9. **A word of only punctuation becomes an empty custom word** (F/FormSpellCheck.cs:57-67, 93-102).
   **Fixed.** `DictCustoms.CleanWord` strips as before and gives "" when no letter or digit is left; Add and Edit then say "Please enter a custom word first." Editing a word to an
   empty box still deletes it. The API: refuse a `WordText` without a letter or digit.
10. **Deleting a letter merge leaves its fields** in `lettermergefield` (BI/LetterMerges.cs:254).
    **Fixed in the API**: `deleteLetterMerge` deletes the `lettermergefield` rows of its `LetterMergeNum`, then the letter merge (nothing rolls back).
11. **Deleting a pharmacy leaves its clinic links** in `pharmclinic` (BI/Pharmacies.cs:108).
    **Fixed in the API**: `deletePharmacy` deletes the `pharmclinic` rows of its `PharmacyNum`, then the pharmacy (nothing rolls back).
12. **Auto notes can be moved and imported without the permission:** the picker opened from Procedure Code Edit (F/FormProcCodeEdit.cs:235) and from a sheet's input field
    (F/FormSheetFieldInput.cs:91) leaves Import and dragging on, and neither checks (F/FormAutoNotes.cs:51-60, 147, 253).
    **Fixed.** Import, and dropping an auto note on another category, ask AutoNoteQuickNoteEdit in every use of the window; dropping a category still asks DefEdit.
13. **Cancel in Automation Edit keeps the added, changed and deleted conditions** of an existing automation, and a program that ends while a new one is open leaves an empty
    automation (F/FormAutomation.cs:90).
    **Fixed.** Add inserts nothing; conditions stay in the window's list; Save writes the automation and its conditions together (`Automations.SaveWithConditions`: new ones
    inserted, changed ones updated, those taken out deleted, the others keep their rows). Delete is as before, at once.
14. **Renaming a patient field does not rename its Super Family column:** F/FormPatFieldDefEdit.cs:142-147 changes copies from the cache and never saves them.
    **Fixed.** `DisplayFields.RenamePatField`: every `displayfield` of category SuperFamilyGridCols with a blank `InternalName` and the old name as `Description` gets the new
    name; signal DisplayFields (36) when there was one. Same bug as 3 of part 2.
15. **Quick Paste saves the new order even after Cancel**, and the picker any user opens can write (W/FrmQuickPaste.cs:363-390).
    **Fixed.** Only Save writes, and only for a user with AutoNoteQuickNoteEdit: nothing on Cancel, in the picker, or when the window closes. A category added is kept in memory until
    then. One save of both lists (`QuickPasteCats.SaveWithNotes`), with one log line and one signal when anything changed.
16. **New quick paste notes keep `ItemOrder` 0:** `Sync` inserts copies (BI/QuickPasteNotes.cs:127), so the window's rows never get their keys and the renumbering at closing
    updates row 0. They come first until the window is opened again.
    **Fixed** by the same save: `ItemOrder` is the position in the list as shown, for categories and for notes, new ones included. Up and Down after a deletion no longer move a
    note past others.
17. **A refused second date or age loses the condition:** F/FormReqFieldCondEdit.cs:384 deletes the old rows before the second operator, value and And/Or are checked (390-418).
    **Fixed.** Both values are checked first (`RequiredFieldConditions.GetRangeConditions`, the messages and their order as in 3.9); then the stored rows are replaced once.
18. **Merging image categories updates the wrong column:** `lettermerge.Category`, a letter merge category, instead of `lettermerge.ImageFolder` (BI/Defs.cs:681;
    OpenPmsDentalBusiness/TableTypes/LetterMerge.cs:22-25). Letters keep saving to the hidden category. `mountdef.DefaultCat`, which the in-use check reads, is not moved
    either.
    **Fixed.** The merge moves `lettermerge.ImageFolder` (never `Category`), `mountdef.DefaultCat`, and what else files images in the category: `sheetdef.AutoCheckSaveImageDocCategory`,
    `eformdef.SaveImageCategory`, `eform.SaveImageCategory`, `hl7def.LabResultImageCat`, the preferences `ImageCategoryDefault` and `VideoImageCategoryDefault`, and the folder in
    the fork setting `ClaimAttachImageCats`. Signals Defs, LetterMerge, ToolButsAndMounts, Sheets, HL7Defs, Prefs, Programs. `TaskAttachmentCategory` stays, as the question
    says. A device's category for 16-bit originals (capture setting `RawCategory`) stays too: it is under the capture settings' check and is changed in Capture settings.
19. **A claim tracking status can be deleted while claims' tracking history uses it:** only `securitylog` and `claim.CustomTracking` are counted (BI/Defs.cs:324), not
    `claimtracking.TrackingDefNum`. An insurance payment type chosen in the ERA preferences can be deleted too (BI/Defs.cs:331), though it cannot be hidden.
    **Fixed.** `Defs.Delete` also counts `claimtracking.TrackingDefNum` (31), and the four preferences `Era...PaymentType` that name the type (32); the same refusal.
20. **A remote-desktop client's copied printers lose "virtual" and the file extension:** BI/Computers.cs:121 names four columns; the two left out are NOT NULL without a default.
    **Fixed.** `IsVirtualPrinter` and `FileExtension` are copied too.
21. **Delete on a new, unsaved piece of equipment goes on:** F/FormEquipmentEdit.cs:44 has no `return`; it asks for the permission, then "Delete?", and closes as saved.
    **Fixed.** It closes as cancelled.
22. **An auto note category cannot be dragged under one whose name starts with its own** ("Exam" into "Exam 2"): F/FormAutoNotes.cs:89 compares paths as text.
    **Fixed.** The tree's nodes are compared (`FormAutoNotes.IsSameOrInside`): only the category itself and what is under it are refused.
23. **An insurance plan's billing overrides are lost when plans are merged and left behind when one is deleted:** `InsPlans.ChangeReferences` and `Delete` (BI/InsPlans.cs:1356,
    1288) do not touch `insplanpreference`.
    **Fixed** for the merge: the overrides the kept plan has none of its own for move to it, the others are deleted with the plan. The rows left at a delete: **Fixed in the API**, not in the program: `deleteInsPlan`
    deletes them (bug 5 of [insurance setup](api-insurance-setup.md)).
24. **The Hide button leaves `TpUnearnedType` on the hidden type:** Edit Definition moves the preference (3.1.3, step 5), Hide in the list did not, so prepayments on treatment plans
    went on to a hidden type. **Fixed**: both move it (`DefL.MoveTpUnearnedType`). The API: `updateDefinition` and `hideDefinition` both do it.
25. **Renaming a county saved without a name gives the new name to every patient without a county** (`UPDATE patient ... WHERE County=''`), **and after a refused rename and Cancel,
    Delete deletes the county whose name was typed** (the refused name stayed in the list's row). **Fixed**: patients are updated only when the old name is not blank (spaces only is blank too: the column ignores trailing spaces), and the row
    changes only after the checks. A county without a name can also be deleted: it was refused as used by every patient without a county (`Counties.UsedBy`).
26. **Dragging an auto note writes the whole row**, so a text saved on another computer since the list was filled is undone. **Fixed**: only `Category` is written.
27. **A sheet, or a sheet field, that names an auto note deleted since cannot be opened** (a null reference). **Fixed**: the sheet's field is blank, and the field's window asks for
    another auto note.
28. **"A patient status must be selected." checked the wrong list** in Automation Edit. **Fixed.**

All but the parts marked **Fixed in the API** (2's log line, 5, 6, 7, 10, 11) are in the program; the API reproduces the program as it is now and adds those.

## 10. Questions for the practice's owner

**Answered (owner, 2026-12-22): as recommended**, all of them that were still open ([decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)).

1. **Three categories show a Delete button that always refuses** (Auto Deposit Account, Task Categories, Operatory Types). Recommended: allow deleting an unused one, checking
   `deposit.DepositAccountNum`, `task.Category` and `operatory.OperatoryType`. **Built** in the program ([RULES-B](../port-notes/RULES-B.md), B11): one in use is refused in the words of the other categories.
2. **Lists any user can change today** (ZIP codes, letters, letter merges, pharmacies, contacts, custom words). Recommended: keep them open; the front desk needs ZIP codes and
   pharmacies. The specification follows the program.
3. **Lists with no log line for a change** (sites, counties, pharmacies, automation and most others; the log says at most that a window was opened). Recommended: keep the
   program's lines in this move, and decide on richer ones with M-K.

## 11. Tests

- **Rules, against the direct code and the stand-in API:** each value rule of 3.1.3; each deletable category unused, used and last; each hide check and its words;
  `IsDefinitionInUse`, one case for each column.
- **Service:** the generic layer once for each parameter, with the five tables of 6.6; then one data-driven test over every table's parameters (create, update, stale
  `If-Match`, required, unique, in use, delete, log, signal, event).
- **Round trip** of every column of the 38 tables: colours, flags, enums stored as text (`requiredfield.FieldName`, `requiredfieldcondition.ConditionType`,
  `dashboardcell.CellType`, `computerpref.ComputerOS`), blank and null.
- **Lists:** two computers edit quick paste, the second gets 412 and nothing is lost; a list equal to the default leaves no `displayfield` row; category None is refused.
- **One test for each bug fixed** (section 9), first shown failing on the direct code.
- **Program:** with the area on, any direct write of these tables fails the test; a cancelled Automation, Quick Paste or Required Field edit writes nothing; start, sign-in,
  sign-out and heartbeat with the API away.
- **Keep:** `tests/M202Tests` and `tests/M2EMPTests` (deleting titles), `tests/M2ADJTests` (adjustment percent), `tests/P262ReportsTests` (report layout),
  `tests/LibSpellTests`, `tests/InventoryTests`, `tests/ToothChartHostTests` (Graphics window), and the `UnitTests` that use `Defs`.
