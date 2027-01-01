using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using System.Globalization;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormAutoCodeEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
    public bool IsNew;
		///<summary>Set this before opening the form.</summary>
		public AutoCode AutoCodeCur;
		private List<AutoCodeItem> _listAutoCodeItems;
		///<summary>The auto code with its items: saved row by row while the window is open, or, through the OpenPMS API, whole by Save.</summary>
		private AutoCodeEdit _autoCodeEdit;

		///<summary></summary>
		public FormAutoCodeEdit(){
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<AutoCode>(textDescript,nameof(AutoCode.Description));
			Lan.F(this);
		}

		private void FormAutoCodeEdit_Load(object sender, System.EventArgs e) {      
      if(IsNew){
        this.Text=Lan.g(this,"Add Auto Code");
      }
      else{
        this.Text=Lan.g(this,"Edit Auto Code");
        textDescript.Text=AutoCodeCur.Description;
        checkHidden.Checked=AutoCodeCur.IsHidden;
				checkLessIntrusive.Checked=AutoCodeCur.LessIntrusive;
      }
			if(!TaskSideWindows.TryRead(this,() => _autoCodeEdit=new AutoCodeEdit(AutoCodeCur))) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			FillGrid();
		}

		private void FillGrid() {
			_listAutoCodeItems=_autoCodeEdit.GetItems();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g("Table AutoCodes","Code"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("Table AutoCodes","Description"),200);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("Table AutoCodes","Conditions"),400);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listAutoCodeItems.Count;i++) {
				row=new GridRow();
				row.Cells.Add(ProcedureCodes.GetProcCode(_listAutoCodeItems[i].CodeNum).ProcCode);
				row.Cells.Add(ProcedureCodes.GetProcCode(_listAutoCodeItems[i].CodeNum).Descript);
				row.Cells.Add(string.Join(", ",_listAutoCodeItems[i].ListConditions.ConvertAll(x => x.Cond.ToString())));
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			AutoCodeItem autoCodeItem=_listAutoCodeItems[e.Row];
			using FormAutoItemEdit formAutoItemEdit=new FormAutoItemEdit();
			formAutoItemEdit.AutoCodeItemCur=autoCodeItem;
			formAutoItemEdit.AutoCodeEditCur=_autoCodeEdit;
			formAutoItemEdit.ShowDialog();
			FillGrid();
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			using FormAutoItemEdit formAutoItemEdit=new FormAutoItemEdit();
			formAutoItemEdit.IsNew=true;
			formAutoItemEdit.AutoCodeItemCur=new AutoCodeItem();
			formAutoItemEdit.AutoCodeItemCur.AutoCodeNum=AutoCodeCur.AutoCodeNum;
			formAutoItemEdit.AutoCodeEditCur=_autoCodeEdit;
			formAutoItemEdit.ShowDialog();
			FillGrid();
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			int selectedRow=gridMain.GetSelectedIndex();
			if(selectedRow==-1){
				MessageBox.Show(Lan.g(this,"Please select an item first."));
        return;
			}
			_autoCodeEdit.DeleteItem(_listAutoCodeItems[selectedRow]);
			FillGrid();
		}  

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
		  if(textDescript.Text==""){
        MessageBox.Show(Lan.g(this,"The Description cannot be blank"));
        return;
      }
			if(_listAutoCodeItems.Count==0){
				MsgBox.Show(this,"Must have at least one item in the list.");
				//This is not actually rigorous enough since items will already be deleted.
				return;
			}
			if(_autoCodeEdit.IsInMemory) {//Else the items are stored already, and checked as the window closes.
				string problem=AutoCodeEdit.GetProblem(_listAutoCodeItems);
				if(problem!="") {
					MessageBox.Show(problem);
					return;
				}
			}
			AutoCode autoCodeOld=AutoCodeCur.Copy();
      AutoCodeCur.Description=textDescript.Text;
      AutoCodeCur.IsHidden=checkHidden.Checked;
			AutoCodeCur.LessIntrusive=checkLessIntrusive.Checked;
			if(!SetupListsL.TrySave(_autoCodeEdit.Save,AutoCodeCur,autoCodeOld)) {
				return;
			}
      DialogResult=DialogResult.OK;
		}

		private void FormAutoCodeEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(_autoCodeEdit==null || _autoCodeEdit.IsInMemory) {
				return;//Saved whole and checked, or nothing changed, or its items could not be read.
			}
			if(DialogResult!=DialogResult.OK) {
				if(IsNew) {
					try {
						AutoCodes.Delete(AutoCodeCur);
					}
					catch(ApplicationException ex) {
						//should never happen
						MessageBox.Show(ex.Message);
					}
					return;
				}
				if(_listAutoCodeItems.Count==0){
					try {
						AutoCodes.Delete(AutoCodeCur);
					}
					catch{ }//fails if attached to a procedure button.
					return;
				}
			}
			string problemStored=AutoCodeEdit.GetProblem(_autoCodeEdit.GetItems());
			if(problemStored!="") {
				MessageBox.Show(problemStored);
				e.Cancel=true;
			}
		}

	}
}