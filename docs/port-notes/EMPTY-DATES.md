# Port note: EMPTY-DATES, old rows whose empty date is 0000-00-00

The program writes `0001-01-01` for no date. Rows of earlier versions can hold `0000-00-00` instead. The program's objects read both as `DateTime.MinValue`, so windows show them alike; SQL that compares with `0001-01-01` leaves
the old rows out. Open Dental's own. No fork step, no layout change, nothing to set up. Database Maintenance's DatesNoZeros turns the zero dates of a database into `0001-01-01`, but nobody has to have run it, and it leaves the dates
of signed notes alone.

## One way for every query

| In SQL | For |
|---|---|
| `DbHelper.IsDateEmpty(column)` | "has no date": NULL, `0000-00-00`, `0001-01-01`, any date before 1880, as `date.Year<1880` in the program's code. A plain range (`column<'1880-01-01'`), so an index on the column still serves it; a function such as `YEAR(column)` would not let it |
| `DbHelper.IsDate(column, date)` | equal to a date that can itself be empty: a birthdate somebody searches with |
| no date at all | a full list. Nine lists began with `WHERE changed >= '0001-01-01'` only to have a WHERE |

`EmptyDateTests` (tests/ProjectFileTests) finds the next comparison with `0001-01-01`, or with `DateTime.MinValue` through `POut`. Assignments look the same and are in its list, each with its reason.

## What was left out, and what really happened

Each column was read in every place that uses it, not in the one query alone.

| Column | Query | What happened with an old row | Elsewhere |
|---|---|---|---|
| `claim.DateSentOrig` | `Claims.SetClaimSent`, `SetClaimSentForApi` | sending the claim did not write its first date of sending | Edit Claim fills it in on its own save. The Outstanding Insurance Claims report shows it and filters by it |
| `claim.DateService` | `Claims.GetClaimTable`, both | a preauthorization was not among the claims an ERA is matched with | |
| `repeatcharge.DateStop` | `RepeatCharges.ActiveRepeatChargeExists` | a charge without an end counted as ended: adding another one set the patient's billing cycle day to today (Edit Repeating Charge, the Account) | the run reads the year, so the charge itself always ran. No money changes |
| `discountplansub.DateTerm` | `DiscountPlanSubs.GetDiscountPlanNumForPat` with a date | no plan; without a date it found the plan | see below |
| `recall.DateScheduled` | `Recalls.GetRecallList`, with "Exclude from list if recall scheduled" | the recall was not in the Recall List | the Family module and Edit Recall show it as not scheduled; the ASAP list was right |
| `task.DateTimeFinished` | `Tasks.RefreshChildren` with Show Done; Database Maintenance, TasksCompletedWithInvalidFinishDateTime | a done task without a finish date was not in its list, and the check didn't find it | |
| `popup.DateTimeDisabled` | `Popups.GetForPatient` | the popup did not pop up | its windows show it as on |
| `adjustment.ProcDate` | `RpServiceDateView` | the adjustment had an empty date in place of its own | |
| `refattach.DateProcComplete` | `Procedures.GetReferred`, `RefAttaches.RefreshForReferralProcTrack` (two lists the window reads side by side) | a procedure that isn't complete was missing in Referred Procedure Tracking | |
| `document.DateCreated` | Database Maintenance, DocumentWithInvalidDate | an image without a date, which can't be deleted, was not found | The check writes `0001-01-02`, so it doesn't use `IsDateEmpty`, which would find that date again every time |
| `insverify.DateLastVerified` | `InsVerifies.GetVerifyGridListQuery` | a plan or patient never verified was not in the Insurance Verification List ([INSVERIFY](INSVERIFY.md)) | |
| `patient.Birthdate` | `Patients.GetPatientsWithFirstLastAppointments` | Advertising left out patients without a birthdate; the query says it wants them | |
| `patient.Birthdate` | `GetPatNumByNameAndBirthday`, `GetListPatNumsByNameAndBirthday`, `GetListByNameAndBirthdate` | a search without a birthdate missed them. It can now find two charts where it found one, and then HL7 puts the message into neither, as for any two | |
| `grouppermission.NewerDate` | `GroupPermissions.DeleteNoCache` | the Central Manager could not take the permission back | |
| `registrationkey.DateDisabled`, `DateEnded` | `RegistrationKeys.GetAllWithoutCharges` | no caller | |
| `apisubscription.DateTimeStop` | `ApiSubscriptions.GetOne`, `IsExistingSubscription` | no caller. `GetOne` also compared the table's name, a text, with the number of the enum, so it never found the right one | |
| the date of change or entry of claimproc, fee, insplan, labcase, patplan, paysplit, procnote, referral, rxpat | the full lists `Get...ForApi` | no caller | |

