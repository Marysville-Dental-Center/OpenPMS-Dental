// A void or a refund in the windows of the card companies (docs/port-notes/BUGS-LEDGER-2.md): it leaves the selected saved card as it is, and PaySimple's says how much goes back. No company is
// contacted: PaySimple answers from a script, X-Charge is a small command file. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;
using UnitTestsCore;
using VendorDirectTests;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string PAYSIMPLE_ID="29124045";

		///<summary>A return is a payment of its own at PaySimple, which refers to the one it reverses.</summary>
		private static string PaySimpleJson(string status,string accountId,string amount) {
			bool isReturn=status=="ReversePosted";
			return "{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"OK\",\"HttpStatusCode\":200,\"PagingDetails\":null},\"Response\":{\"Id\":"+(isReturn ? "29124099" : PAYSIMPLE_ID)+",\"CustomerId\":1,\"AccountId\":"+accountId
				+",\"ReferenceId\":"+(isReturn ? PAYSIMPLE_ID : "0")+",\"Status\":\""+status+"\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\",\"ProviderAuthCode\":\"Approved\",\"Amount\":"+amount+",\"OrderId\":null,"
				+"\"PaymentDate\":\"2026-10-01T06:00:00Z\"}}";
		}

		///<summary>PaySimple's window with Void or Return, the number and Save.</summary>
		private static bool PressGiveBack(Form form,bool isVoid,string number) {
			if(!(form is FormPaySimple)) {
				return false;
			}
			LedgerWindowRig.Get<OpenPmsDental.UI.TabControl>(form,"tabControl").SelectedTab=LedgerWindowRig.Get<OpenPmsDental.UI.TabPage>(form,"tabCredit");//a bank account opens on its own page
			LedgerWindowRig.Call(form,isVoid ? "radioVoid_Click" : "radioReturn_Click");
			LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=number;
			for(int i=0;i<500 && form.GetType().GetField("_listPayments",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(form)==null;i++) {//read in the background
				Application.DoEvents();
				System.Threading.Thread.Sleep(10);
			}
			return PressSaveOn<FormPaySimple>(form);
		}

		private static void AssertGivenBack(Patient patient,string text) {
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM payment WHERE PatNum="+POut.Long(patient.PatNum)+" AND PayNote LIKE '%"+PAYSIMPLE_ID+"%'"),"The money went back. "+text);
		}

		///<summary>The number is of a payment on another card than the one that is selected: PaySimple answers with that other card. (Before, its token was written on the selected card, whose next charge would
		///have gone to the other one.)</summary>
		[TestMethod]
		public void PaySimple_AVoidOrReturn_LeavesTheSelectedCardAsItIs() {
			SetUpPaySimple();
			foreach(bool isVoid in new[] { true,false }) {
				foreach(CreditCardSource creditCardSource in new[] { CreditCardSource.PaySimple,CreditCardSource.PaySimpleACH }) {
					_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PaySimpleJson(isVoid ? "Voided" : "ReversePosted","7300000009","50.00"))));
					(Patient patient,Payment payment)=NewPayment();
					CreditCard creditCard=CreateCard(patient,creditCardSource,paySimpleToken:"7300000001");
					string text=isVoid+" "+creditCardSource;
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormPayment formPayment=Open(patient,payment);
						LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePaySimpleTransaction());
					},x => x.Contains("You are about to") ? DialogResult.OK : (DialogResult?)null,x => PressGiveBack(x,isVoid,PAYSIMPLE_ID));
					text+="\n"+string.Join("\n",listMessages);
					AssertGivenBack(patient,text);
					CreditCard creditCardStored=CreditCards.RefreshAll(patient.PatNum).Single();
					Assert.AreEqual("7300000001",creditCardStored.PaySimpleToken,text);
					Assert.AreEqual(creditCardSource,creditCardStored.CCSource,text);
					Assert.AreEqual(creditCard.CCExpiration.Date,creditCardStored.CCExpiration.Date,text);
				}
			}
		}

		///<summary>The same with a new card: a void makes no saved card of the payment's.</summary>
		[TestMethod]
		public void PaySimple_AVoidWithoutASavedCard_SavesNone() {
			SetUpPaySimple();
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PaySimpleJson("Voided","7300000009","50.00"))));
			(Patient patient,Payment payment)=NewPayment();
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePaySimpleTransaction());
			},x => x.Contains("You are about to") ? DialogResult.OK : (DialogResult?)null,form => {
				if(!(form is FormPaySimple)) {
					return false;
				}
				LedgerWindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkOneTimePayment").Checked=false;
				LedgerWindowRig.Get<Control>(form,"textCardNumber").Text="4111111111111111";
				LedgerWindowRig.Get<Control>(form,"textExpDate").Text="1230";
				return PressGiveBack(form,isVoid:true,PAYSIMPLE_ID);
			});
			AssertGivenBack(patient,string.Join("\n",listMessages));
			Assert.AreEqual(0,CreditCards.RefreshAll(patient.PatNum).Count);
		}

		///<summary>PaySimple goes by the payment's number alone, so nothing else is asked for: no card, no expiration, no name, also where the practice lets nobody enter new cards. (Before, with a saved bank
		///account selected neither was possible at all: "Invalid Card Number.")</summary>
		[TestMethod]
		public void PaySimple_AVoidOrReturn_NeedsOnlyTheNumber() {
			SetUpPaySimple();
			SetProp(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimplePreventSavingNewCC,"1");
			Cache.Refresh(InvalidType.Programs);
			foreach(bool isVoid in new[] { true,false }) {
				_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PaySimpleJson(isVoid ? "Voided" : "ReversePosted","7300000009","50.00"))));
				(Patient patient,Payment payment)=NewPayment();
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePaySimpleTransaction());
				},x => x.Contains("You are about to") ? DialogResult.OK : (DialogResult?)null,x => PressGiveBack(x,isVoid,PAYSIMPLE_ID));
				AssertGivenBack(patient,string.Join("\n",listMessages));
				Assert.AreEqual(0,CreditCards.RefreshAll(patient.PatNum).Count);
			}
		}

		///<summary>X-Charge gives the token of the card it was made on. A selected card without a token got that of whatever payment was voided.</summary>
		[TestMethod]
		public void XCharge_AVoid_GivesTheSelectedCardNoToken() {
			SetUpXCharge("RESULT=SUCCESS","TYPE=Void","XCTRANSACTIONID=123","APPROVEDAMOUNT=50.00","XCACCOUNTID=XAWother","ACCOUNT=XXXXXXXXXXXX9999","EXPIRATION=1230");
			(Patient patient,Payment payment)=NewPayment();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			bool isStoring=PrefC.GetBool(PrefName.StoreCCnumbers);
			Prefs.UpdateBool(PrefName.StoreCCnumbers,false);
			try {
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakeXChargeTransaction());
				},funcDialog:form => {
					if(!(form is FormXchargeTrans)) {
						return false;
					}
					LedgerWindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listTransType").SelectedIndex=7;
					return PressSaveOn<FormXchargeTrans>(form);
				});
				CreditCard creditCard=CreditCards.RefreshAll(patient.PatNum).Single();
				Assert.AreEqual(-50,Amounts(patient.PatNum).Last(),0.001,string.Join("\n",listMessages));
				Assert.AreEqual("|tok-1|XXXXXXXXXXXX1111|PayConnect",creditCard.XChargeToken+"|"+creditCard.PayConnectToken+"|"+creditCard.CCNumberMasked+"|"+creditCard.CCSource);
			}
			finally {
				Prefs.UpdateBool(PrefName.StoreCCnumbers,isStoring);
			}
		}

		///<summary>PaySimple takes no amount for a void or a return: the question says how much goes back, unless it is what was entered. A No sends nothing.</summary>
		[TestMethod]
		public void PaySimple_SaysThatTheWholePaymentGoesBack() {
			SetUpPaySimple();
			foreach(bool isVoid in new[] { true,false }) {
				foreach((string typed,string number,string expected) in new[] { ("50.00",PAYSIMPLE_ID,"PaySimple always gives back the whole payment, $120.00."),("120.00",PAYSIMPLE_ID,""),
					("-120.00",PAYSIMPLE_ID,""),("120.00","29124099","PaySimple always gives back the whole payment, whatever amount was entered.") })
				{
					(Patient patient,Payment payment)=NewPayment(0);
					CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
					Payment paymentOriginal=PaymentT.MakePaymentNoSplits(patient.PatNum,120,payType:_payType);
					paymentOriginal.PaymentSource=CreditCardSource.PaySimple;
					paymentOriginal.PayNote=new PaySimple.ApiResponse { TransType=PaySimple.TransType.SALE,Status="Authorized",AuthCode="A1",Amount=120m,RefNumber=PAYSIMPLE_ID }.ToNoteString();
					Payments.Update(paymentOriginal,true);
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormPayment formPayment=Open(patient,payment);
						LedgerWindowRig.WithOpen(formPayment,() => {
							LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text=typed;
							formPayment.MakePaySimpleTransaction();
						});
					},funcDialog:x => PressGiveBack(x,isVoid,number));
					string question=listMessages.Single(x => x.Contains("You are about to "+(isVoid ? "void" : "return")+" a payment.  This action is irreversible.  "));
					if(expected=="") {
						Assert.IsFalse(question.Contains("whole payment"),typed+": "+question);
					}
					else {
						StringAssert.Contains(question,expected,typed);
					}
					StringAssert.Contains(question,"Continue?");
					Assert.AreEqual(0,_fakeHttpHandler.Requests.Count);
				}
			}
		}

		///<summary>A sale on a saved card or bank account: the receipt has the last four digits of the card, not of PaySimple's number for it, and an answer without that number leaves the saved one as it is.
		///(Before, the saved card got the number 0 and could not be charged any more.)</summary>
		[TestMethod]
		public void PaySimple_ASaleOnASavedCard_ShowsItsDigits_AndKeepsIt() {
			SetUpPaySimple();
			foreach(CreditCardSource creditCardSource in new[] { CreditCardSource.PaySimple,CreditCardSource.PaySimpleACH }) {
				_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PaySimpleJson("Posted","null","50.00"))));
				(Patient patient,Payment payment)=NewPayment();
				CreateCard(patient,creditCardSource,paySimpleToken:"7300000001");
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePaySimpleTransaction());
				},funcDialog:PressSaveOn<FormPaySimple>);
				string text=creditCardSource+"\n"+string.Join("\n",listMessages);
				string receipt=Payments.GetPayment(payment.PayNum).Receipt??"";
				StringAssert.Contains(receipt,"*1111\r\n",text);
				Assert.IsFalse(receipt.Contains("0001"),text);
				CreditCard creditCardStored=CreditCards.RefreshAll(patient.PatNum).Single();
				Assert.AreEqual("7300000001|"+creditCardSource,creditCardStored.PaySimpleToken+"|"+creditCardStored.CCSource,text);
			}
		}

		///<summary>A card that was only written down, by another clinic, gets its number from the account of the payment's clinic: the card is that clinic's from then on, and its removal asks that account.
		///A bank account that takes its place is a bank account.</summary>
		[TestMethod]
		public void PaySimple_ANewNumberOnASavedCard_IsOfTheClinicThatChargedIt() {
			SetUpPaySimple();
			foreach(bool isAch in new[] { false,true }) {
				_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PaySimpleJson("Posted","7300000005","50.00"))));
				Patient patient=NewPayment().patient;
				CreditCard creditCard=CreateCard(patient,CreditCardSource.None);
				creditCard.ClinicNum=1;
				CreditCards.Update(creditCard);
				List<string> listMessages=LedgerWindowRig.Run(() => {
					using FormPaySimple formPaySimple=new FormPaySimple(2,patient,50,creditCard);
					formPaySimple.ShowDialog();
				},funcDialog:form => {
					if(!(form is FormPaySimple)) {
						return false;
					}
					LedgerWindowRig.Get<OpenPmsDental.UI.TabControl>(form,"tabControl").SelectedTab=LedgerWindowRig.Get<OpenPmsDental.UI.TabPage>(form,isAch ? "tabACH" : "tabCredit");
					LedgerWindowRig.Get<OpenPmsDental.UI.CheckBox>(form,isAch ? "checkOneTimePaymentACH" : "checkOneTimePayment").Checked=false;
					if(isAch) {
						LedgerWindowRig.Get<Control>(form,"textRoutingNumber").Text="131111114";
						LedgerWindowRig.Get<Control>(form,"textCheckSaveNumber").Text="7511111111";
						LedgerWindowRig.Get<Control>(form,"textBankName").Text="Example Bank";
					}
					else {
						LedgerWindowRig.Get<Control>(form,"textCardNumber").Text="4111111111111111";
					}
					return PressSaveOn<FormPaySimple>(form);
				});
				string text=isAch+"\n"+string.Join("\n",listMessages);
				CreditCard creditCardStored=CreditCards.RefreshAll(patient.PatNum).Single();
				Assert.AreEqual("7300000005|2|"+(isAch ? CreditCardSource.PaySimpleACH : CreditCardSource.PaySimple),
					creditCardStored.PaySimpleToken+"|"+creditCardStored.ClinicNum+"|"+creditCardStored.CCSource,text);
			}
		}

		///<summary>A sale on a counter terminal with a saved card selected writes the token of the card that was used there on it. It is the payment's clinic's account that knows the token. A card that has
		///X-Charge's token too keeps its clinic: X-Charge's and Global Payments V1's calls go by it.</summary>
		[TestMethod]
		public void PayConnect_ATerminalSaleOnASavedCard_GivesItTheClinicThatChargedIt() {
			SetUpPayConnect();
			SetProp(ProgramName.PayConnect,"TerminalProcessingEnabled","1");
			Cache.Refresh(InvalidType.Programs);
			PayTerminal payTerminal=new PayTerminal { Name="Front desk",TerminalID="T-2",ClinicNum=2 };
			PayTerminals.Insert(payTerminal);
			bool isStoring=PrefC.GetBool(PrefName.StoreCCtokens);
			Prefs.UpdateBool(PrefName.StoreCCtokens,true);
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM))));
			try {
				foreach((string tokenBefore,string tokenXCharge,long clinicNumWanted) in new[] { ("tok-old","",2L),("","",2L),("tok-1","",1L),("tok-old","XAW9",1L) }) {
					Patient patient=NewPayment().patient;
					CreditCard creditCard=CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:tokenBefore,xChargeToken:tokenXCharge);
					creditCard.ClinicNum=1;
					CreditCards.Update(creditCard);
					List<string> listMessages=LedgerWindowRig.Run(() => {
						using FormPayConnect2 formPayConnect2=new FormPayConnect2(2,patient,creditCard,50);
						formPayConnect2.ShowDialog();
					},funcDialog:form => {
						if(!(form is FormPayConnect2)) {
							return false;
						}
						LedgerWindowRig.Get<RadioButton>(form,"radioTerminal").Checked=true;
						return PressSaveOn<FormPayConnect2>(form);
					});
					CreditCard creditCardStored=CreditCards.RefreshAll(patient.PatNum).Single();
					Assert.AreEqual("tok-1|"+clinicNumWanted,creditCardStored.PayConnectToken+"|"+creditCardStored.ClinicNum,tokenBefore+" "+tokenXCharge+"\n"+string.Join("\n",listMessages));
				}
			}
			finally {
				Prefs.UpdateBool(PrefName.StoreCCtokens,isStoring);
				PayTerminals.Delete(payTerminal.PayTerminalNum);
				SetProp(ProgramName.PayConnect,"TerminalProcessingEnabled","0");
				Cache.Refresh(InvalidType.Programs);
			}
		}

		[TestMethod]
		public void PaySimple_TheOriginal_IsFoundByItsNumber() {
			Payment charge(double payAmt,decimal amount) => new Payment { PayAmt=payAmt,PaymentSource=CreditCardSource.PaySimple,
				PayNote=new PaySimple.ApiResponse { TransType=PaySimple.TransType.SALE,Status="Authorized",Amount=amount,RefNumber=PAYSIMPLE_ID }.ToNoteString() };
			Payment ach=new Payment { PayAmt=80,PaymentSource=CreditCardSource.PaySimpleACH,ExternalId=PAYSIMPLE_ID };
			decimal? get(params Payment[] arrayPayments) => PaySimpleOriginal.GetAmount(arrayPayments,PAYSIMPLE_ID);
			Assert.AreEqual(120m,get(charge(120,120m)));
			Assert.AreEqual(120m,get(charge(100,120m)),"Somebody changed the payment: PaySimple charged 120.00.");
			Assert.AreEqual(120m,get(charge(120,120m),charge(-120,-120m)),"The charge and its void.");
			Assert.AreEqual(80m,get(ach),"A bank account's number is on the payment.");
			Assert.IsNull(get(charge(120,120m),ach),"Two amounts: not known.");
			Assert.IsNull(get(new Payment { PayAmt=80,PaymentSource=CreditCardSource.MeetInTheCloudTerminal,ExternalId=PAYSIMPLE_ID }),"Another company's number.");
			Assert.IsNull(get());
			Assert.IsNull(PaySimpleOriginal.GetAmount(null,PAYSIMPLE_ID),"An insurer's card.");
		}
	}
}
