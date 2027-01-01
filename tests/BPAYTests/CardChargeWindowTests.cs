// The card payments of the payment window (BUGS-LEDGER; docs/specs/api-ledger.md, 4.2 and section 9, bugs 1 to 8): what is stored and what is said when the
// processor's answer is lost, when its status cannot be read, when the window closes, and what a void writes. No processor is ever contacted: PayConnect and
// PaySimple answer from a script, X-Charge is a small command file, Global Payments V1's terminal a function. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using UnitTestsCore;
using ForkMigrationTests;
using VendorDirectTests;

namespace BPAYTests {
	[TestClass]
	public partial class CardChargeWindowTests {
		private const string API_KEY="fake-api-key-for-tests";
		private const string SECRET="fake-secret-for-tests";
		private const string REF_NUM="R-1001";
		private FakeHttpHandler _fakeHttpHandler=null!;
		private long _payType;
		private string _folder=null!;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.PaymentCreate,EnumPermType.PaymentEdit,EnumPermType.AccountModule);
			_payType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum;
			_fakeHttpHandler=new FakeHttpHandler();
			PayConnect2.HttpHandlerForTests=_fakeHttpHandler;
			PaySimple.SetTestHttpHandler(_fakeHttpHandler,TimeSpan.FromMilliseconds(1),TimeSpan.FromSeconds(5));
			_folder=Path.Combine(Path.GetTempPath(),"bledg_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
			DataCore.NonQ("UPDATE program SET Enabled=0");
			Cache.Refresh(InvalidType.Programs);
		}

		[TestCleanup]
		public void TestCleanup() {
			PayConnect2.HttpHandlerForTests=null;
			PaySimple.SetTestHttpHandler(null);
			if(_folder!=null && Directory.Exists(_folder)) {
				Directory.Delete(_folder,true);
			}
			if(BPayDb.SkipReason==null) {
				DataCore.NonQ("UPDATE program SET Enabled=0");
				Cache.Refresh(InvalidType.Programs);
			}
		}

		#region Setup
		private static void SetProp(ProgramName programName,string desc,string value) {
			long programNum=Programs.GetProgramNum(programName);
			DataCore.NonQ("DELETE FROM programproperty WHERE ClinicNum=0 AND ProgramNum="+POut.Long(programNum)+" AND PropertyDesc='"+POut.String(desc)+"'");
			DataCore.NonQ("INSERT INTO programproperty (ProgramNum,PropertyDesc,PropertyValue,ComputerName,ClinicNum,IsMasked,IsHighSecurity) VALUES ("
				+POut.Long(programNum)+",'"+POut.String(desc)+"','"+POut.String(value)+"','',0,0,0)");
		}

		private static void Enable(ProgramName programName,string path="") {
			Programs.InsertIfMissing(programName,programName.ToString());
			DataCore.NonQ("UPDATE program SET Enabled=1,Path='"+POut.String(path)+"' WHERE ProgName='"+POut.String(programName.ToString())+"'");
			Cache.Refresh(InvalidType.Programs);
		}

		private void SetUpPayConnect() {
			Enable(ProgramName.PayConnect);
			SetProp(ProgramName.PayConnect,PayConnect.ProgramProperties.ProgramVersion,"2");
			SetProp(ProgramName.PayConnect,PayConnect.ProgramProperties.ApiKey,API_KEY);
			SetProp(ProgramName.PayConnect,PayConnect.ProgramProperties.ApiSecret,SECRET);
			SetProp(ProgramName.PayConnect,PayConnect.ProgramProperties.IntegrationType,"0");
			SetProp(ProgramName.PayConnect,PayConnect.ProgramProperties.PayConnectPreventSavingNewCC,"0");
			SetProp(ProgramName.PayConnect,"PaymentType",_payType.ToString());
			SetProp(ProgramName.PayConnect,"TerminalProcessingEnabled","0");
			Cache.Refresh(InvalidType.Programs);
		}

		private void SetUpPaySimple() {
			Enable(ProgramName.PaySimple);
			SetProp(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimpleApiUserName,"APIUserTest01");
			SetProp(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimpleApiKey,"fake-key-for-tests-only");
			SetProp(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimpleEnvironment,PaySimple.Environments.Sandbox);
			SetProp(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimplePayTypeCC,_payType.ToString());
			SetProp(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimplePreventSavingNewCC,"0");
			SetProp(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimplePrintReceipt,"0");
			Cache.Refresh(InvalidType.Programs);
		}

		private void SetUpGlobalPaymentsV1() {
			Enable(ProgramName.EdgeExpress);
			SetProp(ProgramName.EdgeExpress,ProgramProperties.PropertyDescs.EdgeExpress.XWebID,"800000001844");
			SetProp(ProgramName.EdgeExpress,ProgramProperties.PropertyDescs.EdgeExpress.AuthKey,"fakeAuthKeyForTests0000000000000");
			SetProp(ProgramName.EdgeExpress,ProgramProperties.PropertyDescs.EdgeExpress.TerminalID,"80000001");
			SetProp(ProgramName.EdgeExpress,ProgramProperties.PropertyDescs.EdgeExpress.PaymentType,_payType.ToString());
			Cache.Refresh(InvalidType.Programs);
		}

