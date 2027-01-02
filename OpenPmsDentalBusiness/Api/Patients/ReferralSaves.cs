// MA-ROUTE-PAT (docs/specs/api-patients.md, sections 3.7 to 3.10): what is kept beside a patient and is more than a plain row, through the OpenPMS API: referral
// sources with their clinics, the order of a patient's referrals, employers by name, popups and the status of reactivations. The API writes the log lines
// and sends the signals.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class ReferralSaves {
		public const string CodeDuplicate="duplicate_referral";

		#region Referral sources
		///<summary>Adds a referral source with its clinics, and gives it the commlogs made while its window was open. funcAskDuplicate is asked when one of that name was
		///added since the window asked; false adds nothing (ApiConfirmDeclinedException).</summary>
		public static void Insert(Referral referral,List<long> listClinicNums,List<long> listCommlogNums,bool isDuplicateOk,Func<bool> funcAskDuplicate) {
			ApiRowTable apiRowTable=ApiRowTables.Get<Referral>();
			ApiSession apiSession=SetupListCalls.GetSession();
			while(true) {
				JsonObject jsonObjectBody=PatientCalls.ToBody(apiRowTable,referral,apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create)));
				jsonObjectBody["ClinicNums"]=ToJson(listClinicNums);
				jsonObjectBody["CommlogNums"]=ToJson(listCommlogNums);
				if(isDuplicateOk) {
					jsonObjectBody["DuplicateOk"]=true;
				}
				if(referral.PatNum>0 && PatientCalls.IsSsnMask(referral.SSN)) {//READS-EDITPAT: this computer has not the patient's number, only its mask
					jsonObjectBody.Remove(nameof(Referral.SSN));
					jsonObjectBody["SSNFromPatient"]=true;
				}
				//The key of an earlier try that got no answer goes with the referral, as in ApiRows.Insert.
				ApiKeptSave apiKeptSave=apiSession.KeptSaves.Get(referral)??new ApiKeptSave("","",jsonObjectBody);
				try {
					JsonObject jsonObject=ApiKeptSaves.Send<JsonObject>(apiSession,referral,apiKeptSave,new ApiCall(ApiOperations.CreateReferral) { Body=jsonObjectBody }).Value!;
					long referralNum=SetupListsApi.GetLong(jsonObject[nameof(Referral.ReferralNum)]);
					referral.ReferralNum=referralNum>0 ? referralNum : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.CreateReferral.OperationId,nameof(Referral.ReferralNum));
					apiSession.KeptSaves.Forget(referral);
					return;
				}
				catch(ApiException ex) when(ex.Code==CodeDuplicate && !isDuplicateOk) {
					if(!funcAskDuplicate()) {
						throw new ApiConfirmDeclinedException(ex);
					}
					isDuplicateOk=true;
				}
			}
		}

		///<summary>Saves the columns that differ, and the clinics when listClinicNums is not null and differs from those loaded.</summary>
		public static void Update(Referral referral,Referral referralOld,List<long>? listClinicNums,List<long>? listClinicNumsOld) {
			bool isClinicsChanged=listClinicNums!=null && !listClinicNums.ToHashSet().SetEquals(listClinicNumsOld??new List<long>());
			PatientCalls.SaveChanged(ApiRowTables.Get<Referral>(),referral,PatientCalls.GetChanged(ApiRowTables.Get<Referral>(),referral,referralOld),referralOld,"referral",
				isClinicsChanged ? new JsonObject { ["ClinicNums"]=ToJson(listClinicNums!) } : null,isExtraAChange:isClinicsChanged);
		}

		///<summary>With its clinics and commlogs. ApiInUseException, in the program's words, while a patient, a claim or a procedure names it.</summary>
		public static void Delete(Referral referral) {
			PatientCalls.Rows<Referral>().Delete(referral);
		}

		public static void Merge(long referralNumInto,long referralNumFrom) {
			PatientCalls.Post<JsonObject>(ApiOperations.MergeReferrals,new MergeReferralsRequest { ReferralNumInto=referralNumInto,ReferralNumFrom=referralNumFrom,
				ETags=Rows.ShownRecords.GetETags<Referral>(ApiOperations.MergeReferrals,"referral",new[] { referralNumInto,referralNumFrom }) },
				timeout:PatientCalls.TimeoutMany);
		}

		private static JsonArray ToJson(IEnumerable<long> enumerableNums) {
			return new JsonArray(enumerableNums.Where(x => x!=0).Distinct().Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}
		#endregion Referral sources

		#region A patient's referrals
		///<summary>The referral changes places with the one before or after it on the patient's list; procNum: on the list of that procedure's referrals, 0 for all.
		///</summary>
		public static void MoveAttach(long refAttachNum,bool isUp,long procNum=0) {
			PatientCalls.Post<JsonObject>(ApiOperations.MoveRefAttach,new MoveRefAttachRequest { Direction=isUp ? "Up" : "Down",ProcNum=SetupListCalls.ToKey(procNum) },"RefAttachNum",refAttachNum,
				isEachPressAnother:true);
		}
		#endregion A patient's referrals

		#region Employers
		///<summary>The first employer of this name, or a new one.</summary>
		public static long GetEmployerNum(string empName) {
			long employerNum=SetupListsApi.GetLong(PatientCalls.Post<JsonObject>(ApiOperations.FindOrCreateEmployer,new FindOrCreateEmployerRequest { EmpName=empName })
				[nameof(Employer.EmployerNum)]);
			return employerNum>0 ? employerNum : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.FindOrCreateEmployer.OperationId,nameof(Employer.EmployerNum));
		}

		///<summary>A new employer an 834 enrollment file names: the API's line in the Audit Trail has the import as its source.</summary>
		public static long CreateEmployerFromImport834(Employer employer) {
			ApiEmployer apiEmployer=PatientCalls.Post<ApiEmployer>(ApiOperations.CreateEmployer,new EmployerNew { EmpName=employer.EmpName??"",Address=employer.Address??"",
				Address2=employer.Address2??"",City=employer.City??"",State=employer.State??"",Zip=employer.Zip??"",Phone=employer.Phone??"",Source="Ins834" });
			return apiEmployer.EmployerNum>0 ? apiEmployer.EmployerNum.Value
				: throw ApiRowValues.MakeInvalidAnswer(ApiOperations.CreateEmployer.OperationId,nameof(Employer.EmployerNum));
		}

		///<summary>The changed columns: the program's list of employers has only their names.</summary>
		public static void UpdateEmployer(Employer employer,Employer employerOld) {
			PatientCalls.SaveChanged(ApiRowTables.Get<Employer>(),employer,PatientCalls.GetChanged(ApiRowTables.Get<Employer>(),employer,employerOld),employerOld,"employer");
		}

		///<summary>The first stays.</summary>
		public static void CombineEmployers(List<long> listEmployerNums) {
			PatientCalls.Post<JsonObject>(ApiOperations.CombineEmployers,new CombineEmployersRequest { EmployerNums=listEmployerNums,
				ETags=Rows.ShownRecords.GetETags<Employer>(ApiOperations.CombineEmployers,"employer",listEmployerNums) },timeout:PatientCalls.TimeoutMany);
		}
		#endregion Employers

		#region Popups and reactivations
		///<summary>A changed popup: with its text changed the API keeps the old one as an archived copy, and the popup is then this user's.</summary>
		public static void UpdatePopup(Popup popup,Popup popupOld) {
			Popup popupSent=popup.Copy();
			popupSent.UserNum=popupOld.UserNum;//the API's own
			popupSent.DateTimeEntry=popupOld.DateTimeEntry;
			PatientCalls.SaveChanged(ApiRowTables.Get<Popup>(),popupSent,PatientCalls.GetChanged(ApiRowTables.Get<Popup>(),popupSent,popupOld),popupOld,"popup");
		}

		///<summary>Makes the row of a patient who has none.</summary>
		public static void SetReactivationStatus(List<long> listPatNums,long statusDefNum) {
			PatientCalls.Post<JsonObject>(ApiOperations.SetReactivationStatus,new SetReactivationStatusRequest { PatNums=listPatNums,
				ReactivationStatus=SetupListCalls.ToKey(statusDefNum) },nullField:statusDefNum==0 ? nameof(SetReactivationStatusRequest.ReactivationStatus) : "");
		}
		#endregion Popups and reactivations
	}
}
