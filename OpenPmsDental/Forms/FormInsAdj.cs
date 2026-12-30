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
			//CLAIMS-MOVE-10 (E3): with the claims area served, the row through deleteClaimProc. MA-ROUTE-INS: the API writes the insurance edit
			//log with it once insurance setup is on, else the program.
			bool isServed=OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();
			if(isServed && !ClaimsLeftoversRouted.DeleteInsAdjustment(_claimProcCur,out string errorText)) {
				MessageBox.Show(this,errorText);
				return;
			}
			if(!isServed) {
				ClaimProcs.Delete(_claimProcCur);
			}
			if(!isServed || !ClaimsLeftoversRouted.IsInsAdjustmentLogged()) {
				InsEditPatLogs.MakeLogEntry(null,_claimProcCur,InsEditPatLogType.Adjustment);
			}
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
			_claimProcCur.ProcDate=PIn.Date(textDate.Text);
			_claimProcCur.InsPayAmt=PIn.Double(textInsUsed.Text);
			_claimProcCur.DedApplied=PIn.Double(textDedUsed.Text);
			//CLAIMS-MOVE-11 (G28): with the claims area served, the row through createInsuranceAdjustment (Add) or updateClaimProc (its three values);
			//a refusal is shown in the API's words and the window stays open. The insurance edit log as for Delete.
			bool isServed=OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();
			if(isServed && !ClaimsLeftoversRouted.SaveInsAdjustment(_claimProcCur,IsNew,out string errorText,IsNew ? null : _claimProcOld)) {
				MessageBox.Show(this,errorText);
				return;
			}
			if(IsNew){
				if(!isServed) {
					ClaimProcs.Insert(_claimProcCur);
				}
				if(!isServed || !ClaimsLeftoversRouted.IsInsAdjustmentLogged()) {
					InsEditPatLogs.MakeLogEntry(_claimProcCur,null,InsEditPatLogType.Adjustment);
				}
				DialogResult=DialogResult.OK;
				return;
			}
			if(!isServed) {
				ClaimProcs.Update(_claimProcCur);
			}
			if(!isServed || !ClaimsLeftoversRouted.IsInsAdjustmentLogged()) {
				InsEditPatLogs.MakeLogEntry(_claimProcCur,_claimProcOld,InsEditPatLogType.Adjustment);
			}
			DialogResult=DialogResult.OK;
		}

	}
}