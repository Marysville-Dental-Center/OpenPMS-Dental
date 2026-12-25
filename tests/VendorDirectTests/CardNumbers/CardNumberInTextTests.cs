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

		///<summary>The expiration as a card has it, with a slash. The OpenPMS API reads it the same way; the fork step for older notes (2026122420) leaves such a code, so these are not among the
		///cases that the step is held to.</summary>
		[TestMethod]
		[DataRow("4111 1111 1111 1111 05/30 123","XXXX XXXX XXXX 1111 05/30 ***")]
		[DataRow("4111111111111111 5/2030 123 ok","XXXXXXXXXXXX1111 5/2030 *** ok")]
		[DataRow("4111-1111-1111-1111 - 05/2030-123","XXXX-XXXX-XXXX-1111 - 05/2030-***")]
		[DataRow("378282246310005 05/30 1234","XXXXXXXXXXX0005 05/30 ****")]
		[DataRow("3056 930902 5904 12/27 123 98660","XXXX XXXXXX 5904 12/27 *** 98660")]
		[DataRow("4111111111111111011 05/30 456","XXXXXXXXXXXX1111*** 05/30 ***")]
		[DataRow("4111111111111111 05/30 123, 5555 5555 5555 4444 06/31 456","XXXXXXXXXXXX1111 05/30 ***, XXXX XXXX XXXX 4444 06/31 ***")]
		//No code: the wrong length, an amount, a telephone number, another date, no month.
		[DataRow("4111111111111111 05/30","XXXXXXXXXXXX1111 05/30")]
		[DataRow("4111111111111111 05/30 1234","XXXXXXXXXXXX1111 05/30 1234")]
		[DataRow("4111111111111111 05/30 123.45","XXXXXXXXXXXX1111 05/30 123.45")]
		[DataRow("4111111111111111 05/30 425-555-0123","XXXXXXXXXXXX1111 05/30 425-555-0123")]
		[DataRow("4111111111111111 05/30/2026 123","XXXXXXXXXXXX1111 05/30/2026 123")]
		[DataRow("4111111111111111 13/30 123","XXXXXXXXXXXX1111 13/30 123")]
		[DataRow("4111111111111112 05/30 123","4111111111111112 05/30 123")]
		public void MaskText_ACodeBehindAnExpirationWithASlash(string typed,string stored) {
			Assert.AreEqual(stored,CardNumberMask.MaskText(typed));
			Assert.AreEqual(stored,CardNumberMask.MaskText(stored),"Twice.");
			Assert.AreEqual(stored,CardNote.WithoutCardNumbers(typed,null));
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

		///<summary>However long a text is and whatever is in it, it is read to its end, in a moment: a save never hangs, and no card is missed.</summary>
		[TestMethod]
		public void ALongText_IsReadToItsEnd_InAMoment() {
			foreach((string name,string text,bool _) in CardNumberCases.GetLong().Append(("signs of two characters",string.Concat(Enumerable.Repeat("\U0001F600",15000))+"4111 1111 1111 1111\U0001F4B3",false))) {
				string expected=text.Replace("4111 1111 1111 1111","XXXX XXXX XXXX 1111");
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				Assert.AreEqual(expected,CardNumberMask.MaskText(text),name);
				Assert.AreEqual(expected,CardNote.WithoutCardNumbers(text,"Ref Number: 5\r\n"+text.Substring(0,text.Length/2)),name);
				Assert.AreEqual(expected,CardNote.WithoutCardData(text,null,"5555555555554444"),name);
				Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(10),name+": "+stopwatch.Elapsed);
			}
			//Very many cards, each with a code.
			string cards=string.Join(" , ",Enumerable.Repeat("4111 1111 1111 1111 0530 123",20000));
			Assert.AreEqual(cards.Replace("4111 1111 1111 1111 0530 123","XXXX XXXX XXXX 1111 0530 ***"),CardNumberMask.MaskText(cards));
		}

		///<summary>At the time limit of a search the text is neither stored nor sent: the save is refused with a message, without the text in it.</summary>
		[TestMethod]
		public void ASearchThatTakesTooLong_RefusesTheText() {
			CardNumberCheckException exception=Assert.ThrowsExactly<CardNumberCheckException>(() => CardNumberMask.Check<string>(() => throw new System.Text.RegularExpressions.RegexMatchTimeoutException(
				"Card 4111111111111111","[0-9]",TimeSpan.FromSeconds(5))));
			StringAssert.Contains(exception.Message,"nothing was saved");
			Assert.IsFalse(exception.ToString().Contains("4111"));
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

		///<summary>The number a void needs stays in every company's note, though it looks like a card's, and the void still finds it: when the note is stored with a card run's text, and when staff edit the
		///stored note. A card that staff type below it is masked.</summary>
		[TestMethod]
		public void ANote_KeepsTheProcessorsNumber_AndTheVoidFindsIt() {
			foreach((string company,string note,string number) in CardNumberCases.GetCompanyNotes()) {
				Assert.AreEqual(number,CardNumberCases.GetNumberToVoid(note),"Before: "+company);
				string typed="Front desk\r\n"+note.TrimEnd()+"\r\nPaid with 6011 1111 1111 1117 0530 123";
				string stored="Front desk\r\n"+note.TrimEnd()+"\r\nPaid with XXXX XXXX XXXX 1117 0530 ***";
				Assert.AreEqual(stored,CardNote.WithoutCardNumbers(typed,note),company);
				Assert.AreEqual(stored,CardNote.WithoutCardData(typed,note),company);
				Assert.AreEqual(number,CardNumberCases.GetNumberToVoid(stored),company);
				Assert.AreEqual(stored+", later",CardNote.WithoutCardNumbers(stored+", later",stored),"Edited: "+company);
				Assert.AreEqual(stored,CardNote.WithoutCardNumbers(typed,null,number),"The rows have the number: "+company);
				Assert.IsFalse(CardNote.WithoutCardNumbers(typed,"Another note").Contains(number),"Nobody knows it: "+company);
			}
		}

		[TestMethod]
		[DataRow("CareCredit Sale - Ref ID: 4111111111111111 - Amount: $1.00")]
		[DataRow("AUTH CODE=000064\r\nTRANSACTION NUMBER=4111111111111111\r\nACCOUNT=XXXXXXXXXXXX1111")]
		[DataRow("PayConnect gave no result for a card sale of $1.00, terminal T1, invoice number 4111111111111111. It may or may not have gone through.")]
		[DataRow("order ID 378282246310005, order number 5555555555554444")]
		[DataRow("Terminal command: 4111111111111111\r\nReference Number: 5555555555554444")]
		[DataRow("XC2_ID=4111111111111111\r\nRESULTMSG: 5555555555554444")]
		public void ANote_KeepsWhatStoodBehindAProcessorsLabel_AndMasksWhatStaffTypeThere(string note) {
			Assert.AreEqual(note,CardNote.WithoutCardNumbers(note,note));
			Assert.AreEqual(note+"\r\nCall 425-555-0123",CardNote.WithoutCardNumbers(note+"\r\nCall 425-555-0123","Earlier\r\n"+note));
			foreach(string number in new[] { "4111111111111111","5555555555554444","378282246310005" }) {
				string typed=note.Replace("4111111111111111",number).Replace("5555555555554444",number).Replace("378282246310005",number);
				Assert.IsFalse(CardNote.WithoutCardNumbers(typed,null).Contains(number),"Typed behind the label: "+typed);
				Assert.IsFalse(CardNote.WithoutCardNumbers(typed,"Ref Number: 6011111111111117").Contains(number),"Another number was known: "+typed);
			}
		}

		///<summary>These are no processor's lines, whatever they look like: a typed card is masked even where the text was known. A line that begins with "Note:" holds what a person typed on a processor's
		///web page.</summary>
		[TestMethod]
		[DataRow("VISA: 4111111111111111","VISA: XXXXXXXXXXXX1111")]
		[DataRow("CC: 4111 1111 1111 1111 0530 123","CC: XXXX XXXX XXXX 1111 0530 ***")]
		[DataRow("CARD NUMBER: 4111-1111-1111-1111","CARD NUMBER: XXXX-XXXX-XXXX-1111")]
		[DataRow("CARD: 4111111111111111, CVV: 123","CARD: XXXXXXXXXXXX1111, CVV: ***")]
		[DataRow("ACCOUNT=4111111111111111","ACCOUNT=XXXXXXXXXXXX1111")]
		[DataRow("Status: paid with 4111111111111111","Status: paid with XXXXXXXXXXXX1111")]
		[DataRow("Response: 4111111111111111","Response: XXXXXXXXXXXX1111")]
		[DataRow("Transaction Type: SALE 4111111111111111","Transaction Type: SALE XXXXXXXXXXXX1111")]
		[DataRow("CARDCODERESPONSE: 4111111111111111","CARDCODERESPONSE: XXXXXXXXXXXX1111")]
		[DataRow("Transaction ID: 5555555555554444\r\nNote: Ref Number: 4111111111111111","Transaction ID: 5555555555554444\r\nNote: Ref Number: XXXXXXXXXXXX1111")]
		public void ANote_IsNoProcessorsLine_ByItsForm(string note,string stored) {
			Assert.AreEqual(stored,CardNote.WithoutCardNumbers(note,note));
		}

		///<summary>The closed list of Global Payments V1's fields is the answer's own, less the account and what names a card or its expiration.</summary>
		[TestMethod]
		public void TheFieldsOfGlobalPaymentsV1_AreTheOnesOfItsAnswer() {
			string[] arrayExpected=typeof(OpenPmsDentalBusiness.EdgeExpress.RcmResponse).GetFields().Select(x => x.Name).Where(x => x==x.ToUpperInvariant() && x!="ACCOUNT" && x!="ALIAS" && x!="RECEIPTTEXT"
				&& !x.Contains("CARD") && !x.StartsWith("EXP")).OrderBy(x => x,StringComparer.Ordinal).ToArray();
			Assert.AreEqual(string.Join("|",arrayExpected),CardNote.FieldsGlobalPaymentsV1);
		}

		[TestMethod]
		public void ANote_KeepsTheProcessorsNumber_BehindALabelInTheUsersLanguage() {
			string note="Numero: 4111111111111111\r\nTarjeta: 4111111111111111\r\nNota: Numero: 5555555555554444";
			string translate(string classType,string label) => classType=="FormPayment" ? label.Replace("Ref Number","Numero") : label.Replace("Note:","Nota:");
			string masked="Numero: 4111111111111111\r\nTarjeta: XXXXXXXXXXXX1111\r\nNota: Numero: XXXXXXXXXXXX4444";
			Assert.AreEqual(masked,CardNote.WithoutCardNumbers(note,note,Array.Empty<string?>(),translate));
			Assert.AreEqual(masked.Replace("Numero: 4111111111111111","Numero: XXXXXXXXXXXX1111"),CardNote.WithoutCardNumbers(note,null,Array.Empty<string?>(),translate));
		}

		///<summary>A processor's own account line is masked by its label, whatever number stands there; a note that staff typed is not: a bank account is no card.</summary>
		[TestMethod]
		public void AnAccountLine_IsMaskedInAnAnswer_NotInWhatStaffTyped() {
			Assert.AreEqual("Account: XXXXXXXXXXXX9012",CardNote.WithoutCardData("Account: 123456789012",null));
			Assert.AreEqual("Account: 123456789012",CardNote.WithoutCardNumbers("Account: 123456789012",null));
		}
	}
}
