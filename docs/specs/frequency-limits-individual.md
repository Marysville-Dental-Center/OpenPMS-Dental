# Frequency limits with the level Individual count in estimates

Status (2027-01-01): built in the program (1.1), together with the OpenPMS API (1.1.0), which reckons estimates by the same rule.

## The problem

A frequency limit ("2 a year") had an effect on estimates only without a level. Many payers send theirs with the level Individual, and Import stored it so. The plan then showed "2 a year", and the estimate for a third one was as if there were no limit: the patient was told
too little.

## The rule

With the preference InsChecksFrequency on, for one procedure and one coverage:

1. The frequency limits that match it are taken as before: for its code or for a code group that holds it, the plan's and this patient's own. The level may now also be Individual.
2. **When one of them has no level, those with Individual are left out,** whether that one is the plan's or the patient's own. A person may have typed it because the imported one did nothing.
3. When one that is left is the patient's own, the plan's are left out, as before.
4. When any one that is left is met, insurance pays nothing, as before. Of two that contradict each other the stricter counts.

An estimate changes only where there was no limit at all before. A limit for the whole family, a lifetime count and a category's frequency have no effect, as before. A limit with Individual and a quantity of 0, which an old import can have left, doesn't count.

The codes of these limits are also read in the history before the benefit year (`ProcedureCodes.GetCodeNumsForAllLimitations`), or "every 5 years" would never find the earlier visit.

New imports are stored without a level and without a category beside the procedure ([eligibility-frequency-import.md](eligibility-frequency-import.md)).

## Code and tests

`Procedures.HasMetFrequencyLimitation`, `ProcedureCodes.GetCodeNumsForAllLimitations`, `Benefits.IsFrequencyLimitationIndividual`. `Benefits.IsFrequencyLimitation` stays as it was: windows and their checks use it too.

`InsuranceTests` (`FrequencyCasesTests`): `FrequencyCases.json` has 36 made-up cases with a plan, a history, and the estimate before and after. The OpenPMS API runs the same file.
