-- Permissions: add the forkgrouppermission table and move the program's own permission grants (PermType 10000 and up) into it, out of Open Dental's grouppermission table
--
-- Fork migration step 2026121241 (package FORK-ROWS, docs/specs/fork-rows.md, section 2; owner, 2026-12-12: "Do the program's own permission
-- numbers and release rows still in Open Dental's tables"). The program keeps the grants of its own permissions (EnumPermType 10000 and up, the
-- program's range by FORK-ENUMS) in a table of its own instead of rows of its own in Open Dental's grouppermission table. This step creates the
-- table (CREATE TABLE IF NOT EXISTS followed by the declaration of ForkPermissionTables, OpenPmsDentalBusiness/Misc/ForkMigrations/
-- ForkPermissionTables.cs, character for character; a test holds the two together, and the schema verifier compares the table with that
-- declaration), then copies every such grant with its dates and FKey, and deletes a grouppermission row only once an equal row is in the new
-- table. Two equal rows stay two: the copy's subquery reads the new table as it was before the statement. A step cut off after the copy copies
-- nothing the second time, so nothing is lost and nothing doubles. The rows are the program's own (Open Dental never writes or reads them), so
-- deleting them leaves grouppermission with only the rows Open Dental knows, as FORKSET did with preference rows. On an Open Dental database
-- adopted later the earlier grant steps have just written their rows into grouppermission, and this step moves them like any others.

CREATE TABLE IF NOT EXISTS `forkgrouppermission` (
  `ForkGroupPermNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `NewerDate` date NOT NULL DEFAULT '0001-01-01',
  `NewerDays` int(11) NOT NULL,
  `UserGroupNum` bigint(20) NOT NULL,
  `PermType` smallint(6) NOT NULL,
  `FKey` bigint(20) NOT NULL,
  PRIMARY KEY (`ForkGroupPermNum`),
  KEY `FKey` (`FKey`),
  KEY `UserGroupNum` (`UserGroupNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;

-- log: Moved {rows} grant(s) of the program's own permissions from grouppermission to forkgrouppermission
INSERT INTO forkgrouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey)
  SELECT gp.NewerDate,gp.NewerDays,gp.UserGroupNum,gp.PermType,gp.FKey FROM grouppermission gp
  WHERE gp.PermType>=10000 AND NOT EXISTS (SELECT 1 FROM forkgrouppermission f WHERE f.UserGroupNum=gp.UserGroupNum
    AND f.PermType=gp.PermType AND f.FKey=gp.FKey AND f.NewerDate=gp.NewerDate AND f.NewerDays=gp.NewerDays)
  ORDER BY gp.GroupPermNum;

-- log: Deleted {rows} grant(s) of the program's own permissions from grouppermission, now in forkgrouppermission
DELETE FROM grouppermission WHERE PermType>=10000 AND EXISTS (SELECT 1 FROM forkgrouppermission f
  WHERE f.UserGroupNum=grouppermission.UserGroupNum AND f.PermType=grouppermission.PermType AND f.FKey=grouppermission.FKey
  AND f.NewerDate=grouppermission.NewerDate AND f.NewerDays=grouppermission.NewerDays);
