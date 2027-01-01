-- Tasks: the one-time routine of Open Dental 5.5 is marked done, so nobody is asked to run it
--
-- Fork migration step 2026122210 (docs/specs/api-tasks-commlog.md). The preference TaskAncestorsAllSetInVersion55 is set to 1. Every task
-- that is saved writes its own rows of the table taskancestor, so no routine has to be run for them, and no computer asks for one. The
-- program does not read the preference; Open Dental does. Only a row with another value is changed.
-- Safe to run again. No Open Dental table or column changes.

-- log: Marked the one-time task routine of Open Dental 5.5 as done ({rows} rows)
UPDATE `preference` SET `ValueString`='1' WHERE `PrefName`='TaskAncestorsAllSetInVersion55' AND `ValueString`<>'1';
