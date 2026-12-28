// The ERA payment window (docs/port-notes/B-ERA.md, "Lines of the ERA without a row"): which lines of the ERA are in the row of no procedure, and why. A line with the number of a procedure that
// is received already, or that is on a claim that was split off, was put on another procedure with the same code and fee.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public enum EnumEraLineWithoutRow {
		///<summary>The line has the number of a procedure that is received already.</summary>
		Received,
		///<summary>The line's procedure is on a claim that was split off.</summary>
		OnSplitOffClaim,
		///<summary>The line has no number of ours, and its code and fee fit a procedure of the claim and one on a claim that was split off.</summary>
		Unclear,
		///<summary>No procedure of the claim fits the line.</summary>
		NoProcedure,
		///<summary>A reason of a newer OpenPMS API.</summary>
		Unknown,
	}

	///<summary>A line of the ERA that is in the row of no procedure in the payment window. The money of a NoProcedure is in the Total Payment row, that of the others in none.</summary>
	public sealed class EraLineWithoutRow {
		///<summary>Null when it was not read from the ERA here.</summary>
		public Hx835_Proc? Hx835_Proc { get; set; }
		public string ProcCode { get; set; }="";
		public decimal Fee { get; set; }
		public bool IsFeeNotRead { get; set; }
		public decimal InsPaid { get; set; }
		///<summary>As it stands in the ERA when it cannot be read, else empty.</summary>
		public string InsPaidNotRead { get; set; }="";
		public EnumEraLineWithoutRow Why { get; set; }

		public EraLineWithoutRow() {
		}

		public EraLineWithoutRow(Hx835_Proc hx835_Proc,EnumEraLineWithoutRow why) {
			Hx835_Proc=hx835_Proc;
			ProcCode=hx835_Proc.ProcCodeAdjudicated;
			Fee=hx835_Proc.ProcFee;
			IsFeeNotRead=!EraShown.IsKnown(hx835_Proc,EnumEraAmount.Fee);
			InsPaid=hx835_Proc.InsPaid;
			InsPaidNotRead=hx835_Proc.InsPaidNotRead;
			Why=why;
		}

		///<summary>From the OpenPMS API's answer. hx835_Claim: the claim in the program's reading of the same message, which has the line too.</summary>
		public static List<EraLineWithoutRow> FromApi(IEnumerable<Api.EraLineWithoutRow> listLinesApi,Hx835_Claim hx835_Claim) {
			List<Hx835_Claim> listLoops=hx835_Claim.GetLoopsEnteredTogether();
			List<EraLineWithoutRow> listLines=new List<EraLineWithoutRow>();
			foreach(Api.EraLineWithoutRow lineApi in listLinesApi) {
				EnumEraLineWithoutRow why=Enum.TryParse(lineApi.Reason,out EnumEraLineWithoutRow reason) ? reason : EnumEraLineWithoutRow.Unknown;
				Hx835_Proc? hx835_Proc=listLoops.Where(x => x.ClpSegmentIndex==lineApi.ClpSegmentIndex).SelectMany(x => x.ListProcs).FirstOrDefault(x => x.SvcSegmentIndex==lineApi.SegmentIndex);
				listLines.Add(hx835_Proc!=null ? new EraLineWithoutRow(hx835_Proc,why) : new EraLineWithoutRow { ProcCode=lineApi.CodeBilled,Fee=lineApi.FeeIfKnown??0,IsFeeNotRead=lineApi.FeeIfKnown==null,
					InsPaid=lineApi.PaidIfKnown??0,InsPaidNotRead=lineApi.PaidIfKnown==null ? "?" : "",Why=why });
			}
			return listLines;
		}

		public string GetText() {
			string why=Why switch {
				EnumEraLineWithoutRow.Received => Lans.g("FormEtrans835ClaimPay","its procedure is received already"),
				EnumEraLineWithoutRow.OnSplitOffClaim => Lans.g("FormEtrans835ClaimPay","its procedure is on a claim that was split off"),
				EnumEraLineWithoutRow.Unclear => Lans.g("FormEtrans835ClaimPay","it fits a procedure of this claim and one on a claim that was split off"),
				EnumEraLineWithoutRow.NoProcedure => Lans.g("FormEtrans835ClaimPay","no procedure of this claim fits it"),
				_ => "",
			};
			string paid=InsPaidNotRead=="" ? InsPaid.ToString("F") : "\""+InsPaidNotRead+"\"";
			return Lans.g("FormEtrans835ClaimPay","Not in a procedure's row:")+" "+ProcCode+", "+(IsFeeNotRead ? "" : Lans.g("FormEtrans835ClaimPay","fee")+" "+Fee.ToString("F")+", ")
				+Lans.g("FormEtrans835ClaimPay","paid")+" "+paid+"."
				+(why=="" ? "" : " "+Lans.g("FormEtrans835ClaimPay","Reason:")+" "+why+".");
		}
	}

	///<summary>The procedures on the claims that were split off from an ERA claim's.</summary>
	public sealed class EraRowsSplitOff {
		public List<Hx835_ShortClaimProc> ListNamed=new List<Hx835_ShortClaimProc>();
		///<summary>Of the claims that this ERA does not pay in a CLP loop of their own: only these count for a line without a number.</summary>
		public List<Hx835_ShortClaimProc> ListAlike=new List<Hx835_ShortClaimProc>();
	}

	public static class EraLinesWithoutRow {
		///<summary>The window names this many lines; the others are marked in its list of the ERA's procedures.</summary>
		public const int MAX_NAMED=3;

		///<summary>The lines that are not to be put on a procedure of the claim, though its code and fee may fit. listLoops: the CLP loops that are entered together. listClaimProcsClaim: the claim's rows as
		///stored. funcGetRowsSplitOff: asked once, and only for a line without the number of a row of the claim. A further payment (isSupplementalPay) is entered in a new row of the received procedure.
		///</summary>
		public static List<EraLineWithoutRow> Find(Hx835_Claim hx835_Claim,List<Hx835_Claim> listLoops,List<Hx835_ShortClaimProc> listClaimProcsClaim,bool isSupplementalPay,Func<EraRowsSplitOff> funcGetRowsSplitOff) {
			List<EraLineWithoutRow> listLines=new List<EraLineWithoutRow>();
			if(hx835_Claim.IsPreauth) {
				return listLines;
			}
			EraRowsSplitOff? eraRowsSplitOff=null;
			List<Hx835_Proc> listProcs=listLoops.SelectMany(x => x.ListProcs).ToList();
			HashSet<long> hashSetProcNumsNamed=GetProcNumsNamed(listLoops);
			foreach(Hx835_Proc hx835_Proc in listProcs) {
				List<Hx835_ShortClaimProc> listRows=listClaimProcsClaim.FindAll(x => x.ProcNum!=0 && x.ProcNum==hx835_Proc.ProcNum);
				if(listRows.Count>0) {
					if(!isSupplementalPay && listRows.All(x => x.Status==ClaimProcStatus.Received || x.Status==ClaimProcStatus.Supplemental)) {
						listLines.Add(new EraLineWithoutRow(hx835_Proc,EnumEraLineWithoutRow.Received));
					}
					continue;
				}
				eraRowsSplitOff??=funcGetRowsSplitOff();
				if(hx835_Proc.ProcNum!=0 && eraRowsSplitOff.ListNamed.Any(x => x.ProcNum==hx835_Proc.ProcNum)) {
					listLines.Add(new EraLineWithoutRow(hx835_Proc,EnumEraLineWithoutRow.OnSplitOffClaim));
					continue;
				}
				decimal fee=hx835_Claim.IsReversal ? -hx835_Proc.ProcFee : hx835_Proc.ProcFee;
				//A procedure that another line names by its number is not this line's.
				if(!eraRowsSplitOff.ListAlike.Any(x => x.CodeSent==hx835_Proc.ProcCodeBilled && (decimal)x.FeeBilled==fee && !hashSetProcNumsNamed.Contains(x.ProcNum))) {
					continue;
				}
				bool fitsClaim=listClaimProcsClaim.Any(x => x.ProcNum!=0 && x.CodeSent==hx835_Proc.ProcCodeBilled && (decimal)x.FeeBilled==fee && !hashSetProcNumsNamed.Contains(x.ProcNum));
				listLines.Add(new EraLineWithoutRow(hx835_Proc,fitsClaim ? EnumEraLineWithoutRow.Unclear : EnumEraLineWithoutRow.OnSplitOffClaim));
			}
			return listLines;
		}

		///<summary>The procedure numbers that the lines of the CLP loops have. As the ERA has them: automatic processing takes the lines of the procedures that it splits off out of its copy of the claim.</summary>
		internal static HashSet<long> GetProcNumsNamed(List<Hx835_Claim> listLoops) {
			IEnumerable<Hx835_Claim> listLoopsEra=listLoops.Where(x => x.Era?.ListClaimsPaid!=null).SelectMany(x => x.Era.ListClaimsPaid.Where(y => y.ClpSegmentIndex==x.ClpSegmentIndex));
			return new HashSet<long>(listLoops.Concat(listLoopsEra).SelectMany(x => x.ListProcs).Select(x => x.ProcNum).Where(x => x!=0));
		}

		///<summary>The procedures on the claims that were split off from the ERA claim's, in the payment window of this ERA or of another. Reads the database.</summary>
		public static EraRowsSplitOff GetRowsSplitOff(Hx835_Claim hx835_Claim) {
			long etransNum=hx835_Claim.Era.EtransSource.EtransNum;
			long[] arrayClaimNums=hx835_Claim.GetLoopsEnteredTogether().Select(x => x.ClaimNum).Where(x => x!=0).Distinct().ToArray();
			List<Etrans835Attach> listEtrans835Attaches=Etrans835Attaches.GetForEtransNumOrClaimNums(false,etransNum,arrayClaimNums);
			List<long> listClaimNums=listEtrans835Attaches.Where(x => x.EtransNum==etransNum && x.ClaimNum!=0).Select(x => x.ClaimNum).Distinct().ToList();
			List<Hx835_ShortClaimProc> listClaimProcsAll=Hx835_ShortClaimProc.RefreshForClaims(listClaimNums);
			EraPaymentLookups eraPaymentLookups=new EraPaymentLookups();//Not the ERA's own: the window of the ERA may have been open while a claim was split off elsewhere.
			List<Hx835_ShortClaimProc> GetRows(bool isWithPaidInOwnLoop) => EraUnlinkedPayments.GetRowsSplitOff(hx835_Claim,listClaimProcsAll,listEtrans835Attaches,isWithPaidInOwnLoop,eraPaymentLookups)
				.FindAll(x => x.ProcNum!=0);
			return new EraRowsSplitOff { ListNamed=GetRows(true),ListAlike=GetRows(false) };
		}

		///<summary>What the window says above its rows, a line each; "" when every line of the ERA has its row. paidEra: what the ERA paid on the claim. paidProcedures, paidTotal: the payments in the rows
		///of the procedures and in the Total Payment row, as they are now. paidEra: null when it cannot be read. textNotRead: what of the claim cannot be read (EraNotRead.GetTextClaims).</summary>
		public static string GetText(string textNotRead,List<EraLineWithoutRow> listLines,decimal? paidEra,decimal paidProcedures,decimal paidTotal) {
			if(listLines.Count==0 && textNotRead=="") {
				return "";
			}
			List<string> listTexts=listLines.Take(MAX_NAMED).Select(x => x.GetText()).ToList();
			if(textNotRead!="") {
				listTexts.Insert(0,textNotRead);
			}
			if(listLines.Count>MAX_NAMED) {
				listTexts.Add(string.Format(Lans.g("FormEtrans835ClaimPay","And {0} more, marked in the list of the ERA's procedures above."),listLines.Count-MAX_NAMED));
			}
			decimal entered=Math.Round(paidProcedures+paidTotal,2,MidpointRounding.AwayFromZero);
			decimal missing=paidEra==null ? 0 : Math.Round(paidEra.Value,2,MidpointRounding.AwayFromZero)-entered;
			string text=paidEra==null ? string.Format(Lans.g("FormEtrans835ClaimPay","Entered below from this ERA: {0}"),entered.ToString("F"))
				: string.Format(Lans.g("FormEtrans835ClaimPay","The ERA paid {0} on the claim. Entered below from this ERA: {1}"),paidEra.Value.ToString("F"),entered.ToString("F"));
			if(Math.Round(paidTotal,2,MidpointRounding.AwayFromZero)!=0) {
				text+=", "+string.Format(Lans.g("FormEtrans835ClaimPay","of it {0} in the Total Payment row"),paidTotal.ToString("F"));
			}
			text+=".";
			if(missing>0) {
				text+=" "+string.Format(Lans.g("FormEtrans835ClaimPay","{0} of this ERA is not entered yet: check where it belongs."),missing.ToString("F"));
			}
			if(missing<0) {
				text+=" "+string.Format(Lans.g("FormEtrans835ClaimPay","The rows have {0} more than the ERA paid."),(-missing).ToString("F"));
			}
			listTexts.Add(text);
			return string.Join("\r\n",listTexts);
		}
	}
}
