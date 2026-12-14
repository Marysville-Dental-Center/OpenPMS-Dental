-- The OpenPMS API clearinghouse, and it made the practice's default for dental claims and eligibility
--
-- Fork migration step 2026121401 (a follow-up of package CH-API, docs/specs/clearinghouse-openpms-api.md, section 6; owner, 2026-12-14:
-- "just set it as defualt. no need to remind"). The update makes OpenPMS API the dental and eligibility clearinghouse. A database with no
-- clearinghouse of the OpenPMS API's connection (CommBridge 111) gets one: "OpenPMS API", the practice's own (ClinicNum 0), with the values
-- choosing the connection sets in Edit Clearinghouse (OpenPmsApiClearinghouse.ApplySetup): receiver ZZ / OPENPMSAPI (ISA07, ISA08, GS03),
-- ISA05 ZZ, ISA15 P, format x837D_5010_dental (5), the practice as the sender (no Sender TIN), ERAs downloaded and received (2) as Open
-- Dental's own rows have it; no login, password, folders or program, as the window keeps for the API. A database that has one already gets
-- no second row, and that row is left as it is. Then the practice's HQ row of that connection (the lowest number when there are several)
-- becomes the default clearinghouse for dental claims (ClearinghouseDefaultDent) and for eligibility (ClearinghouseDefaultEligibility), the
-- preferences Set Default writes. The medical default and each clinic's own defaults are left alone. Safe to run again: a second run adds
-- nothing and sets the same defaults. The runner runs it once per database, so a default the office changes later is not set back. No
-- schema change; the connection's rows are the office's own records of a kind Open Dental's column holds (fork-rows.md).

-- log: Added the OpenPMS API clearinghouse
INSERT INTO `clearinghouse` (`Description`,`ExportPath`,`Payors`,`Eformat`,`ISA05`,`SenderTIN`,`ISA07`,`ISA08`,`ISA15`,`Password`,`ResponsePath`,`CommBridge`,`ClientProgram`,`LastBatchNumber`,`ModemPort`,`LoginID`,`SenderName`,`SenderTelephone`,`GS03`,`ISA02`,`ISA04`,`ISA16`,`SeparatorData`,`SeparatorSegment`,`ClinicNum`,`HqClearinghouseNum`,`IsEraDownloadAllowed`,`IsClaimExportAllowed`,`IsAttachmentSendAllowed`,`LocationID`,`EnableXConnect`)
SELECT 'OpenPMS API','','',5,'ZZ','','ZZ','OPENPMSAPI','P','','',111,'',0,0,'','','','OPENPMSAPI','','','','','',0,0,2,0,0,'',0
FROM (SELECT 1 AS `One`) one
WHERE NOT EXISTS (SELECT 1 FROM `clearinghouse` WHERE `CommBridge`=111);
-- log: Linked the OpenPMS API clearinghouse to itself as the practice's row
UPDATE `clearinghouse` SET `HqClearinghouseNum`=`ClearinghouseNum` WHERE `CommBridge`=111 AND `ClinicNum`=0 AND `HqClearinghouseNum`=0;
-- log: Made the OpenPMS API clearinghouse the default for dental claims and eligibility ({rows} preferences)
UPDATE `preference` SET `ValueString`=(SELECT CAST(MIN(ch.`ClearinghouseNum`) AS CHAR) FROM `clearinghouse` ch WHERE ch.`CommBridge`=111 AND ch.`ClinicNum`=0)
WHERE `PrefName` IN ('ClearinghouseDefaultDent','ClearinghouseDefaultEligibility')
AND EXISTS (SELECT 1 FROM `clearinghouse` ch WHERE ch.`CommBridge`=111 AND ch.`ClinicNum`=0)
AND `ValueString`<>(SELECT CAST(MIN(ch.`ClearinghouseNum`) AS CHAR) FROM `clearinghouse` ch WHERE ch.`CommBridge`=111 AND ch.`ClinicNum`=0);
