// The payments of the patient portal, by X-Web and PayConnect, one of which staff open, void or give back: from Patient Portal Transactions and, with the ledger saved through the OpenPMS API, from
// Card Transactions (docs/specs/card-transactions-window.md). The code is Open Dental's, moved out of FormXWebTransactions.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using PayConnectService=OpenPmsDentalBusiness.PayConnectService;

namespace OpenPmsDental {
	///<summary>dataRow: a row of XWebResponses.GetApprovedTransactions or of LedgerLists.ReadPortalPayments.</summary>
	public static class PortalPaymentL {
		public static bool IsXWeb(DataRow dataRow) {
			return PIn.Int(dataRow["isXWeb"].ToString())==1;
		}

		///<summary>Whether there is something to void or to give back.</summary>
		public static bool CanVoid(DataRow dataRow) {
			if(IsXWeb(dataRow)) {
				switch((XWebTransactionStatus)PIn.Int(dataRow["TransactionStatus"].ToString())) {
					case XWebTransactionStatus.DtgPaymentApproved:
					case XWebTransactionStatus.HpfCompletePaymentApproved:
					case XWebTransactionStatus.HpfCompletePaymentApprovedPartial:
					case XWebTransactionStatus.DtgPaymentReturned:
					case XWebTransactionStatus.EdgeExpressCompletePaymentApproved:
					case XWebTransactionStatus.EdgeExpressCompletePaymentApprovedPartial:
						return true;
				}
				return false;
			}
			return PIn.String(dataRow["TransactionStatus"].ToString())=="SALE";
		}

		///<summary>False when the payment was deleted, which is shown.</summary>
		public static bool OpenPayment(Form owner,long payNum) {
			return LedgerL.OpenPayment(owner,payNum);
		}

