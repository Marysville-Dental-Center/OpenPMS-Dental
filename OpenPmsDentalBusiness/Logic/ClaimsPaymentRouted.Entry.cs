// CLAIMS-MOVE-7 follow-up (docs/specs/claims-move-program.md, G23): Edit Claim's payment entry with the claims area served. The windows work on
// the rows as before; a row the program inserts before its window (the total row, the supplemental rows, Canada's labs' total row) is made in
// memory with ClaimProcNum 0 and a key (PaymentEntryNewRow in ClaimProc.TagOD), and the window's save is one receiveClaimPayment with the rows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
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

		///<summary>Whether the claim is not as the window read it last, for what this entry writes: throws MoneySaves.MakeClaimChanged. By Total and Supplemental make new rows, which may be there already, so every row counts.
		///By Procedure writes the rows of the entry alone, and the API refuses one that is received. Pay in Place has compared the rows that were typed on; a correction of a received one can be what somebody else has
		///entered as a new payment meanwhile.</summary>
		public static void CheckRows(ClaimPaymentEntry claimPaymentEntry,ClaimRowsKnown claimRowsKnown,List<ClaimProc> listClaimProcsNow) {
			List<long> listClaimProcNums=(claimPaymentEntry.Procedures??new List<ClaimPaymentEntryProceduresItem>()).Select(x => x.ClaimProcNum).Where(x => x>0).ToList();
			bool isChanged;
			switch(claimPaymentEntry.Mode) {
				case ModeInPlace:
					isChanged=claimRowsKnown.HasNewPayment(listClaimProcsNow) && listClaimProcsNow.Any(x => x.Status!=ClaimProcStatus.NotReceived && listClaimProcNums.Contains(x.ClaimProcNum));
					break;
				case ModeByProcedure:
					isChanged=claimRowsKnown.IsChanged(listClaimProcsNow,listClaimProcNums);
					break;
				default:
					isChanged=claimRowsKnown.IsChanged(listClaimProcsNow);
					break;
			}
			if(isChanged) {
				throw Api.Ledger.MoneySaves.MakeClaimChanged();
			}
		}

		///<summary>Whether the claim has what this entry wrote at an earlier try. The API's answer names no row, so each of the entry's is looked for: a stored one is received, with its amount; a new one has a number
		///that the claim had not before the first try (listNumsBefore; null: not known, then any row of its kind can be it), and its amount. Throws MoneySaves.MakeChangedSince when one is there
		///with another amount, and MakeDeletedSince when only some are there.</summary>
		public static bool IsEntryThere(Api.ApiOperation apiOperation,ClaimPaymentEntry claimPaymentEntry,List<ClaimProc> listClaimProcsNow,IReadOnlyCollection<long>? listNumsBefore) {
			bool IsAmount(decimal? amount,double stored) => amount==null || Math.Abs(amount.Value-(decimal)stored)<0.005m;
			bool IsReceived(ClaimProc claimProc) => claimProc.Status.In(ClaimProcStatus.Received,ClaimProcStatus.Supplemental,ClaimProcStatus.CapClaim,ClaimProcStatus.Preauth);
			bool IsPaid(ClaimPaymentEntryProceduresItem item,ClaimProc claimProc) => IsReceived(claimProc)
				&& (claimProc.Status==ClaimProcStatus.Preauth ? IsAmount(item.InsPayEst,claimProc.InsPayEst) : IsAmount(item.InsPayAmt,claimProc.InsPayAmt));
			bool IsKind(ClaimPaymentEntryProceduresItem item,ClaimProc claimProc) {
				if(string.IsNullOrEmpty(item.NewRow)) {
					return true;//an ERA's new row does not say it
				}
				long procNum=item.NewRow==NewRowSupplemental ? listClaimProcsNow.Find(x => x.ClaimProcNum==item.FromClaimProcNum)?.ProcNum??-1 : 0;
				return claimProc.ProcNum==procNum && claimProc.ClaimProcNum!=item.FromClaimProcNum;
			}
			List<ClaimProc> listLeft=listClaimProcsNow.FindAll(x => listNumsBefore==null || !listNumsBefore.Contains(x.ClaimProcNum));
			List<ClaimPaymentEntryProceduresItem> listItemsMissing=new List<ClaimPaymentEntryProceduresItem>();
			int countThere=0;
			foreach(ClaimPaymentEntryProceduresItem item in claimPaymentEntry.Procedures??new List<ClaimPaymentEntryProceduresItem>()) {
				ClaimProc? claimProc;
				if(item.ClaimProcNum>0) {
					claimProc=listClaimProcsNow.Find(x => x.ClaimProcNum==item.ClaimProcNum && IsPaid(item,x));
				}
				else {
					claimProc=listLeft.Find(x => IsKind(item,x) && IsPaid(item,x));
					if(claimProc!=null) {
						listLeft.Remove(claimProc);//two of the same amount are two rows
					}
				}
				if(claimProc==null) {
					listItemsMissing.Add(item);
				}
				else {
					countThere++;
				}
			}
			if(listItemsMissing.Count==0) {
				return true;
			}
			List<ClaimProc> listChanged=listItemsMissing.Select(item => item.ClaimProcNum>0 ? listClaimProcsNow.Find(x => x.ClaimProcNum==item.ClaimProcNum && IsReceived(x))
				: listNumsBefore==null ? null : listLeft.Find(x => IsKind(item,x) && IsReceived(x))).Where(x => x!=null).Select(x => x!).Distinct().ToList();
			if(listChanged.Count>0) {
				throw Api.Ledger.MoneySaves.MakeChangedSince(apiOperation,string.Join("; ",listChanged.Select(x => (x.Status==ClaimProcStatus.Preauth ? GetEstimateText(x.InsPayEst)
					: Lans.g("TableClaimProc","Ins Pay")+" "+x.InsPayAmt.ToStringNetFx("n",CultureInfo.CurrentCulture))+", "+x.DateCP.ToString("d",CultureInfo.CurrentCulture))));
			}
			if(countThere>0) {
				throw Api.Ledger.MoneySaves.MakeDeletedSince(apiOperation,isPartThere:true);
			}
			return false;
		}

		///<summary>Whether it makes a new row, so that staff can say that it is another payment. By Total split over the procedures writes theirs, and the API refuses those that are received.</summary>
		public static bool IsNewPayment(ClaimPaymentEntry claimPaymentEntry) {
			return claimPaymentEntry.Procedures?.Any(x => !string.IsNullOrEmpty(x.NewRow))==true;
		}

		///<summary>A preauthorization's row has no payment: what staff type, and what the carrier answers, is its estimate (FormClaimPayPreAuth).</summary>
		private static string GetEstimateText(double insPayEst) {
			return Lans.g("FormClaimPayPreAuth","Estimate")+" "+insPayEst.ToStringNetFx("n",CultureInfo.CurrentCulture);
		}

		///<summary>What staff typed in, for a message when its window is closed already. funcDescribe: a stored row in staff's words (code and tooth), "" for none.</summary>
		public static string GetEntryText(ClaimPaymentEntry claimPaymentEntry,Func<long,string>? funcDescribe=null) {
			List<ClaimPaymentEntryProceduresItem> listRows=claimPaymentEntry.Procedures??new List<ClaimPaymentEntryProceduresItem>();
			string GetRowText(ClaimPaymentEntryProceduresItem item) {
				string description=funcDescribe?.Invoke(item.FromClaimProcNum??item.ClaimProcNum)??"";
				string text=description=="" ? "" : description+": ";
				text+=item.Status==nameof(ClaimProcStatus.Preauth) ? GetEstimateText((double)(item.InsPayEst??0)) : Lans.g("TableClaimProc","Ins Pay")+" "+(item.InsPayAmt??0).ToString("n",CultureInfo.CurrentCulture)+", "+Lans.g("TableClaimProc","Deduct")+" "
					+(item.DedApplied??0).ToString("n",CultureInfo.CurrentCulture)+", "+Lans.g("TableClaimProc","Write-off")+" "+(item.WriteOff??0).ToString("n",CultureInfo.CurrentCulture);
				DateOnly? dateCP=item.DateCP??claimPaymentEntry.DateCP;
				if(dateCP!=null) {
					text+=", "+dateCP.Value.ToString("d",CultureInfo.CurrentCulture);
				}
				return text+(string.IsNullOrWhiteSpace(item.Remarks) ? "" : ", "+Lans.g("TableClaimProc","Remarks")+": "+item.Remarks);
			}
			if(listRows.Count==0) {//By Total whose total row was deleted in its window
				return Lans.g("FormClaimEdit","You entered no payment: the procedures were to be received without one.");
			}
			return Lans.g("FormClaimEdit","You entered:")+(listRows.Count==1 ? " "+GetRowText(listRows[0]) : string.Concat(listRows.Select(x => "\r\n- "+GetRowText(x))));
		}

		///<summary>After staff have seen the claim as it is now and said that this is another payment: the rows that the entry follows go with their times of now.</summary>
		public static void TakeTimes(ClaimPaymentEntry claimPaymentEntry,ClaimRowsKnown claimRowsKnown) {
			foreach(ClaimPaymentEntryProceduresItem item in claimPaymentEntry.Procedures??new List<ClaimPaymentEntryProceduresItem>()) {
				DateTime? dateTime=claimRowsKnown.GetTime(item.FromClaimProcNum??0);
				if(item.SecDateTEdit!=null && dateTime?.Year>1880) {
					item.SecDateTEdit=PracticeClock.ToApiOrByThisComputer(dateTime.Value);
				}
			}
		}

		///<summary>The payments that are stored on the claim, for staff who are asked whether theirs is one of them.</summary>
		public static string GetStoredText(IEnumerable<ClaimProc> listClaimProcs) {
			const int COUNT_SHOWN=10;
			List<ClaimProc> listPayments=listClaimProcs.Where(x => x.Status.In(ClaimProcStatus.Received,ClaimProcStatus.Supplemental,ClaimProcStatus.CapClaim) && (x.InsPayAmt!=0 || x.WriteOff!=0 || x.ProcNum==0)).ToList();
			if(listPayments.Count==0) {
				return Lans.g("FormClaimEdit","No payment is stored on this claim now.");
			}
			string text=Lans.g("FormClaimEdit","Stored on this claim now:");
			foreach(ClaimProc claimProc in listPayments.Take(COUNT_SHOWN)) {
				text+="\r\n- "+claimProc.DateCP.ToString("d",CultureInfo.CurrentCulture)+", "+(claimProc.ProcNum==0 ? Lans.g("FormClaimEdit","Total Payment") : claimProc.Status==ClaimProcStatus.Supplemental
					? Lans.g("FormClaimEdit","Supplemental") : Lans.g("FormClaimEdit","By Procedure"))+": "+Lans.g("TableClaimProc","Ins Pay")+" "+claimProc.InsPayAmt.ToStringNetFx("n",CultureInfo.CurrentCulture)+", "
					+Lans.g("TableClaimProc","Write-off")+" "+claimProc.WriteOff.ToStringNetFx("n",CultureInfo.CurrentCulture);
			}
			return text+(listPayments.Count>COUNT_SHOWN ? "\r\n- ..." : "");
		}

		///<summary>A payment window's save through receiveClaimPayment (with the claim's ETag): the rows, the claim's totals and status, the security
		///log, ClaimPayEntry.SaveSideEffects, the supplemental transfers removed and the next insurance's claims (a Print answer's claims printed by
		///the program), all the API's. False with errorText "" when a question was cancelled, with the API's words when refused: nothing written.
		///actionVersionRead: ApiClaims.ReceiveClaimPayment. funcAskAgain: MoneySaves.TryAgain, for a save that may be unfinished, whose text it has shown: errorText is "" then. saved: the window's, the
		///same for each of its payments (ApiClaims.SaveMoney). funcReadVersion: ApiClaims.ReceiveClaimPayment.
		///actionClaimChanged: gets the text when nothing was saved since the claim is not as the window read it, for a window that asks what to do with the entry; errorText is "" then.
		///funcNumsBefore: the numbers of the claim's rows that actionVersionRead has read (IsEntryThere).</summary>
		public static bool ReceiveClaimPayment(long claimNum,ClaimPaymentEntry claimPaymentEntry,Func<ApiQuestion,string?> funcAsk,out string errorText,Action? actionVersionRead=null,
			Func<string,bool>? funcAskAgain=null,object? saved=null,Func<string>? funcReadVersion=null,Action<string>? actionClaimChanged=null,
			Func<IReadOnlyCollection<long>?>? funcNumsBefore=null)
		{
			errorText="";
			object savedUsed=saved??new object();
			try {
				Api.Claim? claim=ClaimsNextInsurance.SendAsking(funcAskUsed => Api.Ledger.MoneySaves.TryAgain(
					() => ApiClaims.ReceiveClaimPayment(claimNum,claimPaymentEntry,funcAskUsed,actionVersionRead,savedUsed,funcReadVersion,
						x => IsEntryThere(ApiOperations.ReceiveClaimPayment,claimPaymentEntry,ClaimsEditRouted.ReadRows(claimNum),x),funcNumsBefore),funcAskAgain),funcAsk);
				return claim!=null;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: receiveClaimPayment ("+claimPaymentEntry.Mode+") for claim "+claimNum.ToString(CultureInfo.InvariantCulture)
					+" refused: "+ex.ToLogLine());
				if(ex.Code==Api.Ledger.MoneySaves.CodeClaimChanged && actionClaimChanged!=null) {
					actionClaimChanged(ex.Message);
					return false;
				}
				errorText=funcAskAgain!=null && Api.Ledger.MoneySaves.IsMaybeUnfinished(ex) ? "" : ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}
	}
}
