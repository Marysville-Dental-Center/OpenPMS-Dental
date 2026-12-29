using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using WpfControls.UI;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	/// <summary>Allows user to edit account. Form can be found at Manage->Accounting->Click on any Account->Edit</summary>
	public partial class FrmPatFieldPickItem : FrmODBase {
		public PatFieldPickItem PatFieldPickItemCur;
		///<summary>The field the item belongs to, being edited. Set before opening this window.</summary>
		public PatFieldDefEdit PatFieldDefEditCur;

		public FrmPatFieldPickItem() {
			InitializeComponent();
			Load+=FrmAccountEdit_Load;
			PreviewKeyDown+=FrmPatFieldPickItem_PreviewKeyDown;
		}

		private void FrmAccountEdit_Load(object sender, EventArgs e) {
			Lang.F(this);
			textAbbreviation.Text=PatFieldPickItemCur.Abbreviation;
			textName.Text=PatFieldPickItemCur.Name;
			checkHidden.Checked=PatFieldPickItemCur.IsHidden;
		}

		private void FrmPatFieldPickItem_PreviewKeyDown(object sender,System.Windows.Input.KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
			if(butDelete.IsAltKey(Key.D,e)) {
				butDelete_Click(this,new EventArgs());
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(PatFieldPickItemCur.IsNew) {
				IsDialogOK=false;
				return;
			}
			//if List item is currently in-use on any patients, block deletion.
			bool isUseAskedBySave=PatFieldDefEdit.IsUseAskedBySave();//READS-SETUP
			List<long> listPatNumsUsingPickItem=isUseAskedBySave ? new List<long>() : PatFieldDefEditCur.GetPatNumsUsing(PatFieldPickItemCur);
			if(listPatNumsUsingPickItem.Count>0) {
				string message=Lang.g(this,"Cannot delete this item because it's currently associated with the following patients:");
				List<Patient> listPatients=Patients.GetLimForPats(listPatNumsUsingPickItem);
				for(int i = 0;i<listPatNumsUsingPickItem.Count;i++) {
					message+="\r\n  "+listPatients.Find(x=>x.PatNum==listPatNumsUsingPickItem[i]).GetNameFL();
				}
				MsgBox.Show(this,message);
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,isUseAskedBySave ? "Delete this item?" : "This item is not currently associated with any patients. Delete this item?")) {
				return;
			}
			PatFieldDefEditCur.DeleteItem(PatFieldPickItemCur);
			IsDialogOK=true;
		}

		private void butSave_Click(object sender, EventArgs e) {
			if(!PatFieldPickItemCur.IsNew
				&& PatFieldPickItemCur.Name==textName.Text
				&& PatFieldPickItemCur.Abbreviation==textAbbreviation.Text
				&& PatFieldPickItemCur.IsHidden==checkHidden.Checked)
			{
				IsDialogOK=false;
				return;
			}
			List<PatFieldPickItem> listPatFieldPickItems=PatFieldDefEditCur.GetItems();
			if(PatFieldPickItemCur.Name!=textName.Text && listPatFieldPickItems.Exists(x=>x.Name==textName.Text)) {
				MsgBox.Show(this,"That name already exists in this picklist, please choose a different name.");
				return;
			}
			if(textAbbreviation.Text!="" && PatFieldPickItemCur.Abbreviation!=textAbbreviation.Text && listPatFieldPickItems.Exists(x=>x.Abbreviation==textAbbreviation.Text)) {
				MsgBox.Show(this,"That abbreviation already exists in this picklist, please choose a different abbreviation.");
				return;
			}
			PatFieldDefEditCur.SaveItem(PatFieldPickItemCur,textName.Text,textAbbreviation.Text,checkHidden.Checked==true);
			PatFieldPickItemCur.IsNew=false;//In memory the same row is opened again.
			IsDialogOK=true;
		}
	}
}