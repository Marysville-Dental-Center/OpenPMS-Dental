# READS-INS: insurance plans, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

The windows that choose, show and change an insurance plan, for package RD-6 of [reading through the OpenPMS API](../specs/api-reads.md). How they save is in [MA-ROUTE-INS](MA-ROUTE-INS.md).

**Switched off:** `ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)` answers no in this build, and everything below is then read from the database.

| Piece | What | State |
|---|---|---|
| 1 | Select Insurance Plan, for the six places that open it | built |
| 2 | Edit Insurance Plan | built |
| 3 | Insurance Plans and combining them, the plans with a procedure code's overrides, Check Insurance Plan Fees, Carriers, Employers | built |
| 4 | The change logs of a plan and of a coverage | built |
| 5 | Plans for Family, Add Insurance, Select Insurance Plan's list, Move Subscribers, Insurance History, the review of a pending insurance | built |
| 6 | The Insurance Verification List | built |
| 7 | A request for benefits with its answer, and the history of these requests | built |
| 8 | Trojan's plan files, read when the program starts | built |
| 9 | The form for a Canadian payer's answer (`FormCCDPrint`) | waits for the API. Read through the API, the program says that it isn't available yet, and nothing is read or printed. When the payer wants the claim in the mail, it says that too: the paper claim is printed from Edit Claim. What it needs is written down for Canada's own step ([legacy-claims-sending.md](../specs/legacy-claims-sending.md), section 7) |

Insurance Remaining goes with the Treatment Plan's figures ([READS-TP](READS-TP.md)).

## 1. Select Insurance Plan

`InsPlanChoices.Read(patNum)` (`Api/InsuranceSetup/InsPlanChoices.cs`) gives the rows in one call, `getInsPlansToChoose`, or from the database. The window (`FormInsPlanSelectFam`) and what it hands back are the same both ways. New Claim, Other in the Account (`FormClaimCreate`) asks the same question and shows the patient's own plans first, by the order of the coverages.

| Opened from | Takes from the choice |
|---|---|
| Edit Appointment, Insurance 1 and 2 | the plan |
| Edit Claim, Other Coverage | the plan and the subscription |
| Payment Plan, Change | the plan and the subscription |
| Edit Procedure, Add Estimate | the plan and the subscription; without asking when the patient has exactly one coverage |
| Treatment Plan, PreAuthorization | the same, with the plan's claim form, whether it is medical, and the relationship |

- **The choice is an `InsPlanChoice`, not the rows of the plan and the subscription.** The answer has only what these windows use, and a column that is not there must not look empty. Edit Procedure and the Treatment Plan work out an estimate from the whole plan when they save it
  themselves, and take it then from the plans that they have loaded.
- **The question is asked before the window is there** and waits for the answer, because two of the places show no window when there is nothing to choose. It was four questions to the database and one more for each row.
- **No answer** is said when the window is shown, which then closes as with Cancel. Nothing is chosen, so every place shows it.

**Corrected on the way,** both ways: a subscription whose plan is gone made the window fail. It has a row without a carrier now, and choosing it says why it can't be.

## 2. Edit Insurance Plan

`InsPlanEditData` (`Api/InsuranceSetup/InsPlanEditData.cs`) has all that the window shows: the plan, the subscription, the coverage, the benefits, the names, the adjustments, the other subscribers and the three dates. That is one call, `getInsPlanEdit`, or the questions
that the window asked the database before. `FormInsPlan.Read.cs` is the window's part. A subscription opened without a coverage (Plans for Family) is named by its own number (`InsSubNum`), when it is read and when it is saved.

| When | What is read |
|---|---|
| The window opens | everything, once |
| A plan is picked from the list | everything of that plan, once |
| Save, Drop, Delete, Request | how the plan, the subscription and the coverage are now, once for all the checks that follow |
| An adjustment is added, changed or deleted; a benefits request is sent | the same answer again, for that part |
| Other Subscribers, another subscriber's note, Change (subscriber), a change for all subscribers | only that |

**Different when it is read through the API:**

| What | From the database | Through the API | Why |
|---|---|---|---|
| The rows the window was opened on | as the caller had them | as they are stored when it opens, for the caller too | an old row would be refused at the save |
| The button Other Subscribers instead of the list | above 10,000 others | above 500 | the answer has at most 500 names; the button's list has all |
| "Received claims exist" when a carrier is changed; claims that stop Drop; what stops Delete | looked for by the window first | the API looks, and asks or refuses in its own words | the check is the save's own, so it is made once |
| Whether the carrier or the employer typed is there already | asked of the database | looked up in the lists in memory, compared as the database compares | those lists are kept current by the API's events |

**Corrected on the way,** both ways: a plan picked from the list that was never verified kept showing the "last verified" date of the plan before it. The older DentalXChange request for benefits (below) named the family's guarantor as the subscriber, had the relationship 34, "other", for everybody, and had the first and last name of the provider who receives the answer in each other's place.

