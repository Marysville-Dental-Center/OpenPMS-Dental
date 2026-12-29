// A print's claims once their paper is out (ClaimPrintJob, ClaimPrintL): what the OpenPMS API can't take for a moment is tried again with the same key, what it refuses is said once with the claims' names,
// a claim that is recorded all the same is not named, and Retry marks without printing. On the fake claims area; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimPrintJobTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isRecorded;
		private int _countRecordReads;
		private List<double> _listWaits=null!;
		private Func<ApiQuestion,string?>? _funcAskProgramOld;
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			_isRecorded=false;
			_countRecordReads=0;
			_listWaits=new List<double>();
			_funcAskProgramOld=B.ClaimsNextInsurance.FuncAskProgram;
			B.ClaimsNextInsurance.FuncAskProgram=x => throw new InvalidOperationException("No question expected.");
			ClaimPrintJob.FuncIsRecordedOverride=(claimNum,seconds) => {
				_countRecordReads++;
				return _isRecorded;
			};
			ClaimPrintL.FuncGetClaimsOverride=x => x.Select(y => new B.ClaimSendQueueItem { ClaimNum=y,PatName="Example, Pat"+y,DateService=new DateTime(2026,3,10),Carrier="Fictional Dental" }).ToList();
		}

		[TestCleanup]
		public void TestCleanup() {
			ClaimPrintL.FuncGetClaimsOverride=null;
			ClaimPrintJob.FuncIsRecordedOverride=null;
			B.ClaimsNextInsurance.FuncAskProgram=_funcAskProgramOld;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private ClaimPrintJob MakeJob() {
			return new ClaimPrintJob(x => {
				_listWaits.Add(x.TotalSeconds);
				return Task.CompletedTask;
			});
		}

		private void Refuse(int count,int status,string code,string title="Synthetic refusal.") {
			for(int i=0;i<count;i++) {
				Fake.AnswerProblem("markClaimsPrinted",status,code,title,detail:"");
			}
		}

		private void Lose() {
			Fake.Answer("markClaimsPrinted",x => new FakeAnswer { IsAbort=true });
		}

		private void Take() {
			Fake.AnswerJson("markClaimsPrinted",new { });
		}

		private List<string> GetKeys() {
			Assert.IsTrue(Fake.Calls.All(x => x.OperationId=="markClaimsPrinted" && x.IdempotencyKey!=""),"Only marked, each with a key.");
			return Fake.Calls.Select(x => x.IdempotencyKey).Distinct().ToList();
		}

		private static void AssertFailed(ClaimPrintJob claimPrintJob,string reason) {
			Assert.AreEqual(reason,claimPrintJob.ListFailed.Single().Reason);
		}

		[TestMethod]
		public async Task BusyTwice_ThenTaken_OnePrintRecorded_OneKey_NothingToSay() {
			Refuse(2,409,"record_busy");
			Take();
			ClaimPrintJob claimPrintJob=MakeJob();
			Assert.IsFalse(claimPrintJob.Mark(81,"W",5),"Not yet: the print goes on meanwhile.");
			await claimPrintJob.WhenTried();
			Assert.AreEqual(0,claimPrintJob.ListFailed.Count);
			Assert.AreEqual(3,Fake.Calls.Count);
			Assert.AreEqual(1,GetKeys().Count);
			CollectionAssert.AreEqual(new double[] { 1,2 },_listWaits);
		}

		[TestMethod]
		public async Task BusyForGood_FourTries_ThenSaid_TryAgainMarksWithANewKey() {
			Refuse(4,409,"record_busy");
			Take();
			ClaimPrintJob claimPrintJob=MakeJob();
			claimPrintJob.Mark(81,"W",5);
			await claimPrintJob.WhenTried();
			AssertFailed(claimPrintJob,"Someone else is saving this claim right now.");
			Assert.AreEqual(4,Fake.Calls.Count);
			Assert.AreEqual(1,GetKeys().Count);
			Assert.AreEqual(0,_countRecordReads,"Nobody took it: there is nothing to look for.");
			claimPrintJob.TryAgain();
			await claimPrintJob.WhenTried();
			Assert.AreEqual(0,claimPrintJob.ListFailed.Count);
			Assert.AreEqual(1,_countRecordReads,"First whether it is recorded meanwhile.");
			Assert.AreEqual(5,Fake.Calls.Count);
			Assert.AreEqual(2,GetKeys().Count);
		}

		[TestMethod]
		public async Task TryAgain_RecordedMeanwhile_IsNotSentAgain() {
			Refuse(1,409,"claim_seat_held");
			ClaimPrintJob claimPrintJob=MakeJob();
			claimPrintJob.Mark(81,"W",5);
			_isRecorded=true;
			claimPrintJob.TryAgain();
			await claimPrintJob.WhenTried();
			Assert.AreEqual(0,claimPrintJob.ListFailed.Count);
			Assert.AreEqual(1,Fake.Calls.Count);
		}

		[TestMethod]
		public async Task AnswerLost_ButRecorded_NothingToSay_OneKey() {
			Lose();
			_isRecorded=true;
			ClaimPrintJob claimPrintJob=MakeJob();
			claimPrintJob.Mark(81,"W",5);
			await claimPrintJob.WhenTried();
			Assert.AreEqual(0,claimPrintJob.ListFailed.Count);
			CollectionAssert.AreEqual(new double[] { 1,2,4 },_listWaits);
			Assert.AreEqual(1,GetKeys().Count);
		}

		[TestMethod]
		public async Task NoAnswer_NotAvailable_InDoubt_EachWithItsOwnReason() {
			Lose();
			ClaimPrintJob claimPrintJob=MakeJob();
			claimPrintJob.Mark(81,"W",5);
			await claimPrintJob.WhenTried();
			AssertFailed(claimPrintJob,"The OpenPMS API did not answer.");
			_server.Claims=new FakeClaimsApi();
			Refuse(1,503,"unavailable");
			claimPrintJob=MakeJob();
			claimPrintJob.Mark(81,"W",5);
			await claimPrintJob.WhenTried();
			AssertFailed(claimPrintJob,"The OpenPMS API is not available right now.");
			Assert.AreEqual(4,Fake.Calls.Count);
			_server.Claims=new FakeClaimsApi();
			Refuse(1,409,"save_in_doubt");
			int countRecordReads=_countRecordReads;
			claimPrintJob=MakeJob();
			claimPrintJob.Mark(81,"W",5);
			await claimPrintJob.WhenTried();
			AssertFailed(claimPrintJob,"It is not known whether this claim was marked as sent.");
			Assert.AreEqual(1,Fake.Calls.Count,"In doubt: not repeated.");
			Assert.AreEqual(countRecordReads+1,_countRecordReads);
		}

		[TestMethod]
		public async Task StillAtWork_AskedAgainForTwoAndAHalfMinutes_OneKey() {
			Refuse(1,409,"idempotency_in_progress");
			ClaimPrintJob claimPrintJob=MakeJob();
			claimPrintJob.Mark(81,"W",5);
			await claimPrintJob.WhenTried();
			AssertFailed(claimPrintJob,"It is not known whether this claim was marked as sent.");
			Assert.AreEqual(150,_listWaits.Sum());
			Assert.AreEqual(1,GetKeys().Count);
			_server.Claims=new FakeClaimsApi();
			Refuse(3,409,"idempotency_in_progress");
			Take();
			claimPrintJob=MakeJob();
			claimPrintJob.Mark(81,"W",5);
			await claimPrintJob.WhenTried();
			Assert.AreEqual(0,claimPrintJob.ListFailed.Count);
		}

		[TestMethod]
		public void OneOfThreeClaimsRefused_TheOthersMarked_NotRepeated_TheApisWords() {
			Fake.Answer("markClaimsPrinted",x => ((long)x.BodyJson!["ClaimNums"]![0]!)==82 ? FakeClaimsApi.Problem(409,"claim_seat_held","This claim waits for its seat.",null,"") : FakeClaimsApi.Json(200,new { }));
			ClaimPrintJob claimPrintJob=MakeJob();
			CollectionAssert.AreEqual(new[] { true,false,true },new long[] { 81,82,83 }.Select(x => claimPrintJob.Mark(x,"W",5)).ToArray());
			Assert.IsFalse(claimPrintJob.IsTrying);
			AssertFailed(claimPrintJob,"This claim waits for its seat.");
			Assert.AreEqual(82,claimPrintJob.ListFailed.Single().ClaimNum);
			Assert.AreEqual(3,Fake.Calls.Count);
			Assert.AreEqual(3,GetKeys().Count);
		}

		private static ProblemQuestion MakeQuestion() {
			return new ProblemQuestion { Code="next_insurance_claims",Text="What about the next insurance?",Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Value="DoNothing",Label="Do nothing" } } };
		}

		[TestMethod]
		public async Task Question_AskedOnce_WhateverIsRepeatedAfterIt() {
			Fake.AnswerProblem("markClaimsPrinted",409,ApiClaims.CodeQuestion,"A question.",MakeQuestion());
			Refuse(1,409,"record_busy");
			Fake.AnswerProblem("markClaimsPrinted",409,ApiClaims.CodeQuestion,"A question.",MakeQuestion());
			Take();
			int countAsked=0;
			B.ClaimsNextInsurance.FuncAskProgram=x => {
				countAsked++;
				return "DoNothing";
			};
			ClaimPrintJob claimPrintJob=MakeJob();
			claimPrintJob.Mark(81,"W",5);
			await claimPrintJob.WhenTried();
			Assert.AreEqual(0,claimPrintJob.ListFailed.Count);
			Assert.AreEqual(1,countAsked);
			List<string> listKeys=Fake.Calls.Select(x => x.IdempotencyKey).ToList();
			Assert.AreEqual(4,listKeys.Count);
			Assert.AreEqual(listKeys[0],listKeys[2],"The request without an answer.");
			Assert.AreEqual(listKeys[1],listKeys[3],"The request with it.");
			Assert.AreNotEqual(listKeys[0],listKeys[1]);
		}

		[TestMethod]
		public void QuestionCancelled_IsSaid() {
			Fake.AnswerProblem("markClaimsPrinted",409,ApiClaims.CodeQuestion,"A question.",MakeQuestion());
			B.ClaimsNextInsurance.FuncAskProgram=x => null;
			ClaimPrintJob claimPrintJob=MakeJob();
			Assert.IsFalse(claimPrintJob.Mark(81,"W",5));
			AssertFailed(claimPrintJob,"You cancelled the question that was asked.");
		}

		private List<string> Follow(ClaimPrintJob claimPrintJob,Func<Form,bool> funcActOn,params long[] arrayClaimNums) {
			return WindowRig.Run(() => {
				SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
				foreach(long claimNum in arrayClaimNums) {
					claimPrintJob.Mark(claimNum,"W",5);
				}
				Task task=ClaimPrintL.FollowAsync(claimPrintJob);
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(60);
				while(!task.IsCompleted) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"The print's end did not come.");
					Application.DoEvents();
					Thread.Sleep(5);
				}
				Assert.IsTrue(task.IsCompletedSuccessfully);
			},funcActOn);
		}

		private static string Flat(string text) => Regex.Replace(text,@"\s+"," ");

		[TestMethod]
		public void OneMessageForThePrint_NamesEachClaim_RetryMarksWithoutPrinting() {
			Refuse(8,409,"record_busy");
			Take();
			ClaimPrintJob claimPrintJob=MakeJob();
			List<string> listMessages=Follow(claimPrintJob,form => {
				IButtonControl buttonRetry=(IButtonControl)GetControls(form).Single(x => x.Text.Replace("&","")=="Retry");
				form.BeginInvoke(new Action(() => buttonRetry.PerformClick()));
				return true;
			},81,82);
			Assert.AreEqual(1,listMessages.Count,string.Join("\n---\n",listMessages));
			string message=Flat(listMessages.Single());
			StringAssert.Contains(message,"These claims were printed, but they are not marked as sent: Example, Pat81, 3/10/2026, Fictional Dental Someone else is saving this claim right now."
				+" Example, Pat82, 3/10/2026, Fictional Dental Someone else is saving this claim right now."
				+" Do not send them electronically as well. Retry marks them as sent; nothing is printed again.");
			Assert.AreEqual(0,claimPrintJob.ListFailed.Count);
			Assert.AreEqual(10,Fake.Calls.Count(x => x.OperationId=="markClaimsPrinted"));
		}

		[TestMethod]
		public void Cancelled_IsNotSaidAgain_AllMarked_SaysNothing() {
			Refuse(1,422,"unprocessable","The claim is locked.");
			List<string> listMessages=Follow(MakeJob(),form => false,81);
			StringAssert.Contains(Flat(listMessages.Single()),"This claim was printed, but it is not marked as sent: Example, Pat81, 3/10/2026, Fictional Dental The claim is locked."
				+" Do not send it electronically as well.");
			_server.Claims=new FakeClaimsApi();
			Take();
			Assert.AreEqual(0,Follow(MakeJob(),form => false,81).Count);
		}

		private static IEnumerable<Control> GetControls(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(GetControls(x)));
		}

		///<summary>A printer that fails at a later claim ends the loop only: the claims printed before it are finished, and the lists are filled again.</summary>
		[TestMethod]
		public void SendClaims_PrinterFails_ThePrintedOnesAreFinished() {
			string body=ClaimsReviewFailureTests.MethodBody(ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Forms","FormClaimsSend.cs"),"private void toolBarButPrint_Click(");
			string bodyFromPrint=body.Substring(body.IndexOf("formClaimPrint.PrintImmediate(",StringComparison.Ordinal));
			Assert.IsFalse(Regex.IsMatch(bodyFromPrint,@"\breturn\b"));
			ClaimsReviewFailureTests.AssertBefore(bodyFromPrint,"isStopped=true;","claimPrintJob.Mark(");
			ClaimsReviewFailureTests.AssertBefore(bodyFromPrint,"claimPrintJob.Mark(","ClaimL.PromptForPrimaryOrSecondaryClaim(");
			ClaimsReviewFailureTests.AssertBefore(bodyFromPrint,"ClaimPrintL.FollowAsync(claimPrintJob,this);","FillGrid(rememberSelection:isStopped);");
			ClaimsReviewFailureTests.AssertBefore(bodyFromPrint,"FillGrid(rememberSelection:isStopped);","FillHistory();");
		}

		///<summary>Every place that prints a claim says what is not marked; the program waits for it before it ends, but not when Windows ends the session.</summary>
		[TestMethod]
		public void EveryPrint_IsFollowed_AndWaitedForAtTheEnd() {
			(string file,int count)[] arrayPrints={ ("Forms/FormClaimsSend.cs",1),("Forms/FormClaimPrint.cs",2),("Forms/FormClaimPrint.Reads.cs",1),("Forms/FormClaimEdit.cs",1),("Forms/FormClaimsHeld.cs",1),
				("Logic/ClaimL.cs",2) };
			foreach((string file,int count) in arrayPrints) {
				string source=ClaimsReviewFailureTests.ReadSource(new[] { "OpenPmsDental" }.Concat(file.Split('/')).ToArray());
				Assert.AreEqual(count,Regex.Matches(source,@"claimPrintJob\.Mark\(").Count,file);
				Assert.AreEqual(count,Regex.Matches(source,@"ClaimPrintL\.FollowAsync\(claimPrintJob").Count,file);
				Assert.IsFalse(source.Contains("EtransType.ClaimPrinted,0,"),file+": past the job.");
			}
			string sourceMain=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Main Modules","FormOpenDental.cs");
			StringAssert.Contains(sourceMain,"if(e.CloseReason==CloseReason.UserClosing || e.CloseReason==CloseReason.ApplicationExitCall) {");
			StringAssert.Contains(ClaimsReviewFailureTests.MethodBody(sourceMain,"private void FinishLogOff("),"ClaimPrints_WaitForAll();");
		}
	}
}
