using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormElectIDs : FormODBase {
		///<summary></summary>
		public bool IsSelectMode;
		///<summary></summary>
		public ElectID ElectIDSelected;
		private List<ElectID> _listElectIDs;
		private List<ElectID> _listElectIDsToShow;
		///<summary>PAYERS-ONE (docs/specs/consistency-fixes.md, section 5): opened from Clearinghouse Payers (its Clearinghouse Payers button then
		///goes back to it).</summary>
		public bool IsOpenedFromClearinghousePayers;

		///<summary></summary>
		public FormElectIDs() {
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormElectIDs_Load(object sender, System.EventArgs e) {
			comboCommBridge.IncludeAll=true;
			comboCommBridge.Items.AddEnums<EclaimsCommBridge>();
			Clearinghouse clearinghouseDefaultDental=Clearinghouses.GetDefaultDental();
			Clearinghouse clearinghouseDefaultMedical=Clearinghouses.GetClearinghouse(PrefC.GetLong(PrefName.ClearinghouseDefaultMed));
			if(clearinghouseDefaultDental is null && clearinghouseDefaultMedical is null) {
				comboCommBridge.IsAllSelected=true;
			}
			else {
				EclaimsCommBridge commBridge;
				if(clearinghouseDefaultDental!=null) {
					commBridge=clearinghouseDefaultDental.CommBridge;
				}
				else {
					commBridge=clearinghouseDefaultMedical.CommBridge;
				}
				comboCommBridge.SetSelectedEnum(commBridge);
			}
			FillElectIDs(0);
			SetOtherClearinghousesLine(OpenPmsApiPayerList.IsApiDentalClearinghouse());
			if(IsSelectMode){
				butAdd.Visible=false;
			}
			else{
				butOK.Visible=false;
			}
			Plugins.HookAddCode(this,"FormElectIDs.Load_end");
		}

		///<summary>PAYERS-ONE: while the OpenPMS API is the dental clearinghouse, the line saying this list is for other clearinghouses and the
		///Clearinghouse Payers button; otherwise neither, and the grid takes their place, as Open Dental has it.</summary>
		private void SetOtherClearinghousesLine(bool isApiDentalClearinghouse) {
			labelOtherClearinghouses.Text=Lan.g(this,OpenPmsApiPayerList.MessageOtherClearinghouses);
			if(isApiDentalClearinghouse) {
				return;
			}
			labelOtherClearinghouses.Visible=false;
			butClearinghousePayers.Visible=false;
			LayoutManager.Move(gridElectIDs,new Rectangle(gridElectIDs.Left,labelOtherClearinghouses.Top,gridElectIDs.Width,
				gridElectIDs.Bottom-labelOtherClearinghouses.Top));
		}

		///<summary>PAYERS-ONE: Clearinghouse Payers, the one payer list (back to it when this window was opened from it).</summary>
		private void butClearinghousePayers_Click(object sender,EventArgs e) {
			if(IsOpenedFromClearinghousePayers) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			using FormClearinghousePayers formClearinghousePayers=new FormClearinghousePayers();
			formClearinghousePayers.IsSelectMode=IsSelectMode;
			formClearinghousePayers.ShowDialog();
			if(!IsSelectMode || formClearinghousePayers.DialogResult!=DialogResult.OK) {
				return;
			}
			ElectIDSelected=new ElectID { PayorID=formClearinghousePayers.PayerIdSelected,CarrierName="" };
			DialogResult=DialogResult.OK;
		}

		private void FillElectIDs(long electIDNum) {
			ElectIDs.RefreshCache();
			_listElectIDs=ElectIDs.GetDeepCopy();
			_listElectIDsToShow=_listElectIDs;
			//FALLBACK until listElectIDs.CommBridge: the API doesn't say which clearinghouse's list a payer is from. All are shown then, without the column.
			bool isCommBridgeKnown=!_listElectIDs.Exists(x => OpenPmsDentalBusiness.Api.Rows.ApiLeftOut.IsNotKnown(x,nameof(ElectID.CommBridge)));
			labelCommBridge.Visible=isCommBridgeKnown;
			comboCommBridge.Visible=isCommBridgeKnown;
			if(isCommBridgeKnown && !comboCommBridge.IsAllSelected) {
				_listElectIDsToShow=_listElectIDs.FindAll(x => x.CommBridge==comboCommBridge.GetSelected<EclaimsCommBridge>());
			}
			gridElectIDs.BeginUpdate();
			gridElectIDs.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableApptProcs","Carrier"),320);
			gridElectIDs.Columns.Add(col);
			col=new GridColumn(Lan.g("TableApptProcs","Payer ID"),60);
			gridElectIDs.Columns.Add(col);
			col=new GridColumn(Lan.g("TableApptProcs","Is Medicaid"),71,HorizontalAlignment.Center);
			gridElectIDs.Columns.Add(col);
			if(isCommBridgeKnown) {
				col=new GridColumn(Lan.g("TableApptProcs","CommBridge"),100,HorizontalAlignment.Center);
				gridElectIDs.Columns.Add(col);
			}
			col=new GridColumn(Lan.g("TableApptProcs","Comments"),349);
			gridElectIDs.Columns.Add(col);
			gridElectIDs.ListGridRows.Clear();
			GridRow row;
			int selectedIndex=-1;
			for(int i=0;i<_listElectIDsToShow.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listElectIDsToShow[i].CarrierName);
				row.Cells.Add(_listElectIDsToShow[i].PayorID);
				row.Cells.Add(_listElectIDsToShow[i].IsMedicaid?"X":"");
				if(isCommBridgeKnown) {
					row.Cells.Add(_listElectIDsToShow[i].CommBridge.ToString());
				}
				row.Cells.Add(_listElectIDsToShow[i].Comments);
				gridElectIDs.ListGridRows.Add(row);
				if(_listElectIDsToShow[i].ElectIDNum==electIDNum) {
					selectedIndex=i;
				}
			}
			gridElectIDs.EndUpdate();
			gridElectIDs.SetSelected(selectedIndex,true);
		}

		private void gridElectIDs_CellClick(object sender,ODGridClickEventArgs e) {
			gridElectIDs.SetSelected(e.Row,true);
		}

		private void gridElectIDs_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(IsSelectMode) {
				ElectIDSelected=_listElectIDsToShow[e.Row];
				DialogResult=DialogResult.OK;
			}
			else {
				using FormElectIDEdit formElectIDEdit=new FormElectIDEdit();
				formElectIDEdit.ElectIDCur=_listElectIDsToShow[e.Row];
				if(formElectIDEdit.ShowDialog()==DialogResult.OK) {
					FillElectIDs(formElectIDEdit.ElectIDCur.ElectIDNum);
				}
			}
		}
		private void comboCommBridge_SelectionChangeCommitted(object sender,EventArgs e) {
			FillElectIDs(0);
		}

		private void butAdd_Click(object sender,EventArgs e) {
			using FormElectIDEdit formElectIDEdit=new FormElectIDEdit();
			formElectIDEdit.ElectIDCur=new ElectID();
			formElectIDEdit.ElectIDCur.IsNew=true;
			if(formElectIDEdit.ShowDialog()==DialogResult.OK) {
				FillElectIDs(formElectIDEdit.ElectIDCur.ElectIDNum);
			}
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(IsSelectMode) {
				if(gridElectIDs.SelectedIndices.Length<1) {
					MessageBox.Show(Lan.g(this,"Please select an item first."));
					return;
				}
				ElectIDSelected=_listElectIDsToShow[gridElectIDs.SelectedIndices[0]];
			}
			DialogResult=DialogResult.OK;
		}

	}
}