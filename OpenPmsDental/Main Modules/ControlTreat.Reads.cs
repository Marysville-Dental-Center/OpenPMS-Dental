// READS-TP (docs/port-notes/READS-TP.md, part 1): the Treatment Plan module with its patient read through the OpenPMS API: one question for everything it shows, asked for in the background (ApiScreen). The module says
// whom it shows, as of which day, and draws what comes; it never waits. A click on a plan, on a "Show" box or on the Sort tab asks nothing. What changes anywhere comes by itself, and what is saved here comes with the save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace OpenPmsDental {
	public partial class ControlTreat:IHoldsCommands {
		///<summary>Null until the first patient is asked for, and for good while the module is read from the database.</summary>
		private ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData>? _apiScreenTreat;
		private ScreenLoadNotice? _screenLoadNotice;
		private ScreenNoticePanel? _screenNoticePanel;
		///<summary>What is drawn. Null for nobody, and when the module is read from the database.</summary>
		private TreatPlanModuleData? _treatPlanModuleData;
		///<summary>What follows the drawing waits for it already.</summary>
		private bool _isAfterAsked;
		private int _countTreatDraws;
		///<summary>The plan whose rows are asked for by themselves, since an answer left them out; 0 for none.</summary>
		private long _treatPlanNumRows;
		///<summary>What the user has on the screen while the same patient is drawn again; null for another.</summary>
		private TreatView? _treatViewKept;
		///<summary>The answer is that of a deleted chart: nothing of it is drawn.</summary>
		private bool _isShownDeleted;
		///<summary>Tried for the patient shown, and not in step since: not tried again at each refresh.</summary>
		private bool _isInStepTried;
		///<summary>BringInStep's save is on its way: what is shown changes with its answer.</summary>
		private bool _isBeingBroughtInStep;

		///<summary>READS-ASOF: until when what is shown is known to be right, for the line across the main window; null while nothing is, or the module is read from the database.</summary>
		public ApiShownAsOf? ShownAsOf => IsReadThroughApi ? _apiScreenTreat?.ShownAsOf : null;

		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.TreatmentPlans);

		///<summary>What stays when the same patient is drawn again.</summary>
		private sealed class TreatView {
			public long TreatPlanNum;
			public bool IsInsShown;
			public bool IsDiscountShown;
			///<summary>Null: nothing typed that is not saved.</summary>
			public string? NoteTyped;
			///<summary>TYPED-TEXT: the plan's note as it was when the typing began: the save still asks about what somebody else has entered since.</summary>
			public string NoteBegun="";
			public string Heading="";
			public int NoteSelectionStart;
		}

		///<summary>Somebody was chosen, and the answer is on its way: there is nobody yet to work on. The grids and toolbars raise nothing then (HeldCommands).</summary>
		public bool IsHoldingCommands => _isBeingBroughtInStep || (IsReadThroughApi && PatientCur==null && _apiScreenTreat?.Question!=null);

		///<summary>Around what a handler saves: the answer of a save brings the module. Null, which does nothing, while the module is read from the database.</summary>
		private ApiSaveScope? SavesOfTreat() {
			return ApiSaveScope.For(_apiScreenTreat?.Saved);
		}

		#region Asking
		///<summary>ModuleSelected. For the patient that is shown it costs no call unless something changed; isAnew asks in any case.</summary>
		private void TreatAsk(long patNum,bool isAnew=false) {
			ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData> apiScreen=GetTreatScreen();
			if(patNum==0) {
				TreatClear();
				ModuleSelectedEnd(patNum);
				return;
			}
			if(apiScreen.Question?.PatNum!=patNum || apiScreen.IsOfAnotherSignIn) {
				ClearModuleData();//saves the note; then nothing works on the patient before any more, though the drawing stays for a moment
				_treatPlanNumRows=0;
				_isInStepTried=false;
			}
			else {
				PredetRefreshModuleData(patNum);//PREDET-2
				UpdateTPNoteIfNeeded();
			}
			TreatPlanModuleQuestion treatPlanModuleQuestion=new TreatPlanModuleQuestion(patNum,dateTimeTP.Value,_treatPlanNumRows);
			if(!treatPlanModuleQuestion.Equals(apiScreen.Question) || apiScreen.IsOfAnotherSignIn) {
				_isAfterAsked=false;//what waited for the question before is dropped with it
			}
			//Saved past the API, nothing says that something changed.
			apiScreen.Ask(treatPlanModuleQuestion,isAnew || !TreatPlanCalls.IsOn() || !ProceduresArea.IsOn() || !InsuranceCalls.IsOn());
			if(_isAfterAsked) {
				return;
			}
			_isAfterAsked=true;
			int countDraws=_countTreatDraws;
			apiScreen.WhenShown(() => TreatAfter(countDraws));
		}

		///<summary>For the Refresh of the notice line, and the button beside the date.</summary>
		public void RefreshTreatAnew() {
			if(IsReadThroughApi && _apiScreenTreat?.Question is TreatPlanModuleQuestion treatPlanModuleQuestion) {
				TreatAsk(treatPlanModuleQuestion.PatNum,isAnew:true);
			}
		}

		///<summary>The date box was left. The day that is shown already costs no call.</summary>
		private void TreatDateLeave() {
			if(_apiScreenTreat?.Question is TreatPlanModuleQuestion treatPlanModuleQuestion
				&& !new TreatPlanModuleQuestion(treatPlanModuleQuestion.PatNum,dateTimeTP.Value,_treatPlanNumRows).Equals(treatPlanModuleQuestion))
			{
				TreatAsk(treatPlanModuleQuestion.PatNum);
			}
		}

		///<summary>Shows the module as it is now, and then does what needs it so: selects the plan and the rows again.</summary>
		private void ModuleSelectedThen(Action action) {
			ModuleSelected(PatientCur.PatNum);
			if(!IsReadThroughApi) {
				action();
				return;
			}
			_apiScreenTreat!.WhenShown(action);
		}

		///<summary>The rows of the selected plan, when the answer left them out: they are asked for by themselves.</summary>
		private void TreatAskRowsLeftOut() {
			if(PatientCur==null || _treatPlanModuleData==null || gridPlans.SelectedIndices.Length==0 || _apiScreenTreat?.Question==null) {
				return;
			}
			long treatPlanNum=_listTreatPlans[gridPlans.SelectedIndices[0]].TreatPlanNum;
			if(!_treatPlanModuleData.IsLeftOut(treatPlanNum) || _treatPlanNumRows==treatPlanNum) {//or the answer that was asked for has them neither
				return;
			}
			_treatPlanNumRows=treatPlanNum;
			TreatAsk(PatientCur.PatNum);
			_apiScreenTreat.WhenShown(PlanClicked);//the boxes by what this plan has
		}

		private ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData> GetTreatScreen() {
			if(_apiScreenTreat==null) {
				_=Handle;//BeginInvoke needs it
				_screenNoticePanel=new ScreenNoticePanel(LayoutManager,GetNoticeBounds);
				LayoutManager.Add(_screenNoticePanel,this);
				_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,TreatInvoke,TreatNoticeShow,Lan.g(this,"Loading..."));
				_apiScreenTreat=new ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData>(new ApiScreenSurroundings { ActionInvoke=TreatInvoke },"The Treatment Plan module",
					(x,y) => new TreatPlanModuleData(x,y),TreatDraw,TreatStateChanged);
				Resize+=(sender,e) => TreatNoticeLayout();
				Disposed+=(sender,e) => {
					_apiScreenTreat.Dispose();
					_screenLoadNotice.Dispose();
				};
			}
			return _apiScreenTreat;
		}

		private void TreatInvoke(Action action) {
			BeginInvoke(action);
		}

		///<summary>No patient.</summary>
		private void TreatClear() {
			_apiScreenTreat?.Leave();
			_isAfterAsked=false;
			_screenLoadNotice?.Tell(ScreenLoadState.Shown);
			ClearModuleData();
			_tpModuleData=null;
			RefreshModuleScreen(false);
		}

		///<summary>With every column, for a window that shows, changes or compares the patient: what the module has can be without the birth date, and with a masked Social Security number.</summary>
		private Patient GetPatientWhole() {
			return IsReadThroughApi ? Patients.GetPat(PatientCur.PatNum)??PatientCur : PatientCur;
		}

		///<summary>The patient and the family with every column, for a window or a paper that needs no more of them.</summary>
		private void ReadWholePatient() {
			if(!IsReadThroughApi) {
				return;
			}
			_family=Patients.GetFamily(PatientCur.PatNum);
			PatientCur=_family.GetPatient(PatientCur.PatNum)??PatientCur;
		}

		///<summary>Puts whole rows in the place of those that only show, before a window or a save that works on them. The module is read again afterwards.</summary>
		private void ReadWhole() {
			if(!IsReadThroughApi) {
				return;
			}
			TPModuleData tpModuleData=TreatmentPlanModules.GetPatientAndCoverage(PatientCur.PatNum,dateTimeTP.Value);
			_family=tpModuleData.Fam;
			PatientCur=tpModuleData.Pat??PatientCur;
			_listPatPlans=tpModuleData.PatPlanList;
			_listInsSubs=tpModuleData.SubList;
			_listInsPlans=tpModuleData.InsPlanList;
			_listBenefits=tpModuleData.BenefitList;
			_listSubstitutionLinks=tpModuleData.ListSubstLinks;
			_listClaimProcHists=tpModuleData.HistList;
			_listProcedures=Procedures.Refresh(PatientCur.PatNum);
			_listProceduresTP=Procedures.SortListByTreatPlanPriority(_listProcedures.FindAll(x => x.ProcStatus==ProcStat.TP || x.ProcStatus==ProcStat.TPi));
			_listClaimProcs=ClaimProcs.RefreshForTP(PatientCur.PatNum);
		}

		///<summary>What Edit Procedure gets of a procedure on the plan: the patient, and what was used of the benefits before it. A window that reads the procedure itself (READS-CHART) needs that only for the window of an
		///estimate, so it is read then, of the patient shown now, and nothing of the module changes with it.</summary>
		private Action<FormProcEdit> PrepareProcEdit(TreatPlan treatPlan,long procNum,out Patient patient,out Family family) {
			//If this is the active plan, only the planned procedures that are attached to it count
			List<ClaimProcHist> GetLoop(List<Procedure> listProceduresTP,List<ClaimProc> listClaimProcs,List<TreatPlanAttach> listTreatPlanAttaches) {
				return FormProcEdit.GetHistsLoop(procNum,listProceduresTP.Where(x => x.ProcNum==procNum || treatPlan.TPStatus!=TreatPlanStatus.Active
					|| listTreatPlanAttaches.Any(y => y.ProcNum==x.ProcNum && y.TreatPlanNum==treatPlan.TreatPlanNum)),listClaimProcs);
			}
			List<TreatPlanAttach> listTreatPlanAttachesShown=_loadActiveTPData.ListTreatPlanAttaches;
			if(!ProcedureReads.IsOn()) {
				ReadWhole();
				patient=PatientCur;
				family=_family;
				List<ClaimProcHist> listClaimProcHists=_listClaimProcHists;
				List<ClaimProcHist> listClaimProcHistsLoop=GetLoop(_listProceduresTP,_listClaimProcs,listTreatPlanAttachesShown);
				return formProcEdit => {
					formProcEdit.ListClaimProcHists=listClaimProcHists;
					formProcEdit.ListClaimProcHistsLoop=listClaimProcHistsLoop;
				};
			}
			long patNum=PatientCur.PatNum;
			DateTime dateTimeAsOf=dateTimeTP.Value;
			family=Patients.GetFamily(patNum);//the plan's answer has no family, and a masked birth date without the age
			patient=family.GetPatient(patNum)??PatientCur;
			return formProcEdit => formProcEdit.FuncGetClaimProcHists=() => {
				List<Procedure> listProceduresTP=Procedures.SortListByTreatPlanPriority(Procedures.Refresh(patNum).FindAll(x => x.ProcStatus==ProcStat.TP || x.ProcStatus==ProcStat.TPi));
				return (TreatmentPlanModules.GetPatientAndCoverage(patNum,dateTimeAsOf).HistList,GetLoop(listProceduresTP,ClaimProcs.RefreshForTP(patNum),listTreatPlanAttachesShown));
			};
		}
		#endregion Asking

		#region Showing
		///<summary>An answer. It must not save or wait.</summary>
		private void TreatDraw(TreatPlanModuleData treatPlanModuleData) {
			_countTreatDraws++;
			_treatViewKept=PatientCur?.PatNum==treatPlanModuleData.Question.PatNum ? GetView() : null;
			(HashSet<long> hashSetProcNums,HashSet<long> hashSetProcTPNums,int scrollValue)=GetRowsSelected();
			HashSet<long> hashSetClaimNums=PatientCur==null || _arrayListPreAuth==null ? new HashSet<long>()
				: gridPreAuth.SelectedIndices.Where(x => x<_arrayListPreAuth.Count).Select(x => ((Claim)_arrayListPreAuth[x]!).ClaimNum).ToHashSet();
			TakeTreatData(treatPlanModuleData);
			_isShownDeleted=PatientCur!.PatStatus==PatientStatus.Deleted;
			if(_isShownDeleted) {
				_treatViewKept=null;
				HasNoteChanged=false;
				ClearModuleData();
				RefreshModuleScreen(false);
				return;
			}
			TreatView? treatView=_treatViewKept;
			RefreshModuleScreen(false);
			_treatViewKept=null;
			if(treatView==null) {
				return;
			}
			SelectRows(hashSetProcNums,hashSetProcTPNums,scrollValue);
			for(int i=0;i<gridPreAuth.ListGridRows.Count;i++) {
				if(hashSetClaimNums.Contains(((Claim)_arrayListPreAuth![i]!).ClaimNum)) {
					gridPreAuth.SetSelected(i,true);
				}
			}
			KeepNoteTyped(treatView);
		}

		///<summary>What stays on the screen: the selected plan, the two boxes that the module checks by itself, a note being typed.</summary>
		private TreatView GetView() {
			TreatView treatView=new TreatView { IsInsShown=checkShowIns.Checked,IsDiscountShown=checkShowDiscount.Checked };
			if(_listTreatPlans!=null && gridPlans.SelectedIndices.Length>0 && gridPlans.SelectedIndices[0]<_listTreatPlans.Count) {
				treatView.TreatPlanNum=_listTreatPlans[gridPlans.SelectedIndices[0]].TreatPlanNum;
			}
			if(HasNoteChanged && !textNote.ReadOnly) {
				treatView.NoteTyped=textNote.Text;
				TreatPlan? treatPlan=_listTreatPlans?.Find(x => x.TreatPlanNum==treatView.TreatPlanNum);
				treatView.NoteBegun=treatPlan?.Note??"";
				treatView.Heading=treatPlan?.Heading??"";
				treatView.NoteSelectionStart=textNote.SelectionStart;
			}
			return treatView;
		}

		///<summary>For FillPlans: the plan that was selected, when the same patient is drawn again and the plan is still there; else the first, as always.</summary>
		private int GetIndexPlanToSelect() {
			return _treatViewKept==null ? 0 : Math.Max(0,_listTreatPlans.FindIndex(x => x.TreatPlanNum==_treatViewKept.TreatPlanNum));
		}

		///<summary>For RefreshModuleScreen, after the boxes were checked by rule: a drawing that nobody asked for leaves them as the user has them.</summary>
		private void KeepBoxes() {
			if(_treatViewKept!=null) {
				checkShowIns.Checked=_treatViewKept.IsInsShown;
				checkShowDiscount.Checked=_treatViewKept.IsDiscountShown;
			}
		}

		private void KeepNoteTyped(TreatView treatView) {
			if(treatView.NoteTyped==null) {
				return;
			}
			if(gridPlans.SelectedIndices.Length>0 && _listTreatPlans[gridPlans.SelectedIndices[0]].TreatPlanNum==treatView.TreatPlanNum && !textNote.ReadOnly) {
				_listTreatPlans[gridPlans.SelectedIndices[0]].Note=treatView.NoteBegun;
				textNote.Text=treatView.NoteTyped;
				textNote.SelectionStart=Math.Min(treatView.NoteSelectionStart,textNote.TextLength);
				HasNoteChanged=true;
				return;
			}
			string textNotSaved=Lan.g(this,"The treatment plan was signed or deleted by someone else, so this note was not saved:")+"\r\n"+PatientCur!.GetNameLF()+", "+treatView.Heading+"\r\n"+treatView.NoteTyped;
			TreatInvoke(() => PatientNoteL.Tell(textNotSaved));
		}

		private (HashSet<long> hashSetProcNums,HashSet<long> hashSetProcTPNums,int scrollValue) GetRowsSelected() {
			List<ProcTP> listProcTPs=gridMain.SelectedTags<ProcTP>().Where(x => x!=null).ToList();
			return (listProcTPs.Where(x => x.ProcTPNum==0).Select(x => x.ProcNumOrig).ToHashSet(),listProcTPs.Where(x => x.ProcTPNum!=0).Select(x => x.ProcTPNum).ToHashSet(),gridMain.ScrollValue);
		}

		private void SelectRows(HashSet<long> hashSetProcNums,HashSet<long> hashSetProcTPNums,int scrollValue) {
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				if(gridMain.ListGridRows[i].Tag is ProcTP procTP && (procTP.ProcTPNum==0 ? hashSetProcNums.Contains(procTP.ProcNumOrig) : hashSetProcTPNums.Contains(procTP.ProcTPNum))) {
					gridMain.SetSelected(i,true);
				}
			}
			gridMain.ScrollValue=scrollValue;
		}

		///<summary>RefreshModuleData from an answer.</summary>
		private void TakeTreatData(TreatPlanModuleData treatPlanModuleData) {
			_treatPlanModuleData=treatPlanModuleData;
			_tpModuleData=treatPlanModuleData.ModuleData;
			_family=null;//ReadWhole
			PatientCur=_tpModuleData.Pat;
			_listInsSubs=_tpModuleData.SubList;
			_listInsPlans=_tpModuleData.InsPlanList;
			_listSubstitutionLinks=null;//a row says it itself
			_listPatPlans=_tpModuleData.PatPlanList;
			_listBenefits=null;
			_listClaims=_tpModuleData.ClaimList;
			_listClaimProcHists=null;
			_listClaimProcs=null;
			_listProcedures=_tpModuleData.ListProcedures;
			_listTreatPlans=_tpModuleData.ListTreatPlans;
			_listProcTPs=_tpModuleData.ListProcTPs;
			_dictTreatPlanDeclines=treatPlanModuleData.DictDeclines;
			if(treatPlanModuleData.IsInStep) {
				_isInStepTried=false;
				TreatPlansL.ShowNotInStep(gridPlans,"");
			}
		}

		///<summary>LoadTP's rows of an active or inactive plan.</summary>
		private void TakeCurrentRows(TreatPlan treatPlan) {
			_listTpRowsMain=_treatPlanModuleData!.GetCurrentRows(treatPlan.TreatPlanNum,PrefC.IsTreatPlanSortByTooth,checkShowMaxDed.Checked,checkShowSubtotals.Checked,checkShowTotals.Checked,out _loadActiveTPData);
			AskRowsLater(treatPlan);
		}

		///<summary>LoadArchivedTP's rows of a saved plan.</summary>
		private void TakeSavedRows(TreatPlan treatPlan) {
			_listTpRowsMain=_treatPlanModuleData!.GetSavedRows(treatPlan,checkShowSubtotals.Checked,checkShowTotals.Checked);
			AskRowsLater(treatPlan);
		}

		private void AskRowsLater(TreatPlan treatPlan) {
			if(_treatPlanModuleData!.IsLeftOut(treatPlan.TreatPlanNum)) {
				_listTpRowsMain.Clear();//no total of nothing
				TreatInvoke(TreatAskRowsLeftOut);
			}
		}

		///<summary>FillSummary's boxes, from the figures of the answer.</summary>
		private void TreatFillSummary() {
			if(_tpModuleData.DiscountPlanSub!=null) {
				userControlIndDis.Visible=true;
				userControlIndDis.ShowDiscountPlan(_tpModuleData.DiscountPlan,_treatPlanModuleData!.DiscountPlanUsed);
				return;
			}
			userControlFamIns.Visible=true;
			userControlIndIns.Visible=true;
			userControlFamIns.ShowCoverages(_treatPlanModuleData!.ListCoverages);
			userControlIndIns.ShowCoverages(_treatPlanModuleData.ListCoverages);
		}

		///<summary>What follows the drawing of a patient that was asked for. countDraws: of when it was asked for.</summary>
		private void TreatAfter(int countDraws) {
			_isAfterAsked=false;
			long patNum=_apiScreenTreat!.Question!.PatNum;
			if(countDraws==_countTreatDraws) {//nothing new came: what the setup says of the drawing may have changed all the same
				TreatDraw(_apiScreenTreat.Shown!);
			}
			if(_isShownDeleted) {
				PatientIsGone(patNum);
				return;
			}
			if(PatientCur==null || PatientCur.PatNum!=patNum) {
				return;
			}
			(bool isInsShown,bool isDiscountShown)=(checkShowIns.Checked,checkShowDiscount.Checked);
			if(_listTreatPlans.Count>0) {
				CheckBoxesByRule();
			}
			if(checkShowIns.Checked!=isInsShown || checkShowDiscount.Checked!=isDiscountShown) {
				TreatView treatView=GetView();
				(HashSet<long> hashSetProcNums,HashSet<long> hashSetProcTPNums,int scrollValue)=GetRowsSelected();
				FillMain();
				SelectRows(hashSetProcNums,hashSetProcTPNums,scrollValue);
				KeepNoteTyped(treatView);
			}
			ModuleSelectedEnd(patNum);
			BringInStep(patNum);
		}

		///<summary>The plans, or the stored estimates of the active one, are behind the procedures: they are stored once, behind the open screen, and the answer brings the module again. Only as of today, as ever.
		///CLICKS: the window does not wait for it; until the answer is there no command works on the rows before it (IsHoldingCommands).</summary>
		private async void BringInStep(long patNum) {
			TreatPlanModuleData? treatPlanModuleData=_apiScreenTreat?.Shown;
			if(treatPlanModuleData==null || treatPlanModuleData.IsInStep || treatPlanModuleData.Question.PatNum!=patNum || treatPlanModuleData.Question.DateAsOf!=null || _isInStepTried || !TreatPlanCalls.IsOn()) {
				return;
			}
			_isInStepTried=true;
			_isBeingBroughtInStep=true;
			try {
				string textNotInStep;
				try {
					using ApiSaveScope? apiSaveScope=SavesOfTreat();
					textNotInStep=await System.Threading.Tasks.Task.Run(() => TreatPlanSaves.Synchronize(patNum,isStoringEstimates:true));//it says what went wrong
				}
				finally {
					_isBeingBroughtInStep=false;
				}
				if(!IsDisposed && _apiScreenTreat?.Question?.PatNum==patNum) {
					TreatPlansL.ShowNotInStep(gridPlans,textNotInStep);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//nothing leaves an async void
				ApiLog.Write("Treatment Plan: the plans could not be brought in step: "+ex.GetType().Name);
			}
		}

		private void PatientIsGone(long patNum) {
			MsgBox.Show("Selected patient has been deleted by another workstation.");
			PatientL.RemoveFromMenu(patNum);
			ShowNobody();
		}

		private void ShowNobody() {
			GlobalFormOpenDental.PatientSelected(new Patient(),false);
			ModuleSelected(0);
		}

		private void TreatStateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			string text="";
			if(screenLoadState==ScreenLoadState.Failed) {
				ApiException? apiException=exception as ApiException;
				long patNum=_apiScreenTreat!.Question!.PatNum;
				if(apiException?.Status==404 && _treatPlanNumRows!=0) {//that plan is gone, not the patient
					TreatInvoke(() => {
						if(_apiScreenTreat.Question?.PatNum==patNum) {
							_treatPlanNumRows=0;
							TreatAsk(patNum);
						}
					});
					return;
				}
				if(apiException?.Status==404 || apiException?.Code=="patient_archived") {//for this user there is no such patient
					bool isGone=apiException.Status==404;
					TreatInvoke(() => {
						if(_apiScreenTreat.Question?.PatNum!=patNum) {
							return;
						}
						if(isGone) {
							PatientIsGone(patNum);
							return;
						}
						ShowNobody();
					});
					return;
				}
				text=Lan.g(this,"The treatment plans cannot be shown now.")+"\r\n"+ApiException.GetNoticeText(apiException)+"\r\n\r\n"
					+Lan.g(this,"Open PMS keeps trying. The treatment plans show here as soon as there is an answer.");
			}
			_screenLoadNotice!.Tell(screenLoadState,text);
		}

		private void TreatNoticeShow(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			if((screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed) && PatientCur==null) {
				RefreshModuleScreen(false);//nothing of the patient before stays, and no button works
			}
			_screenNoticePanel!.SetNotice(screenLoadNoticeKind,text);
		}

		///<summary>While the answer is on its way in the usual time everything is covered, and stays as it was; afterwards the toolbar shows.</summary>
		private Rectangle GetNoticeBounds(ScreenLoadNoticeKind screenLoadNoticeKind) {
			int top=screenLoadNoticeKind==ScreenLoadNoticeKind.Waiting ? 0 : ToolBarMain.Bottom;
			return new Rectangle(0,top,Width,Math.Max(0,Height-top));
		}

		private void TreatNoticeLayout() {
			_screenNoticePanel?.Place();
		}
		#endregion Showing

		#region For the main window
		///<summary>Whether the pop-ups of the patient come with this module, which is on the screen: the main window then need not ask for them.</summary>
		public bool IsBringingPopups(long patNum) {
			return IsReadThroughApi && Visible && _apiScreenTreat?.Question?.PatNum==patNum;
		}

		///<summary>Once the patient is shown. Not at all when another is chosen first.</summary>
		public void WhenPopupsHere(Action<List<Popup>> action) {
			_apiScreenTreat!.WhenShown(() => action(_apiScreenTreat.Shown!.PopUps!.ToList()));
		}
		#endregion For the main window
	}
}
