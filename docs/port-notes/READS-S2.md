# READS-S2: the day of the schedule, compared field by field

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Screen S2 of [reading through the OpenPMS API](../specs/api-reads.md). A to E were written before any code; what is built is in [F](#f-built). Compared: the operations `getAppointmentPeriod` and `getWaitingRoom` of the
[API's specification](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) (commit `07eb179`, 2026-12-27) with what the schedule reads today:
`Appointments.GetPeriodApptsTable` and its fields, the schedule tables, the waiting room, the pinboard, production and goal, provider bars, notes, lab cases, confirmation colours, clinic limits,
every element of an appointment view, and where else the same tables are used. By reading only, nothing was run.

**The answer has almost every fact that the schedule draws.** Eight points were the API's (A; all are in its specification since `50128e1`, 2026-12-27), three were decided (B), the program does the rest (C), and four
faults of ours go with the move (D). What the specification says now, and a rule for the program, is in E.

AP is `Data Interface/Appointments.cs`, CP `UI/Appt/ControlApptPanel.cs`, CA `Main Modules/ControlAppt.cs`.

## A. For the API, most important first

As compared at `07eb179`. How each was settled is in E.

1. **Events that a user of the schedule never receives.** The operation asks only for AppointmentsModule. Of the types in its `x-changed-by`, these need other permissions: claimproc, adjustment, patplan,
   inssub, discountplansub, guardian, refattache, disease, allergy, insverify, insplan, carrier. Events a user may not see "are left out without a word", so somebody without those rights keeps an old
   production, patient portion, "[+]", "[I]", "[V]" or insurance colour and doesn't know it. Today every `RefreshPeriod` reads all of it again. Proposed: an event without detail for AppointmentsModule, like
   `referencedata.<list>.changed`, with PatNum or none.
2. **`claim.*` is missing in `x-changed-by`.** The operations that make, receive, zero out and delete a claim name only `claim.*`, never `claimproc.*`. They change HasUnsentInsurance (estimates put on a claim),
   and NetProduction and PatientPortion (AP `GetRawProcs`: the write-off counts instead of the estimate once ClaimNum is above 0, InsPayAmt once received). By PatNum.
3. **A renamed custom field.** ApptFields and PatFields carry FieldName. Renaming a definition rewrites all rows at once (`ApptFieldDefs.cs` 91, `PatFields.cs` 130). `x-changed-by` has `apptfield.*` and
   `patfield.*` but not `apptfielddef.*` and `patfielddef.*`. After a rename the program looks for the new name (CP 3693 to 3726) and draws nothing. Both, by All.
4. **The waiting room after a save.** The three important saves offer only `getAppointmentPeriod` in `x-screens`. `RefreshPeriod` always reads the waiting room too (CA 3373), and "arrived", "seated" and
   "dismissed" are what `confirmAppointment` sets, so 0 calls after the save cannot be held there. Proposed: a part `WaitingRoom` of `getAppointmentPeriod` (today's, whatever the days), or a save that may
   answer with two screens. The separate operation stays for the Waiting Room window.
5. **Moving an appointment still needs two reads before the save:** the patient's `AskToArriveEarly` (CA `MoveAppointment`, and 1628 from the pinboard), and the CodeNums of the appointment's procedures, for the new
   length when the provider changes (`CalculatePattern`). Both belong in the answer. A third read is whether the patient may be scheduled (`PatRestrictionL`, CP 1266, 1311, 1318). The API refuses that itself, but
   the program says so before "Move Appointment?"; a yes or no in the patient's facts would keep that.
6. **What `Covers` must contain**, to be said in the description: the appointments' patients; their guarantors (FamFinUrgNote, BalTotal; `patient.balances_updated` and `family_changed` carry the guarantor); their
   guardians (names); and, while ApptExclamationShowForUnsentIns is on, every member of the family of an insured patient (HasUnsentInsurance looks at the whole family). For the waiting room: its patients.
7. **Meaning**, to be written into the description, by the program's rule:
   - HasMedicalAlert: a problem or allergy of any status counts, also an inactive or resolved one (`Diseases.cs` 37, `Allergies.cs` 155).
   - IsInsuranceToVerify: benefits only of the appointment's InsPlan1 and InsPlan2; enrollment of every coverage of the patient. Without a verification row there is no mark. "Don't verify" always leaves out the
     benefits, the enrollment only with InsVerifyExcludePatVerify (AP 1255 to 1335).
   - Recall marks: disabled recalls count as well; the day scheduled is compared with the appointment's day (`Recalls.cs` 135, 809).
   - Canada: the program goes by the culture of the computer (AP 1697), a server can't. Which setting decides; if it is LanguageAndRegion, it belongs in `Preferences` of `x-changed-by`. For lab fees the
     program always takes the estimated write-off, also once the lab is on a claim.
   - PreAuths: "primary" is the plan with the lowest ordinal, not the one with Ordinal 1; a Canadian lab procedure makes no line; two subscriptions of one plan make one line (`CarrierPreAuths.cs` 150). An order by
     ProcNum after the plan's place is needed: the program has none.
8. **Size of the request.** `Openpms-Screen` takes at most 4,000 characters. With random keys of 19 digits about 200 numbers of operatories and providers fill it. The program will then ask itself; the limit could be
   larger, or a view's number (ApptViewNum) could stand for both lists.

`x-screens`: of the 24 saves none is wrong, and all saves made in the module itself have it. Without it are only saves from windows of their own (clearing or copying schedules, confirming many, merging operatories,
lab cases, custom fields saved as a row); one request afterwards is enough there.

## B. Decided (2026-12-27)

1. **Users limited to clinics.** In the program the reads have no clinic limit: an appointment of the view's provider in another clinic's operatory comes along, the waiting room is the whole practice's with names,
   and only the screen filters (CA 3560). **The API leaves out what our screen would hide, by the same rule, nothing more.** Recorded as a deviation.
   This holds for the parts with the hours of providers and employees. **`Schedules` has the hours of every provider,** as the program's read does (2026-12-28): the screen needs them for operatories without a provider of
   their own (`ScheduleProvUnassigned`), for a provider that the view itself lists, and for the days of a week view.
2. **An appointment changed elsewhere, in a field that doesn't matter.** Today the program reads before a move and stops only when time, operatory, providers, length, status or confirmation changed (`ColumnsOfPlace`,
   `AppointmentSaves.cs`). With the ETag of the answer, a changed note gives 412 as well. **On 412 the program reads once, compares as today, and sends again.**
3. **CareCredit's batch** uses the same table for many appointments (AP 3109); PinnedAptNums takes 100. **Not part of S2: a small operation of its own later.**

## C. The program does it

- All words, dates, colours and names from the lists: names with "NP-", the age ("Age:" from 18, "?" without a birth date), contact methods, lab texts, provider and assistant abbreviations, insurance, referrals
  with telephone. The view elements "Patient number" show PatNum, so ChartNumber isn't missing.
- **adjustmentTotal is rightly left out.** Written at AP 641 and 1230, read nowhere in views, bubble, printing or reports; only a test of ours reads it (`FB2Tests/SpeedStep2Tests.cs` 165). Plug-ins do get the row
  (`DrawEntireAppt_UR`), so a foreign one could read it: the column stays, empty. `writeoffPPO` goes only into an unused variable (CP 1872).
- Employees and Providers: leave out hidden ones, filter by clinic, sort by first name or by the providers' order, and ask only for a single day (`Schedules.cs` 2143, 2202).
- Lab cases: add up the clinic's operatories only. An empty clinic has none.
- Production, goal, verification and hours are asked for only when the view shows them.
- Pinned appointments: ask with PinnedAptNums, also when the view has no operatories; draw only those of the days shown. Planned ones no longer need a second read (CA 4860).
- Waiting time from DateTimeArrived and the server's clock; an arrival entered for later today as E says.
- The user's last view (`userodapptview`) is in none of the lists: one call (`listUserodApptViews`) at the start and after a change of clinic. Without an answer the schedule opens with this
  computer's view.
- Printing the schedule uses the rows already there; the routing slips and the search for an opening have reads of their own. The kiosk, ASAP, planned, unscheduled and confirmation lists and the reports don't use these
  tables. Payer history and predetermination states stay calls of their own.
- **The three saves that matter for speed.** Confirming needs no If-Match, so the read before it (CA 1360) can go: 1 call. Moving: 1 call with A5 and B2. Edit Appointment's OK: 1 call; its window has a read of its own,
  which isn't part of S2.

## D. Our faults

One was fixed at once: a blockout that is also in operatories the view does not show was refused as changed on another computer
([api-appointments.md](../specs/api-appointments.md), section 9, 39). S2 keeps the rule: a blockout has all of its operatories, as the API answers it.

These are display errors in code that S2 replaces. S2 does it right, as a deviation from the program of today, each with its test:

1. Production of the day and the provider bars also count pinned appointments of other days while they are in the table (CP 1824, 3022). In the week view a pinned one can also add a weekday (CP 1919).
2. "[V]": an enrollment is skipped when its number happens to equal the number of the appointment's plan (AP 1265, the number is compared before the type). Enrollment isn't checked at all when no appointment of the
   period has a plan. Medicaid's days aren't used when the plan isn't among the period's plans.
3. The bubble's insurance colour finds the carrier by its name, after removing the English "Ins1: " and "Ins2: " (CP 4903): wrong with a translated label or two carriers of one name. CarrierNum1 and CarrierNum2 solve it.
4. `RefreshOneApt` passes operatories and providers one parameter off (AP 627): no effect today.

## E. In the specification since `50128e1`

| Point | What the API answers or takes |
|---|---|
| A1 | `system.screens_changed` tells a user that something they may not see has changed what a screen shows |
| A2, A3 | `x-changed-by` also names `claim.*`, `apptfielddef.*`, `patfielddef.*` and `operatory.*` |
| A4 | a part `WaitingRoom` of `getAppointmentPeriod` |
| A5 | `CodeNums` on the appointment; `AskToArriveEarly` and `IsSchedulingRestricted` on the patient |
| A6 | the description of `Covers` names the patients, guarantors, guardians, those waiting and, with ApptExclamationShowForUnsentIns, the families |
| A7 | Canada by the preference LanguageAndRegion, where the program goes by the computer's culture: a named difference |
| A8 | `ApptViewNum` in place of the long lists of operatories and providers (numbers given beside it count too); 0 is the view "none": every operatory that is not hidden, with `ClinicNum` only those of this clinic |
| B1 | a user limited to clinics gets what the program's screen would show: the patients waiting and lab cases of their operatories, the hours, notes and holidays of their clinics; the appointments are those of the operatories and providers asked for |

And at `fc134d6` (2026-12-27):

| What | What the API answers or takes | What the program does |
|---|---|---|
| The patient's picture in the bubble | a part `PatientPictures` of `getAppointmentPeriod`: `PictureDocNum` on the patients | asks for the part only when the bubble shows a picture, and for the small picture with `If-None-Match` when the bubble opens |
| Pasting a day of blockouts with Replace | `copyBlockouts` with `ReplaceExisting` refuses before it clears anything: 409 `blockout_outside_view` with `OperatoryNums` when a blockout to be cleared is also in operatories that the view does not show (decided by the owner, [2026-12-27](../decisions/owner-questions.md#privacy-on-screens-clinics-blockouts-forms-and-lists-2026-12-27-second-round)); an overlap, `blockout_overlap`, is told first | shows the reason |
| Moving an appointment | `moveAppointment` names the schedule as its screen | no read after it |

**An arrival entered for later today** is in the answer at once, so that the answer does not change with the clock. The program shows it in the waiting room only from its `DateTimeArrived` on, by the server's clock.
Today `GetPeriodWaitingRoomTable` leaves it out until then (`DateTimeArrived < NOW()`), so staff see no difference, and nothing has to be asked again when the time comes. S2 has a test for it when it is built: not
shown before that time, shown from it on, also when the computer's clock is wrong.

## F. Built

Switched off, as all reading through the API is (`ApiRouting.IsReadRouted`): until it is on, the schedule reads the database as before.

| Part | Where |
|---|---|
| The question, the answer, and the tables the schedule draws | `OpenPmsDentalBusiness/Api/Appointments/AppointmentPeriodReads.cs`, `AppointmentPeriodTables.cs` |
| A line in each of today's methods, for whoever else calls them | `Appointments.cs`, `Schedules.cs` |
| The open schedule without its window: which days, when it asks, what waits until they are shown | `AppointmentPeriodScreen.cs` |
| The module: asks, draws, saves for its screen | `ControlAppt.Reads.cs`, and branches in `ControlAppt.cs` |
| The text that stands in place of the days while they are on their way | `ControlApptPanel.Reads.cs`, `ScreenLoadNotice` |

How it behaves:

- **A day is one call,** with every part that the view shows. The window goes on at once. The day before stays for a moment and takes no click; after 0.15 seconds "Loading..." stands in its place. Another day chosen meanwhile gives up the
  one before.
- **What others change comes by itself** ([READS-G4](READS-G4.md)). While another module is shown, the schedule hears it and asks when it is shown again. The refresh of every minute only moves the red line.
- **A save from the schedule brings it along** ([READS-G, G12](READS-G.md#g12-a-save-names-its-screen)): moving, resizing, breaking, blockouts, the pinboard's provider, and the OK of Edit Appointment. No call follows. The version that the schedule shows goes with the save, so none comes
  before it either; when it is no longer the stored one, B2 applies.
- **The pinboard:** what is sent there comes with the days (`PinnedAptNums`), at most 100. What a save makes for it comes with that save (`$Saved`). What the handler wants to do next waits for it (`WhenHere`, `WhenShown`), without holding
  the window.
- **No answer:** the text says why, and the days come by themselves as soon as there is an answer. Days that are shown stay. The copy of the schedule on the computer, for a longer time without the API, is a piece of its own;
  `PeriodStateChanged` in `ControlAppt.Reads.cs` is its place.
- **Another user** never sees what was asked for the one before.
- **Operatories not shown.** An operatory of the view that belongs to another clinic than the user's is named in the answer (`OperatoriesNotShown`; an API that does not know this leaves it out). Its column is not empty, it is not shown, and
  it says so: "Not shown to you", once, in the middle of what can be seen of it, beside any appointment of the user's own clinic that is in it, in the colors of the theme. A column not shown to the user takes no appointment and no blockout:
  not by dragging, from the pinboard, by a double click, or from the menu; the list in Edit Blockout and the search for openings leave it out (`ControlApptPanel.NotShown.cs`).
- **A move that the API refuses** puts the appointment back where it was, with the reason; one from the pinboard stays on the pinboard.

Not part of it, and still read as before: the patient at the side when another one is clicked, the payer history, the lists named in C, and lab cases'
own window. `GetPeriodWaitingRoomTable` and the others stay for the database until the whole program reads through the API.

The faults of D: 1 and 3 are gone from both ways, because the drawing is the same; 2 from both ways too (`Appointments.VerifyIns.cs`); 4 passes its parameters right.

Tests: `FB2Tests/AppointmentPeriodCompareTests` (every column of every table, the database against the answer, and D2), `OpenPmsApiTests/AppointmentPeriodScreenTests` (calls, days given up, changes elsewhere, saves, the pinboard, no
answer, another user), `AppointmentsSetupTests` (the user's last view), `AppointmentsModuleTests` (the module itself: the same picture both ways, operatories not shown, a move refused), `ScheduleRulesTests` (D1, D3), and the schedule's four rows of `ReadBudgets.tsv` in `ScheduleScreens`.

## G. The measure

What [api-reads.md, 15.4](../specs/api-reads.md#154-the-measure) asks to be written down for the first screens.

**Times,** taken with `ReadBudgetTests.MeasureScreens` (`OPMS_PERF`): 40 appointments a day, both ways in the same run, on one computer, with the network's delay added to every trip. The stand-in answers at once, so **the time
the service itself needs is not in them**; what is left of the budget is for the service, and the trial with it decides whether the budget is held. Drawing is the same both ways and is not in them either.

| Screen | Budget, cable / Wi-Fi | Through the API, 0.3 / 3 / 10 ms delay | From the database, 0.3 / 3 / 10 ms delay |
|---|---|---|---|
| A day | 120 / 150 ms, 1 call | 6 / 8 / 15 ms, 1 call | 19 / 59 / 165 ms |
| A week | 1 call | 33 / 34 / 39 ms, 1 call | 37 / 72 / 164 ms |
| Edit Appointment, closed without saving | 0 calls | 0 calls | 0 |
| Edit Appointment, OK, until the schedule is right | 100 / 100 ms, 0 calls beside the save | 6 / 9 / 16 ms, 0 calls | 20 / 66 / 187 ms |

**Methods and fields.** 8 methods have a line for the API (`GetPeriodApptsTable`, `GetApptFieldsByApptNums`, `GetPatFields`, `GetPeriodWaitingRoomTable`, `GetPeriodSchedule`, the hours of employees and of providers,
`UserodApptViews.GetOneForUserAndClinic`). `AppointmentPeriodCompareTests` compares every column of their tables, the 83 of the appointments among them, except two that nothing uses (`adjustmentTotal` and `writeoffPPO`, C).

**Differences found so far,** by reading the code and by comparing with the stand-in:

| Kind | How many |
|---|---|
| The API's: a fact that was missing or not described (A) | 8, all in its specification since |
| Decisions (B) | 3 |
| The program's own faults (D) | 4 |

**Not known yet,** because it needs the trial with the service ([READS-G10](READS-G10.md) has the day and each of these methods ready to run): the differences on the same data in both, and how many rounds it takes until there is none. The time spent on each side was not recorded.
