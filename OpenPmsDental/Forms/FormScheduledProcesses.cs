using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental {
	public partial class FormScheduledProcesses:FormODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		///<summary>The lists were read and every box shows what is stored. Else nothing is saved as the window closes: a box that was never filled is no choice.</summary>
		private bool _isRead;
		//INSCHECK-TIME (docs/specs/consistency-fixes.md, section 3): the OpenPMS API's insurance check runs at the Ins Verify Batch rows' times; the
		//line over the grid, the rows' last run and the boxes the API does not do come from InsuranceCheckSchedule.GetView.
		private List<ScheduledProcess> _listScheduledProcesses=new List<ScheduledProcess>();
		private InsuranceCheckScheduleView _insuranceCheckScheduleView=new InsuranceCheckScheduleView();
		///<summary>What was read from the API; null until read (or when nothing is read: the API is not the eligibility clearinghouse).</summary>
		private InsuranceCheckRead _insuranceCheckRead;
		//SP-RECALL (docs/specs/scheduled-processes-api.md, section 6): the OpenPMS API's RecallSync job runs at the Recall Sync rows' times once it
		//lists the feature RecallSync; its line and the rows' last run come from RecallSyncSchedule.GetView.
		private RecallSyncScheduleView _recallSyncScheduleView=RecallSyncSchedule.GetView(null,null,new List<ScheduledProcess>(),false);
		///<summary>What was read from the API about Recall Sync; null until read (or when there is no address).</summary>
		private RecallSyncRead _recallSyncRead;
		private bool _isApiEligibility;
		///<summary>RULES-B, B1 (docs/specs/inventory-answers.md): without Setup the window only shows the times and the boxes.</summary>
		private bool _isReadOnly;

		public FormScheduledProcesses() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}
		private void FormScheduledProcesses_Load(object sender,EventArgs e) {
			_isRead=TaskSideWindows.TryRead(this,FillWindow);
			if(!_isRead) {
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			if(!Security.IsAuthorized(EnumPermType.Setup,true)) {
				_isReadOnly=true;
				butAdd.Enabled=false;
				checkCheckAnnualMax.Enabled=false;
				checkCheckDeductable.Enabled=false;
				checkChangeEffectiveDates.Enabled=false;
			}
			FillGrid();
			InsCheck_Init();
			checkCheckAnnualMax.Checked=PrefC.GetBool(PrefName.InsBatchVerifyCheckAnnualMax);
			checkCheckDeductable.Checked=PrefC.GetBool(PrefName.InsBatchVerifyCheckDeductible);
			checkCreateAdjustments.Checked=PrefC.GetBool(PrefName.InsBatchVerifyCreateAdjustments);
			checkChangeInsHist.Checked=PrefC.GetBool(PrefName.InsBatchVerifyChangeInsHist);
			checkChangeEffectiveDates.Checked=PrefC.GetBool(PrefName.InsBatchVerifyChangeEffectiveDates);
		}

		private void FillGrid() {
			_listScheduledProcesses=ScheduledProcesses.Refresh();
			FillGridRows();
		}

		///<summary>The grid from _listScheduledProcesses; the Ins Verify Batch rows' Time of Last Run is the API job's when the API runs them.</summary>
		private void FillGridRows() {
			List<ScheduledProcess> listScheduledProcesses=_listScheduledProcesses;
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"Scheduled Action"),120);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Frequency to Run"),148);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Time To Run"),77);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Time of Last Run"),155);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for (int i=0;i<listScheduledProcesses.Count;i++) {
				row=new GridRow();
				row.Cells.Add(listScheduledProcesses[i].ScheduledAction.GetDescription());
				row.Cells.Add(listScheduledProcesses[i].FrequencyToRun.GetDescription());
				row.Cells.Add(listScheduledProcesses[i].TimeToRun.ToShortTimeString());
				if(_insuranceCheckScheduleView.IsLastRunFromApi && listScheduledProcesses[i].ScheduledAction==ScheduledActionEnum.InsVerifyBatch) {
					row.Cells.Add(_insuranceCheckScheduleView.LastRunText);
				}
				else if(_recallSyncScheduleView.IsLastRunFromApi && listScheduledProcesses[i].ScheduledAction==ScheduledActionEnum.RecallSync) {
					row.Cells.Add(_recallSyncScheduleView.LastRunText);
				}
				else if(listScheduledProcesses[i].LastRanDateTime.Year > 1880) {
					row.Cells.Add(listScheduledProcesses[i].LastRanDateTime.ToString());
				}
				else {
					row.Cells.Add("");
				}
				row.Tag=listScheduledProcesses[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		///<summary>INSCHECK-TIME: the line from local facts; the API's capabilities, the insurance check job (with the
		///API as the eligibility clearinghouse) and the Recall Sync job (SP-RECALL) are read off the UI thread first.</summary>
		private void InsCheck_Init() {
			_isApiEligibility=Clearinghouses.GetDefaultEligibility()?.CommBridge==EclaimsCommBridge.OpenPmsApi;
			labelInsCheck.Text=InsuranceCheckSchedule.TextReading;
			//The permissions are read here, on the UI thread: listing the jobs needs Workflow Setup.
			bool isWorkflowSetup=Security.IsAuthorized(EnumPermType.WorkflowSetup,true);
			bool isSecurityAdmin=Security.IsAuthorized(EnumPermType.SecurityAdmin,true);
			Func<EnumPermType,bool> funcIsAuthorized=x => (x==EnumPermType.WorkflowSetup && isWorkflowSetup) || (x==EnumPermType.SecurityAdmin && isSecurityAdmin);
			bool isApiEligibility=_isApiEligibility;
			System.Threading.Tasks.Task.Run(() => (
				Ins:isApiEligibility ? InsuranceCheckSchedule.Read(ApiConnection.GetSession,ApiConnection.GetCapabilities,funcIsAuthorized) : null,
				Recall:RecallSyncSchedule.Read(ApiConnection.GetSession,ApiConnection.GetCapabilities,funcIsAuthorized)
			)).ContinueWith(task => {
				if(task.IsFaulted) {
					ApiLog.Write("INSCHECK-TIME: Scheduled Processes could not read the OpenPMS API: "+task.Exception?.GetBaseException().GetType().Name);
				}
				InsuranceCheckRead insuranceCheckRead=task.IsFaulted ? new InsuranceCheckRead() : task.Result.Ins;
				RecallSyncRead recallSyncRead=task.IsFaulted ? new RecallSyncRead() : task.Result.Recall;
				if(IsDisposed || !IsHandleCreated) {
					return;
				}
				try {
					BeginInvoke(() => {
						_insuranceCheckRead=insuranceCheckRead;
						_recallSyncRead=recallSyncRead;
						InsCheck_Show();
					});
				}
				catch(InvalidOperationException ex) {
					ApiLog.Write("INSCHECK-TIME: Scheduled Processes closed before the OpenPMS API answered: "+ex.GetType().Name);
				}
			},System.Threading.Tasks.TaskScheduler.Default);
		}

		///<summary>The view from the local facts, the rows and what was read.</summary>
		private void InsCheck_Show() {
			if(IsDisposed) {
				return;
			}
			SetRecallSyncView(RecallSyncSchedule.GetView(_recallSyncRead?.Capabilities,_recallSyncRead?.Job,_listScheduledProcesses,
				_recallSyncRead?.IsJobRead??false));
			ShowView(InsuranceCheckSchedule.GetView(_isApiEligibility,_insuranceCheckRead?.Capabilities,_insuranceCheckRead?.Job,
				_listScheduledProcesses,_insuranceCheckRead?.IsJobRead??false));
		}

		///<summary>SP-RECALL: the Recall Sync line and its rows' last run, drawn by the next ShowView. The gallery passes its states here.</summary>
		private void SetRecallSyncView(RecallSyncScheduleView recallSyncScheduleView) {
			_recallSyncScheduleView=recallSyncScheduleView;
		}

		///<summary>On the UI thread: the lines (Ins Verify Batch's, then Recall Sync's), the boxes the API does not do (disabled, their values kept)
		///with the note under them, the rows' last run. The gallery passes its states here.</summary>
		private void ShowView(InsuranceCheckScheduleView insuranceCheckScheduleView) {
			_insuranceCheckScheduleView=insuranceCheckScheduleView;
			labelInsCheck.Text=insuranceCheckScheduleView.Text+Environment.NewLine+_recallSyncScheduleView.Text;
			checkCreateAdjustments.Enabled=!_isReadOnly && insuranceCheckScheduleView.IsCreateAdjustmentsEnabled;
			checkChangeInsHist.Enabled=!_isReadOnly && insuranceCheckScheduleView.IsChangeInsHistEnabled;
			labelBoxesNote.Text=insuranceCheckScheduleView.BoxesNote;
			labelBoxesNote.Visible=insuranceCheckScheduleView.BoxesNote!="";
			FillGridRows();
		}

		private void butAdd_Click(object sender,EventArgs e) {
			ScheduledProcess scheduledProcess=new ScheduledProcess();
			scheduledProcess.IsNew=true;
			using FormScheduledProcessesEdit formScheduledProcessesEdit=new FormScheduledProcessesEdit(scheduledProcess);
			if(formScheduledProcessesEdit.ShowDialog()!=DialogResult.OK) {
				return;
			}
			FillGrid();
			InsCheck_Show();
		}

		private void GridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			ScheduledProcess scheduledProcessSelected=gridMain.SelectedTag<ScheduledProcess>();
			using FormScheduledProcessesEdit formScheduledProcessesEdit=new FormScheduledProcessesEdit(scheduledProcessSelected);
			if(formScheduledProcessesEdit.ShowDialog()!=DialogResult.OK) {
				return;
			}
			FillGrid();
			InsCheck_Show();
		}

		private void FormScheduledProcesses_FormClosing(object sender,FormClosingEventArgs e) {
			if(!_isRead) {
				return;
			}
			if(_isReadOnly) {
				return;
			}
			bool isChanged=false;
			if(!PrefsL.TrySaveClosing(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				isChanged |=Prefs.UpdateBool(PrefName.InsBatchVerifyCheckAnnualMax, checkCheckAnnualMax.Checked);
				isChanged |=Prefs.UpdateBool(PrefName.InsBatchVerifyCheckDeductible, checkCheckDeductable.Checked);
				isChanged |=Prefs.UpdateBool(PrefName.InsBatchVerifyCreateAdjustments, checkCreateAdjustments.Checked);
				isChanged |=Prefs.UpdateBool(PrefName.InsBatchVerifyChangeInsHist, checkChangeInsHist.Checked);
				isChanged |=Prefs.UpdateBool(PrefName.InsBatchVerifyChangeEffectiveDates, checkChangeEffectiveDates.Checked);
			},Text)) {
				e.Cancel=true;
				return;
			}
			if(isChanged) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
		}

	}
}