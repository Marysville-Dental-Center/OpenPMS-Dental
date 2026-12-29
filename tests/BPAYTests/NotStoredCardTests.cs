// A card that the card company approved while the payment could not be stored (SILENT-READS; docs/port-notes/SILENT-READS.md; docs/specs/api-ledger.md, 4.2): staff are told with the company's number,
// the approval is in the Audit Trail, it is stored again and never run again. The database refuses with a trigger; the fake processors of CardChargeWindowTests.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using UnitTestsCore;
using VendorDirectTests;
using Task=System.Threading.Tasks.Task;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string NOT_RECORDED="is not recorded yet";
		private const string TRY_AGAIN="Try to record it again now?";
		private const string SAVE_IT_NOW="Save it now?";

		///<summary>The database refuses one kind of write from Start until Stop.</summary>
		private sealed class DatabaseFault:IDisposable {
			private readonly string _what;
			private readonly string _condition;
			private bool _isOn;

			///<summary>what: for example "UPDATE ON payment".</summary>
			public DatabaseFault(string what,string condition="1=1",bool isStarted=true) {
				_what=what;
				_condition=condition;
				if(isStarted) {
					Start();
				}
			}

			public void Start() {
				DataCore.NonQ("CREATE TRIGGER notstoredcard BEFORE "+_what+" FOR EACH ROW BEGIN IF "+_condition+" THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='refused by the test'; END IF; END");
				_isOn=true;
			}

			public void Stop() {
				if(_isOn) {
					DataCore.NonQ("DROP TRIGGER IF EXISTS notstoredcard");
					_isOn=false;
				}
			}

			public void Dispose() {
				Stop();
			}
		}

		private int CountRun() {
			return _fakeHttpHandler.Requests.Count(x => x.Method==HttpMethod.Post && !x.RequestUri.AbsolutePath.Contains("signature"));
		}

		private void SetApproved(string number,string type="Sale") {
			_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(number,type:type))));
		}

		private static List<string> GetTerminalLines(long patNum) {
			return TerminalLog(patNum).Split('|',StringSplitOptions.RemoveEmptyEntries).ToList();
		}

		#region A sale
		[TestMethod]
		public void AnApprovedCharge_ThatCannotBeStored_IsSaidWithItsNumber_AndStoredAtTheNextTry_ForEveryProcessor() {
			Dictionary<string,string> dictionaryNumbers=new Dictionary<string,string> { ["PayConnect"]="R-3001",["X-Charge"]="15042617",["Global Payments V1"]="T93",["Global Payments V2"]="TRN_3",
				["PaySimple"]="29124047" };
			foreach(string processor in dictionaryNumbers.Keys) {
				(Patient patient,Payment payment)=NewPayment();
				Dictionary<string,Action<FormPayment>> dictionaryProcessors=SetUpEveryProcessor(patient);
				dictionaryProcessors["Global Payments V2"]=x => LedgerWindowRig.Call(x,"ApplyGlobalPaymentsV2Result",
					new GlobalPaymentsV2Result { TransType=GpV2TransType.Sale,Outcome=GpV2Outcome.Approved,Amount=50m,TransactionId="TRN_3" },"",false,new GlobalPaymentsV2Config());
				string json=processor!="PaySimple" ? PayConnectJson("R-3001") : "{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"OK\",\"HttpStatusCode\":200,\"PagingDetails\":null},\"Response\":{"
					+"\"Id\":29124047,\"CustomerId\":1,\"AccountId\":7300000001,\"ReferenceId\":0,\"Status\":\"Authorized\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\","
					+"\"ProviderAuthCode\":\"Approved\",\"Amount\":50.00,\"OrderId\":null,\"PaymentDate\":\"2026-10-01T06:00:00Z\"}}";
				_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,json)));
				using DatabaseFault databaseFault=new DatabaseFault("UPDATE ON payment");
				List<string> listMessages=WithRcm(() => RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T93'"),() => LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						dictionaryProcessors[processor](formPayment);
						LedgerWindowRig.Call(formPayment,"butSave_Click");
					});
				},text => {
					if(!text.Contains(TRY_AGAIN)) {
						return null;
					}
					databaseFault.Stop();
					return DialogResult.Yes;
				},PressSaveOnAny));
				string messages=processor+"\n"+string.Join("\n",listMessages);
				Assert.IsTrue(listMessages.Any(x => x.Contains("The card was charged") && x.Contains(NOT_RECORDED) && x.Contains(dictionaryNumbers[processor])),messages);
				Assert.IsFalse(listMessages.Any(x => x.Contains("refused by the test")),"Not the database's own words. "+messages);
				System.Data.DataRow row=StoredPayment(payment.PayNum)!;
				CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum),messages);
				Assert.AreEqual("1",row["IsCcCompleted"].ToString(),messages);
				StringAssert.Contains(row["PayNote"].ToString(),dictionaryNumbers[processor],messages);
				Assert.AreEqual(1,row["PayNote"].ToString()!.Split(dictionaryNumbers[processor]).Length-1,"Once in the note. "+messages);
				CollectionAssert.AreEqual(new List<double> { 50 },Splits(payment.PayNum),messages);
				List<string> listLines=GetTerminalLines(patient.PatNum);
				Assert.AreEqual(1,listLines.Count(x => x.Contains(dictionaryNumbers[processor]) && x.Contains("is being saved.")),messages+"\n"+string.Join("\n",listLines));
				Assert.AreEqual(1,listLines.Count(x => x.Contains(dictionaryNumbers[processor]) && x.Contains("Recorded: ")),messages+"\n"+string.Join("\n",listLines));
				Assert.AreEqual(0,CardApproval.GetOpen(patient.PatNum).Count,messages);
			}
		}

		[TestMethod]
		public void AnApprovedCharge_ThatStaysUnstored_IsNotChargedAgain_ByTheNextClick() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			SetApproved("R-3002");
			using DatabaseFault databaseFault=new DatabaseFault("UPDATE ON payment");
			bool isStoring=false;
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();//charged, and "try again" is answered with No
					Assert.AreEqual(1,CountRun());
					databaseFault.Stop();
					isStoring=true;
					formPayment.MakePayConnectTransaction();
				});
			},text => isStoring && text.Contains("Save this one?") ? DialogResult.Yes : (DialogResult?)null,PressSaveOn<FormPayConnect2>);
			string messages=string.Join("\n",listMessages);
			Assert.AreEqual(1,CountRun(),"The card was charged once. "+messages);
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum),messages);
			StringAssert.Contains(StoredPayment(payment.PayNum)!["PayNote"].ToString(),"R-3002",messages);
		}

		[TestMethod]
		public void AnApprovedCharge_OfAWindowThatIsGone_IsOfferedByTheNextWindow_BeforeAnyCardIsRun() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			SetApproved("R-3003");
			using(new DatabaseFault("UPDATE ON payment")) {
				LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
				},text => text.Contains("Close this window without saving it?") ? DialogResult.Yes : (DialogResult?)null,PressSaveOn<FormPayConnect2>);
			}
			Assert.AreEqual(1,CardApproval.GetOpen(patient.PatNum).Count,TerminalLog(patient.PatNum));
			Payment paymentNext=PaymentT.MakePaymentNoSplits(patient.PatNum,70,payType:_payType);
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,paymentNext);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();
					Assert.AreEqual("50.00",LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text);
				});
			},text => text.Contains(SAVE_IT_NOW) ? DialogResult.Yes : (DialogResult?)null,PressSaveOn<FormPayConnect2>);
			string messages=string.Join("\n",listMessages);
			Assert.IsTrue(listMessages.Any(x => x.Contains(SAVE_IT_NOW) && x.Contains("R-3003")),messages);
			Assert.AreEqual(1,CountRun(),messages);
			System.Data.DataRow row=StoredPayment(paymentNext.PayNum)!;
			Assert.AreEqual(50,PIn.Double(row["PayAmt"].ToString()),0.001,messages);
			StringAssert.Contains(row["PayNote"].ToString(),"R-3003",messages);
			Assert.AreEqual("1",row["IsCcCompleted"].ToString(),messages);
			Assert.AreEqual(0,CardApproval.GetOpen(patient.PatNum).Count,TerminalLog(patient.PatNum));
		}

		[TestMethod]
		public void AnApprovedCharge_TakenCareOf_IsAskedAboutOnce_AndTheCardIsRun() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			new CardApproval(CreditCardSource.PayConnect,CardApproval.KindSale,30m,"R-3004",patient.PatNum,payment.PayNum).Write();
			SetApproved("R-3005");
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
			},text => text.Contains(SAVE_IT_NOW) ? DialogResult.No : (DialogResult?)null,PressSaveOn<FormPayConnect2>);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains(SAVE_IT_NOW)),string.Join("\n",listMessages));
			Assert.AreEqual(1,CountRun());
			Assert.AreEqual(0,CardApproval.GetOpen(patient.PatNum).Count,TerminalLog(patient.PatNum));
		}

		[TestMethod]
		public void WhenTheDatabaseCannotSayWhetherAnApprovalIsOpen_NoCardIsRun() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			SetApproved("R-3006");
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					DataCore.NonQ("RENAME TABLE securitylog TO securitylog_away");
					try {
						formPayment.MakePayConnectTransaction();
					}
					finally {
						DataCore.NonQ("RENAME TABLE securitylog_away TO securitylog");
					}
				});
			},funcDialog:PressSaveOn<FormPayConnect2>);
			Assert.AreEqual(0,CountRun());
			Assert.IsTrue(listMessages.Any(x => x.Contains("The card was not run")),string.Join("\n",listMessages));
		}

		[TestMethod]
		public void WhenTheAuditTrailCannotBeWritten_ThePaymentIsStoredAllTheSame() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			SetApproved("R-3007");
			using DatabaseFault databaseFault=new DatabaseFault("INSERT ON securitylog","NEW.PermType="+POut.Int((int)EnumPermType.CreditCardTerminal));
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
			},funcDialog:PressSaveOn<FormPayConnect2>);
			StringAssert.Contains(StoredPayment(payment.PayNum)!["PayNote"].ToString(),"R-3007");
			Assert.IsFalse(listMessages.Any(x => x.Contains(NOT_RECORDED)),string.Join("\n",listMessages));
		}

		[TestMethod]
		public void AnApprovedCharge_WhoseCardCannotBeSaved_IsStored_WithPaySimple() {
			SetUpPaySimple();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
			_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,"{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"OK\",\"HttpStatusCode\":200,"
				+"\"PagingDetails\":null},\"Response\":{\"Id\":29124048,\"CustomerId\":1,\"AccountId\":7300000001,\"ReferenceId\":0,\"Status\":\"Authorized\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\","
				+"\"ProviderAuthCode\":\"Approved\",\"Amount\":50.00,\"OrderId\":null,\"PaymentDate\":\"2026-10-01T06:00:00Z\"}}")));
			DataCore.NonQ("UPDATE creditcard SET Zip='11111' WHERE PatNum="+POut.Long(patient.PatNum));
			using DatabaseFault databaseFault=new DatabaseFault("UPDATE ON creditcard");
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePaySimpleTransaction());
			},funcDialog:form => {
				if(!(form is FormPaySimple)) {
					return false;
				}
				LedgerWindowRig.Get<Control>(form,"textZipCode").Text="22222";//so that the card is saved
				return PressSaveOn<FormPaySimple>(form);
			});
			StringAssert.Contains(StoredPayment(payment.PayNum)!["PayNote"].ToString(),"29124048");
			Assert.AreEqual("1",StoredPayment(payment.PayNum)!["IsCcCompleted"].ToString());
		}

		[TestMethod]
		public void AnotherCharge_OnAPaymentThatHasOne_ThatCannotBeStored_IsStoredOnceAtTheNextTry() {
			WithMerchantButtons(() => {
				SetUpPayConnect();
				(Patient patient,Payment payment)=NewApprovedPayment();
				CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
				SetApproved("R-3008");
				using DatabaseFault databaseFault=new DatabaseFault("INSERT ON paysplit");
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false) { IsNew=false };
					LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
				},text => {
					if(text.Contains(TRY_AGAIN)) {
						databaseFault.Stop();
						return DialogResult.Yes;
					}
					return YesChargeAgain(text);
				},PressSaveOnAny);
				string messages=string.Join("\n",listMessages);
				Assert.IsTrue(listMessages.Any(x => x.Contains(NOT_RECORDED) && x.Contains("R-3008")),messages);
				Assert.AreEqual(1,CountRun(),messages);
				CollectionAssert.AreEqual(new List<double> { 50,50 },Amounts(patient.PatNum),messages);
				CollectionAssert.AreEqual(new List<double> { 50 },Splits(LastPayNum(patient.PatNum)),messages);
				AssertFirstAsItWas(payment,messages);
			});
		}
		#endregion A sale

		///<summary>A Friday's charge is still asked about on Monday, and after a long holiday.</summary>
		[TestMethod]
		public void AnApprovedCharge_WithoutAPayment_IsOfferedFor30Days() {
			(Patient patient,Payment payment)=NewPayment();
			new CardApproval(CreditCardSource.PayConnect,CardApproval.KindSale,50m,"R-3021",patient.PatNum,payment.PayNum).Write();
			foreach((int days,int count) in new[] { (3,1),(29,1),(31,0) }) {
				DataCore.NonQ("UPDATE securitylog SET LogDateTime=NOW()-INTERVAL "+days+" DAY WHERE PatNum="+patient.PatNum+" AND PermType="+(int)EnumPermType.CreditCardTerminal);
				Assert.AreEqual(count,CardApproval.GetOpen(patient.PatNum).Count,days+" days");
			}
		}

		///<summary>Staff had their reason to delete it: its line says that it was recorded.</summary>
		[TestMethod]
		public void AnApprovedCharge_ThatWasStored_AndDeletedLater_IsNotOffered() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			SetApproved("R-3022");
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();
					LedgerWindowRig.Call(formPayment,"butSave_Click");
				});
			},funcDialog:PressSaveOn<FormPayConnect2>);
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
			DataCore.NonQ("DELETE FROM payment WHERE PatNum="+patient.PatNum);
			Assert.AreEqual(1,GetTerminalLines(patient.PatNum).Count(x => x.Contains("R-3022") && x.Contains("Recorded: ")),TerminalLog(patient.PatNum));
			Assert.AreEqual(0,CardApproval.GetOpen(patient.PatNum).Count);
		}

		#region Refunds and voids
		///<summary>PayConnect's answer to the void has the sale's own number, and so does an earlier refund of a part: the retry stores the void, and doesn't take the refund for it.</summary>
		[TestMethod]
		public void AVoid_WithTheNumberOfItsSale_IsStoredBesideAnEarlierRefundOfAPart() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
			Payment paymentRefund=PaymentT.MakePaymentNoSplits(patient.PatNum,-20,payType:_payType);
			DataCore.NonQ("UPDATE payment SET PayNote='Ref Number: "+REF_NUM+"' WHERE PayNum IN ("+payment.PayNum+","+paymentRefund.PayNum+")");
			payment=Payments.GetPayment(payment.PayNum);
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM,"Voided"))));
			using DatabaseFault databaseFault=new DatabaseFault("INSERT ON payment");
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment,false) { IsNew=false };
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
			},text => {
				if(!text.Contains(TRY_AGAIN)) {
					return null;
				}
				databaseFault.Stop();
				return DialogResult.Yes;
			},form => {
				if(!(form is FormPayConnect2)) {
					return false;
				}
				LedgerWindowRig.Get<RadioButton>(form,"radioVoid").Checked=true;
				LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=REF_NUM;
				return PressSaveOn<FormPayConnect2>(form);
			});
			string messages=string.Join("\n",listMessages);
			CollectionAssert.AreEqual(new List<double> { 50,-20,-50 },Amounts(patient.PatNum),messages);
			Assert.AreEqual(0,Splits(paymentRefund.PayNum).Count,"The refund stays as it was. "+messages);
			CollectionAssert.AreEqual(new List<double> { -50 },Splits(LastPayNum(patient.PatNum)),messages);
			Assert.AreEqual(0,CardApproval.GetOpen(patient.PatNum).Count,TerminalLog(patient.PatNum));
		}

		[TestMethod]
		public void AVoid_ThatCannotBeStored_IsSaid_AndStoredOnce_NotVoidedAgain() {
			foreach(string what in new[] { "INSERT ON payment","INSERT ON paysplit" }) {
				_fakeHttpHandler=new FakeHttpHandler();
				PayConnect2.HttpHandlerForTests=_fakeHttpHandler;
				SetUpPayConnect();
				(Patient patient,Payment payment)=NewPayment();
				PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
				CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
				_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM,"Voided"))));
				using DatabaseFault databaseFault=new DatabaseFault(what);
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment,false) { IsNew=false };
					LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
				},text => {
					if(!text.Contains(TRY_AGAIN)) {
						return null;
					}
					databaseFault.Stop();
					return DialogResult.Yes;
				},form => {
					if(!(form is FormPayConnect2)) {
						return false;
					}
					LedgerWindowRig.Get<RadioButton>(form,"radioVoid").Checked=true;
					LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=REF_NUM;
					return PressSaveOn<FormPayConnect2>(form);
				});
				string messages=what+"\n"+string.Join("\n",listMessages);
				Assert.IsTrue(listMessages.Any(x => x.Contains("void") && x.Contains(NOT_RECORDED) && x.Contains(REF_NUM)),messages);
				Assert.AreEqual(1,_fakeHttpHandler.Requests.Count(x => x.RequestUri.AbsolutePath.EndsWith("/voids")),messages);
				CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum),messages);
				CollectionAssert.AreEqual(new List<double> { -50 },Splits(LastPayNum(patient.PatNum)),messages);
			}
		}

		[TestMethod]
		public void AVoidMadeByTheClosingWindow_ThatCannotBeStored_IsOfferedByTheNextWindow() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM,request.Method==HttpMethod.Put ? "Voided" : "Processed"))));
			using(DatabaseFault databaseFault=new DatabaseFault("INSERT ON payment",isStarted:false)) {
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						formPayment.MakePayConnectTransaction();
						databaseFault.Start();
						formPayment.Close();
					});
				},text => text.Contains("This will void the transaction") ? DialogResult.Yes : (DialogResult?)null,PressSaveOn<FormPayConnect2>);
				Assert.IsTrue(listMessages.Any(x => x.Contains(NOT_RECORDED)),string.Join("\n",listMessages));
			}
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
			Payment paymentNext=PaymentT.MakePaymentNoSplits(patient.PatNum,70,payType:_payType);
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,paymentNext);
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
			},text => text.Contains(SAVE_IT_NOW) ? DialogResult.Yes : (DialogResult?)null,PressSaveOn<FormPayConnect2>);
			CollectionAssert.AreEqual(new List<double> { 50,70,-50 },Amounts(patient.PatNum),TerminalLog(patient.PatNum));
			Assert.AreEqual(1,CountRun());
		}

		[TestMethod]
		public void ARefund_ThatStaysUnstored_IsNotGivenAgain() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			SetApproved("R-3010","Refund");
			using DatabaseFault databaseFault=new DatabaseFault("UPDATE ON payment");
			bool isStoring=false;
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();
					databaseFault.Stop();
					isStoring=true;
					formPayment.MakePayConnectTransaction();
				});
			},text => isStoring && text.Contains("Save this one?") ? DialogResult.Yes : (DialogResult?)null,form => {
				if(!(form is FormPayConnect2)) {
					return false;
				}
				LedgerWindowRig.Get<RadioButton>(form,"radioRefund").Checked=true;
				LedgerWindowRig.Get<Control>(form,"textRefNumber").Text="R-1";
				return PressSaveOn<FormPayConnect2>(form);
			});
			string messages=string.Join("\n",listMessages);
			Assert.AreEqual(1,_fakeHttpHandler.Requests.Count(x => x.RequestUri.AbsolutePath.Contains("refund")),messages);
			CollectionAssert.AreEqual(new List<double> { -50 },Amounts(patient.PatNum),messages);
		}

		private static string XWebXml(string number) {
			return "<GatewayResponse><ResponseCode>000</ResponseCode><ResponseDescription>Approval</ResponseDescription><TransactionID>"+number+"</TransactionID><Amount>50.00</Amount></GatewayResponse>";
		}

		private void SetUpXWeb() {
			Enable(ProgramName.Xcharge);
			SetProp(ProgramName.Xcharge,"PaymentType",_payType.ToString());
			SetProp(ProgramName.Xcharge,"XWebID","800000001844");
			SetProp(ProgramName.Xcharge,"AuthKey","fakeAuthKeyForTests0000000000000");
			SetProp(ProgramName.Xcharge,"TerminalID","80000001");
			SetProp(ProgramName.Xcharge,"IsOnlinePaymentsEnabled","1");
			Cache.Refresh(InvalidType.Programs);
		}

		[TestMethod]
		public void AnXWebVoid_ThatCannotBeStored_SaysSo_AndStoresIt() {
			SetUpXWeb();
			(Patient patient,Payment payment)=NewPayment();
			XWebResponse xWebResponse=new XWebResponse { PatNum=patient.PatNum,PaymentNum=payment.PayNum,TransactionID="T1",TransactionType="CreditSaleTransaction",Amount=50,
				TransactionStatus=XWebTransactionStatus.DtgPaymentApproved,XWebResponseCode=XWebResponseCodes.Approval,DateTUpdate=DateTime.Now };
			XWebResponses.Insert(xWebResponse);
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => XWebXml("T3011") };
			try {
				using DatabaseFault databaseFault=new DatabaseFault("INSERT ON payment");
				CardNotStoredException cardNotStoredException=Assert.ThrowsExactly<CardNotStoredException>(() => XWebs.VoidPayment(patient.PatNum,"Void",xWebResponse.XWebResponseNum));
				StringAssert.Contains(cardNotStoredException.Message,"T3011");
				Assert.ThrowsExactly<MySqlConnector.MySqlException>(() => cardNotStoredException.ActionStore(),"Still refused.");
				Assert.AreEqual("T3011",CardApproval.GetOpen(patient.PatNum).Single().Number);
				databaseFault.Stop();
				cardNotStoredException.ActionStore();
				cardNotStoredException.ActionStore();//nothing twice
				CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum));
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM xwebresponse WHERE TransactionID='T3011'"));
				Assert.AreEqual(0,CardApproval.GetOpen(patient.PatNum).Count);
			}
			finally {
				XWebs.Mock=null;
			}
		}

		[TestMethod]
		public void AnXWebRefund_WhoseRowCannotBeStored_StillGetsItsPayment() {
			SetUpXWeb();
			(Patient patient,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
			CreditCard creditCard=CreateCard(patient,CreditCardSource.XWeb,xChargeToken:"alias-1");
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => XWebXml("T3012") };
			try {
				XWebResponse xWebResponse;
				using(new DatabaseFault("INSERT ON xwebresponse")) {
					xWebResponse=Assert.ThrowsExactly<CardNotStoredException>(() => XWebs.ReturnPayment(patient.PatNum,"Refund",50,creditCard.CreditCardNum,false,payment.PayNum)).XWebResponseCur;
				}
				bool isStored=false;
				LedgerWindowRig.Run(() => {
					using Form form=new Form();
					isStored=PortalPaymentL.StoreReturnXWeb(form,Payments.GetPayment(payment.PayNum),xWebResponse);
				});
				Assert.IsTrue(isStored);
				CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum));
				Assert.AreEqual(LastPayNum(patient.PatNum).ToString(),DataCore.GetScalar("SELECT PaymentNum FROM xwebresponse WHERE TransactionID='T3012'"));
				Assert.AreEqual(0,CardApproval.GetOpen(patient.PatNum).Count,TerminalLog(patient.PatNum));
			}
			finally {
				XWebs.Mock=null;
			}
		}

		[TestMethod]
		public void AWebRefund_WhoseAnswerIsLost_IsInDoubt_NotAnError() {
			SetUpGlobalPaymentsV1();
			(Patient patient,Payment payment)=NewPayment();
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => throw new WebException("lost",WebExceptionStatus.ReceiveFailure) };
			try {
				Assert.IsTrue(EdgeExpress.CNP.IsAnswerLost(Assert.Throws<Exception>(() => EdgeExpress.CNP.ReturnTransaction(patient.PatNum,0,"T1000",50,false))));
				XWebs.Mock.ResponseForRequest=(input,url) => throw new WebException("no connection",WebExceptionStatus.ConnectFailure);
				Assert.IsFalse(EdgeExpress.CNP.IsAnswerLost(Assert.Throws<Exception>(() => EdgeExpress.CNP.ReturnTransaction(patient.PatNum,0,"T1000",50,false))),"It was not sent.");
			}
			finally {
				XWebs.Mock=null;
			}
		}

		[TestMethod]
		public void AWebRefund_WhoseRowCannotBeStored_IsStillTheRefund() {
			SetUpGlobalPaymentsV1();
			(Patient patient,Payment payment)=NewPayment();
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => "<RESULT><RESPONSECODE>000</RESPONSECODE><RESPONSEDESCRIPTION>APPROVAL</RESPONSEDESCRIPTION>"
				+"<TRANSACTIONID>T3013</TRANSACTIONID><APPROVEDAMOUNT>50.00</APPROVEDAMOUNT><TRANSACTIONTYPE>CREDITRETURN</TRANSACTIONTYPE></RESULT>" };
			try {
				using DatabaseFault databaseFault=new DatabaseFault("INSERT ON xwebresponse");
				Assert.AreEqual("T3013",EdgeExpress.CNP.ReturnTransaction(patient.PatNum,0,"T1000",50,false).TransactionID);
			}
			finally {
				XWebs.Mock=null;
			}
		}
		#endregion Refunds and voids

		#region X-Charge's result file
		[TestMethod]
		public void XCharge_ADebitReturn_IsNegative() {
			SetUpXCharge("RESULT=SUCCESS","TYPE=DebitReturn","XCTRANSACTIONID=3014","APPROVEDAMOUNT=50.00");
			(Patient patient,Payment payment)=NewPayment();
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakeXChargeTransaction());
			},funcDialog:form => {
				if(!(form is FormXchargeTrans)) {
					return false;
				}
				LedgerWindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listTransType").SelectedIndex=3;
				return PressSaveOn<FormXchargeTrans>(form);
			});
			CollectionAssert.AreEqual(new List<double> { -50 },Amounts(patient.PatNum));
		}

		[TestMethod]
		public void XCharge_AnExpirationThatCannotBeRead_DoesNotLoseTheCharge() {
			SetUpXCharge("RESULT=SUCCESS","TYPE=Purchase","XCTRANSACTIONID=3015","EXPIRATION=X","APPROVEDAMOUNT=50.00");
			(Patient patient,Payment payment)=NewPayment();
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakeXChargeTransaction());
			},funcDialog:PressSaveOnAny);
			StringAssert.Contains(StoredPayment(payment.PayNum)!["PayNote"].ToString(),"3015");
			Assert.AreEqual("1",StoredPayment(payment.PayNum)!["IsCcCompleted"].ToString());
		}
		#endregion X-Charge's result file
	}
}
