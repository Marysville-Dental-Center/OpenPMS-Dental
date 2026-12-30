// READS-PAYMENTS P7 (docs/port-notes/READS-PAYMENTS.md): the payment window's cards when the OpenPMS API asks the card company itself, against the fake API: PaySimple's sale on a saved card, its void and
// return, the void of a closing window, Global Payments V2's void. The card companies' stand-in must not hear of any of them. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		///<summary>As WithApi, with an API that sends the transactions it can. Nothing of them may reach a card company from here.</summary>
		private void WithServer(Action<LedgerApiKit> action) {
			WithApi(kit => {
				kit.RunBy=CardServerCalls.RunByServer;
				CardServerCalls.FuncIsOfferedOverride=() => true;
				CardRunL.FuncWaitOverride=x => x(() => false);
				_fakeHttpHandler.SetDefault((request,ct) => throw new InvalidOperationException("The card company was asked."));
				int count=_fakeHttpHandler.Requests.Count;
				try {
					action(kit);
					Assert.AreEqual(count,_fakeHttpHandler.Requests.Count,"The program asked the card company.");
					Assert.IsFalse(GetRequests(kit).Any(x => x.EndsWith("/Send") || x.EndsWith("/Result")),string.Join("\n",GetRequests(kit)));
				}
				finally {
					CardServerCalls.FuncIsOfferedOverride=null;
					CardRunL.FuncWaitOverride=null;
				}
			});
		}

		private List<string> RunPaySimple(Patient patient,string amount,Func<Form,bool> funcDialog,Action<FormPayment>? actionAfter=null) {
			Payment payment=MakeUnstored(patient);
			return LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text=amount;
					formPayment.MakePaySimpleTransaction();
					actionAfter?.Invoke(formPayment);
				});
			},x => x.Contains("You are about to") ? DialogResult.OK : x.Contains("This will void the transaction") ? DialogResult.Yes : (DialogResult?)null,funcDialog);
		}

		///<summary>A sale on a card and on a bank account that PaySimple holds; Cancel then voids it the same way.</summary>
		[TestMethod]
		public void Server_ASaleOnASavedCard_IsTheApisPayment_AndCancelVoidsIt() {
			SetUpPaySimple();
			SetProp(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimplePayTypeACH,_payType.ToString());
			Cache.Refresh(InvalidType.Programs);
			foreach(CreditCardSource creditCardSource in new[] { CreditCardSource.PaySimple,CreditCardSource.PaySimpleACH }) {
				foreach(bool isCanceled in new[] { false,true }) {
					Patient patient=BPayDb.CreatePatient("Server");
					BPayDb.CreateProcedure(patient,ProcStat.C,200);
					CreditCard creditCard=CreateCard(patient,creditCardSource,paySimpleToken:"7300000001");
					WithServer(kit => {
						string note="";
						List<string> listMessages=RunPaySimple(patient,"50.00",PressSaveOn<FormPaySimple>,x => {
							note=LedgerWindowRig.Get<Control>(x,"textNote").Text;
							if(isCanceled) {
								x.Close();
							}
						});
						string messages=creditCardSource+" "+isCanceled+"\n"+string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
						List<JsonObject> listStarts=GetBodies(kit,"/Start");
						CollectionAssert.AreEqual(isCanceled ? new[] { "Sale","Void" } : new[] { "Sale" },listStarts.Select(x => (string?)x["Kind"]).ToArray(),messages);
						Assert.AreEqual(creditCardSource+" "+creditCard.CreditCardNum,(string?)listStarts[0]["Source"]+" "+listStarts[0]["CreditCardNum"],messages);
						Assert.IsTrue(listStarts.All(x => (bool?)x["CanRun"]==true),messages);
						StringAssert.Contains(note,LedgerApiKit.NoteOfServer,messages);
						if(isCanceled) {
							Assert.AreEqual(LedgerApiKit.NumberOfServer,(string?)listStarts[1]["OriginalTransactionID"],messages);
						}
						CollectionAssert.AreEqual(isCanceled ? new List<decimal> { 50m,-50m } : new List<decimal> { 50m },GetAmounts(kit),messages);
						AssertNothingInTheDatabase(patient,messages);
						Assert.AreEqual("7300000001",CreditCards.RefreshAll(patient.PatNum).Single().PaySimpleToken,messages);
					});
				}
			}
		}

		///<summary>A void and a return typed as a new payment. The clinic's own settings for PaySimple are not needed: the server finds the account by the payment.</summary>
		[TestMethod]
		public void Server_AVoidAndAReturn_NeedOnlyTheNumber() {
			SetUpPaySimple();
			SetProp(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimpleApiKey,"");
			Cache.Refresh(InvalidType.Programs);
			foreach(bool isVoid in new[] { true,false }) {
				Patient patient=BPayDb.CreatePatient("ServerBack");
				CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
				WithServer(kit => {
					List<string> listMessages=RunPaySimple(patient,"-50.00",x => PressGiveBack(x,isVoid,PAYSIMPLE_ID));
					string messages=isVoid+"\n"+string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					JsonObject body=GetBodies(kit,"/Start").Single();
					Assert.AreEqual((isVoid ? "Void " : "Refund ")+PAYSIMPLE_ID+" true",body["Kind"]+" "+body["OriginalTransactionID"]+" "+body["CanRun"]!.ToJsonString(),messages);
					CollectionAssert.AreEqual(new List<decimal> { -50m },GetAmounts(kit),messages);
					AssertNothingInTheDatabase(patient,messages);
				});
			}
		}

		[TestMethod]
		public void Server_DeclinedOrInDoubt_MakesNoPayment_AndIsSaidOnce() {
			SetUpPaySimple();
			foreach((string state,string code,string words) in new[] { ("Declined","Declined","refused it"),("InDoubt","NoAnswer","Nobody knows"),("NotSent","NothingSent","Nothing was sent") }) {
				Patient patient=BPayDb.CreatePatient("ServerNo");
				CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
				WithServer(kit => {
					kit.EndOfRun=state;
					kit.ResultCode=code;
					string note="";
					List<string> listMessages=RunPaySimple(patient,"50.00",PressSaveOn<FormPaySimple>,x => note=LedgerWindowRig.Get<Control>(x,"textNote").Text);
					string messages=state+"\n"+string.Join("\n",listMessages);
					Assert.AreEqual(1,listMessages.Count(x => x.Contains(words)),messages);
					Assert.IsFalse(listMessages.Any(x => x.Contains("before you run the card again. If it went through")),"Told already. "+messages);
					Assert.AreEqual(state=="InDoubt",note.Contains("PaySimple gave no result"),messages);
					Assert.AreEqual(0,kit.GetPayments().Count,messages);
					AssertNothingInTheDatabase(patient,messages);
				});
			}
		}

		///<summary>A card typed for one time, on a patient whose saved card is selected: the server would charge the saved one, so it isn't offered this.</summary>
		[TestMethod]
		public void Server_ACardTypedForOneTime_IsRunHere() {
			SetUpPaySimple();
			Patient patient=BPayDb.CreatePatient("OneTime");
			CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
			foreach(bool isOneTime in new[] { true,false }) {
				bool isAble=true;
				LedgerWindowRig.Run(() => {
					using FormPaySimple formPaySimple=new FormPaySimple(0,patient,50,CreditCards.RefreshAll(patient.PatNum).Single());
					LedgerWindowRig.WithOpen(formPaySimple,() => {
						LedgerWindowRig.Get<Control>(formPaySimple,"textAmount").Text="50.00";
						dynamic checkOneTime=LedgerWindowRig.Get<Control>(formPaySimple,"checkOneTimePayment");
						checkOneTime.Checked=isOneTime;
						isAble=formPaySimple.CanServerRun;
					});
				});
				Assert.AreEqual(!isOneTime,isAble);
			}
		}

		///<summary>Global Payments V2: Cancel after a charge at the terminal, which is this computer's; the void is the server's.</summary>
		[TestMethod]
		public void Server_GlobalPaymentsV2_CancelIsVoidedByTheServer() {
			Patient patient=BPayDb.CreatePatient("ServerV2");
			BPayDb.CreateProcedure(patient,ProcStat.C,200);
			WithApi(kit => {
				CardServerCalls.FuncIsOfferedOverride=() => true;
				CardRunL.FuncWaitOverride=x => x(() => false);
				try {
					Payment payment=MakeUnstored(patient);
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormPayment formPayment=Open(patient,payment);
						LedgerWindowRig.WithOpen(formPayment,() => {
							LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
							Assert.AreEqual(true,LedgerWindowRig.Call(formPayment,"StartCard",CardKinds.Sale,CreditCardSource.MeetInTheCloudTerminal,50m,"T-1",null));
							LedgerWindowRig.Call(formPayment,"ApplyGlobalPaymentsV2Result",new GlobalPaymentsV2Result { TransType=GpV2TransType.Sale,Outcome=GpV2Outcome.Approved,Amount=50m,TransactionId="TRN_9" },
								"",false,new GlobalPaymentsV2Config());
							kit.RunBy=CardServerCalls.RunByServer;
							formPayment.Close();
						});
					},x => x.Contains("This will void the transaction") ? DialogResult.Yes : (DialogResult?)null);
					string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					List<JsonObject> listStarts=GetBodies(kit,"/Start");
					Assert.AreEqual(2,listStarts.Count,messages);
					Assert.IsFalse(listStarts[0].ContainsKey("CanRun"),"The terminal is this computer's. "+messages);
					Assert.AreEqual("Void TRN_9 true",listStarts[1]["Kind"]+" "+listStarts[1]["OriginalTransactionID"]+" "+listStarts[1]["CanRun"]?.ToJsonString(),messages);
					Assert.AreEqual(1,GetRequests(kit).Count(x => x.EndsWith("/Run")),messages);
					Assert.AreEqual(1,GetBodies(kit,"/Result").Count,"The sale's alone. "+messages);
					CollectionAssert.AreEqual(new List<decimal> { 50m,-50m },GetAmounts(kit),messages);
				}
				finally {
					CardServerCalls.FuncIsOfferedOverride=null;
					CardRunL.FuncWaitOverride=null;
				}
			});
		}
	}
}
