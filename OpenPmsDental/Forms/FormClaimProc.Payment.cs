// Edit Claim Procedure opened from a payment window (docs/port-notes/CLAIMS-MOVE-13.md, "What a payment doesn't send"): Enter Payment, By Total, the preauthorization's estimates and an ERA's payment send the row with
// the payment, and the payment has no place for some of the fields here. What was typed in them was lost without a word, so they can't be changed there, and the window says where they can.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormClaimProc {
		public const string TextChangeInEditClaim="Change this in Edit Claim, before the payment.";
		///<summary>A payment makes its rows received, so what it can't set is set after it.</summary>
		public const string TextStatusNotInPayment="A payment can't give a procedure this status. Change it in Edit Claim, after the payment.";
		///<summary>In the order of comboStatus.</summary>
		private static readonly ClaimProcStatus[] _arrayStatuses=new[] { ClaimProcStatus.Estimate,ClaimProcStatus.NotReceived,ClaimProcStatus.Received,ClaimProcStatus.Preauth,ClaimProcStatus.Supplemental,
			ClaimProcStatus.CapClaim,ClaimProcStatus.CapEstimate,ClaimProcStatus.CapComplete,ClaimProcStatus.InsHist };

		///<summary>The OpenPMS API saves the row with the payment (ClaimsPaymentRouted.MakeEntryRow).</summary>
		private bool IsRowOfPayment => !_doSaveToDb && IsLogTheApis;

		///<summary>What MakeEntryRow leaves out is read-only, and for an ERA also what MakeEraPaymentEntry does: the preview gives the rows their status, and the payment its payment plan.</summary>
		private void LockWhatThePaymentDoesNotSend() {
			if(!IsRowOfPayment) {
				return;
			}
			textCopayOverride.ReadOnly=true;
			textPercentOverride.ReadOnly=true;
			int gap=LayoutManager.Scale(5);
			AddReason("labelReasonOverrides",panelEstimateInfo,Rectangle.FromLTRB(textPercentOverride.Right+gap,textCopayOverride.Top,panelEstimateInfo.Width,textPaidOtherInsOverride.Bottom));
			if(!IsOpenedFromEraClaimPay) {
				return;
			}
			comboStatus.Enabled=false;
			checkPayPlan.Enabled=false;
			AddReason("labelReasonStatus",this,Rectangle.FromLTRB(comboStatus.Right+gap,comboStatus.Top,panelEstimateInfo.Left-gap,butPickProv.Top-gap));
			AddReason("labelReasonPayPlan",this,Rectangle.FromLTRB(checkPayPlan.Right+gap,groupClaimInfo.Bottom+1,ClientSize.Width-gap,butSave.Top-1));
		}

		private void AddReason(string name,Control parent,Rectangle bounds) {
			LayoutManager.Add(new Label { Name=name,Text=Lan.g(this,TextChangeInEditClaim),TextAlign=ContentAlignment.TopLeft,Bounds=bounds },parent);
		}

		///<summary>True, having said so, when the payment can't send the status that was chosen: the one before is shown again.</summary>
		private bool IsStatusRefusedByPayment() {
			if(!IsRowOfPayment || comboStatus.SelectedIndex<0 || ClaimsPaymentRouted.GetEntryStatus(_arrayStatuses[comboStatus.SelectedIndex])!=null) {
				return false;
			}
			SetComboStatus(_claimProc.Status);
			MsgBox.Show(this,TextStatusNotInPayment);
			return true;
		}
	}
}
