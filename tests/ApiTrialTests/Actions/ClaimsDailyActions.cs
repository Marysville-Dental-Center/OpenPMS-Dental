// The claims area: what other windows do to claims and estimates every day (a procedure deleted, its fee changed, visits grouped, insurance history, carriers combined), with only the areas on that the
// released program has at the API: there these windows ask the claims area for its part, and with the procedures' area on they do not (docs/specs/claims-move-program.md, sections 4.4 and 4.6).
// And the sends of the OpenPMS API itself, as far as a trial can go: its service has no clearinghouse and no way out, so each is refused before anything goes. The direct side gets the same
// refusal from a made-up service.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using UnitTestsCore;
using static ApiTrialTests.Actions.ClaimsWindows;
using static ApiTrialTests.WindowParts;
using ApiClaims=OpenPmsDentalBusiness.Api.ApiClaims;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Clearinghouse=OpenPmsDentalBusiness.Clearinghouse;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace ApiTrialTests.Actions {
	public static class ClaimsDailyActions {
		private const string HISTORY="Example history";
		///<summary>What the trial's service answers to each send, and the made-up one of the direct side with it.</summary>
		private const string NO_CLEARINGHOUSE="The clearinghouse's evidence folder is not set on this server";

		public static readonly TrialAction[] Actions=new[] {
			#region Procedures
			new TrialAction("A planned procedure is deleted with its estimates",x => ArrangeWork(x,ProcStat.TP),AsReleased(x => {
				EditCrown(x,form => Press(form,"butDelete_Click"),"");
				x.Say("Estimates left",ClaimProcs.RefreshForProc(x.Keys["crown"]).Count);
			})) { Permission=EnumPermType.ProcDelete },
			new TrialAction("The fee of a planned procedure is changed, and its estimates with it",x => ArrangeWork(x,ProcStat.TP),AsReleased(x => {
				EditCrown(x,form => {
					Type(form,"textProcFee","900");
					Press(form,"textProcFee_Validating",form,new System.ComponentModel.CancelEventArgs());
				},"butSave_Click");
				SayEstimates(x);
			})) { Permission=EnumPermType.ProcEdit,User=TrialUser.Administrator,OpenToAnybody=new[] { "previewClaimEstimates","recomputeClaimEstimates","synchRecalls" } },//a module's right is enough for what follows from the work
			new TrialAction("The estimates of all procedures follow a benefit that was changed",x => {
				ArrangeWork(x,ProcStat.TP);
				DataCore.NonQ("UPDATE benefit SET Percent=80 WHERE BenefitType="+POut.Enum(InsBenefitType.CoInsurance)+" AND PlanNum="+POut.Long(x.Keys["plan"]));
			},AsReleased(x => {
				long patNum=x.Keys["patient"];
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patNum));
				List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
				List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
				OpenPmsDentalBusiness.Procedures.ComputeEstimatesForAll(patNum,ClaimProcs.Refresh(patNum),OpenPmsDentalBusiness.Procedures.Refresh(patNum),listInsPlans,listPatPlans,
					Benefits.Refresh(listPatPlans,listInsSubs),Patients.GetPat(patNum).Age,listInsSubs);
				SayEstimates(x);
			})) { Permission=EnumPermType.InsPlanEdit },
			new TrialAction("The fees of a visit change with its provider, and the second plan's claim that is not sent yet follows",x => {
				ArrangeClaimsOfTwoPlans(x);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				OdOptions.SetBool(ClaimFeeForSecondary.PREF_NAME,true,defaultValue:false);
				DataCore.NonQ("UPDATE procedurelog SET DateComplete='0001-01-01' WHERE PatNum="+POut.Long(patient.PatNum));//a fee stays as it is once the day of the work is over
				Procedure procedure=OpenPmsDentalBusiness.Procedures.GetOneProc(x.Keys["crown"],false);
				List<PatPlan> listPatPlans=PatPlans.Refresh(patient.PatNum);
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patient.PatNum));
				long feeSchedNum=FeeScheds.GetFeeSched(patient,InsPlans.RefreshForSubList(listInsSubs),listPatPlans,listInsSubs,procedure.ProvNum);
				foreach((string code,double amount) in new[] { (FILLING,210d),(CROWN,1300d) }) {
					DataCore.NonQ("DELETE FROM fee WHERE FeeSched="+POut.Long(feeSchedNum)+" AND CodeNum="+POut.Long(ProcedureCodes.GetCodeNum(code)));
					FeeT.CreateFee(feeSchedNum,ProcedureCodes.GetCodeNum(code),amount);
				}
				Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(-DAYS_AGO).AddHours(9),Rows.GetOperatory().OperatoryNum,procedure.ProvNum,
					clinicNum:Rows.CLINIC);
				x.Keys["visit"]=appointment.AptNum;
				DataCore.NonQ("UPDATE procedurelog SET AptNum="+POut.Long(appointment.AptNum)+" WHERE PatNum="+POut.Long(patient.PatNum));
			},AsReleased(x => {//as Appointments after a visit was moved to another provider and staff said Yes to the new fees (ControlAppt.contrApptPanel_ApptMoved)
				OpenPmsDentalBusiness.Procedures.SetProvidersInAppointment(Appointments.GetOneApt(x.Keys["visit"]),OpenPmsDentalBusiness.Procedures.GetProcsForSingle(x.Keys["visit"],false),true,
					new ProcFeeHelper(x.Keys["patient"]));
				SayClaims(x);
			})) { Permission=EnumPermType.AppointmentMove,User=TrialUser.Administrator },
			#endregion Procedures

			#region Visits that belong together
			new TrialAction("Two visits are made one group, and the claim of the first waits for the second",ArrangeSecondVisit,AsReleased(x => {
				ProcMultiVisits.CreateGroup(GetVisits(x));
				SayClaims(x);
			})) { Permission=EnumPermType.ChartModule },
			new TrialAction("The second visit of a group is done, and the claim may go",x => {
				ArrangeSecondVisit(x);
				ProcMultiVisits.CreateGroup(GetVisits(x));
				DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+POut.Enum(ProcStat.C)+" WHERE ProcNum="+POut.Long(x.Keys["crown"]));
			},AsReleased(x => {
				x.Say("Claims changed",ProcMultiVisits.UpdateGroupForProc(x.Keys["crown"],ProcStat.C).Count);
				SayClaims(x);
			})) { Permission=EnumPermType.ProcComplCreate },
			new TrialAction("A group of visits is taken apart, and the claim may go",x => {
				ArrangeSecondVisit(x);
				ProcMultiVisits.CreateGroup(GetVisits(x));
			},AsReleased(x => {
				DataTable dataTable=new DataTable();
				dataTable.Columns.Add("ProcNum");
				foreach(string key in new[] { "filling","crown" }) {
					dataTable.Rows.Add(POut.Long(x.Keys[key]));
				}
				using FormMultiVisitGroup formMultiVisitGroup=new FormMultiVisitGroup { ListDataRows=dataTable.Rows.Cast<DataRow>().ToList(),ListGridColumns=new List<GridColumn> { new GridColumn("Visit",100) },
					FuncBuildGridRow=dataRow => new GridRow("Visit") { Tag=dataRow },GridTitle="Visits" };
				Show(x,formMultiVisitGroup,form => Press(form,"butUngroup_Click"),"");
				SayClaims(x);
			})) { Permission=EnumPermType.ChartModule },
			#endregion Visits that belong together

			#region Insurance history
			new TrialAction("A date is entered in Insurance History",ArrangeHistory,AsReleased(x => SaveHistory(x,DateTime.Today.AddYears(-1)))) { Permission=EnumPermType.FamilyModule },
			new TrialAction("A date in Insurance History is changed",x => {
				ArrangeHistory(x);
				SaveHistory(x,DateTime.Today.AddYears(-1));
			},AsReleased(x => SaveHistory(x,DateTime.Today.AddYears(-1).AddDays(-7)))) { Permission=EnumPermType.ProcExistingEdit },
			#endregion Insurance history

			#region Plans and carriers
			new TrialAction("A subscriber is deleted with the estimates",x => ArrangeWork(x,ProcStat.TP),AsReleased(x => {
				InsSubs.Delete(x.Keys["inssub"]);
				x.Say("Estimates left",ClaimProcs.Refresh(x.Keys["patient"]).Count);
			})) { Permission=EnumPermType.InsPlanChangeSubsc,User=TrialUser.Administrator },
			new TrialAction("Two carriers are combined, one of them with a claim that was sent",x => {
				ArrangeClaim(x);
				x.Keys["carrier_into"]=CarrierT.CreateCarrier(CARRIER+" Kept").CarrierNum;
				Etranss.SetClaimSentOrPrinted(x.Keys["claim"],"W",x.Keys["patient"],0,EtransType.ClaimPrinted,0,0);
			},AsReleased(x => {
				Carriers.Combine(new List<long> { x.Keys["carrier"],x.Keys["carrier_into"] },x.Keys["carrier_into"]);
				x.Say("The transaction names the carrier that is kept",Etranss.GetHistoryOneClaim(x.Keys["claim"]).All(y => y.CarrierNum==x.Keys["carrier_into"]));
			})) { Permission=EnumPermType.InsCarrierCombine,User=TrialUser.Administrator },
			#endregion Plans and carriers

			#region Sent by the OpenPMS API
			//Not in Edit Claim: a message's words would be compared, and the program's are those of a made-up service, which say nothing.
			new TrialAction("A claim is sent through the OpenPMS API, which has no clearinghouse",ArrangeToSendByApi,WithoutClearinghouse(SendByApi))
				{ Permission=EnumPermType.ClaimSend,ChangesNothing="nothing goes without a clearinghouse, and the claim waits as before" },
			new TrialAction("A claim is sent again through the OpenPMS API, which has no clearinghouse",x => {
				ArrangeToSendByApi(x);
				SetSent(x.Keys["claim"],20);
			},WithoutClearinghouse(SendByApi)) { Permission=EnumPermType.ClaimSend,ChangesNothing="nothing goes without a clearinghouse, and the claim is sent as before" },
			new TrialAction("Retry in Claims to Send of a claim that the OpenPMS API never had",ArrangeToSendByApi,WithoutClearinghouse(x => {
				bool isRetried=OpenPmsApiClaimsToSend.RetryAndMarkSent(OpenPmsApiClearinghouse.CreateClient(),new ClaimRetry { DeliveryNum=1,ChannelFailed="Electronic",Attempts=1,
					Key=OpenPmsApiClaimsToSend.MakeRetryKey(1,"Electronic",1) },x.Keys["claim"],Security.CurUser.UserNum,out string message);
				x.Say("Retried",isRetried);
				x.Say("There is a reason",message!="");//the words are the service's own
				SayClaims(x);
			})) { Permission=EnumPermType.ClaimSend,ChangesNothing="nothing was ever handed to a payer in a trial, so there is no delivery to send again" },
			new TrialAction("The payer is asked for the benefits of a subscriber without an ID",x => {
				ArrangeToSendByApi(x);
				DataCore.NonQ("UPDATE inssub SET SubscriberID='' WHERE InsSubNum="+POut.Long(x.Keys["inssub"]));
			},WithoutClearinghouse(AskBenefits)) { Permission=EnumPermType.FamilyModule,ChangesNothing="the request lacks something and is not made" },
			#endregion Sent by the OpenPMS API
		}.Select(WithChangeBack).ToArray();

		#region Rows
		///<summary>The filling is done and on a claim; the crown is planned.</summary>
		private static void ArrangeSecondVisit(TrialContext trialContext) {
			ArrangeWork(trialContext);
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+POut.Enum(ProcStat.TP)+" WHERE ProcNum="+POut.Long(trialContext.Keys["crown"]));
			NewClaims(trialContext);
		}

		private static List<Procedure> GetVisits(TrialContext trialContext) {
			return new[] { "filling","crown" }.Select(x => OpenPmsDentalBusiness.Procedures.GetOneProc(trialContext.Keys[x],false)).ToList();
		}

		///<summary>With a line in the window for the filling: the start has none that a date can be entered in.</summary>
		private static void ArrangeHistory(TrialContext trialContext) {
			ArrangeWork(trialContext);
			if(!CodeGroups.GetExists(x => x.GroupName==HISTORY)) {
				CodeGroups.Insert(new CodeGroup { GroupName=HISTORY,ProcCodes=FILLING,HistProcCode=FILLING,ShowInHistory=true,IsHidden=true,ItemOrder=CodeGroups.GetCount() });
				CodeGroups.RefreshCache();
			}
		}

		internal static void ArrangeToSendByApi(TrialContext trialContext) {
			ClaimsSendActions.ArrangeToSend(trialContext);
			DataCore.NonQ("UPDATE clearinghouse SET CommBridge="+POut.Enum(EclaimsCommBridge.OpenPmsApi)+" WHERE ClearinghouseNum="+POut.Long(trialContext.Keys["clearinghouse"]));
			Clearinghouses.RefreshCache();
			SetPrefs((PrefName.ClearinghouseDefaultEligibility,POut.Long(trialContext.Keys["clearinghouse"])));
		}
		#endregion Rows

		#region What a click does
		///<summary>With the areas at the API that are there in every practice today, and the claims: the others are the program's own for this action. A direct side has none anyway.</summary>
		private static Action<TrialContext> AsReleased(Action<TrialContext> act) {
			return x => {
				Func<ApiArea,bool>? funcOld=ApiRouting.FuncIsRoutedOverride;
				ApiRouting.FuncIsRoutedOverride=y => (y==ApiArea.Claims || ApiRouting.AreasInThisBuild.Contains(y)) && funcOld!=null && funcOld(y);
				try {
					act(x);
				}
				finally {
					ApiRouting.FuncIsRoutedOverride=funcOld;
				}
			};
		}

		///<summary>The direct side is the program of before, which hands its batch to the API's clearinghouse part: a service of a few lines refuses there as the trial's does.</summary>
		internal static Action<TrialContext> WithoutClearinghouse(Action<TrialContext> act) {
			return x => {
				if(ApiClaims.IsClaimsAreaServed()) {
					act(x);
					return;
				}
				FieldInfo fieldInfo=typeof(OpenPmsApiClearinghouse).GetField("FuncGetSessionForTests",BindingFlags.Static|BindingFlags.NonPublic)??throw new MissingFieldException("FuncGetSessionForTests");
				ApiSession apiSession=DirectService.Open((method,path,body) => path.EndsWith("/capabilities",StringComparison.Ordinal) ? GetCapabilities() : throw new ArgumentException(NO_CLEARINGHOUSE));
				fieldInfo.SetValue(null,(Func<ApiSession>)(() => apiSession));
				try {
					act(x);
				}
				finally {
					fieldInfo.SetValue(null,null);
				}
			};
		}

		private static SystemCapabilities GetCapabilities() {
			return new SystemCapabilities { ApiVersion="1.0",Parts=new List<SystemPart> { new SystemPart { Enabled=true,Name="clearinghouse",Resources=new List<SystemPartResourcesItem> {
				new SystemPartResourcesItem { Path="/clearinghouse",Since="1.0",Operations=ClearinghouseApiClient.OperationIds.Concat(ClearinghouseApiClient.OperationIdsRetry).ToList() } } } } };
		}

		///<summary>Send, or Resend as the original for a claim that was sent: whether it went and whether there is a reason, whose words are the service's own.</summary>
		private static void SendByApi(TrialContext trialContext) {
			long claimNum=trialContext.Keys["claim"];
			List<string> listShown=new List<string>();
			bool isSent;
			if(ApiClaims.IsClaimsAreaServed() && Claims.GetClaim(claimNum).ClaimStatus=="S") {//the program's own Resend is a send
				isSent=ClaimsSendRouted.Resend(claimNum,false,listShown.Add);
			}
			else {
				Clearinghouse clearinghouse=Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(trialContext.Keys["clearinghouse"]),Rows.CLINIC);
				isSent=Eclaims.SendBatch(clearinghouse,Claims.GetQueueList(claimNum,Rows.CLINIC,0).ToList(),EnumClaimMedType.Dental,null,null,listShown.Add,false);
			}
			trialContext.Say("Sent",isSent);
			trialContext.Say("There is a reason",listShown.Any(x => x!=""));
			SayClaims(trialContext);
		}

		private static void EditCrown(TrialContext trialContext,Action<Form> action,string close) {
			long patNum=trialContext.Keys["patient"];
			using FormProcEdit formProcEdit=new FormProcEdit(OpenPmsDentalBusiness.Procedures.GetOneProc(trialContext.Keys["crown"],true),Patients.GetPat(patNum),Patients.GetFamily(patNum));
			Show(trialContext,formProcEdit,action,close);
		}

		private static void SayEstimates(TrialContext trialContext) {
			foreach(ClaimProc claimProc in ClaimProcs.Refresh(trialContext.Keys["patient"]).OrderBy(x => x.ProcNum).ThenBy(x => x.ClaimProcNum)) {
				trialContext.Say("Estimate",claimProc.Status+" "+Text(claimProc.InsEstTotal)+", "+claimProc.Percentage+" percent, write-off "+Text(claimProc.WriteOffEst));
			}
		}

		///<summary>As Insurance History saves the one line of the action: a new date, or another one for the date that is there.</summary>
		private static void SaveHistory(TrialContext trialContext,DateTime date) {
			InsSub insSub=InsSubs.GetOne(trialContext.Keys["inssub"]);
			InsHistCategory insHistCategory=InsHistCategories.GetAll().First(x => x.Description==HISTORY);
			Procedure? procedure=InsHistDates.GetProcsForInsSub(trialContext.Keys["patient"],insSub.InsSubNum,out List<ClaimProc> listClaimProcs).Find(x => x.ProcStatus==ProcStat.EO);
			List<string> listMessages=InsHistDates.ApplyActions(Patients.GetPat(trialContext.Keys["patient"]),insSub,new List<InsHistAction> { new InsHistAction { InsHistCategory=insHistCategory,
				ActionType=procedure==null ? InsHistActionType.Insert : InsHistActionType.ChangeDate,Procedure=procedure,DateNew=date } },listClaimProcs);
			trialContext.Say("Messages",string.Join("; ",listMessages));
		}

		///<summary>Get Electronic Benefits of Insurance Plan (FormInsPlan.butGetElectronic_Click) up to the answer. No payer is asked: see NO_CLEARINGHOUSE.</summary>
		private static void AskBenefits(TrialContext trialContext) {
			InsSub insSub=InsSubs.GetOne(trialContext.Keys["inssub"]);
			InsPlan insPlan=InsPlans.GetPlan(insSub.PlanNum,null);
			try {
				Etrans? etrans=x270Controller.RequestBenefits(Clearinghouses.OverrideFields(Clearinghouses.GetDefaultEligibility(),Rows.CLINIC),insPlan,trialContext.Keys["patient"],
					Carriers.GetCarrier(insPlan.CarrierNum),insSub,out string error);
				trialContext.Say("Answered",(etrans!=null)+" "+error);
			}
			catch(Exception ex) when(ex.GetType()==typeof(Exception) || ex is ApplicationException) {
				trialContext.Say("Refused",ex.Message);
			}
			trialContext.Say("Requests left",Etranss.GetList270ForPlan(trialContext.Keys["plan"],trialContext.Keys["inssub"]).Count);
		}
		#endregion What a click does
	}
}
