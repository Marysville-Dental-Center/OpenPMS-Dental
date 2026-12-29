// READS-SETUP (docs/port-notes/READS-SETUP.md): what Merge Patients asks about each of the two patients before it merges: who it is, whether they have insurance or a discount plan, the family, and the patient's
// fields. Through the OpenPMS API two answers have it: who it is, when somebody is chosen, with the whole birth date (getPatientsToMerge, which writes the line of the security log itself), and the rest
// when the merge is asked for (getFamilyModule).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbPatField=OpenPmsDentalBusiness.PatField;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public sealed class PatientForMerge {
		private static readonly FamilyModuleParts _parts=FamilyModuleParts.Insurance|FamilyModuleParts.DiscountPlan|FamilyModuleParts.PatFields;
		///<summary>From GetShown whole, the birth date too. From Get the birth date can be left out: it is not for showing or comparing.</summary>
		public DbPatient PatientCur { get; private set; }=new DbPatient();
		public bool HasInsurance { get; private set; }
		public bool HasDiscountPlan { get; private set; }
		///<summary>How many move with a guarantor into the other family, the guarantor among them. 1 for anybody else.</summary>
		public int CountMoved { get; private set; }=1;
		public List<DbPatField> ListPatFields { get; private set; }=new List<DbPatField>();

		private PatientForMerge() { }

		///<summary>Throws ApiException.</summary>
		public static PatientForMerge Get(long patNum) {
			if(ApiRouting.IsReadRouted(ApiArea.Patients)) {
				return Read(patNum);
			}
			DbPatient? patient=OpenPmsDentalBusiness.Patients.GetPat(patNum);
			return new PatientForMerge {
				PatientCur=patient??new DbPatient(),
				HasInsurance=PatPlans.GetPatPlansForPat(patNum).Count>0,
				HasDiscountPlan=DiscountPlanSubs.HasDiscountPlan(patNum),
				CountMoved=patient!=null && patient.PatNum==patient.Guarantor ? OpenPmsDentalBusiness.Patients.GetFamily(patNum).ListPats.Length : 1,
				ListPatFields=PatFields.Refresh(patNum).ToList(),
			};
		}

		///<summary>For one of the two boxes of the window: only who it is, for the one that was chosen. Throws ApiException.</summary>
		public static PatientForMerge GetShown(long patNum) {
			return ApiRouting.IsReadRouted(ApiArea.Patients) ? ReadShown(patNum) : new PatientForMerge { PatientCur=OpenPmsDentalBusiness.Patients.GetPat(patNum) };
		}

		private static PatientForMerge ReadShown(long patNum) {
			PatientsToMerge patientsToMerge=SetupLists.SetupListCalls.Send<PatientsToMerge>(new ApiCall(ApiOperations.GetPatientsToMerge) {
				Query=new[] { KeyValuePair.Create("PatNums",patNum.ToString(CultureInfo.InvariantCulture)) } }).Value!;
			if(patientsToMerge.Patients==null || patientsToMerge.Patients.Count!=1 || patientsToMerge.Patients[0].PatNum!=patNum) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetPatientsToMerge.OperationId,"Patients");
			}
			PatientsToMergePatientsItem item=patientsToMerge.Patients[0];
			return new PatientForMerge { PatientCur=new DbPatient { PatNum=patNum,LName=item.LName??"",FName=item.FName??"",MiddleI=item.MiddleI??"",Preferred=item.Preferred??"",Title=item.Title??"",
				Birthdate=item.Birthdate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue } };
		}

		private static PatientForMerge Read(long patNum) {
			FamilyModuleQuestion familyModuleQuestion=new FamilyModuleQuestion(patNum,_parts);
			ApiCall apiCall=familyModuleQuestion.MakeCall();
			apiCall.IsBackground=true;//the patient's record is not opened
			FamilyModuleData familyModuleData=new FamilyModuleData(familyModuleQuestion,SetupLists.SetupListCalls.Send<JsonObject>(apiCall).Value!);
			FamilyModules.LoadData loadData=familyModuleData.LoadData;
			return new PatientForMerge {
				PatientCur=loadData.Pat,
				HasInsurance=loadData.ListPatPlans.Count>0 || familyModuleData.ListInsSubNumsToRepair.Count>0,
				HasDiscountPlan=loadData.DiscountPlanSub!=null,
				CountMoved=loadData.Pat.PatNum==loadData.Pat.Guarantor ? loadData.Fam.ListPats.Length : 1,
				ListPatFields=loadData.ArrPatFields.ToList(),
			};
		}

		///<summary>Both from GetShown: by the names and the birth dates.</summary>
		public bool IsSamePersonAs(PatientForMerge patientForMerge) {
			DbPatient patient=patientForMerge.PatientCur;
			return PatientCur.FName.Trim().ToLower()==patient.FName.Trim().ToLower() && PatientCur.LName.Trim().ToLower()==patient.LName.Trim().ToLower()
				&& PatientCur.Birthdate==patient.Birthdate;
		}

		///<summary>Why somebody who was chosen is not shown, for staff.</summary>
		public static string GetUserText(ApiException ex) {
			switch(ex.Code) {
				case "patient_deleted":
					return Lans.g("FormPatientMerge","This patient has been deleted.");
				case "clinic_restricted":
					return Lans.g("FormPatientMerge","This patient is assigned to a clinic that you are not authorized for.");
				case "audit_unavailable":
					return Lans.g("FormPatientMerge","The birth date can't be shown now, because the security log can't be written. Try again later.");
				default:
					return ex.Message;
			}
		}
	}
}
