-- Three settings of a clinic that were stored without a clinic are removed
--
-- Fork migration step 2026122510 (docs/port-notes/BUGS-ACCESS.md; owner, 2026-12-25: "Yes remove"). When a clinic was added, Edit Clinic stored
-- three settings of its own with ClinicNum 0, for the clinic had no number yet: PracticeDefaultBillType (Default Billing Type), InsDefaultAssignBen
-- (Always Assign Benefits to the Patient) and InsAutoReceiveNoAssign (Auto receive claims with no assignment of benefits). The new clinic did not get
-- them, and claims and patients without a clinic followed them. Nothing else ever writes these three without a clinic: the practice's own are in
-- the table preference. So the rows go. Those of a clinic stay, and so does every other setting without a clinic.
--
-- What is removed, name and value, is first written into the Audit Trail (PermType 8, Setup), once for each row (FKey is its ClinicPrefNum), so that
-- somebody can see later why claims without a clinic changed. Cut off between the two statements and run again, there is no second entry and
-- nothing is lost; run once more, the step changes nothing. No table or column changes.

-- log: Wrote into the Audit Trail which settings of clinics were stored without a clinic ({rows} rows)
INSERT INTO `securitylog` (`PermType`,`UserNum`,`LogDateTime`,`LogText`,`PatNum`,`CompName`,`FKey`,`LogSource`,`DefNum`,`DefNumError`)
SELECT 8,0,IFNULL(CONVERT_TZ(UTC_TIMESTAMP(),'+00:00',@@GLOBAL.time_zone),NOW()),`Removed`.`LogText`,0,'',`Removed`.`ClinicPrefNum`,0,0,0 FROM (
SELECT `clinicpref`.`ClinicPrefNum`,CONCAT('Update: removed the setting ',`clinicpref`.`PrefName`,'=',`clinicpref`.`ValueString`,', which was stored without a clinic by mistake. ',
CASE `clinicpref`.`PrefName` WHEN 'PracticeDefaultBillType' THEN 'New patients without a clinic get the practice''s default billing type.'
WHEN 'InsDefaultAssignBen' THEN 'Claims without a clinic follow the assignment of benefits of their insurance plan.'
ELSE 'Claims without a clinic follow the practice''s setting in Preferences.' END) AS `LogText`
FROM `clinicpref` WHERE `clinicpref`.`ClinicNum`=0 AND `clinicpref`.`PrefName` IN ('PracticeDefaultBillType','InsDefaultAssignBen','InsAutoReceiveNoAssign')
LIMIT 18446744073709551615) `Removed`
WHERE NOT EXISTS (SELECT 1 FROM `securitylog` WHERE `securitylog`.`PermType`=8 AND `securitylog`.`FKey`=`Removed`.`ClinicPrefNum` AND `securitylog`.`LogText`=`Removed`.`LogText`);

-- log: Removed the settings of clinics that were stored without a clinic ({rows} rows)
DELETE FROM `clinicpref` WHERE `ClinicNum`=0 AND `PrefName` IN ('PracticeDefaultBillType','InsDefaultAssignBen','InsAutoReceiveNoAssign');
