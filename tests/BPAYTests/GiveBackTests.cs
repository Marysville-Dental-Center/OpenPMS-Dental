// A void or a refund in the windows of the card companies (docs/port-notes/BUGS-LEDGER-2.md): it leaves the selected saved card as it is. No company is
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
				foreach(CreditCardSource creditCardSource in new[] { CreditCardSource.PaySimple }) {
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
	}
}
