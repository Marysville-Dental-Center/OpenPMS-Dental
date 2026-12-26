using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormOrthoHardwareSpecEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public OrthoHardwareSpec OrthoHardwareSpecCur;

		public FormOrthoHardwareSpecEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<OrthoHardwareSpec>(textDescription,nameof(OrthoHardwareSpec.Description));
			Lan.F(this);
		}

		private void FormOrthoHardwareSpecEdit_Load(object sender,EventArgs e) {
			textType.Text=OrthoHardwareSpecCur.OrthoHardwareType.ToString();
			textDescription.Text=OrthoHardwareSpecCur.Description;
			butColor.BackColor=OrthoHardwareSpecCur.ItemColor;
			checkHidden.Checked=OrthoHardwareSpecCur.IsHidden;
		}

		private void butColor_Click(object sender,EventArgs e) {
			using ColorDialog colorDialog=new ColorDialog();
			colorDialog.Color=butColor.BackColor;
			//colorDialog.AllowFullOpen=false;//this would block them from even picking specific RGB values.
			DialogResult dialogResult=colorDialog.ShowDialog();
			if(dialogResult!=DialogResult.OK){
				return;
			}
			butColor.BackColor=colorDialog.Color;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(OrthoHardwareSpecCur.IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			try{
				OrthoHardwareSpecs.Delete(OrthoHardwareSpecCur.OrthoHardwareSpecNum);
			}
			catch(Exception ex){
				MsgBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text==""){
				MsgBox.Show(this,"Please enter a description.");
				return;
			}
			OrthoHardwareSpec orthoHardwareSpecOld=OrthoHardwareSpecCur.Copy();
			OrthoHardwareSpecCur.Description=textDescription.Text;
			OrthoHardwareSpecCur.ItemColor=butColor.BackColor;
			OrthoHardwareSpecCur.IsHidden=checkHidden.Checked;
			if(OpenPmsDentalBusiness.Api.Clinical.ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
				if(ClinicalL.TrySave(() => OpenPmsDentalBusiness.Api.Clinical.HealthSaves.SaveRow(OrthoHardwareSpecCur,orthoHardwareSpecOld,OrthoHardwareSpecCur.IsNew),OrthoHardwareSpecCur,orthoHardwareSpecOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(OrthoHardwareSpecCur.IsNew){
				OrthoHardwareSpecs.Insert(OrthoHardwareSpecCur);
			}
			else{
				OrthoHardwareSpecs.Update(OrthoHardwareSpecCur);
			}
			DialogResult=DialogResult.OK;
		}


	}
}