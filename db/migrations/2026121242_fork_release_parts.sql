-- Release channel: add the forkreleasepart table and copy the published release into it
--
-- Fork migration step 2026121242 (package FORK-ROWS, docs/specs/fork-rows.md, section 4; owner, 2026-12-12). The program keeps its published
-- release (the program part and the runtime part, each a manifest and the segments of its archive) in a table of its own instead of rows of its
-- own in Open Dental's documentmisc table (DocMiscType 100 to 103). This step creates the table (CREATE TABLE IF NOT EXISTS followed by the
-- declaration of ForkReleaseTables, OpenPmsDentalBusiness/Misc/ForkMigrations/ForkReleaseTables.cs, character for character; a test holds the two
-- together), then copies the published release in the order the program publishes it (runtime segments, runtime manifest, program segments,
-- program manifest), so the release stays published without a gap: DocMiscType 103 becomes PartType 3, 102 becomes 2, 101 becomes 1 and 100
-- becomes 0. IGNORE with the table's unique key on PartType and FileName makes a second run copy nothing and keeps the newest row of a name,
-- as the readers did (ORDER BY DocMiscNum DESC). The step deletes nothing: releases before FORK-ROWS look for their update in documentmisc, so
-- the program keeps publishing there too for one release, and FORK-ROWS-2 deletes those rows. An Open Dental database has no such row: there
-- only the table is created.

CREATE TABLE IF NOT EXISTS `forkreleasepart` (
  `ForkReleasePartNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `PartType` tinyint(4) NOT NULL,
  `FileName` varchar(255) NOT NULL,
  `DateCreated` date NOT NULL DEFAULT '0001-01-01',
  `RawBase64` longtext NOT NULL,
  PRIMARY KEY (`ForkReleasePartNum`),
  UNIQUE KEY `PartTypeFileName` (`PartType`,`FileName`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;

-- log: Copied {rows} segment(s) of the published runtime part from documentmisc to forkreleasepart
INSERT IGNORE INTO forkreleasepart (PartType,FileName,DateCreated,RawBase64)
  SELECT 3,FileName,DateCreated,RawBase64 FROM documentmisc WHERE DocMiscType=103 ORDER BY DocMiscNum DESC;

-- log: Copied {rows} manifest(s) of the published runtime part from documentmisc to forkreleasepart
INSERT IGNORE INTO forkreleasepart (PartType,FileName,DateCreated,RawBase64)
  SELECT 2,FileName,DateCreated,RawBase64 FROM documentmisc WHERE DocMiscType=102 ORDER BY DocMiscNum DESC;

-- log: Copied {rows} segment(s) of the published program part from documentmisc to forkreleasepart
INSERT IGNORE INTO forkreleasepart (PartType,FileName,DateCreated,RawBase64)
  SELECT 1,FileName,DateCreated,RawBase64 FROM documentmisc WHERE DocMiscType=101 ORDER BY DocMiscNum DESC;

-- log: Copied {rows} manifest(s) of the published program part from documentmisc to forkreleasepart
INSERT IGNORE INTO forkreleasepart (PartType,FileName,DateCreated,RawBase64)
  SELECT 0,FileName,DateCreated,RawBase64 FROM documentmisc WHERE DocMiscType=100 ORDER BY DocMiscNum DESC;
