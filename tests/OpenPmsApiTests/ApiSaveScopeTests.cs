// API-READS, piece G12 (docs/specs/api-reads.md, sections 1.2, 4.1 and 4.2; docs/port-notes/READS-G.md): a save names the screen it was made from, and its answer fills it. The program's own operations,
// session and transport against the stand-in, and an open screen that follows the events: what is asked after each kind of answer, counted, and that nothing old is drawn. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class ApiSaveScopeTests {
		private const long PATNUM=7;

		///<summary>What the API does with a screen that a save names.</summary>
		private enum Brings {
			There,
			LeftOut,
			NotAllowed,
			Failed,
			///<summary>An API that does not know the header.</summary>
			Nothing,
			///<summary>There, without its Openpms-As-Of.</summary>
			WithoutAsOf,
			///<summary>There, with a body that the screen can't use.</summary>
			Unusable
		}

		private enum EventComes {
			Never,
			BeforeTheAnswer,
			AfterTheAnswer
		}

		#region The rig
		///<summary>The API's side: one number for each change; the family's screen shows the number of changes, and the account's.</summary>
		private sealed class Practice {
			private readonly object _lock=new object();
			private readonly Dictionary<string,(long num,string key)> _dictKeys=new Dictionary<string,(long num,string key)>();
			public long Num=100;
			public Brings Brings;
			public long[] PatNumsCovered={ PATNUM };
			public bool IsSaveWithoutAsOf;
			///<summary>The next save is done, and its answer is a failure of the server.</summary>
			public bool IsNextAnswerLost;
			///<summary>So many saves are refused.</summary>
			public int CountToRefuse;
			public int CountSaved;
			///<summary>After a save was done and before its answer.</summary>
			public Action<long>? ActionSaved;
			///<summary>While set, a read waits for it after it has read.</summary>
			public ManualResetEventSlim? HoldReads;

			public FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
				string path=recordedRequest.PathAndQuery.Split('?')[0].Substring("/api/v1".Length);
				if(path.StartsWith("/auth",StringComparison.Ordinal)) {
					return null;
				}
				if(recordedRequest.Method=="GET") {
					return Read(path,recordedRequest);
				}
				long num;
				bool isReplayed=false;
				lock(_lock) {
					if(CountToRefuse>0) {
						CountToRefuse--;
						return new FakeRawAnswer { Status=409,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now.\",\"status\":409,\"code\":\"in_use\"}") };
					}
					string key=recordedRequest.GetHeader("Idempotency-Key");
					if(key!="" && _dictKeys.TryGetValue(key,out (long num,string key) entry)) {
						num=entry.num;
						isReplayed=true;
					}
					else {
						num=++Num;
						CountSaved++;
						if(key!="") {
							_dictKeys[key]=(num,key);
						}
					}
				}
				if(!isReplayed) {
					ActionSaved?.Invoke(num);
				}
				if(IsNextAnswerLost) {
					IsNextAnswerLost=false;
					return new FakeRawAnswer { Status=500,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"It failed.\",\"status\":500}") };
				}
				JsonObject jsonObject=recordedRequest.Method=="DELETE" ? new JsonObject() : new JsonObject { ["RecallNum"]=5 };
				string header=recordedRequest.GetHeader("Openpms-Screen");
				if(header!="" && Brings!=Brings.Nothing) {
					jsonObject["Screen"]=MakeScreen(header);
				}
				FakeRawAnswer fakeRawAnswer=new FakeRawAnswer { Status=jsonObject.Count==0 ? 204 : 200,Body=jsonObject.Count==0 ? new byte[0] : Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) };
				if(!IsSaveWithoutAsOf) {
					fakeRawAnswer.DictHeaders["Openpms-As-Of"]="s1."+num;
				}
				if(isReplayed) {
					fakeRawAnswer.DictHeaders["Idempotent-Replayed"]="true";
				}
				return fakeRawAnswer;
			}

			private FakeRawAnswer Read(string path,RecordedRequest recordedRequest) {
				if(path.StartsWith("/claimpayments/",StringComparison.Ordinal)) {
					return new FakeRawAnswer { Body=Encoding.UTF8.GetBytes("{\"ClaimPaymentNum\":9}"),DictHeaders=new Dictionary<string,string> { ["ETag"]="\"p1\"" } };
				}
				long num=Num;
				bool isUnchanged=recordedRequest.GetHeader("If-None-Match")=="\"e"+num+"\"";
				byte[] arrayBody=isUnchanged ? new byte[0] : Encoding.UTF8.GetBytes(MakeBody(num).ToJsonString());
				HoldReads?.Wait(TimeSpan.FromSeconds(20));
				return new FakeRawAnswer { Status=isUnchanged ? 304 : 200,Body=arrayBody,DictHeaders=new Dictionary<string,string> { ["Openpms-As-Of"]="s1."+num,["ETag"]="\"e"+num+"\"" } };
			}

			private JsonObject MakeBody(long num) {
				return new JsonObject { ["State"]=num,["Covers"]=new JsonArray(PatNumsCovered.Select(x => (JsonNode)x).ToArray()) };
			}

			private JsonObject MakeScreen(string header) {
				JsonObject jsonObject=new JsonObject { ["Operation"]=header.Split('?')[0] };
				switch(Brings) {
					case Brings.LeftOut:
					case Brings.NotAllowed:
						jsonObject["Result"]=Brings.ToString();
						return jsonObject;
					case Brings.Failed:
						jsonObject["Result"]="Failed";
						jsonObject["Code"]="database_down";
						return jsonObject;
				}
				jsonObject["Result"]="There";
				jsonObject["ETag"]="\"e"+Num+"\"";
				if(Brings!=Brings.WithoutAsOf) {
					jsonObject["AsOf"]="s1."+Num;
				}
				jsonObject["Body"]=Brings==Brings.Unusable ? new JsonObject { ["State"]=Num } : MakeBody(Num);
				return jsonObject;
			}
		}

		///<summary>An open screen of one patient.</summary>
		private sealed class OpenScreen:IDisposable {
			private readonly Rig _rig;
			private readonly ApiCall _apiCall;
			public readonly ApiScreenRefresh<JsonObject> Refresh;
			///<summary>The states drawn, in this order.</summary>
			public readonly List<long> ListDrawn=new List<long>();
			public readonly List<ApiScreenQuestion> ListQuestions=new List<ApiScreenQuestion>();
			public int CountReading;
			public bool IsDrawingFailing;

			///<summary>A question was begun and its answer is not taken yet. Something is missing then, and no time is known at which to ask.</summary>
			public bool IsAsking => Volatile.Read(ref CountReading)!=0 || (Refresh.Freshness.IsOutOfDate && Refresh.Freshness.GetWait()==null);

			public OpenScreen(Rig rig,ApiOperation apiOperation) {
				_rig=rig;
				_apiCall=MakeCall(apiOperation);
				ApiScreenDescription apiScreenDescription=new ApiScreenDescription(apiOperation.OperationId,new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"recall.*","patient.*") }),
					new ApiScreenScope(new[] { PATNUM }),TimeZoneInfo.Utc);
				Refresh=new ApiScreenRefresh<JsonObject>(apiScreenDescription,ReadAsync,Draw,rig.QueueWindow.Add,rig.Stream,rig.Clock,rig.Log,
					new ApiScreenInSaves<JsonObject>(ApiNamedScreen.Of(_apiCall,typeof(JsonObject)),x => MakeAnswer(x.AsOf!.Value,x.GetValue<JsonObject>(),x.ETag)));
			}

			private static ApiCall MakeCall(ApiOperation apiOperation) {
				return new ApiCall(apiOperation) { PathValues=new Dictionary<string,long> { { "PatNum",PATNUM } } };
			}

			private ApiScreenAnswer<JsonObject> MakeAnswer(ApiAsOf asOf,JsonObject? jsonObject,string eTag) {
				return new ApiScreenAnswer<JsonObject>(asOf,jsonObject,jsonObject==null ? null : ApiCovers.Read(_apiCall.Operation,jsonObject),eTag:eTag);
			}

			private async System.Threading.Tasks.Task<ApiScreenAnswer<JsonObject>?> ReadAsync(ApiScreenQuestion apiScreenQuestion,CancellationToken cancellationToken) {
				Interlocked.Increment(ref CountReading);
				try {
					lock(ListQuestions) {
						ListQuestions.Add(apiScreenQuestion);
					}
					ApiCall apiCall=MakeCall(_apiCall.Operation);
					apiCall.IsBackground=apiScreenQuestion.Why==ApiScreenWhy.ByItself;
					apiCall.IfNoneMatch=apiScreenQuestion.ETag=="" ? null : apiScreenQuestion.ETag;
					ApiResponse<JsonObject> apiResponse=await _rig.Session.SendAsync<JsonObject>(apiCall).ConfigureAwait(false);
					return MakeAnswer(apiResponse.AsOf!.Value,apiResponse.Value,apiResponse.ETag);
				}
				finally {
					Interlocked.Decrement(ref CountReading);
				}
			}

			private void Draw(JsonObject jsonObject) {
				if(IsDrawingFailing) {
					throw new InvalidOperationException("The drawing failed.");
				}
				ListDrawn.Add((long)jsonObject["State"]!);
			}

			public OpenScreen Open() {
				Refresh.Start();
				_rig.Settle();
				Assert.AreEqual(1,ListQuestions.Count);
				ListQuestions.Clear();
				ListDrawn.Clear();
				return this;
			}

			public void Dispose() {
				Refresh.Dispose();
			}
		}

		private sealed class Rig:IDisposable {
			public readonly FakeApiServer Server=ApiTestKit.StartServer();
			public readonly Practice Practice=new Practice();
			public readonly TimersClock Clock=new TimersClock();
			public readonly ApiEventStream Stream;
			public readonly ApiSession Session;
			public readonly List<string> ListLog=new List<string>();
			///<summary>The window's thread: what waits here is done by Settle.</summary>
			public readonly ConcurrentQueueOfActions QueueWindow=new ConcurrentQueueOfActions();
			public readonly OpenScreen Family;
			private readonly ApiTransport _apiTransport;
			private readonly List<OpenScreen> _listScreens=new List<OpenScreen>();

			public Rig() {
				Server.FuncRaw=Practice.Answer;
				_apiTransport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(_apiTransport,TimeProvider.System,3,ApiAuthMethod.Password,"WORKSTATION-1",null);
				Stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),Clock,isPosition:true,Log);
				Stream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.UnixEpoch),out _);
				Family=OpenAnother(ApiOperations.GetFamilyModule);
				Server.ClearRequests();
			}

			public OpenScreen OpenAnother(ApiOperation apiOperation) {
				OpenScreen openScreen=new OpenScreen(this,apiOperation);
				_listScreens.Add(openScreen);
				return openScreen.Open();
			}

			public void Log(string line) {
				lock(ListLog) {
					ListLog.Add(line);
				}
			}

			///<summary>The event of a change arrives.</summary>
			public void Happens(long num,long patNum=PATNUM) {
				ApiEvent apiEvent=new ApiEvent { EventNum=num,Type="recall.updated",PatNum=patNum };
				if(Stream.History.Add(apiEvent,out _)) {
					_listScreens.ForEach(x => x.Refresh.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1")));
				}
			}

			///<summary>A save through the place that all areas share.</summary>
			public ApiResponse<JsonObject> SetStatus(object? saved=null) {
				ApiCall apiCall=new ApiCall(ApiOperations.SetRecallStatus) { PathValues=new Dictionary<string,long> { { "RecallNum",5 } },Body=new JsonObject { ["RecallStatus"]=2 } };
				return SendKept<JsonObject>(apiCall,saved??new object());
			}

			///<summary>A save that answers 204, or 200 with the screen alone.</summary>
			public ApiResponse<ApiEmpty> Delete() {
				return SendKept<ApiEmpty>(new ApiCall(ApiOperations.DeleteRecall) { PathValues=new Dictionary<string,long> { { "RecallNum",5 } },IfMatch="\"r1\"" },new object());
			}

			private ApiResponse<T> SendKept<T>(ApiCall apiCall,object saved) where T:class {
				string signature=apiCall.Operation.OperationId;
				ApiKeptSave apiKeptSave=Session.KeptSaves.Get(saved,signature)??new ApiKeptSave(signature,"",apiCall.Body as JsonObject??new JsonObject());
				ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(Session,saved,apiKeptSave,apiCall);
				Session.KeptSaves.Forget(saved);
				Assert.IsNull(apiCall.Screen,"The same call may be sent again, for another screen.");
				return apiResponse;
			}

			///<summary>Ten seconds pass, with whatever is asked and drawn in them.</summary>
			public void Settle() {
				for(int i=0;i<10;i++) {
					Thread.Sleep(5);
					TakeAnswers();
					Clock.Advance(TimeSpan.FromSeconds(1));
				}
				TakeAnswers();//what the last second asked
			}

			///<summary>Until no question is on its way: not one that no thread has begun yet, and not one whose answer waits for the window.</summary>
			private void TakeAnswers() {
				do {
					ApiEventsFollowedTests.WaitUntil(() => QueueWindow.Count>0 || !_listScreens.Any(x => x.IsAsking),"the reads");
					QueueWindow.RunAll();
				}
				while(_listScreens.Any(x => x.IsAsking));
			}

			///<summary>Every save sent, with the screen it named.</summary>
			public List<string> GetNamed() {
				return Server.GetRequests().Where(x => x.Method!="GET").Select(x => x.GetHeader("Openpms-Screen")).ToList();
			}

			public void Dispose() {
				_listScreens.ForEach(x => x.Dispose());
				Stream.Dispose();
				_apiTransport.Dispose();
				Server.Dispose();
			}
		}

		///<summary>What was given to a window's thread and not yet done.</summary>
		private sealed class ConcurrentQueueOfActions {
			private readonly ConcurrentQueue<Action> _queue=new ConcurrentQueue<Action>();

			public int Count => _queue.Count;

			public void Add(Action action) {
				_queue.Enqueue(action);
			}

			public void RunAll() {
				while(_queue.TryDequeue(out Action? action)) {
					action();
				}
			}
		}

		///<summary>For a save that answers with a value and one that answers with none, with the event at each moment.</summary>
		private static void ForEachSave(Action<Rig,Func<ApiAsOf?>,string> action,Action<Practice>? actionSetUp=null) {
			foreach(bool isDelete in new[] { false,true }) {
				foreach(EventComes eventComes in Enum.GetValues<EventComes>()) {
					using Rig rig=new Rig();
					actionSetUp?.Invoke(rig.Practice);
					long numSaved=0;
					rig.Practice.ActionSaved=x => {
						numSaved=x;
						if(eventComes==EventComes.BeforeTheAnswer) {
							rig.Happens(x);
						}
					};
					string what=(isDelete ? "deleteRecall" : "setRecallStatus")+", event "+eventComes;
					action(rig,() => {
						ApiAsOf? asOf;
						if(isDelete) {
							asOf=rig.Delete().AsOf;
						}
						else {
							ApiResponse<JsonObject> apiResponse=rig.SetStatus();
							Assert.AreEqual(5L,(long)apiResponse.Value!["RecallNum"]!,what);
							Assert.IsFalse(apiResponse.Value.ContainsKey("Screen"),what);
							asOf=apiResponse.AsOf;
						}
						if(eventComes==EventComes.AfterTheAnswer) {
							rig.Happens(numSaved);
						}
						return asOf;
					},what);
				}
			}
		}
		#endregion The rig

		#region What is asked after a save
		///<summary>The budget of section 1.2: no call after a save that brings its screen.</summary>
		[TestMethod]
		public void AfterASaveThatBringsItsScreen_NothingIsAsked() {
			ForEachSave((rig,save,what) => {
				using(ApiSaveScope.For(rig.Family.Refresh)) {
					Assert.AreEqual(new ApiAsOf("s1",101),save(),what);
				}
				Assert.AreEqual(0,rig.Family.ListDrawn.Count,"Drawn by the window's own thread only.");
				rig.Settle();
				CollectionAssert.AreEqual(new[] { "getFamilyModule?PatNum=7" },rig.GetNamed(),what);
				CollectionAssert.AreEqual(new long[] { 101 },rig.Family.ListDrawn,what);
				Assert.AreEqual(0,rig.Family.ListQuestions.Count,what);
				Assert.AreEqual(new ApiAsOf("s1",101),rig.Family.Refresh.Shows,what);
			});
		}

		///<summary>The budget's other half: whatever became of the screen, the save is done, and the screen is asked for once, in the background.</summary>
		[TestMethod]
		public void AfterASaveThatDoesNotBringIt_TheScreenIsAskedForOnce() {
			foreach(Brings brings in new[] { Brings.LeftOut,Brings.Failed,Brings.Nothing,Brings.WithoutAsOf,Brings.Unusable }) {
				ForEachSave((rig,save,what) => {
					using(ApiSaveScope.For(rig.Family.Refresh)) {
						Assert.AreEqual(new ApiAsOf("s1",101),save(),what);
					}
					rig.Settle();
					CollectionAssert.AreEqual(new[] { "getFamilyModule?PatNum=7" },rig.GetNamed(),brings+", "+what);
					CollectionAssert.AreEqual(new long[] { 101 },rig.Family.ListDrawn,brings+", "+what);
					Assert.AreEqual(1,rig.Family.ListQuestions.Count,brings+", "+what);
					Assert.AreEqual(ApiScreenWhy.ByItself,rig.Family.ListQuestions[0].Why);
				},x => x.Brings=brings);
			}
		}

		///<summary>What the user may not see is not asked for because of the save.</summary>
		[TestMethod]
		public void AScreenThatTheUserMayNotSee_IsNotAskedFor() {
			using Rig rig=new Rig();
			rig.Practice.Brings=Brings.NotAllowed;
			using(ApiSaveScope.For(rig.Family.Refresh)) {
				rig.SetStatus();
			}
			rig.Settle();
			Assert.AreEqual(1,rig.Practice.CountSaved);
			Assert.AreEqual(0,rig.Family.ListQuestions.Count);
			Assert.AreEqual(0,rig.Family.ListDrawn.Count);
		}

		///<summary>A save whose event could not be written: no number says whether an answer has it, so the screen is asked for after it.</summary>
		[TestMethod]
		public void AfterASaveWithoutANumber_TheScreenIsAskedForOnce() {
			using Rig rig=new Rig();
			rig.Practice.IsSaveWithoutAsOf=true;
			using(ApiSaveScope.For(rig.Family.Refresh)) {
				Assert.IsNull(rig.SetStatus().AsOf);
			}
			rig.Settle();
			CollectionAssert.AreEqual(new long[] { 101 },rig.Family.ListDrawn);
			Assert.AreEqual(1,rig.Family.ListQuestions.Count);
		}

		[TestMethod]
		public void ARefusedSave_AsksNothing_AndOneThatMayBeDone_AsksOnce() {
			using Rig rig=new Rig();
			rig.Practice.CountToRefuse=1;
			using(ApiSaveScope.For(rig.Family.Refresh)) {
				Assert.ThrowsExactly<ApiInUseException>(() => rig.SetStatus());
			}
			rig.Settle();
			Assert.AreEqual(0,rig.Family.ListQuestions.Count);
			rig.Practice.IsNextAnswerLost=true;
			using(ApiSaveScope.For(rig.Family.Refresh)) {
				Assert.AreEqual(500,Assert.ThrowsExactly<ApiException>(() => rig.SetStatus()).Status);
			}
			rig.Settle();
			Assert.AreEqual(1,rig.Family.ListQuestions.Count);
			CollectionAssert.AreEqual(new long[] { 101 },rig.Family.ListDrawn);
		}

		///<summary>The same Idempotency-Key is the same save, with the screen's header or without it; its answer has the screen as it is now.</summary>
		[TestMethod]
		public void ARepeatedSave_IsDoneOnce_AndBringsTheScreenAsItIsNow() {
			foreach(bool isNamedFirst in new[] { true,false }) {
				using Rig rig=new Rig();
				object saved=new Dictionary<string,string>();//a window's own row
				rig.Practice.IsNextAnswerLost=true;
				using(ApiSaveScope.For(isNamedFirst ? rig.Family.Refresh : null)) {
					Assert.ThrowsExactly<ApiException>(() => rig.SetStatus(saved));
				}
				rig.Settle();
				int countBefore=rig.Family.ListQuestions.Count;
				Assert.AreEqual(isNamedFirst ? 1 : 0,countBefore);
				rig.Practice.Num=105;//others saved in between; their events are still on their way
				using(ApiSaveScope.For(rig.Family.Refresh)) {
					ApiResponse<JsonObject> apiResponse=rig.SetStatus(saved);
					Assert.IsTrue(apiResponse.IsReplayed);
					Assert.AreEqual(new ApiAsOf("s1",101),apiResponse.AsOf);
				}
				rig.Settle();
				Assert.AreEqual(1,rig.Practice.CountSaved);
				Assert.AreEqual(1,rig.Server.GetRequests().Where(x => x.Method=="POST").Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
				CollectionAssert.AreEqual(new[] { isNamedFirst ? "getFamilyModule?PatNum=7" : "","getFamilyModule?PatNum=7" },rig.GetNamed());
				Assert.AreEqual(105L,rig.Family.ListDrawn.Last());
				Assert.AreEqual(countBefore,rig.Family.ListQuestions.Count,"Nothing is asked after it.");
				rig.Happens(105);
				rig.Settle();
				Assert.AreEqual(countBefore,rig.Family.ListQuestions.Count,"It is shown already.");
			}
		}
		#endregion What is asked after a save

		#region Never the old state again
		///<summary>An answer from before the save comes after it: while the window is busy, and after it has drawn what the save brought.</summary>
		[TestMethod]
		public void AnAnswerFromBeforeTheSave_IsNeverDrawn() {
			foreach(Brings brings in new[] { Brings.There,Brings.LeftOut }) {
				foreach(bool isWindowBusy in new[] { true,false }) {
					using Rig rig=new Rig();
					rig.Practice.Brings=brings;
					using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
					rig.Practice.HoldReads=manualResetEventSlim;
					rig.Family.Refresh.Refresh();
					ApiEventsFollowedTests.WaitUntil(() => rig.Server.GetRequests().Count==1,"the read is under way");
					using(ApiSaveScope.For(rig.Family.Refresh)) {
						rig.SetStatus();
					}
					if(!isWindowBusy) {
						rig.QueueWindow.RunAll();
					}
					manualResetEventSlim.Set();
					rig.Settle();
					CollectionAssert.AreEqual(new long[] { 101 },rig.Family.ListDrawn,brings+", busy "+isWindowBusy);
					Assert.AreEqual(brings==Brings.There ? 1 : 2,rig.Family.ListQuestions.Count);
				}
			}
		}

		///<summary>Between the save's answer and the moment the window draws it, an event asks nothing, however long that takes.</summary>
		[TestMethod]
		public void WhileTheWindowIsBusy_NothingIsAsked() {
			using Rig rig=new Rig();
			using(ApiSaveScope.For(rig.Family.Refresh)) {
				rig.SetStatus();
			}
			for(int i=0;i<5;i++) {
				rig.Clock.Advance(TimeSpan.FromSeconds(1));
				rig.Happens(101);
				Thread.Sleep(5);
			}
			Assert.AreEqual(0,rig.Family.ListQuestions.Count);
			Assert.AreEqual(1,rig.QueueWindow.Count);
			rig.Settle();
			CollectionAssert.AreEqual(new long[] { 101 },rig.Family.ListDrawn);
			Assert.AreEqual(0,rig.Family.ListQuestions.Count);
		}

		///<summary>The save moves patient 8 into the screen. An event of 8 that came before was of no concern then; it is judged once more by what the save brought.</summary>
		[TestMethod]
		public void WhatASaveBrings_IsJudgedByEveryEventAboveItsNumber() {
			foreach(bool isAbove in new[] { true,false }) {
				using Rig rig=new Rig();
				rig.Practice.PatNumsCovered=new[] { PATNUM,8 };
				rig.Practice.ActionSaved=x => rig.Happens(isAbove ? 102 : 101,patNum:8);
				using(ApiSaveScope.For(rig.Family.Refresh)) {
					rig.SetStatus();
				}
				rig.Practice.Num=isAbove ? 102 : 101;
				rig.Settle();
				Assert.AreEqual(isAbove ? 1 : 0,rig.Family.ListQuestions.Count);
				Assert.AreEqual(isAbove ? 102L : 101L,rig.Family.ListDrawn.Last());
			}
		}

		///<summary>The next question names the version of what is shown, and that is what the save brought.</summary>
		[TestMethod]
		public void TheNextQuestion_HasTheVersionThatTheSaveBrought() {
			using Rig rig=new Rig();
			using(ApiSaveScope.For(rig.Family.Refresh)) {
				rig.SetStatus();
			}
			rig.Settle();
			rig.Happens(102);//of something else of the patient: the screen stays as it is
			rig.Settle();
			Assert.AreEqual("\"e101\"",rig.Family.ListQuestions.First().ETag);
			Assert.AreEqual(304,rig.Server.GetRequests().First(x => x.Method=="GET").StatusAnswer);
			//A drawing that failed: nobody knows what is on the screen, so the whole is asked for.
			rig.Family.ListQuestions.Clear();
			rig.Practice.Num=102;
			rig.Family.IsDrawingFailing=true;
			using(ApiSaveScope.For(rig.Family.Refresh)) {
				rig.SetStatus();
			}
			rig.QueueWindow.RunAll();
			rig.Family.IsDrawingFailing=false;
			rig.Settle();
			Assert.AreEqual("",rig.Family.ListQuestions.Single().ETag);
			Assert.AreEqual(103L,rig.Family.ListDrawn.Last());
		}
		#endregion Never the old state again

		#region Whose save it is
		///<summary>Two areas that send in their own ways, one of them past ApiKeptSaves.</summary>
		[TestMethod]
		public void EveryAreasSaves_NameTheScreen() {
			using Rig rig=new Rig();
			OpenScreen openScreenAccount=rig.OpenAnother(ApiOperations.GetAccountModule);
			rig.Server.ClearRequests();
			ApiRows.FuncGetSessionOverride=() => rig.Session;
			ApiClaims.FuncGetSessionOverride=() => rig.Session;
			ApiRouting.FuncIsRoutedOverride=x => true;
			try {
				using(ApiSaveScope.For(openScreenAccount.Refresh)) {
					new AreaCalls(ApiArea.TasksCommlog,"notes are").Save<ApiEmpty>(new object(),ApiOperations.DeleteCommlog,null,new Dictionary<string,long> { { "CommlogNum",4 } },() => "\"c1\"");
					ApiClaims.DeleteClaimPayment(9);
				}
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
				ApiClaims.FuncGetSessionOverride=null;
				ApiRows.FuncGetSessionOverride=null;
			}
			rig.Settle();
			CollectionAssert.AreEqual(new[] { "getAccountModule?PatNum=7","getAccountModule?PatNum=7" },rig.GetNamed());
			CollectionAssert.AreEqual(new long[] { 102 },openScreenAccount.ListDrawn,"What the first brought lacks the second, which was answered before the window came to draw.");
			Assert.AreEqual(0,openScreenAccount.ListQuestions.Count);
		}

		///<summary>A window over a window: the innermost screen that the save can answer with is named; the other must have the save as well, and asks once.</summary>
		[TestMethod]
		public void OfTwoOpenScreens_OneIsNamed_AndTheOtherAsks() {
			using Rig rig=new Rig();
			OpenScreen openScreenAccount=rig.OpenAnother(ApiOperations.GetAccountModule);//no save of a recall answers with it
			rig.Server.ClearRequests();
			using(ApiSaveScope.For(rig.Family.Refresh)) {
				using(ApiSaveScope.For(openScreenAccount.Refresh)) {
					using(ApiSaveScope.For(rig.Family.Refresh)) {//the same once more: told once
						rig.SetStatus();
					}
				}
			}
			rig.Settle();
			CollectionAssert.AreEqual(new[] { "getFamilyModule?PatNum=7" },rig.GetNamed());
			Assert.AreEqual(0,rig.Family.ListQuestions.Count);
			Assert.AreEqual(1,openScreenAccount.ListQuestions.Count);
			CollectionAssert.AreEqual(new long[] { 101 },openScreenAccount.ListDrawn);
		}

		[TestMethod]
		public void OnlyWhatIsSavedMeanwhile_AndByAPerson_NamesTheScreen() {
			using Rig rig=new Rig();
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			Task task;
			using(ApiSaveScope.For(rig.Family.Refresh)) {
				Task.Run(() => rig.SetStatus()).GetAwaiter().GetResult();
				task=Task.Run(() => {//begun here and sent when the window is long closed
					manualResetEventSlim.Wait(TimeSpan.FromSeconds(20));
					rig.SetStatus();
				});
				rig.Session.Send<JsonObject>(new ApiCall(ApiOperations.SetRecallStatus) { PathValues=new Dictionary<string,long> { { "RecallNum",5 } },Body=new JsonObject(),IsBackground=true });
			}
			manualResetEventSlim.Set();
			task.GetAwaiter().GetResult();
			rig.SetStatus();
			CollectionAssert.AreEqual(new[] { "getFamilyModule?PatNum=7","","","" },rig.GetNamed());
		}

		[DllImport("user32.dll")]
		private static extern bool PostMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

		private const int BM_CLICK=0xF5;

		///<summary>The way a window uses it: around the dialog that it opens. A click there is a message from Windows, which knows nothing of who opened the dialog.</summary>
		[TestMethod]
		public void ASaveInADialog_NamesTheScreenBelow() {
			using Rig rig=new Rig();
			ApiSendAsyncTests.RunInWindow(form => {
				using Form formDialog=new Form { ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-5000,-5000) };
				Button button=new Button();
				button.Click+=(sender,e) => {
					rig.SetStatus();
					formDialog.Close();
				};
				formDialog.Controls.Add(button);
				formDialog.Shown+=(sender,e) => PostMessage(button.Handle,BM_CLICK,IntPtr.Zero,IntPtr.Zero);
				using(ApiSaveScope.For(rig.Family.Refresh)) {
					formDialog.ShowDialog();
				}
				rig.SetStatus();//the window below, after it
				return Task.CompletedTask;
			});
			CollectionAssert.AreEqual(new[] { "getFamilyModule?PatNum=7","" },rig.GetNamed());
		}
		#endregion Whose save it is

		#region One OK that is several saves
		[TestMethod]
		public void OfSeveralSaves_OnlyTheLastNamesTheScreen_AndNothingIsAsked() {
			foreach(EventComes eventComes in Enum.GetValues<EventComes>()) {
				using Rig rig=new Rig();
				rig.Practice.ActionSaved=x => {
					if(eventComes==EventComes.BeforeTheAnswer) {
						rig.Happens(x);
					}
				};
				using(ApiSaveScope.For(rig.Family.Refresh)) {
					using(ApiSaveScope apiSaveScope=ApiSaveScope.Several()) {
						for(int i=0;i<3;i++) {
							if(i==2) {
								apiSaveScope.Last();
							}
							rig.SetStatus();
							if(eventComes==EventComes.AfterTheAnswer) {
								rig.Happens(101+i);
							}
							rig.Clock.Advance(TimeSpan.FromMilliseconds(300));
						}
					}
				}
				rig.Settle();
				CollectionAssert.AreEqual(new[] { "","","getFamilyModule?PatNum=7" },rig.GetNamed(),eventComes.ToString());
				CollectionAssert.AreEqual(new long[] { 103 },rig.Family.ListDrawn,eventComes.ToString());
				Assert.AreEqual(0,rig.Family.ListQuestions.Count,eventComes.ToString());
			}
		}

		///<summary>The last save was not needed, or was refused: the ones before it are done, and the screen is asked for once.</summary>
		[TestMethod]
		public void OfSeveralSaves_WithoutALastOne_TheScreenIsAskedForOnceAtTheEnd() {
			foreach(bool isLastRefused in new[] { false,true }) {
				using Rig rig=new Rig();
				using(ApiSaveScope.For(rig.Family.Refresh)) {
					using(ApiSaveScope apiSaveScope=ApiSaveScope.Several()) {
						rig.SetStatus();
						rig.Happens(101);
						rig.Delete();
						rig.Happens(102);
						if(isLastRefused) {
							apiSaveScope.Last();
							rig.Practice.CountToRefuse=1;
							Assert.ThrowsExactly<ApiInUseException>(() => rig.SetStatus());
						}
						Thread.Sleep(20);
						Assert.AreEqual(0,rig.Family.ListQuestions.Count,"Not between them.");
					}
				}
				rig.Settle();
				Assert.AreEqual(1,rig.Family.ListQuestions.Count);
				CollectionAssert.AreEqual(new long[] { 102 },rig.Family.ListDrawn);
			}
		}

		[TestMethod]
		public void AScopeForAScreen_HasNoLastSave_AndNoneIsMadeForNoScreen() {
			using Rig rig=new Rig();
			using(ApiSaveScope? apiSaveScope=ApiSaveScope.For(rig.Family.Refresh)) {
				Assert.ThrowsExactly<InvalidOperationException>(() => apiSaveScope!.Last());
			}
			Assert.IsNull(ApiSaveScope.For(null));
			using(ApiSaveScope apiSaveScope=ApiSaveScope.Several()) {
				rig.SetStatus();
			}
			CollectionAssert.AreEqual(new[] { "" },rig.GetNamed());
		}
		#endregion One OK that is several saves

		#region Which screen the saves are for
		private class OpenWindow:IApiSavedScreen {
			ApiNamedScreen? IApiSavedScreen.GetNamed(ApiOperation apiOperationSave) => null;
			ApiFreshnessCall IApiSavedScreen.BeginSave(bool isScreenNamed) => throw new InvalidOperationException();
			void IApiSavedScreen.SaveDone(ApiFreshnessCall call,ApiAsOf? asOf) { }
			void IApiSavedScreen.SaveAnswered(ApiFreshnessCall call,ApiAsOf? asOf,ApiNamedScreenAnswer? apiNamedScreenAnswer) { }
			void IApiSavedScreen.SaveFailed(ApiFreshnessCall call,bool isOutcomeUnknown) { }
		}

		private sealed class OpenDialog:OpenWindow {
		}

		///<summary>What reads around a save finds the window it saves for, also below another one, and none that has ended.</summary>
		[TestMethod]
		public void TheScreenOfThatKind_IsTheInnermostThatIsOpen() {
			OpenWindow openWindow=new OpenWindow();
			OpenDialog openDialog=new OpenDialog();
			Assert.IsNull(ApiSaveScope.GetScreen<OpenWindow>());
			using(ApiSaveScope.For(openWindow)) {
				Assert.AreSame(openWindow,ApiSaveScope.GetScreen<OpenWindow>());
				Assert.IsNull(ApiSaveScope.GetScreen<OpenDialog>());
				using(ApiSaveScope.Several())
				using(ApiSaveScope.For(openDialog)) {
					Assert.AreSame(openDialog,ApiSaveScope.GetScreen<OpenWindow>());
					Assert.AreSame(openDialog,System.Threading.Tasks.Task.Run(() => ApiSaveScope.GetScreen<OpenDialog>()).GetAwaiter().GetResult(),"In the background too.");
				}
				Assert.AreSame(openWindow,ApiSaveScope.GetScreen<OpenWindow>());
			}
			Assert.IsNull(ApiSaveScope.GetScreen<OpenWindow>());
		}
		#endregion Which screen the saves are for
	}
}
