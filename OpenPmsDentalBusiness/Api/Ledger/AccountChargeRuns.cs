// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.14): Billing/Finance Charges and Late Charges through the OpenPMS API: each Run and each Undo is a run of the API's job, which chooses the families,
// makes or deletes the adjustments, keeps the last run's date and settings, writes the security log and runs aging. The program starts it, shows how far it is, and can stop it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class AccountChargeRuns {
		public const string FeatureFinanceCharges="FinanceCharges";
		public const string FeatureLateCharges="LateCharges";
		public const string KindFinance="Finance";
		public const string KindBilling="Billing";
		public const string CodeChargedRecently="charged_recently";
		public const string CodeLowApr="low_apr";
		///<summary>A run whose progress cannot be read this many times one after the other is no longer watched; it goes on in the API.</summary>
		private const int COUNT_READS_FAILED_MAX=20;

		///<summary>Tests only: the wait between two reads of the progress.</summary>
		public static TimeSpan? IntervalForTests { get; set; }

		///<summary>READS-ACCOUNTPAY: for the names of those that a run left out. In a build that reads the ledger through the API it throws ApiException.</summary>
		public static List<Patient> GetPatients(List<long> listPatNums) {
			if(!ApiRouting.IsReadInThisBuild(ApiArea.Ledger)) {
				return Patients.GetLimForPats(listPatNums);
			}
			const int COUNT_ASKED=500;
			List<long> listPatNumsLeft=listPatNums.Distinct().OrderBy(x => x).ToList();
			List<Patient> listPatients=new List<Patient>();
			for(int i=0;i<listPatNumsLeft.Count;i+=COUNT_ASKED) {
				listPatients.AddRange(ApiRows.List(new PatientFilter { PatNums=listPatNumsLeft.Skip(i).Take(COUNT_ASKED).ToList() }).OrderBy(x => x.PatNum));
			}
			return listPatients;
		}

		///<summary>saved: the window. The questions of listAnswered are the ones the window has asked.</summary>
		public static WorkflowBillingChargeRun RunFinance(object saved,WorkflowFinanceChargeRequest workflowFinanceChargeRequest,string[] listAnswered,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=ProcedureCalls.ToBody(workflowFinanceChargeRequest);
			foreach(string code in listAnswered) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
			return Start(saved,ApiOperations.RunFinanceCharges,body,funcAsk);
		}

		public static WorkflowBillingChargeRun UndoFinance(object saved,string kind,DateTime dateCharge) {
			return Start(saved,ApiOperations.UndoFinanceCharges,new JsonObject { ["Kind"]=kind,["ChargeDate"]=PaymentSaves.ToDate(dateCharge) },null);
		}

		public static WorkflowBillingChargeRun RunLate(object saved,WorkflowLateChargeRequest workflowLateChargeRequest) {
			return Start(saved,ApiOperations.RunLateCharges,ProcedureCalls.ToBody(workflowLateChargeRequest),null);
		}

		public static WorkflowBillingChargeRun UndoLate(object saved,DateTime dateCharge) {
			return Start(saved,ApiOperations.UndoLateCharges,new JsonObject { ["ChargeDate"]=PaymentSaves.ToDate(dateCharge) },null);
		}

		private const string CodeRunStopped="run_stopped";

		///<summary>The run that keeps a new one from starting because it did not get to its end, from the API's refusal; 0 for any other. Undo it, or go on with it.</summary>
		public static long GetRunNumStopped(ApiException apiException) {
			return apiException.Code==CodeRunStopped ? apiException.RunNum : 0;
		}

		///<summary>Goes on with a run that was stopped or failed on its way, with its own settings: a family it has dealt with is left out.</summary>
		public static WorkflowBillingChargeRun Continue(object saved,WorkflowBillingChargeRun workflowBillingChargeRun) {
			return Start(saved,workflowBillingChargeRun.JobType==FeatureLateCharges ? ApiOperations.RunLateCharges : ApiOperations.RunFinanceCharges,
				new JsonObject { ["ContinueRunNum"]=workflowBillingChargeRun.RunNum },null);
		}

		private static WorkflowBillingChargeRun Start(object saved,ApiOperation apiOperation,JsonObject body,Func<ApiQuestion,string?>? funcAsk) {
			return LedgerCalls.Save<WorkflowBillingChargeRun>(saved,apiOperation,body,funcAsk,isCreating:true,what:"run").Value!;
		}

		public static WorkflowBillingChargeRun Read(long runNum) {
			return LedgerCalls.Read<WorkflowBillingChargeRun>(ApiOperations.GetBillingChargeRun,LedgerCalls.Path("RunNum",runNum)).Value!;
		}

		///<summary>Asks the API to stop the run after the family it is at.</summary>
		public static void Stop(long runNum) {
			LedgerCalls.GetSession().Send<WorkflowRun>(new ApiCall(ApiOperations.CancelWorkflowRun) { PathValues=LedgerCalls.Path("RunNum",runNum) });
		}

		///<summary>Reads the run until it ended, and returns it as it is then. actionProgress gets each answer. Throws ApiException when it cannot be read for a while, and OperationCanceledException when
		///the window stops watching: the run goes on in both cases.</summary>
		public static WorkflowBillingChargeRun WaitForEnd(WorkflowBillingChargeRun workflowBillingChargeRun,Action<WorkflowBillingChargeRun> actionProgress,CancellationToken cancellationToken) {
			int countReadsFailed=0;
			while(!BillingChargeRuns.IsEnded(workflowBillingChargeRun)) {
				actionProgress(workflowBillingChargeRun);
				cancellationToken.WaitHandle.WaitOne(IntervalForTests??BillingChargeRuns.PollInterval);
				cancellationToken.ThrowIfCancellationRequested();
				try {
					workflowBillingChargeRun=Read(workflowBillingChargeRun.RunNum);
					countReadsFailed=0;
				}
				catch(ApiUnavailableException) when(++countReadsFailed<COUNT_READS_FAILED_MAX) {
					//asked again: the run goes on in the API
				}
			}
			return workflowBillingChargeRun;
		}
	}
}