		///<summary>X-Charge as a command file that writes these lines to the result file it is given (none: it writes no file).</summary>
		private void SetUpXCharge(params string[] arrayLines) {
			string path=Path.Combine(_folder,"XChargeStandIn.cmd");
			StringBuilder stringBuilder=new StringBuilder("@echo off\r\nsetlocal\r\nset \"f=\"\r\n:next\r\nif \"%~1\"==\"\" goto done\r\nset \"a=%~1\"\r\n"
				+"if /i \"%a:~0,12%\"==\"/RESULTFILE:\" set \"f=%a:~12%\"\r\nshift\r\ngoto next\r\n:done\r\n");
			if(arrayLines.Length==0) {
				stringBuilder.Append("exit /b 0\r\n");
			}
			else {
				File.WriteAllLines(Path.Combine(_folder,"answer.txt"),arrayLines);
				stringBuilder.Append("copy /y \""+Path.Combine(_folder,"answer.txt")+"\" %f% >nul\r\n");
			}
			File.WriteAllText(path,stringBuilder.ToString());
			Enable(ProgramName.Xcharge,path);
			SetProp(ProgramName.Xcharge,"Username","u");
			SetProp(ProgramName.Xcharge,"Password",MiscUtils.Encrypt("p"));
			SetProp(ProgramName.Xcharge,"PaymentType",_payType.ToString());
			Cache.Refresh(InvalidType.Programs);
		}

		private static CreditCard CreateCard(Patient patient,CreditCardSource creditCardSource,string payConnectToken="",string paySimpleToken="",string xChargeToken="") {
			CreditCard creditCard=new CreditCard { PatNum=patient.PatNum,CCNumberMasked="XXXXXXXXXXXX1111",CCExpiration=DateTime.Today.AddYears(2),Zip="00000",Procedures="",
				PayConnectToken=payConnectToken,PaySimpleToken=paySimpleToken,XChargeToken=xChargeToken,CCSource=creditCardSource };
			CreditCards.Insert(creditCard);
			return creditCard;
		}

		private static string PayConnectJson(string referenceId,string status="Processed",string type="Sale") {
			return "{\"referenceId\":\""+referenceId+"\",\"invoiceNumber\":\"OPMS-1\",\"status\":\""+status+"\",\"type\":\""+type+"\",\"amount\":5000,\"amountSurcharged\":0,"
				+"\"authCode\":\"A1\",\"merchantId\":7,\"paymentMethod\":{\"cardPaymentMethod\":{\"cardLast4Digits\":\"1111\",\"network\":\"Visa\",\"cardToken\":\"tok-1\","
				+"\"expiry\":\"1230\"}}}";
		}

		private static HttpRequestException Lost() {
			return new HttpRequestException("lost",new WebException("lost",WebExceptionStatus.ReceiveFailure));
		}

