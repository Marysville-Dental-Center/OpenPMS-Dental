// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, S14): one member of an 834 enrollment file through the OpenPMS API: the patient (updatePatient, or createPatient
// for a new one), then the member's coverage in one request (importInsPlanMember). Which patient, plan and subscription are meant is decided as before; the API
// answers what became of each coverage, from which the import's counts and its lines for staff are made.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class EtransL {
		///<summary>Returns whether the member was imported. A member who is not, for want of a patient or because the API refused, is counted as skipped and stays in
		///the file. When the API does not answer, the rest of the file is left for another try (isStopped).</summary>
		private static bool ImportMemberRouted(Hx834_Tran hx834_Tran,Hx834_Member hx834_Member,List<PatientFor834Import> listPatients,bool doCreatePatient,
			bool doCreateEmployer,bool doDropExistingInsurance,ImportInsurancePlansReturnData returnData)
		{
			if(hx834_Member.Pat.PatNum==0) {
				//The patient may have been added by an earlier member of this file, or of another file imported together with it.
				List<PatientFor834Import> listMatches=PatientFor834Import.GetPatientLimitedsByNameAndBirthday(hx834_Member.Pat,listPatients);
				PatientFor834Import.FilterMatchingList(ref listMatches);
				if(listMatches.Count==1) {
					hx834_Member.Pat.PatNum=listMatches[0].PatNum;
				}
				if(listMatches.Count>1 || (listMatches.Count==0 && !doCreatePatient)) {
					returnData.skippedPatsCount++;
					return false;
				}
			}
			try {
				if(hx834_Member.Pat.PatNum==0) {
					CreateMemberRouted(hx834_Member,listPatients);
					returnData.createdPatsCount++;
				}
				else {
					Patient? patientDb=Patients.GetPat(hx834_Member.Pat.PatNum);
					if(patientDb==null) {
						return false;//gone since the preview; not counted, as before
					}
					hx834_Member.MergePatientIntoDbPatient(patientDb);
					returnData.updatedPatsCount++;
				}
				if(hx834_Member.IsEmailLeftOut) {
					returnData.emailsLeftOutCount++;
				}
				Employer? employer=doCreateEmployer ? GetOrCreateEmployer834(hx834_Member,returnData) : null;
				ImportCoverageRouted(hx834_Tran,hx834_Member,employer,doDropExistingInsurance,returnData);
				return true;
			}
			catch(ApiException ex) {
				returnData.skippedPatsCount++;
				returnData.listRefused.Add(hx834_Member.Pat.GetNameLF()+": "+InsuranceCalls.GetUserText(ex));
				returnData.isStopped=ex.Status<400 || ex.Status>=500;//else the next member can be fine
				return false;
			}
		}

		///<summary>The employer the file names for the member, by name, phone and address, or a new one; null when it names none. Only the member's plan uses it, so it is
		///called once the member's patient is saved (api-insurance-setup.md, bug 73): a member who is skipped or refused leaves no employer behind. When only the coverage
		///is refused, the employer stays, as the patient does: the member stays in the file, and the next import finds both.</summary>
		private static Employer? GetOrCreateEmployer834(Hx834_Member hx834_Member,ImportInsurancePlansReturnData returnData) {
			Hx834_Employer? hx834_Employer=hx834_Member.ListMemberEmployers.FirstOrDefault();
			string name=hx834_Employer?.MemberEmployer?.GetNameLF()??"";
			if(name=="") {
				return null;
			}
			string phone=hx834_Employer!.MemberEmployerCommunicationsNumbers?.CommunicationNumber1??"";
			string address=hx834_Employer.MemberEmployerStreetAddress?.AddressInformation1??"";
			string ToDigits(string text) => Regex.Replace(text,"[^0-9]","");
			if(!returnData.dictEmployers.TryGetValue(name,out List<Employer>? listEmployers)) {
				listEmployers=Employers.GetAllByName(name);
				returnData.dictEmployers[name]=listEmployers;
			}
			Employer? employer=listEmployers.Find(x => ToDigits(x.Phone)==ToDigits(phone) && x.Address==address);
			if(employer!=null) {
				return employer;
			}
			employer=new Employer { EmpName=name,Phone=phone,Address=address,City=hx834_Employer.MemberEmployerCityStateZipCode?.CityName??"",
				State=hx834_Employer.MemberEmployerCityStateZipCode?.StateOrProvinceCode??"",Zip=hx834_Employer.MemberEmployerCityStateZipCode?.PostalCode??"" };
			Employers.InsertFromImport834(employer);
			Employers.RefreshCache();
			listEmployers.Add(employer);
			returnData.createdEmployerCount++;
			return employer;
		}

		///<summary>A new patient as the import always made one: status Patient, the clinic's billing type, the practice's provider unless one has to be chosen.</summary>
		private static void CreateMemberRouted(Hx834_Member hx834_Member,List<PatientFor834Import> listPatients) {
			Patient patient=hx834_Member.Pat;
			hx834_Member.IsEmailLeftOut=PatientEmailRule.KeepEmailIfTaken(patient,"");
			patient.PatStatus=PatientStatus.Patient;
			patient.BillingType=PIn.Long(ClinicPrefs.GetPrefValue(PrefName.PracticeDefaultBillType,Clinics.ClinicNum));
			if(!PrefC.GetBool(PrefName.PriProvDefaultToSelectProv)) {
				patient.PriProv=Providers.GetDefaultProvider().ProvNum;
			}
			patient.ClinicNum=Clinics.ClinicNum;
			ImportCalls.CreatePatient(patient);
			PatientFor834Import patientFor834Import=new PatientFor834Import(patient);
			int index=listPatients.BinarySearch(patientFor834Import);//keeps the list sorted
			listPatients.Insert(index<0 ? ~index : index,patientFor834Import);
		}

		private static void ImportCoverageRouted(Hx834_Tran hx834_Tran,Hx834_Member hx834_Member,Employer? employer,bool doDropExistingInsurance,
			ImportInsurancePlansReturnData returnData)
		{
			if(hx834_Member.ListHealthCoverage.Count==0 && !doDropExistingInsurance) {
				return;
			}
			ImportInsPlanMemberRequest request=new ImportInsPlanMemberRequest { PatNum=hx834_Member.Pat.PatNum,CarrierName=hx834_Tran.Payer.Name,
				TIN=hx834_Tran.Payer.IdentificationCode??"",SubscriberID=hx834_Member.SubscriberId??"",GroupNum=hx834_Member.GroupNum??"",
				Relationship=hx834_Member.PlanRelat.ToString(),ReleaseInfo=hx834_Member.IsReleaseInfo,DropOthers=doDropExistingInsurance };
			request.MedicarePart=hx834_Member.InsFiling?.EclaimCode switch { "MA" => "A","MB" => "B",_ => null };
			if(employer!=null) {
				request.EmployerNum=employer.EmployerNum;
			}
			request.Coverages=hx834_Member.ListHealthCoverage.Select(x => new ImportInsPlanMemberRequestCoveragesItem { DateEffective=InsuranceCalls.ToDay(x.DateEffective),
				DateTerm=InsuranceCalls.ToDay(x.DateTerm),IsDropped=x.HealthCoverage.MaintenanceTypeCode=="002" }).ToList();
			InsPlanMemberImport insPlanMemberImport=ImportCalls.ImportMember(request);
			if(insPlanMemberImport.IsCarrierCreated) {
				returnData.createdCarrierCount++;
				DataValid.SetInvalidNoSignal(InvalidType.Carriers);
			}
			foreach(InsPlanMemberCoverage insPlanMemberCoverage in insPlanMemberImport.Coverages) {
				switch(insPlanMemberCoverage.Result) {
					case "Written":
						Count(insPlanMemberCoverage.IsPlanCreated,ref returnData.createdInsPlanCount,ref returnData.updatedInsPlanCount);
						Count(insPlanMemberCoverage.IsInsSubCreated,ref returnData.createdInsSubCount,ref returnData.updatedInsSubCount);
						Count(insPlanMemberCoverage.IsPatPlanCreated,ref returnData.createdPatPlanCount,ref returnData.updatedPatPlanCount);
						break;
					case "Dropped":
						returnData.droppedPatPlanCount++;
						break;
					case "PlanDiffers":
						string contradiction=hx834_Member.Pat.GetNameLF()+", "+hx834_Tran.Payer.Name+": "+GetDifferences(insPlanMemberCoverage,insPlanMemberImport.CarrierNum,
							hx834_Member,employer);
						if(!returnData.listContradictions.Contains(contradiction)) {//once for two coverages of one member
							returnData.listContradictions.Add(contradiction);
						}
						break;
				}
			}
			returnData.droppedPatPlanCount+=insPlanMemberImport.DroppedPatPlanNums.Count;
		}

		private static void Count(bool isCreated,ref int countCreated,ref int countUpdated) {
			if(isCreated) {
				countCreated++;
				return;
			}
			countUpdated++;
		}

		///<summary>In what the file differs from the plan, each with both values, as GetContradictions834 words it; without the values when the plan is gone or a value
		///has no name here.</summary>
		private static string GetDifferences(InsPlanMemberCoverage insPlanMemberCoverage,long carrierNum,Hx834_Member hx834_Member,Employer? employer) {
			InsPlan? insPlan=InsPlans.GetPlan(insPlanMemberCoverage.PlanNum??0,null);
			List<string> listTexts=new List<string>();
			if(insPlan!=null) {
				InsPlan insPlanFile=InsertOrUpdateInsPlan(null,hx834_Member,new Carrier { CarrierNum=carrierNum },employer,isInsertAllowed:false,doCreateEmployer:employer!=null);
				listTexts=GetContradictions834(insPlan,insPlanFile);
			}
			if(listTexts.Count<insPlanMemberCoverage.Differs.Count) {
				listTexts=insPlanMemberCoverage.Differs.Select(x => Lan.g("FormEtrans834Preview",x switch { "GroupNum" => "group number","FilingCode" => "filing code",
					"EmployerNum" => "employer",_ => x })).ToList();
			}
			return string.Join("; ",listTexts);
		}
	}
}
