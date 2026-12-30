// READS-SETUP (docs/port-notes/READS-SETUP.md, section 11): the backups that the server's host makes: when a step may begin, that a backup is waited for to its end, and the words of the status. Against
// the fake API; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ServerBackupTests {
		private const string GET="GET /backups/Status";
		private const string START="POST /backups/Start";
		private const string WITHOUT="POST /backups/StepsWithout";
		private SecurityKit _kit=null!;
		private readonly List<string> _listAsked=new List<string>();
		private readonly List<string> _listShown=new List<string>();
		///<summary>What each asking for the status answers, the last one from then on.</summary>
		private readonly Queue<JsonObject> _queueStatus=new Queue<JsonObject>();
		private Func<string,bool> _funcAnswer=x => true;
		private JsonObject _jsonObjectStart=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SecurityKit();
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			ServerBackups.TimeSpanBetween=TimeSpan.FromMilliseconds(5);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			BackupBefore.FuncAskOverride=x => {
				_listAsked.Add(x);
				return _funcAnswer(x);
			};
			BackupBefore.FuncMakeOverride=() => ServerBackups.MakeAndWait(CancellationToken.None);
			InsuranceL.ActionShowOverride=_listShown.Add;
			SecurityAreaL.ActionShowOverride=_listShown.Add;
			_kit.Api.Serve(ApiOperations.GetBackupStatus,call => (_queueStatus.Count>1 ? _queueStatus.Dequeue() : _queueStatus.Peek()).DeepClone());
			_jsonObjectStart=MakeStatus("Late",isRecentEnough:false,lastRunAt:"2026-12-28T10:00:00Z");
			_kit.Api.Serve(ApiOperations.StartBackup,call => _jsonObjectStart.DeepClone());
			_kit.Api.Serve(ApiOperations.LogStepWithoutBackup,call => null);
		}

		[TestCleanup]
		public void TestCleanup() {
			ServerBackups.TimeSpanBetween=TimeSpan.FromSeconds(5);
			SecurityAreaL.ActionShowOverride=null;
			InsuranceL.ActionShowOverride=null;
			BackupBefore.FuncMakeOverride=null;
			BackupBefore.FuncAskOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		private static JsonObject MakeStatus(string state,bool isRecentEnough,bool canStart=true,string? lastRunAt=null,string? lastGoodAt=null,string? result=null,string? failure=null,params string[] arrayCovers) {
			return new JsonObject { ["State"]=state,["CanStart"]=canStart,["RecentEnoughHours"]=24,["IsRecentEnough"]=isRecentEnough,["Label"]="Nightly",["ExpectedEveryHours"]=24,
				["Covers"]=new JsonArray(arrayCovers.Select(x => (JsonNode?)x).ToArray()),["LastGoodAt"]=lastGoodAt,["LastRunAt"]=lastRunAt,["LastRunResult"]=result,["LastFailure"]=failure,["LastElsewhereAt"]=null,
				["LastTrialAt"]=null,["LastTrialResult"]=null,["NotedAt"]=null,["ServerDateTime"]="2026-12-29T10:00:00Z" };
		}

		///<summary>A window that opened at 2 AM of the practice's December 29.</summary>
		private static BackupBefore MakeWindow() {
			BackupBefore backupBefore=new BackupBefore();
			typeof(BackupBefore).GetField("_dateTimeOpened",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(backupBefore,new DateTimeOffset(2026,12,29,10,0,0,TimeSpan.Zero));
			return backupBefore;
		}

		private string TryBefore(BackupBefore backupBefore,string step=ServerBackups.StepRemoveOldData) {
			return backupBefore.TryBefore(step)+": "+string.Join(", ",_kit.TakeRequests());
		}

		private void SetStatus(params JsonObject[] arrayStatus) {
			_queueStatus.Clear();
			arrayStatus.ToList().ForEach(_queueStatus.Enqueue);
		}

		///<summary>A new one each time, whatever the age of the last, but one that ended since the window opened is the new one.</summary>
		[TestMethod]
		public void TheServerCanStartOne_ANewOneIsMadeOnceForTheWindow() {
			SetStatus(MakeStatus("Good",isRecentEnough:true,lastRunAt:"2026-12-29T09:00:00Z",lastGoodAt:"2026-12-29T09:00:00Z",result:"Good"),
				MakeStatus("Good",isRecentEnough:true,lastRunAt:"2026-12-28T10:00:00Z",result:"Good"),//not ended yet
				MakeStatus("Good",isRecentEnough:true,lastRunAt:"2026-12-29T10:05:00Z",lastGoodAt:"2026-12-29T10:01:00Z",result:"Good"));
			BackupBefore backupBefore=MakeWindow();
			Assert.AreEqual("True: "+string.Join(", ",GET,START,GET,GET),TryBefore(backupBefore));
			Assert.AreEqual("True: "+GET,TryBefore(backupBefore),"Run a second time");
			Assert.AreEqual("True: "+GET,TryBefore(backupBefore));
			Assert.AreEqual(0,_listAsked.Count);
		}

		///<summary>As every server is today: the question names the last backup, once for the window.</summary>
		[TestMethod]
		public void TheHostMakesThem_TheLastGoodOneIsNamedOnce() {
			SetStatus(MakeStatus("Good",isRecentEnough:true,canStart:false,lastRunAt:"2026-12-29T09:30:00Z",lastGoodAt:"2026-12-29T09:15:00Z",result:"Good"));
			BackupBefore backupBefore=MakeWindow();
			_funcAnswer=x => false;
			Assert.AreEqual("False: "+GET,TryBefore(backupBefore));
			_funcAnswer=x => true;
			Assert.AreEqual("True: "+GET,TryBefore(backupBefore));
			Assert.AreEqual("True: "+GET,TryBefore(backupBefore));
			Assert.AreEqual(2,_listAsked.Count,"Asked again only after No.");
			Assert.AreEqual("The last good backup is of today, 1:15 AM.\r\nWhat was entered since then is not in it, and could not be brought back if this step went wrong. Go on?",_listAsked[1].Replace('\u202f',' '));
			SetStatus(MakeStatus("Good",isRecentEnough:true,canStart:false,lastRunAt:"2026-12-29T03:00:00Z",lastGoodAt:"2026-12-29T03:00:00Z",result:"Good"));
			Assert.AreEqual("True: "+GET,TryBefore(MakeWindow()));
			StringAssert.StartsWith(_listAsked[2].Replace('\u202f',' '),"The last good backup is of 12/28/2026 7:00 PM.");
		}

		[TestMethod]
		public void NoRecentBackup_WhoeverGoesOnIsInTheAuditTrail_EachTime() {
			SetStatus(MakeStatus("NotSetUp",isRecentEnough:false,canStart:false));
			BackupBefore backupBefore=MakeWindow();
			foreach(string step in new[] { ServerBackups.StepDatabaseMaintenance,ServerBackups.StepFamilyBalancer,ServerBackups.StepRemoveOldData,ServerBackups.StepHideUnusedFeeSchedules }) {
				Assert.IsTrue(backupBefore.TryBefore(step));
				_kit.AssertBody("{'Step':'"+step+"'}");
				_kit.AssertRequests(GET,WITHOUT);
			}
			Assert.AreEqual(4,_listAsked.Count);
			StringAssert.StartsWith(_listAsked[0],"The server knows of no backups.");
			StringAssert.Contains(_listAsked[0],"No good backup is known.");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(503,"audit_unavailable","The Audit Trail can't be written now.");
			Assert.IsFalse(backupBefore.TryBefore(ServerBackups.StepRemoveOldData),"Not entered, so the step does not begin.");
			Assert.AreEqual(1,_listShown.Count);
			_kit.TakeRequests();
			_funcAnswer=x => false;
			Assert.AreEqual("False: "+GET,TryBefore(backupBefore));
		}

		///<summary>The reason, and then what holds where none can be started.</summary>
		[TestMethod]
		public void TheNewOneFails_TheReasonAndTheLastGoodOne() {
			SetStatus(MakeStatus("Good",isRecentEnough:true),
				MakeStatus("Failed",isRecentEnough:true,lastRunAt:"2026-12-29T10:05:00Z",lastGoodAt:"2026-12-29T09:15:00Z",result:"Failed",failure:"NoSpace"));
			Assert.AreEqual("True: "+string.Join(", ",GET,START,GET),TryBefore(MakeWindow()));
			StringAssert.StartsWith(_listAsked.Single(),"The backup failed: there was no space left.\r\n\r\nThe last good backup is of today,");
			SetStatus(MakeStatus("Late",isRecentEnough:false),MakeStatus("Failed",isRecentEnough:false,lastRunAt:"2026-12-29T10:05:00Z",result:"Failed"));
			Assert.AreEqual("True: "+string.Join(", ",GET,START,GET,WITHOUT),TryBefore(MakeWindow()));
			StringAssert.StartsWith(_listAsked[1],"The backup failed.\r\n\r\nThere is no good backup of the last 24 hours.");
		}

		[TestMethod]
		public void TheUserStopsWaiting_GoesOnOnlyWithTheLine() {
			SetStatus(MakeStatus("Good",isRecentEnough:true,lastGoodAt:"2026-12-29T09:15:00Z"));
			BackupBefore.FuncMakeOverride=() => null;
			Assert.AreEqual("True: "+GET+", "+WITHOUT,TryBefore(MakeWindow()));
			StringAssert.StartsWith(_listAsked.Single(),"The server goes on with the backup, and it is not known yet how it ends.");
		}

		///<summary>The server says only at the start that its host makes the backups.</summary>
		[TestMethod]
		public void RefusedAsTheHostMakesThem_TheLastGoodOneCounts() {
			SetStatus(MakeStatus("Good",isRecentEnough:true,lastGoodAt:"2026-12-29T09:15:00Z"));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"backup_by_host","The host makes the backups.");
			Assert.AreEqual("True: "+string.Join(", ",GET,START,GET),TryBefore(MakeWindow()));
			Assert.AreEqual(1,_listAsked.Count);
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(503,"unavailable","Away.");
			Assert.AreEqual("False: "+GET+", "+START,TryBefore(MakeWindow()),"Any other refusal is shown, and nothing begins.");
			Assert.AreEqual(1,_listShown.Count);
		}

		///<summary>startBackup is not for a user who may only edit fee schedules.</summary>
		[TestMethod]
		public void AUserWithFeeSchedulesAlone_IsNotOfferedOne() {
			SecurityKit.SetGrants(new GroupPermission { GroupPermNum=1,UserGroupNum=SecurityKit.GroupMine,PermType=EnumPermType.FeeSchedEdit });
			SetStatus(MakeStatus("Late",isRecentEnough:false));
			Assert.AreEqual("True: "+GET+", "+WITHOUT,TryBefore(MakeWindow(),ServerBackups.StepHideUnusedFeeSchedules));
		}

		[TestMethod]
		public void TheStatusCannotBeRead_NothingBegins() {
			SetStatus(MakeStatus("Good",isRecentEnough:true));
			_kit.Api.RefusalNextRead=new FakeSetupListsApi.Refusal(403,"not_granted","You may not see this.");
			BackupBefore backupBefore=MakeWindow();
			Assert.IsFalse(backupBefore.TryBefore(ServerBackups.StepRemoveOldData));
			Assert.AreEqual(1,_listShown.Count);
			Assert.IsFalse(_kit.TakeRequests().Contains(START));
		}

		///<summary>So soon after a good one the server makes no other: its answer is that one, and no end is waited for.</summary>
		[TestMethod]
		public void OneWasJustMade_NothingIsWaitedFor() {
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource(TimeSpan.FromSeconds(20));
			_jsonObjectStart=MakeStatus("Good",isRecentEnough:true,lastRunAt:"2026-12-29T09:55:00Z",result:"Good");
			Assert.AreEqual("Good",ServerBackups.MakeAndWait(cancellationTokenSource.Token).LastRunResult);
			_kit.AssertRequests(START);
		}

		[TestMethod]
		public void AWaitThatTheUserStops_Ends() {
			_queueStatus.Enqueue(MakeStatus("Late",isRecentEnough:false,lastRunAt:"2026-12-28T10:00:00Z"));
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
			Assert.Throws<OperationCanceledException>(() => ServerBackups.MakeAndWait(cancellationTokenSource.Token));
			Assert.AreEqual(1,_kit.TakeRequests().Count(x => x==START));
		}

		[TestMethod]
		public void TheWords_SayWhatIsKnown() {
			static SystemBackupStatus Read(JsonObject jsonObject) => System.Text.Json.JsonSerializer.Deserialize<SystemBackupStatus>(jsonObject.ToJsonString())!;
			SystemBackupStatus systemBackupStatus=Read(MakeStatus("Failed",isRecentEnough:true,lastRunAt:"2026-12-29T11:00:00Z",lastGoodAt:"2026-12-28T11:00:00Z",result:"Failed",failure:"NoSpace",
				arrayCovers:new[] { "PracticeRecords","Files" }));
			Assert.AreEqual("The last backup failed. Tell whoever looks after the server.",ServerBackups.GetHeadline(systemBackupStatus));
			Assert.AreEqual("Last good backup: 12/28/2026 3:00 AM|Last run: 12/29/2026 3:00 AM, failed: there was no space left|What is backed up: the practice's records, the practice's files|How often: every 24 hours (Nightly)|"
				+"Last copy outside the building: not known|Last time a backup was restored for a trial: not known",string.Join("|",ServerBackups.GetLines(systemBackupStatus).Select(x => x.name+": "+x.text)));
			Assert.AreEqual("The practice's records are not in the backup. Tell whoever looks after the server.",
				ServerBackups.GetHeadline(Read(MakeStatus("Late",isRecentEnough:false,lastGoodAt:"2026-12-28T11:00:00Z",arrayCovers:new[] { "Files" }))));
			foreach(string state in new[] { "Good","Late","Unknown","NotSetUp" }) {
				Assert.AreNotEqual(state,ServerBackups.GetHeadline(Read(MakeStatus(state,isRecentEnough:false))));
			}
			Assert.AreEqual(0,ServerBackups.GetLines(Read(MakeStatus("NotSetUp",isRecentEnough:false))).Count);
		}

		///<summary>Edit User: every page, each once, and -1 for every clinic.</summary>
		[TestMethod]
		public void AlertCategoriesOfAUser_EveryPage() {
			JsonObject Sub(long num,long? clinicNum) => new JsonObject { ["AlertSubNum"]=num,["UserNum"]=20,["ClinicNum"]=clinicNum,["Type"]="Generic",["AlertCategoryNum"]=5 };
			_kit.Api.Serve(ApiOperations.ListAlertSubs,call => new JsonObject { ["Items"]=call.Query.ContainsKey("Offset") ? new JsonArray(Sub(2,null),Sub(3,4)) : new JsonArray(Sub(1,-1),Sub(2,null)),
				["Next"]=call.Query.ContainsKey("Offset") ? null : "/api/v1/next",["ServerDateTime"]="2026-12-29T10:00:00Z" });
			Assert.AreEqual("1:-1,2:0,3:4",string.Join(",",AlertSubs.GetAllForUser(20).Select(x => x.AlertSubNum+":"+x.ClinicNum)));
			_kit.AssertRequests("GET /alertsubs?UserNum=20","GET /alertsubs?UserNum=20&Offset=2");
			Assert.AreEqual("2:0",string.Join(",",AlertSubs.GetAllForUser(20,0).Select(x => x.AlertSubNum+":"+x.ClinicNum)));
			_kit.TakeRequests();
			Assert.AreEqual(0,AlertSubs.GetAllForUser(0).Count);
			_kit.AssertRequests();
		}
	}
}
