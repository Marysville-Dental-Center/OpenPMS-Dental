// The card windows (docs/specs/api-card-windows.md): Edit Payment while the OpenPMS API runs a card at a terminal or on the card company's page, against the fake API: what it takes in, and that it saves
// nothing of its own once it has left one to the server. The card companies' stand-in must not hear of any of them. Synthetic data on a scratch database.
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
		///<summary>As WithServer, with an API that also runs what a window waits for. actionWait: null waits to the end.</summary>
		private void WithWaits(Action<LedgerApiKit> action,Action<CardWait>? actionWait=null) {
			WithServer(kit => {
				CardWait.FuncIsOfferedOverride=() => true;
				CardWaitL.ActionWaitOverride=actionWait??(x => Assert.IsTrue(x.Watch(null,() => { }).Wait(TimeSpan.FromSeconds(30))));
				CardPageL.FuncShowOverride=x => EdgeExpressPayPageEnd.Returned;
				kit.Api.Serve(ApiOperations.LeaveCardTransaction,call => kit.Api.Documents["/cardtransactions/"+call.Values[0]].DeepClone());
				try {
					action(kit);
				}
				finally {
					CardWait.FuncIsOfferedOverride=null;
					CardWaitL.ActionWaitOverride=null;
					CardPageL.FuncShowOverride=null;
				}
			});
		}

		private static JsonObject MakePage() {
			return new JsonObject { ["Url"]="https://pay.example.com/form/synthetic-page-3",["ReturnUrl"]="https://pay.example.com/return",["DateTimeEnds"]=DateTimeOffset.UtcNow.AddMinutes(10).ToString("O"),
				["IsTestGateway"]=false };
		}

		///<summary>The server goes on: Edit Payment closes by itself and saves nothing, or the payment would be there twice.</summary>
		[TestMethod]
		public void Wait_LeftAtTheTerminal_ThePaymentWindowClosesWithoutASave() {
			Patient patient=BPayDb.CreatePatient("WaitLeft");
			BPayDb.CreateProcedure(patient,ProcStat.C,200);
			WithWaits(kit => {
				kit.EndOfRun="Sent";
				bool isOpen=true;
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,MakeUnstored(patient));
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
						Assert.AreEqual(true,LedgerWindowRig.Call(formPayment,"StartCard",CardKinds.Sale,CreditCardSource.MeetInTheCloudTerminal,50m,"T-1",null,null,null,null,true,false));
						CardServerEnd cardServerEnd=(CardServerEnd)LedgerWindowRig.Call(formPayment,"RunCardByServer",formPayment)!;
						Assert.IsTrue(cardServerEnd.IsLeft);
						Application.DoEvents();
						isOpen=!formPayment.IsDisposed && formPayment.Visible;
					});
				});
				string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
				Assert.IsFalse(isOpen,messages);
				Assert.AreEqual(1,listMessages.Count,messages);
				StringAssert.Contains(listMessages[0],"Don't enter it yourself",messages);
				JsonObject body=GetBodies(kit,"/Start").Single();
				Assert.AreEqual("true true T-1",body["CanRun"]!.ToJsonString()+" "+body["CanWait"]!.ToJsonString()+" "+body["TerminalID"],messages);
				Assert.AreEqual(0,kit.GetPayments().Count,messages);
				AssertNothingInTheDatabase(patient,messages);
			},x => Assert.IsTrue(x.TryLeave(CardLeave.StoppedWaiting,isVoid:false,out _)));
		}

		///<summary>Global Payments V1 on the web: a sale and an authorization on its page, a return and a force without one. The payment, the note and the receipt are the server's.</summary>
		[TestMethod]
		public void Wait_GlobalPaymentsV1_IsTheApisPayment() {
			foreach((EdgeExpressTransType edgeExpressTransType,string kind,decimal amount) in new[] { (EdgeExpressTransType.CreditSale,"Sale",50m),(EdgeExpressTransType.CreditReturn,"Refund",-50m),
				(EdgeExpressTransType.CreditOnlineCapture,"Force",50m) })
			{
				Patient patient=BPayDb.CreatePatient("WaitV1");
				BPayDb.CreateProcedure(patient,ProcStat.C,200);
				WithWaits(kit => {
					bool isPage=edgeExpressTransType==EdgeExpressTransType.CreditSale;
					kit.PageOfRun=isPage ? MakePage() : null;
					string note="";
					string textAmount="";
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormPayment formPayment=Open(patient,MakeUnstored(patient));
						LedgerWindowRig.WithOpen(formPayment,() => {
							LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text=amount.ToString("F2");
							LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionCNP",edgeExpressTransType,50d,false,"",isPage ? "" : "T1000",0d);
							note=LedgerWindowRig.Get<Control>(formPayment,"textNote").Text;
							textAmount=LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text;
							formPayment.DialogResult=DialogResult.OK;
						});
					});
					string messages=kind+"\n"+string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					JsonObject body=GetBodies(kit,"/Start").Single();
					Assert.AreEqual(kind+" EdgeExpressCNP true",body["Kind"]+" "+body["Source"]+" "+body["CanWait"]?.ToJsonString(),messages);
					Assert.AreEqual(isPage ? "" : "T1000",(string?)body["OriginalTransactionID"]??"",messages);
					StringAssert.Contains(note,LedgerApiKit.NoteOfServer,messages);
					Assert.AreEqual(amount.ToString("F2"),textAmount,messages);
					CollectionAssert.AreEqual(new List<decimal> { amount },GetAmounts(kit),messages);
					AssertNothingInTheDatabase(patient,messages);
				});
			}
		}

		///<summary>Global Payments V1: the terminal didn't void what was charged on it, and the company refuses the void of the server too. Staff read that the terminal can still do it.</summary>
		[TestMethod]
		public void Wait_GlobalPaymentsV1_ARefusedVoidOfTheTerminalsCharge_SaysWhereItCanBeVoided() {
			Patient patient=BPayDb.CreatePatient("WaitV1Void");
			BPayDb.CreateProcedure(patient,ProcStat.C,200);
			WithWaits(kit => {
				kit.EndOfRun="Declined";
				kit.ResultCode="Declined";
				List<string> listMessages=LedgerWindowRig.Run(() => {
					Payment payment=MakeUnstored(patient);
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
						Payment paymentShown=LedgerWindowRig.Get<Payment>(formPayment,"_payment");
						paymentShown.PayAmt=50;
						paymentShown.PaymentSource=CreditCardSource.EdgeExpressRCM;
						LedgerWindowRig.Call(formPayment,"VoidAtServerAfterTerminal","T1000",false);
						formPayment.DialogResult=DialogResult.OK;
					});
				});
				string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
				JsonObject body=GetBodies(kit,"/Start").Single();
				Assert.AreEqual("Void EdgeExpressCNP T1000",body["Kind"]+" "+body["Source"]+" "+body["OriginalTransactionID"],messages);
				Assert.AreEqual(1,listMessages.Count(x => x.Contains("The charge still stands. Void it at the terminal.")),messages);
				Assert.AreEqual(0,kit.GetPayments().Count,messages);
				AssertNothingInTheDatabase(patient,messages);
			});
		}

		///<summary>PayConnect at a terminal, and with a saved card. After a decline its window stays open for another try, and nothing is entered.</summary>
		[TestMethod]
		public void Wait_PayConnect_IsTheApisPayment_AndADeclineIsNone() {
			SetUpPayConnect();
			SetProp(ProgramName.PayConnect,"TerminalProcessingEnabled","1");
			SetProp(ProgramName.PayConnect,PayConnect.ProgramProperties.DefaultProcessingMethod,"1");
			Cache.Refresh(InvalidType.Programs);
			PayTerminal payTerminal=new PayTerminal { Name="Front",TerminalID="T-7",ClinicNum=0 };
			PayTerminals.Insert(payTerminal);
			try {
				foreach(string state in new[] { "Approved","Declined" }) {
					Patient patient=BPayDb.CreatePatient("WaitPc");
					BPayDb.CreateProcedure(patient,ProcStat.C,200);
					WithWaits(kit => {
						kit.EndOfRun=state;
						string note="";
						List<string> listMessages=LedgerWindowRig.Run(() => {
							FormPayment formPayment=Open(patient,MakeUnstored(patient));
							LedgerWindowRig.WithOpen(formPayment,() => {
								LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
								formPayment.MakePayConnectTransaction();
								note=LedgerWindowRig.Get<Control>(formPayment,"textNote").Text;
								formPayment.DialogResult=DialogResult.OK;
							});
						},null,form => {
							if(!(form is FormPayConnect2 formPayConnect2)) {
								return false;
							}
							LedgerWindowRig.Call(formPayConnect2,"butSave_Click",null,EventArgs.Empty);
							if(state=="Declined") {
								Assert.AreNotEqual(DialogResult.OK,formPayConnect2.DialogResult,"it stays open");
								formPayConnect2.DialogResult=DialogResult.Cancel;
							}
							return true;
						});
						string messages=state+"\n"+string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
						JsonObject body=GetBodies(kit,"/Start").First();
						Assert.AreEqual("Sale PayConnect T-7 true",body["Kind"]+" "+body["Source"]+" "+body["TerminalID"]+" "+body["CanWait"]?.ToJsonString(),messages);
						Assert.IsFalse(body.ContainsKey("CreditCardNum"),messages);
						if(state=="Approved") {
							StringAssert.Contains(note,LedgerApiKit.NoteOfServer,messages);
							CollectionAssert.AreEqual(new List<decimal> { 50m },GetAmounts(kit),messages);
						}
						else {
							Assert.AreEqual(1,listMessages.Count(x => x.Contains("refused it")),messages);
							Assert.AreEqual(0,kit.GetPayments().Count,messages);
						}
						AssertNothingInTheDatabase(patient,messages);
					});
				}
			}
			finally {
				PayTerminals.Delete(payTerminal.PayTerminalNum);
			}
		}

		///<summary>Kind, amount and "Save card" are chosen first: PayConnect's page opens with its button, no other box starts one, and they are locked while it is open.</summary>
		[TestMethod]
		public void Wait_PayConnectsPage_OpensOnlyWithItsButton() {
			SetUpPayConnect();
			Patient patient=BPayDb.CreatePatient("WaitPage");
			CardWait.FuncIsOfferedOverride=() => true;
			int countStarts=0;
			try {
				LedgerWindowRig.Run(() => {
					using FormPayConnect2 formPayConnect2=new FormPayConnect2(0,patient,null,50) { FuncGetCardWait=() => null,FuncStartCard=(kind,amount,terminalID) => {
						countStarts++;
						return false;
					} };
					LedgerWindowRig.WithOpen(formPayConnect2,() => {
						Control butRefresh=LedgerWindowRig.Get<Control>(formPayConnect2,"butRefresh");
						Assert.AreEqual("50.00",LedgerWindowRig.Get<Control>(formPayConnect2,"textAmount").Text,"as money");
						Assert.AreEqual("Open payment form True",butRefresh.Text+" "+butRefresh.Enabled);
						Assert.IsFalse(butRefresh.Bounds.IntersectsWith(LedgerWindowRig.Get<Control>(formPayConnect2,"butSave").Bounds),"beside Save, in the narrow window");
						LedgerWindowRig.Get<RadioButton>(formPayConnect2,"radioVoid").Checked=true;
						LedgerWindowRig.Get<RadioButton>(formPayConnect2,"radioSale").Checked=true;
						Assert.AreEqual(0,countStarts,"a changed box starts nothing");
						LedgerWindowRig.Call(formPayConnect2,"butRefresh_Click",null,EventArgs.Empty);
						Assert.AreEqual(1,countStarts);
						LedgerWindowRig.Call(formPayConnect2,"LockForPage",true);
						Assert.AreEqual("Close payment form",butRefresh.Text);
						Assert.IsFalse(LedgerWindowRig.Get<RadioButton>(formPayConnect2,"radioVoid").Enabled);
						LedgerWindowRig.Call(formPayConnect2,"LockForPage",false);
						Assert.IsTrue(LedgerWindowRig.Get<RadioButton>(formPayConnect2,"radioVoid").Enabled);
					});
				});
			}
			finally {
				CardWait.FuncIsOfferedOverride=null;
			}
		}
	}
}
