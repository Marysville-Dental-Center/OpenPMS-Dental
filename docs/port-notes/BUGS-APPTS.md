# Port note: BUGS-APPTS, the appointment and schedule bugs

The bugs of [api-appointments.md](../specs/api-appointments.md), section 9: the 24 found when the area was inventoried, and six found while fixing them. Each is fixed once
(owner, 2026-12-22: "avoid fixing bugs twice, but they do need to be fixed in the end"): here, when it loses or misdirects data or money, stops staff with an error, or sits in code that stays after the
area moves to the OpenPMS API; in the API, when it is minor and only in saving code the API's operation replaces. Section 9 says for each what the program does now, or exactly what the API must do.

No schema change, no layout change. One new text, in the Update Provs tool: "Done, except n appointment(s) that could not be updated. Their provider or hygienist may have a Term Date before the
appointment. Open each one and change it there."

## Fixed in the program

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1 Edit Appointment asked or refused after saving | "At least one procedure..." and the frequency question come before anything is saved; the frequency question is no longer asked on Cancel, which saves nothing | `ApptEditRules.cs` (new), `FormApptEdit.cs` | `ApptEditRulesTests` (3), `EditAppointment_AsksAndRefusesBeforeItSaves` |
| 2 A refused drag still changed the procedures | `MoveAppointment` says whether it moved; when not, nothing is written and the schedule is read again | `ControlAppt.cs` | `Drag_RefusedOrCancelled_LeavesTheProceduresAlone` |
| 3 A planned hygiene appointment got the second provider as its dentist | It gets them as its hygienist, on the appointment as the window saved it | `Appointments.cs` (`SetPlannedHygienist`), `AppointmentL.cs` | `SetPlannedHygienist_KeepsTheProvidersOfTheWindow` |
| 4 "Deleted", the saved note and S17 written before the question that can stop the delete | Missed or cancelled is asked right after "Delete Appointment?" | `ControlAppt.cs` | `DeleteFromTheModule_TheLastQuestionComesBeforeTheEntryTheNoteAndTheMessage` |
| 7 Scheduled appointments kept naming deleted planned ones | `Delete(list)` clears `NextAptNum` for the planned ones it deletes | `Appointments.cs` | `DeleteList_PlannedAppointments_NoAppointmentNamesThemAnyMore` |
| 11 Completed patient notes left in a combined operatory | They move with the other appointments | `Operatories.cs` | `CombineOperatories_TakesCompletedPatientNotesAlong` |
| 12 Blockouts pasted in part | An overlap pastes none | `Schedules.cs` | `CopyBlockouts_AnOverlap_PastesNothing` |
| 13 Overlapping blockouts deleted by an edit that was not saved | Times checked first; Edit Blockout and Paste save through `Schedules.SaveBlockout` | `Schedules.cs`, `FormScheduleBlockEdit.cs`, `ControlAppt.cs` | `SaveBlockout_InvalidTimes_DeletesNothing`, `EditBlockout_ChecksTheTimesFirst_AndKeepsOperatoriesItDoesNotShow` |
| 16 Remove Procedures deleted planned appointments that kept procedures | After the procedures, only the planned appointments with none left | `Appointments.cs` (`DeletePlannedApptsLeftEmpty`), `FormApptEdit.cs` | `RemovedProcedures_DeleteOnlyThePlannedAppointmentsLeftEmpty`, `EditAppointment_RemoveProcedures_DeletesPlannedAppointmentsAfterTheProcedures` |
| 18 A refused recall appointment stayed in the unscheduled list | The specialty is checked before it is made | `FormApptsOther.cs`, `Appointments.cs` (`GetClinicNumForOp`) | `RecallByDoubleClick_RefusedForTheSpecialty_MakesNothing`, `GetClinicNumForOp_TheOperatorysElseThePatients` |
| 19 A refused drop changed the patient's first visit or Prospective status | Both after the last refusal; the first visit is the day dropped on, also in the week view | `ControlAppt.cs` | `DropFromThePinboard_ChangesThePatientOnlyWhenNothingCanRefuseIt` |
| 20 Automation Set Appointment Type added procedures the appointment had | Only those missing, and the description names them | `Automations.cs` | `AutomationSetApptType_AddsOnlyTheProceduresMissing` |
| 22 Maintenance: hidden provider alone on an appointment view | The check deletes the view instead of failing | `DatabaseMaintenances.cs` | `Maintenance_HiddenProviderAloneOnAView_TheViewIsDeleted` |
| 23 Several prepayments of a missed appointment | What is left is worked out for each prepayment by itself | `BrokenApptPrepayments.cs` (new), `AppointmentL.cs`, `UnitTestsCore/TableTypes/AppointmentT.cs` | `MissedAppt_...` (5), `Prepayments_...` (3) |
| 24 Update Provs asked at each appointment and said "Done" when it had skipped some | No question per appointment; the skipped ones are counted at the end | `ControlAppt.cs` | `UpdateProvs_AsksNothingPerAppointment_AndSaysWhatItSkipped` |
| 25 (new) A drag to another day broke the appointment before the move could be refused, and named the new date | Broken after the last refusal, with the date and time it is moved away from | `ControlAppt.cs` | `Drag_RefusedOrCancelled_LeavesTheProceduresAlone` |
| 26 (new) Edit Blockout removed the blockout from operatories its list does not show | They are kept | `FormScheduleBlockEdit.cs` | `EditBlockout_ChecksTheTimesFirst_AndKeepsOperatoriesItDoesNotShow` |
| 27 (new) Confirmation List marked appointments whose message was not sent | Each message marks its own appointments; a deleted appointment is passed over instead of an error | `FormConfirmList.cs` | `ConfirmationList_AMessageThatWasNotSent_MarksNoAppointment` |
| 39 (new) A blockout that is also in operatories the view does not show could not be dragged, nor through the API edited, cut or deleted; a copied day did not see what lay in its way there | The schedule holds a blockout with all of its operatories; a copy looks in all of them | `Schedules.cs` (`GetPeriodSchedule`, `CopyBlockouts`) | `Schedule_ABlockoutComesWithAllItsOperatories_HoursWithThoseShown`, `BlockoutPartlyOutsideTheView_...` (2) |
| 39, the owner's choices of 2026-12-27 | Delete and Cut name the operatories outside the view and ask first; the question before a drag replaces a blockout names them; a paste, of one or of a day or week with Replace, is refused for a blockout in the way there | `BlockoutsOutsideView.cs` (new), `Schedules.CopyBlockouts`, `ControlAppt` | `TheOperatoriesOutsideTheView_AreNamed`, `ADayPastedWithReplace_IsRefusedForABlockoutInTheWayOutsideTheView`, `ABlockoutAlsoOutsideTheView_IsAskedAboutFirst`; pictures: `QuestionsOutsideViewGallery` (opt-in) |
| 28 (new) Missed appointment: payments on completed procedures, payment plan splits and refunded prepayments counted as prepayments | They do not | `BrokenApptPrepayments.cs` | `MissedAppt_CompletedProcedurePaymentPlanAndRefund_AreNotPrepayments`, `Prepayments_MoneyGivenBackIsNotUsedAgain` |
| 40 (new) Paste and Repeat in Schedule put hours on a holiday of the practice for a user limited to clinics, and said nothing; with the clinics' notes not shown, the holidays of every clinic counted for them | They looked for holidays in the clinics of the user's list, which has no practice. They go by the boxes and the clinic of the window, as the calendar does: the practice's holidays for everybody, and those of the clinic. Right before: the day that is copied, what Replace and Clear Week delete, and Edit Schedule's question for a second holiday | `Schedules.cs` (`GetAllHolidaysForDateRange`), `FormSchedule.cs` | `PasteAndRepeat_LeaveAHolidayOfThePracticeAlone_ForEveryUser` |
| 41 (new) Schedule's message about holidays came over "Please Wait...", which stayed until OK | It is closed first, as for the window's other questions | `FormSchedule.cs` | the same: a box over the progress window stops it |
| 42 (new) The search for an opening, by provider and operatory, offered an operatory in which the provider has no hours, or no blockout of the type is, for all of the appointment | Only its start was compared with the operatory's hours, and their end counted as open: with Room 1 until 10:00 and Room 3 from 10:00 it offered Room 1 at 9:55 and at 10:00. Every five minutes of the appointment are compared | `ApptSearch.cs` (`GetHoursInOp`) | `EveryCase_FindsTheOpeningsExpected_InTheirOrder` |
| 43 (new) The search stopped with an error when any appointment in the operatories searched ran past midnight | It takes its time until midnight | `ApptSearch.cs` (`GetAllForDate`) | the same |
| 44 (new) The search offered times that are taken, when the other appointment names another clinic than its operatory: one from before clinics were turned off, or without a clinic | The operatories are chosen by clinic already; an appointment in one of them counts whatever clinic it names | `ApptSearch.cs` (`GetDataForSearch`) | the same |
| 45 (new) Advanced Appointment Search and the search beside the schedule offered clinics and views that the user may not use | A user who is limited to clinics gets one of theirs, the views of their clinics and of none, and of a view the operatories of their clinics and of none. Without a view to pick, the search says so; it stopped with an error | `FormApptSearchAdvanced.cs`, `ControlAppt.cs`, `Operatories.GetOpNumsForUserod`, `ApptViews.GetForUserod` | `ScheduleHolidayTests.AdvancedSearch_OffersTheClinicsAndViewsOfTheUser` |
| 46 (decision, 2026-12-29) The search offered a holiday when hours stood on it | A holiday of the practice (`ClinicNum` 0) closes the day; that of a clinic closes the operatories of that clinic and no others, where clinics are used | `ApptSearch.cs` (`GetProvAndOpAvailabilityHelper`) | the cases "A holiday of …" |
| 47 (decision, 2026-12-29) It looked at appointments in the operatories searched only, and offered a provider who is busy elsewhere | All appointments of a provider count, as provider or as hygienist, in whatever operatory and clinic | `ApptSearch.cs` (`GetDataForSearch`), `Appointments.GetForPeriodList` | the cases "A provider busy in …", "A hygienist busy in …" |
| 48 (decision, 2026-12-29) The appointment to be placed took its own present time | What it takes counts as free | `ApptSearch.cs` (`GetDataForSearch`) | the cases "The appointment to be placed stands …" |
| 49 (decision, 2026-12-29) Beside the schedule, an appointment type that belongs to blockout types was also offered outside these blockouts and inside one on which nothing may be scheduled, whether its provider was in or not, and found nothing in an operatory with a dentist and a hygienist | The times of Advanced Appointment Search with these types, the first of each day in any of them; an appointment may begin in a blockout of one type and end in the next one of another | `ControlAppt.cs`, `ApptSearch.GetSearchResultsForBlockouts` | the cases "Appointment type of …" |
| 50 (decision, 2026-12-29) By provider time alone, neither search looked at blockouts on which nothing may be scheduled, and one of a type counted whatever operatory it is in | A time is closed when, for any five minutes of the appointment, every operatory in which the provider can be then is closed, or has no blockout of the type. Those are the operatories searched that the hours name; for hours that name none, or (for a recall) only others, the provider's own, and all when none of their own is searched | `ApptSearch.cs` (`GetTimesClosed`) | the cases "A blockout on which nothing may be scheduled", "Such a blockout …", "A blockout type and a provider: it is in another's operatory" |
| 51 (new) A search for a blockout type alone passed over a blockout while an appointment without a provider, or a hygiene appointment without a hygienist, stood in another operatory | "Nobody" and "blockout" are both number 0: such an appointment takes its operatory and nobody's time | `Appointments.GetProviderScheduleForProvidersAndDate` | the cases "A blockout type: an appointment without a provider …", "… a hygiene appointment without a hygienist …" |

