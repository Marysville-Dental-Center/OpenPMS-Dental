-- Tasks: the one-time routine of Open Dental 5.5 is marked done, so nobody is asked to run it
--
-- Fork migration step 2026122210 (package BUGS-TASKS, docs/specs/api-tasks-commlog.md, section 9, bug 32). Open Dental 5.5 added the table
-- taskancestor and a routine that filled it once for the tasks there were; every task saved since writes its own rows. The seed of a new
-- database kept the routine's preference off, so the first computer that opened Tasks asked to run it. The program no longer asks; computers on
-- an earlier release and Open Dental read the preference. Safe to run again. No Open Dental table or column changes.

-- log: Marked the one-time task routine of Open Dental 5.5 as done ({rows} rows)
UPDATE `preference` SET `ValueString`='1' WHERE `PrefName`='TaskAncestorsAllSetInVersion55' AND `ValueString`<>'1';
