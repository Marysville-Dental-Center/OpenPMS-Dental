// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2; docs/port-notes/MA-ROUTE-LEDGER.md): the payment window's cards with the ledger saved through the OpenPMS API, against the fake API and the fake
// processors of CardChargeWindowTests.cs: the API knows of a transaction before the processor is asked; an approval is the API's payment, and is never lost; nothing is written to the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;
using VendorDirectTests;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		#region The rig
		///<summary>With the ledger's area on, against a fake API that serves payments and card transactions.</summary>
		private void WithApi(Action<LedgerApiKit> action) {
			Func<ApiArea,bool>? funcWas=ApiRouting.FuncIsRoutedOverride;
			CardResultsKept.FolderOverride=System.IO.Path.Combine(_folder,"kept");
			ApiTestKit.MakeCertificates();
			try {
				using LedgerApiKit kit=new LedgerApiKit(Security.CurUser);
				kit.ServePayments();
				kit.ServeCards();
				action(kit);
			}
			finally {
				ApiTestKit.AssemblyCleanup();
				CardResultsKept.FolderOverride=null;
				ApiRouting.FuncIsRoutedOverride=funcWas;
			}
		}

		///<summary>A new payment as the Account module makes it with the area on: it is not stored.</summary>
		private Payment MakeUnstored(Patient patient) {
			Payment payment=new Payment { PatNum=patient.PatNum,PayDate=DateTime.Today,DateEntry=DateTime.Today,PayType=_payType,PayNote="",CheckNum="",BankBranch="",Receipt="",ExternalId="" };
			Payments.InsertForWindow(payment);
			Assert.AreEqual(0,payment.PayNum);
			return payment;
		}

		private static List<string> GetRequests(LedgerApiKit kit) {
			return kit.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
		}

		private static List<JsonObject> GetBodies(LedgerApiKit kit,string path) {
			return kit.Server.GetRequests().Where(x => x.Body!="" && x.PathAndQuery.EndsWith(path,StringComparison.Ordinal)).Select(x => JsonNode.Parse(x.Body)!.AsObject()).ToList();
		}

		private static List<decimal> GetAmounts(LedgerApiKit kit) {
			return kit.GetPayments().Select(x => decimal.Parse(x["Payment"]!["PayAmt"]!.ToJsonString(),CultureInfo.InvariantCulture)).ToList();
		}

		///<summary>Nothing of a card with the area on goes to the database: no payment, no split, no card, no line of a card in the Audit Trail.</summary>
		private static void AssertNothingInTheDatabase(Patient patient,string message) {
			CollectionAssert.AreEqual(new List<double>(),Amounts(patient.PatNum),message);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM paysplit WHERE PatNum="+POut.Long(patient.PatNum)),message);
			Assert.AreEqual("",TerminalLog(patient.PatNum),message);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.PaymentCreate)+" AND PatNum="+POut.Long(patient.PatNum)),message);
			Assert.IsTrue(CreditCards.RefreshAll(patient.PatNum).Count<=1,message);
		}

		private void AnswerSales(Action? actionAsked=null) {
			_fakeHttpHandler.SetDefault((request,ct) => {
				if(request.Method!=HttpMethod.Get) {
					actionAsked?.Invoke();
				}
				return System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,request.RequestUri!.Host.Contains("paysimple") ? PAYSIMPLE_SALE
					: PayConnectJson(REF_NUM,request.Method==HttpMethod.Put ? "Voided" : "Processed")));
			});
		}

		private const string PAYSIMPLE_SALE="{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"OK\",\"HttpStatusCode\":200,\"PagingDetails\":null},\"Response\":{\"Id\":29124047,\"CustomerId\":1,"
			+"\"AccountId\":7300000001,\"ReferenceId\":0,\"Status\":\"Authorized\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\",\"ProviderAuthCode\":\"Approved\",\"Amount\":50.00,"
			+"\"OrderId\":null,\"PaymentDate\":\"2026-10-01T06:00:00Z\"}}";

		///<summary>Runs a sale of 50.00 from a new payment and what follows in the open window.</summary>
		private List<string> Sell(Patient patient,Action<FormPayment> actionCharge,Action<FormPayment> actionAfter,Action? actionAsked=null,Func<string,DialogResult?>? funcAnswer=null,
			Func<Form,bool>? funcDialog=null)
		{
			Payment payment=MakeUnstored(patient);
			AnswerSales(actionAsked);
			return WithRcm(() => {
				actionAsked?.Invoke();
				return RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T94'");
			},() => LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					actionCharge(formPayment);
					actionAfter(formPayment);
				});
			},funcAnswer,funcDialog??PressSaveOnAny));
		}
		#endregion The rig

		[TestMethod]
		public void Routed_ASaleOfEveryProcessor_IsStartedFirst_AndIsTheApisPayment() {
			foreach(string processor in new[] { "PayConnect","PaySimple","X-Charge","Global Payments V1" }) {
				Patient patient=BPayDb.CreatePatient("Routed");
				BPayDb.CreateProcedure(patient,ProcStat.C,200);
				Action<FormPayment> action=SetUpEveryProcessor(patient)[processor];
				WithApi(kit => {
					int countWhenAsked=-1;
					List<string> listMessages=Sell(patient,action,x => {
						Assert.AreEqual(1,kit.GetPayments().Count,processor+": recorded at once.");
						LedgerWindowRig.Call(x,"butSave_Click");
						Assert.AreEqual(DialogResult.OK,x.DialogResult,processor);
					},() => countWhenAsked=countWhenAsked<0 ? kit.Server.GetRequests().Count : countWhenAsked);
					string messages=processor+"\n"+string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					if(processor!="X-Charge") {//a program of its own: it can't be asked
						Assert.AreEqual(3,countWhenAsked,"Earlier approvals asked about, started and marked as sent before the processor is asked. "+messages);
					}
					JsonObject bodyStart=GetBodies(kit,"/Start").Single();
					Assert.AreEqual("Sale",(string?)bodyStart["Kind"],messages);
					Assert.AreEqual(50m,(decimal)bodyStart["Payment"]!["Splits"]!.AsArray().Sum(x => (decimal)x!["SplitAmt"]!),messages);
					JsonObject bodyResult=GetBodies(kit,"/Result").Single();
					Assert.AreEqual("Approved",(string?)bodyResult["Result"],messages);
					Assert.AreNotEqual("",(string?)bodyResult["TransactionID"]??"",messages);
					Assert.IsNotNull(GetBodies(kit,"/payments/Save").Single()["CardTransactionNum"],messages);
					CollectionAssert.AreEqual(new List<decimal> { 50m },GetAmounts(kit),messages);
					AssertNothingInTheDatabase(patient,messages);
				});
			}
		}

		///<summary>The money rule: the card was charged, and the API can't be reached. The window says so, keeps the answer, and Save records it; there is one payment.</summary>
		[TestMethod]
		public void Routed_AnApprovalTheApiDoesNotGet_IsRecordedLater_Once() {
			Patient patient=BPayDb.CreatePatient("Lost");
			Action<FormPayment> action=SetUpEveryProcessor(patient)["PayConnect"];
			WithApi(kit => {
				List<string> listMessages=Sell(patient,action,x => {
					Assert.AreEqual(1,CardResultsKept.GetCount(),"Kept on this computer.");
					LedgerWindowRig.Call(x,"butSave_Click");
					Assert.AreEqual(DialogResult.None,x.DialogResult,"Not saved while the API does not have it.");
					kit.Api.CountAnswersToLose=0;
					LedgerWindowRig.Call(x,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,x.DialogResult);
				},() => kit.Api.CountAnswersToLose=1000,text => text.Contains("Try to record it again now?") ? DialogResult.No : (DialogResult?)null);
				Assert.AreEqual(2,listMessages.Count(x => x.Contains("The card was charged. The payment is not recorded yet. Do not run the card again.")),string.Join("\n",listMessages));
				CollectionAssert.AreEqual(new List<decimal> { 50m },GetAmounts(kit));
				Assert.AreEqual(1,GetBodies(kit,"/Start").Count);
				Assert.AreEqual(1,kit.Server.GetRequests().Where(x => x.PathAndQuery.EndsWith("/Result",StringComparison.Ordinal)).Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count(),"One save.");
				Assert.AreEqual(0,CardResultsKept.GetCount());
				AssertNothingInTheDatabase(patient,"");
			});
		}

		///<summary>The window closes without a void: there is nothing recorded to void. This computer keeps the answer.</summary>
		[TestMethod]
		public void Routed_ClosingWithAnApprovalTheApiDoesNotHave_KeepsIt_AndVoidsNothing() {
			Patient patient=BPayDb.CreatePatient("Close");
			Action<FormPayment> action=SetUpEveryProcessor(patient)["PayConnect"];
			WithApi(kit => {
				List<string> listMessages=Sell(patient,action,x => x.Close(),() => kit.Api.CountAnswersToLose=1000,
					text => text.Contains("Try to record it again now?") ? DialogResult.No : text.Contains("Close this window?") ? DialogResult.Yes : (DialogResult?)null);
				Assert.IsTrue(listMessages.Any(x => x.Contains("This computer keeps it")),string.Join("\n",listMessages));
				Assert.AreEqual(1,CardResultsKept.GetCount());
				Assert.AreEqual(0,_fakeHttpHandler.Requests.Count(x => x.Method==HttpMethod.Put),"Nothing is voided.");
				kit.Api.CountAnswersToLose=0;
				Assert.AreEqual(0,CardResultsKept.SendAll());
				CollectionAssert.AreEqual(new List<decimal> { 50m },GetAmounts(kit));
			});
		}

		[TestMethod]
		public void Routed_CancelAfterACharge_VoidsIt_AsATransactionOfItsOwn() {
			Patient patient=BPayDb.CreatePatient("Void");
			Action<FormPayment> action=SetUpEveryProcessor(patient)["PayConnect"];
			WithApi(kit => {
				List<string> listMessages=Sell(patient,action,x => x.Close(),null,text => text.Contains("This will void the transaction") ? DialogResult.Yes : (DialogResult?)null);
				string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
				List<JsonObject> listStarts=GetBodies(kit,"/Start");
				CollectionAssert.AreEqual(new[] { "Sale","Void" },listStarts.Select(x => (string?)x["Kind"]).ToArray(),messages);
				Assert.IsNotNull(listStarts[1]["OriginalTransactionNum"],messages);
				Assert.AreEqual(50m,(decimal)listStarts[1]["Amount"]!,messages);
				CollectionAssert.AreEqual(new List<decimal> { 50m,-50m },GetAmounts(kit),messages);
				StringAssert.Contains(_fakeHttpHandler.Requests.Single(x => x.RequestUri.AbsolutePath.EndsWith("/voids")).Body,REF_NUM);
				AssertNothingInTheDatabase(patient,messages);
			});
		}

		private static bool IsVoidAsked(string text) => text.Contains("This will void the transaction");
		private static bool IsClosingAsked(string text) => text.Contains("Close the window with the card charged?");

		///<summary>With the server away, or a payment that a colleague has changed or deleted, nothing can be voided here. Nobody could leave the window: neither with Yes to the void nor with No. Now it is asked, in so many words, and the charge and its payment stay as they
		///are; whoever stays voids it once the server is back, one time.</summary>
		[TestMethod]
		[DataRow(503,false)]
		[DataRow(503,true)]
		[DataRow(412,false)]
		[DataRow(404,false)]
		public void Routed_ClosingAfterACharge_ThatCannotBeSaved_CanBeLeft_WithTheCardCharged(int status,bool isServerBack) {
			Patient patient=BPayDb.CreatePatient("Away");
			Action<FormPayment> action=SetUpEveryProcessor(patient)["PayConnect"];
			WithApi(kit => {
				bool isLeaving=false;
				List<string> listMessages=Sell(patient,action,x => {
					Func<OpenPmsApi.Tests.RecordedRequest,FakeRawAnswer?>? funcRaw=kit.Server.FuncRaw;
					kit.Server.FuncRaw=y => new FakeRawAnswer { Status=status,ContentType="application/problem+json",
						Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now\",\"status\":"+status+"}") };
					x.Close();
					Assert.AreEqual(DialogResult.None,x.DialogResult,"No goes back.");
					Assert.IsTrue(x.Visible);
					isLeaving=!isServerBack;
					if(isServerBack) {
						kit.Server.FuncRaw=funcRaw;
					}
					x.Close();
					Assert.IsFalse(x.Visible);
					Assert.AreEqual(isServerBack ? DialogResult.Cancel : DialogResult.OK,x.DialogResult);
				},null,text => IsVoidAsked(text) || text.Contains("Close the window all the same?") ? DialogResult.Yes : IsClosingAsked(text) ? (isLeaving ? DialogResult.Yes : DialogResult.No) : (DialogResult?)null);
				string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
				Assert.AreEqual(isServerBack ? 1 : 2,listMessages.Count(IsClosingAsked),messages);
				StringAssert.Contains(listMessages.First(IsClosingAsked),status==404 ? "It stays charged, and its payment is no longer on the account." : "It stays charged, and the payment of $50.00 stays on the account.");
				CollectionAssert.AreEqual(isServerBack ? new List<decimal> { 50m,-50m } : new List<decimal> { 50m },GetAmounts(kit),messages);
				Assert.AreEqual(isServerBack ? 1 : 0,_fakeHttpHandler.Requests.Count(x => x.RequestUri.AbsolutePath.EndsWith("/voids")),messages);
				AssertNothingInTheDatabase(patient,messages);
			});
		}

		///<summary>The splits are read before the question about the void. When that was refused, the window closed on "Yes" to a general question, and nobody read that the card stays charged.</summary>
		[TestMethod]
		public void Routed_ClosingAfterACharge_WhoseSplitsCannotBeRead_SaysThatTheCardStaysCharged() {
			Patient patient=BPayDb.CreatePatient("Splits");
			Action<FormPayment> action=SetUpEveryProcessor(patient)["PayConnect"];
			WithApi(kit => {
				bool isLeaving=false;
				Func<ApiArea,bool>? funcReadWas=ApiRouting.FuncIsReadRoutedOverride;
				List<string> listMessages=Sell(patient,action,x => {
					ApiRouting.FuncIsReadRoutedOverride=y => y==ApiArea.Ledger;
					try {
						kit.Server.FuncRaw=y => new FakeRawAnswer { Status=403,ContentType="application/problem+json",
							Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not allowed\",\"status\":403}") };
						x.Close();
						Assert.IsTrue(x.Visible,"No goes back.");
						isLeaving=true;
						x.Close();
						Assert.IsFalse(x.Visible);
						Assert.AreEqual(DialogResult.OK,x.DialogResult,"The payment is on the account.");
					}
					finally {
						ApiRouting.FuncIsReadRoutedOverride=funcReadWas;
					}
				},null,text => IsVoidAsked(text) || text.Contains("Close the window all the same?") ? DialogResult.Yes : IsClosingAsked(text) ? (isLeaving ? DialogResult.Yes : DialogResult.No) : (DialogResult?)null);
				string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
				Assert.AreEqual(2,listMessages.Count(IsClosingAsked),messages);
				StringAssert.Contains(listMessages.First(IsClosingAsked),"The card was not voided. It stays charged, and the payment of $50.00 stays on the account.");
				Assert.IsFalse(listMessages.Any(IsVoidAsked),messages);
				CollectionAssert.AreEqual(new List<decimal> { 50m },GetAmounts(kit),messages);
				Assert.AreEqual(0,_fakeHttpHandler.Requests.Count(x => x.RequestUri.AbsolutePath.EndsWith("/voids")),messages);
			});
		}

		///<summary>PayConnect, PaySimple and Global Payments V1 answer a void with the number of the charge here, as a company may: it is not sent as the void's own.</summary>
		[TestMethod]
		public void Routed_AVoid_NeverHasTheNumberOfItsCharge() {
			foreach(string processor in new[] { "PayConnect","PaySimple","Global Payments V1" }) {
				bool isGlobalPayments=processor=="Global Payments V1";
				Patient patient=BPayDb.CreatePatient("VoidNumber");
				Action<FormPayment> action=SetUpEveryProcessor(patient)[processor];
				WithApi(kit => {
					List<string> listMessages=Sell(patient,action,x => {
						if(processor=="PaySimple") {
							_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PAYSIMPLE_SALE.Replace("Authorized","Voided"))));
						}
						if(isGlobalPayments) {//The terminal's program, which voids, does not run here: its answer.
							Assert.AreEqual(true,LedgerWindowRig.Call(x,"StartCard",CardKinds.Void,CreditCardSource.EdgeExpressRCM,50m,"",null));
							LedgerWindowRig.Call(x,"AddNumberOriginal","T94");
							LedgerWindowRig.Call(x,"HandleVoidPaymentForFormClosing","RESULTMSG: Success\r\nTRANSACTIONID: T94\r\n","",false,50d,CreditCardSource.EdgeExpressRCM);
							return;
						}
						x.Close();
					},null,text => text.Contains("This will void the transaction") ? DialogResult.Yes : (DialogResult?)null);
					string messages=processor+"\n"+string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					List<JsonObject> listResults=GetBodies(kit,"/Result");
					Assert.AreEqual(2,listResults.Count,messages);
					Assert.AreNotEqual((string?)listResults[0]["Reference"],(string?)listResults[0]["TransactionID"],"The charge has the company's number. "+messages);
					Assert.AreEqual((string?)listResults[1]["Reference"],(string?)listResults[1]["TransactionID"],messages);
				});
			}
		}

		///<summary>Global Payments V2: the void has the number of its own answer, not the one of the payment it undoes; ours when the answer has none of its own.</summary>
		[TestMethod]
		public void Routed_AVoid_AtGlobalPaymentsV2_HasItsOwnNumber() {
			foreach(string numberVoid in new[] { "TRN_10","TRN_9" }) {
				Patient patient=BPayDb.CreatePatient("VoidV2");
				BPayDb.CreateProcedure(patient,ProcStat.C,200);
				WithApi(kit => {
					Payment payment=MakeUnstored(patient);
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormPayment formPayment=Open(patient,payment);
						LedgerWindowRig.WithOpen(formPayment,() => {
							LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
							void Run(GpV2TransType gpV2TransType,string kind,string number) {
								Assert.AreEqual(true,LedgerWindowRig.Call(formPayment,"StartCard",kind,CreditCardSource.MeetInTheCloudTerminal,50m,"",null));
								LedgerWindowRig.Call(formPayment,"ApplyGlobalPaymentsV2Result",new GlobalPaymentsV2Result { TransType=gpV2TransType,Outcome=GpV2Outcome.Approved,Amount=50m,TransactionId=number },
									"",false,new GlobalPaymentsV2Config());
							}
							Run(GpV2TransType.Sale,CardKinds.Sale,"TRN_9");
							Run(GpV2TransType.Void,CardKinds.Void,numberVoid);
						});
					});
					string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					List<JsonObject> listResults=GetBodies(kit,"/Result");
					Assert.AreEqual(2,listResults.Count,messages);
					Assert.AreEqual("TRN_9",(string?)listResults[0]["TransactionID"],messages);
					Assert.AreEqual(numberVoid=="TRN_10" ? "TRN_10" : (string?)listResults[1]["Reference"],(string?)listResults[1]["TransactionID"],messages);
				});
			}
		}

		[TestMethod]
		public void Routed_RefusedByTheApi_NoCardIsRun() {
			foreach(string processor in new[] { "PayConnect","PaySimple","X-Charge","Global Payments V1" }) {
				Patient patient=BPayDb.CreatePatient("Refused");
				Action<FormPayment> action=SetUpEveryProcessor(patient)[processor];
				WithApi(kit => {
					int countSent=0;
					kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"card_transaction_open","A transaction of this amount is still open.");
					List<string> listMessages=Sell(patient,action,x => { },() => countSent++);
					string messages=processor+"\n"+string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					Assert.IsTrue(listMessages.Any(x => x.Contains("A transaction of this amount is still open.") && x.Contains("The card was not run.")),messages);
					Assert.AreEqual(0,countSent,messages);
					Assert.IsFalse(System.IO.File.Exists(System.IO.Path.Combine(_folder,"ran.txt")),messages);
					Assert.AreEqual(0,kit.GetPayments().Count,messages);
				});
			}
		}

		///<summary>An approval of a day before has no payment: it is asked about first, as without the API, and Cancel runs no card. Nothing asked before.</summary>
		[TestMethod]
		public void Routed_AnEarlierApprovalWithoutAPayment_IsAskedAbout_BeforeACardIsRun() {
			foreach(string processor in new[] { "PayConnect","PaySimple","X-Charge","Global Payments V1" }) {
				Patient patient=BPayDb.CreatePatient("Earlier");
				Action<FormPayment> action=SetUpEveryProcessor(patient)[processor];
				WithApi(kit => {
					int countSent=0;
					kit.Api.Documents["/cardtransactions/OpenApprovals"]=new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["CardTransactionNum"]=12,["Reference"]="OP12",["Kind"]="Sale",
						["Source"]="PayConnect",["State"]="Approved",["AccountState"]="NeedsPerson",["PatNum"]=patient.PatNum,["ClinicNum"]=0,["Amount"]=50,["AmountApproved"]=50,["TransactionID"]="EARLIER-1",
						["ComputerName"]="WORKSTATION-1",["UserNum"]=7,["PayNum"]=null,["DateTimeStarted"]="2026-12-20T12:00:00Z",["DateTimeResult"]="2026-12-20T12:01:00Z" }) };
					List<string> listMessages=Sell(patient,action,x => { },() => countSent++,x => x.Contains("EARLIER-1") ? DialogResult.Cancel : (DialogResult?)null);
					string messages=processor+"\n"+string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					Assert.AreEqual(1,listMessages.Count(x => x.Contains("EARLIER-1")),messages);
					Assert.AreEqual(0,countSent,messages);
					Assert.IsFalse(System.IO.File.Exists(System.IO.Path.Combine(_folder,"ran.txt")),messages);
					Assert.AreEqual(0,GetBodies(kit,"/Start").Count,messages);
					Assert.AreEqual(0,kit.GetPayments().Count,messages);
				});
			}
		}

		[TestMethod]
		public void Routed_NoAnswer_IsNotKnown_AndMakesNoPayment() {
			Patient patient=BPayDb.CreatePatient("Unknown");
			SetUpPayConnect();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			WithApi(kit => {
				Payment payment=MakeUnstored(patient);
				_fakeHttpHandler.SetDefault((request,ct) => request.Method==HttpMethod.Post ? throw Lost() : System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,"[]")));
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
						formPayment.MakePayConnectTransaction();
					});
				},funcDialog:PressSaveOn<FormPayConnect2>);
				Assert.AreEqual("Unknown",(string?)GetBodies(kit,"/Result").Single()["Result"],string.Join("\n",listMessages));
				Assert.IsTrue(listMessages.Any(x => x.Contains("before you run the card again")),string.Join("\n",listMessages));
				Assert.AreEqual(0,kit.GetPayments().Count);
				AssertNothingInTheDatabase(patient,"");
			});
		}

		[TestMethod]
		public void Routed_Declined_IsInTheList_AndMakesNoPayment() {
			Patient patient=BPayDb.CreatePatient("Declined");
			SetUpPaySimple();
			CreateCard(patient,CreditCardSource.PaySimple,paySimpleToken:"7300000001");
			WithApi(kit => {
				Payment payment=MakeUnstored(patient);
				_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.Created,
					"{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"Created\",\"HttpStatusCode\":201,\"PagingDetails\":null},\"Response\":{\"Id\":29124043,\"CustomerId\":1,\"AccountId\":7300000001,"
					+"\"ReferenceId\":0,\"Status\":\"Failed\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\",\"ProviderAuthCode\":\"DECLINE\",\"Amount\":50.00,\"OrderId\":null,"
					+"\"PaymentDate\":\"2026-10-01T06:00:00Z\",\"FailureData\":{\"Code\":\"D5\",\"Description\":\"Insufficient funds (synthetic)\",\"MerchantActionText\":\"\",\"IsDecline\":true}}}")));
				LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
						formPayment.MakePaySimpleTransaction();
						LedgerWindowRig.Call(formPayment,"butSave_Click");
					});
				},YesWhenDeclined,PressSaveOn<FormPaySimple>);
				Assert.AreEqual("Declined",(string?)GetBodies(kit,"/Result").Single()["Result"]);
				Assert.AreEqual(0,kit.GetPayments().Count);
				AssertNothingInTheDatabase(patient,"");
			});
		}

		///<summary>A second card on a payment with an approved charge is a payment of its own, through the API too.</summary>
		[TestMethod]
		public void Routed_AnotherSale_IsAPaymentOfItsOwn() {
			Patient patient=BPayDb.CreatePatient("Another");
			BPayDb.CreateProcedure(patient,ProcStat.C,200);
			Action<FormPayment> action=SetUpEveryProcessor(patient)["Global Payments V1"];
			WithApi(kit => {
				List<string> listMessages=Sell(patient,action,x => {
					action(x);
					LedgerWindowRig.Call(x,"butSave_Click");
				});
				string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
				Assert.AreEqual(2,GetBodies(kit,"/Start").Count,messages);
				Assert.IsNull(GetBodies(kit,"/Start")[1]["Payment"]!["PayNum"],messages);
				CollectionAssert.AreEqual(new List<decimal> { 50m,50m },GetAmounts(kit),messages);
				Assert.IsTrue(listMessages.Any(x => x.Contains("the new one was saved as a payment of its own")),messages);
				AssertNothingInTheDatabase(patient,messages);
			});
		}

		///<summary>Add Refund for work that was not performed, given back to the card: the refund and its adjustments are recorded with the card company's answer.</summary>
		[TestMethod]
		public void Routed_ARefundToTheCard_SavesItsAdjustmentsOnce() {
			Patient patient=BPayDb.CreatePatient("Refund");
			SetUpPayConnect();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			WithApi(kit => {
				kit.StorePayment(new Payment { PayNum=71,PatNum=patient.PatNum,PayAmt=50,PayDate=DateTime.Today });
				kit.Api.Serve(ApiOperations.CreateAdjustments,call => new JsonObject { ["Items"]=new JsonArray(call.Body["Items"]!.AsArray()
					.Select(x => (JsonNode?)kit.Add<Adjustment>("adjustments",x!.AsObject()).DeepClone()).ToArray()) });
				Payment payment=MakeUnstored(patient);
				payment.PayAmt=-50;
				AnswerSales();
				DialogResult dialogResult=DialogResult.None;
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					formPayment.PayNumRefunded=71;
					formPayment.ListPaySplitsRefund=new List<PaySplit> { new PaySplit { PatNum=patient.PatNum,SplitAmt=-50,DatePay=DateTime.Today } };
					formPayment.ListAdjustmentsRefund=new List<Adjustment> { new Adjustment { PatNum=patient.PatNum,AdjDate=DateTime.Today,AdjAmt=-50 } };
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="-50.00";
						formPayment.MakePayConnectTransaction();
						LedgerWindowRig.Call(formPayment,"butSave_Click");
						dialogResult=formPayment.DialogResult;
					});
				},funcDialog:form => {
					if(!(form is FormPayConnect2)) {
						return false;
					}
					LedgerWindowRig.Get<RadioButton>(form,"radioRefund").Checked=true;
					LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=REF_NUM;
					return PressSaveOn<FormPayConnect2>(form);
				});
				string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
				Assert.AreEqual(DialogResult.OK,dialogResult,messages);
				JsonObject body=GetBodies(kit,"/Start").Single();
				Assert.AreEqual("Refund",(string?)body["Kind"],messages);
				Assert.AreEqual(71,(long)body["OriginalPayNum"]!,messages);
				Assert.AreEqual(-50m,(decimal)body["Adjustments"]![0]!["AdjAmt"]!,messages);
				Assert.AreEqual(1,GetBodies(kit,"/Result").Single()["AdjustmentNotes"]!.AsArray().Count,messages);
				Assert.AreEqual(0,GetRequests(kit).Count(x => x.StartsWith("POST /adjustments",StringComparison.Ordinal)),"Not once more. "+messages);
				Assert.IsFalse(GetRequests(kit).Any(x => x.EndsWith("/Refund",StringComparison.Ordinal)),messages);
				CollectionAssert.AreEquivalent(new List<decimal> { 50m,-50m },GetAmounts(kit),messages);
				AssertNothingInTheDatabase(patient,messages);
			});
		}

		///<summary>Each company gets our Reference as its order or invoice number, so that its list, ours and an alert name a transaction alike.</summary>
		[TestMethod]
		public void Routed_EveryCompanyGetsOurReference() {
			foreach(string processor in new[] { "PayConnect","PaySimple" }) {
				Patient patient=BPayDb.CreatePatient("Reference");
				Action<FormPayment> action=SetUpEveryProcessor(patient)[processor];
				WithApi(kit => {
					int countBefore=_fakeHttpHandler.Requests.Count;
					List<string> listMessages=Sell(patient,action,x => LedgerWindowRig.Call(x,"butSave_Click"));
					string reference=(string)GetBodies(kit,"/Result").Single()["Reference"]!;
					Assert.IsTrue(_fakeHttpHandler.Requests.Skip(countBefore).Any(x => (x.Body??"").Contains("\""+reference+"\"")),processor+" "+reference+"\n"+string.Join("\n",listMessages));
				});
			}
			string xml=EdgeExpress.CNP.BuildRequestXml(new OpenPmsDentalBusiness.WebTypes.Shared.XWeb.WebPaymentProperties(),EdgeExpressTransType.CreditVoid,new Patient { PatNum=5,FName="Pat",LName="Example" },50,"",false,"","T94",false,"",null,null,"OP904");
			StringAssert.Contains(xml,"<INVOICENO>OP904</INVOICENO>");
			xml=EdgeExpress.CNP.BuildRequestXml(new OpenPmsDentalBusiness.WebTypes.Shared.XWeb.WebPaymentProperties(),EdgeExpressTransType.CreditVoid,new Patient { PatNum=5,FName="Pat",LName="Example" },50,"",false,"","T94",false,"",null,null);
			StringAssert.Contains(xml,"<INVOICENO>PAT5</INVOICENO>","With the area off nothing changes.");
		}

		///<summary>X-Charge's adjustment changes the payment that the charge is on; on a payment without one it is not even started.</summary>
		[TestMethod]
		public void Routed_AnAdjustmentAtXCharge_ChangesItsPayment() {
			Patient patient=BPayDb.CreatePatient("Adjust");
			WithApi(kit => {
				LedgerWindowRig.Run(() => {
					using FormPayment formPayment=new FormPayment(patient,new Family(new List<Patient> { patient }),new Payment { PayNum=71,PatNum=patient.PatNum,PayAmt=50,PayDate=DateTime.Today,PayType=_payType },false);
					kit.StorePayment(new Payment { PayNum=71,PatNum=patient.PatNum,PayAmt=50,PayDate=DateTime.Today });
					LedgerWindowRig.Set(formPayment,"_paymentStored",new Payment { PayNum=71,PatNum=patient.PatNum,PayAmt=50,PayDate=DateTime.Today });
					LedgerWindowRig.Set(formPayment,"_listDefsPaymentType",Defs.GetDefsForCategory(DefCat.PaymentTypes,true));//as Load does
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="40.00";
					LedgerWindowRig.Get<Control>(formPayment,"textDate").Text=DateTime.Today.ToShortDateString();
					Assert.AreEqual(CardKinds.Adjust,typeof(FormPayment).GetMethod("GetXChargeKind",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!.Invoke(null,new object[] { 6 }));
					Assert.AreEqual(true,LedgerWindowRig.Call(formPayment,"StartCard",CardKinds.Adjust,CreditCardSource.XServer,40m,"",null,null,null));
				});
				JsonObject body=GetBodies(kit,"/Start").Single();
				Assert.AreEqual("Adjust",(string?)body["Kind"]);
				Assert.AreEqual(71,(long)body["Payment"]!["PayNum"]!);
				Assert.AreEqual(40m,(decimal)body["Amount"]!);
			});
		}

		///<summary>A void typed as a new payment, of a charge that no payment here has: the payment is the void, today, with the number that staff typed.</summary>
		[TestMethod]
		public void Routed_AVoidTypedAsANewPayment_IsThatPayment() {
			foreach(bool isRefundVoided in new[] { false,true }) {
				Patient patient=BPayDb.CreatePatient("VoidNew");
				SetUpPayConnect();
				CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
				WithApi(kit => {
					Payment payment=MakeUnstored(patient);
					AnswerSales();
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormPayment formPayment=Open(patient,payment);
						LedgerWindowRig.WithOpen(formPayment,() => {
							LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text=isRefundVoided ? "50.00" : "-50.00";
							formPayment.MakePayConnectTransaction();
						});
					},funcDialog:form => {
						if(!(form is FormPayConnect2)) {
							return false;
						}
						LedgerWindowRig.Get<RadioButton>(form,"radioVoid").Checked=true;
						LedgerWindowRig.Get<Control>(form,"textRefNumber").Text="77001";
						return PressSaveOn<FormPayConnect2>(form);
					});
					string messages=string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					JsonObject body=GetBodies(kit,"/Start").Single();
					Assert.AreEqual("Void",(string?)body["Kind"],messages);
					Assert.AreEqual("77001",(string?)body["OriginalTransactionID"],messages);
					Assert.AreEqual(50m,(decimal)body["Amount"]!,messages);
					Assert.AreEqual(isRefundVoided ? 50m : -50m,(decimal)body["Payment"]!["Splits"]![0]!["SplitAmt"]!,messages);
					Assert.AreEqual(DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),(string?)body["Payment"]!["PayDate"],messages);
					CollectionAssert.AreEqual(new List<decimal> { isRefundVoided ? 50m : -50m },GetAmounts(kit),messages);
					AssertNothingInTheDatabase(patient,messages);
				});
			}
		}

		///<summary>The number that Cancel voids: the card transaction's, then its web pages' rows, then the payment's own, and the note last. Two of them in one place: nothing is voided.</summary>
		[TestMethod]
		public void Routed_TheNumberToVoid_ComesFromTheFirstPlaceThatHasOne() {
			Patient patient=BPayDb.CreatePatient("VoidOrder");
			SetUpPayConnect();
			AnswerSales();
			WithApi(kit => {
				string numberOfNote="";
				string getNumber(string externalId,string note,params string[] arrayRows) {
					string number="";
					CardNumbersOfPayment.FuncGetOverride=x => arrayRows.ToList();
					try {
						LedgerWindowRig.Run(() => {
							using FormPayment formPayment=new FormPayment(patient,new Family(new List<Patient> { patient }),new Payment { PayNum=71,PatNum=patient.PatNum,PayAmt=50,ExternalId=externalId,PayNote=note,
								PaymentSource=CreditCardSource.PayConnect },false);
							LedgerWindowRig.Get<Control>(formPayment,"textNote").Text=note;
							object?[] arrayArgs={ null,null };
							bool isFound=(bool)typeof(FormPayment).GetMethod("TryGetNumberToVoid",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formPayment,arrayArgs)!;
							number=isFound ? (string)arrayArgs[0]! : "unclear";
							CardTransactionToVoid cardTransactionToVoid=(CardTransactionToVoid)arrayArgs[1]!;
							numberOfNote=cardTransactionToVoid.RefNum+cardTransactionToVoid.TransactionId;
						});
					}
					finally {
						CardNumbersOfPayment.FuncGetOverride=null;
					}
					return number;
				}
				kit.StorePayment(new Payment { PayNum=71,PatNum=patient.PatNum,PayAmt=50,PayDate=DateTime.Today });
				Assert.AreEqual("EXT-1",getNumber("EXT-1","Ref Number: 1\r\nRef Number: 2"));
				Assert.AreEqual("ROW-1",getNumber("EXT-1","Ref Number: 1","ROW-1"));
				Assert.AreEqual("unclear",getNumber("EXT-1","Ref Number: 1","ROW-1","ROW-2"));
				Assert.AreEqual("ROW-1",getNumber("","Ref Number: 1\r\nRef Number: 2","ROW-1"));
				Assert.AreEqual("unclear",getNumber("","Ref Number: 1","ROW-1","ROW-2"));
				Assert.AreEqual("",getNumber("","Ref Number: 1"),"The note's is taken as the note has it.");
				Assert.AreEqual("unclear",getNumber("","Ref Number: 1\r\nRef Number: 2"));
				//Older payments, saved again after somebody typed in their note: X-Charge, PayConnect and Global Payments V1's terminal.
				foreach(string note in new[] { "RESULT=SUCCESS\r\nTYPE=Purchase\r\nXCTRANSACTIONID=77001\r\nACCOUNT=XXXXXXXXXXXX1111\r\nAPPROVEDAMOUNT=50.00",
					"Transaction Type: SALE\r\nStatus: Approved\r\nAmount: $50.00\r\nAccount: XXXXXXXXXXXX1111\r\nRef Number: 77001",
					"TRANSACTIONTYPE: CreditSale\r\nRESULTMSG: Success\r\nAPPROVEDAMOUNT: 50.00\r\nTRANSACTIONID: 77001" })
				{
					string noteSaved=CardNote.WithoutCardNumbers("Card 4111 1111 1111 1111 on file\r\n"+note+"\r\nCalled 425-555-0123",note);
					Assert.IsFalse(noteSaved.Contains("4111 1111"),noteSaved);
					Assert.AreEqual("",getNumber("",noteSaved),note);
					Assert.AreEqual("77001",numberOfNote,note);
				}
				kit.Api.Documents["/cardtransactions/12"]=new JsonObject { ["CardTransactionNum"]=12,["Reference"]="OP12",["Kind"]="Sale",["Source"]="PayConnect",["ClinicNum"]=0,["PatNum"]=patient.PatNum,["Amount"]=50,
					["State"]="Approved",["AccountState"]="Written",["UserNum"]=1,["DateTimeStarted"]="2026-12-01T09:00:00-08:00",["PayNum"]=71,["TransactionID"]="CARD-1",["ComputerName"]="WS-EXAMPLE" };
				kit.GetWhole("payments",71)["CardTransactionNums"]=new JsonArray(12);
				Assert.AreEqual("CARD-1",getNumber("EXT-1","Ref Number: 1","ROW-1"));
				kit.Api.Documents["/cardtransactions/12"]["TransactionID"]="OP12";
				Assert.AreEqual("ROW-1",getNumber("EXT-1","Ref Number: 1","ROW-1"),"The company gave none: our Reference is not its number.");
				Assert.AreEqual("EXT-1",getNumber("EXT-1","Ref Number: 1"));
				kit.Api.Documents["/cardtransactions/12"]["TransactionID"]="CARD-1";
				kit.Api.Documents["/cardtransactions/13"]=kit.Api.Documents["/cardtransactions/12"].DeepClone().AsObject();
				kit.Api.Documents["/cardtransactions/13"]["CardTransactionNum"]=13;
				kit.Api.Documents["/cardtransactions/13"]["TransactionID"]="CARD-2";
				kit.GetWhole("payments",71)["CardTransactionNums"]=new JsonArray(12,13);
				Assert.AreEqual("unclear",getNumber("EXT-1","Ref Number: 1","ROW-1"),"Two charges on one payment.");
			});
		}

		///<summary>A save stopped before its payment was there, and the same user entered it again elsewhere. Staff are asked in this window, with nothing chosen; "the same one" saves nothing more, shows
		///the one that is there and closes; "two payments" saves this one too; no answer leaves the window open.</summary>
		[TestMethod]
		public void Routed_EnteredSince_IsAsked_AndTheSameOneIsShown() {
			foreach(string answer in new[] { "radioAnswer1","radioAnswer2","" }) {
				Patient patient=BPayDb.CreatePatient("Since");
				long payNumSince=OpenPmsDentalBusiness.Crud.PaymentCrud.Insert(new Payment { PatNum=patient.PatNum,PayAmt=75,PayDate=DateTime.Today,PayType=_payType });
				WithApi(kit => {
					kit.StorePayment(Payments.GetPayment(payNumSince));
					kit.Api.Serve(ApiOperations.SettleLedgerSave,call => new JsonObject { ["LedgerSaveNum"]=33,["Operation"]="savePayment",["UserNum"]=7,["State"]=(string?)call.Body["Action"]=="Close" ? "Closed" : "Finished",
						["DateTimeStarted"]="2026-12-01T09:00:00-08:00",["PatNums"]=new JsonArray(patient.PatNum),["StepsDone"]=new JsonArray(),["StepsMissing"]=new JsonArray(),["Resources"]=new JsonArray() });
					Payment payment=MakeUnstored(patient);
					string facts="";
					int countShown=0;
					DialogResult dialogResult=DialogResult.None;
					List<string> listMessages=LedgerWindowRig.Run(() => {
						FormPayment formPayment=Open(patient,payment);
						LedgerWindowRig.WithOpen(formPayment,() => {
							LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="75.00";
							kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"entered_since","Another one was entered since.",x => { x["Resource"]="/payments/"+payNumSince; x["LedgerSaveNum"]=33; });
							LedgerWindowRig.Call(formPayment,"butSave_Click");
							dialogResult=formPayment.DialogResult;
						});
					},text => text.Contains("Specify") || text.Contains("Continue") ? DialogResult.Yes : (DialogResult?)null,form => {
						if(form is FormPayment) {
							countShown++;
							return false;
						}
						if(!(form is FormCardTransactionSettle)) {
							return false;
						}
						facts=LedgerWindowRig.Get<Control>(form,"textFacts").Text;
						Assert.IsFalse(LedgerWindowRig.Get<Control>(form,"butSave").Enabled,"Nothing is chosen beforehand.");
						Assert.IsTrue(LedgerWindowRig.Get<Control>(form,"butOpen").Visible);
						if(answer=="") {
							return false;//its X
						}
						LedgerWindowRig.Get<RadioButton>(form,answer).Checked=true;
						LedgerWindowRig.Call(form,"butSave_Click");
						return true;
					});
					string messages=answer+"\n"+facts+"\n"+string.Join("\n",listMessages)+"\n"+string.Join("\n",GetRequests(kit));
					Assert.AreEqual(2,facts.Split(new[] { 75m.ToString("c",CultureInfo.GetCultureInfo("en-US")) },StringSplitOptions.None).Length-1,messages);
					Assert.AreEqual(answer=="" ? DialogResult.None : DialogResult.OK,dialogResult,messages);
					CollectionAssert.AreEqual(answer=="" ? new string[0] : new[] { answer=="radioAnswer1" ? "Close" : "Finish" },GetBodies(kit,"/Settle").Select(x => (string?)x["Action"]).ToArray(),messages);
					Assert.AreEqual(answer=="radioAnswer2" ? 2 : 1,GetBodies(kit,"/payments/Save").Count,messages);
					Assert.AreEqual(answer=="radioAnswer1" ? 1 : 0,countShown,messages);
					if(answer=="radioAnswer1") {
						Assert.AreEqual(payNumSince,payment.PayNum,"For whoever opened the window.");
					}
				});
			}
		}

		///<summary>The insurance payment's window: no patient, no payment, and the text for its note.</summary>
		[TestMethod]
		public void Routed_AnInsurersCard_MakesNoPayment() {
			SetUpXCharge("RESULT=SUCCESS","TYPE=Purchase","XCTRANSACTIONID=15042617","ACCOUNT=XXXXXXXXXXXX1111","EXPIRATION=1230","APPROVEDAMOUNT=73.25");
			WithApi(kit => {
				LedgerWindowRig.Run(() => {
					using FormPayment formPayment=new FormPayment(new Patient(),new Family(),new Payment(),false) { CarrierNameOfCard="Example Dental Plan" };
					StringAssert.Contains(formPayment.MakeXChargeTransaction(73.25)??"","15042617");
					Assert.AreEqual(("15042617",73.25m),(formPayment.ApprovalOfInsurer?.Number,formPayment.ApprovalOfInsurer?.Amount),"For the insurance payment's window.");
				});
				JsonObject body=GetBodies(kit,"/Start").Single();
				Assert.AreEqual("Example Dental Plan",(string?)body["ClaimPaymentCarrier"]);
				Assert.IsNull(body["PatNum"]);
				Assert.AreEqual("15042617",(string?)GetBodies(kit,"/Result").Single()["TransactionID"]);
				Assert.AreEqual(73.25m,(decimal)GetBodies(kit,"/Result").Single()["Amount"]!);
				Assert.AreEqual(0,kit.GetPayments().Count);
			});
		}

		///<summary>Bug 72: the void of an insurer's card at Global Payments V1's terminal stored a void payment that belonged to no patient. The insurance payment's note gets the text.</summary>
		[TestMethod]
		public void AnInsurersCard_VoidedAtTheTerminal_MakesNoPayment() {
			string json=RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T95'");
			WithTerminal(json,() => LedgerWindowRig.Run(() => {
				using FormPayment formPayment=new FormPayment(new Patient(),new Family(),new Payment(),false);
				StringAssert.Contains((string?)LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditVoid,50d,false,"","T94",0m,null)??"","T95");
			}));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM payment WHERE PatNum=0"));
		}

		///<summary>Bug 73: Global Payments V1's web page approved less than was typed: the payment had the typed amount.</summary>
		[TestMethod]
		public void AWebPage_ThatApprovedLess_GivesThePaymentThatAmount() {
			(Patient patient,Payment payment)=NewPayment();
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Call(formPayment,"SetAmountOfPayPage",new XWebResponse { Amount=50 },50d);
					Assert.AreEqual("50.00",LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text);
					LedgerWindowRig.Call(formPayment,"SetAmountOfPayPage",new XWebResponse { Amount=40 },50d);
					Assert.AreEqual("40.00",LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text);
				});
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("does not match the approved amount returned")),string.Join("\n",listMessages));
		}

		///<summary>Bug 74: PayConnect's payment form charged the card, and its message never reached the window. Closing it asks PayConnect by the order number.</summary>
		[TestMethod]
		public void PayConnect_AFormThatChargedWithoutSayingSo_KeepsTheWindowOpen() {
			SetUpPayConnect();
			(Patient patient,Payment _)=NewPayment();
			CreditCard creditCard=CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");//so that no payment form is loaded here
			foreach(bool isCharged in new[] { true,false }) {
				bool isOpen=false;
				_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(isCharged ? FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM))
					: FakeHttpHandler.MakeResponse(HttpStatusCode.NotFound,"{\"message\":\"Not found\"}")));
				List<string> listResults=new List<string>();
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayConnect2 formPayConnect2=new FormPayConnect2(0,patient,creditCard,50) { ActionEndCard=x => listResults.Add(x) };
					LedgerWindowRig.WithOpen(formPayConnect2,() => {
						LedgerWindowRig.Set(formPayConnect2,"_isHostedFormStarted",true);
						LedgerWindowRig.Set(formPayConnect2,"_embedOrderId","ORDER-1");
						formPayConnect2.Close();
						isOpen=!formPayConnect2.IsDisposed && formPayConnect2.Visible;
						LedgerWindowRig.Set(formPayConnect2,"_isHostedFormStarted",false);
						LedgerWindowRig.Set(formPayConnect2,"_didHostedFormSucceed",false);
					});
				});
				Assert.AreEqual(isCharged,isOpen,string.Join("\n",listMessages));
				Assert.AreEqual(isCharged ? 1 : 0,listMessages.Count(x => x.Contains("has charged the card")),string.Join("\n",listMessages));
				CollectionAssert.AreEqual(isCharged ? new List<string>() : new List<string> { CardOutcome.NotSent },listResults);
			}
		}
	}
}
