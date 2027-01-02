// PREDET-2 (docs/specs/predetermination-decision.md, sections 2 and 3): the Treatment Plan module's Predet column. Its cells show each
// treatment-planned procedure's predetermination state as the OpenPMS API keeps it (PredetClient, read on a worker thread); a click or Space records
// the provider's decision through the API (permission PredeterminationDecide); after the quiet time, or at once when the provider moves to another
// patient or leaves the module, the program makes and sends the preauthorization (PredetPreAuths). Sent cells offer Withdraw, which files a task.
// ControlTreat.cs only gains the calls marked PREDET-2.
// Section 8 (F7): a procedure only declined treatment options hold shows "Declined <date>" read-only and is never made or sent.
// Section 9 (PREDET-SERVER): where the practice's server makes and sends them, the run that these ways start does nothing (PredetPreAuths.RunAndReport), and the server's event shows the new state.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Task=System.Threading.Tasks.Task;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public partial class ControlTreat {
		///<summary>The states of PatientCur as last read; null while not read.</summary>
		private PredetRead? _predetRead;
		///<summary>The patient whose states are being read, 0 for none.</summary>
		private long _predetPatNumReading;
		///<summary>Lapsed procedures the provider asked for again: the program makes a new preauthorization for them (the API still has the old one).
		///</summary>
		private readonly HashSet<long> _hashSetPredetRenewed=new HashSet<long>();
		///<summary>Patients whose preauthorizations are being made now.</summary>
		private readonly HashSet<long> _hashSetPredetRunning=new HashSet<long>();
		///<summary>The patients of whom the server told a change while this program's own run was at them: read again when it ends.</summary>
		private readonly HashSet<long> _hashSetPredetChangedInRun=new HashSet<long>();
		///<summary>The patient with decisions waiting for the quiet time, 0 for none.</summary>
		private long _predetPatNumPending;
		///<summary>The patient the program last made preauthorizations for in this visit: not again until the module is refreshed, so a check that
		///stops it does not repeat on every read.</summary>
		private long _predetPatNumRanLast;
		///<summary>The procedures whose preauthorization the last run found in doubt (it may have been sent), and their patient: the column says so, since the API knows them as
		///waiting and an older server's alert says that the clearinghouse did not take it.</summary>
		private HashSet<long> _hashSetPredetInDoubt=new HashSet<long>();
		private long _predetPatNumInDoubt;
		private System.Windows.Forms.Timer? _timerPredetQuiet;
		private ToolTip? _toolTipPredet;
		private string _toolTipPredetText="";
		///<summary>The cells of the current fill, by grid row.</summary>
		private readonly Dictionary<int,PredetCell> _dictPredetCells=new Dictionary<int,PredetCell>();
		private int _idxPredetColumn=-1;
		///<summary>The grid's title before the column added its note ("" until first used).</summary>
		private string _titlePredetBase="";

		#region Hooks from ControlTreat.cs
		///<summary>From the constructor: the column's events.</summary>
		private void PredetInitialize() {
			gridMain.CellClick+=PredetGridMain_CellClick;
			gridMain.KeyDown+=PredetGridMain_KeyDown;
			gridMain.MouseMove+=PredetGridMain_MouseMove;
			gridMain.AddMenuItemProvider(PredetGetMenuItems);
			Disposed+=(sender,e) => {
				_timerPredetQuiet?.Dispose();
				_toolTipPredet?.Dispose();
			};
		}

		///<summary>From RefreshModuleData: the states are read again; when the patient changes, the previous one's decisions are made now.</summary>
		private void PredetRefreshModuleData(long patNum) {
			if(_predetPatNumPending!=0 && _predetPatNumPending!=patNum) {
				PredetRunPendingNow();
			}
			_predetRead=null;
			_predetPatNumRanLast=0;
		}

		///<summary>From ModuleUnselected: the decisions waiting for the quiet time are made now.</summary>
		private void PredetModuleUnselected() {
			PredetRunPendingNow();
			_predetRead=null;
		}

		///<summary>The states of the patient on screen, or null while not read.</summary>
		private PredetRead? GetPredetReadForPatient() {
			if(PatientCur==null || _predetRead==null || _predetRead.PatNum!=PatientCur.PatNum) {
				return null;
			}
			return _predetRead;
		}
		#endregion Hooks from ControlTreat.cs

		#region Cells
		///<summary>From the end of FillMainDisplay, before EndUpdate: fills the Predet column (when shown) from the states, and starts reading them
		///when they are not read yet.</summary>
		private void FillMainDisplayPredet() {
			_dictPredetCells.Clear();
			_idxPredetColumn=-1;
			if(_titlePredetBase=="") {
				_titlePredetBase=gridMain.Title;
			}
			string titleNote="";
			try {
				if(PatientCur==null) {
					return;
				}
				_idxPredetColumn=GetPredetColumn();
				if(_idxPredetColumn<0) {
					return;
				}
				gridMain.Columns[_idxPredetColumn].TextAlign=HorizontalAlignment.Center;
				PredetRead? predetRead=GetPredetReadForPatient();
				if(predetRead==null) {
					if(_predetPatNumReading!=PatientCur.PatNum) {
						_=PredetLoadAsync(PatientCur.PatNum);
					}
					return;//Blank until read: the module does not wait for the API.
				}
				if(!predetRead.IsShown) {
					titleNote=Lan.g(this,"predeterminations not shown");
				}
				PatPlan? patPlanPrimary=PredetLogic.GetPrimary(_listPatPlans,PatientCur.PatNum);
				if(patPlanPrimary==null) {
					return;//No dental insurance: nothing to ask a payer.
				}
				string carrierCodes=GetPredetCarrierCodes(patPlanPrimary);
				string practiceCodes=PredetSettings.GetCandidateCodes();
				bool isCurrentPlan=gridPlans.SelectedIndices.Length>0 && gridPlans.SelectedIndices[0]<_listTreatPlans.Count
					&& _listTreatPlans[gridPlans.SelectedIndices[0]].TPStatus.In(TreatPlanStatus.Active,TreatPlanStatus.Inactive);
				bool canDecide=PredetL.CanDecide();
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {
					if(!(gridMain.ListGridRows[i].Tag is ProcTP procTP) || procTP.ProcNumOrig<=0 || _idxPredetColumn>=gridMain.ListGridRows[i].Cells.Count) {
						continue;
					}
					Procedure? procedure=_listProcedures?.Find(x => x.ProcNum==procTP.ProcNumOrig);
					bool isTreatmentPlanned=procedure!=null && procedure.ProcStatus.In(ProcStat.TP,ProcStat.TPi) && procedure.ProcNumLab==0;
					WorkflowPredetermination? workflowPredetermination=predetRead.Find(procTP.ProcNumOrig);
					if(!isTreatmentPlanned && workflowPredetermination==null) {
						continue;
					}
					PredetCell predetCell;
					if(!predetRead.IsShown) {
						predetCell=PredetLogic.GetUnavailableCell(predetRead.NotShownMessage);
					}
					else {
						bool isCandidate=PredetLogic.IsCandidateCode(procTP.ProcCode,carrierCodes,practiceCodes);
						//Section 8 (F7): Find reads a procedure only declined options hold as DeclinedOption; its cell is read-only and dated.
						predetCell=PredetLogic.GetCell(isCandidate,workflowPredetermination,CultureInfo.CurrentCulture,
							predetRead.GetDateDeclinedOnly(procTP.ProcNumOrig),isInDoubt:workflowPredetermination?.MayHaveBeenSent==true
								|| (_predetPatNumInDoubt==PatientCur.PatNum && _hashSetPredetInDoubt.Contains(procTP.ProcNumOrig)),isSentByServer:predetRead.IsSentByServer,
							serverSending:predetRead.ServerSending);
						if(!isCurrentPlan) {
							PredetLogic.MakeReadOnly(predetCell,Lan.g(this,"A saved treatment plan shows the decisions read-only."));
						}
						else if(!isTreatmentPlanned) {
							PredetLogic.MakeReadOnly(predetCell,"");
						}
						else if(!canDecide) {
							PredetLogic.MakeReadOnly(predetCell,Lan.g(this,"Deciding needs the Predetermination Decision permission."));
						}
					}
					GridCell gridCell=gridMain.ListGridRows[i].Cells[_idxPredetColumn];
					gridCell.Text=predetCell.Text;
					if(predetCell.IsHighlighted) {
						gridCell.ColorText=UiTheme.Danger;//As the [PreAuth] flag is highlighted.
					}
					_dictPredetCells[i]=predetCell;
				}
			}
			finally {
				gridMain.Title=titleNote=="" ? _titlePredetBase : _titlePredetBase+" ("+titleNote+")";
			}
		}

		///<summary>The primary plan's carrier list (carrier.PreAuthCodes), "" when none.</summary>
		private string GetPredetCarrierCodes(PatPlan patPlanPrimary) {
			InsSub? insSub=InsSubs.GetSub(patPlanPrimary.InsSubNum,_listInsSubs);
			if(insSub==null) {
				return "";
			}
			InsPlan? insPlan=InsPlans.GetPlan(insSub.PlanNum,_listInsPlans);
			if(insPlan==null) {
				return "";
			}
			return Carriers.GetCarrier(insPlan.CarrierNum)?.PreAuthCodes??"";
		}

		///<summary>The grid column of the Predet display field, -1 when it is not shown.</summary>
		private int GetPredetColumn() {
			DisplayField? displayField=DisplayFields.GetForCategory(DisplayFieldCategory.TreatmentPlanModule)
				.FirstOrDefault(x => x.InternalName==DisplayFields.InternalNames.TreatmentPlanModule.Predet);
			if(displayField==null) {
				return -1;
			}
			return gridMain.Columns.GetIndex(DisplayFields26_1.GetColumnText(displayField));
		}

		///<summary>Refills the grid, keeping the selection and the scroll position.</summary>
		private void PredetRefillKeepSelection() {
			int[] arraySelected=gridMain.SelectedIndices;
			int scrollValue=gridMain.ScrollValue;
			FillMainDisplay();
			for(int i=0;i<arraySelected.Length;i++) {
				if(arraySelected[i]<gridMain.ListGridRows.Count) {
					gridMain.SetSelected(arraySelected[i],true);
				}
			}
			gridMain.ScrollValue=scrollValue;
		}

		///<summary>PREDET-SERVER: the server told that predeterminations of these patients changed (null: it can't say whose). The states are read again behind the ones on the screen, also when
		///the server did not send yet as they were read: it may have begun since. While this program's own run is at them, that waits until it ends (PredetRunEnded).</summary>
		public void PredetStatesChanged(IReadOnlyCollection<long>? listPatNums) {
			PredetRead? predetRead=GetPredetReadForPatient();
			if(IsDisposed || predetRead==null || (listPatNums!=null && !listPatNums.Contains(predetRead.PatNum))) {
				return;
			}
			if(_hashSetPredetRunning.Contains(predetRead.PatNum)) {
				_hashSetPredetChangedInRun.Add(predetRead.PatNum);
				return;
			}
			_=PredetLoadAsync(predetRead.PatNum);
		}

		///<summary>What the server told meanwhile is read once now, unless the run itself has begun to read the states: with the quiet time over, the server sends at the same moment as this program would have.</summary>
		private void PredetRunEnded(long patNum) {
			_hashSetPredetRunning.Remove(patNum);
			if(_hashSetPredetChangedInRun.Remove(patNum) && !IsDisposed && PatientCur?.PatNum==patNum && _predetPatNumReading!=patNum) {
				_=PredetLoadAsync(patNum);
			}
		}

		private async Task PredetLoadAsync(long patNum) {
			_predetPatNumReading=patNum;
			PredetRead? predetRead;
			try {
				predetRead=await PredetL.ReadAsync(patNum);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("PREDET: the predeterminations could not be read: "+ex.GetType().Name);
				predetRead=new PredetRead { PatNum=patNum,NotShownMessage=Lan.g(this,"The predeterminations could not be read.") };
			}
			finally {
				if(_predetPatNumReading==patNum) {
					_predetPatNumReading=0;
				}
			}
			if(IsDisposed || predetRead==null || PatientCur==null || PatientCur.PatNum!=patNum) {
				return;
			}
			if(IsReadThroughApi && _treatPlanModuleData?.Question.PatNum==patNum) {
				predetRead.DeclinedOnly=_treatPlanModuleData.GetDeclinedOnly();
			}
			_predetRead=predetRead;
			PredetRefillKeepSelection();
			PredetStartRunIfDue(predetRead);
		}
		#endregion Cells

		#region Decisions
		private async void PredetGridMain_CellClick(object? sender,ODGridClickEventArgs e) {
			try {
				if(_idxPredetColumn<0 || e.Col!=_idxPredetColumn || !_dictPredetCells.TryGetValue(e.Row,out PredetCell? predetCell) || !predetCell.IsToggleable) {
					return;
				}
				string? decision=PredetLogic.GetDecisionForClick(predetCell.Kind);
				if(decision==null) {
					return;
				}
				await PredetDecideAsync(new List<int> { e.Row },decision);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("PREDET: a decision failed: "+ex.GetType().Name);
				MsgBox.Show(Lan.g(this,"The decision was not saved."));
			}
		}

		///<summary>Space decides the selected rows' cells at once: yes unless all are ticked.</summary>
		private async void PredetGridMain_KeyDown(object? sender,KeyEventArgs e) {
			try {
				if(e.KeyCode!=Keys.Space || e.Modifiers!=Keys.None || _idxPredetColumn<0) {
					return;
				}
				List<int> listRows=gridMain.SelectedIndices.Where(x => _dictPredetCells.TryGetValue(x,out PredetCell? predetCell) && predetCell.IsToggleable)
					.ToList();
				if(listRows.Count==0) {
					return;
				}
				e.Handled=true;
				e.SuppressKeyPress=true;
				string? decision=PredetLogic.GetDecisionForSelection(listRows.Select(x => _dictPredetCells[x].Kind));
				if(decision==null) {
					return;
				}
				await PredetDecideAsync(listRows,decision);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("PREDET: a decision failed: "+ex.GetType().Name);
				MsgBox.Show(Lan.g(this,"The decision was not saved."));
			}
		}

		///<summary>Records the decision for the rows' procedures through the API, then shows the states it returns and starts the quiet time.</summary>
		private async Task PredetDecideAsync(List<int> listRows,string decision) {
			if(PatientCur==null) {
				return;
			}
			long patNum=PatientCur.PatNum;
			List<(long ProcNum,PredetCellKind Kind)> listCells=listRows.Where(x => gridMain.ListGridRows[x].Tag is ProcTP)
				.Select(x => (((ProcTP)gridMain.ListGridRows[x].Tag).ProcNumOrig,_dictPredetCells[x].Kind)).ToList();
			List<long> listProcNums=PredetLogic.GetProcNumsForDecision(listCells,decision);
			if(listProcNums.Count==0) {
				return;
			}
			List<long> listProcNumsLapsed=listCells.Where(x => x.Kind==PredetCellKind.Lapsed && listProcNums.Contains(x.ProcNum)).Select(x => x.ProcNum).ToList();
			PredetClient predetClient=PredetL.CreateClient();
			string idempotencyKey=PredetClient.MakeIdempotencyKey(patNum,listProcNums,decision,DateTimeOffset.Now);
			WorkflowPredeterminationList workflowPredeterminationList;
			try {
				workflowPredeterminationList=await Task.Run(() => predetClient.DecideWithServer(patNum,listProcNums,decision,idempotencyKey));
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: a decision was refused: "+ex.ToLogLine());
				MsgBox.Show(PredetClient.GetDecideFailureMessage(ex,predetClient.Address));
				if(ex.Status==409 && PatientCur?.PatNum==patNum) {
					_predetRead=null;//Sent elsewhere meanwhile: show what the API has now.
					PredetRefillKeepSelection();
				}
				return;
			}
			if(decision==PredetLogic.DECISION_YES) {
				_hashSetPredetRenewed.UnionWith(listProcNumsLapsed);
			}
			else {
				_hashSetPredetRenewed.ExceptWith(listProcNums);
			}
			if(IsDisposed || PatientCur==null || PatientCur.PatNum!=patNum || _predetRead==null || _predetRead.PatNum!=patNum) {
				return;
			}
			List<WorkflowPredetermination> listStates=workflowPredeterminationList.Items;
			_predetRead.ServerSending=workflowPredeterminationList.ServerSending;
			_predetRead.IsSentByServer=_predetRead.ServerSending!=null;
			_predetRead.Items.RemoveAll(x => listStates.Any(y => y.ProcNum==x.ProcNum));
			_predetRead.Items.AddRange(listStates.Where(x => x.PatNum==patNum));
			_predetPatNumPending=patNum;
			PredetRestartQuietTimer();
			PredetRefillKeepSelection();
		}
		#endregion Decisions

		#region Making the preauthorizations
		private void PredetRestartQuietTimer() {
			if(_timerPredetQuiet==null) {
				_timerPredetQuiet=new System.Windows.Forms.Timer();
				_timerPredetQuiet.Tick+=PredetTimerQuiet_Tick;
			}
			_timerPredetQuiet.Stop();
			_timerPredetQuiet.Interval=PredetSettings.GetQuietMinutes()*60*1000;
			_timerPredetQuiet.Start();
		}

		private void PredetTimerQuiet_Tick(object? sender,EventArgs e) {
			PredetRunPendingNow();
		}

		///<summary>Makes the pending patient's preauthorizations now (the quiet time is over, the provider moved on, or the module closes).</summary>
		private void PredetRunPendingNow() {
			_timerPredetQuiet?.Stop();
			long patNum=_predetPatNumPending;
			_predetPatNumPending=0;
			if(patNum>0) {
				_=PredetRunAsync(patNum);
			}
		}

		///<summary>After a read: decisions older than the quiet time that are still waiting (the program was closed, or a check stopped it before) are
		///made now, once per visit.</summary>
		private void PredetStartRunIfDue(PredetRead predetRead) {
			if(!predetRead.IsShown || predetRead.PatNum==_predetPatNumPending || predetRead.PatNum==_predetPatNumRanLast) {
				return;
			}
			DateTimeOffset dateTimeDue=DateTimeOffset.Now.AddMinutes(-PredetSettings.GetQuietMinutes());
			bool isDue=predetRead.Items.Any(x => PredetLogic.IsToSend(predetRead.Find(x.ProcNum)) && (x.DateTDecided==null || x.DateTDecided<=dateTimeDue));
			if(!isDue) {
				return;
			}
			_=PredetRunAsync(predetRead.PatNum);
		}

		///<summary>Reads the patient's states again, then makes and sends its preauthorizations on a worker thread (PredetPreAuths.RunAndReport: every
		///problem is reported to the OpenPMS API, which raises its workflow alert, PREDET-4). Shows the new states when the patient is still on screen.</summary>
		private async Task PredetRunAsync(long patNum) {
			if(!_hashSetPredetRunning.Add(patNum)) {
				return;
			}
			_predetPatNumRanLast=patNum;
			try {
				PredetClient predetClient=PredetL.CreateClient();
				List<long> listProcNumsRenewed=_hashSetPredetRenewed.ToList();
				PredetRunResult predetRunResult=await Task.Run(() => PredetPreAuths.RunAndReport(predetClient,patNum,listProcNumsRenewed,DateTimeOffset.Now));
				if(predetRunResult.ListNotSent.Count==0) {
					_hashSetPredetRenewed.ExceptWith(listProcNumsRenewed);
				}
				if(IsDisposed || PatientCur==null || PatientCur.PatNum!=patNum) {
					return;
				}
				HashSet<long> hashSetInDoubt=new HashSet<long>(predetRunResult.ListNotSent.Where(x => x.Reason==PredetReasons.MAY_HAVE_BEEN_SENT).SelectMany(x => x.ProcNums)
					.Concat(predetRunResult.ListProcNumsMayHaveGone));
				bool isDoubtChanged=!hashSetInDoubt.SetEquals(_predetPatNumInDoubt==patNum ? _hashSetPredetInDoubt : new HashSet<long>());
				_predetPatNumInDoubt=patNum;
				_hashSetPredetInDoubt=hashSetInDoubt;
				bool isReadOld=predetRunResult.IsLeftToServer && _predetRead?.IsSentByServer==false;//the server sends since they were read
				if(!predetRunResult.IsChanged && !isReadOld) {
					if(isDoubtChanged) {
						PredetRefillKeepSelection();
					}
					return;
				}
				_predetRead=null;//The API now has them as Sent.
				PredetRefillKeepSelection();
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: the predeterminations of patient "+patNum.ToString(CultureInfo.InvariantCulture)+" were not made now: "+ex.ToLogLine());
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				//A database or clearinghouse failure: logged with the patient's number only; the next read tries again.
				ApiLog.Write("PREDET: the predeterminations of patient "+patNum.ToString(CultureInfo.InvariantCulture)+" were not made: "+ex.GetType().Name);
			}
			finally {
				PredetRunEnded(patNum);
			}
		}
		#endregion Making the preauthorizations

		#region Hover and menu
		private void PredetGridMain_MouseMove(object? sender,MouseEventArgs e) {
			string text="";
			if(_idxPredetColumn>=0 && gridMain.PointToCol(e.X)==_idxPredetColumn
				&& _dictPredetCells.TryGetValue(gridMain.PointToRow(e.Y),out PredetCell? predetCell))
			{
				text=predetCell.ToolTip;
			}
			if(text==_toolTipPredetText) {
				return;
			}
			_toolTipPredetText=text;
			if(_toolTipPredet==null) {
				_toolTipPredet=new ToolTip();
			}
			_toolTipPredet.SetToolTip(gridMain,text);
		}

		///<summary>The row menu's Withdraw item, for a Sent cell when the user may decide.</summary>
		private IEnumerable<ToolStripItem> PredetGetMenuItems(int row,int col) {
			if(row<0 || !_dictPredetCells.TryGetValue(row,out PredetCell? predetCell) || predetCell.Kind!=PredetCellKind.Sent || !PredetL.CanDecide()
				|| !(gridMain.ListGridRows[row].Tag is ProcTP procTP) || PatientCur==null)
			{
				return Array.Empty<ToolStripItem>();
			}
			WorkflowPredetermination? workflowPredetermination=GetPredetReadForPatient()?.Find(procTP.ProcNumOrig);
			long patNum=PatientCur.PatNum;
			ToolStripMenuItem toolStripMenuItem=new ToolStripMenuItem(Lan.g(this,"Withdraw Predetermination..."));
			toolStripMenuItem.Click+=(sender,e) => PredetWithdraw(patNum,procTP,workflowPredetermination);
			return new ToolStripItem[] { toolStripMenuItem };
		}

		///<summary>Files the task to withdraw a sent predetermination with the payer, on the task list the user picks.</summary>
		private void PredetWithdraw(long patNum,ProcTP procTP,WorkflowPredetermination? workflowPredetermination) {
			using FormTaskListSelect formTaskListSelect=new FormTaskListSelect(TaskObjectType.Patient);
			formTaskListSelect.Text=Lan.g(this,"Withdraw Predetermination")+" - "+formTaskListSelect.Text;
			if(formTaskListSelect.ShowDialog()!=DialogResult.OK || formTaskListSelect.ListSelectedLists.Count==0) {
				return;
			}
			string text=PredetPreAuths.GetWithdrawTaskText(procTP.ProcCode,Tooth.Display(procTP.ToothNumTP),workflowPredetermination?.DateSent,
				workflowPredetermination?.ClaimNum??0);
			long taskNum=PredetPreAuths.FileWithdrawTask(patNum,formTaskListSelect.ListSelectedLists[0],Security.CurUser.UserNum,text);
			if(taskNum>0) {
				MsgBox.Show(Lan.g(this,"A task to withdraw the predetermination was filed."));
			}
		}
		#endregion Hover and menu
	}
}