The older DentalXChange request for benefits is still sent by the program on the practice's own connection. What it says of the patient, the subscriber and the providers comes from `DciEligibilityValues`, which has the same text from the database and from the rows. A value that is
masked for the user is never sent: a request that needs it is refused with the reason. So is one for a patient or a subscriber without a birth date in the chart, and the message says whose is missing; it went out with 01/01/0001 before.

**Compared** by the trial's reads ([READS-G10](READS-G10.md)): `tests/ApiTrialTests/Reads/InsPlanEditReads.cs` has each of these questions, for plans, subscriptions and coverages of every kind.

## 3. The lists

`InsuranceLists` (`Api/InsuranceSetup/InsuranceLists.cs`) says what each window asks and makes the answer into the rows that the window reads from the database otherwise, so the window fills its list the same way both times. The list itself is an `ApiListWindow`: it is asked for in the
background, "Loading..." stands over it when that takes long, and the reason when there is no answer.

| Window | What is read |
|---|---|
| Insurance Plans | `listInsPlansShown`, the first 200 in the order chosen; all of them with Get All |
| The same, Combine | the chosen plans in one call, and their benefits in another when the plan to keep is chosen. They were one question for each plan |
| The same, Hide Unused | `countUnusedInsPlans`, for the question before it |
| The plans with a procedure code's overrides | `listInsPlansShown` with `CodeNum`: the override comes with the plan |
| Check Insurance Plan Fees | `listInsPlansShown` with the type of fee schedule, all pages |
| Carriers | `listCarriersShown`, all pages |
| Employers | nothing before a deletion: the API looks who uses the employer, and refuses |

**Different when it is read through the API:**

| What | From the database | Through the API | Why |
|---|---|---|---|
| A plan or a carrier that is changed elsewhere while the list is open | shown when the list is filled again | shown by itself, with the same rows chosen | these windows have no Refresh |
| Blanks before and after what is typed in a filter | looked for too | left out | the API leaves them out of every parameter |
| A click on a plan that is gone | the list says so | Edit Insurance Plan says so and closes | the window reads the plan itself, so it is not read twice |
| Buttons that change or print all plans of a list, while it loads | cannot happen | they say that the list is still loading | nothing is done with a list that is not there |
| Deleting an employer in use | all patients and plans that use it | what the API names of them | the check is the deletion's own, so it is made once |

**Corrected on the way,** both ways:

- Insurance Plans with more than 200 plans showed any 200 of them, sorted. They are the first 200 of the order now.
- Combine Insurance Plans: a plan that was edited from that window kept showing its old values, and was compared and combined by them.
- Plans and carriers that are alike in all that the list is sorted by stand in a fixed order, by their number.

The subscribers of all plans of a carrier in Edit Carrier (Dependent Plans) come with `listRecordUses` ([READS-SETUP](READS-SETUP.md)).

## 4. The change logs

`listInsPlanChanges` and `listPatPlanChanges` give the changes of the days asked for; the time of day in the boxes is looked at by the window, without another call. From the database the whole log is read once, and the window takes the days from it.

**Different when it is read through the API:** the log of a plan is that of the plan as it is stored. From the database it also has the changes of a carrier or an employer that was just typed in Edit Insurance Plan and is not saved yet.

Sections 3 and 4 are **compared** by `tests/ApiTrialTests/Reads/InsPlanListReads.cs`; that each window shows the same both ways is in `tests/OpenPmsApiTests/InsuranceListsTests.cs`.

## 5. The windows about a patient's coverage

| Window | What is read |
|---|---|
| Plans for Family | `getInsPlansToChoose`, as Select Insurance Plan (section 1) |
| Add Insurance, after the subscriber is chosen (`SubscriberPlans`) | the subscriptions, their plans and who has them: `listInsSubs`, `listInsPlans`, `listPatPlans` |
| The list to pick a plan from (`FrmInsPlanSelect`) | `listInsPlansShown`, asked for in the background while somebody types; the plan chosen whole, by its number |
| Move Subscribers | nothing: Edit Insurance Plan and the move itself say when a plan is gone |
| Insurance History (`InsHistDates.GetShown`) | `getProcedureInsuranceHistoryEdit`: its rows, each with its two dates |
| A patient's discount plan | in [READS-TP](READS-TP.md) |
| The review of a pending insurance (`InsPendingReviewData`) | the row, the family, their other pending insurance and the patient's coverages; the plans of the carrier chosen; the subscriptions of the subscriber chosen, once for each |

- **A subscription whose plan is gone** is repaired before Plans for Family and Add Insurance show it, as from the database, and the list is read again. One that cannot be repaired now has a row without a carrier, and does not open.
- **Insurance History's rows** are the code groups in memory, and the answer must have the same ones. If the groups were changed in between, the window says so and closes: a date typed in a row that is not the one stored would be of another service.
- **The plan picker's list** of the letters before stays while somebody types and takes no click. After a second without an answer "Loading..." stands in its place; without an answer the reason does, and Refresh tries again.
- **Without the carrier's plans** the review of a pending insurance offers no plan at all, not a new one either: the plan could be there already.

**Different when it is read through the API:**

