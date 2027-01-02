// An insurer's card in Edit Insurance Payment (docs/port-notes/CARD-AFTER-SAVE.md): a payment that is stored is saved before its card is run. What refuses the save, a changed amount on a deposit or a changed
// clinic with claims attached, refused it only after the charge before, each time again. After the charge only the card company's answer is written.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDental {
	public partial class FormClaimPayEdit {
		///<summary>The stored payment has the answer of a card that was run here.</summary>
		private bool _isCardStored;
		///<summary>Of the last card that was run here; null when nothing was approved.</summary>
		private CardApproval? _cardApproval;
		///<summary>The payment was stored before a card was run, whatever became of the card: whoever opened the window shows it anew, also after Cancel.</summary>
		public bool IsStoredForCard { get; private set; }

		///<summary>The contents of these events mimic FormPayment's.</summary>
		private void panelXcharge_MouseClick(object sender,MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left) {
				return;
			}
			RunInsurersCard(formPayment => {
				try {
					return formPayment.MakeXChargeTransaction(PIn.Double(textAmount.Text));
				}
				catch(Exception ex) {
					FriendlyException.Show(Lan.g(this,"Error processing transaction.\r\n\r\nPlease contact support with the details of this error:")
						//The rest of the message is not translated on purpose because we here at HQ need to always be able to quickly read this part.
						+"\r\nLast valid milestone reached: "+formPayment.XchargeMilestone,ex);
					return null;
				}
			});
		}

		private void butPayConnect_Click(object sender,EventArgs e) {
			RunInsurersCard(formPayment => formPayment.MakePayConnectTransaction(PIn.Double(textAmount.Text)));
		}

		private void butPaySimple_MouseClick(object sender,MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left) {
				return;
			}
			RunInsurersCard(formPayment => formPayment.MakePaySimpleTransaction(PIn.Double(textAmount.Text),textCarrierName.Text));
		}

		private void panelEdgeExpress_MouseClick(object sender,MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left) {
				return;
			}
			RunInsurersCard(formPayment => {
				try {
					return formPayment.MakeEdgeExpressTransaction(PIn.Double(textAmount.Text));
				}
				catch(Exception ex) {
					FriendlyException.Show(Lan.g(this,"Error processing transaction.\r\n\r\nPlease contact support with the details of this error:")+"\r\n"+ex.Message,ex);
					return null;
				}
			});
		}

		///<summary>funcRun: asks the card company, and returns what goes into the note; null when there is nothing. It runs only when nothing about the payment can refuse the charge any more.</summary>
		private void RunInsurersCard(Func<FormPayment,string?> funcRun) {
			if(textAmount.Text=="" || PIn.Double(textAmount.Text)==0) {
				MsgBox.Show(this,"Please enter an amount first.");
				textAmount.Focus();
				return;
			}
			if(!IsCardAllowed() || !IsChargedAgainConfirmed() || !StoreBeforeCard()) {
				return;
			}
			using FormPayment formPayment=new FormPayment(new Patient(),new Family(),new Payment { ClinicNum=GetClinicNumSelected() },false);
			SetInsurersCard(formPayment);
			string? tranDetail=funcRun(formPayment);
			if(tranDetail==null) {
				return;
			}
			_cardApproval=formPayment.ApprovalOfInsurer??_cardApproval;
			textNote.Text+=(textNote.Text=="" ? "" : "\r\n")+tranDetail;
			ClaimPaymentCur.ProcessorNote+=tranDetail+"\n";//its numbers stay in the note (CardNote.WithoutCardNumbers)
			StoreCardNote();
		}

		///<summary>A payment that is stored already is saved as it is typed now, with Save's own questions. False, having said why: the card is not run. A new payment is stored by Save alone, as before.</summary>
		private bool StoreBeforeCard() {
			if(IsNew) {
				return true;
			}
			if(!TrySave()) {
				return false;
			}
			//From here on the window goes on with the payment as it is stored.
			IsStoredForCard=true;
			IsCreateLogEntry=false;//its line is written
			_depositNumInserted=0;
			_claimPaymentOld=ClaimPaymentCur.Copy();
			_amountOfDeposit=ClaimPaymentCur.CheckAmt;
			if(ClaimPaymentCur.DepositNum!=0) {
				if(!TryReadDeposit()) {
					return false;
				}
				FillAutoDepositDetails();
			}
			return true;
		}

		///<summary>After a save that did not go through, when the answer of a card that was run here is in no stored payment yet: staff save again, and run no card again. Save itself never runs one.</summary>
		private void ShowCardNotSaved() {
			if(GetCardNote()=="") {
				return;
			}
			string textNext=IsChangedElsewhere ? Lan.g(this,"Look whether the payment has the card company's answer in its note before you close this window.")//saving again never goes through then
				: Lan.g(this,"It isn't saved yet. Press Save again.");
			string text=Lan.g(this,"The card company's answer is in the note.")+" "+textNext;
			if(_cardApproval!=null) {
				text=GetTextApproved(_cardApproval)
					+(IsChangedElsewhere ? ". "+textNext : (IsNew ? Lan.g(this,", but the payment isn't saved yet. Press Save again.") : Lan.g(this,", but its answer isn't saved with the payment yet. Press Save again.")));
			}
			MessageBox.Show(this,text);
		}

		private string GetTextApproved(CardApproval cardApproval) {
			return Lan.g(this,cardApproval.Kind==CardApproval.KindSale ? "The card was charged" : "The card company approved")+" "+cardApproval.Amount.ToString("n")
				+(string.IsNullOrWhiteSpace(cardApproval.Number) ? "" : " ("+Lan.g(this,"approval")+" "+cardApproval.Number+")");
		}

		///<summary>A charge of this window is in no stored payment yet: what is left to do is Save, so another run is asked about first, beginning at No.</summary>
		private bool IsChargedAgainConfirmed() {
			if(_cardApproval==null || _cardApproval.Kind!=CardApproval.KindSale || GetCardNote()=="") {
				return true;
			}
			return MessageBox.Show(this,GetTextApproved(_cardApproval)+" "+Lan.g(this,IsNew ? "already, and the payment isn't saved yet. Charge the card again?"
				: "already, and its answer isn't saved with the payment yet. Charge the card again?"),"",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>The card company's answer, alone, on the stored payment. When that fails it stays in the window for Save, and closing asks (IsCloseWithoutCardNoteConfirmed).</summary>
		private void StoreCardNote() {
			if(IsNew) {
				return;
			}
			ClaimPaymentCur.Note=textNote.Text;
			try {
				ClaimPaymentsRouted.UpdateNote(ClaimPaymentCur,_claimPaymentOld);
			}
			catch(ApplicationException ex) {
				IsChangedElsewhere|=ex.InnerException is OpenPmsDentalBusiness.Api.ApiPreconditionFailedException;
				MessageBox.Show(this,ex.Message);
				ShowCardNotSaved();
				return;
			}
			_claimPaymentOld=ClaimPaymentCur.Copy();
			_isCardStored=true;
		}
	}
}
