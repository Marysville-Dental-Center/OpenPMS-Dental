# Treatment plans onto the OpenPMS API: inventory and design (API-MIGRATE, track M-E)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0, built 2026-12-23 ([port note MA-ROUTE-TP](../port-notes/MA-ROUTE-TP.md); section 7.1 says what was built and where it differs from the design).
The bugs of section 9 are fixed in the program, or in the API as their line says; the questions of section 10 are answered (owner, 2026-12-22): as recommended.
Sections 1 to 4 were read from the program's code at `45d630055` (line numbers are of that day); section 5 is as the specification `7c43fd0` and the service `db3b082` serve it; what was still to close was read again at `842ec40dd` ([port note](../port-notes/MA-ROUTE-TP.md#to-close-by-the-api)).
Paths: `Business/` is `OpenPmsDentalBusiness/`, `DI/` is `OpenPmsDentalBusiness/Data Interface/`, `Forms/` is `OpenPmsDental/Forms/`, `Modules/` is `OpenPmsDental/Main Modules/`.

## 1. Summary

- Five tables: three live (`treatplan`, `proctp`, `treatplanattach`), one the API alone writes already (`treatplandecline`), one dead (`treatplanparam`). 34 live writers in 15
  saves.
- Few plain rows. Nearly every save also writes `procedurelog` (status, priority, discount) and `procmultivisit`, so this track needs M-B's procedure writes in the service first.
- Hard: (1) `TreatPlans.AuditPlans`, which keeps the plans in step with the planned procedures **each time the module is read**; (2) signing: three signature kinds, a key over
  the plan's contents, two boxes, a PDF of the practice's own sheet; (3) Save TP, which freezes what the user sees, not what is stored.
- The service serves every operation the area needs (section 5.1); what they still do differently from the program is in section 7.1.
- Order: the audit; Edit Treatment Plan (it shares `make_source_active`'s steps); priorities and the note; saved plan and row edits; Save TP; signing; then the four saves shared
  with M-B (discount, Update Fees, Add Procs, Delete); then the maintenance checks.
- The program sends **no refresh signal** for any plan write today, and writes no log line for any change of an active or inactive plan.

## 2. Tables

| Table | Verdict | Why |
|---|---|---|
| `treatplan` | kept | Active, inactive and saved plans. `MobileAppDeviceNum` is dead (its users, `DI/TreatPlans.cs` 39, 90, 687, have no caller): always 0, the column stays |
| `proctp` | kept | The rows of saved plans: copies of text and amounts, never recalculated |
| `treatplanattach` | kept | Procedures on active and inactive plans, each with its priority there |
| `treatplandecline` | kept, no work | Fork table. The API is its only writer (`decline_on_signing`); the program only reads it (`DI/TreatPlanDeclines.cs`) |
| `treatplanparam` | **dead** | Print choices for a removed hosted check-in application: nothing inserts a row (proof below) |

`treatplanparam`: `TreatPlanParams.Insert` has no caller. The one `Delete` (`DI/TreatPlans.cs:729`, in `CreateSheetFromTreatmentPlan`) is reached only from
`ReturnBytesOfTreatPlanPDF`, `Documents.CreateAndSaveTreatmentPlanPDF` and `Documents.CreateAndSaveTreatmentPlanPdfForApi`, which nothing calls.

Dead writers to leave alone, not to route: `TreatPlans.UpdateMobileAppDeviceNum`, `RemoveMobileAppDeviceNum`, `TrySignTreatmentPlan`, `UpdateTreatmentPlanSignatures`,
`TreatPlanAttaches.Update`, `Delete`, `DeleteMany`, and all of `TreatPlanParams`. (`TreatPlans.GetScaledSignature` is live: payment plans and procedures use it.)

What the rough count missed: Merge Patients writes `treatplan.PatNum`, `treatplan.ResponsParty`, `proctp.PatNum` and `treatplanparam.PatNum` through its column list
(`DI/Patients.cs:129, 160-162`); that area is routed already. No other hidden writer was found.

Column facts the service needs:

- Amounts are stored to the cent by `SOut.Double` (`DataConnectionBase/SOut.cs:130`): 15 significant digits, then two decimals, **half away from zero**, never "-0.00".
- `proctp.Descript` is `varchar(255)`; the program requires a blank `sql_mode` (`DI/DatabaseMaintenances.cs:200`), so a longer text is cut at 255 without an error. The signature
  is made over the row as read back.
- `FeeAllowed` -1 means "not billed to insurance": leave it out of totals.
- `ItemOrder` counts from 0 and never changes. `SecUserNumEntry` and `SecDateEntry` are set at insert only; `SecDateTEdit` is the database's.
- "No date" is `0001-01-01`. The program never sets the `DateTP` of an active or inactive plan, so it is `0001-01-01`.

## 3. Writers

Permission "none" means only what opening the screen needs: `TPModule` for the Treatment Plan module, `ChartModule` for the Chart. Log "none" means no security log line. No
writer sends a signal.

### 3.1 `treatplan` (20)

| # | Writer | Called by | Kind | Permission | Log |
|---|---|---|---|---|---|
| T1 | `AuditPlans` inserts the Active plan (`DI/TreatPlans.cs:419`) | section 3.4 | row | none | none |
| T2 | `AuditPlans` inserts "Unassigned" (:441) | section 3.4 | row | none | none |
| T3 | `AuditPlans` makes extra Active plans Inactive (:428) | section 3.4 | rows | none | none |
| T4 | `AuditPlans` deletes an empty "Unassigned" (:519) | section 3.4 | row | none | none |
| T5 | `UpdateTreatmentPlanType` (:22-36) | Family module, section 3.7 | rows | the caller's | none |
| T6, T7 | Insert; changed columns (`Forms/FormTreatPlanCurEdit.cs:298, 301`) | Edit Treatment Plan, Save | row | none | none |
| T8 | `TreatPlans.Delete` (:314) | Edit Treatment Plan, Delete | row | none | none |
| T9 | `SetOtherActiveTPsToInactive` (`DI/TreatPlans.cs:591-608`) | T6/T7 after Make Active | rows | none | none |
| T10 | Changed columns (`Forms/FormTreatPlanEdit.cs:228`) | Edit saved plan, Save | row | section 3.5 | section 3.5 |
| T11 | `TreatPlans.Delete` (:193) after its rows (P5) | Edit saved plan, Delete | row | `TreatPlanEdit` at `DateTP`; not while signed | section 3.5 |
| T12 | Changed columns (`Forms/FormTPsign.cs:496`) | Sign TP, Save | row | `TreatPlanSign` at `DateTP` | section 3.6 |
| T13 | Changed columns for `DocNum` (:519) | Sign TP, Save, after the PDF | row | same | same line |
| T14 | Insert in `CreateArchivedTreatPlan` (`DI/TreatPlans.cs:163`) | Save TP (`Modules/ControlTreat.cs:2296`) | row | none | none |
| T15 | Changed columns for `Note` (`Modules/ControlTreat.cs:2971`) | leaving the note box, the module or the patient; Add Procs | row | saved plan: `TreatPlanEdit` at `DateTP`, not while signed; else none | saved plan, note changed: `TreatPlanEdit`, `Edit TP: <DateTP, short date>`; else none |
| T16 | `UpdateNotes` (`DI/TreatPlans.cs:634`) | Preferences, Treatment Plan General (S15) | SQL, many | the window's | none |
| T17 | Insert (`DI/ProcAddHelper.cs:449`) | Add Procs, when there is no Active plan | row | `ChartModule` | none for the plan |
| T18 | Insert (`Business/Db Multi Table/ChartModules.cs:2055`) | charting a procedure, when there is no Active plan | row | M-B's | none for the plan |
| T19 | Insert (`DI/DatabaseMaintenances.cs:11776`) | Database Maintenance tool "Active TPs" | many | the window's | none |
| T20 | Insert with the old key (:10929) | Database Maintenance, `TreatPlanOrphanedProcTps` | many | the window's | none |

### 3.2 `proctp` (5)

| # | Writer | Called by | Permission | Log |
|---|---|---|---|---|
| P1 | `InsertOrUpdate(new)` for each row (`DI/TreatPlans.cs:213`) | Save TP | none | none |
| P2 | `SetPriorityForTreatPlanProcs` (`DI/ProcTPs.cs:16`), SQL by `TreatPlanNum`, `ProcNumOrig IN` | priority list, saved plan | `TreatPlanEdit` at `DateTP`; disabled when signed | none |
| P3 | Whole-row update (`Forms/FormProcTPEdit.cs:130`) | double click on a saved row, Save | section 3.5 | section 3.5 |
| P4 | `Delete` (:89) | the same window, Delete | section 3.5 | section 3.5 |
| P5 | `DeleteForTP` (`Forms/FormTreatPlanEdit.cs:191`) | Edit saved plan, Delete | as T11 | T11's |

### 3.3 `treatplanattach` (9)

| # | Writer | Called by | Kind |
|---|---|---|---|
| A1 | `Sync` for every plan of the patient (`DI/TreatPlans.cs:515`) | the audit | list per plan |
| A2 | `Sync` in `SyncTreatPlanStatusWithProcs` (:533) | Edit Treatment Plan, Save | list of one plan |
| A3 | `SetPriorityForTreatPlanProcs` (`DI/TreatPlanAttaches.cs:15`) | priority list, active or inactive plan | SQL by `ProcNum IN` |
| A4 | `Sync` for each selected plan (`Modules/ControlChart.cs:801`), then the audit | Chart with Treatment Plans ticked, click on a priority | list per plan |
| A5 | `Procedures.UpdateTpProcPriority` (`DI/Procedures.cs:2299`) | `FormProcEditUpdate` (:1556): only status TP, only the Active plan | list of one plan |
| A6 | `ChartModules.AttachProcToTPs` (`ChartModules.cs:2062`) | charting (`Modules/ControlChart.cs:8354`, `AddProcHelper` :2283), Add Procs | rows |
| A7 | Insert (`DI/DatabaseMaintenances.cs:11783`) | tool "Active TPs" | many |
| A8 | `DeleteOrphaned` (`DI/TreatPlanAttaches.cs:98`), two SQL deletes | Database Maintenance, `TreatPlansInvalid` | many |
| A9 | SQL delete (`DI/DatabaseMaintenances.cs:10887`) | Database Maintenance, `TreatPlanAttachDuplicateProc` | many |

### 3.4 The audit: `TreatPlans.AuditPlans(patNum, treatPlanType)` (`DI/TreatPlans.cs:336-523`)

| Called by | When |
|---|---|
| `TreatmentPlanModules.GetModuleData` (:37) | **every** selection and refresh of the Treatment Plan module, before the plans are read |
| `ControlChart.ModuleSelected` (:4781) | every selection and refresh of the Chart while its Treatment Plans box is ticked |
| `ControlChart` :684, :803, :2098 | after Edit Procedure opened from the Chart's plan grid; after a priority click; when the box is ticked |
| `DatabaseMaintenances.TreatPlansInvalid` (:10851) | for each patient the check found |

`treatPlanType` is Discount when the patient has a `discountplansub` row, else Insurance. It is used only for plans the audit creates.

**Exactly what it does.** It reads first: all the patient's plans, saved ones too; the Active plan (the first with `TPStatus` 1) and the Unassigned plan (the first Inactive plan
whose heading is "Unassigned"); all attachments of all those plans; all procedures with status TP or TPi; the patient's `discountplansub` and `discountplan`. `P` is the set of
procedures that have any attachment, as read.

