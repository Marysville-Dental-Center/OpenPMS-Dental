// FORKSET-2 (docs/specs/fork-settings-table.md, "FORKSET-2: the other settings"): the cache of the program's settings on the scratch database
// (ForksetDb): it belongs to the preferences' group (filled and refreshed with InvalidType.Prefs), a save puts the value into the saver's cache,
// writes one readable security-log entry and one preference signal, another workstation reads the value after the signal, a database without the
// table reads as empty, and each of the fifteen settings reads its default without a row, reads a stored value and saves through its owner.
// Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;

namespace FORKSETTests {
	[TestClass]
	public class ForkSettingCacheDbTests {
		[TestInitialize]
		public void Init() {
			ForksetDb.Begin();
		}

		///<summary>A key of its own for each test (the tests share one database).</summary>
		private static string NewKey(string word) {
			return "Test"+Guid.NewGuid().ToString("N").Substring(0,8)+word;
		}

		private static long CountPrefsSignals() {
			return long.Parse(ForksetDb.Scalar("SELECT COUNT(*) FROM signalod WHERE IType="+(int)InvalidType.Prefs));
		}

		///<summary>Deletes the owner's rows straight from the table and reloads the caches as the preference signal does.</summary>
		private static void DeleteRows(params string[] arrayKeys) {
			ForksetDb.Execute("DELETE FROM forksetting WHERE SettingKey IN ("+string.Join(",",arrayKeys.Select(x => "'"+x+"'"))+")");
			Cache.Refresh(InvalidType.Prefs);
		}

		///<summary>Writes a row straight to the table, as another workstation's save would, and reloads the caches as the signal does.</summary>
		private static void WriteRow(string key,string value) {
			ForksetDb.Execute("INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit) VALUES ('"+key+"','"+value.Replace("\\","\\\\").Replace("'","''")
				+"',NOW()) ON DUPLICATE KEY UPDATE SettingValue=VALUES(SettingValue)");
			Cache.Refresh(InvalidType.Prefs);
		}

		#region The cache
		[TestMethod]
		public void Cache_IsFilledWithThePreferencesGroup_AndFindsAKeyWithoutCase() {
			string key=NewKey("Cache");
			ForksetDb.Execute("INSERT INTO forksetting (SettingKey,SettingValue) VALUES ('"+key+"','stored')");
			Assert.IsNull(ForkSettings.GetCachedOrDefault(key,null),"Not in the cache until the preferences' group is refreshed.");
			Cache.Refresh(InvalidType.Prefs);
			Assert.AreEqual("stored",ForkSettings.GetCachedOrDefault(key,null));
			Assert.AreEqual("stored",ForkSettings.GetCachedOrDefault(key.ToUpperInvariant(),null),"The column compares keys without case.");
			Assert.AreEqual("dflt",ForkSettings.GetCachedOrDefault(NewKey("Missing"),"dflt"));
			ForksetDb.Execute("UPDATE forksetting SET SettingValue='changed' WHERE SettingKey='"+key+"'");
			Prefs.RefreshCache();//A direct preference refresh (as after connecting to another database) makes the settings read the database again.
			Assert.AreEqual("changed",ForkSettings.GetCachedOrDefault(key,null));
			ForkSettings.ClearCache();
			Assert.AreEqual("changed",ForkSettings.GetCachedOrDefault(key,null),"An empty cache fills itself at its first read.");
		}

