// The Workflow window as it opens and works by itself (docs/specs/openpms-api-mode.md, 3.7.1), against the fake API: which tab it reads, a tab that is shown while another is still being read, the run that
// Run now started, and what it says without the permission Workflow Setup. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Threading;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class WorkflowWindowTests {
		private const string PATH="/api/v1/workflow/";

		///<summary>Opens the window as the program does: it is laid out, with the first tab selected by itself, before its Load. An await comes back to its thread.</summary>
		///<returns>The message boxes that were shown and closed.</returns>
		private static List<string> InWindow(WorkflowPart workflowPart,EnumPermType[] arrayPermissions,Action<FrmWorkflow,WorkflowHarness,WorkflowLoader> action,Action<WorkflowWindowContext>? actionContext=null) {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			return WindowRig.Run(() => {
				SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
				WorkflowAccess workflowAccess=workflowHarness.Access(arrayPermissions);
				WorkflowLoader workflowLoader=new WorkflowLoader(workflowHarness.Api,workflowAccess);
				WorkflowWindowContext workflowWindowContext=new WorkflowWindowContext { Access=workflowAccess,Part=workflowPart,FuncCreateLoader=() => workflowLoader,
					RunFollowInterval=TimeSpan.FromMilliseconds(30) };
				actionContext?.Invoke(workflowWindowContext);
				FrmWorkflow frmWorkflow=new FrmWorkflow(workflowWindowContext);
				WpfGalleryKit.LayOut(frmWorkflow);
				WpfGalleryKit.RaiseLoad(frmWorkflow);
				action(frmWorkflow,workflowHarness,workflowLoader);
			});
		}

		private static void Pump(int milliseconds) {
			DispatcherFrame dispatcherFrame=new DispatcherFrame();
			DispatcherTimer dispatcherTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(milliseconds) };
			dispatcherTimer.Tick+=(sender,e) => {
				dispatcherTimer.Stop();
				dispatcherFrame.Continue=false;
			};
			dispatcherTimer.Start();
			Dispatcher.PushFrame(dispatcherFrame);
		}

		private static void WaitUntil(Func<bool> func,Func<string> funcWhat) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+funcWhat());
				Pump(10);
			}
		}

		private static WpfControls.UI.Grid GetGrid(FrmWorkflow frmWorkflow,string name) => (WpfControls.UI.Grid)frmWorkflow.FindName(name);

		private static string GetStatus(FrmWorkflow frmWorkflow) => ((WpfControls.UI.Label)frmWorkflow.FindName("labelStatus")).Text;

		private static List<string> GetPaths(WorkflowHarness workflowHarness) => workflowHarness.Server.GetRequests().Select(x => x.PathAndQuery.Split('?')[0]).Where(x => x.StartsWith(PATH,StringComparison.Ordinal))
			.Select(x => x.Substring(PATH.Length)).ToList();

		///<summary>The hidden first tab, Jobs, was read, and the runs, asked for meanwhile, never were: the list stayed empty until Refresh.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void Workflow_OpensWithItsRuns() {
			InWindow(WorkflowPart.Daily,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,_) => {
				WaitUntil(() => GetGrid(frmWorkflow,"gridRuns").ListGridRows.Count>0,() => "the runs; asked: "+string.Join(", ",GetPaths(workflowHarness)));
				Assert.AreEqual(1,GetPaths(workflowHarness).Count(x => x=="runs"));
				Assert.AreEqual(1,GetPaths(workflowHarness).Count(x => x=="jobs"),"Once, for the names in the list.");
			});
		}

		///<summary>The line was wiped as soon as it was written: Open on an old alert showed the runs, and nothing said that the alert's own is not among them.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AnAlertsRunThatIsNotInTheList_IsSaid() {
			InWindow(WorkflowPart.Daily,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,_) => {
				WaitUntil(() => GetGrid(frmWorkflow,"gridRuns").ListGridRows.Count>0 && GetStatus(frmWorkflow)=="",() => "the runs");
				frmWorkflow.SelectRun(987654,0);
				Assert.AreEqual("Loading...",GetStatus(frmWorkflow));
				WaitUntil(() => GetStatus(frmWorkflow)!="Loading...",() => "the runs again");
				Assert.AreEqual("The alert's run is not among the recent runs.",GetStatus(frmWorkflow));
			});
		}

		///<summary>That there are more jobs was wiped too. It stands there whenever nothing else is to be said.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void MoreJobsThanShown_IsSaid_AndAFailureStaysWhenAJobIsClicked() {
			InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,workflowLoader) => {
				WpfControls.UI.Grid grid=GetGrid(frmWorkflow,"gridJobs");
				WaitUntil(() => grid.ListGridRows.Count==3 && GetStatus(frmWorkflow)=="",() => "the jobs");
				void Select(int index) {
					grid.SetSelected(index,true);
					typeof(FrmWorkflow).GetMethod("gridJobs_SelectionCommitted",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmWorkflow,new object?[] { null,EventArgs.Empty });
				}
				WorkflowJobsData workflowJobsData=workflowLoader.LoadJobs();
				workflowJobsData.IsMore=true;
				frmWorkflow.ShowJobs(workflowJobsData);
				Select(0);
				Assert.AreEqual("More jobs than shown.",GetStatus(frmWorkflow));
				((WorkflowJob)grid.ListGridRows[2].Tag).JobType=JOB_TYPE_WITHOUT_PREVIEW;
				Select(2);
				Assert.AreEqual(JobPreviews.TextNotOffered,GetStatus(frmWorkflow));
				Select(0);
				Assert.AreEqual("More jobs than shown.",GetStatus(frmWorkflow));
				frmWorkflow.ShowStatus("The OpenPMS API is not available right now.",isDanger:true);
				Select(2);
				Assert.AreEqual("The OpenPMS API is not available right now.",GetStatus(frmWorkflow));
			});
		}

		///<summary>For a user who may see History alone, the hidden tab is not asked for either: its refusal would stand in the window.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void History_AsksForNoJobs() {
			InWindow(WorkflowPart.Daily,new[] { EnumPermType.FamilyModule },(frmWorkflow,workflowHarness,_) => {
				WaitUntil(() => GetPaths(workflowHarness).Contains("history"),() => "the history");
				Pump(200);
				CollectionAssert.AreEqual(new[] { "history" },GetPaths(workflowHarness));
			},x => x.PatNumCurrent=101);
		}

		[TestMethod]
		[Timeout(120000)]
		public void ATabShownWhileAnotherIsRead_IsReadToo() {
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			WorkflowLoader? workflowLoader=null;
			InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,_) => {
				frmWorkflow.SelectTab(WorkflowTab.Templates);
				manualResetEventSlim.Set();
				WaitUntil(() => GetGrid(frmWorkflow,"gridTemplates").ListGridRows.Count>0,() => "the templates; asked: "+string.Join(", ",GetPaths(workflowHarness)));
				Assert.AreEqual("",GetStatus(frmWorkflow));
			},x => {
				Func<WorkflowLoader> funcCreateLoader=x.FuncCreateLoader;
				x.FuncCreateLoader=() => {
					manualResetEventSlim.Wait(TimeSpan.FromSeconds(20));
					return workflowLoader??=funcCreateLoader();
				};
			});
		}

		///<summary>It said "see it on the Runs tab", which Workflow Setup has not, and the row stayed as it was.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow("Succeeded")]
		[DataRow("Failed")]
		public void RunNow_TheRowShowsTheRun_UntilItHasEnded(string stateEnd) {
			InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,workflowLoader) => {
				WpfControls.UI.Grid grid=GetGrid(frmWorkflow,"gridJobs");
				WaitUntil(() => grid.ListGridRows.Count==3 && GetStatus(frmWorkflow)=="",() => "the jobs");
				grid.SetSelected(2,true);
				string GetLastRun() => grid.ListGridRows[0].Cells[4].Text;
				WorkflowRun workflowRun=workflowHarness.Api.RunJob(1,"");
				System.Threading.Tasks.Task task=frmWorkflow.FollowRunAsync(workflowLoader,workflowRun,"Reminders");
				StringAssert.Contains(GetStatus(frmWorkflow),"is queued");
				WaitUntil(() => GetPaths(workflowHarness).Count(x => x=="jobs")==2,() => "the list after the click");
				workflowHarness.Server.Workflow.SetRunState(1,"Running");
				WaitUntil(() => GetLastRun().Contains("(Running)",StringComparison.Ordinal) && GetStatus(frmWorkflow)=="Reminders is running.",() => GetLastRun()+", "+GetStatus(frmWorkflow));
				Pump(200);
				Assert.IsFalse(task.IsCompleted);
				Assert.AreEqual(3,GetPaths(workflowHarness).Count(x => x=="jobs"),"The list is read when something has changed: at the opening, queued, running.");
				workflowHarness.Server.Workflow.SetRunState(1,stateEnd);
				WaitUntil(() => task.IsCompleted,() => "the end");
				StringAssert.Contains(GetLastRun(),"("+stateEnd+")");
				Assert.AreEqual("The run of Reminders has ended: "+stateEnd+". The Manage module's Workflow shows what it did.",GetStatus(frmWorkflow));
				Assert.AreEqual(3L,grid.SelectedTag<WorkflowJob>().JobNum,"The row that is selected stays selected.");
				int count=GetPaths(workflowHarness).Count;
				Pump(200);
				Assert.AreEqual(count,GetPaths(workflowHarness).Count,"Nothing is asked any more.");
			});
		}

		///<summary>The run can be read and the list of jobs can't: it asked for both until the window was closed.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void RunNow_WhenTheJobsCannotBeRead_ItStops_AndSaysWhatToDo() {
			InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,workflowLoader) => {
				WaitUntil(() => GetGrid(frmWorkflow,"gridJobs").ListGridRows.Count==3 && GetStatus(frmWorkflow)=="",() => "the jobs");
				WorkflowRun workflowRun=workflowHarness.Api.RunJob(1,"");
				workflowHarness.Server.Workflow.HashSetForbidden.Add("listWorkflowJobs");
				System.Threading.Tasks.Task task=frmWorkflow.FollowRunAsync(workflowLoader,workflowRun,"Reminders");
				WaitUntil(() => task.IsCompleted,() => "the end");
				Assert.AreEqual(4,GetPaths(workflowHarness).Count(x => x=="runs/"+workflowRun.RunNum));
				StringAssert.Contains(GetStatus(frmWorkflow),"Click Refresh to see the job's last run.");
			});
		}

		///<summary>A click that changes something was dropped without a word while the window was reading, and Save said "Saved.".</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AClickWhileTheWindowReads_SaysThatNothingWasDone() {
			List<string> listMessages=InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,_) => {
				WpfControls.UI.Grid grid=GetGrid(frmWorkflow,"gridJobs");
				WaitUntil(() => grid.ListGridRows.Count==3 && GetStatus(frmWorkflow)=="",() => "the jobs");
				void Click(string name) => typeof(FrmWorkflow).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmWorkflow,new object?[] { null,EventArgs.Empty });
				int CountChanges() => workflowHarness.Server.GetRequests().Count(x => x.Method=="PUT");
				grid.SetSelected(0,true);
				Click("butRefresh_Click");
				Click("butJobOff_Click");
				WaitUntil(() => GetStatus(frmWorkflow)=="",() => "the refresh");
				Assert.AreEqual(0,CountChanges());
				Click("butJobOff_Click");
				WaitUntil(() => CountChanges()==1,() => "turned off");
			});
			StringAssert.Contains(listMessages.Single(),"The window is still reading, so nothing was done.");
		}

		private const string JOB_TYPE_WITHOUT_PREVIEW="Statements";

		///<summary>The kinds that the specification names (/workflow/jobs). A kind that is added there is not offered by that.</summary>
		private static readonly string[] _arrayJobTypes=("Aging AppointmentReminder AttendancePolicy BookingConfirmation CareCreditQuickScreen CareCreditResults ClaimCreation ClaimSnapshot ClaimStatusTracking "
			+"ClaimSubmission ClearinghouseCollection ClearinghouseDelivery ClockCheck CloseBookedRequests DatabaseBackups DatabaseConnections EdgeExpressReconcile EmailInbox EraPosting FamilyBalancer "
			+"FinanceCharges FollowUpSequence HieExport InsuranceCheck InventoryAlerts LateCharges MaintenanceReminders MergeDuplicateCharts MetricsDigest MissedCallFollowUp PayPlanCharges PaySimpleAchStatus "
			+"PodiumInvitations PortalInvitation PredeterminationFollowUp ProcedureReminder RadiologyOrders RecallReminder RecallSync RecurringCharges RepeatingCharges ReportImport SchedulingReleaseNotice "
			+"SignalPurge StaffList Statements TransworldSync").Split(' ');

		///<summary>The kinds of jobs for which the window offers a preview.</summary>
		[TestMethod]
		public void APreview_IsOfferedOnlyForTheKindsThatAreKnownToChangeNothing() {
			CollectionAssert.AreEqual(("AppointmentReminder AttendancePolicy BookingConfirmation CareCreditQuickScreen CareCreditResults ClaimSnapshot ClearinghouseCollection EmailInbox FollowUpSequence "
				+"MergeDuplicateCharts MetricsDigest MissedCallFollowUp PredeterminationFollowUp RecallReminder RecallSync SchedulingReleaseNotice SignalPurge StaffList").Split(' '),_arrayJobTypes.Where(JobPreviews.IsOffered).ToArray());
			Assert.IsTrue(JobPreviews.IsOffered("ClaimsSentCheck"),"A kind of the service that the list above does not have.");
			foreach(string? jobType in new[] { null,"","appointmentreminder","AKindOfTheNextVersion","InsuranceCheck","HieExport","TransworldSync" }) {
				Assert.IsFalse(JobPreviews.IsOffered(jobType),jobType);
			}
		}

		[TestMethod]
		[Timeout(120000)]
		public void Preview_IsGreyForAnyOtherKind_AndTheStatusLineSaysWhy() {
			List<string> listMessages=InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,_) => {
				WpfControls.UI.Grid grid=GetGrid(frmWorkflow,"gridJobs");
				WpfControls.UI.Button butJobPreview=(WpfControls.UI.Button)frmWorkflow.FindName("butJobPreview");
				WaitUntil(() => grid.ListGridRows.Count==3 && GetStatus(frmWorkflow)=="",() => "the jobs");
				void Call(string name) => typeof(FrmWorkflow).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmWorkflow,new object?[] { null,EventArgs.Empty });
				workflowHarness.Server.Workflow.SetJobType(3,JOB_TYPE_WITHOUT_PREVIEW);
				((WorkflowJob)grid.ListGridRows.Single(x => ((WorkflowJob)x.Tag).JobNum==3).Tag).JobType=JOB_TYPE_WITHOUT_PREVIEW;//which is read already
				void Select(string jobType) {
					grid.SetSelected(grid.ListGridRows.FindIndex(x => ((WorkflowJob)x.Tag).JobType==jobType),true);
					Call("gridJobs_SelectionCommitted");
				}
				Assert.IsTrue(butJobPreview.IsEnabled,"Nothing is selected: the click says to select a job.");
				Select(JOB_TYPE_WITHOUT_PREVIEW);
				Assert.AreEqual((false,JobPreviews.TextNotOffered),(butJobPreview.IsEnabled,GetStatus(frmWorkflow)));
				Call("butRefresh_Click");
				Assert.AreEqual("Loading...",GetStatus(frmWorkflow));
				Select(JOB_TYPE_WITHOUT_PREVIEW);
				Assert.AreEqual("Loading...",GetStatus(frmWorkflow),"A click does not take the line of the read away.");
				WaitUntil(() => GetStatus(frmWorkflow)!="Loading...",() => "the refresh");
				Assert.AreEqual((false,JobPreviews.TextNotOffered),(butJobPreview.IsEnabled,GetStatus(frmWorkflow)),"It stays with the selection.");
				CollectionAssert.AreEqual(new List<string>(),WpfGalleryKit.Audit(frmWorkflow).FindAll(x => x.StartsWith("labelStatus",StringComparison.Ordinal)));
				Call("butJobPreview_Click");//as the Preview of the job's form would, too
				Pump(200);
				Assert.IsFalse(GetPaths(workflowHarness).Any(x => x.EndsWith("/Preview",StringComparison.Ordinal)),"Nothing is sent to the API.");
				foreach(string jobType in new[] { "AppointmentReminder","FollowUpSequence" }) {
					Select(jobType);
					Assert.AreEqual((true,""),(butJobPreview.IsEnabled,GetStatus(frmWorkflow)),jobType);
				}
			});
			StringAssert.Contains(listMessages.Single(),JobPreviews.TextNotOffered);
		}

		[TestMethod]
		[Timeout(120000)]
		public void ARefusedPreview_IsShownInTheApisWords() {
			List<string> listMessages=InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,_) => {
				WpfControls.UI.Grid grid=GetGrid(frmWorkflow,"gridJobs");
				WaitUntil(() => grid.ListGridRows.Count==3 && GetStatus(frmWorkflow)=="",() => "the jobs");
				workflowHarness.Server.Workflow.RefusalOfPreview=(409,JobPreviews.CodeUnavailable,"This kind of job has no preview");
				grid.SetSelected(0,true);
				typeof(FrmWorkflow).GetMethod("butJobPreview_Click",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmWorkflow,new object?[] { null,EventArgs.Empty });
				Assert.AreEqual("Previewing...",GetStatus(frmWorkflow));
				WaitUntil(() => GetStatus(frmWorkflow)=="",() => "the refusal");
				Pump(200);
			});
			StringAssert.Contains(listMessages.Single(),"This kind of job has no preview. Synthetic detail");//the API says there that nothing was done, and where to look
		}

		///<summary>A save that ended with an error before anything was sent: "Saved." was written over the line that says why.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(false)]
		[DataRow(true)]
		public void SettingsSave_SaysSaved_OnlyWhenItWasSaved(bool isSaved) {
			InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,_) => {
				const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;
				WaitUntil(() => GetGrid(frmWorkflow,"gridJobs").ListGridRows.Count==3 && GetStatus(frmWorkflow)=="",() => "the jobs");
				frmWorkflow.SelectTab(WorkflowTab.Settings);
				WaitUntil(() => typeof(FrmWorkflow).GetField("_workflowSettingsData",FLAGS)!.GetValue(frmWorkflow)!=null && GetStatus(frmWorkflow)=="",() => "the settings");
				frmWorkflow.ShowSection("Sending");
				WorkflowFormPanel workflowFormPanel=(WorkflowFormPanel)typeof(FrmWorkflow).GetField("_workflowFormPanelSettings",FLAGS)!.GetValue(frmWorkflow)!;
				Dictionary<WorkflowField,System.Windows.FrameworkElement> dictControls=(Dictionary<WorkflowField,System.Windows.FrameworkElement>)typeof(WorkflowFormPanel).GetField("_dictControls",FLAGS)!
					.GetValue(workflowFormPanel)!;
				((WpfControls.UI.CheckBox)dictControls.Single(x => x.Key.Name=="StopsManualMessages").Value).Checked=false;
				if(!isSaved) {
					workflowHarness.ETags.Clear();//as when nothing was read that could be changed
				}
				typeof(FrmWorkflow).GetMethod("butSettingsSave_Click",FLAGS)!.Invoke(frmWorkflow,new object?[] { null,EventArgs.Empty });
				WaitUntil(() => GetStatus(frmWorkflow)!="Saving...",() => "the end of the save");
				Assert.AreEqual(isSaved ? 1 : 0,workflowHarness.Server.GetRequests().Count(x => x.Method=="PUT"));
				Assert.AreEqual(isSaved,GetStatus(frmWorkflow)=="Saved.",GetStatus(frmWorkflow));
				Assert.AreNotEqual("",GetStatus(frmWorkflow));
			});
		}

		///<summary>"Saved." stood in the line while the next change was typed, and also after that one was refused.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void SettingsSave_SavedGoesAway_WithTheNextChangeAndWithARefusal() {
			List<string> listMessages=InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,_) => {
				const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;
				WaitUntil(() => GetGrid(frmWorkflow,"gridJobs").ListGridRows.Count==3 && GetStatus(frmWorkflow)=="",() => "the jobs");
				frmWorkflow.SelectTab(WorkflowTab.Settings);
				WaitUntil(() => typeof(FrmWorkflow).GetField("_workflowSettingsData",FLAGS)!.GetValue(frmWorkflow)!=null && GetStatus(frmWorkflow)=="",() => "the settings");
				frmWorkflow.ShowSection("Sending");
				System.Windows.FrameworkElement GetControl(string name) {
					object workflowFormPanel=typeof(FrmWorkflow).GetField("_workflowFormPanelSettings",FLAGS)!.GetValue(frmWorkflow)!;//a new one after each save
					return ((Dictionary<WorkflowField,System.Windows.FrameworkElement>)typeof(WorkflowFormPanel).GetField("_dictControls",FLAGS)!.GetValue(workflowFormPanel)!).Single(x => x.Key.Name==name).Value;
				}
				void Click(string name) => typeof(FrmWorkflow).GetMethod(name,FLAGS)!.Invoke(frmWorkflow,new object?[] { null,EventArgs.Empty });
				int countChanged=0;
				void Save(string textExpected) {
					Click("butSettingsSave_Click");
					WaitUntil(() => GetStatus(frmWorkflow)!="Saving...",() => "the end of the save");
					Assert.AreEqual(textExpected,GetStatus(frmWorkflow));
				}
				void SaveAChange() {
					((WpfControls.UI.TextBox)GetControl("Reason")).Text="Synthetic reason "+(++countChanged).ToString(System.Globalization.CultureInfo.InvariantCulture);
					Save("Saved.");
				}
				SaveAChange();
				((WpfControls.UI.TextBox)GetControl("Reason")).Text="Typed after the save";
				Assert.AreEqual("",GetStatus(frmWorkflow),"Something is changed.");
				SaveAChange();
				//A change that is refused: sending turned off with no reason given (the message is closed by the rig).
				((WpfControls.UI.CheckBox)GetControl("Enabled")).Checked=false;
				((WpfControls.UI.TextBox)GetControl("Reason")).Text="";
				typeof(FrmWorkflow).GetMethod("ShowStatusOfSave",FLAGS)!.Invoke(frmWorkflow,new object[] { "Saved." });//as when the change had raised nothing
				Save("");
				frmWorkflow.ShowSection("Sending");
				Save("Nothing was changed.");
				((WpfControls.UI.TextBox)GetControl("Reason")).Text="Again";
				Assert.AreEqual("",GetStatus(frmWorkflow));
				SaveAChange();
				Click("listSections_SelectionChangeCommitted");
				Assert.AreEqual("",GetStatus(frmWorkflow),"Another section.");
				//What is said of a failure or of a read stays.
				frmWorkflow.ShowStatus("Synthetic failure",isDanger:true);
				((WpfControls.UI.TextBox)GetControl("Reason")).Text="Once more";
				Assert.AreEqual("Synthetic failure",GetStatus(frmWorkflow));
			});
			StringAssert.Contains(listMessages.Single(),"Say why sending is turned off");
		}

		[TestMethod]
		[Timeout(120000)]
		public void RunNow_AnInactiveUser_AsksNothing_AndAClosedWindowFollowsNoRun() {
			bool isInactive=true;
			InWindow(WorkflowPart.Setup,new[] { EnumPermType.WorkflowSetup },(frmWorkflow,workflowHarness,workflowLoader) => {
				WaitUntil(() => GetGrid(frmWorkflow,"gridJobs").ListGridRows.Count==3 && GetStatus(frmWorkflow)=="",() => "the jobs");
				WorkflowRun workflowRun=workflowHarness.Api.RunJob(1,"");
				System.Threading.Tasks.Task task=frmWorkflow.FollowRunAsync(workflowLoader,workflowRun,"Reminders");
				int count=GetPaths(workflowHarness).Count;
				Pump(200);
				Assert.AreEqual(count,GetPaths(workflowHarness).Count,"Neither the run nor the jobs.");
				isInactive=false;
				WaitUntil(() => GetPaths(workflowHarness).Count>count,() => "it goes on");
				typeof(FrmWorkflow).GetMethod("FrmWorkflow_FormClosed",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmWorkflow,new object?[] { null,EventArgs.Empty });
				WaitUntil(() => task.IsCompleted,() => "the end");
			},x => x.FuncIsInactive=() => isInactive);
		}

		///<summary>A job with several tasks has a field for the task list of each. The lists were read for every field, and "The task lists could not be read" was said as often.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void TheTaskLists_AreReadOnceForAForm() {
			const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;
			const string TASK=@"{""type"":""object"",""properties"":{""TaskListNum"":{""type"":""integer""},""PriorityDefNum"":{""type"":""integer""}}}";
			JsonObject schema=WorkflowForm.ParseSchema(@"{""type"":""object"",""properties"":{""First"":"+TASK+@",""Second"":"+TASK+@",""Third"":"+TASK+"}}");
			List<WorkflowReferenceKind> listRead=new List<WorkflowReferenceKind>();
			WindowRig.Run(() => {
				WorkflowForm workflowForm=new WorkflowForm(schema,null,WorkflowTime.Utc);
				Assert.AreEqual(3,workflowForm.ListFields.Count(x => x.ReferenceKind==WorkflowReferenceKind.TaskList));
				WorkflowWindowContext workflowWindowContext=new WorkflowWindowContext { FuncChoices=x => {
					listRead.Add(x);
					return new List<KeyValuePair<long,string>> { new KeyValuePair<long,string>(4,"Front desk") };
				} };
				WorkflowFormPanel workflowFormPanel=new WorkflowFormPanel(workflowForm,workflowWindowContext,new WpfControls.UI.PanelAutoScroll(),500,null,isReadOnly:false);
				Dictionary<WorkflowField,System.Windows.FrameworkElement> dictControls=(Dictionary<WorkflowField,System.Windows.FrameworkElement>)typeof(WorkflowFormPanel).GetField("_dictControls",FLAGS)!
					.GetValue(workflowFormPanel)!;
				foreach(WpfControls.UI.ComboBox comboBox in dictControls.Where(x => x.Key.ReferenceKind==WorkflowReferenceKind.TaskList).Select(x => (WpfControls.UI.ComboBox)x.Value)) {
					Assert.AreEqual("4",comboBox.Items.GetObjectAt(1),"Each field has them.");
				}
			});
			CollectionAssert.AreEqual(new[] { WorkflowReferenceKind.TaskList,WorkflowReferenceKind.TaskPriority },listRead);
		}

		[TestMethod]
		[Timeout(120000)]
		public void WithoutWorkflowSetup_TheWindowSaysWhichPermissionIsMissing() {
			InWindow(WorkflowPart.Setup,new EnumPermType[0],(frmWorkflow,workflowHarness,_) => {
				string text="The tabs Jobs and Templates are not shown: they need the permission "+GroupPermissions.GetDesc(EnumPermType.WorkflowSetup)+".";
				Assert.AreEqual("Loading...",GetStatus(frmWorkflow));
				WaitUntil(() => GetStatus(frmWorkflow)!="Loading...",() => "the settings");
				Assert.AreEqual(text,GetStatus(frmWorkflow),"It stays after the tab is read.");
				CollectionAssert.AreEqual(new List<string>(),WpfGalleryKit.Audit(frmWorkflow).FindAll(x => x.StartsWith("labelStatus",StringComparison.Ordinal)));
			});
		}
	}
}
