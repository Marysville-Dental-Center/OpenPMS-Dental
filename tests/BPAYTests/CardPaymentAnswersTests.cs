// The owner's answers of 2026-12-23 on card payments (ANS-LEDGER; docs/port-notes/ANS-LEDGER.md): a void has the day of the void, an approved charge is on the account at once, a declined card
// leaves no payment, and changes of saved cards, repeating charges and installment plans are in the Audit Trail. The fake processors of CardChargeWindowTests.cs; none is ever contacted.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using UnitTestsCore;
using VendorDirectTests;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private static DialogResult? YesWhenDeclined(string text) {
			return text.Contains("card was declined") && text.Contains("&Yes") ? DialogResult.Yes : (DialogResult?)null;
		}

		private static string Logs(EnumPermType permType,long patNum) {
			DataTable table=DataCore.GetTable("SELECT LogText FROM securitylog WHERE PermType="+POut.Int((int)permType)+" AND PatNum="+POut.Long(patNum)+" ORDER BY SecurityLogNum");
			return string.Join("|",table.Rows.Cast<DataRow>().Select(x => x["LogText"].ToString()));
		}

		private static DateTime DateOf(DataRow row,string column) {
			return PIn.Date(row[column].ToString());
		}

		private static List<double> Splits(long payNum) {
			return PaySplits.GetForPayment(payNum).OrderBy(x => x.SplitNum).Select(x => x.SplitAmt).ToList();
		}

		///<summary>The payment as it is stored while its window is still open: the program ending now would leave exactly this.</summary>
		private static void AssertRecorded(long payNum,double amount,CreditCardSource creditCardSource,string reference) {
			DataRow row=StoredPayment(payNum)!;
			Assert.AreEqual(amount,PIn.Double(row["PayAmt"].ToString()),0.001,"The amount is on the account.");
			Assert.AreEqual(amount,Splits(payNum).Sum(),0.001,"And so are its splits.");
			Assert.AreEqual("1",row["IsCcCompleted"].ToString());
			Assert.AreEqual(((int)creditCardSource).ToString(),row["PaymentSource"].ToString());
			Assert.AreNotEqual("0",row["PayType"].ToString(),"Without a type it would be an income transfer.");
			StringAssert.Contains(row["PayNote"].ToString()+row["ExternalId"].ToString(),reference);
		}

		private static string RcmJson(string fields) {
			return "{\"Description\":\"OK\",\"IsSuccessful\":true,\"RcmResponse\":\"{\\\"RESPONSE\\\":{"+fields.Replace("'","\\\"")+"}}\",\"XmlRcmResponse\":null}";
		}

		private void WithTerminal(string json,Action action) {
			SetUpGlobalPaymentsV1();
			EdgeExpress.RCM.FuncDownloadForTests=x => json;
			try {
				action();
			}
			finally {
				EdgeExpress.RCM.FuncDownloadForTests=null;
			}
		}

		#region The day of the void
		[TestMethod]
		public void AVoid_HasTheDayOfTheVoid_AndSoHaveItsSplits() {
			Patient patient=BPayDb.CreatePatient("VoidDay");
			DateTime datePaid=DateTime.Today.AddDays(-40);
			List<PaySplit> listPaySplits=new List<PaySplit>();
			Payment payment=PaymentT.MakePayment(patient.PatNum,70,datePaid,payType:_payType,listSplits:listPaySplits);
			foreach(CreditCardSource creditCardSource in new[] { CreditCardSource.PayConnect,CreditCardSource.PaySimple,CreditCardSource.XServer,CreditCardSource.EdgeExpressRCM,
				CreditCardSource.MeetInTheCloudTerminal })
			{
				Payment paymentVoid=Payments.InsertVoidPayment(payment,listPaySplits,"","note",creditCardSource);
				Assert.AreEqual(DateTime.Today,DateOf(StoredPayment(paymentVoid.PayNum)!,"PayDate"),creditCardSource.ToString());
				Assert.IsTrue(PaySplits.GetForPayment(paymentVoid.PayNum).All(x => x.DatePay.Date==DateTime.Today),creditCardSource.ToString());
			}
			Assert.AreEqual(datePaid,DateOf(StoredPayment(payment.PayNum)!,"PayDate"),"The payment keeps its day: a month that is closed doesn't change.");
		}

		///<summary>What follows from the day: 100.00 of work 45 days ago, paid 40 days ago, voided today. Aging of 10 days ago still has it paid (before, a void changed what past days showed).
		///Today it is owed, as old as the work is: aging doesn't look at a payment's day. And the void is among today's payments for a deposit.</summary>
		[TestMethod]
		public void AVoid_LeavesPastAgingAsItWas_AndIsInTodaysDeposit() {
			Patient patient=BPayDb.CreatePatient("VoidAging");
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			DataCore.NonQ("UPDATE procedurelog SET ProcDate="+POut.Date(DateTime.Today.AddDays(-45))+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			List<PaySplit> listPaySplits=new List<PaySplit>();
			Payment payment=PaymentT.MakePayment(patient.PatNum,100,DateTime.Today.AddDays(-40),procNum:procedure.ProcNum,payType:_payType,listSplits:listPaySplits);
			Payment paymentVoid=Payments.InsertVoidPayment(payment,listPaySplits,"","note",CreditCardSource.PayConnect);
			DataRow rowPast=Ledgers.GetAgingGuarTransTable(DateTime.Today.AddDays(-10),new List<long> { patient.PatNum },isHistoric:true)[patient.PatNum];
			Assert.AreEqual(0,PIn.Double(rowPast["BalTotal"].ToString()),0.001,"Paid, on that day.");
			Ledgers.ComputeAging(patient.PatNum,DateTime.Today);
			DataRow row=DataCore.GetTable("SELECT Bal_0_30,Bal_31_60,BalTotal FROM patient WHERE PatNum="+POut.Long(patient.PatNum)).Rows[0];
			Assert.AreEqual("0 100 100",row["Bal_0_30"]+" "+row["Bal_31_60"]+" "+row["BalTotal"]);
			Assert.IsTrue(Payments.GetForDeposit(DateTime.Today,new List<long>(),new List<long> { _payType }).Any(x => x.PayNum==paymentVoid.PayNum));
		}

		///<summary>Runs something on a stored payment of 50.00 with one split; its void has to be -50.00, in the payment and in its split.</summary>
		private void AssertStoredVoid(CreditCardSource creditCardSource,Action<FormPayment> action,Func<Form,bool>? funcDialog=null) {
			(Patient patient,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
			payment.IsCcCompleted=true;
			payment.PaymentSource=creditCardSource;
			payment.ExternalId="TRN_9";
			Payments.Update(payment,true);
			CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment,false) { IsNew=false };
				LedgerWindowRig.WithOpen(formPayment,() => action(formPayment));
			},text => text.Contains("You are about to void a payment") ? DialogResult.OK : (DialogResult?)null,funcDialog);
			CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum),string.Join("\n",listMessages));
			long payNumVoid=PIn.Long(DataCore.GetScalar("SELECT MAX(PayNum) FROM payment WHERE PatNum="+POut.Long(patient.PatNum)));
			CollectionAssert.AreEqual(new List<double> { -50 },Splits(payNumVoid));
		}

		///<summary>The window keeps in its payment what the splits leave over, 0 for a stored one; the void has the payment's whole amount. (Before, the void was a payment of 0.)</summary>
		[TestMethod]
		public void AVoidOfAStoredPayment_HasItsWholeAmount() {
			WithTerminal(RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T77'"),() => AssertStoredVoid(CreditCardSource.EdgeExpressRCM,
				x => LedgerWindowRig.Call(x,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditVoid,50d,false,"","T77",0m,null)));
			AssertStoredVoid(CreditCardSource.XServer,x => LedgerWindowRig.Call(x,"HandleVoidPayment","voided",50d,"",CreditCardSource.XServer,false));
			AssertStoredVoid(CreditCardSource.MeetInTheCloudTerminal,x => LedgerWindowRig.Call(x,"ApplyGlobalPaymentsV2Result",
				new GlobalPaymentsV2Result { TransType=GpV2TransType.Void,Outcome=GpV2Outcome.Approved,Amount=50m,TransactionId="TRN_9" },"",false,new GlobalPaymentsV2Config()));
			SetUpPaySimple();
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,
				"{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"OK\",\"HttpStatusCode\":200,\"PagingDetails\":null},\"Response\":{\"Id\":29124045,\"CustomerId\":1,\"AccountId\":7300000001,"
				+"\"ReferenceId\":0,\"Status\":\"Voided\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\",\"ProviderAuthCode\":\"Approved\",\"Amount\":50.00,\"OrderId\":null,"
				+"\"PaymentDate\":\"2026-10-01T06:00:00Z\"}}")));
			AssertStoredVoid(CreditCardSource.PaySimple,x => x.MakePaySimpleTransaction(),form => {
				if(!(form is FormPaySimple)) {
					return false;
				}
				LedgerWindowRig.Call(form,"radioVoid_Click");
				LedgerWindowRig.Get<Control>(form,"textRefNumber").Text="29124045";
				return PressSaveOn<FormPaySimple>(form);
			});
		}

		///<summary>A void typed as a payment of its own, with the reference of an older one: its day is today whatever day was typed.</summary>
		[TestMethod]
		public void AVoidAsAPaymentOfItsOwn_HasTheDayOfTheVoid() {
			(Patient patient,Payment payment)=NewPayment(0);
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<List<PaySplit>>(formPayment,"_listPaySplits").Clear();
					LedgerWindowRig.Get<Control>(formPayment,"textDate").Text=DateTime.Today.AddDays(-12).ToShortDateString();
					LedgerWindowRig.Call(formPayment,"HandleVoidPayment","voided",50d,"",CreditCardSource.XServer,false);
				});
			});
			DataRow row=StoredPayment(payment.PayNum)!;
			Assert.AreEqual(-50,PIn.Double(row["PayAmt"].ToString()),0.001);
			Assert.AreEqual(DateTime.Today,DateOf(row,"PayDate"));
			Assert.IsTrue(PaySplits.GetForPayment(payment.PayNum).All(x => x.DatePay.Date==DateTime.Today));
		}

		///<summary>Charged and voided in the same window: the payment, and its void. (Before, only the payment: the account showed money that had gone back.)</summary>
		[TestMethod]
		public void ChargedThenVoidedInTheSameWindow_BothAreOnTheAccount() {
			(Patient patient,Payment payment)=NewPayment();
			WithTerminal(RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T77'"),() => LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					foreach((EdgeExpressTransType transType,string number) in new[] { (EdgeExpressTransType.CreditSale,""),(EdgeExpressTransType.CreditVoid,"T77") }) {
						RunAtTerminal(formPayment,transType,number);
					}
				});
			}));
			CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum));
		}

		///<summary>$50.00 at the terminal of Global Payments V1, run as its card button runs it.</summary>
		private static void RunAtTerminal(FormPayment formPayment,EdgeExpressTransType transType,string numberToVoid="") {
			LedgerWindowRig.Call(formPayment,"RunCardTransaction",0d,new Func<string?>(() =>
				(string?)LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",transType,50d,false,"",numberToVoid,0m,null)));
		}

		[TestMethod]
		public void GlobalPaymentsV1Terminal_VoidRefused_RecordsNothing() {
			(Patient patient,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
			WithTerminal(RcmJson("'RESPONSE':'3','RESULTMSG':'Not found'"),() => LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment,false) { IsNew=false };
				LedgerWindowRig.WithOpen(formPayment,() => LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditVoid,50d,false,"","T77",0m,null));
			}));
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum),"The card is still charged.");
			StringAssert.Contains(TerminalLog(patient.PatNum),"T77");
		}

		///<summary>The terminal's settings are missing, so nothing was sent: no charge that may have gone through, and no question before the next one.</summary>
		[TestMethod]
		public void GlobalPaymentsV1Terminal_NotSetUp_SaysThatNothingWasCharged() {
			(Patient patient,Payment payment)=NewPayment();
			Enable(ProgramName.EdgeExpress);
			SetProp(ProgramName.EdgeExpress,ProgramProperties.PropertyDescs.EdgeExpress.XWebID,"");
			Cache.Refresh(InvalidType.Programs);
			bool isAsked=false;
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditSale,50d,false,"","",0m,null);
					isAsked=typeof(FormPayment).GetField("_cardChargeDoubt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(formPayment)!=null;
				});
			});
			Assert.IsFalse(isAsked);
			Assert.AreEqual("",TerminalLog(patient.PatNum));
			Assert.IsTrue(listMessages.Any(x => x.Contains("No charge was made")),string.Join("\n",listMessages));
		}

		///<summary>A payment in a month that is locked: it can't be edited, but its card payment can be voided, today. Nothing else can be run from it.</summary>
		[TestMethod]
		public void AVoidOfAPaymentInLockedTime_IsPossible_AndIsToday() {
			SetUpPayConnect();
			string lockDateOld=PrefC.GetString(PrefName.SecurityLockDate);
			string disableOld=PrefC.GetString(PrefName.PaymentsCompletedDisableMerchantButtons);
			(Patient patient,Payment payment)=NewPayment();
			DateTime datePaid=DateTime.Today.AddDays(-60);
			payment.PayDate=datePaid;
			payment.IsCcCompleted=true;
			payment.PaymentSource=CreditCardSource.PayConnect;
			payment.PayNote="As it was";
			Payments.Update(payment,true);
			PaySplit paySplit=PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
			DataCore.NonQ("UPDATE paysplit SET DatePay="+POut.Date(datePaid)+" WHERE SplitNum="+POut.Long(paySplit.SplitNum));
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,
				PayConnectJson(REF_NUM,request.Method==HttpMethod.Put ? "Voided" : "Processed"))));
			bool isEnabled=false;
			string radio="radioSale";
			List<string> listMessages;
			try {
				Prefs.UpdateString(PrefName.SecurityLockDate,POut.Date(DateTime.Today.AddDays(-30),false));
				Prefs.UpdateString(PrefName.PaymentsCompletedDisableMerchantButtons,"0");
				Cache.Refresh(InvalidType.Prefs);
				listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment.Clone(),false) { IsNew=false };
					LedgerWindowRig.WithOpen(formPayment,() => {
						isEnabled=LedgerWindowRig.Get<Control>(formPayment,"butPayConnect").Enabled;
						Assert.IsFalse(LedgerWindowRig.Get<Control>(formPayment,"butSave").Enabled,"The payment itself stays locked.");
						formPayment.MakePayConnectTransaction();
						Assert.AreEqual(0,_fakeHttpHandler.Requests.Count(x => x.Method==HttpMethod.Post),"No sale from a locked payment.");
						radio="radioVoid";
						formPayment.MakePayConnectTransaction();
					});
				},funcDialog:form => {
					if(!(form is FormPayConnect2)) {
						return false;
					}
					LedgerWindowRig.Get<RadioButton>(form,radio).Checked=true;
					LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=REF_NUM;
					LedgerWindowRig.Call(form,"butSave_Click");
					if(radio=="radioSale" && form.Visible) {
						form.Close();
					}
					return true;
				});
			}
			finally {
				Prefs.UpdateString(PrefName.SecurityLockDate,lockDateOld);
				Prefs.UpdateString(PrefName.PaymentsCompletedDisableMerchantButtons,disableOld);
				Cache.Refresh(InvalidType.Prefs);
			}
			Assert.IsTrue(isEnabled,"The card button works, for a void.\n"+string.Join("\n",listMessages));
			CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum),string.Join("\n",listMessages));
			DataRow row=StoredPayment(payment.PayNum)!;
			Assert.AreEqual(datePaid+" As it was",DateOf(row,"PayDate")+" "+row["PayNote"],"The locked month is as it was.");
			Assert.AreEqual(DateTime.Today,PIn.Date(DataCore.GetScalar("SELECT PayDate FROM payment WHERE PayAmt<0 AND PatNum="+POut.Long(patient.PatNum))));
		}
		#endregion The day of the void

		#region An approved charge is recorded at once
		[TestMethod]
		public void PaySimple_Approved_IsOnTheAccountBeforeSave() {
			SetUpPaySimple();
			(Patient patient,Payment payment)=NewPayment(0);
			CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.Created,
				"{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"Created\",\"HttpStatusCode\":201,\"PagingDetails\":null},\"Response\":{\"Id\":29124044,\"CustomerId\":1,\"AccountId\":7300000001,"
				+"\"ReferenceId\":0,\"Status\":\"Authorized\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\",\"ProviderAuthCode\":\"Approved\",\"Amount\":50.00,\"OrderId\":null,"
				+"\"PaymentDate\":\"2026-10-01T06:00:00Z\"}}")));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					formPayment.MakePaySimpleTransaction();
				});//the program ends here: no Save
			},funcDialog:PressSaveOn<FormPaySimple>);
			AssertRecorded(payment.PayNum,50,CreditCardSource.PaySimple,"29124044");
			StringAssert.Contains(TerminalLog(patient.PatNum),"PaySimple approved a card sale of $50.00");
		}

		[TestMethod]
		public void PayConnect_Approved_HasItsAmountAndSplitsBeforeSave() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment(0);
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM))));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					formPayment.MakePayConnectTransaction();
				});
			},funcDialog:PressSaveOn<FormPayConnect2>);
			AssertRecorded(payment.PayNum,50,CreditCardSource.PayConnect,REF_NUM);
			StringAssert.Contains(TerminalLog(patient.PatNum),"PayConnect approved a card sale of $50.00, reference number "+REF_NUM);
		}

		///<summary>Money given back is a negative payment, whatever sign PayConnect answers with.</summary>
		[TestMethod]
		public void PayConnect_Refund_IsNegative() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment(0);
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM,type:"Refund"))));
			string amount="";
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					formPayment.MakePayConnectTransaction();
					amount=LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text;
				});
			},funcDialog:form => {
				if(!(form is FormPayConnect2)) {
					return false;
				}
				LedgerWindowRig.Get<RadioButton>(form,"radioRefund").Checked=true;
				LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=REF_NUM;
				return PressSaveOn<FormPayConnect2>(form);
			});
			Assert.AreEqual("-50.00",amount);
			AssertRecorded(payment.PayNum,-50,CreditCardSource.PayConnect,REF_NUM);
		}

		[TestMethod]
		public void XCharge_Approved_IsOnTheAccountBeforeSave() {
			SetUpXCharge("RESULT=SUCCESS","TYPE=Purchase","XCTRANSACTIONID=15042616","ACCOUNT=XXXXXXXXXXXX1111","EXPIRATION=1230","APPROVEDAMOUNT=50.00");
			(Patient patient,Payment payment)=NewPayment(0);
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					formPayment.MakeXChargeTransaction();
				});
			},funcDialog:PressSaveOn<FormXchargeTrans>);
			AssertRecorded(payment.PayNum,50,CreditCardSource.XServer,"15042616");
			StringAssert.Contains(TerminalLog(patient.PatNum),"X-Charge approved a card sale of $50.00, transaction 15042616");
		}

		///<summary>50.00 asked, on splits of 30.00 and 20.00; the card had 40.00: 30.00 and 10.00.</summary>
		[TestMethod]
		public void GlobalPaymentsV1Terminal_ApprovedForLess_CutsTheLastSplit() {
			Patient patient=BPayDb.CreatePatient("Partial");
			Procedure procedure1=BPayDb.CreateProcedure(patient,ProcStat.C,30);
			Procedure procedure2=BPayDb.CreateProcedure(patient,ProcStat.C,20);
			Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,0,payType:_payType);
			WithTerminal(RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'40.00','TRANSACTIONID':'T78'"),() => LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					List<PaySplit> listPaySplits=LedgerWindowRig.Get<List<PaySplit>>(formPayment,"_listPaySplits");
					listPaySplits.Clear();
					listPaySplits.Add(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,ProcNum=procedure1.ProcNum,SplitAmt=30,DatePay=DateTime.Today });
					listPaySplits.Add(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,ProcNum=procedure2.ProcNum,SplitAmt=20,DatePay=DateTime.Today });
					LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditSale,50d,false,"","",0m,null);
				});
			}));
			AssertRecorded(payment.PayNum,40,CreditCardSource.EdgeExpressRCM,"T78");
			CollectionAssert.AreEqual(new List<double> { 30,10 },Splits(payment.PayNum));
		}

		[TestMethod]
		public void GlobalPaymentsV2_Approved_IsOnTheAccountBeforeSave() {
			(Patient patient,Payment payment)=NewPayment(0);
			GlobalPaymentsV2Result globalPaymentsV2Result=new GlobalPaymentsV2Result { TransType=GpV2TransType.Sale,Outcome=GpV2Outcome.Approved,Amount=50m,TransactionId="TRN_1" };
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => LedgerWindowRig.Call(formPayment,"ApplyGlobalPaymentsV2Result",globalPaymentsV2Result,"",false,new GlobalPaymentsV2Config()));
			});
			AssertRecorded(payment.PayNum,50,CreditCardSource.MeetInTheCloudTerminal,"TRN_1");
		}

		///<summary>Save after the charge stores what staff changed since, once: one payment, its splits not twice.</summary>
		[TestMethod]
		public void Approved_ThenSave_IsOnePaymentWithItsSplitsOnce() {
			(Patient patient,Payment payment)=NewPayment(0);
			string noteBeforeSave="";
			WithTerminal(RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T79'"),() => LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<List<PaySplit>>(formPayment,"_listPaySplits").Clear();
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditSale,50d,false,"","",0m,null);
					noteBeforeSave=StoredPayment(payment.PayNum)!["PayNote"].ToString()!;
					LedgerWindowRig.Get<Control>(formPayment,"textNote").Text+="\r\nSynthetic remark";
					LedgerWindowRig.Call(formPayment,"butSave_Click");
				});
			}));
			StringAssert.Contains(noteBeforeSave,"T79");
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
			CollectionAssert.AreEqual(new List<double> { 50 },Splits(payment.PayNum));
			StringAssert.Contains(StoredPayment(payment.PayNum)!["PayNote"].ToString(),"Synthetic remark");
		}

		///<summary>A second card in the same window that is declined doesn't take the first one's payment away. (Before, Save stored $0.)</summary>
		[TestMethod]
		public void Approved_ThenAnotherTryDeclined_KeepsTheApprovedOne() {
			(Patient patient,Payment payment)=NewPayment();
			SetUpGlobalPaymentsV1();
			string json=RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T80'");
			EdgeExpress.RCM.FuncDownloadForTests=x => json;
			try {
				LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditSale,50d,false,"","",0m,null);
						json=RcmJson("'RESPONSE':'1','RESULTMSG':'Declined'");
						LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditSale,50d,false,"","",0m,null);
						LedgerWindowRig.Call(formPayment,"butSave_Click");
					});
				},YesWhenDeclined);
			}
			finally {
				EdgeExpress.RCM.FuncDownloadForTests=null;
			}
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
			CollectionAssert.AreEqual(new List<double> { 50 },Splits(payment.PayNum));
		}

		///<summary>PayConnect took a surcharge of 1.50 with the 50.00; Cancel voids it: the merchant fees add up to nothing, as the payments do.</summary>
		[TestMethod]
		public void PayConnect_CancelAfterACharge_GivesTheSurchargeBack() {
			SetUpPayConnect();
			SetProp(ProgramName.PayConnect,PayConnect.ProgramProperties.IntegrationType,"1");
			Cache.Refresh(InvalidType.Programs);
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,
				PayConnectJson(REF_NUM,request.Method==HttpMethod.Put ? "Voided" : "Processed").Replace("\"amountSurcharged\":0","\"amountSurcharged\":150"))));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();
					formPayment.Close();
				});
			},text => text.Contains("This will void the transaction") ? DialogResult.Yes : (DialogResult?)null,PressSaveOn<FormPayConnect2>);
			CollectionAssert.AreEqual(new List<double> { 1.5,-1.5 },DataCore.GetTable("SELECT MerchantFee FROM payment WHERE PatNum="+POut.Long(patient.PatNum)+" ORDER BY PayNum").Rows
				.Cast<DataRow>().Select(x => PIn.Double(x["MerchantFee"].ToString())).ToList());
		}
		#endregion An approved charge is recorded at once

		#region A declined card leaves no payment
		///<summary>Runs a card that PayConnect declines, then what the test does next.</summary>
		private List<string> RunDeclined(Patient patient,Payment payment,bool isNew,Action<FormPayment> action,Func<string,DialogResult?> funcAnswer) {
			SetUpPayConnect();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM,"Declined"))));
			return LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment,false) { IsNew=isNew };
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();
					action(formPayment);
				});
			},funcAnswer,PressSaveOn<FormPayConnect2>);
		}

		[TestMethod]
		public void Declined_ThenSave_LeavesNoPayment_AndTheTryIsInTheAuditTrail() {
			(Patient patient,Payment payment)=NewPayment();
			List<string> listMessages=RunDeclined(patient,payment,isNew:true,x => LedgerWindowRig.Call(x,"butSave_Click"),YesWhenDeclined);
			Assert.AreEqual(0,Amounts(patient.PatNum).Count,"No payment of $0.\n"+string.Join("\n",listMessages));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM paysplit WHERE PayNum="+POut.Long(payment.PayNum)));
			StringAssert.Contains(TerminalLog(patient.PatNum),"PayConnect did not approve a card sale of $50.00, reference number "+REF_NUM);
		}

		///<summary>The patient pays another way in the same window: that payment is stored with its amount. (Before, it was stored with $0.)</summary>
		[TestMethod]
		public void Declined_ThenAnotherPaymentType_IsStoredWithItsAmount() {
			(Patient patient,Payment payment)=NewPayment();
			List<string> listMessages=RunDeclined(patient,payment,isNew:true,x => {
				OpenPmsDental.UI.ListBox listPayType=LedgerWindowRig.Get<OpenPmsDental.UI.ListBox>(x,"listPayType");
				listPayType.SelectedIndex=listPayType.SelectedIndex==0 ? 1 : 0;
				LedgerWindowRig.Call(x,"butSave_Click");
			},YesWhenDeclined);
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum),string.Join("\n",listMessages));
			CollectionAssert.AreEqual(new List<double> { 50 },Splits(payment.PayNum));
		}

		///<summary>PaySimple's void asks first; a No is no try, so nothing says that PaySimple refused.</summary>
		[TestMethod]
		public void PaySimple_VoidStoppedByTheUser_IsNoTry() {
			SetUpPaySimple();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
			bool isDeclined=true;
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePaySimpleTransaction();
					isDeclined=LedgerWindowRig.Get<bool>(formPayment,"_isCCDeclined");
				});
			},funcDialog:form => {
				if(!(form is FormPaySimple)) {
					return false;
				}
				LedgerWindowRig.Call(form,"radioVoid_Click");
				LedgerWindowRig.Get<Control>(form,"textRefNumber").Text="29124045";
				return PressSaveOn<FormPaySimple>(form);
			});
			Assert.IsFalse(isDeclined);
			Assert.AreEqual("",TerminalLog(patient.PatNum));
			Assert.AreEqual(0,_fakeHttpHandler.Requests.Count);
		}

		///<summary>A payment that is stored already: a card declined from its window doesn't touch it. (Before, Save made it $0.)</summary>
		[TestMethod]
		public void Declined_OnAStoredPayment_LeavesItAsItWas() {
			(Patient patient,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
			RunDeclined(patient,payment.Clone(),isNew:false,x => LedgerWindowRig.Call(x,"butSave_Click"),YesWhenDeclined);
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
			CollectionAssert.AreEqual(new List<double> { 50 },Splits(payment.PayNum));
		}

		///<summary>A first try without an answer, then one that is declined: the first may have gone through, so the payment is kept.</summary>
		[TestMethod]
		public void Declined_AfterATryWithoutAnAnswer_KeepsThePayment() {
			SetUpPayConnect();
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => request.Method==HttpMethod.Post ? throw Lost() : System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,"[]")));
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					formPayment.MakePayConnectTransaction();
					_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM,"Declined"))));
					formPayment.MakePayConnectTransaction();
					LedgerWindowRig.Call(formPayment,"butSave_Click");
				});
			},text => text.Contains("again") && text.Contains("&Yes") ? DialogResult.Yes : YesWhenDeclined(text),PressSaveOn<FormPayConnect2>);
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
		}

		///<summary>The one list of card transactions the program has: X-Web Transactions shows the declined ones too, not those a patient cancelled.</summary>
		[TestMethod]
		public void XWebTransactions_ListTheDeclinedOnes() {
			Patient patient=BPayDb.CreatePatient("WebDeclined");
			void insert(XWebResponseCodes xWebResponseCode,string transactionID) {
				XWebResponses.Insert(new XWebResponse { PatNum=patient.PatNum,DateTUpdate=DateTime.Now,TransactionStatus=XWebTransactionStatus.EdgeExpressExpired,Amount=50,
					XWebResponseCode=xWebResponseCode,ResponseCode=(int)xWebResponseCode,TransactionID=transactionID,ResponseDescription="",OTK="",HpfUrl="",TransactionType="",Alias="",
					CardType="",CardBrand="",CardBrandShort="",MaskedAcctNum="",ApprovalCode="",CardCodeResponse="",ExpDate="",EntryMethod="",ProcessorResponse="",DebugError="",PayNote="",
					OrderId="",EmailResponse="",LogGuid="" });
			}
			insert(XWebResponseCodes.Declined,"D1");
			insert(XWebResponseCodes.TransactionCancelled,"C1");
			List<string> listTransactions=XWebResponses.GetApprovedTransactions(new List<long>(),DateTime.Today,DateTime.Today).Rows.Cast<DataRow>()
				.Where(x => x["PatNum"].ToString()==patient.PatNum.ToString()).Select(x => x["TransactionID"].ToString()!).ToList();
			CollectionAssert.AreEqual(new List<string> { "D1" },listTransactions);
			LedgerWindowRig.Run(() => {
				using FormXWebTransactions formXWebTransactions=new FormXWebTransactions();
				Assert.AreEqual("Declined",LedgerWindowRig.Call(formXWebTransactions,"GetXWebTranTypeByStatus",XWebTransactionStatus.EdgeExpressExpired));
			});
		}
		#endregion A declined card leaves no payment

		#region Open, but logged
		[TestMethod]
		public void InstallmentPlan_AddedChangedAndDeleted_IsInTheAuditTrail() {
			Patient patient=BPayDb.CreatePatient("Installment");
			InstallmentPlan installmentPlan=new InstallmentPlan { PatNum=patient.PatNum,DateAgreement=DateTime.Today,DateFirstPayment=DateTime.Today,Note="" };
			void open(bool isNew,Action<Form> action,string button) {
				LedgerWindowRig.Run(() => {
					FormInstallmentPlanEdit formInstallmentPlanEdit=new FormInstallmentPlanEdit { InstallmentPlanCur=installmentPlan,IsNew=isNew };
					LedgerWindowRig.WithOpen(formInstallmentPlanEdit,() => {
						action(formInstallmentPlanEdit);
						LedgerWindowRig.Call(formInstallmentPlanEdit,button);
					});
				},text => text.Contains("delete this installment plan") ? DialogResult.Yes : (DialogResult?)null);
			}
			open(true,x => LedgerWindowRig.Get<Control>(x,"textMonthlyPayment").Text="75.00","butSave_Click");
			installmentPlan=InstallmentPlans.GetOneForFam(patient.PatNum);
			StringAssert.Contains(Logs(EnumPermType.PayPlanEdit,patient.PatNum),"added: $75.00");
			open(false,x => {
				LedgerWindowRig.Get<Control>(x,"textMonthlyPayment").Text="80.00";
				LedgerWindowRig.Get<Control>(x,"textNote").Text="Synthetic remark";
			},"butSave_Click");
			string logs=Logs(EnumPermType.PayPlanEdit,patient.PatNum);
			StringAssert.Contains(logs,"Monthly payment changed from $75.00 to $80.00");
			StringAssert.Contains(logs,"Note edited");
			Assert.IsFalse(logs.Contains("remark"),"Never what the note says.");
			open(false,x => { },"butDelete_Click");
			StringAssert.Contains(Logs(EnumPermType.PayPlanEdit,patient.PatNum),"deleted: $80.00");
		}

		[TestMethod]
		public void SavedCard_Removed_AndItsRecurringChargeStopped_SayWhichCard() {
			Patient patient=BPayDb.CreatePatient("CardLogs");
			CreditCard creditCard=CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-secret");
			creditCard.DateStart=DateTime.Today;
			creditCard.ChargeAmt=45;
			creditCard.ChargeFrequency="0|1";
			creditCard.PayPlanNum=987001;
			CreditCards.Update(creditCard);
			CreditCards.RemoveRecurringCharges(987001);
			StringAssert.Contains(Logs(EnumPermType.CreditCardEdit,patient.PatNum),"$45.00 on credit card "+creditCard.CreditCardNum+" removed");
			CreditCards.DeleteAndRefresh(CreditCards.GetOne(creditCard.CreditCardNum));
			string logs=Logs(EnumPermType.CreditCardEdit,patient.PatNum);
			StringAssert.Contains(logs,"Credit Card Removed: "+creditCard.CreditCardNum);
			Assert.IsFalse(logs.Contains("tok-secret") || logs.Contains(patient.LName) || logs.Contains(patient.FName));
		}

		[TestMethod]
		public void RepeatingCharge_PutOnACard_IsInTheAuditTrail() {
			Patient patient=BPayDb.CreatePatient("RepeatCard");
			CreditCard creditCard=CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-2");
			creditCard.DateStart=DateTime.Today;
			CreditCards.Update(creditCard);
			LedgerWindowRig.Run(() => {
				using FormRepeatChargeEdit formRepeatChargeEdit=new FormRepeatChargeEdit(new RepeatCharge { PatNum=patient.PatNum,ProcCode="BPREP" });
				LedgerWindowRig.Call(formRepeatChargeEdit,"AddProcedureToCC");
			},text => text.Contains("add this procedure to") ? DialogResult.Yes : (DialogResult?)null);
			Assert.AreEqual("BPREP",CreditCards.GetOne(creditCard.CreditCardNum).Procedures);
			StringAssert.Contains(Logs(EnumPermType.CreditCardEdit,patient.PatNum),"BPREP");
		}

		[TestMethod]
		public void DeletePending_NeedsPaymentCreate_AndIsLogged() {
			Patient patient=BPayDb.CreatePatient("Pending");
			RecurringCharge recurringCharge=new RecurringCharge { PatNum=patient.PatNum,DateTimeCharge=DateTime.Now,ChargeStatus=RecurringChargeStatus.NotYetCharged,ChargeAmt=35,
				CreditCardNum=41,ErrorMsg="" };
			recurringCharge.RecurringChargeNum=RecurringCharges.Insert(recurringCharge);
			void delete() {
				LedgerWindowRig.Run(() => {
					FormRecurringChargesHistory formRecurringChargesHistory=new FormRecurringChargesHistory();
					LedgerWindowRig.WithOpen(formRecurringChargesHistory,() => {
						GridOD gridMain=LedgerWindowRig.Get<GridOD>(formRecurringChargesHistory,"gridMain");
						gridMain.SetAll(false);
						gridMain.SetSelected(gridMain.ListGridRows.ToList().FindIndex(x => ((RecurringCharge)x.Tag).RecurringChargeNum==recurringCharge.RecurringChargeNum),true);
						LedgerWindowRig.Call(formRecurringChargesHistory,"menuItemDeletePending_Click");
					});
				},text => text.Contains("Delete this pending recurring charge") ? DialogResult.OK : (DialogResult?)null);
			}
			BPayDb.LogInWith(EnumPermType.AccountModule);
			delete();
			Assert.IsNotNull(RecurringCharges.GetOne(recurringCharge.RecurringChargeNum),"Without Payment Create it stays.");
			BPayDb.LogInWith(EnumPermType.AccountModule,EnumPermType.PaymentCreate);
			delete();
			Assert.IsNull(RecurringCharges.GetOne(recurringCharge.RecurringChargeNum));
			StringAssert.Contains(Logs(EnumPermType.CreditCardEdit,patient.PatNum),"$35.00 on credit card 41 deleted");
		}
		#endregion Open, but logged
	}
}
