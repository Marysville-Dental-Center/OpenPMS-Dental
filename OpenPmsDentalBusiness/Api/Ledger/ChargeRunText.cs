// MA-ROUTE-LEDGER (docs/specs/charges-not-finished.md): a run of finance, billing or late charges in the OpenPMS API, or an undo of them, that did not get to its end: what the window Charges Not
// Finished says of it, and which patients it lists. Without a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>A patient whose charge could not be made or deleted. Immutable.</summary>
	public sealed class ChargeRunRow {
		public long PatNum { get; }
		public string Reason { get; }
		///<summary>The save that waits for a person in Card Transactions; 0 for none.</summary>
		public long LedgerSaveNum { get; }

		public ChargeRunRow(long patNum,string reason,long ledgerSaveNum) {
			PatNum=patNum;
			Reason=reason;
			LedgerSaveNum=ledgerSaveNum;
		}
	}

	public static class ChargeRunText {
		private const string LAN="FormChargeRun";
		private const int REASON_MAX=500;
		private const int ROWS_MAX=1000;

		private static string G(string text) {
			return Lans.g(LAN,text);
		}

		///<summary>Whether it is a run of these charges: another job's has a window of its own.</summary>
		public static bool IsOfCharges(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return IsLate(workflowBillingChargeRun) || workflowBillingChargeRun.JobType==AccountChargeRuns.FeatureFinanceCharges;
		}

		public static bool IsLate(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return workflowBillingChargeRun.JobType==AccountChargeRuns.FeatureLateCharges;
		}

		public static bool IsUndo(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return workflowBillingChargeRun.IsUndo==true;
		}

		///<summary>It ended, and somebody has to do something about it: go on, undo, or look at a patient's account.</summary>
		public static bool IsUnfinished(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return BillingChargeRuns.IsEnded(workflowBillingChargeRun) && (workflowBillingChargeRun.CanContinue==true || workflowBillingChargeRun.State==BillingChargeRuns.StateFailed
				|| workflowBillingChargeRun.State==BillingChargeRuns.StateCancelled || workflowBillingChargeRun.Failures?.Count>0 || workflowBillingChargeRun.Failed>0);
		}

		///<summary>"finance charges".</summary>
		public static string GetName(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return IsLate(workflowBillingChargeRun) ? G("late charges") : workflowBillingChargeRun.Kind==AccountChargeRuns.KindBilling ? G("billing charges") : G("finance charges");
		}

		private static string GetNameWithDate(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return GetName(workflowBillingChargeRun)+(workflowBillingChargeRun.ChargeDate==null ? "" : " "+G("of")+" "+workflowBillingChargeRun.ChargeDate.Value.ToDateTime(TimeOnly.MinValue).ToShortDateString());
		}

		///<summary>What happened, in bold.</summary>
		public static string GetFirst(WorkflowBillingChargeRun workflowBillingChargeRun) {
			string subject=G("The")+" "+GetNameWithDate(workflowBillingChargeRun)+" ";
			if(!BillingChargeRuns.IsEnded(workflowBillingChargeRun)) {
				return subject+(IsUndo(workflowBillingChargeRun) ? G("are being deleted at the moment.") : G("are being made at the moment."));
			}
			if(!IsUnfinished(workflowBillingChargeRun)) {
				return subject+(IsUndo(workflowBillingChargeRun) ? G("were deleted.") : G("were made."));
			}
			return subject+(IsUndo(workflowBillingChargeRun) ? G("were not all deleted.") : G("are not finished."));
		}

		///<summary>How far it came, and what can be done now.</summary>
		public static List<string> GetLines(WorkflowBillingChargeRun workflowBillingChargeRun) {
			List<string> listLines=new List<string>();
			if(!BillingChargeRuns.IsEnded(workflowBillingChargeRun)) {
				listLines.Add(BillingChargeRuns.GetProgressText(workflowBillingChargeRun,G("accounts")));
				return listLines;
			}
			bool isUndo=IsUndo(workflowBillingChargeRun);
			int count=(isUndo ? workflowBillingChargeRun.AdjustmentsDeleted : workflowBillingChargeRun.AdjustmentsMade)??0;
			int countFailed=Math.Max(workflowBillingChargeRun.Failed??0,workflowBillingChargeRun.Failures?.Count??0);
			string how=(isUndo ? G("Charges deleted:") : G("Charges made:"))+" "+BillingChargeRuns.GetCountText(count)+".";
			if(countFailed>0) {
				how+=" "+(isUndo ? G("Could not be deleted:") : G("Could not be made:"))+" "+BillingChargeRuns.GetCountText(countFailed)+".";
			}
			if(workflowBillingChargeRun.State==BillingChargeRuns.StateCancelled) {
				how+=" "+G("It was stopped before its end.");
			}
			listLines.Add(how);
			if(countFailed==0 && workflowBillingChargeRun.State==BillingChargeRuns.StateFailed) {
				string message=BillingChargeRuns.GetMessage(workflowBillingChargeRun);
				listLines.Add(message=="" ? G("The run failed in the OpenPMS API.") : message);
			}
			if(!IsUnfinished(workflowBillingChargeRun)) {
				return listLines;
			}
			string name=GetName(workflowBillingChargeRun);
			if(isUndo) {
				listLines.Add(G("Undo Again deletes the rest. Until then no new ones can be made with this date, and the run that made them can't go on."));
			}
			else if(workflowBillingChargeRun.CanContinue==true) {
				listLines.Add(G("Go On makes those that are missing, with the settings that the run was started with. No family is charged twice."));
				listLines.Add(G("Undo deletes all")+" "+name+" "+(IsLate(workflowBillingChargeRun) ? G("of this date.") : G("of this date, also those that were entered by hand.")));
			}
			else {
				listLines.Add(G("This run can't go on any more: it went on since, or its charges were deleted since, or an undo of them did not get to its end. Look at the other alerts and at the accounts."));
			}
			return listLines;
		}

		public static bool CanGoOn(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return BillingChargeRuns.IsEnded(workflowBillingChargeRun) && !IsUndo(workflowBillingChargeRun) && workflowBillingChargeRun.CanContinue==true;
		}

		///<summary>A run that went on since may be complete by now, so its charges are not undone from here.</summary>
		public static bool CanUndo(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return workflowBillingChargeRun.ChargeDate!=null && (IsLate(workflowBillingChargeRun) || !string.IsNullOrEmpty(workflowBillingChargeRun.Kind))
				&& (CanGoOn(workflowBillingChargeRun) || (IsUndo(workflowBillingChargeRun) && IsUnfinished(workflowBillingChargeRun)));
		}

		///<summary>The question before all charges of the date are deleted, as Billing/Finance Charges and Late Charges ask it.</summary>
		public static string GetUndoQuestion(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return G("Undo all")+" "+GetName(workflowBillingChargeRun)+" "+G("for")+" "+workflowBillingChargeRun.ChargeDate!.Value.ToDateTime(TimeOnly.MinValue).ToShortDateString()+"?";
		}

		///<summary>The patients whose charge could not be made or deleted, and, after an undo, those whose charge stays.</summary>
		public static List<ChargeRunRow> GetRows(WorkflowBillingChargeRun workflowBillingChargeRun) {
			List<ChargeRunRow> listRows=(workflowBillingChargeRun.Failures??new List<WorkflowBillingChargeRunFailuresItem>()).Where(x => x!=null && x.PatNum>0).Take(ROWS_MAX)
				.Select(x => new ChargeRunRow(x.PatNum,ApiTransport.CleanText(x.Reason,REASON_MAX),Math.Max(0,x.LedgerSaveNum??0))).ToList();
			if(IsUndo(workflowBillingChargeRun)) {
				listRows.AddRange((workflowBillingChargeRun.SkippedPatNums??new List<long>()).Where(x => x>0).Take(ROWS_MAX)
					.Select(x => new ChargeRunRow(x,G("The charge stays: something is paid on it, or it is on a payment plan."),0)));
			}
			return listRows;
		}
	}
}
