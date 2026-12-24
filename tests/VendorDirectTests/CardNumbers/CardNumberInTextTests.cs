// Card numbers typed into a note (docs/specs/api-ledger.md, section 9, number 77): masked wherever the program stores, sends or keeps the note, and nothing else in it. The cases are the OpenPMS
// API's too (tests/Shared/CardNumberCases.cs). The numbers are the card networks' published test numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using CardNumberTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.VendorDirect;

namespace VendorDirectTests.CardNumbers {
	[TestClass]
	public class CardNumberInTextTests {
		[TestMethod]
		public void MaskText_MasksTheCard_AndLeavesTheRest() {
			foreach((string typed,string stored) in CardNumberCases.GetAll()) {
				Assert.AreEqual(stored,CardNumberMask.MaskText(typed),typed);
				Assert.AreEqual(stored,CardNumberMask.MaskText(stored),"Masked twice: "+typed);
				Assert.AreEqual(typed.Length,stored.Length,typed);
			}
			Assert.AreEqual("",CardNumberMask.MaskText(null));
		}

		[TestMethod]
		public void MaskText_NoCard_WhereStaffTypeTelephoneNumbersAndDates() {
			foreach(string text in CardNumberCases.GetRandomKept(30000)) {
				Assert.AreEqual(text,CardNumberMask.MaskText(text));
			}
		}

		[TestMethod]
		public void MaskText_Twice_ChangesNothingMore() {
			int countMasked=0;
			foreach(string text in CardNumberCases.GetRandomMixed(20000)) {
				string stored=CardNumberMask.MaskText(text);
				countMasked+=stored==text ? 0 : 1;
				Assert.AreEqual(stored,CardNumberMask.MaskText(stored),text);
			}
			Assert.IsTrue(countMasked>5000,countMasked.ToString());
		}

		///<summary>A transaction's own number stays wherever it is, a card beside it does not. A short number is no card, and does not protect a card that it is a part of.</summary>
		[TestMethod]
		public void MaskText_TheTransactionsOwnNumberStays() {
			Assert.AreEqual("Paid 4111111111111111, card XXXXXXXXXXXX4444 ***",CardNumberMask.MaskText("Paid 4111111111111111, card 5555555555554444 123",null,"","4111111111111111"));
			Assert.AreEqual("Paid 4111-1111-1111-1111, card XXXX XXXX XXXX 4444 ***",CardNumberMask.MaskText("Paid 4111-1111-1111-1111, card 5555 5555 5555 4444 123","4111111111111111"),"In groups.");
			Assert.AreEqual("XXXXXXXXXXXX1111",CardNumberMask.MaskText("4111111111111111","41111111111111"),"Only the whole number.");
			Assert.AreEqual("Paid R-4111111111111111",CardNumberMask.MaskText("Paid R-4111111111111111","R-4111111111111111"));
			foreach(string authCode in new[] { "111111","1111","4111","1" }) {
				Assert.AreEqual("XXXX XXXX XXXX 1111, XXXXXXXXXXXX1111",CardNumberMask.MaskText("4111 1111 1111 1111, 4111111111111111",authCode),authCode);
			}
		}

		///<summary>The number a void needs stays in every company's note, though it looks like a card's, and the void still finds it. A card that staff typed below it is masked.</summary>
		[TestMethod]
		public void ANote_KeepsTheProcessorsNumber_AndTheVoidFindsIt() {
			foreach((string company,string note,string number) in CardNumberCases.GetCompanyNotes()) {
				Assert.AreEqual(number,CardNumberCases.GetNumberToVoid(note),"Before: "+company);
				string typed=note.TrimEnd()+"\r\nPaid with 6011 1111 1111 1117 0530 123";
				string stored=note.TrimEnd()+"\r\nPaid with XXXX XXXX XXXX 1117 0530 ***";
				Assert.AreEqual(stored,CardNote.WithoutCardNumbers(typed),company);
				Assert.AreEqual(stored,CardNote.WithoutCardData(typed),company);
				Assert.AreEqual(number,CardNumberCases.GetNumberToVoid(stored),company);
			}
		}

		[TestMethod]
		[DataRow("CareCredit Sale - Ref ID: 4111111111111111 - Amount: $1.00")]
		[DataRow("AUTH CODE=000064\r\nTRANSACTION NUMBER=4111111111111111\r\nACCOUNT=XXXXXXXXXXXX1111")]
		[DataRow("PayConnect gave no result for a card sale of $1.00, terminal T1, invoice number 4111111111111111. It may or may not have gone through.")]
		[DataRow("order ID 378282246310005, order number 5555555555554444")]
		public void ANote_KeepsWhatStandsBehindAProcessorsLabel(string note) {
			Assert.AreEqual(note,CardNote.WithoutCardNumbers(note));
		}

		[TestMethod]
		public void ANote_KeepsTheProcessorsNumber_BehindALabelInTheUsersLanguage() {
			string note="Numero: 4111111111111111\r\nTarjeta: 4111111111111111";
			Assert.AreEqual("Numero: 4111111111111111\r\nTarjeta: XXXXXXXXXXXX1111",CardNote.WithoutCardNumbers(note,Array.Empty<string?>(),
				(classType,label) => classType=="FormPayment" ? label.Replace("Ref Number","Numero") : label));
		}

		///<summary>A processor's own account line is masked by its label, whatever number stands there; a note that staff typed is not: a bank account is no card.</summary>
		[TestMethod]
		public void AnAccountLine_IsMaskedInAnAnswer_NotInWhatStaffTyped() {
			Assert.AreEqual("Account: XXXXXXXXXXXX9012",CardNote.WithoutCardData("Account: 123456789012"));
			Assert.AreEqual("Account: 123456789012",CardNote.WithoutCardNumbers("Account: 123456789012"));
		}
	}
}
