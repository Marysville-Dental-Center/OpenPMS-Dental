# Port note: PARITY-WEB, what the web app has and this program lacked

Design: [parity-web.md](../specs/parity-web.md). No schema change, no setting, and no operation that the released server lacks.

- **Audit Trail:** `AuditTrailGrid.GetEntryText`, opened by `FormAudit` in `MsgBoxCopyPaste`.
- **Ortho, Copy to Today:** `OrthoHardwares.GetCopyQuestion`.
- **Schedules:** `ScheduleCounts` counts from `SchedulePeriodRow`, the calendar's own rows for Clear Week and `ScheduleReads.ReadRows` for a copy, which also reads the notes that the boxes leave out, to find a holiday that is ignored. The window answers
  `ScheduleReplace` and `ScheduleReplaceMissing` itself, as it has said them; `ScheduleOverlap` is still asked. Without the calendar of the OpenPMS API the questions are those of before.
- **Screenings:** `Screens.CreateNext` begins a new row, `Screens.FillNextSheet` takes the place of `CreateNextSheet`, and each sheet is made from its layout.
- **Evaluations:** `textNotes`; `RecalculateGrades` passes over the categories.
- **Discount plans:** `DiscountPlans.GetPatsForPlan` in place of the names alone. `PatNumGoTo` goes up through the windows, and the menu goes to the patient when they are closed.
- **Rx Manage:** `RxPats.GetAllTypesForPat` is the one read, and `GetAllForPat` filters it. `GetLastLookText` is the line.
- **Diagnostics:** `ApiRequestLog`, written by `ApiTransport.SendOnce`, so each try is a request of its own. The event stream is not in it.
- **Tooth chart, Play:** `ControlChart.Play.cs`, with `ToothChartPlayRules` for where it begins and how long a day shows. It moves the date slider, as a hand does.
- **Decision support:** `EhrTriggers.RemoveCondition` and `GetHoldingNow`; `FormMedical.Rules.cs`.
- **Perio Undo:** `ContrPerio.Undo.cs`. `DoStep` compares the cells before and after an act, so every way of entering is covered: `DoForOperator` for keys and buttons, `VoiceChart.Do` for what is spoken. The steps end in `LoadData`.
- **Signature boxes on eForms:** `EFormSignatureRules` has the three endings; Edit Signature Box has the field Reportable Name.
- **The history of a verification:** `FormInsVerifyHistory`, with `InsVerifyHists.GetForInsVerify` (`listInsVerifyHists`) and `PayerHistoryClient.List`.
- **Edit Patient and Merge Patients:** `PatientEditRouted.GetTextNotChanged`, `ApiPatientMerge.GetCarriersToOrder` and `GetOrderQuestion`.
- **The earlier texts of a commlog:** `FrmCommItem.History.cs`, `FrmCommItemHistory`, and `CommlogHists.GetAllForCommlog`. `SaveCommlogHist` and the writers of `CommlogHists` are gone: the server keeps the versions, in a table of its own, and
  `listCommlogHists` is the only way to them. The row `CommlogHist` keeps its columns.
- **Messages to several:** `ConfirmMessages.Make` makes the messages of the Confirmation List before the first goes out, and `FormConfirmMessages` shows them; `RecipientNames.GetQuestion` is the Recall List's question.
- **Sound:** `ICommSoundOutput` can pause and has a place; `CtrlSoundPlace` follows `CommSoundPlayer`, in the CRM and in a contact.
- **Recalls:** `Recalls.HasSeveralSpecial`. **Claim form editor:** `ClaimFormSample.GetText`, by the name of the field.
- **Required fields of an eForm:** `EForms.ValidateRequired` gathers them all.
- **E-mail attachments:** `EmailAttachToImagesL`, which imports with `ImageStore.Import`.

The new reads run in the background: the lists of direct reads and of windows that wait (`DirectReaderTests`) have no new line.

Tests: `BAUDITTests/AuditTrailGridTests`; `BPROCTests` (`OrthoHardwareCopyTests`, `ClinicalBugsDbTests`, `ProcedureBugsDbTests`, `DiscountPlanPatientsTests`, `RxManageMonitoringTests`, `ToothChartPlayTests`, `DecisionRulesTests`,
`EmailAttachToImagesTests`, `InsVerifyHistoryTests`, `ConfirmMessagesTests`); `BPERIOTests/PerioUndoTests`; `EFormTests` (`EFormSignatureRulesTests`, `EFormLogicTests`); `M2APPTTests/RecipientNamesTests`; `M2CLAIMFORMTests/ClaimFormSampleTests`; `OpenPmsApiTests` (`ScheduleCountsTests`, `ScheduleWindowTests`, `ApiRequestLogTests`, `PatientEditRouteTests`, `PatientMergeApiTests`, `CommlogHistoryTests`, `CommLogicTests`, `SoundPlaceTests`).

Gallery **G-PARITY-WEB** (`UiRefreshTests/ParityWebGallery`, `OPMS_PARITY_WEB_GALLERY`; the eForm window by `EFormMinorsGallery`): before and after, at 100% and 150%. Not yet approved by the owner. Changed are Evaluation, Rx Manage, Discount Plan and its
Patient List, the rule's window of decision support, Medical with the EHR features, Perio Chart, the Chart module's date slider, Edit Signature Box, the commlog's history, the messages of the Confirmation List, Recalls for Patient, Claim Form Edit, and the CRM while a sound plays.
