// The program's settings table (docs/specs/fork-settings-table.md, package FORKSET-2): the catalog of the keys the program keeps in forksetting,
// with the preference row each came from, the name a person reads in the security log, how its values are shown there, and its size limit.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>One key of the program's settings table: what ForkSettings.Save needs to write it and to log it. Immutable.</summary>
	public sealed class ForkSettingKey {
		///<summary>The key in forksetting.</summary>
		public string Key { get; }
		///<summary>The preference row the value was kept in before it moved to forksetting (fork migration step 2026113001). Nothing reads it.</summary>
		public string PrefNameBefore { get; }
		///<summary>The package that owns the setting.</summary>
		public string Package { get; }
		///<summary>The setting's name in the security log, for example "Patient selected audit".</summary>
		public string DisplayName { get; }
		///<summary>Turns a stored value (null: no row) into what a person reads in the security log, the owner's default applied ("On", "30 days").
		///Null when the values are never logged: the entry then only says the setting changed.</summary>
		public Func<string?,string>? FuncFormat { get; }
		///<summary>The longest value Save writes, counted in characters (ValueLengthMaxBytes 0) or in UTF-8 bytes.</summary>
		public int ValueLengthMax { get; }
		///<summary>True when ValueLengthMax counts UTF-8 bytes (a record that can be long), false when it counts characters.</summary>
		public bool IsLengthInBytes { get; }

		public ForkSettingKey(string key,string prefNameBefore,string package,string displayName,Func<string?,string>? funcFormat,
			int valueLengthMax=ForkSettings.VALUE_LENGTH_MAX,bool isLengthInBytes=false)
		{
			Key=key;
			PrefNameBefore=prefNameBefore;
			Package=package;
			DisplayName=displayName;
			FuncFormat=funcFormat;
			ValueLengthMax=valueLengthMax;
			IsLengthInBytes=isLengthInBytes;
		}

		///<summary>True when the security log shows the old and new values (FuncFormat is set).</summary>
		public bool IsValueLogged {
			get {
				return FuncFormat!=null;
			}
		}
	}

	///<summary>The keys the program keeps in forksetting, each with its log name and value format (FORKSET-2). ForkSettings.Save applies a listed
	///key's size limit and logs it by its display name; a key not listed (the CRM's two, FORKSET) keeps the general rules: VALUE_LENGTH_MAX
	///characters, logged as the key with its stored values. Fixed data: the list is built once and never changes.</summary>
	public static class ForkSettingKeys {
		public const string KEY_WIKI_EXPORT_PATH="WikiReadOnlyExportPath";
		public const string KEY_WIKI_AUTO_EXPORT="WikiReadOnlyAutoExport";
		///<summary>The longest EHR value-set import record, in UTF-8 bytes: the column (text) holds 65,535.</summary>
		public const int EHR_RELEASE_BYTES_MAX=60000;
		///<summary>The level of the SQL step that moved the listed keys' values out of the preference table (FORKSET-2), in this package's range
		///2026113001 to 2026113009.</summary>
		public const int STEP_LEVEL=2026113001;
		///<summary>That step's file under db/migrations.</summary>
		public const string STEP_FILE_NAME="2026113001_fork_settings_moved.sql";

		///<summary>Not a setting that staff change, so not in ListKeys: from when on quarterly repeating charges are billed every three months, counted from the patient's last charge
		///(docs/specs/api-ledger.md, section 9, number 88). Fork step 2026122520 writes the row, with its time in UTC. For the OpenPMS API, which makes the charges: it counts three where the row is
		///there, and four, as before, where it is missing. The program itself always counts three (RepeatCharges.GetBillingDatesHelper) and does not read the row.</summary>
		public const string REPEAT_CHARGE_QUARTERLY_THREE_MONTHS="RepeatChargeQuarterlyThreeMonths";

		///<summary>Every listed key, in the order of the design's table (rows 1 to 15).</summary>
		public static readonly IReadOnlyList<ForkSettingKey> ListKeys=new List<ForkSettingKey> {
			new ForkSettingKey(PatientSelectedAudit.KEY_NAME,"ForkAuditTrailPatientSelected","M2-SHELL","Patient selected audit",x => FormatOnOff(x,false)),
			new ForkSettingKey(VendorDirect.DentalXChange.DxcPartnerIdentity.KEY_CLIENT,"ForkDxcPartnerClient","vendor-direct DentalXChange","DentalXChange partner client",null),
			new ForkSettingKey(VendorDirect.DentalXChange.DxcPartnerIdentity.KEY_SERVICE_ID,"ForkDxcPartnerServiceID","vendor-direct DentalXChange",
				"DentalXChange partner service ID",null),
			new ForkSettingKey(EhrValueSetImport.KEY_RELEASE,"ForkEhrValueSetRelease","EHR-6","EHR value-set import record",null,
				EHR_RELEASE_BYTES_MAX,isLengthInBytes:true),
			new ForkSettingKey(InventoryTracking.KEY_ENABLED,"ForkInventoryTrackingEnabled","inventory tracking","Inventory tracking",x => FormatOnOff(x,false)),
			new ForkSettingKey(InventoryTracking.KEY_EXPIRY_ALERT_DAYS,"ForkInventoryExpiryAlertDays","inventory tracking","Inventory expiry alert",
				x => FormatExpiryAlertDays(x)),
			new ForkSettingKey(RecallProphyPerioSwitch.KEY_NAME,"ForkRecallSwitchProphyPerio","P262-MISC","Automatically switch between Prophy and Perio recall",
				x => FormatOnOff(x,false)),
			new ForkSettingKey(ReplicationDelay.KEY_SIGNAL_LOOKBACK_MS,"ForkReplicationSignalLookbackMs","B-SERVER","Write delay for signals",
				x => ReplicationDelay.ParseMs(x).ToString(CultureInfo.InvariantCulture)+" ms"),
			new ForkSettingKey(RpProcNote.KEY_ALL_NO_NOTES,"ForkReportsIncompleteProcsAllNoNotes","B-SERVER",
				"Incomplete Procedures report, include all procedures with no notes",x => FormatOnOff(x,false)),
			new ForkSettingKey(StatementAutoSend.KEY_SETUP_SAVED,"ForkStatementSendSetupSaved","ODOPTS","Statement Send Setup saved in this program",
				x => (x??"").Trim()=="1" ? "Yes" : "No"),
			new ForkSettingKey(TimeSyncCheck.KEY_NAME,"ForkTimeSyncMode","EHR-0","Check the database server's clock every 4 hours (time check)",
				x => TimeSyncCheck.ParseMode(x).ToString()),
			new ForkSettingKey(ToothChartExtractionGraphic.KEY_NAME,"ForkToothChartShowCompletedExtractions","TC-5",
				"Show completed extractions with an X on the tooth chart",x => FormatOnOff(x,true)),
			//The wiki's two. It left the program (docs/specs/wiki-removal.md) and nothing reads them; what a practice stored stays as it is, with its name in the Audit Trail.
			new ForkSettingKey(KEY_WIKI_EXPORT_PATH,"ForkWikiReadOnlyExportPath","B-WIKI","Wiki read-only copy folder",
				x => string.IsNullOrWhiteSpace(x) ? "(none: no read-only copy)" : x!.Trim()),
			new ForkSettingKey(KEY_WIKI_AUTO_EXPORT,"ForkWikiReadOnlyAutoExport","B-WIKI","Wiki read-only copy, update after each save",
				x => FormatOnOff(x,true)),
			new ForkSettingKey(StatementInserterBarcode.KEY_NAME,"BillingStatementInserterBarcode","B-PRINT","Print inserter barcode on statements",
				x => FormatOnOff(x,false)),
		};

		///<summary>The settings that were never a preference: no row of theirs was moved (STEP_FILE_NAME).</summary>
		public static readonly IReadOnlyList<ForkSettingKey> ListKeysOwn=new List<ForkSettingKey> {
			new ForkSettingKey(CrashFolder.KEY,"","CRASH-FOLDER","Folder for crash reports",x => string.IsNullOrWhiteSpace(x) ? "(none: only on each computer)" : x!.Trim()),
		};

		///<summary>The listed key (without case, as the column compares keys), or null.</summary>
		public static ForkSettingKey? Find(string? key) {
			if(string.IsNullOrEmpty(key)) {
				return null;
			}
			if(Api.Speech.AftercareTexts.IsKey(key)) {//SCRIBE-7: one row for each procedure code; the text is not written into the security log
				return new ForkSettingKey(key,"","SCRIBE-7","Text",null);
			}
			return ListKeys.Concat(ListKeysOwn).FirstOrDefault(x => string.Equals(x.Key,key,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>"On" or "Off" for a stored boolean (1 or 0, as POut.Bool writes it); a missing or blank value is the default.</summary>
		public static string FormatOnOff(string? value,bool isOnByDefault) {
			bool isOn=isOnByDefault;
			if(!string.IsNullOrWhiteSpace(value)) {
				isOn=PIn.Bool(value.Trim());
			}
			return isOn ? "On" : "Off";
		}

		///<summary>"30 days", or "off" for 0, as InventoryTracking reads the lead days (missing: 30).</summary>
		public static string FormatExpiryAlertDays(string? value) {
			int days=InventoryTracking.GetExpiryAlertDaysFromValue(value);
			if(days<=0) {
				return "off";
			}
			return days.ToString(CultureInfo.InvariantCulture)+(days==1 ? " day" : " days");
		}
	}
}
