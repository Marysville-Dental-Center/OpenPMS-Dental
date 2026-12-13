// CARD-DESK: how the card processor's answers are read, with no database and no network. An answer with no response code is no answer (B1),
// an expiry that can't be read is never written onto a card (B4), and an approval keeps the amount the processor approved (B3). The answers
// are synthetic X-Web (GatewayResponse) and EdgeExpress (RESULT) XML.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;

namespace VendorDirectTests.EdgeExpressTests {
	[TestClass]
	public class CardAnswerTests {
		private static string GatewayResponse(string inner) {
			return "<?xml version=\"1.0\" encoding=\"utf-8\"?><GatewayResponse>"+inner+"</GatewayResponse>";
		}

		[TestMethod]
		public void TryConvertExpDate_ReadsMMyy_AndRefusesTheRest() {
			Assert.IsTrue(XWebResponse.TryConvertExpDate("1230",out DateTime dateExpiration));
			Assert.AreEqual(new DateTime(2030,12,1),dateExpiration);
			Assert.IsTrue(XWebResponse.TryConvertExpDate(" 0129 ",out dateExpiration));
			Assert.AreEqual(new DateTime(2029,1,1),dateExpiration);
			foreach(string expDate in new[] { null,"","   ","12/30","1330","0030","123","12300","ab12","-130" }) {
				Assert.IsFalse(XWebResponse.TryConvertExpDate(expDate,out dateExpiration),expDate??"null");
				Assert.AreEqual(DateTime.MinValue,dateExpiration,"Never the 1880 sentinel: "+(expDate??"null"));
			}
		}

		[TestMethod]
		public void XWebGatewayResponse_ApprovalAndDeclineAreRead() {
			XWebResponse xWebResponse=XWebs.XWebInputAbs.CreateGatewayResponse(GatewayResponse("<ResponseCode>000</ResponseCode>"
				+"<ResponseDescription>Approved</ResponseDescription><ExpDate>1230</ExpDate><MaskedAcctNum>XXXXXXXXXXXX1111</MaskedAcctNum>"
				+"<Amount>25.00</Amount>"));
			Assert.AreEqual(XWebResponseCodes.Approval,xWebResponse.XWebResponseCode);
			Assert.AreEqual(new DateTime(2030,12,1),xWebResponse.AccountExpirationDate);
			xWebResponse=XWebs.XWebInputAbs.CreateGatewayResponse(GatewayResponse("<ResponseCode>001</ResponseCode>"
				+"<ResponseDescription>Declined</ResponseDescription>"));
			Assert.AreEqual(XWebResponseCodes.Declined,xWebResponse.XWebResponseCode);
		}

		[TestMethod]
		public void XWebGatewayResponse_NoResponseCode_IsNoAnswer() {
			//B1: XmlSerializer would leave ResponseCode 0, which is Approval.
			foreach(string xml in new[] {
				GatewayResponse("<ResponseDescription>Approved</ResponseDescription><TransactionID>T1</TransactionID>"),
				GatewayResponse("<ResponseCode></ResponseCode><ResponseDescription>Approved</ResponseDescription>"),
				GatewayResponse("<ResponseCode>  </ResponseCode>"),
				GatewayResponse("<Detail><ResponseCode>000</ResponseCode></Detail>"),//Not the answer's own code.
				"",
				"not xml",
			}) {
				ODException odException=AssertEx.Throws<ODException>(() => XWebs.XWebInputAbs.CreateGatewayResponse(xml));
				Assert.AreEqual(XWebResponse.GetNoAnswerMessage(),odException.Message);
				Assert.AreNotEqual(ODException.ErrorCodes.XWebDTGFailed,odException.ErrorCodeAsEnum,
					"Not a gateway refusal: recurring charges must not count it as a charge attempted.");
			}
			StringAssert.Contains(XWebResponse.GetNoAnswerMessage(),"no clear answer");
			StringAssert.Contains(XWebResponse.GetNoAnswerMessage(),"card processor's portal before trying again");
			Assert.IsFalse(XWebResponse.GetNoAnswerMessage().Contains("Open Dental"));
			Assert.IsFalse(XWebResponse.GetNoAnswerMessage().ToLowerInvariant().Contains("decline"),"Recurring charges read \"decline\" as a decline.");
		}

