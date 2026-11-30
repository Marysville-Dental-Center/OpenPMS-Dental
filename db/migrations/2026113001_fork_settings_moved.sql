-- Program settings: move the program's other settings out of Open Dental's preference table into forksetting
--
-- Fork migration step 2026113001 (package FORKSET-2, docs/specs/fork-settings-table.md, "FORKSET-2: the other settings"). Step 2026112911
-- created the program's settings table forksetting and moved the CRM's two settings; this step moves the other fifteen rows of the program's own
-- from Open Dental's preference table: the fourteen Fork* setting rows (each key is the old name without "Fork") and
-- BillingStatementInserterBarcode (the same key). Each value is copied as it is (the program applies the default and the bounds when it reads
-- it), with DateTEdit 0001-01-01 because when it was last changed is not known; a row already in forksetting wins. A preference row is deleted
-- only once its value is in forksetting, so a step cut off part-way loses nothing when it runs again. The rows are the program's own: Open
-- Dental never writes or reads them, so deleting them leaves preference with only the rows Open Dental knows (as step 2026110731 did for release
-- v0.0's rows). An Open Dental database has none of them: there the step finds nothing to change. No table is created here: step 2026112911
-- created forksetting and always runs first (level order). The migration bookkeeping rows (ForkSchemaLevel, ForkMigrationsApplied,
-- ForkMigrationInProgress, ForkProgramVersion, ForkAdoptedFrom, OdSchemaCompat) stay in preference for good.

-- log: Moved the setting ForkAuditTrailPatientSelected from preference to forksetting AuditTrailPatientSelected
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'AuditTrailPatientSelected',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkAuditTrailPatientSelected' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='AuditTrailPatientSelected')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkDxcPartnerClient from preference to forksetting DxcPartnerClient
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'DxcPartnerClient',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkDxcPartnerClient' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='DxcPartnerClient')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkDxcPartnerServiceID from preference to forksetting DxcPartnerServiceID
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'DxcPartnerServiceID',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkDxcPartnerServiceID' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='DxcPartnerServiceID')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkEhrValueSetRelease from preference to forksetting EhrValueSetRelease
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'EhrValueSetRelease',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkEhrValueSetRelease' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='EhrValueSetRelease')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkInventoryTrackingEnabled from preference to forksetting InventoryTrackingEnabled
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'InventoryTrackingEnabled',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkInventoryTrackingEnabled' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='InventoryTrackingEnabled')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkInventoryExpiryAlertDays from preference to forksetting InventoryExpiryAlertDays
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'InventoryExpiryAlertDays',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkInventoryExpiryAlertDays' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='InventoryExpiryAlertDays')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkRecallSwitchProphyPerio from preference to forksetting RecallSwitchProphyPerio
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'RecallSwitchProphyPerio',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkRecallSwitchProphyPerio' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='RecallSwitchProphyPerio')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkReplicationSignalLookbackMs from preference to forksetting ReplicationSignalLookbackMs
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'ReplicationSignalLookbackMs',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkReplicationSignalLookbackMs' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='ReplicationSignalLookbackMs')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkReportsIncompleteProcsAllNoNotes from preference to forksetting ReportsIncompleteProcsAllNoNotes
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'ReportsIncompleteProcsAllNoNotes',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkReportsIncompleteProcsAllNoNotes' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='ReportsIncompleteProcsAllNoNotes')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkStatementSendSetupSaved from preference to forksetting StatementSendSetupSaved
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'StatementSendSetupSaved',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkStatementSendSetupSaved' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='StatementSendSetupSaved')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkTimeSyncMode from preference to forksetting TimeSyncMode
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'TimeSyncMode',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkTimeSyncMode' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='TimeSyncMode')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkToothChartShowCompletedExtractions from preference to forksetting ToothChartShowCompletedExtractions
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'ToothChartShowCompletedExtractions',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkToothChartShowCompletedExtractions' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='ToothChartShowCompletedExtractions')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkWikiReadOnlyExportPath from preference to forksetting WikiReadOnlyExportPath
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'WikiReadOnlyExportPath',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkWikiReadOnlyExportPath' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='WikiReadOnlyExportPath')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting ForkWikiReadOnlyAutoExport from preference to forksetting WikiReadOnlyAutoExport
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'WikiReadOnlyAutoExport',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkWikiReadOnlyAutoExport' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='WikiReadOnlyAutoExport')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the setting BillingStatementInserterBarcode from preference to forksetting BillingStatementInserterBarcode
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'BillingStatementInserterBarcode',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='BillingStatementInserterBarcode' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='BillingStatementInserterBarcode')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Deleted the preference row ForkAuditTrailPatientSelected, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkAuditTrailPatientSelected' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='AuditTrailPatientSelected');

-- log: Deleted the preference row ForkDxcPartnerClient, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkDxcPartnerClient' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='DxcPartnerClient');

-- log: Deleted the preference row ForkDxcPartnerServiceID, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkDxcPartnerServiceID' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='DxcPartnerServiceID');

-- log: Deleted the preference row ForkEhrValueSetRelease, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkEhrValueSetRelease' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='EhrValueSetRelease');

-- log: Deleted the preference row ForkInventoryTrackingEnabled, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkInventoryTrackingEnabled' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='InventoryTrackingEnabled');

-- log: Deleted the preference row ForkInventoryExpiryAlertDays, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkInventoryExpiryAlertDays' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='InventoryExpiryAlertDays');

-- log: Deleted the preference row ForkRecallSwitchProphyPerio, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkRecallSwitchProphyPerio' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='RecallSwitchProphyPerio');

-- log: Deleted the preference row ForkReplicationSignalLookbackMs, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkReplicationSignalLookbackMs' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='ReplicationSignalLookbackMs');

-- log: Deleted the preference row ForkReportsIncompleteProcsAllNoNotes, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkReportsIncompleteProcsAllNoNotes' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='ReportsIncompleteProcsAllNoNotes');

-- log: Deleted the preference row ForkStatementSendSetupSaved, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkStatementSendSetupSaved' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='StatementSendSetupSaved');

-- log: Deleted the preference row ForkTimeSyncMode, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkTimeSyncMode' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='TimeSyncMode');

-- log: Deleted the preference row ForkToothChartShowCompletedExtractions, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkToothChartShowCompletedExtractions' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='ToothChartShowCompletedExtractions');

-- log: Deleted the preference row ForkWikiReadOnlyExportPath, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkWikiReadOnlyExportPath' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='WikiReadOnlyExportPath');

-- log: Deleted the preference row ForkWikiReadOnlyAutoExport, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkWikiReadOnlyAutoExport' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='WikiReadOnlyAutoExport');

-- log: Deleted the preference row BillingStatementInserterBarcode, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='BillingStatementInserterBarcode' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='BillingStatementInserterBarcode');
