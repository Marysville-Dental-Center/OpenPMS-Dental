// CLAIMS-MOVE (docs/specs/claims-move-program.md, sections 4.3, 4.5, 4.6 and 8): the insurance payment windows with the claims area served by
// the OpenPMS API. G18: the ERA claim payment window (FormEtrans835ClaimPay) opens on the rows previewEraClaim answers (nothing written before
// it, the program's questions asked first), saves through receiveEraClaim and splits through splitEraClaim; rows the preview made carry their
// RowKey (in ClaimProc.TagOD) and ClaimProcNum 0 until the API inserts them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>G18: what the ERA claim payment window holds with the area served: the ERA claim, the preview's rows as the program's claim
	///procedures (ListClaimProcs, the window's list), whether it is a supplemental payment and the insurance payment plan the preview chose.</summary>
	public sealed class EraClaimPayRouted {
		public long EtransNum { get; set; }
		public int ClpSegmentIndex { get; set; }
		public long ClaimNum { get; set; }
		public bool IsSupplemental { get; set; }
		public long InsPayPlanNum { get; set; }
		///<summary>Staff said that it is the payment that stands on the claim already: the rows have only what is missing of it, and there may be none.</summary>
		public bool IsSamePayment { get; set; }
		///<summary>With IsSamePayment: what stood on the claim before and the rows leave out, for the procedures that have a row.</summary>
		public List<(string code,decimal insPayAmt)> ListTypedBefore { get; }=new List<(string code,decimal insPayAmt)>();
		public List<ClaimProc> ListClaimProcs { get; }=new List<ClaimProc>();
		///<summary>The window's payment, for ApiClaims.SaveMoney.</summary>
		internal object Saved { get; }=new object();
		///<summary>The rows that the claim had when the window was opened (IsEntryThere). Null: not all of them were read (GetNumsBefore).</summary>
		public IReadOnlyCollection<long>? ClaimProcNumsBefore { get; set; }
		private readonly List<Api.EraLineWithoutRow> _listLinesWithoutRow=new List<Api.EraLineWithoutRow>();
		///<summary>What of this claim, or of the payment, can't be read in the ERA, with the API's sentences for staff.</summary>
		public EraRowsNotRead EraRowsNotRead { get; }=new EraRowsNotRead();
		///<summary>READS-DEPOSITS: with the claims read through the API, what the window shows beside the rows. Null: it reads it from the database.</summary>
		public EraClaimPayFacts? Facts { get; internal set; }
		private readonly Dictionary<(string code,string text),string> _dictAnswers=new Dictionary<(string code,string text),string>();

		///<summary>The lines of the ERA that are in the row of no procedure.</summary>
		public List<EraLineWithoutRow> GetLinesWithoutRow(Hx835_Claim hx835_Claim) {
			return EraLineWithoutRow.FromApi(_listLinesWithoutRow,hx835_Claim);
		}

		internal void SetLinesWithoutRow(List<Api.EraLineWithoutRow>? listLinesWithoutRow) {
			_listLinesWithoutRow.AddRange(listLinesWithoutRow??new List<Api.EraLineWithoutRow>());
		}

		///<summary>What staff answered before the window opened ("You are about to post supplemental payments to this claim"), the API asks again at the window's save and split, which
		///are requests of their own: the same question in the same words is answered as it was then, and any other is asked.</summary>
		public Func<ApiQuestion,string?> AskOnce(Func<ApiQuestion,string?> funcAsk) {
			return apiQuestion => _dictAnswers.TryGetValue((apiQuestion.Code,apiQuestion.Text),out string? answer) ? answer : funcAsk(apiQuestion);
		}

		internal void SetAnswers(Dictionary<(string code,string text),string> dictAnswers) {
			foreach(KeyValuePair<(string code,string text),string> keyValuePair in dictAnswers) {
				_dictAnswers[keyValuePair.Key]=keyValuePair.Value;
			}
		}
	}

	///<summary>READS-DEPOSITS (docs/port-notes/READS-DEPOSITS.md, section 7): what previewEraClaim answers beside the amounts of the rows.</summary>
	public sealed class EraClaimPayFacts {
		private readonly List<EraClaimPreviewRowsItem> _listRows;
		///<summary>The procedures of the rows, each once: number, code, tooth, area and fee, nothing else.</summary>
		public List<Procedure> ListProcedures { get; }
		///<summary>The user may edit the write-off of every row.</summary>
		public bool IsWriteOffEditable { get; }
		///<summary>The plan has a fee schedule for allowed amounts: the window begins in that column.</summary>
		public bool HasAllowedFeeSched { get; }
		///<summary>The window has the box for write-offs, and how it begins.</summary>
		public bool CanLeaveOutWriteOffs { get; }
		public bool IncludeWriteOffs { get; }

		internal EraClaimPayFacts(EraClaimPreview eraClaimPreview) {
			_listRows=eraClaimPreview.Rows;
			ListProcedures=_listRows.Where(x => x.ProcNum>0).GroupBy(x => x.ProcNum).Select(x => x.First()).Select(x => new Procedure { ProcNum=x.ProcNum,CodeNum=x.CodeNum??0,ToothNum=x.ToothNum??"",
				Surf=x.Surf??"",ToothRange=x.ToothRange??"",ProcFee=(double)(x.ProcFeeIfKnown??0),ProcDate=x.Date?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue }).ToList();
			IsWriteOffEditable=_listRows.All(x => x.MayEditWriteOff==true);
			HasAllowedFeeSched=eraClaimPreview.HasAllowedFeeSched==true;
			CanLeaveOutWriteOffs=eraClaimPreview.CanLeaveOutWriteOffs==true;
			IncludeWriteOffs=eraClaimPreview.IncludeWriteOffs!=false;
		}

		///<summary>The stored rows with what is paid in them already.</summary>
		public List<ClaimProc> GetStored() {
			return _listRows.Where(x => x.ClaimProcNum>0 && x.Stored!=null).Select(x => new ClaimProc { ClaimProcNum=x.ClaimProcNum,ProcNum=x.ProcNum,InsPayAmt=(double)x.Stored!.InsPayAmt,
				Status=ClaimProcStatus.Received }).ToList();
		}

		///<summary>The rows have what the payment window shows. Before one is opened in its own window, each gets its other columns, as if the claim had been read from the start: from its stored row, or
		///as the program makes a new one. What was typed stays. listClaimProcs: the window's rows, and those it compares with.</summary>
		public void Complete(Claim claim,List<ClaimProc> listClaimProcsStored,long insPayPlanNum,IEnumerable<ClaimProc> listClaimProcs) {
			foreach(ClaimProc claimProc in listClaimProcs) {
				EraClaimPreviewRowsItem? row=_listRows.Find(x => claimProc.ClaimProcNum>0 ? x.ClaimProcNum==claimProc.ClaimProcNum : x.ClaimProcNum==0 && x.RowKey==ClaimsPaymentRouted.GetRowKey(claimProc));
				if(row==null) {
					continue;
				}
				ClaimProc claimProcWhole=ClaimsPaymentRouted.MakeClaimProc(row,claim,listClaimProcsStored,insPayPlanNum);
				claimProcWhole.Status=claimProc.Status;
				claimProcWhole.DedApplied=claimProc.DedApplied;
				claimProcWhole.AllowedOverride=claimProc.AllowedOverride;
				claimProcWhole.InsPayAmt=claimProc.InsPayAmt;
				claimProcWhole.InsPayEst=claimProc.InsPayEst;
				claimProcWhole.WriteOff=claimProc.WriteOff;
				claimProcWhole.ClaimPaymentTracking=claimProc.ClaimPaymentTracking;
				claimProcWhole.Remarks=claimProc.Remarks;
				claimProcWhole.IsNew=claimProc.IsNew;
				claimProcWhole.TagOD=claimProc.TagOD;
				foreach(System.Reflection.FieldInfo fieldInfo in typeof(ClaimProc).GetFields(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance).Where(x => !x.IsInitOnly)) {
					fieldInfo.SetValue(claimProc,fieldInfo.GetValue(claimProcWhole));
				}
			}
		}
	}

	public static partial class ClaimsPaymentRouted {
		///<summary>The program's money as the API's (a value no decimal holds is sent as 0, which the API refuses as the program would not store it).
		///</summary>
		public static decimal Money(double value) {
			if(double.IsNaN(value) || double.IsInfinity(value) || Math.Abs(value)>7.9e27) {
				return 0;
			}
			return (decimal)value;
		}

		///<summary>The key of a row a preview or a window made (ClaimProcNum 0), kept in its TagOD so the window's copies keep it; "" for a stored row.
		///</summary>
		public static string GetRowKey(ClaimProc claimProc) {
			if(claimProc.ClaimProcNum!=0) {
				return "";
			}
			if(claimProc.TagOD is PaymentEntryNewRow paymentEntryNewRow) {//G23: a payment window's new row
				return paymentEntryNewRow.RowKey;
			}
			return claimProc.TagOD is string rowKey ? rowKey : "";
		}

		///<summary>The row's status by the API's name; the statuses a payment entry row takes (Received, Supplemental, Preauth, CapClaim), else null
		///(as the mode makes it).</summary>
		public static string? GetEntryStatus(ClaimProcStatus claimProcStatus) {
			switch(claimProcStatus) {
				case ClaimProcStatus.Received:
				case ClaimProcStatus.Supplemental:
				case ClaimProcStatus.Preauth:
				case ClaimProcStatus.CapClaim:
					return claimProcStatus.ToString();
			}
			return null;
		}

		///<summary>A payment entry row from a claim procedure as the window holds it: the amounts, the allowed amount (-1 for none, as it is stored: one left out leaves the row's),
		///the remarks, the pay tracking, the payment plan, the status, a preauthorization's estimate, and for a row the window or the preview made its
		///key (ClaimProcNum 0). CLAIMS-MOVE-13 (S1, F22): with claimProcOld (the row as the window was opened on it), also each of the row's other
		///columns the window changed (InsPayEst after the Deductible button, the Claim Procedure window's provider, dates, billed fields and estimate
		///overrides), each left out when unchanged, as the specification takes them.</summary>
		public static ClaimPaymentEntryProceduresItem MakeEntryRow(ClaimProc claimProc,ClaimProc? claimProcOld=null) {
			ClaimPaymentEntryProceduresItem claimPaymentEntryProceduresItem=new ClaimPaymentEntryProceduresItem {
				ClaimProcNum=claimProc.ClaimProcNum,
				InsPayAmt=Money(claimProc.InsPayAmt),
				WriteOff=Money(claimProc.WriteOff),
				DedApplied=Money(claimProc.DedApplied),
				AllowedOverride=Money(claimProc.AllowedOverride),
				Remarks=claimProc.Remarks??"",
				ClaimPaymentTracking=claimProc.ClaimPaymentTracking,
				PayPlanNum=claimProc.PayPlanNum,
				Status=GetEntryStatus(claimProc.Status),
			};
			if(claimProc.Status==ClaimProcStatus.Preauth) {
				claimPaymentEntryProceduresItem.InsPayEst=Money(claimProc.InsPayEst);
			}
			if(claimProcOld!=null) {
				SetChangedColumns(claimPaymentEntryProceduresItem,claimProc,claimProcOld);
			}
			string rowKey=GetRowKey(claimProc);
			if(rowKey!="") {
				claimPaymentEntryProceduresItem.RowKey=rowKey;
			}
			return claimPaymentEntryProceduresItem;
		}

		///<summary>Whether the Claim Procedure window, opened from a payment window, lost a date: a payment's row keeps its procedure date and its payment date, by which the reports find it.</summary>
		public static bool IsDateCleared(DateTime dateBefore,string text) {
			return dateBefore.Year>1880 && string.IsNullOrWhiteSpace(text);
		}

		///<summary>CLAIMS-MOVE-13 (S1): the row's columns besides the amounts that the window changed, compared with claimProcOld; the program's
		///ClaimProcs.Update writes the whole row, so each changed one is what the program would have written.</summary>
		private static void SetChangedColumns(ClaimPaymentEntryProceduresItem claimPaymentEntryProceduresItem,ClaimProc claimProc,ClaimProc claimProcOld) {
			if(claimProc.InsPayEst!=claimProcOld.InsPayEst) {
				claimPaymentEntryProceduresItem.InsPayEst=Money(claimProc.InsPayEst);
			}
			if(claimProc.ProvNum!=claimProcOld.ProvNum) {
				claimPaymentEntryProceduresItem.ProvNum=claimProc.ProvNum;
			}
			if(claimProc.ProcDate.Date!=claimProcOld.ProcDate.Date && claimProc.ProcDate.Year>1880) {
				claimPaymentEntryProceduresItem.ProcDate=DateOnly.FromDateTime(claimProc.ProcDate);
			}
			if(claimProc.DateCP.Date!=claimProcOld.DateCP.Date && claimProc.DateCP.Year>1880) {
				claimPaymentEntryProceduresItem.DateCP=DateOnly.FromDateTime(claimProc.DateCP);
			}
			if(!string.Equals(claimProc.CodeSent??"",claimProcOld.CodeSent??"",StringComparison.Ordinal)) {
				claimPaymentEntryProceduresItem.CodeSent=claimProc.CodeSent??"";
			}
			if(claimProc.FeeBilled!=claimProcOld.FeeBilled) {
				claimPaymentEntryProceduresItem.FeeBilled=Money(claimProc.FeeBilled);
			}
			if(claimProc.DedEstOverride!=claimProcOld.DedEstOverride) {
				claimPaymentEntryProceduresItem.DedEstOverride=Money(claimProc.DedEstOverride);
			}
			if(claimProc.InsEstTotalOverride!=claimProcOld.InsEstTotalOverride) {
				claimPaymentEntryProceduresItem.InsEstTotalOverride=Money(claimProc.InsEstTotalOverride);
			}
			if(claimProc.PaidOtherInsOverride!=claimProcOld.PaidOtherInsOverride) {
				claimPaymentEntryProceduresItem.PaidOtherInsOverride=Money(claimProc.PaidOtherInsOverride);
			}
			if(claimProc.WriteOffEstOverride!=claimProcOld.WriteOffEstOverride) {
				claimPaymentEntryProceduresItem.WriteOffEstOverride=Money(claimProc.WriteOffEstOverride);
			}
		}

		///<summary>CLAIMS-MOVE-13 (S1): the row as the window was opened on it, from listClaimProcsOld: a stored row by its ClaimProcNum, a row the
		///window or the preview made by its key; null when there is none.</summary>
		public static ClaimProc? FindRowOld(ClaimProc claimProc,IEnumerable<ClaimProc>? listClaimProcsOld) {
			if(listClaimProcsOld==null) {
				return null;
			}
			if(claimProc.ClaimProcNum!=0) {
				return listClaimProcsOld.FirstOrDefault(x => x.ClaimProcNum==claimProc.ClaimProcNum);
			}
			string rowKey=GetRowKey(claimProc);
			return rowKey=="" ? null : listClaimProcsOld.FirstOrDefault(x => x.ClaimProcNum==0 && GetRowKey(x)==rowKey);
		}

		#region The ERA claim payment window (G18)
		///<summary>The program's EtransL.ImportEraClaimData before the window, through previewEraClaim: its questions asked through funcAsk (a No
		///makes nothing, as the program's), then the window's rows as claim procedures: a stored row is the claim's own (listClaimProcsForClaim) with
		///the ERA's values; a row the preview made (a supplemental row, the total row) is made as the program makes it before its insert, with
		///ClaimProcNum 0 and its key. Null with errorText "" when a question was answered No or cancelled, with the API's words when it refused.
		///</summary>
		public static EraClaimPayRouted? PreviewEraClaim(long etransNum,int clpSegmentIndex,Claim claim,List<ClaimProc> listClaimProcsForClaim,
			Func<ApiQuestion,string?> funcAsk,out string errorText)
		{
			errorText="";
			EraClaimPreview? eraClaimPreview;
			Dictionary<(string code,string text),string> dictAnswers=new Dictionary<(string code,string text),string>();
			try {
				eraClaimPreview=ApiClaims.PreviewEraClaim(etransNum,clpSegmentIndex,claim.ClaimNum,apiQuestion => {
					string? answer=funcAsk(apiQuestion);
					if(answer!=null) {
						dictAnswers[(apiQuestion.Code,apiQuestion.Text)]=answer;
					}
					return answer;
				});
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==ClaimsEraRouted.CodeCancelled) {
				return null;//No to a question: the program returns before the window, nothing made.
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: previewEraClaim for etrans "+etransNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return null;
			}
			if(eraClaimPreview==null) {
				return null;
			}
			EraClaimPayRouted eraClaimPayRouted=new EraClaimPayRouted {
				EtransNum=etransNum,
				ClpSegmentIndex=clpSegmentIndex,
				ClaimNum=claim.ClaimNum,
				IsSupplemental=eraClaimPreview.IsSupplemental,
				InsPayPlanNum=eraClaimPreview.InsPayPlanNum??0,
				IsSamePayment=eraClaimPreview.EnteredAs==Api.ClaimsArea.TypedPayments.SamePayment,
			};
			eraClaimPayRouted.ListTypedBefore.AddRange(eraClaimPreview.Rows.Where(x => x.TypedBefore!=null).Select(x => (x.CodeSent??"",x.TypedBefore!.InsPayAmt)));
			eraClaimPayRouted.SetAnswers(dictAnswers);
			eraClaimPayRouted.SetLinesWithoutRow(eraClaimPreview.WithoutRow);
			eraClaimPayRouted.Facts=Api.ClaimsArea.InsurancePaymentReads.IsOn() ? new EraClaimPayFacts(eraClaimPreview) : null;
			eraClaimPayRouted.ClaimProcNumsBefore=eraClaimPayRouted.Facts==null ? listClaimProcsForClaim.Select(x => x.ClaimProcNum).ToList() : null;
			foreach(EraClaimPreviewRowsItem eraClaimPreviewRowsItem in eraClaimPreview.Rows) {
				ClaimProc claimProc=eraClaimPayRouted.Facts!=null ? MakeClaimProcShown(eraClaimPreviewRowsItem,claim) : MakeClaimProc(eraClaimPreviewRowsItem,claim,listClaimProcsForClaim,eraClaimPayRouted.InsPayPlanNum);
				eraClaimPayRouted.ListClaimProcs.Add(claimProc);
				eraClaimPayRouted.EraRowsNotRead.SetAmounts(claimProc,eraClaimPreviewRowsItem.UnknownAmounts);
			}
			eraClaimPayRouted.EraRowsNotRead.SetTexts((eraClaimPreview.Unreadable??new List<EraUnreadable>()).Where(x => x.Leaves!="Nothing").Select(x => x.Words));
			return eraClaimPayRouted;
		}

		///<summary>EtransL.ImportEraClaimData's switch: false when the claims area is not served (the program's own code runs, nothing is sent);
		///true with PreviewEraClaim's result otherwise. Throws ApiException only when the API owns the area and does not answer.</summary>
		public static bool PreviewEraClaimIfServed(long etransNum,int clpSegmentIndex,Claim claim,List<ClaimProc> listClaimProcsForClaim,
			Func<ApiQuestion,string?> funcAsk,out EraClaimPayRouted? eraClaimPayRouted,out string errorText)
		{
			eraClaimPayRouted=null;
			errorText="";
			if(!ApiClaims.IsClaimsAreaServed()) {
				return false;
			}
			eraClaimPayRouted=PreviewEraClaim(etransNum,clpSegmentIndex,claim,listClaimProcsForClaim,funcAsk,out errorText);
			return true;
		}

		///<summary>One preview row as the program's claim procedure in the window's list. An amount that the ERA has in a form nobody can read (UnknownAmounts) is none: the allowed amount is
		///blank, and the others, which have no blank, stay what a row without them has.</summary>
		public static ClaimProc MakeClaimProc(EraClaimPreviewRowsItem eraClaimPreviewRowsItem,Claim claim,List<ClaimProc> listClaimProcsForClaim,
			long insPayPlanNum)
		{
			ClaimProc claimProc;
			ClaimProc? claimProcStored=eraClaimPreviewRowsItem.ClaimProcNum>0
				? listClaimProcsForClaim.FirstOrDefault(x => x.ClaimProcNum==eraClaimPreviewRowsItem.ClaimProcNum) : null;
			if(claimProcStored!=null) {
				claimProc=claimProcStored.Copy();
			}
			else if(eraClaimPreviewRowsItem.ProcNum>0) {
				//A supplemental row: ClaimProcs.CreateSuppClaimProcs copies the received row of the procedure.
				ClaimProc? claimProcReceived=listClaimProcsForClaim.FirstOrDefault(x => x.ProcNum==eraClaimPreviewRowsItem.ProcNum
					&& x.Status==ClaimProcStatus.Received)
					?? listClaimProcsForClaim.FirstOrDefault(x => x.ProcNum==eraClaimPreviewRowsItem.ProcNum);
				claimProc=claimProcReceived!=null ? claimProcReceived.Copy() : MakeTotalRow(claim);
				claimProc.ProcNum=eraClaimPreviewRowsItem.ProcNum;
				claimProc.ClaimProcNum=0;
				claimProc.ClaimPaymentNum=0;
				claimProc.Etrans835AttachNum=0;
				claimProc.InsPayEst=0;
				claimProc.DateCP=DateTime.Today;
				claimProc.DateEntry=DateTime.Today;
				claimProc.DateInsFinalized=DateTime.MinValue;
				if(insPayPlanNum>0) {
					claimProc.PayPlanNum=insPayPlanNum;
				}
			}
			else {
				claimProc=MakeTotalRow(claim);
				claimProc.PayPlanNum=insPayPlanNum;
			}
			claimProc.ClaimProcNum=claimProcStored?.ClaimProcNum ?? 0;
			SetAmounts(claimProc,eraClaimPreviewRowsItem);
			return claimProc;
		}

		///<summary>READS-DEPOSITS: a row with what the payment window shows of it, from the preview alone (EraClaimPayFacts.Complete makes it whole).</summary>
		private static ClaimProc MakeClaimProcShown(EraClaimPreviewRowsItem eraClaimPreviewRowsItem,Claim claim) {
			DateTime date=eraClaimPreviewRowsItem.Date?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
			ClaimProc claimProc=new ClaimProc { ClaimProcNum=eraClaimPreviewRowsItem.ClaimProcNum,ProcNum=eraClaimPreviewRowsItem.ProcNum,ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,PlanNum=claim.PlanNum,
				ClinicNum=claim.ClinicNum,ProvNum=eraClaimPreviewRowsItem.ProvNum??0,ProcDate=date,DateCP=date,ClaimPaymentNum=eraClaimPreviewRowsItem.ClaimPaymentNum??0,
				ClaimPaymentTracking=eraClaimPreviewRowsItem.ClaimPaymentTracking??0,CodeSent="",Status=ClaimProcStatus.Received };
			SetAmounts(claimProc,eraClaimPreviewRowsItem);
			return claimProc;
		}

		private static void SetAmounts(ClaimProc claimProc,EraClaimPreviewRowsItem eraClaimPreviewRowsItem) {
			if(Enum.TryParse(eraClaimPreviewRowsItem.Status,ignoreCase:false,out ClaimProcStatus claimProcStatus)
				&& Enum.IsDefined(typeof(ClaimProcStatus),claimProcStatus))
			{
				claimProc.Status=claimProcStatus;
			}
			if(eraClaimPreviewRowsItem.CodeSent!=null) {
				claimProc.CodeSent=eraClaimPreviewRowsItem.CodeSent;
			}
			if(eraClaimPreviewRowsItem.FeeBilledIfKnown!=null) {
				claimProc.FeeBilled=(double)eraClaimPreviewRowsItem.FeeBilledIfKnown.Value;
			}
			claimProc.DedApplied=(double)(eraClaimPreviewRowsItem.DedAppliedIfKnown??0);
			claimProc.AllowedOverride=(double)(eraClaimPreviewRowsItem.AllowedOverrideIfKnown??-1);
			claimProc.InsPayAmt=(double)(eraClaimPreviewRowsItem.InsPayAmtIfKnown??0);
			if(eraClaimPreviewRowsItem.InsPayEstIfKnown!=null) {
				claimProc.InsPayEst=(double)eraClaimPreviewRowsItem.InsPayEstIfKnown.Value;
			}
			else if(claimProc.Status==ClaimProcStatus.Preauth) {
				claimProc.InsPayEst=claimProc.InsPayAmt;//The preview's paid amount is a preauthorization's estimate.
			}
			claimProc.WriteOff=(double)(eraClaimPreviewRowsItem.WriteOffIfKnown??0);
			//The preview has the payer's texts whole. They are made to fit as Etranss.TryImportEraClaimData does it: nobody typed them, so nobody is asked to shorten them when the payment is saved.
			claimProc.Remarks=TextFit.AtWord(eraClaimPreviewRowsItem.Remarks,ColumnWidths.Get<ClaimProc>(nameof(ClaimProc.Remarks)));
			if(eraClaimPreviewRowsItem.ClaimAdjReasonCodes!=null) {
				claimProc.ClaimAdjReasonCodes=TextFit.WholeItems(eraClaimPreviewRowsItem.ClaimAdjReasonCodes.Split(','),",",ColumnWidths.Get<ClaimProc>(nameof(ClaimProc.ClaimAdjReasonCodes)));
			}
			claimProc.IsNew=eraClaimPreviewRowsItem.IsNew ?? claimProc.ClaimProcNum==0;
			claimProc.TagOD=claimProc.ClaimProcNum==0 ? eraClaimPreviewRowsItem.RowKey : null;
		}

		///<summary>The total row as Etranss.TryImportEraClaimData makes it (amounts set by the caller).</summary>
		private static ClaimProc MakeTotalRow(Claim claim) {
			ClaimProc claimProc=new ClaimProc();
			claimProc.Status=ClaimProcStatus.Received;
			claimProc.ClaimNum=claim.ClaimNum;
			claimProc.PatNum=claim.PatNum;
			claimProc.ProvNum=claim.ProvTreat;
			claimProc.PlanNum=claim.PlanNum;
			claimProc.InsSubNum=claim.InsSubNum;
			claimProc.DateCP=DateTime.Today;
			claimProc.ProcDate=claim.DateService;
			claimProc.DateEntry=DateTime.Now;
			claimProc.ClinicNum=claim.ClinicNum;
			return claimProc;
		}

		///<summary>The window's rows as receiveEraClaim's and splitEraClaim's Payment: Supplemental for a supplemental payment, else ByProcedure.
		///CLAIMS-MOVE-13: a row's Status and PayPlanNum are left out (the operations refuse them with 400: the preview sets the status and the
		///request's InsPayPlanNum the plan); with listClaimProcsOld (the rows as the window loaded them) each row's other columns the Claim Procedure
		///window changed are sent (S1).</summary>
		public static ClaimPaymentEntry MakeEraPaymentEntry(EraClaimPayRouted eraClaimPayRouted,List<ClaimProc> listClaimProcs,
			IEnumerable<ClaimProc>? listClaimProcsOld=null)
		{
			List<ClaimPaymentEntryProceduresItem> listRows=new List<ClaimPaymentEntryProceduresItem>();
			foreach(ClaimProc claimProc in listClaimProcs) {
				ClaimPaymentEntryProceduresItem claimPaymentEntryProceduresItem=MakeEntryRow(claimProc,FindRowOld(claimProc,listClaimProcsOld));
				claimPaymentEntryProceduresItem.Status=null;
				claimPaymentEntryProceduresItem.PayPlanNum=null;
				listRows.Add(claimPaymentEntryProceduresItem);
			}
			return new ClaimPaymentEntry {
				Mode=eraClaimPayRouted.IsSupplemental ? ModeSupplemental : ModeByProcedure,
				Procedures=listRows,
			};
		}

		///<summary>The window's Save (FormEtrans835ClaimPay.butSave_Click after its checks) through receiveEraClaim: the allowed fees, the receive, the
		///audit entries, the next insurance's claims (a Print answer's claims printed by the program), the snapshot, all the API's. False with
		///errorText "" when a question was cancelled, with the API's words when it refused: nothing was written either way. funcAskAgain: ReceiveClaimPayment.</summary>
		public static bool ReceiveEraClaim(EraClaimPayRouted eraClaimPayRouted,List<ClaimProc> listClaimProcs,bool isIncludeWriteOffPercCoPay,
			Func<ApiQuestion,string?> funcAsk,out string errorText,IEnumerable<ClaimProc>? listClaimProcsOld=null,Func<string,bool>? funcAskAgain=null)
		{
			errorText="";
			ReceiveEraClaimRequest receiveEraClaimRequest=new ReceiveEraClaimRequest {
				TakesSamePayment=Api.ClaimsArea.TypedPayments.GetTakesSamePayment(),
				ClpSegmentIndex=eraClaimPayRouted.ClpSegmentIndex,
				ClaimNum=eraClaimPayRouted.ClaimNum,
				Payment=MakeEraPaymentEntry(eraClaimPayRouted,listClaimProcs,listClaimProcsOld),
				InsPayPlanNum=eraClaimPayRouted.InsPayPlanNum>0 ? eraClaimPayRouted.InsPayPlanNum : (long?)null,
				IncludeWriteOffPercCoPay=isIncludeWriteOffPercCoPay,
			};
			//Those that are paid with it: a procedure that the ERA leaves open stays as it is, and the rows of a supplemental transfer are taken away after the payment. A row that the API has shown (MakeClaimProcShown) doesn't
			//say that it is a transfer's, so none is looked for that was a supplemental payment before.
			bool IsPaidBefore(ClaimProc claimProc) => claimProc.IsTransfer || (claimProc.ClaimProcNum>0 && claimProc.Status==ClaimProcStatus.Supplemental);
			ClaimPaymentEntry claimPaymentEntryPaid=new ClaimPaymentEntry { Mode=receiveEraClaimRequest.Payment.Mode,
				Procedures=receiveEraClaimRequest.Payment.Procedures!.Where((x,i) => listClaimProcs[i].Status!=ClaimProcStatus.NotReceived && !IsPaidBefore(listClaimProcs[i])).ToList() };
			try {
				ApiEmpty? apiEmpty=ClaimsNextInsurance.SendAsking(funcAskUsed => Api.Ledger.MoneySaves.TryAgain(() =>
					ApiClaims.ReceiveEraClaim(eraClaimPayRouted.EtransNum,receiveEraClaimRequest,funcAskUsed,eraClaimPayRouted.Saved,
						x => IsEntryThere(ApiOperations.ReceiveEraClaim,claimPaymentEntryPaid,ClaimsEditRouted.ReadRows(eraClaimPayRouted.ClaimNum),x),() => GetNumsBefore(eraClaimPayRouted,receiveEraClaimRequest.Payment)) ? new ApiEmpty() : null,funcAskAgain),
					eraClaimPayRouted.AskOnce(funcAsk));
				return apiEmpty!=null;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: receiveEraClaim for etrans "+eraClaimPayRouted.EtransNum.ToString(CultureInfo.InvariantCulture)+", claim "
					+eraClaimPayRouted.ClaimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				errorText=funcAskAgain!=null && Api.Ledger.MoneySaves.IsMaybeUnfinished(ex) ? "" : ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}

		///<summary>For IsEntryThere: the rows of the claim before the first try. Only for an ERA that makes new rows (a supplemental payment, a total row), and read now when the window was opened on what the OpenPMS
		///API answered, which has not all of them. Throws when they can't be read now: without them an older payment of the same amount would be taken for this one after a lost answer.</summary>
		private static IReadOnlyCollection<long>? GetNumsBefore(EraClaimPayRouted eraClaimPayRouted,ClaimPaymentEntry claimPaymentEntry) {
			if(eraClaimPayRouted.ClaimProcNumsBefore!=null || claimPaymentEntry.Procedures!.All(x => x.ClaimProcNum>0) || !Api.ClaimsArea.InsurancePaymentReads.IsOn()) {
				return eraClaimPayRouted.ClaimProcNumsBefore;
			}
			try {
				return ClaimsEditRouted.ReadRows(eraClaimPayRouted.ClaimNum).ConvertAll(x => x.ClaimProcNum);
			}
			catch(ApiException ex) when(Api.Ledger.MoneySaves.IsNotReadNow(ex)) {
				throw Api.Ledger.MoneySaves.MakeNotReadBefore(ex);
			}
			catch(ApiException ex) {//it may not be read at all: then neither can it be looked up afterwards (CheckStillThere)
				ApiLog.Write("CLAIMS-MOVE: the rows of claim "+eraClaimPayRouted.ClaimNum.ToString(CultureInfo.InvariantCulture)+" not read before an ERA's payment: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>The window's Split Procs (Claims.InsertSplitClaim and the split claim's ERA match) through splitEraClaim, with the window's rows as
		///they are: the overpaid check's question asked through funcAsk, the program's refusals in its words. The new claim's number, or 0 with
		///errorText ("" when a question was cancelled). isClaimProcsChanged: the API set the rows of a preauthorization back to Preauth (409
		///claimprocs_changed) and split nothing; the caller sets them so in memory, as ClaimL.ClaimIsValid does.</summary>
		public static long SplitEraClaim(EraClaimPayRouted eraClaimPayRouted,List<ClaimProc> listClaimProcsWindow,List<ClaimProc> listClaimProcsSplit,
			Func<ApiQuestion,string?> funcAsk,out string errorText,out bool isClaimProcsChanged,IEnumerable<ClaimProc>? listClaimProcsOld=null)
		{
			errorText="";
			isClaimProcsChanged=false;
			SplitEraClaimRequest splitEraClaimRequest=new SplitEraClaimRequest {
				TakesSamePayment=Api.ClaimsArea.TypedPayments.GetTakesSamePayment(),
				ClpSegmentIndex=eraClaimPayRouted.ClpSegmentIndex,
				ClaimNum=eraClaimPayRouted.ClaimNum,
				Split=listClaimProcsSplit.Select(x => new SplitEraClaimRequestSplitItem { ClaimProcNum=x.ClaimProcNum,
					RowKey=GetRowKey(x)=="" ? null : GetRowKey(x) }).ToList(),
				Payment=MakeEraPaymentEntry(eraClaimPayRouted,listClaimProcsWindow,listClaimProcsOld),
			};
			ClaimSplitResult? claimSplitResult;
			try {
				claimSplitResult=ApiClaims.SplitEraClaim(eraClaimPayRouted.EtransNum,splitEraClaimRequest,eraClaimPayRouted.AskOnce(funcAsk));
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: splitEraClaim for etrans "+eraClaimPayRouted.EtransNum.ToString(CultureInfo.InvariantCulture)+", claim "
					+eraClaimPayRouted.ClaimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				isClaimProcsChanged=ex.Status==409 && ex.Code==CodeClaimProcsChanged;
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return 0;
			}
			return claimSplitResult?.NewClaim.ClaimNum ?? 0;
		}

		///<summary>After a split: the claim's fee, deductible, estimate, paid and write-off totals read back, as Claims.InsertSplitClaim leaves them
		///on the claim in memory.</summary>
		public static void ReadSplitTotals(Claim claim) {
			Claim? claimDb=ClaimsAreaRouted.ReadClaim(claim.ClaimNum);
			if(claimDb==null) {
				return;
			}
			claim.ClaimFee=claimDb.ClaimFee;
			claim.DedApplied=claimDb.DedApplied;
			claim.InsPayEst=claimDb.InsPayEst;
			claim.InsPayAmt=claimDb.InsPayAmt;
			claim.WriteOff=claimDb.WriteOff;
		}

		///<summary>409 of splitEraClaim for a preauthorization: its rows were set back to Preauth and nothing was split.</summary>
		public const string CodeClaimProcsChanged="claimprocs_changed";
		#endregion The ERA claim payment window (G18)

		#region The insurance payment plan question
		///<summary>The question of previewEraClaim and receiveClaimPayment when more than one insurance payment plan can take the payment
		///(PayPlans.GetValidInsPayPlans); its choices are the plans' numbers and 0 for none. Not asked when the total row (NewRow Total) carries a
		///valid PayPlanNum; an invalid one is refused with 422 (the specification's session, 2026-12-17).</summary>
		public const string CodeInsurancePaymentPlan="insurance_payment_plan";
		///<summary>previewEraClaim's question before an ERA's payment is entered on a claim that is received.</summary>
		public const string CodeEraSupplemental="era_supplemental";
		///<summary>Its question before that one, when this ERA was entered on the claim already.</summary>
		public const string CodeEraClaimAlreadyEntered="era_claim_already_entered";

		///<summary>The plans the question offers, by number (0, none, left out), in its order.</summary>
		public static List<long> GetPayPlanNums(ApiQuestion apiQuestion) {
			List<long> listPayPlanNums=new List<long>();
			foreach((string label,string value) choice in apiQuestion.Choices) {
				if(long.TryParse(choice.value,NumberStyles.None,CultureInfo.InvariantCulture,out long payPlanNum) && payPlanNum>0) {
					listPayPlanNums.Add(payPlanNum);
				}
			}
			return listPayPlanNums;
		}

		///<summary>The answer for the plan chosen in the program's window (FormPayPlanSelect); its Cancel keeps none (0), as the program goes on
		///without a plan. Null when the API offers neither.</summary>
		public static string? GetPayPlanAnswer(ApiQuestion apiQuestion,long payPlanNumSelected) {
			string value=payPlanNumSelected.ToString(CultureInfo.InvariantCulture);
			if(apiQuestion.Choices.Any(x => x.value==value)) {
				return value;
			}
			return apiQuestion.Choices.Any(x => x.value=="0") ? "0" : null;
		}
		#endregion The insurance payment plan question

		#region Payment entry modes
		public const string ModeByTotal="ByTotal";
		public const string ModeByProcedure="ByProcedure";
		public const string ModeSupplemental="Supplemental";
		public const string ModeInPlace="InPlace";
		#endregion Payment entry modes
	}
}
