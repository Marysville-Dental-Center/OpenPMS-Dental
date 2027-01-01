using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmApptFieldPickEdit:FrmODBase {
		private ApptField _field;
		///<summary>As the window showed it, for its save.</summary>
		private ApptField _fieldOld;

		public FrmApptFieldPickEdit(ApptField field) {
			InitializeComponent();
			_field=field;
			_fieldOld=SetupListsL.Copy(field);
			Load+=FrmApptFieldPickEdit_Load;
			PreviewKeyDown+=FrmApptFieldPickEdit_PreviewKeyDown;
		}

		private void FrmApptFieldPickEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			labelName.Text=_field.FieldName;
			string value=ApptFieldDefs.GetPickListByFieldName(_field.FieldName);
			string[] valueArray=value.Split(new string[] { "\r\n" },StringSplitOptions.None);
			foreach(string s in valueArray) {
				listBoxPick.Items.Add(s);
			}
			if(!_field.IsNew) {
				listBoxPick.SelectedItem=_field.FieldValue;
			}
		}

		private void FrmApptFieldPickEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(listBoxPick.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select an item in the list first.");
				return;
			}
			_field.FieldValue=listBoxPick.SelectedItem.ToString();
			if(_field.FieldValue=="" && _field.IsNew) {//blank deletes it, and there is nothing yet
				IsDialogOK=false;
				return;
			}
			if(!SetupListsL.TrySave(() => ChangedElsewhereL.Save(null,() => ApptFields.Upsert(_field,_fieldOld)))) {
				return;
			}
			IsDialogOK=true;
		}

	}
}