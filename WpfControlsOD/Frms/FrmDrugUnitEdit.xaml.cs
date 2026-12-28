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
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FrmDrugUnitEdit:FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public DrugUnit DrugUnitCur;
		public bool IsNew;

		public FrmDrugUnitEdit() {
			InitializeComponent();
			_textLimits.Set<DrugUnit>(textUnitIdentifier,nameof(DrugUnit.UnitIdentifier));
			_textLimits.Set<DrugUnit>(textUnitText,nameof(DrugUnit.UnitText));
			Load+=FrmDrugUnitEdit_Load;
			PreviewKeyDown+=FrmDrugUnitEdit_PreviewKeyDown;
		}

		private void FrmDrugUnitEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			textUnitIdentifier.Text=DrugUnitCur.UnitIdentifier;
			textUnitText.Text=DrugUnitCur.UnitText;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew) {
				IsDialogOK=false;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")){
				return;
			}
			try {
				if(!ClinicalL.TrySave(() => DrugUnits.Delete(DrugUnitCur.DrugUnitNum))) {
					return;
				}
			}
			catch(ApplicationException ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			ClinicalL.SetInvalid(InvalidType.Vaccines);//the three lists of vaccines, on every computer
			IsDialogOK=true;
		}

		private void FrmDrugUnitEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textUnitIdentifier.Text=="" || textUnitText.Text=="") {
				MsgBox.Show(this,"Bank fields are not allowed.");
				return;
			}
			DrugUnit drugUnitOld=DrugUnitCur.Copy();
			DrugUnitCur.UnitIdentifier=textUnitIdentifier.Text;
			DrugUnitCur.UnitText=textUnitText.Text;
			if(IsNew) {
				if(DrugUnits.GetExists(x => x.UnitIdentifier==textUnitIdentifier.Text)) {
					MsgBox.Show(this,"Unit with this identifier already exists.");
					return;
				}
				if(!ClinicalL.TrySave(() => DrugUnits.Insert(DrugUnitCur),DrugUnitCur,drugUnitOld)) {
					return;
				}
			}
			else if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
				if(!ClinicalL.TrySave(() => HealthSaves.SaveRow(DrugUnitCur,drugUnitOld,isNew:false),DrugUnitCur,drugUnitOld)) {
					return;
				}
			}
			else {
				DrugUnits.Update(DrugUnitCur);
			}
			ClinicalL.SetInvalid(InvalidType.Vaccines);//the three lists of vaccines, on every computer
			IsDialogOK=true;
		}

	}
}