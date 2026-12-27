// A card transaction that was sent and whose result is not known (BUGS-LEDGER; docs/specs/api-ledger.md, 4.2): it is neither a payment nor a decline until a person has looked at the
// processor. What the Audit Trail, the payment's note and staff are told is made here, the same for every processor. Never a card number, a token or a processor's own message in the log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBase;

namespace OpenPmsDentalBusiness.VendorDirect {
	///<summary>A card transaction without a known result.</summary>
	public sealed class CardChargeDoubt {
		///<summary>As staff know it: PayConnect, PaySimple, X-Charge, Global Payments V1.</summary>
		public string Processor { get; }
		///<summary>What was asked: sale, authorization, refund, void.</summary>
		public string Transaction { get; }
		public decimal Amount { get; }
		///<summary>The terminal, or the computer it is on; "" without one.</summary>
		public string Terminal { get; }
		///<summary>What the processor can find it by, with its kind: "invoice number OPMS-1"; "" when there is nothing.</summary>
		public string Reference { get; }
		///<summary>The words the processor's window has for it, for staff only; may be "".</summary>
		public string Message { get; }

		public CardChargeDoubt(string processor,string transaction,decimal amount,string? terminal,string? reference,string? message) {
			Processor=processor;
			Transaction=transaction;
			Amount=amount;
			Terminal=terminal??"";
			Reference=reference??"";
			Message=message??"";
		}

		///<summary>For the Audit Trail and the payment's note: processor, amount, terminal and reference.</summary>
		public string GetLogText() {
			List<string> listParts=new List<string> { Processor+" gave no result for a card "+Transaction+" of "+Amount.ToString("c") };
			if(Terminal!="") {
				listParts.Add("terminal "+Terminal);
			}
			if(Reference!="") {
				listParts.Add(Reference);
			}
			return string.Join(", ",listParts)+". It may or may not have gone through.";
		}

		///<summary>What staff read when it happens.</summary>
		public string GetUserText() {
			string text=Message=="" ? GetLogText() : Message;
			return text+"\r\n\r\n"+Lans.g("CardChargeDoubt","Check with")+" "+Processor+" "+Lans.g("CardChargeDoubt","before you run the card again. If it went through, save this payment. "
				+"If it did not, close this window without saving.");
		}

		///<summary>The question before another card transaction in the same window.</summary>
		public string GetAskAgainText() {
			return GetLogText()+"\r\n\r\n"+Lans.g("CardChargeDoubt","The card may be charged twice. Did you check with")+" "+Processor
				+", "+Lans.g("CardChargeDoubt","and do you want to run a card again?");
		}
	}

	///<summary>The Audit Trail line of every card transaction with a known answer (ANS-LEDGER; owner, 2026-12-23): an approved one is on its payment at once, a declined one leaves no
	///payment, so this line is where the try stays visible.</summary>
	public static class CardTransactionLog {
		public static string GetApproved(string processor,string transaction,decimal amount,string? reference,string payment) {
			return processor+" approved a card "+transaction+" of "+amount.ToString("c")+GetReference(reference)+". Recorded: "+payment+".";
		}

		public static string GetNotApproved(string processor,string transaction,decimal amount,string? reference) {
			return processor+" did not approve a card "+transaction+" of "+amount.ToString("c")+GetReference(reference)+".";
		}

		private static string GetReference(string? reference) {
			return string.IsNullOrEmpty(reference) ? "" : ", "+reference;
		}
	}

	///<summary>What PayConnect charged: its answer to the charge, and its status read afterwards when that could be read.</summary>
	public sealed class PayConnect2Charge {
		public string CardLast4 { get; private set; }="";
		public decimal Amount { get; private set; }
		public decimal AmountSurcharged { get; private set; }

