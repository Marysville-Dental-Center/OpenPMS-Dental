-- Auto notes on arrival: add the autonoteproccode table, which keeps the procedure codes each auto note goes with
--
-- Fork migration step 2026122101 (package AUTONOTE-ARRIVE, docs/specs/autonote-on-arrival.md; owner, 2026-12-21: "Yes, build it"). Auto
-- Note Edit gives an auto note a list of procedure codes and ranges; when a patient is marked arrived, the visit's group note gets the auto
-- notes whose lists take the appointment's procedures, each once. One row per auto note with codes (unique on AutoNoteNum), an annex of Open
-- Dental's autonote, which is not changed. The program writes it. A new fork-only table, created empty. Safe to run again: CREATE TABLE IF
-- NOT EXISTS.

CREATE TABLE IF NOT EXISTS `autonoteproccode` (
  `AutoNoteProcCodeNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `AutoNoteNum` bigint(20) NOT NULL DEFAULT 0,
  `ProcCodes` text NOT NULL,
  PRIMARY KEY (`AutoNoteProcCodeNum`),
  UNIQUE KEY `AutoNoteNum` (`AutoNoteNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