The tests are in `tests/M2APPTTests`: `ApptEditRulesTests.cs` (rules, no database), `M2ApptDbTests.Bugs.cs` (scratch database) and `BugsWiringTests.cs` (the order of a window's questions and writes, read
from the source, because a window cannot run there). Those of 40 and 41 open the window itself: `tests/OpenPmsApiTests/ScheduleHolidayTests.cs`. 42 to 44 and 46 to 51 are among the made-up cases of the search, `tests/P262ApptTests/OpeningCases.json`.

How a missed appointment's prepayments are used (23): in the order of `ProcNum`, then `SplitNum`, until the fee staff saved is covered. The rest of a prepayment used in part goes to the patient's
unallocated prepayments, as before. A prepayment the fee did not need is not touched and stays on its procedure, as before.

## Fixed in the API, not in the program

| Bug | What the API does (in full in section 9) |
|---|---|
| 5 A complete appointment's break or unschedule logged under the wrong permission | The permission by the status before the write |
| 6 A moved procedure's entry on the old appointment names the old date twice | The same text on both appointments |
| 8 The search for a free operatory finds none | Refuses with the words staff know; no search |
| 9 No entry for a status set by the Confirmation List's e-mails | One entry per appointment, on its own patient. Arrival stamps and the group note wait for question 3 |
| 10 Double booking against the old provider, on screen only | The provider it gets, the whole day, once question 2 is answered yes |
| 14 An edited blockout signals only its new operatories | Signals for the old and the new place |
| 15 Edit Day logs before saving, and not everything; empty entries | Entries from what was saved. The program's lines go when the area moves |
| 17 A shortened resize logged with the length before | The length saved |
| 21 A deleted laboratory's turnarounds stay | Deleted with it |
| 29 (new) A blockout replaced by an edit or a paste is not logged | One delete entry for each |
| 30 (new) "to Bfrom the appointment module." | With the space |

