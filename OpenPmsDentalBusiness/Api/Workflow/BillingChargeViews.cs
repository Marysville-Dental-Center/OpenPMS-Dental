// OS-BILLING (docs/specs/od-service-jobs-api.md, section 7; the service design's section 11): what the Recurring Charges list and the Family
// Balancer window make of the OpenPMS API's billing operations: the list's rows and their notes (a card in doubt, a processor the API cannot use),
// which chosen cards are sent and which are asked about first, the question for a card in doubt, and the Family Balancer's requests from the
// window's options. No window code: the windows only draw this; the tests check it without a window or a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>A card of the Recurring Charges list: the API's row, and the patient's name and clinic the program reads itself.</summary>
	public sealed class RecurringChargeRow {
		public WorkflowRecurringChargeDue Due { get; }
		public string PatName { get; set; }="";
		public string ClinicText { get; set; }="";

		public RecurringChargeRow(WorkflowRecurringChargeDue workflowRecurringChargeDue) {
			Due=workflowRecurringChargeDue;
		}

		public bool IsActive {
			get {
				return Due.IsRecurringActive??true;
			}
		}

		///<summary>An earlier attempt's outcome is not known: the card is not charged until a person settles it.</summary>
		public bool IsInDoubt {
			get {
				return (Due.InDoubtRecurringChargeNum??0)>0;
			}
		}

		public string Note {
			get {
				return RecurringChargeList.GetNote(Due);
			}
		}
	}

	///<summary>The cards a Send goes on with: those to charge, the inactive ones taken out (the window unchecks them), those in doubt (asked about one
	///by one first) and those whose processor the API cannot use (left out, said).</summary>
	public sealed class RecurringChargeSend {
		public List<RecurringChargeRow> ListToCharge { get; }=new List<RecurringChargeRow>();
		public List<RecurringChargeRow> ListInactive { get; }=new List<RecurringChargeRow>();
		public List<RecurringChargeRow> ListInDoubt { get; }=new List<RecurringChargeRow>();
		public List<RecurringChargeRow> ListNotUsable { get; }=new List<RecurringChargeRow>();
	}

	///<summary>Which amounts of a Recurring Charges row are bold (Open Dental's rule, ported). As in Open Dental the window ticks and hides Hide
	///Bold, so it never shows (the owner, 2026-12-12, "As Open Dental: no bold").</summary>
	public enum RecurringChargeBold {
		///<summary>The amounts agree (or the difference is below zero and the card may be charged without a balance).</summary>
		None,
		///<summary>The balance and payment plan due exceed the repeating amount: Repeat Amt and Charge Amt bold.</summary>
		RepeatAndCharge,
		///<summary>The repeating amount exceeds them: Total Due and Charge Amt bold.</summary>
		TotalAndCharge,
	}

	public static class RecurringChargeList {
		public const string NoteInDoubt="In doubt: settle it at Send";
		public const string NoteNotUsable="Not set up in the OpenPMS API";

		///<summary>The row's note: in doubt, or a processor the API cannot charge through; "" for a card the run charges.</summary>
		public static string GetNote(WorkflowRecurringChargeDue workflowRecurringChargeDue) {
			if((workflowRecurringChargeDue.InDoubtRecurringChargeNum??0)>0) {
				return NoteInDoubt;
			}
			if(!workflowRecurringChargeDue.ProcessorUsable) {
				return NoteNotUsable;
			}
			return "";
		}

		///<summary>Whether the grid shows the row: an inactive card only with Show Inactive Charges; none whose date due is before the Date Filter
		///(dateExcludeBefore; MinValue for none), as the window filtered by the date it showed.</summary>
		public static bool IsShown(WorkflowRecurringChargeDue workflowRecurringChargeDue,bool isShowInactive,DateTime dateExcludeBefore) {
			if(!isShowInactive && !(workflowRecurringChargeDue.IsRecurringActive??true)) {
				return false;
			}
			return workflowRecurringChargeDue.ChargeDate.ToDateTime(TimeOnly.MinValue)>=dateExcludeBefore.Date;
		}

		///<summary>The rows of the API's list, with the names and clinics the program reads (funcPatName and funcClinicText; "" when unknown), in the
		///API's order.</summary>
		public static List<RecurringChargeRow> GetRows(IEnumerable<WorkflowRecurringChargeDue> enumerableDue,Func<long,string> funcPatName,
			Func<long,string> funcClinicText)
		{
			List<RecurringChargeRow> listRows=new List<RecurringChargeRow>();
			foreach(WorkflowRecurringChargeDue workflowRecurringChargeDue in enumerableDue) {
				RecurringChargeRow recurringChargeRow=new RecurringChargeRow(workflowRecurringChargeDue);
				recurringChargeRow.PatName=funcPatName(workflowRecurringChargeDue.PatNum)??"";
				recurringChargeRow.ClinicText=funcClinicText(workflowRecurringChargeDue.ClinicNum)??"";
				listRows.Add(recurringChargeRow);
			}
			return listRows;
		}

		///<summary>Sorts the chosen rows for Send.</summary>
		public static RecurringChargeSend GetSend(IEnumerable<RecurringChargeRow> enumerableSelected) {
			RecurringChargeSend recurringChargeSend=new RecurringChargeSend();
			foreach(RecurringChargeRow recurringChargeRow in enumerableSelected) {
				if(!recurringChargeRow.IsActive) {
					recurringChargeSend.ListInactive.Add(recurringChargeRow);
				}
				else if(recurringChargeRow.IsInDoubt) {
					recurringChargeSend.ListInDoubt.Add(recurringChargeRow);
				}
				else if(!recurringChargeRow.Due.ProcessorUsable) {
					recurringChargeSend.ListNotUsable.Add(recurringChargeRow);
				}
				else {
					recurringChargeSend.ListToCharge.Add(recurringChargeRow);
				}
			}
			return recurringChargeSend;
		}

		///<summary>The question for a card in doubt (the program's Global Payments V2 question, for every processor): Yes it was charged, No it was not
		///(charged again now), Cancel leaves it. The card's last four digits only.</summary>
		public static string GetInDoubtPrompt(RecurringChargeRow recurringChargeRow) {
			string last4=ApiTransport.CleanText(recurringChargeRow.Due.CardLast4??"",4);
			string card=recurringChargeRow.Due.IsAch==true ? "bank account" : "card";
			string patient=recurringChargeRow.PatName=="" ? "patient "+recurringChargeRow.Due.PatNum.ToString(CultureInfo.InvariantCulture) : recurringChargeRow.PatName;
			return "An earlier recurring charge to "+patient+"'s "+card+(last4=="" ? "" : " ending "+last4)+" may have reached the card processor, but "
				+"its outcome is not known. It is not charged again until you settle it. Look it up in the processor's portal: its reference begins RC"
				+(recurringChargeRow.Due.InDoubtRecurringChargeNum??0).ToString(CultureInfo.InvariantCulture)+"-.\r\n\r\n"
				+"Yes: it was charged (you enter the processor's transaction number).\r\n"
				+"No: it was not charged; it is charged now with the others.\r\n"
				+"Cancel: leave it for now; it is not charged.";
		}

		///<summary>Open Dental's bold rule for a row (FormCreditRecurringCharges.FillGrid; the specification's WorkflowRecurringChargeDue): the
		///family balance and the payment plan due, each counted only above zero, less the repeating amount; zero (within 0.0000001), or below
		///zero while the card may be charged without a balance (CanChargeWhenNoBal): none. The window's Hide Bold turns it off. A card in doubt is
		///marked apart (its row colour), not by bold.</summary>
		public static RecurringChargeBold GetBold(WorkflowRecurringChargeDue workflowRecurringChargeDue) {
			double diff=(Math.Max((double)(workflowRecurringChargeDue.FamBal??0),0)+Math.Max((double)(workflowRecurringChargeDue.PayPlanDue??0),0))
				-(double)(workflowRecurringChargeDue.RepeatAmt??0);
			if(Math.Abs(diff)<0.0000001 || (diff<0 && workflowRecurringChargeDue.CanChargeWhenNoBal)) {
				return RecurringChargeBold.None;
			}
			return diff>0 ? RecurringChargeBold.RepeatAndCharge : RecurringChargeBold.TotalAndCharge;
		}

		///<summary>The line beside Send for the rows shown: how many are in doubt (highlighted) and how many the API cannot charge, so they are seen
		///without scrolling to the Note column ("" when none).</summary>
		public static string GetListNotice(IEnumerable<RecurringChargeRow> enumerableRows) {
			List<RecurringChargeRow> listRows=enumerableRows.ToList();
			int countInDoubt=listRows.Count(x => x.IsInDoubt);
			int countNotUsable=listRows.Count(x => !x.IsInDoubt && !x.Due.ProcessorUsable);
			List<string> listParts=new List<string>();
			if(countInDoubt>0) {
				listParts.Add(countInDoubt.ToString(CultureInfo.CurrentCulture)+" in doubt (highlighted): Send asks about them.");
			}
			if(countNotUsable>0) {
				listParts.Add(countNotUsable.ToString(CultureInfo.CurrentCulture)+" not set up in the OpenPMS API.");
			}
			return string.Join(" ",listParts);
		}

		///<summary>The line after Send when cards were left out because the API cannot charge through their processor ("" when none).</summary>
		public static string GetNotUsableText(int count) {
			if(count<=0) {
				return "";
			}
			return count.ToString(CultureInfo.CurrentCulture)+" card(s) were not sent: their card processor is not set up in the OpenPMS API (Setup > "
				+"Program Links, the processor's setup, Save sends its credentials).";
		}
	}

	///<summary>The Family Balancer's requests from the window's options (runFamilyBalancer), and its buttons' words.</summary>
	public static class FamilyBalancerRuns {
		///<summary>FIFO or Rigorous income transfers: patNum (0: every family, or those changed since dateChangedSince when given), the transfer date,
		///the as-of date, Delete All Transfers, the clinic selected (null without clinics).</summary>
		public static WorkflowFamilyBalancerRequest MakeIncomeTransfer(bool isRigorous,long patNum,DateTime dateIncomeTransfer,DateTime dateAsOf,
			bool isDeleteTransfers,DateTime? dateChangedSince,long? clinicNum)
		{
			return new WorkflowFamilyBalancerRequest {
				Tool=isRigorous ? BillingChargeRuns.ToolIncomeTransferRigorous : BillingChargeRuns.ToolIncomeTransferFifo,
				PatNum=patNum>0 ? patNum : (long?)null,
				DateIncomeTransfer=DateOnly.FromDateTime(dateIncomeTransfer.Date),
				DateAsOf=DateOnly.FromDateTime(dateAsOf.Date),
				DeleteTransfers=isDeleteTransfers,
				DateChangedSince=patNum<=0 && dateChangedSince!=null ? DateOnly.FromDateTime(dateChangedSince.Value.Date) : (DateOnly?)null,
				ClinicNum=clinicNum,
			};
		}

		///<summary>Recreate Splits: the as-of date and Delete All Transfers.</summary>
		public static WorkflowFamilyBalancerRequest MakeRecreate(long patNum,DateTime dateAsOf,bool isDeleteTransfers,long? clinicNum) {
			return new WorkflowFamilyBalancerRequest {
				Tool=BillingChargeRuns.ToolRecreateSplits,
				PatNum=patNum>0 ? patNum : (long?)null,
				DateAsOf=DateOnly.FromDateTime(dateAsOf.Date),
				DeleteTransfers=isDeleteTransfers,
				ClinicNum=clinicNum,
			};
		}

		///<summary>Insurance overpayments: the pay date and the payment type.</summary>
		public static WorkflowFamilyBalancerRequest MakeOverpay(long patNum,DateTime datePay,long payTypeDefNum,long? clinicNum) {
			return new WorkflowFamilyBalancerRequest {
				Tool=BillingChargeRuns.ToolInsuranceOverpayments,
				PatNum=patNum>0 ? patNum : (long?)null,
				DatePay=DateOnly.FromDateTime(datePay.Date),
				PayTypeDefNum=payTypeDefNum,
				ClinicNum=clinicNum,
			};
		}

		///<summary>The window's checks before a request goes (the API checks them again): "" when it may go, else why not.</summary>
		public static string Check(WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest,DateTime dateToday) {
			DateOnly dateOnlyToday=DateOnly.FromDateTime(dateToday.Date);
			switch(workflowFamilyBalancerRequest.Tool) {
				case BillingChargeRuns.ToolIncomeTransferFifo:
				case BillingChargeRuns.ToolIncomeTransferRigorous:
					if(workflowFamilyBalancerRequest.DateIncomeTransfer==null || workflowFamilyBalancerRequest.DateAsOf==null) {
						return "Pick the Income Transfer Date and the As of Date.";
					}
					if(workflowFamilyBalancerRequest.DateIncomeTransfer.Value>dateOnlyToday) {
						return "The Income Transfer Date cannot be after today.";
					}
					return "";
				case BillingChargeRuns.ToolRecreateSplits:
					return workflowFamilyBalancerRequest.DateAsOf==null ? "Pick the As of Date." : "";
				case BillingChargeRuns.ToolInsuranceOverpayments:
					if(workflowFamilyBalancerRequest.DatePay==null) {
						return "Pick the Pay Date.";
					}
					return (workflowFamilyBalancerRequest.PayTypeDefNum??0)<1 ? "Select a valid Pay Type." : "";
				default:
					return "Unknown tool.";
			}
		}

		///<summary>A tool's button: "Start Rigorous" while idle, "Stop Rigorous" while its run is waiting or running in the API.</summary>
		public static string GetButtonText(string toolWord,bool isRunning) {
			return (isRunning ? "Stop " : "Start ")+toolWord;
		}
	}
}
