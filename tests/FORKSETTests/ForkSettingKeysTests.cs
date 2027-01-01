// FORKSET-2 (docs/specs/fork-settings-table.md, "FORKSET-2: the other settings"): the catalog of the program's settings without a database: every
// key valid and listed once, the preference row each came from, the security-log text a person reads, the two keys whose values are never logged,
// and the EHR record's limit in bytes. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;

namespace FORKSETTests {
	[TestClass]
	public class ForkSettingKeysTests {
		[TestMethod]
		public void Catalog_FifteenValidKeys_EachOnce_WithTheRowItCameFrom() {
			Assert.AreEqual(15,ForkSettingKeys.ListKeys.Count);
			Assert.AreEqual(15,ForkSettingKeys.ListKeys.Select(x => x.Key.ToLowerInvariant()).Distinct().Count(),"Each key once, without case.");
			Assert.AreEqual(15,ForkSettingKeys.ListKeys.Select(x => x.PrefNameBefore).Distinct().Count());
			foreach(ForkSettingKey forkSettingKey in ForkSettingKeys.ListKeys) {
				Assert.AreEqual("",ForkSettings.GetKeyProblem(forkSettingKey.Key),forkSettingKey.Key);
				Assert.IsFalse(string.IsNullOrWhiteSpace(forkSettingKey.DisplayName),forkSettingKey.Key);
				Assert.AreSame(forkSettingKey,ForkSettingKeys.Find(forkSettingKey.Key.ToUpperInvariant()),"Found without case.");
			}
			CollectionAssert.AreEquivalent(new[] { PatientSelectedAudit.KEY_NAME,DxcPartnerIdentity.KEY_CLIENT,DxcPartnerIdentity.KEY_SERVICE_ID,
				EhrValueSetImport.KEY_RELEASE,InventoryTracking.KEY_ENABLED,InventoryTracking.KEY_EXPIRY_ALERT_DAYS,RecallProphyPerioSwitch.KEY_NAME,
				ReplicationDelay.KEY_SIGNAL_LOOKBACK_MS,RpProcNote.KEY_ALL_NO_NOTES,StatementAutoSend.KEY_SETUP_SAVED,TimeSyncCheck.KEY_NAME,
				ToothChartExtractionGraphic.KEY_NAME,ForkSettingKeys.KEY_WIKI_EXPORT_PATH,ForkSettingKeys.KEY_WIKI_AUTO_EXPORT,StatementInserterBarcode.KEY_NAME },
				ForkSettingKeys.ListKeys.Select(x => x.Key).ToArray(),"Every owner's key is listed.");
			//The CRM's two (FORKSET) keep the general rules: not listed.
			Assert.IsNull(ForkSettingKeys.Find(CrmRefreshSetting.KEY_REFRESH_SECONDS));
			Assert.IsNull(ForkSettingKeys.Find(CrmRefreshSetting.KEY_ACTIVE_MINUTES));
			Assert.IsNull(ForkSettingKeys.Find(null));
		}

		[TestMethod]
		public void LogText_ReadableValues_TheDefaultForAMissingRow_AndNoValuesForTheIdentityAndTheRecord() {
			Assert.AreEqual("Patient selected audit: Off to On; Inventory expiry alert: 30 days to off",ForkSettings.GetLogText("",new List<ForkSettingChange> {
				new ForkSettingChange(PatientSelectedAudit.KEY_NAME,null,"1"),new ForkSettingChange(InventoryTracking.KEY_EXPIRY_ALERT_DAYS,"30","0") }));
			Assert.AreEqual("Write delay for signals: 1500 ms to 60000 ms",
				ForkSettings.GetChangeText(new ForkSettingChange(ReplicationDelay.KEY_SIGNAL_LOOKBACK_MS,"1500","99999")),"As the owner reads it: clamped.");
			Assert.AreEqual("Inventory tracking: Off",ForkSettings.GetChangeText(new ForkSettingChange(InventoryTracking.KEY_ENABLED,null,"0")),
				"Written with the value a missing row reads as: shown once.");
			Assert.AreEqual("Inventory expiry alert: 1 day to 30 days",
				ForkSettings.GetChangeText(new ForkSettingChange(InventoryTracking.KEY_EXPIRY_ALERT_DAYS,"1","30")));
			Assert.AreEqual("Wiki read-only copy, update after each save: On to Off",
				ForkSettings.GetChangeText(new ForkSettingChange(ForkSettingKeys.KEY_WIKI_AUTO_EXPORT,"","0")),"Blank is on, as the owner reads it.");
			Assert.AreEqual("Print inserter barcode on statements: Off to On",
				ForkSettings.GetChangeText(new ForkSettingChange(StatementInserterBarcode.KEY_NAME,"0","1")));
			Assert.AreEqual("DentalXChange partner client: changed",
				ForkSettings.GetChangeText(new ForkSettingChange(DxcPartnerIdentity.KEY_CLIENT,"Synthetic Old","Synthetic New")));
			Assert.AreEqual("EHR value-set import record: changed",
				ForkSettings.GetChangeText(new ForkSettingChange(EhrValueSetImport.KEY_RELEASE,null,"{\"Label\":\"Synthetic\"}")));
			Assert.IsFalse(ForkSettingKeys.Find(DxcPartnerIdentity.KEY_SERVICE_ID).IsValueLogged);
			Assert.IsFalse(ForkSettingKeys.Find(EhrValueSetImport.KEY_RELEASE).IsValueLogged);
			Assert.AreEqual(12,ForkSettingKeys.ListKeys.Count(x => x.IsValueLogged),"Every setting but the identity's two keys and the record logs its values.");
			//A key not listed keeps FORKSET's text after its prefix.
			Assert.AreEqual("Forkset test: TestKey (none) to 1",ForkSettings.GetLogText("Forkset test",new List<ForkSettingChange> {
				new ForkSettingChange("TestKey",null,"1") }));
		}

		[TestMethod]
		public void ValueLimits_TheEhrRecordUpTo60000Bytes_EveryOtherKey4000Characters() {
			string key=EhrValueSetImport.KEY_RELEASE;
			Assert.AreEqual(60000,ForkSettingKeys.EHR_RELEASE_BYTES_MAX);
			Assert.AreEqual("",ForkSettings.GetValueProblem(key,new string('x',60000)));
			Assert.AreNotEqual("",ForkSettings.GetValueProblem(key,new string('x',60001)));
			Assert.AreNotEqual("",ForkSettings.GetValueProblem(key,new string('é',30001)),"Counted in UTF-8 bytes: 60,002.");
			Assert.AreEqual("",ForkSettings.GetValueProblem(key,new string('é',30000)));
			Assert.AreEqual("",ForkSettings.GetValueProblem(TimeSyncCheck.KEY_NAME,new string('x',ForkSettings.VALUE_LENGTH_MAX)));
			Assert.AreNotEqual("",ForkSettings.GetValueProblem(TimeSyncCheck.KEY_NAME,new string('x',ForkSettings.VALUE_LENGTH_MAX+1)));
			Assert.AreNotEqual("",ForkSettings.GetValueProblem("TestKey",new string('x',ForkSettings.VALUE_LENGTH_MAX+1)));
			Assert.AreNotEqual("",ForkSettings.GetValueProblem(key,"{\"a\":\"\n\"}"),"No control character but tab, the record included.");
		}
	}
}
