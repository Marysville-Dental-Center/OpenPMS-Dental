-- Skipped periods of a payment plan: add the payplanperiodskipped table, which keeps a charge that staff deleted from being made again
--
-- Fork migration step 2026122401 (package BUGS-LEDGER-75, docs/specs/api-ledger.md, section 9, number 75; owner, 2026-12-24: "Stays
-- deleted"). A dynamic payment plan makes its charge for a period when the plan has none on the period's date, so a charge that staff
-- deleted, or moved to another date, on its own day was made again. One row per period (unique on the plan and the date): a period with
-- a row counts as one that has its charge. Whoever deletes or moves a charge writes it, the program or the OpenPMS API; deleting the plan
-- deletes its rows. A new fork-only table, created empty; Open Dental's payplan and payplancharge are not changed. Safe to run again:
-- CREATE TABLE IF NOT EXISTS.

CREATE TABLE IF NOT EXISTS `payplanperiodskipped` (
  `PayPlanPeriodSkippedNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `PayPlanNum` bigint(20) NOT NULL DEFAULT 0,
  `PeriodDate` date NOT NULL DEFAULT '0001-01-01',
  `SecUserNumEntry` bigint(20) NOT NULL DEFAULT 0,
  `SecDateTEntry` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`PayPlanPeriodSkippedNum`),
  UNIQUE KEY `PayPlanNumPeriodDate` (`PayPlanNum`,`PeriodDate`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
