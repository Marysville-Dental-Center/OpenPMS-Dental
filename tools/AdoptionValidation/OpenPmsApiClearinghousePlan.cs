// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>What the fork migration's OpenPMS API clearinghouse step (db/migrations/2026121401_openpms_api_clearinghouse.sql, the CH-API
	///follow-up; owner, 2026-12-14) changes when adoption brings an Open Dental database to this program, worked out before adoption and
	///read-only. A database with no clearinghouse of the API's connection (CommBridge 111; an Open Dental database has none) gets one row,
	///"OpenPMS API", the practice's own (ClinicNum 0, HqClearinghouseNum its own number); then the practice's row of that connection becomes the
	///default for dental claims and eligibility (the preferences ClearinghouseDefaultDent and ClearinghouseDefaultEligibility). The medical default
	///and every other clearinghouse row stay. migration-preview prints it (runbook step 0.2), and adopt's row check (AdoptionRowCheck) holds the
	///adopted copy's clearinghouse rows and those two preferences to it. Reads clearinghouse and preference.</summary>
	public static class OpenPmsApiClearinghousePlan {
		public const long STEP_LEVEL=2026121401;
		public const string TABLE_CLEARINGHOUSE="clearinghouse";
		public const int COMM_BRIDGE_OPENPMS_API=111;
		public const string PREF_DEFAULT_DENT="ClearinghouseDefaultDent";
		public const string PREF_DEFAULT_ELIGIBILITY="ClearinghouseDefaultEligibility";
		///<summary>The two preferences the step sets.</summary>
		public static readonly string[] ArrayPrefNames={ PREF_DEFAULT_DENT,PREF_DEFAULT_ELIGIBILITY };
		///<summary>The added row's values, column by column, as the step writes them (OpenPmsApiClearinghouse.ApplySetup's).</summary>
		public static readonly Dictionary<string,string> DictAddedValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
			{ "Description","OpenPMS API" },{ "ExportPath","" },{ "Payors","" },{ "Eformat","5" },{ "ISA05","ZZ" },{ "SenderTIN","" },{ "ISA07","ZZ" },
			{ "ISA08","OPENPMSAPI" },{ "ISA15","P" },{ "Password","" },{ "ResponsePath","" },{ "CommBridge","111" },{ "ClientProgram","" },
			{ "LastBatchNumber","0" },{ "ModemPort","0" },{ "LoginID","" },{ "SenderName","" },{ "SenderTelephone","" },{ "GS03","OPENPMSAPI" },
			{ "ISA02","" },{ "ISA04","" },{ "ISA16","" },{ "SeparatorData","" },{ "SeparatorSegment","" },{ "ClinicNum","0" },
			{ "IsEraDownloadAllowed","2" },{ "IsClaimExportAllowed","0" },{ "IsAttachmentSendAllowed","0" },{ "LocationID","" },{ "EnableXConnect","0" },
		};

		public class Plan {
			///<summary>False when the database has no clearinghouse table: the step's statements would fail, so adoption stops there.</summary>
			public bool HasTables;
			///<summary>The practice's row of the API's connection that is there already (the lowest number), or 0: the step adds one.</summary>
			public long ClearinghouseNumExisting;
			///<summary>The two defaults before the step, by preference name ("" when the preference is missing).</summary>
			public Dictionary<string,string> DictDefaultsBefore=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

			public bool IsAdding {
				get { return HasTables && ClearinghouseNumExisting==0; }
			}

			///<summary>What migration-preview prints for the step.</summary>
			public List<string> Lines() {
				string step="Step "+STEP_LEVEL+" (the OpenPMS API clearinghouse)";
				if(!HasTables) {
					return new List<string> { step+": there is no clearinghouse table." };
				}
				string defaults="dental "+Describe(PREF_DEFAULT_DENT)+", eligibility "+Describe(PREF_DEFAULT_ELIGIBILITY);
				if(IsAdding) {
					return new List<string> { step+": adds the clearinghouse \"OpenPMS API\" (CommBridge 111, the practice's own row) and makes it the "
						+"default for dental claims and eligibility (now "+defaults+"); the medical default and the other clearinghouses stay. Adopt's row "
						+"check (step 4) requires exactly this." };
				}
				return new List<string> { step+": keeps the OpenPMS API clearinghouse that is there (ClearinghouseNum "+ClearinghouseNumExisting
					.ToString(CultureInfo.InvariantCulture)+") and makes it the default for dental claims and eligibility (now "+defaults+")." };
			}

			private string Describe(string prefName) {
				return DictDefaultsBefore.TryGetValue(prefName,out string value) && value!="" ? value : "none";
			}
		}

		///<summary>The plan for a database on this server, read with plain SQL.</summary>
		public static Plan Make(Db db,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			Plan plan=new Plan();
			plan.HasTables=Migration26_1Plan.HasTable(db,database,TABLE_CLEARINGHOUSE);
			if(!plan.HasTables) {
				return plan;
			}
			plan.ClearinghouseNumExisting=GetApiClearinghouseNum(db,database);
			foreach(string prefName in ArrayPrefNames) {
				List<object[]> listRows=db.Rows("SELECT ValueString FROM `"+database+"`.preference WHERE PrefName='"+prefName+"'");
				plan.DictDefaultsBefore[prefName]=listRows.Count==0 ? "" : Convert.ToString(listRows[0][0],CultureInfo.InvariantCulture)??"";
			}
			return plan;
		}

		///<summary>The practice's row of the API's connection (ClinicNum 0, the lowest number), or 0 for none.</summary>
		public static long GetApiClearinghouseNum(Db db,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			List<object[]> listRows=db.Rows("SELECT MIN(ClearinghouseNum) FROM `"+database+"`.clearinghouse WHERE CommBridge="
				+COMM_BRIDGE_OPENPMS_API.ToString(CultureInfo.InvariantCulture)+" AND ClinicNum=0");
			if(listRows.Count==0 || listRows[0][0]==null || listRows[0][0] is DBNull) {
				return 0;
			}
			return Convert.ToInt64(listRows[0][0],CultureInfo.InvariantCulture);
		}
	}
}