1. Canadian culture only: a lab procedure without an attachment, whose parent has one, gets one in memory: the plan of the parent's first attachment, priority 0. It counts in
   `P`.
2. Split the procedures. **For the Active plan:** status TP, or `AptNum>0`, or `PlannedAptNum>0`, or attached to the Active plan. **Inactive:** the others.
3. No Active plan and at least one procedure for it: insert one. Heading "Active Treatment Plan", `Note` = preference `TreatmentPlanNote`, status Active, `TPType` as given,
   `SecUserNumEntry` = the user, `UserNumPresenter` 0, no date.
4. Every other plan with status Active becomes Inactive. Its heading is **not** changed here (unlike T9).
5. No Unassigned plan and at least one inactive procedure not in `P`: insert one. Heading "Unassigned", status Inactive, the rest as in step 3.
6. With a discount plan: each Active-plan procedure's amount from `DiscountPlans.GetDiscountPlanProc` (the running total follows the plan's order, by the priorities of step 7; none when
   the plan itself is missing).
7. For each procedure for the Active plan:
   - status becomes TP;
   - in `P`: its attachments to the Unassigned plan go; then, if it is attached to the Active plan, **the procedure's priority becomes the attachment's**, else an attachment is
     added with the procedure's priority;
   - not in `P`: the same attachment is added;
   - `DiscountPlanAmt` becomes step 6's amount, or 0 without a discount plan;
   - `Procedures.Update(new, old)`, which writes only changed columns. When TPi becomes TP it also: sets `AptNum` 0 if that appointment is Complete; runs
     `PayPlanCharges.UpdateAttachedPayPlanCharges`; runs `ProcMultiVisits.UpdateGroupForProc` (which sends its own signal and may change claims between I and W).