		[TestMethod]
		public void XWebGatewayResponse_BlankOrGarbledExpiry_IsNoDate() {
			foreach(string expDate in new[] { "","ab12","1330" }) {
				XWebResponse xWebResponse=XWebs.XWebInputAbs.CreateGatewayResponse(GatewayResponse("<ResponseCode>000</ResponseCode>"
					+"<ExpDate>"+expDate+"</ExpDate>"));
				Assert.AreEqual(DateTime.MinValue,xWebResponse.AccountExpirationDate,expDate);
			}
			XWebResponse xWebResponseNoExpiry=XWebs.XWebInputAbs.CreateGatewayResponse(GatewayResponse("<ResponseCode>000</ResponseCode>"));
			Assert.AreEqual(DateTime.MinValue,xWebResponseNoExpiry.AccountExpirationDate);
		}

		[TestMethod]
		public void DeclineMinimizer_ChangesTheCardOnlyOnARealValue() {
			DateTime dateExpirationCard=new DateTime(2028,5,1);
			foreach((string ExpDate,string Masked) answer in new[] { ("",""),(null,null),("ab12","  "),("1330","") }) {
				CreditCard creditCard=new CreditCard { CCExpiration=dateExpirationCard,CCNumberMasked="XXXXXXXXXXXX1111" };
				XWebResponse xWebResponse=new XWebResponse { ExpDate=answer.ExpDate,MaskedAcctNum=answer.Masked };
				Assert.IsFalse(XWebs.ApplyDeclineMinimizer(creditCard,xWebResponse),answer.ToString());
				Assert.AreEqual(dateExpirationCard,creditCard.CCExpiration,answer.ToString());
				Assert.AreEqual("XXXXXXXXXXXX1111",creditCard.CCNumberMasked,answer.ToString());
			}
			//The same values: nothing to save.
			CreditCard creditCardSame=new CreditCard { CCExpiration=dateExpirationCard,CCNumberMasked="XXXXXXXXXXXX1111" };
			Assert.IsFalse(XWebs.ApplyDeclineMinimizer(creditCardSame,new XWebResponse { ExpDate="0528",MaskedAcctNum="XXXXXXXXXXXX1111" }));
			//A new expiry and number from the Decline Minimizer are copied.
			CreditCard creditCardNew=new CreditCard { CCExpiration=dateExpirationCard,CCNumberMasked="XXXXXXXXXXXX1111" };
			Assert.IsTrue(XWebs.ApplyDeclineMinimizer(creditCardNew,new XWebResponse { ExpDate="0631",MaskedAcctNum="XXXXXXXXXXXX2222" }));
			Assert.AreEqual(new DateTime(2031,6,1),creditCardNew.CCExpiration);
			Assert.AreEqual("XXXXXXXXXXXX2222",creditCardNew.CCNumberMasked);
			//Only the expiry is new; a blank number leaves the card's.
			CreditCard creditCardExpiryOnly=new CreditCard { CCExpiration=dateExpirationCard,CCNumberMasked="XXXXXXXXXXXX1111" };
			Assert.IsTrue(XWebs.ApplyDeclineMinimizer(creditCardExpiryOnly,new XWebResponse { ExpDate="0631",MaskedAcctNum="" }));
			Assert.AreEqual(new DateTime(2031,6,1),creditCardExpiryOnly.CCExpiration);
			Assert.AreEqual("XXXXXXXXXXXX1111",creditCardExpiryOnly.CCNumberMasked);
		}

		[TestMethod]
		public void EdgeExpressDirectPay_NoResponseCode_IsNoAnswer() {
			//B1: the direct-pay answer (recurring charges) is read by XmlSerializer, which would leave RESPONSECODE 0.
			string xml="<RESULT><RESPONSEDESCRIPTION>APPROVAL</RESPONSEDESCRIPTION><TRANSACTIONID>T1</TRANSACTIONID><APPROVEDAMOUNT>25.00</APPROVEDAMOUNT></RESULT>";
			ODException odException=AssertEx.Throws<ODException>(() => EdgeExpress.CNP.ConvertEdgeExpressResponse(xml));
			Assert.AreEqual(XWebResponse.GetNoAnswerMessage(),odException.Message);
			odException=AssertEx.Throws<ODException>(() => EdgeExpress.CNP.CreateEdgeExpressXWebResponse(xml,EdgeExpressTransType.CreditSale,isDirectPay:true));
			Assert.AreEqual(XWebResponse.GetNoAnswerMessage(),odException.Message);
		}

