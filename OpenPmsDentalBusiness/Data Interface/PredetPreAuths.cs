// PREDET-2 (docs/specs/predetermination-decision.md, section 3): the predeterminations the program makes and sends by itself once the provider
// said yes. One preauthorization per patient for the primary plan's ticked procedures not yet in one (PredetLogic.GetPlan), made with the
// PreAuthorization button's rows (PreAuthClaims.Create) without opening Edit Claim, then sent at once as an 837, as Send Claims would send that one
// claim (Eclaims.SendBatch, automatic). A check that would stop the button or Send Claims leaves the procedure ticked; PREDET-4: the program reports
// it to the OpenPMS API (reportWorkflowPredeterminationNotSent, with the specification's reason), which raises its workflow alert and clears it by
// itself. The program raises no alert of its own any more (the owner, 2026-12-09) and tries again the next time the patient's Treatment Plan is
// read, the report too. Withdraw files a task: a sent predetermination is withdrawn with the payer by a person. The log gets numbers only.
// Section 8 (F7): a procedure only treatment options the patient declined hold (TreatPlanDeclines.GetDeclinedOnlyForPat) is never made, sent or
// reported; the API's 409 declined_option to a report is expected.
// Section 9 (PREDET-SERVER): where the practice's server makes and sends them, a run does nothing. Every way goes through RunAndReport, which asks.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDentalBusiness {
	///<summary>What one run for a patient did.</summary>
	public sealed class PredetRunResult {
		public List<long> ListClaimNumsCreated { get; }=new List<long>();
		public List<long> ListClaimNumsSent { get; }=new List<long>();
		///<summary>Each predetermination not made or not sent, with the OpenPMS API's reason, to report (PREDET-4).</summary>
		public List<PredetNotSent> ListNotSent { get; }=new List<PredetNotSent>();
		///<summary>Procedures left alone: an earlier run reported their preauthorization as one that may have been sent, so only a person sends it. Not reported again.</summary>
		public List<long> ListProcNumsMayHaveGone { get; }=new List<long>();
		///<summary>PREDET-SERVER: the server makes and sends them, so the run did nothing.</summary>
		public bool IsLeftToServer { get; set; }
		///<summary>PREDET-SERVER: something of what this run could not make or send was made or sent by another meanwhile, or is the server's now: the states on the screen are old.</summary>
		public bool IsDoneMeanwhile { get; set; }
		///<summary>What became of each report, in ListNotSent's order (empty until Report).</summary>
		public List<PredetReportOutcome> ListReportOutcomes { get; }=new List<PredetReportOutcome>();

		public bool IsChanged {
			get {
				return ListClaimNumsCreated.Count>0 || ListClaimNumsSent.Count>0 || IsDoneMeanwhile;
			}
		}
	}

	public static class PredetPreAuths {
		#region Run
		///<summary>Tests only: in place of Run, which needs a database.</summary>
		public static Func<long,List<WorkflowPredetermination>,List<long>,List<long>,PredetRunResult>? FuncRunOverride { get; set; }

		///<summary>Reads the patient's states from the API, makes and sends its predeterminations (Run), then reports each one not made or not sent to
		///the API (Report). When every report was taken, the patient's alerts of PREDET-2 still in the Alerts menu are removed: the API's alert now
		///says it. PREDET-SERVER: nothing of it where the server does it, asked each time something is to be made.
		///Throws ApiException when the states, or who sends, cannot be read (nothing is made then). Needs the database; runs on the thread that calls it.</summary>
		public static PredetRunResult RunAndReport(PredetClient predetClient,long patNum,List<long> listProcNumsRenewed,DateTimeOffset dateTimeAttempt) {
			Meth.NoCheckMiddleTierRole();
			(List<WorkflowPredetermination> listStates,List<long> listProcNumsMayHaveGone)=predetClient.ReadToRun(patNum);
			if((listProcNumsRenewed.Count>0 || listStates.Any(PredetLogic.IsToSend)) && predetClient.AskIsSentByServer()) {
				Logger.WriteLine("PREDET: the predeterminations of patient "+patNum.ToString(CultureInfo.InvariantCulture)+" are left to the server.","OpenPmsApi");
				return new PredetRunResult { IsLeftToServer=true };
			}
			PredetRunResult predetRunResult=(FuncRunOverride??((patient,states,renewed,mayHaveGone) => Run(patient,states,renewed,mayHaveGone)))(patNum,listStates,listProcNumsRenewed,
				listProcNumsMayHaveGone);
			LeaveOutDoneMeanwhile(predetClient,predetRunResult,patNum,listStates);
			Report(predetClient,predetRunResult,dateTimeAttempt);
			predetRunResult.IsDoneMeanwhile|=predetRunResult.ListReportOutcomes.Contains(PredetReportOutcome.SentMeanwhile);
			if(predetRunResult.ListReportOutcomes.Count>0
				&& predetRunResult.ListReportOutcomes.All(x => x==PredetReportOutcome.Reported || x==PredetReportOutcome.DeclinedOption || x==PredetReportOutcome.SentMeanwhile))
			{
				ClearAlerts(patNum);
			}
			return predetRunResult;
		}

		///<summary>PREDET-SERVER: in the minutes in which the server begins to send, or another computer does, a refusal says only that this run was second. So the states are read once more, and what is made or sent by now is
		///not reported as not sent: staff who read that could send it again. Nothing is reported either once the server does them: it reports its own. That one may have been sent is always reported. When the
		///states can't be read, all is reported.</summary>
		private static void LeaveOutDoneMeanwhile(PredetClient predetClient,PredetRunResult predetRunResult,long patNum,List<WorkflowPredetermination> listStatesBefore) {
			if(predetRunResult.ListNotSent.All(x => x.Reason==PredetReasons.MAY_HAVE_BEEN_SENT)) {
				return;
			}
			bool isServers;
			List<WorkflowPredetermination> listStatesNow;
			try {
				isServers=predetClient.AskIsSentByServer();
				listStatesNow=predetClient.List(patNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: the states were not read again after a refusal: "+ex.ToLogLine());
				return;
			}
			bool isDone(PredetNotSent predetNotSent,long procNum) {
				WorkflowPredetermination? before=listStatesBefore.Find(x => x.ProcNum==procNum);
				WorkflowPredetermination? now=listStatesNow.Find(x => x.ProcNum==procNum);
				if(now==null) {
					return false;
				}
				//The one that this run has made is nobody else's, also when the report has no number of it (PreauthorizationMissing).
				return (PredetLogic.IsToSend(before) && !PredetLogic.IsToSend(now)) || ((now.ClaimNum??0)!=0 && now.ClaimNum!=before?.ClaimNum && now.ClaimNum!=predetNotSent.ClaimNum
					&& !predetRunResult.ListClaimNumsCreated.Contains(now.ClaimNum!.Value));
			}
			foreach(PredetNotSent predetNotSent in predetRunResult.ListNotSent.FindAll(x => x.Reason!=PredetReasons.MAY_HAVE_BEEN_SENT)) {
				int count=isServers ? predetNotSent.ProcNums.Count : predetNotSent.ProcNums.Count(x => isDone(predetNotSent,x));
				if(count==0) {
					continue;
				}
				predetRunResult.IsDoneMeanwhile=true;
				Logger.WriteLine("PREDET: "+count.ToString(CultureInfo.InvariantCulture)+" procedure(s) of patient "+patNum.ToString(CultureInfo.InvariantCulture)
					+" not reported: "+(isServers ? "the server makes and sends them now." : "another has made or sent their preauthorization meanwhile."),"OpenPmsApi");
				predetNotSent.ProcNums=predetNotSent.ProcNums.FindAll(x => !isServers && !isDone(predetNotSent,x));
			}
			predetRunResult.ListNotSent.RemoveAll(x => x.ProcNums.Count==0);
		}

		///<summary>Makes and sends the patient's predeterminations (design section 3): the plan from the API's states (listStates) and the procedures the
		///provider asked for again after their estimate lapsed (listProcNumsRenewed), then each new preauthorization made and each unsent one sent.
		///Every problem goes in ListNotSent with its reason, to report; nothing is raised here. Needs the database; runs on the thread that calls it.
		///listProcNumsMayHaveGone (PredetLogic.GetMayHaveGone): left alone, and so is a preauthorization that holds one.</summary>
		public static PredetRunResult Run(long patNum,List<WorkflowPredetermination> listStates,List<long> listProcNumsRenewed,List<long>? listProcNumsMayHaveGone=null) {
			Meth.NoCheckMiddleTierRole();
			PredetRunResult predetRunResult=new PredetRunResult();
			Patient? patient=Patients.GetPat(patNum);
			if(patient==null) {
				return predetRunResult;
			}
			HashSet<long> hashSetMayHaveGone=new HashSet<long>(listProcNumsMayHaveGone??new List<long>());
			List<WorkflowPredetermination> listStatesAll=listStates;
			listStates=listStates.FindAll(x => !hashSetMayHaveGone.Contains(x.ProcNum));
			listProcNumsRenewed=listProcNumsRenewed.FindAll(x => !hashSetMayHaveGone.Contains(x));
			List<long> listProcNumsWanted=listStates.Where(PredetLogic.IsToSend).Select(x => x.ProcNum).Union(listProcNumsRenewed).ToList();
			if(listProcNumsWanted.Count==0 && hashSetMayHaveGone.Count==0) {
				return predetRunResult;
			}
			//Design section 8 (F7): a procedure only treatment options the patient declined hold is never made, sent or reported, whatever the API's
			//state says (an API before specification 0c97d67 still says Waiting) or a renewal asks; the API's own rule is the same.
			HashSet<long> hashSetDeclinedOnly=GetDeclinedOnly(patNum,listStatesAll);
			if(hashSetMayHaveGone.Count>0) {
				predetRunResult.ListProcNumsMayHaveGone.AddRange(Procedures.GetManyProc(hashSetMayHaveGone.ToList(),false)
					.Where(x => x.PatNum==patNum && x.ProcStatus.In(ProcStat.TP,ProcStat.TPi) && x.ProcNumLab==0 && !hashSetDeclinedOnly.Contains(x.ProcNum)).Select(x => x.ProcNum));
				Logger.WriteLine("PREDET: "+predetRunResult.ListProcNumsMayHaveGone.Count.ToString(CultureInfo.InvariantCulture)+" procedure(s) of patient "
					+patNum.ToString(CultureInfo.InvariantCulture)+" left alone: their preauthorization may have been sent.","OpenPmsApi");
			}
			int countDeclinedOnly=listProcNumsWanted.RemoveAll(hashSetDeclinedOnly.Contains);
			if(countDeclinedOnly>0) {
				Logger.WriteLine("PREDET: "+countDeclinedOnly.ToString(CultureInfo.InvariantCulture)+" procedure(s) of patient "
					+patNum.ToString(CultureInfo.InvariantCulture)+" left out: only declined treatment options hold them.","OpenPmsApi");
			}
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
			PredetPlan predetPlan=PredetLogic.GetPlan(listStates,listProcNumsRenewed,listProcedures,patPlanPrimary,planNumPrimary,listClaimProcs,listClaims,
				hashSetDeclinedOnly);
			if(predetPlan.Reason!="") {
				AddNotSent(predetRunResult,patNum,0,predetPlan.ListProcNumsBlocked,new PredetCheck(predetPlan.ReasonCode,predetPlan.Reason),0);
				return predetRunResult;
			}
			foreach(long claimNum in predetPlan.ListClaimNumsToSend.FindAll(x => listClaimProcs.Any(y => y.ClaimNum==x && hashSetMayHaveGone.Contains(y.ProcNum)))) {
				predetPlan.ListClaimNumsToSend.Remove(claimNum);
				predetRunResult.ListProcNumsMayHaveGone.AddRange(listClaimProcs.Where(x => x.ClaimNum==claimNum && listProcNumsWanted.Contains(x.ProcNum)).Select(x => x.ProcNum).Distinct());
			}
			//The procedures each preauthorization to send holds that the provider asked for: what a report about it names.
			Dictionary<long,List<long>> dictProcNumsByClaim=new Dictionary<long,List<long>>();
			foreach(long claimNum in predetPlan.ListClaimNumsToSend) {
				dictProcNumsByClaim[claimNum]=listClaimProcs.Where(x => x.ClaimNum==claimNum && listProcNumsWanted.Contains(x.ProcNum)).Select(x => x.ProcNum)
					.Distinct().ToList();
			}
			List<long> listClaimNumsToSend=new List<long>(predetPlan.ListClaimNumsToSend);
			if(predetPlan.ListProcNumsToCreate.Count>0) {
				PreAuthClaimResult preAuthClaimResult=PreAuthClaims.Create(patient,family,predetPlan.ListProcNumsToCreate,predetPlan.PlanNum,predetPlan.InsSubNum,
					x => true,isTickedByProvider:true);//The provider's yes answers the button's $0 question.
				if(preAuthClaimResult.IsAnotherAtIt) {
					predetRunResult.IsDoneMeanwhile=true;
					Logger.WriteLine("PREDET: no preauthorization made for patient "+patNum.ToString(CultureInfo.InvariantCulture)+": another is at it.","OpenPmsApi");
				}
				else if(preAuthClaimResult.Claim==null) {
					AddNotSent(predetRunResult,patNum,predetPlan.PlanNum,predetPlan.ListProcNumsToCreate,
						new PredetCheck(preAuthClaimResult.ReasonCode,preAuthClaimResult.Reason),0);
				}
				else {
					predetRunResult.ListClaimNumsCreated.Add(preAuthClaimResult.Claim.ClaimNum);
					listClaimNumsToSend.Add(preAuthClaimResult.Claim.ClaimNum);
					dictProcNumsByClaim[preAuthClaimResult.Claim.ClaimNum]=predetPlan.ListProcNumsToCreate.Except(preAuthClaimResult.ListProcNumsLeft).ToList();
					if(!preAuthClaimResult.IsTickedToldToApi) {
						SecurityLogs.MakeLogEntry(EnumPermType.ClaimEdit,patNum,"Predetermination made by Open PMS for the procedures the provider ticked in the "
							+"Treatment Plan module.",preAuthClaimResult.Claim.ClaimNum,DateTime.MinValue);
					}
					Logger.WriteLine("PREDET: preauthorization "+preAuthClaimResult.Claim.ClaimNum.ToString(CultureInfo.InvariantCulture)+" made for patient "
						+patNum.ToString(CultureInfo.InvariantCulture)+".","OpenPmsApi");
				}
			}
			foreach(long claimNum in listClaimNumsToSend) {
				PredetCheck predetCheck=Send(claimNum);
				if(!predetCheck.IsProblem) {
					predetRunResult.ListClaimNumsSent.Add(claimNum);
					continue;
				}
				AddNotSent(predetRunResult,patNum,predetPlan.PlanNum,dictProcNumsByClaim.TryGetValue(claimNum,out List<long>? listProcNums) ? listProcNums
					: new List<long>(),predetCheck,claimNum);
			}
			if(predetRunResult.ListNotSent.Count==0 && predetRunResult.ListProcNumsMayHaveGone.Count==0) {
				ClearAlerts(patNum);//Sent: a PREDET-2 alert of this patient still in the Alerts menu is over.
			}
			return predetRunResult;
		}

		///<summary>The procedures that only declined treatment options hold. An API that the program reads the treatment plans from says so in its states.</summary>
		public static HashSet<long> GetDeclinedOnly(long patNum,List<WorkflowPredetermination> listStates) {
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.TreatmentPlans)) {
				return listStates.Where(x => x.State==PredetLogic.STATE_DECLINED_OPTION).Select(x => x.ProcNum).ToHashSet();
			}
			return TreatPlanDeclines.GetDeclinedOnlyForPat(patNum).Keys.ToHashSet();
		}

		///<summary>PLAIN-READS: the same for what a window shows, off its thread. Left empty when the treatment plans are read through the API: its states say it.</summary>
		public static void FillDeclinedOnly(PredetRead predetRead,long patNum) {
			if(!Api.ApiRouting.IsReadRouted(Api.ApiArea.TreatmentPlans)) {
				predetRead.DeclinedOnly=TreatPlanDeclines.GetDeclinedOnlyForPat(patNum);
			}
		}

		///<summary>Adds what a check stopped, as the report says it: the reason (Other when the check gave none), the plan (none with NoInsurance), the
		///preauthorization (none when it is the one missing). Procedures no longer treatment planned are not reported: nothing is left to ask the payer,
		///and the API clears its alert by itself. The log gets the numbers and the reason, never the check's text.</summary>
		private static void AddNotSent(PredetRunResult predetRunResult,long patNum,long planNum,List<long> listProcNums,PredetCheck predetCheck,long claimNum) {
			string reason=predetCheck.Reason=="" ? PredetReasons.OTHER : predetCheck.Reason;
			if(reason==PredetReasons.NOT_TREATMENT_PLANNED || listProcNums.Count==0) {
				Logger.WriteLine("PREDET: nothing to make for patient "+patNum.ToString(CultureInfo.InvariantCulture)+": the procedures are no longer "
					+"treatment planned.","OpenPmsApi");
				return;
			}
			PredetNotSent predetNotSent=new PredetNotSent {
				PatNum=patNum,
				PlanNum=reason==PredetReasons.NO_INSURANCE ? 0 : planNum,
				ProcNums=listProcNums.Distinct().OrderBy(x => x).ToList(),
				Reason=PredetReasons.IsReportable(reason) ? reason : PredetReasons.OTHER,
				ClaimNum=reason==PredetReasons.PREAUTHORIZATION_MISSING ? 0 : claimNum,
				ClearinghouseNum=predetCheck.ClearinghouseNum,
			};
			predetRunResult.ListNotSent.Add(predetNotSent);
			Logger.WriteLine("PREDET: not made or not sent: "+predetNotSent.GetLogText(),"OpenPmsApi");
		}

		///<summary>Reports each predetermination the run could not make or send (ListNotSent) to the OpenPMS API, which raises its workflow alert or
		///counts the open one again (PREDET-4); the outcomes go in ListReportOutcomes. One key per report and attempt (dateTimeAttempt). Never throws for the
		///API's failures: a report not taken is logged and made again on the next attempt, since the check stops it again. No database.</summary>
		public static void Report(PredetClient predetClient,PredetRunResult predetRunResult,DateTimeOffset dateTimeAttempt) {
			predetRunResult.ListReportOutcomes.Clear();
			foreach(PredetNotSent predetNotSent in predetRunResult.ListNotSent) {
				predetRunResult.ListReportOutcomes.Add(predetClient.ReportNotSent(predetNotSent,PredetClient.MakeReportKey(predetNotSent,dateTimeAttempt)));
			}
		}
		#endregion Run

		#region Send
		///<summary>The reason Send Claims would not send the claim electronically, or "": the format (an 837), electronic claims allowed for the carrier,
		///the medical type against the format, ICD-9 codes (Send Claims asks first) and the missing information it lists. Pure.</summary>
		public static string GetSendProblem(ElectronicClaimFormat electronicClaimFormat,EnumClaimMedType enumClaimMedType,ClaimSendQueueItem claimSendQueueItem) {
			return GetSendCheck(electronicClaimFormat,enumClaimMedType,claimSendQueueItem).Text;
		}

		///<summary>GetSendProblem with the OpenPMS API's reason (PREDET-4). Pure.</summary>
		public static PredetCheck GetSendCheck(ElectronicClaimFormat electronicClaimFormat,EnumClaimMedType enumClaimMedType,ClaimSendQueueItem claimSendQueueItem) {
			if(electronicClaimFormat==ElectronicClaimFormat.x837D_4010) {
				return new PredetCheck(PredetReasons.CLEARINGHOUSE_NOT_837,
					"The clearinghouse is set to the format 4010, in which claims are no longer sent. Set its Format to 5010 in Setup, Family / Insurance, Clearinghouses. The predetermination is waiting in Send Claims.");
			}
			if(!electronicClaimFormat.In(ElectronicClaimFormat.x837D_5010_dental,ElectronicClaimFormat.x837_5010_med_inst)) {
				return new PredetCheck(PredetReasons.CLEARINGHOUSE_NOT_837,
					"The clearinghouse's format is not an 837, so the predetermination is waiting in Send Claims to be sent by hand.");
			}
			if(electronicClaimFormat==ElectronicClaimFormat.x837D_5010_dental && enumClaimMedType!=EnumClaimMedType.Dental) {
				return new PredetCheck(PredetReasons.CLAIM_TYPE_MISMATCH,"The claim's type does not match the clearinghouse's format.");
			}
			if(electronicClaimFormat==ElectronicClaimFormat.x837_5010_med_inst && enumClaimMedType==EnumClaimMedType.Dental) {
				return new PredetCheck(PredetReasons.CLAIM_TYPE_MISMATCH,"The claim's type does not match the clearinghouse's format.");
			}
			if(claimSendQueueItem.NoSendElect==NoSendElectType.NoSendElect) {
				return new PredetCheck(PredetReasons.NO_ELECTRONIC_CLAIMS,"The carrier takes no electronic claims: print the predetermination from Send Claims.");
			}
			if(claimSendQueueItem.NoSendElect==NoSendElectType.NoSendSecondaryElect && claimSendQueueItem.Ordinal!=1) {
				return new PredetCheck(PredetReasons.NO_ELECTRONIC_CLAIMS,
					"The carrier takes only primary claims electronically: print the predetermination from Send Claims.");
			}
			if(claimSendQueueItem.HasIcd9) {
				return new PredetCheck(PredetReasons.ICD9_CODES,
					"A procedure has ICD-9 codes; send the predetermination from Send Claims, which asks whether to leave them out.");
			}
			if(!string.IsNullOrEmpty(claimSendQueueItem.MissingData)) {
				return new PredetCheck(PredetReasons.MISSING_INFORMATION,"The predetermination is missing information: "+claimSendQueueItem.MissingData);
			}
			return PredetCheck.None;
		}

		///<summary>Sends one preauthorization at once as an 837, as Send Claims would send that one claim: its clearinghouse (the payer's, else the
		///practice's default dental clearinghouse) with the clinic's overrides, checked first, then marked sent. Returns None when sent (or sent
		///already), else what stopped it with the API's reason (the claim stays waiting in Send Claims).</summary>
		public static PredetCheck Send(long claimNum) {
			Meth.NoCheckMiddleTierRole();
			Claim? claim=Claims.GetClaim(claimNum);
			if(claim==null || claim.ClaimType!="PreAuth") {
				return new PredetCheck(PredetReasons.PREAUTHORIZATION_MISSING,"The preauthorization was deleted.");
			}
			if(claim.ClaimStatus!="W") {
				return PredetCheck.None;//Sent already (another computer, or by hand).
			}
			if(!Eclaims.OpenPmsApiClearinghouse.IsSendingTheApis()
				&& Eclaims.UnconfirmedSends.GetForClaims(new List<long> { claimNum }).TryGetValue(claimNum,out DateTime dateTimeTried))
			{
				//LEGACY-SEND: nobody knows whether it went. Only a person sends it again.
				return new PredetCheck(PredetReasons.MAY_HAVE_BEEN_SENT,Eclaims.UnconfirmedSends.GetWarning(dateTimeTried));
			}
			string mayBeWithPayer=GetMayBeWithPayer(claimNum);
			if(mayBeWithPayer!="") {//Only a person sends it again.
				return new PredetCheck(PredetReasons.MAY_HAVE_BEEN_SENT,mayBeWithPayer);
			}
			PreAuthClaims.FillClaimIdentifier(claim);//nobody opened Edit Claim, whose Save does it; also for one that waits since an earlier run
			long clinicNum=PrefC.HasClinicsEnabled ? claim.ClinicNum : 0;
			ClaimSendQueueItem? claimSendQueueItem=Claims.GetQueueList(claimNum,0,0).FirstOrDefault();
			if(claimSendQueueItem==null) {
				return new PredetCheck(PredetReasons.PREAUTHORIZATION_MISSING,"The preauthorization is not in Send Claims.");
			}
			long clearinghouseNumHq=claimSendQueueItem.ClearinghouseNum;
			if(clearinghouseNumHq==0) {
				clearinghouseNumHq=PrefC.GetLong(PrefName.ClearinghouseDefaultDent);
			}
			Clearinghouse? clearinghouseHq=Clearinghouses.GetClearinghouse(clearinghouseNumHq);
			if(clearinghouseHq==null) {
				return new PredetCheck(PredetReasons.NO_CLEARINGHOUSE,Lans.g("ContrTreat","No default dental clearinghouse defined."));
			}
			Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(clearinghouseHq,clinicNum);
			claimSendQueueItem.ClearinghouseNum=clearinghouseHq.ClearinghouseNum;
			claimSendQueueItem=Eclaims.Eclaims.GetMissingData(clearinghouseClin,claimSendQueueItem);
			PredetCheck predetCheck=GetSendCheck(clearinghouseClin.Eformat,claim.MedType,claimSendQueueItem);
			if(predetCheck.IsProblem) {
				return new PredetCheck(predetCheck.Reason,predetCheck.Text,clearinghouseHq.ClearinghouseNum);
			}
			claimSendQueueItem.IsValid=true;
			return SendChecked(claim,clearinghouseClin,claimSendQueueItem);
		}

		///<summary>Send, once every check passed: the batch of this one preauthorization, and what became of it.</summary>
		internal static PredetCheck SendChecked(Claim claim,Clearinghouse clearinghouseClin,ClaimSendQueueItem claimSendQueueItem) {
			long claimNum=claim.ClaimNum;
			List<string> listMessages=new List<string>();
			Eclaims.ClaimLaunchReport claimLaunchReport=new Eclaims.ClaimLaunchReport { IsNobodyAsked=true,Context=Eclaims.LegacySendContext.Predetermination };
			bool isSent=Eclaims.Eclaims.SendBatch(clearinghouseClin,new List<ClaimSendQueueItem> { claimSendQueueItem },claim.MedType,null,null,
				x => listMessages.Add(x),isAutomatic:true,claimLaunchReport:claimLaunchReport);
			if(!isSent && IsSentMeanwhile(claimLaunchReport)) {
				Logger.WriteLine("PREDET: preauthorization "+claimNum.ToString(CultureInfo.InvariantCulture)+" was sent by another meanwhile.","OpenPmsApi");
				return PredetCheck.None;
			}
			if(!isSent) {
				Logger.WriteLine("PREDET: preauthorization "+claimNum.ToString(CultureInfo.InvariantCulture)+" was not sent.","OpenPmsApi");
				string reason=string.Join(" ",listMessages.Where(x => !string.IsNullOrWhiteSpace(x)));
				return new PredetCheck(GetNotSentReason(claimLaunchReport),reason=="" ? "The clearinghouse could not take the predetermination (its export folder, or the "
					+"practice's sender information)." : reason,clearinghouseClin.HqClearinghouseNum);
			}
			if(!claimLaunchReport.IsLoggedByApi) {
				Api.SecurityArea.AuditTrailLines.EnterOwn(() => SecurityLogs.MakeLogEntry(EnumPermType.ClaimSend,claim.PatNum,"Predetermination sent by Open PMS as the provider decided.",claimNum,
					DateTime.MinValue));
			}
			Logger.WriteLine("PREDET: preauthorization "+claimNum.ToString(CultureInfo.InvariantCulture)+" sent.","OpenPmsApi");
			return PredetCheck.None;
		}

		///<summary>PREDET-SERVER: the API refused the send because this one preauthorization is sent, or just being sent. In the minutes in which the server's own sending is turned on or off both may begin with it, and the API lets one through. It
		///went, so nothing is reported and nobody is told.</summary>
		public static bool IsSentMeanwhile(Eclaims.ClaimLaunchReport claimLaunchReport) {
			return (claimLaunchReport.IsAlreadySent || claimLaunchReport.IsBeingSent) && !claimLaunchReport.IsUnconfirmed;
		}

		///<summary>What is reported of a preauthorization that did not go: that the clearinghouse did not take it only when that is sure. When the answer was lost, or it may be with the
		///payer from an earlier send, staff who read "not taken" could send it twice.</summary>
		public static string GetNotSentReason(Eclaims.ClaimLaunchReport claimLaunchReport) {
			return claimLaunchReport.IsUnconfirmed || claimLaunchReport.IsSentBefore || claimLaunchReport.ListClaimNumsNotConfirmed.Count>0 ? PredetReasons.MAY_HAVE_BEEN_SENT
				: PredetReasons.SEND_FAILED;
		}

		///<summary>Why the program does not send this preauthorization by itself: it went through the OpenPMS API before and may be with the payer, or that could not be checked. "" when it
		///may go.</summary>
		private static string GetMayBeWithPayer(long claimNum) {
			List<(long claimNum,Eclaims.ClaimDeliveryState claimDeliveryState)> listWarned=Eclaims.OpenPmsApiClaimDelivery.ReadWarned(Eclaims.OpenPmsApiClaimsToSend.CreateClient(),
				Eclaims.OpenPmsApiClaimDelivery.GetHistoryForClaims(new List<long> { claimNum }),Eclaims.OpenPmsApiClaimDelivery.GetCommBridgeFromCache,out string message);
			if(listWarned.Count>0) {
				return Eclaims.OpenPmsApiClaimDelivery.GetWarning(listWarned[0].claimDeliveryState,x => Lans.g("Eclaims",x));
			}
			return message=="" ? "" : Lans.g("Eclaims",Eclaims.OpenPmsApiClaimDelivery.QuestionNotChecked)+" "+message;
		}
		#endregion Send

		#region Alerts of PREDET-2
		///<summary>Removes the patient's alerts of PREDET-2 (AlertType.PredeterminationNotSent, 111) still in the Alerts menu, once its predeterminations
		///went out or were reported to the API. PREDET-4 raises none: the OpenPMS API's workflow alert says it (the owner, 2026-12-09).</summary>
		public static void ClearAlerts(long patNum) {
			Meth.NoCheckMiddleTierRole();
			List<AlertItem> listAlertItems;
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.TasksCommlog)) {//PLAIN-READS: those that this user has in the menu
				try {
					listAlertItems=Api.TasksArea.MyAlertReads.GetOfType(AlertType.PredeterminationNotSent).FindAll(x => x.FKey==patNum);
				}
				catch(ApiException ex) {//They stay in the menu until the next run; what was made and sent is not touched by it.
					ApiLog.Write("PREDET: the old alerts were not read: "+ex.ToLogLine());
					return;
				}
			}
			else {
				listAlertItems=AlertItems.RefreshForType(AlertType.PredeterminationNotSent).FindAll(x => x.FKey==patNum);
			}
			if(listAlertItems.Count>0 && Api.TasksArea.TaskCalls.IsOn()) {//MA-ROUTE-TASKS
				Api.TasksArea.AlertSaves.DeleteBeside(listAlertItems.Select(x => x.AlertItemNum).ToList());
			}
			else if(listAlertItems.Count>0) {
				AlertItems.Delete(listAlertItems.Select(x => x.AlertItemNum).ToList());
			}
		}
		#endregion Alerts of PREDET-2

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
			text+=", then delete preauthorization #"+claimNum.ToString(CultureInfo.InvariantCulture)+" in the patient's Account (the provider asked to "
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
			long taskNum;
			if(Api.TasksArea.TaskCalls.IsOn()) {//MA-ROUTE-TASKS: with its marks, signals and line
				taskNum=Api.TasksArea.TaskSaves.Create(task,task,new List<TaskNote>(),new List<TaskAttachment>(),new List<long>(),isMarkUnread:false).Task.TaskNum;
			}
			else {
				taskNum=Tasks.Insert(task);
				Signalods.SetInvalid(InvalidType.Task,KeyType.Task,taskNum);
				TaskUnreads.AddUnreads(task,userNum);
			}
			Logger.WriteLine("PREDET: withdraw task "+taskNum.ToString(CultureInfo.InvariantCulture)+" filed for patient "
				+patNum.ToString(CultureInfo.InvariantCulture)+".","OpenPmsApi");
			return taskNum;
		}
		#endregion Withdraw
	}
}
