using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness {
	public class FamilyModules {

		///<summary>Gets the data necessary to load the Family Module.</summary>
		public static LoadData GetLoadData(long patNum,bool doCreateSecLog) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<LoadData>(MethodBase.GetCurrentMethod(),patNum,doCreateSecLog);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {//READS-S3
				return Api.PatientsArea.FamilyModuleReads.GetLoadData(patNum,doCreateSecLog);
			}
			LoadData data=new LoadData();
			data.Fam=Patients.GetFamily(patNum);
			data.Pat=data.Fam.GetPatient(patNum);
			data.ListPatPlans=PatPlans.Refresh(patNum);
			if(!PatPlans.IsPatPlanListValid(data.ListPatPlans)) {//PatPlans had invalid references and need to be refreshed.
				data.ListPatPlans=PatPlans.Refresh(patNum);
			}
			data.PatNote=PatientNotes.Refresh(patNum,data.Pat.Guarantor);
			data.DiscountPlanSub=DiscountPlanSubs.GetSubForPat(patNum);
			data.ListInsSubs=InsSubs.RefreshForFam(data.Fam);
			data.ListInsPlans=InsPlans.RefreshForSubList(data.ListInsSubs);
			data.ListBenefits=Benefits.Refresh(data.ListPatPlans,data.ListInsSubs);
			data.ListRecalls=Recalls.GetList(data.Fam.ListPats.Select(x => x.PatNum).ToList());
			data.ArrPatFields=PatFields.Refresh(patNum);
			data.SuperFamilyMembers=Patients.GetBySuperFamily(data.Pat.SuperFamily);
			data.SuperFamilyGuarantors=Patients.GetSuperFamilyGuarantors(data.Pat.SuperFamily);
			List<long> listPatNumsSuperFam=data.SuperFamilyMembers.ConvertAll(x=>x.PatNum).Distinct().ToList();
			data.ListPatFieldsSuperFam=PatFields.GetPatFieldsForSuperFam(listPatNumsSuperFam);
			data.ListPatientsClones=PatientLinks.GetPatientsLinked(patNum);
			List<long> listPatNums=data.ListPatientsClones.Select(x=>x.PatNum).ToList();
			data.ListDefLinksSpecialty=DefLinks.GetForPatsAndType(listPatNums);
			data.PatPict=Documents.GetPatPictFromDb(patNum);
			data.HasPatPict=(data.PatPict==null ? YN.No : YN.Yes);
			List<DisplayField> listDisplayFields=DisplayFields.GetForCategory(DisplayFieldCategory.PatientInformation);
			foreach(DisplayField field in listDisplayFields) {
				switch(field.InternalName) {
					case "Guardians":
						data.ListGuardians=Guardians.Refresh(patNum);
						break;
					case "Pat Restrictions":
						data.ListPatRestricts=PatRestrictions.GetAllForPat(patNum);
						break;
					case "Payor Types":
						data.PayorTypeDesc=PayorTypes.GetCurrentDescription(patNum);
						break;
					case "Referrals":
						data.ListRefAttaches=RefAttaches.Refresh(patNum);
						break;
					case "ResponsParty":
						if(data.Pat.ResponsParty!=0) {
							data.ResponsibleParty=Patients.GetLim(data.Pat.ResponsParty);
						}
						break;
				}
			}
			if(data.DiscountPlanSub!=null) {
				data.DiscountPlan=DiscountPlans.GetPlan(data.DiscountPlanSub.DiscountPlanNum);
			}
			//always check immediate family for patientlinks, regardless of if they are in the super family or not.
			data.ListMergeLinks=PatientLinks.GetLinks(data.Fam.ListPats.Select(x => x.PatNum).ToList(),PatientLinkType.Merge);
			//If there is a super family, include those patientlink records as well.
			if(data.SuperFamilyMembers!=null && data.SuperFamilyMembers.Count>0) {
				//Need to include super family merge links to identify patients that were merged.
				data.ListMergeLinks.AddRange(PatientLinks.GetLinks(data.SuperFamilyMembers.Select(x => x.PatNum).ToList(),PatientLinkType.Merge));
			}
			if(doCreateSecLog) {
				SecurityLogs.MakeLogEntry(EnumPermType.FamilyModule,patNum,"");
			}
			return data;
		}

		///<summary>All the data necessary to load the Family Module.</summary>
		[Serializable]
		public class LoadData {
			public Family Fam;
			public Patient Pat;
			public PatientNote PatNote;
			public List<InsSub> ListInsSubs;
			public List<InsPlan> ListInsPlans;
			public List<PatPlan> ListPatPlans;
			public List<Benefit> ListBenefits;
			public List<DefLink> ListDefLinksSpecialty;
			public List<Recall> ListRecalls;
			public PatField[] ArrPatFields;
			public List<Patient> ListPatientsClones;
			public List<Patient> SuperFamilyMembers;
			public List<Patient> SuperFamilyGuarantors;
			///<summary>A list of PatFields for all guarantors in a superfamily, but only the ones that show in the superfamily grid.</summary>
			public List<PatField> ListPatFieldsSuperFam;
			public SerializableDictionary<Patient,Def> DictCloneSpecialities;
			public Document PatPict;
			///<summary>Is yes if we have retrieved the PatPict from the db. No if we have tried but PatPict is null. Unknown if we have not attempted
			///to retrieve the PatPict.</summary>
			public YN HasPatPict;
			public string PayorTypeDesc;
			public List<RefAttach> ListRefAttaches;
			public List<Guardian> ListGuardians;
			public List<PatRestriction> ListPatRestricts;
			public DiscountPlan DiscountPlan;
			///<summary>Only has the fields from Patients.GetLim.</summary>
			public Patient ResponsibleParty;
			public List<PatientLink> ListMergeLinks;
			public DiscountPlanSub DiscountPlanSub;
			#region Only from the OpenPMS API (READS-S3); null when the module reads it itself
			///<summary>By ordinal.</summary>
			public List<InsPending> ListInsPendings;
			///<summary>The dates of the Insurance History rows that have any.</summary>
			public List<InsHistDatesRow> ListInsHistDates;
			///<summary>MinValue: none.</summary>
			public DateTime? DischargeDate;
			///<summary>Names only: those outside the family whom the screen names, as a subscriber, a guardian, the responsible party or the head of the super family.</summary>
			public List<Patient> ListPatientsOther;
			///<summary>One for each member of the family. A birth date can be hidden from the user, who sees the age all the same.</summary>
			public List<MemberAge> ListAges;
			///<summary>Of the plans in ListInsPlans.</summary>
			public List<Carrier> ListCarriers;
			public List<Employer> ListEmployers;
			#endregion

			///<summary>Somebody whom the screen names: of the family, else of the others in the answer, else from the database. Never null: without a name when the patient is gone.</summary>
			public Patient GetPatientNamed(long patNum) {
				Patient patient=Fam.GetPatient(patNum);
				if(patient!=null) {
					return patient;
				}
				return ListPatientsOther==null ? Family.GetLim(patNum) : ListPatientsOther.Find(x => x.PatNum==patNum)??new Patient();
			}

			///<summary>As PatientLogic.DateToAgeString says it.</summary>
			public string GetAgeText(Patient patient) {
				if(ListAges==null) {
					return PatientLogic.DateToAgeString(patient.Birthdate,patient.DateTimeDeceased);
				}
				MemberAge memberAge=ListAges.Find(x => x.PatNum==patient.PatNum);
				return memberAge==null || memberAge.Years<0 ? "" : PatientLogic.GetAgeText(memberAge.Years,memberAge.Months);
			}

			///<summary>There is a birth date, and the answer is without it.</summary>
			public bool IsBirthdateLeftOut(Patient patient) {
				return (!patient.IsBirthdateTold || patient.Birthdate.Year<1880) && ListAges!=null && ListAges.Exists(x => x.PatNum==patient.PatNum && x.Years>=0);
			}

			///<summary>As InsHistDates.GetDatesText; "" for a row without a date.</summary>
			public string GetInsHistText(long patPlanNum,string key) {
				InsHistDatesRow insHistDatesRow=ListInsHistDates.Find(x => x.PatPlanNum==patPlanNum && x.Key==key);
				return insHistDatesRow==null ? "" : string.Join(", ",insHistDatesRow.ListDates.Select(x => x.ToShortDateString()));
			}

			public string GetEmployerName(long employerNum) {
				return ListEmployers==null ? Employers.GetName(employerNum) : ListEmployers.Find(x => x.EmployerNum==employerNum)?.EmpName??"";
			}

			public string GetCarrierName(InsPlan insPlan) {
				return ListCarriers==null ? Carriers.GetCarrier(insPlan.CarrierNum).CarrierName : ListCarriers.Find(x => x.CarrierNum==insPlan.CarrierNum)?.CarrierName??"";
			}
		}

		[Serializable]
		public class MemberAge {
			public long PatNum;
			///<summary>-1: none.</summary>
			public int Years;
			public int Months;
		}

		///<summary>One row of Insurance History for one coverage.</summary>
		[Serializable]
		public class InsHistDatesRow {
			public long PatPlanNum;
			///<summary>InsHistCategory.Key</summary>
			public string Key;
			///<summary>The last and the one before it.</summary>
			public List<DateTime> ListDates;
		}
	}
}
