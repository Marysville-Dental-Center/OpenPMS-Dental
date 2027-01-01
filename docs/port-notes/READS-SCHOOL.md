# READS-SCHOOL: the dental school's windows, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

What these windows read today, what the service answers in its place, and what is missing in the specification. For the package of [reading through the OpenPMS API](../specs/api-reads.md) that moves them.
The code came afterwards (section 6). Nothing is switched on by it.

**Compared:** the program at `5570c4169` with OpenPMS-Dental-API's specification at `52c4c815` (2026-12-29). By reading only: nothing was run or measured, and the service's code was not read.

**In short.** The windows save through the API already, and the edit windows have their record with its rows. Courses, classes and providers are lists in memory, so the names in a list need no answer of their own.
**Two answers are missing:** the students of a class with how many requirements each has done, and whether a grading scale is in use. One filter is missing for the evaluation report. No fault of the program was found in what they read.

**Verdicts:** *CLOSE (API)* the service adds something; *CLOSE (program)* the program adapts.

## 1. Requirements

| Window | Today | With the service |
|---|---|---|
| Student Requirements, one student (`FormReqStudentOne`) | one question with course, patient and appointment | `listStudentRequirements`: every column, the same order, and `x-changed-by`. A student gets their own only |
| Student Requirements, many (`FormReqStudentsMany`) | one question: the students of a class, each with the number of requirements done in a course | **missing: SC1** |
| Edit Student Requirement (`FormReqStudentEdit`) | the requirement, its patient, its appointment | `getReqStudent`; the patient's name and the appointment are in the row of `listStudentRequirements`, from which the window is opened. A patient chosen in it comes from Select Patient |
| Requirements Needed (`FormReqNeededs`) | all, by description | `getAllReqNeededs`, with the `ETag` that `replaceReqNeededs` takes |
| Its Edit window: who has done it, before Delete | one question with the students' names | `listReqStudents` with `ReqNeededNum`: those with a `DateCompleted`, their names from the providers in memory |
| Requirements of an appointment (`FormReqAppt`) | those attached; for each class and course chosen, the requirements | `listReqStudents` with `AptNum`; `listReqNeededs` with class and course. The students are providers in memory |

**SC1, CLOSE (API): `listClassRequirements`**, `GET /reqstudents/ClassCounts` with `SchoolClassNum` and `SchoolCourseNum`, both required: for each provider of the class `ProvNum`, `CountCompleted` and `Count`, by last and first name, `Covers`, and `x-changed-by` for
`reqstudent.*` and `provider.*`. `listReqStudents` with the course could be counted by the program, but it brings every requirement of every class that ever took the course. Who may see it: as `listStudentRequirements`, so a student gets
their own row only.

## 2. Evaluations

| Window | Today | With the service |
|---|---|---|
| Evaluations (`FormEvaluations`) | one question by day, name, student, course and instructor | `listEvaluations` with the days, course, instructor and student. The names, the course and the scale come from memory (SC3), and the program filters by a part of the student's name. An instructor without `AdminDentalEvaluations` gets their own only |
| Edit Evaluation (`FormEvaluationEdit`) | the evaluation, its criterions, and **for each criterion its scale and the scale's grades** | `getEvaluationWhole`, and the scales from memory (SC3) |
| Evaluation forms (`FormEvaluationDefs`) | one question by course | `listEvaluationDefs` with the course, sorted by the program: course, title |
| Edit Evaluation form (`FormEvaluationDefEdit`) | the form, its criterions, all scales | `getEvaluationDefWhole`, and the scales from memory |
| A copy of a form | three questions and the saves | `copyEvaluationDef` |
| Grading Scales, Edit Grading Scale | all scales; the grades of one; whether an evaluation uses it | `listGradingScales`, `getGradingScaleWhole`; **the use is missing: SC2** |
| Evaluation Report (`FormEvaluationReport`) | the students who have evaluations in the chosen courses from the chosen instructors, then a query of the report | `listEvaluations`, **with several courses and several instructors: SC4** |

- **SC2, CLOSE (API): `IsInUse` in `getGradingScaleWhole`:** true while an evaluation or a criterion of one uses the scale. The window opens such a scale to look at only. `saveGradingScale` refuses it (`in_use`), but only after staff have typed.
- **SC3, CLOSE (program): the scales and their grades are asked for once for each window,** with `listGradingScales` and `listGradingScaleItems`. A school has a handful. Edit Evaluation then needs three questions, today two for each scale and
  one for each criterion.
- **SC4, CLOSE (API), small: `SchoolCourseNums` and `InstructNums` for `listEvaluations`,** as lists. The report is then made of the rows of one answer, the names from memory. It leaves nothing for a query of its own.

## 3. Setup

`SchoolClasses` and `SchoolCourses` are in memory and come with the other lists kept there (`ReferenceDataStore`); their Edit windows ask nothing more, and Delete is refused by the service with what uses the course. Dental School Setup's user groups are in memory
too, and `setDentalSchoolUserGroup` counts the users with `IsDryRun`. **Nothing is missing.**

## 4. Kept current

Only `listStudentRequirements` says what changes it. These windows are opened, used and closed, and today none is kept current; so the others may stay without it. Student Requirements with its many students stays open while others work: SC1 has it.

## 5. For the service

| | What | Verdict |
|---|---|---|
| SC1 | `listClassRequirements` by section 1 | CLOSE (API) |
| SC2 | `IsInUse` in `getGradingScaleWhole` | CLOSE (API) |
| SC4 | `SchoolCourseNums`, `InstructNums` for `listEvaluations` | CLOSE (API) |

## 6. What reads through the API now

Built 2026-12-29 against the specification at `601763d8`, which has SC1, SC2 and SC4. **Switched off:** the chart area (`Clinical`) and the image area (`Images`) read from the database in this build, as the other areas do.

- **Requirements:** those of an appointment, those a class needs in a course, and the students of a class with their numbers (SC1) in place of every requirement of the course.
- **Evaluations** (`Api/SetupLists/SchoolReads.cs`): the list, one evaluation with its criterions, the students to choose for the report, and the report itself, each from one `listEvaluations`. The report runs behind the progress window now, also without the API. Student, instructor and course come from memory, the scale's name from
  `listGradingScales`. As in the database's questions, an evaluation is left out when its student, its instructor or its scale is gone, and one of a deleted course says "(deleted course)".
- **A part of a student's name is compared here,** after the answer has come: the operation takes no name.
- **The Evaluation Report follows the list of evaluations:** without Admin Dental Evaluations it has the user's own.
- **Edit Evaluation** asks for all scales once (SC3), also without the API. Before, it asked once for each criterion. The grades are asked for once for each scale it uses.
- **Edit Grading Scale** asks whether an evaluation uses the scale (SC2).
- **Screenings** (`Api/Images/ScreenReads.cs`): the groups of some days, one group, its screenings and its patients. **Edit Screening Group** has all it shows from one answer, `getScreenGroupEdit` (specification `22abdc9b`): the group, its patients with their names, and its screenings with whose sheet each has. After each screening it asks once more. From the
  database it asks for the names at once in place of one question for each row. A patient of a clinic that is not open to the user stands there as "(patient of another clinic)".

Without a caller, so not moved: `ReqNeededs.Refresh`, `EvaluationCriterions.GetOne`.

`SetupReadsTests` asks each question of the database and of a stand-in for the service, and compares the answers. The comparison with a real service has a line for each (`tests/ApiTrialTests/Reads/SetupReads.cs`); it was not run yet.
