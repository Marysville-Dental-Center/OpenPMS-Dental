using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormProcButtonQuickEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public ProcButtonQuick ProcButtonQuickCur;
		public bool IsNew;


		public FormProcButtonQuickEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ProcButtonQuick>(textDescript,nameof(ProcButtonQuick.Description));
			_textLimits.Set<ProcButtonQuick>(textProcedureCode,nameof(ProcButtonQuick.CodeValue));
			_textLimits.Set<ProcButtonQuick>(textSurfaces,nameof(ProcButtonQuick.Surf));
			Lan.F(this);
		}

		private ProcButtonQuick _procButtonQuickOld;

		private void FormProcButtonQuickEdit_Load(object sender,EventArgs e) {
			_procButtonQuickOld=SetupListsL.Copy(ProcButtonQuickCur);
			textDescript.Text=ProcButtonQuickCur.Description;
			textProcedureCode.Text=ProcButtonQuickCur.CodeValue;
			textSurfaces.Text=ProcButtonQuickCur.Surf;
			checkIsLabel.Checked=ProcButtonQuickCur.IsLabel;
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				labelSurfaces.Visible=false;
				textSurfaces.Visible=false;
			}
		}

		private void checkIsLabel_CheckedChanged(object sender,EventArgs e) {
			textProcedureCode.Enabled=!checkIsLabel.Checked;
			textSurfaces.Enabled=!checkIsLabel.Checked;
			butPickProc.Enabled=!checkIsLabel.Checked;
		}

		private void butPickProc_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult!=DialogResult.OK) {
				return;
			}
			textProcedureCode.Text=ProcedureCodes.GetProcCode(formProcCodes.CodeNumSelected).ProcCode;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew) {
				ProcButtonQuickCur=null;
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!SetupListsL.TrySave(() => ProcButtonQuicks.Delete(ProcButtonQuickCur.ProcButtonQuickNum))) {
				return;
			}
			ProcButtonQuickCur=null;
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			ProcButtonQuickCur.Description=textDescript.Text;
			ProcButtonQuickCur.CodeValue=textProcedureCode.Text;
			ProcButtonQuickCur.Surf=textSurfaces.Text;
			ProcButtonQuickCur.IsLabel=checkIsLabel.Checked;
			//TODO: Validation, if we need any.
			bool isSaved=SetupListsL.TrySave(() => {
				if(IsNew) {
					ProcButtonQuicks.Insert(ProcButtonQuickCur);
				}
				else {
					ProcButtonQuicks.Update(ProcButtonQuickCur,_procButtonQuickOld);
				}
			},ProcButtonQuickCur,_procButtonQuickOld);
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}