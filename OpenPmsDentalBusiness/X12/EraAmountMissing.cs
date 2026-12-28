// How much of an ERA claim's payment is not entered yet although rows were entered from it (docs/port-notes/B-ERA.md, "An ERA of which a part is entered"): the money of a line for a procedure on a
// claim that was split off is in no row when the payment window is saved. The OpenPMS API works it out the same way, by the table of cases in tests/BERATests/EraAmountMissingTests.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The rows that can hold the payment of an ERA claim. By claim, never by procedure alone: the same procedure can be on a claim of the other insurance.</summary>
	public sealed class EraAmountRows {
		///<summary>All rows of the claims of the CLP loops that are entered together.</summary>
		public List<Hx835_ShortClaimProc> ListClaim=new List<Hx835_ShortClaimProc>();
		///<summary>The links (claimproc.Etrans835AttachNum) that say a row was entered from one of these loops.</summary>
		public List<long> ListAttachNumsThis=new List<long>();
		///<summary>Those of other ERA claims, as far as they are known: other ERAs, and other loops of this one, such as the reversal before a correction.</summary>
		public List<long> ListAttachNumsOther=new List<long>();
		///<summary>Asked only when the claim's own rows do not have the whole payment.</summary>
		public Func<EraRowsSplitOff> FuncGetRowsSplitOff=() => new EraRowsSplitOff();
		///<summary>The rows of the same patient, on claims that this ERA does not pay, in an insurance payment with the ERA's check or EFT number. Asked only when the payment is not on the claims that
		///were split off either.</summary>
		public Func<List<Hx835_ShortClaimProc>> FuncGetRowsOfCheckNum=() => new List<Hx835_ShortClaimProc>();
	}

	public static class EraAmountMissing {
		///<summary>For an ERA claim with a row that was entered from it: what of its payment is in no row, or 0. Only the money of lines that are for, or may be for, a procedure on a claim that was split off
		///is missed; a line that staff entered with another amount is theirs to decide. listLoops: the CLP loops that are entered together. Reversals and predeterminations are never held back.</summary>
		public static decimal Get(List<Hx835_Claim> listLoops,EraAmountRows eraAmountRows) {
			if(listLoops.Any(x => x.IsReversal || x.IsPreauth) || !eraAmountRows.ListClaim.Any(x => IsLinked(x,eraAmountRows))) {
				return 0;
			}
			List<Hx835_Proc> listProcs=listLoops.SelectMany(x => x.ListProcs).ToList();
			//The payer's amounts on the claim itself are in the claim's payment, and staff may have left them out.
			decimal paidEra=Math.Min(listLoops.Sum(x => x.InsPaid),listProcs.Sum(x => x.InsPaid));
			decimal missing=paidEra-SumClaim(eraAmountRows);
			if(missing<=0) {
				return 0;
			}
			EraRowsSplitOff eraRowsSplitOff=eraAmountRows.FuncGetRowsSplitOff();
			List<Hx835_Proc> listProcsOpen=EraLinesWithoutRow.Find(listLoops[0],listLoops,eraAmountRows.ListClaim,isSupplementalPay:true,() => eraRowsSplitOff)
				.Where(x => x.InsPaid>0 && (x.Why==EnumEraLineWithoutRow.OnSplitOffClaim || x.Why==EnumEraLineWithoutRow.Unclear)).Select(x => x.Hx835_Proc!).ToList();
			missing=Math.Min(missing,listProcsOpen.Sum(x => x.InsPaid));
			//On those claims only what the lines can be for: the rows of their procedures, and total payments.
			List<Hx835_ShortClaimProc> listRowsSplitOff=eraRowsSplitOff.ListNamed.Concat(eraRowsSplitOff.ListAlike).GroupBy(x => x.ClaimProcNum).Select(x => x.First()).ToList();
			HashSet<long> hashSetProcNums=new HashSet<long>(listRowsSplitOff.Where(x => listProcsOpen.Any(y => y.ProcNum==x.ProcNum || y.ProcCodeBilled==x.CodeSent)).Select(x => x.ProcNum));
			List<Hx835_ShortClaimProc> listRowsElsewhere=listRowsSplitOff.FindAll(x => (x.ProcNum==0 || hashSetProcNums.Contains(x.ProcNum)) && (x.Etrans835AttachNum==0 || IsLinked(x,eraAmountRows)));
			if(missing-SumElsewhere(listRowsElsewhere,eraAmountRows)<=0) {
				return 0;
			}
			List<long> listClaimProcNums=eraAmountRows.ListClaim.Concat(listRowsElsewhere).Select(x => x.ClaimProcNum).ToList();
			listRowsElsewhere.AddRange(eraAmountRows.FuncGetRowsOfCheckNum().Where(x => !listClaimProcNums.Contains(x.ClaimProcNum)));
			return Math.Max(0,missing-SumElsewhere(listRowsElsewhere,eraAmountRows));
		}

		private static bool IsLinked(Hx835_ShortClaimProc claimProc,EraAmountRows eraAmountRows) {
			return claimProc.Etrans835AttachNum!=0 && eraAmountRows.ListAttachNumsThis.Contains(claimProc.Etrans835AttachNum);
		}

		private static bool IsPaid(Hx835_ShortClaimProc claimProc) {
			return claimProc.Status==ClaimProcStatus.Received || claimProc.Status==ClaimProcStatus.Supplemental || claimProc.Status==ClaimProcStatus.CapClaim;
		}

		private static decimal Sum(IEnumerable<Hx835_ShortClaimProc> listRows) {
			return listRows.Sum(x => Math.Round((decimal)x.InsPayAmt,2));
		}

		///<summary>What was entered from the ERA with its sign. Of what was typed only the payments: one that was entered and given back later does not make the ERA's payment missing again.</summary>
		private static decimal SumElsewhere(List<Hx835_ShortClaimProc> listRows,EraAmountRows eraAmountRows) {
			return Sum(listRows.Where(x => IsPaid(x) && (x.InsPayAmt>0 || IsLinked(x,eraAmountRows))));
		}

		///<summary>As SumElsewhere. A typed payment that another ERA claim took back is not counted: before a correction the payer reverses the payment, and that can have been typed.</summary>
		private static decimal SumClaim(EraAmountRows eraAmountRows) {
			List<Hx835_ShortClaimProc> listRows=eraAmountRows.ListClaim.FindAll(IsPaid);
			decimal linked=Sum(listRows.Where(x => IsLinked(x,eraAmountRows)));
			decimal other=Sum(listRows.Where(x => eraAmountRows.ListAttachNumsOther.Contains(x.Etrans835AttachNum)));
			decimal typed=Sum(listRows.Where(x => x.InsPayAmt>0 && !IsLinked(x,eraAmountRows) && !eraAmountRows.ListAttachNumsOther.Contains(x.Etrans835AttachNum)));
			return linked+Math.Max(0,typed+Math.Min(0,other));
		}

		///<summary>With the rows as they were read for the whole ERA. What else is needed is read once and kept with the ERA (EraPaymentLookups).</summary>
		public static decimal Get(Hx835_Claim hx835_Claim,List<Hx835_ShortClaimProc> listClaimProcsAll,List<Etrans835Attach> listEtrans835Attaches) {
			if(hx835_Claim.ClaimNum==0 || hx835_Claim.IsReversal || hx835_Claim.IsPreauth) {
				return 0;
			}
			List<Hx835_Claim> listLoops=hx835_Claim.GetLoopsEnteredTogether();
			List<long> listClaimNums=listLoops.Select(x => x.ClaimNum).ToList();
			EraPaymentLookups eraPaymentLookups=hx835_Claim.Era.PaymentLookups;
			List<Hx835_ShortClaimProc> GetRows(bool isWithPaidInOwnLoop) => EraUnlinkedPayments.GetRowsSplitOff(hx835_Claim,listClaimProcsAll,listEtrans835Attaches,isWithPaidInOwnLoop,eraPaymentLookups);
			List<long> listAttachNumsThis=listEtrans835Attaches.Where(x => x.EtransNum==hx835_Claim.Era.EtransSource.EtransNum && x.Etrans835AttachNum!=0
				&& listLoops.Any(y => y.ClpSegmentIndex==x.ClpSegmentIndex)).Select(x => x.Etrans835AttachNum).ToList();
			return Get(listLoops,new EraAmountRows {
				ListClaim=listClaimProcsAll.FindAll(x => listClaimNums.Contains(x.ClaimNum)),
				ListAttachNumsThis=listAttachNumsThis,
				ListAttachNumsOther=listEtrans835Attaches.Select(x => x.Etrans835AttachNum).Where(x => x!=0 && !listAttachNumsThis.Contains(x)).ToList(),
				FuncGetRowsSplitOff=() => new EraRowsSplitOff { ListNamed=GetRows(true),ListAlike=GetRows(false) },
				FuncGetRowsOfCheckNum=() => eraPaymentLookups.GetClaimProcsOfCheckNum(hx835_Claim.Era,listClaimNums),
			});
		}

		///<summary>Why automatic processing posts nothing.</summary>
		public static string GetReasonNotPosted(decimal amountMissing) {
			return string.Format(Lans.g("X835","A part of this payment is entered. {0} of it is not, and may be for a procedure on a claim that was split off from this one. Check both claims, "
				+"and enter the rest by hand."),amountMissing.ToString("C"));
		}

		///<summary>Why the ERA is not finished, and the ways out: the tool tip of the claim's empty Recd cell, and what a double click on the claim says.</summary>
		public static string GetText(decimal amountMissing) {
			return string.Format(Lans.g("X835","{0} of this payment isn't entered yet, for a procedure on a claim that was split off. Enter it there. Entered on another claim already? "
				+"Put this ERA's check number on that insurance payment. Not entering it? Click Detach Claim."),amountMissing.ToString("C"));
		}
	}
}