		///<summary>From the status when there is one, else from an approved answer: an approval stays one when only the status that follows it cannot be read. Null when neither says
		///what happened.</summary>
		public static PayConnect2Charge? Get(PayConnectResponse payConnectResponse,PayConnect2.PayConnect2Response? payConnect2ResponseStatus) {
			PayConnect2.GetStatusResponse? getStatusResponse=payConnect2ResponseStatus==null || payConnect2ResponseStatus.ResponseType==PayConnect2.ResponseType.Error
				? null : payConnect2ResponseStatus.GetStatusResponse;
			if(getStatusResponse!=null) {
				return new PayConnect2Charge {
					CardLast4=getStatusResponse.PaymentMethod?.CardPaymentMethod?.CardLast4Digits??"",
					Amount=(decimal)getStatusResponse.Amount/100,
					AmountSurcharged=(decimal)getStatusResponse.AmountSurcharged/100,
				};
			}
			if(payConnectResponse.StatusCode!="0") {
				return null;
			}
			return new PayConnect2Charge { CardLast4=payConnectResponse.CardNumber??"",Amount=payConnectResponse.Amount,AmountSurcharged=payConnectResponse.AmountSurcharged };
		}
	}

	///<summary>The transaction to void or refund, read from what the processor answered, or out of a payment's note.</summary>
	public sealed class CardTransactionToVoid {
		///<summary>PayConnect's reference number.</summary>
		public string RefNum { get; private set; }="";
		///<summary>X-Charge's or Global Payments V1's transaction number.</summary>
		public string TransactionId { get; private set; }="";
		public string PaySimplePaymentId { get; private set; }="";
		public string GlobalPaymentsV2Id { get; private set; }="";
		public string Amount { get; private set; }="";
		public bool IsDebit { get; private set; }
		public bool IsEdgeExpress { get; private set; }
		///<summary>The note names more than one transaction that could be meant, or a number that is masked: nothing may be voided by itself.</summary>
		public bool IsUnclear { get; private set; }
		///<summary>As the processor names it: AUTH, CreditSale, Purchase; "" when the answer does not say.</summary>
		private string _type="";

		///<summary>Whichever number the answer has.</summary>
		public string Number {
			get { return RefNum!="" ? RefNum : TransactionId!="" ? TransactionId : PaySimplePaymentId!="" ? PaySimplePaymentId : GlobalPaymentsV2Id; }
		}

		///<summary>answer is the note one answer of the processor makes, before staff can edit it.</summary>
		public static CardTransactionToVoid Parse(string? answer) {
			return Parse(answer,(classType,label) => Lans.g(classType,label));
		}

		internal static CardTransactionToVoid Parse(string? answer,Func<string,string,string> translate) {
			List<CardTransactionToVoid> listAnswers=GetAnswers(answer,translate);
			return listAnswers.LastOrDefault(x => x.Number!="")??listAnswers.LastOrDefault()??new CardTransactionToVoid();
		}

		///<summary>A stored note, which may hold several answers (docs/specs/api-ledger.md, section 9, number 78). An authorization gives way to a charge behind it, which completes it. Of two different
		///numbers that are left none is taken: which one is to be voided would be a guess. The amount is that of the answer whose number is taken.</summary>
		public static CardTransactionToVoid ParseNote(string? note) {
			return ParseNote(note,(classType,label) => Lans.g(classType,label));
		}

		internal static CardTransactionToVoid ParseNote(string? note,Func<string,string,string> translate) {
			List<CardTransactionToVoid> listAnswers=GetAnswers(note,translate).FindAll(x => x.Number!="");
			//Only a type that is given, and that charges the card, completes an authorization: not a void, a refund or an adjustment.
			listAnswers=listAnswers.Where((x,i) => !CardNote.IsAuthorization(x._type) || !listAnswers.Skip(i+1).Any(y => CardNote.IsCharge(y._type,translate))).ToList();
			if(listAnswers.Count==0) {
				return new CardTransactionToVoid();
			}
			if(listAnswers.Any(x => CardNumberMask.GetIsMasked(x.Number)) || listAnswers.Select(x => x.Number).Distinct(StringComparer.Ordinal).Count()>1) {
				return new CardTransactionToVoid { IsUnclear=true };
			}
			return listAnswers[listAnswers.Count-1];
		}

