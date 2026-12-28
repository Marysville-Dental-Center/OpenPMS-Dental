// A card transaction that the card company approved, until its payment is stored (SILENT-READS; docs/port-notes/SILENT-READS.md; docs/specs/api-ledger.md, 4.2): the approval is written into the
// Audit Trail on its own, before the payment, so that a payment that can't be stored is not lost with it, and nobody runs the card a second time. IDs, the card company's number and the amount only:
// never a card number, a token or a name.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDentalBusiness.VendorDirect {
	///<summary>One approved sale, refund or void. An authorization moves no money and is not one.</summary>
	public sealed class CardApproval {
		public const string KindSale="sale";
		public const string KindRefund="refund";
		public const string KindVoid="void";
		public const string ProcessorPayConnect="PayConnect";
		public const string ProcessorPaySimple="PaySimple";
		public const string ProcessorXCharge="X-Charge";
		public const string ProcessorV1="Global Payments V1";
		public const string ProcessorXWeb="X-Web";
		///<summary>How long an approval without a payment is asked about: longer than any weekend or holiday that the practice is closed for.</summary>
		public const int DAYS_OFFERED=30;
		private const string ENDING_SAVING="The payment is being saved.";
		private const string ENDING_INSURER="It is for an insurance payment.";
		private const string ENDING_SETTLED="Not saved: a user said that it is taken care of.";
		private const string BANK_ACCOUNT="bank account";
		private const string LOG_FOLDER="CardApprovals";
		private static readonly Regex _regexLine=new Regex(@"^(?<processor>.+?) approved a card (?<kind>sale|refund|void) of (?<amount>.+?)(?:, (?:reference number|transaction|payment) (?<number>[^\s,]+?))?"
			+@"(?:, of (?<original>[^\s,]+?))?(?<ach>, "+BANK_ACCOUNT+@")?\. (?<ending>The payment is being saved\.|The (?:refund|void) of .+ is being saved\.|It is for an insurance payment\.|Not saved: .+|Recorded: .+)$",
			RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));

		public CreditCardSource Source { get; }
		///<summary>As staff know it: PayConnect, PaySimple, X-Charge, Global Payments V1, Global Payments V2, X-Web.</summary>
		public string Processor { get; }
		///<summary>KindSale, KindRefund or KindVoid.</summary>
		public string Kind { get; }
		///<summary>Never negative.</summary>
		public decimal Amount { get; set; }
		///<summary>The card company's number of it, "" when its answer has none.</summary>
		public string Number { get; }
		///<summary>The number of the charge that it gives back, "" when that is not known.</summary>
		public string NumberOriginal { get; }
		public long PatNum { get; }
		///<summary>The payment of the window it was run in; with IsOfPayment the payment that it gives back.</summary>
		public long PayNum { get; }
		///<summary>It gives a stored payment back, so it is stored as another payment. False when the window's own payment is the one to store.</summary>
		public bool IsOfPayment { get; }
		public bool IsInsurers { get; }
		public DateTime DateTimeApproved { get; private set; }=DateTime.Now;
		///<summary>The answer as it goes into the payment's note; the number can be read out of it (CardTransactionToVoid).</summary>
		public string Answer { get; set; }
		public string Receipt { get; set; }="";
		private bool _isWritten;

		public CardApproval(CreditCardSource creditCardSource,string kind,decimal amount,string? number,long patNum,long payNum,bool isOfPayment=false,string? numberOriginal=null,bool isInsurers=false,
			bool isWritten=false)
		{
			Source=creditCardSource;
			Processor=GetProcessor(creditCardSource);
			Kind=kind;
			Amount=Math.Abs(amount);
			Number=(number??"").Trim();
			NumberOriginal=(numberOriginal??"").Trim();
			PatNum=patNum;
			PayNum=payNum;
			IsOfPayment=isOfPayment;
			IsInsurers=isInsurers;
			_isWritten=isWritten;
			Answer=MakeAnswer();
		}

		///<summary>One that the OpenPMS API keeps, to be asked about in the same words.</summary>
		public static CardApproval FromCardTransaction(CardTransaction cardTransaction) {
			CreditCardSource creditCardSource=Enum.TryParse(cardTransaction.Source,out CreditCardSource source) ? source : CreditCardSource.None;
			string kind=cardTransaction.Kind==CardKinds.Void ? KindVoid : cardTransaction.Kind==CardKinds.Refund ? KindRefund : KindSale;
			return new CardApproval(creditCardSource,kind,cardTransaction.AmountApproved??cardTransaction.Amount??0,cardTransaction.TransactionID,cardTransaction.PatNum??0,cardTransaction.PayNum??0,
				isOfPayment:kind==KindVoid,isWritten:true) { DateTimeApproved=PracticeClock.FromApi(cardTransaction.DateTimeResult??cardTransaction.DateTimeStarted) };
		}

		public static string GetProcessor(CreditCardSource creditCardSource) {
			switch(creditCardSource) {
				case CreditCardSource.PayConnect:
					return ProcessorPayConnect;
				case CreditCardSource.PaySimple:
				case CreditCardSource.PaySimpleACH:
					return ProcessorPaySimple;
				case CreditCardSource.XServer:
					return ProcessorXCharge;
				case CreditCardSource.XWeb:
					return ProcessorXWeb;
				case CreditCardSource.MeetInTheCloudTerminal:
					return GlobalPayments.GlobalPaymentsV2.DisplayName;
				default:
					return ProcessorV1;
			}
		}

		private static CreditCardSource? GetSource(string processor,bool isAch) {
			switch(processor) {
				case ProcessorPayConnect:
					return CreditCardSource.PayConnect;
				case ProcessorPaySimple:
					return isAch ? CreditCardSource.PaySimpleACH : CreditCardSource.PaySimple;
				case ProcessorXCharge:
					return CreditCardSource.XServer;
				case ProcessorXWeb:
					return CreditCardSource.XWeb;
				case ProcessorV1:
					return CreditCardSource.EdgeExpressRCM;
			}
			return processor==GlobalPayments.GlobalPaymentsV2.DisplayName ? CreditCardSource.MeetInTheCloudTerminal : (CreditCardSource?)null;
		}

		///<summary>What the processor calls its number in the Audit Trail (FormPayment.LogCardCharge writes the same).</summary>
		private string GetReference() {
			string label=Source==CreditCardSource.PayConnect ? "reference number" : Source==CreditCardSource.PaySimple || Source==CreditCardSource.PaySimpleACH ? "payment" : "transaction";
			return (Number=="" ? "" : ", "+label+" "+Number)+(NumberOriginal=="" || NumberOriginal==Number ? "" : ", of "+NumberOriginal)+(Source==CreditCardSource.PaySimpleACH ? ", "+BANK_ACCOUNT : "");
		}

		private string GetStart() {
			return Processor+" approved a card "+Kind+" of "+Amount.ToString("c")+GetReference()+". ";
		}

		///<summary>The Audit Trail's line, written before the payment is stored. A line that ends in "Recorded: ..." follows when it is.</summary>
		public string GetLogText() {
			return GetStart()+(IsInsurers ? ENDING_INSURER : IsOfPayment ? "The "+(Kind==KindVoid ? KindVoid : KindRefund)+" of "+RecordReferenceText.Of(RecordKind.Payment,PayNum)+" is being saved." : ENDING_SAVING);
		}

		///<summary>The Audit Trail's line when it is stored (FormPayment.LogCardCharge writes the same).</summary>
		public string GetStoredText(long payNum) {
			return GetStart()+"Recorded: "+RecordReferenceText.Of(RecordKind.Payment,payNum)+".";
		}

		///<summary>The Audit Trail's line when a user says that this one needs no payment any more.</summary>
		public string GetSettledText() {
			return GetStart()+ENDING_SETTLED;
		}

		///<summary>What staff read, with the number to look it up by.</summary>
		public string GetUserText() {
			string kind=Kind==KindVoid ? Lans.g("CardApproval","voided a card transaction of") : Kind==KindRefund ? Lans.g("CardApproval","approved a card refund of") : Lans.g("CardApproval","approved a card sale of");
			return Processor+" "+kind+" "+Amount.ToString("c")+", "+DateTimeApproved.ToShortDateString()+" "+DateTimeApproved.ToShortTimeString()
				+(Number=="" ? "" : ", "+Lans.g("CardApproval","number")+" "+Number)+".";
		}

		///<summary>An answer with the number behind the processor's own label, for an approval whose real answer is not there (any more).</summary>
		private string MakeAnswer() {
			string amount=Amount.ToString("c");
			switch(Source) {
				case CreditCardSource.PayConnect:
					return "Transaction Type: "+(Kind==KindSale ? "SALE" : Kind==KindRefund ? "RETURN" : "VOID")+"\r\nAmount: "+amount+"\r\nRef Number: "+Number;
				case CreditCardSource.PaySimple:
				case CreditCardSource.PaySimpleACH:
					return "Transaction Type: "+(Kind==KindSale ? "SALE" : Kind==KindRefund ? "RETURN" : "VOID")+"\r\nAmount: "+amount+"\r\nPaySimple Transaction Number: "+Number;
				case CreditCardSource.XServer:
					return "TYPE="+(Kind==KindSale ? "Purchase" : Kind==KindRefund ? "Return" : "Void")+"\r\nXCTRANSACTIONID="+Number+"\r\nAPPROVEDAMOUNT="+Amount.ToString("F2",CultureInfo.InvariantCulture);
				case CreditCardSource.MeetInTheCloudTerminal:
					return "Transaction Type: "+(Kind==KindSale ? "Sale" : Kind==KindRefund ? "Refund" : "Void")+"\r\nAmount: "+amount+"\r\n"+GlobalPayments.GlobalPaymentsV2.NoteLabelTransaction+": "+Number;
				default:
					return "TRANSACTIONTYPE: "+(Kind==KindSale ? "CreditSale" : Kind==KindRefund ? "CreditReturn" : "CreditVoid")+"\r\nTRANSACTIONID: "+Number+"\r\nAPPROVEDAMOUNT: "
						+Amount.ToString("F2",CultureInfo.InvariantCulture);
			}
		}

		///<summary>Writes the approval into the Audit Trail and the program's log, once; tries again when it is called again after a failure. Never throws: a payment that can be stored is stored without
		///the line.</summary>
		public void Write() {
			if(_isWritten) {
				return;
			}
			WriteToLogFile(GetLogText());
			_isWritten=TryWriteTerminalLine(PatNum,GetLogText(),PayNum);
		}

		///<summary>A line of a card transaction in the Audit Trail; in the program's log when it can't be written there. False then. Never throws: the money has moved.</summary>
		public static bool TryWriteTerminalLine(long patNum,string text,long payNum=0) {
			try {
				SecurityLogs.MakeLogEntry(EnumPermType.CreditCardTerminal,patNum,text,payNum,DateTime.MinValue);
				return true;
			}
			catch(Exception ex) {
				WriteToLogFile("Not in the Audit Trail ("+ex.GetType().Name+"), patient "+patNum+": "+text);
				return false;
			}
		}

		///<summary>IDs, numbers and amounts only. A log that can't be written stops nothing.</summary>
		public static void WriteToLogFile(string text) {
			try {
				Logger.WriteLine(text,LOG_FOLDER);
			}
			catch(Exception ex) {
				ex.DoNothing();//the screen still says it
			}
		}

		#region From the Audit Trail
		private sealed class LogLine {
			public CardApproval Approval=null!;
			public string Ending="";
		}

		///<summary>Null for any other line.</summary>
		private static LogLine? Parse(string text,long patNum,long payNum,DateTime dateTime) {
			if(GlobalPayments.GlobalPaymentsV2.TryParseLogText(text,out string kindV2,out decimal amountV2,out string numberV2)) {//its window writes the line itself; without a payment it is not of Edit Payment
				return payNum==0 ? null : new LogLine { Ending=ENDING_SAVING,Approval=new CardApproval(CreditCardSource.MeetInTheCloudTerminal,kindV2,amountV2,numberV2,patNum,payNum,isOfPayment:kindV2==KindVoid,
					isWritten:true) { DateTimeApproved=dateTime } };
			}
			Match match=_regexLine.Match(text);
			if(!match.Success) {
				return null;
			}
			CreditCardSource? creditCardSource=GetSource(match.Groups["processor"].Value,match.Groups["ach"].Success);
			if(creditCardSource==null || !decimal.TryParse(match.Groups["amount"].Value,NumberStyles.Currency,CultureInfo.CurrentCulture,out decimal amount)) {
				return null;
			}
			string ending=match.Groups["ending"].Value;
			return new LogLine { Ending=ending,Approval=new CardApproval(creditCardSource.Value,match.Groups["kind"].Value,amount,match.Groups["number"].Value,patNum,payNum,
				isOfPayment:ending.EndsWith(" is being saved.",StringComparison.Ordinal) && ending!=ENDING_SAVING,numberOriginal:match.Groups["original"].Value,isInsurers:ending==ENDING_INSURER,isWritten:true)
				{ DateTimeApproved=dateTime } };
		}

		///<summary>The approvals among these lines of one patient's Audit Trail, oldest first, that no payment has: no payment with the number, no line that says it was stored or taken care of, and no
		///refund or void of it since. They are matched by the card company's number, never by amount and day.</summary>
		public static List<CardApproval> FindOpen(long patNum,IEnumerable<(DateTime DateTimeLog,string Text,long PayNum)> listLogs,IEnumerable<Payment> listPayments) {
			List<LogLine> listLines=listLogs.Select(x => Parse(x.Text,patNum,x.PayNum,x.DateTimeLog)).OfType<LogLine>().ToList();
			List<Payment> listPaymentsAll=listPayments.ToList();
			List<CardApproval> listOpen=new List<CardApproval>();
			for(int i=0;i<listLines.Count;i++) {
				CardApproval cardApproval=listLines[i].Approval;
				if(!listLines[i].Ending.EndsWith(" is being saved.",StringComparison.Ordinal) || cardApproval.IsInsurers) {
					continue;
				}
				if(listLines.Skip(i+1).Any(x => cardApproval.IsClosedBy(x)) || listPaymentsAll.Any(x => cardApproval.IsStoredAs(x,listPaymentsAll.Find(y => cardApproval.IsOfPayment && y.PayNum==cardApproval.PayNum))) || listOpen.Any(x => x.Number!="" && x.Number==cardApproval.Number && x.Kind==cardApproval.Kind)) {
					continue;
				}
				listOpen.Add(cardApproval);
			}
			return listOpen;
		}

		private bool IsClosedBy(LogLine logLine) {
			bool isRecorded=!logLine.Ending.EndsWith(" is being saved.",StringComparison.Ordinal);
			CardApproval other=logLine.Approval;
			if(other.Processor!=Processor) {
				return false;
			}
			if(Number=="") {//the answer had no number: the line that follows with the same kind, amount and payment is its own
				return isRecorded && other.Number=="" && other.Kind==Kind && other.Amount==Amount;
			}
			if(isRecorded && other.Number==Number && other.Kind==Kind) {
				return true;
			}
			bool isGivingBack=other.Kind==KindVoid || (other.Kind==KindRefund && Kind==KindSale);
			return isGivingBack && Kind!=KindVoid && (other.NumberOriginal==Number || other.Number==Number);
		}

		///<summary>The payment has this transaction: its note or its own number names it, and money moved the same way. paymentGivenBack: the one that is voided, null when it isn't known. amtVoid: what the
		///void is stored as, when that is not the amount approved.</summary>
		private bool IsStoredAs(Payment payment,Payment? paymentGivenBack=null,double amtVoid=0) {
			if(Number=="" || (IsOfPayment && payment.PayNum==PayNum) || payment.PayNum==paymentGivenBack?.PayNum) {
				return false;
			}
			if(Kind==KindVoid && !IsOfVoid(payment,paymentGivenBack,amtVoid)) {
				return false;
			}
			if(Kind==KindSale ? payment.PayAmt<0 : Kind==KindRefund && payment.PayAmt>0) {
				return false;
			}
			return payment.ExternalId==Number
				|| Regex.IsMatch(payment.PayNote??"","(?<![A-Za-z0-9_-])"+Regex.Escape(Number)+"(?![A-Za-z0-9_-])",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
		}

		///<summary>The number alone doesn't tell a void: some companies answer it with the number of the sale itself, which the sale's payment and a refund of a part have too. So the whole amount went the
		///other way.</summary>
		private bool IsOfVoid(Payment payment,Payment? paymentGivenBack,double amtVoid) {
			decimal amount=(decimal)Math.Abs(payment.PayAmt);
			if(amount!=Amount && amount!=(decimal)Math.Abs(amtVoid) && (paymentGivenBack==null || amount!=(decimal)Math.Abs(paymentGivenBack.PayAmt))) {
				return false;
			}
			return paymentGivenBack!=null && paymentGivenBack.PayAmt<0 ? payment.PayAmt>0 : payment.PayAmt<0;
		}

		///<summary>The approvals of the patient's cards of the last DAYS_OFFERED days that no payment has: the window was left open, or the program ended, before the payment was stored. Throws when the
		///database can't say, so that nobody takes no answer for none. Version 0.5.3 and older never wrote the payment (FKey) with Global Payments V2's line and wrote the other companies' only once the
		///payment was stored, so nothing of theirs is offered.</summary>
		public static List<CardApproval> GetOpen(long patNum) {
			if(patNum==0) {
				return new List<CardApproval>();
			}
			DateTime dateFrom=DateTime.Today.AddDays(-DAYS_OFFERED);
			List<(DateTime,string,long)> listLogs=SecurityLogs.GetForPatSince(patNum,EnumPermType.CreditCardTerminal,dateFrom).ConvertAll(x => (x.LogDateTime,x.LogText,x.FKey));
			List<CardApproval> listCardApprovals=listLogs.Select(x => Parse(x.Item2,patNum,x.Item3,x.Item1)).OfType<LogLine>().Select(x => x.Approval).ToList();
			if(listCardApprovals.Count==0) {
				return new List<CardApproval>();//no card was run
			}
			List<Payment> listPayments=Payments.GetForPatChangedSince(patNum,dateFrom);
			foreach(long payNum in listCardApprovals.Where(x => x.IsOfPayment).Select(x => x.PayNum).Distinct().Where(x => !listPayments.Any(y => y.PayNum==x)).ToList()) {//what is voided can be older
				Payment? payment=Payments.GetPayment(payNum);
				if(payment!=null) {
					listPayments.Add(payment);
				}
			}
			return FindOpen(patNum,listLogs,listPayments);
		}

		///<summary>The payment that has this transaction, 0 for none: what an earlier try has stored of it. For a void: the payment that it gives back when the caller has it, and the amount it is stored
		///as.</summary>
		public long GetPayNumStored(Payment? paymentGivenBack=null,double amtVoid=0) {
			if(Number=="") {
				return 0;
			}
			if(paymentGivenBack==null && Kind==KindVoid && IsOfPayment) {
				paymentGivenBack=Payments.GetPayment(PayNum);
			}
			return Payments.GetForPatChangedSince(PatNum,DateTimeApproved.Date).FirstOrDefault(x => IsStoredAs(x,paymentGivenBack,amtVoid))?.PayNum??0;
		}
		#endregion From the Audit Trail
	}

	///<summary>The card company approved the transaction, and it could not be stored. The message says so; ActionStore stores it.</summary>
	public sealed class CardNotStoredException:ODException {
		public CardApproval Approval { get; }
		public Action ActionStore { get; }
		public XWebResponse XWebResponseCur { get; }

		public CardNotStoredException(CardApproval cardApproval,XWebResponse xWebResponse,Action actionStore,Exception exception):base(cardApproval.GetUserText(),exception) {
			Approval=cardApproval;
			XWebResponseCur=xWebResponse;
			ActionStore=actionStore;
		}
	}
}
