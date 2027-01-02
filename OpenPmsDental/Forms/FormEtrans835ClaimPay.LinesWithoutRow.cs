// The ERA payment window says which lines of the ERA are in the row of no procedure, and how much of the ERA's payment that is (docs/port-notes/B-ERA.md, "Lines of the ERA without a row").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormEtrans835ClaimPay {
		///<summary>Set before the window opens: from Etranss.TryImportEraClaimData, or with the rows of the API's preview.</summary>
		public List<EraLineWithoutRow> ListEraLinesWithoutRow=new List<EraLineWithoutRow>();
		///<summary>What can't be read in the ERA, set with it.</summary>
		public EraRowsNotRead EraRowsNotRead=new EraRowsNotRead();
		private System.Windows.Forms.Label? _labelLinesWithoutRow;

		private bool IsWithoutRow(Hx835_Proc hx835_Proc) {
			return ListEraLinesWithoutRow.Any(x => x.Hx835_Proc==hx835_Proc);
		}

		///<summary>A strip above the payment rows, as wide as they are. They move down and are shortened by its height. Nothing changes when every line has its row and can be read.</summary>
		private void ShowLinesWithoutRow() {
			_labelLinesWithoutRow=NoticeStrip.Show(LayoutManager,gridPayments,"labelLinesWithoutRow",GetTextLinesWithoutRow());
		}

		///<summary>The difference follows what is typed.</summary>
		private void UpdateLinesWithoutRow() {
			if(_labelLinesWithoutRow!=null) {
				_labelLinesWithoutRow.Text=GetTextLinesWithoutRow();
			}
		}

		#region Totals of the rows
		private string GetTotalDedApplied(IEnumerable<GridRow> listGridRows) {
			return EraRowsNotRead.GetTotalText(listGridRows.Select(x => ((ClaimProc)x.Tag,nameof(ClaimProc.DedApplied),x.Cells[_idxDeduct].Text)),textEobDedApplied.Text);
		}

		private string GetTotalAllowed(IEnumerable<GridRow> listGridRows) {
			return EraRowsNotRead.GetTotalText(listGridRows.Select(x => ((ClaimProc)x.Tag,nameof(ClaimProc.AllowedOverride),x.Cells[_idxAllowed].Text)),textEobInsPayAllowed.Text);
		}

		private string GetTotalInsPay(IEnumerable<GridRow> listGridRows) {
			return EraRowsNotRead.GetTotalText(listGridRows.Select(x => ((ClaimProc)x.Tag,EraRowsNotRead.GetNameInsPay((ClaimProc)x.Tag),x.Cells[_idxInsPayEst].Text)),textEobInsPayAmt.Text);
		}
		#endregion Totals of the rows

		///<summary>The same payment as the one that stands on the claim: the rows are only what is missing of it. "" for any other.</summary>
		private string GetTextSamePayment() {
			if(EraClaimPayRouted?.IsSamePayment!=true) {
				return "";
			}
			if(EraClaimPayRouted.ListClaimProcs.Count==0) {
				return Lan.g(this,"The same payment, and nothing of it is missing. Save says that what stands on the claim is this ERA's payment.");
			}
			string text=Lan.g(this,"The same payment: below is only what is missing of it.");
			if(EraClaimPayRouted.ListTypedBefore.Count>0) {
				text+=" "+Lan.g(this,"On the claim already:")+" "+string.Join(", ",EraClaimPayRouted.ListTypedBefore.Select(x => x.code+" "+x.insPayAmt.ToString("F")))+".";
			}
			return text;
		}

		private string GetTextLinesWithoutRow() {
			return string.Join("\r\n",new[] { GetTextSamePayment(),GetTextOfLines() }.Where(x => x!=""));
		}

		private string GetTextOfLines() {
			decimal paidProcedures=0;
			decimal paidTotal=0;
			foreach(GridRow gridRow in gridPayments.ListGridRows) {
				ClaimProc claimProc=(ClaimProc)gridRow.Tag;
				decimal paid=(decimal)PIn.Double(gridRow.Cells[_idxInsPayEst].Text);
				//What an earlier payment had in the row already is not this one's.
				ClaimProc? claimProcDb=claimProc.ClaimProcNum==0 ? null : _listClaimProcsDb.Find(x => x.ClaimProcNum==claimProc.ClaimProcNum && x.Status!=ClaimProcStatus.NotReceived);
				if(claimProcDb!=null) {
					paid-=(decimal)claimProcDb.InsPayAmt;
				}
				if(claimProc.ProcNum==0) {
					paidTotal+=paid;
				}
				else {
					paidProcedures+=paid;
				}
			}
			decimal? paidEra=_listHx835_ClaimsAll.Any(x => x.InsPaidNotRead!="") ? (decimal?)null : _listHx835_ClaimsAll.Sum(x => x.InsPaid);
			string text=EraLinesWithoutRow.GetText(EraRowsNotRead.GetTexts(),ListEraLinesWithoutRow,paidEra,paidProcedures,paidTotal);
			if(text!="" && new[] { textDedApplied.Text,textInsPayAllowed.Text,textInsPayAmt.Text,textWriteOff.Text }.Contains("")) {
				text+="\r\n"+Lan.g(this,"A total stays empty until the amount that can't be read is entered in its column.");
			}
			return text;
		}
	}
}
