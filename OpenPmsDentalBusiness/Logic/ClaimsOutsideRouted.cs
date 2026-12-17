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
			return new ApplicationException(prefix+ClaimsAreaRouted.GetUserText(apiException),apiException);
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

		///<summary>CLAIMS-MOVE-11: runs the claims area's part of a merge or move (reassignClaimReferences, safe to repeat), which comes after the
		///program has written its own tables. When it fails (not answering, a server error; a refusal, 409 or 422, is thrown at once, as retrying
		///gets the same answer) staff are asked funcAsk (null: FuncAskRetryProgram) whether to retry: Yes calls again; No leaves it, logged with
		///the IDs only, and gives back null (or throws the failure when isThrowOnCancel, or when no one can be asked).</summary>
		public static T? RunWithRetry<T>(Func<T> funcCall,string what,bool isThrowOnCancel=false,Func<string,bool>? funcAsk=null) where T:class {
			Func<string,bool>? funcAskUsed=funcAsk??FuncAskRetryProgram;
			while(true) {
				try {
					return funcCall();
				}
				catch(ApiException ex) when(ex.Status!=409 && ex.Status!=422) {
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

		///<summary>The claims area's part of a merge or move (reassignClaimReferences), after the program's own part: the rows it changed in claim and
		///claimproc together, as the program's own UPDATEs count them (etrans left out, as Providers.Merge counts none). A failure is offered to staff
		///to retry (RunWithRetry); not retried, nothing is counted. Throws ApiException for a refusal.</summary>
		public static long ReassignReferences(string kind,long fromNum,long? intoNum,long? patNum=null,Func<string,bool>? funcAsk=null) {
			string what=kind+" "+Num(fromNum)+" into "+(intoNum.HasValue ? Num(intoNum.Value) : "none");
			Dictionary<string,int>? dictRows=RunWithRetry(() => ApiClaims.ReassignClaimReferences(kind,fromNum,intoNum,patNum),what,funcAsk:funcAsk);
			if(dictRows==null) {
				return 0;
			}
			long count=0;
			foreach(KeyValuePair<string,int> pair in dictRows) {
				if(pair.Key=="claim" || pair.Key=="claimproc") {
					count+=pair.Value;
				}
			}
			return count;
		}

		///<summary>InsSubs.Delete's claimproc rows (SubscriberDeleted): a refusal in the program's words, as InsSubs.Delete words its own
		///("Not allowed to delete: ..."), as ApplicationException.
		///CLAIMS-MOVE-11: a failure is offered to staff to retry; not retried, it is thrown as before, so the subscriber is not deleted.</summary>
		public static void DeleteSubscriberClaimProcs(long insSubNum,string prefixNotAllowed,Func<string,bool>? funcAsk=null) {
			try {
				RunWithRetry(() => ApiClaims.ReassignClaimReferences(ApiClaims.ReferenceKindSubscriberDeleted,insSubNum,null),
					"SubscriberDeleted "+Num(insSubNum),isThrowOnCancel:true,funcAsk:funcAsk);
			}
			catch(ApiException ex) when(ex.Status==409) {
				throw Refused("reassignClaimReferences","subscriber "+Num(insSubNum)+" deleted",ex,prefixNotAllowed);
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
				throw new Exception(ClaimsAreaRouted.GetUserText(ex),ex);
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

		///<summary>A multi-visit group's claims through updateMultiVisitClaims, after the program wrote its procmultivisit rows: the claims the API
		///wrote (none sent for an empty group, which has no claims to change).</summary>
		public static List<long> UpdateMultiVisitClaims(string kind,IEnumerable<long> listProcNums) {
			List<long> listProcNumsSent=listProcNums.Where(x => x>0).Distinct().ToList();
			if(listProcNumsSent.Count==0) {
				return new List<long>();
			}
			return ApiClaims.UpdateMultiVisitClaims(kind,listProcNumsSent);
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
				response=ApiClaims.TransferClaimsPayAsTotal(patNum,logText);
			}
			catch(ApiException ex) when(ex.Status>=400 && ex.Status<500) {
				throw Refused("transferClaimsPayAsTotal","patient "+Num(patNum),ex);
			}
			ClaimTransferResult claimTransferResult=new ClaimTransferResult();
			claimTransferResult.ListClaimProcsInserted.AddRange(response.Inserted.Select(x => ReadClaimProc(x.ClaimProcNum??0)).Where(x => x!=null)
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
			catch(ApiException ex) when(ex.Status==409 || ex.Status==422) {
				throw Refused("detachClaimProcsFromPayPlan","payment plan "+Num(payPlanNum),ex);
			}
		}

		///<summary>Tests only: reads a claimproc instead of the database.</summary>
		public static Func<long,ClaimProc?>? FuncReadClaimProcOverride { get; set; }
		///<summary>Tests only: called instead of refreshing the procedure codes' cache.</summary>
		public static Action? FuncRefreshProcCodesOverride { get; set; }

		private static ClaimProc? ReadClaimProc(long claimProcNum) {
			if(claimProcNum<=0) {
				return null;
			}
			return FuncReadClaimProcOverride!=null ? FuncReadClaimProcOverride(claimProcNum) : ClaimProcs.GetOneClaimProc(claimProcNum);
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
			ClaimsRoutedCreate claimsRoutedCreate=ClaimsAreaRouted.CreateClaims(request,apiQuestion => null);
			if(claimsRoutedCreate.ErrorText!="" || claimsRoutedCreate.IsCancelled || claimsRoutedCreate.ListClaims.Count==0) {
				throw new ApplicationException(claimsRoutedCreate.ErrorText!="" ? claimsRoutedCreate.ErrorText
					: "The OpenPMS API made no automatic ortho claim for procedure "+Num(procedure.ProcNum)+".");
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
		///<summary>The claims area's tables (section 1), whose rows only the API writes with the area served.</summary>
		private static readonly string[] _arrayAreaTables=new[] { "claim","claimproc","claimattach","claimattachkind","claimtracking","claimvalcodelog",
			"claimcondcodelog","claimsnapshot","claimpayment","etrans","etransmessagetext","etrans835","etrans835attach" };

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