		///<summary>The transaction with a number that is known from elsewhere than the note; the rest as the note has it.</summary>
		public static CardTransactionToVoid Make(CreditCardSource creditCardSource,string number,CardTransactionToVoid cardTransactionOfNote) {
			CardTransactionToVoid cardTransactionToVoid=new CardTransactionToVoid { Amount=cardTransactionOfNote.Amount,IsDebit=cardTransactionOfNote.IsDebit };
			switch(creditCardSource) {
				case CreditCardSource.PayConnect:
				case CreditCardSource.PayConnectPortal:
				case CreditCardSource.PayConnectPaymentPortal:
				case CreditCardSource.PayConnectPaymentPortalGuest:
					cardTransactionToVoid.RefNum=number;
					break;
				case CreditCardSource.PaySimple:
				case CreditCardSource.PaySimpleACH:
				case CreditCardSource.PaySimplePaymentPortal:
				case CreditCardSource.PaySimplePaymentPortalGuest:
				case CreditCardSource.PaySimplePaymentPortalACH:
					cardTransactionToVoid.PaySimplePaymentId=number;
					break;
				case CreditCardSource.XServer:
				case CreditCardSource.XServerPayConnect:
					cardTransactionToVoid.TransactionId=number;
					break;
				case CreditCardSource.EdgeExpressRCM:
				case CreditCardSource.EdgeExpressCNP:
				case CreditCardSource.EdgeExpressPaymentPortal:
				case CreditCardSource.EdgeExpressPaymentPortalGuest:
					cardTransactionToVoid.TransactionId=number;
					cardTransactionToVoid.IsEdgeExpress=true;
					break;
				case CreditCardSource.MeetInTheCloudTerminal:
					cardTransactionToVoid.GlobalPaymentsV2Id=number;
					break;
				default:
					return cardTransactionOfNote;
			}
			return cardTransactionToVoid;
		}

		///<summary>Of several transactions of one payment, each with its type, the numbers that could be voided: as ParseNote, an authorization gives way to a charge behind it.</summary>
		public static List<string> GetNumbersToVoid(IEnumerable<(string Type,string Number)> listTransactions) {
			List<(string Type,string Number)> listWithNumber=listTransactions.Where(x => !string.IsNullOrWhiteSpace(x.Number)).ToList();
			return listWithNumber.Where((x,i) => !CardNote.IsAuthorization(x.Type) || !listWithNumber.Skip(i+1).Any(y => CardNote.IsCharge(y.Type,(classType,label) => label))).Select(x => x.Number.Trim())
				.Distinct(StringComparer.Ordinal).ToList();
		}

		///<summary>The answers in a text, in their order: a new one begins with a line that the one before has already.</summary>
		private static List<CardTransactionToVoid> GetAnswers(string? text,Func<string,string,string> translate) {
			List<CardTransactionToVoid> listAnswers=new List<CardTransactionToVoid>();
			CardTransactionToVoid answer=new CardTransactionToVoid();
			void begin(bool isThere) {
				if(isThere || listAnswers.Count==0) {
					answer=new CardTransactionToVoid();
					listAnswers.Add(answer);
				}
			}
			string[] arrayLabelsAmount=CardNote.GetLabels(translate,("","Amount"),("FormPayment","Amount"),("PaySimple","Amount"),("GlobalPayments","Amount"),("XWebResponse","Amount:"),("PayConnectResponseWeb","Amount:"),
				("PayConnectResponseWeb","Amount"));
			string[] arrayLabelsRefNum=CardNote.GetLabels(translate,("","Ref Number"),("FormPayment","Ref Number"),("FormPayment","\r\nRef Number: "),("PayConnectResponseWeb","Ref Number"));
			string[] arrayLabelsTransactionId=CardNote.GetLabels(translate,("","TRANSACTIONID"),("","Transaction ID"),("XWebResponse","Transaction ID:"),("PayConnectResponseWeb","Transaction ID:"));
			string[] arrayLabelsPaySimple=CardNote.GetLabels(translate,("","PaySimple Transaction Number"),("PaySimple","PaySimple Transaction Number"));
			string[] arrayLabelsV2={ GlobalPayments.GlobalPaymentsV2.NoteLabelTransaction };
			foreach(string line in (text??"").Replace("\r\n","\n").Replace("\r","\n").Split('\n',StringSplitOptions.RemoveEmptyEntries)) {
				if(CardNote.TryGetType(line,translate,out string type)) {
					begin(answer._type!="" || answer.Number!="");
					answer._type=type;
					answer.IsDebit=line=="TYPE=Debit Purchase";
				}
				else if(TryGetValue(line,": ",arrayLabelsAmount,out string amount) || TryGetValue(line,"=",new[] { "APPROVEDAMOUNT" },out amount) || TryGetValue(line,": ",new[] { "APPROVEDAMOUNT" },out amount)) {
					begin(answer.Amount!="");
					answer.Amount=amount;
				}
				else if(TryGetValue(line,": ",arrayLabelsRefNum,out string refNum)) {
					begin(answer.Number!="");
					answer.RefNum=refNum;
				}
				else if(TryGetValue(line,"=",new[] { "XCTRANSACTIONID" },out string transactionIdXCharge)) {
					begin(answer.Number!="");
					answer.TransactionId=transactionIdXCharge;
				}
				else if(TryGetValue(line,": ",arrayLabelsTransactionId,out string transactionId)) {//Global Payments V1: the terminal's, the web page's
					begin(answer.Number!="");
					answer.TransactionId=transactionId;
					answer.IsEdgeExpress=true;
				}
				else if(TryGetValue(line,": ",arrayLabelsPaySimple,out string paySimplePaymentId)) {
					begin(answer.Number!="");
					answer.PaySimplePaymentId=paySimplePaymentId;
				}
				else if(TryGetValue(line,": ",arrayLabelsV2,out string globalPaymentsV2Id)) {
					begin(answer.Number!="");
					answer.GlobalPaymentsV2Id=globalPaymentsV2Id;
				}
			}
			return listAnswers;
		}

