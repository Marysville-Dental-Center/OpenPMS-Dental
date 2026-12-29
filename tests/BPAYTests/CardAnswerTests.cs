// The one rule of what counts as a card processor's no (CardAnswer), and that every processor keeps it: a sale, a refund and a void whose answer is not clear are "not known", never declined and
// never "not voided"; a clear no stays one. No processor is ever contacted: each answers from a script. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using UnitTestsCore;
using VendorDirectTests;
using Task=System.Threading.Tasks.Task;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string DECLINED="declined";
		private const string UNKNOWN="unknown";

		private sealed class NoLog:Logger.IWriteLine {
			public LogLevel LogLevel { get; set; }

			public void WriteLine(string data,LogLevel logLevel,string subDirectory="") {
			}
		}

		///<summary>What WebClient makes of an HTTP status, from a server of this test's own on this computer.</summary>
		private static WebException GetWebException(int status) {
			TcpListener tcpListener=new TcpListener(IPAddress.Loopback,0);
			tcpListener.Start();
			try {
				int port=((IPEndPoint)tcpListener.LocalEndpoint).Port;
				Task task=Task.Run(() => {
					using TcpClient tcpClient=tcpListener.AcceptTcpClient();
					using NetworkStream networkStream=tcpClient.GetStream();
					//the whole request: a connection closed with a part of it unread is reset, which is another failure than the status
					byte[] arrayRequest=new byte[4096];
					int count=0;
					while(count<arrayRequest.Length && !Encoding.ASCII.GetString(arrayRequest,0,count).Contains("\r\n\r\n")) {
						int read=networkStream.Read(arrayRequest,count,arrayRequest.Length-count);
						if(read==0) {
							break;
						}
						count+=read;
					}
					byte[] arrayBytes=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+" Test\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
					networkStream.Write(arrayBytes,0,arrayBytes.Length);
				});
#pragma warning disable SYSLIB0014//what X-Web and Global Payments V1 are called with
				using WebClient webClient=new WebClient();
#pragma warning restore SYSLIB0014
				WebException webException=Assert.ThrowsExactly<WebException>(() => webClient.DownloadString("http://127.0.0.1:"+port+"/"));
				task.GetAwaiter().GetResult();
				return webException;
			}
			finally {
				tcpListener.Stop();
			}
		}

		///<summary>The table of the rule.</summary>
		[TestMethod]
		public void CardAnswer_TheRule() {
			foreach((int status,CardAnswerKind kind) in new[] {
				(0,CardAnswerKind.Unknown),(302,CardAnswerKind.Unknown),(400,CardAnswerKind.Refused),(401,CardAnswerKind.Refused),(402,CardAnswerKind.Refused),(403,CardAnswerKind.Refused),
				(404,CardAnswerKind.Refused),(408,CardAnswerKind.Unknown),(409,CardAnswerKind.Unknown),(422,CardAnswerKind.Refused),(429,CardAnswerKind.Unknown),(500,CardAnswerKind.Unknown),
				(502,CardAnswerKind.Unknown),(503,CardAnswerKind.Unknown),(504,CardAnswerKind.Unknown) })
			{
				Assert.AreEqual(kind,CardAnswer.OfStatus(status),status.ToString());
				Assert.AreEqual(kind==CardAnswerKind.Unknown,CardAnswer.IsUnknownStatus(status),status.ToString());
			}
			Assert.IsFalse(CardAnswer.IsUnknownStatus(200));
			foreach((Exception exception,CardAnswerKind? kind) in new (Exception,CardAnswerKind?)[] {
				(new WebException("",WebExceptionStatus.ConnectFailure),CardAnswerKind.NotSent),
				(new WebException("",WebExceptionStatus.NameResolutionFailure),CardAnswerKind.NotSent),
				(new WebException("",WebExceptionStatus.Timeout),CardAnswerKind.Unknown),
				(new WebException("",WebExceptionStatus.ReceiveFailure),CardAnswerKind.Unknown),
				(GetWebException(400),CardAnswerKind.Refused),
				(GetWebException(409),CardAnswerKind.Unknown),
				(GetWebException(503),CardAnswerKind.Unknown),
				(new IOException(),CardAnswerKind.Unknown),
				(new InvalidOperationException("",new XmlException()),CardAnswerKind.Unknown),
				(new ODException("",new CardAnswerUnknownException("")),CardAnswerKind.Unknown),
				(new ODException("A setting is missing."),null) })
			{
				Assert.AreEqual(kind,CardAnswer.OfException(exception),exception.ToString());
			}
			foreach(XWebResponseCodes xWebResponseCode in Enum.GetValues<XWebResponseCodes>()) {
				Assert.AreEqual(xWebResponseCode.In(XWebResponseCodes.PartialApproval,XWebResponseCodes.Pending,XWebResponseCodes.Undefined),CardAnswer.IsUnknownCode(xWebResponseCode),
					xWebResponseCode.ToString());
			}
			foreach((string fields,bool isUnknown) in new[] { ("RESULT=0",false),("RESPONSE=3",false),("RESULT=7",true),("RESPONSE=007",true),("RESPONSE=102",true),("",true),
				("RESPONSE=1;APPROVEDAMOUNT=20.00",true),("RESPONSE=1;APPROVEDAMOUNT=0.00",false) })
			{
				EdgeExpress.RcmResponse rcmResponse=new EdgeExpress.RcmResponse();
				foreach(string field in fields.Split(';',StringSplitOptions.RemoveEmptyEntries)) {
					typeof(EdgeExpress.RcmResponse).GetField(field.Split('=')[0])!.SetValue(rcmResponse,field.Split('=')[1]);
				}
				Assert.AreEqual(isUnknown,rcmResponse.IsUnknown,fields);
			}
		}

		#region Every processor
		private static string OfPayConnect(PayConnect2.PayConnect2Response payConnect2Response) {
			if(payConnect2Response.ResponseType!=PayConnect2.ResponseType.Error) {
				return "approved";
			}
			return payConnect2Response.Outcome==PayConnect2.PayConnectRequestOutcome.SentNoResponse || payConnect2Response.Outcome==PayConnect2.PayConnectRequestOutcome.ResponseUnreadable
				? UNKNOWN : DECLINED;
		}

		private static string OfPaySimple(Action action) {
			try {
				action();
				return "approved";
			}
			catch(PaySimpleResultUnknownException) {
				return UNKNOWN;
			}
			catch(Exception) {
				return DECLINED;
			}
		}

		private string OfGlobalPaymentsV2(Func<GpV2Transactions,GlobalPaymentsV2Config,Task<GlobalPaymentsV2Result>> func) {
			GlobalPaymentsV2Config globalPaymentsV2Config=new GlobalPaymentsV2Config { AppId="app",AppKey="key",AccountName="account",UseSandbox=true };
			GpV2Outcome gpV2Outcome=func(new GpV2Transactions(new GpV2Client(_fakeHttpHandler,actionLog:x => { })),globalPaymentsV2Config).GetAwaiter().GetResult().Outcome;
			return gpV2Outcome==GpV2Outcome.Unknown ? UNKNOWN : gpV2Outcome==GpV2Outcome.Approved ? "approved" : DECLINED;
		}

		///<summary>What each processor's sale, refund and void become when it answers with this status and body. Its list shows no such transaction.</summary>
		private void AssertEveryHttpProcessor(int status,string body,string expected) {
			_fakeHttpHandler.SetDefault((request,ct) => {
				if(request.RequestUri.AbsolutePath.EndsWith("/accesstoken")) {
					return Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,"{\"token\":\"t\",\"type\":\"Bearer\",\"seconds_to_expire\":600}"));
				}
				return Task.FromResult(request.Method==HttpMethod.Get ? FakeHttpHandler.MakeResponse(HttpStatusCode.NotFound) : FakeHttpHandler.MakeResponse((HttpStatusCode)status,body));
			});
			Patient patient=BPayDb.CreatePatient("Rule");
			CreditCard creditCard=CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001",xChargeToken:"PMT_test");
			foreach((string name,Func<string> func) in new (string,Func<string>)[] {
				("PayConnect sale",() => OfPayConnect(PayConnect2.PostCreateTransactionByToken(patient,"1230","tok-1","00000",5000,0))),
				("PayConnect terminal",() => OfPayConnect(PayConnect2.PostCreateTerminalTransaction(new PayConnect2.CreateTerminalTransactionRequest { Amount=5000,Terminal="T1" },0))),
				("PayConnect refund",() => OfPayConnect(PayConnect2.PostRefundWithReferenceID(new PayConnect2.RefundReferenceIDRequest { ReferenceId="R-1",Amount=5000 },0))),
				("PayConnect void",() => OfPayConnect(PayConnect2.PutVoidWithReferenceID(new PayConnect2.VoidReferenceIDRequest { ReferenceId="R-1" },0))),
				("PaySimple sale",() => OfPaySimple(() => PaySimple.MakePaymentByToken(patient,creditCard,50,0))),
				("PaySimple refund",() => OfPaySimple(() => PaySimple.ReversePayment("29124045",0))),
				("PaySimple void",() => OfPaySimple(() => PaySimple.VoidPayment("29124045",0))),
				("Global Payments V2 sale",() => OfGlobalPaymentsV2((x,config) => x.RunSavedCardAsync(config,creditCard,GpV2TransType.Sale,50,"ref",false,CancellationToken.None))),
				("Global Payments V2 refund",() => OfGlobalPaymentsV2((x,config) => x.RunSavedCardAsync(config,creditCard,GpV2TransType.Refund,50,"ref",false,CancellationToken.None))),
				("Global Payments V2 void",() => OfGlobalPaymentsV2((x,config) => x.RunVoidAsync(config,"TRN_1",50,CancellationToken.None))) })
			{
				Assert.AreEqual(expected,func(),name+", HTTP "+status+" "+body);
			}
		}

		[TestMethod]
		public void EveryProcessor_AStatusThatIsNoAnswer_IsNotKnown() {
			SetUpPayConnect();
			SetUpPaySimple();
			foreach(int status in new[] { 302,408,409,429,500,503 }) {
				AssertEveryHttpProcessor(status,"{}",UNKNOWN);
			}
			foreach(int status in new[] { 400,403,422 }) {
				AssertEveryHttpProcessor(status,"{}",DECLINED);
			}
		}

		///<summary>An answer without its payment: no body to read, no ID, no status.</summary>
		[TestMethod]
		public void AnAnswerWithoutItsPayment_IsNotKnown() {
			SetUpPayConnect();
			SetUpPaySimple();
			Patient patient=BPayDb.CreatePatient("Rule");
			CreditCard creditCard=CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
			string body="";
			_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(request.Method==HttpMethod.Get ? FakeHttpHandler.MakeResponse(HttpStatusCode.NotFound)
				: FakeHttpHandler.MakeResponse(HttpStatusCode.OK,body)));
			foreach(string bodyPaySimple in new[] { "{\"Meta\":{\"Errors\":null,\"HttpStatusCode\":200},\"Response\":{}}","{\"Meta\":{\"Errors\":null,\"HttpStatusCode\":200},\"Response\":null}" }) {
				body=bodyPaySimple;
				Assert.AreEqual(UNKNOWN,OfPaySimple(() => PaySimple.MakePaymentByToken(patient,creditCard,50,0)),body);
				Assert.AreEqual(UNKNOWN,OfPaySimple(() => PaySimple.VoidPayment("29124045",0)),body);
				Assert.AreEqual(UNKNOWN,OfPaySimple(() => PaySimple.ReversePayment("29124045",0)),body);
			}
			body="{\"referenceId\":\"R-1\",\"amount\":5000}";
			Assert.AreEqual(UNKNOWN,OfPayConnect(PayConnect2.PostCreateTransactionByToken(patient,"1230","tok-1","00000",5000,0)));
			Assert.AreEqual(UNKNOWN,OfPayConnect(PayConnect2.PostRefundWithReferenceID(new PayConnect2.RefundReferenceIDRequest { ReferenceId="R-1",Amount=5000 },0)));
			Assert.AreEqual(UNKNOWN,OfPayConnect(PayConnect2.PutVoidWithReferenceID(new PayConnect2.VoidReferenceIDRequest { ReferenceId="R-1" },0)));
		}

		///<summary>PaySimple's own words after a void whose answer was lost: the payment is voided there, so it is voided here.</summary>
		[TestMethod]
		public void PaySimple_AVoidWhoseAnswerIsLost_IsLookedUp() {
			SetUpPaySimple();
			_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(request.Method==HttpMethod.Get
				? FakeHttpHandler.MakeResponse(HttpStatusCode.OK,"{\"Meta\":{\"Errors\":null,\"HttpStatusCode\":200},\"Response\":{\"Id\":29124045,\"AccountId\":1,\"Status\":\"Voided\",\"Amount\":50.00}}")
				: FakeHttpHandler.MakeResponse(HttpStatusCode.InternalServerError)));
			PaySimple.ApiResponse apiResponse=PaySimple.VoidPayment("29124045",0);
			Assert.AreEqual("29124045",apiResponse.RefNumber);
			Assert.AreEqual(PaySimple.TransType.VOID,apiResponse.TransType);
			Assert.AreEqual(UNKNOWN,OfPaySimple(() => PaySimple.ReversePayment("29124045",0)),"It is not given back there.");
		}

		private static string EdgeExpressXml(string code,string description,string amount,string number="T1") {
			return "<RESULT><RESPONSECODE>"+code+"</RESPONSECODE><RESPONSEDESCRIPTION>"+description+"</RESPONSEDESCRIPTION><TRANSACTIONID>"+number+"</TRANSACTIONID><APPROVEDAMOUNT>"+amount
				+"</APPROVEDAMOUNT></RESULT>";
		}

		///<summary>X-Web and the web page of Global Payments V1: a part approved (007) and still running (102) are not known, a decline (001) is a no.</summary>
		[TestMethod]
		public void AnXWebCode_ThatIsNeitherYesNorNo_IsNotKnown() {
			SetUpXWeb();
			(Patient patient,Payment payment)=NewPayment();
			CreditCard creditCard=CreateCard(patient,CreditCardSource.XWeb,xChargeToken:"alias-1");
			try {
				foreach((string code,bool isUnknown) in new[] { ("007",true),("102",true),("001",false) }) {
					XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => "<GatewayResponse><ResponseCode>"+code+"</ResponseCode><ResponseDescription>Test</ResponseDescription>"
						+"<TransactionID>T7</TransactionID><Amount>20.00</Amount></GatewayResponse>" };
					ODException oDException=Assert.Throws<ODException>(() => XWebs.ReturnPayment(patient.PatNum,"Refund",50,creditCard.CreditCardNum,false,payment.PayNum));
					Assert.AreEqual(isUnknown ? CardAnswerKind.Unknown : (CardAnswerKind?)null,CardAnswer.OfException(oDException),code+": "+oDException.Message);
					Assert.AreEqual(isUnknown ? CardOutcome.Unknown : CardOutcome.Declined,CardRunL.GetResult(oDException),code);
					if(code=="007") {
						StringAssert.Contains(oDException.Message,"$20.00");
						StringAssert.Contains(oDException.Message,"T7");
					}
				}
				DataCore.NonQ("UPDATE program SET Enabled=0");
				SetUpGlobalPaymentsV1();
				foreach((string code,bool isUnknown) in new[] { ("007",true),("102",true),("001",false) }) {
					XWebs.Mock.ResponseForRequest=(input,url) => EdgeExpressXml(code,"Test","20.00");
					Func<XWebResponse>[] arrayFuncs=new Func<XWebResponse>[] {
						() => EdgeExpress.CNP.VoidTransaction(patient.PatNum,0,"T1000",50,false),
						() => EdgeExpress.CNP.ReturnTransaction(patient.PatNum,0,"T1000",50,false),
						() => EdgeExpress.CNP.ForceTransaction(patient.PatNum,0,"T1000",50,false),
						() => EdgeExpress.CNP.ProcessPaymentDirect(patient.PatNum,"note",50,CreditCardSource.EdgeExpressCNP,false,"alias-1",false,
							new List<CreditCardSource> { CreditCardSource.EdgeExpressCNP }) };
					foreach(Func<XWebResponse> func in arrayFuncs) {
						if(isUnknown) {
							Assert.IsTrue(EdgeExpress.CNP.IsAnswerLost(Assert.Throws<ODException>(() => func())),code);
						}
						else {
							Assert.AreEqual(XWebResponseCodes.Declined,func().XWebResponseCode);
						}
					}
				}
			}
			finally {
				XWebs.Mock=null;
			}
			Assert.AreEqual("20",DataCore.GetScalar("SELECT Amount FROM xwebresponse WHERE PatNum="+POut.Long(patient.PatNum)+" AND TransactionStatus="
				+POut.Int((int)XWebTransactionStatus.EdgeExpressCompletePaymentApprovedPartial)),"The part that was charged is on the row.");
		}
		#endregion Every processor

		#region The payment window
		///<summary>PayConnect's payment form is left without its message, and PayConnect is asked about the order. Only "no such transaction" says that the card was not charged.</summary>
		[TestMethod]
		public void APaymentFormThatIsLeft_IsNotChargedOnlyWhenPayConnectSaysSo() {
			SetUpPayConnect();
			foreach((HttpStatusCode httpStatusCode,string body,bool isInDoubt) in new[] { (HttpStatusCode.NotFound,"{\"message\":\"Not found\"}",false),(HttpStatusCode.Unauthorized,"{}",true),
				(HttpStatusCode.TooManyRequests,"{}",true),(HttpStatusCode.InternalServerError,"",true),(HttpStatusCode.OK,"{\"referenceId\":\"R-1\"}",true) })
			{
				(Patient patient,Payment _)=NewPayment();
				CreditCard creditCard=CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");//so that no payment form is loaded here
				_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(httpStatusCode,body)));
				List<string> listResults=new List<string>();
				CardChargeDoubt? cardChargeDoubt=null;
				DialogResult dialogResult=DialogResult.None;
				bool isOpen=true;
				LedgerWindowRig.Run(() => {
					FormPayConnect2 formPayConnect2=new FormPayConnect2(0,patient,creditCard,50) { ActionEndCard=x => listResults.Add(x) };
					LedgerWindowRig.WithOpen(formPayConnect2,() => {
						LedgerWindowRig.Set(formPayConnect2,"_isHostedFormStarted",true);
						LedgerWindowRig.Set(formPayConnect2,"_amountInCentsHostedForm",5000);
						LedgerWindowRig.Set(formPayConnect2,"_embedOrderId","ORDER-1");
						formPayConnect2.Close();
						isOpen=!formPayConnect2.IsDisposed && formPayConnect2.Visible;
						cardChargeDoubt=formPayConnect2.ChargeDoubtOut;
						dialogResult=formPayConnect2.DialogResult;
						LedgerWindowRig.Set(formPayConnect2,"_isHostedFormStarted",false);
					});
				});
				Assert.IsFalse(isOpen,httpStatusCode.ToString());
				Assert.AreEqual(isInDoubt,cardChargeDoubt!=null,httpStatusCode.ToString());
				if(isInDoubt) {
					Assert.AreEqual(DialogResult.OK,dialogResult,"The payment window goes on with it.");
					StringAssert.Contains(cardChargeDoubt!.GetLogText(),"$50.00");
					StringAssert.Contains(cardChargeDoubt.GetLogText(),"ORDER-1");
				}
				CollectionAssert.AreEqual(isInDoubt ? new List<string>() : new List<string> { CardOutcome.NotSent },listResults,httpStatusCode.ToString());
			}
		}

		///<summary>The insurance payment's window charges an insurer's card, which belongs to no patient: nothing is offered that needs one. A card that was charged by mistake can be given back.</summary>
		[TestMethod]
		public void AnInsurersCard_PayConnectOffersOnlyWhatWorksWithoutAPatient() {
			SetUpPayConnect();
			foreach(bool isInsurers in new[] { true,false }) {
				Patient patient=isInsurers ? new Patient() : BPayDb.CreatePatient("Offered");
				LedgerWindowRig.Run(() => {
					FormPayConnect2 formPayConnect2=new FormPayConnect2(0,patient,new CreditCard { PayConnectToken="tok-1" },50);//with a card, so that no payment form is loaded here
					LedgerWindowRig.WithOpen(formPayConnect2,() => {
						LedgerWindowRig.Get<RadioButton>(formPayConnect2,"radioRefund").Checked=true;
						LedgerWindowRig.Get<RadioButton>(formPayConnect2,"radioSale").Checked=true;//the box came back
						Assert.AreEqual(!isInsurers,LedgerWindowRig.Get<Control>(formPayConnect2,"checkSaveToken").Visible);
						Assert.AreEqual(!isInsurers,LedgerWindowRig.Get<Control>(formPayConnect2,"radioAuthorization").Enabled);
						Assert.AreEqual(!isInsurers,LedgerWindowRig.Get<Control>(formPayConnect2,"sigBoxWrapper").Enabled);
						Assert.IsTrue(LedgerWindowRig.Get<Control>(formPayConnect2,"radioVoid").Enabled);
						Assert.IsTrue(LedgerWindowRig.Get<Control>(formPayConnect2,"radioRefund").Enabled);
					});
				});
			}
		}

		///<summary>An insurer's card charged by mistake: the money goes back, the insurance payment's note says so, and there is no patient's payment and no saved card.</summary>
		[TestMethod]
		public void AnInsurersCard_IsVoidedAndRefundedThroughPayConnect() {
			SetUpPayConnect();
			foreach((string radio,string type,string word) in new[] { ("radioVoid","Sale","VOID"),("radioRefund","Refund","RETURN") }) {
				_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson("R-2","Approved",type))));
				string? note=null;
				List<string> listMessages=LedgerWindowRig.Run(() => {
					using FormPayment formPayment=new FormPayment(new Patient(),new Family(),new Payment(),false);
					note=formPayment.MakePayConnectTransaction(50);
				},funcDialog:form => {
					if(!(form is FormPayConnect2)) {
						return false;
					}
					LedgerWindowRig.Get<RadioButton>(form,radio).Checked=true;
					LedgerWindowRig.Get<Control>(form,"textRefNumber").Text="R-1";
					LedgerWindowRig.Call(form,"butSave_Click");
					return true;
				});
				string messages=radio+": "+note+"\n"+string.Join("\n",listMessages);
				StringAssert.Contains(note??"","R-2",messages);
				StringAssert.Contains(note??"",word,messages);
			}
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM payment WHERE PatNum=0"));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM creditcard WHERE PatNum=0"));
		}

		///<summary>PayConnect's window with a saved card and its Save button.</summary>
		private (Patient patient,Payment payment,List<string> listMessages) RunSale(Action<FormPayment> action) {
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1",paySimpleToken:"7300000001");
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					action(formPayment);
					LedgerWindowRig.Call(formPayment,"butSave_Click");
				});
			},funcDialog:form => PressSaveOn<FormPayConnect2>(form) || PressSaveOn<FormPaySimple>(form));
			return (patient,payment,listMessages);
		}

		private static void AssertInDoubt((Patient patient,Payment payment,List<string> listMessages) run,string processor,string amount="$50.00") {
			string messages=string.Join("\n",run.listMessages);
			Assert.AreEqual(50,PIn.Double(StoredPayment(run.payment.PayNum)!["PayAmt"].ToString()),0.001,"Not known is not declined: the amount stays. "+messages);
			StringAssert.Contains(TerminalLog(run.patient.PatNum),processor+" gave no result for a card sale of "+amount,messages);
			Assert.IsTrue(run.listMessages.Any(x => x.Contains("before you run the card again")),messages);
		}

		[TestMethod]
		public void ASale_PayConnectAnsweredWithAnError_IsInDoubt_NotDeclined() {
			SetUpPayConnect();
			_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(request.Method==HttpMethod.Post ? FakeHttpHandler.MakeResponse(HttpStatusCode.ServiceUnavailable)
				: FakeHttpHandler.MakeResponse(HttpStatusCode.OK,"[]")));
			AssertInDoubt(RunSale(x => x.MakePayConnectTransaction()),"PayConnect");
			Assert.IsTrue(_fakeHttpHandler.Requests.Any(x => x.Method==HttpMethod.Get),"PayConnect's list is looked at first.");
		}

		[TestMethod]
		public void ASale_PaySimpleAnsweredWithAnError_IsInDoubt_NotDeclined() {
			SetUpPaySimple();
			_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(request.Method==HttpMethod.Post ? HttpStatusCode.InternalServerError : HttpStatusCode.NotFound)));
			AssertInDoubt(RunSale(x => x.MakePaySimpleTransaction()),"PaySimple");
		}

		[TestMethod]
		public void ASaleAtTheTerminal_ThatApprovedAPartOrIsStillRunning_IsInDoubt() {
			foreach((string fields,string expected) in new[] { ("'RESPONSE':'7','RESULTMSG':'Partial','APPROVEDAMOUNT':'20.00','TRANSACTIONID':'T7'","$20.00"),("'RESPONSE':'102','RESULTMSG':'Pending'","") }) {
				WithTerminal(RcmJson(fields),() => {
					(Patient patient,Payment payment,List<string> listMessages) run=RunSale(x => LedgerWindowRig.Call(x,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditSale,50d,false,"","",0m,null));
					AssertInDoubt(run,"Global Payments V1");
					Assert.IsTrue(run.listMessages.Any(x => x.Contains(expected)),string.Join("\n",run.listMessages));
				});
			}
		}

		///<summary>Global Payments V1's page: a part of the amount was approved. Nothing said so, and the row of the transaction expired by itself.</summary>
		[TestMethod]
		public void APage_ThatApprovedAPart_KeepsTheAmount_AndTellsStaff() {
			SetUpGlobalPaymentsV1();
			Patient patient=BPayDb.CreatePatient("Part");
			XWebResponse xWebResponse=new XWebResponse { PatNum=patient.PatNum,TransactionType=XWebTransactionType.CreditSale.ToString(),Amount=50,OrderId="ORDER-7",
				TransactionStatus=XWebTransactionStatus.EdgeExpressPending,DateTUpdate=DateTime.Now,HpfExpiration=DateTime.Now.AddMinutes(-20),CCSource=CreditCardSource.EdgeExpressCNP };
			XWebResponses.Insert(xWebResponse);
			DataCore.NonQ("UPDATE xwebresponse SET TransactionStatus="+POut.Int((int)XWebTransactionStatus.EdgeExpressExpired)+" WHERE TransactionStatus="+POut.Int((int)XWebTransactionStatus.EdgeExpressPending)
				+" AND XWebResponseNum<>"+POut.Long(xWebResponse.XWebResponseNum));//other tests' rows
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => EdgeExpressXml("007","Partial Approval","20.00") };
			try {
				EdgeExpress.CNP.ReconcilePending();
			}
			finally {
				XWebs.Mock=null;
			}
			xWebResponse=XWebResponses.GetOne(xWebResponse.XWebResponseNum);
			Assert.AreEqual(XWebTransactionStatus.EdgeExpressCompletePaymentApprovedPartial,xWebResponse.TransactionStatus,xWebResponse.DebugError);
			Assert.AreEqual(20,xWebResponse.Amount,0.001);
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM alertitem WHERE Description LIKE 'Card payment of $20.00%'"));
			Assert.AreEqual(0,Amounts(patient.PatNum).Count);
			StringAssert.Contains(EdgeExpress.CNP.GetUserMessage(xWebResponse),"$20.00");
		}

		///<summary>A void through X-Web, from the list of card transactions: the lost answer closed the program's window with an error, and nothing was kept of it.</summary>
		[TestMethod]
		public void AnXWebVoid_WhoseAnswerIsLost_LeavesATrace() {
			SetUpXWeb();
			(Patient patient,Payment payment)=NewPayment();
			XWebResponse xWebResponse=new XWebResponse { PatNum=patient.PatNum,PaymentNum=payment.PayNum,TransactionID="T1",TransactionType="CreditSaleTransaction",Amount=50,
				TransactionStatus=XWebTransactionStatus.DtgPaymentApproved,XWebResponseCode=XWebResponseCodes.Approval,DateTUpdate=DateTime.Now };
			XWebResponses.Insert(xWebResponse);
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => throw new WebException("lost",WebExceptionStatus.ReceiveFailure) };
			bool isVoided=true;
			List<string> listMessages;
			try {
				listMessages=LedgerWindowRig.Run(() => {
					using Form form=new Form();
					isVoided=PortalPaymentL.VoidXWeb(form,patient.PatNum,xWebResponse.XWebResponseNum,payment.PayNum,"Void");
				});
			}
			finally {
				XWebs.Mock=null;
			}
			Assert.IsFalse(isVoided);
			StringAssert.Contains(TerminalLog(patient.PatNum),"X-Web gave no result for a card void of $50.00, transaction T1");
			Assert.IsTrue(listMessages.Any(x => x.Contains("may or may not have gone through")),string.Join("\n",listMessages));
		}
		#endregion The payment window

		#region Recurring charges
		///<summary>What the program's own run of recurring charges makes of one card. The program refuses to run it outside the tests.</summary>
		private static RecurringCharge RunRecurring(CreditCard creditCard,bool isManual=false) {
			Assert.IsTrue(IsDue(creditCard));
			RecurringChargerator recurringChargerator=new RecurringChargerator(new NoLog(),isManual) { IsForTest=true };
			List<RecurringChargeData> listRecurringChargeDatas=recurringChargerator.FillCharges(new List<Clinic>()).Where(x => x.RecurringCharge.CreditCardNum==creditCard.CreditCardNum).ToList();
			Assert.AreEqual(1,listRecurringChargeDatas.Count);
			recurringChargerator.SendCharges(listRecurringChargeDatas,false);
			return GetRecurringCharges(creditCard).Single();
		}

		private static CreditCard CreateRecurringCard(CreditCardSource creditCardSource,string payConnectToken="",string paySimpleToken="",string xChargeToken="") {
			Patient patient=BPayDb.CreatePatient("Monthly");
			BPayDb.CreateProcedure(patient,ProcStat.C,200);
			CreditCard creditCard=CreateRecurringCard(patient,payConnectToken);
			creditCard.PaySimpleToken=paySimpleToken;
			creditCard.XChargeToken=xChargeToken;
			creditCard.CCSource=creditCardSource;
			CreditCards.Update(creditCard);
			return creditCard;
		}

		///<summary>A charge whose result is not known got a payment of $0.00 that said "declined", and the next run charged the card again.</summary>
		[TestMethod]
		public void ARecurringCharge_WhoseResultIsNotKnown_IsNoDecline_AndMakesNoPayment() {
			SetUpPayConnect();
			_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(request.Method==HttpMethod.Post ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NotFound)));
			AssertRecurringInDoubt("PayConnect",CreateRecurringCard(CreditCardSource.PayConnect,payConnectToken:"tok-doubt"));
			DataCore.NonQ("UPDATE program SET Enabled=0");
			SetUpPaySimple();
			AssertRecurringInDoubt("PaySimple",CreateRecurringCard(CreditCardSource.PaySimple,paySimpleToken:"7300000077"));
			DataCore.NonQ("UPDATE program SET Enabled=0");
			SetUpXWeb();
			try {
				XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => throw GetWebException(503) };
				AssertRecurringInDoubt("X-Web, an error",CreateRecurringCard(CreditCardSource.XServer,xChargeToken:"alias-503"));
				XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => "<GatewayResponse><ResponseCode>007</ResponseCode><TransactionID>T7</TransactionID><Amount>20.00</Amount></GatewayResponse>" };
				StringAssert.Contains(AssertRecurringInDoubt("X-Web, a part",CreateRecurringCard(CreditCardSource.XServer,xChargeToken:"alias-007")).ErrorMsg,"$20.00");
				DataCore.NonQ("UPDATE program SET Enabled=0");
				SetUpGlobalPaymentsV1();
				XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => EdgeExpressXml("007","Partial Approval","20.00") };
				StringAssert.Contains(AssertRecurringInDoubt("Global Payments V1, a part",CreateRecurringCard(CreditCardSource.EdgeExpressCNP,xChargeToken:"alias-ee7")).ErrorMsg,"$20.00");
			}
			finally {
				XWebs.Mock=null;
			}
		}

		private static RecurringCharge AssertRecurringInDoubt(string name,CreditCard creditCard,bool isManual=false) {
			RecurringCharge recurringCharge=RunRecurring(creditCard,isManual);
			Assert.AreEqual(RecurringChargeStatus.ChargeFailed,recurringCharge.ChargeStatus,name+": "+recurringCharge.ErrorMsg);
			Assert.AreEqual(0,Amounts(creditCard.PatNum).Count,name+": no payment of $0.00, which would say that the card was not charged.");
			return recurringCharge;
		}

		///<summary>X-Charge's own program on the computer: no result file, and one that doesn't say what became of the charge. The second was a decline with a payment of $0.00.</summary>
		[TestMethod]
		public void ARecurringCharge_WithoutAResultOfXCharge_IsNoDecline() {
			foreach(string[] arrayLines in new[] { new string[0],new[] { "TYPE=Purchase","XCTRANSACTIONID=123" },new[] { "RESULT=" } }) {
				SetUpXCharge(arrayLines);
				string name="X-Charge: "+string.Join("|",arrayLines);
				StringAssert.Contains(AssertRecurringInDoubt(name,CreateRecurringCard(CreditCardSource.XServer,xChargeToken:"XAW"+arrayLines.Length+string.Concat(arrayLines).Length),isManual:true).ErrorMsg,
					"Check the card processor's records before charging this card again.",name);
			}
			SetUpXCharge("RESULT=DECLINED","DESCRIPTION=DECLINED");
			CreditCard creditCard=CreateRecurringCard(CreditCardSource.XServer,xChargeToken:"XAWno");
			Assert.AreEqual(RecurringChargeStatus.ChargeDeclined,RunRecurring(creditCard,isManual:true).ChargeStatus);
			CollectionAssert.AreEqual(new List<double> { 0 },Amounts(creditCard.PatNum));
		}

		[TestMethod]
		public void ARecurringCharge_ThatIsRefused_StaysADecline() {
			SetUpXWeb();
			CreditCard creditCard=CreateRecurringCard(CreditCardSource.XServer,xChargeToken:"alias-001");
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => "<GatewayResponse><ResponseCode>001</ResponseCode><ResponseDescription>Decline</ResponseDescription></GatewayResponse>" };
			try {
				Assert.AreEqual(RecurringChargeStatus.ChargeDeclined,RunRecurring(creditCard).ChargeStatus);
			}
			finally {
				XWebs.Mock=null;
			}
			CollectionAssert.AreEqual(new List<double> { 0 },Amounts(creditCard.PatNum));
		}
		#endregion Recurring charges
	}
}
