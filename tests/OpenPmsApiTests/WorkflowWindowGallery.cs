// API-2: the Workflow windows (docs/specs/openpms-api-mode.md, 3.7.1; docs/port-notes/API-2.md) with what the fake API serves, loaded
// synchronously and handed to the windows: every tab, a job's form, a sequence's steps, a preview, a run's items, a template, a note. The layout
// audit runs everywhere (every control of the tab or window inside it, no two overlapping, no label's or button's text cut, also in the
// generated forms). The gallery at 100% and 150% (OPMS_API2_GALLERY) and the how-to pictures (OPMS_UI_DOC_SCREENSHOTS) are opt-in and need a
// connected desktop. Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class WorkflowWindowGallery {
		///<summary>The states drawn, each a window ready to be laid out.</summary>
		private static readonly string[] _arrayStates={ "jobs","templates","settings-alert-task","settings-quiet-hours","settings-sending","settings-sending-not-offered",
			"runs","history","job-form","sequence-form","sequence-steps","preview","run-items","template-form","alert-note",
			//CH-INTERVENE (clearinghouse-followups.md, section 6): Payer Site Needs a Person with and without a code box. ALERTS-ONE
			//(consistency-fixes.md, section 4): the Alerts tab (its states alerts, alerts-no-setup and alerts-respond) went to the Alerts window,
			//drawn in tests/UiRefreshTests/AlertsOneGallery.cs; Respond is that window's Open.
			"intervention-code","intervention-done",
			//API-2b (3.7.1; owner, 2026-12-02): opened from Setup > Manage > Workflow while the API cannot serve workflow, the window says why.
			"unavailable-not-offered","unavailable-not-answering","unavailable-no-permission",
			//INSCHECK-TIME (consistency-fixes.md, section 3): the insurance check's form, its schedule the Ins Verify Batch times of Scheduled
			//Processes (read only, with Scheduled Processes...), and with no time set.
			"job-form-practice","job-form-practice-no-time",
			//OS-DATA (od-service-jobs-api.md, section 4): the claim snapshot and HIE export jobs' forms (their schedules the program's Preferences and HIE
			//Setup, read only, with a button to each) and the Jobs tab with both.
			"job-form-claim-snapshot","job-form-hie-export","jobs-data" };
		///<summary>CH-INTERVENE: the moment the payer site's alert and window are drawn at, fixed so that the pictures do not change from one drawing
		///to the next (8:15 AM in the practice's time zone, the morning of the fake API's other alerts).</summary>
		private static readonly DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,11,28,16,15,0,TimeSpan.Zero);

		[TestMethod]
		public void LayoutAudit_EveryState_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			using WorkflowHarness workflowHarnessNoSending=new WorkflowHarness(null,"getWorkflowSending","updateWorkflowSending");
			WorkflowGalleryKit.RunSta(() => {
				foreach(string state in _arrayStates) {
					FrameworkElement frm=CreateWindow(state,state=="settings-sending-not-offered" ? workflowHarnessNoSending : workflowHarness);
					listProblems.AddRange(WorkflowGalleryKit.Audit(frm).Select(x => state+": "+x));
				}
			});
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"WorkflowLayoutAudit.txt"),listProblems);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		[TestMethod]
		public void Gallery_Workflow_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_API2_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_API2_GALLERY names the folder for the Workflow pictures.");
			}
			Directory.CreateDirectory(folder!);
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			using WorkflowHarness workflowHarnessNoSending=new WorkflowHarness(null,"getWorkflowSending","updateWorkflowSending");
			WorkflowGalleryKit.RunSta(() => {
				WorkflowGalleryKit.ThrowIfNotDrawing();
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						FrameworkElement frm=CreateWindow(state,state=="settings-sending-not-offered" ? workflowHarnessNoSending : workflowHarness);
						WorkflowGalleryKit.Render(frm,Path.Combine(folder!,"workflow-"+state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>The how-to pictures (docs/how-to/use-the-workflow-window.md): the Jobs tab and a job's form, at 100%.</summary>
		[TestMethod]
		public void HowToScreenshots_Workflow() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder!);
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowGalleryKit.RunSta(() => {
				WorkflowGalleryKit.ThrowIfNotDrawing();
				WorkflowGalleryKit.Render(CreateWindow("jobs",workflowHarness),Path.Combine(folder!,"howto-workflow-jobs.png"),1f);
				WorkflowGalleryKit.Render(CreateWindow("job-form",workflowHarness),Path.Combine(folder!,"howto-workflow-job-form.png"),1f);
				//CH-INTERVENE: Payer Site Needs a Person, asking for a code.
				WorkflowGalleryKit.Render(CreateWindow("intervention-code",workflowHarness),Path.Combine(folder!,"howto-workflow-intervention.png"),1f);
			});
		}

		///<summary>The window context with fictional names; nothing loads by itself.</summary>
		private static WorkflowWindowContext CreateContext(WorkflowHarness workflowHarness,bool isSetup) {
			WorkflowAccess workflowAccess=isSetup ? workflowHarness.Access(EnumPermType.WorkflowSetup,EnumPermType.SecurityAdmin) : workflowHarness.Access();
			WorkflowWindowContext workflowWindowContext=new WorkflowWindowContext {
				Access=workflowAccess,
				Time=WorkflowTime.FromZoneName("America/Los_Angeles"),
				IsLoadAutomatic=false,
				HasClinics=true,
				FuncClinicName=x => x==null ? "" : x==2 ? "North Office" : "Main Street Office",
				FuncUserName=x => x==7 ? "Sam Rivera" : "Jordan Lee",
				FuncPatientName=x => x==null ? "" : "Example, Patient "+(x.Value-99).ToString(System.Globalization.CultureInfo.InvariantCulture),
				FuncChoices=x => x==WorkflowReferenceKind.TaskList ? new List<KeyValuePair<long,string>> { new KeyValuePair<long,string>(4,"Front desk") }
					: x==WorkflowReferenceKind.User ? new List<KeyValuePair<long,string>> { new KeyValuePair<long,string>(7,"Sam Rivera") }
					: x==WorkflowReferenceKind.Clinic ? new List<KeyValuePair<long,string>> { new KeyValuePair<long,string>(1,"Main Street Office"),
						new KeyValuePair<long,string>(2,"North Office") }
					: new List<KeyValuePair<long,string>>(),
				PatNumCurrent=101,
			};
			workflowWindowContext.FuncCreateLoader=() => new WorkflowLoader(workflowHarness.Api,workflowAccess);
			workflowWindowContext.ListTemplates.Add(new KeyValuePair<long,string>(1,"first-text Text (en)"));
			return workflowWindowContext;
		}

		private static FrameworkElement CreateWindow(string state,WorkflowHarness workflowHarness) {
			if(state.StartsWith("unavailable-",StringComparison.Ordinal)) {
				//What the main window opens when the API cannot serve workflow (WorkflowEntry.GetUnavailable): nothing loads.
				WorkflowUnavailable workflowUnavailable=state=="unavailable-not-offered"
					? WorkflowEntry.GetUnavailable(true,new WorkflowAlertStatus(WorkflowAlertMonitorState.NotServed,0,false,""),null)!
					: state=="unavailable-no-permission" ? new WorkflowUnavailable(WorkflowUnavailable.TextNoTab)
					: WorkflowEntry.GetUnavailable(true,new WorkflowAlertStatus(WorkflowAlertMonitorState.Failed,0,false,
						"The OpenPMS API is not answering."),null)!;
				FrmWorkflow frmWorkflowUnavailable=new FrmWorkflow(new WorkflowWindowContext { UnavailableText=workflowUnavailable.Text,
					IsLoadAutomatic=false });
				WorkflowGalleryKit.RaiseLoad(frmWorkflowUnavailable);
				return frmWorkflowUnavailable;
			}
			WorkflowWindowContext workflowWindowContext=CreateContext(workflowHarness,isSetup:true);
			//UI-ORG-1 (ui-organization.md #6): the daily window shows Runs and History (ALERTS-ONE); the setup window Jobs, Templates and Settings.
			workflowWindowContext.Part=state=="runs" || state=="history" ? WorkflowPart.Daily : WorkflowPart.Setup;
			WorkflowLoader workflowLoader=workflowWindowContext.FuncCreateLoader();
			WorkflowJobsData workflowJobsData=workflowLoader.LoadJobs();
			switch(state) {
				case "job-form-claim-snapshot":
				case "job-form-hie-export":
				case "jobs-data":
					return CreateDataJobWindow(state,workflowHarness,workflowWindowContext,workflowLoader);
				case "job-form-practice":
				case "job-form-practice-no-time": {
					long jobNumPractice=state=="job-form-practice" ? workflowHarness.Server.Workflow.AddInsuranceCheckForTest(true,"05:00","13:00")
						: workflowHarness.Server.Workflow.AddInsuranceCheckForTest(true);
					return CreatePracticeJobForm(workflowWindowContext,workflowLoader,jobNumPractice);
				}
				case "job-form":
				case "sequence-form":
				case "sequence-steps": {
					long jobNum=state=="job-form" ? 1 : 2;
					WorkflowJob workflowJob=workflowLoader.Api.GetJob(jobNum);
					WorkflowJobType workflowJobType=workflowJobsData.ListJobTypes.Single(x => x.JobType==workflowJob.JobType);
					JsonObject jsonObjectSchema=WorkflowSchemas.GetJob(workflowJobType,true,true,false);
					JsonObject jsonObjectJob=ApiWorkflow.ToJsonObject(workflowJob);
					JsonObject jsonObjectValue=new JsonObject();
					foreach(string name in new[] { "Name","Description","ClinicNum","StartAt","ActsAsUserNum","Trigger","Settings" }) {
						if(jsonObjectJob.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
							jsonObjectValue[name]=jsonNode?.DeepClone();
						}
					}
					WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,jsonObjectValue,workflowWindowContext.Time);
					if(state=="sequence-steps") {
						WorkflowField workflowField=workflowForm.GetField("Settings.Steps")!;
						FrmWorkflowRows frmWorkflowRows=new FrmWorkflowRows(workflowField.Title,workflowField.ItemSchema!,workflowField.ListRows,workflowWindowContext,
							workflowField.Depth+1,true);
						WorkflowGalleryKit.RaiseLoad(frmWorkflowRows);
						return frmWorkflowRows;
					}
					FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("Job: "+workflowJob.Name,workflowForm,workflowWindowContext,false);
					frmWorkflowForm.ActionExtra=x => { };
					WorkflowGalleryKit.RaiseLoad(frmWorkflowForm);
					return frmWorkflowForm;
				}
				case "preview": {
					WorkflowPreview workflowPreview=workflowLoader.Api.PreviewJob(1,null,true,0);
					FrmWorkflowGrid frmWorkflowGrid=new FrmWorkflowGrid("Preview: Reminders 72, 24 and 2 hours before",WorkflowView.GetPreview(workflowPreview.Items,
						workflowWindowContext.Time,new Dictionary<long,string> { { 1,"first-text Text (en)" } }));
					frmWorkflowGrid.TextTop="As of "+workflowWindowContext.Time.Format(workflowPreview.AsOf)+", a run would do: "
						+WorkflowView.GetCounts(workflowPreview.Counts)+". Nothing is sent by a preview.";
					frmWorkflowGrid.FuncDetail=x => x is WorkflowPreviewItem item ? item.Text??"" : "";
					frmWorkflowGrid.FuncMore=() => Tuple.Create(new WorkflowGrid(),false);
					WorkflowGalleryKit.RaiseLoad(frmWorkflowGrid);
					return frmWorkflowGrid;
				}
				case "run-items": {
					WorkflowListData<WorkflowRunItem> workflowListData=workflowLoader.LoadRunItems(1,0);
					FrmWorkflowGrid frmWorkflowGrid=new FrmWorkflowGrid("Run items",WorkflowView.GetItems(workflowListData.ListItems,workflowWindowContext.Time,
						workflowWindowContext.FuncPatientName,withJob:false));
					frmWorkflowGrid.TextTop="Running: 9 sent, 3 skipped.";
					frmWorkflowGrid.IsMore=workflowListData.IsMore;
					frmWorkflowGrid.FuncMore=() => Tuple.Create(new WorkflowGrid(),false);
					WorkflowGalleryKit.RaiseLoad(frmWorkflowGrid);
					return frmWorkflowGrid;
				}
				case "template-form": {
					WorkflowTemplate workflowTemplate=workflowLoader.Api.GetTemplate(1);
					JsonObject jsonObjectValue=new JsonObject { ["Name"]=workflowTemplate.Name,["Channel"]=workflowTemplate.Channel,["Language"]=workflowTemplate.Language,
						["Body"]=workflowTemplate.Body };
					WorkflowForm workflowForm=new WorkflowForm(WorkflowSchemas.GetTemplate(isNew:false),jsonObjectValue,workflowWindowContext.Time);
					FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("Template: first-text Text (en)",workflowForm,workflowWindowContext,false);
					frmWorkflowForm.ActionExtra=x => { };
					WorkflowGalleryKit.RaiseLoad(frmWorkflowForm);
					return frmWorkflowForm;
				}
				case "intervention-code":
				case "intervention-done": {
					ClearinghouseIntervention clearinghouseIntervention=FakeClearinghouseApi.MakeIntervention(5,isCode:state=="intervention-code");
					clearinghouseIntervention.DateTimeRaised=_dateTimeNow.AddMinutes(-5);
					clearinghouseIntervention.DateTimeExpires=_dateTimeNow.AddMinutes(25);
					InterventionView interventionView=OpenPmsApiInterventions.GetView(clearinghouseIntervention,"Example Dental Plan",_dateTimeNow);
					FrmClearinghouseIntervention frmClearinghouseIntervention=new FrmClearinghouseIntervention(new InterventionWindowData { InterventionNum=5,
						View=interventionView });
					WorkflowGalleryKit.RaiseLoad(frmClearinghouseIntervention);
					return frmClearinghouseIntervention;
				}
				case "alert-note": {
					WorkflowForm workflowForm=new WorkflowForm(WorkflowForm.ParseSchema(WorkflowSchemas.GetNote(1000,"What was done")),null,workflowWindowContext.Time);
					FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("Acknowledge: The morning staff list failed",workflowForm,workflowWindowContext,false);
					WorkflowGalleryKit.RaiseLoad(frmWorkflowForm);
					return frmWorkflowForm;
				}
			}
			FrmWorkflow frmWorkflow=new FrmWorkflow(workflowWindowContext);
			WorkflowGalleryKit.RaiseLoad(frmWorkflow);
			switch(state) {
				case "jobs":
					frmWorkflow.ShowJobs(workflowJobsData);
					frmWorkflow.SelectTab(WorkflowTab.Jobs);
					break;
				case "templates":
					frmWorkflow.ShowTemplates(workflowLoader.LoadTemplates(),workflowJobsData);
					frmWorkflow.SelectTab(WorkflowTab.Templates);
					break;
				case "runs":
					frmWorkflow.ShowRuns(workflowLoader.LoadRuns(),workflowJobsData);
					frmWorkflow.SelectTab(WorkflowTab.Runs);
					break;
				case "history":
					frmWorkflow.ShowHistory(workflowLoader.LoadHistory(101,0),isAppend:false);
					frmWorkflow.SelectTab(WorkflowTab.History);
					break;
				default://settings-...
					frmWorkflow.SelectTab(WorkflowTab.Settings);
					WorkflowGalleryKit.LayOut(frmWorkflow);
					frmWorkflow.ShowSettings(workflowLoader.LoadSettings(null));
					frmWorkflow.ShowSection(state=="settings-quiet-hours" ? "Quiet hours" : state.StartsWith("settings-sending",StringComparison.Ordinal) ? "Sending" : "Alert task");
					break;
			}
			return frmWorkflow;
		}
	}

	public partial class WorkflowWindowGallery {
		///<summary>INSCHECK-TIME: the insurance check's job form as Workflow Setup opens it. On main's tree (the before pictures, no
		///InsuranceCheckSchedule) the form edits its schedule as any job's; the new members are reached by reflection, so the file runs on both.
		///</summary>
		private static FrameworkElement CreatePracticeJobForm(WorkflowWindowContext workflowWindowContext,WorkflowLoader workflowLoader,long jobNum) {
			WorkflowJob workflowJob=workflowLoader.Api.GetJob(jobNum);
			WorkflowJobType workflowJobType=workflowLoader.Api.ListJobTypes().Items.Single(x => x.JobType==workflowJob.JobType);
			JsonObject jsonObjectSchema=WorkflowSchemas.GetJob(workflowJobType,true,true,false);
			JsonObject jsonObjectJob=ApiWorkflow.ToJsonObject(workflowJob);
			JsonObject jsonObjectValue=new JsonObject();
			foreach(string name in new[] { "Name","Description","ClinicNum","StartAt","ActsAsUserNum","Trigger","Settings" }) {
				if(jsonObjectJob.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
					jsonObjectValue[name]=jsonNode?.DeepClone();
				}
			}
			Type? typeSchedule=typeof(WorkflowForm).Assembly.GetType("OpenPmsDentalBusiness.Api.Workflow.InsuranceCheckSchedule");
			string textSchedule="";
			if(typeSchedule!=null) {
				typeSchedule.GetMethod("RemoveTrigger")!.Invoke(null,new object[] { jsonObjectSchema,jsonObjectValue });
				textSchedule=(string)typeSchedule.GetMethod("GetJobScheduleText")!.Invoke(null,new object?[] { workflowJob.Trigger })!;
				typeof(WorkflowSchemas).GetMethod("RemoveEmptySettings")!.Invoke(null,new object[] { jsonObjectSchema,jsonObjectValue });
			}
			WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,jsonObjectValue,workflowWindowContext.Time);
			FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("Job: "+workflowJob.Name,workflowForm,workflowWindowContext,false);
			frmWorkflowForm.ActionExtra=x => { };
			if(typeSchedule!=null) {
				typeof(FrmWorkflowForm).GetProperty("TextSchedule")!.SetValue(frmWorkflowForm,textSchedule);
				typeof(FrmWorkflowForm).GetProperty("ActionSchedule")!.SetValue(frmWorkflowForm,(Action)(() => { }));
			}
			WorkflowGalleryKit.RaiseLoad(frmWorkflowForm);
			return frmWorkflowForm;
		}
	}

	///<summary>API-2's gallery helper (API-1 has its own, WpfGalleryKit). Draws and audits WPF windows off screen (as API-0's gallery does): on an STA thread, a hidden HwndSource, RenderTargetBitmap.</summary>
	public static class WorkflowGalleryKit {
		public static void RunSta(Action action) {
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if(exception is AssertInconclusiveException || exception is AssertFailedException) {
				throw exception;
			}
			if(exception!=null) {
				throw new AssertFailedException("The window could not be laid out: "+exception,exception);
			}
		}

		public static void RaiseLoad(FrameworkElement frm) {
			for(Type? type=frm.GetType();type!=null;type=type.BaseType) {
				FieldInfo? fieldInfo=type.GetField("Load",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
				if(fieldInfo!=null) {
					((EventHandler?)fieldInfo.GetValue(frm))?.Invoke(frm,EventArgs.Empty);
					return;
				}
			}
			throw new AssertFailedException("No Load event on the Frm.");
		}

		public static void LayOut(FrameworkElement frm) {
			for(int i=0;i<3;i++) {
				frm.Measure(new Size(frm.Width,frm.Height));
				frm.Arrange(new Rect(0,0,frm.Width,frm.Height));
				frm.UpdateLayout();
			}
		}

		///<summary>Every visible named control of each container the user sees (the window, the selected tab page, a form's scrolling panel) inside it,
		///no two overlapping, and no label's or button's text cut.</summary>
		public static List<string> Audit(FrameworkElement frm) {
			LayOut(frm);
			List<string> listProblems=new List<string>();
			System.Windows.Controls.Panel panelRoot=(System.Windows.Controls.Panel)((System.Windows.Controls.UserControl)frm).Content;
			List<Tuple<FrameworkElement,List<FrameworkElement>>> listContainers=new List<Tuple<FrameworkElement,List<FrameworkElement>>>();
			listContainers.Add(Tuple.Create((FrameworkElement)panelRoot,panelRoot.Children.OfType<FrameworkElement>().ToList()));
			foreach(System.Windows.Controls.TabControl tabControl in Descendants(frm).OfType<System.Windows.Controls.TabControl>()) {
				if(tabControl.SelectedItem is System.Windows.Controls.TabItem tabItem && tabItem.Content is System.Windows.Controls.ItemsControl itemsControl) {
					listContainers.Add(Tuple.Create((FrameworkElement)itemsControl,itemsControl.Items.OfType<FrameworkElement>().ToList()));
				}
			}
			foreach(WpfControls.UI.PanelAutoScroll panelAutoScroll in Descendants(frm).OfType<WpfControls.UI.PanelAutoScroll>().ToList()) {
				listContainers.Add(Tuple.Create((FrameworkElement)panelAutoScroll,panelAutoScroll.Items.OfType<FrameworkElement>().ToList()));
			}
			foreach(Tuple<FrameworkElement,List<FrameworkElement>> tuple in listContainers) {
				FrameworkElement container=tuple.Item1;
				bool isScrolling=container is WpfControls.UI.PanelAutoScroll;
				List<FrameworkElement> listElements=tuple.Item2.Where(x => x.Visibility==Visibility.Visible && x.ActualWidth>0).ToList();
				Dictionary<FrameworkElement,Rect> dictRects=new Dictionary<FrameworkElement,Rect>();
				foreach(FrameworkElement element in listElements) {
					Point point=element.TranslatePoint(new Point(0,0),container);
					Rect rect=new Rect(point,new Size(element.ActualWidth,element.ActualHeight));
					dictRects[element]=rect;
					bool isOutside=rect.Left<-0.5 || rect.Top<-0.5 || rect.Right>container.ActualWidth+0.5 || (!isScrolling && rect.Bottom>container.ActualHeight+0.5);
					if(isOutside) {
						listProblems.Add(Name(element)+" is outside its container ("+rect+" in "+container.ActualWidth+" x "+container.ActualHeight+").");
					}
				}
				List<FrameworkElement> listKeys=dictRects.Keys.ToList();
				for(int i=0;i<listKeys.Count;i++) {
					for(int j=i+1;j<listKeys.Count;j++) {
						if(listKeys[i] is System.Windows.Controls.TabControl || listKeys[j] is System.Windows.Controls.TabControl) {
							continue;
						}
						Rect rectIntersect=Rect.Intersect(dictRects[listKeys[i]],dictRects[listKeys[j]]);
						if(!rectIntersect.IsEmpty && rectIntersect.Width>0.5 && rectIntersect.Height>0.5) {
							listProblems.Add(Name(listKeys[i])+" overlaps "+Name(listKeys[j])+".");
						}
					}
				}
				foreach(FrameworkElement element in listElements.Where(x => x is WpfControls.UI.Label || x is WpfControls.UI.Button || x is WpfControls.UI.CheckBox)) {
					foreach(System.Windows.Controls.TextBlock textBlock in Descendants(element).OfType<System.Windows.Controls.TextBlock>()) {
						if(string.IsNullOrEmpty(textBlock.Text)) {
							continue;
						}
						double widthAvailable=Math.Max(1,textBlock.ActualWidth>0 && textBlock.TextWrapping!=TextWrapping.NoWrap ? textBlock.ActualWidth
							: element.ActualWidth-textBlock.Margin.Left-textBlock.Margin.Right-textBlock.Padding.Left-textBlock.Padding.Right
							-(element is WpfControls.UI.CheckBox ? 16 : 0));
						System.Windows.Controls.TextBlock textBlockMeasured=new System.Windows.Controls.TextBlock {
							Text=textBlock.Text,FontFamily=textBlock.FontFamily,FontSize=textBlock.FontSize,FontWeight=textBlock.FontWeight,TextWrapping=textBlock.TextWrapping,
						};
						textBlockMeasured.Measure(new Size(textBlock.TextWrapping==TextWrapping.NoWrap ? double.PositiveInfinity : widthAvailable,double.PositiveInfinity));
						Size sizeNeeded=textBlockMeasured.DesiredSize;
						if(sizeNeeded.Height>element.ActualHeight+0.5 || (textBlock.TextWrapping==TextWrapping.NoWrap && sizeNeeded.Width>widthAvailable+0.5)) {
							listProblems.Add(Name(element)+" cuts its text ("+Math.Ceiling(sizeNeeded.Width)+" x "+Math.Ceiling(sizeNeeded.Height)+" needed, "
								+element.ActualWidth+" x "+element.ActualHeight+" there): "+textBlock.Text);
						}
					}
				}
			}
			listProblems.AddRange(WpfGalleryKit.LoneToolbarButtons(frm));//TOOLBAR-ROWS
			return listProblems;
		}

		private static string Name(FrameworkElement element) {
			string text=element is WpfControls.UI.Label label ? label.Text : element is WpfControls.UI.Button button ? button.Text
				: element is WpfControls.UI.CheckBox checkBox ? checkBox.Text : "";
			return (element.Name!="" ? element.Name : element.GetType().Name)+(text=="" ? "" : " \""+text+"\"");
		}

		public static IEnumerable<DependencyObject> Descendants(DependencyObject parent) {
			int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
			for(int i=0;i<count;i++) {
				DependencyObject child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
				yield return child;
				foreach(DependencyObject descendant in Descendants(child)) {
					yield return descendant;
				}
			}
		}

		public static void ThrowIfNotDrawing() {
			System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
			using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
				drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black,null,new Rect(2,2,12,12));
			}
			System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(16,16,96,96,
				System.Windows.Media.PixelFormats.Pbgra32);
			renderTargetBitmap.Render(drawingVisual);
			byte[] arrayPixels=new byte[16*16*4];
			renderTargetBitmap.CopyPixels(arrayPixels,16*4,0);
			if(arrayPixels[(8*16+8)*4+3]<128) {
				throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a connected desktop.");
			}
		}

		public static void Render(FrameworkElement frm,string path,float scale) {
			double width=frm.Width;
			double height=frm.Height;
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("GalleryFrm",
				(int)Math.Ceiling(width),(int)Math.Ceiling(height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frm;
				LayOut(frm);
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(width*scale),
					(int)Math.Ceiling(height*scale),96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(System.Windows.Media.Brushes.White,null,new Rect(0,0,width,height));
				}
				renderTargetBitmap.Render(drawingVisual);
				renderTargetBitmap.Render(frm);
				System.Windows.Media.Imaging.PngBitmapEncoder pngBitmapEncoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
				pngBitmapEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(renderTargetBitmap));
				using(FileStream fileStream=File.Create(path)) {
					pngBitmapEncoder.Save(fileStream);
				}
			}
			finally {
				hwndSource.RootVisual=null;
				hwndSource.Dispose();
			}
		}
	}
}
