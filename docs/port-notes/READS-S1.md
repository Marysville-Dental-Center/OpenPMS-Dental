# READS-S1: Select Patient, compared field by field and built

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Screen S1 of [reading through the OpenPMS API](../specs/api-reads.md). A to D were written before any code; what is built is in [E](#e-built). Compared: the operation `searchPatients` of the
[API's specification](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) with the window (`FrmPatientSelect`), `Patients.GetPtDataTable` and its other callers. By reading only.

**It fits.** Eleven points were for the text or the service (A; all are in the specification since `a8527be`, 2026-12-27), five were decided (B), the program does the rest (C), and four faults of ours go with
the move (D).

## A. For the API, most important first

As compared at `3b5f25d`. All are answered in the specification as it is now.

1. **All clinics, whoever asks.** With the preference "Do not show patients of restricted clinics" on, the API left out the patients of clinics that the user is limited from, also when the program had asked
   without clinics. Two windows of an ERA act on "exactly one patient of this name": with a hidden limit two become one, and the wrong patient is opened. Now: `AllClinics`. The program sends it for every
   search that names no clinic, so the API leaves out nobody without a word.
2. **`MayOpen`** in three cases: always while the practice uses no clinics; a patient of no clinic only for a user who is not limited; a user's clinics are those that are not hidden, so a patient of a
   hidden clinic needs an appointment in another one, also for a user without limits.
3. **`%` and `_` typed in a box** stay any text and any one character, as today.
4. **Blanks at the ends** count: "De " finds "De La". Only the claim number's do not.
5. **Phone:** without any digit it is as left out; with the phone number table all 0s and 1s at its beginning are taken off.
6. **An exact phone number** is decided once for the whole search (D3).
7. **`IsExactMatch`:** the first name itself, not the preferred one; the phone number as the program writes it.
8. **`IncludeMerged=false`** still shows a patient into whom somebody was merged later.
9. **Admission and specialty:** without an admission date every completed admission examination counts; of several specialties, the first by name.
10. **Masks:** the API masks by the two preferences too, not only by permission, and `showPatientField` answers the one that somebody asks to see, with its line in the Audit Trail.
11. **Pages:** Previous 40, Next 40 and Get All, not "more while one scrolls".

## B. Decided (2026-12-27)

1. **The Social Security number** stood in the list in full for everybody while the preference to mask it was off, also for somebody without the permission to see it. The API masks it for them, and so does
   the program's own way since [private fields on screens](../specs/private-fields-on-screens.md): no difference is left.
2. **Get All** asks for pages of 1,000: the first patients at once, the others when all are there; the next search gives them up; each patient once. It has a budget line of its own.
3. **Next and last visit after Get All** stay blank, as today.
4. **"Show Archived/Deceased/Hidden Clinics" with one clinic chosen** adds no hidden clinics, since the box's list never holds one. Left as it is.
5. **The Central Manager** searches other practices' databases by the beginning of a clinic's name. It stays direct (`GetPtDataTableFromDatabase`).

## C. The program does it

- **A number that is none** (patient, invoice), and a text longer than any column: nobody, without a call.
- **The birth date** is read as today; none before 1880 or after 2100 is searched for.
- **The patient who was open** (`InitialPatNum`) goes with a page, not with Get All. The last name in the box comes from the caller, so the window opens with one call.
- **Names** of billing type, site, provider, clinic, specialty and recall type come from the lists in memory, those of hidden ones too, and the row colors of New York's mental health offices from the answer's facts.
- **Dashes** in a masked number, and "xx/xx/xxxx" for a birth date that was left out although there is an age.
- **When a search starts** (fewest letters, pause, Search, empty boxes) stays with the program's settings.
- **`RegKey` and `OtherPhone`** are always blank, in the database's way too. `TxtMsgOk`, `DateFirstVisit`, `MedUrgNote` and `CreditType` stay blank: they stand in the database's table, and nobody who gets the table reads them.

## D. Faults that go with the move

Fixed in both ways, each with its test.

| | What it was | Test |
|---|---|---|
| D1 | Next 40 was lit when exactly 40 matched, and its page was empty | `PatientSearchCompareTests.APageOfExactly40_IsTheLast` |
| D2 | With the phone number table, the page with the patient who was open before had 41 rows, the last of them again on the next page | `...ThePatientWhoWasOpen_IsFirst_AndThePagesHaveEverybodyOnce` |
| D3 | An exact phone number was decided anew on each page: the page after the last showed patients whose number only begins with it | `...AnExactPhoneNumber_IsDecidedOnce_ForAllPages` |
| D4 | New York's mental health offices: the discharge date counted for a row's color only while the list had its column | `...WhoIsDischarged_IsBlack_WithoutTheColumnToo` |
| D5 | **Enter opened the first patient of the old list** when it was pressed before the pause after the last letter had passed. It searches now, and the next Enter opens | `SelectPatientWindowTests.FromTheDatabase_...` |
| D6 | Without "Refresh while typing", Previous 40 and Next 40 did nothing | the same |
| D7 | A search that was overtaken could take the place of the later one, in every window with `FilterControlsAndAction`: a thread that started late took the later one's sign to stop. Too rare to provoke in a test; the API's way has no such thread | none |

## E. Built

Switched off, as all reading is, until the release that has everything ([api-reads](../specs/api-reads.md), section 11). While it is off, the window searches the database as before, with the corrections of D.

| What | Where |
|---|---|
| The question, the answer made into the window's table, the masks | `OpenPmsDentalBusiness/Api/Patients/PatientSearches.cs` |
| The list without its window: asks, gives up, Get All in two steps | `Api/Patients/PatientSearchScreen.cs`, on `ScreenLoader` |
| The window | `WpfControlsOD/Frms/FrmPatientSelect.Reads.cs` |
| Behind `Patients.GetPtDataTable`, for two windows of an ERA (which ask for two patients at most, `RowsMax`) and the EHR's simple list | one line in `Patients.cs` |
| View SS# and View DOB | `Patients.ViewSsn`, `Patients.ViewBirthdate`, as in Family: `showPatientField` |

- **Not on `ApiScreen`,** which the schedule and Family share. That keeps an open screen up to date by events; a list of search results must not move under the hand of whoever is about to choose from it, and it is
  made anew with the next letter anyway. `ScreenNoticePanel` lies over a module; this window is a WPF one and shows the same texts at the same times (`ScreenLoadNotice`) in a label of its own.
- **One call** when the window opens, and one for each search. A letter typed gives up the call before; the letters between are not asked for. The same question is not asked twice while it is on its way,
  nor when the pause after a letter ends and Enter has already brought its list.
- **While an answer is on its way,** the list of the letters before stays for a second without taking a click, a double click or OK; then "Loading..." stands in its place. In the usual time nothing flickers.
- **Without an answer** the window says why, and Search tries again.
- **Get All** shows the first 1,000, "loading more...", and then all; who was chosen meanwhile stays chosen. When the others don't come, the count says "Only 1000 Records loaded".

**Not built here:** adding a patient from the window still reads the new family from the database; that belongs to Edit Patient, which the window opens for it ([READS-S3](READS-S3.md#c-what-the-program-does)). The EHR's simple list searches in the background since the Images module was built.

**Checks:** `OpenPmsApiTests`: `PatientSearchTests`, `SelectPatientWindowTests` (also the pictures: `OPMS_SELECTPATIENT_GALLERY`), and three screens in `ReadBudgets.tsv`; `FB2Tests`: `PatientSearchCompareTests`, every
column both ways.

## F. The measure

What [api-reads.md, 15.4](../specs/api-reads.md#154-the-measure) asks for, as [for the day of the schedule](READS-S2.md#g-the-measure) and with the same limits: the stand-in answers at once, and drawing is not in the times.

**Times,** taken as for the schedule (`ReadBudgetTests.MeasureScreens`), with 2,500 patients:

| Screen | Budget, cable / Wi-Fi | Through the API, 0.3 / 3 / 10 ms delay | From the database, 0.3 / 3 / 10 ms delay |
|---|---|---|---|
| Select Patient opens | 220 / 260 ms, 1 call | 2 / 5 / 12 ms, 1 call | 5 / 11 / 25 ms |
| A letter typed | 60 / 80 ms, 1 call | 2 / 4 / 12 ms, 1 call | 6 / 11 / 25 ms |
| Get All, until all are there | no longer than today, 3 calls | 30 / 35 / 55 ms, 3 calls | 53 / 57 / 68 ms |

**Methods and values.** Four reading methods are replaced: the search itself, the last name of the patient who was open, their appointments when somebody is chosen who belongs to another clinic, and the number behind View SS#.
`EveryColumn_IsTheSame_BothWays` compares every column that is served, for a patient with all of them filled in and one with none, and `TheList_IsTheSame_BothWays` the window's own cells.

**Differences found so far,** by reading the code and by comparing with the stand-in:

| Kind | How many |
|---|---|
| The API's: a fact that was missing or not described (A) | 11, all in its specification since |
| Decisions (B) | 5 |
| The program's own faults (D) | 7, all fixed here |

**Time spent on the program's side,** by the AI assistant that built it, from the first line of code to the last picture: 0.7 hours of work and 3.9 hours of waiting for 18 runs of builds and tests,
a third of it for the proofs that the tests of D fail without the corrections. The comparison (A to C), the specification and the service are not in it.

**Not known yet,** because it needs the trial with the service: the differences on the same data in both, and how many rounds it takes until there is none.
