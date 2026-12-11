-- Declined treatment plans: add the treatplandecline table, which records each saved plan the patient declined by signing another
--
-- Fork migration step 2026121001 (package TP-DECLINE, docs/specs/declined-treatment-plans.md; owner, 2026-12-10: "I still want a record of
-- rejected options"). The provider saves several plans as options for one diagnosis; the patient signs one in the portal or on the tablet,
-- and the OpenPMS API records each option not picked here: one row per declined saved plan (unique on TreatPlanNum), with the plan signed
-- instead and when. The API is the only writer; the program reads it to label declined plans in the Treatment Plan module. A new fork-only
-- table, created empty; Open Dental's treatplan is not changed. Safe to run again: CREATE TABLE IF NOT EXISTS.

CREATE TABLE IF NOT EXISTS `treatplandecline` (
  `TreatPlanDeclineNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `TreatPlanNum` bigint(20) NOT NULL DEFAULT 0,
  `TreatPlanNumChosen` bigint(20) NOT NULL DEFAULT 0,
  `DateTDeclined` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`TreatPlanDeclineNum`),
  UNIQUE KEY `TreatPlanNum` (`TreatPlanNum`),
  KEY `TreatPlanNumChosen` (`TreatPlanNumChosen`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
