// MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md): what the window Card Transactions lists and says, without a window: every card transaction of the OpenPMS API, the recurring charges that
// nobody knows, the answers kept on this computer and the patient portal's payments, each in the words staff use; what somebody has to do about one; and what Settle asks and sends.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>What a row of the window is.</summary>
	public enum CardRowKind {
		Transaction,
		///<summary>A recurring charge that nobody knows. It is no card transaction.</summary>
		Recurring,
		///<summary>An answer kept on this computer whose transaction the API didn't list.</summary>
		Kept,
		///<summary>A payment of the patient portal, by X-Web or PayConnect: the program's own rows.</summary>
		Portal,
		///<summary>A save of the ledger that stopped and belongs to no card transaction.</summary>
		LedgerSave,
	}

	///<summary>One row of the window.</summary>
	public sealed class CardRow {
		public CardRowKind Kind { get; }
		public CardTransaction? Transaction { get; }
		public RecurringChargeInDoubt? Recurring { get; }
		///<summary>The answer that this computer keeps for the transaction; null for none.</summary>
		public KeptCardResult? Kept { get; internal set; }
		///<summary>A row of XWebResponses.GetApprovedTransactions.</summary>
		public DataRow? Portal { get; }
		public LedgerSave? Save { get; }

		public CardRow(CardTransaction cardTransaction) {
			Kind=CardRowKind.Transaction;
			Transaction=cardTransaction;
		}

		public CardRow(RecurringChargeInDoubt recurringChargeInDoubt) {
			Kind=CardRowKind.Recurring;
			Recurring=recurringChargeInDoubt;
		}

		public CardRow(KeptCardResult keptCardResult) {
			Kind=CardRowKind.Kept;
			Kept=keptCardResult;
		}

		public CardRow(DataRow dataRowPortal) {
			Kind=CardRowKind.Portal;
			Portal=dataRowPortal;
		}

		public CardRow(LedgerSave ledgerSave) {
			Kind=CardRowKind.LedgerSave;
			Save=ledgerSave;
		}

		///<summary>What the row is, for selecting it again after a refresh.</summary>
		public (CardRowKind kind,long num) Key {
			get {
				switch(Kind) {
					case CardRowKind.Recurring:
						return (Kind,Recurring!.RecurringChargeNum);
					case CardRowKind.Portal:
						return (Kind,PIn.Long(Portal!["ResponseNum"].ToString())*2+PIn.Long(Portal["isXWeb"].ToString()));//numbers of two tables
					case CardRowKind.LedgerSave:
						return (Kind,Save!.LedgerSaveNum);
					default://an answer that is kept, and its transaction, are one thing
						return (CardRowKind.Transaction,Transaction?.CardTransactionNum??Kept!.CardTransactionNum);
				}
			}
		}

		public long PatNum {
			get {
				switch(Kind) {
					case CardRowKind.Transaction:
						return Transaction!.PatNum??0;
					case CardRowKind.Recurring:
						return Recurring!.PatNum;
					case CardRowKind.Portal:
						return PIn.Long(Portal!["PatNum"].ToString());
					case CardRowKind.LedgerSave:
						return UnfinishedSaveText.GetPatNum(Save!);
					default:
						return Kept!.PatNum;
				}
			}
		}

		///<summary>0 for none.</summary>
		public long PayNum => Kind==CardRowKind.LedgerSave ? UnfinishedSaveText.GetPayNum(Save!) : Kind==CardRowKind.Portal ? (PIn.Bool(Portal!["doesPaymentExist"].ToString()) ? PIn.Long(Portal["PaymentNum"].ToString()) : 0) : Transaction?.PayNum??0;

		///<summary>On the practice's clock.</summary>
		public DateTime DateTimeStarted {
			get {
				switch(Kind) {
					case CardRowKind.Transaction:
						return PracticeClock.FromApi(Transaction!.DateTimeStarted);
					case CardRowKind.Recurring:
						return PracticeClock.FromApi(Recurring!.DateTimeCharge);
					case CardRowKind.Portal:
						return PIn.DateT(Portal!["DateTUpdate"].ToString());
					case CardRowKind.LedgerSave:
						return PracticeClock.FromApi(Save!.DateTimeStarted);
					default:
						return Kept!.DateTimeAnswered;
				}
			}
		}

		///<summary>Of a kept answer's own row the kind the file has.</summary>
		public string TransactionKind => Transaction?.Kind??Kept?.Kind??"";

		public string Source => Kind==CardRowKind.Recurring ? Recurring!.Source??"" : Transaction?.Source??Kept?.Source??"";

		///<summary>Positive as the card company has it; null while it isn't known. A refund and a void are shown with a minus. Of an unfinished save with its own sign.</summary>
		public decimal? Amount {
			get {
				switch(Kind) {
					case CardRowKind.Transaction:
						return Transaction!.AmountApproved??Kept?.Amount??Transaction.Amount;
					case CardRowKind.Recurring:
						return Recurring!.ChargeAmt;
					case CardRowKind.Portal:
						return (decimal)PIn.Double(Portal!["Amount"].ToString());
					case CardRowKind.LedgerSave:
						return Save!.Amount;
					default:
						return Kept!.Amount;
				}
			}
		}

		///<summary>What the API kept of a recurring charge can't be read: its amount and time are known, and a ClinicNum of 0 is a clinic that nobody knows, not none.</summary>
		public bool IsUnreadable => Recurring?.DetailsUnreadable==true;

		public bool HasReason(string reason) {
			return Transaction?.ActionReasons?.Contains(reason)==true;
		}

		///<summary>Somebody has to act on it: the API says so, or this computer keeps an answer that the API refused for good.</summary>
		public bool IsToSettle => Kind==CardRowKind.Recurring || Kind==CardRowKind.LedgerSave || Kept?.IsRefused==true || (Kept==null && Transaction?.ActionReasons?.Count>0);

		///<summary>Shown in yellow: also one whose answer this computer keeps and sends by itself.</summary>
		public bool IsMarked => IsToSettle || Kept!=null;
	}

	///<summary>What the window asks for.</summary>
	public sealed class CardListFilter {
		///<summary>The tab To settle: whatever its day and its status.</summary>
		public bool IsToSettle { get; set; }
		public long PatNum { get; set; }
		///<summary>Null for every clinic the user may see.</summary>
		public List<long>? ListClinicNums { get; set; }
		public CardStatusFilter Status { get; set; }
		///<summary>Null for every one.</summary>
		public CardCompany? Company { get; set; }
		public DateTime DateFrom { get; set; }
		public DateTime DateTo { get; set; }
	}

	public enum CardStatusFilter {
		All,
		Approved,
		Declined,
		NotKnown,
		NotOnAccount,
		NotCharged,
		NotSent,
	}

	///<summary>The card companies, as staff know them.</summary>
	public enum CardCompany {
		XCharge,
		PayConnect,
		PaySimple,
		GlobalPaymentsV1,
		GlobalPaymentsV2,
		XWeb,
	}

	///<summary>What was read.</summary>
	public sealed class CardListRead {
		public List<CardRow> ListRows { get; }=new List<CardRow>();
		///<summary>How many somebody has to act on, among those of the patient, the clinics and the card company, with the answers that only this computer has: as many as To settle has rows.</summary>
		public int CountToSettle { get; set; }
		///<summary>The names that the API gave with the rows.</summary>
		public List<PatientNames> ListPatients { get; }=new List<PatientNames>();
		public List<CardTransactionListPaymentsItem> ListPayments { get; }=new List<CardTransactionListPaymentsItem>();
		public List<CardTransactionListAdjustmentsItem> ListAdjustments { get; }=new List<CardTransactionListAdjustmentsItem>();
		///<summary>More than were read: fewer days show the others.</summary>
		public bool HasMore { get; set; }
	}

	public static class CardListReader {
		///<summary>The most the API gives with one request.</summary>
		private const int LIMIT=1000;
		private const int PAGES_MAX=5;

		///<summary>Reads the rows, newest first. funcReadPortal: the patient portal's payments, for All; null for none. Throws ApiException.</summary>
		public static CardListRead Read(CardListFilter cardListFilter,Func<DataTable>? funcReadPortal=null) {
			CardListRead cardListRead=new CardListRead();
			List<KeptCardResult> listKept=CardResultsKept.GetKept().FindAll(x => (cardListFilter.PatNum==0 || x.PatNum==cardListFilter.PatNum)
				&& (cardListFilter.Company==null || GetCompany(x.Source)==cardListFilter.Company));
			List<CardTransaction> listCardTransactions=new List<CardTransaction>();
			List<RecurringChargeInDoubt> listRecurring=new List<RecurringChargeInDoubt>();
			int countUnfinished=0;
			for(int i=0;i<PAGES_MAX;i++) {
				CardTransactionList page=ReadPage(cardListFilter,listCardTransactions.Count==0 ? 0 : listCardTransactions.Last().CardTransactionNum,LIMIT);
				if(i==0) {
					cardListRead.CountToSettle=page.ActionCount??0;
					countUnfinished=page.UnfinishedSaveCount??0;
					listRecurring=page.RecurringChargesInDoubt??new List<RecurringChargeInDoubt>();
				}
				listCardTransactions.AddRange(page.Items);
				cardListRead.ListPatients.AddRange(page.Patients??new List<PatientNames>());
				cardListRead.ListPayments.AddRange(page.Payments??new List<CardTransactionListPaymentsItem>());
				cardListRead.ListAdjustments.AddRange(page.Adjustments??new List<CardTransactionListAdjustmentsItem>());
				cardListRead.HasMore=page.Items.Count==LIMIT;
				if(!cardListRead.HasMore) {
					break;
				}
			}
			foreach(CardTransaction cardTransaction in listCardTransactions) {
				CardRow cardRow=new CardRow(cardTransaction);
				if(IsWaiting(cardTransaction)) {//else the API has an answer already
					cardRow.Kept=listKept.Find(x => x.CardTransactionNum==cardTransaction.CardTransactionNum);
				}
				cardListRead.ListRows.Add(cardRow);
			}
			if(cardListFilter.Status==CardStatusFilter.All || cardListFilter.Status==CardStatusFilter.NotKnown || cardListFilter.IsToSettle) {
				cardListRead.ListRows.AddRange(listRecurring.Select(x => new CardRow(x)));
			}
			List<LedgerSave> listLedgerSaves=ReadUnfinished(cardListFilter,countUnfinished,listCardTransactions,cardListRead.ListPatients);
			cardListRead.CountToSettle+=listLedgerSaves.Count;
			if(cardListFilter.IsToSettle) {
				cardListRead.ListRows.AddRange(listLedgerSaves.Select(x => new CardRow(x)));
			}
			HashSet<long> hashSetListed=new HashSet<long>(listCardTransactions.Select(x => x.CardTransactionNum));
			//Of this computer's answers all are to be seen where something has to be done: nobody else has them.
			cardListRead.ListRows.AddRange(listKept.Where(x => !hashSetListed.Contains(x.CardTransactionNum) && (cardListFilter.IsToSettle || (cardListFilter.Status==CardStatusFilter.All
				&& x.DateTimeAnswered.Date>=cardListFilter.DateFrom && x.DateTimeAnswered.Date<=cardListFilter.DateTo))).Select(x => new CardRow(x)));
			cardListRead.CountToSettle+=listKept.Count(x => !listCardTransactions.Any(y => y.CardTransactionNum==x.CardTransactionNum && y.ActionReasons?.Count>0));
			if(funcReadPortal!=null && !cardListFilter.IsToSettle) {
				HashSet<long> hashSetPayNums=new HashSet<long>(listCardTransactions.Where(x => x.PayNum>0).Select(x => x.PayNum!.Value));
				foreach(DataRow dataRow in funcReadPortal().Rows) {
					CardRow cardRow=new CardRow(dataRow);
					long payNum=PIn.Long(dataRow["PaymentNum"].ToString());
					if((payNum!=0 && hashSetPayNums.Contains(payNum)) || !IsShown(cardRow,cardListFilter)) {//run at the desk through a web page: it is in the list already
						continue;
					}
					cardListRead.ListRows.Add(cardRow);
				}
			}
			List<CardRow> listRows=cardListRead.ListRows.OrderByDescending(x => cardListFilter.IsToSettle && x.Kept?.IsRefused==true).ThenByDescending(x => x.DateTimeStarted).ToList();
			cardListRead.ListRows.Clear();
			cardListRead.ListRows.AddRange(listRows);
			return cardListRead;
		}

		///<summary>The saves of the ledger that stopped, of the filter's patient and clinics. Not one that a card transaction has: it is that transaction's row, or the server still finishes it by itself.
		///countUnfinished: how many the API has; with none, nothing is asked. A save has no card company.</summary>
		private static List<LedgerSave> ReadUnfinished(CardListFilter cardListFilter,int countUnfinished,List<CardTransaction> listCardTransactions,
			List<PatientNames>? listPatients=null)
		{
			if(countUnfinished<=0 || cardListFilter.Company!=null) {
				return new List<LedgerSave>();
			}
			LedgerSaveList ledgerSaveList=LedgerCalls.Read<LedgerSaveList>(ApiOperations.ListLedgerSaves).Value!;
			listPatients?.AddRange(ledgerSaveList.Patients??new List<PatientNames>());
			return ledgerSaveList.Items.FindAll(x => x.State==UnfinishedSaveText.StateStopped
				&& !x.Operation.Contains("CardTransaction",StringComparison.Ordinal) && !listCardTransactions.Exists(y => y.LedgerSaveNum==x.LedgerSaveNum)
				&& (cardListFilter.PatNum==0 || x.PatNum==cardListFilter.PatNum || x.PatNums.Contains(cardListFilter.PatNum))
				&& (cardListFilter.ListClinicNums==null || x.ClinicNum==null || cardListFilter.ListClinicNums.Contains(x.ClinicNum.Value)));//one whose clinic nobody knows is not overlooked
		}

		///<summary>What this computer keeps, when the API can't be reached: the window has that at least.</summary>
		public static CardListRead ReadKept() {
			CardListRead cardListRead=new CardListRead();
			cardListRead.ListRows.AddRange(CardResultsKept.GetKept().OrderByDescending(x => x.IsRefused).ThenByDescending(x => x.DateTimeAnswered).Select(x => new CardRow(x)));
			return cardListRead;
		}

		///<summary>The day a card transaction was started, on the practice's clock.</summary>
		public static DateTime GetDate(long cardTransactionNum) {
			return PracticeClock.FromApi(LedgerCalls.Read<CardTransaction>(ApiOperations.GetCardTransaction,LedgerCalls.Path("CardTransactionNum",cardTransactionNum)).Value!.DateTimeStarted).Date;
		}

		///<summary>How many somebody has to act on, of everybody's; nothing else is read but the unfinished saves, when there are any.</summary>
		public static int ReadCountToSettle() {
			CardListFilter cardListFilter=new CardListFilter { IsToSettle=true };
			CardTransactionList cardTransactionList=ReadPage(cardListFilter,0,0);
			return (cardTransactionList.ActionCount??0)+ReadUnfinished(cardListFilter,cardTransactionList.UnfinishedSaveCount??0,new List<CardTransaction>()).Count+CardResultsKept.GetCount();
		}

		///<summary>The API has no answer yet.</summary>
		private static bool IsWaiting(CardTransaction cardTransaction) {
			return cardTransaction.State==StatePrepared || cardTransaction.State==StateSent || cardTransaction.State==StateInDoubt;
		}

		///<summary>The program's own rows, which the API doesn't filter. Their clinic is part of the program's query.</summary>
		private static bool IsShown(CardRow cardRow,CardListFilter cardListFilter) {
			if(cardListFilter.PatNum!=0 && cardRow.PatNum!=cardListFilter.PatNum) {
				return false;
			}
			if(cardListFilter.Company!=null && cardListFilter.Company!=(IsXWeb(cardRow) ? CardCompany.XWeb : CardCompany.PayConnect)) {
				return false;
			}
			bool isDeclined=IsPortalDeclined(cardRow);
			return cardListFilter.Status==CardStatusFilter.All || cardListFilter.Status==(isDeclined ? CardStatusFilter.Declined : CardStatusFilter.Approved);
		}

		public static bool IsXWeb(CardRow cardRow) {
			return PIn.Int(cardRow.Portal!["isXWeb"].ToString())==1;
		}

		public static bool IsPortalDeclined(CardRow cardRow) {
			return IsXWeb(cardRow) && PIn.Int(cardRow.Portal!["TransactionStatus"].ToString()).In((int)XWebTransactionStatus.HpfExpired,
				(int)XWebTransactionStatus.EdgeExpressExpired);
		}

		private static CardTransactionList ReadPage(CardListFilter cardListFilter,long afterNum,int limit) {
			List<(string name,string value)> listQuery=new List<(string name,string value)> { ("Limit",limit.ToString(CultureInfo.InvariantCulture)) };
			void add(string name,string value) {
				if(value!="") {
					listQuery.Add((name,value));
				}
			}
			if(cardListFilter.IsToSettle) {
				add("NeedsAction","true");
			}
			else {
				add("State",GetState(cardListFilter.Status));
				add("AccountState",cardListFilter.Status==CardStatusFilter.NotOnAccount ? CardTransactionCalls.AccountStateNeedsPerson : "");
				add("DateFrom",cardListFilter.DateFrom.Year<1880 ? "" : PaymentSaves.ToDate(cardListFilter.DateFrom).GetValue<string>());
				add("DateTo",cardListFilter.DateTo.Year<1880 ? "" : PaymentSaves.ToDate(cardListFilter.DateTo).GetValue<string>());
			}
			add("PatNum",cardListFilter.PatNum==0 ? "" : cardListFilter.PatNum.ToString(CultureInfo.InvariantCulture));
			add("ClinicNums",cardListFilter.ListClinicNums==null ? "" : string.Join(",",cardListFilter.ListClinicNums.Select(x => x.ToString(CultureInfo.InvariantCulture))));
			add("Sources",cardListFilter.Company==null ? "" : string.Join(",",GetSources(cardListFilter.Company.Value)));
			add("AfterNum",afterNum==0 ? "" : afterNum.ToString(CultureInfo.InvariantCulture));
			return LedgerCalls.Read<CardTransactionList>(ApiOperations.ListCardTransactions,null,listQuery.ToArray()).Value!;
		}

		private static string GetState(CardStatusFilter cardStatusFilter) {
			switch(cardStatusFilter) {
				case CardStatusFilter.Approved:
					return StateApproved;
				case CardStatusFilter.Declined:
					return StateDeclined;
				case CardStatusFilter.NotKnown:
					return StateInDoubt;
				case CardStatusFilter.NotCharged:
					return StateNotCharged;
				case CardStatusFilter.NotSent:
					return StateNotSent;
				default:
					return "";
			}
		}

		public const string StatePrepared="Prepared";
		public const string StateSent="Sent";
		public const string StateApproved="Approved";
		public const string StateDeclined="Declined";
		public const string StateNotSent="NotSent";
		public const string StateInDoubt="InDoubt";
		public const string StateNotCharged="NotCharged";
		public const string AccountStateUnfinished="Unfinished";
		public const string AccountStatePaymentDeleted="PaymentDeleted";

		public static IEnumerable<string> GetSources(CardCompany cardCompany) {
			CreditCardSource[] arraySources;
			switch(cardCompany) {
				case CardCompany.XCharge:
					arraySources=new[] { CreditCardSource.XServer };
					break;
				case CardCompany.PayConnect:
					arraySources=new[] { CreditCardSource.PayConnect };
					break;
				case CardCompany.PaySimple:
					arraySources=new[] { CreditCardSource.PaySimple,CreditCardSource.PaySimpleACH };
					break;
				case CardCompany.GlobalPaymentsV1:
					arraySources=new[] { CreditCardSource.EdgeExpressRCM,CreditCardSource.EdgeExpressCNP };
					break;
				case CardCompany.GlobalPaymentsV2:
					arraySources=new[] { CreditCardSource.MeetInTheCloudTerminal };
					break;
				default:
					arraySources=new[] { CreditCardSource.XWeb };
					break;
			}
			return arraySources.Select(x => x.ToString());
		}

		public static CardCompany? GetCompany(string? source) {
			foreach(CardCompany cardCompany in Enum.GetValues(typeof(CardCompany))) {
				if(GetSources(cardCompany).Contains(source)) {
					return cardCompany;
				}
			}
			return null;
		}
	}
}
