// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, S4, S5, S11, S12 and 3.4): subscriptions and patients' coverage outside Edit Insurance Plan, through the OpenPMS
// API: dropped, deleted, added for a family, copied to a clone, repaired. The API moves the other coverage up, writes the logs, and brings the estimates, the
// appointments and patient.HasIns up to date.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	///<summary>Insurance for one or more patients of a family (coverPatients): a plan and subscription, found or made, and who is covered by it.</summary>
	public sealed class CoverRequest {
		///<summary>"Sheet" or "AddFamily".</summary>
		public string Source="Sheet";
		///<summary>The plan; 0 for a new one of the carrier (its number, or name and phone), employer and group.</summary>
		public long PlanNum;
		public long CarrierNum;
		public string CarrierName="";
		public string CarrierPhone="";
		public string EmployerName="";
		public string GroupName="";
		public string GroupNum="";
		public long Subscriber;
		///<summary>A subscription the subscriber has to PlanNum; 0 for the last they have, else a new one.</summary>
		public long InsSubNum;
		public string SubscriberID="";
		public List<CoverPatient> ListPatients=new List<CoverPatient>();
	}

	public static class CoverageCalls {
		public const string SourceSheet="Sheet";
		public const string SourceAddFamily="AddFamily";

		///<summary>Drops a coverage. Refused with the API's words when the patient has a claim for the plan dated today.</summary>
		public static void Drop(long patPlanNum) {
			InsuranceCalls.Delete<PatPlan>(patPlanNum);
		}

		///<summary>Saves what differs from the coverage as it is stored: only for one that was read just before.</summary>
		public static void Update(PatPlan patPlan) {
			InsuranceCalls.Rows<PatPlan>().Update(patPlan);
		}

		///<summary>Saves what a window changed since it read the coverage, whatever else was changed in it since: the orthodontic fee and next claim date (ChangedFields.Save).</summary>
		public static void Update(PatPlan patPlan,PatPlan patPlanOld) {
			ChangedFields.SaveRow(patPlan,patPlanOld,"coverage");
		}

		///<summary>Deletes a subscription with every coverage of it. patNum: whose window it was, for the audit trail; 0 for none. Throws ApplicationException when something
		///refers to it.</summary>
		public static void DeleteSubscription(long insSubNum,long patNum) {
			InsuranceCalls.Refusing(() => InsuranceCalls.Delete<InsSub>(insSubNum,GetWindowOf(patNum)));
		}

		///<summary>Deletes a plan, with its only subscription. patNum: whose window it was, for the audit trail; 0 from the list of plans. Throws ApplicationException when
		///something refers to it.</summary>
		public static void DeletePlan(long planNum,long patNum) {
			InsuranceCalls.Refusing(() => InsuranceCalls.Delete<InsPlan>(planNum,GetWindowOf(patNum)));
		}

		private static KeyValuePair<string,string>[] GetWindowOf(long patNum) {
			return new[] { new KeyValuePair<string,string>(nameof(Patient.PatNum),InsuranceCalls.ToText(patNum)) };
		}

		///<summary>A subscription whose plan is gone is deleted, or put on a plan of UNKNOWN CARRIER. The program does this while it reads: with the API away it is
		///left as it is, for the next read.</summary>
		public static void Repair(long insSubNum) {
			try {
				if(InsuranceCalls.IsRouted()) {
					InsuranceCalls.Post<InsSubRepair>(ApiOperations.RepairInsSubPlan,null,nameof(InsSub.InsSubNum),insSubNum);
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-INS: the repair of subscription "+InsuranceCalls.ToText(insSubNum)+" (its plan is gone) waits: "+ex.ToLogLine());
			}
		}

		///<summary>The coverage of a clone made the same as the patient's. The lines are for staff.</summary>
		public static PatientClonePatPlanChanges CopyToClone(long patNum,long patNumClone) {
			JsonObject jsonObject=InsuranceCalls.Post<JsonObject>(ApiOperations.CopyCoverageToClone,new JsonObject { ["PatNum"]=patNum,["PatNumClone"]=patNumClone });
			return new PatientClonePatPlanChanges { PatPlansChanged=(bool?)jsonObject["Changed"]??false,
				StrDataUpdated=string.Concat((jsonObject["Lines"] as JsonArray??new JsonArray()).Select(x => (string?)x+"\r\n")) };
		}

		///<summary>The super family guarantor's primary insurance for each member of a family who does not have it. Returns the coverage made for members without a
		///member ID, for Edit Insurance Plan to complete.</summary>
		public static List<long> AddSuperFamilyInsurance(long guarantor) {
			JsonObject jsonObject=InsuranceCalls.Post<JsonObject>(ApiOperations.AddSuperFamilyInsurance,new JsonObject { ["Guarantor"]=guarantor });
			List<long> listPatNums=(jsonObject["PatNumsNeedingID"] as JsonArray??new JsonArray()).Select(x => SetupListsApi.GetLong(x)).ToList();
			return (jsonObject["Added"] as JsonArray??new JsonArray()).Where(x => listPatNums.Contains(SetupListsApi.GetLong(x?["PatNum"])))
				.Select(x => SetupListsApi.GetLong(x?["PatPlanNum"])).ToList();
		}

		///<summary>Insurance from an imported sheet, or of Add Family. saved: what stands for the import, so that a second try adds nothing twice.</summary>
		public static CoverResult Cover(object saved,CoverRequest request) {
			CoverPatientsRequest coverPatientsRequest=new CoverPatientsRequest { Source=request.Source,PlanNum=SetupListCalls.ToKey(request.PlanNum),Subscriber=request.Subscriber,
				InsSubNum=SetupListCalls.ToKey(request.InsSubNum),SubscriberID=request.SubscriberID,Patients=request.ListPatients };
			if(request.PlanNum==0) {
				coverPatientsRequest.NewPlan=new CoverNewPlan { CarrierNum=SetupListCalls.ToKey(request.CarrierNum),CarrierName=request.CarrierName,
					CarrierPhone=request.CarrierPhone,EmployerName=TextFit.Start(request.EmployerName,ColumnWidths.Get<Employer>(nameof(Employer.EmpName))),GroupName=InsPlans.FitGroupName(request.GroupName),
					GroupNum=InsPlans.FitGroupNum(request.GroupNum) };
			}
			return InsuranceCalls.Save<CoverResult>(saved,ApiOperations.CoverPatients,coverPatientsRequest,"",isCreating:true);
		}
	}
}
