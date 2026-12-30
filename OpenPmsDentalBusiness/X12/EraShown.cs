// The values of an ERA as the windows and printouts show them (docs/port-notes/READS-DEPOSITS.md, part 4): one that the ERA has but that can't be read is empty, never 0, 1/1/0001 or a date that was
// taken from elsewhere. The same for what is worked out from it, so that no difference is shown that isn't real. EraNotRead says it in words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The amounts of a claim or of one of its lines.</summary>
	public enum EnumEraAmount {
		Fee,
		InsPaid,
		///<summary>CLP05. A line has none of its own: the sum of its adjustments of that kind.</summary>
		PatientResp,
		PatientPortion,
		Deductible,
		Writeoff,
		Allowed,
		PreAuthInsEst,
	}

	public static class EraShown {
		#region Amounts
		///<summary>False when the amount, or one that it is worked out from, is in the ERA and cannot be read.</summary>
		public static bool IsKnown(Hx835_Claim hx835_Claim,EnumEraAmount amount) {
			switch(amount) {
				case EnumEraAmount.Fee:
					return IsKnown(hx835_Claim.ListNotRead,"CLP03");
				case EnumEraAmount.InsPaid:
					return IsKnown(hx835_Claim.ListNotRead,"CLP04");
				case EnumEraAmount.PatientResp:
					return IsKnown(hx835_Claim.ListNotRead,"CLP05");
				case EnumEraAmount.Allowed:
					return IsKnown(hx835_Claim,EnumEraAmount.InsPaid) && IsKnown(hx835_Claim,EnumEraAmount.PatientResp) && IsKnown(hx835_Claim,EnumEraAmount.PreAuthInsEst);
				case EnumEraAmount.PreAuthInsEst://from the lines only
					return AreLinesKnown(hx835_Claim,amount);
				default:
					return AreAdjustmentsKnown(hx835_Claim.ListClaimAdjustments,amount) && AreLinesKnown(hx835_Claim,amount);
			}
		}

		public static bool IsKnown(Hx835_Proc hx835_Proc,EnumEraAmount amount) {
			switch(amount) {
				case EnumEraAmount.Fee:
					return IsKnown(hx835_Proc.ListNotRead,"SVC02");
				case EnumEraAmount.InsPaid:
					return IsKnown(hx835_Proc.ListNotRead,"SVC03");
				case EnumEraAmount.Allowed:
					return IsKnown(hx835_Proc,EnumEraAmount.InsPaid) && IsKnown(hx835_Proc,EnumEraAmount.PatientResp) && IsKnown(hx835_Proc,EnumEraAmount.PreAuthInsEst);
				default:
					return AreAdjustmentsKnown(hx835_Proc.ListProcAdjustments,amount);
			}
		}

		///<summary>False when an adjustment of the claim itself, not of one of its lines, is part of the amount and cannot be read.</summary>
		public static bool IsKnownWithoutLines(Hx835_Claim hx835_Claim,EnumEraAmount amount) {
			return AreAdjustmentsKnown(hx835_Claim.ListClaimAdjustments,amount);
		}

		public static string Amount(Hx835_Claim hx835_Claim,EnumEraAmount amount,string format="f2") {
			return IsKnown(hx835_Claim,amount) ? Get(hx835_Claim,amount).ToString(format) : "";
		}

		public static string Amount(Hx835_Proc hx835_Proc,EnumEraAmount amount,string format="f2") {
			return IsKnown(hx835_Proc,amount) ? Get(hx835_Proc,amount).ToString(format) : "";
		}

		///<summary>Of the parts of a claim that are entered together. Empty when it is not known for one of them.</summary>
		public static string Amount(IEnumerable<Hx835_Claim> enumerableHx835_Claims,EnumEraAmount amount,string format="f2") {
			List<Hx835_Claim> listHx835_Claims=enumerableHx835_Claims.ToList();
			return listHx835_Claims.All(x => IsKnown(x,amount)) ? listHx835_Claims.Sum(x => Get(x,amount)).ToString(format) : "";
		}

		///<summary>Of a claim, a line, or one kind on a line, such as all with CAS01=PI. Empty when one can't be read.</summary>
		public static string Sum(IEnumerable<Hx835_Adj> enumerableHx835_Adjs,string format="f2") {
			List<Hx835_Adj> listHx835_Adjs=enumerableHx835_Adjs.ToList();
			return listHx835_Adjs.All(x => x.AmountNotRead=="") ? listHx835_Adjs.Sum(x => x.AdjAmt).ToString(format) : "";
		}

		///<summary>The payments of all claims of the ERA.</summary>
		public static string InsPaidSum(X835 x835,string format="f2") {
			return Amount(x835.ListClaimsPaid,EnumEraAmount.InsPaid,format);
		}

		///<summary>The provider adjustments (PLB) of the ERA.</summary>
		public static string ProvAdjustmentSum(X835 x835,string format="f2") {
			return x835.ListProvAdjustments.All(x => x.AmountNotRead=="") ? x835.ListProvAdjustments.Sum(x => x.AdjAmt).ToString(format) : "";
		}

		///<summary>What the ERA's payment should be: the payments of its claims without the provider adjustments.</summary>
		public static string PaymentCalc(X835 x835,string format="f2") {
			if(InsPaidSum(x835)=="" || ProvAdjustmentSum(x835)=="") {
				return "";
			}
			return (x835.ListClaimsPaid.Sum(x => x.InsPaid)-x835.ListProvAdjustments.Sum(x => x.AdjAmt)).ToString(format);
		}

		///<summary>What the claim's payment should be: its fee without the adjustments of the claim and of its lines.</summary>
		public static string InsPaidCalc(Hx835_Claim hx835_Claim,string format="f2") {
			return InsPaidCalc(IsKnown(hx835_Claim,EnumEraAmount.Fee),hx835_Claim.ClaimFee,
				hx835_Claim.ListClaimAdjustments.Concat(hx835_Claim.ListProcs.SelectMany(x => x.ListProcAdjustments)).ToList(),format);
		}

		///<summary>What the line's payment should be: its fee without its adjustments.</summary>
		public static string InsPaidCalc(Hx835_Proc hx835_Proc,string format="f2") {
			return InsPaidCalc(IsKnown(hx835_Proc,EnumEraAmount.Fee),hx835_Proc.ProcFee,hx835_Proc.ListProcAdjustments,format);
		}

		private static string InsPaidCalc(bool isFeeKnown,decimal fee,List<Hx835_Adj> listHx835_Adjs,string format) {
			return isFeeKnown && Sum(listHx835_Adjs)!="" ? (fee-listHx835_Adjs.Sum(x => x.AdjAmt)).ToString(format) : "";
		}

		///<summary>What was paid with the ERA. Empty also when the ERA does not say it.</summary>
		public static string Payment(X835 x835,string format="f2") {
			return x835.ListNotRead.Any(x => x.Place=="BPR02") ? "" : x835.InsPaid.ToString(format);
		}

		///<summary>What was paid with the ERA, for the audit trail: a 0 there would be a payment of 0.</summary>
		public static string PaymentForLog(X835 x835) {
			string payment=Payment(x835,"G");
			return payment=="" ? "not known" : payment;
		}

		private static bool IsKnown(List<EraNotRead> listEraNotReads,string place) {
			return !listEraNotReads.Any(x => x.Kind==EnumEraNotReadKind.Amount && x.Place==place);
		}

		private static bool AreLinesKnown(Hx835_Claim hx835_Claim,EnumEraAmount amount) {
			return hx835_Claim.ListProcs==null || hx835_Claim.ListProcs.All(x => IsKnown(x,amount));
		}

		///<summary>The adjustments that the amount is made of, as X835 adds them up.</summary>
		private static bool AreAdjustmentsKnown(List<Hx835_Adj>? listHx835_Adjs,EnumEraAmount amount) {
			return listHx835_Adjs==null || listHx835_Adjs.Where(x => x.AmountNotRead!="").All(x => {
				switch(amount) {
					case EnumEraAmount.Writeoff:
						return x.AdjCode!="CO";
					case EnumEraAmount.PreAuthInsEst:
						return x.AdjCode!="OA" || x.ReasonCode!="101";
					case EnumEraAmount.Deductible:
						return x.AdjCode!="PR" || !x.IsDeductible;
					case EnumEraAmount.PatientPortion:
						return x.AdjCode!="PR" || x.IsDeductible;
					default:
						return x.AdjCode!="PR";
				}
			});
		}

		private static decimal Get(Hx835_Claim hx835_Claim,EnumEraAmount amount) {
			switch(amount) {
				case EnumEraAmount.Fee:
					return hx835_Claim.ClaimFee;
				case EnumEraAmount.InsPaid:
					return hx835_Claim.InsPaid;
				case EnumEraAmount.PatientResp:
					return hx835_Claim.PatientRespAmt;
				case EnumEraAmount.PatientPortion:
					return hx835_Claim.PatientPortionAmt;
				case EnumEraAmount.Deductible:
					return hx835_Claim.PatientDeductAmt;
				case EnumEraAmount.Writeoff:
					return hx835_Claim.WriteoffAmt;
				case EnumEraAmount.Allowed:
					return hx835_Claim.AllowedAmt;
				default:
					return hx835_Claim.PreAuthInsEst;
			}
		}

		private static decimal Get(Hx835_Proc hx835_Proc,EnumEraAmount amount) {
			switch(amount) {
				case EnumEraAmount.Fee:
					return hx835_Proc.ProcFee;
				case EnumEraAmount.InsPaid:
					return hx835_Proc.InsPaid;
				case EnumEraAmount.PatientResp:
					return hx835_Proc.PatRespTotal;
				case EnumEraAmount.PatientPortion:
					return hx835_Proc.PatientPortionAmt;
				case EnumEraAmount.Deductible:
					return hx835_Proc.DeductibleAmt;
				case EnumEraAmount.Writeoff:
					return hx835_Proc.WriteoffAmt;
				case EnumEraAmount.Allowed:
					return hx835_Proc.AllowedAmt;
				default:
					return hx835_Proc.PreAuthInsEst;
			}
		}
		#endregion Amounts

		#region Dates
		///<summary>Empty when there is none.</summary>
		public static string Date(DateTime date) {
			return date.Year<1880 ? "" : date.ToShortDateString();
		}

		///<summary>One day or "from to until".</summary>
		public static string DatesService(Hx835_Claim hx835_Claim) {
			return DatesService(hx835_Claim.IsDateServiceNotRead,hx835_Claim.DateServiceStart,hx835_Claim.DateServiceEnd);
		}

		public static string DatesService(Hx835_Proc hx835_Proc) {
			return DatesService(hx835_Proc.IsDateServiceNotRead,hx835_Proc.DateServiceStart,hx835_Proc.DateServiceEnd);
		}

		private static string DatesService(bool isNotRead,DateTime dateStart,DateTime dateEnd) {
			if(isNotRead) {
				return "";
			}
			return Date(dateStart)+(dateEnd>dateStart ? " to "+Date(dateEnd) : "");
		}
		#endregion Dates
	}
}
