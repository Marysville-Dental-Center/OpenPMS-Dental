// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md): a save stopped before its payment, adjustment or saved card was there, and the same user then entered one for the same patient by another
// request. The OpenPMS API can't know whether it is the same one: it asks (409 entered_since), and a person answers. What it names, the question in words, and the answer "the same one".
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public enum EnteredKind {
		Payment,
		Adjustment,
		CreditCard,
	}

	///<summary>The one that was entered since, and the save that it may be. Immutable.</summary>
	public sealed class EnteredSince {
		private static readonly Regex _regex=new Regex(@"\A/(payments|adjustments|creditcards)/([0-9]{1,18})\z",RegexOptions.CultureInvariant);
		public EnteredKind Kind { get; }
		///<summary>The number of the payment, adjustment or saved card.</summary>
		public long Num { get; }
		public long LedgerSaveNum { get; }

		public EnteredSince(EnteredKind kind,long num,long ledgerSaveNum) {
			Kind=kind;
			Num=num;
			LedgerSaveNum=ledgerSaveNum;
		}

		///<summary>From the API's path, for example "/payments/15". Null for anything else: nobody could be asked in words.</summary>
		public static EnteredSince? Parse(string? path,long ledgerSaveNum) {
			Match match=_regex.Match(path??"");
			long num=match.Success ? long.Parse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture) : 0;
			if(num==0 || ledgerSaveNum<=0) {
				return null;
			}
			return new EnteredSince(match.Groups[1].Value=="payments" ? EnteredKind.Payment : match.Groups[1].Value=="adjustments" ? EnteredKind.Adjustment : EnteredKind.CreditCard,num,ledgerSaveNum);
		}
	}

	///<summary>Staff said that it is the same one: nothing more was saved, the one entered since stays, and the window shows that one.</summary>
	public sealed class ApiSameEnteredException:ApiException {
		public EnteredSince Entered { get; }

		public ApiSameEnteredException(ApiException inner,EnteredSince enteredSince)
			:base(inner.OperationId,inner.Status,inner.Code,inner.RequestId,inner.Message,null,inner)
		{
			Entered=enteredSince;
		}
	}

	///<summary>What a window that settles something asks: a question, the facts, one or two answers of which none is chosen beforehand, and what each does.</summary>
	public abstract class LedgerQuestion {
		///<summary>The window's title; "" for the one it has.</summary>
		public virtual string GetTitle() {
			return "";
		}
		public abstract string GetQuestion();
		///<summary>The lines between the question and the answers: a label and its text.</summary>
		public abstract List<(string label,string text)> GetFacts();
		public abstract CardSettleAnswer GetAnswer1();
		///<summary>The second one; null where there is only one.</summary>
		public abstract CardSettleAnswer? GetAnswer2();
		///<summary>Asked once more before the second answer is sent; "" for none.</summary>
		public virtual string GetAskAgain() {
			return "";
		}
		///<summary>What happened, for the message after it; "" for nothing to say.</summary>
		public string Said { get; protected set; }="";
		///<summary>What is asked next in the same window, because the answer brought it up; null when it is settled.</summary>
		public LedgerQuestion? Next { get; protected set; }
		///<summary>What the button Open shows; null for none.</summary>
		public virtual EnteredSince? EnteredShown => null;
		public virtual bool HasNumber => false;
		public virtual bool HasAmount => false;
		public virtual bool HasPayments => false;
		///<summary>The window is only as high as the question needs.</summary>
		public virtual bool IsWindowFitted => false;
		///<summary>What closing the window without an answer means; "" to say nothing.</summary>
		public virtual string GetNotSure() {
			return "";
		}
		///<summary>transactionID and amount: of HasNumber. payNum: the payment of the account that it is, 0 for none. Throws ApiException.</summary>
		public abstract void SendAnswer1(string transactionID,decimal? amount,long payNum,Func<ApiQuestion,string?>? funcAsk);
		public abstract void SendAnswer2();
	}

	///<summary>"Is this the same payment, or are there two?" It sends nothing itself: LedgerCalls.Save does, with the answer.</summary>
	public sealed class EnteredSinceQuestion:LedgerQuestion {
		private const string LAN="EnteredSince";
		public EnteredSince Entered { get; }
		public override EnteredSince? EnteredShown => Entered;
		private readonly string _patient;
		private readonly string _saved;
		private readonly string _stored;
		///<summary>LedgerCalls.SettleClose or SettleFinish; null until it is answered.</summary>
		public string? Answer { get; private set; }

		///<summary>saved: what was not saved, "" when that is not known. stored: the one entered since.</summary>
		public EnteredSinceQuestion(EnteredSince enteredSince,string patient,string saved,string stored) {
			Entered=enteredSince;
			_patient=patient;
			_saved=saved;
			_stored=stored;
		}

		private static string G(string text) {
			return Lans.g(LAN,text);
		}

		///<summary>objectSaved: the window's row, or the window itself when it saves several.</summary>
		public static EnteredSinceQuestion Make(EnteredSince enteredSince,object? objectSaved) {
			object? objectStored=GetStored(enteredSince);
			long patNum=(objectStored as Payment)?.PatNum??(objectStored as Adjustment)?.PatNum??(objectStored as CreditCard)?.PatNum??0;
			return new EnteredSinceQuestion(enteredSince,patNum==0 ? "" : Patients.GetLim(patNum)?.GetNameLF()??"",Describe(objectSaved),Describe(objectStored));
		}

		private static object? GetStored(EnteredSince enteredSince) {
			return enteredSince.Kind==EnteredKind.Payment ? Payments.GetPayment(enteredSince.Num)
				: enteredSince.Kind==EnteredKind.Adjustment ? (object?)Adjustments.GetOne(enteredSince.Num) : LedgerRows.IsOn() ? SavedCards.ReadOne(enteredSince.Num) : CreditCards.GetOne(enteredSince.Num);
		}

		///<summary>The one entered since, as it is stored: "" when it is gone.</summary>
		public static string DescribeStored(EnteredSince enteredSince) {
			return Describe(GetStored(enteredSince));
		}

		///<summary>Amount, type and date of a payment or an adjustment, the end of a card's number; "" for anything else.</summary>
		internal static string Describe(object? record) {
			switch(record) {
				case Payment payment:
					return Describe((decimal)payment.PayAmt,payment.PayType==0 ? Lans.g("FormCardTransactionSettle","Income Transfer") : Defs.GetName(DefCat.PaymentTypes,payment.PayType),payment.PayDate);
				case Adjustment adjustment:
					return Describe((decimal)adjustment.AdjAmt,Defs.GetName(DefCat.AdjTypes,adjustment.AdjType),adjustment.AdjDate);
				case CreditCard creditCard:
					return CardNumberMask.Mask(creditCard.CCNumberMasked??"")+(creditCard.CCExpiration.Year<1880 ? "" : ", "+creditCard.CCExpiration.ToString("MM/yyyy",CultureInfo.InvariantCulture));
				default:
					return "";
			}
		}

		public static string Describe(decimal amount,string type,DateTime date) {
			return amount.ToString("c")+(type=="" ? "" : ", "+type)+", "+date.ToShortDateString();
		}

		private T Choose<T>(T payment,T adjustment,T creditCard) {
			return Entered.Kind==EnteredKind.Payment ? payment : Entered.Kind==EnteredKind.Adjustment ? adjustment : creditCard;
		}

		public override string GetQuestion() {
			return Choose(G("Is it the same payment, or are there two?"),G("Is it the same adjustment, or are there two?"),G("Is it the same card, or are there two?"));
		}

		public override List<(string label,string text)> GetFacts() {
			List<(string label,string text)> listFacts=new List<(string label,string text)>();
			foreach((string label,string text) in new[] { (G("Patient"),_patient),(G("Not saved yet"),_saved),(G("Entered since"),_stored==""
				? Choose(G("a payment"),G("an adjustment"),G("a saved card")) : _stored),(G("Why"),G("The first save got no answer, and another one was entered meanwhile.")) })
			{
				if(text!="") {
					listFacts.Add((label,text));
				}
			}
			return listFacts;
		}

		public override CardSettleAnswer GetAnswer1() {
			return new CardSettleAnswer(Choose(G("It is the same payment: keep one."),G("It is the same adjustment: keep one."),G("It is the same card: keep one.")),G("The one entered since stays as it is."));
		}

		public override CardSettleAnswer GetAnswer2() {
			return new CardSettleAnswer(Choose(G("These are two payments: record this one too."),G("These are two adjustments: record this one too."),G("These are two cards: save this one too.")),"");
		}

		public override string GetNotSure() {
			return G("Not sure yet? Close this window: nothing more is saved.");
		}

		public override void SendAnswer1(string transactionID,decimal? amount,long payNum,Func<ApiQuestion,string?>? funcAsk) {
			Answer=LedgerCalls.SettleClose;
		}

		public override void SendAnswer2() {
			Answer=LedgerCalls.SettleFinish;
		}
	}
}