		private static bool TryGetValue(string line,string separator,string[] arrayLabels,out string value) {
			string? label=Array.Find(arrayLabels,x => line.StartsWith(x+separator,StringComparison.Ordinal));
			value=label==null ? "" : line.Substring(label.Length+separator.Length).Trim();
			return label!=null;
		}
	}

	///<summary>What a payment's note says of its card transactions, as the processors' answers make it.</summary>
	public static class CardNote {
		private static readonly string[] _arrayTypesUndoing={ "void","return","refund","adjust" };

		///<summary>These labels in English ("" for the class) and in the user's language, without a colon behind them.</summary>
		internal static string[] GetLabels(Func<string,string,string> translate,params (string ClassType,string Text)[] arrayLabels) {
			return arrayLabels.Select(x => (x.ClassType=="" ? x.Text : translate(x.ClassType,x.Text)).Trim().TrimEnd(':').Trim()).Where(x => x!="").Distinct().ToArray();
		}

		///<summary>The type of a transaction when the line gives it: "Transaction Type: AUTH" (PayConnect, PaySimple, Global Payments V2), "TRANSACTIONTYPE: CreditAuth" (Global Payments V1's terminal),
		///"TYPE=Purchase" (X-Charge), "TRANS TYPE=SALE" (recurring charges). The label may be in the user's language.</summary>
		internal static bool TryGetType(string line,Func<string,string,string> translate,out string type) {
			string[] arrayLabels=GetLabels(translate,("","Transaction Type"),("","TRANSACTIONTYPE"),("FormPayment","Transaction Type"),("PayConnectResponseWeb","Transaction Type"),("PaySimple","Transaction Type"),
				("GlobalPayments","Transaction Type"),("EdgeExpress","TRANSACTIONTYPE:"));
			string text=line.TrimStart();
			string? start=Array.Find(new[] { "TYPE=","TRANS TYPE=" },x => text.StartsWith(x,StringComparison.OrdinalIgnoreCase))
				??arrayLabels.Select(x => x+":").FirstOrDefault(x => text.StartsWith(x,StringComparison.OrdinalIgnoreCase));
			type=start==null ? "" : text.Substring(start.Length).Trim();
			return start!=null;
		}

		///<summary>No money has moved yet.</summary>
		internal static bool IsAuthorization(string type) {
			return type.Contains("auth",StringComparison.OrdinalIgnoreCase);
		}

		///<summary>The type is given and takes money: a sale, or the force that completes an authorization. Global Payments V2 writes it in the user's language.</summary>
		internal static bool IsCharge(string type,Func<string,string,string> translate) {
			return type!="" && !IsAuthorization(type) && !_arrayTypesUndoing.Any(x => type.Contains(x,StringComparison.OrdinalIgnoreCase))
				&& type!=translate("GlobalPayments","Void") && type!=translate("GlobalPayments","Refund");
		}

