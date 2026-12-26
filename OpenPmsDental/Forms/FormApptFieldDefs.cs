using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental{
	/// <summary>
	/// </summary>
	public partial class FormApptFieldDefs:FormODBase {
		///<summary>A field was moved or added: the places shown are to be saved.</summary>
		private bool _isOrderChanged;
		private List<ApptFieldDef> _listApptFieldDefs;
		///<summary></summary>
		public FormApptFieldDefs()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormApptFieldDefs_Load(object sender, System.EventArgs e) {
			LayoutMenu();
			ApptFieldDefs.RefreshCache();
			_listApptFieldDefs=ApptFieldDefs.GetDeepCopy();
			FillListMain();
		}

		private void LayoutMenu() {
			menuMain.BeginUpdate();
			menuMain.Add(new MenuItemOD("Setup",menuItemSetup_Click));
			menuMain.EndUpdate();
		}

		private void FillListMain(){
			listMain.Items.Clear();
			_listApptFieldDefs.Sort(CompareItemOrder);
			for(int i=0;i<_listApptFieldDefs.Count;i++) {
				if(FieldDefLinks.GetExists(x => x.FieldDefType==FieldDefTypes.Appointment && x.FieldDefNum==_listApptFieldDefs[i].ApptFieldDefNum)) {
					listMain.Items.Add(_listApptFieldDefs[i].FieldName+" (Hidden)");
				}
				else {
					listMain.Items.Add(_listApptFieldDefs[i].FieldName);
				}
				if(!SetupListsApi.IsOn()) {
					_listApptFieldDefs[i].ItemOrder=i;//here only: saved once a field was moved or added (SaveOrder)
				}
			}
		}

		///<summary>Through the OpenPMS API: the move is saved at once, in one request, and the fields are shown as they are stored.</summary>
		private void MoveThroughApi(int idx,bool isUp) {
			if(!SetupListsL.TrySave(() => ApptFieldDefs.Move(_listApptFieldDefs,idx,isUp))) {
				return;
			}
			ApptFieldDefs.RefreshCache();
			FillListMain();
			listMain.SetSelected(isUp ? idx-1 : idx+1);
		}

		///<summary>The places as they are shown, when this window changed them. Through the API each move is saved at once.</summary>
		private void SaveOrder() {
			if(_isOrderChanged && !SetupListsApi.IsOn()) {
				ApptFieldDefs.UpdateItemOrders(_listApptFieldDefs);
			}
			_isOrderChanged=false;
		}

		private void menuItemSetup_Click(object sender,EventArgs e) {
			SaveOrder();
			ApptFieldDefs.RefreshCache();//Must refresh in case new fields were added
			using FormFieldDefLink formFieldDefLink=new FormFieldDefLink(FieldLocations.AppointmentEdit);
			formFieldDefLink.ShowDialog();
			FillListMain();
		}

		private void listMain_DoubleClick(object sender, System.EventArgs e) {
			if(listMain.SelectedIndex==-1){
				return;
			}
			FrmApptFieldDefEdit frmApptFieldDefEdit=new FrmApptFieldDefEdit();
			frmApptFieldDefEdit.ApptFieldDef=_listApptFieldDefs[listMain.SelectedIndex];
			frmApptFieldDefEdit.ShowDialog();
			if(frmApptFieldDefEdit.IsDialogOK) {
				if(frmApptFieldDefEdit.ApptFieldDef==null) {
					_listApptFieldDefs.Remove(_listApptFieldDefs[listMain.SelectedIndex]);
				}
				else {
					_listApptFieldDefs[listMain.SelectedIndex]=frmApptFieldDefEdit.ApptFieldDef;
				}
				FillListMain();
			}
		}

		///<summary>A new field goes after every other, hidden ones too, whatever holes a deleted one left.</summary>
		private ApptFieldDef MakeNew() {
			return new ApptFieldDef { ItemOrder=ListOrder.GetNext(_listApptFieldDefs.Select(x => x.ItemOrder)) };
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			ApptFieldDef apptFieldDef=MakeNew();
			FrmApptFieldDefEdit frmApptFieldDefEdit=new FrmApptFieldDefEdit();
			frmApptFieldDefEdit.ApptFieldDef=apptFieldDef;
			frmApptFieldDefEdit.IsNew=true;
			frmApptFieldDefEdit.ShowDialog();
			if(frmApptFieldDefEdit.IsDialogOK) {
				_listApptFieldDefs.Add(frmApptFieldDefEdit.ApptFieldDef);
				_isOrderChanged=true;//last, whatever holes the places had
				FillListMain();
			}
		}

		private void butDown_Click(object sender, System.EventArgs e) {
			int idx=listMain.SelectedIndex;
			if(idx==-1){
				MsgBox.Show(this,"Please select an Appointment Field Definition first.");
				return;
			}
			if(idx==listMain.Items.Count-1) {
				return;
			}
			if(SetupListsApi.IsOn()) {
				MoveThroughApi(idx,isUp:false);
				return;
			}
			ApptFieldDef apptFieldDefTemp=_listApptFieldDefs[idx];
			_listApptFieldDefs[idx]=_listApptFieldDefs[idx+1];
			_listApptFieldDefs[idx].ItemOrder--;
			_listApptFieldDefs[idx+1]=apptFieldDefTemp;
			_listApptFieldDefs[idx+1].ItemOrder++;
			_isOrderChanged=true;
			FillListMain();
			listMain.SetSelected(idx+1);
		}

		private void butUp_Click(object sender, System.EventArgs e) {
			int idx=listMain.SelectedIndex;
			if(idx==-1){
				MsgBox.Show(this,"Please select an Appointment Field Definition first.");
				return;
			}
			if(idx==0) {
				return;
			}
			if(SetupListsApi.IsOn()) {
				MoveThroughApi(idx,isUp:true);
				return;
			}
			ApptFieldDef apptFieldDefTemp=_listApptFieldDefs[idx];
			_listApptFieldDefs[idx]=_listApptFieldDefs[idx-1];
			_listApptFieldDefs[idx].ItemOrder++;
			_listApptFieldDefs[idx-1]=apptFieldDefTemp;
			_listApptFieldDefs[idx-1].ItemOrder--;
			_isOrderChanged=true;
			FillListMain();
			listMain.SetSelected(idx-1);
		}

		private void FormApptFieldDefs_FormClosing_1(object sender,FormClosingEventArgs e) {
			SaveOrder();
			SetupListsL.SetInvalid(InvalidType.PatFields);
			SetupListsL.SetInvalid(InvalidType.Views);
		}

		///<summary>This sorts apptFieldDefs by their item order.</summary>
		private static int CompareItemOrder(ApptFieldDef apptFieldDef1,ApptFieldDef apptFieldDef2) {
			return apptFieldDef1.ItemOrder.CompareTo(apptFieldDef2.ItemOrder);
		}
	}
}