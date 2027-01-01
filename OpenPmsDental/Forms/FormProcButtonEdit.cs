using System;
using System.Drawing;
using System.Linq;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormProcButtonEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private ProcButton _procButton;
		///<summary>Deep copy of all AutoCode items in the cache that are not hidden (short).</summary>
		private List<AutoCode> _listAutoCodesShown;
		///<summary>FB-3e: the button's procedure codes in order, each with its visit (0: none); the grid shows them.</summary>
		private List<ProcButtonCodeVisit> _listCodeVisits=new List<ProcButtonCodeVisit>();

		///<summary></summary>
		public FormProcButtonEdit(ProcButton procButton){
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ProcButton>(textDescript,nameof(ProcButton.Description));
			Lan.F(this);
			_procButton=procButton;
		}

		private ProcButtonEdit _procButtonEdit;

		private void FormChartProcedureEntryEdit_Load(object sender, System.EventArgs e) {
			AutoCodes.RefreshCache();
			ProcButtonItems.RefreshCache();
			if(IsNew){
				this.Text=Lan.g(this,"Add Procedure Button");
			}
			else{
				this.Text=Lan.g(this,"Edit Procedure Button");
			}
			textDescript.Text=_procButton.Description;
			comboCategory.Items.AddDefs(Defs.GetDefsForCategory(DefCat.ProcButtonCats,true));
			comboCategory.SetSelectedDefNum(_procButton.Category);
			if(comboCategory.GetSelectedDefNum()==0){
				comboCategory.SelectedIndex=0;//we know that there will always be at least one cat. Validated in FormProcButtons
			}
			pictureBox.Image=PIn.Bitmap(_procButton.ButtonImage);
			checkMultiVisit.Checked=_procButton.IsMultiVisit;
			long[] longArrayAuto=ProcButtonItems.GetAutoListForButton(_procButton.ProcButtonNum).ToArray();
			//FB-3e: the codes with their abbreviations and visits (docs/specs/fb3-revisions.md, section 6.1)
			_listCodeVisits=IsNew ? new List<ProcButtonCodeVisit>() : ProcButtonItemVisits.GetCodeVisitsForButton(_procButton.ProcButtonNum);
			_procButtonEdit=new ProcButtonEdit(_procButton,_listCodeVisits,longArrayAuto);
			comboVisitOfSelected.Items.Add("");
			for(int i=1;i<=ProcButtonVisits.VISIT_OF_SELECTED_MAXIMUM;i++) {
				comboVisitOfSelected.Items.Add(i.ToString());
			}
			FillGridCodes();
			listAutoCodes.Items.Clear();
			listAutoCodes.Items.AddList(AutoCodes.GetListDeep(true),x => x.Description);
			listAutoCodes.AddHidden<AutoCode>(longArrayAuto,x => x.AutoCodeNum,x => AutoCodes.GetContainsKey(x) ? AutoCodes.GetOne(x) : null,x => x.Description);
			_listAutoCodesShown=listAutoCodes.Items.GetAll<AutoCode>();
			for(int i=0;i<_listAutoCodesShown.Count;i++) {
				for(int j=0;j<longArrayAuto.Length;j++){
					if(longArrayAuto[j]==_listAutoCodesShown[i].AutoCodeNum) {
						listAutoCodes.SetSelected(i);
						break;
					}
				}
			}
			//fill images to pick from
			for(int i=0;i<imageList.Images.Count;i++){
				listView.Items.Add("",i);
			}
		}

		private void butImport_Click(object sender,EventArgs e) {
			string importFilePath;
			using OpenFileDialog openFileDialog=new OpenFileDialog();
			if(openFileDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			importFilePath=openFileDialog.FileName;
			Image imageImported;
			try{
				imageImported=PictureFile.OpenAnyImage(importFilePath);
			}
			catch{
				MsgBox.Show(this,"Error loading file.");
				return;
			}
			if(imageImported.Size!=new Size(20,20)) {
				MessageBox.Show(Lan.g(this,"Image should be 20x20. Image selected was: ")+imageImported.Size.Width+"x"+imageImported.Size.Height);
				return;
			}
			pictureBox.Image?.Dispose();
			pictureBox.Image=imageImported;
		}

		private void listView_ItemActivate(object sender,EventArgs e) {
			if(listView.SelectedIndices.Count==0){
				return;
			}
			pictureBox.Image=imageList.Images[listView.SelectedIndices[0]];
			listView.SelectedIndices.Clear();
		}

		///<summary>FB-3e: Code, Abbreviation and Visit (typed in its cell); the selection is kept by index.</summary>
		private void FillGridCodes(params int[] arraySelect) {
			gridCodes.BeginUpdate();
			gridCodes.Columns.Clear();
			gridCodes.Columns.Add(new GridColumn(Lan.g("TableProcButtonCodes","Code"),70));
			gridCodes.Columns.Add(new GridColumn(Lan.g("TableProcButtonCodes","Abbreviation"),180){ IsWidthDynamic=true });
			gridCodes.Columns.Add(new GridColumn(Lan.g("TableProcButtonCodes","Visit"),60,HorizontalAlignment.Center){ IsEditable=true });
			gridCodes.ListGridRows.Clear();
			for(int i=0;i<_listCodeVisits.Count;i++) {
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(_listCodeVisits[i].CodeNum);
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(procedureCode.ProcCode);
				gridRow.Cells.Add(procedureCode.AbbrDesc);
				gridRow.Cells.Add(_listCodeVisits[i].Visit>0 ? _listCodeVisits[i].Visit.ToString() : "");
				gridRow.Tag=_listCodeVisits[i];
				gridCodes.ListGridRows.Add(gridRow);
			}
			gridCodes.EndUpdate();
			foreach(int index in arraySelect) {
				if(index>=0 && index<gridCodes.ListGridRows.Count) {
					gridCodes.SetSelected(index,true);
				}
			}
		}

		///<summary>FB-3e: a visit typed in its cell: blank or 1 to 99; anything else is refused and the cell shows the visit it had again (no
		///message while the grid moves between cells).</summary>
		private void gridCodes_CellLeave(object sender,ODGridClickEventArgs e) {
			if(e.Row<0 || e.Row>=_listCodeVisits.Count) {
				return;
			}
			string text=gridCodes.ListGridRows[e.Row].Cells[2].Text;
			int? visit=ProcButtonVisits.ParseVisit(text);
			if(visit!=null) {
				_listCodeVisits[e.Row].Visit=visit.Value;
			}
			gridCodes.ListGridRows[e.Row].Cells[2].Text=_listCodeVisits[e.Row].Visit>0 ? _listCodeVisits[e.Row].Visit.ToString() : "";
			gridCodes.Invalidate();
		}

		///<summary>FB-3e: the visit for every selected code at once (blank, 1 to 20).</summary>
		private void comboVisitOfSelected_SelectionChangeCommitted(object sender,EventArgs e) {
			int[] arraySelected=gridCodes.SelectedIndices;
			if(arraySelected.Length==0) {
				MsgBox.Show(this,"Select the codes first.");
				return;
			}
			int visit=comboVisitOfSelected.SelectedIndex<=0 ? 0 : comboVisitOfSelected.SelectedIndex;
			foreach(int index in arraySelected) {
				_listCodeVisits[index].Visit=visit;
			}
			FillGridCodes(arraySelected);
		}

		private void butUp_Click(object sender,EventArgs e) {
			int[] arraySelected=gridCodes.SelectedIndices;
			if(arraySelected.Length!=1 || arraySelected[0]<1) { //Handles none or several selected, and top selected
				return;
			}
			int index=arraySelected[0];
			(_listCodeVisits[index-1],_listCodeVisits[index])=(_listCodeVisits[index],_listCodeVisits[index-1]);
			FillGridCodes(index-1);
		}

		private void butDown_Click(object sender,EventArgs e) {
			int[] arraySelected=gridCodes.SelectedIndices;
			if(arraySelected.Length!=1 || arraySelected[0]==_listCodeVisits.Count-1) { //Handles none or several selected, and bottom selected
				return;
			}
			int index=arraySelected[0];
			(_listCodeVisits[index+1],_listCodeVisits[index])=(_listCodeVisits[index],_listCodeVisits[index+1]);
			FillGridCodes(index+1);
		}

		private void butClear_Click(object sender,EventArgs e) {
			pictureBox.Image=null;
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.CanAllowMultipleSelections=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult==DialogResult.OK) {//CODES-SEVERAL: several at once, selected in the list for their visit
				int countBefore=_listCodeVisits.Count;
				_listCodeVisits.AddRange(formProcCodes.ListProcedureCodesSelected.Select(x => new ProcButtonCodeVisit { CodeNum=x.CodeNum }));
				FillGridCodes(Enumerable.Range(countBefore,_listCodeVisits.Count-countBefore).ToArray());
			}
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			int[] arraySelected=gridCodes.SelectedIndices;
			if(arraySelected.Length==0){
				MessageBox.Show(Lan.g(this,"Please select an item first."));
				return;
			}
			for(int i=arraySelected.Length-1;i>=0;i--) {
				_listCodeVisits.RemoveAt(arraySelected[i]);
			}
			FillGridCodes();
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescript.Text==""){
				MessageBox.Show(Lan.g(this,"You must type in a description."));
				return; 
			}
			if(_listCodeVisits.Count==0  && listAutoCodes.SelectedIndices.Count==0){
				MessageBox.Show(Lan.g(this,"You must pick at least one Auto Code or Procedure Code."));
				return;
			}
			for(int i=0;i<listAutoCodes.SelectedIndices.Count;i++){
				AutoCode autoCode=_listAutoCodesShown[listAutoCodes.SelectedIndices[i]];
				if(AutoCodeItems.GetListForCode(autoCode.AutoCodeNum).Count==0) {
					//This AutoCode was saved with no AutoCodeItems attached, which is invalid.
					MessageBox.Show(this,Lan.g(this,"The following AutoCode has no associated Procedure Codes: ")+"\r\n"+autoCode.Description+"\r\n"
						+Lan.g(this,"AutoCode must be setup correctly before it can be used with a Quick Proc Button."));
					return;
				}
			}
			//Point of no return.
			_procButton.Description=textDescript.Text;
			_procButton.Category=comboCategory.GetSelectedDefNum();//also one that was hidden since
			_procButton.ButtonImage=POut.Bitmap((Bitmap)pictureBox.Image,System.Drawing.Imaging.ImageFormat.Png);
			_procButton.IsMultiVisit=checkMultiVisit.Checked;
			List<long> listAutoCodeNums=new List<long>();
			for(int i=0;i<listAutoCodes.SelectedIndices.Count;i++){
				listAutoCodeNums.Add(_listAutoCodesShown[listAutoCodes.SelectedIndices[i]].AutoCodeNum);
			}
			if(!SetupListsL.TrySave(() => _procButtonEdit.Save(_listCodeVisits,listAutoCodeNums))) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}