// MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md): the words of the window Card Transactions: a row's cells, the box under the list, which says what happened, where to look and what to do,
// and what a transaction is called for each of its states. Without a window; the names come from CardListNames.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>The records of the rows by their names, read from the database with one query for each kind.</summary>
	public sealed class CardListNames {
		public Dictionary<long,string> DictPatients { get; }=new Dictionary<long,string>();
		///<summary>By PayNum: the payment's day and amount. One that isn't here was deleted.</summary>
		public Dictionary<long,(DateTime date,double amount)> DictPayments { get; }=new Dictionary<long,(DateTime date,double amount)>();
		///<summary>By AdjNum: its day, type and amount.</summary>
		public Dictionary<long,string> DictAdjustments { get; }=new Dictionary<long,string>();
		public Func<long,string> FuncGetUser { get; set; }=x => "";
		public Func<long,string> FuncGetClinic { get; set; }=x => "";
		///<summary>The name of a definition.</summary>
		public Func<DefCat,long,string> FuncGetDef { get; set; }=(x,y) => "";
		///<summary>What was entered after a save had stopped, by its amount, type and date.</summary>
		public Func<EnteredSince,string> FuncGetEntered { get; set; }=x => "";
		///<summary>This computer, as the API has it.</summary>
		public string ComputerName { get; set; }="";
		///<summary>Some records could not be looked up (ReadIfPossible): one that isn't here may be there all the same.</summary>
		public bool IsPartOnly { get; private set; }

		///<param name="cardListRead">With the names that the API gave with the rows (READS-PAYMENTS); null to read them all from the database. What the API did not give, of an answer that only this computer
		///has for example, comes from the database still.</param>
		///<param name="isReadThroughApi">What is looked up comes from the OpenPMS API and not from the database; then it throws ApiException.</param>
		public static CardListNames Read(IReadOnlyCollection<CardRow> listRows,CardListRead? cardListRead=null,bool isReadThroughApi=false) {
			CardListNames cardListNames=Make(listRows,cardListRead);
			cardListNames.LookUp(listRows,cardListRead!=null,isReadThroughApi);
			return cardListNames;
		}

		///<summary>As Read, for a list that is shown also while the server is away, with the answers that only this computer has: what could not be looked up is left empty, and actionNotRead gets
		///the reason.</summary>
		public static CardListNames ReadIfPossible(IReadOnlyCollection<CardRow> listRows,CardListRead? cardListRead,Action<ApiException> actionNotRead) {
			CardListNames cardListNames=Make(listRows,cardListRead);
			try {
				cardListNames.LookUp(listRows,cardListRead!=null,isReadThroughApi:false);
			}
			catch(ApiException ex) {
				cardListNames.IsPartOnly=true;
				actionNotRead(ex);
			}
			return cardListNames;
		}

		///<summary>With what the answer itself says.</summary>
		private static CardListNames Make(IReadOnlyCollection<CardRow> listRows,CardListRead? cardListRead) {
			CardListNames cardListNames=new CardListNames { FuncGetUser=x => Userods.GetName(x),FuncGetClinic=x => x==0 ? Lans.g(CardListText.LAN,"Unassigned") : Clinics.GetAbbr(x),
				ComputerName=CodeBase.ODEnvironment.MachineName,FuncGetDef=(x,y) => Defs.GetName(x,y),FuncGetEntered=x => EnteredSinceQuestion.DescribeStored(x) };
			foreach(PatientNames patientNames in cardListRead?.ListPatients??new List<PatientNames>()) {
				cardListNames.DictPatients[patientNames.PatNum]=Patients.GetNameLF(patientNames.LName,patientNames.FName,patientNames.Preferred,patientNames.MiddleI);
			}
			foreach(CardTransactionListPaymentsItem payment in cardListRead?.ListPayments??new List<CardTransactionListPaymentsItem>()) {
				cardListNames.DictPayments[payment.PayNum]=(payment.PayDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,(double)payment.PayAmt);
			}
			foreach(CardTransactionListAdjustmentsItem adjustment in cardListRead?.ListAdjustments??new List<CardTransactionListAdjustmentsItem>()) {
				cardListNames.DictAdjustments[adjustment.AdjNum]=GetAdjustment(adjustment.AdjDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,adjustment.AdjType??0,(double)adjustment.AdjAmt);
			}
			foreach(CardRow cardRow in listRows.Where(x => x.Kind==CardRowKind.Portal && x.PayNum>0 && x.Portal!.Table.Columns.Contains("PayDate"))) {
				cardListNames.DictPayments[cardRow.PayNum]=((DateTime)cardRow.Portal!["PayDate"],(double)cardRow.Portal["PayAmt"]);
			}
			return cardListNames;
		}

		private void LookUp(IReadOnlyCollection<CardRow> listRows,bool isWithAnswer,bool isReadThroughApi) {
			//The transactions' own are all in the API's answer: a payment that isn't there was deleted.
			List<CardRow> listRowsLeft=!isWithAnswer ? listRows.ToList() : listRows.Where(x => x.Kind!=CardRowKind.Transaction && x.Kind!=CardRowKind.Recurring).ToList();
			List<long> listPatNums=listRowsLeft.SelectMany(x => (x.Transaction?.UnallocatedSplits??new List<UnallocatedSplit>()).Select(y => y.PatNum)
				.Concat(x.Save?.PatNums??new List<long>()).Append(x.PatNum)).Where(x => x>0 && !DictPatients.ContainsKey(x)).Distinct().ToList();
			foreach(Patient patient in listPatNums.Count==0 ? new List<Patient>() : isReadThroughApi ? PatientsArea.PatientRows.GetMany(listPatNums) : Patients.GetLimForPats(listPatNums)) {
				DictPatients[patient.PatNum]=patient.GetNameLF();
			}
			List<long> listPayNums=listRowsLeft.SelectMany(x => new[] { x.PayNum,x.Transaction?.PossiblePayNum??0 }).Where(x => x>0 && !DictPayments.ContainsKey(x)).Distinct().ToList();
			foreach(Payment payment in listPayNums.Count==0 ? new List<Payment>() : isReadThroughApi ? ApiRows.GetMany<Payment>(listPayNums) : Payments.GetPayments(listPayNums)) {
				DictPayments[payment.PayNum]=(payment.PayDate,payment.PayAmt);
			}
			List<long> listAdjNums=listRowsLeft.SelectMany(x => x.Transaction?.KeptAdjNums??new List<long>()).Distinct().ToList();
			foreach(Adjustment adjustment in listAdjNums.Count==0 ? new List<Adjustment>() : isReadThroughApi ? ApiRows.GetMany<Adjustment>(listAdjNums) : Adjustments.GetMany(listAdjNums)) {
				DictAdjustments[adjustment.AdjNum]=GetAdjustment(adjustment.AdjDate,adjustment.AdjType,adjustment.AdjAmt);
			}
		}

		private static string GetAdjustment(DateTime adjDate,long adjType,double adjAmt) {
			return adjDate.ToShortDateString()+", "+Defs.GetName(DefCat.AdjTypes,adjType)+", "+adjAmt.ToStringNetFx("c");
		}
	}

	///<summary>What the box under the list says of a row.</summary>
	public sealed class CardRowText {
		///<summary>In bold.</summary>
		public string First { get; set; }="";
		public List<string> ListLines { get; }=new List<string>();

		public override string ToString() {
			return First+string.Concat(ListLines.Select(x => "\r\n"+x));
		}
	}

	public static class CardListText {
		internal const string LAN="FormCardTransactions";

		private static string G(string text) {
			return Lans.g(LAN,text);
		}

		#region Cells
		///<summary>What the state is called.</summary>
		public static string GetStatus(CardRow cardRow) {
			if(cardRow.Kept!=null) {
				bool isApproved=cardRow.Kept.Result==CardOutcome.Approved;
				if(cardRow.Kept.IsRefused) {
					return G("Approved, refused by the server");
				}
				return isApproved ? G("Approved, kept here") : cardRow.Kept.Result==CardOutcome.Declined ? G("Declined, kept here") : G("Answer kept here");
			}
			switch(cardRow.Kind) {
				case CardRowKind.Recurring:
					return G("Not known");
				case CardRowKind.Portal:
					return CardListReader.IsPortalDeclined(cardRow) ? G("Declined") : G("Approved");
				case CardRowKind.LedgerSave:
					return UnfinishedSaveText.GetStatus(cardRow.Save!);
			}
			CardTransaction cardTransaction=cardRow.Transaction!;
			switch(cardTransaction.State) {
				case CardListReader.StatePrepared:
					return G("Not sent yet");
				case CardListReader.StateSent:
					return G("Waiting for the answer");
				case CardListReader.StateDeclined:
					return G("Declined");
				case CardListReader.StateNotSent:
					return G("Not sent");
				case CardListReader.StateInDoubt:
					return G("Not known");
				case CardListReader.StateNotCharged:
					return G("Not charged");
			}
			if(cardTransaction.AccountState==CardTransactionCalls.AccountStateNeedsPerson) {
				return G("Approved, not on account");
			}
			if(cardTransaction.AccountState==CardListReader.AccountStateUnfinished) {
				return cardRow.IsToSettle ? G("Approved, recorded in part") : G("Approved, being recorded");
			}
			if(cardRow.IsToSettle) {
				return G("Approved, to check");
			}
			if(cardTransaction.VoidedByTransactionNum>0) {
				return G("Voided");
			}
			if(cardTransaction.AccountState==CardListReader.AccountStatePaymentDeleted) {
				return G("Approved, payment deleted");
			}
			return cardTransaction.Kind==CardKinds.Authorize ? G("On hold") : G("Approved");
		}

		public static string GetPatient(CardRow cardRow,CardListNames cardListNames) {
			if(cardRow.Kind==CardRowKind.Portal) {
				return cardRow.Portal!["Patient"].ToString()??"";
			}
			if(!string.IsNullOrEmpty(cardRow.Transaction?.ClaimPaymentCarrier)) {
				return cardRow.Transaction!.ClaimPaymentCarrier+" ("+G("insurer")+")";
			}
			return cardListNames.DictPatients.TryGetValue(cardRow.PatNum,out string? name) ? name : "";
		}

		///<summary>A refund and a void with a minus; "" while it isn't known.</summary>
		public static string GetAmount(CardRow cardRow) {
			if(cardRow.Amount==null) {
				return "";
			}
			bool isBack=cardRow.TransactionKind==CardKinds.Refund || cardRow.TransactionKind==CardKinds.Void;
			return (isBack ? -Math.Abs(cardRow.Amount.Value) : cardRow.Amount.Value).ToString("n2");
		}

		public static string GetWhen(CardRow cardRow) {
			return cardRow.DateTimeStarted.ToShortDateString()+" "+cardRow.DateTimeStarted.ToShortTimeString();
		}

		public static string GetTypeName(CardRow cardRow) {
			switch(cardRow.Kind) {
				case CardRowKind.Recurring:
					return G("Recurring");
				case CardRowKind.Portal:
					return G("Portal")+GetPortalType(cardRow);
				case CardRowKind.LedgerSave:
					return UnfinishedSaveText.GetTypeName(cardRow.Save!);
			}
			switch(cardRow.TransactionKind) {
				case CardKinds.Sale:
					return G("Sale");
				case CardKinds.DebitSale:
					return G("Debit");
				case CardKinds.Authorize:
					return G("Hold");
				case CardKinds.Force:
					return G("Voice approval");
				case CardKinds.Refund:
					return G("Refund");
				case CardKinds.Void:
					return G("Void");
				case CardKinds.SaveCard:
					return G("Card saved");
				case CardKinds.Adjust:
					return G("Amount changed");
				default:
					return cardRow.TransactionKind;
			}
		}

		///<summary>What the patient's own payment became later: a void or a return is a row of its own.</summary>
		private static string GetPortalType(CardRow cardRow) {
			string status=cardRow.Portal!["TransactionStatus"].ToString()??"";
			bool isVoid=status=="VOID";
			bool isReturn=status=="RETURN";
			if(CardListReader.IsXWeb(cardRow)) {
				isVoid=PIn.Int(status)==(int)XWebTransactionStatus.DtgPaymentVoided;
				isReturn=PIn.Int(status)==(int)XWebTransactionStatus.DtgPaymentReturned;
			}
			return isVoid ? ", "+G("void") : isReturn ? ", "+G("return") : "";
		}

		public static string GetCompanyName(CardRow cardRow) {
			if(cardRow.Kind==CardRowKind.Portal) {
				return CardListReader.IsXWeb(cardRow) ? "X-Web" : "PayConnect";
			}
			if(cardRow.Kind==CardRowKind.LedgerSave) {
				return "";
			}
			if(cardRow.IsUnreadable && cardRow.Source=="") {
				return G("the card company");//in a sentence; the column has GetCompanyCell
			}
			return GetCompanyName(cardRow.Source);
		}

		///<summary>GetCompanyName for the column: "Not known" where the API can't read it any more.</summary>
		public static string GetCompanyCell(CardRow cardRow) {
			return cardRow.IsUnreadable && cardRow.Source=="" ? G("Not known") : GetCompanyName(cardRow);
		}

		///<summary>A company's name by its source: "card company" for one that this build doesn't know.</summary>
		public static string GetCompanyName(string? source) {
			CardCompany? cardCompany=CardListReader.GetCompany(source);
			return cardCompany==null ? source==CreditCardSource.CareCredit.ToString() ? "CareCredit" : G("card company") : GetCompanyName(cardCompany.Value);
		}

		public static string GetCompanyName(CardCompany cardCompany) {
			switch(cardCompany) {
				case CardCompany.XCharge:
					return "X-Charge";
				case CardCompany.PayConnect:
					return "PayConnect";
				case CardCompany.PaySimple:
					return "PaySimple";
				case CardCompany.GlobalPaymentsV1:
					return "Global Payments V1";
				case CardCompany.GlobalPaymentsV2:
					return "Global Payments V2";
				default:
					return "X-Web";
			}
		}

		///<summary>The brand and the last four digits: "" while they aren't known.</summary>
		public static string GetCard(CardRow cardRow) {
			if(cardRow.Kind==CardRowKind.Portal) {
				string masked=CardNumberMask.Mask(cardRow.Portal!["MaskedAcctNum"].ToString());
				string digits=new string(masked.Where(char.IsAsciiDigit).ToArray());
				return digits.Length>=4 ? digits.Substring(digits.Length-4) : "";
			}
			CardTransaction? cardTransaction=cardRow.Transaction;
			return cardTransaction==null ? "" : ((cardTransaction.CardBrand??"")+" "+(cardTransaction.CardLast4??"")).Trim();
		}

		public static string GetWho(CardRow cardRow,CardListNames cardListNames) {
			long userNum=cardRow.Transaction?.UserNum??cardRow.Recurring?.UserNum??cardRow.Save?.UserNum??0;
			return userNum==0 ? "" : cardListNames.FuncGetUser(userNum);
		}

		public static string GetComputer(CardRow cardRow,CardListNames cardListNames) {
			string name=cardRow.Kind==CardRowKind.Kept ? cardListNames.ComputerName : cardRow.Transaction?.ComputerName??"";
			return name!="" && IsThisComputer(name,cardListNames) ? name+" ("+G("this")+")" : name;
		}

		private static bool IsThisComputer(string name,CardListNames cardListNames) {
			return string.Equals(name,cardListNames.ComputerName,StringComparison.OrdinalIgnoreCase);
		}

		public static string GetClinic(CardRow cardRow,CardListNames cardListNames) {
			if(cardRow.Kind==CardRowKind.Portal) {
				return cardRow.Portal!["Clinic"].ToString()??"";
			}
			if(cardRow.IsUnreadable && cardRow.Recurring!.ClinicNum==0) {
				return G("Not known");//0 is "none" for every other row, whose name would be wrong here
			}
			long? clinicNum=cardRow.Transaction?.ClinicNum??cardRow.Recurring?.ClinicNum??cardRow.Save?.ClinicNum;
			return clinicNum==null ? "" : cardListNames.FuncGetClinic(clinicNum.Value);
		}

		public static string GetPayment(CardRow cardRow,CardListNames cardListNames) {
			if(cardRow.Transaction?.AccountState==CardListReader.AccountStatePaymentDeleted) {
				return G("Deleted");
			}
			if(cardRow.PayNum==0) {
				return cardRow.Kind==CardRowKind.Portal && PIn.Long(cardRow.Portal!["PaymentNum"].ToString())!=0 ? G("Deleted") : "";
			}
			return cardListNames.DictPayments.TryGetValue(cardRow.PayNum,out (DateTime date,double amount) payment) ? GetPayment(payment)
				: cardListNames.IsPartOnly ? "" : G("Deleted");
		}

		public static string GetPayment((DateTime date,double amount) payment) {
			return payment.date.ToShortDateString()+", "+payment.amount.ToStringNetFx("n2");
		}
		#endregion Cells

		#region The box
		///<summary>The amount, positive, with the currency's sign; "" while it isn't known.</summary>
		public static string GetAmountText(CardRow cardRow) {
			return cardRow.Amount==null ? "" : Math.Abs(cardRow.Amount.Value).ToString("c");
		}

		///<summary>What somebody can look for in the card company's own list: the amount, the time, the terminal, the card and the numbers it was given.</summary>
		public static string GetLookFor(CardRow cardRow) {
			List<string> listParts=new List<string>();
			void add(string label,string? text) {
				if(!string.IsNullOrEmpty(text)) {
					listParts.Add(label==""  ? text! : label+" "+text);
				}
			}
			add("",GetAmountText(cardRow));
			add("",GetWhen(cardRow));
			add(G("terminal"),cardRow.Transaction?.TerminalID);
			add(G("card ending"),cardRow.Transaction?.CardLast4);
			add(G("number"),cardRow.Transaction?.TransactionID);
			add(G("order number"),string.IsNullOrEmpty(cardRow.Transaction?.ProcessorReference) ? cardRow.Transaction?.Reference??cardRow.Recurring?.Reference : cardRow.Transaction!.ProcessorReference);
			return string.Join(", ",listParts);
		}

		public static CardRowText GetBox(CardRow cardRow,CardListNames cardListNames) {
			if(cardRow.Kind==CardRowKind.LedgerSave) {
				return UnfinishedSaveText.GetBox(cardRow,cardListNames);
			}
			CardRowText cardRowText=GetBoxOfState(cardRow,cardListNames);
			string unallocated=cardRow.Transaction==null ? "" : GetUnallocated(cardRow.Transaction,x => cardListNames.DictPatients.TryGetValue(x,out string? name) ? name : "");
			if(unallocated!="") {
				cardRowText.ListLines.AddRange(unallocated.Split(new[] { "\r\n" },StringSplitOptions.None));
			}
			return cardRowText;
		}

		///<summary>When the approval was put on the account later, and what a part of it was for was gone by then: the parts that are prepayments now. "" for none. funcGetName: the name of a patient,
		///shown where a part is another one's than the transaction's.</summary>
		public static string GetUnallocated(CardTransaction cardTransaction,Func<long,string> funcGetName) {
			List<UnallocatedSplit> listSplits=cardTransaction.UnallocatedSplits??new List<UnallocatedSplit>();
			if(listSplits.Count==0) {
				return "";
			}
			string recorded=cardTransaction.Kind==CardKinds.Refund ? G("The refund is recorded, but") : cardTransaction.Kind==CardKinds.Void ? G("The void is recorded, but") : G("The payment is recorded, but");
			string getAmount(UnallocatedSplit unallocatedSplit) {
				string name=unallocatedSplit.PatNum==cardTransaction.PatNum ? "" : funcGetName(unallocatedSplit.PatNum);
				return Math.Abs(unallocatedSplit.SplitAmt).ToString("c")+(name=="" ? "" : " "+G("of")+" "+name);
			}
			if(listSplits.Count==1) {
				return recorded+" "+getAmount(listSplits[0])+" "+G("could not go to")+" "+GetWhatIsGone(listSplits[0])+" "+G("any more: it is a prepayment now.");
			}
			return recorded+" "+G("these amounts could not go to what they were for any more. They are prepayments now:")+"\r\n"
				+string.Join("\r\n",listSplits.Select(x => getAmount(x)+", "+GetWhatIsGone(x)));
		}

		private static string GetWhatIsGone(UnallocatedSplit unallocatedSplit) {
			return unallocatedSplit.PayPlanNum>0 || unallocatedSplit.PayPlanChargeNum>0 ? G("its payment plan") : unallocatedSplit.AdjNum>0 ? G("its adjustment") : G("its procedure");
		}

		private static CardRowText GetBoxOfState(CardRow cardRow,CardListNames cardListNames) {
			CardRowText cardRowText=new CardRowText();
			List<string> listLines=cardRowText.ListLines;
			string company=GetCompanyName(cardRow);
			string lookFor=G("Look for it at")+" "+company+": "+GetLookFor(cardRow)+".";
			if(cardRow.Kept!=null) {
				cardRowText.First=cardRow.Kept.IsRefused ? G("The server doesn't take this answer:")+" "+cardRow.Kept.Reason : G("This computer has the card company's answer, and the server doesn't have it yet.");
				if(cardRow.Kept.IsRefused) {
					listLines.Add(GetApproved(cardRow.TransactionKind)+" "+G("That is not on the account."));
					listLines.Add(GetKeptNumbers(cardRow));
				}
				else {
					listLines.Add(G("It is sent again by itself. Send Now sends it at once."));
				}
				listLines.Add(G("Do not run the card again."));
				return cardRowText;
			}
			if(cardRow.Kind==CardRowKind.Recurring) {
				cardRowText.First=G("Nobody knows whether this card was charged.");
				listLines.Add(G("It is a recurring charge. The card company was asked, and its answer did not arrive."));
				if(cardRow.IsUnreadable) {
					listLines.Add(G("The server can't read the details that it kept of this charge any more. The amount and the time are right."));
				}
				listLines.Add(lookFor);
				listLines.Add(G("Until it is settled, the card is left out of the recurring charges."));
				return cardRowText;
			}
			if(cardRow.Kind==CardRowKind.Portal) {
				cardRowText.First=CardListReader.IsPortalDeclined(cardRow) ? G("The patient tried to pay online, and the card company declined the card.") : G("A payment of the patient portal.");
				listLines.Add(company+", "+G("number")+" "+cardRow.Portal!["TransactionID"]);
				return cardRowText;
			}
			CardTransaction cardTransaction=cardRow.Transaction!;
			switch(cardTransaction.State) {
				case CardListReader.StatePrepared:
					cardRowText.First=G("The card company was not asked yet.");
					listLines.Add(G("If nobody runs the card, this ends by itself after a while."));
					return cardRowText;
				case CardListReader.StateSent:
					cardRowText.First=G("The card company was asked, and its answer is not here yet.");
					listLines.Add(G("Do not run the card again. If the answer doesn't come within a few minutes, this is under To settle."));
					return cardRowText;
				case CardListReader.StateDeclined:
					cardRowText.First=G("The card company declined this.");
					listLines.Add(G("No money moved, and nothing is on the account."));
					return cardRowText;
				case CardListReader.StateNotSent:
					cardRowText.First=G("The card company was never asked.");
					listLines.Add(G("No money moved, and nothing is on the account."));
					return cardRowText;
				case CardListReader.StateNotCharged:
					cardRowText.First=G("The card was not charged.");
					string userSettled=cardTransaction.SettledByUserNum>0 ? cardListNames.FuncGetUser(cardTransaction.SettledByUserNum.Value) : "";
					if(userSettled!="") {
						listLines.Add(userSettled+" "+G("looked it up at")+" "+company+".");
					}
					return cardRowText;
				case CardListReader.StateInDoubt:
					cardRowText.First=GetNotKnown(cardTransaction.Kind);
					listLines.Add(G("The card company was asked, and its answer did not arrive."));
					listLines.Add(lookFor);
					if(!string.IsNullOrEmpty(cardTransaction.ComputerName) && !IsThisComputer(cardTransaction.ComputerName,cardListNames)) {
						listLines.Add(G("If this computer is on, open Card Transactions there first, because it may have the answer:")+" "+cardTransaction.ComputerName);
					}
					if(cardTransaction.PatNum>0) {
						listLines.Add(G("Until it is settled, the same amount cannot be run again for this patient."));
					}
					return cardRowText;
			}
			if(!cardRow.IsToSettle) {
				cardRowText.First=GetApproved(cardTransaction.Kind);
				if(cardTransaction.AccountState==CardListReader.AccountStateUnfinished) {
					listLines.Add(G("The server is putting it on the account."));
				}
				else if(cardTransaction.VoidedByTransactionNum>0) {
					listLines.Add(G("It was voided later."));
				}
				else if(cardTransaction.AccountState==CardListReader.AccountStatePaymentDeleted) {
					listLines.Add(G("The payment was deleted, and the charge was kept."));
				}
				if(cardTransaction.IsPartial==true) {
					listLines.Add(G("The card company approved less than was asked for:")+" "+(cardTransaction.Amount??0).ToString("c"));
				}
				listLines.Add(company+": "+GetLookFor(cardRow));
				return cardRowText;
			}
			List<string> listToDo=GetToDo(cardRow,cardListNames);
			cardRowText.First=listToDo[0];
			listLines.AddRange(listToDo.Skip(1));
			listLines.Add(company+": "+GetLookFor(cardRow));
			return cardRowText;
		}

		public static string GetNotKnown(string kind) {
			switch(kind) {
				case CardKinds.Refund:
					return G("Nobody knows whether the money was given back.");
				case CardKinds.Void:
					return G("Nobody knows whether the charge was voided.");
				case CardKinds.Authorize:
					return G("Nobody knows whether the amount is held on the card.");
				case CardKinds.SaveCard:
					return G("Nobody knows whether the card company stored the card.");
				case CardKinds.Adjust:
					return G("Nobody knows whether the amount of the charge was changed.");
				default:
					return G("Nobody knows whether this card was charged.");
			}
		}

		public static string GetApproved(string kind) {
			switch(kind) {
				case CardKinds.Refund:
					return G("The money was given back to the card.");
				case CardKinds.Void:
					return G("The charge was voided.");
				case CardKinds.Authorize:
					return G("The amount is held on the card.");
				case CardKinds.SaveCard:
					return G("The card company stored the card.");
				case CardKinds.Adjust:
					return G("The amount of the charge was changed.");
				default:
					return G("The card was charged.");
			}
		}

		///<summary>What was approved, with the company's number, for a payment that is typed by hand.</summary>
		public static string GetKeptNumbers(CardRow cardRow) {
			KeptCardResult keptCardResult=cardRow.Kept!;
			return (keptCardResult.Amount==null ? "" : keptCardResult.Amount.Value.ToString("c")+", ")+GetCompanyName(keptCardResult.Source)+", "+G("number")+" "+keptCardResult.Number
				+(keptCardResult.DateTimeAnswered.Year<1880 ? "" : ", "+keptCardResult.DateTimeAnswered.ToShortDateString()+" "+keptCardResult.DateTimeAnswered.ToShortTimeString());
		}

		///<summary>What somebody has to do about an approval: a sentence or two for each reason, the ones that are answered with a question first.</summary>
		public static List<string> GetToDo(CardRow cardRow,CardListNames cardListNames) {
			CardTransaction cardTransaction=cardRow.Transaction!;
			List<string> listToDo=new List<string>();
			bool isKnown=false;
			foreach(string reason in _arrayReasons) {
				if(!cardRow.HasReason(reason)) {
					continue;
				}
				isKnown=true;
				listToDo.AddRange(GetToDo(reason,cardTransaction,cardListNames));
			}
			if(!isKnown) {//a reason that this build doesn't know
				listToDo.Add(G("Somebody has to look at this card transaction and at the patient's account."));
			}
			return listToDo;
		}

		public const string ReasonInDoubt="InDoubt";
		public const string ReasonNeedsPerson="NeedsPerson";
		public const string ReasonUnfinished="Unfinished";
		public const string ReasonLateApproval="LateApproval";
		public const string ReasonSecondCharge="SecondCharge";
		public const string ReasonResultDiffers="ResultDiffers";
		public const string ReasonAccountingEntry="AccountingEntry";
		public const string ReasonDepositAmount="DepositAmount";
		public const string ReasonNotesMissing="NotesMissing";
		public const string ReasonRefundAdjustments="RefundAdjustments";
		private static readonly string[] _arrayReasons={ ReasonInDoubt,ReasonNeedsPerson,ReasonUnfinished,ReasonSecondCharge,ReasonLateApproval,ReasonResultDiffers,ReasonAccountingEntry,
			ReasonDepositAmount,ReasonNotesMissing,ReasonRefundAdjustments };

		///<summary>The payment on the account that may be this approval. One that was typed with the company's number can have another amount: both are named then, for a person to compare. The sign isn't
		///compared, since a void and a refund are positive here.</summary>
		public static string GetPossiblePayment(CardTransaction cardTransaction,CardListNames cardListNames) {
			if(!cardListNames.DictPayments.TryGetValue(cardTransaction.PossiblePayNum??0,out (DateTime date,double amount) payment)) {
				return G("A payment on the account may be this one already.");
			}
			string text=G("A payment on the account may be this one already:")+" "+GetPayment(payment);
			decimal approved=Math.Abs(cardTransaction.AmountApproved??cardTransaction.Amount??0);
			decimal onAccount=Math.Round(Math.Abs((decimal)payment.amount),2);
			return approved==onAccount ? text : text+"\r\n"+G("The amounts differ. Approved:")+" "+approved.ToString("c")+". "+G("On the account:")+" "+onAccount.ToString("c")+".";
		}

		private static List<string> GetToDo(string reason,CardTransaction cardTransaction,CardListNames cardListNames) {
			string approved=(cardTransaction.AmountApproved??cardTransaction.Amount??0).ToString("c");
			switch(reason) {
				case ReasonInDoubt:
					return new List<string> { GetNotKnown(cardTransaction.Kind) };
				case ReasonNeedsPerson:
					List<string> listTexts=new List<string> { GetApproved(cardTransaction.Kind)+" "+G("That is not on the account.") };
					if(cardTransaction.PossiblePayNum>0 && cardListNames.DictPayments.ContainsKey(cardTransaction.PossiblePayNum.Value)) {
						listTexts.Add(GetPossiblePayment(cardTransaction,cardListNames));
					}
					return listTexts;
				case ReasonUnfinished:
					return new List<string> { G("It is on the account in part only, and the server can't go on, because somebody has changed the account since."),G("Put the account right by hand. Then press Settle.") };
				case ReasonSecondCharge:
					return new List<string> { G("The card was charged twice for one payment."),G("Void one of the two, unless the patient meant to pay twice.") };
				case ReasonLateApproval:
					return new List<string> { G("The card company's answer came late, and the payment was put on the account then."),G("See that the payment is on the account only once.") };
				case ReasonResultDiffers:
					return new List<string> { G("Another result was reported later than the one recorded."),G("Look at the card company which one is right, and correct the account if it has to be.") };
				case ReasonAccountingEntry:
					return new List<string> { G("Its accounting transaction could not be made.")+GetSkipReason(cardTransaction.AccountingSkipReason),G("Make it by hand in Accounting.") };
				case ReasonDepositAmount:
					return new List<string> { G("The payment is on a deposit and kept its amount, though another one was approved:")+" "+approved,G("Correct the deposit and the payment.") };
				case ReasonNotesMissing:
					return new List<string> { G("The adjustments of this refund have no notes. Add them in the account.") };
				case ReasonRefundAdjustments:
					List<string> listAdjustments=new List<string> { G("The refund was voided, and these adjustments that were made with it are still on the account. Delete them if the work is not refunded:") };
					listAdjustments.AddRange((cardTransaction.KeptAdjNums??new List<long>()).Where(x => cardListNames.DictAdjustments.ContainsKey(x)).Select(x => cardListNames.DictAdjustments[x]));
					return listAdjustments;
				default:
					return new List<string>();
			}
		}

		private static string GetSkipReason(string? reason) {
			switch(reason) {
				case "Locked":
					return " "+G("The day is locked in Accounting.");
				case "EntriesDiffer":
					return " "+G("The payment's accounting transaction was changed by hand.");
				case "AccountInactive":
					return " "+G("The account is inactive.");
				default:
					return "";
			}
		}
		#endregion The box
	}
}
