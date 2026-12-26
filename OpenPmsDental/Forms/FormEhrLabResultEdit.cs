using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using System.Drawing.Printing;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class FormEhrLabResultEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public bool IsNew;
		public LabResult LabCur;
		
		public FormEhrLabResultEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<LabResult>(textTestID,nameof(LabResult.TestID));
			_textLimits.Set<LabResult>(textTestName,nameof(LabResult.TestName));
			_textLimits.Set<LabResult>(textObsValue,nameof(LabResult.ObsValue));
			_textLimits.Set<LabResult>(textObsUnits,nameof(LabResult.ObsUnits));
			_textLimits.Set<LabResult>(textObsRange,nameof(LabResult.ObsRange));
		}

		private void FormLabResultEdit_Load(object sender,EventArgs e) {
			if(LabCur.DateTimeTest.Year>1800) {
				textDateTimeTest.Text=LabCur.DateTimeTest.ToString();
			}
			textTestID.Text=LabCur.TestID;
			textTestName.Text=LabCur.TestName;
			textObsValue.Text=LabCur.ObsValue;
			textObsUnits.Text=LabCur.ObsUnits;
			textObsRange.Text=LabCur.ObsRange;
			for(int i=0;i<Enum.GetNames(typeof(LabAbnormalFlag)).Length;i++) {
				comboAbnormalFlag.Items.Add(Enum.GetNames(typeof(LabAbnormalFlag))[i]);
			}
			comboAbnormalFlag.SelectedIndex=(int)LabCur.AbnormalFlag;

		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(MessageBox.Show("Delete?","Delete?",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
				return;
			}
			if(!ClinicalL.TrySave(() => LabResults.Delete(LabCur.LabResultNum))) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDateTimeTest.Text=="") {
				MessageBox.Show("Please input a valid date.");
				return;
			}
			LabResult labResultOld=LabCur.Copy();
			try {
				LabCur.DateTimeTest=DateTime.Parse(textDateTimeTest.Text);
			}
			catch {
				MessageBox.Show("Please input a valid date.");
				return;
			}
			LabCur.TestID=textTestID.Text;
			LabCur.TestName=textTestName.Text;
			LabCur.ObsValue=textObsValue.Text;
			LabCur.ObsUnits=textObsUnits.Text;
			LabCur.ObsRange=textObsRange.Text;
			LabCur.AbnormalFlag=(LabAbnormalFlag)comboAbnormalFlag.SelectedIndex;
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
				if(ClinicalL.TrySave(() => HealthSaves.SaveRow(LabCur,labResultOld,IsNew),LabCur,labResultOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(IsNew) {
				LabResults.Insert(LabCur);
			}
			else{
				LabResults.Update(LabCur);
			}
			DialogResult=DialogResult.OK;
		}

	}
}