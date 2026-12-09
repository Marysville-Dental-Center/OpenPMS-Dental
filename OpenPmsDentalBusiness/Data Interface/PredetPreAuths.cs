// PREDET-2 (docs/specs/predetermination-decision.md, section 3): the predeterminations the program makes and sends by itself once the provider
// said yes. One preauthorization per patient for the primary plan's ticked procedures not yet in one (PredetLogic.GetPlan), made with the
// PreAuthorization button's rows (PreAuthClaims.Create) without opening Edit Claim, then sent at once as an 837, as Send Claims would send that one
// claim (Eclaims.SendBatch, automatic). A check that would stop the button or Send Claims leaves the procedure ticked and raises an alert (the
// Alerts menu, AlertType.PredeterminationNotSent) with the reason; the program tries again the next time the patient's Treatment Plan is read.
// Withdraw files a task: a sent predetermination is withdrawn with the payer by a person. The log gets numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDentalBusiness {
	///<summary>What one run for a patient did.</summary>
	public sealed class PredetRunResult {
		public List<long> ListClaimNumsCreated { get; }=new List<long>();
		public List<long> ListClaimNumsSent { get; }=new List<long>();
		///<summary>Each reason nothing was made or sent, as the alert says it.</summary>
		public List<string> ListProblems { get; }=new List<string>();

		public bool IsChanged {
			get {
				return ListClaimNumsCreated.Count>0 || ListClaimNumsSent.Count>0;
			}
		}
	}

	public static class PredetPreAuths {
		public const string ALERT_DESCRIPTION_START="Predetermination not sent";

		#region Run
		///<summary>Makes and sends the patient's predeterminations (design section 3): the plan from the API's states (listStates) and the procedures the
		///provider asked for again after their estimate lapsed (listProcNumsRenewed), then each new preauthorization made and each unsent one sent.
		///Every problem raises an alert. Needs the database; runs on the thread that calls it.</summary>
		public static PredetRunResult Run(long patNum,List<WorkflowPredetermination> listStates,List<long> listProcNumsRenewed) {
			Meth.NoCheckMiddleTierRole();
			PredetRunResult predetRunResult=new PredetRunResult();
			Patient? patient=Patients.GetPat(patNum);
			if(patient==null) {
				return predetRunResult;
			}
			List<long> listProcNumsWanted=listStates.Where(x => x.State==PredetLogic.STATE_WAITING).Select(x => x.ProcNum).Union(listProcNumsRenewed).ToList();
			if(listProcNumsWanted.Count==0) {
				return predetRunResult;
			}
			Family family=Patients.GetFamily(patNum);
			List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
			PatPlan? patPlanPrimary=PredetLogic.GetPrimary(listPatPlans,patNum);
			long planNumPrimary=0;
			if(patPlanPrimary!=null) {
				InsSub? insSub=InsSubs.GetOne(patPlanPrimary.InsSubNum);
				planNumPrimary=insSub?.PlanNum??0;
			}
			List<Procedure> listProcedures=Procedures.GetManyProc(listProcNumsWanted,false).FindAll(x => x.PatNum==patNum);
			List<ClaimProc> listClaimProcs=ClaimProcs.Refresh(patNum);
			List<long> listClaimNums=listClaimProcs.Where(x => x.Status==ClaimProcStatus.Preauth && x.ClaimNum!=0).Select(x => x.ClaimNum).Distinct().ToList();
			List<Claim> listClaims=Claims.GetClaimsFromClaimNums(listClaimNums);
			PredetPlan predetPlan=PredetLogic.GetPlan(listStates,listProcNumsRenewed,listProcedures,patPlanPrimary,planNumPrimary,listClaimProcs,listClaims);
			if(predetPlan.Reason!="") {
				AddProblem(predetRunResult,patient,predetPlan.Reason);
				return predetRunResult;
			}
			List<long> listClaimNumsToSend=new List<long>(predetPlan.ListClaimNumsToSend);
			if(predetPlan.ListProcNumsToCreate.Count>0) {
				PreAuthClaimResult preAuthClaimResult=PreAuthClaims.Create(patient,family,predetPlan.ListProcNumsToCreate,predetPlan.PlanNum,predetPlan.InsSubNum,
					x => true);//The provider's yes answers the button's $0 question.
				if(preAuthClaimResult.Claim==null) {
					AddProblem(predetRunResult,patient,preAuthClaimResult.Reason);
				}
				else {
					predetRunResult.ListClaimNumsCreated.Add(preAuthClaimResult.Claim.ClaimNum);
					listClaimNumsToSend.Add(preAuthClaimResult.Claim.ClaimNum);
					SecurityLogs.MakeLogEntry(EnumPermType.ClaimEdit,patNum,"Predetermination made by Open PMS for the procedures the provider ticked in the "
						+"Treatment Plan module.",preAuthClaimResult.Claim.ClaimNum,DateTime.MinValue);
					Logger.WriteLine("PREDET: preauthorization "+preAuthClaimResult.Claim.ClaimNum.ToString(CultureInfo.InvariantCulture)+" made for patient "
						+patNum.ToString(CultureInfo.InvariantCulture)+".","OpenPmsApi");
				}
			}
			foreach(long claimNum in listClaimNumsToSend) {
				string reason=Send(claimNum);
				if(reason=="") {
					predetRunResult.ListClaimNumsSent.Add(claimNum);
					continue;
				}
				AddProblem(predetRunResult,patient,reason);
			}
			if(predetRunResult.ListProblems.Count==0) {
				ClearAlerts(patNum);//Sent: an earlier alert of this patient is over.
			}
			return predetRunResult;
		}

		private static void AddProblem(PredetRunResult predetRunResult,Patient patient,string reason) {
			if(string.IsNullOrWhiteSpace(reason)) {
				reason="The predetermination could not be made.";
			}
			predetRunResult.ListProblems.Add(reason);
			RaiseAlert(patient,reason);
		}
		#endregion Run

		#region Send
		///<summary>The reason Send Claims would not send the claim electronically, or "": the format (an 837), electronic claims allowed for the carrier,
		///the medical type against the format, ICD-9 codes (Send Claims asks first) and the missing information it lists. Pure.</summary>
		public static string GetSendProblem(ElectronicClaimFormat electronicClaimFormat,EnumClaimMedType enumClaimMedType,ClaimSendQueueItem claimSendQueueItem) {
			if(!electronicClaimFormat.In(ElectronicClaimFormat.x837D_4010,ElectronicClaimFormat.x837D_5010_dental,ElectronicClaimFormat.x837_5010_med_inst)) {
				return "The clearinghouse's format is not an 837, so the predetermination is waiting in Send Claims to be sent by hand.";
			}
			if(electronicClaimFormat.In(ElectronicClaimFormat.x837D_4010,ElectronicClaimFormat.x837D_5010_dental) && enumClaimMedType!=EnumClaimMedType.Dental) {
				return "The claim's type does not match the clearinghouse's format.";
			}
			if(electronicClaimFormat==ElectronicClaimFormat.x837_5010_med_inst && enumClaimMedType==EnumClaimMedType.Dental) {
				return "The claim's type does not match the clearinghouse's format.";
			}
			if(claimSendQueueItem.NoSendElect==NoSendElectType.NoSendElect) {
				return "The carrier takes no electronic claims: print the predetermination from Send Claims.";
			}
			if(claimSendQueueItem.NoSendElect==NoSendElectType.NoSendSecondaryElect && claimSendQueueItem.Ordinal!=1) {
				return "The carrier takes only primary claims electronically: print the predetermination from Send Claims.";
			}
			if(claimSendQueueItem.HasIcd9) {
				return "A procedure has ICD-9 codes; send the predetermination from Send Claims, which asks whether to leave them out.";
			}
			if(!string.IsNullOrEmpty(claimSendQueueItem.MissingData)) {
				return "The predetermination is missing information: "+claimSendQueueItem.MissingData;
			}
			return "";
		}

		///<summary>Sends one preauthorization at once as an 837, as Send Claims would send that one claim: its clearinghouse (the payer's, else the
		///practice's default dental clearinghouse) with the clinic's overrides, checked first, then marked sent. Returns "" when sent, else the reason
		///(the claim stays waiting in Send Claims).</summary>
		public static string Send(long claimNum) {
			Meth.NoCheckMiddleTierRole();
			Claim? claim=Claims.GetClaim(claimNum);
			if(claim==null || claim.ClaimType!="PreAuth") {
				return "The preauthorization was deleted.";
			}
			if(claim.ClaimStatus!="W") {
				return "";//Sent already (another computer, or by hand).
			}
			long clinicNum=PrefC.HasClinicsEnabled ? claim.ClinicNum : 0;
			ClaimSendQueueItem? claimSendQueueItem=Claims.GetQueueList(claimNum,0,0).FirstOrDefault();
			if(claimSendQueueItem==null) {
				return "The preauthorization is not in Send Claims.";
			}
			long clearinghouseNumHq=claimSendQueueItem.ClearinghouseNum;
			if(clearinghouseNumHq==0) {
				clearinghouseNumHq=PrefC.GetLong(PrefName.ClearinghouseDefaultDent);
			}
			Clearinghouse? clearinghouseHq=Clearinghouses.GetClearinghouse(clearinghouseNumHq);
			if(clearinghouseHq==null) {
				return Lans.g("ContrTreat","No default dental clearinghouse defined.");
			}
			Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(clearinghouseHq,clinicNum);
			claimSendQueueItem.ClearinghouseNum=clearinghouseHq.ClearinghouseNum;
			claimSendQueueItem=Eclaims.Eclaims.GetMissingData(clearinghouseClin,claimSendQueueItem);
			string problem=GetSendProblem(clearinghouseClin.Eformat,claim.MedType,claimSendQueueItem);
			if(problem!="") {
				return problem;
			}
			claimSendQueueItem.IsValid=true;
			List<string> listMessages=new List<string>();
			bool isSent=Eclaims.Eclaims.SendBatch(clearinghouseClin,new List<ClaimSendQueueItem> { claimSendQueueItem },claim.MedType,null,null,
				x => listMessages.Add(x),isAutomatic:true);
			if(!isSent) {
				Logger.WriteLine("PREDET: preauthorization "+claimNum.ToString(CultureInfo.InvariantCulture)+" was not sent.","OpenPmsApi");
				string reason=string.Join(" ",listMessages.Where(x => !string.IsNullOrWhiteSpace(x)));
				return reason=="" ? "The clearinghouse could not take the predetermination (its export folder, or the practice's sender information)." : reason;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.ClaimSend,claim.PatNum,"Predetermination sent by Open PMS as the provider decided.",claimNum,DateTime.MinValue);
			Logger.WriteLine("PREDET: preauthorization "+claimNum.ToString(CultureInfo.InvariantCulture)+" sent.","OpenPmsApi");
			return "";
		}
		#endregion Send

		#region Alerts
		///<summary>The alert's text for a patient: who, and the reason (shown with Show item value).</summary>
		public static string GetAlertDescription(string patientName,long patNum) {
			return ALERT_DESCRIPTION_START+": "+patientName+" (#"+patNum.ToString(CultureInfo.InvariantCulture)+")";
		}

		public static string GetAlertItemValue(string reason) {
			return reason.Trim()+"\r\nThe procedure stays ticked in the Treatment Plan module. Once this is fixed, open the patient's Treatment Plan: Open PMS "
				+"tries again.";
		}

		///<summary>Raises the alert for the patient, once per reason (an alert already open with the same text is kept), for every user who sees all
		///alert types.</summary>
		public static void RaiseAlert(Patient patient,string reason) {
			Meth.NoCheckMiddleTierRole();
			LinkAlertTypeIfMissing();
			string description=GetAlertDescription(patient.GetNameFL(),patient.PatNum);
			string itemValue=GetAlertItemValue(reason);
			List<AlertItem> listAlertItems=AlertItems.RefreshForType(AlertType.PredeterminationNotSent);
			if(listAlertItems.Any(x => x.FKey==patient.PatNum && x.Description==description && x.ItemValue==itemValue)) {
				return;
			}
			AlertItem alertItem=new AlertItem();
			alertItem.Type=AlertType.PredeterminationNotSent;
			alertItem.Description=description;
			alertItem.ItemValue=itemValue;
			alertItem.FKey=patient.PatNum;
			alertItem.ClinicNum=-1;//every clinic
			alertItem.Severity=SeverityType.Medium;
			alertItem.Actions=ActionType.MarkAsRead|ActionType.Delete|ActionType.ShowItemValue;
			alertItem.FormToOpen=FormType.None;
			AlertItems.Insert(alertItem);
			Logger.WriteLine("PREDET: alert raised for patient "+patient.PatNum.ToString(CultureInfo.InvariantCulture)+".","OpenPmsApi");
		}

		///<summary>Removes the patient's alerts once its predeterminations went out.</summary>
		public static void ClearAlerts(long patNum) {
			Meth.NoCheckMiddleTierRole();
			List<AlertItem> listAlertItems=AlertItems.RefreshForType(AlertType.PredeterminationNotSent).FindAll(x => x.FKey==patNum);
			if(listAlertItems.Count>0) {
				AlertItems.Delete(listAlertItems.Select(x => x.AlertItemNum).ToList());
			}
		}

		///<summary>Links the alert type to the "All" alert category (InternalName OdAllTypes), as every alert type is linked (AlertType's summary), so
		///users who see all alerts see it; once. Public with its own Middle Tier call, as every database call here.</summary>
		public static void LinkAlertTypeIfMissing() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod());
				return;
			}
			long alertCategoryNum=PIn.Long(Db.GetScalar("SELECT AlertCategoryNum FROM alertcategory WHERE InternalName='OdAllTypes' AND IsHQCategory=1 "
				+"ORDER BY AlertCategoryNum LIMIT 1"));
			if(alertCategoryNum==0) {
				return;
			}
			string where="WHERE AlertCategoryNum="+POut.Long(alertCategoryNum)+" AND AlertType="+POut.Int((int)AlertType.PredeterminationNotSent);
			if(PIn.Long(Db.GetCount("SELECT COUNT(*) FROM alertcategorylink "+where))>0) {
				return;
			}
			Crud.AlertCategoryLinkCrud.Insert(new AlertCategoryLink { AlertCategoryNum=alertCategoryNum,AlertType=AlertType.PredeterminationNotSent });
		}
		#endregion Alerts

		#region Withdraw
		///<summary>The withdraw task's text (numbers and codes, no notes).</summary>
		public static string GetWithdrawTaskText(string procCode,string toothNum,DateOnly? dateSent,long claimNum) {
			string text="Withdraw the predetermination of "+procCode;
			if(!string.IsNullOrWhiteSpace(toothNum)) {
				text+=" #"+toothNum;
			}
			text+=" with the payer";
			if(dateSent!=null) {
				text+=" (sent "+dateSent.Value.ToString("d",CultureInfo.CurrentCulture)+")";
			}
			text+=", then delete preauthorization "+claimNum.ToString(CultureInfo.InvariantCulture)+" in the patient's Account (the provider asked to "
				+"withdraw it in the Treatment Plan module).";
			return text;
		}

		///<summary>Files the withdraw task for the patient on the task list (the follow-up job's list, else the user's inbox), from the user. Returns
		///the TaskNum, or 0 when there is no list to file it on.</summary>
		public static long FileWithdrawTask(long patNum,long taskListNum,long userNum,string text) {
			Meth.NoCheckMiddleTierRole();
			if(taskListNum<=0) {
				Userod? userod=Userods.GetUser(userNum);
				taskListNum=userod?.TaskListInBox??0;
			}
			if(taskListNum<=0) {
				return 0;
			}
			Task task=new Task();
			task.TaskListNum=taskListNum;
			task.KeyNum=patNum;
			task.ObjectType=TaskObjectType.Patient;
			task.Descript=text;
			task.UserNum=userNum;
			task.DateTimeEntry=DateTime.Now;
			task.TaskStatus=TaskStatusEnum.New;
			long taskNum=Tasks.Insert(task);
			Signalods.SetInvalid(InvalidType.Task,KeyType.Task,taskNum);
			TaskUnreads.AddUnreads(task,userNum);
			Logger.WriteLine("PREDET: withdraw task "+taskNum.ToString(CultureInfo.InvariantCulture)+" filed for patient "
				+patNum.ToString(CultureInfo.InvariantCulture)+".","OpenPmsApi");
			return taskNum;
		}
		#endregion Withdraw
	}
}