		[TestMethod]
		public void Save_UpdatesTheSaversCache_WritesOnePrefsSignal_AndAnotherWorkstationReadsItAfterTheSignal() {
			string key=NewKey("Signal");
			Cache.Refresh(InvalidType.Prefs);
			long countSignals=CountPrefsSignals();
			ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=key,SettingValue="a" } },EnumPermType.Setup,"Forkset2 test");
			Assert.AreEqual("a",ForkSettings.GetCachedOrDefault(key,null),"The saver's cache follows at once.");
			Assert.AreEqual(countSignals+1,CountPrefsSignals(),"One preference signal.");
			ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=key,SettingValue="a" } },EnumPermType.Setup,"Forkset2 test");
			Assert.AreEqual(countSignals+1,CountPrefsSignals(),"An unchanged save signals nothing.");
			//Another workstation: its cache holds the old value until it processes the signal.
			ForksetDb.Execute("UPDATE forksetting SET SettingValue='b' WHERE SettingKey='"+key+"'");
			Assert.AreEqual("a",ForkSettings.GetCachedOrDefault(key,null));
			Cache.Refresh(InvalidType.Prefs);
			Assert.AreEqual("b",ForkSettings.GetCachedOrDefault(key,null));
			//Without a log prefix only listed keys may be saved: another key's entry would say nothing about what it is.
			Assert.ThrowsExactly<ApplicationException>(() => ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=key,SettingValue="c" } },
				EnumPermType.Setup,""));
			Assert.AreEqual("b",ForksetDb.Scalar("SELECT SettingValue FROM forksetting WHERE SettingKey='"+key+"'"));
		}

		[TestMethod]
		public void Cache_ADatabaseWithoutTheTable_ReadsAsEmpty_AndOtherErrorsAreThrown() {
			WriteRow(ToothChartExtractionGraphic.KEY_NAME,"0");
			Assert.IsFalse(ToothChartExtractionGraphic.IsOn());
			ForksetDb.Execute("RENAME TABLE forksetting TO forksetting_keep");
			try {
				Cache.Refresh(InvalidType.Prefs);//As startup and the adoption tools fill the preferences before the migration.
				Assert.IsFalse(ForkSettings.DictIsNull(),"Filled, empty.");
				Assert.AreEqual("dflt",ForkSettings.GetCachedOrDefault(ToothChartExtractionGraphic.KEY_NAME,"dflt"));
				Assert.IsTrue(ToothChartExtractionGraphic.IsOn(),"Every owner reads its default.");
			}
			finally {
				ForksetDb.Execute("RENAME TABLE forksetting_keep TO forksetting");
				DeleteRows(ToothChartExtractionGraphic.KEY_NAME);
			}
			Assert.IsTrue(ForkSettings.IsNoSuchTable(new ApplicationException("wrapped",
				CreateMySqlException("SELECT * FROM forksetting_missing"))),"Found inside another exception.");
			Assert.IsFalse(ForkSettings.IsNoSuchTable(new ApplicationException("Not a database error.")));
		}

		///<summary>The MySqlException the server gives for a missing table.</summary>
		private static MySqlException CreateMySqlException(string command) {
			try {
				DataCore.GetTable(command);
			}
			catch(Exception ex) {
				for(Exception exCur=ex;exCur!=null;exCur=exCur.InnerException) {
					if(exCur is MySqlException mySqlException) {
						Assert.AreEqual(1146,mySqlException.Number);
						return mySqlException;
					}
				}
				Assert.Fail("Not a MySqlException: "+ex.GetType().Name);
			}
			Assert.Fail("The query did not fail.");
			return null;
		}
		#endregion The cache

		#region Each setting: the default, a stored value, a save
		[TestMethod]
		public void Settings_EachReadsItsDefault_ThenAStoredValue() {
			DeleteRows(ForkSettingKeys.ListKeys.Select(x => x.Key).ToArray());
			try {
				Assert.IsFalse(PatientSelectedAudit.IsEnabled());
				Assert.IsFalse(DxcPartnerIdentity.GetCur().IsConfigured);
				Assert.IsNull(EhrValueSetImport.GetRelease());
				Assert.IsFalse(InventoryTracking.IsEnabled());
				Assert.AreEqual(30,InventoryTracking.GetExpiryAlertDays());
				Assert.IsFalse(RecallProphyPerioSwitch.IsOn());
				Assert.AreEqual(0,ReplicationDelay.GetSignalLookbackMs());
				Assert.IsFalse(RpProcNote.GetAllNoNotesDefault());
				Assert.IsFalse(StatementAutoSend.IsSetupSavedHere());
				Assert.AreEqual(EnumTimeSyncMode.Off,TimeSyncCheck.GetMode());
				Assert.IsTrue(ToothChartExtractionGraphic.IsOn(),"On by default.");
				Assert.AreEqual("",WikiStaticExport.GetExportPath());
				Assert.IsTrue(WikiStaticExport.GetAutoExport(),"On by default.");
				Assert.IsFalse(StatementInserterBarcode.IsEnabled());
				//Stored values, as another workstation saved them.
				WriteRow(PatientSelectedAudit.KEY_NAME,"1");
				WriteRow(DxcPartnerIdentity.KEY_CLIENT,"Synthetic Partner");
				WriteRow(DxcPartnerIdentity.KEY_SERVICE_ID,"SYNTHETIC-0001");
				WriteRow(EhrValueSetImport.KEY_RELEASE,"{\"Label\":\"Synthetic release\"}");
				WriteRow(InventoryTracking.KEY_ENABLED,"1");
				WriteRow(InventoryTracking.KEY_EXPIRY_ALERT_DAYS,"45");
				WriteRow(RecallProphyPerioSwitch.KEY_NAME,"1");
				WriteRow(ReplicationDelay.KEY_SIGNAL_LOOKBACK_MS,"3000");
				WriteRow(RpProcNote.KEY_ALL_NO_NOTES,"1");
				WriteRow(StatementAutoSend.KEY_SETUP_SAVED,"1");
				WriteRow(TimeSyncCheck.KEY_NAME,"1");
				WriteRow(ToothChartExtractionGraphic.KEY_NAME,"0");
				WriteRow(WikiStaticExport.KEY_EXPORT_PATH,@"C:\Synthetic\WikiReadOnly");
				WriteRow(WikiStaticExport.KEY_AUTO_EXPORT,"0");
				WriteRow(StatementInserterBarcode.KEY_NAME,"1");
				Assert.IsTrue(PatientSelectedAudit.IsEnabled());
				Assert.AreEqual("Synthetic Partner",DxcPartnerIdentity.GetCur().Client);
				Assert.AreEqual("SYNTHETIC-0001",DxcPartnerIdentity.GetCur().ServiceID);
				Assert.AreEqual("Synthetic release",EhrValueSetImport.GetRelease().Label);
				Assert.IsTrue(InventoryTracking.IsEnabled());
				Assert.AreEqual(45,InventoryTracking.GetExpiryAlertDays());
				Assert.IsTrue(RecallProphyPerioSwitch.IsOn());
				Assert.AreEqual(3000,ReplicationDelay.GetSignalLookbackMs());
				Assert.IsTrue(RpProcNote.GetAllNoNotesDefault());
				Assert.IsTrue(StatementAutoSend.IsSetupSavedHere());
				Assert.AreEqual(EnumTimeSyncMode.Warn,TimeSyncCheck.GetMode());
				Assert.IsFalse(ToothChartExtractionGraphic.IsOn());
				Assert.AreEqual(@"C:\Synthetic\WikiReadOnly",WikiStaticExport.GetExportPath());
				Assert.IsFalse(WikiStaticExport.GetAutoExport());
				Assert.IsTrue(StatementInserterBarcode.IsEnabled());
			}
			finally {
				DeleteRows(ForkSettingKeys.ListKeys.Select(x => x.Key).ToArray());
			}
		}

		[TestMethod]
		public void Settings_EachSavesThroughForkSettings_WithItsPermission_AndOneReadableLogEntry() {
			DeleteRows(ForkSettingKeys.ListKeys.Select(x => x.Key).ToArray());
			ForksetDb.LogInWith(EnumPermType.Setup,EnumPermType.SecurityAdmin,EnumPermType.Billing);
			try {
				Assert.IsTrue(PatientSelectedAudit.SetEnabled(true));
				Assert.IsTrue(DxcPartnerIdentity.Save("Synthetic Partner","SYNTHETIC-0001"));
				Assert.AreEqual(0,InventoryTracking.SaveSettings(false,45),"Off: nothing granted.");
				Assert.IsTrue(RecallProphyPerioSwitch.Save(true));
				Assert.IsTrue(ReplicationDelay.SaveSettings(0,3000));
				Assert.IsTrue(RpProcNote.SetAllNoNotesDefault(true));
				Assert.IsTrue(StatementAutoSend.SetSetupSavedHere());
				Assert.IsTrue(TimeSyncCheck.SaveMode(EnumTimeSyncMode.Warn));
				Assert.IsTrue(ToothChartExtractionGraphic.Save(false));
				Assert.IsTrue(WikiStaticExport.SaveSettings(@"C:\Synthetic\WikiReadOnly",isAutoExport:false));
				Assert.IsTrue(StatementInserterBarcode.SetEnabled(true));
				//Each in forksetting, none in preference.
				foreach(ForkSettingKey forkSettingKey in ForkSettingKeys.ListKeys.Where(x => x.Key!=EhrValueSetImport.KEY_RELEASE)) {
					Assert.IsNotNull(ForksetDb.Scalar("SELECT SettingValue FROM forksetting WHERE SettingKey='"+forkSettingKey.Key+"'"),forkSettingKey.Key);
					Assert.AreEqual("0",ForksetDb.Scalar("SELECT COUNT(*) FROM preference WHERE PrefName='"+forkSettingKey.PrefNameBefore+"'"),
						forkSettingKey.PrefNameBefore);
				}
				//Readable log entries under each setting's permission, the DentalXChange identity without its values.
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.SecurityAdmin,"Patient selected audit: Off to On").Count);
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Setup,"DentalXChange partner client: changed; DentalXChange partner service ID: changed").Count);
				Assert.AreEqual("0",ForksetDb.Scalar("SELECT COUNT(*) FROM securitylog WHERE LogText LIKE '%SYNTHETIC-0001%' OR LogText LIKE '%Synthetic Partner%'"),
					"The identity is never in the audit trail.");
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Setup,"Inventory expiry alert: 30 days to 45 days; Inventory tracking: Off").Count,
					"A row written with the value a missing row reads as shows the value once.");
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Setup,"Automatically switch between Prophy and Perio recall: Off to On").Count);
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Setup,"Write delay for signals: 0 ms to 3000 ms").Count);
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Setup,"Incomplete Procedures report, include all procedures with no notes: Off to On").Count);
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Setup,"Statement Send Setup saved in this program: No to Yes").Count);
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Setup,"Check the database server's clock every 4 hours (time check): Off to Warn").Count);
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Setup,"Show completed extractions with an X on the tooth chart: On to Off").Count);
				CollectionAssert.AreEqual(new List<string> { "Wiki read-only copy folder: (none: no read-only copy) to C:\\Synthetic\\WikiReadOnly; "
					+"Wiki read-only copy, update after each save: On to Off" },ForksetDb.GetLogTexts(EnumPermType.Setup,"Wiki read-only copy folder:"));
				Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Billing,"Print inserter barcode on statements: Off to On").Count);
			}
			finally {
				ForksetDb.LogInWith(EnumPermType.Setup);
				DeleteRows(ForkSettingKeys.ListKeys.Select(x => x.Key).ToArray());
			}
		}

		[TestMethod]
		public void Settings_WithoutThePermission_AreRefused_AndNothingIsWritten() {
			DeleteRows(ForkSettingKeys.ListKeys.Select(x => x.Key).ToArray());
			ForksetDb.LogInWith(EnumPermType.Setup);
			try {
				Assert.ThrowsExactly<ApplicationException>(() => PatientSelectedAudit.SetEnabled(true),"Global Security Settings needs Security Admin.");
				Assert.ThrowsExactly<ApplicationException>(() => StatementInserterBarcode.SetEnabled(true),"Billing Defaults needs Billing.");
				ForksetDb.LogInWith(EnumPermType.SecurityAdmin);
				Assert.ThrowsExactly<ApplicationException>(() => RecallProphyPerioSwitch.Save(true));
				//Inventory checks Setup before it links the alert types or grants anything.
				long countLinks=long.Parse(ForksetDb.Scalar("SELECT COUNT(*) FROM alertcategorylink"));
				long countGrants=long.Parse(ForksetDb.Scalar("SELECT COUNT(*) FROM grouppermission"));
				Assert.ThrowsExactly<ApplicationException>(() => InventoryTracking.SaveSettings(true,30));
				Assert.AreEqual(countLinks,long.Parse(ForksetDb.Scalar("SELECT COUNT(*) FROM alertcategorylink")));
				Assert.AreEqual(countGrants,long.Parse(ForksetDb.Scalar("SELECT COUNT(*) FROM grouppermission")));
				foreach(ForkSettingKey forkSettingKey in ForkSettingKeys.ListKeys) {
					Assert.IsNull(ForksetDb.Scalar("SELECT SettingValue FROM forksetting WHERE SettingKey='"+forkSettingKey.Key+"'"),forkSettingKey.Key);
				}
			}
			finally {
				ForksetDb.LogInWith(EnumPermType.Setup);
				DeleteRows(ForkSettingKeys.ListKeys.Select(x => x.Key).ToArray());
			}
		}

		[TestMethod]
		public void EhrRecord_UpTo60000Bytes_AndNotLogged() {
			string key=EhrValueSetImport.KEY_RELEASE;
			DeleteRows(key);
			try {
				string json="{\"Label\":\"Synthetic release\",\"Pad\":\""+new string('x',59000)+"\"}";
				CollectionAssert.AreEqual(new[] { key },ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=key,SettingValue=json } },
					EnumPermType.Setup,"Forkset2 EHR test"));
				Assert.AreEqual(json,ForksetDb.Scalar("SELECT SettingValue FROM forksetting WHERE SettingKey='"+key+"'"),"Stored whole, above 4,000 characters.");
				Assert.AreEqual("Synthetic release",EhrValueSetImport.GetRelease().Label);
				CollectionAssert.AreEqual(new List<string> { "Forkset2 EHR test: EHR value-set import record: changed" },
					ForksetDb.GetLogTexts(EnumPermType.Setup,"Forkset2 EHR test"));
				string jsonTooLong="{\"Pad\":\""+new string('x',ForkSettingKeys.EHR_RELEASE_BYTES_MAX)+"\"}";
				Assert.ThrowsExactly<ApplicationException>(() => ForkSettings.Save(new List<ForkSetting> {
					new ForkSetting { SettingKey=key,SettingValue=jsonTooLong } },EnumPermType.Setup,"Forkset2 EHR test"));
				Assert.AreEqual(json,ForksetDb.Scalar("SELECT SettingValue FROM forksetting WHERE SettingKey='"+key+"'"),"A refused save writes nothing.");
			}
			finally {
				DeleteRows(key);
			}
		}
		#endregion Each setting: the default, a stored value, a save
	}
}