Left as they are: `claimproc.DateInsFinalized` (its own package), comparisons that are later than `0001-01-01`, which leave out both forms, and FormRpLaserLabels, where a zero birthdate has no month and day and so is in no range of birthdays.

### Discount plans

`GetDiscountPlanNumForPat` with a date is asked by Edit Procedure, Edit Appointment and the steps that make procedures, to add the plan's fee schedule to the fees they read. The fee schedule of a procedure is chosen by
`FeeScheds.GetFeeSched`, which never takes a discount plan's; and the discount is worked out by `Procedures.GetDiscountAmountForDiscountPlan`, which asks the database for its fee and reads an empty end as no end. So no fee and no
discount was found that changes. How many subscriptions there are, counts only:

```sql
SELECT COUNT(*) AS Subscriptions, COUNT(DISTINCT PatNum) AS Patients
FROM discountplansub
WHERE (DateTerm IS NULL OR DateTerm < '1880-01-01') AND NOT (DateTerm <=> '0001-01-01');
```

## Tests

`EmptyDatesDbTests` (tests/BDBMTests) writes `0000-00-00` into one row for each place and asks the function; each fails without its fix. The test databases have a blank `sql_mode`, as the program sets it, so a zero date can be stored;
each test first checks that it is. `VerifyGridKeyTests` has the one for the Insurance Verification List, and `QuerySourceTests` its new query.

## A billing cycle day of 0

The program and the column's default give a patient `BillingCycleDay` 1. A row another program made can hold 0, a day no date has. `Patients.GetBillingDay` now reads a day below 1 as the 1st, in every place that uses the day. The
preference `BillingUseBillingCycleDay`, off in a new database and without a place in Preferences, says whether charges follow the day. The rows stay as they are; whoever saves Edit Repeating Charge with the billing cycle day shown stores the day in the box, as before.

| Reader | With day 0, until now | Who reaches it |
|---|---|---|
| Edit Repeating Charge | the box showed 0 and takes 1 to 31, so no repeating charge the patient had could be saved, and no second one added ("Please fix data entry errors first"). With `BillingUseBillingCycleDay` off the box is hidden, but checked all the same. Only a patient's first active charge went through: it takes today's day | staff |
| The Account's Repeat Charges heading | "Billing Day 0" | staff |
| `RepeatCharges.GetBillingDatesHelper` | an exception, with the preference on | tests only |
| `RepeatCharges.IsRepeatDateHelper` | the same answer as for 1: it differs only for a procedure of the 1st, and that is a whole month back | tests only |
| `CreditCards.TotalRecurringCharges`, from `RecurringChargerator.FillCharges` | an exception, with the preference on and procedures on the card. A day above 31 was never a problem there | tests only |

### What one such patient does to everybody else

Nothing in the program today: the windows Repeating Charges and Recurring Charges both ask the OpenPMS API for the run and for the list, in the last release too, and nothing else in the program calls the two functions that threw. What they did, as
long as they were the program's:

- **The run** (`RunRepeatingCharges`): the exception ended the loop. The charges before the patient were made, those of the patient and of everybody after them were not, and the aging of the ones made was left out. The error was
  in the run's result, which the window showed, but the run's date was set all the same, so it did not start again by itself that day.
- **The list** (`FillCharges`): the exception left the function, so there was no list at all, for nobody.

Both now take such a patient as one with day 1, and are tested with one among others. How many such patients there are is counted by the OpenPMS API's own document on the defaults of new records, new-record-defaults-check.md.
