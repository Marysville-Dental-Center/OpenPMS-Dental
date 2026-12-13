# Port note: PERF-FIX (API calls that do not freeze, a faster start-up, fewer queries)

Why: the owner, 2026-12-12: "program can be very sluggish. Find opportunities to improve performance"; after the
[performance study](../reports/2026-12-12-performance-study.md) the owner chose "Faster startup (Recommended), Fewer queries
(Recommended), API calls don't freeze (Recommended)". Design: [performance-fixes.md](../specs/performance-fixes.md). Six commits on
`main`, one per part of the design's build order.

## 1. API calls that do not freeze

- **Fail fast from the transport** (`ApiFailFast`, `ApiTransport`, `ApiRouting`). The transport notes a call that ends without an answer
  (no connection, time-out, the answer stopped) as a failure and any HTTP answer, an error status included, as success; the event stream
  does the same. `IsRouted` no longer resets the state from the kept capabilities. While failing, routed calls throw the existing
  "not answering" message at once. A recheck loop on the thread pool (one at a time) waits `RecheckInterval` (30 s, a constant: the code and
  the design say why it is not a setting) and sends `getHealth` with the connect time-out and no retry, until an answer.
- **The recall syncs queued** (`RecallSyncQueue`, `ApiConnection.RecallSyncs`). `Recalls.Synch` and `SynchScheduledApptFull` enqueue; one
  worker runs the jobs in order, pending requests for a patient merged. Each job carries its sign-in's generation;
  `ApiConnection.GetSession(generation)` refuses a job of an ended sign-in. `EndSession` waits at most 30 s for the queue
  (`EndSignInLimit`), then drops what is left and logs the patient numbers only. `Recalls.SynchAsync` for Recalls for Patient, which
  lists the recalls after the sync; the Family module reloads its recalls when a sync of a patient it shows finishes (`PatientSynched`).
- **The Account module's aging after it shows** (`AccountAgingAfterShow`, `AccountModules.GetAll(...,isAgingDeferred)`). With the
  statements area through the API the module shows the stored aging at once; the family's aging runs on the thread pool and the module
  fills the aging boxes again with the family's new figures. Fifteen handlers that read or write from the guarantor's aging (the toolbar,
  the statement drop-down's items, refund, income transfer, allocate unearned, the payment plan items, the ledger and payment plan
  double-clicks) return while an aging is pending and run again on the UI thread when it is done. The audit of the other readers is in the
  design, 2.2.
- **Batch aging under a progress window** (`AgingUpdate.Run`, `StatementRunL.UpdateAging`): Batch insurance payment, Edit ERA and the
  broken appointment's charge run the families' aging in the progress window, "Updating the families' aging...". A refusal is shown as
  before (the action catches the `ApiException` itself, because the progress window rethrows the inner exception).

## 2. Fewer queries

- `AccountModules.GetAdjTotalsByClaim`: one `SUM(AdjAmt) ... GROUP BY ProcNum` query for every procedure on the family's claims, in the
  method's own connection, instead of `Adjustments.GetTotForProcs` per claim; the same `ToStringNetFx` text per claim.
- `ProcedureCodes.GetProcCodeCacheFirst`: the cache, then the database for a code the cache lacks (kept per refresh by the caller). Used
  by the Account module's insurance estimate breakdown and the Chart's progress notes, which read the whole `procedurecode` table on every
  refresh before.

## 3. A faster start-up

- `ControlCrm` builds the WPF module `CtrlCrm` when it is first shown, keeps what is set before (the sign-in's CRM, inbox count, banner,
  empty state, Refresh's action) and gives it to the module when built. `CrmHost`, `FormOpenDentalCrm` and `FormOpenDental` call
  `ControlCrm`.
- `StartupWarmUp` (`OpenPmsDental/Logic`), started in `ProgramEntry.Main` before the main window, computes on a background thread the
  release identity, the fork migration steps, the migration runner and the fork tables. Nothing waits for it; a part that fails is logged
  and computed again by the start-up, which reports it where it always has. No new mutable static: each result is kept by its own class.
- `ForkMigrationRunner.GetSteps()` keeps the discovered step types and SQL step texts in a `Lazy<T>` and makes new step objects on each
  call (`SqlForkMigrationStep.ReadTexts`, new). `GetSteps(params Assembly[])` still discovers on every call.
- `VendorJobHost`: the jobs are found on the job thread's first run (a `Lazy<T>`), not on the UI thread; with no job the thread ends.
  (CATCHUP-PROG then removed the host: [port note](CATCHUP-PROG.md).)
- `MenuStripOD.LayoutItems` lays out the bar; a drop-down is laid out in its `DropDownOpening` (each opening, same formula), and one that is
  open is laid out again at once. `MenuOD.LayoutDropDown` lays one out now, for the galleries that draw a drop-down without opening it.

## 4. Tests

`ApiFailFastTests`, `RecallSyncQueueTests` (OpenPmsApiTests); `AccountAgingDeferredTests`, `QueryParityTests` (BACCTTests, database);
`StartupLazyTests` (BSHELLTests); `StepDiscoveryCacheTests` (ForkMigrationTests). Adjusted: `ApiAreaTests` (fail fast until an answer),
`RecallsApiTests` (wait for the queue), `WiringSourceTests` (the recall sync's enqueue line), the opt-in menu galleries (`MenuBarGallery`,
`PredetGallery`: lay out the drop-down before drawing it).

## 5. Measurements

Before and after on the study's two synthetic databases, in the design's section 7: the start-up from 3.85 to 3.93 s down to 2.72
to 2.77 s; the Account module of a large family 27 to 39 fewer queries; the Chart one fewer (the `procedurecode` table read).

## 6. Gallery

G-PERF-FIX: the batch aging's progress window at 100% and 150% (the one picture that changes). Approved by the owner
(2026-12-13, "Approve"; the after pictures are rows of [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
