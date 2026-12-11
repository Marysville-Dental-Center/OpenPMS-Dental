-- Visits on procedure buttons: add the procbuttonitemvisit table, which keeps the visit of each procedure code on a procedure button
--
-- Fork migration step 2026121101 (package FB-3e, docs/specs/fb3-revisions.md section 6; owner, 2026-12-11: "looks good, build it"). Edit
-- Procedure Button gives each code of a button a visit; a click in the Chart gives each code the Treatment Plan priority of its visit, after
-- the patient's highest one. One row per button code with a visit (unique on ProcButtonItemNum), an annex of Open Dental's procbuttonitem,
-- which is not changed. The program writes it with the button's items. A new fork-only table, created empty. Safe to run again: CREATE
-- TABLE IF NOT EXISTS.

CREATE TABLE IF NOT EXISTS `procbuttonitemvisit` (
  `ProcButtonItemVisitNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `ProcButtonItemNum` bigint(20) NOT NULL DEFAULT 0,
  `Visit` int(11) NOT NULL DEFAULT 0,
  PRIMARY KEY (`ProcButtonItemVisitNum`),
  UNIQUE KEY `ProcButtonItemNum` (`ProcButtonItemNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
