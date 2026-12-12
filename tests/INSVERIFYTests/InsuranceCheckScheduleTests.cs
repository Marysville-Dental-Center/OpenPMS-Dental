// INSCHECK-TIME (docs/specs/consistency-fixes.md, section 3; docs/port-notes/INSCHECK-TIME.md): what Scheduled Processes says about the OpenPMS
// API's insurance check (InsuranceCheckSchedule.GetView) in each case: the API not the eligibility clearinghouse, no address on this computer, the
// API not reached, an older service without the feature PracticeSchedule, no Ins Verify Batch row, two rows with the job's last run, no Workflow
// Setup, no job, the job off, and the two batch verification features. No database, no window; fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace INSVERIFYTests {
	[TestClass]
	public class InsuranceCheckScheduleTests {
		private static readonly DateTimeOffset _dateTimeLastRun=new DateTimeOffset(2026,12,11,13,0,0,TimeSpan.Zero);

		///<summary>Capabilities with the workflow jobs resource and these features on it (none: an older service).</summary>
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
			int hour=5;
			foreach(ScheduledActionEnum scheduledActionEnum in arrayActions) {
				listRows.Add(new ScheduledProcess { ScheduledAction=scheduledActionEnum,FrequencyToRun=FrequencyToRunEnum.Daily,
					TimeToRun=new DateTime(2026,12,11,hour,0,0) });
				hour+=8;
			}
			return listRows;
		}

		private static WorkflowJob Job(bool isEnabled) {
			return new WorkflowJob { JobNum=4,JobType=InsuranceCheckSchedule.JobType,Name="Insurance check",Enabled=isEnabled,State="Idle",
				TriggerFrom=InsuranceCheckSchedule.TriggerFromPractice,LastRunAt=_dateTimeLastRun,Trigger=new WorkflowTrigger { Kind="Schedule" } };
		}

		private static void AssertNothingElseChanges(InsuranceCheckScheduleView insuranceCheckScheduleView) {
			Assert.IsFalse(insuranceCheckScheduleView.IsLastRunFromApi);
			Assert.IsTrue(insuranceCheckScheduleView.IsCreateAdjustmentsEnabled);
			Assert.IsTrue(insuranceCheckScheduleView.IsChangeInsHistEnabled);
			Assert.AreEqual("",insuranceCheckScheduleView.BoxesNote);
		}

		[TestMethod]
		public void NotTheEligibilityClearinghouse_OpenPmsRunsNone_AndNothingElseChanges() {
			InsuranceCheckScheduleView insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(false,true,Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule),
				Job(true),Rows(ScheduledActionEnum.InsVerifyBatch),true);
			Assert.AreEqual(InsuranceCheckSchedule.TextNotApi,insuranceCheckScheduleView.Text);
			AssertNothingElseChanges(insuranceCheckScheduleView);
		}

		[TestMethod]
		public void NoAddress_NotReached_AndAnOlderService_SayWhy_AndNothingElseChanges() {
			List<ScheduledProcess> listRows=Rows(ScheduledActionEnum.InsVerifyBatch,ScheduledActionEnum.RecallSync);
			InsuranceCheckScheduleView insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,false,null,null,listRows,false);
			Assert.AreEqual(InsuranceCheckSchedule.TextNoAddress+Environment.NewLine+InsuranceCheckSchedule.TextOthers,insuranceCheckScheduleView.Text);
			AssertNothingElseChanges(insuranceCheckScheduleView);
			insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,null,null,listRows,false);
			Assert.AreEqual(InsuranceCheckSchedule.TextNotReached+Environment.NewLine+InsuranceCheckSchedule.TextOthers,insuranceCheckScheduleView.Text);
			AssertNothingElseChanges(insuranceCheckScheduleView);
			//The service before the specification's 0f4313d lists no PracticeSchedule: its own schedule, the line only.
			insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,Capabilities(),Job(true),listRows,true);
			Assert.AreEqual(InsuranceCheckSchedule.TextOwnSchedule+Environment.NewLine+InsuranceCheckSchedule.TextOthers,insuranceCheckScheduleView.Text);
			AssertNothingElseChanges(insuranceCheckScheduleView);
			Assert.IsFalse(InsuranceCheckSchedule.IsServed(Capabilities()));
			Assert.IsFalse(InsuranceCheckSchedule.IsServed(null));
		}

		[TestMethod]
		public void Served_TwoRows_TheJobsLastRun_AndTheTwoBoxesTheJobDoesNotDo() {
			List<ScheduledProcess> listRows=Rows(ScheduledActionEnum.InsVerifyBatch,ScheduledActionEnum.InsVerifyBatch,ScheduledActionEnum.Statements);
			InsuranceCheckScheduleView insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule),
				Job(true),listRows,true);
			Assert.AreEqual(InsuranceCheckSchedule.TextServed+Environment.NewLine+InsuranceCheckSchedule.TextOthers,insuranceCheckScheduleView.Text);
			Assert.IsTrue(insuranceCheckScheduleView.IsLastRunFromApi);
			Assert.AreEqual(WorkflowTime.FromZoneName("America/Los_Angeles").Format(_dateTimeLastRun),insuranceCheckScheduleView.LastRunText,
				"the API job's last run, in practice time");
			//A3: the job does Check annual max, Check deductible and Change effective dates, not the other two.
			Assert.IsFalse(insuranceCheckScheduleView.IsCreateAdjustmentsEnabled);
			Assert.IsFalse(insuranceCheckScheduleView.IsChangeInsHistEnabled);
			Assert.AreEqual("The OpenPMS API does not create adjustments or change insurance history yet.",insuranceCheckScheduleView.BoxesNote);
		}

		[TestMethod]
		public void Served_NoInsVerifyBatchRow_NoTimeIsSet() {
			//A Recall Sync row is not a time of the insurance check.
			InsuranceCheckScheduleView insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule),
				Job(true),Rows(ScheduledActionEnum.RecallSync),true);
			Assert.AreEqual(InsuranceCheckSchedule.TextNoTime+Environment.NewLine+InsuranceCheckSchedule.TextOthers,insuranceCheckScheduleView.Text);
			insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule),Job(true),
				new List<ScheduledProcess>(),true);
			StringAssert.StartsWith(insuranceCheckScheduleView.Text,InsuranceCheckSchedule.TextNoTime);
		}

		[TestMethod]
		public void Served_NoWorkflowSetup_NoJob_AndTheJobOff() {
			List<ScheduledProcess> listRows=Rows(ScheduledActionEnum.InsVerifyBatch);
			SystemCapabilities systemCapabilities=Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule);
			InsuranceCheckScheduleView insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,systemCapabilities,null,listRows,false);
			Assert.AreEqual(InsuranceCheckSchedule.TextServed+" "+InsuranceCheckSchedule.TextLastRunInSetup+Environment.NewLine+InsuranceCheckSchedule.TextOthers,
				insuranceCheckScheduleView.Text);
			Assert.IsTrue(insuranceCheckScheduleView.IsLastRunFromApi);
			Assert.AreEqual("",insuranceCheckScheduleView.LastRunText,"not read: blank, never the program's own column");
			insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,systemCapabilities,null,listRows,true);
			StringAssert.Contains(insuranceCheckScheduleView.Text,InsuranceCheckSchedule.TextNoJob);
			insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,systemCapabilities,Job(false),listRows,true);
			StringAssert.Contains(insuranceCheckScheduleView.Text,InsuranceCheckSchedule.TextJobOff);
		}

		[TestMethod]
		public void Served_TheFeaturesListed_EnableTheirBoxes() {
			List<ScheduledProcess> listRows=Rows(ScheduledActionEnum.InsVerifyBatch);
			InsuranceCheckScheduleView insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule,
				InsuranceCheckSchedule.FeatureCreateAdjustments),Job(true),listRows,true);
			Assert.IsTrue(insuranceCheckScheduleView.IsCreateAdjustmentsEnabled);
			Assert.IsFalse(insuranceCheckScheduleView.IsChangeInsHistEnabled);
			Assert.AreEqual("The OpenPMS API does not change insurance history yet.",insuranceCheckScheduleView.BoxesNote);
			insuranceCheckScheduleView=InsuranceCheckSchedule.GetView(true,true,Capabilities(InsuranceCheckSchedule.FeaturePracticeSchedule,
				InsuranceCheckSchedule.FeatureCreateAdjustments,InsuranceCheckSchedule.FeatureChangeInsHist),Job(true),listRows,true);
			Assert.IsTrue(insuranceCheckScheduleView.IsCreateAdjustmentsEnabled);
			Assert.IsTrue(insuranceCheckScheduleView.IsChangeInsHistEnabled);
			Assert.AreEqual("",insuranceCheckScheduleView.BoxesNote);
			Assert.AreEqual("The OpenPMS API does not create adjustments yet.",InsuranceCheckSchedule.GetBoxesNote(false,true));
		}
	}
}
