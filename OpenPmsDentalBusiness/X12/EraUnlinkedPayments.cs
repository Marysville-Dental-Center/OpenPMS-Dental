// By number (2026-12-26): when a claim's rows name no ERA (typed by hand, or older than claimproc.Etrans835AttachNum), whether they show the payment of
// an ERA claim. The matching of Hx835_Claim.IsProcessed asks for a row of the procedure and any amount in it, so a second payment was shown as entered
// although it was in no row. The rule is in docs/port-notes/B-ERA.md, "An ERA whose payment no row shows".
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class EraUnlinkedPayments {
		///<summary>True when the ERA claim pays something and the claim's rows, which name no ERA, show neither its check number nor its amount: the payment is still to be entered,
		///or a person has to look. When the payer split the claim over several CLP loops: the money of all of them, and the rows on the claims of all of them. listClaimProcsAll,
		///listEtrans835Attaches: of all claims of the ERA, so that what has to be read is read once for all of them.</summary>
		public static bool IsPaymentMissing(Hx835_Claim hx835_Claim,List<Hx835_ShortClaimProc> listClaimProcsAll,List<Etrans835Attach> listEtrans835Attaches) {
			if(hx835_Claim.IsReversal || hx835_Claim.IsPreauth) {
				return false;
			}
			List<Hx835_Claim> listClpLoops=hx835_Claim.GetLoopsEnteredTogether();
			List<Hx835_Proc> listProcs=listClpLoops.SelectMany(x => x.ListProcs).ToList();
			//Of lines whose paid amount cannot be read: what they are worth by the claim's payment, or else whether staff entered them.
			bool isPaidUnknown=EraPaidNotRead.IsUnknown(listClpLoops);
			decimal paidNotRead=EraPaidNotRead.GetWorth(listClpLoops);
			decimal paidEraProcs=Math.Round(listProcs.Sum(x => x.InsPaid)+paidNotRead,2);
			bool isClaimNotRead=listClpLoops.Any(x => x.InsPaidNotRead!="");
			decimal paidEra=isClaimNotRead ? paidEraProcs : Math.Round(listClpLoops.Sum(x => x.InsPaid),2);
			List<Hx835_ShortClaimProc> listClaimProcsForEraClaim=Hx835_Claim.GetClaimProcsForLoops(listClpLoops,
				EraClaimProcLinks.RemoveEnteredFromOtherEraClaims(hx835_Claim,listClaimProcsAll,listEtrans835Attaches),listEtrans835Attaches);
			List<long> listAttachNumsThis=EraClaimProcLinks.GetAttachNumsForEraClaim(hx835_Claim,listEtrans835Attaches);
			if(listClaimProcsForEraClaim.Any(x => listAttachNumsThis.Contains(x.Etrans835AttachNum))) {
				return EraAmountMissing.Get(hx835_Claim,listClaimProcsAll,listEtrans835Attaches).IsOpen;//Entered from this ERA.
			}
			bool isForClaimOrSplitOff=IsForClaimOrSplitOff(listClpLoops,listProcs,listClaimProcsAll,listClaimProcsForEraClaim);
			if(paidEra==0 && !isClaimNotRead) {
				return isForClaimOrSplitOff;
			}
			//None when only rows that wait for a payment match, on a claim that was split off: the ERA's payment is nowhere then.
			List<Hx835_ShortClaimProc> listRows=listClaimProcsForEraClaim.FindAll(x => x.Status==ClaimProcStatus.Received || x.Status==ClaimProcStatus.Supplemental);
			bool hasEarlierEra=hx835_Claim.HasEarlierEra(listEtrans835Attaches);
			EraPaymentLookups eraPaymentLookups=hx835_Claim.Era.PaymentLookups;
			//The received rows on a claim that has an earlier ERA are that ERA's payment. Asked for each row's own claim: the other claims may have none.
			List<Etrans835Attach> listAttachesOfRows=eraPaymentLookups.GetWithAttachesOfSplitClaims(hx835_Claim.Era,listRows,listEtrans835Attaches);
			List<List<Hx835_ShortClaimProc>> listRowsOfAmount=new List<List<Hx835_ShortClaimProc>> {
				listRows.FindAll(x => x.Status==ClaimProcStatus.Supplemental || !hx835_Claim.HasEarlierEra(x.ClaimNum,listAttachesOfRows)) };
			if(hasEarlierEra) {
				//Or the supplemental rows alone: in their insurance payment can also be a received row, of a claim that was split off, which this ERA does not pay.
				listRowsOfAmount.Add(listRows.FindAll(x => x.Status==ClaimProcStatus.Supplemental));
			}
			//The payer's amounts on the claim itself are in the claim's payment, and staff may have left them out.
			List<Hx835_Proc> listProcsPaid=listProcs.FindAll(x => x.InsPaid!=0 || (x.InsPaidNotRead!="" && paidNotRead>0));
			bool IsShown(List<Hx835_ShortClaimProc> listRowsShown) {
				if(isClaimNotRead && Sum(listRowsShown)==0) {//Such as a claim that staff set to Received without this money. Nothing says that the payer paid 0.
					return false;
				}
				if(isPaidUnknown) {
					return AreUnknownInRows(hx835_Claim,listClpLoops,paidEraProcs,listRowsShown,listClaimProcsAll,listEtrans835Attaches);
				}
				return IsAmountInRows(paidEra,listProcsPaid,listRowsShown) || (paidEraProcs!=0 && IsAmountInRows(paidEraProcs,listProcsPaid,listRowsShown));
			}
			if(!isForClaimOrSplitOff && listRowsOfAmount.Any(IsShown)) {
				return false;
			}
			if(eraPaymentLookups.IsCheckNumOfAnyRow(hx835_Claim.Era.TransRefNum,listRows,listClaimProcsAll)) {
				return false;
			}
			//Of a claim whose own amount cannot be read: 0.00 typed by hand is not the payment of an earlier ERA either, so nothing was received twice.
			List<Hx835_ShortClaimProc> listRowsAnyEra=Hx835_Claim.GetClaimProcsForLoops(listClpLoops,listClaimProcsAll,listEtrans835Attaches)
				.FindAll(x => x.Status==ClaimProcStatus.Received || x.Status==ClaimProcStatus.Supplemental);
			if(isClaimNotRead && listRowsAnyEra.Count>0 && Sum(listRowsAnyEra)==0 && listRowsAnyEra.All(x => x.Etrans835AttachNum==0)) {
				return true;
			}
			//The same payment received twice stays as it was.
			return !(hasEarlierEra && eraPaymentLookups.IsSamePaymentInOtherEra(hx835_Claim,listEtrans835Attaches));
		}

		///<summary>True when a line of the ERA, without our procedure number, fits a procedure of the claim that still waits and also one that was split off, by the code and the fee. A row on the claim
		///that was split off says nothing then about whose the line is: an open claim does not count as entered by it, whatever its amount.</summary>
		private static bool IsForClaimOrSplitOff(List<Hx835_Claim> listClpLoops,List<Hx835_Proc> listProcs,List<Hx835_ShortClaimProc> listClaimProcsAll,
			List<Hx835_ShortClaimProc> listClaimProcsForEraClaim)
		{
			List<long> listClaimNums=listClpLoops.Select(x => x.ClaimNum).ToList();
			List<Hx835_ShortClaimProc> listRowsSplitOff=listClaimProcsForEraClaim.FindAll(x => x.ProcNum!=0 && !listClaimNums.Contains(x.ClaimNum));
			if(listRowsSplitOff.Count==0) {
				return false;
			}
			List<Hx835_ShortClaimProc> listRowsClaim=listClaimProcsAll.FindAll(x => x.ProcNum!=0 && listClaimNums.Contains(x.ClaimNum));
			return listProcs.Any(x => !listRowsSplitOff.Concat(listRowsClaim).Any(y => y.ProcNum==x.ProcNum)
				&& listRowsSplitOff.Any(y => IsCodeAndFee(y,x))
				&& listRowsClaim.Any(y => IsCodeAndFee(y,x) && y.Status==ClaimProcStatus.NotReceived)
				&& !listRowsClaim.Any(y => IsCodeAndFee(y,x) && y.Status==ClaimProcStatus.Received));
		}

		private static bool IsCodeAndFee(Hx835_ShortClaimProc claimProc,Hx835_Proc hx835_Proc) {
			return claimProc.CodeSent==hx835_Proc.ProcCodeBilled && (decimal)claimProc.FeeBilled==hx835_Proc.ProcFee;
		}

		///<summary>True when a claim that was split off from this one, in the payment window of this ERA or of another, has a payment that was not entered from an ERA. It may be this ERA's,
		///whatever its amount, so automatic processing does not post this one. For a reversal, only an amount that was taken back already counts.</summary>
		public static bool HasPaymentOnClaimSplitOff(Hx835_Claim hx835_Claim,List<Hx835_ShortClaimProc> listClaimProcsAll,List<Etrans835Attach> listEtrans835Attaches) {
			if(hx835_Claim.ClaimNum==0 || hx835_Claim.IsPreauth) {
				return false;
			}
			return GetRowsSplitOff(hx835_Claim,listClaimProcsAll,listEtrans835Attaches,isWithPaidInOwnLoop:false,hx835_Claim.Era.PaymentLookups).Any(x => x.Etrans835AttachNum==0
				&& (x.Status==ClaimProcStatus.Received || x.Status==ClaimProcStatus.Supplemental)
				&& EraClaimProcLinks.IsAmountEntered(hx835_Claim,x));
		}

		///<summary>True when a line of the ERA may be for a procedure that was split off from the claim: the line has its number, or no number of the claim's and its code and fee. Whether that
		///procedure waits or was paid by another ERA, the payment may belong to the other claim, so automatic processing does not post it. A line with the number of a procedure on the claim is certain.</summary>
		public static bool HasLineForClaimSplitOff(Hx835_Claim hx835_Claim,List<Hx835_ShortClaimProc> listClaimProcsAll,List<Etrans835Attach> listEtrans835Attaches) {
			if(hx835_Claim.ClaimNum==0 || hx835_Claim.IsPreauth) {
				return false;
			}
			List<Hx835_Claim> listClpLoops=hx835_Claim.GetLoopsEnteredTogether();
			List<Hx835_ShortClaimProc> listRowsClaim=listClaimProcsAll.FindAll(x => x.ProcNum!=0 && listClpLoops.Any(y => y.ClaimNum==x.ClaimNum));
			List<Hx835_ShortClaimProc> listRowsNamed=GetRowsSplitOff(hx835_Claim,listClaimProcsAll,listEtrans835Attaches,isWithPaidInOwnLoop:true,hx835_Claim.Era.PaymentLookups).FindAll(x => x.ProcNum!=0);
			List<Hx835_ShortClaimProc> listRowsAlike=GetRowsSplitOff(hx835_Claim,listClaimProcsAll,listEtrans835Attaches,isWithPaidInOwnLoop:false,hx835_Claim.Era.PaymentLookups).FindAll(x => x.ProcNum!=0);
			HashSet<long> hashSetProcNumsNamed=EraLinesWithoutRow.GetProcNumsNamed(listClpLoops);//A procedure that another line names is not this line's.
			foreach(Hx835_Claim hx835_ClaimLoop in listClpLoops) {
				foreach(Hx835_Proc hx835_Proc in hx835_ClaimLoop.ListProcs) {
					if(listRowsClaim.Any(x => x.ProcNum==hx835_Proc.ProcNum)) {
						continue;
					}
					//A reversal has the fee below zero, as it is matched to the claim's procedure when it is posted (ClaimProcs.CreateSuppClaimProcs).
					decimal fee=hx835_ClaimLoop.IsReversal ? -hx835_Proc.ProcFee : hx835_Proc.ProcFee;
					if(listRowsNamed.Any(x => x.ProcNum==hx835_Proc.ProcNum) || listRowsAlike.Any(x => x.CodeSent==hx835_Proc.ProcCodeBilled && (decimal)x.FeeBilled==fee && !hashSetProcNumsNamed.Contains(x.ProcNum))) {
						return true;
					}
				}
			}
			return false;
		}

		///<summary>The rows on the claims that were split off from the ERA claim's, in the payment window of this ERA or of another. isWithPaidInOwnLoop: with those of a claim known only through another
		///ERA that this ERA pays in a CLP loop of its own: what is for that claim stands there, and not in this one's lines.</summary>
		internal static List<Hx835_ShortClaimProc> GetRowsSplitOff(Hx835_Claim hx835_Claim,List<Hx835_ShortClaimProc> listClaimProcsAll,List<Etrans835Attach> listEtrans835Attaches,bool isWithPaidInOwnLoop,
			EraPaymentLookups eraPaymentLookups)
		{
			List<Hx835_Claim> listClpLoops=hx835_Claim.GetLoopsEnteredTogether();
			List<long> listClaimNums=listClpLoops.Select(x => x.ClaimNum).ToList();
			return Hx835_Claim.GetClaimProcsForLoops(listClpLoops,listClaimProcsAll,listEtrans835Attaches)
				.Concat(eraPaymentLookups.GetClaimProcsSplitOffInOtherEras(hx835_Claim.Era,listClaimNums,listEtrans835Attaches)
					.Where(x => isWithPaidInOwnLoop || !hx835_Claim.Era.ListClaimsPaid.Any(y => y.ClaimNum==x.ClaimNum)))
				.Where(x => !listClaimNums.Contains(x.ClaimNum)).ToList();
		}

		///<summary>The tool tip of an empty Recd cell when Hx835_Claim.MayBeProcessed: how staff settle a payment that was typed by hand and is this one.</summary>
		public static string GetToolTipNotEntered(Hx835_Claim hx835_Claim) {
			if(hx835_Claim.GetLoopsEnteredTogether().Any(x => x.InsPaidNotRead!="")) {
				return Lans.g("X835","The amount of this payment can't be read. If the claim has this payment, enter the ERA's check number in the insurance payment. If not, enter it from this ERA, also when it is 0.");
			}
			return Lans.g("X835","The claim has a payment that was not entered from this ERA. If it is this one, enter the ERA's check number in the insurance payment.");
		}

		///<summary>True when the amount is that of all rows together, of the received or the supplemental ones, of those of one insurance payment, or of one row that can hold all of
		///it: a By Total row, or the row of the only procedure that the ERA pays. Another single row does not count, since its amount may be the same by chance.</summary>
		private static bool IsAmountInRows(decimal paid,List<Hx835_Proc> listProcsPaid,List<Hx835_ShortClaimProc> listRows) {
			if(listRows.Count==0) {
				return false;
			}
			if(Sum(listRows)==paid
				|| listRows.GroupBy(x => x.Status).Any(x => Sum(x)==paid)
				|| listRows.Where(x => x.ClaimPaymentNum!=0).GroupBy(x => x.ClaimPaymentNum).Any(x => Sum(x)==paid)
				|| listRows.Any(x => x.ProcNum==0 && Sum(new[] { x })==paid))
			{
				return true;
			}
			return listProcsPaid.Count==1 && listRows.Any(x => IsRowOfProc(x,listProcsPaid[0],listRows) && Sum(new[] { x })==paid);
		}

		///<summary>True when the rows have an amount of staff for each one that cannot be read, and beside these at least what the lines that can be read paid.</summary>
		private static bool AreUnknownInRows(Hx835_Claim hx835_Claim,List<Hx835_Claim> listClpLoops,decimal paidRead,List<Hx835_ShortClaimProc> listRows,List<Hx835_ShortClaimProc> listClaimProcsAll,
			List<Etrans835Attach> listEtrans835Attaches)
		{
			List<Hx835_ShortClaimProc> GetRows(bool isWithPaidInOwnLoop) =>
				GetRowsSplitOff(hx835_Claim,listClaimProcsAll,listEtrans835Attaches,isWithPaidInOwnLoop,hx835_Claim.Era.PaymentLookups);
			return EraPaidNotRead.AreEntered(listClpLoops,listClaimProcsAll.FindAll(x => listClpLoops.Any(y => y.ClaimNum==x.ClaimNum)),
					() => new EraRowsSplitOff { ListNamed=GetRows(true),ListAlike=GetRows(false) },x => listRows.Any(y => y.ClaimProcNum==x.ClaimProcNum),out List<Hx835_ShortClaimProc> listRowsTaken)
				&& Sum(listRows.Where(x => !listRowsTaken.Any(y => y.ClaimProcNum==x.ClaimProcNum)))>=paidRead;
		}

		///<summary>By number when the ERA's number is one of the rows', else by the code.</summary>
		private static bool IsRowOfProc(Hx835_ShortClaimProc claimProc,Hx835_Proc hx835_Proc,List<Hx835_ShortClaimProc> listRows) {
			if(claimProc.ProcNum==0) {
				return false;
			}
			if(hx835_Proc.ProcNum!=0 && listRows.Any(x => x.ProcNum==hx835_Proc.ProcNum)) {
				return claimProc.ProcNum==hx835_Proc.ProcNum;
			}
			return claimProc.CodeSent==hx835_Proc.ProcCodeBilled;
		}

		private static decimal Sum(IEnumerable<Hx835_ShortClaimProc> listRows) {
			return Math.Round(listRows.Sum(x => (decimal)x.InsPayAmt),2);
		}
	}

	///<summary>What EraUnlinkedPayments has to read, held by the X835: nothing until a payment is not found by its amount, then one read each for all claims of the ERA.</summary>
	public class EraPaymentLookups {
		private readonly Dictionary<long,string> _dictCheckNums=new Dictionary<long,string>();
		private readonly Dictionary<long,Etrans835> _dictEtrans835s=new Dictionary<long,Etrans835>();
		private readonly HashSet<long> _hashSetEtransNumsRead=new HashSet<long>();
		private List<Etrans835Attach>? _listAttachesOfSplitClaims;
		private List<Etrans835Attach>? _listAttachesOfOtherEras;
		private List<Hx835_ShortClaimProc>? _listClaimProcsSplitOffInOtherEras;
		private readonly Dictionary<long,List<Hx835_ShortClaimProc>> _dictClaimProcsOfCheckNum=new Dictionary<long,List<Hx835_ShortClaimProc>>();

		///<summary>How many times the database was asked.</summary>
		public int CountReads { get; private set; }

		///<summary>The given attaches, and those of the claims that were split off from this ERA when a received row is on one of them. What was read for the ERA has the attaches of the claims that
		///its CLP loops pay; another ERA can have been attached to a claim that was split off.</summary>
		public List<Etrans835Attach> GetWithAttachesOfSplitClaims(X835 x835,List<Hx835_ShortClaimProc> listRows,List<Etrans835Attach> listEtrans835Attaches) {
			List<long> listClaimNumsPaid=x835.ListClaimsPaid.Select(x => x.ClaimNum).ToList();
			if(!listRows.Any(x => x.Status==ClaimProcStatus.Received && !listClaimNumsPaid.Contains(x.ClaimNum))) {
				return listEtrans835Attaches;
			}
			if(_listAttachesOfSplitClaims==null) {
				long[] arrayClaimNums=listEtrans835Attaches.Where(x => x.EtransNum==x835.EtransSource.EtransNum && x.ClaimNum!=0 && !listClaimNumsPaid.Contains(x.ClaimNum))
					.Select(x => x.ClaimNum).Distinct().ToArray();
				CountReads++;
				_listAttachesOfSplitClaims=Etrans835Attaches.GetForEtransNumOrClaimNums(false,new List<long>(),arrayClaimNums);
			}
			return listEtrans835Attaches.Concat(_listAttachesOfSplitClaims).ToList();
		}

		///<summary>The rows on the claims that were split off from the given ones in the payment window of another ERA. The first claim that is attached to an ERA claim is the one that it pays, those
		///after it were split off.</summary>
		public List<Hx835_ShortClaimProc> GetClaimProcsSplitOffInOtherEras(X835 x835,List<long> listClaimNums,List<Etrans835Attach> listEtrans835Attaches) {
			if(_listAttachesOfOtherEras==null) {
				List<long> listClaimNumsPaid=x835.ListClaimsPaid.Select(x => x.ClaimNum).Where(x => x!=0).ToList();
				List<long> listEtransNums=listEtrans835Attaches.Where(x => x.EtransNum!=x835.EtransSource.EtransNum && listClaimNumsPaid.Contains(x.ClaimNum)).Select(x => x.EtransNum).Distinct().ToList();
				_listAttachesOfOtherEras=new List<Etrans835Attach>();
				if(listEtransNums.Count>0) {
					CountReads++;
					_listAttachesOfOtherEras=Etrans835Attaches.GetForEtransNumOrClaimNums(false,listEtransNums);
				}
				//For each claim by itself: one that was split off can be paid by this ERA too, in a loop of its own.
				List<long> listClaimNumsSplitOff=listClaimNumsPaid.SelectMany(x => GetClaimNumsSplitOff(new List<long> { x },_listAttachesOfOtherEras)).Distinct().ToList();
				_listClaimProcsSplitOffInOtherEras=new List<Hx835_ShortClaimProc>();
				if(listClaimNumsSplitOff.Count>0) {
					CountReads++;
					_listClaimProcsSplitOffInOtherEras=Hx835_ShortClaimProc.RefreshForClaims(listClaimNumsSplitOff);
				}
			}
			List<long> listClaimNumsSplitOffFromThese=GetClaimNumsSplitOff(listClaimNums,_listAttachesOfOtherEras);
			return _listClaimProcsSplitOffInOtherEras!.FindAll(x => listClaimNumsSplitOffFromThese.Contains(x.ClaimNum));
		}

		private static List<long> GetClaimNumsSplitOff(List<long> listClaimNums,List<Etrans835Attach> listEtrans835Attaches) {
			return listEtrans835Attaches.GroupBy(x => (x.EtransNum,x.ClpSegmentIndex)).Where(x => listClaimNums.Contains(x.First().ClaimNum))
				.SelectMany(x => x.Skip(1)).Select(x => x.ClaimNum).Where(x => x!=0 && !listClaimNums.Contains(x)).Distinct().ToList();
		}

		///<summary>True when one of the rows is in an insurance payment with this check or EFT number.</summary>
		public bool IsCheckNumOfAnyRow(string? transRefNum,List<Hx835_ShortClaimProc> listRows,List<Hx835_ShortClaimProc> listClaimProcsAll) {
			if(string.IsNullOrWhiteSpace(transRefNum)) {
				return false;
			}
			ReadCheckNums(listClaimProcsAll.Concat(listRows));
			return listRows.Any(x => x.ClaimPaymentNum!=0 && IsSameCheckNum(_dictCheckNums[x.ClaimPaymentNum],transRefNum));
		}

		///<summary>The numbers of the insurance payments of these rows, those that are not known yet.</summary>
		private void ReadCheckNums(IEnumerable<Hx835_ShortClaimProc> listRows) {
			List<long> listClaimPaymentNums=listRows.Select(x => x.ClaimPaymentNum).Where(x => x!=0 && !_dictCheckNums.ContainsKey(x)).Distinct().ToList();
			if(listClaimPaymentNums.Count==0) {
				return;
			}
			CountReads++;
			List<ClaimPayment> listClaimPayments=ClaimPayments.GetByClaimPaymentNums(listClaimPaymentNums);
			foreach(long claimPaymentNum in listClaimPaymentNums) {
				_dictCheckNums[claimPaymentNum]=listClaimPayments.Find(x => x.ClaimPaymentNum==claimPaymentNum)?.CheckNum??"";
			}
		}

		///<summary>The rows of the patient of these claims in an insurance payment with the ERA's check or EFT number, on claims that the ERA does not pay.</summary>
		public List<Hx835_ShortClaimProc> GetClaimProcsOfCheckNum(X835 x835,List<long> listClaimNums) {
			if(string.IsNullOrWhiteSpace(x835.TransRefNum)) {
				return new List<Hx835_ShortClaimProc>();
			}
			if(!_dictClaimProcsOfCheckNum.TryGetValue(listClaimNums[0],out List<Hx835_ShortClaimProc>? listClaimProcs)) {
				CountReads++;
				listClaimProcs=ClaimProcs.Refresh(Claims.GetClaimsFromClaimNums(listClaimNums).Select(x => x.PatNum).Distinct().ToList()).Where(x => x.ClaimPaymentNum!=0)
					.Select(x => new Hx835_ShortClaimProc(x)).ToList();
				ReadCheckNums(listClaimProcs);
				listClaimProcs=listClaimProcs.FindAll(x => IsSameCheckNum(_dictCheckNums[x.ClaimPaymentNum],x835.TransRefNum));
				_dictClaimProcsOfCheckNum[listClaimNums[0]]=listClaimProcs;
			}
			return listClaimProcs.FindAll(x => !x835.ListClaimsPaid.Any(y => y.ClaimNum==x.ClaimNum));
		}

		private static string GetStoredCheckNum(string transRefNum) {
			return TextFit.Start(transRefNum.Trim(),ColumnWidths.Get<ClaimPayment>(nameof(ClaimPayment.CheckNum))).Trim();
		}

		///<summary>Without outer spaces and case, never when either is empty. An insurance payment made from the ERA holds only the start of a long number.</summary>
		public static bool IsSameCheckNum(string? checkNum,string? transRefNum) {
			if(string.IsNullOrWhiteSpace(checkNum) || string.IsNullOrWhiteSpace(transRefNum)) {
				return false;
			}
			string numberEra=transRefNum.Trim();
			string numberEraStored=GetStoredCheckNum(numberEra);
			return string.Equals(checkNum.Trim(),numberEra,StringComparison.OrdinalIgnoreCase)
				|| string.Equals(checkNum.Trim(),numberEraStored,StringComparison.OrdinalIgnoreCase);
		}

		///<summary>True when an earlier ERA of the claim has the same check or EFT number and payer: the same payment received twice.</summary>
		public bool IsSamePaymentInOtherEra(Hx835_Claim hx835_Claim,List<Etrans835Attach> listEtrans835Attaches) {
			X835 x835=hx835_Claim.Era;
			List<long> listEtransNums=listEtrans835Attaches.Select(x => x.EtransNum).Where(x => x!=x835.EtransSource.EtransNum && !_hashSetEtransNumsRead.Contains(x)).Distinct().ToList();
			if(listEtransNums.Count>0) {
				CountReads++;
				foreach(Etrans835 etrans835 in Etrans835s.GetByEtransNums(listEtransNums.ToArray())) {
					_dictEtrans835s[etrans835.EtransNum]=etrans835;
				}
				_hashSetEtransNumsRead.UnionWith(listEtransNums);
			}
			return listEtrans835Attaches.Any(x => x.ClaimNum==hx835_Claim.ClaimNum && _dictEtrans835s.TryGetValue(x.EtransNum,out Etrans835? etrans835)
				&& hx835_Claim.IsEarlierEra(x) && EraClaimProcLinks.IsSamePayment(etrans835,x835.TransRefNum,x835.PayerName));
		}
	}
}
