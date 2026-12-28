// The ERA payment window says which lines of the ERA are in the row of no procedure, and how much of the ERA's payment that is (docs/port-notes/B-ERA.md, "Lines of the ERA without a row").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormEtrans835ClaimPay {
		///<summary>Set before the window opens: from Etranss.TryImportEraClaimData, or with the rows of the API's preview.</summary>
		public List<EraLineWithoutRow> ListEraLinesWithoutRow=new List<EraLineWithoutRow>();
		private System.Windows.Forms.Label? _labelLinesWithoutRow;

		private bool IsWithoutRow(Hx835_Proc hx835_Proc) {
			return ListEraLinesWithoutRow.Any(x => x.Hx835_Proc==hx835_Proc);
		}

		///<summary>A strip above the payment rows, as wide as they are. They move down and are shortened by its height. Nothing changes when every line has its row and can be read.</summary>
		private void ShowLinesWithoutRow() {
			string text=GetTextLinesWithoutRow();
			if(text=="") {
				return;
			}
			int gap=LayoutManager.Scale(4);
			//The Save button's font: the window's own does not grow with the zoom.
			_labelLinesWithoutRow=new System.Windows.Forms.Label { Name="labelLinesWithoutRow",ForeColor=UiTheme.Text,BackColor=UiTheme.WarningSubtle,Font=butSave.Font,TextAlign=ContentAlignment.MiddleLeft,
				Padding=new Padding(gap,0,gap,0),Text=text,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right };
			int height=TextRenderer.MeasureText(text,_labelLinesWithoutRow.Font).Height+2*gap;
			Rectangle rectangle=gridPayments.Bounds;
			LayoutManager.Move(gridPayments,new Rectangle(rectangle.X,rectangle.Y+height+gap,rectangle.Width,rectangle.Height-height-gap));
			_labelLinesWithoutRow.Bounds=new Rectangle(rectangle.X,rectangle.Y,rectangle.Width,height);
			LayoutManager.Add(_labelLinesWithoutRow,gridPayments.Parent);
			_labelLinesWithoutRow.BringToFront();
		}

		///<summary>The difference follows what is typed.</summary>
		private void UpdateLinesWithoutRow() {
			if(_labelLinesWithoutRow!=null) {
				_labelLinesWithoutRow.Text=GetTextLinesWithoutRow();
			}
		}

		private string GetTextLinesWithoutRow() {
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
			List<string> listTexts=new List<string>(EraClaimPayRouted?.ListTextsNotRead??new List<string>());//What can't be read comes first: its cells are blank.
			listTexts.Add(EraLinesWithoutRow.GetText(ListEraLinesWithoutRow,_listHx835_ClaimsAll.Sum(x => x.InsPaid),paidProcedures,paidTotal));
			return string.Join("\r\n",listTexts.Where(x => x!=""));
		}
	}
}
