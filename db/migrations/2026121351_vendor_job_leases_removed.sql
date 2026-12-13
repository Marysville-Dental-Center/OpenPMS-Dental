-- The vendor job host is removed: its lease rows in programproperty are deleted
--
-- Fork migration step 2026121351 (package CATCHUP-PROG, docs/specs/catch-up-program.md, section 5; owner, 2026-12-13: "Remove it
-- (Recommended)"). Releases up to 0.3.1 ran the vendor packages' periodic jobs on one workstation at a time, through a lease row per job in
-- programproperty (PropertyDesc "VendorJobLease.<job name>", ClinicNum 0: CareCreditPoll, CareCreditBatch, PaySimpleAchStatus,
-- EdgeExpressReconcile). The jobs moved to the OpenPMS API and the job host is gone, so nothing reads or writes these rows; they were the
-- program's own rows in Open Dental's table, which it no longer keeps there. Only those rows are deleted; an Open Dental database has none.
-- Safe to run again. No Open Dental table or column changes.

-- log: Deleted the removed vendor job host's lease rows ({rows} rows)
DELETE FROM `programproperty` WHERE `PropertyDesc` LIKE 'VendorJobLease.%';
