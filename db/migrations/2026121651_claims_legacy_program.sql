-- The claims area's owner: the setting Legacy Open Dental claims, off, written explicitly
--
-- Fork migration step 2026121651 (package CLAIMS-MOVE, docs/specs/claims-move-program.md, section 2; owner, 2026-12-16: "Can we keep these
-- in the program, call it legacy Open Dental? Have a setting to switch it on or off."). The program's setting ClaimsLegacyProgram in its own
-- settings table forksetting says which component owns the claims area of this database: 0 (off), the OpenPMS API once it serves the area; 1
-- (on), the program with its own claim connections. The OpenPMS API reads a missing row as "the program owns the area", since it cannot tell
-- an older program from one whose default is off, so the default is written here as a row: missing never means off. Inserted only when the
-- key has no row, so a value set since (in Setup, or by the API's setClaimsOwner) is kept. ClaimCreationTime gets no row: missing is its
-- default, 19:00:00. Safe to run again: INSERT ... WHERE NOT EXISTS. No Open Dental table changes.

-- log: Wrote the claims area's owner setting ClaimsLegacyProgram, off ({rows} row)
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'ClaimsLegacyProgram','0','0001-01-01 00:00:00' FROM DUAL
  WHERE NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='ClaimsLegacyProgram');
