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
	///<summary></summary>
	public partial class FrmApptFieldEdit:FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private ApptField _field;
		///<summary>As the window showed it, for its save.</summary>
		private ApptField _fieldOld;

		///<summary></summary>
		public FrmApptFieldEdit(ApptField field) {
			InitializeComponent();
			_textLimits.Set<ApptField>(textValue,nameof(ApptField.FieldValue));
			_field=field;
			_fieldOld=SetupListsL.Copy(field);
			KeyDown+=Frm_KeyDown;
			Load+=FrmApptFieldEdit_Load;
			PreviewKeyDown+=FrmApptFieldEdit_PreviewKeyDown;
		}

		private void FrmApptFieldEdit_Load(object sender, EventArgs e) {
			Lang.F(this);
			labelName.Text=_field.FieldName;
			textValue.Text=_field.FieldValue;
		}

		private void Frm_KeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Enter) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void FrmApptFieldEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			_field.FieldValue=textValue.Text;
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