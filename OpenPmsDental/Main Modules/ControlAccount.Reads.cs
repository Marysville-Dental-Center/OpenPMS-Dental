// READS-RD6 (docs/port-notes/READS-RD6.md, part 1; docs/specs/api-reads.md, section 15): the Account module read through the OpenPMS API: one question for everything it shows, asked for in the background
// (AccountModuleScreen). The module says whose account it shows and draws what comes; it never waits. A long account shows its newest entries at once, and the older ones are put before them. What changes
// anywhere comes by itself, and what is saved here comes with the save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDental {
	public partial class ControlAccount:IHoldsCommands {
		///<summary>What makes a row of the account, or of the communication log, the same row after a refresh.</summary>
		private static readonly string[] _arrayColumnsOfAccountRow=new[] { "PatNum","date","ProcNum","AdjNum","PayNum","ClaimNum","ClaimPaymentNum","StatementNum","PayPlanNum","PayPlanChargeNum" };
		private static readonly string[] _arrayColumnsOfCommRow=new[] { "CommlogNum","EmailMessageNum","FormPatNum","SheetNum" };
		///<summary>Null until the first patient is asked for, and for good while the module is read from the database.</summary>
		private AccountModuleScreen? _apiScreenAccount;
		///<summary>What the grids show. Null while they show nothing, and for good while the module is read from the database.</summary>
		private AccountModuleData? _accountModuleData;
		private ScreenLoadNotice? _screenLoadNotice;
		private ScreenNoticePanel? _screenNoticePanel;
		///<summary>What follows the drawing waits for it already.</summary>
		private bool _isAfterAsked;
		private bool _isAccountDrawing;
		private int _countAccountDraws;
		///<summary>Chosen in this module and not yet in the main window: a row of its list is no whole patient, so the account is loaded first.</summary>
		private long _patNumToSelect;
		///<summary>The answer is that of a deleted chart: nothing of it is drawn.</summary>
		private bool _isShownDeleted;
		///<summary>What came while a dialog was open over the module.</summary>
		private readonly Queue<Action> _queueAfterDialog=new Queue<Action>();
		private Timer? _timerAfterDialog;
		///<summary>Set while an answer is drawn for the patient who is shown already: what somebody is typing in a note stays.</summary>
		private bool _isTypedNoteKept;
		///<summary>What the rows of each of the lists stand for that somebody may be at work in.</summary>
		private readonly Dictionary<GridOD,List<string>> _dictRowKeys=new Dictionary<GridOD,List<string>>();
		private string? _titleAccount;
		private string? _titleComm;

		///<summary>READS-ASOF: until when what is shown is known to be right, for the line across the main window; null while nothing is, or the module is read from the database.</summary>
		public ApiShownAsOf? ShownAsOf => IsReadThroughApi ? _apiScreenAccount?.ShownAsOf : null;

		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Ledger);

		///<summary>READS-BILLING: what a new statement needs beside itself (its first day, its e-mail) comes from the API.</summary>
		private static bool IsStatementReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Statements) && StatementRunL.IsApiWay();

		///<summary>Whether changes made on other computers come by themselves, so that a signal of them says nothing new.</summary>
		public bool IsFollowingApi => IsReadThroughApi && !AccountModuleReads.IsSavedPastApi();

		///<summary>Somebody was chosen, and the answer is on its way: there is nobody yet to work on. The grids and toolbars raise nothing then (HeldCommands).</summary>
		public bool IsHoldingCommands => IsReadThroughApi && _patient==null && _apiScreenAccount?.Question!=null;

		///<summary>Around what a handler saves: the answer of a save brings the module. Null, which does nothing, while the module is read from the database.</summary>
		private ApiSaveScope? SavesOfAccount() {
			return ApiSaveScope.For(_apiScreenAccount?.Saved);
		}

		#region Asking
		///<summary>ModuleSelected. For what is shown it costs no call unless something changed; isAnew asks in any case.</summary>
		private void AccountAsk(long patNum,bool isSelectingFamily,bool isAnew=false) {
			AccountModuleScreen accountModuleScreen=GetAccountScreen();
			Cursor=Cursors.Default;//what waited for the older entries is given up when another account is asked for
			if(_patNumToSelect!=patNum) {
				_patNumToSelect=0;
			}
			if(patNum==0) {
				AccountClear();
				AccountSelectedEnd(patNum,isSelectingFamily);
				return;
			}
			UpdateUrgFinNote(EnumNoteSave.BoxReplaced);
			UpdateFinNote(EnumNoteSave.BoxReplaced);
			LoadServiceDateViewUserSettings();
			AccountModuleQuestion accountModuleQuestion=MakeQuestion(patNum,isSelectingFamily);
			if(!accountModuleQuestion.Equals(accountModuleScreen.Question) || accountModuleScreen.IsOfAnotherSignIn) {
				if(_patient?.PatNum!=patNum || accountModuleScreen.IsOfAnotherSignIn) {
					AccountLeavePatient();//nothing works on the patient before any more, though the drawing stays for a moment
				}
				_isAfterAsked=false;
			}
			accountModuleScreen.Ask(accountModuleQuestion,isAnew || AccountModuleReads.IsSavedPastApi());
			if(_isAfterAsked) {
				return;
			}
			_isAfterAsked=true;
			int countDraws=_countAccountDraws;
			accountModuleScreen.WhenShown(() => AccountAfter(countDraws,isSelectingFamily));
		}

		///<summary>For the module's Refresh and that of the notice line. isSelectingFamily null: as it is shown.</summary>
		public void RefreshAccountAnew(bool? isSelectingFamily=null) {
			if(IsReadThroughApi && _apiScreenAccount?.Question is AccountModuleQuestion accountModuleQuestion) {
				AccountAsk(accountModuleQuestion.PatNum,isSelectingFamily??accountModuleQuestion.IsFamily,isAnew:true);
			}
		}

		///<summary>By what the module shows now, and what it is set to show.</summary>
		private AccountModuleQuestion MakeQuestion(long patNum,bool isSelectingFamily) {
			GetDateRange(out DateTime dateFrom,out DateTime dateTo);
			AccountModuleParts accountModuleParts=AccountModuleParts.CommLog | AccountModuleParts.Insurance | AccountModuleParts.HiddenSplits | AccountModuleParts.PatFields | AccountModuleParts.PopUps;
			if(checkShowDetail.Checked) {
				accountModuleParts|=AccountModuleParts.Breakdown;
			}
			if(PrefC.GetBool(PrefName.OrthoEnabled) || OrthoCases.HasOrthoCasesEnabled()) {
				accountModuleParts|=AccountModuleParts.Ortho;
			}
			if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				accountModuleParts|=AccountModuleParts.SuperFamily;
			}
			if(DisplayFields.GetForCategory(DisplayFieldCategory.AccountModule).Exists(x => x.InternalName=="Signed")) {
				accountModuleParts|=AccountModuleParts.Signatures;
			}
			bool isServiceDateViewHere=_accountModuleData!=null && _accountModuleData.Question.PatNum==patNum && _accountModuleData.Question.Has(AccountModuleParts.ServiceDateView);
			if(_isServiceDateView || isServiceDateViewHere) {//once looked at, it stays with the account: changing between the views costs one call, not one each time
				accountModuleParts|=AccountModuleParts.ServiceDateView;
			}
			return new AccountModuleQuestion(patNum,isSelectingFamily,dateFrom,dateTo) { Parts=accountModuleParts };
		}

		private AccountModuleScreen GetAccountScreen() {
			if(_apiScreenAccount==null) {
				_=Handle;//BeginInvoke needs it
				_screenNoticePanel=new ScreenNoticePanel(LayoutManager,GetNoticeBounds);
				LayoutManager.Add(_screenNoticePanel,this);
				_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => BeginInvoke(x),AccountNoticeShow,Lan.g(this,"Loading..."));
				_apiScreenAccount=new AccountModuleScreen(new ApiScreenSurroundings { ActionInvoke=AccountInvoke },AccountDraw,AccountDrawOlder,AccountStateChanged);
				_timerAfterDialog=new Timer { Interval=100 };
				_timerAfterDialog.Tick+=(sender,e) => RunAfterDialog();
				Disposed+=(sender,e) => {
					_apiScreenAccount.Dispose();
					_screenLoadNotice.Dispose();
					_timerAfterDialog.Dispose();
				};
			}
			return _apiScreenAccount;
		}

		///<summary>No patient.</summary>
		private void AccountClear() {
			_apiScreenAccount?.Leave();
			_queueAfterDialog.Clear();
			_isAfterAsked=false;
			_screenLoadNotice?.Tell(ScreenLoadState.Shown);
			AccountLeavePatient();
			RefreshModuleScreen(false);
		}

		///<summary>Nothing of the patient stays where a command or the mouse could still find it.</summary>
		private void AccountLeavePatient() {
			RefreshModuleData(0,false);
			_accountModuleData=null;
			FillSummary();
			gridAutoOrtho.BeginUpdate();
			gridAutoOrtho.ListGridRows.Clear();
			gridAutoOrtho.EndUpdate();
		}

		///<summary>Somebody chosen in this module's list: shown here, and then told to the main window.</summary>
		private void SelectPatientHere(long patNum,bool isSelectingFamily) {
			_patNumToSelect=patNum;
			ModuleSelected(patNum,isSelectingFamily);
		}

		///<summary>With every column, for a window that shows, changes or compares the patient: what the module shows can be without the birth date, and with a masked Social Security number. Out of the family, which the same click nearly always needs too: one question (CLICKS).</summary>
		private Patient GetPatientWhole(Patient patient) {
			return _accountModuleData!=null && patient!=null ? GetFamilyWhole().GetPatient(patient.PatNum)??Patients.GetPat(patient.PatNum)??patient : patient!;
		}

		///<summary>READS-BILLING: a window that opens from here takes what this module has, when it was read through the API.</summary>
		private void SetReads(FormRepeatChargeEdit formRepeatChargeEdit) {
			if(_accountModuleData!=null) {
				formRepeatChargeEdit.PatientOfAccount=_patient;
				formRepeatChargeEdit.ListRepeatChargesOfAccount=_repeatChargeArray;
			}
		}

		private void SetReads(FormStatementOptions formStatementOptions) {
			if(_accountModuleData!=null) {
				formStatementOptions.FamilyOfAccount=_family;
			}
		}

		private Family GetFamilyWhole() {
			return _accountModuleData!=null ? Patients.GetFamily(_patient.PatNum) : _family;
		}

		///<summary>For the window of a procedure, which works out estimates with it. The account itself does not need it, so it is read when such a window opens.</summary>
		private List<ClaimProcHist> GetClaimProcHists() {
			if(_accountModuleData==null) {
				return _loadData.HistList;
			}
			return GetClaimProcHists(_patient.PatNum,_loadData);
		}

		private static List<ClaimProcHist> GetClaimProcHists(long patNum,AccountModules.LoadData loadData) {
			List<Benefit> listBenefits=Benefits.Refresh(loadData.ListPatPlans,loadData.ListInsSubs);
			return ClaimProcs.GetHistList(patNum,listBenefits,loadData.ListPatPlans,loadData.ListInsPlans,DateTime.Today,loadData.ListInsSubs);
		}

		///<summary>What Edit Procedure gets of a procedure in the account: the patient, and what was used of the benefits before it. A window that reads the procedure itself (READS-CHART) needs that only for the window of an
		///estimate, so it is read then, of the patient shown now, and reads the whole patient when it needs one.</summary>
		private Action<FormProcEdit> PrepareProcEdit(Patient patientOfProcedure,out Patient patient,out Family family) {
			patient=ProcedureReads.IsOn() ? patientOfProcedure : GetPatientWhole(patientOfProcedure);
			family=ProcedureReads.IsOn() ? _family : GetFamilyWhole();
			if(!ProcedureReads.IsOn() || _accountModuleData==null) {
				List<ClaimProcHist> listClaimProcHists=GetClaimProcHists();
				return formProcEdit => {
					formProcEdit.ListClaimProcHists=listClaimProcHists;
					formProcEdit.ListClaimProcHistsLoop=new List<ClaimProcHist>();
				};
			}
			long patNum=_patient.PatNum;
			AccountModules.LoadData loadData=_loadData;
			return formProcEdit => formProcEdit.FuncGetClaimProcHists=() => (GetClaimProcHists(patNum,loadData),new List<ClaimProcHist>());
		}

		private bool HasDebondProcedure(long orthoCaseNum) {
			if(_accountModuleData==null) {
				return OrthoProcLinks.GetByType(orthoCaseNum,OrthoProcType.Debond)!=null;
			}
			_accountModuleData.GetOrthoCases(out List<OrthoProcLink> listOrthoProcLinks,out _);
			return listOrthoProcLinks.Exists(x => x.OrthoCaseNum==orthoCaseNum && x.ProcLinkType==OrthoProcType.Debond);
		}

		///<summary>Whether one of these procedures of the account belongs to an ortho case. The module's answer says it of the patient; the procedures of somebody else in the family are looked up in what that
		///patient owes. False when that cannot be read, which is said.</summary>
		private bool TryGetOrthoLinked(List<long> listProcNums,out bool isAnyLinked) {
			isAnyLinked=false;
			if(_accountModuleData==null) {
				isAnyLinked=OrthoProcLinks.GetManyForProcs(listProcNums).Count>0;
				return true;
			}
			if(_accountModuleData.Question.Has(AccountModuleParts.Ortho)) {
				_accountModuleData.GetOrthoCases(out List<OrthoProcLink> listOrthoProcLinks,out _);
				isAnyLinked=listOrthoProcLinks.Exists(x => listProcNums.Contains(x.ProcNum));
			}
			if(isAnyLinked) {
				return true;
			}
			List<long> listPatNums=_dataSetMain.Tables["account"]!.Rows.Cast<DataRow>().Where(x => listProcNums.Contains(PIn.Long(x["ProcNum"].ToString()))).Select(x => PIn.Long(x["PatNum"].ToString())).Distinct()
				.Where(x => x!=_patient.PatNum || !_accountModuleData.Question.Has(AccountModuleParts.Ortho)).ToList();
			bool isLinked=false;
			bool isRead=listPatNums.Count==0 || LedgerL.TrySave(this,() => isLinked=listPatNums.Exists(x => {
				AccountChargeRows accountChargeRows=AccountChargeRows.Read(AccountChargeRows.AskPatient(x,isPlanned:false,isInsuranceOverpaid:false));
				return listProcNums.Exists(accountChargeRows.IsOrthoLinked);
			}));
			isAnyLinked=isLinked;
			return isRead;
		}

		///<summary>For an action that means the whole account when no row is selected: false when it can go on now. True when older entries are still on their way: the action runs again once they are here, and
		///the caller returns.</summary>
		private bool RunAfterOlderEntries(Action action) {
			if(_accountModuleData==null || !_accountModuleData.IsOlderLeft || gridAccount.SelectedIndices.Length>0) {
				return false;
			}
			Cursor=Cursors.AppStarting;
			_apiScreenAccount!.WhenAllHere(() => {
				Cursor=Cursors.Default;
				action();
			});
			return true;
		}
		#endregion Asking

		#region Showing
		///<summary>To the window's thread. While a dialog is open over the module, what is drawn already stays as it is: the command that opened the dialog goes on afterwards with the rows it began with.</summary>
		private void AccountInvoke(Action action) {
			BeginInvoke(() => {
				if(_queueAfterDialog.Count>0 || (_apiScreenAccount?.State==ScreenLoadState.Shown && IsUnderDialog())) {
					_queueAfterDialog.Enqueue(action);
					_timerAfterDialog!.Start();
					return;
				}
				action();
			});
		}

		private void RunAfterDialog() {
			while(_queueAfterDialog.Count>0 && !IsUnderDialog()) {
				_queueAfterDialog.Dequeue()();
			}
			if(_queueAfterDialog.Count==0) {
				_timerAfterDialog!.Stop();
			}
		}

		///<summary>A dialog, or a message, turns off the window it is over.</summary>
		private bool IsUnderDialog() {
			Form? form=FindForm();
			return form!=null && form.IsHandleCreated && !IsWindowEnabled(form.Handle);
		}

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool IsWindowEnabled(IntPtr hWnd);

		///<summary>An answer. It must not save or wait.</summary>
		private void AccountDraw(AccountModuleData accountModuleData) {
			bool isByItself=!_isAfterAsked && _patient!=null && _accountModuleData!=null && _accountModuleData.Question.Equals(accountModuleData.Question);
			List<(GridOD gridOD,GridPlace gridPlace)> listPlaces=isByItself ? TakePlaces() : new List<(GridOD,GridPlace)>();
			_countAccountDraws++;
			_isAccountDrawing=true;
			try {
				_isTypedNoteKept=_patient!=null && _patient.PatNum==accountModuleData.Question.PatNum;
				_accountModuleData=accountModuleData;
				TakeLoadData(accountModuleData.LoadData,accountModuleData.Question.PatNum,accountModuleData.Question.IsFamily);
				_isShownDeleted=_patient!.PatStatus==PatientStatus.Deleted;
				if(_isShownDeleted) {
					AccountLeavePatient();
				}
				SetOlderTitles();
				RefreshModuleScreen(accountModuleData.Question.IsFamily);
			}
			finally {
				_isAccountDrawing=false;
				_isTypedNoteKept=false;
			}
			RestorePlaces(listPlaces);
		}

		///<summary>The older entries, and the older rows of the communication log, are put before those that are shown.</summary>
		private void AccountDrawOlder(AccountModuleData accountModuleData) {
			if(_accountModuleData!=accountModuleData || _patient==null) {
				return;
			}
			List<(GridOD gridOD,GridPlace gridPlace)> listPlaces=TakePlaces();
			SetOlderTitles();
			FillMain();
			FillComm();
			RestorePlaces(listPlaces);
		}

		private void SetOlderTitles() {
			_titleAccount??=gridAccount.Title;
			_titleComm??=gridComm.Title;
			string older=" ("+Lan.g(this,"older entries are being loaded")+")";
			gridAccount.Title=_titleAccount+(_accountModuleData?.DateEntriesNext.Year>1880 ? older : "");
			gridComm.Title=_titleComm+(_accountModuleData?.DateCommLogNext.Year>1880 ? older : "");
		}

		///<summary>Of the lists in which somebody may be at work while a change made elsewhere arrives.</summary>
		private List<(GridOD gridOD,GridPlace gridPlace)> TakePlaces() {
			return new[] { gridAccount,gridComm,gridServiceDateView }.Select(x => (x,new GridPlace(x,_dictRowKeys.GetValueOrDefault(x)??new List<string>()))).ToList();
		}

		private void RestorePlaces(List<(GridOD gridOD,GridPlace gridPlace)> listPlaces) {
			foreach((GridOD gridOD,GridPlace gridPlace) in listPlaces) {
				gridPlace.Restore(gridOD,_dictRowKeys.GetValueOrDefault(gridOD)??new List<string>());
			}
		}

		///<summary>What the rows of a list stand for, which was filled just now.</summary>
		private void NoteRowKeys(GridOD gridOD) {
			if(_accountModuleData==null || _patient==null) {
				_dictRowKeys.Remove(gridOD);
				return;
			}
			if(gridOD==gridServiceDateView) {
				_dictRowKeys[gridOD]=_listServiceDateViewRows.Select(GetRowKey).ToList();
				return;
			}
			if(gridOD==gridComm) {
				DataTable tableComm=_dataSetMain.Tables["Commlog"]!;
				_dictRowKeys[gridOD]=gridOD.ListGridRows.Select(x => GetRowKey(tableComm.Rows[(int)x.Tag],_arrayColumnsOfCommRow)).ToList();
				return;
			}
			_dictRowKeys[gridOD]=_dataSetMain.Tables["account"]!.Rows.Cast<DataRow>().Select(x => GetRowKey(x,_arrayColumnsOfAccountRow)).ToList();
		}

		private static string GetRowKey(DataRow dataRow,string[] arrayColumns) {
			return string.Join("|",arrayColumns.Select(x => dataRow[x].ToString()));
		}

		private static string GetRowKey(ServiceDateViewRow serviceDateViewRow) {
			return string.Join("|",serviceDateViewRow.RowKind,serviceDateViewRow.TranType,serviceDateViewRow.GetPriKey(),serviceDateViewRow.ParentNum,serviceDateViewRow.ProcNum);
		}

		///<summary>What follows the drawing of an account that was asked for. countDraws: of when it was asked for.</summary>
		private void AccountAfter(int countDraws,bool isSelectingFamily) {
			long patNum=_apiScreenAccount!.Question!.PatNum;
			if(countDraws==_countAccountDraws) {//nothing new came: what the setup says of the drawing may have changed all the same
				AccountDraw(_apiScreenAccount.Shown!);
			}
			_isAfterAsked=false;
			if(_isShownDeleted) {
				AccountPatientIsGone(patNum);
				return;
			}
			if(_patNumToSelect==patNum) {
				_patNumToSelect=0;
				GlobalFormOpenDental.PatientSelected(_patient,false);
			}
			if(_patient==null || _patient.PatNum!=patNum) {
				return;//what follows a choice of patient (automation, a pop-up) brought another
			}
			ShowProceduresNotComplete(_accountModuleData!.GetProceduresNotComplete());
			AccountSelectedEnd(patNum,isSelectingFamily);
		}

		private void AccountPatientIsGone(long patNum) {
			MsgBox.Show("Selected patient has been deleted by another workstation.");
			PatientL.RemoveFromMenu(patNum);
			ShowNobody();
		}

		private void ShowNobody() {
			GlobalFormOpenDental.PatientSelected(new Patient(),false);
			ModuleSelected(0);
		}

		private void AccountStateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			string text="";
			if(screenLoadState==ScreenLoadState.Failed) {
				ApiException? apiException=exception as ApiException;
				long patNum=_apiScreenAccount!.Question!.PatNum;
				if(apiException?.Status==404 || apiException?.Code=="patient_archived") {//for this user there is no such patient
					bool isGone=apiException.Status==404;
					AccountInvoke(() => {
						if(_apiScreenAccount.Question?.PatNum!=patNum) {
							return;
						}
						if(isGone) {
							AccountPatientIsGone(patNum);
							return;
						}
						ShowNobody();
					});
					return;
				}
				text=Lan.g(this,"The account cannot be shown now.")+"\r\n"+(apiException?.Message??Lan.g(this,"The answer of the OpenPMS API cannot be used."))+"\r\n\r\n"
					+Lan.g(this,"Open PMS keeps trying. The account shows here as soon as there is an answer.");
			}
			_screenLoadNotice!.Tell(screenLoadState,text);
		}

		private void AccountNoticeShow(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			if(screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed) {//nothing of what was shown before stays, and no button works
				AccountLeavePatient();
				RefreshModuleScreen(false);
			}
			_screenNoticePanel!.SetNotice(screenLoadNoticeKind,text);
		}

		///<summary>While the answer is on its way in the usual time everything is covered, and stays as it was; afterwards the toolbar shows, with its buttons off.</summary>
		private Rectangle GetNoticeBounds(ScreenLoadNoticeKind screenLoadNoticeKind) {
			int top=screenLoadNoticeKind==ScreenLoadNoticeKind.Waiting ? 0 : ToolBarMain.Bottom;
			return new Rectangle(0,top,Width,Math.Max(0,Height-top));
		}

		///<summary>The module's size changed.</summary>
		private void AccountNoticeLayout() {
			_screenNoticePanel?.Place();
		}

		///<summary>The two notes. A typed one that is not saved yet stays, with the text it began from: saving it then finds a colleague's change, as it would have without the drawing.</summary>
		private void FillNotesRead() {
			if(_isTypedNoteKept && IsUrgFinNoteChanged) {
				_family.ListPats[0].FamFinUrgNote=_famUrgFinNoteOnLoad;
			}
			else {
				FillNote(textUrgFinNote,_family.ListPats[0].FamFinUrgNote,isAtEnd:false);
				_famUrgFinNoteOnLoad=_family.ListPats[0].FamFinUrgNote;
				IsUrgFinNoteChanged=false;
			}
			if(_isTypedNoteKept && IsFinNoteChanged) {
				_patientNote.FamFinancial=_famFinNoteOnLoad;
			}
			else {
				FillNote(textFinNote,_patientNote.FamFinancial,isAtEnd:true);
				_famFinNoteOnLoad=_patientNote.FamFinancial;
				IsFinNoteChanged=false;
			}
			textUrgFinNote.ReadOnly=false;
			textFinNote.ReadOnly=false;
		}

		private void FillNote(ODtextBox textBox,string text,bool isAtEnd) {
			if(_isTypedNoteKept && textBox.Text==text) {
				return;//the cursor stays where it is
			}
			textBox.Text=text;
			if(!textBox.Focused) {//see FillMisc
				textBox.SelectionStart=isAtEnd ? textBox.Text.Length : 0;
				textBox.ScrollToCaret();
			}
		}
		#endregion Showing

		#region For the main window
		///<summary>Whether the pop-ups of the patient come with this module, which is on the screen: the main window then need not ask for them.</summary>
		public bool IsBringingPopups(long patNum) {
			return IsReadThroughApi && Visible && _apiScreenAccount?.Question?.PatNum==patNum;
		}

		///<summary>Once the patient is shown. Not at all when another is chosen first.</summary>
		public void WhenPopupsHere(Action<List<Popup>> action) {
			_apiScreenAccount!.WhenShown(() => action(_apiScreenAccount.Shown!.PopUps!.ToList()));
		}
		#endregion For the main window
	}
}
