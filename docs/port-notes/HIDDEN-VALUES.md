# Port note: HIDDEN-VALUES, a stored value that was hidden since is not lost

A list in a window is filled without the hidden entries: definitions, providers, employees, operatories, clinics, fee schedules, claim forms, coverage categories. When the stored value was hidden since, it was not in the
list, the window showed none or the list's first entry, and Save wrote that, whatever the person had changed. Other windows kept the value but refused to save ("Please select ..."). Open Dental's own, in most windows from
the start. No fork step, no layout change, nothing new to set up.

**Now** the value stays until the person chooses another one, is shown with "(hidden)", and Save goes through.

## One way for every window

| Control | Set | Read |
|---|---|---|
| Combo box, one choice | `SetSelectedDefNum`, `SetSelectedProvNum`, `SetSelectedKey(num, x => x.Num, x => name)` | `GetSelectedDefNum`, `GetSelectedProvNum`, `GetSelectedKey` |
| List box of the WinForms windows, one choice | `SetSelectedDefNum(defCat, num)`, `SetSelectedKeyWithHidden` (new) | `GetSelectedDefNum` (new), `GetSelectedKey` |
| Several choices | the stored entries that are not in the list are added to it: `ListBox.AddHidden` (new), or the window's own list | what is selected |
| A cell of a grid with a list | index -1 for a value that is not in the list, its name in the cell | -1 keeps what is stored |

A list box shows nothing but its rows, so it gets the hidden entry as a last row; the text that `SetSelectedKey` keeps is seen in a combo box only. An entry that is gone altogether is not shown, and its number stays too.

After such a value was set, `SelectedIndex` is -1 and `GetSelected<T>()` is null. Nothing may be decided by them: that is how three windows that used `SetSelectedDefNum` still lost the value. In the WinForms combo and list
box `SelectedIndex=-1` now also clears the kept number, as in the WPF ones.

Where 0 means more than "none", for example the whole plan, all billing types or all unearned types, only a person's choice writes it.

## Windows that wrote a wrong value