		///<summary>True when every transaction the note names is an authorization: no money has moved yet, and the charge that follows completes the same payment. False when the note names none.</summary>
		public static bool IsAuthorizationOnly(string? note) {
			return IsAuthorizationOnly(note,(classType,label) => Lans.g(classType,label));
		}

		internal static bool IsAuthorizationOnly(string? note,Func<string,string,string> translate) {
			List<string> listTypes=new List<string>();
			foreach(string line in (note??"").Split('\r','\n')) {
				if(TryGetType(line,translate,out string type)) {
					listTypes.Add(type);
				}
			}
			return listTypes.Count>0 && listTypes.All(IsAuthorization);
		}

		///<summary>The labels before a processor's own number in a payment's note, as this program and Open Dental's have written them: a void or a refund reads the number back. PaySimple's
		///"PaySimple Transaction Number" ends in one of them.</summary>
		private const string _labelsNumbers="(?:XC)?TRANSACTIONID|Transaction (?:ID|Number)|Ref(?:erence)? (?:Number|ID)|Auth Code|APPROVALCODE|Global Payments V2 transaction|(?:Invoice|Order) (?:Number|ID)"
			+"|Terminal command";
		///<summary>The fields of Global Payments V1's terminal in a note (EdgeExpress.RcmResponse.GetPayNote), less the account and those that name a card or its expiration. A closed list, the OpenPMS API's
		///too: staff type "VISA: ..." and "CC: ..." in capitals as well.</summary>
		public const string FieldsGlobalPaymentsV1="APPROVALCODE|APPROVEDAMOUNT|BATCHAMOUNT|BATCHNO|DATE_TIME|ENTRYTYPE|HOSTRESPONSECODE|HOSTRESPONSEDESCRIPTION|LANGUAGE|RESPONSE|RESULT|RESULTMSG|TRANSACTIONID";
		///<summary>A line that a processor's terminal wrote: "NAME=value" (X-Charge), all but its account line, and one of the fields above.</summary>
		private static readonly Regex _regexLines=new Regex("(?<![^\\r\\n])(?:(?!ACCOUNT=)[A-Z][A-Z0-9_]*=|(?:"+FieldsGlobalPaymentsV1+"): )[^\\r\\n]*",RegexOptions.CultureInvariant,CardNumberMask.TimeMax);
		private static readonly Regex _regexNumbers=GetRegexNumbers(_labelsNumbers);
		///<summary>Those labels that are written in the user's language, with the class that writes them.</summary>
		private static readonly (string ClassType,string Text)[] _arrayLabelsTranslated={ ("FormPayment","Ref Number"),("FormPayment","\r\nRef Number: "),("FormPayment","Auth Code"),
			("PayConnectResponseWeb","Ref Number"),("PayConnectResponseWeb","Auth Code"),("PayConnectResponseWeb","Transaction ID:"),("XWebResponse","Transaction ID:"),
			("PaySimple","PaySimple Transaction Number"),("PaySimple","Auth Code"),("GlobalPayments","Auth Code"),("GlobalPayments","Terminal command") };
		///<summary>What a person typed stands behind it in the notes of a processor's web page.</summary>
		private const string LABEL_TYPED="Note:";

		private static Regex GetRegexNumbers(string labels) {
			return new Regex("(?<![A-Za-z0-9_])(?:"+labels+")[ \\t]*[:=]?[ \\t]*[^\\s,]+",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,CardNumberMask.TimeMax);
		}

		///<summary>A note that staff type into (a payment's, an insurance payment's, a saved card's), with every whole card number in it masked and its security code too (CardNumberMask.MaskText).
		///A processor's own numbers stay: arrayNumbers, which the rows of the payment have, and what stands behind a processor's label or in a processor's line, if it stood there in textKnown already:
		///the note as it was stored, and what a card run has written into it since. A number that staff type behind such a label is masked like any other.</summary>
		public static string WithoutCardNumbers(string? text,string? textKnown,params string?[] arrayNumbers) {
			return WithoutCardNumbers(text,textKnown,arrayNumbers,(classType,label) => Lans.g(classType,label));
		}

		///<summary>translate gives a class's text in the user's language.</summary>
		internal static string WithoutCardNumbers(string? text,string? textKnown,string?[] arrayNumbers,Func<string,string,string> translate) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			return CardNumberMask.Check(() => Mask(text,textKnown,arrayNumbers,translate));
		}