		///<summary>A new payment of 50.00 on a completed procedure, as the Account module makes it before it opens the window.</summary>
		private (Patient patient,Payment payment) NewPayment(double amount=50) {
			Patient patient=BPayDb.CreatePatient("Card");
			BPayDb.CreateProcedure(patient,ProcStat.C,200);
			Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,amount,payType:_payType);
			return (patient,payment);
		}

		private static FormPayment Open(Patient patient,Payment payment) {
			return new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment,false) { IsNew=true };
		}

		private static bool PressSaveOn<T>(Form form) where T:Form {
			if(!(form is T)) {
				return false;
			}
			LedgerWindowRig.Call(form,"butSave_Click");
			return true;
		}

		private static DataRow? StoredPayment(long payNum) {
			DataTable table=DataCore.GetTable("SELECT * FROM payment WHERE PayNum="+POut.Long(payNum));
			return table.Rows.Count==0 ? null : table.Rows[0];
		}

		private static string TerminalLog(long patNum) {
			DataTable table=DataCore.GetTable("SELECT LogText FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.CreditCardTerminal)+" AND PatNum="+POut.Long(patNum));
			return string.Join("|",table.Rows.Cast<DataRow>().Select(x => x["LogText"].ToString()));
		}

		private static List<double> Amounts(long patNum) {
			return DataCore.GetTable("SELECT PayAmt FROM payment WHERE PatNum="+POut.Long(patNum)+" ORDER BY PayNum").Rows.Cast<DataRow>().Select(x => PIn.Double(x["PayAmt"].ToString()))
				.ToList();
		}
		#endregion Setup

		#region PayConnect
		[TestMethod]
		public void PayConnect_Charged_ThePaymentSaysSoBeforeSave() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment(0);
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM))));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					formPayment.MakePayConnectTransaction();
				});//the program ends here: no Save
			},funcDialog:PressSaveOn<FormPayConnect2>);
			DataRow row=StoredPayment(payment.PayNum)!;
			StringAssert.Contains(row["PayNote"].ToString(),REF_NUM,"The card was charged: the payment has to say so.");
			Assert.AreEqual("1",row["IsCcCompleted"].ToString());
			Assert.AreEqual(((int)CreditCardSource.PayConnect).ToString(),row["PaymentSource"].ToString());
		}

		///<summary>A mistyped surcharge was saved as 0.00 without a word.</summary>
		[TestMethod]
		public void AMistypedSurcharge_IsNotSaved() {
			(Patient patient,Payment payment)=NewPayment();
			payment.MerchantFee=1.5;
			Payments.Update(payment,true);
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textSurcharge").Text="1.5O";
					Assert.IsFalse((bool)LedgerWindowRig.Call(formPayment,"SavePaymentToDb")!);
					Assert.AreEqual("1.5O",LedgerWindowRig.Get<Control>(formPayment,"textSurcharge").Text);
					Assert.AreEqual(1.5,Payments.GetPayment(payment.PayNum).MerchantFee,0.001);
				});
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("Please enter a valid amount for 'Surcharge Fee'.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		///<summary>A mistyped amount was 0.00 for the card's company, and Save refused it only afterwards.</summary>
		[TestMethod]
		public void AMistypedAmount_RunsNoCard() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment(0);
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			int countSent=0;
			_fakeHttpHandler.SetDefault((request,ct) => {
				countSent++;
				return System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM)));
			});
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="5O.00";
					Assert.IsNull(formPayment.MakePayConnectTransaction());
				});
			},funcDialog:PressSaveOn<FormPayConnect2>);
			Assert.AreEqual(0,countSent);
			Assert.IsTrue(listMessages.Any(x => x.Contains("Please enter a valid amount.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void PayConnect_ChargedButItsStatusCannotBeRead_IsAPaymentNotADecline() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(request.Method==HttpMethod.Post
				? FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM)) : FakeHttpHandler.MakeResponse(HttpStatusCode.InternalServerError,"")));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();
					LedgerWindowRig.Call(formPayment,"butSave_Click");
				});
			},funcDialog:PressSaveOn<FormPayConnect2>);
			DataRow row=StoredPayment(payment.PayNum)!;
			Assert.AreEqual(50,PIn.Double(row["PayAmt"].ToString()),0.001,"PayConnect approved 50.00.");
			Assert.AreEqual("1",row["IsCcCompleted"].ToString());
			Assert.AreEqual("50",DataCore.GetScalar("SELECT SUM(SplitAmt) FROM paysplit WHERE PayNum="+POut.Long(payment.PayNum)));
		}

		[TestMethod]
		public void PayConnect_NoAnswer_IsNotADecline_LeavesATrace_AndASecondChargeIsAsked() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => request.Method==HttpMethod.Post ? throw Lost() : System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,"[]")));
			int countSent=0;
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();
					countSent=_fakeHttpHandler.Requests.Count(x => x.Method==HttpMethod.Post);
					formPayment.MakePayConnectTransaction();//asked, and the answer is No
					Assert.AreEqual(countSent,_fakeHttpHandler.Requests.Count(x => x.Method==HttpMethod.Post),"Not charged again without a yes.");
					LedgerWindowRig.Call(formPayment,"butSave_Click");
				});
			},funcDialog:PressSaveOn<FormPayConnect2>);
			Assert.AreEqual(1,countSent);
			Assert.IsTrue(listMessages.Any(x => x.Contains("again") && x.Contains("&Yes")),string.Join("\n",listMessages));
			DataRow row=StoredPayment(payment.PayNum)!;
			Assert.AreEqual(50,PIn.Double(row["PayAmt"].ToString()),0.001,"Not known is not declined: the amount stays.");
			string log=TerminalLog(patient.PatNum);
			StringAssert.Contains(log,"PayConnect");
			StringAssert.Contains(log,"$50.00");
			StringAssert.Contains(log,"OPMS-","PayConnect's invoice number");
			StringAssert.Contains(row["PayNote"].ToString(),"OPMS-","and on the payment");
		}

		[TestMethod]
		public void PayConnect_CancelAfterACharge_VoidsWhatWasCharged_NotWhatTheNoteSays() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,
				PayConnectJson(REF_NUM,request.Method==HttpMethod.Put ? "Voided" : "Processed"))));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();
					Control textNote=LedgerWindowRig.Get<Control>(formPayment,"textNote");
					textNote.Text=textNote.Text.Replace(REF_NUM,"R-9999");
					formPayment.Close();
				});
			},text => text.Contains("This will void the transaction") ? DialogResult.Yes : (DialogResult?)null,PressSaveOn<FormPayConnect2>);
			RecordedRequest recordedRequest=_fakeHttpHandler.Requests.Single(x => x.RequestUri.AbsolutePath.EndsWith("/voids"));
			StringAssert.Contains(recordedRequest.Body,REF_NUM);
			CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum));
		}
		[TestMethod]
		public void PayConnect_VoidOfAStoredPayment_IsInTheAuditTrail() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM,"Voided"))));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment,false) { IsNew=false };
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
			},funcDialog:form => {
				if(!(form is FormPayConnect2)) {
					return false;
				}
				LedgerWindowRig.Get<RadioButton>(form,"radioVoid").Checked=true;
				LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=REF_NUM;
				return PressSaveOn<FormPayConnect2>(form);
			});
			CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum));
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.PaymentCreate)+" AND PatNum="+POut.Long(patient.PatNum)
				+" AND LogText LIKE '%50.00%'"));
		}

		///<summary>PayConnect's payment form charges the card before Save is pressed in the window around it.</summary>
		[TestMethod]
		public void PayConnect_TheFormHasCharged_TheWindowDoesNotCloseWithoutTakingIt() {
			SetUpPayConnect();
			(Patient patient,Payment _)=NewPayment();
			CreditCard creditCard=CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");//so that no payment form is loaded here
			bool isOpen=false;
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayConnect2 formPayConnect2=new FormPayConnect2(0,patient,creditCard,50);
				LedgerWindowRig.WithOpen(formPayConnect2,() => {
					LedgerWindowRig.Set(formPayConnect2,"_didHostedFormSucceed",true);
					formPayConnect2.Close();
					isOpen=!formPayConnect2.IsDisposed && formPayConnect2.Visible;
				});
			});
			Assert.IsTrue(isOpen);
			Assert.IsTrue(listMessages.Any(x => x.Contains("Save")),string.Join("\n",listMessages));
		}
		#endregion PayConnect

		#region PaySimple
		[TestMethod]
		public void PaySimple_NoAnswer_IsNotADecline_AndLeavesATrace() {
			SetUpPaySimple();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
			_fakeHttpHandler.SetDefault((request,ct) => request.Method==HttpMethod.Post ? throw Lost() : System.Threading.Tasks.Task.FromResult(
				FakeHttpHandler.MakeResponse(HttpStatusCode.NotFound)));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePaySimpleTransaction();
					LedgerWindowRig.Call(formPayment,"butSave_Click");
				});
			},funcDialog:PressSaveOn<FormPaySimple>);
			string log=TerminalLog(patient.PatNum);
			StringAssert.Contains(log,"PaySimple");
			StringAssert.Contains(log,"$50.00");
			StringAssert.Contains(log,"order","the order number PaySimple was given");
			DataRow row=StoredPayment(payment.PayNum)!;
			Assert.AreEqual(50,PIn.Double(row["PayAmt"].ToString()),0.001,"Not known is not declined: the amount stays.");
			StringAssert.Contains(row["PayNote"].ToString(),"PaySimple");
		}

		[TestMethod]
		public void PaySimple_Declined_StaysADecline() {
			SetUpPaySimple();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.Created,
				"{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"Created\",\"HttpStatusCode\":201,\"PagingDetails\":null},\"Response\":{\"Id\":29124043,\"CustomerId\":1,\"AccountId\":7300000001,"
				+"\"ReferenceId\":0,\"Status\":\"Failed\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\",\"ProviderAuthCode\":\"DECLINE\",\"Amount\":50.00,\"OrderId\":null,"
				+"\"PaymentDate\":\"2026-10-01T06:00:00Z\",\"FailureData\":{\"Code\":\"D5\",\"Description\":\"Insufficient funds (synthetic)\",\"MerchantActionText\":\"\",\"IsDecline\":true}}}")));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePaySimpleTransaction();
					LedgerWindowRig.Call(formPayment,"butSave_Click");
				});
			},YesWhenDeclined,PressSaveOn<FormPaySimple>);
			Assert.IsNull(StoredPayment(payment.PayNum),"ANS-LEDGER (owner, 2026-12-23): a declined card leaves no payment; before, one of $0 was stored.");
			StringAssert.Contains(TerminalLog(patient.PatNum),"PaySimple did not approve a card sale of $50.00");
		}
		#endregion PaySimple

		#region X-Charge
		[TestMethod]
		public void XCharge_NoResultFile_LeavesATraceWithTheAmount() {
			SetUpXCharge();
			LedgerWindowRig.Run(() => {
				//as the insurance payment window charges an insurer's card
				using FormPayment formPayment=new FormPayment(new Patient(),new Family(),new Payment(),false);
				string note=formPayment.MakeXChargeTransaction(73.25);
				StringAssert.Contains(note??"","$73.25","The insurance payment's note gets it.");
			});
			StringAssert.Contains(TerminalLog(0),"$73.25");
			StringAssert.Contains(TerminalLog(0),"X-Charge");
		}

		[TestMethod]
		public void XCharge_AResultFileWithoutAResult_IsNotASuccess() {
			SetUpXCharge("TYPE=Purchase");
			LedgerWindowRig.Run(() => {
				using FormPayment formPayment=new FormPayment(new Patient(),new Family(),new Payment(),false);
				formPayment.MakeXChargeTransaction(74.25);
				Assert.IsFalse(LedgerWindowRig.Get<bool>(formPayment,"_wasCreditCardSuccessful"));
			});
			StringAssert.Contains(TerminalLog(0),"$74.25");
		}

		[TestMethod]
		public void XCharge_VoidRefused_WritesNoVoidPayment() {
			SetUpXCharge("RESULT=FAILURE","DESCRIPTION=Transaction already settled");
			(Patient patient,Payment payment)=NewPayment();
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Call(formPayment,"VoidXChargeTransaction","123","50.00",false);
				});
			});
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum),"The card is still charged.");
			Assert.IsTrue(listMessages.Any(x => x.Contains("void")),string.Join("\n",listMessages));
		}

		[TestMethod]
		public void XCharge_VoidOfAnotherAmount_IsThatAmount() {
			SetUpXCharge("RESULT=SUCCESS","TYPE=Void","XCTRANSACTIONID=123","APPROVEDAMOUNT=40.00");
			(Patient patient,Payment payment)=NewPayment();
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Call(formPayment,"VoidXChargeTransaction","123","50.00",false);
				});
			});
			CollectionAssert.AreEqual(new List<double> { 50,-40 },Amounts(patient.PatNum));
			Assert.AreEqual("-40",DataCore.GetScalar("SELECT SUM(SplitAmt) FROM paysplit WHERE PatNum="+POut.Long(patient.PatNum)+" AND SplitAmt<0"));
		}

		[TestMethod]
		public void XCharge_RefusesToDeleteTheCard_TheCardStays() {
			SetUpXCharge("RESULT=FAILURE","DESCRIPTION=Alias is in use");
			Patient patient=BPayDb.CreatePatient("Alias");
			CreditCard creditCard=CreateCard(patient,CreditCardSource.XServer,xChargeToken:"XAW1");
			LedgerWindowRig.Run(() => {
				FormCreditCardEdit formCreditCardEdit=new FormCreditCardEdit(patient) { CreditCardCur=creditCard };
				LedgerWindowRig.WithOpen(formCreditCardEdit,() => LedgerWindowRig.Call(formCreditCardEdit,"butDelete_Click"));
			},text => text.Contains("Are you sure you want to delete") ? DialogResult.OK : (DialogResult?)null);
			Assert.IsNotNull(CreditCards.GetOne(creditCard.CreditCardNum));
		}

		[TestMethod]
		public void XCharge_NoLongerKnowsTheCard_TheCardIsDeleted() {
			SetUpXCharge("RESULT=FAILURE","DESCRIPTION=Alias does not exist");
			Patient patient=BPayDb.CreatePatient("Alias");
			CreditCard creditCard=CreateCard(patient,CreditCardSource.XServer,xChargeToken:"XAW2");
			LedgerWindowRig.Run(() => {
				FormCreditCardEdit formCreditCardEdit=new FormCreditCardEdit(patient) { CreditCardCur=creditCard };
				LedgerWindowRig.WithOpen(formCreditCardEdit,() => LedgerWindowRig.Call(formCreditCardEdit,"butDelete_Click"));
			},text => text.Contains("Are you sure you want to delete") ? DialogResult.OK : (DialogResult?)null);
			Assert.IsNull(CreditCards.GetOne(creditCard.CreditCardNum));
		}
		///<summary>Global Payments V2 keeps its token where X-Charge and Global Payments V1 keep theirs: neither is asked about its card, whose token it doesn't know.</summary>
		[TestMethod]
		public void AGlobalPaymentsV2Card_IsDeletedAndChanged_WithoutAnotherProcessor() {
			SetUpXCharge("RESULT=FAILURE","DESCRIPTION=Alias is in use");
			Patient patient=BPayDb.CreatePatient("Alias");
			foreach(ProgramName programName in new[] { ProgramName.Xcharge,ProgramName.EdgeExpress }) {
				if(programName==ProgramName.EdgeExpress) {
					SetUpGlobalPaymentsV1();
				}
				CreditCard creditCard=CreateCard(patient,CreditCardSource.MeetInTheCloudTerminal,xChargeToken:"PMT_1");
				int countAsked=0;
				EdgeExpress.RCM.FuncDownloadForTests=x => {
					countAsked++;
					return RcmJson("'RESULT':'1','RESULTMSG':'Alias not found'");
				};
				try {
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormCreditCardEdit formCreditCardEdit=new FormCreditCardEdit(patient) { CreditCardCur=CreditCards.GetOne(creditCard.CreditCardNum) };
						LedgerWindowRig.WithOpen(formCreditCardEdit,() => {
							LedgerWindowRig.Get<Control>(formCreditCardEdit,"textExpDate").Text="1131";
							LedgerWindowRig.Call(formCreditCardEdit,"butSave_Click");
						});
						Assert.AreEqual(2031,CreditCards.GetOne(creditCard.CreditCardNum).CCExpiration.Year,programName.ToString());
						formCreditCardEdit=new FormCreditCardEdit(patient) { CreditCardCur=CreditCards.GetOne(creditCard.CreditCardNum) };
						LedgerWindowRig.WithOpen(formCreditCardEdit,() => LedgerWindowRig.Call(formCreditCardEdit,"butDelete_Click"));
					},text => text.Contains("Are you sure you want to delete") ? DialogResult.OK : (DialogResult?)null);
					Assert.IsNull(CreditCards.GetOne(creditCard.CreditCardNum),programName+"\n"+string.Join("\n",listMessages));
					Assert.AreEqual(0,countAsked);
				}
				finally {
					EdgeExpress.RCM.FuncDownloadForTests=null;
				}
			}
		}

		///<summary>A new expiration that the processor refused was saved here all the same, so that the next charge was refused and nobody knew why; X-Charge without a result file ended the program's window
		///with an error. The card stays as it was, and staff are told. What the processor isn't told of, such as a note, is saved without asking it.</summary>
		[TestMethod]
		public void AnExpirationThatTheProcessorRefuses_IsNotSaved() {
			int countAsked=0;
			EdgeExpress.RCM.FuncDownloadForTests=x => {
				countAsked++;
				return RcmJson("'RESULT':'1','RESULTMSG':'Refused'");
			};
			string code="001";
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => EdgeExpressXml(code,"Test","0.00") };
			try {
				foreach(string processor in new[] { "X-Charge refuses","X-Charge without a file","X-Charge","V1 refuses","V1" }) {
					DataCore.NonQ("UPDATE program SET Enabled=0");
					bool isDone=processor=="X-Charge" || processor=="V1";
					code=isDone ? "005" : "001";
					if(processor.StartsWith("V1")) {
						SetUpGlobalPaymentsV1();
					}
					else {
						SetUpXCharge(processor=="X-Charge without a file" ? new string[0] : new[] { isDone ? "RESULT=SUCCESS" : "RESULT=FAILURE" });
					}
					Patient patient=BPayDb.CreatePatient("Expires");
					CreditCard creditCard=CreateCard(patient,processor.StartsWith("V1") ? CreditCardSource.EdgeExpressRCM : CreditCardSource.XServer,xChargeToken:"XAW5");
					creditCard.CCExpiration=new DateTime(2030,12,31);
					CreditCards.Update(creditCard);
					countAsked=0;
					List<string> listErrors=new List<string>();
					List<string> save(string control,string text) => LedgerWindowRig.Run(() => {
						FormCreditCardEdit formCreditCardEdit=new FormCreditCardEdit(patient) { CreditCardCur=CreditCards.GetOne(creditCard.CreditCardNum) };
						LedgerWindowRig.WithOpen(formCreditCardEdit,() => {
							LedgerWindowRig.Get<Control>(formCreditCardEdit,control).Text=text;
							LedgerWindowRig.Call(formCreditCardEdit,"butSave_Click");
						});
					},funcDialog:form => {
						if(form.GetType().Name=="FormFrame") {//A WPF window. An error with its details is one, no message box.
							object frmHosted=LedgerWindowRig.Get<object>(LedgerWindowRig.Get<object>(form,"UIManager_"),"FrmODBaseHosted");
							if(frmHosted.GetType().Name=="FrmFriendlyException") {
								listErrors.Add(LedgerWindowRig.Get<string>(frmHosted,"_friendlyMessage"));
							}
						}
						return false;
					}).Concat(listErrors).ToList();
					List<string> listMessages=save("textAddress","1 Example St");
					CreditCard creditCardStored=CreditCards.GetOne(creditCard.CreditCardNum);
					Assert.AreEqual("1 Example St|0",creditCardStored.Address+"|"+countAsked,processor+"\n"+string.Join("\n",listMessages));
					Assert.IsFalse(listMessages.Any(x => x.Contains("problem")),processor+"\n"+string.Join("\n",listMessages));
					listMessages=save("textExpDate","1131");
					string textAll=processor+"\n"+string.Join("\n",listMessages);
					creditCardStored=CreditCards.GetOne(creditCard.CreditCardNum);
					Assert.AreEqual(isDone ? 2031 : 2030,creditCardStored.CCExpiration.Year,textAll);
					Assert.AreEqual(!isDone,listMessages.Any(x => x.Contains("The card stays as it was.")),textAll);
				}
			}
			finally {
				EdgeExpress.RCM.FuncDownloadForTests=null;
				XWebs.Mock=null;
			}
		}

		///<summary>The card that was added is the one selected, for the buttons beside the list: it comes first in the list, and the last one was selected.</summary>
		[TestMethod]
		public void XCharge_AddingACard_SelectsIt() {
			SetUpXCharge("RESULT=SUCCESS","XCACCOUNTID=XAW4","ACCOUNT=************2222","EXPIRATION=1230");
			Patient patient=BPayDb.CreatePatient("Added");
			CreateCard(patient,CreditCardSource.XServer,xChargeToken:"XAW5");
			string cardNumber="";
			LedgerWindowRig.Run(() => {
				FormCreditCardManage formCreditCardManage=new FormCreditCardManage(patient);
				LedgerWindowRig.WithOpen(formCreditCardManage,() => {
					LedgerWindowRig.Call(formCreditCardManage,"butAdd_Click");
					cardNumber=string.Join("|",LedgerWindowRig.Get<OpenPmsDental.UI.GridOD>(formCreditCardManage,"gridMain").SelectedTags<CreditCard>().Select(x => x.CCNumberMasked));
				});
			});
			Assert.AreEqual(2,CreditCards.Refresh(patient.PatNum).Count);
			StringAssert.EndsWith(cardNumber,"2222");
			Assert.IsFalse(cardNumber.Contains('|'),cardNumber);
		}

		[TestMethod]
		public void XCharge_AddingACard_IsLoggedOnce() {
			SetUpXCharge("RESULT=SUCCESS","XCACCOUNTID=XAW3","ACCOUNT=************1111","EXPIRATION=1230");
			Patient patient=BPayDb.CreatePatient("Added");
			LedgerWindowRig.Run(() => {
				FormCreditCardManage formCreditCardManage=new FormCreditCardManage(patient);
				LedgerWindowRig.WithOpen(formCreditCardManage,() => LedgerWindowRig.Call(formCreditCardManage,"butAdd_Click"));
			});
			Assert.AreEqual(1,CreditCards.Refresh(patient.PatNum).Count);
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.CreditCardEdit)+" AND PatNum="+POut.Long(patient.PatNum)));
		}
		///<summary>Bug 76: the payment's note had the saved card's token, X-Charge's and PaySimple's. The card itself is saved with it, as before.</summary>
		[TestMethod]
		public void ThePaymentsNote_HasNoTokenOfTheCard() {
			SetUpXCharge("RESULT=SUCCESS","TYPE=Purchase","XCTRANSACTIONID=15042618","XCACCOUNTID=XAW3synthetic","ACCOUNT=XXXXXXXXXXXX1111","EXPIRATION=1230","APPROVEDAMOUNT=50.00");
			(Patient patient,Payment payment)=NewPayment();
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakeXChargeTransaction());
			},funcDialog:PressSaveOnAny);
			string note=StoredPayment(payment.PayNum)!["PayNote"].ToString()!;
			StringAssert.Contains(note,"XCTRANSACTIONID=15042618");
			Assert.IsFalse(note.Contains("XAW3synthetic"),note);
			note=new PaySimple.ApiResponse { TransType=PaySimple.TransType.SALE,Status="Authorized",AuthCode="1",RefNumber="29124045",PaySimpleToken="7300000001",Amount=50 }.ToNoteString();
			StringAssert.Contains(note,"29124045");
			Assert.IsFalse(note.Contains("7300000001"),note);
		}
		#endregion X-Charge

		///<summary>Edit Payment deletes an unsaved refund by itself. One whose card refund it voided is stored with its void: both stay, so that the account shows that nothing was given
		///back. Read from the source, because the Account module can't run here.</summary>
		[TestMethod]
		public void CancelledRefund_TheVoidedRefundIsNotDeleted() {
			string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","ControlAccount.cs")));
			int index=source.IndexOf("MakeNegativePaymentsRefund(paymentExisting)",StringComparison.Ordinal);
			index=source.IndexOf("if(formPayment.ShowDialog()!=DialogResult.OK)",index,StringComparison.Ordinal);//after the part for the ledger saved through the API, which stored nothing before
			string body=source.Substring(index,source.IndexOf("ModuleSelected(",index,StringComparison.Ordinal)-index);
			StringAssert.Contains(body,"Adjustments.Delete(");
			Assert.IsFalse(body.Contains("Payments.Delete("),body);
		}

		#region Global Payments V1, terminal
		[TestMethod]
		public void GlobalPaymentsV1Terminal_NoAnswer_LeavesATraceWithTheAmount() {
			SetUpGlobalPaymentsV1();
			(Patient patient,Payment payment)=NewPayment();
			EdgeExpress.RCM.FuncDownloadForTests=x => throw new WebException("lost",WebExceptionStatus.ReceiveFailure);
			try {
				LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditSale,50d,false,"","",0m,null);
						LedgerWindowRig.Call(formPayment,"butSave_Click");
					});
				});
			}
			finally {
				EdgeExpress.RCM.FuncDownloadForTests=null;
			}
			string log=TerminalLog(patient.PatNum);
			StringAssert.Contains(log,"$50.00");
			StringAssert.Contains(log,"Global Payments V1");
			StringAssert.Contains(StoredPayment(payment.PayNum)!["PayNote"].ToString(),"Global Payments V1");
		}
		[TestMethod]
		public void GlobalPaymentsV1WebRefund_IsANegativePayment_AndCancelDoesNotForgetIt() {
			SetUpGlobalPaymentsV1();
			(Patient patient,Payment payment)=NewPayment();
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => "<RESULT><RESPONSECODE>000</RESPONSECODE><RESPONSEDESCRIPTION>APPROVAL</RESPONSEDESCRIPTION>"
				+"<TRANSACTIONID>T1001</TRANSACTIONID><APPROVALCODE>A12345</APPROVALCODE><APPROVEDAMOUNT>50.00</APPROVEDAMOUNT><MASKEDCARDNUMBER>************1111</MASKEDCARDNUMBER>"
				+"<EXPMONTH>12</EXPMONTH><EXPYEAR>30</EXPYEAR><TRANSACTIONTYPE>CREDITRETURN</TRANSACTIONTYPE></RESULT>" };
			try {
				LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionCNP",EdgeExpressTransType.CreditReturn,50d,false,"","T1000",0d);
						Assert.AreEqual("-50.00",LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text,"Money went back to the card.");
						Assert.IsTrue(LedgerWindowRig.Get<bool>(formPayment,"_wasCreditCardSuccessful"),"Closing the window asks about it.");
					});
				});
			}
			finally {
				XWebs.Mock=null;
			}
		}
		#endregion Global Payments V1, terminal

		#region Voids
		[TestMethod]
		public void AVoid_IsNotOnTheDepositOfThePaymentItVoids() {
			Patient patient=BPayDb.CreatePatient("Deposit");
			List<PaySplit> listPaySplits=new List<PaySplit>();
			Payment payment=PaymentT.MakePayment(patient.PatNum,70,payType:_payType,listSplits:listPaySplits);
			Deposit deposit=new Deposit { DateDeposit=DateTime.Today,Amount=70,BankAccountInfo="",Memo="",Batch="" };
			Deposits.Insert(deposit);
			payment.DepositNum=deposit.DepositNum;
			Payments.Update(payment,false);
			Payment paymentVoid=Payments.InsertVoidPayment(payment,listPaySplits,"","note",CreditCardSource.PayConnect);
			Payment paymentReturn=Payments.InsertReturnXWebPayment(payment,"note",-70);
			Assert.AreEqual("0",StoredPayment(paymentVoid.PayNum)!["DepositNum"].ToString());
			Assert.AreEqual("0",StoredPayment(paymentReturn.PayNum)!["DepositNum"].ToString());
			Assert.AreEqual("70",DataCore.GetScalar("SELECT SUM(PayAmt) FROM payment WHERE DepositNum="+POut.Long(deposit.DepositNum)),"The deposit was made with 70.00.");
		}

		[TestMethod]
		public void AVoidOfPart_TakesTheSplitsDownWithIt() {
			Patient patient=BPayDb.CreatePatient("Part");
			Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,100,payType:_payType);
			List<PaySplit> listPaySplits=new List<PaySplit> { PaySplitT.CreateOne(patient.PatNum,60,payment.PayNum,0),PaySplitT.CreateOne(patient.PatNum,40,payment.PayNum,0) };
			Payment paymentVoid=Payments.InsertVoidPayment(payment,listPaySplits,"","note",CreditCardSource.PayConnect,payAmt:-75);
			Assert.AreEqual(-75,paymentVoid.PayAmt,0.001);
			CollectionAssert.AreEqual(new List<double> { -60,-15 },PaySplits.GetForPayment(paymentVoid.PayNum).OrderBy(x => x.SplitNum).Select(x => x.SplitAmt).ToList());
		}

		[TestMethod]
		public void AVoidOfARefund_TakesTheMoneyBack() {
			Patient patient=BPayDb.CreatePatient("Refund");
			List<PaySplit> listPaySplits=new List<PaySplit>();
			Payment payment=PaymentT.MakePayment(patient.PatNum,-30,payType:_payType,listSplits:listPaySplits);
			Payment paymentVoid=Payments.InsertVoidPayment(payment,listPaySplits,"","note",CreditCardSource.PaySimple);
			Assert.AreEqual(30,PaySplits.GetForPayment(paymentVoid.PayNum).Sum(x => x.SplitAmt),0.001);
			Assert.AreEqual(30,paymentVoid.PayAmt,0.001,"The payment is what its splits are.");
		}
		#endregion Voids

		#region CareCredit
		[TestMethod]
		public void CareCreditResultNotRead_ClosingKeepsThePayment() {
			(Patient patient,Payment payment)=NewPayment();
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					Assert.IsTrue((bool)LedgerWindowRig.Call(formPayment,"SavePaymentToDb")!);
					//As the window is after CareCredit's page closed and its result could not be read: the page itself is a vendor's and is never opened here.
					typeof(FormPayment).GetField("_careCreditWebResponseNumOpen",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.SetValue(formPayment,12L);
					formPayment.Close();
				});
			});
			Assert.IsNotNull(StoredPayment(payment.PayNum),"The purchase may have been made.");
			Assert.AreEqual(50,PIn.Double(StoredPayment(payment.PayNum)!["PayAmt"].ToString()),0.001);
		}
		#endregion CareCredit
	}
}
