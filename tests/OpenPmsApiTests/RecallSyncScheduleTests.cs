// SP-RECALL (docs/specs/scheduled-processes-api.md, sections 3 and 6; docs/port-notes/SP-RECALL.md): what Scheduled Processes says about Recall
// Sync (RecallSyncSchedule.GetView) in each case, what Workflow Setup shows for the RecallSync job (its schedule from Scheduled Processes), and the
// Recall Types window's progress line (RecallSynchFollower): the texts, the states that are still running, and following a run with a manual clock
// and a read that fails. No database, no window; fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class RecallSyncScheduleTests {
		private static readonly DateTimeOffset _dateTimeLastRun=new DateTimeOffset(2026,12,12,6,0,0,TimeSpan.Zero);

		private static SystemCapabilities Capabilities(params string[] arrayFeatures) {
			SystemCapabilities systemCapabilities=new SystemCapabilities { ApiVersion="1.0",TimeZone="America/Los_Angeles" };
			SystemPart systemPart=new SystemPart { Name="workflow",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/workflow/jobs",Since="1.0",Operations=new List<string> { "listWorkflowJobs" },
				Features=arrayFeatures.Length==0 ? null : new List<string>(arrayFeatures) });
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		private static List<ScheduledProcess> Rows(params ScheduledActionEnum[] arrayActions) {
			List<ScheduledProcess> listRows=new List<ScheduledProcess>();
			foreach(ScheduledActionEnum scheduledActionEnum in arrayActions) {
				listRows.Add(new ScheduledProcess { ScheduledAction=scheduledActionEnum,FrequencyToRun=FrequencyToRunEnum.Daily,
					TimeToRun=new DateTime(2026,12,12,22,0,0) });
			}
			return listRows;
		}

		private static WorkflowJob Job(bool isEnabled) {
			return new WorkflowJob { JobNum=9,JobType=RecallSyncSchedule.JobType,Name="Recall Sync",Enabled=isEnabled,State="Idle",
				TriggerFrom=InsuranceCheckSchedule.TriggerFromPractice,LastRunAt=_dateTimeLastRun,Trigger=new WorkflowTrigger { Kind="Schedule" } };
		}

		#region Scheduled Processes
		[TestMethod]
		public void NotServed_OpenPmsRunsNeither_AsBefore() {
			foreach(SystemCapabilities? systemCapabilities in new[] { null,Capabilities(),Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule) }) {
				RecallSyncScheduleView recallSyncScheduleView=RecallSyncSchedule.GetView(systemCapabilities,Job(true),Rows(ScheduledActionEnum.RecallSync),true);
				Assert.AreEqual("Open PMS does not run Recall Sync or Statements.",recallSyncScheduleView.Text);
				Assert.IsFalse(recallSyncScheduleView.IsLastRunFromApi,"the row keeps the program's own column");
			}
		}

		[TestMethod]
		public void Served_TheRowsTimes_TheJobsLastRun() {
			RecallSyncScheduleView recallSyncScheduleView=RecallSyncSchedule.GetView(Capabilities(RecallSyncSchedule.FeatureRecallSync),Job(true),
				Rows(ScheduledActionEnum.InsVerifyBatch,ScheduledActionEnum.RecallSync),true);
			Assert.AreEqual(RecallSyncSchedule.TextServed+" "+RecallSyncSchedule.TextStatements,recallSyncScheduleView.Text);
			Assert.IsTrue(recallSyncScheduleView.IsLastRunFromApi);
			Assert.AreEqual(WorkflowTime.FromZoneName("America/Los_Angeles").Format(_dateTimeLastRun),recallSyncScheduleView.LastRunText,
				"the API job's last run, in practice time");
			Assert.IsTrue(RecallSyncSchedule.IsServed(Capabilities(RecallSyncSchedule.FeatureRecallSync)));
			Assert.IsFalse(RecallSyncSchedule.IsServed(Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule)));
		}

		[TestMethod]
		public void Served_NoRow_NoJob_TheJobOff_AndNoWorkflowSetup() {
			SystemCapabilities systemCapabilities=Capabilities(RecallSyncSchedule.FeatureRecallSync);
			//An Ins Verify Batch row, or a weekly Recall Sync row, is not a daily time of Recall Sync.
			List<ScheduledProcess> listRowsWeekly=Rows(ScheduledActionEnum.InsVerifyBatch,ScheduledActionEnum.RecallSync);
			listRowsWeekly[1].FrequencyToRun=(FrequencyToRunEnum)1;
			Assert.AreEqual(RecallSyncSchedule.TextNoTime+" "+RecallSyncSchedule.TextStatements,
				RecallSyncSchedule.GetView(systemCapabilities,Job(true),listRowsWeekly,true).Text);
			List<ScheduledProcess> listRows=Rows(ScheduledActionEnum.RecallSync);
			StringAssert.Contains(RecallSyncSchedule.GetView(systemCapabilities,null,listRows,true).Text,RecallSyncSchedule.TextNoJob);
			Assert.AreEqual(RecallSyncSchedule.TextServed+" "+RecallSyncSchedule.TextJobOff+" "+RecallSyncSchedule.TextStatements,
				RecallSyncSchedule.GetView(systemCapabilities,Job(false),listRows,true).Text);
			RecallSyncScheduleView recallSyncScheduleView=RecallSyncSchedule.GetView(systemCapabilities,null,listRows,false);
			Assert.AreEqual(RecallSyncSchedule.TextServed+" "+RecallSyncSchedule.TextStatements,recallSyncScheduleView.Text,"no Workflow Setup: nothing about the job");
			Assert.IsTrue(recallSyncScheduleView.IsLastRunFromApi);
			Assert.AreEqual("",recallSyncScheduleView.LastRunText,"not read: blank, never the program's own column");
		}

		[TestMethod]
		public void InsuranceCheck_NoLongerSaysRecallSync() {
			InsuranceCheckScheduleView insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(false,true,null,null,Rows(ScheduledActionEnum.RecallSync),false);
			Assert.AreEqual("Open PMS does not run Ins Verify Batch itself. With the OpenPMS API as the eligibility clearinghouse, the API runs it.",
				insuranceCheckScheduleView.Text);
			insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule),null,
				Rows(ScheduledActionEnum.InsVerifyBatch),false);
			Assert.IsFalse(insuranceCheckScheduleView.Text.Contains("Recall Sync"),"Recall Sync's line is RecallSyncSchedule's");
		}
		#endregion Scheduled Processes

		#region Workflow Setup
		[TestMethod]
		public void WorkflowSetup_TheRecallSyncJob_TakesItsScheduleFromScheduledProcesses() {
			Assert.IsTrue(InsuranceCheckSchedule.IsTypeFromPractice(RecallSyncSchedule.JobType,new List<WorkflowJob>(),false,isRecallSyncServed:true));
			Assert.IsFalse(InsuranceCheckSchedule.IsTypeFromPractice(RecallSyncSchedule.JobType,new List<WorkflowJob>(),true,isRecallSyncServed:false),
				"PracticeSchedule is the insurance check's feature");
			Assert.IsTrue(InsuranceCheckSchedule.IsTypeFromPractice(RecallSyncSchedule.JobType,new List<WorkflowJob> { Job(true) },false),
				"a job of the type says Practice");
			Assert.AreEqual("Schedule: the Recall Sync times in Setup > Advanced Setup > Scheduled Processes.",
				InsuranceCheckSchedule.GetTextScheduleFromPractice(RecallSyncSchedule.JobType));
			Assert.AreEqual(InsuranceCheckSchedule.TextScheduleFromPractice,InsuranceCheckSchedule.GetTextScheduleFromPractice(InsuranceCheckSchedule.JobType));
			StringAssert.Contains(InsuranceCheckSchedule.GetScheduleText(RecallSyncSchedule.JobType,new WorkflowTrigger { Kind="Schedule" }),
				"no time is set in Setup > Advanced Setup > Scheduled Processes (Recall Sync)");
			string time22=new DateTime(2000,1,1,22,0,0).ToString("t",CultureInfo.CurrentCulture);
			Assert.AreEqual("Schedule: daily at "+time22+" (practice time), the Recall Sync times in Setup > Advanced Setup > Scheduled Processes.",
				InsuranceCheckSchedule.GetScheduleText(RecallSyncSchedule.JobType,new WorkflowTrigger { Kind="Schedule",
					Schedule=new WorkflowSchedule { Kind="Daily",Times=new List<string> { "22:00" } } }));
			Assert.AreEqual("This job runs at the times of its action in Setup > Advanced Setup > Scheduled Processes: change them there.",
				InsuranceCheckSchedule.TextTriggerFromPractice);
		}
		#endregion Workflow Setup

		#region Recall Types: the progress line
		[TestMethod]
		public void Progress_TextPerState_CountsOnly() {
			CultureInfo cultureInfoBefore=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-US");
			try {
				Assert.AreEqual(RecallSynchFollower.TextIdle,RecallSynchFollower.GetText(null));
				Assert.AreEqual(RecallSynchFollower.TextIdle,RecallSynchFollower.GetText(new RecallSynchProgress { State="None" }));
				Assert.AreEqual("Recall Sync is starting in the OpenPMS API...",RecallSynchFollower.GetText(new RecallSynchProgress { State="Queued" }));
				Assert.AreEqual("Recall Sync: 1,250 of 5,000 patients (25%), 3 recalls added, 1,020 changed.",RecallSynchFollower.GetText(
					new RecallSynchProgress { State="Running",PatientsTotal=5000,PatientsDone=1250,RecallsAdded=3,RecallsChanged=1020 }));
				Assert.AreEqual("Recall Sync is running in the OpenPMS API...",RecallSynchFollower.GetText(new RecallSynchProgress { State="Running" }));
				Assert.AreEqual("Recall Sync done: 5,000 patients, 3 recalls added, 1,020 changed.",RecallSynchFollower.GetText(
					new RecallSynchProgress { State="Succeeded",PatientsTotal=5000,PatientsDone=5000,RecallsAdded=3,RecallsChanged=1020 }));
				Assert.AreEqual("Recall Sync done; 2 patients failed (see Workflow Setup); 3 recalls added, 1,020 changed.",RecallSynchFollower.GetText(
					new RecallSynchProgress { State="PartlySucceeded",PatientsTotal=5000,PatientsDone=5000,PatientsFailed=2,RecallsAdded=3,RecallsChanged=1020 }));
				StringAssert.StartsWith(RecallSynchFollower.GetText(new RecallSynchProgress { State="Failed" }),"Recall Sync failed (see Workflow Setup)");
				StringAssert.StartsWith(RecallSynchFollower.GetText(new RecallSynchProgress { State="Cancelled" }),"Recall Sync was stopped");
				Assert.AreEqual(RecallSynchFollower.TextIdle,RecallSynchFollower.GetText(new RecallSynchProgress { State="SomethingNewer" }));
				Assert.AreEqual("99%",RecallSynchFollower.GetPercent(new RecallSynchProgress { PatientsTotal=1000,PatientsDone=999 }),"never 100% before the end");
				Assert.AreEqual("100%",RecallSynchFollower.GetPercent(new RecallSynchProgress { PatientsTotal=10,PatientsDone=12 }));
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoBefore;
			}
			Assert.IsTrue(RecallSynchFollower.IsActive(new RecallSynchProgress { State="Queued" }));
			Assert.IsTrue(RecallSynchFollower.IsActive(new RecallSynchProgress { State="Running" }));
			Assert.IsFalse(RecallSynchFollower.IsActive(new RecallSynchProgress { State="Succeeded" }));
			Assert.IsFalse(RecallSynchFollower.IsActive(null));
		}

		[TestMethod]
		public void Progress_StartRefusals() {
			Assert.AreEqual(EnumRecallSynchStartRefusal.Follow,RecallSynchFollower.GetStartRefusal(new ApiException("synchAllRecalls",409,"run_in_progress","","")));
			Assert.AreEqual(EnumRecallSynchStartRefusal.Paused,RecallSynchFollower.GetStartRefusal(new ApiException("synchAllRecalls",409,"job_disabled","","")));
			Assert.AreEqual(EnumRecallSynchStartRefusal.Refused,RecallSynchFollower.GetStartRefusal(new ApiException("synchAllRecalls",403,"forbidden","","")));
		}

		[TestMethod]
		public void Progress_Follow_WaitsTheInterval_TriesAgainAfterAFailedRead_AndStopsWhenCancelled() {
			StepTimeProvider stepTimeProvider=new StepTimeProvider();
			Queue<Func<RecallSynchProgress>> queueReads=new Queue<Func<RecallSynchProgress>>();
			queueReads.Enqueue(() => new RecallSynchProgress { State="Running",PatientsTotal=2,PatientsDone=1 });
			queueReads.Enqueue(() => throw new ApiUnavailableException("getRecallSynchProgress","Not answering."));
			queueReads.Enqueue(() => new RecallSynchProgress { State="Succeeded",PatientsTotal=2,PatientsDone=2 });
			int countReads=0;
			List<string> listStates=new List<string>();
			System.Threading.Tasks.Task<RecallSynchProgress> task=RecallSynchFollower.FollowAsync(() => { countReads++; return queueReads.Dequeue()(); },
				new ReportNow(x => listStates.Add(x.State)),TimeSpan.FromSeconds(1.5),stepTimeProvider,CancellationToken.None);
			Assert.AreEqual(TimeSpan.FromSeconds(1.5),stepTimeProvider.WaitForTimer(),"waits the interval before reading again");
			Assert.AreEqual(1,countReads);
			Assert.IsFalse(task.IsCompleted);
			stepTimeProvider.FireLast();
			Assert.AreEqual(TimeSpan.FromSeconds(1.5),stepTimeProvider.WaitForTimer(),"a failed read waits the interval too");
			Assert.AreEqual(2,countReads);
			stepTimeProvider.FireLast();
			Assert.AreEqual("Succeeded",task.GetAwaiter().GetResult().State);
			CollectionAssert.AreEqual(new[] { "Running","Succeeded" },listStates,"a failed read is not reported; it is tried again");
			//Cancelled (the window closed): following stops; the run goes on in the API.
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			System.Threading.Tasks.Task<RecallSynchProgress> taskCancelled=RecallSynchFollower.FollowAsync(() => new RecallSynchProgress { State="Running" },
				new ReportNow(x => { }),TimeSpan.FromSeconds(1.5),new StepTimeProvider(),cancellationTokenSource.Token);
			cancellationTokenSource.Cancel();
			Assert.Throws<OperationCanceledException>(() => taskCancelled.GetAwaiter().GetResult());
			//Reads that keep failing: the last failure, after ReadFailuresAllowed tries again.
			int countFailed=0;
			System.Threading.Tasks.Task<RecallSynchProgress> taskFailing=RecallSynchFollower.FollowAsync(
				() => { countFailed++; throw new ApiUnavailableException("getRecallSynchProgress","Not answering."); },
				new ReportNow(x => { }),TimeSpan.FromMilliseconds(1),TimeProvider.System,CancellationToken.None);
			Assert.Throws<ApiUnavailableException>(() => taskFailing.GetAwaiter().GetResult());
			Assert.AreEqual(RecallSynchFollower.ReadFailuresAllowed+1,countFailed);
		}

		///<summary>A clock whose timers fire only when the test says so: Task.Delay(interval,this) waits until FireLast.</summary>
		private sealed class StepTimeProvider:TimeProvider {
			private readonly System.Collections.Concurrent.BlockingCollection<(TimerCallback callback,object? state,TimeSpan dueTime)> _collectionTimers=
				new System.Collections.Concurrent.BlockingCollection<(TimerCallback,object?,TimeSpan)>();
			private (TimerCallback callback,object? state,TimeSpan dueTime) _timerLast;

			public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period) {
				_collectionTimers.Add((callback,state,dueTime));
				return new StepTimer();
			}

			///<summary>Waits for the next timer made; returns its due time.</summary>
			public TimeSpan WaitForTimer() {
				Assert.IsTrue(_collectionTimers.TryTake(out _timerLast,TimeSpan.FromSeconds(10)),"no timer was made");
				return _timerLast.dueTime;
			}

			public void FireLast() {
				_timerLast.callback(_timerLast.state);
			}
		}

		private sealed class StepTimer:ITimer {
			public bool Change(TimeSpan dueTime,TimeSpan period) {
				return true;
			}

			public void Dispose() {
			}

			public System.Threading.Tasks.ValueTask DisposeAsync() {
				return default;
			}
		}

		private sealed class ReportNow:IProgress<RecallSynchProgress> {
			private readonly Action<RecallSynchProgress> _action;

			public ReportNow(Action<RecallSynchProgress> action) {
				_action=action;
			}

			public void Report(RecallSynchProgress value) {
				_action(value);
			}
		}
		#endregion Recall Types: the progress line
	}
}
