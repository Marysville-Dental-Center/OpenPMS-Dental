// API-2: Manage > Workflow (docs/specs/openpms-api-mode.md, sections 3.7 and 3.7.1): the OpenPMS API's workflow jobs, templates, settings, runs,
// a patient's history (ALERTS-ONE: the alerts moved to the Alerts window). An ordinary standalone window, one per program. Every call runs on a
// background thread; the logic is in OpenPmsDentalBusiness.Api.Workflow, and this window shows what it gives.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Task=System.Threading.Tasks.Task;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>UI-ORG-1 (docs/specs/ui-organization.md, U9; owner, 2026-12-02, answer 1): one window class for both parts of workflow. The daily window
	///(the Manage module's Workflow, the Family module's Workflow history, a workflow alert's Open) shows Runs and History; the setup window (Setup >
	///Manage > Workflow) Jobs, Templates and Settings (WorkflowEntry.GetTabs). The part comes with the window's context. ALERTS-ONE
	///(consistency-fixes.md, section 4; owner, 2026-12-11): the Alerts tab went to the Alerts window; an alert's Open selects its run (or its job's
	///newest run) on Runs, or edits its job here (SelectRun, EditJobOnOpen).</summary>
	public partial class FrmWorkflow:FrmODBase {
		private WorkflowWindowContext _workflowWindowContext;
		private WorkflowLoader? _workflowLoader;
		private WorkflowJobsData _workflowJobsData=new WorkflowJobsData();
		private WorkflowSettingsData? _workflowSettingsData;
		private WorkflowFormPanel? _workflowFormPanelSettings;
		///<summary>API-SET-1: the Alert task section drawn from the settings catalog, while it is shown.</summary>
		private WorkflowSettingsCatalog? _workflowSettingsCatalog;
		private string _sectionShown="";
		private long _patNumHistory;
		private int _offsetHistory;
		///<summary>NAMES: the names of the records the history's rows are about; null when the window reads none.</summary>
		private RecordNameBook? _recordNameBookHistory;
		private HashSet<string> _hashSetKeysHistory=new HashSet<string>(StringComparer.Ordinal);
		private bool _isHistoryMore;
		private bool _isBusy;
		///<summary>How many reads and changes RunAsync has begun.</summary>
		private long _countReads;
		///<summary>A tab was shown, or Refresh clicked, while something else was being read: it is read next.</summary>
		private bool _isRefreshWaiting;
		///<summary>The tabs that the user has no permission for (WorkflowEntry.GetTabsMissingText), in the status line whenever it has nothing else to say.</summary>
		private string _textTabsMissing="";
		private bool _isStatusDefault;
		private bool _isStatusDanger;
		///<summary>The status line holds the word of the last save in Settings, which goes with the next change (ClearStatusOfSave).</summary>
		private bool _isStatusOfSave;
		private readonly CancellationTokenSource _cancellationTokenSourceRuns=new CancellationTokenSource();
		private DispatcherTimer? _dispatcherTimer;
		private const string SectionSettings="Alert task";
		private const string SectionCalendar="Quiet hours";
		private const string SectionSending="Sending";

		///<summary>The tab shown when the window opens (the patient's menu opens History, an alert's Open Runs); the part's first tab when it is not
		///one of the part's.</summary>
		public WorkflowTab TabInitial { get; set; }=WorkflowTab.Runs;
		///<summary>ALERTS-ONE: the run to select once Runs is shown (an alert's Open), 0 for none.</summary>
		private long _runNumToSelect;
		///<summary>ALERTS-ONE: the job whose newest run is selected once Runs is shown when no run is named (an alert's Open), 0 for none.</summary>
		private long _jobNumRunsToSelect;
		///<summary>ALERTS-ONE: the job to edit once the Jobs tab is shown (an alert that names only its job; the Alerts tab's Open job), 0 for none.
		///</summary>
		private long _jobNumToEdit;

		///<summary>The part this window shows (its context's).</summary>
		public WorkflowPart Part {
			get {
				return _workflowWindowContext.Part;
			}
		}

		public FrmWorkflow(WorkflowWindowContext workflowWindowContext) {
			_workflowWindowContext=workflowWindowContext;
			_patNumHistory=workflowWindowContext.PatNumCurrent;
			InitializeComponent();
			Load+=FrmWorkflow_Load;
			FormClosed+=FrmWorkflow_FormClosed;
			PreviewKeyDown+=FrmWorkflow_PreviewKeyDown;
			tabControl.SelectionChanged+=tabControl_SelectionChanged;
		}

		#region Load and show
		///<summary>Why the window shows no workflow (the API cannot serve it), or "".</summary>
		public string UnavailableText {
			get {
				return _workflowWindowContext.UnavailableText;
			}
		}

		private void FrmWorkflow_Load(object? sender,EventArgs e) {
			Text=WorkflowEntry.GetTitle(_workflowWindowContext.Part);
			Lang.F(this);
			//API-2b (3.7.1; owner, 2026-12-02): opened from Setup > Manage > Workflow while the API cannot serve workflow, the window shows an empty state
			//in its body (a heading, why, what to do), and Refresh looks again.
			if(_workflowWindowContext.UnavailableText!="") {
				ShowUnavailable();
				return;
			}
			ShowWorkflow();
		}

		///<summary>The empty state: the heading and the reason with what to do, in the middle of the body, in the theme's text; the tabs hidden.</summary>
		private void ShowUnavailable() {
			tabControl.Visibility=Visibility.Collapsed;
			gridUnavailable.Visibility=Visibility.Visible;
			labelUnavailableTitle.Text=WorkflowUnavailable.Title;
			labelUnavailableTitle.IsBold=true;
			labelUnavailable.Text=_workflowWindowContext.UnavailableText;
			labelUnavailable.IsWrap=true;
		}

		///<summary>Looks again (Refresh on the empty state, or the menu item while this window is open): the tabs once the API serves workflow, else the
		///empty state with the reason now.</summary>
		public async void Recheck() {
			Func<System.Threading.Tasks.Task<WorkflowWindowContext>>? funcRecheck=_workflowWindowContext.FuncRecheck;
			if(funcRecheck==null || _isRechecking) {
				return;
			}
			_isRechecking=true;
			butRefresh.IsEnabled=false;
			ShowStatus("Looking again...",isDanger:false);
			try {
				WorkflowWindowContext workflowWindowContext=await funcRecheck();
				ShowStatus("",isDanger:false);
				if(workflowWindowContext.UnavailableText!="") {
					_workflowWindowContext=workflowWindowContext;
					ShowUnavailable();
					return;
				}
				_workflowWindowContext=workflowWindowContext;
				_patNumHistory=workflowWindowContext.PatNumCurrent;
				gridUnavailable.Visibility=Visibility.Collapsed;
				tabControl.Visibility=Visibility.Visible;
				ShowWorkflow();
			}
			catch(Exception ex) when(ex is ApiException || ex is InvalidOperationException) {
				ApiLog.Write("Workflow: looking again failed: "+ex.GetType().Name);
				ShowStatus(ex.Message,isDanger:true);
			}
			finally {
				_isRechecking=false;
				butRefresh.IsEnabled=true;
			}
		}

		private bool _isRechecking;

		///<summary>The tabs and buttons the user gets for what the server serves, then the first tab's read (once per window).</summary>
		private void ShowWorkflow() {
			WorkflowAccess workflowAccess=_workflowWindowContext.Access;
			//UI-ORG-1: only this part's tabs, each as the server and the user's permissions allow.
			foreach(WorkflowTab workflowTab in Enum.GetValues(typeof(WorkflowTab))) {
				GetTabItem(workflowTab).Visibility=ToVisibility(WorkflowEntry.GetPart(workflowTab)==_workflowWindowContext.Part
					&& WorkflowEntry.IsTabShown(workflowAccess,workflowTab));
			}
			butJobAdd.IsEnabled=workflowAccess.CanEditJobs;
			butJobOn.IsEnabled=workflowAccess.CanEditJobs;
			butJobOff.IsEnabled=workflowAccess.CanEditJobs;
			butJobDelete.IsEnabled=workflowAccess.CanEditJobs;
			butJobPreview.IsEnabled=workflowAccess.CanPreviewJobs;
			butJobRun.IsEnabled=workflowAccess.CanRunJobs;
			butTemplateAdd.IsEnabled=workflowAccess.CanEditTemplates;
			butTemplateDelete.IsEnabled=workflowAccess.CanEditTemplates;
			butTemplatePreview.IsEnabled=workflowAccess.CanPreviewTemplates;
			butRunCancel.IsEnabled=workflowAccess.CanCancelRuns;
			listSections.Items.Add(SectionSettings,SectionSettings);
			listSections.Items.Add(SectionCalendar,SectionCalendar);
			listSections.Items.Add(SectionSending,SectionSending);
			labelSettingsHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelSettingsHint.IsWrap=true;
			labelSettingsNote.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelClinic.Visible=_workflowWindowContext.HasClinics;
			comboCalendarClinic.Visible=_workflowWindowContext.HasClinics;
			comboCalendarClinic.Items.Add("The practice",null);
			foreach(KeyValuePair<long,string> keyValuePair in _workflowWindowContext.GetChoices(WorkflowReferenceKind.Clinic)) {
				comboCalendarClinic.Items.Add(keyValuePair.Value,keyValuePair.Key);
			}
			comboCalendarClinic.SelectedIndex=0;
			ShowPatient();
			_textTabsMissing=WorkflowEntry.GetTabsMissingText(workflowAccess,_workflowWindowContext.Part);
			ShowStatus("",isDanger:false);
			_isWorkflowShown=true;
			SelectTab(TabInitial);
			if(_workflowWindowContext.RefreshInterval>TimeSpan.Zero) {
				_dispatcherTimer=new DispatcherTimer { Interval=_workflowWindowContext.RefreshInterval };
				_dispatcherTimer.Tick+=DispatcherTimer_Tick;
				_dispatcherTimer.Start();
			}
		}

		private static Visibility ToVisibility(bool isVisible) {
			return isVisible ? Visibility.Visible : Visibility.Collapsed;
		}

		///<summary>Shows a tab (the first shown one when that one is hidden) and loads it.</summary>
		public void SelectTab(WorkflowTab enumWorkflowTab) {
			System.Windows.Controls.TabItem tabItem=GetTabItem(enumWorkflowTab);
			if(tabItem.Visibility!=Visibility.Visible) {
				tabItem=tabControl.Items.OfType<System.Windows.Controls.TabItem>().FirstOrDefault(x => x.Visibility==Visibility.Visible)??tabItem;
			}
			if(tabControl.SelectedItem==tabItem) {
				if(_workflowWindowContext.IsLoadAutomatic) {
					RefreshSelected();
				}
				return;
			}
			tabControl.SelectedItem=tabItem;//loads it (SelectionChanged)
		}

		private System.Windows.Controls.TabItem GetTabItem(WorkflowTab enumWorkflowTab) {
			switch(enumWorkflowTab) {
				case WorkflowTab.Templates:
					return tabTemplates;
				case WorkflowTab.Settings:
					return tabSettings;
				case WorkflowTab.Runs:
					return tabRuns;
				case WorkflowTab.History:
					return tabHistory;
			}
			return tabJobs;
		}

		private WorkflowTab GetSelectedTab() {
			object selected=tabControl.SelectedItem;
			if(selected==tabTemplates) return WorkflowTab.Templates;
			if(selected==tabSettings) return WorkflowTab.Settings;
			if(selected==tabRuns) return WorkflowTab.Runs;
			if(selected==tabHistory) return WorkflowTab.History;
			return WorkflowTab.Jobs;
		}

		private void tabControl_SelectionChanged(object sender,System.Windows.Controls.SelectionChangedEventArgs e) {
			if(e.Source!=tabControl || !_workflowWindowContext.IsLoadAutomatic || !_isWorkflowShown) {//the first tab is selected by itself before the window's own is
				return;
			}
			RefreshSelected();
		}

		///<summary>What stands in the status line while there is nothing else to say: why Preview is grey for the job that is selected, else that there are more jobs, else the tabs that the user has no
		///permission for.</summary>
		private string GetStatusDefault() {
			if(GetSelectedTab()==WorkflowTab.Jobs) {
				if(!IsPreviewOffered() && _workflowWindowContext.Access.CanPreviewJobs) {
					return JobPreviews.TextNotOffered;
				}
				if(_workflowJobsData.IsMore) {
					return "More jobs than shown.";
				}
			}
			return _textTabsMissing;
		}

		///<summary>True also while no job is selected: the click then says to select one.</summary>
		private bool IsPreviewOffered() {
			WorkflowJob? workflowJob=gridJobs.SelectedTag<WorkflowJob>();
			return workflowJob==null || JobPreviews.IsOffered(workflowJob.JobType);
		}

		private void SetPreviewEnabled() {
			butJobPreview.IsEnabled=_workflowWindowContext.Access.CanPreviewJobs && IsPreviewOffered();
		}

		///<summary>Shows a line in the status bar: grey, or in the danger colour for a failure.</summary>
		public void ShowStatus(string text,bool isDanger) {
			_isStatusDefault=text=="";
			_isStatusDanger=isDanger;
			_isStatusOfSave=false;
			labelStatus.Text=_isStatusDefault ? GetStatusDefault() : text;
			labelStatus.ColorText=UiTheme.GetColorWpf(isDanger ? EnumUiColor.Danger : EnumUiColor.TextSecondary);
		}

		///<summary>What a save in Settings came to, until something is changed, refused or saved after it.</summary>
		private void ShowStatusOfSave(string text) {
			ShowStatus(text,isDanger:false);
			_isStatusOfSave=true;
		}

		private void ClearStatusOfSave() {
			if(_isStatusOfSave) {//a read that goes on and a failure stay in the line
				ShowStatus("",isDanger:false);
			}
		}

		///<summary>Runs a call on a background thread (the loader made there on first use) and shows its result here. A failure goes to the status line.
		///</summary>
		private async System.Threading.Tasks.Task<bool> RunAsync<T>(Func<WorkflowLoader,T> funcLoad,Action<T> actionShow,string textBusy="Loading...") {
			if(_isBusy) {
				return false;
			}
			_isBusy=true;
			_countReads++;
			ShowStatus(textBusy,isDanger:false);
			try {
				WorkflowLoader? workflowLoader=_workflowLoader;
				Func<WorkflowLoader> funcCreateLoader=_workflowWindowContext.FuncCreateLoader;
				Tuple<WorkflowLoader,T> tuple=await Task.Run(() => {
					WorkflowLoader workflowLoaderUsed=workflowLoader??funcCreateLoader();
					return Tuple.Create(workflowLoaderUsed,funcLoad(workflowLoaderUsed));
				});
				_workflowLoader=tuple.Item1;
				ShowStatus("",isDanger:false);
				actionShow(tuple.Item2);
				if(_isStatusDefault) {//else it has said something about what it shows, which stays
					ShowStatus("",isDanger:false);//by what is shown and selected now
				}
				return true;
			}
			catch(ApiException ex) {
				ShowStatus(ex.Message,isDanger:true);
				return false;
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is System.Text.Json.JsonException) {
				ApiLog.Write("Workflow: "+ex.GetType().Name);
				ShowStatus("The OpenPMS API's answer could not be used: "+ex.Message,isDanger:true);
				return false;
			}
			finally {
				_isBusy=false;
				if(_isRefreshWaiting && !_cancellationTokenSourceRuns.IsCancellationRequested) {
					_isRefreshWaiting=false;
					_=Dispatcher.InvokeAsync(RefreshSelected,DispatcherPriority.Background);//after what the caller does next
				}
			}
		}

		///<summary>For a click that changes something: RunAsync would drop it while something is being read. True: staff were told, and nothing is done.</summary>
		private bool IsStillReading() {
			if(!_isBusy) {
				return false;
			}
			MsgBox.Show(this,"The window is still reading, so nothing was done. Please try again in a moment.");
			return true;
		}

		private async void RefreshSelected() {
			if(_isBusy) {
				_isRefreshWaiting=true;
				return;
			}
			try {
				switch(GetSelectedTab()) {
					case WorkflowTab.Jobs:
						await RunAsync(x => x.LoadJobs(),ShowJobs);
						break;
					case WorkflowTab.Templates:
						await RunAsync(x => Tuple.Create(x.LoadTemplates(),x.LoadJobsIfAllowed()),x => ShowTemplates(x.Item1,x.Item2));
						break;
					case WorkflowTab.Settings:
						long? clinicNum=comboCalendarClinic.SelectedIndex>0 ? comboCalendarClinic.GetSelected<long>() : (long?)null;
						await RunAsync(x => x.LoadSettings(clinicNum),ShowSettings);
						break;
					case WorkflowTab.Runs:
						await RunAsync(x => Tuple.Create(x.LoadRuns(),x.LoadJobsIfAllowed()),x => ShowRuns(x.Item1,x.Item2));
						break;
					case WorkflowTab.History:
						if(_patNumHistory==0) {
							ShowHistory(new WorkflowListData<WorkflowRunItem>(),isAppend:false);
							ShowStatus("Select a patient to see what workflow did for them.",isDanger:false);
							break;
						}
						long patNum=_patNumHistory;
						Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook>? funcReadNames=_workflowWindowContext.FuncReadNames;
						await RunAsync(x => {
							WorkflowListData<WorkflowRunItem> workflowListData=x.LoadHistory(patNum,0);
							return Tuple.Create(workflowListData,funcReadNames==null ? null : WorkflowView.ReadItemNames(workflowListData.ListItems,funcReadNames));
						},x => ShowHistory(x.Item1,isAppend:false,x.Item2));
						break;
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Workflow: a refresh failed: "+ex.GetType().Name);
				ShowStatus("The refresh failed: "+ex.Message,isDanger:true);
			}
		}

		public void ShowJobs(WorkflowJobsData workflowJobsData) {
			_workflowJobsData=workflowJobsData;
			SetJobChoices(workflowJobsData);
			long jobNumSelected=gridJobs.SelectedTag<WorkflowJob>()?.JobNum??0;
			WorkflowGridFill.Fill(gridJobs,WorkflowView.GetJobs(workflowJobsData.ListJobs,workflowJobsData.GetJobTypes(),_workflowWindowContext.Time,
				_workflowWindowContext.FuncClinicName),isAppend:false);
			int indexSelected=workflowJobsData.ListJobs.FindIndex(x => x.JobNum==jobNumSelected);
			if(indexSelected>=0) {
				gridJobs.SetSelected(indexSelected,true);//it fills by itself while a run goes on
			}
			SetPreviewEnabled();
			if(_jobNumToEdit>0 && _workflowWindowContext.IsLoadAutomatic) {
				//ALERTS-ONE: an alert's Open for its job; after this read has ended (RunAsync is still busy here).
				long jobNum=_jobNumToEdit;
				_jobNumToEdit=0;
				Dispatcher.InvokeAsync(async () => {
					if(_isBusy) {//with a click that came before: after the next read
						_jobNumToEdit=jobNum;
						_isRefreshWaiting=true;
						return;
					}
					try {
						await EditJobAsync(jobNum);
					}
					catch(Exception ex) when(!(ex is OutOfMemoryException)) {
						ApiLog.Write("Workflow: opening an alert's job failed: "+ex.GetType().Name);
						ShowStatus("The job could not be opened: "+ex.Message,isDanger:true);
					}
				},DispatcherPriority.Background);
			}
		}

		///<summary>ALERTS-ONE: an alert's Open for a job that names only its job: the job's form once the Jobs tab has read the jobs (as the Alerts tab's
		///Open job did). Shows the Jobs tab.</summary>
		public void EditJobOnOpen(long jobNum) {
			_jobNumToEdit=jobNum;
			ShowTabOnOpen(WorkflowTab.Jobs);
		}

		///<summary>ALERTS-ONE: an alert's Open for a run or a job: Runs, read again, with the run selected (or, runNum 0, the job's newest run).</summary>
		public void SelectRun(long runNum,long jobNum) {
			_runNumToSelect=runNum;
			_jobNumRunsToSelect=jobNum;
			ShowTabOnOpen(WorkflowTab.Runs);
		}

		///<summary>Before the window has loaded, the tab it opens on; after, the tab now.</summary>
		private void ShowTabOnOpen(WorkflowTab workflowTab) {
			if(!_isWorkflowShown) {
				TabInitial=workflowTab;
				return;
			}
			SelectTab(workflowTab);
		}

		private bool _isWorkflowShown;

		private void SetJobChoices(WorkflowJobsData workflowJobsData) {
			if(workflowJobsData.ListJobs.Count==0 && workflowJobsData.ListJobTypes.Count==0) {
				return;//not loaded (the user may not see jobs)
			}
			_workflowWindowContext.ListJobs.Clear();
			_workflowWindowContext.ListJobs.AddRange(workflowJobsData.GetJobNames().ToList());
		}

		public void ShowTemplates(WorkflowListData<WorkflowTemplate> workflowListData,WorkflowJobsData workflowJobsData) {
			SetJobChoices(workflowJobsData);
			_workflowWindowContext.ListTemplates.Clear();
			foreach(WorkflowTemplate workflowTemplate in workflowListData.ListItems) {
				_workflowWindowContext.ListTemplates.Add(new KeyValuePair<long,string>(workflowTemplate.TemplateNum,GetTemplateName(workflowTemplate)));
			}
			WorkflowGridFill.Fill(gridTemplates,WorkflowView.GetTemplates(workflowListData.ListItems,workflowJobsData.GetJobNames(),_workflowWindowContext.Time),
				isAppend:false);
		}

		private static string GetTemplateName(WorkflowTemplate workflowTemplate) {
			string name=WorkflowView.Clean(workflowTemplate.Name,100);
			if(name=="") {
				name=WorkflowView.Clean(workflowTemplate.Step,40)+" "+WorkflowView.Words(workflowTemplate.Channel);
			}
			return name.Trim()+" ("+WorkflowView.Clean(workflowTemplate.Language,20)+")";
		}

		public void ShowRuns(WorkflowListData<WorkflowRun> workflowListData,WorkflowJobsData workflowJobsData) {
			WorkflowGridFill.Fill(gridRuns,WorkflowView.GetRuns(workflowListData.ListItems,workflowJobsData.GetJobNames(),_workflowWindowContext.Time),isAppend:false);
			if(_runNumToSelect==0 && _jobNumRunsToSelect==0) {
				return;
			}
			//ALERTS-ONE: an alert's Open: its run, else its job's newest run (the API lists the newest first).
			int index=_runNumToSelect>0 ? workflowListData.ListItems.FindIndex(x => x.RunNum==_runNumToSelect) : -1;
			if(index<0 && _jobNumRunsToSelect>0) {
				index=workflowListData.ListItems.FindIndex(x => x.JobNum==_jobNumRunsToSelect);
			}
			_runNumToSelect=0;
			_jobNumRunsToSelect=0;
			if(index>=0) {
				gridRuns.SetSelected(index,true);
			}
			else {
				ShowStatus("The alert's run is not among the recent runs.",isDanger:false);
			}
		}

		private void ShowPatient() {
			textPatient.Text=_patNumHistory==0 ? "" : _workflowWindowContext.FuncPatientName(_patNumHistory);
			butCurrentPatient.IsEnabled=_workflowWindowContext.PatNumCurrent!=0;
		}

		public void ShowHistory(WorkflowListData<WorkflowRunItem> workflowListData,bool isAppend,RecordNameBook? recordNameBook=null) {
			//NAMES: the names read for every page shown, so a double-click on any row opens its record
			_recordNameBookHistory=isAppend && _recordNameBookHistory!=null && recordNameBook!=null
				? RecordNameBook.Merge(_recordNameBookHistory,recordNameBook) : recordNameBook;
			WorkflowGridFill.Fill(gridHistory,WorkflowView.GetItems(workflowListData.ListItems,_workflowWindowContext.Time,_workflowWindowContext.FuncPatientName,
				withJob:true,recordNameBook),isAppend);
			_offsetHistory=workflowListData.OffsetNext;
			_hashSetKeysHistory=workflowListData.HashSetKeys;
			_isHistoryMore=workflowListData.IsMore;
			butHistoryMore.IsEnabled=_isHistoryMore;
		}

		public void ShowSettings(WorkflowSettingsData workflowSettingsData) {
			_workflowSettingsData=workflowSettingsData;
			if(listSections.SelectedIndex<0) {
				listSections.SelectedIndex=0;
			}
			ShowSection(listSections.SelectedItem as string??SectionSettings);
		}

		///<summary>Draws one part of the Settings tab, or the line that says why it is not there.</summary>
		public void ShowSection(string section) {
			_sectionShown=section;
			labelSection.Text=section;
			for(int i=0;i<listSections.Items.Count;i++) {
				if(listSections.Items.GetTextShowingAt(i)==section && listSections.SelectedIndex!=i) {
					listSections.SelectedIndex=i;
				}
			}
			bool isCalendar=section==SectionCalendar;
			labelClinic.Visible=_workflowWindowContext.HasClinics && isCalendar;
			comboCalendarClinic.Visible=_workflowWindowContext.HasClinics && isCalendar;
			panelSettings.Items.Clear();
			_workflowFormPanelSettings=null;
			labelSettingsHint.Text="";
			butSettingsSave.IsEnabled=false;
			if(_workflowSettingsData==null) {
				return;
			}
			JsonObject? jsonObjectValue;
			string problem;
			JsonObject? jsonObjectSchema=null;
			bool canEdit;
			WorkflowAccess workflowAccess=_workflowWindowContext.Access;
			_workflowSettingsCatalog=null;
			switch(section) {
				case SectionCalendar:
					jsonObjectValue=_workflowSettingsData.Calendar;
					problem=_workflowSettingsData.ProblemCalendar;
					jsonObjectSchema=WorkflowForm.ParseSchema(WorkflowSchemas.Calendar);
					canEdit=workflowAccess.CanEditCalendar;
					break;
				case SectionSending:
					jsonObjectValue=_workflowSettingsData.Sending;
					problem=_workflowSettingsData.ProblemSending;
					jsonObjectSchema=WorkflowForm.ParseSchema(WorkflowSchemas.Sending);
					canEdit=workflowAccess.CanEditSending;
					break;
				default:
					//API-SET-1: drawn from the settings catalog (part Workflow); each entry's permission decides whether it can be changed.
					jsonObjectValue=null;
					problem=_workflowSettingsData.ProblemSettings;
					canEdit=false;
					if(_workflowSettingsData.Settings!=null) {
						ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(_workflowSettingsData.Settings,_workflowWindowContext.References);
						_workflowSettingsCatalog=new WorkflowSettingsCatalog(apiSettingsEditor,_workflowSettingsData.Settings.DateTimeModified,
							workflowAccess.IsAllowedByName);
						jsonObjectValue=_workflowSettingsCatalog.Value;
						jsonObjectSchema=_workflowSettingsCatalog.Schema;
						canEdit=workflowAccess.IsSettingsServed && _workflowSettingsCatalog.CanEdit;
					}
					break;
			}
			if(jsonObjectValue==null || jsonObjectSchema==null) {
				//Where the form would be: not offered by this server yet, or why it could not be read.
				WpfControls.UI.Label labelProblem=new WpfControls.UI.Label { Text=problem,Width=Math.Max(400,panelSettings.ActualWidth>0 ? panelSettings.ActualWidth-UiGrid.PAD*2-UiGrid.SCROLL_BAR : 820),
					Height=UiGrid.FIELD_HEIGHT*2,Margin=new Thickness(UiGrid.PAD,UiGrid.PAD,0,0),HorizontalAlignment=HorizontalAlignment.Left,
					VerticalAlignment=VerticalAlignment.Top,IsWrap=true };
				labelProblem.ColorText=UiTheme.GetColorWpf(problem==WorkflowSettingsData.LineNotOffered ? EnumUiColor.TextSecondary : EnumUiColor.Danger);
				panelSettings.Items.Add(labelProblem);
				labelSettingsNote.Text="";
				return;
			}
			WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,jsonObjectValue,_workflowWindowContext.Time);
			double width=Math.Max(400,(panelSettings.ActualWidth>0 ? panelSettings.ActualWidth : 852));
			_workflowFormPanelSettings=new WorkflowFormPanel(workflowForm,_workflowWindowContext,panelSettings,width,labelSettingsHint,!canEdit,
				_workflowSettingsCatalog);
			_workflowFormPanelSettings.Changed+=(sender,e) => ClearStatusOfSave();
			butSettingsSave.IsEnabled=canEdit;
			labelSettingsNote.Text=canEdit ? "" : _workflowSettingsCatalog!=null ? "Changing these needs the permission each one names." : "Changing these needs Workflow Setup.";
		}
		#endregion Load and show

		#region Timer and keys
		private void DispatcherTimer_Tick(object? sender,EventArgs e) {
			if(_isBusy || _workflowWindowContext.FuncIsInactive()) {
				return;
			}
			WorkflowTab enumWorkflowTab=GetSelectedTab();
			if(enumWorkflowTab==WorkflowTab.Runs) {
				RefreshSelected();
			}
		}

		private void FrmWorkflow_FormClosed(object? sender,EventArgs e) {
			_dispatcherTimer?.Stop();
			_cancellationTokenSourceRuns.Cancel();
		}

		private void FrmWorkflow_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,new EventArgs());
			}
			if(butRefresh.IsAltKey(Key.R,e)) {
				butRefresh_Click(this,new EventArgs());
			}
		}

		private void butRefresh_Click(object? sender,EventArgs e) {
			if(_workflowWindowContext.UnavailableText!="") {
				Recheck();//the empty state: look again, and show the tabs once the API serves workflow
				return;
			}
			RefreshSelected();
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
		#endregion Timer and keys

		#region Jobs
		private WorkflowJob? GetSelectedJob() {
			WorkflowJob? workflowJob=gridJobs.SelectedTag<WorkflowJob>();
			if(workflowJob==null) {
				MsgBox.Show(this,"Select a job first.");
			}
			return workflowJob;
		}

		private WorkflowJobType GetJobType(string jobType) {
			Dictionary<string,WorkflowJobType> dictJobTypes=_workflowJobsData.GetJobTypes();
			if(dictJobTypes.TryGetValue(jobType,out WorkflowJobType? workflowJobType)) {
				return workflowJobType;
			}
			//A type the server no longer lists: no settings form; its settings are kept as they are.
			return new WorkflowJobType { JobType=jobType,Title=jobType,Availability="",Triggers=new List<string> { "Schedule","Event","Manual" } };
		}

		private void gridJobs_SelectionCommitted(object? sender,EventArgs e) {
			SetPreviewEnabled();
			if(_isStatusDefault || (!IsPreviewOffered() && !_isBusy && !_isStatusDanger)) {//a read that goes on and a failure stay in the line
				ShowStatus("",isDanger:false);
			}
		}

		private void gridJobs_CellDoubleClick(object sender,GridClickEventArgs e) {
			butJobEdit_Click(sender,EventArgs.Empty);
		}

		private async void butJobAdd_Click(object? sender,EventArgs e) {
			try {
				//OS-DATA (od-service-jobs-api.md, section 4): the API makes the HIE export's jobs, one per HIE setting; New does not offer them.
				WorkflowGrid workflowGrid=WorkflowView.GetJobTypes(_workflowJobsData.ListJobTypes.Where(x => !PracticeJobs.IsAddHidden(x.JobType)),
					_workflowJobsData.ListJobs);
				FrmWorkflowGrid frmWorkflowGrid=new FrmWorkflowGrid("Add a job: pick its kind",workflowGrid);
				frmWorkflowGrid.IsPick=true;
				frmWorkflowGrid.TextTop="A new job is saved off. Look at it once more, then turn it on.";
				frmWorkflowGrid.FuncWhyNotPick=x => WorkflowView.CanAdd((WorkflowJobType)x!,_workflowJobsData.ListJobs) ? ""
					: "This kind of job allows one job, and there is one already.";
				if(!frmWorkflowGrid.ShowDialog()) {
					return;
				}
				WorkflowJobType workflowJobType=(WorkflowJobType)frmWorkflowGrid.TagPicked!;
				JsonObject jsonObjectSchema=WorkflowSchemas.GetJob(workflowJobType,_workflowWindowContext.HasClinics,_workflowWindowContext.Access.IsSecurityAdmin,false);
				JsonObject jsonObjectValue=new JsonObject {
					["Name"]=WorkflowView.Clean(workflowJobType.Title,100),
					["Trigger"]=new JsonObject { ["Kind"]=(workflowJobType.Triggers??new List<string>()).FirstOrDefault()??"Manual" },
				};
				JsonObject? jsonObjectDefaults=WorkflowForm.ToJsonObject(workflowJobType.DefaultSettings);
				if(jsonObjectDefaults!=null) {
					jsonObjectValue["Settings"]=jsonObjectDefaults;
				}
				//INSCHECK-TIME (consistency-fixes.md, section 3) and OS-DATA: a job whose schedule is the practice's gets no schedule of its own; it is
				//created with the only Trigger the API takes for it.
				bool isTriggerFromPractice=PracticeJobs.IsTypeFromPractice(workflowJobType.JobType,_workflowJobsData.ListJobs,
					_workflowWindowContext.IsPracticeScheduleServed,_workflowWindowContext.IsRecallSyncServed,_workflowWindowContext.IsClaimSnapshotServed);
				if(isTriggerFromPractice) {
					InsuranceCheckSchedule.RemoveTrigger(jsonObjectSchema,jsonObjectValue);
				}
				WorkflowSchemas.RemoveEmptySettings(jsonObjectSchema,jsonObjectValue);
				WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,jsonObjectValue,_workflowWindowContext.Time);
				FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("New job: "+WorkflowView.Clean(workflowJobType.Title,100),workflowForm,_workflowWindowContext,false);
				if(isTriggerFromPractice) {
					frmWorkflowForm.TextSchedule=PracticeJobs.GetNewJobScheduleText(workflowJobType.JobType);
					frmWorkflowForm.ActionSchedule=_workflowWindowContext.GetActionOpenSetup(workflowJobType.JobType);
					frmWorkflowForm.TextScheduleButton=PracticeJobs.GetSetupButtonText(workflowJobType.JobType);
				}
				WorkflowLoader? workflowLoader=_workflowLoader;
				frmWorkflowForm.FuncSave=(jsonObjectResult,jsonObjectChanges) => {
					try {
						jsonObjectResult["JobType"]=workflowJobType.JobType;
						jsonObjectResult["Enabled"]=false;
						if(isTriggerFromPractice) {
							jsonObjectResult["Trigger"]=InsuranceCheckSchedule.GetTriggerForPractice();
						}
						(workflowLoader??_workflowWindowContext.FuncCreateLoader()).Api.CreateJob(jsonObjectResult);
						return "";
					}
					catch(ApiException ex) {
						return WorkflowView.GetMessage(ex,"job",workflowForm);
					}
				};
				if(frmWorkflowForm.ShowDialog()) {
					await RunAsync(x => x.LoadJobs(),ShowJobs);
					ShowStatus(JobPreviews.IsOffered(workflowJobType.JobType) ? "The job was saved off. Preview it, then turn it on." : "The job was saved off. Turn it on when it is right.",isDanger:false);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Workflow: adding a job failed: "+ex.GetType().Name);
				MsgBox.Show(this,"The job could not be added: "+ex.Message);
			}
		}

		private async void butJobEdit_Click(object? sender,EventArgs e) {
			WorkflowJob? workflowJobSelected=GetSelectedJob();
			if(workflowJobSelected==null) {
				return;
			}
			await EditJobAsync(workflowJobSelected.JobNum);
		}

		///<summary>Reads the job alone (its ETag), shows its form, saves the changed fields.</summary>
		private async Task EditJobAsync(long jobNum) {
			WorkflowJob? workflowJob=null;
			if(!await RunAsync(x => x.Api.GetJob(jobNum),x => workflowJob=x) || workflowJob==null) {
				return;
			}
			try {
				WorkflowAccess workflowAccess=_workflowWindowContext.Access;
				WorkflowJobType workflowJobType=GetJobType(workflowJob.JobType);
				bool isSettingsReadOnly=workflowJob.ActsAsUserNum!=null && !workflowAccess.IsSecurityAdmin;
				JsonObject jsonObjectSchema=WorkflowSchemas.GetJob(workflowJobType,_workflowWindowContext.HasClinics,workflowAccess.IsSecurityAdmin,isSettingsReadOnly);
				JsonObject jsonObjectJob=ApiWorkflow.ToJsonObject(workflowJob);
				JsonObject jsonObjectValue=new JsonObject();
				foreach(string name in new[] { "Name","Description","ClinicNum","StartAt","ActsAsUserNum","Trigger","Settings" }) {
					if(jsonObjectJob.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
						jsonObjectValue[name]=jsonNode?.DeepClone();
					}
				}
				//INSCHECK-TIME (consistency-fixes.md, section 3) and OS-DATA: a job whose schedule is the practice's shows it read only, with a way to
				//the window that sets it (Scheduled Processes, Preferences, HIE Setup), and never sends a Trigger (an older service sends no TriggerFrom:
				//its schedule is edited as before).
				bool isTriggerFromPractice=InsuranceCheckSchedule.IsTriggerFromPractice(workflowJob);
				if(isTriggerFromPractice) {
					InsuranceCheckSchedule.RemoveTrigger(jsonObjectSchema,jsonObjectValue);
				}
				WorkflowSchemas.RemoveEmptySettings(jsonObjectSchema,jsonObjectValue);
				WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,jsonObjectValue,_workflowWindowContext.Time);
				bool isReadOnly=!workflowAccess.CanEditJobs;
				FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("Job: "+WorkflowView.Clean(workflowJob.Name,100),workflowForm,_workflowWindowContext,isReadOnly);
				if(isTriggerFromPractice) {
					frmWorkflowForm.TextSchedule=PracticeJobs.GetJobScheduleText(workflowJob);
					frmWorkflowForm.ActionSchedule=_workflowWindowContext.GetActionOpenSetup(workflowJob.JobType);
					frmWorkflowForm.TextScheduleButton=PracticeJobs.GetSetupButtonText(workflowJob.JobType);
				}
				WorkflowLoader workflowLoader=_workflowLoader!;
				DateTimeOffset dateTimeStart=workflowJob.StartAt;
				frmWorkflowForm.FuncConfirm=(jsonObjectResult,jsonObjectChanges) => {
					string? startNew=jsonObjectChanges["StartAt"] is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text : null;
					if(WorkflowView.IsStartMovedEarlier(dateTimeStart,startNew)) {
						return MsgBox.Show(this,MsgBoxButtons.YesNo,"The job will act on everything dated since the earlier start, which can send messages for "
							+"what it skipped. Move the start earlier?");
					}
					return true;
				};
				frmWorkflowForm.FuncSave=(jsonObjectResult,jsonObjectChanges) => {
					if(jsonObjectChanges.Count==0) {
						return "";
					}
					try {
						workflowLoader.Api.UpdateJob(jobNum,jsonObjectChanges);
						return "";
					}
					catch(ApiException ex) {
						return WorkflowView.GetMessage(ex,"job",workflowForm);
					}
				};
				if(workflowAccess.CanPreviewJobs && JobPreviews.IsOffered(workflowJob.JobType)) {
					frmWorkflowForm.ActionExtra=jsonObjectResult => ShowPreview(workflowJob,jsonObjectResult["Settings"] as JsonObject);
				}
				if(frmWorkflowForm.ShowDialog()) {
					await RunAsync(x => x.LoadJobs(),ShowJobs);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Workflow: editing a job failed: "+ex.GetType().Name);
				MsgBox.Show(this,"The job could not be changed: "+ex.Message);
			}
		}

		private async void butJobOn_Click(object? sender,EventArgs e) {
			WorkflowJob? workflowJob=GetSelectedJob();
			if(workflowJob==null) {
				return;
			}
			string why=WorkflowView.GetWhyCannotTurnOn(workflowJob.Availability??GetJobType(workflowJob.JobType).Availability);
			if(why!="") {
				MsgBox.Show(this,why);
				return;
			}
			await SetEnabledAsync(workflowJob.JobNum,true);
		}

		private async void butJobOff_Click(object? sender,EventArgs e) {
			WorkflowJob? workflowJob=GetSelectedJob();
			if(workflowJob==null) {
				return;
			}
			await SetEnabledAsync(workflowJob.JobNum,false);
		}

		private async Task SetEnabledAsync(long jobNum,bool isEnabled) {
			string message="";
			if(IsStillReading()) {
				return;
			}
			await RunAsync(x => {
				try {
					x.Api.SetJobEnabled(jobNum,isEnabled);
				}
				catch(ApiException ex) {
					message=WorkflowView.GetMessage(ex,"job");
				}
				return x.LoadJobs();
			},ShowJobs,isEnabled ? "Turning the job on..." : "Turning the job off...");
			if(message!="") {
				MsgBox.Show(this,message);
			}
		}

		private void butJobPreview_Click(object? sender,EventArgs e) {
			WorkflowJob? workflowJob=GetSelectedJob();
			if(workflowJob==null) {
				return;
			}
			ShowPreview(workflowJob,null);
		}

		///<summary>What the job would do now (one page; Show more for the next), in a window of its own.</summary>
		private async void ShowPreview(WorkflowJob workflowJob,JsonObject? jsonObjectSettings) {
			if(!JobPreviews.IsOffered(workflowJob.JobType)) {//whoever asks: nothing is sent to the API
				MsgBox.Show(this,JobPreviews.TextNotOffered);
				return;
			}
			long jobNum=workflowJob.JobNum;
			string name=WorkflowView.Clean(workflowJob.Name,100);
			WorkflowPreview? workflowPreview=null;
			string refusal="";
			bool isRead=await RunAsync(x => {
				try {
					return x.Api.PreviewJob(jobNum,jsonObjectSettings,true,0);
				}
				catch(ApiException ex) when(ex.Status>=400 && ex.Status<500) {//the API's own words
					refusal=WorkflowView.GetMessage(ex,"job");
					return null;
				}
			},x => workflowPreview=x,"Previewing...");
			if(refusal!="") {
				MsgBox.Show(this,refusal);
			}
			if(!isRead || workflowPreview==null) {
				return;
			}
			try {
				Dictionary<long,string> dictTemplates=_workflowWindowContext.ListTemplates.ToDictionary(x => x.Key,x => x.Value);
				WorkflowTime workflowTime=_workflowWindowContext.Time;
				FrmWorkflowGrid frmWorkflowGrid=new FrmWorkflowGrid("Preview: "+name,WorkflowView.GetPreview(workflowPreview.Items,workflowTime,dictTemplates));
				frmWorkflowGrid.TextTop="As of "+workflowTime.Format(workflowPreview.AsOf)+", a run would do: "+WorkflowView.GetCounts(workflowPreview.Counts)
					+". Nothing is sent by a preview.";
				frmWorkflowGrid.FuncDetail=x => x is WorkflowPreviewItem item ? (string.IsNullOrEmpty(item.Subject) ? "" : WorkflowView.Clean(item.Subject,255)+Environment.NewLine)
					+WorkflowView.Clean(item.Text,5000) : "";
				int offset=workflowPreview.Items.Count;
				WorkflowLoader workflowLoader=_workflowLoader!;
				frmWorkflowGrid.IsMore=workflowPreview.Next!=null && workflowPreview.Items.Count>0;
				frmWorkflowGrid.FuncMore=() => {
					WorkflowPreview workflowPreviewMore=workflowLoader.Api.PreviewJob(jobNum,jsonObjectSettings,true,offset);
					offset+=workflowPreviewMore.Items.Count;
					return Tuple.Create(WorkflowView.GetPreview(workflowPreviewMore.Items,workflowTime,dictTemplates),
						workflowPreviewMore.Next!=null && workflowPreviewMore.Items.Count>0);
				};
				frmWorkflowGrid.ShowDialog();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Workflow: a preview failed: "+ex.GetType().Name);
				MsgBox.Show(this,"The preview could not be shown: "+ex.Message);
			}
		}

		private async void butJobRun_Click(object? sender,EventArgs e) {
			WorkflowJob? workflowJob=GetSelectedJob();
			if(workflowJob==null || _workflowLoader==null) {
				return;
			}
			WorkflowLoader workflowLoader=_workflowLoader;
			long jobNum=workflowJob.JobNum;
			WorkflowForm workflowForm=new WorkflowForm(WorkflowForm.ParseSchema(WorkflowSchemas.GetNote(255,"Why (shown with the run)")),null,_workflowWindowContext.Time);
			FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("Run now: "+WorkflowView.Clean(workflowJob.Name,100),workflowForm,_workflowWindowContext,false);
			frmWorkflowForm.FuncConfirm=(x,y) => MsgBox.Show(this,MsgBoxButtons.YesNo,"Run this job now? It sends and files what a scheduled run would, under "
				+"the same rules (quiet hours, consent, the send switch).");
			WorkflowRun? workflowRun=null;
			frmWorkflowForm.FuncSave=(jsonObjectResult,jsonObjectChanges) => {
				try {
					string note=jsonObjectResult["Note"] is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text??"" : "";
					workflowRun=workflowLoader.Api.RunJob(jobNum,note);
					return "";
				}
				catch(ApiException ex) {
					return WorkflowView.GetMessage(ex,"job");
				}
			};
			if(!frmWorkflowForm.ShowDialog() || workflowRun==null) {
				return;
			}
			try {
				await FollowRunAsync(workflowLoader,workflowRun,WorkflowView.Clean(workflowJob.Name,100));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Workflow: following a run failed: "+ex.GetType().Name);
				ShowStatus(TEXT_NOT_FOLLOWED,isDanger:false);
			}
		}

		private const string TEXT_NOT_FOLLOWED="The run was started, but how it goes can't be read now. Click Refresh to see the job's last run.";
		///<summary>Reads that may fail in a row, as the API is started anew or the network is away for a moment.</summary>
		private const int READ_FAILURES_ALLOWED=3;

		///<summary>After Run now: the job's row shows by itself how the run goes, until it has ended or the window is closed. nameJob: as staff read it.</summary>
		public async Task FollowRunAsync(WorkflowLoader workflowLoader,WorkflowRun workflowRun,string nameJob) {
			long runNum=workflowRun.RunNum;
			string stateShown="";
			int countFailures=0;
			ShowStatus(GetRunText(workflowRun,nameJob),isDanger:false);
			while(!_cancellationTokenSourceRuns.IsCancellationRequested) {
				if(!_workflowWindowContext.FuncIsInactive()) {//asking would keep the session alive
					long countReads=_countReads;
					try {
						//Not RunAsync: what the user clicks meanwhile must not find the window busy with this.
						(WorkflowRun workflowRunNow,WorkflowJobsData? workflowJobsData)=await Task.Run(() => {
							WorkflowRun workflowRunRead=workflowLoader.Api.GetRun(runNum);
							return (workflowRunRead,workflowRunRead.State==stateShown ? null : workflowLoader.LoadJobs());
						});
						countFailures=0;
						if(_cancellationTokenSourceRuns.IsCancellationRequested) {
							return;
						}
						if(workflowJobsData!=null && !_isBusy && countReads==_countReads) {//else what was read or done meanwhile is newer than this list: at the next look
							ShowJobs(workflowJobsData);
							stateShown=workflowRunNow.State;
							ShowStatus(GetRunText(workflowRunNow,nameJob),isDanger:stateShown=="Failed");
						}
						if(WorkflowView.IsEnded(workflowRunNow) && workflowRunNow.State==stateShown) {
							return;
						}
					}
					catch(Exception ex) when(ex is ApiException || ex is InvalidOperationException || ex is System.Text.Json.JsonException) {
						ApiLog.Write("Workflow: run "+runNum.ToString(CultureInfo.InvariantCulture)+" or its job could not be read: "+ex.GetType().Name);
						if(++countFailures>READ_FAILURES_ALLOWED) {
							ShowStatus(TEXT_NOT_FOLLOWED,isDanger:false);
							return;
						}
					}
				}
				try {
					await Task.Delay(_workflowWindowContext.RunFollowInterval,_cancellationTokenSourceRuns.Token);
				}
				catch(OperationCanceledException) {
					return;
				}
			}
		}

		private static string GetRunText(WorkflowRun workflowRun,string nameJob) {
			if(workflowRun.State=="Queued") {
				return "The run of "+nameJob+" is queued. Last run shows by itself how it goes.";
			}
			if(!WorkflowView.IsEnded(workflowRun)) {
				return nameJob+" is running.";
			}
			return "The run of "+nameJob+" has ended: "+WorkflowView.Words(workflowRun.State)+". The Manage module's Workflow shows what it did.";
		}

		private async void butJobDelete_Click(object? sender,EventArgs e) {
			WorkflowJob? workflowJob=GetSelectedJob();
			if(workflowJob==null) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Delete the job "+WorkflowView.Clean(workflowJob.Name,100)+"? What it did stays in the history.")) {
				return;
			}
			long jobNum=workflowJob.JobNum;
			string message="";
			if(IsStillReading()) {
				return;
			}
			await RunAsync(x => {
				try {
					x.Api.DeleteJob(jobNum);
				}
				catch(ApiException ex) {
					message=WorkflowView.GetMessage(ex,"job");
				}
				return x.LoadJobs();
			},ShowJobs,"Deleting...");
			if(message!="") {
				MsgBox.Show(this,message);
			}
		}
		#endregion Jobs

		#region Templates
		private void gridTemplates_CellDoubleClick(object sender,GridClickEventArgs e) {
			butTemplateEdit_Click(sender,EventArgs.Empty);
		}

		private async void butTemplateAdd_Click(object? sender,EventArgs e) {
			if(_workflowLoader==null) {
				return;
			}
			WorkflowLoader workflowLoader=_workflowLoader;
			WorkflowForm workflowForm=new WorkflowForm(WorkflowSchemas.GetTemplate(isNew:true),new JsonObject { ["Language"]="en",["Channel"]="Text" },
				_workflowWindowContext.Time);
			FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("New message template",workflowForm,_workflowWindowContext,false);
			frmWorkflowForm.FuncSave=(jsonObjectResult,jsonObjectChanges) => {
				try {
					workflowLoader.Api.CreateTemplate(jsonObjectResult);
					return "";
				}
				catch(ApiException ex) {
					return WorkflowView.GetMessage(ex,"template",workflowForm);
				}
			};
			if(frmWorkflowForm.ShowDialog()) {
				await RunAsync(x => Tuple.Create(x.LoadTemplates(),x.LoadJobsIfAllowed()),x => ShowTemplates(x.Item1,x.Item2));
			}
		}

		private async void butTemplateEdit_Click(object? sender,EventArgs e) {
			WorkflowTemplate? workflowTemplateSelected=gridTemplates.SelectedTag<WorkflowTemplate>();
			if(workflowTemplateSelected==null) {
				MsgBox.Show(this,"Select a template first.");
				return;
			}
			long templateNum=workflowTemplateSelected.TemplateNum;
			WorkflowTemplate? workflowTemplate=null;
			if(!await RunAsync(x => x.Api.GetTemplate(templateNum),x => workflowTemplate=x) || workflowTemplate==null) {
				return;
			}
			try {
				WorkflowLoader workflowLoader=_workflowLoader!;
				JsonObject jsonObjectTemplate=ApiWorkflow.ToJsonObject(workflowTemplate);
				JsonObject jsonObjectValue=new JsonObject();
				foreach(string name in new[] { "Name","Channel","Language","Subject","Body","BodyHtml" }) {
					if(jsonObjectTemplate.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
						jsonObjectValue[name]=jsonNode?.DeepClone();
					}
				}
				WorkflowForm workflowForm=new WorkflowForm(WorkflowSchemas.GetTemplate(isNew:false),jsonObjectValue,_workflowWindowContext.Time);
				bool canEdit=_workflowWindowContext.Access.CanEditTemplates;
				FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("Template: "+GetTemplateName(workflowTemplate),workflowForm,_workflowWindowContext,!canEdit);
				frmWorkflowForm.FuncSave=(jsonObjectResult,jsonObjectChanges) => {
					jsonObjectChanges.Remove("Channel");
					if(jsonObjectChanges.Count==0) {
						return "";
					}
					try {
						workflowLoader.Api.UpdateTemplate(templateNum,jsonObjectChanges);
						return "";
					}
					catch(ApiException ex) {
						return WorkflowView.GetMessage(ex,"template",workflowForm);
					}
				};
				if(_workflowWindowContext.Access.CanPreviewTemplates) {
					frmWorkflowForm.ActionExtra=jsonObjectResult => PreviewTemplate(templateNum,GetText(jsonObjectResult,"Subject"),GetText(jsonObjectResult,"Body"),
						GetText(jsonObjectResult,"BodyHtml"));
				}
				if(frmWorkflowForm.ShowDialog()) {
					await RunAsync(x => Tuple.Create(x.LoadTemplates(),x.LoadJobsIfAllowed()),x => ShowTemplates(x.Item1,x.Item2));
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Workflow: editing a template failed: "+ex.GetType().Name);
				MsgBox.Show(this,"The template could not be changed: "+ex.Message);
			}
		}

		private static string? GetText(JsonObject jsonObject,string name) {
			return jsonObject[name] is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text : null;
		}

		private void butTemplatePreview_Click(object? sender,EventArgs e) {
			WorkflowTemplate? workflowTemplate=gridTemplates.SelectedTag<WorkflowTemplate>();
			if(workflowTemplate==null) {
				MsgBox.Show(this,"Select a template first.");
				return;
			}
			PreviewTemplate(workflowTemplate.TemplateNum,null,null,null);
		}

		///<summary>The template rendered with the API's sample values: its text, length and segments, and the variables missing or unknown.</summary>
		private async void PreviewTemplate(long templateNum,string? subject,string? body,string? bodyHtml) {
			WorkflowTemplatePreview? workflowTemplatePreview=null;
			if(!await RunAsync(x => x.Api.PreviewTemplate(templateNum,subject,body,bodyHtml),x => workflowTemplatePreview=x,"Previewing...")
				|| workflowTemplatePreview==null)
			{
				return;
			}
			JsonObject jsonObjectValue=new JsonObject {
				["Subject"]=WorkflowView.Clean(workflowTemplatePreview.Subject,255),
				["Body"]=workflowTemplatePreview.Body,
				["Length"]=(workflowTemplatePreview.Length??0).ToString(CultureInfo.CurrentCulture)
					+(workflowTemplatePreview.Segments==null ? "" : " characters, "+workflowTemplatePreview.Segments.Value.ToString(CultureInfo.CurrentCulture)+" text segment(s)"),
				["Missing"]=string.Join(", ",(workflowTemplatePreview.MissingVariables??new List<string>()).Select(x => WorkflowView.Clean(x,60))),
				["Unknown"]=string.Join(", ",(workflowTemplatePreview.UnknownVariables??new List<string>()).Select(x => WorkflowView.Clean(x,60))),
			};
			JsonObject jsonObjectSchema=WorkflowForm.ParseSchema(@"{""type"":""object"",""properties"":{
				""Subject"":{""type"":""string"",""title"":""Subject"",""readOnly"":true},
				""Body"":{""type"":""string"",""title"":""Text"",""readOnly"":true,""x-opms-multiline"":true},
				""Length"":{""type"":""string"",""title"":""Length"",""readOnly"":true},
				""Missing"":{""type"":""string"",""title"":""Empty for the sample"",""readOnly"":true},
				""Unknown"":{""type"":""string"",""title"":""Not variables of this template"",""readOnly"":true}}}");
			WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,jsonObjectValue,_workflowWindowContext.Time);
			new FrmWorkflowForm("Template preview (sample values)",workflowForm,_workflowWindowContext,isReadOnly:true).ShowDialog();
		}

		private async void butTemplateDelete_Click(object? sender,EventArgs e) {
			WorkflowTemplate? workflowTemplate=gridTemplates.SelectedTag<WorkflowTemplate>();
			if(workflowTemplate==null) {
				MsgBox.Show(this,"Select a template first.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Delete the template "+GetTemplateName(workflowTemplate)+"?")) {
				return;
			}
			long templateNum=workflowTemplate.TemplateNum;
			string message="";
			if(IsStillReading()) {
				return;
			}
			await RunAsync(x => {
				try {
					x.Api.DeleteTemplate(templateNum);
				}
				catch(ApiException ex) {
					message=WorkflowView.GetMessage(ex,"template");
				}
				return Tuple.Create(x.LoadTemplates(),x.LoadJobsIfAllowed());
			},x => ShowTemplates(x.Item1,x.Item2),"Deleting...");
			if(message!="") {
				MsgBox.Show(this,message);
			}
		}
		#endregion Templates

		#region Settings
		private void listSections_SelectionChangeCommitted(object? sender,EventArgs e) {
			ClearStatusOfSave();//it was said of the other section
			ShowSection(listSections.SelectedItem as string??SectionSettings);
		}

		private void comboCalendarClinic_SelectionChangeCommitted(object? sender,EventArgs e) {
			RefreshSelected();
		}

		private async void butSettingsSave_Click(object? sender,EventArgs e) {
			if(_workflowFormPanelSettings==null || _workflowLoader==null || _workflowSettingsData==null) {
				return;
			}
			ClearStatusOfSave();
			_workflowFormPanelSettings.ReadInto();
			WorkflowForm workflowForm=_workflowFormPanelSettings.Form;
			string section=_sectionShown;
			WorkflowSettingsCatalog? workflowSettingsCatalog=section==SectionSettings ? _workflowSettingsCatalog : null;
			List<SystemSetting> listEntries=_workflowSettingsData.Settings?.Entries??new List<SystemSetting>();
			JsonObject jsonObjectChanges;
			List<string> listProblems;
			//API-SET-1: the alert task's section sends only the catalog keys changed; the others the members changed.
			bool isBuilt=workflowSettingsCatalog!=null ? workflowSettingsCatalog.TryGetChanges(workflowForm,out jsonObjectChanges,out listProblems)
				: workflowForm.TryBuildChanges(out jsonObjectChanges,out listProblems);
			if(!isBuilt) {
				MsgBox.Show(this,string.Join(Environment.NewLine,listProblems));
				return;
			}
			if(jsonObjectChanges.Count==0) {
				ShowStatusOfSave("Nothing was changed.");
				return;
			}
			if(section==SectionSending && jsonObjectChanges["Enabled"] is JsonValue jsonValueEnabled && jsonValueEnabled.TryGetValue(out bool isEnabled) && !isEnabled) {
				workflowForm.TryBuild(out JsonObject jsonObjectFull,out _);
				if(string.IsNullOrWhiteSpace(GetText(jsonObjectFull,"Reason"))) {
					MsgBox.Show(this,"Say why sending is turned off, in Reason for the last change.");
					return;
				}
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Turn off every outgoing workflow message now? What is due meanwhile is skipped, not sent later.")) {
					return;
				}
				jsonObjectChanges["Reason"]=jsonObjectFull["Reason"]?.DeepClone();
			}
			long? clinicNum=_workflowSettingsData.ClinicNum;
			string message="";
			string what=section==SectionCalendar ? "quiet hours" : section==SectionSending ? "sending switch" : "workflow setting";
			if(IsStillReading()) {
				return;
			}
			bool isSaved=false;
			await RunAsync(x => {
				try {
					switch(section) {
						case SectionCalendar:
							x.Api.UpdateCalendar(clinicNum,jsonObjectChanges);
							break;
						case SectionSending:
							x.Api.UpdateSending(jsonObjectChanges);
							break;
						default:
							x.Api.UpdateSettings(jsonObjectChanges,listEntries);
							break;
					}
					isSaved=true;
				}
				catch(ApiException ex) when(workflowSettingsCatalog!=null) {
					message=workflowSettingsCatalog.Editor.GetSaveProblem(ex);
				}
				catch(ApiException ex) {
					message=WorkflowView.GetMessage(ex,what,workflowForm);
				}
				return x.LoadSettings(clinicNum);
			},ShowSettings,"Saving...");
			if(message!="") {
				MsgBox.Show(this,message);
				return;
			}
			if(!isSaved) {//the line says why
				return;
			}
			ShowStatusOfSave("Saved.");
		}
		#endregion Settings

		#region Runs
		private void gridRuns_CellDoubleClick(object sender,GridClickEventArgs e) {
			butRunItems_Click(sender,EventArgs.Empty);
		}

		private async void butRunItems_Click(object? sender,EventArgs e) {
			WorkflowRun? workflowRun=gridRuns.SelectedTag<WorkflowRun>();
			if(workflowRun==null) {
				MsgBox.Show(this,"Select a run first.");
				return;
			}
			long runNum=workflowRun.RunNum;
			WorkflowListData<WorkflowRunItem>? workflowListData=null;
			Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook>? funcReadNames=_workflowWindowContext.FuncReadNames;
			RecordNameBook? recordNameBook=null;
			if(!await RunAsync(x => {
					WorkflowListData<WorkflowRunItem> workflowListDataRead=x.LoadRunItems(runNum,0);
					return Tuple.Create(workflowListDataRead,funcReadNames==null ? null : WorkflowView.ReadItemNames(workflowListDataRead.ListItems,funcReadNames));
				},x => {
					workflowListData=x.Item1;
					recordNameBook=x.Item2;
				})
				|| workflowListData==null)
			{
				return;
			}
			WorkflowTime workflowTime=_workflowWindowContext.Time;
			Func<long?,string> funcPatientName=_workflowWindowContext.FuncPatientName;
			FrmWorkflowGrid frmWorkflowGrid=new FrmWorkflowGrid("Run items",WorkflowView.GetItems(workflowListData.ListItems,workflowTime,funcPatientName,withJob:false,
				recordNameBook));
			frmWorkflowGrid.ActionOpenRow=x => OpenItemRecord(x as WorkflowRunItem,recordNameBook);//NAMES: a double-click opens the item's record
			frmWorkflowGrid.TextTop=WorkflowView.Words(workflowRun.State)+": "+WorkflowView.GetCounts(workflowRun.Counts)+".";
			int offset=workflowListData.OffsetNext;
			HashSet<string> hashSetKeys=workflowListData.HashSetKeys;
			WorkflowLoader workflowLoader=_workflowLoader!;
			frmWorkflowGrid.IsMore=workflowListData.IsMore;
			frmWorkflowGrid.FuncMore=() => {
				WorkflowListData<WorkflowRunItem> workflowListDataMore=workflowLoader.LoadRunItems(runNum,offset,hashSetKeys);
				offset=workflowListDataMore.OffsetNext;
				RecordNameBook? recordNameBookMore=funcReadNames==null ? null : WorkflowView.ReadItemNames(workflowListDataMore.ListItems,funcReadNames);
				if(recordNameBook!=null && recordNameBookMore!=null) {
					recordNameBook=RecordNameBook.Merge(recordNameBook,recordNameBookMore);
				}
				return Tuple.Create(WorkflowView.GetItems(workflowListDataMore.ListItems,workflowTime,funcPatientName,withJob:false,recordNameBookMore),
					workflowListDataMore.IsMore);
			};
			frmWorkflowGrid.ShowDialog();
		}

		private async void butRunCancel_Click(object? sender,EventArgs e) {
			WorkflowRun? workflowRun=gridRuns.SelectedTag<WorkflowRun>();
			if(workflowRun==null) {
				MsgBox.Show(this,"Select a run first.");
				return;
			}
			if(!WorkflowView.CanCancel(workflowRun)) {
				MsgBox.Show(this,"Only a run that is queued or running can be cancelled.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Cancel this run? It finishes the item it is on and stops.")) {
				return;
			}
			long runNum=workflowRun.RunNum;
			string message="";
			if(IsStillReading()) {
				return;
			}
			await RunAsync(x => {
				try {
					x.Api.CancelRun(runNum);
				}
				catch(ApiException ex) {
					message=WorkflowView.GetMessage(ex,"run");
				}
				return Tuple.Create(x.LoadRuns(),x.LoadJobsIfAllowed());
			},x => ShowRuns(x.Item1,x.Item2),"Cancelling...");
			if(message!="") {
				MsgBox.Show(this,message);
			}
		}
		#endregion Runs

		#region History
		///<summary>Shows the history of a patient (the Family module's Workflow history).</summary>
		public void ShowPatientHistory(long patNum) {
			_patNumHistory=patNum;
			ShowPatient();
			SelectTab(WorkflowTab.History);
		}

		private void butSelectPatient_Click(object? sender,EventArgs e) {
			long patNum=_workflowWindowContext.FuncSelectPatient();
			if(patNum==0) {
				return;
			}
			ShowPatientHistory(patNum);
		}

		private void butCurrentPatient_Click(object? sender,EventArgs e) {
			if(_workflowWindowContext.PatNumCurrent==0) {
				return;
			}
			ShowPatientHistory(_workflowWindowContext.PatNumCurrent);
		}

		private async void butHistoryMore_Click(object? sender,EventArgs e) {
			if(!_isHistoryMore || _patNumHistory==0) {
				return;
			}
			long patNum=_patNumHistory;
			int offset=_offsetHistory;
			HashSet<string> hashSetKeys=_hashSetKeysHistory;
			Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook>? funcReadNames=_workflowWindowContext.FuncReadNames;
			await RunAsync(x => {
				WorkflowListData<WorkflowRunItem> workflowListData=x.LoadHistory(patNum,offset,hashSetKeys);
				return Tuple.Create(workflowListData,funcReadNames==null ? null : WorkflowView.ReadItemNames(workflowListData.ListItems,funcReadNames));
			},x => ShowHistory(x.Item1,isAppend:true,x.Item2));
		}

		///<summary>NAMES: a double-click on a history row opens the record it is about (its claim, appointment or the like).</summary>
		private void gridHistory_CellDoubleClick(object sender,GridClickEventArgs e) {
			OpenItemRecord(gridHistory.SelectedTag<WorkflowRunItem>(),_recordNameBookHistory);
		}

		///<summary>NAMES: opens the record a run item is about, through the main window; nothing when it names none that opens.</summary>
		private void OpenItemRecord(WorkflowRunItem? workflowRunItem,RecordNameBook? recordNameBook) {
			if(workflowRunItem==null || recordNameBook==null || _workflowWindowContext.ActionOpenRecord==null) {
				return;
			}
			RecordName? recordName=WorkflowView.GetItemRecord(workflowRunItem,recordNameBook);
			if(recordName!=null) {
				_workflowWindowContext.ActionOpenRecord(recordName);
			}
		}
		#endregion History
	}
}