## Not a bug

None.

## Left

- Questions 2 and 3 of section 10 (double booking rules; arrival from the Confirmation List and the kiosk) are the owner's.
- As before, and not changed: a patient whose primary plan is a PPO is charged the missed appointment fee of the fee schedule, and their prepayments are never taken, although prepayments are non-refundable.

## Tests run

Taken out again (from copies of the files), the fixes made 23 of the 88 tests of `M2APPTTests` fail: 9 of `BugsWiringTests` and 14 of `M2ApptDbTests.Bugs.cs`,
which cover bugs 1 to 4, 7, 11 to 13, 16, 18 to 20 and 22 to 28. 

The gate (full build with analyzers, then the suites), on this branch:

| Suite | Passed | Skipped | Failed |
|---|---|---|---|
| M2APPTTests | 88 | 0 | 0 |
| ApptTests | 76 | 0 | 0 |
| BAPPTTests | 61 | 0 | 0 |
| P262ApptTests | 16 | 0 | 0 |
| FB2Tests | 348 | 2 | 0 |
| BDBMTests | 30 | 0 | 0 |
| MaintenanceTests | 127 | 0 | 0 |
| M2MISCTests | 98 | 0 | 0 |
| BSHELLTests | 91 | 0 | 0 |
| InventoryTests | 87 | 0 | 0 |
| S3aM1Tests | 68 | 0 | 0 |
| OpenPmsApiTests | 1673 | 24 | 0 |
| BPAYTests | 77 | 0 | 0 |
| BPROCTests | 43 | 0 | 0 |
| GroupNoteTests | 54 | 0 | 0 |
| MiddleTierMockTests | 152 | 0 | 0 |
| MiddleTierHostTests | 22 | 0 | 0 |
| UiRefreshTests | 476 | 114 | 0 |
| WindowChecksTests | 31 | 48 | 0 |
| ProjectFileTests | 171 | 1 | 0 |
| NoHqTests | 147 | 0 | 0 |
| FormatParityTests | 21 | 0 | 0 |
| UnitTests | 1719 | 3 | 2 |

