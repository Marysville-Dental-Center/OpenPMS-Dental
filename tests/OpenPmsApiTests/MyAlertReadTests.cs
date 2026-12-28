// READS-TASKS, piece B6 (docs/port-notes/READS-TASKS.md, 6.3): the user's alerts over the stand-in API and its events, one line for alerts that say the same, and the number of unfinalized payments. No
// database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MyAlertReadTests {
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private readonly TimersClock _clock=new TimersClock();
		private ApiEventStream _stream=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=_api.Answer;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			_stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),_clock,isPosition:true,x => { });
			_stream.History.NotePosition(new ApiEventPosition("s1",100,DateTimeOffset.UnixEpoch),out _);
		}

		[TestCleanup]
		public void TestCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_stream.Dispose();
			_kit.Dispose();
		}

		private static JsonObject MakeItem(long alertItemNum,string description,bool isRead=false,string type="Generic") {
			return new JsonObject { ["AlertItemNum"]=alertItemNum,["ClinicNum"]=null,["Description"]=description,["Type"]=type,["Severity"]="High",["Actions"]=new JsonArray("MarkAsRead","Delete"),
				["FormToOpen"]="None",["FKey"]=null,["ItemValue"]="",["UserNum"]=null,["SecDateTEntry"]="2026-09-01T10:00:00-07:00",["IsRead"]=isRead };
		}

		private void Serve(params JsonObject[] arrayItems) {
			_api.DictAnswers["/alertitems/Mine"]=new JsonObject { ["Items"]=new JsonArray(arrayItems.Select(x => (JsonNode?)x).ToArray()) };
		}

		private int CountAsked {
			get {
				lock(_api.ListAsked) {
					return _api.ListAsked.Count;
				}
			}
		}

		private static void WaitUntil(Func<bool> func,string what) {
			Assert.IsTrue(SpinWait.SpinUntil(func,TimeSpan.FromSeconds(10)),"Waited for "+what+".");
		}

		private static string ToText(B.AlertLines alertLines) {
			return string.Join(" | ",alertLines.Items.Select(x => x.Description+" "+string.Join(",",(List<long>)x.TagOD)+(alertLines.Reads.Any(y => y.AlertItemNum==x.AlertItemNum) ? " read" : "")));
		}

		private static B.AlertLines Read(params JsonObject[] arrayItems) {
			return MyAlertReads.Read(FakeTasksApi.FromNetwork(new JsonObject { ["Items"]=new JsonArray(arrayItems.Select(x => (JsonNode?)x).ToArray()) }),TasksKit.UserNumMe);
		}

		///<summary>TB9: until now only the first of them was asked for its mark, so the second was never seen.</summary>
		[TestMethod]
		public void AnAlertRaisedAgainWithTheSameWords_IsUnreadAgain() {
			B.AlertLines alertLines=Read(MakeItem(4,"Stock is low",isRead:true),MakeItem(5,"Other"),MakeItem(6,"Stock is low"));
			Assert.AreEqual("Stock is low 4,6 | Other 5",ToText(alertLines));
			CollectionAssert.AreEqual(new List<long> { 6 },alertLines.GetNumsUnread(alertLines.Items[0]),"the one that is read needs no second mark");
			Assert.AreEqual("Stock is low 4,6 read",ToText(Read(MakeItem(4,"Stock is low",isRead:true),MakeItem(6,"Stock is low",isRead:true))));
		}

		[TestMethod]
		public void TheAnswer_IsReadAsTheProgramHasIt() {
			B.AlertLines alertLines=Read(MakeItem(4,"For nobody",type:"ClinicsChangedInternal"),MakeItem(5,"Not known here",type:"MadeLater"));
			B.AlertItem alertItem=alertLines.Items.Single();
			Assert.AreEqual(5,alertItem.AlertItemNum);
			Assert.AreEqual(B.AlertType.Generic,alertItem.Type);
			Assert.AreEqual(B.SeverityType.High,alertItem.Severity);
			Assert.AreEqual(B.ActionType.MarkAsRead|B.ActionType.Delete,alertItem.Actions);
			Assert.AreEqual(new DateTime(2026,9,1,10,0,0),alertItem.SecDateTEntry);
			Assert.AreEqual(0,alertItem.FKey);
		}

		[TestMethod]
		public void AnAnswerThatCannotBeUsed_IsRefused() {
			JsonObject jsonObject=MakeItem(4,"Stock is low");
			jsonObject.Remove("IsRead");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => Read(jsonObject)).Code);
		}

		[TestMethod]
		public void TheAlerts_AreAskedOnce_AndForTheirEventsOnly() {
			Serve(MakeItem(4,"Stock is low"));
			List<string> listShown=new List<string>();
			using ApiScreenRefresh<B.AlertLines> apiScreenRefresh=MyAlertReads.Create(0,TasksKit.UserNumMe,x => { lock(listShown) { listShown.Add(ToText(x)); } },x => x(),_stream,_clock);
			apiScreenRefresh.Start();
			WaitUntil(() => { lock(listShown) { return listShown.Count==1; } },"the first answer");
			Assert.AreEqual("GET /alertitems/Mine",_api.ListAsked.Single().request);
			_clock.Advance(TimeSpan.FromHours(3));//nothing every three minutes
			Happens(apiScreenRefresh,"alertread.created",userNum:TasksKit.UserNumMe+1);//somebody else read it
			Happens(apiScreenRefresh,"task.updated");
			_clock.Advance(TimeSpan.FromMinutes(5));
			Thread.Sleep(100);
			Assert.AreEqual(1,CountAsked);
			Serve(MakeItem(4,"Stock is low",isRead:true));
			Happens(apiScreenRefresh,"alertread.created",userNum:TasksKit.UserNumMe);
			_clock.Advance(TimeSpan.FromSeconds(5));
			WaitUntil(() => { lock(listShown) { return listShown.Count==2; } },"the second answer");
			Assert.AreEqual("Stock is low 4 | Stock is low 4 read",string.Join(" | ",listShown));
			Assert.AreEqual(2,CountAsked);
		}

		private void Happens(IApiEventFollower apiEventFollower,string type,long? userNum=null) {
			ApiEvent apiEvent=new ApiEvent { EventNum=++_api.Num,Type=type,Key=4,UserNum=userNum };
			_stream.History.Add(apiEvent,out _);
			apiEventFollower.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
		}

		///<summary>TB10: the number was in a signal that nobody sends any more.</summary>
		[TestMethod]
		public void TheUnfinalizedPayments_AreCountedByTheApi() {
			_api.DictAnswers["/claimpayments/UnfinalizedCount"]=new JsonObject { ["Count"]=7 };
			Assert.AreEqual(7,MyAlertReads.CountUnfinalizedAsync(CancellationToken.None).GetAwaiter().GetResult());
			Assert.AreEqual("GET /claimpayments/UnfinalizedCount",_api.ListAsked.Single().request);
		}
	}
}
