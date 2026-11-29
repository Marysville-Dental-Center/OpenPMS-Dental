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
		///its own. Nothing when this computer has no API address.</summary>
		private void BeginWorkflowAlertsThread() {
			if(ApiConnection.GetAddress()==null || Security.CurUser==null) {
				return;
			}
			int seconds=PrefC.GetInt(PrefName.AlertCheckFrequencySeconds);
			if(seconds<=0) {
				return;
			}
			if(IsThreadAlreadyRunning(FormODThreadNames.WorkflowAlerts)) {
				return;
			}
			if(_workflowAlertMonitor==null) {
				TimeSpan timeSpanInactive=WorkflowAlertMonitor.GetInactiveLimit(PrefC.GetInt(PrefName.AlertInactiveMinutes),
					PrefC.GetInt(PrefName.SecurityLogOffAfterMinutes));
				_workflowAlertMonitor=new WorkflowAlertMonitor(() => ApiConnection.GetAddress()!=null,ApiConnection.GetSession,ApiConnection.ETags,ApiLog.Write,
					() => Security.DateTimeLastActivity,() => DateTime.Now,timeSpanInactive);
			}
			WorkflowAlertMonitor workflowAlertMonitor=_workflowAlertMonitor;
			ODThread odThread=new ODThread((int)TimeSpan.FromSeconds(seconds).TotalMilliseconds,(o) => {
				WorkflowAlertStatus workflowAlertStatus=workflowAlertMonitor.Poll();
				this.InvokeIfRequired(() => ApplyWorkflowStatus(workflowAlertMonitor,workflowAlertStatus));
			});
			odThread.AddExceptionHandler((ex) => ApiLog.Write("Workflow alerts: the poll failed: "+ex.GetType().Name));
			odThread.GroupName=FormODThreadNames.WorkflowAlerts.GetDescription();
			odThread.Name=FormODThreadNames.WorkflowAlerts.GetDescription();
			odThread.Start(true);
		}

		///<summary>Shows a poll's status (on the UI thread): the menu item and the toolbar button while workflow is served, the count, and the Family
		///module's menu item. A status of a monitor that is no longer this sign-in's is ignored.</summary>
		private void ApplyWorkflowStatus(WorkflowAlertMonitor workflowAlertMonitor,WorkflowAlertStatus workflowAlertStatus) {
			if(workflowAlertMonitor!=_workflowAlertMonitor) {
				return;
			}
			bool wasShown=_workflowAlertStatus.IsShown;
			string textBefore=_workflowAlertStatus.ButtonText;
			_workflowAlertStatus=workflowAlertStatus;
			if(_menuItemWorkflow!=null) {
				_menuItemWorkflow.Available=workflowAlertStatus.IsShown;
			}
			controlFamily.FuncIsWorkflowHistoryShown=() => _workflowAlertStatus.IsShown && GetWorkflowAccess()?.IsHistoryShown==true;
			controlFamily.ActionWorkflowHistory=patNum => OpenWorkflow(EnumWorkflowTab.History,patNum);
			if(wasShown!=workflowAlertStatus.IsShown || textBefore!=workflowAlertStatus.ButtonText) {
				LayoutToolBar();
			}
		}

		///<summary>Adds the Workflow alerts button at the end of the main toolbar while workflow is served (LayoutToolBar rebuilds every button).</summary>
		private void AddWorkflowToolBarButton() {
			if(!_workflowAlertStatus.IsShown) {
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

		///<summary>Opens the Workflow window on a tab (brings it to the front when it is open); patNum, for History, the patient to show.</summary>
		private void OpenWorkflow(EnumWorkflowTab enumWorkflowTab,long patNum) {
			WorkflowAccess? workflowAccess=GetWorkflowAccess();
			if(workflowAccess==null || !workflowAccess.IsWorkflowShown) {
				MsgBox.Show(this,_workflowAlertStatus.State==WorkflowAlertMonitorState.Failed ? _workflowAlertStatus.Message
					: "The OpenPMS API does not offer workflow, or has not been reached yet.");
				return;
			}
			if(_frmWorkflow!=null) {
				_frmWorkflow.Activate();
				if(enumWorkflowTab==EnumWorkflowTab.History && patNum!=0) {
					_frmWorkflow.ShowPatientHistory(patNum);
				}
				else {
					_frmWorkflow.SelectTab(enumWorkflowTab);
				}
				return;
			}
			_frmWorkflow=new FrmWorkflow(CreateWorkflowContext(workflowAccess,patNum)) { TabInitial=enumWorkflowTab };
			_frmWorkflow.FormClosed+=(sender,e) => _frmWorkflow=null;
			_frmWorkflow.Show();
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
			if(_menuItemWorkflow!=null) {
				_menuItemWorkflow.Available=false;
			}
			FrmWorkflow? frmWorkflow=_frmWorkflow;
			_frmWorkflow=null;
			frmWorkflow?.Close();
		}
	}
}