8. For each inactive procedure: priority becomes 0, saved the same way. If there is an Unassigned plan and the procedure is not in `P`, an attachment to it is added, priority 0.
9. Attachments whose procedure is not in the TP/TPi list go (completed, deleted, another patient's). Attachments to the Unassigned plan go when the procedure is on any other
   plan.
10. For every plan, saved ones too, the attachments are synchronised to the list: added and deleted.
11. If the Unassigned plan now has no attachment in the database, it is deleted.

The status of a TPi procedure on inactive plans is not changed. Nothing is logged or signalled. When all is in step it writes nothing.

**Why it matters.** Charting, scheduling, Edit Procedure, Set Complete and Delete do not all leave the plans right; they rely on the next reading of the module to repair them.
Until then a completed procedure stays attached, and a priority set in the module (A3) is not on the procedure. A comment in `Business/TableTypes/TreatPlanAttach.cs` accepts that
delay.

**In the API:** one operation, `synchronizeTreatPlans`, called where `AuditPlans` is called today, and the same function run at the end of every API save that can put the plans
out of step. Under the patient's lock it cannot make two Active plans when two workstations open one patient, which the program can. Take the lowest `TreatPlanNum` as "the
first".

### 3.5 Saved plans: editing rules (`FormTreatPlanEdit`, `FormProcTPEdit`)

- Opening checks `TreatPlanEdit` at the plan's `DateTP` (the permission has a date limit; a plan without a date passes when no limit is set, `Security.cs:239-267`). Without it
  all is read-only; with `TreatPlanSign` at `DateTP` the **heading alone** may be changed and saved.
- **Signed** means `Signature` or `SignaturePractice` is not empty: the patient's box or the practice's (bug 6; `TreatPlanSigning.IsSigned`). Then Save, the responsible party, the document's Detach and every text are locked and Clear Signature shows.
  It empties, in memory, both signatures, both typed names, both dates and `SigIsTopaz`, and unlocks the fields; Save writes it. `DocNum` stays. Priorities, rows and the
  module's note are locked with it. Signing is not: the patient can still sign a plan the practice signed first.
- **Delete of a signed plan** is refused with nothing deleted: "Clear the signature first." Cleared in the window but not saved yet: "The signature is cleared when you save. Save
  first, then delete the plan." Signed or cleared elsewhere while the window was open: Save's message.
- Presenter: the picker shows only with `TreatPlanPresenterEdit`; it lists users of the current clinic or not restricted to one; "none" is allowed (0).
- Save's checks, in order: "Header name cannot be empty."; "Please fix data entry errors first." (the date); "Please enter a date first."
- Save writes what changed of: `DateTP`, `Heading`, `Note`, `ResponsParty`, `DocNum`, `UserNumPresenter`, the signature fields. It refuses when the plan
  was signed or cleared meanwhile.
- Log: `TreatPlanEdit`, `Edit TP: <DateTP, short date>`. When the presenter changed to a user, also `TreatPlanPresenterEdit`, `TP Presenter Changed from <old user name, or "null"
  with its quotes> to <new user name>.` A change to none logs nothing (bug 18).
- Delete: `proctp` rows first, then the plan. If rows are still there: `Cannot delete treatment plan because it has ProcTP's attached`. Log: `TreatPlanEdit`, `Delete TP: <DateTP,
  short date>`. The PDF in the patient's images stays; `treatplandecline` rows naming the plan stay (the module then shows an empty "Chose").
- A row: Save and Delete are disabled when the plan is signed or without `TreatPlanEdit` at the plan's `DateTP`. The fee box is read-only without `ProcTPEditFee`. All amounts
  must be numbers ("Please fix data entry errors first."); a blank allowed fee is stored -1.
- A row's log: `TreatPlanEdit`, `Edit proc: <Descript>`; when the fee changed, also `ProcTPEditFee`, `Fee for <ProcCode> changed from <old, two decimals> to <new, two decimals>
  (saved treatment plan)`. Delete: `TreatPlanEdit`, `Delete tp proc: <Descript>`.
- `PatAmt` is typed by hand; nothing recalculates it when another amount changes.

### 3.6 Signing (`FormTPsign`; `Modules/ControlTreat.cs:2344-2405`)

**Before the window opens**, in this order:

1. Not a saved plan: "You may only sign a saved TP, not an Active or Inactive TP."
2. Declined: "The patient declined this plan on <date> and chose <heading>. To offer it again, save the option again." (without "and chose ..." when that plan is gone).
3. `TreatPlanSaveSignedToPdf` on, a patient signature, and the PDF file exists: "Document already signed and saved to PDF. Unsign treatment plan from edit window to enable
   resigning."; the PDF opens and nothing else happens.
4. `DocNum>0` but the file is gone: "Unable to open saved treatment plan. Would you like to recreate document using current information?"

**The key** (`GetKeyDataForSignatureHash`, `DI/TreatPlans.cs:258`) is a plain concatenation without separators:

```
Note + DateTP as yyyyMMdd + SignatureText + SignaturePracticeText + for each proctp row by ItemOrder: Descript + PatAmt as "F2"
```

- "F2" is the .NET Framework's: 15 significant digits, half away from zero, two decimals, "-0.00" written "0.00", with the computer's culture's decimal separator.
- MD5 of the UTF-8 bytes, then `Encoding.ASCII.GetString`: every byte of 0x80 and above becomes `?`. Those 16 characters are the AES-128 key (`GetHashStringForSignature`, :326).
- The signature is AES-128-CBC with an IV of 16 zero bytes and PKCS#7 padding, in base 64 (`Business/UI/SigBox.cs:43`). No points: `""`.
- **Drawn:** the clear text is `x,y;x,y;...` with at most one decimal; `0,0` is the pen lifted. The box in this window is 331 by 79.
- **Electronic** (the box's E-sign button, where the sheet's field allows it): the clear text is `-2147483648,-2147483648;-2147483648,-2147483648;` and then the UTF-8 bytes of
  the text in pairs, `b1,b2;b3,b4`, with -2147483648 for a missing last byte (`Business/UI/SignatureBox.cs:111`). The text is `Digitally Signed by <provider's long description>`,
  or `Digitally Signed by <user name> (UserNum:<n>)` for a user without a provider, then a new line and `Date Signed: <date and time>` (`SignatureBoxWrapper.cs:868`).
- **Topaz:** the pad's own software encrypts, with the 16 characters above as its key data (encryption 2, compression 2). `SigIsTopaz` is one column for two boxes, so it says how
  the **last** box was signed.

**How it is checked later** (`Business/UI/SignatureBoxWrapper.cs:339-402`; used by this window, by the sheet, `Business/SheetFramework/SheetDrawingJob.cs:1731`, and by classic
print): the key is built again from the plan as it is now and tried three ways: every `\r\n` as `\n`; as it is; every line end as `\r\n`. The signature is valid if one opens it
to points or to an electronic text; if none does, the other kind (Topaz or drawn) is tried. So a change of the note, the date, a typed name, a row's description or a row's
patient amount makes both signatures invalid. An invalid signature shows "Invalid Signature" and prints blank; nothing is written. The heading, a row's priority, fee and
insurance amounts are not covered.

**Save**, in order:

1. A changed Topaz box whose 32-bit helper is gone: its message, nothing written.
2. `SignatureText` and `SignaturePracticeText` from the two text boxes, each only when the user changed it. When a changed name changes the key,
   the signature not made again is stored again under it (its date stays); refused for a pad's signature this computer cannot read.
3. Patient box changed: `Signature` under the new key, `SigIsTopaz`, `DateTSigned` = the database's time.
4. The sheet has a practice box and it changed: `SignaturePractice`, `SigIsTopaz`, `DateTPracticeSigned`.
5. The changed columns of `treatplan` (T12).
6. With `TreatPlanSaveSignedToPdf`: if a signature is present and it changed, or there is no `DocNum`, the PDF is made and filed (section 3.8) and the first document's number
   stored (T13). If `DocNum` names a file that is gone: "Cannot find saved copy of signed PDF, would you like to resave the document?"
7. Log: `TreatPlanEdit`, `Sign TP`; for a box signed after Change User, followed by `, signed by <user name> after a change of user` and, for a domain sign-in, ` (domain
   authentication)`; the patient's box first.

A box may be restricted to providers (`SheetField.IsSigProvRestricted`): its signer must have a `ProvNum`. Signing in the program does **not** decline the other options or change
the Active plan.

### 3.7 Insurance changes that rewrite plans

- `UpdateTreatmentPlanType` sets `TPType` of every active and inactive plan to Discount or Insurance. Callers: `Modules/ControlFamily.cs:347` (discount plan dropped in its
  window), :2834 (added or changed), :2949 (insurance added). The two other places that drop a discount plan (the menu, and the
  automatic drop) call it too. Saved plans keep their type.
- The type decides which columns the module shows ("DPlan", or Pri Ins, Sec Ins and Allowed; `Modules/ControlTreat.cs:568`), and the sheet gets it.
- Discount plan changes also write `procedurelog.DiscountPlanAmt` (`DiscountPlanSubs.UpdateAssociatedDiscountPlanAmts`, in priority order): M-F's save, M-B's table. The next
  audit writes the same column.
- Insurance changes recompute `claimproc` (claims area, routed). No insurance change touches `proctp`.

### 3.8 The PDF (`ControlTreat.SaveTPAsDocument`, `Modules/ControlTreat.cs:2409-2487`)

Print TP and Email TP call it too, with `isSigSave` false. The categories are the visible image categories whose `ItemValue` contains `R`, one copy in each. Only for a signature,
with none marked and the preference on, the first visible category; with none visible: "Unable to save treatment plan because all image categories are hidden." For each copy: a
`document` row is inserted empty; its name is `TPArchive<DocNum>`, with `x` added while that file exists; the file is copied to the patient's folder; the row is updated
(`ImgType` Document, `DateCreated` now, `PatNum`, `DocCategory`, `Description` = the name, `FileName` = the name and `.pdf`). The PDF is the practice's own Treatment Plan sheet,
with its tooth chart picture and the module's tick boxes, drawn by the program. `document` belongs to M-H.

## 4. Saves

Each becomes one call. "Lock" below is a named lock for the patient, the one `signPatientMeTreatmentPlan` takes (`opms_tp_choice_{PatNum}`), so a tablet and a desk never write
one patient's plans at once.

| # | Save | Writes, in order | Operation |
|---|---|---|---|
| S1 | Module read (Treatment Plan, Chart) | section 3.4 | `synchronizeTreatPlans` |
| S2 | Edit Treatment Plan, Save (new, existing, Make Active) | T6 or T7; A2; if made Active T9; if Active: `Procedures.SetTPActive`, `ProcMultiVisits` | `createTreatPlan`, `saveTreatPlanEdit` |
| S3 | Edit Treatment Plan, Delete | T8 | `deleteTreatPlan` |
| S4 | Save TP | T14, P1 | `saveTreatPlan` |
| S5 | Sign TP, Save | T12, `document` rows and files, T13 | `signTreatPlan` |
| S6 | Edit saved plan, Save | T10 | `updateTreatPlan` |
| S7 | Edit saved plan, Delete | P5, T11 | `deleteTreatPlan` |
| S8 | A saved row, Save and Delete | P3; P4 | `updateProcTP`, `deleteProcTP` |
| S9 | Priority: the module's list; the Chart's list | A3 or P2, then the audit; A4, then the audit | `setTreatPlanPriorities` |
| S10 | The module's note box | T15 | `updateTreatPlan` |
| S11 | Discount | `procedurelog.Discount`, a log line for each | `setProcedureDiscounts` (with M-B) |
| S12 | Update Fees | `claimproc`, `procedurelog` | `updateTreatPlanFees` (with M-B) |
| S13 | Add Procs | T17; `patient.DateFirstVisit`; then for each: `procedurelog`, note, estimates, A6 | `addTreatPlanProcedures` (with M-B) |
| S14 | Delete button or key on the Active plan | `Procedures.Delete` for each, log lines, recalls | `deleteTreatPlanProcedures` (with M-B) |
| S15 | Preferences: default note changed, "Would you like to change them now?" answered Yes | T16, then the preferences | `replaceTreatPlanNotes` |

Not saves of their own: T5 goes with the insurance save (section 8); T18, A5 and A6 are part of M-B's create and update of a procedure; T19, T20 and A7 to A9 are maintenance
(section 5.1).

**S2 in detail** (`Forms/FormTreatPlanCurEdit.cs:257-305`, `DI/TreatPlans.cs:526-552`)

1. Check: "Header name cannot be empty." The Unassigned plan cannot be saved unless Make Active was pressed.
2. Make Active: heading "Unassigned" or "Inactive Treatment Plan" becomes "Active Treatment Plan" (the user may then type another); status Active; every TP/TPi procedure with
   `AptNum>0` or `PlannedAptNum>0` joins the plan.
3. The plan: `Heading`, `Note`, `UserNumPresenter` **0**, `TPType` from the box, `TPStatus`.
4. Attachments: those of the chosen procedures keep their priority; new ones get priority 0; this plan's others are deleted.
5. If just made Active: every other Active plan becomes Inactive; its heading "Active Treatment Plan" becomes "Inactive Treatment Plan".
6. If the plan is Active: the patient's other TP procedures become TPi and this plan's TPi ones TP (`Procedures.SetTPActive`, `DI/Procedures.cs:2058`: SQL, no log, no other
   effect); `ProcMultiVisits.UpdateGroupForProc` with TP for this plan's procedures and TPi for every other procedure that was attached to one of the patient's plans when the
   window opened.
7. A procedure on an appointment cannot be taken off an Active plan: "Not allowed to move procedures to Available Procedures that are attached to an Appointment." (or "a Planned
   Appointment."). The window says it once and skips the procedure; the API refuses a save whose `ProcNums` lacks such a procedure.

The service's `make_source_active` (`crates/core/src/treatplans.rs`) is steps 2 to 6 for one case, except that it leaves alone the multi-visit entry of a procedure no longer TP
or TPi, where the program sets TPi. Move the steps to one function both call; keep the service's way there and record it as a bug fix.

**S9 in detail** (`TreatPlans.SetPriorityForProcs`, `DI/TreatPlans.cs:555`). Active or inactive plan: the attachments. Saved plan: `TreatPlanEdit` at the plan's date, else
nothing is written; then the rows by `ProcNumOrig`. Priority 0 is "no priority". The list is disabled for a plan with a patient signature. On the Active plan the procedure's own
priority follows only in the audit, so the operation ends with it.

**S11 in detail** (`Modules/ControlTreat.cs:2766`, `Forms/FormTreatPlanDiscount.cs:31`)

- Permission: `AdjustmentCreate` today, for the adjustment type in preference `TreatPlanDiscountAdjustmentType` (with `AdjustmentTypeDeny`); not a treatment plan permission.
- Refusals: "You can only create discounts from a current TP, not a saved TP."; "There are no procedures selected in the treatment plan. Please add to, or select from, procedures
  attached to the treatment plan before applying a discount"; "Percent is invalid. Please enter a valid number to continue." There is no range check: any number, negative too.
- One already has a discount: "One or more of the selected procedures has a discount value already set.  This will overwrite current discount values with a new value.  Continue?"
  The window asks; the API needs `Overwrite`.
- `Discount` = `ProcFee` times percent / 100 (`ProcFee`, not times the units), to the cent. Percent 0 clears it. Procedures of ortho cases are skipped: "Procedures attached to
  ortho cases cannot have discounts. Procedures skipped: <n>".
- For each changed procedure, `TreatPlanDiscountEdit`, one line, with two spaces after the code, the date and the fee's full stop: `Discount created or changed from Treat Plan
  module for procedure: <code>  Dated: <ProcDate>  With a Fee of: <$fee>.  Attributed a <percent> percent discount, changing the discount value from <$old> to <$new>`.

**S12 in detail** (`Modules/ControlTreat.cs:2161-2229`). It asks "Update the fees and insurance estimates of all this patient's treatment planned procedures, on every current
treatment plan, to the current fees?" and works on **every** TP and TPi procedure of the patient. For each, in the module's order: the fee from `Procedures.GetProcFee`; the estimates recomputed (no history,
`isInitialEntry` false); `DiscountPlanAmt`; `TaxAmt`; the procedure saved if one of the three changed. A saved plan: "The update fee utility only works on current treatment
plans, not any saved plans." No permission check, no log.

**S13 in detail** (`ProcAddHelper.AddToActivePlan`, `DI/ProcAddHelper.cs:406`). All entries are checked first and every problem is listed. The plan must be the patient's current
Active plan: "The treatment plan no longer exists.", "The treatment plan belongs to another patient.", "Procedures can only be added to the Active treatment plan." No plan yet:
one is made as in the audit's step 3. Log for each procedure: `ProcEdit`, `<code>, tooth <n>, teeth <range>, <surfaces>, <$fee>, treatment planned from the Treatment Plan
module.` (parts that do not apply are left out). The auto code question after it stays a window step.

**S14 in detail** (`DI/TreatPlanProcDelete.cs`). Only the Active plan: "Procedures are deleted from the active treatment plan. A saved plan is a record and does not change." The
whole selection is refused for an appointment type's required procedure, or an appointment that would be left empty (`ApptsRequireProc`: "At least one procedure must be attached
to the appointment."). Then each procedure is deleted or skipped with the first reason that applies: not TP/TPi or locked; ortho case; `ProcDelete` at `DateEntryC`; the last of a
preauthorization; a payment split; `Procedures.ValidateDelete`. The answer needs the deleted keys, the count for each reason and the refusal texts, from which `GetSkippedMessage`
words the message. Log for each: `ProcDelete`, `<code> (<status>), <$ProcFee>`. The served `deleteProcedure` is for one procedure: it lacks the whole-selection rules, refuses a
procedure of a multi-visit group (the program deletes it and mends the group), and logs the fee times the units.

## 5. Operations

### 5.1 The list

| Operation | State | Notes |
|---|---|---|
| `listTreatPlans`, `getTreatPlan`, `listProcTPs`, `getProcTP`, `listTreatPlanAttaches`, `getTreatPlanAttach` | served | `TreatPlan` has `DateTDeclined` and `TreatPlanNumChosen` |
| `saveTreatPlan` | served, with `Rows` | 5.3 |
| `signTreatPlan` | served, with both boxes | 5.4 |
| `createTreatPlan` | served | S2, with `ProcNums` and `MakeActive` |
| `updateTreatPlan` | served | S6, S10, with `ClearSignatures` |
| `deleteTreatPlan` | served | S3, S7. 409 for an Active plan: "Cannot delete active treatment plan."; for a saved plan that is signed, by the patient or the practice: "Clear the signature first." |
| `updateProcTP`, `deleteProcTP` | served | S8 |
| `createProcTP`, `createTreatPlanAttach`, `updateTreatPlanAttach`, `deleteTreatPlanAttach` | specified, not served | Not needed by the program; see below |
| `synchronizeTreatPlans` | served, without `SetType` | S1 |
| `saveTreatPlanEdit` | served | S2 |
| `setTreatPlanPriorities` | served | S9 |
| `discountProcedures`, `updateTreatPlanFees`, `createProcedures`, `deleteProcedures` | served | S11 to S14: the procedures area's operations, which [MA-ROUTE-PROC](../port-notes/MA-ROUTE-PROC.md) calls |
| `replaceTreatPlanNotes` | served | S15 |
| `runTreatPlansMaintenanceCheck` | served | T19, T20, A7 to A9 |

The four row operations the program does not need would put the plans out of step if served one row at a time: serve them only when another client asks, each ending with the
audit.

Requests and answers as they were designed; the specification has them as served (the four of the procedures under their own names above, the checks under `/treatplans/MaintenanceCheck`). All are `POST` with `Idempotency-Key` and hold the patient's lock; 422 and 409 answer in the program's words above.

- **`synchronizeTreatPlans`**, `/treatplans/Synchronize`: `{PatNum, SetType: false}`. Runs section 3.4; `SetType` runs `UpdateTreatmentPlanType` first (until M-F's saves do it
  themselves). Answers `{Changed, ActiveTreatPlanNum, UnassignedTreatPlanNum}`. Permission `TPModule` or `ChartModule`. It is called at every module opening, so when nothing is
  out of step it must only read.
- **`saveTreatPlanEdit`**, `/treatplans/{TreatPlanNum}/Edit`, `If-Match`: `{Heading, Note, TPType, MakeActive, ProcNums}`; `ProcNums` is the whole list. 422 for a procedure that
  is not the patient's TP or TPi, or a scheduled one left out of an Active plan. 409 for a saved plan, and for "Unassigned" without `MakeActive`. Runs S2, then the audit; answers
  the plan.
- **`setTreatPlanPriorities`**, `/treatplans/Priorities`: `{PatNum, Priority, Plans: [{TreatPlanNum, ProcNums}]}`. `Priority` is null or a `TxPriorities` definition. Every plan
  is checked before the first write; a signed saved plan is 409. Then the audit, when a plan is Active or Inactive.
- **`setProcedureDiscounts`**, `/procedurelogs/Discounts`: `{ProcNums, Percent, Overwrite}`; answers `{Changed, SkippedOrtho}`, both lists of `ProcNum`; 409 `has_discount`
  without `Overwrite`.
- **`updateTreatPlanFees`**, `/treatplans/UpdateFees`: `{PatNum}`; answers the procedures changed.
- **`addTreatPlanProcedures`**, `/treatplans/AddProcedures`: `{PatNum, TreatPlanNum or null, Priority, DateTP, Entries: [{CodeNum, ToothEntry, SurfEntry}]}`; answers the plan,
  whether it was created, and the procedures.
- **`deleteTreatPlanProcedures`**, `/treatplans/{TreatPlanNum}/DeleteProcedures`: `{ProcNums}`; answers `{Deleted, Skipped: [{ProcNum, Reason, Detail}]}`; a refusal of the whole
  selection is 409.
- **`replaceTreatPlanNotes`**, `/treatplans/ReplaceNotes`: `{NoteOld, NoteNew, CountOnly}`; answers `{Count}`. It matches active and inactive plans whose note equals `NoteOld`,
  with every `\r` removed on both sides (`GetNumsByNote`, `DI/TreatPlans.cs:619`). Permission `Setup`. The lock here is one for the operation, not a patient's.
- **`runTreatPlanMaintenance`**, `/treatplans/Maintenance`: `{Check, Fix, Verbose}`, `Check` one of `TreatPlansInvalid`, `TreatPlanAttachDuplicateProc`,
  `TreatPlanOrphanedProcTps`, `CreateMissingActiveTPs`; answers `{Log, Count}`. Rules and texts: `DI/DatabaseMaintenances.cs:10831-10937, 11741-11786`. A plan made for orphaned
  rows has heading `MISSING TREATMENT PLAN`, note `This treatment plan was created by Database Maintenence because of orphaned proctps.` (spelt so), status Saved, no date, the
  old key.

### 5.2 Where the specification or the service differed from the program

Read on 2026-12-22, before the operations were built. The service now does what the program's column says; what is left is in section 7.1.

| Point | Specification or service | Program (right) |
|---|---|---|
| Create, edit, delete an active or inactive plan | `TreatPlanEdit` | none beyond `TPModule` (or `ChartModule` from the Chart) |
| `saveTreatPlan` | `TreatPlanEdit` | `TPModule`. A patient-facing client's account must then not hold `TPModule`: such a client never saves a plan |
| Edit a saved plan | `TreatPlanEdit` | the same **at the plan's `DateTP`**; `TreatPlanSign` at `DateTP` for the heading alone; a new presenter needs `TreatPlanPresenterEdit` |
| Change what a signature covers | "clears the signature" | refused while signed; the client clears it in the same save: `ClearSignatures: true` empties both signatures, names, dates |
| `updateProcTP`: `ProcTPEditFee` | for all amounts | for `FeeAmt` only |
| Delete an inactive plan | silent on attachments | only the plan; its attachments are left behind (bug 9): delete them, then run the audit |
| `createProcedure` | "attached to the patient's active treatment plan" | the Chart attaches to **every selected plan** with a priority, and the status is TPi when none is Active: M-B's request needs `TreatPlanNums`, `Priority` |

### 5.3 `saveTreatPlan` against Save TP

What the program copies (`Modules/ControlTreat.cs:2240-2296`, `DI/TreatPlans.cs:161-246`), in this order:

- **The plan:** the heading (the source's; with `TreatPlanPromptSave` typed by the user, proposed with ` (n)` until no saved plan has it; empty is refused with "Heading Name
  cannot be empty."; not trimmed), `DateTP` today, the source's `Note` and `TPType`, the patient's `ResponsParty`, presenter = the user, no document.
- **The rows:** the selected ones in the grid's order, or all when none is selected; subtotal rows are skipped; `ItemOrder` from 0. From the **procedure as it is now**:
  `ProcNumOrig`, tooth, surfaces, code. From the **attachment**: priority, 0 when it is gone. From the **screen**: description, all amounts, prognosis, diagnosis, abbreviation,
  provider, `DateTP`, clinic. A procedure completed a moment ago is still saved.
- There is no permission check, no log line and no PDF. With eCW's tight or full mode, duplicate procedures on its appointment are refused before, and an HL7 message with a PDF
  follows; both stay the program's.

The service's column is as it was before `Rows`; without them it now does these as the program does.

| Point | Service before | Program |
|---|---|---|
| Amounts | the stored estimates, always with maximums and deductibles | the screen's: "Use Ins Max and Deduct" off takes `BaseEst` and drops the estimate notes; the date picker may show another day |
| Rounding to the cent | `estimates::round2`: a tie goes to the even cent | half away from zero (section 2): 61.725 is saved 61.73, not 61.72 |
| Order | preference `TreatPlanSortByTooth` | the same for the amounts since 2026-12-27; the workstation's own choice (Sort tab), which starts from the preference, moves the rows only ([READS-TP](../port-notes/READS-TP.md), 1.6) |
| Discount plan | the stored `DiscountPlanAmt` | computed in the plan's order; the row ends ` - Frequency Limitation` or ` - Over Annual Max` |
| Frequency reason | missing | ` - <reason>` from `TpFrequencyReason` (`TreatmentPlanModules.FrequencyReason.cs`), for a patient without a discount plan |
| "Estimated as of" | status Scheduled only; also for a past appointment | none for a past appointment (estimated as of today); the old ASAP status counts; compared with the picker's date |
| Tooth, sextant | as stored | `Tooth.Display`, `Tooth.GetSextant` with `UseInternationalToothNumbers`; Canadian surface letters |
| Procedures | only those still TP or TPi | the selected ones, whatever they are now |

**Decision: the client sends what it shows.** `saveTreatPlan` gains `Rows`, in order: `{ProcNum, Descript, FeeAmt, PriInsAmt, SecInsAmt, Discount, PatAmt, Prognosis, Dx,
ProcAbbr, FeeAllowed, TaxAmt, ProvNum, DateTP, ClinicNum, CatPercUCR}`. The API checks that each `ProcNum` is the patient's, takes tooth, surfaces, code and priority itself as
above, and rounds as the program does. So the saved plan is what the user and the patient saw. Without `Rows` it works as today for other clients, with the differences of the
table fixed there too, because a patient reads those plans beside the program's. `Heading` is stored as sent; only a blank one is refused.

### 5.4 `signTreatPlan` against Sign TP

The service's key, hash and encryption (`crates/core/src/tpsig.rs`) are the program's, golden values included. Its amounts format the exact double; since stored amounts are whole
cents the text is the same. The differences before it was built out; it now does what the third column says, but for the points of section 7.1:

| Point | Service before | Needed |
|---|---|---|
| Declined plan | signs it | refuse: 409 `declined`, in the program's words |
| Signature kinds | drawn only | also **electronic** (`Digital: true`; the API makes section 3.6's text from the signer) and **Topaz** (below) |
| Boxes | one signer a call | both in one call, `Patient` and `Practice`, each optional, each with its name and its signature or `Clear`: the window saves both, and the key holds both names |
| The other signature when a name changes | stored again under the new key; a Topaz one is kept and becomes invalid | keep the re-encryption (as the program, section 9, 2); with a Topaz one: 409 `other_signature_topaz`, unless the names stay the same |
| Opening the stored signature | the note as it is | the three line-end forms, as the program; else a valid older signature stays under the old key and becomes invalid |
| No typed name sent | keeps the stored one | right (as the program) |
| Restricted box | not checked | `IsSigProvRestricted` on the sheet's field: a signer without a `ProvNum` is refused, 403 |
| Signer | the acting user | `SignerUserNum` for Change User, vouched for by the client that signed that user in, as for its own user; section 3.6's text goes on the log line |
| Clearing | date back to `0001-01-01` | right (as the program) |
| Archive: when | only while the plan has no copy | also a new copy, and `DocNum` to it, when a signature changed: today a plan cleared and signed again keeps the **old** PDF |
| Archive: where | the forms settings' category, else `R`, else the first | for the program's signing: every visible category with `R`, else the first (section 3.8) |
| Archive: what | the API's own page | for the program's signing: the practice's sheet, sent by the program as `Pdf` (base 64; checked to be a PDF; size bound) |

**Topaz.** The request carries the pad's string and `KeyText`, the 16 characters the pad was given (base 64). The API computes the key of the plan as this save leaves it and
refuses (409 `plan_changed`) when `KeyText` differs, since it cannot open the string itself; then it stores the string as it is and `SigIsTopaz` true.

**Order in the API:** lock; read the plan and compare it with `If-Match`; every check; the keys; the update that already compares the old signatures, names and note; the files
and `document` rows; `DocNum`; the log; signal and events. A copy that cannot be filed never undoes the signature: 200 with `ArchiveProblem`, which the program shows, and Sign TP
offers "recreate" next time as today. The program draws the sheet with the new signature **before** the call: it has the signature in memory and the sheet prints only the day, so
one call is enough.

**The patient's choice** (question 1, answered yes): a patient's new signature declines the other open options and makes the source plan Active in `signTreatPlan` itself, so also at the desk. What of it could
not be done is in `ChoiceProblem` of a 200: the plan is signed, the program shows the text and never asks for the signature again.

## 6. Generic or by hand

| Table | Generic layer | By hand |
|---|---|---|
| `treatplan` | nothing whole; `updateTreatPlan` can use its If-Match, field mapping and events | all writes: status, date-limited permissions, signed rule, two log lines |
| `proctp` | update and delete, with the hooks below | create (only through `saveTreatPlan`) |
| `treatplanattach` | reads only | every write goes through S2, S9, the audit and M-B |
| `treatplandecline` | none | already written by the service |
| `treatplanparam` | none | no API |

`proctp` parameters: permission `TreatPlanEdit` **at the parent plan's `DateTP`**; 409 `plan_signed` while the parent is signed; `ProcTPEditFee` when `FeeAmt` changes; no
required field; no in-use check; section 3.5's log lines; signal `TPModule` (section 7); the parent, patient, `ProcNumOrig` and `ItemOrder` read-only (the specification lets
`ItemOrder` change: it must not, the signature depends on it).

## 7. Program side

**Area.** `ApiArea.TreatmentPlans`, off until the service lists every operation of 5.1 the program needs. It cannot be switched on before M-B's area, because S2, S9 and the audit
write `procedurelog`.

**Routing, in the business classes:**

| Method | Goes to |
|---|---|
| `TreatPlans.AuditPlans` | `synchronizeTreatPlans`; its callers do not change |
| `TreatPlans.UpdateTreatmentPlanType` | the same with `SetType`, until M-F's operations do it |
| `TreatPlans.CreateArchivedTreatPlan` | `saveTreatPlan` with `Rows` |
| `TreatPlans.SetPriorityForProcs` | `setTreatPlanPriorities` |
| `TreatPlans.GetNumsByNote`, `UpdateNotes` | `replaceTreatPlanNotes` (count, then replace) |
| `ProcTPs.Update`, `Delete` | `updateProcTP`, `deleteProcTP` |
| `ProcAddHelper.AddToActivePlan`, `TreatPlanProcDelete.Delete` | `addTreatPlanProcedures`, `deleteTreatPlanProcedures` |
| `Procedures.UpdateTpProcPriority`, `ChartModules.AttachProcToTPs` | nothing: M-B's `updateProcedure` and `createProcedure` do them |

**Windows whose save is split today and must become one call** (new business methods, so the logic leaves the window):

- `FormTreatPlanCurEdit`, Save: the plan, whether it is made Active, and the procedures, in one method. The window works on its own copy of the plan.
- `FormTreatPlanEdit`, Save and Delete: one method each; the log lines move into them.
- `FormTPsign`, Save: both boxes and the PDF in one method; `SaveTPAsDocument` split into "make the PDF" and "file it". Its key is built with the computer's culture; the API uses
  `.`, so with the area on the program builds it invariantly, and a computer with a decimal comma keeps reading older signatures by also trying its own culture.
- `FormTreatmentPlanDiscount` Save, `ControlTreat.ToolBarMainUpdate_Click` and `ControlTreat.UpdateTPNoteIfNeeded`: one method each.
- `ControlChart.listPriorities_MouseClick`: plan and procedure pairs, as `TreatPlanAttaches.UpdatePriorities` takes them.

**When the API is away.** Reading must go on: the audit's failure goes to the API log and the module shows the plans as stored, with one line saying that they could not be
brought up to date and that changes are not available; no message box, because the audit runs at every refresh. Every save shows the refusal and keeps its window open. The note
box keeps its text and tries again at the next leave.

**Someone else's change.** Windows read the database directly until reads move, so they have no ETag. As in [api-rows.md](api-rows.md): read the plan from the API, compare it
with the one the window loaded, and send with that ETag; on a difference reload with "changed by someone else". It matters most here: a patient may sign on a tablet while the
plan is open at the desk (bug 5).

**Signals and events.** Another workstation sees a change today only when it refreshes the module. The API sends the `TPModule` signal with the patient's number after S2 to S10
(it does so already when a patient's signature changes the Active plan), and the program refreshes the module if it shows that patient: an improvement to record, not today's
behaviour. **The audit sends no signal**: the refresh it causes would run the audit again. The program is ready for more of these signals (section 9, 17).

**Caches.** None of these tables is cached. `ProcMultiVisits` is; its own signal covers S2 and the audit.

**On a timer or at start-up:** nothing. The audit at each module reading is the hidden writer, and the module's note is written when the user changes patient or module
(`Modules/ControlTreat.cs:234, 252`).

**SQL outside the classes:** only `DI/DatabaseMaintenances.cs:10887`, besides `tools/SyntheticData` and the test helpers, which keep writing directly.

**Estimates.** Computed and written by the API already: `ClaimEstimatesRouted.SaveTreatPlanEstimatesShown` calls `recomputeClaimEstimates` for the Active plan dated today, in the
plan's order (`Cumulative`, `History`; a scheduled procedure as of its appointment). Inactive plans and other dates are shown, never stored. This area adds no estimate write;
that call must stay **after** the audit.

### 7.1 As built, switched off (MA-ROUTE-TP, 2026-12-23)

The code is in `OpenPmsDentalBusiness/Api/TreatPlans`; every table, save, method and test is in the [port note](../port-notes/MA-ROUTE-TP.md). Different from the design above:

- **The audit** never throws. When it fails, the list of plans says so in its title ("not up to date, changes are not available now") and the module shows the plans as they are stored.
- **`UpdateTreatmentPlanType`** does nothing when insurance setup is routed too: the API sets the type with the coverage. Else it calls `updateTreatPlan` for each plan of the other type.
- **`FormTreatPlanCurEdit`, `FormTreatPlanEdit`, `FormProcTPEdit` and `FormTPsign`** keep their direct code; the routed save is one call beside it.
- **A computer with a decimal comma**: signatures of the API are bound to amounts with a point. `TreatPlanSigning.FillSignature` tries the computer's own form first, then the API's; it is used wherever a plan's signature is
  shown or printed, also with the area off, since the website and the tablet sign that way already.
- **Change User in Sign TP** signs the other person in to the API for the window, as the procedure windows do; the log line and the box's rules go by them.
- **What someone else changed**: a save compares only what it writes, and the signatures, with what its window read. The plan's procedures are saved as a whole list, as before: one that was put on the plan elsewhere meanwhile
  comes off.

**Save TP, field by field** (`TreatPlans.CreateArchivedTreatPlan` against `rows_shown` and `treatplans::save` of the service):

| Column | The program | The API |
|---|---|---|
| `Heading` | as typed | the same |
| `DateTP`, `SecDateEntry` | today, by the workstation; by the database | the same (`DateTP` of the request, at most a day from the server's; else refused) |
| `Note`, `TPType` | the plan's, as the module shows it | the plan's, as stored now (the note box is saved before) |
| `ResponsParty` | the patient's, as the module read it | the patient's, as stored now |
| `UserNumPresenter`, `SecUserNumEntry` | the user | the same |
| rows | the selected ones in the grid's order, `ItemOrder` from 0, subtotals left out | the same, at most 10,000 |
| `ProcNumOrig`, `ProcCode`, `ToothNumTP` | of the procedure as it is now | the same |
| `Surf` | the same, a lingual Class V as `L5` | the same but for a **lingual Class V, which shows as the other lingual surfaces** until the service reads `proclingualclassv` |
| `Priority` | of the plan's link, read just before; 0 when it is gone | the same, read in the save |
| `Descript`, `Prognosis`, `Dx`, `ProcAbbr` | as shown, cut at the column's length | the same; the program cuts a `ProcAbbr` before it sends it |
| `FeeAmt`, `PriInsAmt`, `SecInsAmt`, `Discount`, `PatAmt`, `FeeAllowed`, `TaxAmt`, `CatPercUCR` | as shown, stored to the cent, half away from zero | the same |
| `ProvNum`, `DateTP`, `ClinicNum` | as shown | the same |
| a procedure deleted since the module was read, or linked twice | saved | the same |

**Every difference from the program**, each with its verdict (a bug of section 9, a decision of the owner, or to close by the API), what the API still has to close, and what is to be tried against the real service before the area
is switched on are in the port note: [differences](../port-notes/MA-ROUTE-TP.md#every-difference-from-the-program), [to close](../port-notes/MA-ROUTE-TP.md#to-close-by-the-api),
[to try](../port-notes/MA-ROUTE-TP.md#before-the-area-is-switched-on).

## 8. Ties to other areas

| Save | Other area | Until both have moved |
|---|---|---|
| The audit, S2, S9: `procedurelog` (status, priority, `DiscountPlanAmt`, `AptNum`), `procmultivisit`, payment plan charges | M-B, M-J | This area waits for M-B in the service. The API writes the columns itself; payment plan charges through the function M-B builds |
| A5, A6, T18: attachments and the Active plan written by a procedure's save | M-B | M-B's operations take plan numbers and priority from the start and write these two tables in the API, even if this area is switched on later |
| S11 to S14 | M-B, M-J (adjustment types), M-D (appointment texts), M-C (first visit date), recalls (served) | Built with M-B; listed here because the buttons are this module's |
| S5: `document` and files | M-H | `signTreatPlan` files its own copies, as it does today. Print TP's and Email TP's copies stay with M-H |
| T5: `TPType` | M-F | `synchronizeTreatPlans` with `SetType` after the insurance save; then part of M-F's operations |
| S15: preferences | M-K | The plans first, then the preferences, as today. After a failure the preferences are not saved, so the question comes again |
| Merge Patients | routed | Nothing; `treatplanparam` stays in its list |
| Scheduling releases, forms, predeterminations | the service's | They read `signable`, `signed_procs`, `declined_only_procs`: unchanged. A plan saved in the program now reaches the releases at once (`treatplan.created`) |

## 9. Bugs found

Found by reading. The line in bold is what was decided and what the program does now (BUGS-PROCS, 2026-12-22, [port note](../port-notes/BUGS-PROCS.md)); the line numbers are those before
the fixes. "**Fixed in the API**, not in the program": the program keeps the fault until the area moves, and the API is built and tested from that line (owner, 2026-12-22: "avoid fixing
bugs twice, but they do need to be fixed in the end").

1. **A valid signature becomes invalid** (`Forms/FormTPsign.cs:425-426`): Save always takes both typed names from the window, and they are empty when the sheet has no such field;
   the built-in sheet has none. A plan signed on the website or a tablet has a stored name, so opening Sign TP and saving empties it and changes the key.
   **Fixed**: a typed name changes only when the user changes it, and only on a sheet that has the field.
2. **The practice's name invalidates the patient's signature** (same place): the patient signed without a typed name; later the practice signs with one. The patient's signature
   is not stored again under the new key.
   **Fixed**: when a typed name changes the key, a signature the user did not make again is stored again under the new key; its date stays. A signature from a pad that this
   computer cannot read cannot follow: the save is refused with a message (put the name back, or clear the signature and sign again).
3. **Opening counts as signing** (`Forms/FormTPsign.cs:110`; designer :113): filling in the stored typed name raises the change event. Save then sets `DateTSigned` to now, and
   erases a signature the box could not show (a Topaz one on a computer without the pad's software).
   **Fixed**: filling in the stored name is not a change, and a signature the user did not touch is never written.
4. **A cleared signature gets a signing date** (`Forms/FormTPsign.cs:432, 448`): after Clear, `DateTSigned` is the time of the save.
   **Fixed**: no date (`0001-01-01`) once the signature is cleared, on the plan and on the sheet. A plan signed with a typed name alone keeps its date.
5. **Whole-row updates from an old copy** (`Modules/ControlTreat.cs:2971`, `Forms/FormTreatPlanEdit.cs:228`, `Forms/FormTreatPlanCurEdit.cs:301`, `Forms/FormTPsign.cs:519`):
   editing a note erases a signature stored since the module was read.
   **Fixed**: every save writes only the columns that changed since its window read the plan, and the windows read it again when they open. When the signatures changed while the
   window was open, Edit Treatment Plan and Sign TP save nothing and say so; Sign TP also when the note, the date or a row changed. The module's note box writes the note alone, and
   nothing once the patient has signed.
6. **Signed by the practice alone is not signed** (`Forms/FormTreatPlanEdit.cs:66`, `Modules/ControlTreat.cs:536, 1236, 1730`): such a plan can be edited, which makes its
   signature invalid, and Clear Signature does not show.
   **Fixed** ([RULES-B](../port-notes/RULES-B.md), B5; question 2 of section 10): locked like one the patient signed, in the edit window, the row window, the priorities and the note box. The "Signed" column, the
   patient's PDF on Print and E-mail, and the refusal to sign a plan again go by the patient's signature, as before: the patient must be able to sign after the practice.
7. **The note of a saved plan needs no permission** (`Modules/ControlTreat.cs:2962`): the module's note box writes an unsigned saved plan without `TreatPlanEdit`, its date limit
   or a log line; the edit window needs all three.
   **Fixed** ([RULES-B](../port-notes/RULES-B.md), B6; question 2 of section 10): the note of a saved plan needs `TreatPlanEdit` at the plan's `DateTP`; without it the box is read only, and `TreatPlans.UpdateNote`
   refuses too. A changed note is logged `TreatPlanEdit`, `Edit TP: <DateTP, short date>`. Active and inactive plans' notes need no permission, as before.
8. **Update Fees does more than it asks** (`Modules/ControlTreat.cs:2169, 2195`): the question names this treatment plan; the loop takes every planned procedure of the patient.
   **Fixed**: the question's words: "Update the fees and insurance estimates of all this patient's treatment planned procedures, on every current treatment plan, to the current
   fees?" It does what it did.
9. **Deleting an inactive plan leaves its attachments** (`Forms/FormTreatPlanCurEdit.cs:314`): nothing removes them until Database Maintenance runs.
   **Fixed in the API**, not in the program: `deleteTreatPlan` of an inactive plan deletes the `treatplanattach` rows with its `TreatPlanNum` before the plan (nothing rolls back),
   then runs the audit, which puts a procedure left without an attachment on "Unassigned".
10. **Make Active, then Cancel, in the Chart** (`Forms/FormTreatPlanCurEdit.cs:268`, `Modules/ControlChart.cs:745-747`): the window changes the Chart's own object, and Cancel
    does not reload it. Opened again the plan is "Active", and Save stores a second Active plan without making the other one Inactive; the next audit keeps whichever comes first.
   **Fixed**: the window works on the plan as it reads it from the database, never on its caller's object.
11. **New TP in the Chart ignores the discount plan** (`Modules/ControlChart.cs:372`): the type is Insurance; the Treatment Plan module's New TP sets it right.
   **Fixed**: as the Treatment Plan module's New TP.
12. **The Chart's priority click can delete attachments** (`Modules/ControlChart.cs:784-801`): it synchronises the list read when the grid was filled, so a procedure put on an
    inactive plan elsewhere since then is taken off it.
   **Fixed**: only the priorities of the clicked procedures are written, each on its own plan (`TreatPlanAttaches.UpdatePriorities`).
13. **Dropped discount plans leave the plans' type** (`Modules/ControlFamily.cs:446`, menu "Drop Discount Plan"; :3188, dropped because the patient has insurance):
    `UpdateTreatmentPlanType` is not called, so the insurance columns stay hidden.
   **Fixed**: both call `UpdateTreatmentPlanType`.
14. **The audit's discount amounts use the wrong order** (`DI/TreatPlans.cs:446`): the running annual total goes through the procedures as the database returns them; the module
    and the discount plan's save go by priority. Near the annual maximum the stored amounts differ from the shown ones.
   **Fixed**: the plan's order, by the priorities the audit has just set. A priority that was hidden later keeps its place in it, as in the module (`Procedure.PriorityOrder`), also in the discount plan's save and in
   Update Fees; those put its procedures last. Example: an annual maximum of 50.00 and two discounts of 40.00, the first by a priority that is hidden now: 40.00 and 10.00, as the module shows, not 10.00 and 40.00.
15. **A subscription whose discount plan is missing stops the module** (`DI/TreatPlans.cs:482`, `TreatmentPlanModules.cs:418`): `First` on an empty list throws. A comment at
    `Forms/FormDiscountPlanSubEdit.cs:113` says rows with `DiscountPlanNum` 0 have been seen.
   **Fixed**: no discount amounts; the fee lookup (`Fees.GetListFromObjects`) and the two drops in the Family module no longer fail on it either.
16. **Ortho cases in the plan's estimates** (`TreatmentPlanModules.cs:287, 331`, `Modules/ControlTreat.cs:2208`): the link is looked up with the plan's index in the list of
    **all** procedures, so another procedure's is used; and the schedule is found by comparing its key with the ortho case's (`TreatmentPlanModules.cs:291, 335`,
    `ControlTreat.cs:2212`, also in `DI/Claims.cs:1182`, `DI/Procedures.cs:3455, 4380`, `Forms/FormProcEditAll.cs:479`). For M-B.
   **Fixed**: by the procedure's own `ProcNum` and the case's schedule link, at every place named (api-procedures.md, 9 and 12).
17. **The `TPModule` signal** (`Modules/FormOpenDental.cs:3584-3585`): with the module open and no patient selected `PatientCur` is null, and it throws; and only the first such
    signal of a batch is looked at.
   **Fixed**: any such signal of the batch, and none without a patient. The Account module had the same fault with its `AccModule` signal and is fixed the same way.
18. **Removing the presenter is not logged** (`Forms/FormTreatPlanEdit.cs:230`).
   **Fixed in the API**, not in the program: `updateTreatPlan` logs `TreatPlanPresenterEdit` also when the presenter becomes none: `TP Presenter Changed from <old user name> to
   "null".`, the word with its quotes, as the program writes a missing old one.
19. **Sign TP with an unsaved note** (`Modules/ControlTreat.cs:2344`): the toolbar does not take the focus from the note box, so a note just typed was written after the signing,
   by the refresh, and made the new signature invalid.
   **Fixed**: the note is saved before the plan is signed.
20. **A translated program misses its own plans** (`Forms/FormTreatPlanCurEdit.cs:66, 273, 278`, `Modules/ControlTreat.cs:451, 1710, 1732`, `Modules/ControlChart.cs:373`; found by the API's builder): the audit
    names the Unassigned, Active and Inactive plans in the words of class `TreatPlans`; the windows looked them up under `TreatPlan` or `ControlTreat`, and New TP stored English. **Fixed**: one place (`TreatPlans.GetHeading`,
    `IsHeading`, `IsUnassigned`); the translation is stored, and both it and the English words are recognised.
21. **Two active plans** (`TreatPlans.AuditPlans`): two computers that open a patient without an active plan at the same moment each make one; so with "Unassigned". **Fixed in the API**, not in the program: the audit holds
    the patient's lock.
22. **An active plan can be deleted** (`TreatPlans.Delete`): Edit Treatment Plan looks at the plan as it opened it. Made active elsewhere meanwhile, it is deleted all the same. **Fixed in the API**, not in the program: the plan
    as it is now decides.
23. **Make Active marks completed visits** (`TreatPlans.SyncTreatPlanStatusWithProcs`): every procedure linked to another plan is marked inactive planned in its multi-visit group, also one completed
    since the last audit. The group was then no longer in process, so its claims stopped waiting for the visits to come. **Fixed**: only procedures that are still planned follow.
24. **A Canadian lab fee's plan depends on the computer** (`TreatPlans.AuditPlans`): only a computer set to Canada puts it on its procedure's plan; on another it goes to "Unassigned". **Fixed in the API**, not in the program:
    always its procedure's plan.
25. **A PDF that cannot be made ends Sign TP with an error** (`FormTPsign.butSave_Click`): the signature is stored by then, but "Sign TP" is not logged and nothing says that the copy is missing. **Fixed in the routed save**: the
    plan is signed and logged, and the API files a copy of its own.
26. **Orphaned rows of plan number 0** (`DatabaseMaintenances.TreatPlanOrphanedProcTps`): the fix inserts a plan with the number 0, which the database replaces by a new one, so every run makes another. **Fixed in the API**, not in
    the program: such rows are left.
27. **A saved plan with the date of a wrong clock** (`TreatPlans.CreateArchivedTreatPlan`): Save TP takes the computer's day whatever it is, and the date is part of what is signed. **Fixed in the API**, not in the program: a
    day that is more than one from the server's is refused, with the reason.
28. **A row of a saved plan lost a hidden priority** (`FormProcTPEdit`): a priority that was hidden since showed as none, and Save of anything else took it away. **Fixed**: it is shown with "(hidden)" and stays until another
    is chosen ([HIDDEN-VALUES](../port-notes/HIDDEN-VALUES.md)).
29. **A saved plan whose presenter is gone does not open** (`FormTreatPlanEdit_Load`): the number of a user who is not in the table any more stopped the window with an error. **Fixed**: the presenter shows
   as "(unknown)", and Save keeps the stored number unless another presenter, or none, is picked. The other windows of treatment plans, tasks and claims that name a user were looked through: none has the fault.
30. **An amount changes that nobody typed** (`FormProcTPEdit.butSave_Click`): an amount with more than two decimals, stored by an earlier version, is shown with two, and Save of anything else of the row stores what is
    shown. **Fixed in the routed save**, not in the program: only a value that was changed is sent.

In the service: `signTreatPlan` signs a declined plan; a plan signed again keeps the old PDF; the line-end forms are missing; ties are rounded to even; "Estimated as of" for past
appointments (5.3, 5.4).

9, 18, 21, 22, 24 to 27 and 30 are the move's; the others are fixed in the program.

## 10. Questions for the owner

**Answered (owner, 2026-12-22): as recommended**, all of them that were still open ([decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)).

1. **When a patient signs one option at the desk (Sign TP), should the other options be declined and its plan become the Active one, as on the tablet and the website?** Today
   only those do it, so the website goes on offering the options the patient did not choose at the desk. Recommended: yes, one rule for the patient's signature wherever it is
   made.
2. **Should a plan that only the practice has signed be locked like one the patient signed, and should the note of a saved plan need the Treatment Plan Edit permission?**
   Recommended: yes to both. **Built** in the program ([RULES-B](../port-notes/RULES-B.md), B5 and B6).
3. **May a signed plan be deleted?** Today anyone with Treatment Plan Edit, within its date limit, can. Recommended: refuse until the signature is cleared, so it takes two
   deliberate steps and leaves two log lines. **Built** in the program ([RULES-B](../port-notes/RULES-B.md), B7).
4. **Should changes to active and inactive plans be logged?** Today creating, editing, activating and deleting them leaves no trace. Recommended: yes, one line each under
   Treatment Plan Edit; who may do it stays as today.

Signatures sealed by the API are asked in the migration plan (section 9, item 3) and not again here; the key of section 3.6 must be kept for older signatures in any case.

Decided here: who may save a plan stays as today; the audit runs at the same moments; the user's screen decides the saved amounts; the program draws the PDF.

## 11. Tests

**Keep, and run in both modes:** `tests/BTPTests` (`AddToActivePlanDbTests`, `SignatureKeyTests`, `TreatPlanDeclineTests`, `PlacementTests`, `WiringTests`),
`tests/GoldenOutputTests` (`SignatureKeyGoldenTests`, `CryptoKnownAnswerTests`), `tests/M2ESTTests/TpEstimateAsOfDbTests`, `tests/FB2Tests/TreatPlanProcDeleteTests`,
`tests/BINBTests` (Topaz), `tests/SignatureTests`. In the service: `core_treatment.rs`, `patient_submit.rs`.

**Add, service:**

- The audit, one case for each step of 3.4, each run twice (the second run writes nothing): no plan; two Active plans; a TPi procedure on an appointment, and on a completed one;
  Unassigned made and removed; a completed procedure on an inactive and on a saved plan; priority from the attachment and from the procedure; a discount plan near its maximum; a
  missing discount plan; a Canadian lab; two calls at once make one plan.
- S2: new; edit; Make Active from "Unassigned", from "Inactive Treatment Plan" and from a plan with its own heading; a scheduled procedure left out (refused); a multi-visit
  group.
- Save TP with `Rows`: a tie at half a cent; a 300-character description; a procedure completed meanwhile; international tooth numbers; the same plan saved by the program and by
  the API, compared column by column.
- Signing: drawn, electronic and Topaz; the other signer's kept valid after a name change; a note with `\r\n`; a declined plan; a restricted box; a wrong `KeyText`; signed again
  after clearing (a new PDF); the file store away (signature kept, problem answered); a plan signed by the API opened by the program's own check, and the other way round.
- Permissions: the date limit at the plan's `DateTP`; the heading alone with `TreatPlanSign`; the fee with `ProcTPEditFee`.

**Add, program:** every writer of section 3 has a route, and with the area on none touches the database (the write guard); each window's save is one call; a failed audit leaves
the module readable; a signature stored elsewhere between load and save is never overwritten (bug 5); the `TPModule` signal without a patient (bug 17).
