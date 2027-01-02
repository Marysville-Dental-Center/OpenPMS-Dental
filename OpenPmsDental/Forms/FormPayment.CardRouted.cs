// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2): the card transactions of Edit Payment through the OpenPMS API. Each processor's request is started (StartCard) just before it is sent and ends
// (EndCard) with what came of it: the API then writes the payment with its splits, the void, the saved card and the log. The program talks to the card companies as before. An approval that the API
// does not have yet stays with this window and on this computer; Save and the next card try to record it again, and nothing is written beside the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>Set by the insurance payment's window: who pays by card, and the insurance payment's day.</summary>
		public string CarrierNameOfCard="";
		public DateTime DatePayOfCard=DateTime.Today;

		///<summary>The transaction that was started and has no result yet, null for none.</summary>
		private CardRun? _cardRun;
		///<summary>An approved one that the API does not have yet.</summary>
		private CardRun? _cardRunUnrecorded;
		///<summary>_cardRunUnrecorded is not this payment's: another payment's, which it makes, or a void.</summary>
		private bool _isUnrecordedOther;
		///<summary>The last approved one of this payment, for its void.</summary>
		private CardRun? _cardRunApproved;
		///<summary>The one that the first save after it follows: nothing about that day or its accounting refuses that save.</summary>
		private long _cardTransactionNumToSave;
		///<summary>The payment that a recorded transaction made, while it could not be read.</summary>
		private long _payNumToRead;
		///<summary>An approval that someone has to check first: this window must not make a payment of it.</summary>
		private bool _isCardToSettle;
		///<summary>A card to save with the transaction's result: a new one, or one whose token, number or expiration was renewed.</summary>
		private CreditCard? _creditCardToSave;
		private bool _isInsurersCard;
		///<summary>CloseLeftToServer.</summary>
		private bool _isLeftToServer;
		private bool _isVoidingOnClose;
		///<summary>Why the last save of the payment did not go through (NoteNotSaved). Null too when the user stopped at a question.</summary>
		private ApiException? _apiExceptionNotSaved;

		///<summary>An insurer's card has no payment here: the insurance payment's window saves it.</summary>
		private bool IsInsurersCard() {
			return LedgerCalls.IsOn() ? _isInsurersCard : _payment.PayNum==0;
		}

		#region Start
		///<summary>Just before the card company is asked. False: don't ask it; the user was told why. Always true with the area off. amount: positive, 0 where it is entered at the terminal or in the
		///company's form. creditCard: the saved card that is charged. numberOriginal: the number that staff typed of what a void undoes. funcGetProcessorReference: as in CardStart. numberForServer: not null when the window can
		///leave it to the server to ask the card company (RunCardByServer): the number of what a void or refund undoes, "" for none. canWait: the window can wait for the server's at a terminal or on a page;
		///isCardToSave: then the server saves the card.</summary>
		private bool StartCard(string kind,CreditCardSource creditCardSource,decimal amount,string terminalID="",CreditCard? creditCard=null,string? numberOriginal=null,Func<string>? funcGetProcessorReference=null,
			string? numberForServer=null,bool canWait=false,bool isCardToSave=false)
		{
			if(!LedgerCalls.IsOn()) {
				return true;
			}
			EndCardUnknown(isShown:true);//one that nothing ended: a mistake of the program, but the card may have been charged
			if(!RecordUnrecorded()) {
				return false;
			}
			amount=Math.Abs(amount);
			//An insurer's card always has its amount. PayConnect's own form asks for it; its terminal and a saved card need it.
			bool isAmountLater=amount==0 && !IsInsurersCard() && (creditCardSource==CreditCardSource.XServer || creditCardSource==CreditCardSource.EdgeExpressRCM || funcGetProcessorReference!=null);
			CardStart cardStart=new CardStart(kind,creditCardSource,_payment.ClinicNum,isAmountLater ? (decimal?)null : amount) { TerminalID=terminalID,
				CreditCardNum=funcGetProcessorReference!=null ? 0 : creditCard?.CreditCardNum??0,FuncGetProcessorReference=funcGetProcessorReference,
				CanRun=numberForServer!=null,NumberForServer=(numberForServer??"").Trim(),CanWait=canWait,SaveCardChosen=isCardToSave && !IsInsurersCard(),
				IsChargeOfTerminal=kind==CardKinds.Void && creditCardSource==CreditCardSource.EdgeExpressCNP && _payment.PaymentSource==CreditCardSource.EdgeExpressRCM };
			if(IsInsurersCard()) {
				cardStart.ClaimPaymentCarrier=CarrierNameOfCard;
				cardStart.PayDate=DatePayOfCard;
				if(kind==CardKinds.Void) {
					cardStart.OriginalTransactionID=(numberOriginal??"").Trim();
				}
			}
			else {
				cardStart.PatNum=_payment.PatNum;
				if(kind==CardKinds.Void) {
					if(!SetOriginal(cardStart,amount,(numberOriginal??"").Trim())) {
						return false;
					}
				}
				else {
					cardStart.Payment=MakeCardDraft(kind,creditCardSource,amount);
					if(Plans_IsServed() && kind!=CardKinds.Refund) {//before the card is charged
						if(!Plans_AskAbove(cardStart.Payment,out Dictionary<long,bool> dictAnswers)) {
							return false;
						}
						cardStart.Payment.DictPlanOverpayments=dictAnswers;
					}
					if(kind==CardKinds.Refund && PayNumRefunded!=0 && _approvedPaymentState==null) {//Add Refund, given back to the card
						cardStart.OriginalPayNum=PayNumRefunded;
						cardStart.ListAdjustments=ListAdjustmentsRefund;//written with the approval
						cardStart.ListAnsweredAdjustments=ListAnsweredRefund;
					}
				}
			}
			_creditCardToSave=null;
			_cardRun=CardRunL.Start(this,cardStart);
			if(_cardRun!=null && !_cardRun.IsByServer && creditCard!=null && cardStart.CreditCardNum!=0 && !CardTokens.TryTake(creditCard,_cardRun)) {
				EndCard(CardOutcome.NotSent);
				MsgBox.Show(this,"The OpenPMS API has no token for this card, so the card was not charged. Choose another card, or save this one again.");
				return false;
			}
			if(kind==CardKinds.Void) {
				AddNumberOriginal(_cardRunApproved?.Outcome?.TransactionID);
			}
			return _cardRun!=null;
		}

		///<summary>Just after StartCard: what came of the transaction when the server asks the card company; null when the program has to. An approval is ended as any other (EndCard), and what staff have
		///to know of another end has been shown.</summary>
		private CardServerEnd? RunCardByServer(IWin32Window owner) {
			if(_cardRun==null || !_cardRun.IsByServer) {
				return null;
			}
			CardServerEnd cardServerEnd=CardRunL.RunByServer(owner,_cardRun);
			if(cardServerEnd.IsLeft) {
				CloseLeftToServer();
			}
			return cardServerEnd;
		}

		///<summary>The server goes on with a card transaction of this window and enters its approval with what was here when it was started. A payment saved here too would be there twice: the window closes
		///without saving, once its card window is closed.</summary>
		private void CloseLeftToServer() {
			_cardRun=null;
			if(_isLeftToServer) {
				return;
			}
			_isLeftToServer=true;
			if(IsHandleCreated && Visible) {//an insurer's card is run by a window that is never shown
				OpeningWindow.CloseLater(this);
			}
		}

		///<summary>Just after StartCard, for the void of a closing window. True: the server asked the card company, and the void is on the account, or staff were told why it is not. receipt: "" for none.
		///</summary>
		private bool TryVoidByServer(CreditCardSource creditCardSource,out string receipt) {
			receipt="";
			CardServerEnd? cardServerEnd=RunCardByServer(this);
			if(cardServerEnd==null) {
				return false;
			}
			if(cardServerEnd.IsLeft) {//told
				return true;
			}
			if(cardServerEnd.Result!=CardServerResult.Approved) {
				EndCard(cardServerEnd.Result==CardServerResult.Unknown ? CardOutcome.Unknown : CardOutcome.Declined);
				MsgBox.Show(this,"The payment was kept. Void or refund it from this payment, or at the card company.");
				return true;
			}
			receipt=cardServerEnd.CardTransactionCur!.ReceiptText??"";
			InsertVoidPayment(_payment,_listPaySplits,receipt,cardServerEnd.CardTransactionCur.NoteText??"",creditCardSource);
			return true;
		}

		///<summary>What a void undoes: the transaction of this window, or the one the stored payment has. What was typed since the charge is saved first, because the void gives back what is stored.
		///A void typed as a new payment is of a charge that is not here: the payment itself is the void then.</summary>
		private bool SetOriginal(CardStart cardStart,decimal amount,string numberOriginal) {
			if(_payment.PayNum==0 && _cardRunApproved==null) {
				cardStart.OriginalTransactionID=numberOriginal;
				//The other companies' voids go by the sign of the amount that was typed, as the program always did; X-Charge says only afterwards what it voided.
				bool isVoidingRefund=cardStart.Source==CreditCardSource.XServer
					? MsgBox.Show(this,MsgBoxButtons.YesNo,"Does this void take back a refund, so that the money is charged again? Click No for the void of a charge.")
					: PIn.Double(textAmount.Text)>0;
				cardStart.Payment=MakeCardDraft(CardKinds.Void,cardStart.Source,isVoidingRefund ? -amount : amount);
				cardStart.Payment.PaymentCur.PayDate=DateTime.Today;
				return true;
			}
			if(_payment.PayNum!=0 && IsNew && !_isVoidingOnClose && !SavePaymentToDb()) {
				return false;
			}
			if(_cardRunApproved!=null) {
				cardStart.OriginalTransactionNum=_cardRunApproved.CardTransactionNum;
				return true;
			}
			cardStart.OriginalPayNum=_payment.PayNum;
			return CardVoidL.TrySetOriginal(this,cardStart,_payment.PayNum,numberOriginal);
		}

		///<summary>The payment as an approval is to write it: this window's, or, when that one has an approved charge already, another one of today. A void and a refund are negative, unless amount is: the
		///void of a refund.</summary>
		private PaymentToSave MakeCardDraft(string kind,CreditCardSource creditCardSource,decimal amount) {
			bool isOwn=_approvedPaymentState!=null;
			DateTime datePay=PIn.Date(textDate.Text);
			long payType=GetPayTypeForRun(creditCardSource);
			Payment payment=new Payment { PatNum=_payment.PatNum,ClinicNum=_payment.ClinicNum,PayAmt=(double)(kind==CardKinds.Refund || kind==CardKinds.Void ? -amount : amount),PayType=payType,
				PayDate=isOwn || datePay.Year<1880 ? DateTime.Today : datePay,PayNote=isOwn ? "" : textNote.Text,ProcessorNote=_payment.ProcessorNote,ExternalId=isOwn ? "" : _payment.ExternalId };
			List<PaySplit> listPaySplits=_listPaySplits.FindAll(x => !CompareDouble.IsZero(x.SplitAmt));
			if(listPaySplits.Count==0) {
				listPaySplits.Add(MakeOneSplit());
			}
			if(amount==0) {//entered at the terminal: one split of nothing, which takes what is approved
				listPaySplits=new List<PaySplit> { listPaySplits[0].Copy() };
				listPaySplits[0].SplitNum=0;
				listPaySplits[0].SplitAmt=0;
			}
			else {
				listPaySplits=Payments.GetSplitsForAmount(listPaySplits,payment.PayAmt);
			}
			if(isOwn) {
				listPaySplits.ForEach(x => x.SplitNum=0);
			}
			PaymentToSave paymentToSave=new PaymentToSave(payment,isOwn ? null : _paymentStored,listPaySplits,_listPaySplitsStored) {
				FuncIsEditAnyway=x => _hashSetEditAnyway.Contains(new PaySplitHelper(x)),
				AccountNumDeposit=isOwn ? GetAccountNumOfAutoPay(payType) : GetAccountNumForPayType(payType),
				IsFromCollections=IsFromCollections
			};
			if(!isOwn) {
				payment.IsRecurringCC=_paymentStored?.IsRecurringCC??false;
				payment.RecurringChargeDate=_paymentStored?.RecurringChargeDate??DateTime.MinValue;
				if(kind!=CardKinds.Refund && kind!=CardKinds.Void && checkRecurring.Checked && _creditCardRecurring!=null) {//Apply to Recurring Charge: the approval writes the payment, so it has to know
					payment.IsRecurringCC=true;
					payment.RecurringChargeDate=_payment.RecurringChargeDate;
					paymentToSave.CreditCardNum=_creditCardRecurring.CreditCardNum;
				}
			}
			if(IsOverpaidConfirmed(listPaySplits)) {
				paymentToSave.ListAnswered.Add(AdjustmentSaves.CodeOverpaidProcedure);
			}
			return paymentToSave;
		}

		///<summary>X-Charge's transaction types, by their place in its window.</summary>
		private static string GetXChargeKind(int tranType) {
			switch(tranType) {
				case 1:
				case 3:
					return CardKinds.Refund;
				case 2:
					return CardKinds.DebitSale;
				case 4:
					return CardKinds.Force;
				case 5:
					return CardKinds.Authorize;
				case 6:
					return CardKinds.Adjust;
				case 7:
					return CardKinds.Void;
				default:
					return CardKinds.Sale;
			}
		}

		private static string GetEdgeExpressKind(EdgeExpressTransType edgeExpressTransType) {
			switch(edgeExpressTransType) {
				case EdgeExpressTransType.CreditReturn:
				case EdgeExpressTransType.DebitReturn:
					return CardKinds.Refund;
				case EdgeExpressTransType.DebitSale:
					return CardKinds.DebitSale;
				case EdgeExpressTransType.CreditVoid:
					return CardKinds.Void;
				case EdgeExpressTransType.CreditAuth:
					return CardKinds.Authorize;
				case EdgeExpressTransType.CreditOnlineCapture:
					return CardKinds.Force;
				default:
					return CardKinds.Sale;
			}
		}
		#endregion Start

		#region End
		///<summary>Records what came of the transaction that was started; nothing when there is none, or with the area off. False when the API does not have it yet.</summary>
		private bool EndCard(CardOutcome cardOutcome,bool isOther=false) {
			CardRun? cardRun=_cardRun;
			if(cardRun==null) {
				return true;
			}
			_cardRun=null;
			_openApproval=null;//from here on the API has it, or this window and this computer until it does
			if(CardRunL.Record(this,cardRun,cardOutcome)) {
				return true;
			}
			if(cardOutcome.Result==CardOutcome.Approved) {
				_cardRunUnrecorded=cardRun;
				_isUnrecordedOther=isOther;
			}
			return false;
		}

		private void EndCard(string result) {
			CardOutcome cardOutcome=new CardOutcome(result);
			if(result==CardOutcome.Declined && _cardRun?.Start.Source==CreditCardSource.EdgeExpressRCM) {
				cardOutcome.CardToSave=_creditCardToSave;//Global Payments V1's terminal gives a card's token with a decline too
			}
			EndCard(cardOutcome);
		}

		///<summary>A transaction that was sent and that nothing has ended.</summary>
		private void EndCardUnknown(bool isShown) {
			CardRun? cardRun=_cardRun;
			_cardRun=null;
			if(cardRun!=null) {
				CardRunL.RecordUnknown(this,cardRun,isShown);
			}
		}

		///<summary>Our number of the transaction that was started, for the card company: the list of card transactions, the alerts and the company name it alike. "" with the area off.</summary>
		private string GetReferenceOfRun() {
			return _cardRun?.Reference??"";
		}

		///<summary>The charge that a void or refund was asked for, by the number the processor was asked with. Nothing with the area off, or when nothing was started.</summary>
		private void AddNumberOriginal(string? number) {
			if(_cardRun!=null && !string.IsNullOrWhiteSpace(number)) {
				_cardRun.Start.ListNumbersOriginal.Add(number);
			}
		}

		///<summary>With the area on: the number of the charge that a void of this payment undoes, from the first source that has one: the payment's card transaction, its rows of the web pages, the payment
		///itself, and its note last (the API's order). False, and staff are told, when a source names more than one, or the API can't be asked.</summary>
		private bool TryGetNumberToVoid(out string number,out CardTransactionToVoid cardTransactionOfNote) {
			cardTransactionOfNote=_cardAnswer=="" ? CardTransactionToVoid.ParseNote(textNote.Text) : CardTransactionToVoid.Parse(_cardAnswer);
			string numberFound="";
			CardOutcome? cardOutcome=_cardRunApproved?.Outcome;
			if(cardOutcome!=null) {//of this window
				numberFound=cardOutcome.TransactionID;
			}
			else if(_payment.PayNum!=0) {
				bool isClear=true;
				if(!LedgerL.TrySave(this,() => isClear=CardTransactionCalls.TryGetNumberToVoid(_payment.PayNum,out numberFound))) {
					number="";
					return false;
				}
				if(!isClear) {
					number="";
					CardVoidL.ShowUnclear(this,_patient.PatNum,_payment.PayNum);
					return false;
				}
			}
			if(numberFound=="" && _payment.PayNum!=0) {
				List<string> listNumbers=_apiDialog==null ? CardNumbersOfPayment.Get(_payment.PayNum) : Reads_GetNumbersToVoid();
				if(listNumbers.Count>1) {
					number="";
					CardVoidL.ShowUnclear(this,_patient.PatNum,_payment.PayNum);
					return false;
				}
				numberFound=listNumbers.FirstOrDefault()??"";
			}
			if(numberFound=="") {
				numberFound=(_payment.ExternalId??"").Trim();
			}
			number=numberFound;
			if(number=="" && cardTransactionOfNote.IsUnclear) {
				ShowVoidUnclear();
				return false;
			}
			return true;
		}

		///<summary>The processor's number, from its answer. CardTransactionCalls takes it out again when it is the number of the charge that a void or refund undoes.</summary>
		private string GetTransactionID(string answer) {
			if(_cardRun?.Start.Source==CreditCardSource.MeetInTheCloudTerminal) {//the payment's own number is the charge's, not the void's
				return _cardRun.Start.Kind==CardKinds.Void ? GlobalPaymentsV2.GetTransactionIdFromNote(answer) : _payment.ExternalId??"";
			}
			CardTransactionToVoid cardTransaction=CardTransactionToVoid.Parse(answer);
			return new[] { cardTransaction.RefNum,cardTransaction.TransactionId,cardTransaction.PaySimplePaymentId }.FirstOrDefault(x => x!="")??"";
		}

		private CardOutcome MakeApproved(string answer,double amount,string note,string receipt) {
			bool hasSurcharge=_payment.PaymentSource==CreditCardSource.PayConnect && PayConnect2.GetIntegrationType(_payment.ClinicNum)==1;
			return new CardOutcome(CardOutcome.Approved) {
				TransactionID=GetTransactionID(answer),Amount=(decimal)Math.Abs(amount),PayNote=note,Receipt=receipt,ProcessorNote=_payment.ProcessorNote??"",MerchantFee=hasSurcharge ? (decimal)Math.Abs(_payment.MerchantFee) : 0,
				AdjustmentNotes=_cardRun?.Start.ListAdjustments.ConvertAll(x => x.AdjNote??"")??new List<string>(),
				PaymentStatus=_payment.PaymentSource==CreditCardSource.PaySimpleACH ? PaymentStatus.PaySimpleAchPosted : PaymentStatus.None,
				XWebResponseNum=_payment.PaymentSource==CreditCardSource.EdgeExpressCNP && _xWebResponse!=null ? _xWebResponse.XWebResponseNum : 0,CardToSave=_creditCardToSave
			};
		}

		///<summary>RecordCardCharge with the area on: the API writes the payment, or, when this window's has an approved charge already, another one.</summary>
		private void RecordCardRouted() {
			if(_cardRun==null) {
				return;
			}
			if(IsInsurersCard()) {
				EndCard(MakeApproved(_cardAnswer,(double)(_cardRun.Start.Amount??0),"",""));
				return;
			}
			ApprovedPaymentState? state=_approvedPaymentState;
			string note=textNote.Text;
			if(state!=null) {
				state.Result=CardRunResult.OwnPayment;
				note=(note.StartsWith(state.Note,StringComparison.Ordinal) ? note.Substring(state.Note.Length) : note).Trim();
			}
			CardRun cardRun=_cardRun;
			if(EndCard(MakeApproved(_cardAnswer,PIn.Double(textAmount.Text),note,_payment.Receipt??""),isOther:state!=null)) {
				TakeRecorded(cardRun,state);
			}
		}

		///<summary>An insurer's card charged or voided: the text goes into the insurance payment's note.</summary>
		private void RecordInsurersCard(string answer) {
			_openApproval=null;
			if(_cardRun!=null) {
				EndCard(MakeApproved(answer,(double)(_cardRun.Start.Amount??0),"",""));
			}
		}

		///<summary>An authorization moves no money and makes no payment: the first save takes its number.</summary>
		private void RecordAuthorization(string answer) {
			CardRun? cardRun=_cardRun;
			if(cardRun==null) {
				return;
			}
			if(!EndCard(MakeApproved(answer,PIn.Double(textAmount.Text),"",_payment.Receipt??""),isOther:_approvedPaymentState!=null)) {
				return;
			}
			if(_approvedPaymentState==null) {
				_cardRunApproved=cardRun;
				_cardTransactionNumToSave=cardRun.CardTransactionNum;
			}
		}

		///<summary>InsertVoidPayment with the area on. Returns the void for the messages; the API has written it, its splits and its accounting transaction.</summary>
		private Payment RecordVoidRouted(Payment payment,string receipt,string payNote,double payAmt) {
			double amount=Math.Abs(payAmt!=0 ? payAmt : payment.PayAmt);
			CardOutcome cardOutcome=MakeApproved(payNote,amount,payNote,receipt);
			cardOutcome.MerchantFee=0;//the original's goes back with it
			cardOutcome.PaymentStatus=PaymentStatus.None;
			CardRun? cardRun=_cardRun;
			EndCard(cardOutcome,isOther:true);
			TellAdjustmentsKept(cardRun?.Recorded?.KeptAdjNums);
			return new Payment { PayNum=cardRun?.Recorded?.PayNum??0,PatNum=payment.PatNum,ClinicNum=payment.ClinicNum,PayDate=DateTime.Today,PayAmt=payment.PayAmt<0 ? amount : -amount };
		}

		///<summary>The void of a refund takes the refund's adjustments off again; those that were entered on an earlier day, or that somebody has changed, paid or locked since, stay, and staff see to them.
		///</summary>
		private void TellAdjustmentsKept(List<long>? listAdjNums) {
			if(listAdjNums==null || listAdjNums.Count==0) {
				return;
			}
			List<string> listLines=Adjustments.GetMany(listAdjNums).ConvertAll(x => x.AdjDate.ToShortDateString()+", "+Defs.GetName(DefCat.AdjTypes,x.AdjType)+", "+x.AdjAmt.ToStringNetFx("c"));
			MessageBox.Show(this,Lan.g(this,"The refund was voided. These adjustments that were made with it are still on the account. Delete them if the work is not refunded.")+"\r\n\r\n"+string.Join("\r\n",listLines));
		}

		///<summary>The payment that the API made of an approval becomes this window's, as it is stored. state: not null when it is another payment than the one in this window.</summary>
		private void TakeRecorded(CardRun cardRun,ApprovedPaymentState? state) {
			long payNum=cardRun.Recorded?.PayNum??0;
			if(payNum==0) {
				_isCardToSettle=state==null;
				return;
			}
			if(state!=null) {
				LedgerL.TrySave(this,() => state.PaymentOwn=PaymentSaves.Read(payNum).paymentStored.PaymentCur);
				return;
			}
			if(cardRun.Start.Kind!=CardKinds.Adjust) {//a void undoes the charge, not its correction
				_cardRunApproved=cardRun;
				_cardTransactionNumToSave=cardRun.CardTransactionNum;
			}
			if(cardRun.Start.ListAdjustments.Count>0) {
				ListAdjustmentsRefund=new List<Adjustment>();//saved with it
			}
			_payment.PayNum=payNum;
			_payNumToRead=payNum;
			ReadRecorded();
		}

		///<summary>A payment was written of an earlier approval (CardApprovalL.AskOpenRouted): when it is the one in this window, the window shows it as it is stored now.</summary>
		private void TakeSaved(long payNum) {
			if(payNum!=0 && payNum==_payment.PayNum) {
				_payNumToRead=payNum;
				ReadRecorded();
			}
		}

		private bool ReadRecorded() {
			if(_payNumToRead==0) {
				return true;
			}
			PaymentStored? paymentStored=null;
			string eTag="";
			if(!LedgerL.TrySave(this,() => (paymentStored,eTag)=PaymentSaves.Read(_payNumToRead)) || paymentStored==null) {
				return false;
			}
			_payNumToRead=0;
			TakeStored(paymentStored,eTag);
			_payment.PayDate=paymentStored.PaymentCur.PayDate;
			_payment.PayType=paymentStored.PaymentCur.PayType;
			_payment.IsSplit=paymentStored.PaymentCur.IsSplit;
			_payment.PaymentSource=paymentStored.PaymentCur.PaymentSource;
			_payment.ProcessStatus=paymentStored.PaymentCur.ProcessStatus;
			_payment.IsCcCompleted=paymentStored.PaymentCur.IsCcCompleted;
			_datePayRecorded=_payment.PayDate;
			textAmount.Text=paymentStored.PaymentCur.PayAmt.ToStringNetFx("F");
			_loadData.ListSplits.Clear();//the window's splits from before, which had no payment yet: the stored ones take their place
			Reinitialize();//asks for the charges without the splits it has now
			textSplitTotal.Text=_listPaySplits.Sum(x => x.SplitAmt).ToStringNetFx("f");
			return true;
		}

		///<summary>Before a save and before another card: an approval that the API does not have yet is sent again. False while it does not have it, or while someone has to check it.</summary>
		private bool RecordUnrecorded() {
			if(_isCardToSettle) {
				MsgBox.Show(this,"Someone has to check this payment's card transaction first; an alert says so. Close this window: nothing is lost.");
				return false;
			}
			CardRun? cardRun=_cardRunUnrecorded;
			if(cardRun!=null) {
				if(!CardRunL.RecordAgain(this,cardRun)) {
					return false;
				}
				_cardRunUnrecorded=null;
				if(cardRun.Start.Kind==CardKinds.Authorize && !_isUnrecordedOther) {
					_cardRunApproved=cardRun;
					_cardTransactionNumToSave=cardRun.CardTransactionNum;
				}
				else if(!_isUnrecordedOther) {
					TakeRecorded(cardRun,null);
				}
				if(_isCardToSettle) {
					return false;
				}
			}
			return ReadRecorded();
		}
		#endregion End

		#region Closing the window
		///<summary>Closing with an approval that the API does not have, or that someone has to check: there is nothing here to void. True when the window may close, null for any other payment.</summary>
		private bool? IsCloseAllowedUnrecorded() {
			bool? isCloseAllowed=IsCloseAllowedUnstored();
			if(isCloseAllowed!=null) {
				return isCloseAllowed;
			}
			EndCardUnknown(isShown:true);
			if(_isCardToSettle) {
				return true;
			}
			if(_cardRunUnrecorded==null && _payNumToRead==0) {
				return null;
			}
			CardRun? cardRun=_cardRunUnrecorded;
			if(RecordUnrecorded()) {
				return null;
			}
			if(cardRun==null) {//recorded, and not read
				return true;
			}
			return MessageBox.Show(this,CardRunL.GetNotRecordedText(cardRun)+"\r\n\r\n"+Lan.g(this,"This computer keeps it and sends it as soon as the OpenPMS API can be reached. Close this window?"),"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		///<summary>Before the void of a closing window: what was typed since the charge is saved, as before; an authorization has no payment to save.</summary>
		private bool SaveBeforeVoidOnClose() {
			_isVoidingOnClose=true;
			_listAnswered.Clear();
			return _paymentStored==null || SaveRouted(-1);
		}

		///<summary>For LedgerL.TrySave, which shows its own text after the "".</summary>
		private string NoteNotSaved(ApiException apiException) {
			_apiExceptionNotSaved=apiException;
			return "";
		}

		///<summary>The save before the void did not go through, and why was said. Nothing was sent to the card company: the charge and its payment stay as they are. True when the user closes the window with that;
		///before, nobody could leave it while the server was away, or when a colleague had changed or deleted the payment.</summary>
		private bool IsClosedWithoutVoid() {
			if(_apiExceptionNotSaved==null) {
				return false;
			}
			string text;
			if(_paymentStored==null) {//an authorization
				text=Lan.g(this,"The card was not voided. What was run in this window stays at the card company: void it there.");
			}
			else if(_apiExceptionNotSaved.Status==404) {
				text=Lan.g(this,"The card was not voided. It stays charged, and its payment is no longer on the account. Void the card at the card company, or enter the payment again.");
			}
			else {
				text=string.Format(Lan.g(this,"The card was not voided. It stays charged, and the payment of {0} stays on the account. Your last changes in this window may not be saved. To void the card later, open the "
					+"payment in the Account module."),_paymentStored.PayAmt.ToStringNetFx("c"));
			}
			return MessageBox.Show(this,text+"\r\n\r\n"+Lan.g(this,"Close the window with the card charged?"),"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}
		#endregion Closing the window

		#region X-Web
		///<summary>The refund of this payment through X-Web: today, with the payment's splits turned round.</summary>
		private CardStart MakeXWebReturn(decimal amount,CreditCard creditCard) {
			return new CardStart(CardKinds.Refund,CreditCardSource.XWeb,_payment.ClinicNum,amount) { PatNum=_payment.PatNum,OriginalPayNum=_payment.PayNum,CreditCardNum=creditCard.CreditCardNum,CanRun=true };
		}

		private bool VoidXWebRouted(string payNote) {
			bool isRefund=_xWebResponse.XTransactionType==XWebTransactionType.CreditReturnTransaction || _xWebResponse.XTransactionType==XWebTransactionType.DebitReturnTransaction;
			CardStart cardStart=new CardStart(CardKinds.Void,CreditCardSource.XWeb,_payment.ClinicNum,(decimal)Math.Abs(_xWebResponse.Amount)) { PatNum=_payment.PatNum,
				OriginalPayNum=_xWebResponse.PaymentNum,CanRun=true,NumberForServer=_xWebResponse.TransactionID??"",PayNote=payNote };
			cardStart.ListNumbersOriginal.Add(_xWebResponse.TransactionID);
			return CardVoidL.TrySetOriginal(this,cardStart,_xWebResponse.PaymentNum,_xWebResponse.TransactionID)
				&& CardRunL.RunXWeb(this,cardStart,CardLogins.AreLeftOut() ? (Func<XWebResponse>?)null : () => XWebs.VoidPayment(_patient.PatNum,payNote,_xWebResponse.XWebResponseNum),isPositive:isRefund)!=null;
		}
		#endregion X-Web

		#region CareCredit
		///<summary>CareCredit with the area on: the purchase page is opened with the payment as a draft. The API writes the payment when CareCredit has the purchase, also when the patient finishes it days
		///later. Closes the window when the payment is there or may still come.</summary>
		private void RunCareCreditRouted(long provNum,double payAmt) {
			PaymentToSave paymentToSave=MakeCardDraft(CardKinds.Sale,CreditCardSource.CareCredit,(decimal)payAmt);
			paymentToSave.PaymentCur.PayType=listPayType.SelectedIndex<0 ? 0 : _listDefsPaymentType[listPayType.SelectedIndex].DefNum;
			paymentToSave.AccountNumDeposit=GetAccountNumForPayType(paymentToSave.PaymentCur.PayType);
			SystemCareCreditPage? systemCareCreditPage=CareCreditL.GetPurchasePageForDraft(this,_patient,provNum,_payment.ClinicNum,payAmt,paymentToSave);
			if(systemCareCreditPage==null) {
				return;//told already
			}
			using FormCareCreditWeb formCareCreditWeb=new FormCareCreditWeb(systemCareCreditPage.PageUrl,_patient,systemCareCreditPage.CareCreditWebResponseNum);
			formCareCreditWeb.ShowDialog();
			SystemCareCreditResponse? systemCareCreditResponse=CareCreditL.Pullback(systemCareCreditPage.CareCreditWebResponseNum,isApplyingResults:true);
			if(systemCareCreditResponse?.ProcessingStatus==nameof(CareCreditWebStatus.Completed)) {
				DialogResult=DialogResult.OK;//the payment is on the account
				return;
			}
			MsgBox.Show(this,"CareCredit has not finished this purchase. If the patient finishes it later, the payment is put on the account by itself: do not enter it by hand.");
			DialogResult=DialogResult.Cancel;
		}
		#endregion CareCredit
	}
}
