// READS-CHART (docs/port-notes/READS-CHART.md; docs/specs/api-reads.md, section 15): the Chart module with its patient read through the OpenPMS API: one question for everything it shows, asked for in
// the background (ApiScreen). The module says whom it shows and draws what comes; it never waits. A box, a view or a search is answered from what is here. What changes anywhere comes by itself, and
// what is saved here comes with the save; then nothing that somebody is in the middle of is disturbed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.TasksArea;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace OpenPmsDental {
	public partial class ControlChart:IHoldsCommands {
		///<summary>What the list says of its oldest rows.</summary>
		private enum ChartOlderState {
			AllHere,
			Coming,
			NotNow,
		}

		private static readonly TimeSpan _timeSpanOlderAgain=TimeSpan.FromSeconds(10);
		///<summary>Null until the first patient is asked for, and for good while the module is read from the database.</summary>
		private ApiScreen<ChartModuleQuestion,ChartModuleData>? _apiScreenChart;
		private ScreenLoadNotice? _screenLoadNotice;
		private ScreenNoticePanel? _screenNoticePanel;
		///<summary>What the module is drawn from, with the older rows that are here. Null while nobody is shown.</summary>
		private ChartModuleData? _chartModuleData;
		///<summary>An answer that came while a window was open over the module or a note was being typed in its row.</summary>
		private ChartModuleData? _chartModuleDataHeld;
		private bool _isOlderDoneOfHeld;
		private bool _isAfterHeld;
		private bool _isWaitingForIdle;
		///<summary>ModuleSelected waits for the answer: it draws everything, with the layout, and what follows a choice of patient comes then.</summary>
		private bool _isAfterAsked;
		private int _countDrawsAtAsk;
		private int _countChartDraws;
		private bool _isClinicRefreshDue;
		private bool _isErxDue;
		///<summary>The answer is that of a deleted chart: nothing of it is drawn.</summary>
		private bool _isShownDeleted;
		///<summary>The module draws an answer: what it fills asks for nothing.</summary>
		private bool _isDrawingAnswer;
		///<summary>Nobody asked for this drawing: selections, the slider and what is typed stay.</summary>
		private bool _isRedrawLight;
		private Action<List<Popup>>? _actionPopups;
		private readonly ChartOlderReads _chartOlderReads=new ChartOlderReads();
		private CancellationTokenSource? _cancellationTokenSourceOlder;
		private ChartOlderState _chartOlderState;
		private string _imagesShown="";

		///<summary>READS-ASOF: until when what is shown is known to be right, for the line across the main window; null while nothing is, or the module is read from the database.</summary>
		public ApiShownAsOf? ShownAsOf => IsReadThroughApi ? _apiScreenChart?.ShownAsOf : null;

		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Clinical);

		///<summary>Somebody was chosen, and the answer is on its way: there is nobody yet to work on. The grids and toolbars raise nothing then (HeldCommands).</summary>
		public bool IsHoldingCommands => IsReadThroughApi && Pd?.Patient==null && _apiScreenChart?.Question!=null;

		///<summary>Around what a handler saves: the answer of a save brings the module. Null, which does nothing, while the module is read from the database.</summary>
		private ApiSaveScope? SavesOfChart() {
			return ApiSaveScope.For(_apiScreenChart?.Saved);
		}

		///<summary>Something that the module shows is saved without the API: no event says that it changed.</summary>
		private static bool IsAnySavedPastApi() {
			return !ProceduresArea.IsOn() || !AppointmentCalls.IsOn() || !ClinicalCalls.IsOn() || !TreatPlanCalls.IsOn() || PatientCalls.IsDirect() || !InsuranceCalls.IsOn() || !ImagesCalls.IsOn()
				|| !TaskCalls.IsOn();
		}

		#region Asking
		///<summary>ModuleSelected. For the patient that is shown it costs no call unless something changed.</summary>
		private void ChartAsk(long patNum,bool isClinicRefresh) {
			ApiScreen<ChartModuleQuestion,ChartModuleData> apiScreen=GetChartScreen();
			_isClinicRefreshDue|=isClinicRefresh;
			if(patNum==0) {
				ChartClear();
				ChartAfterDraw(patNum);
				return;
			}
			SetBoxesOfChartView(ChartViews.GetDeepCopy().Count>0);//they are part of the question, and of a chart view only when it is drawn otherwise
			if(apiScreen.Question?.PatNum!=patNum || apiScreen.IsOfAnotherSignIn) {
				ChartForget();//nothing works on the patient before any more, though the drawing stays for a moment
				_isAfterAsked=false;
				_actionPopups=null;
			}
			else {
				UpdateTreatmentNote(_treatmentNoteShown?.IsRefused==true ? EnumNoteSave.Unasked : EnumNoteSave.BoxLeft);//said once: nobody left the box
			}
			bool isAsked=_isAfterAsked;
			_isAfterAsked=true;
			_countDrawsAtAsk=_countChartDraws;
			if(!ChartPut(GetChartQuestion(patNum),IsAnySavedPastApi()) && !isAsked) {
				apiScreen.WhenShown(ChartAfter);
			}
		}

		///<summary>After a change in the module (a box, a view, a tab) and after a save: no call while the question is the same and nothing changed.</summary>
		private void ChartLook(bool isAnew=false) {
			if(!IsReadThroughApi || _isDrawingAnswer || _isAfterAsked || _apiScreenChart?.Question==null || IsPatientNull()) {
				return;
			}
			ChartPut(GetChartQuestion(Pd.PatNum),isAnew || IsAnySavedPastApi());
		}

		///<summary>For the Refresh of the notice line.</summary>
		public void RefreshChartAnew() {
			if(IsReadThroughApi && _apiScreenChart?.Question is ChartModuleQuestion chartModuleQuestion) {
				ChartPut(GetChartQuestion(chartModuleQuestion.PatNum),isAnew:true);
			}
		}

		///<summary>Whether it is another question than before. What waits for the answer to the one before then waits for this one.</summary>
		private bool ChartPut(ChartModuleQuestion chartModuleQuestion,bool isAnew) {
			ApiScreen<ChartModuleQuestion,ChartModuleData> apiScreen=GetChartScreen();
			bool isOther=!chartModuleQuestion.Equals(apiScreen.Question) || apiScreen.IsOfAnotherSignIn;
			apiScreen.Ask(chartModuleQuestion,isAnew);
			if(!isOther) {
				return false;
			}
			if(_isAfterAsked) {
				apiScreen.WhenShown(ChartAfter);
			}
			if(_actionPopups!=null) {
				apiScreen.WhenShown(ChartShowPopups);
			}
			return true;
		}

		private ChartModuleQuestion GetChartQuestion(long patNum) {
			ChartModuleParts parts=ChartModuleQuestion.GetPartsShown(checkTreatPlans.Checked && GetIsTPChartingAvailable(),checkShowOrtho.Checked,panelImages.Visible);
			return new ChartModuleQuestion(patNum,parts,checkAudit.Checked,checkCommSuperFamily.Checked && PrefC.GetBool(PrefName.ShowFeatureSuperfamilies) && !UsingEcwTight())
				.WithPartsOf(_apiScreenChart?.Question);
		}

		private ApiScreen<ChartModuleQuestion,ChartModuleData> GetChartScreen() {
			if(_apiScreenChart==null) {
				_=Handle;//BeginInvoke needs it
				_screenNoticePanel=new ScreenNoticePanel(LayoutManager,GetChartNoticeBounds);
				LayoutManager.Add(_screenNoticePanel,this);
				_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,ChartInvoke,ChartNoticeShow,Lan.g(this,"Loading..."));
				_apiScreenChart=new ApiScreen<ChartModuleQuestion,ChartModuleData>(new ApiScreenSurroundings { ActionInvoke=ChartInvoke },"The Chart module",(x,y) => new ChartModuleData(x,y),
					x => ChartDraw(x,isOlderDone:false),ChartStateChanged);
				SizeChanged+=(sender,e) => ChartNoticeLayout();
				Disposed+=(sender,e) => {
					Application.Idle-=Chart_ApplicationIdle;
					_cancellationTokenSourceOlder?.Cancel();
					_apiScreenChart.Dispose();
					_screenLoadNotice.Dispose();
				};
			}
			return _apiScreenChart;
		}

		private void ChartInvoke(Action action) {
			BeginInvoke(action);
		}

		///<summary>Nothing of a patient is held any more. What was typed for them is saved first.</summary>
		private void ChartForget() {
			RefreshModuleData(0,true);
			_chartModuleData=null;
			_chartModuleDataHeld=null;
			_isAfterHeld=false;
			_patFolder="";
			_listProcedures=null;
			_listProceduresTPs=null;
			_cancellationTokenSourceOlder?.Cancel();
			_chartOlderState=ChartOlderState.AllHere;
			_chartOlderReads.Forget();
		}

		///<summary>No patient.</summary>
		private void ChartClear() {
			ChartLeave();
			ChartDrawWhole();
		}

		///<summary>The module is left: the next time is an opening again, of whomever.</summary>
		private void ChartLeave() {
			ChartForget();
			_apiScreenChart?.Leave();
			_isAfterAsked=false;
			_isErxDue=false;
			_actionPopups=null;
			_screenLoadNotice?.Tell(ScreenLoadState.Shown);
		}

		///<summary>With every column, for a window or a command that shows, changes, prints or sends the patient: what the module shows can be without the birth date, and with a masked Social Security
		///number. Out of the family, which the same click nearly always needs too: one question (CLICKS).</summary>
		private Patient GetPatientWhole() {
			return IsReadThroughApi && Pd.Patient!=null ? GetFamilyWhole().GetPatient(Pd.PatNum)??Pd.Patient : Pd.Patient!;
		}

		private Family GetFamilyWhole() {
			return IsReadThroughApi && Pd.Patient!=null ? Patients.GetFamily(Pd.PatNum) : Pd.Family;
		}

		private static bool IsProcEditRead => ProcedureReads.IsOn();

		///<summary>For Edit Procedure, which reads its procedure itself and needs the histories only for the window of an estimate: they are worked out then, of the patient shown now.</summary>
		private Func<(List<ClaimProcHist> listClaimProcHists,List<ClaimProcHist> listClaimProcHistsLoop)> GetClaimProcHistsLater(long procNum,bool isByPriority=false) {
			long patNum=Pd.PatNum;
			List<Benefit> listBenefits=Pd.ListBenefits;
			List<PatPlan> listPatPlans=Pd.ListPatPlans;
			List<InsPlan> listInsPlans=Pd.ListInsPlans;
			List<InsSub> listInsSubs=Pd.ListInsSubs;
			return () => {
				List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
				if(procNum>0) {//a new one comes after none
					List<Procedure> listProcedures=Procedures.Refresh(patNum);
					if(isByPriority) {
						listProcedures=Procedures.GetListTPandTPi(listProcedures).ToList();
					}
					else {//GetTpForPats without what payment plans have of other patients: their estimates are not in the list below
						listProcedures=listProcedures.FindAll(x => x.ProcStatus==ProcStat.TP);
						listProcedures.Sort(ProcedureLogic.CompareProcedures);
					}
					List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForTP(patNum);
					listClaimProcHistsLoop=FormProcEdit.GetHistsLoop(procNum,listProcedures,listClaimProcs);
				}
				return (ClaimProcs.GetPatientData(patNum,listBenefits,listPatPlans,listInsPlans,listInsSubs),listClaimProcHistsLoop);
			};
		}

		///<summary>The coverage of a procedure that is not stored yet, as the module has it.</summary>
		private ProcEdit.LoadData? GetLoadDataForNew() {
			if(!IsReadThroughApi) {
				return null;
			}
			return new ProcEdit.LoadData { ListPatPlans=Pd.ListPatPlans.ToList(),ListInsSubs=Pd.ListInsSubs.ToList(),ListInsPlans=Pd.ListInsPlans.ToList(),ListBenefits=Pd.ListBenefits.ToList(),ListClaims=new List<Claim>(),
				ListClaimProcsForProc=new List<ClaimProc>(),ListRefAttaches=new List<RefAttach>(),ListPaySplitsForProc=new List<PaySplit>(),ListPaymentsForProc=new List<Payment>(),ArrAdjustments=Array.Empty<Adjustment>() };
		}

		///<summary>Edit Procedure beside the program or over it, read by itself: the module asks nothing before. False: it stays as it was.</summary>
		private bool OpenProcEditRead(Procedure procedure) {
			if(PatientWindowsOpen!=null) {
				long patNumShown=Pd.PatNum;
				FormProcEdit? formProcEditBeside=null;
				BesideProgramWindows.ShowProcEdit(PatientWindowsOpen,FindForm(),procedure,Pd.Patient,Pd.Family,formProcEditPrepare => {
					formProcEditBeside=formProcEditPrepare;
					formProcEditPrepare.FuncGetClaimProcHists=GetClaimProcHistsLater(procedure.ProcNum);
					Plugins.HookAddCode(this,"ContrChart.gridProg_CellDoubleClick_proc",procedure,formProcEditPrepare);
				},isSaved => {
					Plugins.HookAddCode(this,"ContrChart.gridProg_CellDoubleClick_proc2",procedure,formProcEditBeside);
					RefreshIfShowing(patNumShown,isSaved);
				},listToothInitials:Pd.ListToothInitials);
				return false;
			}
			using FormProcEdit formProcEdit=new FormProcEdit(procedure,Pd.Patient,Pd.Family,listToothInitials:Pd.ListToothInitials);
			formProcEdit.FuncGetClaimProcHists=GetClaimProcHistsLater(procedure.ProcNum);
			Plugins.HookAddCode(this,"ContrChart.gridProg_CellDoubleClick_proc",procedure,formProcEdit);
			if(!formProcEdit.IsDisposed) {//by the hook
				formProcEdit.ShowDialog();
			}
			Plugins.HookAddCode(this,"ContrChart.gridProg_CellDoubleClick_proc2",procedure,formProcEdit);
			return formProcEdit.DialogResult==DialogResult.OK;
		}

		///<summary>Where the patient's files are; "" when it cannot be used. In the background it is found with the pictures.</summary>
		private string GetPatFolder() {
			if(IsReadThroughApi && string.IsNullOrEmpty(_patFolder) && !IsPatientNull() && IsFolderUsed()) {
				_patFolder="";
				ODException.SwallowAnyException(() => {
					_patFolder=ImageStore.GetPatientFolder(Pd.Patient,ImageStore.GetPreferredAtoZpath());
				});
			}
			return _patFolder;
		}

		private static bool IsFolderUsed() {
			return PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ || CloudStorage.IsCloudStorage;
		}
		#endregion Asking

		#region Showing
		///<summary>A window is open over the program, or somebody types in a note's row and nobody asked for another drawing.</summary>
		private bool IsChartHeld() {
			return (_noteInRow!=null && !_isAfterAsked) || (FindForm() is Form form && form.IsHandleCreated && !IsWindowEnabled(form.Handle));
		}

		///<summary>An answer. isOlderDone: the same one, now that its older rows are here.</summary>
		private void ChartDraw(ChartModuleData chartModuleData,bool isOlderDone) {
			if(IsChartHeld()) {
				_chartModuleDataHeld=chartModuleData;
				_isOlderDoneOfHeld=isOlderDone;
				ChartWaitUntilFree();
				return;
			}
			_chartModuleDataHeld=null;
			bool isWhole=_isAfterAsked || _chartModuleData==null;
			chartModuleData=_chartOlderReads.WithKept(chartModuleData);
			chartModuleData.FillInto(Pd);
			_chartModuleData=chartModuleData;
			_countChartDraws++;
			_isShownDeleted=Pd.Patient.PatStatus==PatientStatus.Deleted;
			if(_isShownDeleted) {
				ChartForget();
				ChartDrawWhole();
				return;
			}
			_listProcButtonQuicks=chartModuleData.ListProcButtonQuicks.ToList();
			_listProcedures=null;//read when a command needs them
			_listProceduresTPs=null;
			_chartOlderState=chartModuleData.DateNotesNext==null ? ChartOlderState.AllHere : ChartOlderState.Coming;
			ChartMakeRows();
			if(isWhole) {
				ChartDrawWhole();
			}
			else {
				ChartRedraw();
			}
			if(!isOlderDone) {
				ChartReadOlder(chartModuleData.Question);
			}
		}

		///<summary>The rows of the progress notes, as the boxes are now.</summary>
		private void ChartMakeRows() {
			if(_chartModuleData==null || IsPatientNull()) {
				return;
			}
			Pd.TableProgNotes=_chartModuleData.MakeProgNotes(GetChartModuleComponents());
		}

		///<summary>As ModuleSelected draws it.</summary>
		private void ChartDrawWhole() {
			bool isDrawingAnswer=_isDrawingAnswer;
			_isDrawingAnswer=true;
			long patNumPrevious=_patNumPrevious;
			bool isClinicRefresh=_isClinicRefreshDue;
			_isClinicRefreshDue=false;
			Drawing_Pause();
			try {
				RefreshModuleScreen(isClinicRefresh);
				LayoutControls();
				if(patNumPrevious!=Pd.PatNum && gridProg.VScrollVisible) {
					gridProg.ScrollToEnd();
				}
			}
			finally {
				Drawing_Resume();
				_isDrawingAnswer=isDrawingAnswer;
			}
		}

		///<summary>What changed somewhere, or with a save: what is selected or typed stays, and the entry of treatment is not reset.</summary>
		private void ChartRedraw() {
			List<long> listProcNumsPlan=gridTpProcs.SelectedTags<ProcTP>().Select(x => x.ProcNumOrig).ToList();
			int indexPriority=listPriorities.SelectedIndex;
			List<long> listAptNumsBefore=_listAptNumsSelected;
			_isDrawingAnswer=true;
			_isRedrawLight=true;
			Drawing_Pause();
			try {
				if(textSearch.Text!="") {
					_listDataRowsSearchResults=null;
					SearchProgNotes();
				}
				else {
					FillProgNotes(retainToothSelection:true,isRefreshData:false);
				}
				for(int i=0;i<gridTpProcs.ListGridRows.Count;i++) {
					if(gridTpProcs.ListGridRows[i].Tag is ProcTP procTP && listProcNumsPlan.Contains(procTP.ProcNumOrig)) {
						gridTpProcs.SetSelected(i,true);
					}
				}
				if(indexPriority>=0 && indexPriority<listPriorities.Items.Count) {
					listPriorities.SelectedIndex=indexPriority;
				}
				_listAptNumsSelected=gridPlanned.SelectedTags<long>();
				FillPlanned();
				FillPtInfo(false);
				if(listButtonCats.SelectedIndex==0) {
					fillPanelQuickButtons(false);
				}
				if(_chartModuleData!.ImagesKey!=_imagesShown) {
					FillImages();
				}
				if(checkShowOrtho.Checked) {
					FillGridOrtho();
				}
			}
			finally {
				_listAptNumsSelected=listAptNumsBefore;
				_isRedrawLight=false;
				_isDrawingAnswer=false;
				Drawing_Resume();
			}
		}

		///<summary>What follows the drawing of a patient that was asked for.</summary>
		private void ChartAfter() {
			if(_chartModuleDataHeld!=null || IsChartHeld()) {
				_isAfterHeld=true;
				ChartWaitUntilFree();
				return;
			}
			long patNum=_apiScreenChart!.Question!.PatNum;
			if(_countDrawsAtAsk==_countChartDraws) {//nothing new came: what the setup says of the drawing may have changed all the same
				ChartDraw(_apiScreenChart.Shown!,isOlderDone:false);
			}
			_isAfterAsked=false;
			if(_isShownDeleted) {
				ChartPatientIsGone(patNum);
				return;
			}
			if(IsPatientNull() || Pd.PatNum!=patNum) {
				return;
			}
			ChartBringPlansInStep();
			ChartAfterDraw(patNum);
			if(_isErxDue) {
				_isErxDue=false;
				RefreshDoseSpotNotifications();
			}
		}

		///<summary>Of a patient or of nobody.</summary>
		private void ChartAfterDraw(long patNum) {
			ChartLetters_CheckOrphanedEdits();
			Observations_ModuleSelected();
			Plugins.HookAddCode(this,"ContrChart.ModuleSelected_end",patNum);
			ModuleRefreshed?.Invoke(this,Pd?.PatNum??0);//FB-2c
		}

		///<summary>Only while the treatment plans are shown: a save, whose answer brings the module when something was out of step.</summary>
		private void ChartBringPlansInStep() {
			if(!checkTreatPlans.Checked || !_chartModuleData!.Question.Has(ChartModuleParts.TreatPlans)) {//they stay in the question after they were hidden
				return;
			}
			using ApiSaveScope? apiSaveScope=SavesOfChart();
			AuditTreatPlans(Pd.PatNum,GetTreatPlanType(Pd.PatNum));
			if(!TreatPlanCalls.IsOn()) {
				ChartLook();//no answer of a save brings what was changed
			}
		}

		private void ChartWaitUntilFree() {
			if(!_isWaitingForIdle) {
				_isWaitingForIdle=true;
				Application.Idle+=Chart_ApplicationIdle;
			}
		}

		private void Chart_ApplicationIdle(object? sender,EventArgs e) {
			if(IsChartHeld()) {
				return;
			}
			Application.Idle-=Chart_ApplicationIdle;
			_isWaitingForIdle=false;
			if(_chartModuleDataHeld!=null) {
				ChartDraw(_chartModuleDataHeld,_isOlderDoneOfHeld);
			}
			if(_isAfterHeld) {
				_isAfterHeld=false;
				ChartAfter();
			}
		}

		private void ChartPatientIsGone(long patNum) {
			MsgBox.Show("Selected patient has been deleted by another workstation.");
			PatientL.RemoveFromMenu(patNum);
			ChartShowNobody();
		}

		private void ChartShowNobody() {
			GlobalFormOpenDental.PatientSelected(new Patient(),false);
			ModuleSelected(0);
		}

		private void ChartStateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			long patNum=_apiScreenChart!.Question!.PatNum;
			if(screenLoadState==ScreenLoadState.Loading && _chartModuleData?.Question.PatNum==patNum) {
				return;//more of the patient who is shown: the module goes on working meanwhile
			}
			string text="";
			if(screenLoadState==ScreenLoadState.Failed) {
				ApiException? apiException=exception as ApiException;
				if(apiException?.Status==404 || apiException?.Code=="patient_archived") {//for this user there is no such patient
					bool isGone=apiException.Status==404;
					ChartInvoke(() => {
						if(_apiScreenChart.Question?.PatNum!=patNum) {
							return;
						}
						if(isGone) {
							ChartPatientIsGone(patNum);
							return;
						}
						ChartShowNobody();
					});
					return;
				}
				text=Lan.g(this,"The chart cannot be shown now.")+"\r\n"+ApiException.GetNoticeText(apiException)+"\r\n\r\n"
					+Lan.g(this,"Open PMS keeps trying. The chart shows here as soon as there is an answer.");
			}
			_screenLoadNotice!.Tell(screenLoadState,text);
		}

		private void ChartNoticeShow(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			if(screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed) {
				if(_chartModuleData!=null) {
					ChartForget();
				}
				ChartDrawWhole();//nothing of the patient before stays, and no button works
			}
			_screenNoticePanel!.SetNotice(screenLoadNoticeKind,text);
		}

		///<summary>While the answer is on its way in the usual time everything is covered, and stays as it was; afterwards the toolbar shows, with its buttons off.</summary>
		private Rectangle GetChartNoticeBounds(ScreenLoadNoticeKind screenLoadNoticeKind) {
			int top=screenLoadNoticeKind==ScreenLoadNoticeKind.Waiting ? 0 : ToolBarMain.Bottom;
			return new Rectangle(0,top,Width,Math.Max(0,Height-top));
		}

		private void ChartNoticeLayout() {
			_screenNoticePanel?.Place();
		}

		///<summary>The treatment notes: when nobody asked for the drawing, what is typed and the cursor stay.</summary>
		private void ChartKeepTreatmentNote() {
			_treatmentNoteShown=new TreatmentNoteShown(Pd.PatientNote);
			if(textTreatmentNotes.Text==(Pd.PatientNote.Treatment??"")) {
				return;
			}
			int start=textTreatmentNotes.SelectionStart;
			textTreatmentNotes.Text=Pd.PatientNote.Treatment;
			textTreatmentNotes.Select(Math.Min(start,textTreatmentNotes.Text.Length),0);
			IsTreatmentNoteChanged=false;
		}
		#endregion Showing

		#region Older rows
		///<summary>The rows from before those of the first answer, behind the module that shows already. Until they are here the list's title says so; without an answer they are asked for again.</summary>
		private async void ChartReadOlder(ChartModuleQuestion chartModuleQuestion) {
			_cancellationTokenSourceOlder?.Cancel();
			ChartModuleData? chartModuleData=_apiScreenChart?.Shown;
			if(chartModuleData==null || chartModuleData.DateNotesNext==null) {
				return;
			}
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			_cancellationTokenSourceOlder=cancellationTokenSource;
			CancellationToken cancellationToken=cancellationTokenSource.Token;
			try {
				while(!cancellationToken.IsCancellationRequested) {
					int countRead=_chartOlderReads.CountRead;
					bool isRead=false;
					try {
						await System.Threading.Tasks.Task.Run(() => _chartOlderReads.ReadAllAsync(chartModuleData,cancellationToken),cancellationToken);
						isRead=true;
					}
					catch(ApiException ex) when(!cancellationToken.IsCancellationRequested) {
						ApiLog.Write("The Chart module: older rows were not read: "+ex.ToLogLine());
					}
					if(cancellationToken.IsCancellationRequested || IsDisposed || !ReferenceEquals(_apiScreenChart?.Shown,chartModuleData)) {
						return;
					}
					if(isRead) {
						if(countRead!=_chartOlderReads.CountRead || _chartOlderState!=ChartOlderState.AllHere) {
							ChartDraw(chartModuleData,isOlderDone:true);
						}
						return;
					}
					if(_chartOlderState==ChartOlderState.Coming) {
						_chartOlderState=ChartOlderState.NotNow;
						gridProg.Title=GetProgNotesTitle();
						gridProg.Invalidate();
					}
					await System.Threading.Tasks.Task.Delay(_timeSpanOlderAgain,cancellationToken);
				}
			}
			catch(OperationCanceledException) {
				//another answer, another patient
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The Chart module: older rows were not shown: "+ex.GetType().Name);
			}
			finally {
				if(_cancellationTokenSourceOlder==cancellationTokenSource) {
					_cancellationTokenSourceOlder=null;
				}
			}
		}

		///<summary>The view's name, and that older rows are not here yet: a search or a printout is without them.</summary>
		private string GetProgNotesTitle() {
			string title=gridChartViews.ListGridRows.Count==0 || _chartViewDisplay==null ? Lan.g("TableProg","Progress Notes") : _chartViewDisplay.Description;
			if(IsReadThroughApi && _chartOlderState==ChartOlderState.Coming) {
				title+=" "+Lan.g(this,"(older entries are being loaded)");
			}
			else if(IsReadThroughApi && _chartOlderState==ChartOlderState.NotNow) {
				title+=" "+Lan.g(this,"(older entries cannot be loaded now)");
			}
			return title;
		}

		///<summary>Before a printout or anything else that must have every row. False when the user does not want it without them.</summary>
		private bool IsChartComplete() {
			if(!IsReadThroughApi || _chartOlderState==ChartOlderState.AllHere) {
				return true;
			}
			return MsgBox.Show(this,MsgBoxButtons.OKCancel,"The oldest progress notes are not loaded yet. Go on without them?");
		}
		#endregion Older rows

		#region For the main window
		///<summary>Whether the pop-ups of the patient come with this module, which is on the screen: the main window then need not ask for them.</summary>
		public bool IsBringingPopups(long patNum) {
			return IsReadThroughApi && Visible && _apiScreenChart?.Question?.PatNum==patNum;
		}

		///<summary>Once the patient is shown. Not at all when another is chosen first.</summary>
		public void WhenPopupsHere(Action<List<Popup>> action) {
			_actionPopups=action;
			_apiScreenChart!.WhenShown(ChartShowPopups);
		}

		private void ChartShowPopups() {
			Action<List<Popup>>? action=_actionPopups;
			_actionPopups=null;
			action?.Invoke(_apiScreenChart!.Shown!.ListPopups.ToList());
		}
		#endregion For the main window

		#region For the drawing and the menus
		///<summary>For Delete: what came with the Chart, when the procedures are deleted through the API. deleteProcedures checks each again as it is now, with what an appointment needs (required_procedure, last_on_appointment), so nothing is asked before.</summary>
		private PatientData GetPdForDelete() {
			return IsReadThroughApi && ProceduresArea.IsOn() && _chartModuleData!=null ? _chartModuleData.Facts : Pd;
		}

		///<summary>For a menu that only shows, greys or hides: the facts that came with the answer. Before something is done, it is read.</summary>
		private PatientData GetPdForMenu(bool isCheckDb,bool isSilent) {
			return IsReadThroughApi && isSilent && !isCheckDb && _chartModuleData!=null ? _chartModuleData.Facts : Pd;
		}

		///<summary>After a save of the marks of the teeth or of the ortho hardware: read again, or they come with the answer of the save.</summary>
		private void RefreshMarks(EnumPdTable enumPdTable) {
			if(!IsReadThroughApi) {
				Pd.ClearAndFill(enumPdTable);
				return;
			}
			ChartLook();
		}

		private void FillOrthoChartRows() {
			if(!IsReadThroughApi) {
				Pd.ClearAndFill(EnumPdTable.OrthoChart);
				return;
			}
			Pd.ListOrthoCharts??=new List<OrthoChart>();//until they are here
			Pd.ListOrthoChartRows??=new List<OrthoChartRow>();
			ChartLook();
		}

		private string GetCarrierNameShown(long planNum) {
			return IsReadThroughApi ? _chartModuleData!.CarrierNames.GetValueOrDefault(planNum,"") : InsPlans.GetCarrierName(planNum,Pd.ListInsPlans);
		}

		///<summary>What the Scheduling column says; "" without a release, and from the database, where it is asked for afterwards.</summary>
		private string GetReleaseLine(long aptNum) {
			return _chartModuleData!=null && _chartModuleData.DictReleaseTexts.TryGetValue(aptNum,out string? line) ? Lan.g(this,line) : "";
		}

		///<summary>The planned appointments in their new order, before the answer of the save is here. Refused, they stand as before.</summary>
		private void OrderPlannedRows(bool isSaved) {
			if(!isSaved) {
				_chartModuleData?.FillInto(Pd);
				ChartMakeRows();
				return;
			}
			System.Data.DataTable table=_tablePlannedAll.Clone();
			foreach(System.Data.DataRow dataRow in _tablePlannedAll.Select().OrderBy(x => PIn.Int(x["ItemOrder"].ToString()))) {
				table.ImportRow(dataRow);
			}
			Pd.TablePlannedAppts=table;
		}

		#region What a command asks of the rows that are shown
		//Without another question: the module follows what others save, and the API checks a save again.

		private List<Procedure> GetProceduresShown() {
			return _chartModuleData?.Facts.ListProcedures??new List<Procedure>();
		}

		///<summary>All of the patient's that are not deleted: while older rows are still on their way, those shown are not all.</summary>
		private List<Procedure> GetProceduresWhole() {
			return IsReadThroughApi && _chartModuleData is { DateNotesNext:null } ? GetProceduresShown() : Procedures.Refresh(Pd.PatNum).FindAll(x => x.ProcStatus!=ProcStat.D);
		}

		private Procedure? GetProcedureShown(long procNum) {
			return IsReadThroughApi ? GetProceduresShown().Find(x => x.ProcNum==procNum) : Procedures.GetOneProc(procNum,false);
		}

		///<summary>Read through the API: whether it is on a claim or a preauthorization, no more.</summary>
		private List<ClaimProc> GetClaimProcsOfRow(long procNum) {
			return IsReadThroughApi ? (_chartModuleData?.Facts.ListClaimProcs??new List<ClaimProc>()).FindAll(x => x.ProcNum==procNum) : ClaimProcs.RefreshForProc(procNum);
		}

		private List<Procedure> GetProceduresOfAppointment(long aptNum,bool isPlanned) {
			return IsReadThroughApi ? GetProceduresWhole().FindAll(x => (isPlanned ? x.PlannedAptNum : x.AptNum)==aptNum) : Procedures.GetProcsForSingle(aptNum,isPlanned);
		}

		///<summary>A deleted procedure too, which the audit view shows.</summary>
		private long GetClinicNumOfRow(long procNum) {
			return IsReadThroughApi ? _chartModuleData?.ListRows.FirstOrDefault(x => x.Row.Procedure!=null && x.Row.ObjectNum==procNum)?.Row.ClinicNum??0 : Procedures.GetClinicNum(procNum);
		}

		private List<Appointment> GetAppointmentsToday(long patNum) {
			return IsReadThroughApi && patNum==Pd.PatNum ? (Pd.ListAppointments??new List<Appointment>()).FindAll(x => x.AptDateTime.Date==DateTime.Today && !x.AptStatus.In(ApptStatus.UnschedList,ApptStatus.Broken))
				: Appointments.GetTodaysApptsForPat(patNum);
		}

		private bool WillBeMissing(string toothNum) {
			return IsReadThroughApi ? Procedures.WillBeMissing(toothNum,Pd.ListToothInitials,GetProceduresWhole()) : Procedures.WillBeMissing(toothNum,Pd.PatNum);
		}

		///<summary>For AuditPlans, which does not need it where the API brings the treatment plans in step.</summary>
		private static TreatPlanType GetTreatPlanType(long patNum) {
			return !TreatPlanCalls.IsOn() && DiscountPlanSubs.HasDiscountPlan(patNum) ? TreatPlanType.Discount : TreatPlanType.Insurance;
		}
		#endregion What a command asks of the rows that are shown

		///<summary>For a menu: the laboratory procedures on this one (Canada).</summary>
		private List<long> GetLabProcNums(long procNum,bool isSilent) {
			return (IsReadThroughApi && isSilent && _chartModuleData!=null ? _chartModuleData.Facts.ListProcedures.FindAll(x => x.ProcNumLab==procNum) : Procedures.GetCanadianLabFees(procNum))
				.Select(x => x.ProcNum).ToList();
		}

		private bool IsInProcess(long procNum) {
			return IsReadThroughApi ? _chartModuleData!=null && _chartModuleData.SetProcNumsInProcess.Contains(procNum) : ProcMultiVisits.IsProcInProcess(procNum);
		}

		private Sheet? GetSheetForMenu(long sheetNum,bool isCheckDb) {
			return IsReadThroughApi && !isCheckDb && _chartModuleData!=null ? _chartModuleData.GetSheetFacts(sheetNum) : Sheets.GetSheet(sheetNum);
		}

		///<summary>With all their columns, for a command.</summary>
		private void FillTreatPlanProcedures() {
			_listProcedures??=Procedures.Refresh(Pd.PatNum);
			_listProceduresTPs??=Procedures.GetListTPandTPi(_listProcedures);//sorted by priority, then toothnum
		}

		private void TakeTreatPlans() {
			_listTreatPlans=(_chartModuleData?.ListTreatPlans??new List<ChartTreatPlan>()).Select(x => x.TreatPlan.Copy()).ToList();//the module hangs its rows on them
		}

		private List<TreatPlanAttach> GetTreatPlanAttaches() {
			return IsReadThroughApi ? (_chartModuleData?.ListTreatPlans??new List<ChartTreatPlan>()).SelectMany(x => x.ListTreatPlanAttaches).ToList() : TreatPlanAttaches.GetAllForPatNum(Pd.PatNum);
		}

		private List<Procedure> GetProceduresOnPlan(List<long> listProcNums) {
			if(!IsReadThroughApi) {
				return Procedures.GetManyProc(listProcNums,false);
			}
			HashSet<long> hashSetProcNums=listProcNums.ToHashSet();
			return _chartModuleData==null ? new List<Procedure>() : _chartModuleData.Facts.ListProcedures.FindAll(x => hashSetProcNums.Contains(x.ProcNum));
		}

		private string GetSurfOnPlan(Procedure procedure) {
			return IsReadThroughApi ? ProcLingualClassVs.SurfToDisplay(procedure,_chartModuleData!=null && _chartModuleData.SetProcNumsLingualClassV.Contains(procedure.ProcNum))
				: ProcLingualClassVs.SurfToDisplay(procedure);//LINGUAL-V: L5 and B5
		}
		#endregion For the drawing and the menus
	}
}
