// MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md): the window Card Transactions and its Settle, off screen, against the fake API and a scratch database: what it opens on, what a person's
// answer sends, what a refusal leaves open, and what it shows when the API can't be reached. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private static JsonObject MakeListed(long num,Patient patient,string state,string accountState,params string[] arrayReasons) {
			return new JsonObject { ["CardTransactionNum"]=num,["Reference"]="OP"+num,["Kind"]="Sale",["Source"]="PayConnect",["ClinicNum"]=0,["PatNum"]=patient.PatNum,["Amount"]=50,["State"]=state,
				["AccountState"]=accountState,["UserNum"]=1,["DateTimeStarted"]=DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"),["ComputerName"]="DESK-2",["CardLast4"]="1111",
				["ActionReasons"]=new JsonArray(arrayReasons.Select(x => (JsonNode?)x).ToArray()) };
		}

		private static void ServeList(LedgerApiKit kit,params JsonObject[] arrayTransactions) {
			kit.Api.Documents["/cardtransactions"]=new JsonObject { ["Items"]=new JsonArray(arrayTransactions),["ActionCount"]=arrayTransactions.Count(x => x["ActionReasons"]!.AsArray().Count>0) };
			foreach(JsonObject jsonObject in arrayTransactions) {
				kit.Api.Documents["/cardtransactions/"+jsonObject["CardTransactionNum"]]=jsonObject.DeepClone().AsObject();
			}
		}

		private static string GetBox(Form form) {
			return LedgerWindowRig.Get<RichTextBox>(form,"textBox").Text;
		}

		///<summary>It opens on what has to be settled. One person's word is enough, asked once more when it is that the card was not charged.</summary>
		[TestMethod]
		public void CardTransactions_SettlesOneThatNobodyKnows() {
			foreach(bool isCharged in new[] { true,false }) {
				Patient patient=BPayDb.CreatePatient("Settle");
				WithApi(kit => {
					ServeList(kit,MakeListed(12,patient,"InDoubt","Nothing","InDoubt"));
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormCardTransactions formCardTransactions=new FormCardTransactions();
						LedgerWindowRig.WithOpen(formCardTransactions,() => {
							StringAssert.StartsWith(GetBox(formCardTransactions),"Nobody knows whether this card was charged.");
							Assert.IsTrue(LedgerWindowRig.Get<Control>(formCardTransactions,"butSettle").Enabled);
							Assert.IsFalse(LedgerWindowRig.Get<Control>(formCardTransactions,"butOpenPayment").Enabled);
							Assert.AreEqual("To settle (1)",LedgerWindowRig.Get<OpenPmsDental.UI.TabPage>(formCardTransactions,"tabPageSettle").Text);
							LedgerWindowRig.Call(formCardTransactions,"butSettle_Click");
						});
					},text => text.Contains("shows no such charge?") ? DialogResult.Yes : (DialogResult?)null,form => {
						if(!(form is FormCardTransactionSettle)) {
							return false;
						}
						Assert.IsFalse(LedgerWindowRig.Get<Control>(form,"butSave").Enabled,"Nothing is chosen beforehand.");
						LedgerWindowRig.Get<RadioButton>(form,isCharged ? "radioAnswer1" : "radioAnswer2").Checked=true;
						if(isCharged) {
							LedgerWindowRig.Call(form,"butSave_Click");//without the number
							Assert.AreEqual(0,GetBodies(kit,"/Settle").Count);
							LedgerWindowRig.Get<Control>(form,"textNumber").Text="R-1001";
						}
						LedgerWindowRig.Call(form,"butSave_Click");
						Assert.AreEqual(DialogResult.OK,form.DialogResult);
						return true;
					});
					JsonObject body=GetBodies(kit,"/Settle").Single();
					Assert.AreEqual(isCharged ? "Charged" : "NotCharged",(string?)body["Action"],string.Join("\n",listMessages));
					Assert.AreEqual(isCharged ? "R-1001" : null,(string?)body["TransactionID"]);
					Assert.AreEqual(isCharged ? 0 : 1,listMessages.Count(x => x.Contains("shows no such charge?")));
				});
			}
		}

		///<summary>An approval that is not on the account: the patient's payment of that amount is offered. When the server no longer has what the payment was for, the window says what to do and stays open.
		///</summary>
		[TestMethod]
		public void CardTransactions_LinksThePaymentThatStaffEntered() {
			Patient patient=BPayDb.CreatePatient("Link");
			long payNum=OpenPmsDentalBusiness.Crud.PaymentCrud.Insert(new Payment { PatNum=patient.PatNum,PayAmt=50,PayDate=DateTime.Today,PayType=_payType });
			WithApi(kit => {
				ServeList(kit,MakeListed(12,patient,"Approved","NeedsPerson","NeedsPerson"));
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormCardTransactions formCardTransactions=new FormCardTransactions();
					LedgerWindowRig.WithOpen(formCardTransactions,() => LedgerWindowRig.Call(formCardTransactions,"butSettle_Click"));
				},null,form => {
					if(!(form is FormCardTransactionSettle)) {
						return false;
					}
					LedgerWindowRig.Get<RadioButton>(form,"radioAnswer2").Checked=true;
					kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"card_transaction_state","What it was for is no longer kept.");
					LedgerWindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.None,form.DialogResult,"It stays open.");
					LedgerWindowRig.Get<RadioButton>(form,"radioAnswer1").Checked=true;
					LedgerWindowRig.Call(form,"butSave_Click");
					return true;
				});
				Assert.IsTrue(listMessages.Any(x => x.Contains("Enter the payment in the patient's account, without running the card.")),string.Join("\n",listMessages));
				JsonObject body=GetBodies(kit,"/Settle").Last();
				Assert.AreEqual("Link",(string?)body["Action"]);
				Assert.AreEqual(payNum,(long)body["PayNum"]!);
			});
		}

		///<summary>The payments that it may be cannot be read: that is said, and the question is not put beside an empty list, whose other answer would put the payment on the account once more.</summary>
		[TestMethod]
		public void CardTransactions_WithoutThePaymentsItMayBe_DoesNotAsk() {
			Patient patient=BPayDb.CreatePatient("LinkAway");
			OpenPmsDentalBusiness.Crud.PaymentCrud.Insert(new Payment { PatNum=patient.PatNum,PayAmt=50,PayDate=DateTime.Today,PayType=_payType });
			WithApi(kit => {
				ServeList(kit,MakeListed(12,patient,"Approved","NeedsPerson","NeedsPerson"));
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormCardTransactions formCardTransactions=new FormCardTransactions();
					LedgerWindowRig.WithOpen(formCardTransactions,() => {
						kit.Api.RefusalNextRead=new FakeSetupListsApi.Refusal(503,"database_unavailable","The database cannot be reached.");
						LedgerWindowRig.Call(formCardTransactions,"butSettle_Click");
					});
				},null,form => form is FormCardTransactionSettle,TimeSpan.FromSeconds(30));//nobody answers it here: a window that asks all the same stays open, and Run fails
				Assert.AreNotEqual(0,listMessages.Count,"It is said.");
				Assert.AreEqual(0,GetBodies(kit,"/Settle").Count);
			});
		}

		private static JsonObject MakeSave(long num,Patient patient,string operation="savePayment") {
			return new JsonObject { ["LedgerSaveNum"]=num,["Operation"]=operation,["State"]="Stopped",["UserNum"]=1,["DateTimeStarted"]=DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"),
				["PatNums"]=new JsonArray(patient.PatNum),["PatNum"]=patient.PatNum,["ClinicNum"]=0,["Amount"]=50,["StepsDone"]=new JsonArray(),["StepsMissing"]=new JsonArray("Payment","Splits"),["Resources"]=new JsonArray() };
		}

		///<summary>A save of the ledger that stopped: Finish it is asked back, because somebody has entered that payment since. The second question comes in the same window, with nothing chosen, and Open is there
		///now. The same one: the save is closed.</summary>
		[TestMethod]
		public void CardTransactions_SettlesAnUnfinishedSave() {
			Patient patient=BPayDb.CreatePatient("Unfinished");
			long payNum=OpenPmsDentalBusiness.Crud.PaymentCrud.Insert(new Payment { PatNum=patient.PatNum,PayAmt=50,PayDate=DateTime.Today,PayType=_payType });
			WithApi(kit => {
				ServeList(kit);
				kit.Api.Documents["/cardtransactions"]["UnfinishedSaveCount"]=1;
				kit.Api.Documents["/ledgersaves"]=new JsonObject { ["Items"]=new JsonArray(MakeSave(33,patient)) };
				bool isAsked=false;
				kit.Api.Serve(ApiOperations.SettleLedgerSave,call => {
					if(!isAsked) {
						isAsked=true;
						throw new FakeSetupListsApi.Refusal(409,"entered_since","Another one was entered since.",x => { x["Resource"]="/payments/"+payNum; x["LedgerSaveNum"]=33; });
					}
					kit.Api.Documents["/cardtransactions"]["UnfinishedSaveCount"]=0;
					JsonObject jsonObject=MakeSave(33,patient);
					jsonObject["State"]="Closed";
					return jsonObject;
				});
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormCardTransactions formCardTransactions=new FormCardTransactions { LedgerSaveNumShown=33 };
					LedgerWindowRig.WithOpen(formCardTransactions,() => {
						StringAssert.StartsWith(GetBox(formCardTransactions),"This payment was not saved.");
						Assert.AreEqual("To settle (1)",LedgerWindowRig.Get<OpenPmsDental.UI.TabPage>(formCardTransactions,"tabPageSettle").Text);
						LedgerWindowRig.Call(formCardTransactions,"butSettle_Click");
						Assert.AreEqual("Nothing has to be settled.",GetBox(formCardTransactions));
					});
				},null,form => {
					if(!(form is FormCardTransactionSettle)) {
						return false;
					}
					Control butOpen=LedgerWindowRig.Get<Control>(form,"butOpen");
					Assert.IsFalse(LedgerWindowRig.Get<Control>(form,"butSave").Enabled,"Nothing is chosen beforehand.");
					Assert.IsFalse(butOpen.Visible);
					LedgerWindowRig.Get<RadioButton>(form,"radioAnswer1").Checked=true;
					LedgerWindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.None,form.DialogResult,"The next question.");
					Assert.AreEqual("Is it the same payment, or are there two?",LedgerWindowRig.Get<Control>(form,"labelQuestion").Text);
					StringAssert.Contains(LedgerWindowRig.Get<RichTextBox>(form,"textFacts").Text,50.ToString("c"));
					Assert.IsTrue(butOpen.Visible);
					Assert.IsFalse(LedgerWindowRig.Get<Control>(form,"butSave").Enabled);
					LedgerWindowRig.Get<RadioButton>(form,"radioAnswer1").Checked=true;
					LedgerWindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,form.DialogResult);
					return true;
				});
				CollectionAssert.AreEqual(new[] { "Finish","Close" },GetBodies(kit,"/Settle").Select(x => (string?)x["Action"]).ToArray());
				Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
			});
		}

		///<summary>Opened for a save that stopped a moment ago and that the API doesn't list yet: the window doesn't say what became of it, reads the list again by itself after a minute, and is on the row
		///then. One that is never listed: after a few times it stops and says what may be.</summary>
		[TestMethod]
		public void CardTransactions_OpenedForASaveThatIsNotListedYet_LooksAgain() {
			Patient patient=BPayDb.CreatePatient("NotYet");
			foreach(bool isListedLater in new[] { true,false }) {
				WithApi(kit => {
					ServeList(kit);
					kit.Api.Documents["/ledgersaves"]=new JsonObject { ["Items"]=new JsonArray() };
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormCardTransactions formCardTransactions=new FormCardTransactions { LedgerSaveNumShown=33 };
						LedgerWindowRig.WithOpen(formCardTransactions,() => {
							StringAssert.Contains(GetBox(formCardTransactions),"It can take a minute until it is listed.");
							LedgerWindowRig.Call(formCardTransactions,"timerLook_Tick");
							StringAssert.Contains(GetBox(formCardTransactions),"It can take a minute until it is listed.");
							if(isListedLater) {
								kit.Api.Documents["/cardtransactions"]["UnfinishedSaveCount"]=2;
								kit.Api.Documents["/ledgersaves"]=new JsonObject { ["Items"]=new JsonArray(MakeSave(34,patient,"createAdjustment"),MakeSave(33,patient)) };
							}
							LedgerWindowRig.Call(formCardTransactions,"timerLook_Tick");
							if(isListedLater) {
								StringAssert.StartsWith(GetBox(formCardTransactions),"This payment was not saved.");
								Assert.IsTrue(LedgerWindowRig.Get<Control>(formCardTransactions,"butSettle").Enabled);
								return;
							}
							LedgerWindowRig.Call(formCardTransactions,"timerLook_Tick");
							StringAssert.Contains(GetBox(formCardTransactions),"Look at the patient's account.");
							Assert.IsFalse(LedgerWindowRig.Get<Timer>(formCardTransactions,"_timerLook").Enabled,"It doesn't ask the server for ever.");
						});
					});
					Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
				});
			}
		}

		///<summary>Opened from the menu right after a save had failed: a minute later the save is there and counted, without anybody pressing Refresh, and the row that was selected still is.</summary>
		[TestMethod]
		public void CardTransactions_ReadsTheListAgainAfterAMinute() {
			Patient patient=BPayDb.CreatePatient("Minute");
			WithApi(kit => {
				ServeList(kit,MakeListed(12,patient,"InDoubt","Nothing","InDoubt"));
				LedgerWindowRig.Run(() => {
					FormCardTransactions formCardTransactions=new FormCardTransactions();
					LedgerWindowRig.WithOpen(formCardTransactions,() => {
						kit.Api.Documents["/cardtransactions"]["UnfinishedSaveCount"]=1;
						kit.Api.Documents["/ledgersaves"]=new JsonObject { ["Items"]=new JsonArray(MakeSave(33,patient)) };
						LedgerWindowRig.Call(formCardTransactions,"timerLook_Tick");
						Assert.AreEqual("To settle (2)",LedgerWindowRig.Get<OpenPmsDental.UI.TabPage>(formCardTransactions,"tabPageSettle").Text);
						StringAssert.StartsWith(GetBox(formCardTransactions),"Nobody knows whether this card was charged.");
						Assert.IsFalse(LedgerWindowRig.Get<Timer>(formCardTransactions,"_timerLook").Enabled,"Once is enough.");
					});
				});
			});
		}

		///<summary>A recurring charge that was moved to another clinic since the list was read: the settle window says so and closes, and the list is read again.</summary>
		[TestMethod]
		public void CardTransactions_ARecurringChargeThatIsGone_ReadsTheListAgain() {
			Patient patient=BPayDb.CreatePatient("Gone");
			WithApi(kit => {
				ServeList(kit);
				kit.Api.Documents["/cardtransactions"]["ActionCount"]=1;
				kit.Api.Documents["/cardtransactions"]["RecurringChargesInDoubt"]=new JsonArray(new JsonObject { ["RecurringChargeNum"]=901,["CreditCardNum"]=8,["PatNum"]=patient.PatNum,["ClinicNum"]=0,
					["Reference"]="RC901",["ChargeAmt"]=85,["DateTimeCharge"]="2026-12-24T21:00:00-08:00",["DetailsUnreadable"]=true });
				kit.Api.Serve(ApiOperations.ResolveRecurringChargeInDoubt,call => {
					ServeList(kit);
					throw new FakeSetupListsApi.Refusal(404,"not_found","Not found");
				});
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormCardTransactions formCardTransactions=new FormCardTransactions();
					LedgerWindowRig.WithOpen(formCardTransactions,() => {
						StringAssert.Contains(GetBox(formCardTransactions),"can't read the details");
						LedgerWindowRig.Call(formCardTransactions,"butSettle_Click");
						Assert.AreEqual("Nothing has to be settled.",GetBox(formCardTransactions));
					});
				},text => text.Contains("shows no such charge?") ? DialogResult.Yes : (DialogResult?)null,form => {
					if(!(form is FormCardTransactionSettle)) {
						return false;
					}
					LedgerWindowRig.Get<RadioButton>(form,"radioAnswer2").Checked=true;
					LedgerWindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,form.DialogResult);
					return true;
				});
				StringAssert.Contains(listMessages.Last(),"This charge isn't in your clinics any more");
			});
		}

		///<summary>An alert names a card payment's save: it opens on that transaction's row, which is the only one.</summary>
		[TestMethod]
		public void CardTransactions_OpenedForACardPaymentsSave_ShowsTheTransaction() {
			Patient patient=BPayDb.CreatePatient("CardSave");
			WithApi(kit => {
				JsonObject jsonObject=MakeListed(12,patient,"Approved","Unfinished","Unfinished");
				jsonObject["LedgerSaveNum"]=33;
				ServeList(kit,jsonObject);
				kit.Api.Documents["/cardtransactions"]["UnfinishedSaveCount"]=1;
				kit.Api.Documents["/ledgersaves"]=new JsonObject { ["Items"]=new JsonArray(MakeSave(33,patient,"recordCardTransactionResult")) };
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormCardTransactions formCardTransactions=new FormCardTransactions { LedgerSaveNumShown=33 };
					LedgerWindowRig.WithOpen(formCardTransactions,() => {
						StringAssert.StartsWith(GetBox(formCardTransactions),"It is on the account in part only");
						Assert.AreEqual("To settle (1)",LedgerWindowRig.Get<OpenPmsDental.UI.TabPage>(formCardTransactions,"tabPageSettle").Text);
					});
				});
				Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
			});
		}

		///<summary>Nothing to settle: it opens on today's. Opened for a row that was settled since, it shows that one on its day.</summary>
		[TestMethod]
		public void CardTransactions_OpensOnWhatIsAskedFor() {
			Patient patient=BPayDb.CreatePatient("Open");
			WithApi(kit => {
				ServeList(kit,MakeListed(12,patient,"Declined","Nothing"));
				LedgerWindowRig.Run(() => {
					FormCardTransactions formCardTransactions=new FormCardTransactions { CardTransactionNumShown=12 };
					LedgerWindowRig.WithOpen(formCardTransactions,() => StringAssert.StartsWith(GetBox(formCardTransactions),"The card company declined this."));
				});
				ServeList(kit);
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormCardTransactions formCardTransactions=new FormCardTransactions();
					LedgerWindowRig.WithOpen(formCardTransactions,() => {
						string box=GetBox(formCardTransactions);//the patient portal's payments of the other tests may be there
						Assert.IsTrue(box=="No card transactions." || box=="Select a row to see what happened.",box);
						Assert.IsTrue(LedgerWindowRig.Get<Control>(formCardTransactions,"comboStatus").Enabled,"All.");
					});
				});
				Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
			});
		}

		///<summary>The API can't be reached: the window says so, and has what this computer keeps, which it sends again when Send Now is pressed.</summary>
		[TestMethod]
		public void CardTransactions_WithoutTheApi_HasWhatThisComputerKeeps() {
			Patient patient=BPayDb.CreatePatient("Kept");
			WithApi(kit => {
				CardResultsKept.Keep(new CardRun(new CardStart(CardKinds.Sale,CreditCardSource.PayConnect,0,50) { PatNum=patient.PatNum },12,"OP12",""),
					new CardOutcome(CardOutcome.Approved) { TransactionID="R-1001",Amount=50 });
				LedgerWindowRig.Run(() => {
					FormCardTransactions formCardTransactions=new FormCardTransactions();
					kit.Api.Documents.Remove("/cardtransactions");//the list can't be read
					LedgerWindowRig.WithOpen(formCardTransactions,() => {
						StringAssert.StartsWith(GetBox(formCardTransactions),"This computer has the card company's answer");
						Assert.IsTrue(LedgerWindowRig.Get<Control>(formCardTransactions,"panelKept").Visible);
						Assert.IsFalse(LedgerWindowRig.Get<Control>(formCardTransactions,"butSettle").Enabled,"The answer is known.");
						Assert.AreEqual("To settle",LedgerWindowRig.Get<OpenPmsDental.UI.TabPage>(formCardTransactions,"tabPageSettle").Text,"No count that nobody knows.");
						ServeList(kit,MakeListed(12,patient,"InDoubt","Nothing","InDoubt"));
						LedgerWindowRig.Call(formCardTransactions,"butSendNow_Click");
						Assert.AreEqual(0,CardResultsKept.GetCount(),string.Join("\n",GetRequests(kit).Concat(kit.ListLog)));
						Assert.IsFalse(LedgerWindowRig.Get<Control>(formCardTransactions,"panelKept").Visible);
					});
				});
				Assert.AreEqual(0,CardResultsKept.GetCount());
				Assert.AreEqual("R-1001",(string?)GetBodies(kit,"/Result").Single()["TransactionID"]);
			});
		}
	}
}
