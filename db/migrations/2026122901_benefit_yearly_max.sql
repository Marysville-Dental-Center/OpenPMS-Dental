-- A limit that is separate from the yearly maximum: add the benefityearlymax table, which keeps what staff decided
--
-- Fork migration step 2026122901 (package YEARLY-MAX, docs/specs/yearly-maximum-mark.md; owner, 2026-12-29: "Add it"). A limit on one kind of
-- service, such as implants, can use up the yearly maximum or not. One row per benefit for which a person decided it: IsSeparate 1 = it does
-- not, 0 = it does. No row = nobody decided, and the estimate goes by the way the limit was entered, as before. BenefitDateTEntry is the
-- benefit's own SecDateTEntry: a row counts only for a benefit with the same number and the same entry time, so a row that was left behind never
-- attaches itself to a new benefit. An annex of Open Dental's benefit, which is not changed. The program and the OpenPMS API write it. A new
-- fork-only table, created empty. Safe to run again: CREATE TABLE IF NOT EXISTS.

CREATE TABLE IF NOT EXISTS `benefityearlymax` (
  `BenefitYearlyMaxNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `BenefitNum` bigint(20) NOT NULL,
  `BenefitDateTEntry` datetime NOT NULL,
  `IsSeparate` tinyint(4) NOT NULL,
  PRIMARY KEY (`BenefitYearlyMaxNum`),
  UNIQUE KEY `BenefitNum` (`BenefitNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