		private static string Mask(string text,string? textKnown,string?[] arrayNumbers,Func<string,string,string> translate) {
			HashSet<string> setKnown=new HashSet<string>(GetProcessorsPlaces(textKnown??"",translate).Select(x => textKnown!.Substring(x.First,x.Length)),StringComparer.Ordinal);
			return CardNumberMask.MaskText(text,GetProcessorsPlaces(text,translate).Where(x => setKnown.Contains(text.Substring(x.First,x.Length))),arrayNumbers);
		}

		///<summary>Where the text has a processor's line or a number behind a processor's label; not in a line that begins with "Note:".</summary>
		private static List<(int First,int Length)> GetProcessorsPlaces(string text,Func<string,string,string> translate) {
			List<Regex> listRegexes=new List<Regex> { _regexLines,_regexNumbers };
			List<string> listTranslated=_arrayLabelsTranslated.Select(x => (x.Text,Translated:translate(x.ClassType,x.Text))).Where(x => x.Text!=x.Translated).Select(x => x.Translated.Trim().TrimEnd(':').Trim())
				.Where(x => x!="").Distinct().ToList();
			if(listTranslated.Count>0) {
				listRegexes.Add(GetRegexNumbers(string.Join("|",listTranslated.Select(Regex.Escape))));
			}
			string[] arrayLabelsTyped={ LABEL_TYPED,translate("XWebResponse",LABEL_TYPED),translate("PayConnectResponseWeb",LABEL_TYPED) };
			bool isTyped(int position) {
				int start=position==0 ? 0 : text.LastIndexOfAny(new[] { '\r','\n' },position-1)+1;
				return arrayLabelsTyped.Any(x => string.CompareOrdinal(text,start,x,0,x.Length)==0);
			}
			return listRegexes.SelectMany(x => x.Matches(text)).Where(x => !isTyped(x.Index)).Select(x => (x.Index,x.Length)).ToList();
		}

		///<summary>A payment's note or a receipt without a whole card number, on an account line (also a receipt's "Account....") or anywhere else (WithoutCardNumbers), and without a saved card's token
		///(X-Charge's, PaySimple's). Everything else stays, the line ends too. textKnown and arrayNumbers as in WithoutCardNumbers.</summary>
		public static string WithoutCardData(string? text,string? textKnown,params string?[] arrayNumbers) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			return CardNumberMask.Check(() => WithoutTokens(text,textKnown,arrayNumbers));
		}

		private static string WithoutTokens(string text,string? textKnown,string?[] arrayNumbers) {
			string[] arrayLines=text.Split('\n');
			for(int i=0;i<arrayLines.Length;i++) {
				string end=arrayLines[i].EndsWith('\r') ? "\r" : "";
				string line=CardNumberMask.MaskLine(arrayLines[i].Substring(0,arrayLines[i].Length-end.Length));
				Match match=Regex.Match(line,@"^(\s*account\W*)(\d.*)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,CardNumberMask.TimeMax);
				if(match.Success && CardNumberMask.GetIsNumberToMask(match.Groups[2].Value)) {
					line=match.Groups[1].Value+CardNumberMask.Mask(match.Groups[2].Value);
				}
				arrayLines[i]=Regex.Replace(line,@"^(\s*(?:XCACCOUNTID=|PaySimple Account ID: *))\S.*$","$1"+CardNumberMask.Removed,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,CardNumberMask.TimeMax)+end;
			}
			return WithoutCardNumbers(string.Join("\n",arrayLines),textKnown,arrayNumbers);
		}
	}

	///<summary>What X-Charge says about a card it was asked to forget or a transaction it was asked to void.</summary>
	public static class XChargeAnswer {
		///<summary>True when the lines of a result file say the card is gone from X-Charge: done, or never there. No clear answer is not one.</summary>
		public static bool IsAliasGone(IEnumerable<string> listLines) {
			foreach(string line in listLines) {
				if(line=="RESULT=SUCCESS" || (line.StartsWith("DESCRIPTION",StringComparison.Ordinal) && line.Contains("Alias does not exist"))) {
					return true;
				}
			}
			return false;
		}
	}
}
