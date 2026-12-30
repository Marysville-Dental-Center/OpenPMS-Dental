// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md): a save of the ledger that stopped, as a row of Card Transactions: what it is called, what of it is on the account and what is missing, and what
// Settle asks about it and sends to the OpenPMS API. Without a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>The words of an unfinished save, by its operation and its steps. An operation or a step that this build doesn't know has a general word.</summary>
	public static class UnfinishedSaveText {
		internal const string LAN="UnfinishedSaves";
		public const string StateStopped="Stopped";
		private static readonly Regex _regexPayment=new Regex(@"\A/payments/([0-9]{1,18})\z",RegexOptions.CultureInvariant);

		internal static string G(string text) {
			return Lans.g(LAN,text);
		}

		///<summary>What an operation is called: in the column Type; after "This"; whether that is more than one thing; and where the name of its type is.</summary>
		private static (string type,string noun,bool isMany,DefCat? defCat) GetWords(string operation) {
			bool has(string text) => operation.Contains(text,StringComparison.Ordinal);
			if(has("InstallmentPlan")) {
				return (G("Installment plan"),G("installment plan"),false,null);
			}
			if(has("PayPlanCharge")) {
				return (G("Payment plan"),G("payment plan charge"),false,null);
			}
			if(has("PayPlanPayments")) {
				return (G("Payment"),G("payments"),true,null);
			}
			if(has("PayPlan")) {
				return (G("Payment plan"),G("payment plan"),false,null);
			}
			if(has("RepeatCharge")) {
				return (G("Repeating charge"),G("repeating charge"),false,null);
			}
			if(has("IncomeTransfer")) {
				return (G("Income transfer"),G("income transfer"),false,null);
			}
			if(has("Deposit")) {
				return (G("Deposit"),G("deposit"),false,null);
			}
			if(has("SalesTax")) {
				return (G("Adjustment"),G("sales tax adjustments"),true,DefCat.AdjTypes);
			}
			if(has("Adjustments")) {
				return (G("Adjustment"),G("adjustments"),true,DefCat.AdjTypes);
			}
			if(has("Adjustment")) {
				return (G("Adjustment"),G("adjustment"),false,DefCat.AdjTypes);
			}
			if(has("splitClaim")) {
				return (G("Claim"),G("split of a claim"),false,null);
			}
			if(has("ClaimPayment") || has("EraPayment") || has("EraClaim") || has("InsurancePayments")) {
				return (G("Insurance payment"),G("insurance payment"),false,DefCat.InsurancePaymentType);
			}
			if(has("CreditCard")) {
				return (G("Saved card"),G("saved card"),false,null);
			}
			if(has("refundPayment")) {
				return (G("Refund"),G("refund"),false,DefCat.PaymentTypes);
			}
			if(has("Payment")) {
				return (G("Payment"),G("payment"),false,DefCat.PaymentTypes);
			}
			if(has("Transaction")) {//of Accounting itself
				return (G("Accounting"),G("accounting transaction"),false,null);
			}
			return (G("Account"),G("entry in the account"),false,null);
		}

		public static bool IsDelete(LedgerSave ledgerSave) {
			return ledgerSave.Operation.StartsWith("delete",StringComparison.Ordinal);
		}

		///<summary>Something of it is done. A change and a delete name their record from the start.</summary>
		public static bool IsBegun(LedgerSave ledgerSave) {
			return ledgerSave.StepsDone.Count>0 || (ledgerSave.Resources.Count>0 && ledgerSave.EnteredSince==null && !IsDelete(ledgerSave) && !ledgerSave.Operation.StartsWith("update",StringComparison.Ordinal));
		}

		///<summary>What was entered since; null for nothing, or for something that can't be named.</summary>
		public static EnteredSince? GetEntered(LedgerSave ledgerSave) {
			return EnteredSince.Parse(ledgerSave.EnteredSince,ledgerSave.LedgerSaveNum);
		}

		///<summary>The API doesn't name this record to the user, who may not see it: the program doesn't either.</summary>
		public static bool IsWithheld(LedgerSave ledgerSave,RecordKind recordKind,long num) {
			return ledgerSave.References?.Exists(x => x.Withheld==true && x.Kind==recordKind.ToString() && x.Num==num)==true;
		}

		private static bool IsEnteredWithheld(LedgerSave ledgerSave,EnteredSince enteredSince) {
			return (enteredSince.Kind==EnteredKind.Payment && IsWithheld(ledgerSave,RecordKind.Payment,enteredSince.Num))
				|| (enteredSince.Kind==EnteredKind.Adjustment && IsWithheld(ledgerSave,RecordKind.Adjustment,enteredSince.Num));
		}

		///<summary>The one that was entered since, when the user may open it.</summary>
		public static EnteredSince? GetEnteredShown(LedgerSave ledgerSave) {
			EnteredSince? enteredSince=GetEntered(ledgerSave);
			return enteredSince==null || IsEnteredWithheld(ledgerSave,enteredSince) ? null : enteredSince;
		}

		///<summary>The payment to open: the one entered since, else the one that it wrote; 0 for none.</summary>
		public static long GetPayNum(LedgerSave ledgerSave) {
			if(ledgerSave.EnteredSince!=null) {
				EnteredSince? enteredSince=GetEnteredShown(ledgerSave);
				return enteredSince?.Kind==EnteredKind.Payment ? enteredSince.Num : 0;
			}
			Match match=ledgerSave.Resources.Select(x => _regexPayment.Match(x)).FirstOrDefault(x => x.Success)??Match.Empty;
			return match.Success ? long.Parse(match.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture) : 0;
		}

		public static long GetPatNum(LedgerSave ledgerSave) {
			long patNum=ledgerSave.PatNum??ledgerSave.PatNums.FirstOrDefault();
			return IsWithheld(ledgerSave,RecordKind.Patient,patNum) ? 0 : patNum;
		}

		#region Words
		///<summary>What Card Transactions says while the save that it was opened for is not in the list. The API lists one that stopped after a minute at the latest; so nothing is said about what became of it
		///before that, and afterwards only what may be. isLookingAgain: the list is read again by itself.</summary>
		public static string GetNotListed(bool isLookingAgain) {
			return isLookingAgain ? G("The save that this window was opened for is not in the list yet. It can take a minute until it is listed. The list is read again by itself.")
				: G("The save that this window was opened for is not in the list. Somebody may have finished or settled it, or the server is still finishing it. Look at the patient's account.");
		}

		public static string GetTypeName(LedgerSave ledgerSave) {
			return GetWords(ledgerSave.Operation).type;
		}

		public static string GetStatus(LedgerSave ledgerSave) {
			return ledgerSave.EnteredSince!=null ? G("Not finished, entered since") : IsBegun(ledgerSave) ? G("Saved in part") : G("Not finished");
		}

		///<summary>"This payment was saved only in part."</summary>
		public static string GetWhatHappened(LedgerSave ledgerSave,bool isEnteredSince) {
			(string _,string noun,bool isMany,DefCat? _)=GetWords(ledgerSave.Operation);
			string subject=(isMany ? G("These") : G("This"))+" "+noun+" ";
			if(isEnteredSince) {
				return subject+(isMany ? G("were not saved, and another one was entered since.") : G("was not saved, and another one was entered since."));
			}
			if(IsDelete(ledgerSave)) {
				return subject+(IsBegun(ledgerSave) ? (isMany ? G("were deleted only in part.") : G("was deleted only in part.")) : isMany ? G("were not deleted.") : G("was not deleted."));
			}
			return subject+(IsBegun(ledgerSave) ? (isMany ? G("were saved only in part.") : G("was saved only in part.")) : isMany ? G("were not saved.") : G("was not saved."));
		}

		///<summary>Amount, type and date, those that the API has: enough to know whether it is the same one.</summary>
		public static string Describe(LedgerSave ledgerSave,CardListNames cardListNames) {
			(string _,string noun,bool isMany,DefCat? defCat)=GetWords(ledgerSave.Operation);
			List<string> listParts=new List<string>();
			if(ledgerSave.Amount!=null) {
				listParts.Add(ledgerSave.Amount.Value.ToString("c"));
			}
			string type=defCat==null || ledgerSave.TypeDefNum==null ? "" : cardListNames.FuncGetDef(defCat.Value,ledgerSave.TypeDefNum.Value);
			listParts.Add(type=="" ? noun : type);
			if(ledgerSave.RecordDate!=null) {
				listParts.Add(ledgerSave.RecordDate.Value.ToDateTime(TimeOnly.MinValue).ToShortDateString());
			}
			return string.Join(", ",listParts);
		}

		///<summary>The steps in words, each once.</summary>
		public static string GetSteps(LedgerSave ledgerSave,IEnumerable<string> enumerableSteps) {
			return string.Join(", ",enumerableSteps.Select(x => GetStep(ledgerSave,x)).Distinct());
		}

		private static string GetStep(LedgerSave ledgerSave,string step) {
			switch(step) {
				case "Payment":
					return G("the")+" "+GetWords(ledgerSave.Operation).noun;//a refund and an income transfer are payments too
				case "Adjustments":
					return ledgerSave.Operation.Contains("Adjustments",StringComparison.Ordinal) ? G("the adjustments") : G("the adjustment");
				case "InstallmentPlan":
					return G("the installment plan");
				case "Splits":
					return G("its splits");
				case "RecurringCharge":
					return G("the recurring charge's entry");
				case "Document":
				case "Accounting":
				case "Entries":
					if(ledgerSave.Operation.EndsWith("Transaction",StringComparison.Ordinal)) {
						return step=="Document" ? G("its invoice") : step=="Entries" ? G("its entries") : G("the")+" "+GetWords(ledgerSave.Operation).noun;
					}
					return G("its accounting transaction");
				case "PlanOverpayment":
					return G("the payment plan's overpayment");
				case "SavedCard":
					return G("the saved card");
				case "WebAnswer":
					return G("the card company's answer");
				case "Collections":
					return G("the collection agency's records");
				case "LateCharges":
					return G("the statements' late charges");
				case "CardTransaction":
					return G("the mark on the card transaction");
				case "Deposit":
					return G("the deposit");
				case "DepositPayments":
					return G("the deposit's payments");
				case "InsurancePayment":
					return G("the insurance payment");
				case "PayPlan":
					return G("the payment plan");
				case "PayPlanCharges":
					return G("the plan's charges");
				case "PayPlanLinks":
					return G("the plan's production");
				case "Transfer":
					return G("the transfer of prepayments to the plan");
				case "BillingDay":
					return G("the patient's billing day");
				case "RepeatCharge":
					return G("the repeating charge");
				case "Procedure":
					return G("the procedure");
				case "Commlogs":
					return G("the commlogs");
				case "ClaimProcs":
					return ledgerSave.Operation.Contains("PayPlan",StringComparison.Ordinal) ? G("the insurance payments of the plan") : G("the claim's procedures");
				case "Claim":
					return ledgerSave.Operation=="splitClaim" ? G("the new claim") : G("the claim's totals and status");
				case "Fees":
					return G("the allowed fees");
				case "Estimates":
					return G("what follows from it, such as the other claims' estimates");
				case "PrepaidReturn":
					return G("the transfer of money paid ahead");
				case "Delete":
					return G("the deletion");
				case "Logs":
					return G("the line in the Audit Trail");
				case "Aging":
					return G("the family's balances");
				default:
					return G("something else");
			}
		}

		///<summary>"On the account" and "Missing", without those that have nothing.</summary>
		public static List<(string label,string text)> GetHowFar(LedgerSave ledgerSave) {
			List<(string label,string text)> listFacts=new List<(string label,string text)>();
			foreach((string label,List<string> listSteps) in new[] { (IsDelete(ledgerSave) ? G("Done") : G("On the account"),ledgerSave.StepsDone),(G("Missing"),ledgerSave.StepsMissing) }) {
				if(listSteps.Count>0) {
					listFacts.Add((label,GetSteps(ledgerSave,listSteps)));
				}
			}
			return listFacts;
		}

		public static CardRowText GetBox(CardRow cardRow,CardListNames cardListNames) {
			LedgerSave ledgerSave=cardRow.Save!;
			bool isEnteredSince=ledgerSave.EnteredSince!=null;
			CardRowText cardRowText=new CardRowText { First=GetWhatHappened(ledgerSave,isEnteredSince) };
			List<string> listLines=cardRowText.ListLines;
			string who=CardListText.GetWho(cardRow,cardListNames);
			listLines.Add(Describe(ledgerSave,cardListNames)+". "+(who=="" ? G("Saved") : who+" "+G("saved it"))+" "+G("on")+" "+CardListText.GetWhen(cardRow)+", "+G("and the connection or the server stopped."));
			if(isEnteredSince) {
				listLines.Add(G("Entered since:")+" "+GetEnteredText(ledgerSave,cardListNames)+".");
			}
			else if(IsBegun(ledgerSave)) {
				listLines.Add(string.Join(". ",GetHowFar(ledgerSave).Select(x => x.label+": "+x.text))+".");
			}
			List<string> listNames=GetOtherPatients(ledgerSave,cardListNames);
			if(listNames.Count>0) {
				listLines.Add(G("It is also about")+" "+string.Join("; ",listNames)+".");
			}
			if(ledgerSave.Operation=="saveDynamicPayPlan") {
				listLines.Add(G("The payment plan is charged nothing until this is settled."));
			}
			listLines.Add(isEnteredSince ? G("Settle asks whether it is the same one.") : IsBegun(ledgerSave) ? G("Settle finishes it, or leaves the account as it is after somebody has put it right by hand.")
				: G("Settle finishes it, or leaves the account as it is."));
			return cardRowText;
		}

		private static List<string> GetOtherPatients(LedgerSave ledgerSave,CardListNames cardListNames) {
			long patNum=GetPatNum(ledgerSave);
			return ledgerSave.PatNums.Where(x => x!=patNum && cardListNames.DictPatients.ContainsKey(x) && !IsWithheld(ledgerSave,RecordKind.Patient,x)).Distinct().Select(x => cardListNames.DictPatients[x]).ToList();
		}

		///<summary>The one entered since by its amount, type and date; by its kind alone when it can't be read or the user may not see it.</summary>
		public static string GetEnteredText(LedgerSave ledgerSave,CardListNames cardListNames) {
			EnteredSince? enteredSince=GetEntered(ledgerSave);
			if(enteredSince==null) {
				return G("another one");
			}
			string text=IsEnteredWithheld(ledgerSave,enteredSince) ? "" : cardListNames.FuncGetEntered(enteredSince);
			if(text!="") {
				return text;
			}
			return enteredSince.Kind==EnteredKind.Payment ? G("a payment") : enteredSince.Kind==EnteredKind.Adjustment ? G("an adjustment") : G("a saved card");
		}
		#endregion Words
	}

	///<summary>What Settle asks about an unfinished save: "Finish it?", or, when something was entered since, "Is it the same payment, or are there two?" The second also follows the first one, when the API
	///says so.</summary>
	public sealed class UnfinishedSaveSettle:LedgerQuestion {
		private readonly CardRow _cardRow;
		private readonly LedgerSave _ledgerSave;
		private readonly CardListNames _cardListNames;
		private readonly bool _isEnteredSince;
		///<summary>Has the words of the second question; null where that isn't asked, or what was entered can't be named.</summary>
		private readonly EnteredSinceQuestion? _enteredSinceQuestion;

		public UnfinishedSaveSettle(CardRow cardRow,CardListNames cardListNames):this(cardRow,cardListNames,cardRow.Save!) {
		}

		private UnfinishedSaveSettle(CardRow cardRow,CardListNames cardListNames,LedgerSave ledgerSave) {
			_cardRow=cardRow;
			_cardListNames=cardListNames;
			_ledgerSave=ledgerSave;
			_isEnteredSince=ledgerSave.EnteredSince!=null;
			EnteredSince? enteredSince=UnfinishedSaveText.GetEntered(ledgerSave);
			_enteredSinceQuestion=enteredSince==null ? null : new EnteredSinceQuestion(enteredSince,"","","");
		}

		private static string G(string text) {
			return UnfinishedSaveText.G(text);
		}

		public override EnteredSince? EnteredShown => UnfinishedSaveText.GetEnteredShown(_ledgerSave);

		public override string GetQuestion() {
			if(_isEnteredSince) {
				return _enteredSinceQuestion?.GetQuestion()??G("Is it the same one, or are there two?");
			}
			return UnfinishedSaveText.GetWhatHappened(_ledgerSave,false)+" "+G("Finish it?");
		}

		public override List<(string label,string text)> GetFacts() {
			List<(string label,string text)> listFacts=new List<(string label,string text)>();
			void add(string label,string text) {
				if(text!="") {
					listFacts.Add((label,text));
				}
			}
			add(G("Patient"),CardListText.GetPatient(_cardRow,_cardListNames));
			string who=GetWho();
			add(_isEnteredSince ? G("Not saved") : UnfinishedSaveText.GetTypeName(_ledgerSave),UnfinishedSaveText.Describe(_ledgerSave,_cardListNames));
			add(G("When"),CardListText.GetWhen(_cardRow)+(who=="" ? "" : ", "+who));
			if(_isEnteredSince) {
				add(G("Entered since"),UnfinishedSaveText.GetEnteredText(_ledgerSave,_cardListNames));
			}
			else if(UnfinishedSaveText.IsBegun(_ledgerSave)) {
				listFacts.AddRange(UnfinishedSaveText.GetHowFar(_ledgerSave));
			}
			return listFacts;
		}

		private string GetWho() {
			return CardListText.GetWho(_cardRow,_cardListNames);
		}

		public override CardSettleAnswer GetAnswer1() {
			if(_isEnteredSince) {
				return new CardSettleAnswer(_enteredSinceQuestion?.GetAnswer1().First??G("It is the same one: keep one."),G("The account has it already. Nothing new is entered."));
			}
			return new CardSettleAnswer(G("Finish it."),GetWho()=="" ? G("The server does what is missing.") : G("The server does what is missing, in the name of")+" "+GetWho()+".");
		}

		public override CardSettleAnswer GetAnswer2() {
			if(_isEnteredSince) {
				return new CardSettleAnswer(_enteredSinceQuestion?.GetAnswer2().First??G("There are two: record this one too."),G("The account then has both."));
			}
			return new CardSettleAnswer(G("Leave the account as it is."),UnfinishedSaveText.IsBegun(_ledgerSave) ? G("Somebody has looked at it and put it right by hand.") : G("Nothing is entered."));
		}

		public override string GetNotSure() {
			return G("Not sure yet? Close this window: it stays under To settle.");
		}

		public override void SendAnswer1(string transactionID,decimal? amount,long payNum,Func<ApiQuestion,string?>? funcAsk) {
			Send(_isEnteredSince ? LedgerCalls.SettleClose : LedgerCalls.SettleFinish);
		}

		public override void SendAnswer2() {
			Send(_isEnteredSince ? LedgerCalls.SettleFinish : LedgerCalls.SettleClose);
		}

		private void Send(string action) {
			Said="";
			Next=null;
			for(int i=0;;i++) {
				try {
					LedgerSave ledgerSave=LedgerCalls.Save<LedgerSave>(new object(),ApiOperations.SettleLedgerSave,new JsonObject { ["Action"]=action },null,
						LedgerCalls.Path("LedgerSaveNum",_ledgerSave.LedgerSaveNum)).Value!;
					if(action==LedgerCalls.SettleFinish && ledgerSave.State==LedgerCalls.StateClosed) {
						Said=G("Somebody else has settled it meanwhile, and nothing more was entered. Look at the account.");
					}
					else if(action==LedgerCalls.SettleClose && ledgerSave.State==LedgerCalls.StateFinished) {
						Said=G("It was finished meanwhile, so it is on the account. Look at the account.");
					}
					return;
				}
				catch(ApiException ex) when(ex.Code==LedgerCalls.CodeEnteredSince) {
					if(i==0 && ex.EnteredSince!=null && ex.EnteredSince.Kind==_enteredSinceQuestion?.Entered.Kind && ex.EnteredSince.Num==_enteredSinceQuestion.Entered.Num) {
						continue;//the API hadn't asked yet, and this is what was answered
					}
					if(ex.EnteredSince==null) {
						throw;
					}
					Next=With(ex.EnteredSince);
					return;
				}
				catch(ApiException ex) when(ex.Code==LedgerCalls.CodeNeedsRequest || ex.Code==LedgerCalls.CodeRecordChanged) {
					string text=ex.Code==LedgerCalls.CodeRecordChanged ? G("It can't be finished, because somebody has changed the account since. Put the account right by hand. Then answer: Leave the account as it is.")
						: G("Only the window that saved it has what is missing, for example a note or a payment plan's schedule. If that window is still open, press Save there. If not, put the account right by hand, and then "
							+"answer: Leave the account as it is.");
					if(!_isEnteredSince) {
						throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,text,null,ex);
					}
					Said=text;
					Next=With(null);//that both are meant is answered
					return;
				}
			}
		}

		///<summary>The same save with something else entered since, or without.</summary>
		private UnfinishedSaveSettle With(EnteredSince? enteredSince) {
			string collection=enteredSince?.Kind==EnteredKind.Payment ? "payments" : enteredSince?.Kind==EnteredKind.Adjustment ? "adjustments" : "creditcards";
			LedgerSave ledgerSave=new LedgerSave { LedgerSaveNum=_ledgerSave.LedgerSaveNum,Operation=_ledgerSave.Operation,State=_ledgerSave.State,UserNum=_ledgerSave.UserNum,
				DateTimeStarted=_ledgerSave.DateTimeStarted,PatNum=_ledgerSave.PatNum,PatNums=_ledgerSave.PatNums,ClinicNum=_ledgerSave.ClinicNum,Amount=_ledgerSave.Amount,TypeDefNum=_ledgerSave.TypeDefNum,
				RecordDate=_ledgerSave.RecordDate,References=_ledgerSave.References,Resources=_ledgerSave.Resources,StepsDone=_ledgerSave.StepsDone,StepsMissing=_ledgerSave.StepsMissing,
				EnteredSince=enteredSince==null ? null : "/"+collection+"/"+enteredSince.Num.ToString(CultureInfo.InvariantCulture) };
			return new UnfinishedSaveSettle(_cardRow,_cardListNames,ledgerSave);
		}
	}
}
