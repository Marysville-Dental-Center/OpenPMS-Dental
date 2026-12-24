// Which transaction a void or a refund takes out of a payment's note (docs/specs/api-ledger.md, section 9, number 78): the only one there is; the charge that completed an authorization; none when it
// would be a guess. Synthetic numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;

namespace VendorDirectTests.CardNumbers {
	[TestClass]
	public class CardTransactionToVoidTests {
		private static readonly string[] _arrayCompanies={ "PayConnect","PaySimple","X-Charge","Global Payments V1, the terminal","Global Payments V1, the web page","Global Payments V2" };
		///<summary>In the program's own language.</summary>
		private static readonly Func<string,string,string> _english=(classType,label) => label;

		///<summary>What each company's answer makes in the note. type: sale, auth, force, void or refund.</summary>
		private static string MakeAnswer(string company,string type,string number,string amount,Func<string,string,string>? translate=null) {
			translate??=_english;
			string label(string classType,string text) => translate(classType,text);
			switch(company) {
				case "PayConnect":
					return label("FormPayment","Transaction Type")+": "+(type=="refund" ? "RETURN" : type.ToUpperInvariant())+"\r\n"+label("FormPayment","Status")+": Approved\r\n"+label("FormPayment","Amount")+": $"+amount
						+"\r\nAccount: XXXXXXXXXXXX1111\r\nAuth Code: 000064\r\n"+label("FormPayment","Ref Number")+": "+number;
				case "PaySimple":
					return label("PaySimple","Transaction Type")+": "+(type=="refund" ? "RETURN" : type.ToUpperInvariant())+"\r\nStatus: Authorized\r\nAuth Code: 000064\r\n"+label("PaySimple","Amount")+": "+amount+"\r\n"
						+label("PaySimple","PaySimple Transaction Number")+": "+number;
				case "X-Charge":
					return "RESULT=SUCCESS\r\nTYPE="+new Dictionary<string,string> { ["sale"]="Purchase",["auth"]="PreAuthorization",["force"]="Force",["void"]="Void",["refund"]="Return" }[type]+"\r\nAPPROVALCODE=000064"
						+"\r\nXCTRANSACTIONID="+number+"\r\nACCOUNT=XXXXXXXXXXXX1111\r\nAPPROVEDAMOUNT="+amount;
				case "Global Payments V1, the terminal":
					return label("EdgeExpress","TRANSACTIONTYPE:")+" "+new Dictionary<string,string> { ["sale"]="CreditSale",["auth"]="CreditAuth",["force"]="CreditOnlineCapture",["void"]="CreditVoid",["refund"]="CreditReturn" }[type]
						+"\r\nRESULTMSG: Success\r\nAPPROVEDAMOUNT: "+amount+"\r\nTRANSACTIONID: "+number;
				case "Global Payments V1, the web page"://it does not say what it was
					return label("XWebResponse","Amount:")+" "+amount+"\r\nCard Number: XXXXXXXXXXXX1111\r\n"+label("XWebResponse","Transaction ID:")+" "+number+"\r\nResponse: Approval";
				default:
					return "Global Payments V2\r\n"+label("GlobalPayments","Transaction Type")+": "+label("GlobalPayments",type=="void" ? "Void" : type=="refund" ? "Refund" : "Sale")+"\r\nAmount: $"+amount+"\r\n"
						+GlobalPaymentsV2.NoteLabelTransaction+": "+number;
			}
		}

		private static string GetNumber(CardTransactionToVoid cardTransactionToVoid) {
			return cardTransactionToVoid.RefNum+cardTransactionToVoid.TransactionId+cardTransactionToVoid.PaySimplePaymentId+cardTransactionToVoid.GlobalPaymentsV2Id;
		}

		private static void AssertTaken(string number,string amount,string note,string message,Func<string,string,string>? translate=null) {
			CardTransactionToVoid cardTransactionToVoid=CardTransactionToVoid.ParseNote(note,translate??_english);
			Assert.AreEqual(number,GetNumber(cardTransactionToVoid),message);
			Assert.IsFalse(cardTransactionToVoid.IsUnclear,message);
			Assert.AreEqual(amount,cardTransactionToVoid.Amount.TrimStart('$'),message);
		}

		private static void AssertUnclear(string note,string message) {
			CardTransactionToVoid cardTransactionToVoid=CardTransactionToVoid.ParseNote(note,_english);
			Assert.IsTrue(cardTransactionToVoid.IsUnclear,message);
			Assert.AreEqual("",GetNumber(cardTransactionToVoid)+cardTransactionToVoid.Amount,message);
		}

		[TestMethod]
		public void OneAnswer_IsTaken_AlsoTwice_AndWithStaffsText() {
			foreach(string company in _arrayCompanies) {
				string answer=MakeAnswer(company,"sale","77001","50.00");
				AssertTaken("77001","50.00",answer,company);
				AssertTaken("77001","50.00","Front desk\r\n"+answer+"\r\nCall 425-555-0123\r\n"+answer,company+", twice");
				Assert.AreEqual("77001",GetNumber(CardTransactionToVoid.Parse(answer,_english)),company);
			}
			Assert.AreEqual("",GetNumber(CardTransactionToVoid.ParseNote("Front desk",_english)));
			Assert.IsFalse(CardTransactionToVoid.ParseNote(null,_english).IsUnclear);
		}

