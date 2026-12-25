// How a card number is kept and shown (docs/specs/api-ledger.md, section 9, bugs 55 and 56): the last four digits after X's. The numbers are the card networks' published test numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.VendorDirect;

namespace VendorDirectTests.CardNumbers {
	[TestClass]
	public class CardNumberMaskTests {
		[TestMethod]
		[DataRow("4111111111111111","XXXXXXXXXXXX1111")]
		[DataRow("4111 1111 1111 1111","XXXXXXXXXXXX1111")]
		[DataRow(" 4111-1111-1111-1111 ","XXXXXXXXXXXX1111")]
		[DataRow("Visa 4111.1111.1111.1111","XXXXXXXXXXXX1111")]
		[DataRow("378282246310005","XXXXXXXXXXXX0005")]
		[DataRow("123456789012","XXXXXXXXXXXX9012")]
		[DataRow("1234567890123456789","XXXXXXXXXXXX6789")]
		[DataRow("4111 1111 1111 1111 1230","XXXXXXXXXXXXXXXX")]
		[DataRow("XXXXXXXXXXXX1111","XXXXXXXXXXXX1111")]
		[DataRow("************1111","************1111")]
		[DataRow("411111XXXXXX1111","411111XXXXXX1111")]
		[DataRow("12345678901","12345678901")]
		[DataRow("","")]
		[DataRow(null,"")]
		public void Mask_KeepsTheLastFourDigitsOfAWholeNumber_AndEveryOtherText(string? text,string expected) {
			Assert.AreEqual(expected,CardNumberMask.Mask(text));
			Assert.AreEqual(expected,CardNumberMask.Mask(expected),"Masked twice.");
		}

		[TestMethod]
		[DataRow("ACCOUNT=4111111111111111","ACCOUNT=XXXXXXXXXXXX1111")]
		[DataRow("ACCOUNT: 4111111111111111","ACCOUNT: XXXXXXXXXXXX1111")]
		[DataRow("ACCOUNT=XXXXXXXXXXXX6781","ACCOUNT=XXXXXXXXXXXX6781")]
		[DataRow("ACCOUNT","ACCOUNT")]
		[DataRow("ACCOUNTTYPE=VISA","ACCOUNTTYPE=VISA")]
		[DataRow("TRANSACTIONID=4111111111111111","TRANSACTIONID=4111111111111111")]
		[DataRow("XCACCOUNTID=XAW3synthetic","XCACCOUNTID=(not kept)")]
		[DataRow("XCACCOUNTIDUPDATED=T","XCACCOUNTIDUPDATED=T")]
		[DataRow(null,"")]
		public void MaskLine_MasksTheAccountLineOnly(string? line,string expected) {
			Assert.AreEqual(expected,CardNumberMask.MaskLine(line));
		}

		[TestMethod]
		public void IsSameNumber_ComparesTheLastFourDigits() {
			Assert.IsTrue(CardNumberMask.IsSameNumber("4111111111111111","XXXXXXXXXXXX1111"));
			Assert.IsTrue(CardNumberMask.IsSameNumber("************1111","4111 1111 1111 1111"));
			Assert.IsTrue(CardNumberMask.IsSameNumber("",null));
			Assert.IsFalse(CardNumberMask.IsSameNumber("XXXXXXXXXXXX1111","XXXXXXXXXXXX2222"));
			Assert.IsFalse(CardNumberMask.IsSameNumber("","XXXXXXXXXXXX2222"));
		}

		///<summary>The API's rule for a number the program gives a card company: 12 to 19 digits whose check digit is right, anywhere, spaces and dashes aside.</summary>
		[TestMethod]
		[DataRow("4111111111111111",true)]
		[DataRow("ORD4111 1111-1111 1111X",true)]
		[DataRow("999941111111111111119999",true)]
		[DataRow("4111111111111112",true)]//twelve digits within it have a right check digit
		[DataRow("4111111111608377",false)]
		[DataRow("OP904",false)]
		[DataRow("OPMS-12ab34cd56ef",false)]
		[DataRow("",false)]
		[DataRow(null,false)]
		public void HasCardLikeNumber_AsTheApiLooksForOne(string? text,bool expected) {
			Assert.AreEqual(expected,CardNumberMask.HasCardLikeNumber(text));
		}

		[TestMethod]
		public void WholeOrTooLong_ByTheNumberOfDigits() {
			Assert.IsTrue(CardNumberMask.IsWholeNumber("4111 1111 1111 1111"));
			Assert.IsFalse(CardNumberMask.IsWholeNumber("XXXXXXXXXXXX1111"));
			Assert.IsFalse(CardNumberMask.IsWholeNumber("4111 1111 1111 1111 1230"));
			Assert.IsTrue(CardNumberMask.IsTooLong("4111 1111 1111 1111 1230"));
			Assert.IsFalse(CardNumberMask.IsTooLong("4111 1111 1111 1111"));
		}
	}
}