		///<summary>False when it was not voided: the reason was shown, or the user stopped.</summary>
		public static bool Void(Form owner,DataRow dataRow) {
			//A new payment is being created upon clicking this menu item. The payment date is set to "DateTime.Now" in 
			//PayConnectL.VoidOrRefundPayConnectPortalTransaction(...) and in XWebs.VoidPayment paynote
			if(!Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today)) {
				return false;
			}
			if(!MsgBox.Show(owner,MsgBoxButtons.YesNo,"Void this payment?")) {
				return false;
			}
			owner.Cursor=Cursors.WaitCursor;
			if(IsXWeb(dataRow)) {
				long patNum=PIn.Long(dataRow["PatNum"].ToString());
				long responseNum=PIn.Long(dataRow["ResponseNum"].ToString());
				string payNote=Lan.g(owner,"Void XWeb payment made from within Open PMS - Dental")+"\r\n"
					+Lan.g(owner,"Amount:")+" "+PIn.Double(dataRow["Amount"].ToString()).ToStringNetFx("f")+"\r\n"
					+Lan.g(owner,"Transaction ID:")+" "+dataRow["TransactionID"].ToString()+"\r\n"
					+Lan.g(owner,"Card Number:")+" "+CardNumberMask.Mask(dataRow["MaskedAcctNum"].ToString())+"\r\n"
					+Lan.g(owner,"Processed:")+" "+DateTime.Now.ToShortDateString()+" "+DateTime.Now.ToShortTimeString();
				if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER
					owner.Cursor=Cursors.Default;
					if(CardApprovalL.AskOpenGivenBack(owner,patNum) && VoidXWebRouted(owner,patNum,LedgerL.IsReadThroughApi ? MakeXWebResponse(dataRow) : XWebResponses.GetOne(responseNum),PIn.Long(dataRow["PaymentNum"].ToString()),payNote)) {
						MsgBox.Show(owner,"Void successful");
						return true;
					}
					return false;
				}
				if(!VoidXWeb(owner,patNum,responseNum,PIn.Long(dataRow["PaymentNum"].ToString()),payNote)) {
					owner.Cursor=Cursors.Default;
					return false;
				}
			}
			else {
				decimal amt=PIn.Decimal(dataRow["Amount"].ToString());
				string refNum=dataRow["TransactionID"].ToString(); //This is actually PayConnectResponseWeb.RefNumber, it's just stored in the TransactionID column
				if(!PayConnectL.VoidOrRefundPayConnectPortalTransaction(null,null,PayConnectService.transType.VOID,refNum,amt)) {//says that it isn't possible any more: neither row is needed
					owner.Cursor=Cursors.Default;
					return false;
				}
			}
			owner.Cursor=Cursors.Default;
			MsgBox.Show(owner,"Void successful");
			return true;
		}

		///<summary>Voids an X-Web transaction and stores the void. False when it was not voided, or when its payment could not be stored: staff know, and are asked about it before the next one.</summary>
		public static bool VoidXWeb(Form owner,long patNum,long xWebResponseNum,long payNum,string payNote) {
			if(!CardApprovalL.AskOpenGivenBack(owner,patNum)) {
				return false;
			}
			XWebResponse xWebResponseVoid;
			try {
				xWebResponseVoid=XWebs.VoidPayment(patNum,payNote,xWebResponseNum);
			}
			catch(CardNotStoredException ex) {
				owner.Cursor=Cursors.Default;
				if(!CardApprovalL.Store(owner,ex.Approval,ex.ActionStore)) {
					return false;
				}
				xWebResponseVoid=ex.XWebResponseCur;
			}
			catch(Exception ex) when(ex is ODException || CardAnswer.OfException(ex)!=null) {
				owner.Cursor=Cursors.Default;
				XWebResponse xWebResponse=XWebResponses.GetOne(xWebResponseNum);
				CardRunL.ShowXWebNotDone(owner,patNum,"void",xWebResponse?.Amount??0,"transaction "+xWebResponse?.TransactionID,ex,transactionId:xWebResponse?.TransactionID);
				return false;
			}
			owner.Cursor=Cursors.Default;
			CardVoidL.MakeAccountingTransaction(payNum,Payments.GetPayment(xWebResponseVoid.PaymentNum));
			return true;
		}

		///<summary>The payment of money that X-Web gave back (FormXWeb). False when it could not be stored: staff know, and are asked about it before the next one.</summary>
		public static bool StoreReturnXWeb(Form owner,Payment payment,XWebResponse xWebResponse) {
			CardApproval cardApproval=XWebs.MakeApproval(xWebResponse,CardApproval.KindRefund,payment.PatNum,payment.PayNum,isWritten:true);
			List<PrepaymentReturn> listReturns=new List<PrepaymentReturn>();
			Payment paymentReturn=null;
			bool isTriedBefore=false;
			if(!CardApprovalL.Store(owner,cardApproval,() => {
				if(paymentReturn!=null) {
					return;
				}
				long payNumStored=isTriedBefore ? cardApproval.GetPayNumStored() : 0;
				isTriedBefore=true;
				paymentReturn=payNumStored!=0 ? Payments.FinishVoidPayment(payment,PaySplits.GetForPayment(payment.PayNum),payNumStored,listReturns)
					: Payments.InsertReturnXWebPayment(payment,cardApproval.Answer,-xWebResponse.Amount,listReturns:listReturns);
			})) {
				return false;
			}
			CardApprovalL.LogStored(cardApproval,paymentReturn.PayNum);
			xWebResponse.PaymentNum=paymentReturn.PayNum;
			try {
				if(xWebResponse.XWebResponseNum==0) {//it could not be stored when X-Web answered
					XWebResponses.Insert(xWebResponse);
				}
				else {
					XWebResponses.Update(xWebResponse);
				}
				SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,paymentReturn.PatNum,
					RecordReferenceText.Of(RecordKind.Patient,paymentReturn.PatNum) + ", " + paymentReturn.PayAmt.ToStringNetFx("c"));
			}
			catch(Exception ex) {//the refund and its payment are there: the window closes as after any refund, so nobody runs it again
				CardApproval.WriteToLogFile("X-Web's row of the refund of patient "+payment.PatNum+", payment "+paymentReturn.PayNum+", not stored ("+ex.GetType().Name+").");
				FriendlyException.Show(Lan.g("CardApprovalL","The payment is saved, but not everything that goes with it was done."),ex);
			}
			FormPayment.ShowReturned(owner,listReturns);
			return true;
		}

		///<summary>What a void goes by, from a row of the API's list.</summary>
		private static XWebResponse MakeXWebResponse(DataRow dataRow) {
			bool isReturn=PIn.Int(dataRow["TransactionStatus"].ToString())==(int)XWebTransactionStatus.DtgPaymentReturned;
			return new XWebResponse { XWebResponseNum=PIn.Long(dataRow["ResponseNum"].ToString()),PatNum=PIn.Long(dataRow["PatNum"].ToString()),ClinicNum=PIn.Long(dataRow["ClinicNum"].ToString()),
				Amount=PIn.Double(dataRow["Amount"].ToString()),TransactionID=dataRow["TransactionID"].ToString(),
				TransactionType=(isReturn ? XWebTransactionType.CreditReturnTransaction : XWebTransactionType.CreditSaleTransaction).ToString() };
		}

		private static bool VoidXWebRouted(Form owner,long patNum,XWebResponse xWebResponse,long payNum,string payNote) {
			if(xWebResponse==null) {
				return false;
			}
			CardStart cardStart=new CardStart(CardKinds.Void,CreditCardSource.XWeb,xWebResponse.ClinicNum,(decimal)Math.Abs(xWebResponse.Amount)) { PatNum=patNum,OriginalPayNum=payNum,
				CanRun=true,NumberForServer=xWebResponse.TransactionID??"",PayNote=payNote };
			cardStart.ListNumbersOriginal.Add(xWebResponse.TransactionID);
			return CardVoidL.TrySetOriginal(owner,cardStart,payNum,xWebResponse.TransactionID)
				&& CardRunL.RunXWeb(owner,cardStart,CardLogins.AreLeftOut() ? (Func<XWebResponse>)null : () => XWebs.VoidPayment(patNum,payNote,xWebResponse.XWebResponseNum),
					isPositive:xWebResponse.XTransactionType==XWebTransactionType.CreditReturnTransaction)!=null;
		}

		///<summary>X-Web gives back by the card of the payment, which the server finds: the window shows what the list has of it.</summary>
		private static bool ReturnXWebByServer(Form owner,DataRow dataRow,Payment payment) {
			if(payment==null) {
				MsgBox.Show(owner,"This payment no longer exists.");
				return false;
			}
			long patNum=PIn.Long(dataRow["PatNum"].ToString());
			DateTime.TryParseExact(dataRow["ExpDate"].ToString(),"MM/yy",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out DateTime dateExpiration);
			CreditCard creditCard=new CreditCard { PatNum=patNum,CCSource=CreditCardSource.XWeb,CCNumberMasked=dataRow["MaskedAcctNum"].ToString(),CCExpiration=dateExpiration,Zip="" };
			using FormXWeb formXWeb=new FormXWeb(patNum,creditCard,XWebTransactionType.CreditReturnTransaction,createPayment:false,PIn.Double(dataRow["Amount"].ToString()));
			formXWeb.LockCardInfo=true;
			formXWeb.IsCardFoundByServer=true;
			formXWeb.PayNumOriginal=payment.PayNum;
			formXWeb.FuncMakeCardStart=x => new CardStart(CardKinds.Refund,CreditCardSource.XWeb,payment.ClinicNum,x) { PatNum=patNum,OriginalPayNum=payment.PayNum,CanRun=true };
			return CardApprovalL.AskOpenGivenBack(owner,patNum) && formXWeb.ShowDialog()==DialogResult.OK;
		}

		///<summary>False when nothing was given back: the reason was shown, or the user stopped.</summary>
		public static bool Return(Form owner,DataRow dataRow) {
			//using DateTime.Today because this process will create a new payment (refund)
			if(!Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today)) {
				return false;
			}
			Payment payment=null;
			long payNumOriginal=PIn.Long(dataRow["PaymentNum"].ToString());
			if(!LedgerL.IsReadThroughApi) {
				payment=Payments.GetPayment(payNumOriginal);
			}
			else if(!LedgerL.TrySave(owner,() => payment=OpenPmsDentalBusiness.Api.Rows.ApiRows.Get<Payment>(payNumOriginal))) {//its number, clinic and patient
				return false;
			}
			if(IsXWeb(dataRow)) {
				long patNum=PIn.Long(dataRow["PatNum"].ToString());
				string alias=dataRow["Alias"].ToString();
				if(LedgerL.IsReadThroughApi && LedgerCalls.IsOn()) {
					return ReturnXWebByServer(owner,dataRow,payment);
				}
				if(alias=="") {//the API's list has no token
					alias=XWebResponses.GetOne(PIn.Long(dataRow["ResponseNum"].ToString()))?.Alias??"";
				}
				List<CreditCard> listCreditCards=CreditCards.GetCardsByToken(alias,
					new List<CreditCardSource> { CreditCardSource.XWeb, CreditCardSource.XWebPortalLogin, CreditCardSource.XWebPaymentPortal, CreditCardSource.XWebPaymentPortalGuest });
				if(listCreditCards.Count==0) {
					MsgBox.Show(owner,"This credit card is no longer stored in the database. Return cannot be processed.");
					return false;
				}
				if(listCreditCards.Count>1) {
					MsgBox.Show(owner,"There is more than one card in the database with this token. Return cannot be processed due to the risk of charging the "+
						"incorrect card.");
					return false;
				}
				double amt=PIn.Double(dataRow["Amount"].ToString());
				using FormXWeb formXWeb=new FormXWeb(patNum,listCreditCards.FirstOrDefault(),XWebTransactionType.CreditReturnTransaction,createPayment:false,amt);
				formXWeb.LockCardInfo=true;
				formXWeb.PayNumOriginal=payment?.PayNum??0;
				formXWeb.FuncMakeCardStart=x => new CardStart(CardKinds.Refund,CreditCardSource.XWeb,payment?.ClinicNum??0,x) { PatNum=patNum,OriginalPayNum=payment?.PayNum??0,
					CreditCardNum=listCreditCards[0].CreditCardNum,CanRun=true };
				if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: recorded with X-Web's answer
					if(CardApprovalL.AskOpenGivenBack(owner,patNum) && formXWeb.ShowDialog()==DialogResult.OK) {
						return true;
					}
					return false;
				}
				if(payment==null) {//nothing to store the refund from
					MsgBox.Show(owner,"This payment no longer exists.");
					return false;
				}
				return CardApprovalL.AskOpenGivenBack(owner,patNum) && formXWeb.ShowDialog()==DialogResult.OK && StoreReturnXWeb(owner,payment,formXWeb.XWebResponse_);
			}
			decimal amount=PIn.Decimal(dataRow["Amount"].ToString());
			string refNum=dataRow["TransactionID"].ToString(); //This is actually PayConnectResponseWeb.RefNumber, it's just stored in the TransactionID column
			if(!PayConnectL.VoidOrRefundPayConnectPortalTransaction(null,payment,PayConnectService.transType.RETURN,refNum,amount)) {
				return false;
			}
			MsgBox.Show("Return successful.");
			return true;
		}
	}
}
