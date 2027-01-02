// The payer's benefits beside the plan's, before Import of an eligibility answer changes anything (docs/specs/eligibility-import-compare.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmBenefitImportCompare:FrmODBase {
		///<summary>OK keeps the ticks in them; the caller applies them (BenefitImportCompare.Apply).</summary>
		private readonly List<BenefitCompareRow> _listBenefitCompareRows;
		private readonly int _countSame;
		private readonly string _patientName;
		///<summary>Tests answer the question which line gets the value: the index in BenefitImportCompare.GetChoices, -1 for Cancel.</summary>
		public Func<List<string>,int> FuncChoose { get; set; }

		///<summary>patientName: who the answer is about, for the title.</summary>
		public FrmBenefitImportCompare(List<BenefitCompareRow> listBenefitCompareRows,int countSame,string patientName) {
			_listBenefitCompareRows=listBenefitCompareRows;
			_countSame=countSame;
			_patientName=patientName;
			FuncChoose=AskForLine;
			InitializeComponent();
			Load+=FrmBenefitImportCompare_Load;
			PreviewKeyDown+=FrmBenefitImportCompare_PreviewKeyDown;
			gridMain.CellClick+=(sender,e) => Toggle(e.Row);
		}

		private void FrmBenefitImportCompare_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text+=": "+_patientName;
			labelSame.Text=_countSame==0 ? "" : Lang.g(this,"The same in the plan already:")+" "+_countSame.ToString(CultureInfo.CurrentCulture);
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lang.g("TableBenefitImportCompare","Take"),40,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableBenefitImportCompare","Benefit"),190));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableBenefitImportCompare","In the Plan"),170));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableBenefitImportCompare","From the Payer"),150));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableBenefitImportCompare","Note"),300) { IsWidthDynamic=true });
			gridMain.EndUpdate();
			FillGrid();
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.ListGridRows.Clear();
			foreach(BenefitCompareRow benefitCompareRow in _listBenefitCompareRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(benefitCompareRow.IsTaken ? "X" : "");
				gridRow.Cells.Add(BenefitImportCompare.GetTextOfThing(benefitCompareRow.Payer));
				gridRow.Cells.Add(BenefitImportCompare.GetTextInPlan(benefitCompareRow));
				gridRow.Cells.Add(BenefitImportCompare.GetTextOfValue(benefitCompareRow.Payer));
				gridRow.Cells.Add(BenefitImportCompare.GetTextOfNotes(benefitCompareRow));
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private void Toggle(int index) {
			if(index<0 || index>=_listBenefitCompareRows.Count) {
				return;
			}
			BenefitCompareRow benefitCompareRow=_listBenefitCompareRows[index];
			Benefit? chosen=null;
			if(!benefitCompareRow.IsTaken && benefitCompareRow.Has(BenefitCompareNotes.ChooseLine)) {
				List<Benefit?> listChoices=BenefitImportCompare.GetChoices(benefitCompareRow);
				int indexChosen=FuncChoose(listChoices.Select(x => x==null ? Lang.g(this,"None: add it beside them") : BenefitImportCompare.GetTextOfValue(x)).ToList());
				if(indexChosen<0) {
					return;
				}
				chosen=listChoices[indexChosen];
			}
			BenefitImportCompare.SetTaken(benefitCompareRow,!benefitCompareRow.IsTaken,chosen);
			FillGrid();
		}

		private int AskForLine(List<string> listTexts) {
			InputBox inputBox=new InputBox(Lang.g(this,"Which line of the plan gets the payer's value?"),listTexts,0);
			inputBox.ShowDialog();
			return inputBox.IsDialogCancel ? -1 : inputBox.SelectedIndex;
		}

		private void FrmBenefitImportCompare_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,EventArgs.Empty);
			}
		}

		private void butOK_Click(object? sender,EventArgs e) {
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
