using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public partial class FormRxAlertEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private RxAlert _rxAlert;
		private RxDef _rxDef;
		private RxDefEdit _rxDefEdit;

		public FormRxAlertEdit(RxAlert rxAlert,RxDef rxDef,RxDefEdit rxDefEdit) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<RxAlert>(textMessage,nameof(RxAlert.NotificationMsg));
			Lan.F(this);
			_rxAlert=rxAlert;
			_rxDef=rxDef;
			_rxDefEdit=rxDefEdit;
		}

		private void FormRxAlertEdit_Load(object sender,EventArgs e) {
			textRxName.Text=_rxDef.Drug;
			if(_rxAlert.DiseaseDefNum>0) {
				labelName.Text=Lan.g(this,"If the patient already has this Problem");
				textName.Text=DiseaseDefs.GetName(_rxAlert.DiseaseDefNum);
			}
			if(_rxAlert.AllergyDefNum>0) {
				labelName.Text=Lan.g(this,"If the patient already has this Allergy");
				textName.Text=AllergyDefs.GetOne(_rxAlert.AllergyDefNum).Description;
			}
			if(_rxAlert.MedicationNum>0) {
				labelName.Text=Lan.g(this,"If the patient is already taking this medication");
				textName.Text=Medications.GetMedicationFromDb(_rxAlert.MedicationNum).MedName;
			}
			textMessage.Text=_rxAlert.NotificationMsg;
			checkIsHighSignificance.Checked=_rxAlert.IsHighSignificance;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			_rxAlert.NotificationMsg=PIn.String(textMessage.Text);
			_rxAlert.IsHighSignificance=checkIsHighSignificance.Checked;
			_rxDefEdit.UpdateAlert(_rxAlert);
			DialogResult=DialogResult.OK;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			_rxDefEdit.DeleteAlert(_rxAlert);
			DialogResult=DialogResult.OK;
		}

	}
}