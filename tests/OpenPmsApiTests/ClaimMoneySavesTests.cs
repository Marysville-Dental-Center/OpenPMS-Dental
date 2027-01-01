// The saves of the claims area that write money (ApiClaims.SaveMoney, MoneySaves; docs/specs/unfinished-ledger-saves.md, "What every window says"): an answer that was lost, the button pressed again, the amount
// changed, the window closed and opened again: one payment. And what staff read while the server still finishes. The stand-in of the API keeps the keys as the server does. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimMoneySavesTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private readonly object _lock=new object();
		///<summary>What came with each key, as the server keeps it.</summary>
		private readonly Dictionary<string,string> _dictKeys=new Dictionary<string,string>();
		private int _countDone;
		///<summary>So many answers more are lost after the server has done it: the transport tries twice by itself.</summary>
		private int _countToLose;
		private int _statusLost;
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			B.ClaimsAreaRouted.FuncReadClaimOverride=x => new B.Claim { ClaimNum=x };
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=x => {
				lock(_lock) {
					return _listRows.Select(y => y.Copy()).ToList();
				}
			};
			foreach(string operationId in new[] { "getClaimPayment","getClaimProc" }) {
				Fake.Answer(operationId,call => _statusRead!=200 ? FakeClaimsApi.Problem(_statusRead,"not_now","Not now",null) : _isDeleted ? FakeClaimsApi.Problem(404,"not_found","Gone",null)
					: operationId=="getClaimProc" ? FakeClaimsApi.Json(200,new ClaimProc { ClaimProcNum=705 },"\"1\"") : FakeClaimsApi.Json(200,_claimPaymentStored??new ClaimPayment { ClaimPaymentNum=90 },"\"6\""));
			}
		}

		///<summary>What the first try saved was deleted since, by whomever.</summary>
		private bool _isDeleted;
		private int _statusRead=200;
		///<summary>The claim's rows as the server has them: at first one procedure that is received.</summary>
		private readonly List<B.ClaimProc> _listRows=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=701,ProcNum=501,ClaimNum=81,Status=B.ClaimProcStatus.Received,InsPayAmt=60 } };
		///<summary>Those that the last payment wrote.</summary>
		private readonly List<B.ClaimProc> _listRowsWritten=new List<B.ClaimProc>();
		///<summary>The check as somebody has changed it since; null: as it was sent.</summary>
		private ClaimPayment? _claimPaymentStored;

		private void WriteRows(FakeClaimsApi.Call call) {
			System.Text.Json.Nodes.JsonNode? jsonNodeEntry=call.OperationId=="receiveEraClaim" ? call.BodyJson!["Payment"] : call.OperationId=="receiveClaimPayment" ? call.BodyJson : null;
			if(jsonNodeEntry==null) {
				return;
			}
			_listRowsWritten.Clear();
			foreach(System.Text.Json.Nodes.JsonNode? jsonNode in jsonNodeEntry["Procedures"]!.AsArray()) {
				long claimProcNum=(long)jsonNode!["ClaimProcNum"]!;
				B.ClaimProc? claimProc=_listRows.Find(x => x.ClaimProcNum==claimProcNum);
				if(claimProc==null) {
					bool isSupplemental=(string?)jsonNode["NewRow"]=="Supplemental" || (string?)jsonNodeEntry["Mode"]=="Supplemental";
					claimProc=new B.ClaimProc { ClaimProcNum=_listRows.Max(x => x.ClaimProcNum)+1,ProcNum=isSupplemental ? 501 : 0,ClaimNum=81 };
					_listRows.Add(claimProc);
				}
				claimProc.Status=claimProc.ClaimProcNum==701 || claimProc.ProcNum==0 ? B.ClaimProcStatus.Received : B.ClaimProcStatus.Supplemental;
				claimProc.InsPayAmt=(double)(decimal)jsonNode["InsPayAmt"]!;
				_listRowsWritten.Add(claimProc);
			}
		}

		///<summary>By whomever: a new row is deleted, and one that was there before is set back to not received. countLeft: so many of the rows stay.</summary>
		private void Delete(int countLeft=0) {
			lock(_lock) {
				_isDeleted=true;
				foreach(B.ClaimProc claimProc in _listRowsWritten.Skip(countLeft)) {
					if(claimProc.ClaimProcNum==701) {
						claimProc.Status=B.ClaimProcStatus.NotReceived;
						claimProc.InsPayAmt=0;
					}
					else {
						_listRows.Remove(claimProc);
					}
				}
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsNextInsurance.ActionPrintProgram=null;
			B.ClaimsAreaRouted.FuncReadClaimOverride=null;
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private void Serve(string operationId,object answer) {
			Fake.Answer(operationId,call => {
				lock(_lock) {
					string content=call.Path+call.IfMatch+call.Body;
					if(_dictKeys.TryGetValue(call.IdempotencyKey,out string? contentBefore)) {
						if(contentBefore!=content) {
							return FakeClaimsApi.Problem(422,"idempotency_mismatch","The key was used for another request",null);
						}
					}
					else {
						_dictKeys[call.IdempotencyKey]=content;
						_countDone++;
						_isDeleted=false;
						WriteRows(call);
					}
					if(_countToLose>0) {
						_countToLose--;
						return _statusLost==0 ? new FakeAnswer { IsAbort=true } : FakeClaimsApi.Problem(_statusLost,"unavailable","Not now",null);
					}
					return FakeClaimsApi.Json(200,answer);
				}
			});
		}

		#region The windows
		///<summary>One window with its Save: what it is given stays the same while it is open. Returns "" or what it shows.</summary>
		private Func<double,string> Open(string what) {
			B.ClaimProc MakeClaimProc(double amount) => new B.ClaimProc { ClaimProcNum=701,ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Received,InsPayAmt=amount };
			object saved=new object();
			switch(what) {
				case "By Total":
					Serve("receiveClaimPayment",new Claim { ClaimNum=81 });
					return amount => Receive(B.ClaimsPaymentRouted.ModeByTotal,B.ClaimsPaymentRouted.TagNewRow(new B.ClaimProc { ClaimNum=81,Status=B.ClaimProcStatus.Received,InsPayAmt=amount },"total",
						B.ClaimsPaymentRouted.NewRowTotal),saved);
				case "By Procedure":
					Serve("receiveClaimPayment",new Claim { ClaimNum=81 });
					return amount => Receive(B.ClaimsPaymentRouted.ModeByProcedure,MakeClaimProc(amount),saved);
				case "Supplemental":
					Serve("receiveClaimPayment",new Claim { ClaimNum=81 });
					return amount => {
						B.ClaimProc claimProcFollowed=MakeClaimProc(60);
						claimProcFollowed.SecDateTEdit=new DateTime(2026,12,16,9,30,15);
						B.ClaimProc claimProc=B.ClaimsPaymentRouted.MakeSuppClaimProcs(new List<B.ClaimProc> { claimProcFollowed },x => false).Single();
						B.ClaimProc claimProcOld=claimProc.Copy();
						claimProc.InsPayAmt=amount;
						return Receive(B.ClaimsPaymentRouted.ModeSupplemental,claimProc,saved,claimProcOld);
					};
				case "ERA":
					Serve("receiveEraClaim",new ApiEmpty());
					B.EraClaimPayRouted eraClaimPayRouted=new B.EraClaimPayRouted { EtransNum=900,ClpSegmentIndex=3,ClaimNum=81 };
					return amount => {
						B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,new List<B.ClaimProc> { MakeClaimProc(amount) },false,x => null,out string errorText);
						return errorText;
					};
				case "ERA, supplemental":
					Serve("receiveEraClaim",new ApiEmpty());
					B.EraClaimPayRouted eraClaimPayRoutedSupp=new B.EraClaimPayRouted { EtransNum=900,ClpSegmentIndex=4,ClaimNum=81,IsSupplemental=true,ClaimProcNumsBefore=_listRows.ConvertAll(x => x.ClaimProcNum) };
					return amount => {
						B.ClaimProc claimProc=MakeClaimProc(amount);
						claimProc.ClaimProcNum=0;
						claimProc.Status=B.ClaimProcStatus.Supplemental;
						claimProc.TagOD="row-1";
						B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRoutedSupp,new List<B.ClaimProc> { claimProc },false,x => null,out string errorText);
						return errorText;
					};
				case "Edit Insurance Payment":
					Serve("createClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
					B.ClaimPayment claimPayment=new B.ClaimPayment { CheckDate=new DateTime(2026,12,16),CheckNum="1001" };
					return amount => {
						claimPayment.CheckAmt=amount;
						try {
							B.ClaimPaymentsRouted.Insert(claimPayment);
						}
						catch(ApplicationException ex) {
							return ex.Message;
						}
						Assert.AreEqual(90L,claimPayment.ClaimPaymentNum);
						claimPayment.ClaimPaymentNum=0;//for the next press of this test
						return "";
					};
				case "Edit Insurance Payment, with its deposit":
				case "A stored payment, with its deposit":
					bool isStored=what=="A stored payment, with its deposit";
					Serve(isStored ? "updateClaimPayment" : "createClaimPayment",new ClaimPayment { ClaimPaymentNum=90,DepositNum=22 });
					B.ClaimPayment claimPaymentDeposit=new B.ClaimPayment { ClaimPaymentNum=isStored ? 90 : 0,CheckDate=new DateTime(2026,12,16),CheckNum="1002" };
					ClaimPaymentAutoDeposit claimPaymentAutoDeposit=new ClaimPaymentAutoDeposit { Batch="B7",DateDeposit=new DateOnly(2026,12,16),DepositAccountNum=88 };
					return amount => {
						claimPaymentDeposit.CheckAmt=amount;
						try {
							if(isStored) {
								B.ClaimPaymentsRouted.Update(claimPaymentDeposit,autoDeposit:claimPaymentAutoDeposit);
							}
							else {
								B.ClaimPaymentsRouted.Insert(claimPaymentDeposit,claimPaymentAutoDeposit);
							}
						}
						catch(ApplicationException ex) {
							return ex.Message;
						}
						Assert.AreEqual(22L,claimPaymentDeposit.DepositNum);
						claimPaymentDeposit.DepositNum=0;//for the next press of this test
						claimPaymentDeposit.ClaimPaymentNum=isStored ? 90 : 0;
						return "";
					};
				case "Insurance adjustment":
					Serve("createInsuranceAdjustment",new ClaimProc { ClaimProcNum=705 });
					B.ClaimProc claimProcAdj=new B.ClaimProc { PatNum=12,PlanNum=5,InsSubNum=6,ProcDate=new DateTime(2026,3,4),Status=B.ClaimProcStatus.Adjustment };
					return amount => {
						claimProcAdj.InsPayAmt=amount;
						claimProcAdj.ClaimProcNum=0;
						B.ClaimsLeftoversRouted.SaveInsAdjustment(claimProcAdj,isNew:true,out string errorText);
						return errorText;
					};
				case "Batch of an ERA":
					Serve("finalizeEraPayment",new FinalizeEraPaymentResponse { ClaimPaymentNum=90 });
					return amount => {
						B.ClaimsEraRouted.FinalizeBatchPartial(900,x => null,x => new B.ClaimPayment { ClaimPaymentNum=x },out string errorText);
						return errorText;
					};
				case "A stored payment":
					Serve("updateClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
					B.ClaimPayment claimPaymentStored=new B.ClaimPayment { ClaimPaymentNum=90,CheckDate=new DateTime(2026,12,16) };
					return amount => {
						claimPaymentStored.CheckAmt=amount;
						try {
							B.ClaimPaymentsRouted.Update(claimPaymentStored);
							return "";
						}
						catch(ApplicationException ex) {
							return ex.Message;
						}
					};
				case "Batch":
					Serve("createClaimPaymentBatch",new ClaimPayment { ClaimPaymentNum=90 });
					return amount => {
						B.ClaimsPaymentRouted.CreateFinalizePayment(81,false,2,x => new B.ClaimPayment { ClaimPaymentNum=x },out string errorText);
						return errorText;
					};
				case "Split":
					Serve("splitClaim",new ClaimSplitResult { NewClaim=new Claim { ClaimNum=82 } });
					return amount => {
						B.ClaimsEditRouted.SplitClaim(new B.Claim { ClaimNum=81 },new List<B.ClaimProc> { MakeClaimProc(amount) },out string errorText);
						return errorText;
					};
				case "Auto Process":
					Serve("autoProcessEra",new AutoProcessEraResponse());
					return amount => {
						try {
							B.ClaimsEraRouted.AutoProcess(900,"",new B.EraNoteBegun());
							return "";
						}
						catch(ApiException ex) {
							return B.ClaimsAreaRouted.GetUserText(ex);
						}
					};
			}
			throw new ArgumentException(what);
		}

		private string Receive(string mode,B.ClaimProc claimProc,object saved,B.ClaimProc? claimProcOld=null) {
			B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(mode,new List<B.ClaimProc> { claimProc },
				listClaimProcsOld:claimProcOld==null ? null : new List<B.ClaimProc> { claimProcOld }),x => null,out string errorText,saved:saved,funcNumsBefore:() => {
					lock(_lock) {
						return _listRows.ConvertAll(x => x.ClaimProcNum);
					}
				});
			return errorText;
		}
		#endregion The windows

		///<summary>No answer, or a server that isn't there: the text says not to enter it again, and the same button makes no second one.</summary>
		[TestMethod]
		[DataRow("By Total")]
		[DataRow("By Procedure")]
		[DataRow("Supplemental")]
		[DataRow("ERA")]
		[DataRow("Edit Insurance Payment")]
		[DataRow("Edit Insurance Payment, with its deposit")]
		[DataRow("A stored payment")]
		[DataRow("A stored payment, with its deposit")]
		[DataRow("Batch")]
		[DataRow("Batch of an ERA")]
		[DataRow("Split")]
		[DataRow("Auto Process")]
		public void AnswerLost_PressedAgain_IsThereOnce(string what) {
			foreach(int statusLost in new[] { 0,503,500 }) {
				_dictKeys.Clear();
				_countDone=0;
				Func<double,string> save=Open(what);
				_statusLost=statusLost;
				_countToLose=statusLost==0 ? 2 : 1;
				string text=save(80);
				StringAssert.Contains(text,"Don't enter it again.",what+" "+statusLost);
				StringAssert.Contains(text,"nothing is saved twice",what+" "+statusLost);
				Assert.IsFalse(text.Contains("Please try again",StringComparison.Ordinal),text);
				int countCalls=Fake.Calls.Count;
				Assert.AreEqual("",save(80),what+" "+statusLost);
				Assert.AreEqual(Fake.Calls[countCalls-1].OperationId,Fake.Calls[countCalls].OperationId,"Nothing is read anew before it is sent again: with the claim as it is now it would be another payment.");
				Assert.IsTrue(Fake.Calls.Skip(countCalls+1).All(x => x.OperationId.StartsWith("get",StringComparison.Ordinal)),"Only whether it is still there.");
				Assert.AreEqual(1,_countDone,what+" "+statusLost);
				Assert.AreEqual(1,_dictKeys.Count);
				if(what=="Supplemental") {
					StringAssert.Contains(Fake.Calls[countCalls].Body,"\"SecDateTEdit\":","The time of the row that it follows, as the window read it.");
				}
				//The next one is a save of its own.
				Assert.AreEqual("",save(80));
				Assert.AreEqual(2,_countDone,what+" "+statusLost);
				_dictKeys.Clear();
			}
		}

		///<summary>The first one is there, and what is entered was changed since: said so, as often as it is pressed, until the window is opened again and shows what is there.</summary>
		[TestMethod]
		[DataRow("By Total")]
		[DataRow("By Procedure")]
		[DataRow("Supplemental")]
		[DataRow("ERA")]
		[DataRow("Edit Insurance Payment")]
		[DataRow("Edit Insurance Payment, with its deposit")]
		[DataRow("A stored payment, with its deposit")]
		[DataRow("Insurance adjustment")]
		public void AnswerLost_AmountChanged_IsSaid_AndNotDoubled(string what) {
			Func<double,string> save=Open(what);
			_countToLose=2;
			save(80);
			for(int i=0;i<3;i++) {
				StringAssert.Contains(save(75),"This was saved before",what);
			}
			Assert.AreEqual(1,_countDone,what);
			Assert.AreEqual("",save(80),"As it was sent: the answer that was lost.");
			Assert.AreEqual(1,_countDone,what);
		}

		///<summary>The request never came to the server, so nothing is there: a changed one is saved.</summary>
		[TestMethod]
		public void NothingArrived_AmountChanged_IsSaved() {
			Func<double,string> save=Open("Edit Insurance Payment");
			Fake.Answer("createClaimPayment",call => FakeClaimsApi.Problem(503,"unavailable","Not now",null));
			//The stand-in answers in turn: the first of Open, then this one.
			Assert.AreEqual("",save(10));
			StringAssert.Contains(save(80),"Don't enter it again.");
			Serve("createClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
			save(75);
			Assert.AreEqual("",save(75));
			Assert.AreEqual(2,_countDone);
		}

		///<summary>The window was closed, something else was saved, and the same is entered in a new window: the first one is answered, and there is one.</summary>
		[TestMethod]
		[DataRow("By Total")]
		[DataRow("Supplemental")]
		[DataRow("ERA")]
		[DataRow("Edit Insurance Payment")]
		[DataRow("Edit Insurance Payment, with its deposit")]
		[DataRow("Insurance adjustment")]
		public void WindowClosed_AndTheSameEnteredAgain_IsThereOnce(string what) {
			_countToLose=2;
			Open(what)(80);
			Assert.AreEqual("",Open("Batch")(0));
			Assert.AreEqual(2,_countDone);
			Assert.AreEqual("",Open(what)(80));
			Assert.AreEqual(2,_countDone,what);
		}

		///<summary>Another save of the claim has to end first: one text, in every window, and nothing of the API's own words, which tell staff to finish something in a list.</summary>
		[TestMethod]
		[DataRow("receiveClaimPayment","By Total","save_unfinished","An earlier save is not finished yet, so nothing was saved now.")]
		[DataRow("receiveEraClaim","ERA","save_unfinished","An earlier save is not finished yet, so nothing was saved now.")]
		[DataRow("receiveEraClaim","ERA","split_unfinished","An earlier split of this claim is not finished yet, so nothing was saved now.")]
		[DataRow("createClaimPayment","Edit Insurance Payment","save_unfinished","An earlier save is not finished yet, so nothing was saved now.")]
		[DataRow("splitClaim","Split","split_unfinished","An earlier split of this claim is not finished yet, so nothing was saved now.")]
		public void AnotherSaveIsUnfinished_IsSaid(string operationId,string what,string code,string start) {
			Func<double,string> save=Open(what);
			Assert.AreEqual("",save(10));
			Fake.Answer(operationId,call => FakeClaimsApi.Problem(409,code,"The insurance's payment on the claim is not finished",null,"Finish or close it first; it is in the list of unfinished saves."));
			save(20);
			string text=save(80);
			StringAssert.StartsWith(text,start);
			StringAssert.Contains(text,"Look again then, before you enter anything");
			Assert.IsFalse(text.Contains("Finish or close it first",StringComparison.Ordinal),text);
		}

		///<summary>Edit Claim has closed what was typed in by then: it asks, and sends the same once more. What was answered before (print the next insurance's claims) is still done, once.</summary>
		[TestMethod]
		public void TryAgain_IsTheSameSave_WithItsAnswers() {
			List<long> listPrinted=new List<long>();
			B.ClaimsNextInsurance.ActionPrintProgram=x => listPrinted.AddRange(x);
			Fake.Answer("receiveClaimPayment",call => FakeClaimsApi.Problem(409,ApiClaims.CodeQuestion,"Question",new ProblemQuestion { Code=B.ClaimsNextInsurance.CodeNextInsuranceClaims,Text="Next?",
				ClaimNums=new List<long> { 91 },Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Print",Value="Print" },new ProblemQuestionChoicesItem { Label="No",Value="DoNothing" } } }));
			Serve("receiveClaimPayment",new Claim { ClaimNum=81 });
			foreach(bool isYes in new[] { true,false }) {
				_countToLose=2;
				List<string> listAsked=new List<string>();
				bool isSaved=B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByProcedure,
					new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=701,ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Received,InsPayAmt=isYes ? 80 : 70 } }),x => "Print",out string errorText,
					funcAskAgain:x => {
						listAsked.Add(x);
						return isYes;
					});
				Assert.AreEqual(isYes,isSaved);
				Assert.AreEqual("",errorText,"Said with the question.");
				StringAssert.Contains(listAsked.Single(),"Try it once more now? It is the same save");
				Assert.IsFalse(listAsked[0].Contains("Press the same button",StringComparison.Ordinal),"There is none any more.");
				Assert.AreEqual(isYes ? 1 : 2,_countDone);
			}
			CollectionAssert.AreEqual(new List<long> { 91 },listPrinted);
		}

		///<summary>An adjustment of the plan is no save of the ledger, so there is no list of unfinished ones to look in.</summary>
		[TestMethod]
		public void InsuranceAdjustment_AnswerLost_IsSaidInItsOwnWords_AndIsThereOnce() {
			Func<double,string> save=Open("Insurance adjustment");
			_countToLose=2;
			string text=save(80);
			StringAssert.Contains(text,"it is not saved twice");
			Assert.IsFalse(text.Contains("Card Transactions",StringComparison.Ordinal),text);
			Assert.AreEqual("",save(80));
			Assert.AreEqual(1,_countDone);
		}

		///<summary>An ERA's claim that has a payment already is entered twice when its questions are answered so: sent again, it goes as it was answered, with the same key, and asks nothing.</summary>
		[TestMethod]
		public void EraClaim_AnswerLost_PressedAgain_GoesWithItsAnswers() {
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",new ProblemQuestion { Code="era_claim_already_entered",Text="Again?",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Yes",Value="Yes" } } });
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",new ProblemQuestion { Code="overpaid_procedures",Text="Overpaid. Go on?",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Yes",Value="Yes" } } });
			Serve("receiveEraClaim",new ApiEmpty());
			B.EraClaimPayRouted eraClaimPayRouted=new B.EraClaimPayRouted { EtransNum=900,ClpSegmentIndex=3,ClaimNum=81 };
			List<string> listAsked=new List<string>();
			string Save() {
				B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=701,ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Received,InsPayAmt=80 } },false,x => {
					listAsked.Add(x.Code);
					return "Yes";
				},out string errorText);
				return errorText;
			}
			_countToLose=2;
			StringAssert.Contains(Save(),"Don't enter it again.");
			Assert.AreEqual("",Save());
			CollectionAssert.AreEqual(new List<string> { "era_claim_already_entered","overpaid_procedures" },listAsked);
			Assert.AreEqual(1,_countDone);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.Where(x => x.OperationId=="receiveEraClaim").Skip(2).ToList();
			Assert.AreEqual(3,listCalls.Count,"Lost twice by the transport's own second try, then pressed again.");
			Assert.AreEqual(1,listCalls.Select(x => x.IdempotencyKey+x.Body).Distinct().Count());
			Assert.AreEqual("Yes",(string?)listCalls[0].BodyJson!["Payment"]!["Answers"]!["era_claim_already_entered"]);
			Assert.AreEqual("Yes",(string?)listCalls[0].BodyJson!["Payment"]!["Answers"]!["overpaid_procedures"]);
		}

		///<summary>By Total and Supplemental make new rows, which nothing tells from one that is there: a claim whose rows are not as the window read them, or that changed after that look, stops the payment, and the
		///window gets the text for its question. Nothing is sent in the first case.</summary>
		[TestMethod]
		public void TheClaimIsNotAsTheWindowReadIt_IsAsked_AndNotSent() {
			string eTagStored="\"8\"";
			Fake.Answer("receiveClaimPayment",call => call.IfMatch==eTagStored ? FakeClaimsApi.Json(200,new Claim { ClaimNum=81 }) : FakeClaimsApi.Problem(412,"precondition_failed","Changed",null));
			B.ClaimProc claimProc=B.ClaimsPaymentRouted.TagNewRow(new B.ClaimProc { ClaimNum=81,Status=B.ClaimProcStatus.Received,InsPayAmt=80 },"total",B.ClaimsPaymentRouted.NewRowTotal);
			string asked="";
			bool Save(string eTag,bool isChanged) => B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByTotal,new List<B.ClaimProc> { claimProc }),
				x => null,out string errorText,actionVersionRead:() => {
					if(isChanged) {
						throw MoneySaves.MakeClaimChanged();
					}
				},saved:new object(),funcReadVersion:() => eTag,actionClaimChanged:x => asked=x) && errorText=="";
			Assert.IsFalse(Save("\"8\"",isChanged:true));
			StringAssert.Contains(asked,"this one may be there already");
			Assert.AreEqual(0,Fake.Calls.Count);
			asked="";
			Assert.IsFalse(Save("\"7\"",isChanged:false));
			StringAssert.Contains(asked,"this one may be there already");
			asked="";
			Assert.IsTrue(Save("\"8\"",isChanged:false));
			Assert.AreEqual("",asked);
		}

		///<summary>What the question shows: the payments that are stored, with their dates and amounts, and what was typed.</summary>
		[TestMethod]
		public void TheQuestion_HasWhatIsStored_AndWhatWasTyped() {
			DateTime dateTime=new DateTime(2026,12,16);
			string stored=B.ClaimsPaymentRouted.GetStoredText(new List<B.ClaimProc> { new B.ClaimProc { ProcNum=501,Status=B.ClaimProcStatus.Received,InsPayAmt=300,DateCP=dateTime },
				new B.ClaimProc { ProcNum=501,Status=B.ClaimProcStatus.Supplemental,InsPayAmt=80,WriteOff=5,DateCP=dateTime },new B.ClaimProc { Status=B.ClaimProcStatus.Received,InsPayAmt=20,DateCP=dateTime },
				new B.ClaimProc { ProcNum=502,Status=B.ClaimProcStatus.NotReceived } });
			Assert.AreEqual(4,stored.Split('\n').Length,stored);
			StringAssert.Contains(stored,dateTime.ToString("d")+", Supplemental: Ins Pay "+80.ToString("n")+", Write-off "+5.ToString("n"));
			StringAssert.Contains(stored,"Total Payment: Ins Pay "+20.ToString("n"));
			Assert.AreEqual("No payment is stored on this claim now.",B.ClaimsPaymentRouted.GetStoredText(new List<B.ClaimProc>()));
			ClaimPaymentEntry claimPaymentEntry=new ClaimPaymentEntry { Mode="ByTotal",DateCP=new DateOnly(2026,12,17),Procedures=new List<ClaimPaymentEntryProceduresItem> {
				new ClaimPaymentEntryProceduresItem { InsPayAmt=80,Remarks="EOB 1" },new ClaimPaymentEntryProceduresItem { InsPayAmt=20,DedApplied=10 } } };
			string typed=B.ClaimsPaymentRouted.GetEntryText(claimPaymentEntry);
			StringAssert.Contains(typed,"- Ins Pay "+80.ToString("n")+", Deduct "+0.ToString("n"));
			StringAssert.Contains(typed,"- Ins Pay "+20.ToString("n")+", Deduct "+10.ToString("n"));
			StringAssert.StartsWith(B.ClaimsPaymentRouted.GetEntryText(B.ClaimsPaymentRouted.MakeByTotalWithoutTotalRow()),"You entered no payment");
			claimPaymentEntry.Procedures[0].ClaimProcNum=701;
			StringAssert.Contains(B.ClaimsPaymentRouted.GetEntryText(claimPaymentEntry,x => x==701 ? "D2740 #14" : ""),"- D2740 #14: Ins Pay "+80.ToString("n"));
			StringAssert.Contains(typed,new DateOnly(2026,12,17).ToString("d"));
			StringAssert.Contains(typed,"EOB 1");
		}

		///<summary>A preauthorization's rows have estimates and no payment: with "Ins Pay 0.00" what was typed would be lost, for its window is closed.</summary>
		[TestMethod]
		public void OfAPreauthorization_TheEstimatesAreTold() {
			B.ClaimProc claimProc=new B.ClaimProc { ClaimProcNum=701,ProcNum=501,Status=B.ClaimProcStatus.Preauth,InsPayEst=1234.5,Remarks="Approved" };
			ClaimPaymentEntry claimPaymentEntry=B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByProcedure,new[] { claimProc });
			string typed=B.ClaimsPaymentRouted.GetEntryText(claimPaymentEntry,x => x==701 ? "D2740 #14" : "");
			StringAssert.Contains(typed,"D2740 #14: Estimate "+1234.5.ToString("n"));
			StringAssert.Contains(typed,"Approved");
			Assert.IsFalse(typed.Contains("Ins Pay",StringComparison.Ordinal),typed);
			B.ClaimProc claimProcNow=claimProc.Copy();
			Assert.IsTrue(B.ClaimsPaymentRouted.IsEntryThere(ApiOperations.ReceiveClaimPayment,claimPaymentEntry,new List<B.ClaimProc> { claimProcNow },new long[] { 701 }));
			claimProcNow.InsPayEst=1100;
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => B.ClaimsPaymentRouted.IsEntryThere(ApiOperations.ReceiveClaimPayment,claimPaymentEntry,new List<B.ClaimProc> { claimProcNow },
				new long[] { 701 }));
			StringAssert.Contains(apiException.Message,"Estimate "+1100.ToString("n"));
			Assert.IsFalse(apiException.Message.Contains("Ins Pay",StringComparison.Ordinal),apiException.Message);
		}

		///<summary>The first try was done and its answer lost; staff found it in the list and deleted it, here or on another computer, and enter the same again. The API answers the old key as the first time, so the
		///window would close with nothing there: it says so, and the next press is a new save.</summary>
		[TestMethod]
		[DataRow("Edit Insurance Payment",false)]
		[DataRow("Edit Insurance Payment",true)]
		[DataRow("Edit Insurance Payment, with its deposit",false)]
		[DataRow("Edit Insurance Payment, with its deposit",true)]
		[DataRow("Batch",false)]
		[DataRow("Batch of an ERA",false)]
		[DataRow("Insurance adjustment",false)]
		[DataRow("Insurance adjustment",true)]
		[DataRow("By Total",false)]
		[DataRow("By Total",true)]
		[DataRow("By Procedure",false)]
		[DataRow("Supplemental",false)]
		[DataRow("ERA",false)]
		[DataRow("ERA",true)]
		[DataRow("ERA, supplemental",false)]
		public void DeletedSince_IsSaid_AndTheNextPressIsANewSave(string what,bool isSameWindow) {
			Func<double,string> save=Open(what);
			_countToLose=2;
			save(77);
			Delete();
			if(!isSameWindow) {
				save=Open(what);
			}
			string text=save(77);
			StringAssert.Contains(text,"it has been deleted since then. Nothing was saved now.",what);
			Assert.AreEqual(1,_countDone,what);
			Assert.AreEqual("",save(77),what);
			Assert.AreEqual(2,_countDone,what);
			Assert.IsFalse(_isDeleted,"It is there.");
		}

		///<summary>The claim has a payment of the same kind and amount from before, which is not the one that was deleted: the amount alone can't tell them apart.</summary>
		[TestMethod]
		[DataRow("By Total")]
		[DataRow("Supplemental")]
		[DataRow("ERA, supplemental")]
		public void DeletedSince_AnOlderOneOfTheSameAmount_IsNotTakenForIt(string what) {
			Assert.AreEqual("",Open(what)(100));
			_countToLose=2;
			Open(what)(100);
			Assert.AreEqual(2,_countDone);
			Delete();
			Func<double,string> save=Open(what);
			StringAssert.Contains(save(100),"it has been deleted since then. Nothing was saved now.");
			Assert.AreEqual("",save(100));
			Assert.AreEqual(3,_countDone);
		}

		///<summary>And with the older one beside it, the one that is there is found.</summary>
		[TestMethod]
		[DataRow("By Total")]
		[DataRow("Supplemental")]
		[DataRow("ERA, supplemental")]
		public void StillThere_BesideAnOlderOneOfTheSameAmount_IsThereOnce(string what) {
			Assert.AreEqual("",Open(what)(100));
			_countToLose=2;
			Open(what)(100);
			Assert.AreEqual("",Open(what)(100));
			Assert.AreEqual(2,_countDone);
		}

		///<summary>A denied claim is received with 0.00: set back to not received, it isn't there.</summary>
		[TestMethod]
		[DataRow("By Procedure")]
		[DataRow("ERA")]
		public void DeletedSince_APaymentOfNothing_IsSaid(string what) {
			_countToLose=2;
			Open(what)(0);
			Delete();
			StringAssert.Contains(Open(what)(0),"it has been deleted since then.");
			_countToLose=2;
			Open(what)(0);
			Assert.AreEqual("",Open(what)(0),"There, with 0.00.");
		}

		///<summary>Somebody corrected the check since: it is there, so the same again must not make a second one, however often it is pressed and from whichever window. Staff read what it says now.</summary>
		[TestMethod]
		[DataRow("amount")]
		[DataRow("date")]
		[DataRow("number")]
		[DataRow("nothing")]
		public void TheCheckWasCorrectedSince_IsSaid(string what) {
			_countToLose=2;
			Open("Edit Insurance Payment")(77);
			_claimPaymentStored=new ClaimPayment { ClaimPaymentNum=90,CheckAmt=what=="amount" ? 80 : 77,CheckDate=new DateOnly(2026,12,what=="date" ? 17 : 16),CheckNum=what=="number" ? "1002" : "1001" };
			Func<double,string> save=Open("Edit Insurance Payment");
			if(what=="nothing") {
				Assert.AreEqual("",save(77));
				Assert.AreEqual(1,_countDone);
				return;
			}
			for(int i=0;i<3;i++) {
				string text=i<2 ? save(77) : Open("Edit Insurance Payment")(77);
				StringAssert.Contains(text,"somebody has changed it since then. It is there. Nothing was saved now.");
				StringAssert.Contains(text,"Amount "+(what=="amount" ? 80m : 77m).ToString("n"));
				Assert.IsFalse(text.Contains("press the button once more",StringComparison.Ordinal),text);
			}
			Assert.AreEqual(1,_countDone);
		}

		///<summary>A stored check whose change had no answer, and somebody saved another amount since: said the same. The next save is a new one, as an update makes no second check: the window compares it with what it read.</summary>
		[TestMethod]
		public void AStoredCheck_ChangedSince_IsSaid_AndCanBeSavedLater() {
			_countToLose=2;
			Open("A stored payment")(77);
			_claimPaymentStored=new ClaimPayment { ClaimPaymentNum=90,CheckAmt=80 };
			StringAssert.Contains(Open("A stored payment")(77),"somebody has changed it since then.");
			Assert.AreEqual("",Open("A stored payment")(77));
			Assert.AreEqual(2,_countDone);
		}

		///<summary>The payment on the claim is there with another amount: corrected, not deleted, and not entered a second time.</summary>
		[TestMethod]
		[DataRow("By Total")]
		[DataRow("By Procedure")]
		[DataRow("Supplemental")]
		[DataRow("ERA")]
		[DataRow("ERA, supplemental")]
		public void ThePaymentWasCorrectedSince_IsSaid_AndNotEnteredAgain(string what) {
			_countToLose=2;
			Open(what)(77);
			lock(_lock) {
				_listRowsWritten.ForEach(x => x.InsPayAmt=80);
			}
			for(int i=0;i<2;i++) {
				string text=Open(what)(77);
				StringAssert.Contains(text,"somebody has changed it since then. It is there. Nothing was saved now.");
				StringAssert.Contains(text,"Ins Pay "+80.ToString("n"));
			}
			Assert.AreEqual(1,_countDone);
		}

		///<summary>With the claims read through the API the window of an ERA has not all rows of the claim: an ERA that makes a new row reads them before its first try, so that an older one of the same amount is not taken
		///for a deleted one. One that pays the claim's own rows reads nothing.</summary>
		[TestMethod]
		public void AnEraReadThroughTheApi_ThatMakesNewRows_ReadsTheRowsBefore() {
			int countRead=0;
			Func<long,List<B.ClaimProc>> funcReadWas=B.ClaimsEditRouted.FuncReadClaimProcsOverride!;
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=x => {
				countRead++;
				return funcReadWas(x);
			};
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			try {
				Assert.AreEqual("",Open("ERA")(100));
				Assert.AreEqual(0,countRead);
				Serve("receiveEraClaim",new ApiEmpty());
				string Save() {
					B.EraClaimPayRouted eraClaimPayRouted=new B.EraClaimPayRouted { EtransNum=900,ClpSegmentIndex=5,ClaimNum=81,IsSupplemental=true };
					B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,new List<B.ClaimProc> { new B.ClaimProc { ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Supplemental,InsPayAmt=100,TagOD="row-1" } },false,x => null,
						out string errorText);
					return errorText;
				}
				Assert.AreEqual("",Save());
				Assert.AreEqual(1,countRead);
				_countToLose=2;
				Save();
				Delete();
				StringAssert.Contains(Save(),"it has been deleted since then. Nothing was saved now.");
				Assert.AreEqual("",Save());
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>A claim that waits, with a total payment that was spread over its procedures: the ERA's first payment takes the transfer's rows away. Read through the API, the window's row of a transfer doesn't say that it is
		///one: after a lost answer it was missed, and staff read that the payment was deleted since and had to be entered again, though all of it was there.</summary>
		[TestMethod]
		public void AnEraForAClaimWithTransfers_WhoseAnswerIsLost_IsThere_AndIsNotMissed() {
			foreach(bool isDeleted in new[] { false,true }) {
				_listRows.Clear();
				_listRows.Add(new B.ClaimProc { ClaimProcNum=701,ProcNum=501,ClaimNum=81,Status=B.ClaimProcStatus.NotReceived });
				_listRows.Add(new B.ClaimProc { ClaimProcNum=702,ProcNum=501,ClaimNum=81,Status=B.ClaimProcStatus.Supplemental,InsPayAmt=40,IsTransfer=true });
				int countDoneBefore=_countDone;
				Serve("receiveEraClaim",new ApiEmpty());
				B.EraClaimPayRouted eraClaimPayRouted=new B.EraClaimPayRouted { EtransNum=900,ClpSegmentIndex=isDeleted ? 7 : 6,ClaimNum=81 };
				string Save() {
					B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=701,ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Received,InsPayAmt=100 },
						new B.ClaimProc { ClaimProcNum=702,ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Supplemental,InsPayAmt=40 } },false,x => null,out string errorText);
					return errorText;
				}
				_countToLose=2;
				Assert.AreNotEqual("",Save());
				lock(_lock) {
					_listRows.RemoveAll(x => x.ClaimProcNum==702);
				}
				if(isDeleted) {
					Delete();
					StringAssert.Contains(Save(),"it has been deleted since then. Nothing was saved now.");
				}
				else {
					Assert.AreEqual("",Save());
				}
				Assert.AreEqual(countDoneBefore+1,_countDone);
			}
		}

		///<summary>The claim has an older payment of 100, and its rows can't be read before the ERA's: it was sent all the same, and after a lost answer the older one was taken for it, though it had been deleted.
		///A reading that is refused for good keeps no payment back.</summary>
		[TestMethod]
		public void AnEraWhoseClaimCantBeReadBefore_IsNotSent_AndTheNextPressIs() {
			int statusRead=503;
			Func<long,List<B.ClaimProc>> funcReadWas=B.ClaimsEditRouted.FuncReadClaimProcsOverride!;
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=x => statusRead==200 ? funcReadWas(x) : throw (statusRead==0 ? new ApiUnavailableException("listClaimProcs","No answer.")
				: new ApiException("listClaimProcs",statusRead,"not_now","","Not now."));
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			try {
				_listRows.Add(new B.ClaimProc { ClaimProcNum=702,ProcNum=501,ClaimNum=81,Status=B.ClaimProcStatus.Supplemental,InsPayAmt=100 });
				Serve("receiveEraClaim",new ApiEmpty());
				List<string> listAsked=new List<string>();
				B.EraClaimPayRouted eraClaimPayRouted=new B.EraClaimPayRouted { EtransNum=900,ClpSegmentIndex=5,ClaimNum=81,IsSupplemental=true };
				string Save() {
					B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,new List<B.ClaimProc> { new B.ClaimProc { ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Supplemental,InsPayAmt=100,TagOD="row-1" } },false,x => null,
						out string errorText,funcAskAgain:x => {
							listAsked.Add(x);
							return false;
						});
					return errorText;
				}
				foreach(int status in new[] { 503,0 }) {
					statusRead=status;
					string text=Save();
					StringAssert.StartsWith(text,"The claim could not be read just now, so nothing was saved.",status.ToString());
					Assert.AreEqual(0,listAsked.Count,"Nothing was sent, so nothing can be unfinished.");
					Assert.AreEqual(0,_countDone);
				}
				statusRead=200;
				_countToLose=2;
				Save();
				Assert.AreEqual(1,listAsked.Count);
				Delete();
				StringAssert.Contains(Save(),"it has been deleted since then. Nothing was saved now.");
				Assert.AreEqual("",Save());
				Assert.AreEqual(2,_countDone);
				statusRead=403;
				eraClaimPayRouted=new B.EraClaimPayRouted { EtransNum=900,ClpSegmentIndex=6,ClaimNum=81,IsSupplemental=true };
				Assert.AreEqual("",Save());
				Assert.AreEqual(3,_countDone);
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>A procedure that the ERA leaves open is not paid by it, and is no sign that the payment was deleted.</summary>
		[TestMethod]
		public void AnEraWithAnOpenProcedure_IsThere() {
			Serve("receiveEraClaim",new ApiEmpty());
			_listRows.Add(new B.ClaimProc { ClaimProcNum=702,ProcNum=502,ClaimNum=81,Status=B.ClaimProcStatus.NotReceived });
			string Save() {
				B.ClaimsPaymentRouted.ReceiveEraClaim(new B.EraClaimPayRouted { EtransNum=900,ClpSegmentIndex=6,ClaimNum=81 },new List<B.ClaimProc> {
					new B.ClaimProc { ClaimProcNum=701,ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Received,InsPayAmt=77 },
					new B.ClaimProc { ClaimProcNum=702,ClaimNum=81,ProcNum=502,Status=B.ClaimProcStatus.NotReceived } },false,x => null,out string errorText);
				return errorText;
			}
			_countToLose=2;
			Save();
			lock(_lock) {
				_listRows.Single(x => x.ClaimProcNum==702).Status=B.ClaimProcStatus.NotReceived;//as the server leaves it
			}
			Assert.AreEqual("",Save());
			Assert.AreEqual(1,_countDone);
		}

		///<summary>One of two rows was deleted: staff read that the other is there, so that they don't enter both again.</summary>
		[TestMethod]
		public void DeletedSince_APartOfIt_IsSaidSo() {
			Serve("receiveClaimPayment",new Claim { ClaimNum=81 });
			string Save() {
				List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc>();
				foreach(double amount in new[] { 30d,40d }) {
					listClaimProcs.Add(B.ClaimsPaymentRouted.TagNewRow(new B.ClaimProc { ClaimNum=81,ProcNum=501,Status=B.ClaimProcStatus.Supplemental,InsPayAmt=amount },"supp-"+amount,B.ClaimsPaymentRouted.NewRowSupplemental,701));
				}
				B.ClaimsPaymentRouted.ReceiveClaimPayment(81,B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeSupplemental,listClaimProcs),x => null,out string errorText,funcNumsBefore:() => new long[] { 701 });
				return errorText;
			}
			_countToLose=2;
			Save();
			Delete(countLeft:1);
			StringAssert.Contains(Save(),"Nothing was saved now. Part of it is still there.");
		}

		///<summary>Whether it is still there can't be read now: nothing is believed, the key stays, and it is there once.</summary>
		[TestMethod]
		[DataRow("Edit Insurance Payment")]
		[DataRow("Insurance adjustment")]
		public void WhetherItIsThere_CantBeRead_StaysOpen(string what) {
			_countToLose=2;
			Open(what)(77);
			_statusRead=503;
			string text=Open(what)(77);
			Assert.IsTrue(text.Contains("nothing is saved twice",StringComparison.Ordinal) || text.Contains("it is not saved twice",StringComparison.Ordinal),text);
			_statusRead=200;
			Assert.AreEqual("",Open(what)(77));
			Assert.AreEqual(1,_countDone);
		}

		///<summary>No request more in ordinary work: only an answer to the key of an earlier try is looked up.</summary>
		[TestMethod]
		public void AnOrdinarySave_ReadsNothingAfterIt() {
			foreach(string what in new[] { "Edit Insurance Payment","Batch","Insurance adjustment" }) {
				Assert.AreEqual("",Open(what)(77));
			}
			Assert.AreEqual(3,Fake.Calls.Count);
		}

		///<summary>The first one was lost and done, another amount was saved over it, and then the first amount is meant after all: with the first one's key the API would answer as the first time, and the other amount
		///would stay stored. Another payment of the claim, which the API takes only when the first one is over, does the same.</summary>
		[TestMethod]
		public void ALaterSaveOfTheSameRecord_TheFirstContentAgain_IsDone() {
			Func<double,string> save=Open("A stored payment");
			_countToLose=2;
			save(100);
			Assert.AreEqual("",save(200));
			Assert.AreEqual("",save(100));
			Assert.AreEqual(3,_countDone);
			StringAssert.Contains(Fake.Calls.Last(x => x.OperationId=="updateClaimPayment").Body,"100");
			foreach(bool isSameWindow in new[] { false,true }) {
				_countDone=0;
				save=Open("By Total");
				_countToLose=2;
				save(100);
				Assert.AreEqual("",Open("By Procedure")(60));
				Assert.AreEqual("",(isSameWindow ? save : Open("By Total"))(isSameWindow ? 90 : 100));
				Assert.AreEqual(3,_countDone,"The claim was read since, with the first one: this one is meant.");
			}
		}

		///<summary>Somebody else holds the record at every try: nothing of it is there, however often it is pressed, and a new window is not told of an earlier one.</summary>
		[TestMethod]
		public void OnlyBusy_IsNoLostTry() {
			List<string> listTold=new List<string>();
			MoneySaves.ActionTellEarlier=x => listTold.Add(x);
			try {
				bool isBusy=true;
				Fake.Answer("createClaimPayment",call => isBusy ? FakeClaimsApi.Problem(409,"record_busy","Busy",null) : FakeClaimsApi.Json(200,new ClaimPayment { ClaimPaymentNum=90 }));
				B.ClaimPayment claimPayment=new B.ClaimPayment { CheckDate=new DateTime(2026,12,16),CheckNum="1001",CheckAmt=80 };
				for(int i=0;i<2;i++) {
					string text=Assert.ThrowsExactly<ApplicationException>(() => B.ClaimPaymentsRouted.Insert(claimPayment)).Message;
					StringAssert.Contains(text,"Someone else is saving this right now.");
					Assert.IsFalse(text.Contains("Don't enter it again",StringComparison.Ordinal),text);
				}
				isBusy=false;
				Assert.AreEqual(90L,B.ClaimPaymentsRouted.Insert(claimPayment.Copy()));
				Assert.AreEqual(0,listTold.Count);
			}
			finally {
				MoneySaves.ActionTellEarlier=null;
			}
		}

		///<summary>The network, on and off.</summary>
		private sealed class NetworkHandler:System.Net.Http.DelegatingHandler {
			public volatile bool IsDown;

			private void Check() {
				if(IsDown) {
					throw new System.Net.Http.HttpRequestException(System.Net.Http.HttpRequestError.ConnectionError,"down");
				}
			}

			protected override System.Net.Http.HttpResponseMessage Send(System.Net.Http.HttpRequestMessage request,System.Threading.CancellationToken cancellationToken) {
				Check();
				return base.Send(request,cancellationToken);
			}

			protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request,System.Threading.CancellationToken cancellationToken) {
				Check();
				return base.SendAsync(request,cancellationToken);
			}
		}

		///<summary>The first try was done and its answer lost with the network, something else was saved in between, and a new window tries the same while the network is still away: that try never went out, so it says
		///nothing of the first one, whose key stays.</summary>
		[TestMethod]
		[DataRow("By Total",true)]
		[DataRow("Edit Insurance Payment",true)]
		[DataRow("Edit Insurance Payment",false)]
		[DataRow("Insurance adjustment",true)]
		public void TheNetworkIsStillAway_LeavesTheFirstKey(string what,bool isOtherBetween) {
			_transport.Dispose();
			ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(ApiTestKit.Pki.GetOfficeCaCollection(),TimeProvider.System);
			System.Net.Http.HttpClient httpClient=ApiHttp.CreateHttpClient(ApiAddress.Parse(_server.Address),ApiTestKit.Pki.Client,apiServerCertificateValidator,x => { });
			NetworkHandler networkHandler=new NetworkHandler { InnerHandler=(System.Net.Http.HttpMessageHandler)typeof(System.Net.Http.HttpMessageInvoker)
				.GetField("_handler",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(httpClient)! };
			_transport=new ApiTransport(ApiAddress.Parse(_server.Address),new System.Net.Http.HttpClient(networkHandler),apiServerCertificateValidator,x => { });
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			_countToLose=2;
			Open(what)(80);
			Assert.AreEqual(1,_countDone);
			if(isOtherBetween) {
				Assert.AreEqual("",Open("Batch")(0));
			}
			int countBefore=_countDone;
			networkHandler.IsDown=true;
			string text=Open(what)(80);
			Assert.IsTrue(text.Contains("Don't enter it again.",StringComparison.Ordinal) || text.Contains("it is not saved twice",StringComparison.Ordinal),"The first one may be there: "+text);
			networkHandler.IsDown=false;
			Assert.AreEqual("",Open(what)(80));
			Assert.AreEqual(countBefore,_countDone,"There once.");
		}

		///<summary>What says nothing of the first try leaves its key: a try that never went out, a missing right, the claim's own save, or the stored answer to another old key.</summary>
		[TestMethod]
		[DataRow("The right is missing")]
		[DataRow("Too many requests")]
		[DataRow("Another save is unfinished")]
		[DataRow("The claim's own save")]
		public void WhatSaysNothingOfTheFirstTry_LeavesItsKey(string what) {
			for(int i=0;i<2;i++) {
				Fake.Answer("receiveClaimPayment",call => new FakeAnswer { IsAbort=true });
			}
			if(what!="The claim's own save") {
				Fake.Answer("receiveClaimPayment",call => what=="The right is missing" ? FakeClaimsApi.Problem(403,"permission_denied","No",null) : what=="Too many requests"
					? FakeClaimsApi.Problem(429,"too_many_requests","Later",null) : FakeClaimsApi.Problem(409,"save_unfinished","Another",null));
			}
			StringAssert.Contains(Open("By Total")(80),"Don't enter it again.");
			Assert.AreEqual("",Open("Batch")(0));//so that it isn't the session's last save any more
			Func<double,string> save=Open("By Total");
			if(what=="The claim's own save") {
				Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
				Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(new B.Claim { ClaimNum=81 },null,null,null,null,x => null,out string errorText),errorText);
			}
			for(int i=0;i<4 && save(80)!="";i++) {
				save=Open("By Total");
			}
			Assert.AreEqual(2,_countDone,"By Total once, and Batch.");
			Assert.AreEqual(1,Fake.Calls.Where(x => x.OperationId=="receiveClaimPayment").Select(x => x.IdempotencyKey).Distinct().Count());
		}

		///<summary>A new window that sends what an earlier one had sent goes as that one, and staff are told: it may have been deleted since, or another one was meant. Entered once more, it is a new one.</summary>
		[TestMethod]
		[DataRow("By Total")]
		[DataRow("Edit Insurance Payment")]
		[DataRow("Auto Process")]
		public void WentAsAnEarlierOne_IsSaid(string what) {
			List<string> listTold=new List<string>();
			MoneySaves.ActionTellEarlier=x => listTold.Add(x);
			try {
				_countToLose=2;
				Open(what)(80);
				Assert.AreEqual("",Open(what)(80));
				StringAssert.Contains(listTold.Single(),"it is done once, not twice");
				Assert.AreEqual(1,_countDone);
				Assert.AreEqual("",Open(what)(80));
				Assert.AreEqual(2,_countDone);
				Assert.AreEqual(1,listTold.Count);
			}
			finally {
				MoneySaves.ActionTellEarlier=null;
			}
		}

		///<summary>The server is still at the first try, or holds the record for it: not "Nothing was saved".</summary>
		[TestMethod]
		public void PressedAgain_WhileTheServerIsStillAtIt_DoesNotSayThatNothingWasSaved() {
			Func<double,string> save=Open("Edit Insurance Payment");
			Assert.AreEqual("",save(10));
			Fake.Answer("createClaimPayment",call => new FakeAnswer { IsAbort=true });
			Fake.Answer("createClaimPayment",call => new FakeAnswer { IsAbort=true });
			Fake.Answer("createClaimPayment",call => FakeClaimsApi.Problem(409,"record_busy","Busy",null));
			Fake.Answer("createClaimPayment",call => FakeClaimsApi.Problem(409,"idempotency_in_progress","In progress",null));
			save(20);//the stand-in answers in turn: still as Open says
			StringAssert.Contains(save(80),"Don't enter it again.");
			foreach(string code in new[] { "record_busy","idempotency_in_progress" }) {
				string text=save(80);
				StringAssert.Contains(text,"The server may still be finishing this save.",code);
				Assert.IsFalse(text.Contains("Nothing was saved",StringComparison.Ordinal),text);
			}
			Assert.AreEqual(1,Fake.Calls.Where(x => x.Body.Contains("80",StringComparison.Ordinal)).Select(x => x.IdempotencyKey).Distinct().Count());
		}

		///<summary>The open windows behind it are asked for again once the server has had the time to finish, whether or not it told of it.</summary>
		[TestMethod]
		public void TheOpenScreens_AreAskedForAgain_WhenTheServerHasHadItsTime() {
			List<TimeSpan> listWaited=new List<TimeSpan>();
			ApiSaveScope.FuncWait=x => {
				listWaited.Add(x);
				return Task.CompletedTask;
			};
			try {
				foreach((bool isLost,int expected) in new[] { (true,3),(false,0) }) {
					OpenScreen openScreen=new OpenScreen();
					Func<double,string> save=Open("By Procedure");
					_countToLose=isLost ? 2 : 0;
					using(ApiSaveScope.For(openScreen)) {
						save(isLost ? 80 : 81);
					}
					Assert.AreEqual(expected,openScreen.CountUnknown);
				}
				Assert.AreEqual(2,listWaited.Count);
				Assert.IsTrue(listWaited.All(x => x>=TimeSpan.FromMinutes(1)));
			}
			finally {
				ApiSaveScope.FuncWait=Task.Delay;
			}
		}

		private sealed class OpenScreen:IApiSavedScreen {
			private readonly ApiFreshness _apiFreshness=new ApiFreshness(TimeProvider.System);
			public int CountUnknown;
			ApiNamedScreen? IApiSavedScreen.GetNamed(ApiOperation apiOperationSave) => null;
			ApiFreshnessCall IApiSavedScreen.BeginSave(bool isScreenNamed) => _apiFreshness.BeginSave(isScreenNamed);
			void IApiSavedScreen.SaveDone(ApiFreshnessCall call,ApiAsOf? asOf) { }
			void IApiSavedScreen.SaveAnswered(ApiFreshnessCall call,ApiAsOf? asOf,ApiNamedScreenAnswer? apiNamedScreenAnswer) { }
			void IApiSavedScreen.SaveFailed(ApiFreshnessCall call,bool isOutcomeUnknown) {
				CountUnknown+=isOutcomeUnknown ? 1 : 0;
			}
		}
	}
}
