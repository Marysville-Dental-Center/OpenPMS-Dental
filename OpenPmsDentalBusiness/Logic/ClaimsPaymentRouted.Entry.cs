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
		///follows); for InPlace each stored row's SecDateTEdit as it was typed on (dictSecDateTEdit, by ClaimProcNum); for ByTotal the total row's
		///amounts also as the entry's.</summary>
		public static ClaimPaymentEntry MakePaymentEntry(string mode,IEnumerable<ClaimProc> listClaimProcs,IReadOnlyDictionary<long,DateTime>? dictSecDateTEdit=null) {
			ClaimPaymentEntry claimPaymentEntry=new ClaimPaymentEntry { Mode=mode,Procedures=new List<ClaimPaymentEntryProceduresItem>() };
			foreach(ClaimProc claimProc in listClaimProcs) {
				ClaimPaymentEntryProceduresItem claimPaymentEntryProceduresItem=MakeEntryRow(claimProc);
				if(claimProc.ClaimProcNum==0 && claimProc.TagOD is PaymentEntryNewRow paymentEntryNewRow) {
					claimPaymentEntryProceduresItem.NewRow=paymentEntryNewRow.NewRow;
					if(paymentEntryNewRow.FromClaimProcNum>0) {
						claimPaymentEntryProceduresItem.FromClaimProcNum=paymentEntryNewRow.FromClaimProcNum;
					}
					if(mode==ModeByTotal && paymentEntryNewRow.NewRow==NewRowTotal) {
						claimPaymentEntry.InsPayAmt=Money(claimProc.InsPayAmt);
						claimPaymentEntry.WriteOff=Money(claimProc.WriteOff);
						claimPaymentEntry.DedApplied=Money(claimProc.DedApplied);
					}
				}
				if(dictSecDateTEdit!=null && claimProc.ClaimProcNum>0 && dictSecDateTEdit.TryGetValue(claimProc.ClaimProcNum,out DateTime dateTimeSecEdit)
					&& dateTimeSecEdit.Year>1880)
				{
					claimPaymentEntryProceduresItem.SecDateTEdit=new DateTimeOffset(DateTime.SpecifyKind(dateTimeSecEdit,DateTimeKind.Local));
				}
				claimPaymentEntry.Procedures.Add(claimPaymentEntryProceduresItem);
			}
			return claimPaymentEntry;
		}

		///<summary>A payment window's save through receiveClaimPayment (with the claim's ETag): the rows, the claim's totals and status, the security
		///log, ClaimPayEntry.SaveSideEffects, the supplemental transfers removed and the next insurance's claims (a Print answer's claims printed by
		///the program), all the API's. False with errorText "" when a question was cancelled, with the API's words when refused: nothing written.
		///</summary>
		public static bool ReceiveClaimPayment(long claimNum,ClaimPaymentEntry claimPaymentEntry,Func<ApiQuestion,string?> funcAsk,out string errorText) {
			errorText="";
			try {
				Api.Claim? claim=ClaimsNextInsurance.SendAsking(funcAskUsed => ApiClaims.ReceiveClaimPayment(claimNum,claimPaymentEntry,funcAskUsed),funcAsk);
				return claim!=null;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: receiveClaimPayment ("+claimPaymentEntry.Mode+") for claim "+claimNum.ToString(CultureInfo.InvariantCulture)
					+" refused: "+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}
	}
}