		///<summary>Two different transactions: which one is to be voided would be a guess, so neither is.</summary>
		[TestMethod]
		public void TwoDifferentNumbers_NoneIsTaken() {
			foreach(string company in _arrayCompanies) {
				foreach(string company2 in _arrayCompanies) {
					AssertUnclear(MakeAnswer(company,"sale","77001","50.00")+"\r\n"+MakeAnswer(company2,"sale","77002","20.00"),company+", "+company2);
				}
				AssertUnclear(MakeAnswer(company,"sale","77001","50.00")+"\r\n"+MakeAnswer(company,"void","77002","50.00"),company+": a void is no charge to void");
				AssertUnclear(MakeAnswer(company,"sale","XXXXXXXXXXXX1111","50.00"),company+": a number that is masked");
			}
		}

		///<summary>An authorization and the charge that completes it are one payment: the charge's number and amount count. A void or a refund behind an authorization does not complete it.</summary>
		[TestMethod]
		public void AnAuthorization_GivesWayToTheChargeBehindIt_AndToNothingElse() {
			foreach(string company in _arrayCompanies.Where(x => x!="Global Payments V1, the web page" && x!="Global Payments V2")) {//The one doesn't say its type, the other authorizes nothing here.
				string authorization=MakeAnswer(company,"auth","77001","60.00");
				foreach(string type in new[] { "sale","force" }) {
					AssertTaken("77002","50.00",authorization+"\r\n"+MakeAnswer(company,type,"77002","50.00"),company+", "+type);
				}
				foreach(string type in new[] { "void","refund","auth" }) {
					AssertUnclear(authorization+"\r\n"+MakeAnswer(company,type,"77002","50.00"),company+", "+type);
				}
				AssertUnclear(MakeAnswer(company,"sale","77002","50.00")+"\r\n"+authorization,company+": behind the charge");
				AssertUnclear(authorization+"\r\n"+MakeAnswer("Global Payments V1, the web page","sale","77002","50.00"),company+": an answer without a type");
				AssertTaken("77001","60.00",authorization,company+", alone");
			}
		}

		///<summary>The program in another language writes the labels in it, and Global Payments V2's types too.</summary>
		[TestMethod]
		public void LabelsInTheUsersLanguage_AreRead() {
			string translate(string classType,string label) => label.Replace("Transaction Type","Tipo").Replace("TRANSACTIONTYPE","TIPO").Replace("Ref Number","Numero").Replace("Transaction ID","Transaccion")
				.Replace("PaySimple Transaction Number","Numero de PaySimple").Replace("Amount","Importe").Replace("Void","Anular");
			foreach(string company in _arrayCompanies) {
				string answer=MakeAnswer(company,"sale","77001","50.00",translate);
				Assert.AreEqual("77001",GetNumber(CardTransactionToVoid.ParseNote(answer,translate)),company);
				Assert.IsTrue(CardTransactionToVoid.ParseNote(answer+"\r\n"+MakeAnswer(company,"sale","77002","50.00",translate),translate).IsUnclear,company);
			}
			foreach(string company in new[] { "PayConnect","PaySimple","Global Payments V1, the terminal" }) {
				string authorization=MakeAnswer(company,"auth","77001","60.00",translate);
				Assert.IsTrue(CardNote.IsAuthorizationOnly(authorization,translate),company);
				Assert.IsFalse(CardNote.IsAuthorizationOnly(authorization+"\r\n"+MakeAnswer(company,"sale","77002","50.00",translate),translate),company);
				Assert.IsFalse(CardNote.IsAuthorizationOnly("Front desk",translate));
				AssertTaken("77002","50.00",authorization+"\r\n"+MakeAnswer(company,"force","77002","50.00",translate),company,translate);
			}
			Assert.IsTrue(CardTransactionToVoid.ParseNote(MakeAnswer("PayConnect","auth","77001","50.00",translate)+"\r\n"+MakeAnswer("Global Payments V2","void","77002","50.00",translate),translate).IsUnclear);
		}

		///<summary>X-Charge's debit card is given its money back in another way.</summary>
		[TestMethod]
		public void ADebitCardOfXCharge_IsKnown() {
			string answer=MakeAnswer("X-Charge","sale","77001","50.00").Replace("TYPE=Purchase","TYPE=Debit Purchase");
			Assert.IsTrue(CardTransactionToVoid.ParseNote(answer,_english).IsDebit);
			Assert.IsTrue(CardTransactionToVoid.Parse(answer,_english).IsDebit);
			Assert.IsFalse(CardTransactionToVoid.Parse(answer,_english).IsEdgeExpress);
			Assert.IsTrue(CardTransactionToVoid.Parse(MakeAnswer("Global Payments V1, the terminal","sale","77001","50.00"),_english).IsEdgeExpress);
		}
	}
}