		[TestMethod]
		public void EdgeExpressApproval_KeepsTheApprovedAmount() {
			XWebResponse xWebResponse=EdgeExpress.CNP.ConvertEdgeExpressResponse("<RESULT><RESPONSECODE>000</RESPONSECODE>"
				+"<RESPONSEDESCRIPTION>APPROVAL</RESPONSEDESCRIPTION><APPROVEDAMOUNT>20.00</APPROVEDAMOUNT></RESULT>");
			Assert.AreEqual(XWebResponseCodes.Approval,xWebResponse.XWebResponseCode);
			Assert.AreEqual(20.0,xWebResponse.Amount,0.001);
			Assert.IsTrue(EdgeExpress.CNP.IsApprovedAmount(xWebResponse));
			//An approval without an approved amount keeps the amount asked for.
			xWebResponse=EdgeExpress.CNP.ConvertEdgeExpressResponse("<RESULT><RESPONSECODE>000</RESPONSECODE></RESULT>");
			Assert.IsFalse(EdgeExpress.CNP.IsApprovedAmount(xWebResponse));
			xWebResponse=EdgeExpress.CNP.ConvertEdgeExpressResponse("<RESULT><RESPONSECODE>001</RESPONSECODE><APPROVEDAMOUNT>0.00</APPROVEDAMOUNT></RESULT>");
			Assert.AreEqual(XWebResponseCodes.Declined,xWebResponse.XWebResponseCode);
			Assert.IsFalse(EdgeExpress.CNP.IsApprovedAmount(xWebResponse));
		}

		[TestMethod]
		public void EdgeExpressVoidReturnAndAlias_NoResponseCode_IsNoAnswer() {
			//The desk's void, return, capture and card-on-file requests: "Node not found" before, now the text staff can act on.
			foreach(EdgeExpressTransType edgeExpressTransType in new[] { EdgeExpressTransType.CreditVoid,EdgeExpressTransType.CreditReturn,
				EdgeExpressTransType.CreditOnlineCapture,EdgeExpressTransType.AliasDelete,EdgeExpressTransType.AliasUpdate,EdgeExpressTransType.QueryPayment })
			{
				foreach(string xml in new[] { "<RESULT><RESPONSEDESCRIPTION>x</RESPONSEDESCRIPTION></RESULT>",
					"<RESULT><RESPONSECODE> </RESPONSECODE><RESPONSEDESCRIPTION>x</RESPONSEDESCRIPTION></RESULT>" })
				{
					ODException odException=AssertEx.Throws<ODException>(
						() => EdgeExpress.CNP.CreateEdgeExpressXWebResponse(xml,edgeExpressTransType,isDirectPay:true));
					Assert.AreEqual(XWebResponse.GetNoAnswerMessage(),odException.Message,edgeExpressTransType.ToString());
				}
			}
		}

		[TestMethod]
		public void EdgeExpressAliasAnswers_SetTheResponseCodeTheyRead() {
			//Edit Credit Card read ResponseCode, which these answers never set: every answer passed as Approval (0).
			XWebResponse xWebResponse=EdgeExpress.CNP.CreateEdgeExpressXWebResponse(
				"<RESULT><RESPONSECODE>005</RESPONSECODE><RESPONSEDESCRIPTION>ALIAS DELETED</RESPONSEDESCRIPTION></RESULT>",EdgeExpressTransType.AliasDelete,true);
			Assert.AreEqual(XWebResponseCodes.AliasSuccess,xWebResponse.XWebResponseCode);
			Assert.AreEqual(5,xWebResponse.ResponseCode);
			Assert.AreEqual(XWebTransactionStatus.EdgeExpressAliasDeleted,xWebResponse.TransactionStatus);
			xWebResponse=EdgeExpress.CNP.CreateEdgeExpressXWebResponse(
				"<RESULT><RESPONSECODE>805</RESPONSECODE><RESPONSEDESCRIPTION>AUTH ERROR</RESPONSEDESCRIPTION></RESULT>",EdgeExpressTransType.AliasUpdate,true);
			Assert.AreEqual(XWebResponseCodes.AuthenticationError,xWebResponse.XWebResponseCode);
			Assert.AreEqual(805,xWebResponse.ResponseCode);
			Assert.AreEqual(XWebTransactionStatus.EdgeExpressPending,xWebResponse.TransactionStatus);
			xWebResponse=EdgeExpress.CNP.CreateEdgeExpressXWebResponse(
				"<RESULT><RESPONSECODE>ABC</RESPONSECODE><RESPONSEDESCRIPTION>?</RESPONSEDESCRIPTION></RESULT>",EdgeExpressTransType.AliasDelete,true);
			Assert.AreEqual(XWebResponseCodes.Undefined,xWebResponse.XWebResponseCode,"Not Approval, which PIn.Enum's default would give.");
			Assert.AreNotEqual(0,xWebResponse.ResponseCode);
		}
	}
}
