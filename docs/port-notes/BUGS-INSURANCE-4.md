# Port note: BUGS-INSURANCE-4, another family member's benefits

Number 60 of section 9 of [insurance setup and fees onto the OpenPMS API](../specs/api-insurance-setup.md#9-bugs-found). The note before is [BUGS-INSURANCE-3](BUGS-INSURANCE-3.md).

**What was wrong.** In the insurance plan window, History under the electronic benefits lists the eligibility answers (271) about every family member on the plan. Import stored the individual benefits of a dependent's answer as
overrides of the patient whose window was open, whoever the answer was about: one child's deductible or annual maximum became another's, or the subscriber's, and the estimates used it.

**What changed.** `BenefitImport.SetOwners` (new, without a window) says whose each benefit is:

| The answer is about | Family benefits | Other benefits |
|---|---|---|
| the subscriber (also an old request without a patient) | the plan's, as before | the plan's, as before |
| the dependent whose plan is open | the plan's, as before | that patient's overrides, as before |
| another dependent | the plan's, as before | **not imported**, and a message names the patient whose plan to open |

When nothing is left to import, nothing changes. The answer to a request just sent is always about this patient and is imported as before.

## Which patients may have another member's benefits

This query only reads; an administrator can run it. It lists each patient with individual benefits of their own that were entered after an answer about another dependent of the same subscriber had come.

```sql
SELECT pp.PatNum, s.PlanNum, s.InsSubNum, DATE(b.SecDateTEntry) AS Imported, COUNT(*) AS Benefits,
	(SELECT COUNT(*) FROM etrans o WHERE o.InsSubNum=s.InsSubNum AND o.Etype=24 AND o.AckEtransNum<>0 AND o.PatNum=pp.PatNum
		AND pp.PatNum<>s.Subscriber AND o.DateTimeTrans<=MAX(b.SecDateTEntry)) AS OwnAnswers,
	GROUP_CONCAT(b.BenefitNum ORDER BY b.BenefitNum) AS BenefitNums
FROM benefit b
INNER JOIN patplan pp ON pp.PatPlanNum=b.PatPlanNum
INNER JOIN inssub s ON s.InsSubNum=pp.InsSubNum
WHERE b.PatPlanNum<>0 AND b.CoverageLevel<>2
	AND EXISTS (SELECT 1 FROM etrans e WHERE e.InsSubNum=s.InsSubNum AND e.Etype=24 AND e.AckEtransNum<>0
		AND e.PatNum NOT IN (0,pp.PatNum,s.Subscriber) AND e.DateTimeTrans<=b.SecDateTEntry)
GROUP BY pp.PatPlanNum, DATE(b.SecDateTEntry)
ORDER BY OwnAnswers, s.PlanNum, pp.PatNum;
```

- `OwnAnswers` 0 comes first: the patient has overrides, but no answer of their own to have them from (for a subscriber it is always 0, since the subscriber's own answers belong to the plan). They were imported from another member's answer, or typed in by hand.
- With `OwnAnswers` over 0 they may well be the patient's own. Compare them with the patient's own answer.
- To correct a plan: open the patient's insurance plan, delete the benefits that are not theirs, then import from the patient's own answer, or send a new request. Nothing is repaired by the program.
- Not found: benefits entered before the program recorded when (their date is empty), and those whose request was deleted. An answer that the list shows for a removed coverage is not found either.

The release note is in [next.md](../release-notes/next.md), "Insurance plans and fees".

## Tests

`BenefitImportTests` in `M2INSPLANTests`, without a database: whose the benefits of each answer are, and that the windows say whose plan is open (read from the source; no window was driven). With the old rule put back the first failed.
The query was run on a scratch database with made-up rows.

Gate of 2026-12-24, a full build with analyzers and 10 suites, 3,702 tests, 3,674 passed, 28 skipped, none failed: `M2INSPLANTests` 104, `M2HISTTests` 53, `INSVERIFYTests` 38, `NoHqTests` 147, `ProjectFileTests` 171, 1 skipped of 172.
