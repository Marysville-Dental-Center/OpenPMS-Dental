using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormProcApptColorEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public ProcApptColor ProcApptColorCur;
		public ApptViewItem ApptViewItemCur;
		private ProcApptColor _procApptColorOld;

		///<summary></summary>
		public FormProcApptColorEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ProcApptColor>(textCodeRange,nameof(ProcApptColor.CodeRange));
			Lan.F(this);
		}

		private void FormProcApptColorEdit_Load(object sender,System.EventArgs e) {
			_procApptColorOld=SetupListsL.Copy(ProcApptColorCur);
			checkPrevDate.Checked=ProcApptColorCur.ShowPreviousDate;
			textCodeRange.Text=ProcApptColorCur.CodeRange;
			if(!ProcApptColorCur.IsNew) {
				panelColor.BackColor=ProcApptColorCur.ColorText;
			}
			else { 
				panelColor.BackColor=System.Drawing.Color.Black; 
			}
		}

		private void butChange_Click(object sender,EventArgs e) {
			using ColorDialog colorDialog=new ColorDialog();
			colorDialog.AllowFullOpen=true;
			colorDialog.AnyColor=true;
			colorDialog.SolidColorOnly=false;
			colorDialog.Color=panelColor.BackColor;
			if(colorDialog.ShowDialog()==DialogResult.OK) {
				panelColor.BackColor=colorDialog.Color;
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(ProcApptColorCur.IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this procedure color range?")) {
				return;
			}
			try {
				if(!SetupListsL.TrySave(() => ProcApptColors.Delete(ProcApptColorCur.ProcApptColorNum))) {
					return;
				}
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textCodeRange.Text.Trim()=="") {
				MessageBox.Show(Lan.g(this,"Code range cannot be blank."));
				return;
			}
			ProcApptColorCur.ColorText=panelColor.BackColor;
			ProcApptColorCur.CodeRange=textCodeRange.Text;
			ProcApptColorCur.ShowPreviousDate=checkPrevDate.Checked;
			try {
				bool isSaved=SetupListsL.TrySave(() => {
					if(ProcApptColorCur.IsNew) {
						ProcApptColors.Insert(ProcApptColorCur);
					}
					else {
						ProcApptColors.Update(ProcApptColorCur,_procApptColorOld);
					}
				},ProcApptColorCur,_procApptColorOld);
				if(!isSaved) {
					return;
				}
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}