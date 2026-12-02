// API-2: the main window's part of the Workflow window (docs/specs/openpms-api-mode.md, section 3.7.1): the alert monitor on its own thread,
// the toolbar count, Manage > Workflow, the Family module's Workflow history, and the one Workflow window. Nothing here runs without an API
// address; the state is this window's (fields), made at sign-in and dropped at log off, as the API session is.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>The poll of the open workflow alerts for this sign-in; null before sign-in and after log off.</summary>
		private WorkflowAlertMonitor? _workflowAlertMonitor;
		///<summary>What the toolbar button shows; Off until a poll says otherwise.</summary>
		private WorkflowAlertStatus _workflowAlertStatus=new WorkflowAlertStatus(WorkflowAlertMonitorState.Off,0,false,"");
		///<summary>The one Workflow window, while it is open.</summary>
		private FrmWorkflow? _frmWorkflow;
		private MenuItemOD? _menuItemWorkflow;
		private const string TagWorkflowAlerts="WorkflowAlerts";

		///<summary>Starts the poll of the open workflow alerts (3.7.1) at the program's alert interval (AlertCheckFrequencySeconds; 0: never), on a thread of
		///its own; its first poll runs at once (API-2b: promptly after sign-in). Nothing when this computer has no API address. Setup > Manage > Workflow
		///is shown by the address alone (WorkflowEntry), so it is set here too, at each sign-in.</summary>
		private void BeginWorkflowAlertsThread() {
			bool hasAddress=ApiConnection.GetAddress()!=null;
			this.InvokeIfRequired(() => SetWorkflowMenuItem(hasAddress));
			int seconds=PrefC.GetInt(PrefName.AlertCheckFrequencySeconds);
			if(!WorkflowEntry.IsPollStarted(hasAddress,Security.CurUser!=null,seconds)) {
				return;
			}
			if(IsThreadAlreadyRunning(FormODThreadNames.WorkflowAlerts)) {
				return;
			}
			WorkflowAlertMonitor workflowAlertMonitor=GetOrCreateWorkflowMonitor();
			ODThread odThread=new ODThread((int)TimeSpan.FromSeconds(seconds).TotalMilliseconds,(o) => {
				WorkflowAlertStatus workflowAlertStatus=workflowAlertMonitor.Poll();
				this.InvokeIfRequired(() => ApplyWorkflowStatus(workflowAlertMonitor,workflowAlertStatus));
			});
			odThread.AddExceptionHandler((ex) => ApiLog.Write("Workflow alerts: the poll failed: "+ex.GetType().Name));
			odThread.GroupName=FormODThreadNames.WorkflowAlerts.GetDescription();
			odThread.Name=FormODThreadNames.WorkflowAlerts.GetDescription();
			odThread.Start(true);
		}

		///<summary>The sign-in's alert monitor, made on first use (the poll's thread, or the Workflow window opened while the alert check is off). The user
		///counts as active from the sign-in on, so the first poll is not skipped for the time before it (3.7.1, API-2b).</summary>
		private WorkflowAlertMonitor GetOrCreateWorkflowMonitor() {
			if(_workflowAlertMonitor!=null) {
				return _workflowAlertMonitor;
			}
			TimeSpan timeSpanInactive=WorkflowAlertMonitor.GetInactiveLimit(PrefC.GetInt(PrefName.AlertInactiveMinutes),
				PrefC.GetInt(PrefName.SecurityLogOffAfterMinutes));
			DateTime dateTimeSignIn=DateTime.Now;
			_workflowAlertMonitor=new WorkflowAlertMonitor(() => ApiConnection.GetAddress()!=null,ApiConnection.GetSession,ApiConnection.ETags,ApiLog.Write,
				() => Security.DateTimeLastActivity>dateTimeSignIn ? Security.DateTimeLastActivity : dateTimeSignIn,() => DateTime.Now,timeSpanInactive);
			return _workflowAlertMonitor;
		}

		///<summary>Setup > Manage > Workflow: shown whenever this computer has an OpenPMS API address (WorkflowEntry; owner, 2026-12-02).</summary>
		private void SetWorkflowMenuItem(bool hasAddress) {
			if(_menuItemWorkflow!=null) {
				_menuItemWorkflow.Available=WorkflowEntry.IsMenuShown(hasAddress);
			}
		}

		///<summary>Shows a poll's status (on the UI thread): the toolbar button (while the alert check is on), the count, and the Family module's menu
		///item. A status of a monitor that is no longer this sign-in's is ignored. The menu item does not depend on it (API-2b).</summary>
		private void ApplyWorkflowStatus(WorkflowAlertMonitor workflowAlertMonitor,WorkflowAlertStatus workflowAlertStatus) {
			if(workflowAlertMonitor!=_workflowAlertMonitor) {
				return;
			}
			int seconds=PrefC.GetInt(PrefName.AlertCheckFrequencySeconds);
			bool wasShown=WorkflowEntry.IsToolBarButtonShown(seconds,_workflowAlertStatus);
			string textBefore=_workflowAlertStatus.ButtonText;
			_workflowAlertStatus=workflowAlertStatus;
			controlFamily.FuncIsWorkflowHistoryShown=() => _workflowAlertStatus.IsShown && GetWorkflowAccess()?.IsHistoryShown==true;
			controlFamily.ActionWorkflowHistory=patNum => OpenWorkflow(EnumWorkflowTab.History,patNum);
			if(wasShown!=WorkflowEntry.IsToolBarButtonShown(seconds,workflowAlertStatus) || textBefore!=workflowAlertStatus.ButtonText) {
				LayoutToolBar();
			}
		}

		///<summary>Adds the Workflow alerts button at the end of the main toolbar while workflow is served and the alert check is on (LayoutToolBar rebuilds
		///every button).</summary>
		private void AddWorkflowToolBarButton() {
			if(!WorkflowEntry.IsToolBarButtonShown(PrefC.GetInt(PrefName.AlertCheckFrequencySeconds),_workflowAlertStatus)) {
				return;
			}
			ODToolBarButton toolBarButton=new ODToolBarButton(_workflowAlertStatus.ButtonText,-1,_workflowAlertStatus.ToolTip,TagWorkflowAlerts);
			toolBarButton.IsRed=_workflowAlertStatus.State!=WorkflowAlertMonitorState.Counted || _workflowAlertStatus.Count>0;
			ToolBarMain.Buttons.Add(toolBarButton);
		}

		private WorkflowAccess? GetWorkflowAccess() {
			SystemCapabilities? systemCapabilities=_workflowAlertMonitor?.Capabilities;
			if(systemCapabilities==null) {
				return null;
			}
			return WorkflowAccess.FromCapabilities(systemCapabilities,x => Security.IsAuthorized(x,true));
		}

		private void menuItemWorkflow_Click(object sender,EventArgs e) {
			OpenWorkflow(EnumWorkflowTab.Jobs,0);
		}

		private void toolButWorkflowAlerts_Click() {
			if(_workflowAlertStatus.State==WorkflowAlertMonitorState.Ended) {
				MsgBox.Show(this,ApiSession.MessageEnded);
				return;
			}
			OpenWorkflow(EnumWorkflowTab.Alerts,0);
		}

		///<summary>Opens the Workflow window on a tab (brings it to the front when it is open); patNum, for History, the patient to show. When the
		///capabilities were not read yet (the alert check off, or its first poll not back), they are read now, on a background thread. When the API cannot
		///serve workflow, the window opens and says why (WorkflowEntry; owner, 2026-12-02).</summary>
		private async void OpenWorkflow(EnumWorkflowTab enumWorkflowTab,long patNum) {
			try {
				await OpenWorkflowAsync(enumWorkflowTab,patNum);
			}
			catch(Exception ex) when(ex is ApiException || ex is InvalidOperationException) {
				ApiLog.Write("Workflow: the window could not be opened: "+ex.GetType().Name);
				MsgBox.Show(this,ex.Message);
			}
		}

		private async System.Threading.Tasks.Task OpenWorkflowAsync(EnumWorkflowTab enumWorkflowTab,long patNum) {
			if(_frmWorkflow!=null) {
				_frmWorkflow.Activate();
				if(_frmWorkflow.UnavailableText!="") {
					_frmWorkflow.Recheck();//its empty state: look again
				}
				else if(enumWorkflowTab==EnumWorkflowTab.History && patNum!=0) {
					_frmWorkflow.ShowPatientHistory(patNum);
				}
				else {
					_frmWorkflow.SelectTab(enumWorkflowTab);
				}
				return;
			}
			WorkflowWindowContext workflowWindowContext=await GetWorkflowContextAsync(patNum,isRecheck:false);
			if(_frmWorkflow!=null) {
				_frmWorkflow.Activate();//opened meanwhile
				return;
			}
			_frmWorkflow=new FrmWorkflow(workflowWindowContext) { TabInitial=enumWorkflowTab };
			_frmWorkflow.FormClosed+=(sender,e) => _frmWorkflow=null;
			_frmWorkflow.Show();
		}

		///<summary>The Workflow window's context: reads the capabilities first when they were not read (or, isRecheck, anew: the empty state's Refresh), on
		///a background thread; the empty state's when the API cannot serve workflow (WorkflowEntry; owner, 2026-12-02). Its FuncRecheck looks again.
		///</summary>
		private async System.Threading.Tasks.Task<WorkflowWindowContext> GetWorkflowContextAsync(long patNum,bool isRecheck) {
			bool hasAddress=ApiConnection.GetAddress()!=null;
			if(hasAddress && (isRecheck || GetWorkflowAccess()==null) && _workflowAlertStatus.State!=WorkflowAlertMonitorState.Ended
				&& Security.CurUser!=null)
			{
				WorkflowAlertMonitor workflowAlertMonitor=GetOrCreateWorkflowMonitor();
				if(isRecheck) {
					workflowAlertMonitor.ForgetCapabilities();
				}
				Cursor=System.Windows.Forms.Cursors.WaitCursor;
				try {
					WorkflowAlertStatus workflowAlertStatus=await System.Threading.Tasks.Task.Run(workflowAlertMonitor.Poll);
					ApplyWorkflowStatus(workflowAlertMonitor,workflowAlertStatus);
				}
				finally {
					Cursor=System.Windows.Forms.Cursors.Default;
				}
			}
			WorkflowAccess? workflowAccess=GetWorkflowAccess();
			WorkflowUnavailable? workflowUnavailable=WorkflowEntry.GetUnavailable(hasAddress,_workflowAlertStatus,workflowAccess);
			WorkflowWindowContext workflowWindowContext=workflowUnavailable==null ? CreateWorkflowContext(workflowAccess!,patNum)
				: new WorkflowWindowContext { UnavailableText=workflowUnavailable.Text,IsLoadAutomatic=false };
			workflowWindowContext.FuncRecheck=() => GetWorkflowContextAsync(patNum,isRecheck:true);
			return workflowWindowContext;
		}

		///<summary>What the Workflow window needs from the program: the API through this sign-in's session, the practice's time zone, the names and the
		///pick lists of the program's records.</summary>
		private WorkflowWindowContext CreateWorkflowContext(WorkflowAccess workflowAccess,long patNum) {
			SystemCapabilities systemCapabilities=_workflowAlertMonitor!.Capabilities!;
			WorkflowWindowContext workflowWindowContext=new WorkflowWindowContext();
			workflowWindowContext.Access=workflowAccess;
			workflowWindowContext.Time=WorkflowTime.FromZoneName(systemCapabilities.TimeZone);
			workflowWindowContext.FuncCreateLoader=() => new WorkflowLoader(new ApiWorkflow(ApiConnection.GetSession(),ApiConnection.ETags,systemCapabilities),workflowAccess);
			workflowWindowContext.HasClinics=PrefC.HasClinicsEnabled;
			workflowWindowContext.FuncClinicName=x => x==null ? "" : Clinics.GetAbbr(x.Value);
			workflowWindowContext.FuncUserName=x => x==null ? "" : Userods.GetName(x.Value);
			Dictionary<long,string> dictPatientNames=new Dictionary<long,string>();
			workflowWindowContext.FuncPatientName=x => {
				if(x==null || x.Value<=0) {
					return "";
				}
				lock(dictPatientNames) {
					if(!dictPatientNames.TryGetValue(x.Value,out string? name)) {
						name=Patients.GetNameLF(x.Value);
						dictPatientNames[x.Value]=name;
					}
					return name;
				}
			};
			workflowWindowContext.FuncChoices=GetWorkflowChoices;
			workflowWindowContext.FuncSelectPatient=() => {
				FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
				frmPatientSelect.ShowDialog();
				return frmPatientSelect.IsDialogOK ? frmPatientSelect.PatNumSelected : 0;
			};
			workflowWindowContext.PatNumCurrent=patNum!=0 ? patNum : PatNumCur;
			workflowWindowContext.RefreshInterval=TimeSpan.FromSeconds(Math.Max(0,PrefC.GetInt(PrefName.AlertCheckFrequencySeconds)));
			WorkflowAlertMonitor workflowAlertMonitor=_workflowAlertMonitor;
			workflowWindowContext.FuncIsInactive=workflowAlertMonitor.IsInactive;
			return workflowWindowContext;
		}

		///<summary>The program's records a Reference field picks from: clinics, task lists, task priorities, users (not hidden).</summary>
		private static List<KeyValuePair<long,string>> GetWorkflowChoices(WorkflowReferenceKind workflowReferenceKind) {
			switch(workflowReferenceKind) {
				case WorkflowReferenceKind.Clinic:
					return Clinics.GetDeepCopy(true).Select(x => new KeyValuePair<long,string>(x.ClinicNum,x.Abbr)).ToList();
				case WorkflowReferenceKind.TaskList:
					return TaskLists.GetAll().Select(x => new KeyValuePair<long,string>(x.TaskListNum,x.Descript)).ToList();
				case WorkflowReferenceKind.TaskPriority:
					return Defs.GetDefsForCategory(DefCat.TaskPriorities,true).Select(x => new KeyValuePair<long,string>(x.DefNum,x.ItemName)).ToList();
				case WorkflowReferenceKind.User:
					return Userods.GetDeepCopy(true).Select(x => new KeyValuePair<long,string>(x.UserNum,x.UserName)).ToList();
			}
			return new List<KeyValuePair<long,string>>();
		}

		///<summary>At log off and exit: the window closed, the monitor dropped (the session is ended by ApiConnection.EndSession).</summary>
		private void EndWorkflow() {
			_workflowAlertMonitor=null;
			_workflowAlertStatus=new WorkflowAlertStatus(WorkflowAlertMonitorState.Off,0,false,"");
			FrmWorkflow? frmWorkflow=_frmWorkflow;
			_frmWorkflow=null;
			frmWorkflow?.Close();
		}
	}
}
