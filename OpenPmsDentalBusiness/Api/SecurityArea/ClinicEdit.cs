// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.8 and 4.9): a clinic as Edit Clinic saves it, as one request (saveClinic) with its specialties and its own values of three
// preferences; the order of the clinics; and a clinic's own values of the preferences of Billing Defaults, Billing Options and Sheet Defaults (setClinicPrefs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PreferencesArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	///<summary>What Edit Clinic has of a clinic beside the row itself.</summary>
	public sealed class ClinicEditRows {
		public List<long> SpecialtyDefNums { get; set; }=new List<long>();
		///<summary>0 for the practice's.</summary>
		public long DefaultBillingType { get; set; }
		public bool IsBenefitToPatient { get; set; }
		///<summary>Null for the practice's.</summary>
		public bool? AutoReceiveNoAssign { get; set; }
		///<summary>Whether the window shows the account at the medical laboratory (Clinic.MedLabAccountNum).</summary>
		public bool IsMedLabShown { get; set; }
	}

	public static class ClinicEdit {
		private const string WHAT="clinic";

		///<summary>Saves the clinic. saved: the window, by which a save that got no answer is sent again. clinicOld, rowsOld: as the window opened. clinic gets its number. False when nothing was
		///changed and nothing was sent. Throws ApiException with nothing saved.</summary>
		public static bool Save(object saved,Clinic clinic,Clinic clinicOld,ClinicEditRows rows,ClinicEditRows rowsOld) {
			bool isNew=clinic.ClinicNum==0;
			JsonObject jsonObjectBody=MakeBody(clinic,clinicOld,rows,rowsOld,isNew);
			if(!isNew && jsonObjectBody.Count==1) {
				return false;//ClinicNum alone
			}
			clinic.ClinicNum=SecurityCalls.Save<SaveClinicResponse>(saved,ApiOperations.SaveClinic,jsonObjectBody,null,
				isNew ? (Func<string>?)null : () => ReadETag(clinic,clinicOld,rows,rowsOld,jsonObjectBody),isNew,WHAT).Value!.ClinicNum;
			return true;
		}

		private static JsonObject MakeBody(Clinic clinic,Clinic clinicOld,ClinicEditRows rows,ClinicEditRows rowsOld,bool isNew) {
			JsonObject jsonObject=new JsonObject();
			if(!isNew) {
				jsonObject[nameof(ClinicSaveRequest.ClinicNum)]=clinic.ClinicNum;
			}
			//The place is reorderClinics'; the window does not have IsConfirmEnabled.
			JsonObject jsonObjectClinic=RowEdits.MakeBody(clinic,clinicOld,isNew,nameof(Clinic.ItemOrder),nameof(Clinic.IsConfirmEnabled));
			if(jsonObjectClinic.Count>0) {
				jsonObject[nameof(ClinicSaveRequest.Clinic)]=jsonObjectClinic;
			}
			if(rows.IsMedLabShown && (clinic.MedLabAccountNum??"")!=(clinicOld.MedLabAccountNum??"")) {
				jsonObject[nameof(ClinicSaveRequest.MedLabAccountNum)]=clinic.MedLabAccountNum??"";
			}
			if(isNew ? rows.SpecialtyDefNums.Count>0 : !RowEdits.IsSameSet(rows.SpecialtyDefNums,rowsOld.SpecialtyDefNums)) {
				jsonObject[nameof(ClinicSaveRequest.SpecialtyDefNums)]=RowEdits.ToArray(rows.SpecialtyDefNums);
			}
			if(rows.DefaultBillingType!=rowsOld.DefaultBillingType) {
				jsonObject[nameof(ClinicSaveRequest.DefaultBillingType)]=SetupListCalls.ToKey(rows.DefaultBillingType);
			}
			if(rows.IsBenefitToPatient!=rowsOld.IsBenefitToPatient) {
				jsonObject[nameof(ClinicSaveRequest.IsBenefitToPatient)]=rows.IsBenefitToPatient;
			}
			if(rows.AutoReceiveNoAssign!=rowsOld.AutoReceiveNoAssign) {
				jsonObject[nameof(ClinicSaveRequest.AutoReceiveNoAssign)]=rows.AutoReceiveNoAssign;
			}
			return jsonObject;
		}

		///<summary>READS-SETUP: the clinic with every column, those too that the list in memory leaves out, and its specialties, as Edit Clinic opens.</summary>
		public static (Clinic clinic,List<long> listSpecialtyDefNums) Read(long clinicNum) {
			ClinicWhole clinicWhole=RowEdits.ReadWhole<ClinicWhole>(ApiOperations.GetClinicWhole,"ClinicNum",clinicNum,nameof(ClinicWhole.Clinic),out string _,out JsonObject jsonObject);
			Clinic clinic=(Clinic)ApiRowValues.FromRead(ApiRowTables.Get<Clinic>(),jsonObject,ApiOperations.GetClinicWhole.OperationId);
			clinic.MedLabAccountNum=clinicWhole.MedLabAccountNum??"";//beside the row in the answer, so it is known, also when it is empty
			clinic.SetColumnsNotKnown(ApiRowTable.GetDbFields(typeof(Clinic)).Select(x => x.Name).Where(x => x!=nameof(Clinic.MedLabAccountNum) && clinic.IsColumnNotKnown(x)).ToArray());
			return (clinic,clinicWhole.SpecialtyDefNums);
		}

		///<summary>The ETag of the clinic as it is now. Throws when somebody else changed, since the window opened, a part that this save changes.</summary>
		private static string ReadETag(Clinic clinic,Clinic clinicOld,ClinicEditRows rows,ClinicEditRows rowsOld,JsonObject jsonObjectBody) {
			ClinicWhole clinicWhole=RowEdits.ReadWhole<ClinicWhole>(ApiOperations.GetClinicWhole,"ClinicNum",clinicOld.ClinicNum,nameof(ClinicWhole.Clinic),out string eTag,
				out JsonObject jsonObjectStored);
			string? nameChanged=jsonObjectBody[nameof(ClinicSaveRequest.Clinic)] is JsonObject jsonObjectClinic
				? RowEdits.FindChangedElsewhere(clinic,clinicOld,jsonObjectClinic,jsonObjectStored,ApiOperations.GetClinicWhole.OperationId) : null;
			bool IsAsLoaded(string name) {
				switch(name) {
					case nameof(ClinicSaveRequest.MedLabAccountNum):
						return new[] { clinicOld.MedLabAccountNum??"",clinic.MedLabAccountNum??"" }.Contains(clinicWhole.MedLabAccountNum??"");
					case nameof(ClinicSaveRequest.SpecialtyDefNums):
						return RowEdits.IsSameSet(clinicWhole.SpecialtyDefNums,rowsOld.SpecialtyDefNums) || RowEdits.IsSameSet(clinicWhole.SpecialtyDefNums,rows.SpecialtyDefNums);
					case nameof(ClinicSaveRequest.DefaultBillingType):
						return new[] { rowsOld.DefaultBillingType,rows.DefaultBillingType }.Contains(clinicWhole.DefaultBillingType??0);
					case nameof(ClinicSaveRequest.AutoReceiveNoAssign):
						return clinicWhole.AutoReceiveNoAssign==rowsOld.AutoReceiveNoAssign || clinicWhole.AutoReceiveNoAssign==rows.AutoReceiveNoAssign;
					default:
						return true;//IsBenefitToPatient is one or the other
				}
			}
			nameChanged??=jsonObjectBody.Select(x => x.Key).FirstOrDefault(x => !IsAsLoaded(x));
			if(nameChanged!=null) {
				ApiLog.Write("MA-ROUTE-SECURITY: "+nameChanged+" of clinic "+clinicOld.ClinicNum.ToString(CultureInfo.InvariantCulture)+" was changed elsewhere.");
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveClinic,WHAT);
			}
			return eTag;
		}

		///<summary>Every clinic that the signed-in user may use, hidden ones too, in the new order. Refused when somebody else added one meanwhile, and while the list is alphabetical.</summary>
		public static void Reorder(object saved,List<long> listClinicNums) {
			SecurityCalls.Save<ApiEmpty>(saved,ApiOperations.ReorderClinics,new JsonObject { [nameof(ReorderClinicsRequest.ClinicNums)]=RowEdits.ToArray(listClinicNums) });
		}
	}

	///<summary>A clinic's own values of preferences. A clinic without one of its own has the practice's.</summary>
	public static class ClinicPrefSaves {
		///<summary>Saves these values of one clinic in one request. dictValues: null for the practice's value. dictShown: the clinic's own values as the window showed them, null (or not there) for
		///none; a value that is the same is not sent, but with isAllSent beside one that differs (an e-mail's text and its type go together). saved: the window. False when nothing differs. Throws ApiException with nothing saved.</summary>
		public static bool Set(object saved,long clinicNum,IReadOnlyDictionary<PrefName,string?> dictValues,IReadOnlyDictionary<PrefName,string?> dictShown,bool isAllSent=false) {
			JsonArray jsonArray=new JsonArray();
			bool isAnyChanged=dictValues.Any(x => GetShown(dictShown,x.Key)!=x.Value);
			foreach(KeyValuePair<PrefName,string?> pair in dictValues) {
				string? valueOld=GetShown(dictShown,pair.Key);
				if(!isAnyChanged || (valueOld==pair.Value && !isAllSent)) {
					continue;
				}
				string name=pair.Key.ToString();
				jsonArray.Add(new JsonObject { [nameof(SetClinicPrefsRequestItemsItem.PrefName)]=name,
					[nameof(SetClinicPrefsRequestItemsItem.ValueString)]=pair.Value==null ? null : PreferenceSave.ToApiValue(name,pair.Value),
					[nameof(SetClinicPrefsRequestItemsItem.ValueOld)]=valueOld });
			}
			if(jsonArray.Count==0) {
				return false;
			}
			SecurityCalls.Save<ClinicPrefsSaved>(saved,ApiOperations.SetClinicPrefs,new JsonObject { [nameof(SetClinicPrefsRequest.ClinicNum)]=clinicNum,
				[nameof(SetClinicPrefsRequest.Items)]=jsonArray });
			return true;
		}

		private static string? GetShown(IReadOnlyDictionary<PrefName,string?> dictShown,PrefName prefName) {
			return dictShown.TryGetValue(prefName,out string? value) ? value : null;
		}

		///<summary>The clinic's own values of these preferences as this computer has them.</summary>
		public static Dictionary<PrefName,string?> GetOwn(long clinicNum,IEnumerable<PrefName> enumerablePrefNames) {
			HashSet<PrefName> hashSetPrefNames=new HashSet<PrefName>(enumerablePrefNames);
			Dictionary<PrefName,string?> dictOwn=new Dictionary<PrefName,string?>();
			foreach(ClinicPref clinicPref in ClinicPrefs.GetWhere(x => x.ClinicNum==clinicNum && hashSetPrefNames.Contains(x.PrefName))) {
				dictOwn.TryAdd(clinicPref.PrefName,clinicPref.ValueString??"");
			}
			return dictOwn;
		}
	}
}
