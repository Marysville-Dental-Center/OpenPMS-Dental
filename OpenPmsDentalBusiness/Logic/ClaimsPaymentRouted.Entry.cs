// CLAIMS-MOVE-7 follow-up (docs/specs/claims-move-program.md, G23): Edit Claim's payment entry with the claims area served. The windows work on
// the rows as before; a row the program inserts before its window (the total row, the supplemental rows, Canada's labs' total row) is made in
// memory with ClaimProcNum 0 and a key (PaymentEntryNewRow in ClaimProc.TagOD), and the window's save is one receiveClaimPayment with the rows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>G23: a row a payment window made and has not saved (ClaimProcNum 0): its key, its kind (NewRow) and, for a supplemental row, the
	///received row it follows.</summary>
	public sealed class PaymentEntryNewRow {
		public string RowKey { get; set; }="";
		public string NewRow { get; set; }="";
		public long FromClaimProcNum { get; set; }
	}

	public static partial class ClaimsPaymentRouted {
		public const string NewRowTotal="Total";
		public const string NewRowSupplemental="Supplemental";
		public const string NewRowLabsTotal="LabsTotal";

		///<summary>Marks claimProc as a row the window made (ClaimProcNum 0, its key and kind); returns it.</summary>
		public static ClaimProc TagNewRow(ClaimProc claimProc,string rowKey,string newRow,long fromClaimProcNum=0) {
			claimProc.ClaimProcNum=0;
			claimProc.TagOD=new PaymentEntryNewRow { RowKey=rowKey,NewRow=newRow,FromClaimProcNum=fromClaimProcNum };
			return claimProc;
		}

		///<summary>ClaimProcs.CreateSuppClaimProcs without its insert: a supplemental row for each received procedure row, copied as the program
		///copies it (no payment, no ERA link, amounts zero, today's dates, off a closed payment plan: funcIsPayPlanClosed), each keyed by the row it
		///follows.</summary>
		public static List<ClaimProc> MakeSuppClaimProcs(List<ClaimProc> listClaimProcs,Func<long,bool> funcIsPayPlanClosed) {
			List<ClaimProc> listClaimProcsSupp=new List<ClaimProc>();
			for(int i=0;i<listClaimProcs.Count;i++) {
				if(listClaimProcs[i].Status!=ClaimProcStatus.Received || listClaimProcs[i].ProcNum==0) {
					continue;
				}
				ClaimProc claimProc=listClaimProcs[i].Copy();
				claimProc.FeeBilled=0;
				if(claimProc.PayPlanNum>0 && funcIsPayPlanClosed(claimProc.PayPlanNum)) {
					claimProc.PayPlanNum=0;
				}
				claimProc.ClaimPaymentNum=0;
				claimProc.Etrans835AttachNum=0;
				claimProc.DedApplied=0;
				claimProc.InsPayAmt=0;
				claimProc.InsPayEst=0;
				claimProc.Remarks="";
				claimProc.Status=ClaimProcStatus.Supplemental;
				claimProc.WriteOff=0;
				claimProc.DateCP=DateTime.Today;
				claimProc.DateEntry=DateTime.Today;
				claimProc.DateInsFinalized=DateTime.MinValue;
				claimProc.IsNew=true;
				listClaimProcsSupp.Add(TagNewRow(claimProc,"supp-"+listClaimProcs[i].ClaimProcNum.ToString(CultureInfo.InvariantCulture),NewRowSupplemental,
					listClaimProcs[i].ClaimProcNum));
			}
			return listClaimProcsSupp;
		}

		///<summary>receiveClaimPayment's entry: the mode and the window's rows (MakeEntryRow, a row the window made with its kind and the row it
		///follows); each stored row's SecDateTEdit as the window read it, for InPlace as it was typed on (dictSecDateTEdit, by ClaimProcNum), and for a
		///supplemental row that of the row it follows, so that the API can say when somebody else changed one; for ByTotal the total row's
		///amounts also as the entry's, and (CLAIMS-MOVE-13, S2) its DateCP as the entry's DateCP. listClaimProcsOld (CLAIMS-MOVE-13, S1): the rows as
		///the window was opened on them, so each row's other columns the window changed are sent (FindRowOld).</summary>
		public static ClaimPaymentEntry MakePaymentEntry(string mode,IEnumerable<ClaimProc> listClaimProcs,IReadOnlyDictionary<long,DateTime>? dictSecDateTEdit=null,
			IEnumerable<ClaimProc>? listClaimProcsOld=null)
		{
			ClaimPaymentEntry claimPaymentEntry=new ClaimPaymentEntry { Mode=mode,Procedures=new List<ClaimPaymentEntryProceduresItem>() };
			foreach(ClaimProc claimProc in listClaimProcs) {
				ClaimProc? claimProcOld=FindRowOld(claimProc,listClaimProcsOld);
				ClaimPaymentEntryProceduresItem claimPaymentEntryProceduresItem=MakeEntryRow(claimProc,claimProcOld);
				DateTime dateTimeSecEdit=claimProc.ClaimProcNum>0 ? claimProcOld?.SecDateTEdit??DateTime.MinValue : DateTime.MinValue;
				if(claimProc.ClaimProcNum==0 && claimProc.TagOD is PaymentEntryNewRow paymentEntryNewRow) {
					claimPaymentEntryProceduresItem.NewRow=paymentEntryNewRow.NewRow;
					if(paymentEntryNewRow.FromClaimProcNum>0) {
						claimPaymentEntryProceduresItem.FromClaimProcNum=paymentEntryNewRow.FromClaimProcNum;
						if(paymentEntryNewRow.NewRow==NewRowSupplemental) {
							dateTimeSecEdit=claimProcOld?.SecDateTEdit??DateTime.MinValue;//MakeSuppClaimProcs copied it from the row it follows
						}
					}
					if(mode==ModeByTotal && paymentEntryNewRow.NewRow==NewRowTotal) {
						claimPaymentEntry.InsPayAmt=Money(claimProc.InsPayAmt);
						claimPaymentEntry.WriteOff=Money(claimProc.WriteOff);
						claimPaymentEntry.DedApplied=Money(claimProc.DedApplied);
						if(claimProc.DateCP.Year>1880) {
							claimPaymentEntry.DateCP=DateOnly.FromDateTime(claimProc.DateCP);//S2: the date typed in the total row's window
						}
						claimPaymentEntryProceduresItem.DateCP=null;//the entry's DateCP is the total row's
					}
				}
				if(dictSecDateTEdit!=null && claimProc.ClaimProcNum>0 && dictSecDateTEdit.TryGetValue(claimProc.ClaimProcNum,out DateTime dateTimeTyped)) {
					dateTimeSecEdit=dateTimeTyped;
				}
				if(dateTimeSecEdit.Year>1880) {
					claimPaymentEntryProceduresItem.SecDateTEdit=PracticeClock.ToApiOrByThisComputer(dateTimeSecEdit);
				}
				claimPaymentEntry.Procedures.Add(claimPaymentEntryProceduresItem);
			}
			return claimPaymentEntry;
		}

		///<summary>CLAIMS-MOVE-13 (S3): By Total whose total row was deleted in its Claim Procedure window before it was saved: ByTotal with zero
		///amounts and no total row, which receives the procedure rows with no payment and makes no total row, as the program leaves them.</summary>
		public static ClaimPaymentEntry MakeByTotalWithoutTotalRow() {
			return new ClaimPaymentEntry { Mode=ModeByTotal,Procedures=new List<ClaimPaymentEntryProceduresItem>(),InsPayAmt=0,WriteOff=0,DedApplied=0 };
		}

		///<summary>By Total from a window that reads the database, and so has no ETag of what it shows: throws when there is a total row on the claim that it does not show. Called when the ETag was read,
		///so that one which comes later is refused by the API.</summary>
		public static void CheckTotalRows(IEnumerable<ClaimProc> listShown,IEnumerable<ClaimProc> listNow) {
			HashSet<long> hashSetShown=new HashSet<long>(listShown.Select(x => x.ClaimProcNum));
			if(listNow.Any(x => x.ProcNum==0 && !hashSetShown.Contains(x.ClaimProcNum))) {
				throw Api.Ledger.MoneySaves.MakeClaimChanged();
			}
		}

		///<summary>A payment window's save through receiveClaimPayment (with the claim's ETag): the rows, the claim's totals and status, the security
		///log, ClaimPayEntry.SaveSideEffects, the supplemental transfers removed and the next insurance's claims (a Print answer's claims printed by
		///the program), all the API's. False with errorText "" when a question was cancelled, with the API's words when refused: nothing written.
		///actionVersionRead: ApiClaims.ReceiveClaimPayment. funcAskAgain: MoneySaves.TryAgain, for a save that may be unfinished, whose text it has shown: errorText is "" then. saved: the window's, the
		///same for each of its payments (ApiClaims.SaveMoney). eTagRead: ApiClaims.ReceiveClaimPayment.</summary>
		public static bool ReceiveClaimPayment(long claimNum,ClaimPaymentEntry claimPaymentEntry,Func<ApiQuestion,string?> funcAsk,out string errorText,Action? actionVersionRead=null,
			Func<string,bool>? funcAskAgain=null,object? saved=null,string eTagRead="")
		{
			errorText="";
			object savedUsed=saved??new object();
			try {
				Api.Claim? claim=ClaimsNextInsurance.SendAsking(funcAskUsed => Api.Ledger.MoneySaves.TryAgain(
					() => ApiClaims.ReceiveClaimPayment(claimNum,claimPaymentEntry,funcAskUsed,actionVersionRead,savedUsed,eTagRead),funcAskAgain),funcAsk);
				return claim!=null;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: receiveClaimPayment ("+claimPaymentEntry.Mode+") for claim "+claimNum.ToString(CultureInfo.InvariantCulture)
					+" refused: "+ex.ToLogLine());
				errorText=funcAskAgain!=null && Api.Ledger.MoneySaves.IsMaybeUnfinished(ex) ? "" : ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}
	}
}
