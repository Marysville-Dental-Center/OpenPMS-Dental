// READS-INSPAY (docs/port-notes/READS-INSPAY.md): what Edit Insurance Payment knows beside the payment that it is given: its deposit, and what its claims come to. Read through the OpenPMS API it is the answer that
// the window before shows already, or getClaimPaymentEdit. Off in this build, where the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDental {
	public partial class FormClaimPayEdit {
		///<summary>Of the window that opens this one, when it shows the payment. Else it is read here, when the payment is on a deposit.</summary>
		public InsurancePaymentData? DataRead { get; set; }

		///<summary>False: the payment's deposit could not be read, which was said.</summary>
		private bool Reads_Load() {
			if(!InsurancePaymentReads.IsOn() || ClaimPaymentCur.DepositNum==0) {
				return true;
			}
			if(DataRead?.ClaimPayment.ClaimPaymentNum!=ClaimPaymentCur.ClaimPaymentNum || DataRead?.ClaimPayment.DepositNum!=ClaimPaymentCur.DepositNum) {
				return TryReadDeposit();
			}
			_depositOld=DataRead.Deposit?.Copy();
			return true;
		}

		///<summary>The payment's deposit as it is now; null when there is none any more. False: it could not be read, which was said.</summary>
		private bool TryReadDeposit() {
			if(!InsurancePaymentReads.IsOn()) {
				_depositOld=Deposits.GetOne(ClaimPaymentCur.DepositNum);
				return true;
			}
			if(!TryReadPayment()) {
				return false;
			}
			_depositOld=DataRead?.Deposit?.Copy();
			return true;
		}

		///<summary>Whether the deposit was made for this payment alone, so that its amount goes with the payment's.</summary>
		private bool HasAutoDeposit() {
			return InsurancePaymentReads.IsOn() ? DataRead?.HasAutoDeposit==true : ClaimPayments.HasAutoDeposit(ClaimPaymentCur);
		}

		///<summary>False: it could not be read, or the payment does not exist any more, which was said.</summary>
		private bool TryGetTotalAttached(out double total) {
			total=0;
			if(!InsurancePaymentReads.IsOn()) {
				total=Claims.GetAttachedToPayment(ClaimPaymentCur.ClaimPaymentNum).Sum(x => x.InsPayAmt);
				return true;
			}
			if(!TryReadPayment()) {
				return false;
			}
			if(DataRead==null) {
				MsgBox.Show(this,"Payment has been deleted in another instance of the program, please close and re-open.");
				return false;
			}
			total=DataRead.TotalAttached;
			return true;
		}

		private bool TryReadPayment() {
			try {
				DataRead=InsurancePaymentReads.Read(ClaimPaymentCur.ClaimPaymentNum);
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-INSPAY: insurance payment "+ClaimPaymentCur.ClaimPaymentNum+" not read: "+ex.ToLogLine());
				MessageBox.Show(this,Lan.g(this,"The insurance payment could not be read, so nothing was changed. Try again.")+"\r\n"+ex.Message);
				return false;
			}
		}
	}
}
