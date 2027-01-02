// PLAN-RECKON (docs/specs/payment-plans-reckoning.md): how a payment plan stands, as the OpenPMS API worked it out, and what the windows and the papers say about it. Nothing is worked out here a second time.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>The feature of a server that works out a payment plan in one way for everything that says what is paid, due or left.</summary>
	public static class PayPlanReckoning {
		public const string ResourcePath="/payplans";
		public const string Feature="PayPlanReckoning";
		///<summary>Tests only.</summary>
		public static Func<bool>? FuncIsServedOverride { get; set; }

		///<summary>By what the server listed when somebody signed in; asked without a call. An older one refuses what goes with it, and everything stays as it was.</summary>
		public static bool IsServed() {
			if(FuncIsServedOverride!=null) {
				return FuncIsServedOverride();
			}
			SystemCapabilities? systemCapabilities=LedgerCalls.IsOn() ? ApiConnection.GetCapabilities() : null;
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,Feature);
		}
	}

	///<summary>All that a plan charges on one day.</summary>
	public sealed class PayPlanInstallmentShown {
		///<summary>Null: planned work that is charged once it is completed.</summary>
		public DateTime? Date { get; set; }
		///<summary>After today, or not charged yet, whatever its date.</summary>
		public bool IsToCome { get; set; }
		public decimal Paid { get; set; }
		public decimal InterestPaid { get; set; }
		public decimal Left { get; set; }
		///<summary>Empty for one that is not stored yet.</summary>
		public List<long> ListPayPlanChargeNums { get; set; }=new List<long>();
	}

	///<summary>A charge of the plan whose money was entered for another provider or clinic.</summary>
	public sealed class PayPlanChargeToMove {
		public long ProvNum { get; set; }
		public long ClinicNum { get; set; }
		public decimal Amount { get; set; }
	}

	public sealed class PayPlanStandingShown {
		public long PayPlanNum { get; set; }
		public decimal Due { get; set; }
		///<summary>Never below 0.</summary>
		public decimal PaidAhead { get; set; }
		public DateTime? DateOverdueSince { get; set; }
		public decimal ToMove { get; set; }
		///<summary>Of the whole plan, with the interest to come.</summary>
		public decimal Remaining { get; set; }
		///<summary>In a preview of a payment: what it puts on a dynamic plan above all that the plan has charged.</summary>
		public decimal AboveCharged { get; set; }
		///<summary>By day, those to come too.</summary>
		public List<PayPlanInstallmentShown> ListInstallments { get; set; }=new List<PayPlanInstallmentShown>();
		public List<PayPlanChargeToMove> ListToMove { get; set; }=new List<PayPlanChargeToMove>();
		private readonly Dictionary<long,decimal> _dictPaid=new Dictionary<long,decimal>();
		private readonly Dictionary<long,(decimal left,decimal interestLeft)> _dictLeft=new Dictionary<long,(decimal left,decimal interestLeft)>();

		public static PayPlanStandingShown Of(PayPlanStanding payPlanStanding) {
			PayPlanStandingShown payPlanStandingShown=new PayPlanStandingShown { PayPlanNum=payPlanStanding.PayPlanNum,Due=payPlanStanding.Due,PaidAhead=Math.Max(payPlanStanding.PaidAhead,0),
				DateOverdueSince=ToDateTime(payPlanStanding.OverdueSince),ToMove=payPlanStanding.ToMove,Remaining=payPlanStanding.Remaining,AboveCharged=payPlanStanding.AboveCharged };
			foreach(PayPlanInstallment payPlanInstallment in payPlanStanding.Installments) {
				payPlanStandingShown.ListInstallments.Add(new PayPlanInstallmentShown { Date=ToDateTime(payPlanInstallment.Date),IsToCome=payPlanInstallment.IsToCome,Paid=payPlanInstallment.Paid,
					InterestPaid=payPlanInstallment.InterestPaid,Left=payPlanInstallment.Left,ListPayPlanChargeNums=payPlanInstallment.Charges.ConvertAll(x => x.PayPlanChargeNum) });
				foreach(PayPlanInstallmentChargesItem charge in payPlanInstallment.Charges) {
					payPlanStandingShown._dictPaid[charge.PayPlanChargeNum]=charge.Paid;
					payPlanStandingShown._dictLeft[charge.PayPlanChargeNum]=(charge.Left,charge.InterestLeft);
					if(charge.ToMove>0) {
						payPlanStandingShown.ListToMove.Add(new PayPlanChargeToMove { ProvNum=charge.ProvNum??0,ClinicNum=charge.ClinicNum??0,Amount=charge.ToMove });
					}
				}
			}
			return payPlanStandingShown;
		}

		private static DateTime? ToDateTime(DateOnly? dateOnly) {
			return dateOnly?.ToDateTime(TimeOnly.MinValue);
		}

		///<summary>Of the installments that are due: what was paid beyond their interest.</summary>
		public decimal GetPrincipalPaid() {
			return ListInstallments.Where(x => !x.IsToCome).Sum(x => x.Paid-x.InterestPaid);
		}

		///<summary>What of the plan's money lies on the charge. 0 for one that is not stored, or came since.</summary>
		public decimal GetPaid(long payPlanChargeNum) {
			return _dictPaid.TryGetValue(payPlanChargeNum,out decimal paid) ? paid : 0;
		}

		///<summary>What a payment should still put on the charge, of its interest or of its principal. 0 for one that is not stored, or is still to come.</summary>
		public decimal GetLeft(long payPlanChargeNum,bool isInterest) {
			if(!_dictLeft.TryGetValue(payPlanChargeNum,out (decimal left,decimal interestLeft) charge)) {
				return 0;
			}
			return isInterest ? charge.interestLeft : charge.left-charge.interestLeft;
		}

		///<summary>Whether the day of these charges, the charges of one line, is paid in full: then none of them can be changed or deleted.</summary>
		public bool IsPaidInFull(IReadOnlyCollection<long> listPayPlanChargeNums) {
			List<PayPlanInstallmentShown> listInstallments=ListInstallments.FindAll(x => x.ListPayPlanChargeNums.Exists(listPayPlanChargeNums.Contains));
			return listInstallments.Count>0 && listInstallments.TrueForAll(x => x.Left<=0 && x.Paid>0);
		}
	}

	///<summary>A line of a plan's list. One of a payment has neither a date nor charges here.</summary>
	public sealed class PayPlanLineShown {
		public DateTime? Date { get; set; }
		///<summary>The stored ones. None for a charge that is still to come.</summary>
		public List<long> ListPayPlanChargeNums { get; set; }=new List<long>();
	}

	public static class PayPlanStandingWords {
		private const string CONTEXT="PayPlanStanding";
		public const string TextPaidInFull="An installment that is paid in full can't be changed or deleted.";
		public const string TextNotCurrent="What is left of the payment plans could not be worked out again: it is from before the last change. The payment can be saved all the same.";
		public const string AnswerKeep="Keep it for the next payments";
		public const string AnswerPayDown="Pay down the plan now";
		public const string AnswerBack="Back to the payment";
		public const string TextPaidOlder="Money of the plan is on this charge, so it can't be deleted.";

		///<summary>"" when nothing is paid ahead. Always dates, as plans go by weeks too.</summary>
		public static string GetPaidAhead(decimal paidAhead,IEnumerable<PayPlanInstallmentShown> installments) {
			if(paidAhead<=0) {
				return "";
			}
			string text=string.Format(Lans.g(CONTEXT,"Paid ahead: {0}"),paidAhead.ToString("c"));
			List<PayPlanInstallmentShown> listToCome=installments.Where(x => x.IsToCome && x.Date!=null && x.Paid>0).OrderBy(x => x.Date).ToList();
			if(listToCome.Count==0) {
				return text;
			}
			List<string> listFull=listToCome.Where(x => x.Left<=0).Select(x => x.Date!.Value.ToShortDateString()).ToList();
			PayPlanInstallmentShown? payPlanInstallmentShownPart=listToCome.Find(x => x.Left>0);
			string part=payPlanInstallmentShownPart==null ? "" : string.Format(Lans.g(CONTEXT,"{0} of {1}"),payPlanInstallmentShownPart.Paid.ToString("c"),payPlanInstallmentShownPart.Date!.Value.ToShortDateString());
			if(listFull.Count>0 && listToCome.Count>2) {
				string until=string.Format(Lans.g(CONTEXT,"Covers the installments until {0}"),listFull[listFull.Count-1]);
				return text+". "+(part=="" ? until : string.Format(Lans.g(CONTEXT,"{0} and {1}"),until,part))+".";
			}
			if(part!="") {
				listFull.Add(part);
			}
			return text+". "+string.Format(Lans.g(CONTEXT,"Covers {0}"),listFull.Count==1 ? listFull[0] : string.Format(Lans.g(CONTEXT,"{0} and {1}"),listFull[0],listFull[1]))+".";
		}

		///<summary>A payment puts more on a dynamic plan than it has charged.</summary>
		public static string GetAbove(decimal aboveCharged) {
			return string.Format(Lans.g(CONTEXT,"The patient pays {0} more than this plan has charged until now. What should happen with it?"),aboveCharged.ToString("c"));
		}

		///<summary>One of several plans, in one question.</summary>
		public static string GetAboveOfOne(decimal aboveCharged,DateTime datePlan) {
			return string.Format(Lans.g(CONTEXT,"The plan of {0}: {1} more than it has charged until now"),datePlan.ToShortDateString(),aboveCharged.ToString("c"));
		}

		///<summary>"" when nothing is overdue.</summary>
		public static string GetOverdue(DateTime? dateOverdueSince) {
			return dateOverdueSince==null ? "" : string.Format(Lans.g(CONTEXT,"Overdue since {0}"),dateOverdueSince.Value.ToShortDateString());
		}

		///<summary>"" when nothing is to be moved. from, to: whose it is, or "" for several.</summary>
		public static string GetToMove(decimal toMove,string from,string to) {
			if(toMove<=0) {
				return "";
			}
			if(from=="" && to=="") {
				return string.Format(Lans.g(CONTEXT,"{0} was entered for others than it belongs to."),toMove.ToString("c"));
			}
			string others=Lans.g(CONTEXT,"others");
			return string.Format(Lans.g(CONTEXT,"{0} was entered for {1} and belongs to {2}."),toMove.ToString("c"),from=="" ? others : from,to=="" ? others : to);
		}

		///<summary>What stands under a plan in a list of plans: each on its own line, "" when there is nothing to say. Null: a server without the feature leaves it out. The plan's own window says more: what is covered, and whose
		///money it is.</summary>
		public static string GetNoteOfList(DateOnly? overdueSince,decimal? paidAhead,decimal? toMove) {
			return string.Join("\r\n",new[] { GetOverdue(overdueSince?.ToDateTime(TimeOnly.MinValue)),GetPaidAhead(paidAhead??0,Array.Empty<PayPlanInstallmentShown>()),GetToMove(toMove??0,"","") }
				.Where(x => x!=""));
		}

		public static string GetButtonMove(string to) {
			return to=="" ? Lans.g(CONTEXT,"Move It") : string.Format(Lans.g(CONTEXT,"Move to {0}"),to);
		}

		///<summary>For whom the money was entered and to whom it belongs: the provider, or the clinic where the provider is the same. "" when it is several. paid: provider and clinic of each payment of the plan.</summary>
		public static (string from,string to) GetWhose(PayPlanStandingShown payPlanStandingShown,IEnumerable<(long provNum,long clinicNum)> paid,Func<long,string> funcGetProvider,Func<long,string> funcGetClinic) {
			List<(long provNum,long clinicNum)> listTo=payPlanStandingShown.ListToMove.Select(x => (x.ProvNum,x.ClinicNum)).Distinct().ToList();
			List<(long provNum,long clinicNum)> listFrom=paid.Distinct().Where(x => !listTo.Contains(x)).ToList();
			bool isSameProvider=listFrom.Count==1 && listTo.Count==1 && listFrom[0].provNum==listTo[0].provNum;
			string getName(List<(long provNum,long clinicNum)> list) {
				return list.Count!=1 ? "" : isSameProvider ? funcGetClinic(list[0].clinicNum) : funcGetProvider(list[0].provNum);
			}
			return (getName(listFrom),getName(listTo));
		}

		///<summary>What stands on the lines, by their index: the installment's Paid and Left, on the last line of its day; a day whose down payment and charge are one line has both together. A line that isn't named has
		///nothing.</summary>
		public static Dictionary<int,(decimal paid,decimal left)> GetOfLines(IEnumerable<PayPlanInstallmentShown> installments,IReadOnlyList<PayPlanLineShown> listLines) {
			Dictionary<int,(decimal paid,decimal left)> dict=new Dictionary<int,(decimal paid,decimal left)>();
			foreach(PayPlanInstallmentShown payPlanInstallmentShown in installments) {
				for(int i=listLines.Count-1;i>=0;i--) {
					PayPlanLineShown line=listLines[i];
					bool isMatch=payPlanInstallmentShown.ListPayPlanChargeNums.Count>0 ? line.ListPayPlanChargeNums.Exists(payPlanInstallmentShown.ListPayPlanChargeNums.Contains)
						: payPlanInstallmentShown.Date!=null && line.ListPayPlanChargeNums.Count==0 && line.Date?.Date==payPlanInstallmentShown.Date;
					if(!isMatch) {
						continue;
					}
					dict.TryGetValue(i,out (decimal paid,decimal left) before);
					dict[i]=(before.paid+payPlanInstallmentShown.Paid,before.left+payPlanInstallmentShown.Left);
					break;
				}
			}
			return dict;
		}
	}
}
