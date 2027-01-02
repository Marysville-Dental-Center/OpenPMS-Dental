// MA-ROUTE-PAT (docs/specs/api-patients.md, sections 4.3 to 4.7): the Family module's commands through the OpenPMS API: delete, guarantor, moves, super
// families and clones. The API moves the popups and the notes, stores both families' aging again and writes the log lines. A clone's coverage and the super
// family guarantor's plan are insurance: the program writes them after the answer until insurance has moved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class FamilySaves {
		///<summary>Throws ApiInUseException when something was added to the chart since the window looked for what stops it.</summary>
		public static void Delete(long patNum) {
			ApiResponse<JsonObject> apiResponse=PatientCalls.Read(ApiRowTables.Get<Patient>().Get!,SetupListCalls.Path("PatNum",patNum));
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.DeletePatient) { PathValues=SetupListCalls.Path("PatNum",patNum),IfMatch=apiResponse.ETag });
		}

		private static readonly string[] _arrayColumnsShared=new[] { nameof(Patient.HmPhone),nameof(Patient.Address),nameof(Patient.Address2),nameof(Patient.City),nameof(Patient.State),
			nameof(Patient.Zip),nameof(Patient.Country),nameof(Patient.AddrNote) };
		private static readonly string[] _arrayColumnsMember=new[] { nameof(Patient.LName),nameof(Patient.FName),nameof(Patient.Birthdate),nameof(Patient.Gender),
			nameof(Patient.Position),nameof(Patient.PriProv),nameof(Patient.SecProv),nameof(Patient.SSN),nameof(Patient.Email),nameof(Patient.WirelessPhone),nameof(Patient.TxtMsgOk),
			nameof(Patient.PatStatus),nameof(Patient.BillingType),nameof(Patient.ClinicNum) };

		///<summary>A family of up to five at once (Patients.AddFamily). Insurance is entered after it. saved: the window, which stands for the save: pressed again after an
		///answer was lost, the same family is not added twice.</summary>
		public static Patient?[] AddFamily(object saved,Patient?[] arrayPatients,long referralNum,long commlogNum,bool isSavedWithRequiredFieldsMissing) {
			List<Patient> listMembers=arrayPatients.Where(x => x!=null).Select(x => x!).ToList();
			JsonObject jsonObjectBody=new JsonObject {
				["Shared"]=ToBody(listMembers[0],_arrayColumnsShared),
				["Members"]=new JsonArray(listMembers.Select(x => (JsonNode?)ToBody(x,_arrayColumnsMember)).ToArray()),
				["ReferralNum"]=SetupListsApi.Key(referralNum),
				["CommlogNum"]=SetupListsApi.Key(commlogNum),
				["DuplicateOk"]=true,
			};
			if(isSavedWithRequiredFieldsMissing) {
				jsonObjectBody["SavedWithRequiredFieldsMissing"]=true;
			}
			ApiSession apiSession=SetupListCalls.GetSession();
			ApiKeptSave apiKeptSave=apiSession.KeptSaves.Get(saved)??new ApiKeptSave("","",jsonObjectBody);
			JsonObject jsonObject=ApiKeptSaves.Send<JsonObject>(apiSession,saved,apiKeptSave,new ApiCall(ApiOperations.AddFamily) { Body=jsonObjectBody }).Value!;
			//The answer has the guarantor first, then by age; they were added one after the other, so their numbers have the window's order.
			List<Patient> listAdded=(jsonObject["Members"] as JsonArray??new JsonArray()).Select(x => PatientSaves.ToPatient(x!.AsObject(),ApiOperations.AddFamily.OperationId))
				.OrderBy(x => x.PatNum).ToList();
			if(listAdded.Count!=listMembers.Count) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.AddFamily.OperationId,"Members");
			}
			apiSession.KeptSaves.Forget(saved);
			int index=0;
			return arrayPatients.Select(x => x==null ? null : listAdded[index++]).ToArray();
		}

		private static JsonObject ToBody(Patient patient,string[] arrayColumns) {
			ApiRowTable apiRowTable=ApiRowTables.Get<Patient>();
			JsonObject jsonObject=PatientCalls.ToBody(apiRowTable,patient,apiRowTable.Fields.Where(x => arrayColumns.Contains(x.Column.Name)));
			if(jsonObject.ContainsKey(nameof(Patient.PatStatus))) {//A key that is not set takes the API's default, which null would refuse.
				foreach(string column in jsonObject.Where(x => x.Value==null).Select(x => x.Key).ToList()) {
					jsonObject.Remove(column);
				}
			}
			return jsonObject;
		}

		public static void SetGuarantor(long patNum) {
			PatientCalls.PostPat<JsonObject>(ApiOperations.SetPatientGuarantor,patNum,new SetPatientGuarantorRequest());
		}

		///<summary>patNumInNewFamily: a patient of the family to join; 0 for a family of their own. isCollectionsConfirmed: staff were told that the family is with a
		///collection agency and went on.</summary>
		public static void Move(long patNum,long patNumInNewFamily,bool isCollectionsConfirmed) {
			PatientCalls.Post<JsonObject>(ApiOperations.MovePatient,new MovePatientRequest { Guarantor=SetupListCalls.ToKey(patNumInNewFamily),
				ConfirmedCollections=isCollectionsConfirmed ? true : (bool?)null },"PatNum",patNum,nullField:patNumInNewFamily==0 ? nameof(MovePatientRequest.Guarantor) : "");
		}

		///<summary>superFamily: a patient of the super family to join; 0 to start one with the patient's family. whenHeadOfAnother: MoveAll or Disband, when the
		///family heads another super family of several families; "" when it does not.</summary>
		public static void AddToSuperFamily(long patNum,long superFamily,string whenHeadOfAnother="") {
			PatientCalls.PostPat<JsonObject>(ApiOperations.AddToSuperFamily,patNum,new AddToSuperFamilyRequest { SuperFamily=SetupListCalls.ToKey(superFamily),
				WhenHeadOfAnother=whenHeadOfAnother=="" ? null : whenHeadOfAnother });
		}

		public static void RemoveFromSuperFamily(long patNum) {
			PatientCalls.PostPat<JsonObject>(ApiOperations.RemoveFromSuperFamily,patNum);
		}

		public static void DisbandSuperFamily(long patNum) {
			List<long>? listPatNumsOld=Rows.ShownRecords.GetNums(ApiOperations.DisbandSuperFamily);
			PatientCalls.PostPat<JsonObject>(ApiOperations.DisbandSuperFamily,patNum,listPatNumsOld==null ? null : new DisbandSuperFamilyRequest { PatNumsOld=listPatNumsOld });
		}

		///<summary>The clone, in its family and super family, with the original's demographics, its specialty and the original's insurance coverage. When the coverage could
		///not be copied it throws an ApiException whose PatNumClone is the clone, which is there.</summary>
		public static Patient CreateClone(long patNumMaster,long priProv,long clinicNum,long specialtyDefNum) {
			JsonObject jsonObject=PatientCalls.PostPat<JsonObject>(ApiOperations.CreatePatientClone,patNumMaster,new CreatePatientCloneRequest {
				PriProv=SetupListCalls.ToKey(priProv),ClinicNum=SetupListCalls.ToKey(clinicNum),SpecialtyDefNum=SetupListCalls.ToKey(specialtyDefNum) });
			return PatientSaves.ToPatient(jsonObject,ApiOperations.CreatePatientClone.OperationId);
		}

		///<summary>Copies the demographics and the insurance coverage to the other charts of the clone group; returns them with what changed.</summary>
		public static List<PatientCloneSyncPatientsItem> SyncClones(long patNum) {
			return PatientCalls.WithEmailRule("",patNum,() => PatientCalls.PostPat<PatientCloneSync>(ApiOperations.SyncPatientClones,patNum)).Patients;
		}

		public static void BreakClones(long patNum) {
			List<long>? listPatNumsOld=Rows.ShownRecords.GetNums(ApiOperations.BreakPatientClones);
			PatientCalls.PostPat<ApiEmpty>(ApiOperations.BreakPatientClones,patNum,listPatNumsOld==null ? null : new BreakPatientClonesRequest { PatNumsOld=listPatNumsOld });
		}
	}
}
