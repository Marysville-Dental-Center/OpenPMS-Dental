using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FormInsFilingCodes:FormODBase {
		private bool changed;
		public bool IsSelectionMode;
		///<summary>Only used if IsSelectionMode.  On OK, contains selected InsFilingCodeNum.  Can be 0.  Can also be set ahead of time externally.</summary>
		public long SelectedInsFilingCodeNum;
		private List<InsFilingCode> _listInsFilingCodes;

		///<summary></summary>
		public FormInsFilingCodes()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormInsFilingCodes_Load(object sender,EventArgs e) {
			if(!IsSelectionMode) {
				butOK.Visible=false;
				butNone.Visible=false;
			}
			FillGrid();
			if(SelectedInsFilingCodeNum==0){
				return;
			}
			for(int i=0;i<_listInsFilingCodes.Count;i++){
				if(_listInsFilingCodes[i].InsFilingCodeNum==SelectedInsFilingCodeNum) {
					gridMain.SetSelected(i,true);
					break;
				}
			}
		}

		private void FillGrid(){
			InsFilingCodes.RefreshCache();
			_listInsFilingCodes=InsFilingCodes.GetDeepCopy();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableInsFilingCodes","Description"),250);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsFilingCodes","Group"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableInsFilingCodes","EclaimCode"),100);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listInsFilingCodes.Count;i++){
				row=new GridRow();
				row.Cells.Add(_listInsFilingCodes[i].Descript);
				string group="";
				if(_listInsFilingCodes[i].GroupType > 0) {
					group=Defs.GetDef(DefCat.InsuranceFilingCodeGroup,_listInsFilingCodes[i].GroupType)?.ItemName??"";
				}
				row.Cells.Add(group);
				row.Cells.Add(_listInsFilingCodes[i].EclaimCode);
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		///<summary>A new code goes after every other, whatever holes a deleted one left.</summary>
		private InsFilingCode MakeNew() {
			return new InsFilingCode { ItemOrder=ListOrder.GetNext(_listInsFilingCodes.ConvertAll(x => x.ItemOrder)) };
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			using FormInsFilingCodeEdit formInsFilingCodeEdit=new FormInsFilingCodeEdit();
			formInsFilingCodeEdit.InsFilingCodeCur=MakeNew();
			formInsFilingCodeEdit.InsFilingCodeCur.IsNew=true;
			formInsFilingCodeEdit.ShowDialog();
			FillGrid();
			changed=true;
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(IsSelectionMode){
				SelectedInsFilingCodeNum=_listInsFilingCodes[e.Row].InsFilingCodeNum;
				DialogResult=DialogResult.OK;
				return;
			}
			using FormInsFilingCodeEdit formInsFilingCodeEdit=new FormInsFilingCodeEdit();
			formInsFilingCodeEdit.InsFilingCodeCur=_listInsFilingCodes[e.Row];
			formInsFilingCodeEdit.ShowDialog();
			FillGrid();
			changed=true;
		}

		private void butNone_Click(object sender,EventArgs e) {
			//not even visible unless is selection mode
			SelectedInsFilingCodeNum=0;
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender,EventArgs e) {
			//not even visible unless is selection mode
			if(gridMain.GetSelectedIndex()==-1){
				SelectedInsFilingCodeNum=0;
				DialogResult=DialogResult.OK;
				return;
			}
			SelectedInsFilingCodeNum=_listInsFilingCodes[gridMain.GetSelectedIndex()].InsFilingCodeNum;
			DialogResult=DialogResult.OK;
		}

		private void butUp_Click(object sender,EventArgs e) {
			int idx=gridMain.GetSelectedIndex();
			if(idx==-1) {
				MsgBox.Show(this,"Please select an insurance filing code first.");
				return;
			}
			if(idx==0) {
				return;
			}
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
				MoveRouted(idx,idx-1);
				return;
			}
			InsFilingCodes.Move(_listInsFilingCodes,idx,isUp:true);
			changed=true;
			FillGrid();
			gridMain.SetSelected(idx-1,true);
		}

		private void butDown_Click(object sender,EventArgs e) {
			int idx=gridMain.GetSelectedIndex();
			if(idx==-1) {
				MsgBox.Show(this,"Please select an insurance filing code first.");
				return;
			}
			if(idx==_listInsFilingCodes.Count-1) {
				return;
			}
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
				MoveRouted(idx,idx+1);
				return;
			}
			InsFilingCodes.Move(_listInsFilingCodes,idx,isUp:false);
			changed=true;
			FillGrid();
			gridMain.SetSelected(idx+1,true);
		}

		///<summary>MA-ROUTE-INS: two codes trade their places, in one request.</summary>
		private void MoveRouted(int index,int indexOther) {
			List<InsFilingCode> listInsFilingCodes=OpenPmsDentalBusiness.Api.SetupLists.SetupListsApi.Moved(_listInsFilingCodes,Math.Max(index,indexOther),isUp:true);
			if(!InsuranceL.TrySave(() => InsuranceListCalls.SetFilingCodeOrder(listInsFilingCodes))) {
				return;
			}
			changed=true;
			FillGrid();
			gridMain.SetSelected(indexOther,true);
		}

		private void FormInsFilingCodes_FormClosing(object sender,FormClosingEventArgs e) {
			if(changed) {
				InsuranceL.SetInvalid(InvalidType.InsFilingCodes);
			}
		}
		
	}
}