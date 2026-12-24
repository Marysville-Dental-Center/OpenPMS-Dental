# Port note: BUGS-INSURANCE-3, Trojan's files, and carriers without a name

Numbers 54 to 58 of section 9 of [insurance setup and fees onto the OpenPMS API](../specs/api-insurance-setup.md#9-bugs-found), found when the area's difference table was gone through again ([MA-ROUTE-INS](MA-ROUTE-INS.md)). They are fixed in the program now; the
notes before are [BUGS-INSURANCE](BUGS-INSURANCE.md) and [BUGS-INSURANCE-2](BUGS-INSURANCE-2.md). Only practices that use the Trojan benefit service (the program link Trojan) have 54 to 56.

| Bug | What was wrong | What changed | Tests |
|---|---|---|---|
| 54 | **Patients lost their insurance.** A line of `DELETEDPLANS.TXT` with status F and an empty Trojan ID dropped the coverage of every patient on a plan without a Trojan ID, that is on nearly every plan, when the program started. In `ALLPLANS.TXT` a plan without an ID overwrote the first plan here that has none; the two reports of pending deletions listed all of them | A blank ID, one without a letter or digit, never finds a plan: not in `InsPlans.GetByTrojanID`, `TrojanQueries.GetPlanWithTrojanID` and the reports' query, which also leave out plans without an ID by themselves, not in `Trojan.DropPlans`, and it is not sent to the OpenPMS API. Such lines are skipped, and the user is told once how many | `TrojanFilesDbTests`: `DeletedPlans_ALineWithoutAnID_*`, `ABlankID_*`, `PlanUpdate_WithoutAnID_*`; `TrojanPlan_IsAppliedWhole_AndDropped` |
| 55 | The same file was trusted: a blank line, a field without quotes or a short line stopped the program's start-up check with an error, at every start; an ID went into the reports' query as it was, so an apostrophe broke it and more could be put in | `TrojanDeletedPlans` (new) reads it line by line: blank lines do not count, quotes may be missing, a missing reason is empty, and a line that ends before the field that says whom to contact is skipped and counted. The IDs are parameters of the query (`Db.GetTable` with parameters is new). A file of more than 10 MB (`ALLPLANS.TXT`: 100 MB) is refused, and one that Trojan is writing is read at the next start | `DeletedPlans_*` |
| 56 | Every plan in `ALLPLANS.TXT` that is not in use here left a carrier behind | The plan is looked for first; nothing is written without one | `PlanUpdate_WithoutAPlanHere_MakesNoCarrier` |
| 57 | An 834 file whose payer has no name made a carrier without a name, and the next such payer's patients got its plans | The payer is refused, and named in the result by its tax ID; its members stay in the file | `Import834_APayerWithoutAName_IsRefused` |
| 58 | A carrier could be named with only spaces, in Edit Carrier and in the plan window | Refused, as an empty name is (`Carriers.IsNameBlank`) | `CarrierName_OfSpaces_IsNone` |

## Whether 54 ever happened

The edit log of insurance plans shows it: a dropped plan gets `PLAN DROPPED BY TROJAN` at the start of its note and loses its Trojan ID in the same save. A plan with the first and not the second had no Trojan ID, and was not Trojan's to drop. This query only reads; an
administrator can run it. No rows: it never happened, as far as the log goes back.

```sql
SELECT l.FKey AS PlanNum, l.DateTStamp, l.UserNum
FROM inseditlog l
WHERE l.LogType=0 AND l.FieldName='PlanNote'
	AND (l.NewValue LIKE 'PLAN DROPPED BY TROJAN%' OR l.NewValueBig LIKE 'PLAN DROPPED BY TROJAN%')
	AND NOT EXISTS (SELECT 1 FROM inseditlog t WHERE t.LogType=0 AND t.FKey=l.FKey AND t.FieldName='TrojanID' AND t.OldValue<>''
		AND t.DateTStamp BETWEEN l.DateTStamp - INTERVAL 1 MINUTE AND l.DateTStamp + INTERVAL 1 MINUTE)
ORDER BY l.DateTStamp, l.FKey;
```

- A person who typed those words into a plan's note is found too.
- Whom the plans covered is not in a log: the drop writes none. A backup from before the time in `DateTStamp` has it (`patplan`, `inssub`). Nothing is repaired by the program.
- A plan that `ALLPLANS.TXT` overwrote is not found: that save has no entry in the edit log.

## Proposed release notes

- **Trojan:** a line without a Trojan ID in Trojan's list of deleted plans no longer takes patients off their insurance. Before, such a line dropped the insurance of every patient whose plan is not from Trojan. If you use Trojan, ask your administrator to run the check in the
  notes of this change.
- **Trojan:** a line that is not complete no longer stops the list; the program says how many lines it skipped. Plans that you do not have no longer add insurance companies to your list.
- **834 import:** an insurance company without a name in the file is not imported; the result says so, and its patients stay in the file.
- An insurance company needs a name: spaces alone are refused.

## Tests

Nine new, in `M2INSPLANTests` (`TrojanFilesDbTests`, 8, and one for the 834 import), on its scratch database; the blank IDs in a test there was in `OpenPmsApiTests`. With the old behaviour put back, 6 failed, each for its bug: 54 (three), 56, 57 and 58. Not proved so: the IDs as parameters, the file's size, and
the lines without quotes, whose old code is gone. The two windows' checks are read from the source, since they show a message box. The question before `ALLPLANS.TXT` is read, and its messages, were not driven.

**The gate** of 2026-12-24, a full build with analyzers: `M2INSPLANTests` 100, `M2CARRIERTests` 104, `N64ATests` 50, `P262LinksTests` 61, `NoHqTests` 147, `ProjectFileTests` 171 and 1 skipped, `OpenPmsApiTests` 2,267, 24 skipped and 1 failed:
`OperationsThatTakeNoSigner_AreNeverSentOne`, whose list lacks `saveSheet`, which takes a signer since the client at specification `fe8ef7e`; it is not this change's.
