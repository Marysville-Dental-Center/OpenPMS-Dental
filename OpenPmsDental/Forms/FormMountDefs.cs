using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FormMountDefs : FormODBase {
		private bool _isChanged;
		private List<MountDef> _listMountDefs;

		///<summary></summary>
		public FormMountDefs()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormMountDefs_Load(object sender, System.EventArgs e) {
			FillList();
		}

		private void FillList(){
			MountDefs.RefreshCache();
			listBoxMain.Items.Clear();
			_listMountDefs=MountDefs.GetDeepCopy();
			for(int i=0;i<_listMountDefs.Count;i++){
				if(_listMountDefs[i].ItemOrder!=i && !SetupListsApi.IsOn()){//through the API nothing is saved while the list is only read
					_listMountDefs[i].ItemOrder=i;
					MountDefs.Update(_listMountDefs[i]);
					_isChanged=true;
				}
				listBoxMain.Items.Add(_listMountDefs[i].Description);
			}
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			MountDef mountDef=new MountDef();
			mountDef.IsNew=true;
			mountDef.Description="Mount";
			mountDef.Width=600;
			mountDef.Height=400;
			if(_listMountDefs.Count>0){
				mountDef.ItemOrder=_listMountDefs.Count;
			}
			if(!SetupListsApi.IsOn()){//else it is saved with its slots
				MountDefs.Insert(mountDef);//Insert mount here instead of inside edit window so that we have an object to add items to
			}
			using FormMountDefEdit formMountDefEdit=new FormMountDefEdit();
			formMountDefEdit.MountDefCur=mountDef;
			formMountDefEdit.ShowDialog();
			FillList();
			_isChanged=true;
		}

		private void listMain_DoubleClick(object sender, System.EventArgs e) {
			if(listBoxMain.SelectedIndex==-1){
				return;
			}
			using FormMountDefEdit formMountDefEdit=new FormMountDefEdit();
			formMountDefEdit.MountDefCur=_listMountDefs[listBoxMain.SelectedIndex];
			formMountDefEdit.ShowDialog();
			FillList();
			_isChanged=true;
		}

		private void butUp_Click(object sender,EventArgs e) {
			int selectedIdx=listBoxMain.SelectedIndex;
			if(selectedIdx==-1) {
				return;
			}
			if(selectedIdx==0) {//at top
				return;
			}
			if(!SetupListsL.TrySave(() => MountDefs.Move(_listMountDefs,selectedIdx,isUp:true))) {
				return;
			}
			FillList();
			listBoxMain.SelectedIndex=selectedIdx-1;
			_isChanged=true;
		}

		private void butDown_Click(object sender,EventArgs e) {
			int selectedIdx=listBoxMain.SelectedIndex;
			if(selectedIdx==-1) {
				return;
			}
			if(selectedIdx==_listMountDefs.Count-1) {//at bottom
				return;
			}
			if(!SetupListsL.TrySave(() => MountDefs.Move(_listMountDefs,selectedIdx,isUp:false))) {
				return;
			}
			FillList();
			listBoxMain.SelectedIndex=selectedIdx+1;
			_isChanged=true;
		}

		private void FormMounts_FormClosing(object sender,FormClosingEventArgs e) {
			if(_isChanged) {
				SetupListsL.SetInvalid(InvalidType.ToolButsAndMounts);
			}
		}

	}
}