// A payment that staff typed from the payer's paper before its ERA came (docs/specs/era-typed-before.md). Before the ERA's payment is entered beside it staff read the sums, and an ERA that counts as entered by its
// check number, although less was typed than it pays, says how much of it is on no claim. Before an ERA is finalized staff are asked about what is still missing. Nothing is booked here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>What the ERA's window says of its claims by the rows that are on them now.</summary>
	public sealed class EraClaimsNow {
		///<summary>By ClpSegmentIndex: what stands under the claim's line.</summary>
		public Dictionary<int,string> DictionaryNotes { get; }=new Dictionary<int,string>();
		///<summary>Each row that was entered is on an insurance payment: another one would be empty.</summary>
		public bool IsNothingToFinalize { get; internal set; }
	}

	public static class EraTypedBefore {
		private static bool IsPaid(ClaimProc claimProc) {
			return claimProc.Status==ClaimProcStatus.Received || claimProc.Status==ClaimProcStatus.Supplemental || claimProc.Status==ClaimProcStatus.CapClaim;
		}

		private static decimal Sum(IEnumerable<ClaimProc> enumerableClaimProcs) {
			return Math.Round(enumerableClaimProcs.Sum(x => (decimal)x.InsPayAmt),2);
		}

		private static decimal GetPaid(List<Hx835_Claim> listLoops) {
			return Math.Round(listLoops.Sum(x => x.InsPaid),2);
		}

		///<summary>A row of the claim is received, with a payment or with 0.00, and not from this ERA: typed by hand, from another ERA, or from one that is gone. funcGetEtransNum: the ERA of a match that a row names
		///(ApiClaims.GetEtransNumOfAttach), asked only for rows that name one.</summary>
		public static bool IsReceivedOtherwise(List<ClaimProc> listClaimProcsForClaim,long etransNum,Func<long,long> funcGetEtransNum) {
			List<long> listAttachNums=listClaimProcsForClaim.Where(IsPaid).Select(x => x.Etrans835AttachNum).Distinct().ToList();
			return listAttachNums.Contains(0) || listAttachNums.Any(x => funcGetEtransNum(x)!=etransNum);
		}

		///<summary>The claims of the ERA that are looked at, each with what is asked about it. Of a claim that the payer split over several loops, which are entered together, the first one stands for all.</summary>
		private static List<Hx835_Claim> GetFirstLoops(IEnumerable<Hx835_Claim> enumerableHx835_Claims) {
			return enumerableHx835_Claims.Where(x => x.ClaimNum!=0 && !x.IsReversal && !x.IsPreauth && x.GetLoopsEnteredTogether().All(y => y.ClpSegmentIndex>=x.ClpSegmentIndex)).ToList();
		}

		///<summary>The rows that name no ERA come to what this one pays: nothing is missing, also where the OpenPMS API counts the claim as not entered.</summary>
		///<param name="isOnOtherCheckToo">For what is only said. Else a row on a check with another number than the ERA's is left to a person. Throws ApiException then.</param>
		private static bool IsAllThere(Hx835_Claim hx835_Claim,List<ClaimProc> listClaimProcs,bool isOnOtherCheckToo) {
			List<Hx835_Claim> listLoops=hx835_Claim.GetLoopsEnteredTogether();
			decimal paidEra=GetPaid(listLoops);
			List<ClaimProc> listRows=listClaimProcs.FindAll(x => IsPaid(x) && x.Etrans835AttachNum==0 && listLoops.Any(y => y.ClaimNum==x.ClaimNum));
			if(paidEra<=0 || hx835_Claim.IsReversal || hx835_Claim.IsPreauth || listLoops.Any(x => x.InsPaidNotRead!="") || Sum(listRows)!=paidEra) {
				return false;
			}
			return isOnOtherCheckToo || listRows.Select(x => x.ClaimPaymentNum).Where(x => x!=0).Distinct().Select(x => ClaimPayments.GetOne(x)?.CheckNum)
				.All(x => string.IsNullOrWhiteSpace(x) || EraPaymentLookups.IsSameCheckNum(x,hx835_Claim.Era.TransRefNum));
		}

		///<summary>Whether a row was entered from this ERA. The API does not say of which ERA a row is: of this one, unless the claim had another before.</summary>
		private static Func<ClaimProc,bool> MakeIsOfThisEra(Hx835_Claim hx835_Claim,List<Etrans835Attach>? listEtrans835Attaches) {
			if(hx835_Claim.StateOfApi!=null) {
				return x => x.Etrans835AttachNum!=0 && !hx835_Claim.StateOfApi.IsSupplemental;
			}
			List<long> listAttachNums=EraClaimProcLinks.GetAttachNumsForEraClaim(hx835_Claim,listEtrans835Attaches??new List<Etrans835Attach>());
			return x => x.Etrans835AttachNum!=0 && listAttachNums.Contains(x.Etrans835AttachNum);
		}

		#region The question before the payment window
		///<summary>What stands before the question about a supplemental payment when the claim has a payment already: how much, from where, and what the claim has with this one. That a payment is from another ERA is said of the rows that
		///name one; a row that names none was typed by hand, or is older than the link. "": there is none, or the sums are not known. listClaimProcsForClaim: all rows of the claim.</summary>
		public static string GetTextOfSums(Hx835_Claim hx835_Claim,List<ClaimProc> listClaimProcsForClaim) {
			List<Hx835_Claim> listLoops=hx835_Claim.GetLoopsEnteredTogether();
			if(hx835_Claim.IsReversal || hx835_Claim.IsPreauth || listLoops.Any(x => x.InsPaidNotRead!="")) {
				return "";
			}
			List<ClaimProc> listRows=listClaimProcsForClaim.FindAll(IsPaid);
			decimal unknown=Sum(listRows.Where(x => x.Etrans835AttachNum==0));
			decimal fromEras=Sum(listRows.Where(x => x.Etrans835AttachNum!=0));
			decimal paid=unknown+fromEras;
			decimal paidEra=GetPaid(listLoops);
			if(paid<=0 || paidEra<=0) {
				return "";
			}
			string stands=fromEras==0 ? string.Format(Lans.g("FormEtrans835Edit","{0} stands on this claim already, and Open PMS doesn't know from which ERA."),paid.ToString("F"))
				: unknown==0 ? string.Format(Lans.g("FormEtrans835Edit","{0} stands on this claim already, from another ERA."),paid.ToString("F"))
				: string.Format(Lans.g("FormEtrans835Edit","{0} stands on this claim already, {1} of it from another ERA, and of {2} Open PMS doesn't know from which ERA."),paid.ToString("F"),fromEras.ToString("F"),unknown.ToString("F"));
			return stands+" "+string.Format(Lans.g("FormEtrans835Edit","With this payment it has {0}; the payer's message says {1}."),(paid+paidEra).ToString("F"),paidEra.ToString("F"));
		}

		///<summary>Before the question about a payment of this very ERA that was entered already. "": nothing stands on the claim.</summary>
		public static string GetTextStands(List<ClaimProc> listClaimProcsForClaim) {
			decimal paid=Sum(listClaimProcsForClaim.Where(IsPaid));
			return paid<=0 ? "" : string.Format(Lans.g("FormEtrans835Edit","{0} stands on this claim already."),paid.ToString("F"));
		}
		#endregion The question before the payment window

		#region Money on no claim
		///<summary>Before the claim opens, as its payment counts as entered. amount: what GetOnNoClaim says.</summary>
		public static string GetTextEnterRest(Hx835_Claim hx835_Claim,decimal amount) {
			decimal paidEra=GetPaid(hx835_Claim.GetLoopsEnteredTogether());
			return string.Format(Lans.g("FormEtrans835Edit","{0} stands on this claim already, and Open PMS doesn't know from which ERA. The payer's message says {1}: {2} of it is not on this claim. Enter the rest in the claim."),
				(paidEra-amount).ToString("F"),paidEra.ToString("F"),amount.ToString("F"));
		}

		///<summary>What the window says of the ERA's claims. Reads their rows, and more only for a claim that was typed with the ERA's check number and has less than the ERA pays. Throws ApiException. listEtrans835Attaches: not needed
		///when the OpenPMS API has read the ERA.</summary>
		public static EraClaimsNow Read(X835 x835,Func<Hx835_Claim,bool> funcIsEntered,List<Etrans835Attach>? listEtrans835Attaches=null) {
			EraClaimsNow eraClaimsNow=new EraClaimsNow();
			List<long> listClaimNums=x835.ListClaimsPaid.Where(x => !x.IsPreauth && x.ClaimNum!=0).Select(x => x.ClaimNum).Distinct().ToList();
			if(listClaimNums.Count==0) {
				return eraClaimsNow;
			}
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaims(listClaimNums);
			eraClaimsNow.IsNothingToFinalize=Etranss.IsFinalizedAlready(listClaimProcs);
			Dictionary<int,decimal> dictionaryOnNoClaim=ReadOnNoClaim(x835,x835.ListClaimsPaid,listEtrans835Attaches,listClaimProcs);
			foreach(Hx835_Claim hx835_Claim in GetFirstLoops(x835.ListClaimsPaid)) {
				if(dictionaryOnNoClaim.TryGetValue(hx835_Claim.ClpSegmentIndex,out decimal amount)) {
					eraClaimsNow.DictionaryNotes[hx835_Claim.ClpSegmentIndex]=string.Format(Lans.g("FormEtrans835Edit","{0} not on this claim."),amount.ToString("F"));
					continue;
				}
				decimal unknown=Sum(listClaimProcs.Where(x => IsPaid(x) && x.Etrans835AttachNum==0 && x.ClaimNum==hx835_Claim.ClaimNum));
				if(unknown>0 && !funcIsEntered(hx835_Claim)) {
					eraClaimsNow.DictionaryNotes[hx835_Claim.ClpSegmentIndex]=string.Format(IsAllThere(hx835_Claim,listClaimProcs,isOnOtherCheckToo:true) ? Lans.g("FormEtrans835Edit","{0} stands on this claim already, as much as this payment.")
						: Lans.g("FormEtrans835Edit","{0} was entered on this claim already, this payment isn't."),unknown.ToString("F"));
				}
			}
			return eraClaimsNow;
		}

		///<summary>What the window says of the claims where the API tells it (EraClaimState.IsPaidBeforeKnown). Nothing is read. isNothingToFinalize: by the API's word.</summary>
		public static EraClaimsNow OfApi(X835 x835,bool isNothingToFinalize) {
			EraClaimsNow eraClaimsNow=new EraClaimsNow { IsNothingToFinalize=isNothingToFinalize };
			foreach(Hx835_Claim hx835_Claim in GetFirstLoops(x835.ListClaimsPaid).FindAll(x => x.StateOfApi!=null)) {
				EraClaimState eraClaimState=hx835_Claim.StateOfApi;
				string note=eraClaimState.Missing.Amount>0 ? string.Format(Lans.g("FormEtrans835Edit","{0} not on this claim."),eraClaimState.Missing.Amount.ToString("F"))
					: eraClaimState.PaidBefore>0 && !eraClaimState.IsEntered && !eraClaimState.Missing.IsNotRead
					? string.Format(Lans.g("FormEtrans835Edit","{0} was entered on this claim already, this payment isn't."),eraClaimState.PaidBefore.ToString("F")) : "";
				if(note!="") {
					eraClaimsNow.DictionaryNotes[hx835_Claim.ClpSegmentIndex]=note;
				}
			}
			return eraClaimsNow;
		}

		///<summary>What the API says of the whole ERA (EraClaimState.Missing): of a claim that the payer split over several loops, once.</summary>
		public static decimal GetSumOnNoClaimOfApi(X835 x835) {
			return GetFirstLoops(x835.ListClaimsPaid).Where(x => x.StateOfApi!=null).Sum(x => x.StateOfApi.Missing.Amount);
		}

		///<summary>How much of the payment of each of these claims is not on it, by ClpSegmentIndex; those with nothing left over are not in it. listClaimProcsRead: the rows of the claims, when they were read already.</summary>
		public static Dictionary<int,decimal> ReadOnNoClaim(X835 x835,List<Hx835_Claim> listHx835_Claims,List<Etrans835Attach>? listEtrans835Attaches=null,List<ClaimProc>? listClaimProcsRead=null) {
			Dictionary<int,decimal> dictionaryAmounts=new Dictionary<int,decimal>();
			List<Hx835_Claim> listFirstLoops=GetFirstLoops(listHx835_Claims).FindAll(x => x.StateOfApi?.IsPaidBeforeKnown!=true && x.GetLoopsEnteredTogether().All(y => y.InsPaidNotRead==""));
			if(listFirstLoops.Count==0 || string.IsNullOrWhiteSpace(x835.TransRefNum)) {
				return dictionaryAmounts;
			}
			List<ClaimProc> listClaimProcs=listClaimProcsRead??ClaimProcs.RefreshForClaims(listFirstLoops.SelectMany(x => x.GetLoopsEnteredTogether()).Select(x => x.ClaimNum).Where(x => x!=0).Distinct().ToList());
			Dictionary<long,bool> dictionaryIsOfNumber=new Dictionary<long,bool>();
			bool IsInPaymentOfNumber(ClaimProc claimProc) {
				if(claimProc.ClaimPaymentNum==0) {
					return false;
				}
				if(!dictionaryIsOfNumber.TryGetValue(claimProc.ClaimPaymentNum,out bool isOfNumber)) {
					isOfNumber=EraPaymentLookups.IsSameCheckNum(ClaimPayments.GetOne(claimProc.ClaimPaymentNum)?.CheckNum,x835.TransRefNum);
					dictionaryIsOfNumber[claimProc.ClaimPaymentNum]=isOfNumber;
				}
				return isOfNumber;
			}
			foreach(Hx835_Claim hx835_Claim in listFirstLoops) {
				Func<ClaimProc,bool> funcIsOfThisEra=MakeIsOfThisEra(hx835_Claim,listEtrans835Attaches);
				if(GetOnNoClaim(hx835_Claim,listClaimProcs,IsInPaymentOfNumber,funcIsOfThisEra)==0) {
					continue;
				}
				//The rest may have been typed on another claim of the patient.
				long patNum=listClaimProcs.First(x => x.ClaimNum==hx835_Claim.ClaimNum).PatNum;
				List<ClaimProc> listClaimProcsPatient=ClaimProcs.Refresh(new List<long> { patNum });
				decimal amount=GetOnNoClaim(hx835_Claim,RemoveOfOtherEras(hx835_Claim,listClaimProcsPatient,IsInPaymentOfNumber),IsInPaymentOfNumber,funcIsOfThisEra);
				if(amount>0) {
					dictionaryAmounts[hx835_Claim.ClpSegmentIndex]=amount;
				}
			}
			return dictionaryAmounts;
		}

		///<summary>Without the payments on another claim, such as one that was split off, that another ERA may have paid: it is matched with that claim, and no row there names it (as EraUnlinkedPayments.IsAllThere; a part was typed with this
		///ERA's number here, so an ERA that came later counts too). One in an insurance payment with this ERA's number stays. Where the OpenPMS API has read the ERA, the matches are not known here, and nothing is left out.</summary>
		private static List<ClaimProc> RemoveOfOtherEras(Hx835_Claim hx835_Claim,List<ClaimProc> listClaimProcs,Func<ClaimProc,bool> funcIsInPaymentOfNumber) {
			List<long> listClaimNumsOwn=hx835_Claim.GetLoopsEnteredTogether().Select(x => x.ClaimNum).ToList();
			List<ClaimProc> listRows=listClaimProcs.FindAll(x => IsPaid(x) && x.Etrans835AttachNum==0 && x.ClaimNum!=0 && !listClaimNumsOwn.Contains(x.ClaimNum) && !funcIsInPaymentOfNumber(x));
			if(hx835_Claim.StateOfApi!=null || listRows.Count==0) {
				return listClaimProcs;
			}
			List<Etrans835Attach> listAttaches=Etrans835Attaches.GetForEtransNumOrClaimNums(false,new List<long>(),listRows.Select(x => x.ClaimNum).Distinct().ToArray())
				.FindAll(x => x.EtransNum!=hx835_Claim.Era.EtransSource.EtransNum && !x.IsFileIncomplete);
			List<long> listClaimNumsLeft=listAttaches.GroupBy(x => (x.ClaimNum,x.EtransNum)).Where(x => !listClaimProcs.Any(y => y.ClaimNum==x.Key.ClaimNum && y.Etrans835AttachNum!=0
				&& listAttaches.Any(z => z.EtransNum==x.Key.EtransNum && z.Etrans835AttachNum==y.Etrans835AttachNum))).Select(x => x.Key.ClaimNum).ToList();
			return listClaimProcs.FindAll(x => !listClaimNumsLeft.Contains(x.ClaimNum) || !listRows.Contains(x));
		}

		///<summary>What the ERA pays on the claim, less what was typed for it: with its check number, or in no insurance payment yet, on the claim or on another one that the ERA does not pay. In doubt less: nobody is to look for money
		///that is there. 0 when rows were entered from the ERA, since staff then decided about each, and when no row has the ERA's number.</summary>
		///<param name="funcIsInPaymentOfNumber">The row is in an insurance payment with the ERA's check number.</param>
		public static decimal GetOnNoClaim(Hx835_Claim hx835_Claim,List<ClaimProc> listClaimProcsOfPatient,Func<ClaimProc,bool> funcIsInPaymentOfNumber,Func<ClaimProc,bool> funcIsOfThisEra) {
			List<Hx835_Claim> listLoops=hx835_Claim.GetLoopsEnteredTogether();
			List<long> listClaimNums=listLoops.Select(x => x.ClaimNum).ToList();
			List<ClaimProc> listRowsClaim=listClaimProcsOfPatient.FindAll(x => IsPaid(x) && listClaimNums.Contains(x.ClaimNum));
			if(listRowsClaim.Any(funcIsOfThisEra) || !listRowsClaim.Any(x => x.Etrans835AttachNum==0 && funcIsInPaymentOfNumber(x))) {
				return 0;
			}
			//Of what was typed only the payments: one that was given back later does not make the ERA's money missing again.
			List<ClaimProc> listTyped=listClaimProcsOfPatient.FindAll(x => IsPaid(x) && x.Etrans835AttachNum==0 && x.InsPayAmt>0);
			List<Hx835_Claim> listOthers=hx835_Claim.Era.ListClaimsPaid.FindAll(x => x.ClaimNum!=0 && !listClaimNums.Contains(x.ClaimNum));
			List<long> listProcNums=listRowsClaim.Select(x => x.ProcNum).Concat(listLoops.SelectMany(x => x.ListProcs).Select(x => x.ProcNum)).Where(x => x!=0).ToList();
			bool IsTypedForIt(ClaimProc claimProc) {
				if(listClaimNums.Contains(claimProc.ClaimNum)) {
					return claimProc.ClaimPaymentNum==0 || funcIsInPaymentOfNumber(claimProc);
				}
				if(listOthers.Any(x => x.ClaimNum==claimProc.ClaimNum)) {
					return false;
				}
				return claimProc.ClaimPaymentNum==0 ? listProcNums.Contains(claimProc.ProcNum) && claimProc.PlanNum==listRowsClaim[0].PlanNum : funcIsInPaymentOfNumber(claimProc);
			}
			decimal typed=Sum(listTyped.Where(IsTypedForIt));
			//Typed on the wrong one of two claims that the ERA pays.
			foreach(IGrouping<long,Hx835_Claim> grouping in listOthers.GroupBy(x => x.ClaimNum)) {
				typed+=Math.Max(0,Sum(listTyped.Where(x => x.ClaimNum==grouping.Key && funcIsInPaymentOfNumber(x)))-Math.Round(grouping.Sum(x => x.InsPaid),2));
			}
			return Math.Max(0,GetPaid(listLoops)-typed);
		}
		#endregion Money on no claim

		#region The question before an ERA is finalized
		///<summary>Asked, beginning at No, before the insurance payment of the ERA is made while a claim is still to enter, or has less than the ERA pays although its check number is on it. "": none. Of one such claim with the difference,
		///unless an earlier payment stands on it, which may be another ERA's. listClaimProcs: the rows of the ERA's claims, of which one at least is on no insurance payment. isFinalized: the ERA counts as finalized (IsFinalized), so a payment
		///for it may be there already. Throws ApiException.</summary>
		public static string GetQuestionFinalize(X835 x835,List<ClaimProc> listClaimProcs,Func<Hx835_Claim,bool> funcIsEntered,List<Etrans835Attach>? listEtrans835Attaches=null,bool isFinalized=false) {
			return GetQuestionFinalize(GetTextOpen(x835,listClaimProcs,funcIsEntered,listEtrans835Attaches),isFinalized);
		}

		///<summary>open: what is still to enter; "" where nothing is, or where the API asks about that itself (era_money_on_no_claim).</summary>
		public static string GetQuestionFinalize(string open,bool isFinalized) {
			if(isFinalized) {
				open=Lans.g("X835","This ERA counts as finalized, and an insurance payment for it may be there already. A new one takes what is on none yet.")+(open=="" ? "" : " "+open);
			}
			return open=="" ? "" : open+" "+Lans.g("X835","Finalize the payment anyway?");
		}

		public static bool IsFinalized(X835Status x835Status) {
			return x835Status==X835Status.Finalized || x835Status==X835Status.FinalizedSomeDetached || x835Status==X835Status.FinalizedAllDetached;
		}

		///<summary>What is still to enter. "": nothing.</summary>
		private static string GetTextOpen(X835 x835,List<ClaimProc> listClaimProcs,Func<Hx835_Claim,bool> funcIsEntered,List<Etrans835Attach>? listEtrans835Attaches) {
			Dictionary<int,decimal> dictionaryOnNoClaim=ReadOnNoClaim(x835,x835.ListClaimsPaid,listEtrans835Attaches,listClaimProcs);
			List<Hx835_Claim> listOpen=x835.ListClaimsPaid.Where(x => !x.IsPreauth && x.ClaimNum!=0 && ((!funcIsEntered(x) && !IsAllThere(x,listClaimProcs,isOnOtherCheckToo:false)) || dictionaryOnNoClaim.ContainsKey(x.ClpSegmentIndex))).GroupBy(x => x.ClaimNum).Select(x => x.First()).ToList();
			if(listOpen.Count==0) {
				return "";
			}
			string open=listOpen.Count==1 ? Lans.g("X835","1 claim is still to enter") : string.Format(Lans.g("X835","{0} claims are still to enter"),listOpen.Count);
			string difference="";
			if(listOpen.Count==1) {
				List<Hx835_Claim> listLoops=listOpen[0].GetLoopsEnteredTogether();
				List<ClaimProc> listRows=listClaimProcs.FindAll(x => IsPaid(x) && listLoops.Any(y => y.ClaimNum==x.ClaimNum));
				decimal paidEra=GetPaid(listLoops);
				decimal missing=0;
				if(!listOpen[0].IsReversal && listLoops.All(x => x.InsPaidNotRead=="") && !dictionaryOnNoClaim.TryGetValue(listOpen[0].ClpSegmentIndex,out missing) && listRows.All(x => x.ClaimPaymentNum==0 && x.Etrans835AttachNum==0)) {
					missing=paidEra-Sum(listRows);
				}
				if(missing>0) {
					difference=": "+string.Format(Lans.g("X835","{0} not on this claim. The payer's message says {1}, the claim has {2}."),missing.ToString("F"),paidEra.ToString("F"),(paidEra-missing).ToString("F"));
				}
			}
			return open+(difference=="" ? "." : difference);
		}
		#endregion The question before an ERA is finalized
	}
}
