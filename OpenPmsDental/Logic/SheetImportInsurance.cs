// BUGS-INSURANCE (docs/port-notes/BUGS-INSURANCE.md): the questions of importing insurance from a sheet, for a plan picked from the list whose
// values differ from the sheet's, and what is written for the answers. Nothing is written before the last answer, so Cancel leaves nothing behind
// and No (a new plan) does not leave a subscription to the plan picked.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	///<summary>The insurance of one sheet as imported: the values of its rows, the plan picked, and the answers.</summary>
	public class SheetImportInsurance {
		public long CarrierNum;
		public string EmployerName="";
		public long SubscriberPatNum;
		public string SubscriberID="";
		///<summary>Null when the sheet does not have the field.</summary>
		public string? GroupName;
		public string? GroupNum;
		///<summary>The plan picked from the list; PlanNum 0 for a new plan.</summary>
		public InsPlan InsPlanPicked=new InsPlan();
		///<summary>A new plan is made with the sheet's values. Set by Ask.</summary>
		public bool IsPlanNew { get; private set; }
		///<summary>The subscriber's subscription to the plan picked; InsSubNum 0 when there is none yet.</summary>
		private InsSub? _insSubPicked;

		///<summary>Asks about each value that differs between the plan picked and the sheet. Yes keeps the plan's value, No makes a new plan. False when
		///the user cancels. Writes nothing.</summary>
		public bool Ask(Func<string,DialogResult> funcAsk) {
			IsPlanNew=InsPlanPicked.PlanNum==0;
			if(IsPlanNew) {
				return true;
			}
			_insSubPicked=InsSubs.GetListForSubscriber(SubscriberPatNum).FindLast(x => x.PlanNum==InsPlanPicked.PlanNum)
				??GetNewInsSub(InsPlanPicked.PlanNum);
			List<string> listDifferent=new List<string>();
			if(InsPlanPicked.CarrierNum!=CarrierNum) {
				listDifferent.Add("carrier");
			}
			if(EmployerName.Trim()!="" && (InsPlanPicked.EmployerNum==0 || InsPlanPicked.EmployerNum!=GetEmployerNumFound())) {
				listDifferent.Add("employer");
			}
			if(_insSubPicked.SubscriberID!=SubscriberID) {
				listDifferent.Add("subscriber id");
			}
			if(GroupName!=null && InsPlanPicked.GroupName!=InsPlans.FitGroupName(GroupName)) {
				listDifferent.Add("group name");
			}
			if(GroupNum!=null && InsPlanPicked.GroupNum!=InsPlans.FitGroupNum(GroupNum)) {
				listDifferent.Add("group num");
			}
			for(int i=0;i<listDifferent.Count;i++) {
				DialogResult dialogResult=funcAsk(listDifferent[i]);
				if(dialogResult==DialogResult.Cancel) {
					return false;
				}
				if(dialogResult==DialogResult.No) {
					IsPlanNew=true;
					return true;
				}
			}
			return true;
		}

		///<summary>The employer of the sheet, made when there is none of that name, or 0 when the sheet names none. Only a new plan has it.</summary>
		public long GetEmployerNumForNewPlan() {
			return EmployerName.Trim()=="" ? 0 : Employers.GetEmployerNum(EmployerName);
		}

		///<summary>The subscription to attach the patient to: the subscriber's own to the plan picked, else a new one, written now. planNum: the plan picked,
		///or the new plan just made.</summary>
		public long SaveInsSub(long planNum) {
			if(!IsPlanNew && _insSubPicked!=null && _insSubPicked.InsSubNum!=0) {
				return _insSubPicked.InsSubNum;
			}
			return InsSubs.Insert(GetNewInsSub(planNum));
		}

		///<summary>After the patient's coverage changed: the estimates, HasIns and the plans of the appointments.</summary>
		public static void UpdateForNewCoverage(Patient patient,Family family) {
			List<ClaimProc> listClaimProcs=ClaimProcs.Refresh(patient.PatNum);
			List<Procedure> listProcedures=Procedures.Refresh(patient.PatNum);
			List<PatPlan> listPatPlans=PatPlans.Refresh(patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<Benefit> listBenefits=Benefits.Refresh(listPatPlans,listInsSubs);
			Procedures.ComputeEstimatesForAll(patient.PatNum,listClaimProcs,listProcedures,listInsPlans,listPatPlans,listBenefits,patient.Age,listInsSubs);
			Patients.SetHasIns(patient.PatNum);
			AppointmentL.TrySave(null,() => Appointments.UpdateInsPlansForPat(patient.PatNum));//api-insurance-setup.md, bug 48
		}

		///<summary>MA-ROUTE-INS: the same through the OpenPMS API, with the coverage it makes, in one request: the subscription found, else a new one; a new plan with
		///the sheet's values. patPlanNumReplaced: the patient's coverage at that position, 0 for none.</summary>
		public CoverRequest GetRequest(long patNum,Relat relationship,int ordinal,long patPlanNumReplaced) {
			CoverRequest coverRequest=new CoverRequest { Source=CoverageCalls.SourceSheet,Subscriber=SubscriberPatNum,SubscriberID=SubscriberID };
			if(IsPlanNew) {
				coverRequest.CarrierNum=CarrierNum;
				coverRequest.EmployerName=EmployerName.Trim();
				coverRequest.GroupName=GroupName??"";
				coverRequest.GroupNum=GroupNum??"";
			}
			else {
				coverRequest.PlanNum=InsPlanPicked.PlanNum;
				coverRequest.InsSubNum=_insSubPicked?.InsSubNum??0;
			}
			coverRequest.ListPatients.Add(new OpenPmsDentalBusiness.Api.CoverPatient { PatNum=patNum,Relationship=relationship.ToString(),Ordinal=ordinal,
				ReplacesPatPlanNum=patPlanNumReplaced==0 ? (long?)null : patPlanNumReplaced });
			return coverRequest;
		}

		private long GetEmployerNumFound() {
			return Employers.GetByName(EmployerName)?.EmployerNum??0;
		}

		private InsSub GetNewInsSub(long planNum) {
			InsSub insSub=new InsSub();
			insSub.PlanNum=planNum;
			insSub.Subscriber=SubscriberPatNum;
			insSub.SubscriberID=SubscriberID;
			insSub.ReleaseInfo=true;
			insSub.AssignBen=PrefC.GetBool(PrefName.InsDefaultAssignBen);
			return insSub;
		}
	}
}
