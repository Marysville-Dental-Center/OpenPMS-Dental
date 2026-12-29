// MA-ROUTE-LEDGER (docs/specs/charges-not-finished.md): a run of finance, billing or late charges in the OpenPMS API, or an undo of them, that did not get to its end: what the window Charges Not
// Finished says of it, and which patients it lists. Without a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>A patient whose charge could not be made or deleted, or was left out, and why. Immutable.</summary>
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
		///<summary>Of Failures: the charge was made or deleted; only the balances are still to be aged, which the server does by itself.</summary>
		private const string CodeAgingUnfinished="aging_unfinished";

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

		private static bool IsAgingOnly(WorkflowBillingChargeRunFailuresItem workflowBillingChargeRunFailuresItem) {
			return workflowBillingChargeRunFailuresItem.Code==CodeAgingUnfinished;
		}

		///<summary>The patients whose charge could not be made or deleted.</summary>
		private static List<WorkflowBillingChargeRunFailuresItem> GetNotDone(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return (workflowBillingChargeRun.Failures??new List<WorkflowBillingChargeRunFailuresItem>()).Where(x => x!=null && !IsAgingOnly(x)).ToList();
		}

		private static int GetCountAging(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return workflowBillingChargeRun.Failures?.Count(x => x!=null && IsAgingOnly(x))??0;
		}

		///<summary>Failed counts every entry of Failures, also beyond those that are listed, so also the charges that are made and whose balances only are missing.</summary>
		private static int GetCountNotDone(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return Math.Max((workflowBillingChargeRun.Failed??0)-GetCountAging(workflowBillingChargeRun),GetNotDone(workflowBillingChargeRun).Count);
		}

		///<summary>The charges are made, and the server is still working out some balances; "" when it isn't. Nobody has to do anything.</summary>
		public static string GetBalancesText(WorkflowBillingChargeRun workflowBillingChargeRun) {
			int count=GetCountAging(workflowBillingChargeRun);
			return count==0 ? "" : G("The server is still working out the balances of these accounts, by itself:")+" "+BillingChargeRuns.GetCountText(count)+".";
		}

		///<summary>It ended, and somebody has to do something about it: go on, undo, or look at a patient's account. Not one whose charges are all made and whose balances only are missing, and not because
		///patients owed nothing any more.</summary>
		public static bool IsUnfinished(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return BillingChargeRuns.IsEnded(workflowBillingChargeRun) && (workflowBillingChargeRun.CanContinue==true || workflowBillingChargeRun.State==BillingChargeRuns.StateFailed
				|| workflowBillingChargeRun.State==BillingChargeRuns.StateCancelled || GetCountNotDone(workflowBillingChargeRun)>0);
		}

		///<summary>After Go On or Undo: whether the window stays open. For what is unfinished, and after an undo for the charges that stay, which somebody may want to look at. Not for those who owed nothing any
		///more: nobody has to do anything about them, and the closing message counts them.</summary>
		public static bool StaysOpen(WorkflowBillingChargeRun workflowBillingChargeRun) {
			return !BillingChargeRuns.IsEnded(workflowBillingChargeRun) || IsUnfinished(workflowBillingChargeRun) || (IsUndo(workflowBillingChargeRun) && workflowBillingChargeRun.SkippedPatNums?.Count>0);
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
			int countFailed=GetCountNotDone(workflowBillingChargeRun);
			int countPaidSince=isUndo ? 0 : Math.Max(workflowBillingChargeRun.PaidSince??0,workflowBillingChargeRun.PaidSincePatNums?.Count??0);
			string how=(isUndo ? G("Charges deleted:") : G("Charges made:"))+" "+BillingChargeRuns.GetCountText(count)+".";
			if(countFailed>0) {
				how+=" "+(isUndo ? G("Could not be deleted:") : G("Could not be made:"))+" "+BillingChargeRuns.GetCountText(countFailed)+".";
			}
			if(countPaidSince>0) {
				how+=" "+G("Not made, because nothing is owed any more:")+" "+BillingChargeRuns.GetCountText(countPaidSince)+".";
			}
			if(workflowBillingChargeRun.State==BillingChargeRuns.StateCancelled) {
				how+=" "+G("It was stopped before its end.");
			}
			listLines.Add(how);
			if(countFailed==0 && workflowBillingChargeRun.State==BillingChargeRuns.StateFailed) {
				string message=BillingChargeRuns.GetMessage(workflowBillingChargeRun);
				listLines.Add(message=="" ? G("The run failed in the OpenPMS API.") : message);
			}
			string balances=GetBalancesText(workflowBillingChargeRun);
			if(balances!="") {
				listLines.Add(balances);
			}
			if(!IsUnfinished(workflowBillingChargeRun)) {
				string message=BillingChargeRuns.GetMessage(workflowBillingChargeRun);
				if(workflowBillingChargeRun.State==BillingChargeRuns.StatePartlySucceeded && balances=="" && message!="") {//something else that the API has to say
					listLines.Add(message);
				}
				return listLines;
			}
			string name=GetName(workflowBillingChargeRun);
			if(isUndo) {
				listLines.Add(G("Undo Again deletes the rest. Until then no new ones can be made with this date, and the run that made them can't go on."));
			}
			else if(workflowBillingChargeRun.CanContinue==true) {
				listLines.Add(G("Go On makes those that are missing, with the settings that the run was started with. No family is charged twice."));
				listLines.Add(G("The amounts are those of its start, also where a part was paid since. A family that owes nothing any more is left out."));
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

		///<summary>READS-ACCOUNTPAY: the names that the API gives for the patients whose charge an undo left; "" for one whom the user may not see. The first 500 have one.</summary>
		public static Dictionary<long,string> GetNamesSkipped(WorkflowBillingChargeRun workflowBillingChargeRun) {
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			foreach(WorkflowSkippedPatient workflowSkippedPatient in workflowBillingChargeRun.SkippedPatients??new List<WorkflowSkippedPatient>()) {
				ApiRecordReference? apiRecordReference=workflowSkippedPatient.References.Find(x => x.Kind==nameof(RecordKind.Patient) && x.Num==workflowSkippedPatient.PatNum);
				string? name=apiRecordReference?.Withheld==true ? "" : RecordNameText.GetApiName(apiRecordReference?.Name);
				if(name!=null) {
					dictNames[workflowSkippedPatient.PatNum]=name;
				}
			}
			return dictNames;
		}

		///<summary>READS-ACCOUNTPAY: the list after an undo. One whom the user may not see is only counted. The API names the first 500; the others have their number.</summary>
		public static string GetSkippedText(WorkflowBillingChargeRun workflowBillingChargeRun) {
			Dictionary<long,string> dictNames=GetNamesSkipped(workflowBillingChargeRun);
			string text="";
			int countWithheld=0;
			foreach(long patNum in (workflowBillingChargeRun.SkippedPatNums??new List<long>()).Distinct().OrderBy(x => x)) {
				dictNames.TryGetValue(patNum,out string? name);
				if(name=="") {
					countWithheld++;
					continue;
				}
				text+="PatNum: "+patNum+(name==null ? "" : ", "+name)+"\r\n";
			}
			if(countWithheld>0) {
				text+=G("Patients that you may not see:")+" "+BillingChargeRuns.GetCountText(countWithheld)+"\r\n";
			}
			return text;
		}

		///<summary>The patients whose charge could not be made or deleted; then, after an undo, those whose charge stays, and of a run that went on those who owed nothing any more.</summary>
		public static List<ChargeRunRow> GetRows(WorkflowBillingChargeRun workflowBillingChargeRun) {
			List<ChargeRunRow> listRows=GetNotDone(workflowBillingChargeRun).Where(x => x.PatNum>0).Take(ROWS_MAX)
				.Select(x => new ChargeRunRow(x.PatNum,ApiTransport.CleanText(x.Reason,REASON_MAX),Math.Max(0,x.LedgerSaveNum??0))).ToList();
			if(IsUndo(workflowBillingChargeRun)) {
				listRows.AddRange((workflowBillingChargeRun.SkippedPatNums??new List<long>()).Where(x => x>0).Take(ROWS_MAX)
					.Select(x => new ChargeRunRow(x,G("The charge stays: something is paid on it, or it is on a payment plan."),0)));
			}
			else {
				listRows.AddRange((workflowBillingChargeRun.PaidSincePatNums??new List<long>()).Where(x => x>0).Take(ROWS_MAX)
					.Select(x => new ChargeRunRow(x,G("Nothing is owed any more, so no charge was made."),0)));
			}
			return listRows;
		}
	}
}