| Window | What was lost | What Save wrote |
|---|---|---|
| Edit Benefit | the category | none: the benefit was the whole plan's. A percentage became the plan's general percentage, a deductible or a maximum the general one, an exclusion did nothing |
| Edit Repeating Charge | the unearned types it may take from | without the hidden ones; with none left, all types. Also a type marked "Do Not Show on Account" since |
| Edit Dunning Message | the billing type | all |
| Edit Provider | the fee schedule | the list's **first** one. A fee schedule can be hidden while a hidden provider has it. A stored provider without one stays without one; only a new provider starts with the first |
| Practice Info | the default provider, the default billing type | the list's **first** provider |
| Edit Blockout | the type | the list's **first** one |
| Edit Procedure Button | the category, auto codes | the list's **first** category; without the hidden auto codes |
| Edit Appointment | the assistant | none |
| Edit Claim | the claim form | none: it printed on the plan's form |
| Edit Claim Procedure, By Procedure, the ERA payment window | the payment tracking, in the last two of every row | none |
| Edit Procedure, a row of a saved treatment plan | priority, prognosis, billing types; priority | none ([procedures](../specs/api-procedures.md#9-bugs-found) 42, [treatment plans](../specs/api-treatment-plans.md#9-bugs-found) 28) |
| Edit Payment, of 0.00 | the type | none: an income transfer |
| Edit Schedule | operatories, also those of another clinic than the one chosen | without them; with none left, not specified |
| Edit Recall Type | the blockout types it is restricted to | without them; with none left, no restriction |
| Edit Recall | the status | none |
| Edit Reactivation | the status | none, and the list wrote a commlog entry of a contact that never was |
| Edit Appointment View | operatories, providers | without them: they were missing when they were shown again |
| Required field condition | billing types, providers | without them |
| Edit Screening Group | the provider | none |
| Edit User | alert subscriptions of hidden clinics | without them |
| Billing Options, Late Charges, A/R Manager: saved defaults | billing types | without them; with none left, all |
| Task Preferences | an image category that lost its usage | none |

## Windows that refused to save

Edit Payment, Edit Adjustment (its amount also counted as 0; its own type stays in the list too when it is not one of the types for collections that are listed), Edit Discount Plan (fee schedule, adjustment type), Edit Clinic
and Practice Info (insurance billing provider), claim custom tracking, Reactivation Setup and Recall Setup (statuses), Edit Mount (category), Edit User (default clinic), Edit Fee Schedule Group, Procedure Code Note,
Letter Merge, Automation (commlog type), Accounting Auto Pay, and the sheet fields for a patient picture, an allergy or a problem.

**Two kinds still ask for another one, on purpose:** CareCredit Setup and the setup windows of the card programs. A payment window makes no payment with a type that is hidden, so a program that is on needs one that is shown.
What is stored in a program that is off stays. CareCredit's payment type can't be hidden any more, as those of PayConnect, PaySimple, EdgeExpress and X-Charge (`Defs.IsPaymentTypeInUse`).

The picker of definitions shows the hidden ones it was given, with "(hidden)", and no others; before, one of them made it show all.

## With the OpenPMS API

The fault was in the windows, before the save, so nothing of the API's operations changes: the routed saves get the stored value where they got 0. With it, a completed procedure whose note was changed by a user without
Edit Completed Procedure is no longer refused for a priority nobody touched. The API's own check when a payment type is hidden has to know CareCredit's.

## The next one

`HiddenValueTests` (ProjectFileTests) scans the windows for a list without the hidden entries whose choice is saved by its place in the list or by the chosen object. `HiddenValueWindows.tsv` has the places that were judged
right, each with its reason; a new one fails until it uses the way above or gets a row.

## Tests

| Test | What |
|---|---|
| `BPROCTests.HiddenValuesDbTests` | the windows above with a stored value that is hidden: opened, something else changed, saved, the row has it; and one where another is chosen. The controls themselves. Not opened by a test: the A/R Manager and the setup windows of the card programs |
| `BPROCTests.ProcedureBugsDbTests` | Edit Procedure, planned and complete |
| `ProjectFileTests.HiddenValueTests` | the scan |
| `UiRefreshTests.HiddenValuesGallery` | the pictures (opt-in) |

With the windows as they were, 41 of the 46 tests of the first two rows fail: the ones that pass are those of the two controls and of CareCredit's payment type, which are not windows, and the two of Edit Payment without a hidden type.

**Pictures** (before and after, 100% and 150%; gallery G-HIDDEN-VALUES, approved by the owner on 2026-12-25): Edit Benefit with a hidden category, Edit Payment with a hidden type. With a hidden type the list of payment types is 60 pixels wider, so that "(hidden)" is not cut; beside the box to void or return a card payment it is 46 wider, and that box moves over by as much.

## Values that were lost already

Nothing is repaired: what was stored before is known only where a log has it. These queries only read.

**Benefits whose category became none in an edit.** The insurance edit log has each change of a benefit with the old and the new value. `StillNone` is 1 when the benefit is still the whole plan's; compare it with the
payer's plan before you set the category again in Edit Benefit. A person may also have chosen None.

```sql
SELECT inseditlog.DateTStamp,inseditlog.ParentKey AS PlanNum,inseditlog.FKey AS BenefitNum,covcat.Description AS CategoryBefore,covcat.IsHidden,
	benefit.BenefitType,benefit.Percent,benefit.MonetaryAmt,inseditlog.UserNum,
	IF(benefit.BenefitNum IS NULL,NULL,benefit.CovCatNum=0 AND benefit.CodeNum=0 AND benefit.CodeGroupNum=0) AS StillNone
FROM inseditlog
LEFT JOIN covcat ON covcat.CovCatNum=CAST(inseditlog.OldValue AS UNSIGNED)
LEFT JOIN benefit ON benefit.BenefitNum=inseditlog.FKey
WHERE inseditlog.LogType=2 AND inseditlog.FieldName='CovCatNum' AND inseditlog.NewValue='0' AND inseditlog.OldValue!='0'
ORDER BY StillNone DESC,inseditlog.DateTStamp DESC;
```

`BenefitType`: 1 is a percentage (co-insurance), 2 a deductible, 4 an exclusion, 5 a limitation. Without a log row, a plan with a general percentage beside percentages of categories is worth a look.

**Appointments that lost a former employee.** Each save of an appointment is kept in `histappointment`, as the appointment was after it:

```sql
SELECT before_.AptNum,appointment.PatNum,appointment.AptDateTime,before_.Assistant AS AssistantBefore,employee.FName,employee.LName,MAX(before_.HistDateTStamp) AS LastWith
FROM histappointment before_
INNER JOIN appointment ON appointment.AptNum=before_.AptNum AND appointment.Assistant=0
INNER JOIN employee ON employee.EmployeeNum=before_.Assistant AND employee.IsHidden=1
GROUP BY before_.AptNum,before_.Assistant
ORDER BY appointment.AptDateTime DESC;
```

Of the other values (claim forms, payment tracking, priorities, blockout types, dunning messages, repeating charges, recall statuses) no log has what was there before. What is still stored and hidden, and was at risk, can be
listed for each, for example the repeating charges that take from every unearned type now:
`SELECT RepeatChargeNum,PatNum,ProcCode FROM repeatcharge WHERE UsePrepay=1 AND UnearnedTypes='' AND IsEnabled=1`, and the dunning messages for all billing types: `SELECT DunningNum,DunMessage FROM dunning WHERE BillingType=0`.

## Left

- **Combining two providers** (`Providers.Merge`) moves everything of one to the other and hides it, but not the preferences that name it (default provider, insurance billing provider, and others). It was how the default provider
  came to be hidden. It belongs to the API's `mergeProviders`; see [users, providers and clinics](../specs/api-security-practice.md).
- A provider or a definition that is kept without being shown, as before: Edit Claim Procedure (provider), Edit Medication, medical orders, HL7 definition, the commlog window (type). An image's category shows in its window and in
  the list of images, marked as hidden there ([READS-IMAGES](READS-IMAGES.md), B3).
