-- Show Site in the title bar: ticked once for a practice that uses public health and has patients with a site
--
-- Fork migration step 2026122410 (package THREE-SETTINGS, docs/specs/settings-made-to-work.md, section 1; owner, 2026-12-24: "Yes, tick it for
-- them"). The main window's title showed the patient's site whatever the box Show Site said; now the box counts, and it is off by default, so
-- a practice that sees its sites would lose them without having changed anything. This sets the preference TitleBarShowSite to 1 where Public
-- Health is on (EasyHidePublicHealth off) and a patient who is not deleted (PatStatus 4) has a site with a description. Everywhere else, a new
-- database included, nothing changes. It happens once: a practice that takes the tick away later keeps it so, since the step does not run
-- where its level is recorded, and changes nothing there when it is run by hand. No table or column changes.

-- log: Ticked Show Site in the title bar, since this practice's title bar showed its patients' sites ({rows} rows)
UPDATE `preference` AS `box`
INNER JOIN `preference` AS `hide` ON `hide`.`PrefName`='EasyHidePublicHealth'
LEFT JOIN `preference` AS `applied` ON `applied`.`PrefName`='ForkMigrationsApplied' AND FIND_IN_SET('2026122410',`applied`.`ValueString`)>0
SET `box`.`ValueString`='1'
WHERE `box`.`PrefName`='TitleBarShowSite' AND `box`.`ValueString`<>'1' AND `hide`.`ValueString` NOT IN ('1','true') AND `applied`.`PrefNum` IS NULL
AND EXISTS (SELECT 1 FROM `patient` INNER JOIN `site` ON `site`.`SiteNum`=`patient`.`SiteNum`
WHERE `patient`.`PatStatus`<>4 AND `patient`.`SiteNum`<>0 AND `site`.`Description`<>'');
