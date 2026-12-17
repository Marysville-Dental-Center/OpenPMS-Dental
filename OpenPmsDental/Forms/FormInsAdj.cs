using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormInsAdj : FormODBase {
		///<summary></summary>
		public bool IsNew;
		private ClaimProc _claimProcCur;
		private ClaimProc _claimProcOld;

		///<summary></summary>
		public FormInsAdj(ClaimProc claimProc){
			_claimProcCur=claimProc;
			_claimProcOld=_claimProcCur.Copy();
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormInsAdj_Load(object sender, System.EventArgs e) {
			textDate.Text=_claimProcCur.ProcDate.ToShortDateString();
			textInsUsed.Text=_claimProcCur.InsPayAmt.ToStringNetFx("F");
			textDedUsed.Text=_claimProcCur.DedApplied.ToStringNetFx("F");
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show("All",MsgBoxButtons.OKCancel,"Delete?")) {
				return;
			}
			//CLAIMS-MOVE-10 (E3): with the claims area served, the row through deleteClaimProc; the insurance edit log stays the program's.
			bool isServed=OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();
			if(isServed && !ClaimsLeftoversRouted.DeleteInsAdjustment(_claimProcCur,out string errorText)) {
				MessageBox.Show(this,errorText);
				return;
			}
			if(!isServed) {
				ClaimProcs.Delete(_claimProcCur);
			}
			InsEditPatLogs.MakeLogEntry(null,_claimProcCur,InsEditPatLogType.Adjustment);
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(!textDate.IsValid()
				|| !textInsUsed.IsValid()
				|| !textDedUsed.IsValid())
			{
				MessageBox.Show(Lan.g("All","Please fix data entry errors first."));
				return;
			}
			//CLAIMS-MOVE-10 (E3): with the claims area served, no operation writes the row as this window does yet (gap G28): refused, nothing saved.
			if(OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed()) {
				MessageBox.Show(this,ClaimsLeftoversRouted.GetGapRefusalText(ClaimsLeftoversRouted.GapInsAdj,
					IsNew ? "Adding an insurance adjustment" : "Changing an insurance adjustment"));
				return;
			}
			_claimProcCur.ProcDate=PIn.Date(textDate.Text);
			_claimProcCur.InsPayAmt=PIn.Double(textInsUsed.Text);
			_claimProcCur.DedApplied=PIn.Double(textDedUsed.Text);
			if(IsNew){
				ClaimProcs.Insert(_claimProcCur);
				InsEditPatLogs.MakeLogEntry(_claimProcCur,null,InsEditPatLogType.Adjustment);
				DialogResult=DialogResult.OK;
				return;
			}
			ClaimProcs.Update(_claimProcCur);
			InsEditPatLogs.MakeLogEntry(_claimProcCur,_claimProcOld,InsEditPatLogType.Adjustment);
			DialogResult=DialogResult.OK;
		}

	}
}