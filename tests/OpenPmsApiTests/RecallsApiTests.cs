// SP-RECALL (docs/specs/scheduled-processes-api.md, section 3; docs/port-notes/SP-RECALL.md): the recalls area through the OpenPMS API. The
// program's own business methods with the area routed, against the fake API's recalls part (FakeRecallsApi): each recall write goes to its
// operation (the service design's call-site table, OpenPMS-Dental-API-Service docs/recalls-area.md, section 8), with If-Match where the API asks
// for it and nulls for blank dates; the refusal when the API does not list RecallsArea; the follow-up syncs that log and go on; the Prophy/Perio
// switch through the settings catalog; Database Maintenance's two repairs; Recall Sync's start and its progress. No database exists in this
// suite, so any direct database access by a routed method fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class RecallsApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private FakeRecallsApi Fake => _server.Recalls;
		private const long PAT_NUM=501;
		private const long TYPE_PROPHY=1;
		private const long TYPE_PERIO=3;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.ListPartsExtra.Add(FakeRecallsApi.MakePart());
			_server.Settings.AddEntry(new SystemSetting { Part=ApiRecalls.SettingsPart,Group="Recall Types",Key=ApiRecalls.KeySwitchProphyPerio,
				Label="Automatically switch between the Prophy and Perio recall based on completed procedures",Type="Boolean",Kind="Setting",Permission="Setup",
				Order=1 },false);
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRecalls.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Recalls;
		}

		[TestCleanup]
		public void TestCleanup() {
			WaitForRecallSyncs();
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRecalls.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		///<summary>PERF-FIX (docs/specs/performance-fixes.md, 2.4): the follow-up syncs run on the recall queue's worker; the test waits for them.</summary>
		private static void WaitForRecallSyncs() {
			Assert.IsTrue(ApiConnection.RecallSyncs.WhenIdleAsync().Wait(TimeSpan.FromSeconds(30)),"The queued recall syncs ran.");
		}

		private static SystemCapabilities Capabilities(bool isRecallsAreaListed) {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			systemCapabilities.Parts.Add(FakeRecallsApi.MakePart(isRecallsAreaListed));
			SystemPart systemPartSettings=new SystemPart { Name="system",Enabled=true };
			systemPartSettings.Resources.Add(new SystemPartResourcesItem { Path="/settings",Since="1.0",
				Operations=new List<string> { "getSettingValues","updateSettingValues" } });
			systemCapabilities.Parts.Add(systemPartSettings);
			return systemCapabilities;
		}

		#region Routing and the refusal
		[TestMethod]
		public void Area_IsInThisBuild_WithItsStep_ItsOperations_AndTheFeature() {
			CollectionAssert.Contains(ApiRouting.AreasInThisBuild.ToList(),ApiArea.Recalls);
			Assert.AreEqual("2026121231",ApiRouting.GetStepLevel(ApiArea.Recalls));
			CollectionAssert.IsSubsetOf(new[] { "synchRecalls","synchAllRecalls","getRecallSynchProgress","repairRecallsWithMissingType",
				"repairRecallTriggersWithBadCode","updateSettingValues" },ApiRouting.GetOperationIds(ApiArea.Recalls).ToList());
			Assert.AreEqual((ApiRecalls.ResourcePath,ApiRecalls.FeatureRecallsArea),ApiRouting.GetFeature(ApiArea.Recalls));
		}

		[TestMethod]
		public void Refused_WhenTheApiDoesNotListRecallsArea_EvenWithEveryOperation() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Recalls,true,() => Capabilities(true),apiFailFast,"api.example.com:8443"));
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
				() => ApiRouting.IsRouted(ApiArea.Recalls,true,() => Capabilities(false),apiFailFast,"api.example.com:8443"));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_SERVED,ex.Code);
			Assert.AreEqual("The OpenPMS API does not serve the recalls area in a version this program can use, so the recalls area cannot be used until it "
				+"does. Ask the administrator to update the OpenPMS API.",ex.Message);
			CollectionAssert.DoesNotContain(ApiRouting.GetAreasServed(Capabilities(false)),ApiArea.Recalls);
			CollectionAssert.Contains(ApiRouting.GetAreasServed(Capabilities(true)),ApiArea.Recalls);
		}

		[TestMethod]
		public void Refused_WithoutAnAddress_RecallWritesAreNeverDirect() {
			ApiRouting.FuncIsRoutedOverride=null;//as in the program: this test process has no API address
			B.Recall recall=new B.Recall { PatNum=PAT_NUM,RecallTypeNum=TYPE_PROPHY,RecallInterval=new B.Interval(0,0,6,0) };
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(() => B.Recalls.Insert(recall));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NO_ADDRESS,ex.Code);
			StringAssert.StartsWith(ex.Message,"Open PMS uses the OpenPMS API for the recalls area, and no OpenPMS API address is set on this computer.");
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => B.Recalls.SynchAllPatients());
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => B.RecallTriggers.SetForType(TYPE_PROPHY,new List<B.RecallTrigger>()));
			Assert.AreEqual(0,Fake.ListRequests.Count);
		}

		[TestMethod]
		public void FollowUpSync_AfterTheProgramsOwnWrite_LogsARefusalAndGoesOn() {
			//A completed procedure is saved; the sync that follows is refused: the procedure stays saved, the recalls follow later.
			Fake.StatusRefuseAll=503;
			B.Recalls.Synch(PAT_NUM);
			WaitForRecallSyncs();
			B.Recalls.SynchScheduledApptFull(PAT_NUM);
			WaitForRecallSyncs();
			B.Patients.UpdateRecalls(new B.Patient { PatNum=PAT_NUM,PatStatus=B.PatientStatus.Inactive },new B.Patient { PatNum=PAT_NUM,PatStatus=B.PatientStatus.Patient },
				"Patient Status Tool");
			CollectionAssert.AreEqual(new[] { "POST /recalls/Synch","POST /recalls/SynchScheduled","POST /recalls/PatientStatus" },Fake.ListRequests);
			Assert.IsFalse(ApiRecalls.TryAfterWrite(() => throw new ApiException("synchRecalls",503,"refused","","Refused."),"The recall sync",PAT_NUM));
		}
		#endregion Routing and the refusal

		#region The recall rule after the program's writes
		[TestMethod]
		public void Synch_AndScheduled_AskTheApiForThePatient() {
			Fake.AddRecall(PAT_NUM,TYPE_PROPHY);
			B.Recalls.SynchAsync(PAT_NUM).Wait();
			B.Recalls.SynchScheduledApptFull(PAT_NUM);
			WaitForRecallSyncs();
			CollectionAssert.AreEqual(new[] { "POST /recalls/Synch","POST /recalls/SynchScheduled" },Fake.ListRequests);
			Assert.AreEqual(PAT_NUM,(long)JsonNode.Parse(Fake.ListBodies[0].Item2)!["PatNum"]!);
			List<B.Recall> listRecalls=ApiRecalls.Synch(PAT_NUM);
			Assert.AreEqual(1,listRecalls.Count);
			Assert.AreEqual(new B.Interval(0,0,6,0),listRecalls[0].RecallInterval);
		}

		[TestMethod]
		public void PatientStatus_OnlyWhenItCanChangeTheRecalls_AfterTheSave_WithFrom() {
			B.Patient patientOld=new B.Patient { PatNum=PAT_NUM,PatStatus=B.PatientStatus.Patient };
			B.Patients.UpdateRecalls(new B.Patient { PatNum=PAT_NUM,PatStatus=B.PatientStatus.Patient },patientOld,"Edit Patient Window");
			Assert.AreEqual(0,Fake.ListRequests.Count,"No change: nothing asked.");
			foreach(B.PatientStatus patientStatus in new[] { B.PatientStatus.Archived,B.PatientStatus.Deceased,B.PatientStatus.Inactive,
				B.PatientStatus.NonPatient,B.PatientStatus.Prospective,B.PatientStatus.Deleted })
			{
				Assert.IsTrue(ApiRecalls.IsPatientStatusApplied(patientStatus,B.PatientStatus.Patient),patientStatus.ToString());
			}
			Assert.IsTrue(ApiRecalls.IsPatientStatusApplied(B.PatientStatus.Patient,B.PatientStatus.Inactive),"Back to Patient: re-enabled and synced.");
			Assert.IsFalse(ApiRecalls.IsPatientStatusApplied(B.PatientStatus.Patient,B.PatientStatus.Patient));
			B.Patients.UpdateRecalls(new B.Patient { PatNum=PAT_NUM,PatStatus=B.PatientStatus.Deleted },patientOld,"Family Module");
			Assert.AreEqual("POST /recalls/PatientStatus",Fake.ListRequests.Single());
			JsonNode jsonNode=JsonNode.Parse(Fake.ListBodies.Single().Item2)!;
			Assert.AreEqual(PAT_NUM,(long)jsonNode["PatNum"]!);
			Assert.AreEqual("Patient",(string)jsonNode["PatStatusBefore"]!,"The status before; the API reads the one saved now.");
			Assert.AreEqual("Family Module",(string)jsonNode["From"]!);
			Assert.AreEqual(100,ApiRecalls.CleanFrom(new string('x',150)).Length);
			Assert.AreEqual("Open PMS",ApiRecalls.CleanFrom("\r\n"));
			Assert.AreEqual("Edit Patient Window",ApiRecalls.CleanFrom("Edit\u0007 Patient Window"));
		}
		#endregion The recall rule after the program's writes

		#region Recalls
		[TestMethod]
		public void Insert_Update_Delete_ThroughTheApi_WithIfMatch_AndBlankDatesAsNull() {
			B.Recall recall=new B.Recall { PatNum=PAT_NUM,RecallTypeNum=TYPE_PROPHY,RecallInterval=new B.Interval(1,0,6,0),Note="Prefers mornings",
				Priority=B.RecallPriority.ASAP,DateDue=new DateTime(2027,1,15) };
			long recallNum=B.Recalls.Insert(recall);
			Assert.IsTrue(recallNum>0);
			Assert.AreEqual(recallNum,recall.RecallNum);
			JsonNode jsonNodeCreate=JsonNode.Parse(Fake.ListBodies.Last().Item2)!;
			Assert.AreEqual("2027-01-15",(string)jsonNodeCreate["DateDue"]!);
			Assert.AreEqual("ASAP",(string)jsonNodeCreate["Priority"]!);
			Assert.AreEqual(1,(int)jsonNodeCreate["RecallInterval"]!["Days"]!);
			Assert.AreEqual(6,(int)jsonNodeCreate["RecallInterval"]!["Months"]!);
			//Edit Recall: the due date cleared and no status: both sent as null, with the ETag read first.
			Fake.ListRequests.Clear();
			recall.DateDue=DateTime.MinValue;
			recall.RecallStatus=0;
			recall.IsDisabled=true;
			B.Recalls.Update(recall);
			CollectionAssert.AreEqual(new[] { "GET /recalls/"+recallNum,"PUT /recalls/"+recallNum },Fake.ListRequests);
			JsonNode jsonNodeUpdate=JsonNode.Parse(Fake.ListBodies.Last().Item2)!;
			Assert.IsTrue(jsonNodeUpdate.AsObject().ContainsKey("DateDue") && jsonNodeUpdate["DateDue"]==null,"A blank date is sent as null.");
			Assert.IsTrue(jsonNodeUpdate.AsObject().ContainsKey("RecallStatus") && jsonNodeUpdate["RecallStatus"]==null);
			Assert.IsTrue(Fake.DictRecalls[recallNum].IsDisabled==true);
			//Update(recall, old): nothing changed, nothing sent.
			Fake.ListRequests.Clear();
			Assert.IsFalse(B.Recalls.Update(recall,recall.Copy()));
			Assert.AreEqual(0,Fake.ListRequests.Count);
			B.Recall recallChanged=recall.Copy();
			recallChanged.Priority=B.RecallPriority.Normal;//the ASAP list's Remove
			Assert.IsTrue(B.Recalls.Update(recallChanged,recall));
			Assert.AreEqual("Normal",Fake.DictRecalls[recallNum].Priority);
			B.Recalls.Delete(recall);
			Assert.IsFalse(Fake.DictRecalls.ContainsKey(recallNum));
		}

		[TestMethod]
		public void SetStatus_SwitchType_ToTheirOperations() {
			long recallNum=Fake.AddRecall(PAT_NUM,TYPE_PROPHY).RecallNum!.Value;
			long recallNumSecond=Fake.AddRecall(PAT_NUM+1,TYPE_PROPHY).RecallNum!.Value;
			CollectionAssert.AreEqual(new[] { 999999L },B.Recalls.UpdateStatuses(new List<long> { recallNum,999999,recallNumSecond,recallNum },42),"Gone meanwhile, and the others are set.");
			Assert.AreEqual(42L,Fake.DictRecalls[recallNum].RecallStatus);
			Assert.AreEqual(42L,Fake.DictRecalls[recallNumSecond].RecallStatus);
			Assert.AreEqual(0,B.Recalls.UpdateStatuses(new List<long> { recallNum },0).Count);
			Assert.IsNull(Fake.DictRecalls[recallNum].RecallStatus,"No status is null.");
			Assert.AreEqual(0,B.Recalls.UpdateStatuses(new List<long>(),42).Count);
			B.Recalls.SwitchType(recallNum,TYPE_PERIO);
			Assert.AreEqual(TYPE_PERIO,Fake.DictRecalls[recallNum].RecallTypeNum);
			CollectionAssert.AreEqual(new[] { "POST /recalls/SetStatus","POST /recalls/SetStatus","POST /recalls/"+recallNum+"/SwitchType" },
				Fake.ListRequests);
		}
		#endregion Recalls

		#region Recall types
		[TestMethod]
		public void RecallTypes_SaveTriggersInterval_AndDeleteRecalls() {
			B.RecallType recallType=new B.RecallType { Description="Fluoride varnish",DefaultInterval=new B.Interval(0,0,3,0),TimePattern="/X/",Procedures="" };
			long recallTypeNum=B.RecallTypes.Insert(recallType);
			Assert.AreEqual(recallTypeNum,recallType.RecallTypeNum);
			B.RecallType recallTypeOld=recallType.Copy();
			recallType.Description="Fluoride";
			B.RecallTypes.Update(recallType,recallTypeOld);
			Assert.AreEqual("Fluoride",Fake.DictTypes[recallTypeNum].Description);
			B.RecallTriggers.SetForType(recallTypeNum,new List<B.RecallTrigger> { new B.RecallTrigger { CodeNum=88 },new B.RecallTrigger { CodeNum=88 },
				new B.RecallTrigger { CodeNum=89 } });
			CollectionAssert.AreEqual(new List<long> { 88,89 },Fake.DictTriggers[recallTypeNum],"Each code once.");
			Fake.AddRecall(PAT_NUM,recallTypeNum);
			Assert.AreEqual(1,B.Recalls.UpdateDefaultIntervalForPatients(recallTypeNum,new B.Interval(0,0,6,0)));
			JsonNode jsonNode=JsonNode.Parse(Fake.ListBodies.Last().Item2)!;
			Assert.AreEqual(6,(int)jsonNode["IntervalBefore"]!["Months"]!);
			ApiException ex=Assert.Throws<ApiException>(() => B.Recalls.DeleteAllOfType(recallTypeNum));
			Assert.AreEqual(409,ex.Status);
			B.RecallTriggers.SetForType(recallTypeNum,new List<B.RecallTrigger>());
			Assert.AreEqual(1,B.Recalls.DeleteAllOfType(recallTypeNum));
			Assert.ThrowsExactly<ApplicationException>(() => B.RecallTriggers.Insert(new B.RecallTrigger { RecallTypeNum=recallTypeNum,CodeNum=90 }),
				"The program writes triggers only as a set.");
		}
		#endregion Recall types

		#region Database Maintenance
		[TestMethod]
		public void DatabaseMaintenance_TheTwoRecallRepairs_CheckAndFix_InTheProgramsWords() {
			Assert.AreEqual("Recalls found with invalid recall types: 3\r\n",B.DatabaseMaintenances.RecallsWithInvalidRecallType(false,B.DbmMode.Check));
			Assert.AreEqual("Recalls fixed with invalid recall types: 3. Temporary recall types added: 2. Go to Setup | Appointments | Recall Types to "
				+"either rename them or remove all recalls from these recall types.\r\n",B.DatabaseMaintenances.RecallsWithInvalidRecallType(false,B.DbmMode.Fix));
			Assert.AreEqual("Recall triggers found with bad codenum: 4\r\n",B.DatabaseMaintenances.RecallTriggerDeleteBadCodeNum(false,B.DbmMode.Check));
			Assert.AreEqual("Recall triggers deleted due to bad codenum: 4\r\n",B.DatabaseMaintenances.RecallTriggerDeleteBadCodeNum(false,B.DbmMode.Fix));
			Assert.AreEqual("",B.DatabaseMaintenances.RecallsWithInvalidRecallType(false,B.DbmMode.Breakdown),"Breakdown asks nothing.");
			CollectionAssert.AreEqual(new[] { "\"Check\"","\"Fix\"","\"Check\"","\"Fix\"" },
				Fake.ListBodies.Select(x => JsonNode.Parse(x.Item2)!["Mode"]!.ToJsonString()).ToList());
			//None found and not verbose: no line, as the program's checks.
			Fake.RepairRecallsFound=0;
			Fake.RepairTriggersFound=0;
			Assert.AreEqual("",B.DatabaseMaintenances.RecallsWithInvalidRecallType(false,B.DbmMode.Check));
			Assert.AreEqual("",B.DatabaseMaintenances.RecallTriggerDeleteBadCodeNum(false,B.DbmMode.Fix));
			//Refused: a line with the API's message, never an exception out of Database Maintenance.
			Fake.StatusRefuseAll=403;
			StringAssert.StartsWith(B.DatabaseMaintenances.RecallTriggerDeleteBadCodeNum(false,B.DbmMode.Check),"Recall triggers with bad codenum: not checked: ");
		}
		#endregion Database Maintenance

		#region The automatic Prophy and Perio switch
		[TestMethod]
		public void SwitchProphyPerio_ReadsAndSavesThroughTheSettingsCatalog() {
			Assert.IsFalse(ApiRecalls.GetSwitchProphyPerio());
			Assert.IsFalse(ApiRecalls.SaveSwitchProphyPerio(false),"No change: nothing sent.");
			Assert.IsTrue(ApiRecalls.SaveSwitchProphyPerio(true));
			Assert.AreEqual(true,(bool)_server.Settings.GetValue(ApiRecalls.SettingsPart,ApiRecalls.KeySwitchProphyPerio)!);
			Assert.IsTrue(ApiRecalls.GetSwitchProphyPerio());
			Assert.AreEqual(1,_server.GetRequests().Count(x => x.Method=="PUT" && x.PathAndQuery.Contains("Part=Recalls")));
		}
		#endregion The automatic Prophy and Perio switch

		#region Recall Sync
		[TestMethod]
		public void RecallSync_StartsTheJob_FollowsARunningOne_AndSaysWhenPaused() {
			RecallSynchProgress? recallSynchProgress=RecallSynchFollower.Start(B.Recalls.SynchAllPatients,ApiRecalls.GetSynchProgress);
			Assert.AreEqual(RecallSynchFollower.StateQueued,recallSynchProgress!.State);
			Fake.CodeSynchAllRefused="run_in_progress";
			Fake.QueueProgress.Enqueue(new RecallSynchProgress { State=RecallSynchFollower.StateRunning,PatientsTotal=40,PatientsDone=10 });
			recallSynchProgress=RecallSynchFollower.Start(B.Recalls.SynchAllPatients,ApiRecalls.GetSynchProgress);
			Assert.AreEqual(RecallSynchFollower.StateRunning,recallSynchProgress!.State,"Another computer's run is followed.");
			Fake.CodeSynchAllRefused="job_disabled";
			Assert.IsNull(RecallSynchFollower.Start(B.Recalls.SynchAllPatients,ApiRecalls.GetSynchProgress));
			Fake.CodeSynchAllRefused="";
			Fake.StatusRefuseAll=403;
			Assert.Throws<ApiException>(() => RecallSynchFollower.Start(B.Recalls.SynchAllPatients,ApiRecalls.GetSynchProgress));
		}

		[TestMethod]
		public void RecallSync_FollowAsync_ReadsUntilTheRunEnds_ReportingEach() {
			Fake.QueueProgress.Enqueue(new RecallSynchProgress { State=RecallSynchFollower.StateQueued });
			Fake.QueueProgress.Enqueue(new RecallSynchProgress { State=RecallSynchFollower.StateRunning,PatientsTotal=4,PatientsDone=2 });
			Fake.QueueProgress.Enqueue(new RecallSynchProgress { State=RecallSynchFollower.StateSucceeded,PatientsTotal=4,PatientsDone=4,RecallsAdded=1,
				RecallsChanged=3 });
			List<string> listStates=new List<string>();
			RecallSynchProgress recallSynchProgress=RecallSynchFollower.FollowAsync(ApiRecalls.GetSynchProgress,new SyncProgress(x => listStates.Add(x.State)),
				TimeSpan.FromMilliseconds(1),TimeProvider.System,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(RecallSynchFollower.StateSucceeded,recallSynchProgress.State);
			CollectionAssert.AreEqual(new[] { "Queued","Running","Succeeded" },listStates);
			Assert.AreEqual(3,Fake.ListRequests.Count(x => x=="GET /recalls/SynchAll"));
		}
		#endregion Recall Sync

		///<summary>Reports at once, on the calling thread (Progress&lt;T&gt; posts to a context the test does not have).</summary>
		private sealed class SyncProgress:IProgress<RecallSynchProgress> {
			private readonly Action<RecallSynchProgress> _action;

			public SyncProgress(Action<RecallSynchProgress> action) {
				_action=action;
			}

			public void Report(RecallSynchProgress value) {
				_action(value);
			}
		}
	}
}