The two failures of `UnitTests` were `Schedules_CopyBlockouts_SingleDayRepeat10DaysOverlapExists` and `Schedules_CopyBlockouts_WeekRepeat3OverlapExists`: Open Dental's own tests, which expected the
blockouts before the overlap to be left in place, the behaviour bug 12 removes. They now expect that only the blockout already there remains.
Built and run again after that change: UnitTests 1721 passed, 3 skipped, 0 failed; M2APPTTests 88 passed; NoHqTests 147 passed.

## Proposed release notes

- Missing an appointment that has several prepayments no longer moves too much to unallocated prepayments.
- A move that is refused or cancelled on the schedule no longer changes the appointment's procedures, breaks the appointment, or changes the patient's status or first visit date.
- Edit Appointment asks about insurance frequencies, and for a procedure, before it saves; answering No leaves everything as it was.
- Deleting an appointment asks missed or cancelled first; cancelling there no longer leaves a "Deleted" entry and a saved note.
- A new planned hygiene appointment keeps the provider you chose and gets the patient's second provider as its hygienist.
- Remove Procedures in Edit Appointment deletes only the planned appointments left with no procedure.
- Blockouts: a paste that meets an overlap pastes none; an edit with wrong times no longer deletes the blockouts it overlaps; an edit keeps the blockout in other clinics' operatories.
- Confirmation List: an appointment is marked as e-mailed or texted only when its own message was sent.
- Combining operatories moves completed patient notes too.
- The automation Set Appointment Type no longer adds procedures the appointment already has.
- Update Provs on Future Appts no longer stops at each appointment, and says how many it could not update.
- A recall appointment refused for the patient's specialty is no longer left in the unscheduled list.
