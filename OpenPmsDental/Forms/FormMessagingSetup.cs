using System;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FormMessagingSetup : FormODBase {

		///<summary></summary>
		public FormMessagingSetup()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormMessagingSetup_Load(object sender,EventArgs e) {
			FillLists();
		}

		private void FillLists(){
			SigElementDefs.RefreshCache();
			listToFrom.Items.Clear();
			listToFrom.Items.AddList(SigElementDefs.GetSubList(SignalElementType.User),x => x.SigText);
			listExtras.Items.Clear();
			listExtras.Items.AddList(SigElementDefs.GetSubList(SignalElementType.Extra),x => x.SigText);
			listMessages.Items.Clear();
			listMessages.Items.AddList(SigElementDefs.GetSubList(SignalElementType.Message),x => x.SigText);
		}

		private void listToFrom_Click(object sender,EventArgs e) {
			listExtras.SelectedIndex=-1;
			listMessages.SelectedIndex=-1;
		}

		private void listExtras_Click(object sender,EventArgs e) {
			listToFrom.SelectedIndex=-1;
			listMessages.SelectedIndex=-1;
		}

		private void listMessages_Click(object sender,EventArgs e) {
			listToFrom.SelectedIndex=-1;
			listExtras.SelectedIndex=-1;
		}

		private void butAdd_Click(object sender,EventArgs e) {
			using FormSigElementDefEdit formSigElementDefEdit=new FormSigElementDefEdit();
			formSigElementDefEdit.SigElementDefCur=new SigElementDef();
			formSigElementDefEdit.SigElementDefCur.LightColor=Color.White;
			//default is user
			if(listExtras.SelectedIndex!=-1){
				formSigElementDefEdit.SigElementDefCur.SigElementType=SignalElementType.Extra;
			}
			if(listMessages.SelectedIndex!=-1) {
				formSigElementDefEdit.SigElementDefCur.SigElementType=SignalElementType.Message;
			}
			formSigElementDefEdit.IsNew=true;
			formSigElementDefEdit.ShowDialog();
			if(formSigElementDefEdit.DialogResult!=DialogResult.OK){
				return;
			}
			//set the order
			SigElementDef sigElementDef=formSigElementDefEdit.SigElementDefCur.Copy();
			if(SetupListsApi.IsOn()) {
				//FormSigElementDefEdit saved it with its place.
			}
			else if(sigElementDef.SigElementType==SignalElementType.User){
				sigElementDef.ItemOrder=listToFrom.Items.Count;
				SigElementDefs.Update(sigElementDef,formSigElementDefEdit.SigElementDefCur);
			}
			else if(sigElementDef.SigElementType==SignalElementType.Extra) {
				sigElementDef.ItemOrder=listExtras.Items.Count;
				SigElementDefs.Update(sigElementDef,formSigElementDefEdit.SigElementDefCur);
			}
			else if(sigElementDef.SigElementType==SignalElementType.Message) {
				sigElementDef.ItemOrder=listMessages.Items.Count;
				SigElementDefs.Update(sigElementDef,formSigElementDefEdit.SigElementDefCur);
			}
			FillLists();
			//Select the item
			for(int i=0;i<listToFrom.Items.Count;i++){
				if(((SigElementDef)listToFrom.Items.GetObjectAt(i)).SigElementDefNum==sigElementDef.SigElementDefNum){
					listToFrom.SelectedIndex=i;
				}
			}
			for(int i=0;i<listExtras.Items.Count;i++) {
				if(((SigElementDef)listExtras.Items.GetObjectAt(i)).SigElementDefNum==sigElementDef.SigElementDefNum) {
					listExtras.SelectedIndex=i;
				}
			}
			for(int i=0;i<listMessages.Items.Count;i++) {
				if(((SigElementDef)listMessages.Items.GetObjectAt(i)).SigElementDefNum==sigElementDef.SigElementDefNum) {
					listMessages.SelectedIndex=i;
				}
			}
		}

		private void listToFrom_DoubleClick(object sender,EventArgs e) {
			if(listToFrom.SelectedIndex==-1){
				return;
			}
			using FormSigElementDefEdit formSigElementDefEdit=new FormSigElementDefEdit();
			formSigElementDefEdit.SigElementDefCur=listToFrom.GetSelected<SigElementDef>();
			formSigElementDefEdit.ShowDialog();
			if(formSigElementDefEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			FillLists();
			//not possible to change ItemOrder here.
		}

		private void listExtras_DoubleClick(object sender,EventArgs e) {
			if(listExtras.SelectedIndex==-1) {
				return;
			}
			using FormSigElementDefEdit formSigElementDefEdit=new FormSigElementDefEdit();
			formSigElementDefEdit.SigElementDefCur=listExtras.GetSelected<SigElementDef>();
			formSigElementDefEdit.ShowDialog();
			if(formSigElementDefEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			FillLists();
		}

		private void listMessages_DoubleClick(object sender,EventArgs e) {
			if(listMessages.SelectedIndex==-1) {
				return;
			}
			using FormSigElementDefEdit formSigElementDefEdit=new FormSigElementDefEdit();
			formSigElementDefEdit.SigElementDefCur=listMessages.GetSelected<SigElementDef>();
			formSigElementDefEdit.ShowDialog();
			if(formSigElementDefEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			FillLists();
		}

		private void butUp_Click(object sender,EventArgs e) {
			if(listToFrom.SelectedIndex==-1
				&& listExtras.SelectedIndex==-1
				&& listMessages.SelectedIndex==-1)
			{
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			int selected;
			if(listToFrom.SelectedIndex!=-1){
				selected=listToFrom.SelectedIndex;
				if(selected==0) {
					return;
				}
				if(!SetupListsL.TrySave(() => SigElementDefs.MoveUp(selected,listToFrom.Items.GetAll<SigElementDef>()))) {
					return;
				}
				FillLists();
				listToFrom.SelectedIndex=selected-1;
			}
			else if(listExtras.SelectedIndex!=-1) {
				selected=listExtras.SelectedIndex;
				if(selected==0) {
					return;
				}
				if(!SetupListsL.TrySave(() => SigElementDefs.MoveUp(selected,listExtras.Items.GetAll<SigElementDef>()))) {
					return;
				}
				FillLists();
				listExtras.SelectedIndex=selected-1;
			}
			else if(listMessages.SelectedIndex!=-1) {
				selected=listMessages.SelectedIndex;
				if(selected==0) {
					return;
				}
				if(!SetupListsL.TrySave(() => SigElementDefs.MoveUp(selected,listMessages.Items.GetAll<SigElementDef>()))) {
					return;
				}
				FillLists();
				listMessages.SelectedIndex=selected-1;
			}
		}

		private void butDown_Click(object sender,EventArgs e) {
			if(listToFrom.SelectedIndex==-1
				&& listExtras.SelectedIndex==-1
				&& listMessages.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			int selected;
			if(listToFrom.SelectedIndex!=-1) {
				selected=listToFrom.SelectedIndex;
				if(selected==listToFrom.Items.Count-1) {
					return;
				}
				if(!SetupListsL.TrySave(() => SigElementDefs.MoveDown(selected,listToFrom.Items.GetAll<SigElementDef>()))) {
					return;
				}
				FillLists();
				listToFrom.SelectedIndex=selected+1;
			}
			else if(listExtras.SelectedIndex!=-1) {
				selected=listExtras.SelectedIndex;
				if(selected==listExtras.Items.Count-1) {
					return;
				}
				if(!SetupListsL.TrySave(() => SigElementDefs.MoveDown(selected,listExtras.Items.GetAll<SigElementDef>()))) {
					return;
				}
				FillLists();
				listExtras.SelectedIndex=selected+1;
			}
			else if(listMessages.SelectedIndex!=-1) {
				selected=listMessages.SelectedIndex;
				if(selected==listMessages.Items.Count-1) {
					return;
				}
				if(!SetupListsL.TrySave(() => SigElementDefs.MoveDown(selected,listMessages.Items.GetAll<SigElementDef>()))) {
					return;
				}
				FillLists();
				listMessages.SelectedIndex=selected+1;
			}
		}

		private void FormMessagingSetup_FormClosing(object sender,FormClosingEventArgs e) {
			SetupListsL.SetInvalid(InvalidType.SigMessages);
		}

	}
}