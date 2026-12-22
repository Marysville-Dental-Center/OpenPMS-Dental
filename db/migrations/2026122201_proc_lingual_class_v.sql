-- Lingual Class V: add the proclingualclassv table, which marks the procedures whose lingual surface is a Class V
--
-- Fork migration step 2026122201 (package LINGUAL-V, docs/specs/lingual-class-v.md; owner, 2026-12-22: "Build it"). Enter Treatment and Edit
-- Procedure get an L5 button, the lingual Class V; the procedure keeps L in procedurelog.Surf, which Open Dental and the claims read as the
-- lingual surface, and gets a row here, which the program reads to show L5 and to paint the band at the lingual gum line. One row per marked
-- procedure (the primary key is ProcNum), an annex of Open Dental's procedurelog, which is not changed. The program writes it. A new fork-only
-- table, created empty. Safe to run again: CREATE TABLE IF NOT EXISTS.

CREATE TABLE IF NOT EXISTS `proclingualclassv` (
  `ProcNum` bigint(20) NOT NULL,
  PRIMARY KEY (`ProcNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