| What | From the database | Through the API | Why |
|---|---|---|---|
| Add Insurance: the plan chosen was removed since the list came | said when it is chosen | said by the save | the API looks when it saves, so it is not read twice |
| A pending insurance that another user converted or deleted | looked for before each step | said by the save | the same |

These are **compared** by `tests/ApiTrialTests/Reads/CoverageReads.cs`; that each window shows the same both ways is in `tests/OpenPmsApiTests/InsuranceCoverageTests.cs`.

## 6. The Insurance Verification List

`VerifyWorklists` (`Api/InsuranceSetup/VerifyWorklists.cs`) asks `listInsVerifyWorklist` as the window's boxes say and makes its rows into those that the window takes from the database. `FormInsVerificationList.Reads.cs` is the window's part.

- **One call for a list.** What stands beside the list for the line that is chosen comes with it. From the database that is five or more questions at each click.
- **The window opens without waiting.** Assignments more than 30 days old are cleared behind it (`clearExpiredInsVerifies`), as they only tidy; the list is read again when there were any.
- **Each of the four lists** (the verification list, past due, and the two to assign) is an `ApiListWindow` of its own, and only the one that is seen is asked for. While it loads, or without an answer, there are no lines and nothing beside them, so no button works with a line that is not there.
- **Assigning, a status and a verification** are one call each, and its answer brings the list with the same line chosen. After a refusal, which is shown, the list is read again.
- **The line's plan** opens Edit Insurance Plan with its keys only (section 2). That window says when one of them is gone.
- **A masked number or birth date** is shown as the API sends it. View asks for it, with its line in the Audit Trail.

**Different when it is read through the API:**

| What | From the database | Through the API | Why |
|---|---|---|---|
| The users to choose from | those to whom any line of any day is assigned, and who may work with the list | all who may work with the list in the clinics chosen, then whoever a line shown since the window opened is assigned to, hidden or without the permission too | nothing has to be asked for it, and every line that is assigned can be found by its user |
| A line that is changed elsewhere | shown at the next Refresh | the list's title says that something changed; shown at the next Refresh | the lines stay where they are under somebody's hands |
| What stands beside the list after a Refresh | the line chosen before | that line as it is now; nothing when it is no longer in the list | |

**Corrected on the way,** both ways:

- "Assigned to" was empty for a user who may no longer work with the list, or works in other clinics. It has the name.
- Lines of the same kind, clinic, time and carrier stand in a fixed order: by the patient's name.

It is **compared** by `tests/ApiTrialTests/Reads/VerifyListReads.cs`; that the window shows the same both ways is in `tests/OpenPmsApiTests/InsuranceVerificationListTests.cs`.

## 7. Trojan's plan files

`TrojanQueries` answers both ways. For the report of the plans that Trojan is about to delete: the plans of each Trojan ID (`listInsPlans`), their subscriptions (`listInsSubs`), who is on them (`listPatPlans`) and the subscribers (`listPatients`). For the note that staff choose: the plan of the ID. How the plans are updated and dropped is in [MA-ROUTE-INS](MA-ROUTE-INS.md).

- **Without an answer** the program says why, and the file stays and is read again at the next start.
- **A number or birth date that the user may not see** is a mask in the report.

**Corrected on the way,** both ways:

- In a practice without any employer in its list, the report was empty, so nobody heard of the plans before their patients lost them. The same went for a plan whose employer is gone.
- A birth date that is not known was printed as 1/1/0001. It is left empty.

## 8. A request for benefits

`BenefitRequestData` (`Api/InsuranceSetup/BenefitRequestReads.cs`) has what the window of a request (270) and its answer (271) shows: both with their messages (`getEtransEdit`, by the reader of [READS-RD6](READS-RD6.md)), the clearinghouse's own page where the connection sends one, the plan's group number and carrier, and the names.

- **A page that the user does not get** is no page: Print prints the window's own list then, as for every other connection.
- **A request that somebody else deleted** says so and closes. From the database it opened empty.
- **The note** is saved with the version it was read with, and only when it was changed.
- **The dates of the coverage, and whether the answer has the plan's own group number,** are what the API has read out of the answer (`BenefitAnswer`). Where it could not read the answer, the window lists no dates; only from the database it takes them out of the message.
- **A message that is printed,** and the request that Print sends to ClaimConnect once more for its page, are read at the click (`EtransEditReads.ReadForPrint`), and so is the clearinghouse's own page. When they cannot be read, the window says so and nothing is printed.

**Corrected on the way,** both ways: a date of the payer's that is none stopped the window with an error. It is shown as it stands, and Edit Insurance Plan takes it neither into the note nor as the plan's end.

**The history** (`BenefitRequestShown`, `Api/InsuranceSetup/BenefitRequestHistory.cs`) lists the requests for the plan and the subscriber, the oldest first (`listInsPlanBenefitRequests`). A request that is opened from it is read anew, a Canadian one by Edit Transaction.

Both are **compared** by `tests/ApiTrialTests/Reads/CoverageReads.cs`; that the windows show the same both ways is in `tests/OpenPmsApiTests/BenefitRequestTests.cs`.
