// CLAIMS-MOVE-9 (docs/specs/claims-move-program.md, sections 4.1, 4.2, 4.5, 4.8 and 8): the writers of the claims area outside the claim windows,
// with the area served by the OpenPMS API: each runs the program's own part (its own tables, its checks, which read) and calls its operation
// where the program wrote the area's tables, then leaves the caller's objects as the program's code leaves them. With the area not served the
// program's own code runs, unchanged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>CLAIMS-MOVE-12: the claims area's part of a program writer failed (the OpenPMS API did not answer, or refused), in the API's words.
	///An ApplicationException, as the program's own writers throw, so the windows that catch those show it; a caller that must tell it from the
	///program's own refusals (the plan repair, InsSubs.ValidatePlanNum) catches this type.
	///NAMES-API: its message keeps the records by number (a crash report and the logs write it); GetUserText names them, for a message box.</summary>
	public class ClaimsAreaFailedException:ApplicationException {
		private readonly string _prefix;

		public ClaimsAreaFailedException(string message,Exception inner,string prefix=""):base(message,inner) {
			_prefix=prefix;
		}

		///<summary>The message for staff, the records named (ClaimsAreaRouted.GetUserText); shown only, never logged.</summary>
		public string GetUserText() {
			return InnerException is ApiException apiException ? _prefix+ClaimsAreaRouted.GetUserText(apiException) : Message;
		}

		///<summary>For a log: the API's code and request, never the reason of its refusal, which Message carries for the screen.</summary>
		public string GetLogText() {
			return InnerException is ApiException apiException ? apiException.ToLogLine() : Message;
		}
	}

	public static class ClaimsOutsideRouted {
		///<summary>Whether the claims area is served now. The API owning the area and not answering counts as served: nothing of the area is written
		///directly then, and the operation's call reports the API not answering.</summary>
		public static bool IsServedNow() {
			try {
				return ApiClaims.IsClaimsAreaServed();
			}
			catch(ApiException) {
				return true;
			}
		}

		///<summary>A refusal in staff's words, logged with its code, as ApplicationException (what the program's own writers throw), prefix put before
		///the API's words.</summary>
		public static ApplicationException Refused(string operationId,string what,ApiException apiException,string prefix="") {
			ApiLog.Write("CLAIMS-MOVE: "+operationId+" ("+what+") refused: "+apiException.ToLogLine());
			return new ClaimsAreaFailedException(prefix+ClaimsAreaRouted.GetPlainText(apiException),apiException,prefix);
		}

		///<summary>CLAIMS-MOVE-12: the program's way to show staff a message from a writer outside the windows (the API's words when the claims
		///area's part failed and the program's own part goes on), set once at start-up as FuncAskRetryProgram is; null: logged only.</summary>
		public static Action<string>? ActionShowProgram { get; set; }

		///<summary>CLAIMS-MOVE-12: shows the API's words for a failure the writer goes on after (logged by the caller with the IDs).</summary>
		public static void ShowFailure(ApiException apiException) {
			ActionShowProgram?.Invoke(ClaimsAreaRouted.GetUserText(apiException));
		}

		///<summary>CLAIMS-MOVE-12 (F3): whether asking again can get another answer: the API did not answer, or answered 5xx, 408 or 429, or that it can't
		///say whether it saved (409 save_in_doubt: a merge's part is safe to repeat), or that someone else is saving the same (409 record_busy). Every other answer (400, 403, 404, 409, 412, 422) is a refusal a retry repeats.</summary>
		public static bool IsRetryable(ApiException apiException) {
			return apiException.Status==0 || apiException.Status>=500 || apiException.Status==408 || apiException.Status==429 || apiException.IsSaveInDoubt || apiException.IsRecordBusy;
		}

		private static string Num(long num) {
			return num.ToString(CultureInfo.InvariantCulture);
		}

		#region Merges and moves (G8)
		///<summary>The words of the Retry question when the claims area's part of a merge or move failed.</summary>
		public const string MessageRetryReassign="The OpenPMS API could not update the claims for this change. Retry?";

		///<summary>CLAIMS-MOVE-11: the program's asker for the Retry question of a merge or move (Yes: retry), set once at start-up as
		///ClaimsNextInsurance.FuncAskProgram is; null where no one can be asked (the failure is then thrown, as before).</summary>
		public static Func<string,bool>? FuncAskRetryProgram { get; set; }

		///<summary>CLAIMS-MOVE-11: runs the claims area's part of a merge or move (reassignClaimReferences, safe to repeat). When it fails in a way a
		///retry can change (CLAIMS-MOVE-12, F3: no answer, 5xx, 408 or 429, IsRetryable; any other refusal is thrown at once, as retrying gets the same
		///answer) staff are asked funcAsk (null: FuncAskRetryProgram) whether to retry: Yes calls again; No leaves it, logged with the IDs only, and
		///gives back null (or throws the failure when isThrowOnCancel, or when no one can be asked).</summary>
		public static T? RunWithRetry<T>(Func<T> funcCall,string what,bool isThrowOnCancel=false,Func<string,bool>? funcAsk=null) where T:class {
			Func<string,bool>? funcAskUsed=funcAsk??FuncAskRetryProgram;
			while(true) {
				try {
					return funcCall();
				}
				catch(ApiException ex) when(IsRetryable(ex)) {
					ApiLog.Write("CLAIMS-MOVE: reassignClaimReferences ("+what+") failed: "+ex.ToLogLine());
					if(funcAskUsed==null) {
						throw;
					}
					if(funcAskUsed(Lans.g("ClaimsOutsideRouted",MessageRetryReassign))) {
						continue;
					}
					ApiLog.Write("CLAIMS-MOVE: reassignClaimReferences ("+what+") not retried: staff chose not to; the claims keep the old reference.");
					if(isThrowOnCancel) {
						throw;
					}
					return null;
				}
			}
		}

		private static string What(string kind,long fromNum,long? intoNum) {
			return kind+" "+Num(fromNum)+" into "+(intoNum.HasValue ? Num(intoNum.Value) : "none");
		}

		///<summary>The rows reassignClaimReferences changed in claim and claimproc together, as the program's own UPDATEs count them (etrans left out, as
		///Providers.Merge counts none).</summary>
		private static long CountRows(Dictionary<string,int> dictRows) {
			long count=0;
			foreach(KeyValuePair<string,int> pair in dictRows) {
				if(pair.Key=="claim" || pair.Key=="claimproc") {
					count+=pair.Value;
				}
			}
			return count;
		}

		///<summary>The claims area's part of a merge or move (reassignClaimReferences), after the program's own part: the rows it changed (CountRows).
		///A failure a retry can change is offered to staff to retry (RunWithRetry); not retried, nothing is counted. CLAIMS-MOVE-12 (F2): a refusal
		///(or a failure no one can be asked about) is logged with the IDs and shown in the API's words, and nothing is counted, so the caller writes
		///its own log and signal as the program's code does; the claims keep the old reference.</summary>
		public static long ReassignReferences(string kind,long fromNum,long? intoNum,long? patNum=null,Func<string,bool>? funcAsk=null) {
			TryReassignReferences(kind,fromNum,intoNum,patNum,out long count,funcAsk);
			return count;
		}

		///<summary>ReassignReferences, true when the API changed the claims (count the rows it changed); false when it refused, or failed and was not
		///retried (logged with the IDs; a refusal shown in the API's words). isOutageQuiet (F4, a save that changed nothing the claims hold): a
		///failure a retry can change is logged only, with no question and nothing shown.</summary>
		public static bool TryReassignReferences(string kind,long fromNum,long? intoNum,long? patNum,out long count,Func<string,bool>? funcAsk=null,
			bool isOutageQuiet=false)
		{
			count=0;
			string what=What(kind,fromNum,intoNum);
			Func<string,bool>? funcAskUsed=isOutageQuiet ? (text => false) : funcAsk;
			Dictionary<string,int>? dictRows;
			try {
				dictRows=RunWithRetry(() => ApiClaims.ReassignClaimReferences(kind,fromNum,intoNum,patNum),what,funcAsk:funcAskUsed);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: reassignClaimReferences ("+what+") refused: "+ex.ToLogLine()+"; the claims keep the old reference.");
				ShowFailure(ex);
				return false;
			}
			if(dictRows==null) {
				return false;
			}
			count=CountRows(dictRows);
			return true;
		}

		///<summary>CLAIMS-MOVE-12 (F2): the claims area's part of a provider or referral merge, called before the program's own writes (the API's Provider
		///and Referral kinds read none of the program's rows): the rows it changed (CountRows). A failure a retry can change is offered to staff to
		///retry; a refusal, or a failure not retried, throws ClaimsAreaFailedException in the API's words, so the merge stops with nothing written.
		///</summary>
		public static long ReassignReferencesFirst(string kind,long fromNum,long intoNum,Func<string,bool>? funcAsk=null) {
			string what=What(kind,fromNum,intoNum);
			Dictionary<string,int>? dictRows;
			try {
				dictRows=RunWithRetry(() => ApiClaims.ReassignClaimReferences(kind,fromNum,intoNum,null),what,isThrowOnCancel:true,funcAsk:funcAsk);
			}
			catch(ApiException ex) {
				throw Refused("reassignClaimReferences",what,ex);
			}
			return dictRows==null ? 0 : CountRows(dictRows);
		}

		///<summary>CLAIMS-MOVE-12 (F2): Carriers.Combine's etrans through reassignClaimReferences (Carrier), one call per carrier combined, after the
		///plans moved: the carriers whose etrans the API moved. A carrier it did not move (refused, or not retried) is left out, and the caller keeps
		///it (deletes only the ones given back), so no etrans points at a carrier that is gone.</summary>
		public static List<long> ReassignCarriers(List<long> listCarrierNumsFrom,long carrierNumInto,Func<string,bool>? funcAsk=null) {
			List<long> listCarrierNumsMoved=new List<long>();
			for(int i=0;i<listCarrierNumsFrom.Count;i++) {
				if(TryReassignReferences(ApiClaims.ReferenceKindCarrier,listCarrierNumsFrom[i],carrierNumInto,null,out _,funcAsk)) {
					listCarrierNumsMoved.Add(listCarrierNumsFrom[i]);
					continue;
				}
				ApiLog.Write("CLAIMS-MOVE: carrier "+Num(listCarrierNumsFrom[i])+" kept: its etrans were not moved into carrier "+Num(carrierNumInto)+".");
			}
			return listCarrierNumsMoved;
		}

		///<summary>InsSubs.Delete's claimproc rows (SubscriberDeleted), called before the program drops the subscriber's coverage (CLAIMS-MOVE-12, F1),
		///so a failure leaves everything as it was: a refusal (409, 422) in the program's words after its prefix, as InsSubs.Delete words its own
		///("Not allowed to delete: ..."); any other failure in the API's words; both as ClaimsAreaFailedException (an ApplicationException).
		///CLAIMS-MOVE-11: a failure a retry can change is offered to staff to retry; not retried, it is thrown, so the subscriber is not deleted.
		///CLAIMS-MOVE-13 (S26): isPlanRepair for the plan repair (InsSubs.ValidatePlanNum, which checks no permission): Context PlanRepair.</summary>
		public static void DeleteSubscriberClaimProcs(long insSubNum,string prefixNotAllowed,Func<string,bool>? funcAsk=null,bool isPlanRepair=false) {
			string? context=isPlanRepair ? ApiClaims.ContextPlanRepair : null;
			try {
				RunWithRetry(() => ApiClaims.ReassignClaimReferences(ApiClaims.ReferenceKindSubscriberDeleted,insSubNum,null,context:context),
					"SubscriberDeleted "+Num(insSubNum),isThrowOnCancel:true,funcAsk:funcAsk);
			}
			catch(ApiException ex) {
				string prefix=(ex.Status==409 && !ex.IsSaveInDoubt && !ex.IsRecordBusy) || ex.Status==422 ? prefixNotAllowed : "";
				throw Refused("reassignClaimReferences","subscriber "+Num(insSubNum)+" deleted",ex,prefix);
			}
		}
		#endregion Merges and moves (G8)

		#region Procedures (G4, G6, G7)
		///<summary>Procedures.Delete's claimproc rows through deleteProcedureClaimProcs (the program's ValidateDelete ran first unless forced): a
		///refusal in the program's words as Exception, as ValidateDelete throws its own.</summary>
		public static void DeleteProcedureClaimProcs(long procNum,bool isForce) {
			try {
				ApiClaims.DeleteProcedureClaimProcs(procNum,isForce);
			}
			catch(ApiException ex) when(ex.Status==409 || ex.Status==422) {
				ApiLog.Write("CLAIMS-MOVE: deleteProcedureClaimProcs for procedure "+Num(procNum)+" refused: "+ex.ToLogLine());
				throw new Exception(ClaimsAreaRouted.GetPlainText(ex),ex);//NAMES-API: an exception's message is logged: numbers only
			}
		}

		///<summary>ClaimProcs.InsertClaimProcForInsHist through saveInsuranceHistoryClaimProcs (Inserted): the procedure's InsHist row on the subscriber,
		///the procedure already written.</summary>
		public static void InsertInsHist(Procedure procedure,long insSubNum) {
			ApiClaims.SaveInsuranceHistoryClaimProcs(procedure.ProcNum,insSubNum,ApiClaims.InsHistInserted);
		}

		///<summary>ClaimProcs.UpdateClaimProcForInsHist through saveInsuranceHistoryClaimProcs (DateChanged), once per procedure: the rows in memory set
		///as the program sets them (the date on every row, InsHist on the subscriber's), the API writing the same from the procedure's new date.</summary>
		public static void UpdateInsHist(List<ClaimProc> listClaimProcs,DateTime date,long insSubNum) {
			for(int i=0;i<listClaimProcs.Count;i++) {
				if(listClaimProcs[i].InsSubNum==insSubNum) {
					listClaimProcs[i].Status=ClaimProcStatus.InsHist;
				}
				listClaimProcs[i].ProcDate=date;
			}
			foreach(long procNum in listClaimProcs.Select(x => x.ProcNum).Where(x => x>0).Distinct().ToList()) {
				ApiClaims.SaveInsuranceHistoryClaimProcs(procNum,insSubNum,ApiClaims.InsHistDateChanged);
			}
		}

		///<summary>CLAIMS-MOVE-12 (F7): an insurance history save's claims part (actionSaveInsHist: ClaimProcs.InsertClaimProcForInsHist or
		///UpdateClaimProcForInsHist, through saveInsuranceHistoryClaimProcs with the area served), after the procedure was written. When the API fails,
		///actionUndo (a new procedure: deleting it again; null for a moved one, whose date stays saved) runs and ClaimsAreaFailedException is thrown in
		///the API's words, for the caller to report as it reports its own failures. With the area not served the program's writes run, unchanged.
		///</summary>
		public static void SaveInsHistOrUndo(Action actionSaveInsHist,long procNum,string what,Action<long>? actionUndo) {
			try {
				actionSaveInsHist();
			}
			catch(ApiException ex) {
				actionUndo?.Invoke(procNum);
				throw Refused("saveInsuranceHistoryClaimProcs","procedure "+Num(procNum)+" "+what,ex);
			}
		}

		///<summary>A multi-visit group's claims through updateMultiVisitClaims, after the program wrote its procmultivisit rows: the claims the API
		///wrote (none sent for an empty group, which has no claims to change).</summary>
		public static List<long> UpdateMultiVisitClaims(string kind,IEnumerable<long> listProcNums) {
			List<long> listProcNumsSent=listProcNums.Where(x => x>0).Distinct().ToList();
			if(listProcNumsSent.Count==0) {
				return new List<long>();
			}
			try {
				return ApiClaims.UpdateMultiVisitClaims(kind,listProcNumsSent);
			}
			catch(ApiException ex) {
				//CLAIMS-MOVE-12 (F5): the program's claim loop could not fail here; the procedures and the group rows are saved, the claims stay as they were.
				ApiLog.Write("CLAIMS-MOVE: updateMultiVisitClaims ("+kind+") for procedures "+string.Join(",",listProcNumsSent.Select(Num))+" failed: "
					+ex.ToLogLine()+"; the claims keep their status.");
				ShowFailure(ex);
				return new List<long>();
			}
		}
		#endregion Procedures (G4, G6, G7)

		///<summary>Edit All Procedures' save: the rows changed in memory since they were read (by key), which the program's UpdateMany writes; rows not
		///read (none) are left out.</summary>
		public static List<ClaimProc> GetChangedClaimProcs(List<ClaimProc> listClaimProcs,List<ClaimProc> listClaimProcsRead) {
			List<ClaimProc> listClaimProcsChanged=new List<ClaimProc>();
			for(int i=0;i<listClaimProcs.Count;i++) {
				ClaimProc? claimProcRead=listClaimProcsRead.Find(x => x.ClaimProcNum==listClaimProcs[i].ClaimProcNum);
				if(claimProcRead!=null && Crud.ClaimProcCrud.UpdateComparison(listClaimProcs[i],claimProcRead)) {
					listClaimProcsChanged.Add(listClaimProcs[i]);
				}
			}
			return listClaimProcsChanged;
		}

		#region Account and payment plans (G11)
		///<summary>PaymentEdit.TransferClaimsPayAsTotal through transferClaimsPayAsTotal (its ZZZFIX step, the transfer and the security log the
		///API's): the rows made, as the program's result holds them; the procedure codes refreshed when a placeholder procedure was made, as the
		///program refreshes them. A refusal throws ApplicationException, as the program's transfer does.</summary>
		public static ClaimTransferResult TransferClaimsPayAsTotal(long patNum,string logText) {
			TransferClaimsPayAsTotalResponse response;
			try {
				//CLAIMS-MOVE-13 (S24): the program's current clinic, for the unearned split of a claim with no procedure rows.
				response=ApiClaims.TransferClaimsPayAsTotal(patNum,logText,Clinics.ClinicNum);
			}
			catch(ApiException ex) {//CLAIMS-MOVE-12 (F8): every failure, the API not answering included; nothing is written before the call.
				throw Refused("transferClaimsPayAsTotal","patient "+Num(patNum),ex);
			}
			ClaimTransferResult claimTransferResult=new ClaimTransferResult();
			claimTransferResult.ListClaimProcsInserted.AddRange(response.Inserted.Select(x => ReadClaimProc(x.ClaimProcNum??0)).Where(x => x!=null)
				.Select(x => x!));
			//CLAIMS-MOVE-13 (S24): the unearned splits the API made, read back as the program's result holds them (Family Balancer counts them).
			claimTransferResult.ListPaySplitsInserted.AddRange((response.PaySplitNums??new List<long>()).Select(ReadPaySplit).Where(x => x!=null)
				.Select(x => x!));
			if((response.ProcNumsMade?.Count??0)>0 && FuncRefreshProcCodesOverride==null && !ProcedureCodes.GetContainsKey("ZZZFIX")) {
				Cache.Refresh(InvalidType.ProcCodes);
			}
			FuncRefreshProcCodesOverride?.Invoke();
			return claimTransferResult;
		}

		///<summary>PaymentEdit.InsertInsOverpayResult through transferInsuranceOverpayments, for the family of the result's rows: the API works the
		///redistribution out again from the database (the same rule) and inserts what the program would; the result's supplemental rows take the
		///numbers the API gave. Nothing is sent when the result has nothing to insert, as the program inserts nothing then.</summary>
		public static void InsertInsOverpayResult(InsOverpayResult insOverpayResult,string logText) {
			if(insOverpayResult.ListClaimProcSupplementals.Count==0) {
				return;
			}
			long patNum=insOverpayResult.ListClaimProcSupplementals[0].PatNum;
			Payment? payment=insOverpayResult.ListPayNumPaySplitsGroups.Select(x => x.Payment).FirstOrDefault(x => x!=null);
			TransferInsuranceOverpaymentsResponse response;
			try {
				response=ApiClaims.TransferInsuranceOverpayments(patNum,payment?.PayDate,payment==null || payment.PayType==0 ? (long?)null : payment.PayType,
					logText);
			}
			catch(ApiException ex) when(ex.Status>=400 && ex.Status<500) {
				throw Refused("transferInsuranceOverpayments","patient "+Num(patNum),ex);
			}
			for(int i=0;i<insOverpayResult.ListClaimProcSupplementals.Count && i<response.Supplementals.Count;i++) {
				insOverpayResult.ListClaimProcSupplementals[i].ClaimProcNum=response.Supplementals[i].ClaimProcNum??0;
			}
			for(int i=0;i<insOverpayResult.ListPayNumPaySplitsGroups.Count && i<response.PayNums.Count;i++) {
				insOverpayResult.ListPayNumPaySplitsGroups[i].PayNum=response.PayNums[i];
				if(insOverpayResult.ListPayNumPaySplitsGroups[i].Payment!=null) {
					insOverpayResult.ListPayNumPaySplitsGroups[i].Payment.PayNum=response.PayNums[i];
				}
			}
		}

		///<summary>PayPlans.Delete's claimproc step through detachClaimProcsFromPayPlan: a refusal in the program's words as ApplicationException, as
		///PayPlans.Delete throws its own.</summary>
		public static void DetachClaimProcsFromPayPlan(long payPlanNum) {
			try {
				ApiClaims.DetachClaimProcsFromPayPlan(payPlanNum);
			}
			catch(ApiException ex) {//CLAIMS-MOVE-12 (F8): every failure, the API not answering included; nothing is written before the call.
				throw Refused("detachClaimProcsFromPayPlan","payment plan "+Num(payPlanNum),ex);
			}
		}

		///<summary>Tests only: reads a claimproc instead of the database.</summary>
		public static Func<long,ClaimProc?>? FuncReadClaimProcOverride { get; set; }
		///<summary>Tests only: reads a split instead of the database.</summary>
		public static Func<long,PaySplit?>? FuncReadPaySplitOverride { get; set; }
		///<summary>Tests only: called instead of refreshing the procedure codes' cache.</summary>
		public static Action? FuncRefreshProcCodesOverride { get; set; }

		private static ClaimProc? ReadClaimProc(long claimProcNum) {
			if(claimProcNum<=0) {
				return null;
			}
			return FuncReadClaimProcOverride!=null ? FuncReadClaimProcOverride(claimProcNum) : ClaimProcs.GetOneClaimProc(claimProcNum);
		}

		private static PaySplit? ReadPaySplit(long splitNum) {
			if(splitNum<=0) {
				return null;
			}
			return FuncReadPaySplitOverride!=null ? FuncReadPaySplitOverride(splitNum) : PaySplits.GetOne(splitNum);
		}
		#endregion Account and payment plans (G11)

		#region Ortho Auto Claims and repeat charges (G5)
		///<summary>Claims.CreateClaimForOrthoProc through createClaimsFromProcedures (Source OrthoAuto): the claim the API made, read back. A refusal
		///throws ApplicationException in the API's words.</summary>
		public static Claim CreateOrthoClaim(string claimType,PatPlan patPlan,InsPlan insPlan,InsSub insSub,Procedure procedure,DateTime dateBanding,
			int totalMonths)
		{
			CreateClaimsFromProceduresRequest request=new CreateClaimsFromProceduresRequest { PatNum=procedure.PatNum,
				ProcNums=new List<long> { procedure.ProcNum },ClaimType=claimType,Source=ApiClaims.SourceOrthoAuto,PatPlanNum=patPlan.PatPlanNum,
				PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=patPlan.Relationship.ToString(),
				OrthoDateBanding=dateBanding.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(dateBanding),OrthoMonthsTreat=Math.Max(0,Math.Min(255,totalMonths)) };
			ClaimsRoutedCreate claimsRoutedCreate=ClaimsAreaRouted.CreateClaims(request,apiQuestion => null,OrthoAutoClaims.MakeKey(procedure.ProcNum,patPlan.PatPlanNum));
			if(claimsRoutedCreate.Failure!=null) {
				throw new OrthoAutoClaimException(claimsRoutedCreate.ErrorTextPlain,claimsRoutedCreate.Failure,OrthoAutoClaims.IsSurelyNotMade(claimsRoutedCreate.Failure));
			}
			if(claimsRoutedCreate.IsCancelled || claimsRoutedCreate.ListClaims.Count==0) {//a question nobody can be asked here made nothing; an answer without a claim says too little
				throw new OrthoAutoClaimException("The OpenPMS API made no automatic ortho claim for "+RecordReferenceText.Of(RecordKind.Procedure,procedure.ProcNum)+".",null,
					claimsRoutedCreate.IsCancelled);
			}
			return claimsRoutedCreate.ListClaims[0];
		}

		///<summary>RepeatCharges.AddClaimsHelper's claims through createClaimsFromProcedures (Source RepeatCharge): the estimates, the claim, its
		///totals and the secondary claim are the API's, as the program makes them; the claims it made read back. A refusal is logged and makes no
		///claim, as the program's helper returns none when it makes none.</summary>
		public static List<Claim> CreateRepeatChargeClaims(Procedure procedure,string claimType) {
			CreateClaimsFromProceduresRequest request=new CreateClaimsFromProceduresRequest { PatNum=procedure.PatNum,
				ProcNums=new List<long> { procedure.ProcNum },ClaimType=claimType,Source=ApiClaims.SourceRepeatCharge };
			return ClaimsAreaRouted.CreateClaims(request,apiQuestion => null).ListClaims;
		}
		#endregion Ortho Auto Claims and repeat charges (G5)
	}

	///<summary>CLAIMS-MOVE-9 (G12): Database Maintenance's claim checks with the claims area served: their fixes (and dbmlog rows) are the API's
	///runClaimsMaintenanceCheck; Check and Breakdown read, and stay the program's. DatesNoZeros and TablesWithClinicNumNegative fix the area's tables
	///through the API and the rest themselves.</summary>
	public static class ClaimsMaintenanceRouted {
		///<summary>The claims area's tables (section 1), whose rows only the API writes with the area served; insbluebooklog is written with an estimate.</summary>
		private static readonly string[] _arrayAreaTables=new[] { "claim","claimproc","claimattach","claimattachkind","claimtracking","claimvalcodelog",
			"claimcondcodelog","claimsnapshot","claimpayment","etrans","etransmessagetext","etrans835","etrans835attach","insbluebooklog" };

		public static bool IsAreaTable(string tableName) {
			return _arrayAreaTables.Contains(tableName.ToLowerInvariant());
		}

		///<summary>Whether a check's Fix goes to the API (Fix, the area served or the API owning it and not answering).</summary>
		public static bool IsFixServed(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && ClaimsOutsideRouted.IsServedNow();
		}

		///<summary>The check's Fix through runClaimsMaintenanceCheck: the program's log text as the API answers it, or, when the API cannot run it, a line
		///naming the check and the API's words (no patient data).</summary>
		public static string RunFix(string checkName,bool verbose,long patNum=0) {
			return RunFix(checkName,verbose,patNum,out _);
		}

		///<summary>RunFix with the rows the API fixed (0 when it could not run).</summary>
		public static string RunFix(string checkName,bool verbose,long patNum,out int numberFixed) {
			numberFixed=0;
			ClaimsMaintenanceCheckResult result;
			try {
				result=ApiClaims.RunClaimsMaintenanceCheck(checkName,isFix:true,verbose,patNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: runClaimsMaintenanceCheck "+checkName+" (Fix) refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
			numberFixed=result.NumberFound;
			return result.Log??"";
		}
	}
}
