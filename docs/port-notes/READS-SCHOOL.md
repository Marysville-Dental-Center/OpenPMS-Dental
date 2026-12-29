# READS-SCHOOL: the dental school's windows, read through the API

What these windows read today, what the service answers in its place, and what is missing in the specification. For the package of [reading through the OpenPMS API](../specs/api-reads.md) that moves them.
Nothing is switched on by this note, and no code came with it.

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
