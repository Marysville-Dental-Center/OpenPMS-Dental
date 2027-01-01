using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public partial class FormOrthoChart:FormODBase {
		private PatField[] _patFieldArray;
		private DateTime _dateTimeFrom;
		private DateTime _dateTimeTo;
		private List<DisplayField> _listDisplayFieldsOrth;
		private Patient _patient;
		private PatientNote _patientNote;
		private List<string> _listDisplayFieldNames;
		///<summary>Set to true if any data changed within the grid.</summary>
		private bool _hasChanged;
		///<summary>Each item is a grid row.  Some rows can have all empty cells.  Rows include db cells as well as what the user has added and edited since loading. Rows are sorted by date and should be resorted whenever manipulated.</summary>
		private List<OrthoChartRow> _listOrthoChartRows;
		///<summary>True if there are any ortho display fields with the internal name of "Signature"</summary>
		private bool _showSigBox;
		///<summary>Keeps track of the column index of the Signature field if one is present.
		///This column index represents the the index of the grid that is displayed to the user, not the index within _tableOrtho.</summary>
		private int _sigColIdx=-1;
		///<summary>Keeps track of the column index within _tableOrtho of the Signature field if one is present.</summary>
		private int _sigTableOrthoColIdx=-1;
		///<summary>The index of the previously selected ortho chart row.  This is used to help save data.</summary>
		private int _prevRow;
		private bool _doesTopazNeedSave;
		private int _indexInitialTab;
		///<summary>Users can temporarily log in on this form.  Defaults to Security.CurUser.</summary>
		private Userod _userodCurUser=Security.CurUser;
		///<summary>MA-ROUTE-CHART: the rows as they were read, to send what changed through the OpenPMS API.</summary>
		private List<OrthoChartRow> _listOrthoChartRowsLoaded=new List<OrthoChartRow>();
		///<summary>TYPED-TEXT: whoever is signed in as the window opens. Values that were not saved are shown to nobody else.</summary>
		private readonly TypedTextOwner _typedTextOwner=new TypedTextOwner();
		///<summary>MA-ROUTE-CHART: the number of the last row added here and not saved yet: -1, -2, and so on.</summary>
		private long _orthoChartRowNumNew;
		///<summary>MA-ROUTE-CHART: who signs in this window since Change User, through the OpenPMS API. Signed out when it closes.</summary>
		private readonly ApiSigners _apiSigners;
		///<summary>UserNum that has locked this form. Should match database.</summary>
		private long _userNumLocked;
		///<summary>The userNum pulled from the db so that we only take action if it changes.</summary>
		private long _userNumLogging;
		///<summary>This instance of OD has an ortho lock.  _userNumLocked might still be current user on a different instance of OD.</summary>
		private bool _isLockedByMe;
		///<summary>True if user has been changed locally on this form. Used for signature box.</summary>
		private bool _changedUser;
		///<summary>True if user that opened the form does not have OrthoChartEditFull and OrthoChartEditUser permissions. Form is read only so ignore locking logic.</summary>
		private bool _isReadOnly;
		///<summary>What the signed-in user may do with rows of a date: Ortho Chart Edit (full), and Ortho Chart Edit (same user, signed). Whose row it is, and whether it is
		///signed, is asked of each row (CanEditRow).</summary>
		private Dictionary<DateTime,(bool isFull,bool isSameUser)> _dictPermissionsByDate=new Dictionary<DateTime,(bool isFull,bool isSameUser)>();

		public FormOrthoChart(Patient patient) : this(patient,0) {
		}

		///<summary>Opens this patient's ortho chart with a specific chart tab opened.  tabIndex correlates to the index of OrthoChartTabs.Listt.</summary>
		public FormOrthoChart(Patient patient,int tabIndex) {
			_patient=patient;
			_patStatusAtOpen=_patient.PatStatus;
			if(!IsReadThroughApi) {
				_patientNote=PatientNotes.Refresh(_patient.PatNum,_patient.Guarantor);
			}
			_prevRow=-1;
			InitializeComponent();
			InitializeLayoutManager();
			_indexInitialTab=tabIndex;
			_apiSigners=SignerL.Open(this);
			Lan.F(this);
		}

		private void FormOrthoChart_Load(object sender,EventArgs e) {
			//These two permissions require a date parameter. During setup, one can specifiy date or days or neither.
			//Date = Specified date and prior are not editable.
			//Days = Changes are allowed from ortho entry date + specified days.
			//Neither = Date is MinValue. (Clicked OK and didn't specify either Date or Days.) Permission is enabled and user group can edit any date.
			//We are only checking if these preference are enabled or not, not a date range. If these preferences are not enabled, this form is in read only mode.
			OrthoChartLogs.Log("FormOrthoChart_Load()",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
			DateTime dateTime=DateTime.Today.AddDays(GroupPermissions.NewerDaysMax);
			if(!Security.IsAuthorized(EnumPermType.OrthoChartEditFull,date:dateTime,suppressMessage:true)
				&& !Security.IsAuthorized(EnumPermType.OrthoChartEditUser,date:dateTime,suppressMessage:true)){
				OrthoChartLogs.Log("FormOrthoChart_Load(), security not authorized.",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
				butChangeUser.Enabled=false;
				butAdd.Enabled=false;
				butUseAutoNote.Enabled=false;
				butDelete.Enabled=false;
				labelLocked.Visible=false;
				buttonTakeControl.Visible=false;
				butSave.Enabled=false;
				gridPat.Enabled=false;
				gridOrtho.Enabled=false;
				gridMain.AllowSelection=false;
				_isReadOnly=true;
			}
			if(!IsReadThroughApi) {
				FillLockedInitial();
			}
			signatureBoxWrapper.SetAllowDigitalSig(true);
			_listOrthoChartTabs=OrthoChartTabs.GetDeepCopy(true);
			LayoutMenu();
			FillTabs();
			FillDisplayFields();
			if(Reads_Open()) {
				return;//Reads_Fill goes on
			}
			_listOrthoChartRows=OrthoChartRows.GetAllForPatient(_patient.PatNum);
			ShowRows();
		}

		///<summary>The rest of the opening, once the rows are there: today's row for who holds the chart, and all grids.</summary>
		private void ShowRows() {
			LogRefreshOrthoChartRowsInMemory();
			if(_isLockedByMe){//we will usually have control
				OrthoChartRow orthoChartRowToday=_listOrthoChartRows.FirstOrDefault(x=>x.DateTimeService.Date==DateTime.Today.Date);
				if(orthoChartRowToday==null
					|| !orthoChartRowToday.ListOrthoCharts.Any(x => _listDisplayFieldNames.Contains(x.FieldName)))//Orthocharts fieldnames are not showing
				{
					if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
						using ApiSaveScope apiSaveScope=Reads_BeginSaves();
						if(ClinicalL.TrySave(() => OrthoSaves.OpenDay(_patient.PatNum,_listDisplayFieldNames))) {
							if(IsReadThroughApi) {
								_isDayBegun=true;//the answer brings the row
							}
							else {
								_listOrthoChartRows=OrthoChartRows.GetAllForPatient(_patient.PatNum);
								OrthoSaves.MarkNewDay(_listOrthoChartRows,DateTime.Today);
							}
						}
					}
					else {
						OrthoChartRow orthoChartRow=new OrthoChartRow();
						orthoChartRow.PatNum=_patient.PatNum;
						orthoChartRow.ProvNum=_patient.PriProv;
						orthoChartRow.DateTimeService=DateTime.Today;
						orthoChartRow.UserNum=_userodCurUser.UserNum;
						orthoChartRow.Signature="";
						orthoChartRow.IsNew=true;
						OrthoChartRows.Insert(orthoChartRow);
						_listOrthoChartRows.Add(orthoChartRow);
						OrthoChartLogs.Log("FormOrthoChart_Load(), orthoChartRow added",Environment.MachineName,orthoChartRow);
					}
				}
			}
			_listOrthoChartRows=OrthoChartRows.GetInOrder(_listOrthoChartRows);
			_listOrthoChartRowsLoaded=OrthoSaves.CopyRows(_listOrthoChartRows);
			FillDateRange();
			if(_indexInitialTab!=tabControl.SelectedIndex) {
				tabControl.SelectedIndex=_indexInitialTab;//triggers FillGrid()
				OrthoChartLogs.Log("FormOrthoChart_Load(), tab index not changed",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
			}
			else {//Tab index hasn't changed, fill the grid.
				Logger.LogAction("FormOrthoChart_Load",LogPath.OrthoChart,() => {
					FillGrid();
				},"FillGrid");
				OrthoChartLogs.Log("FormOrthoChart_Load(), tab index changed, so FillGrid.",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
			}
			FillGridPat();
			if(PrefC.GetBool(PrefName.OrthoCaseInfoInOrthoChart)) {
				gridOrtho.Visible=true;
				FillOrtho();
			}
			textUser.Text="";//User text box should be blank until an orthochart is selected.
			OrthoChartLogs.Log("End of FormOrthoChart_Load()",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
		}

		private void LayoutMenu() {
			menuMain.BeginUpdate();
			menuMain.Add(new MenuItemOD("Setup",menuItemSetup_Click));
			menuMain.EndUpdate();
		}

		#region Methods - Lock
		private void FillLockedInitial(){
			if(_isReadOnly){//Don't bother using locking logic, locking ability has been disabled.
				return;
			}
			try {
				_userNumLocked=IsReadThroughApi ? _orthoChartData.UserNumLocked : PatientNotes.GetUserNumOrthoLocked(_patient.PatNum);
				if(_userNumLocked==0) {
					SetLock(_userodCurUser.UserNum);
				}
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//MA-ROUTE-PAT: it opens to read; Take Control tries again
				LockControls();
				labelLocked.Text="Locked by: Nobody";
				SetupListsL.ShowRefusal(ex);
				return;
			}
			if(_userNumLocked==0){
				OrthoChartLogs.Log("FillLockedInitial(), _userNumLocked=0 indicating not locked by anyone else and I will take control.",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
				//Nobody else has control, so we will take control.
				_isLockedByMe=true;//Set _isLockedByMe to true in case another instance of OD with the same userNum tries to take control.
				_userNumLocked=_userodCurUser.UserNum;
				buttonTakeControl.Visible=false;//No need to display take control button if we are in control.
				labelLocked.Text="Locked by: "+Userods.GetName(_userNumLocked);
			}
			else{
				OrthoChartLogs.Log("FillLockedInitial(), _userNumLocked="+_userNumLocked.ToString()+" so I am locked out.",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
				//The lock could be by any user, including the current user on a different instance of OD.
				//-5 (a workstation switched users locally to sign) and -1 are held locks too (25.1).
				LockControls();
				labelLocked.Text="Locked by: "+PatientNotes.GetOrthoLockedByText(_userNumLocked,Userods.GetName);
			}
		}

		///<summary>Counts the changes of the lock made here, so that an older answer to the timer's question is not taken for someone else's change.</summary>
		private int _countLockChanges;
		private bool _isReadingLock;

		///<summary>Writes the lock and returns the user who has it then. Surround with try/catch (ApiException) or SetupListsL.TrySave.</summary>
		private long SetLock(long userNum) {
			_countLockChanges++;
			using ApiSaveScope apiSaveScope=Reads_BeginSaves();//READS-ORTHO: the answer brings the chart
			ApiSigner apiSigner=_apiSigners.Get();
			if(apiSigner!=null && userNum==apiSigner.UserNum && !PatientCalls.IsDirect()) {//MA-ROUTE-CHART: the person changed to takes the chart
				return PatientSaves.SetOrthoLock(_patient.PatNum,userNum,apiSigner);
			}
			return PatientNotes.SetUserNumOrthoLocked(_patient.PatNum,userNum);
		}

		///<summary>Gives the lock back as the window closes. Through the OpenPMS API nobody waits for it.</summary>
		private void FreeLock() {
			if(PatientCalls.IsDirect()) {
				SetLock(PatientNotes.ORTHO_LOCK_NONE);
				return;
			}
			long patNum=_patient.PatNum;
			_countLockChanges++;
			BackgroundSaves.Shared.Run(() => PatientNotes.SetUserNumOrthoLocked(patNum,PatientNotes.ORTHO_LOCK_NONE));
		}

		///<summary>There are 4 possible states. userNum checks the DB every 4 seconds.
		/// 1. userNum = -5. A user changed users locally on their form to sign, do nothing.
		/// 2. userNum = _userNumLocked. Current userNum is in control, do nothing.
		/// 3. userNum = 0. An instance of OD has closed their form which sets the DB state to 0. (Locked by: Nobody)
		/// 4. userNum = anything else. 2 different users are attempting to edit the form and a different user took control.
		/// Note: userNum is set to -1 when another user with the same username took control. This is handled the same as userNum = anything else.</summary>
		private async void timerLocked_Tick(object sender, EventArgs e){
			//Every 4 seconds.
			if(CloseIfPatientGone()) {
				return;
			}
			if(IsReadThroughApi && (!_isFilled || !Reads_IsAskingForLock())) {
				return;
			}
			if(_isReadOnly){//Don't bother using timer logic, locking ability has been disabled.
				return;
			}
			if(PatientCalls.IsDirect()) {
				ApplyLock(PatientNotes.GetUserNumOrthoLocked(_patient.PatNum));
				return;
			}
			//MA-ROUTE-PAT: the window does not wait for the API's answer.
			if(_isReadingLock) {
				return;
			}
			_isReadingLock=true;
			try {
				long patNum=_patient.PatNum;
				int countLockChanges=_countLockChanges;
				long userNum=await System.Threading.Tasks.Task.Run(() => PatientNotes.GetUserNumOrthoLocked(patNum));
				if(!IsDisposed && !_isReadOnly && countLockChanges==_countLockChanges && patNum==_patient?.PatNum) {
					if(IsReadThroughApi && userNum!=_userNumLocked) {
						_apiScreen.Ask(Reads_MakeQuestion(),isAnew:true);//with the rows that go with it; Reads_AfterDraw takes the lock from there
					}
					else {
						ApplyLock(userNum);
					}
				}
			}
			catch(OpenPmsDentalBusiness.Api.ApiException) {//The API is away: logged by it, and asked again in 4 seconds. Whoever has the lock keeps it.
			}
			finally {
				_isReadingLock=false;
			}
		}

		///<summary>What the lock is now, against what it was when the window last looked.</summary>
		private void ApplyLock(long userNum) {
			if(userNum==PatientNotes.ORTHO_LOCK_LOCAL_SWITCH){//-5 indicates that an instance of OD changed users locally to that form.
				if(_userNumLogging!=userNum) {
					OrthoChartLogs.Log($"timerLocked_Tick(), _userNum=-5, indicating that an instance of OD changed from '{_userNumLogging}' to '{userNum}' user locally.",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
					_userNumLogging=userNum;
				}
				return;
			}
			if(userNum==_userNumLocked){//There's been no change.
				_userNumLogging=userNum;
				return;
			}
			if(userNum==0){//Someone else just closed their ortho chart for this patient.
				OrthoChartLogs.Log($"timerLocked_Tick(), _userNum=0, indicating that someone else just closed their ortho chart for this patient.It changed from '{_userNumLogging}' to '{userNum}'",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
				_userNumLogging=userNum;
				LockControls();//Allows ability to take control when the same user is logged in multiple instances of OD and one closes the form.
				//We don't want to automatically take control because if we are one of multiple waiters,
				//we would all grab control at the same time.  User will need to click button to take control.
				labelLocked.Text="Locked by: Nobody";
				_userNumLocked=0;
				//They already saved their changes, so we can refresh immediately.
				//Refresh this form with the changed data from the other user
				LoadRows();
				FillGrid();
				FillGridPat();
				//Ortho grid is just read only.
				return;
			}
			OrthoChartLogs.Log("timerLocked_Tick(), _userNum="+userNum.ToString()+", indicating that that user just took control.",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
			_userNumLogging=userNum;
			//Someone just took control.
			//Programmatically force the ActiveControl to null just in case the user was in the middle of typing into the grid.
			//This will cause event handlers to be invoked (e.g. gridMain_CellLeave) which will save the work that the user was just in the middle of doing.
			ActiveControl=null;
			//They might have taken control from us if we had control.
			_isLockedByMe=false;//Another user took control.
			string errorTopaz=null;
			string textNotSaved="";
			try {
				using ApiSaveScope apiSaveScope=Reads_BeginSaves();
				SaveToDb(isTakenOver:true);//so that other user can see our changes.
			}
			catch(Helper32Exception ex) {
				//S3a-14g: a Topaz signature the 32-bit helper lost: nothing was written (SaveToDb reads the signature first). Told below, once the
				//window shows the other user's data, so that the next tick does not run into the same message while it is open.
				errorTopaz=ex.Message;
				textNotSaved=GetTextNotSaved(errorTopaz,isMaybeSaved:false);
			}
			catch(ApiException ex) {//MA-ROUTE-CHART: refused, or the API is away
				errorTopaz=SetupListsL.GetText(ex);
				textNotSaved=GetTextNotSaved(errorTopaz,ex.IsMaybeDone);//before the rows are read again
			}
			//Remember that the above changes can happen up to 4 seconds after the other user took control
			if(!IsReadThroughApi || errorTopaz!=null) {//READS-ORTHO: otherwise the answer of the save brings the rows, and until then those that were saved stay
				LoadRows();
			}
			FillGrid();//This will show us true db state, including deleting any empty row.
			LockControls();
			labelLocked.Text="Locked by: "+PatientNotes.GetOrthoLockedByText(userNum,Userods.GetName);
			_userNumLocked=userNum;
			if(textNotSaved!="") {
				_typedTextOwner.Tell(Lan.g(this,"Another user just took control.")+"\r\n"+textNotSaved);
				return;
			}
			if(errorTopaz!=null) {
				MsgBox.Show(Lan.g(this,"Another user just took control. Your changes could not be saved:")+"\r\n"+errorTopaz);
				return;
			}
			if(ODBuild.IsDebug()) {
				//Helpful to know who when you have multiple windows open for testing.
				MsgBox.Show(this,Userods.GetName(userNum)+Lan.g(this," has taken control. If you made any changes, they were saved."));
			}
			else{
				MsgBox.Show(this,Lan.g(this,"Another user just took control.  If you had made any changes, they were saved."));
			}
		}

		private void LogRefreshOrthoChartRowsInMemory() {
			string logMsg=$"Refreshed orthochartrow/orthocharts in memory. OrthoChartRows Count:{_listOrthoChartRows.Count} values: {string.Join(",",_listOrthoChartRows.Select(x => $"orthochartrownum={x.OrthoChartRowNum} sig: {x.Signature}{Environment.NewLine} OrthoCharts Count: {x.ListOrthoCharts.Count} values: {string.Join(",",x.ListOrthoCharts.Select(y => $"FieldName={y.FieldName} FieldValue={y.FieldValue}"))}"))}";
			OrthoChartLogs.Log(logMsg,Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
		}

		private void LockControls(){
			gridMain.AllowSelection=false;
			gridPat.Enabled=false;
			gridOrtho.Enabled=false;
			butAdd.Visible=false;
			butUseAutoNote.Visible=false;
			butDelete.Visible=false;
			butSave.Enabled=false;
			buttonTakeControl.Visible=true;
		}

		private void UnlockControls(){
			gridMain.AllowSelection=true;
			gridPat.Enabled=true;
			gridOrtho.Enabled=true;
			butAdd.Visible=true;
			butUseAutoNote.Visible=true;
			butDelete.Visible=true;
			butSave.Enabled=true;
			buttonTakeControl.Visible=false;
		}

		private void buttonTakeControl_Click(object sender, EventArgs e){
			//It's been a few seconds since we looked at the db, so check again
			long userNum=0;
			if(!SetupListsL.TrySave(() => userNum=PatientNotes.GetUserNumOrthoLocked(_patient.PatNum))) {
				return;
			}
			if(userNum==PatientNotes.ORTHO_LOCK_LOCAL_SWITCH) {//We are taking control from a workstation that changed users to sign an orthochartrow.
				OrthoChartLogs.Log("buttonTakeControl_Click(), userNum=-5, so we are taking control from a workstation that changed users to sign an orthochartrow. Changing userNum to "+_userNumLocked.ToString(),
					Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
				userNum=_userNumLocked;//Change the userNum back to the user that was in control prior to changing users on other instance of OD.
			}
			if(userNum!=_userNumLocked){
				OrthoChartLogs.Log("buttonTakeControl_Click(), userNum!=_userNumLocked, so someone else (usernum "+userNum.ToString()+") grabbed control in the last few seconds, so we don't want to immediately grab it.",
					Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
				//Someone else grabbed control in the last few seconds, so we don't want to immediately grab it.
				//Controls are already still locked.
				//If User8 still has control on different instance, and if User8 is trying to take control on this instance, 
				//then the first User8 will still have the lock and this won't be hit. (8 != 8)
				string name=Userods.GetName(userNum);
				//this would happen in a moment with the timer, but we want to show it now.
				labelLocked.Text=name;
				_userNumLocked=userNum;
				MsgBox.Show(this,"Another user just took control.  If you want to take control from them, try again.");
				return;
			}
			if(userNum==_userodCurUser.UserNum) {//Current user already has lock on different workstation.
				OrthoChartLogs.Log("buttonTakeControl_Click(), Current user already has lock on different workstation.",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
				if(!SetupListsL.TrySave(() => SetLock(-1))) {//Set lock to -1 momentarily.
					return;
				}
				Cursor=Cursors.WaitCursor;
				System.Threading.Thread.Sleep(5500);
				//continue below
			}
			//take control
			long userNumStored=0;
			if(!SetupListsL.TrySave(() => userNumStored=SetLock(_userodCurUser.UserNum))) {
				Cursor=Cursors.Default;
				return;
			}
			_isLockedByMe=true;
			OrthoChartLogs.Log("buttonTakeControl_Click(), Took control from userNum "+_userNumLocked.ToString(),Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
			_userNumLocked=userNumStored;
			labelLocked.Text="Locked by: "+Userods.GetName(userNumStored);
			//Refresh this form with the changed data from the other user
			//It could take 4 seconds for other user to save their changes, which we need before we can take control
			Cursor=Cursors.WaitCursor;
			//They won't mind waiting.  This will be fairly rare.
			System.Threading.Thread.Sleep(5500);
			//We already sent the message, so if we allow cancel, we would still need to wait to refresh.
			if(!TryLoadRowsNow()) {
				Cursor=Cursors.Default;
				return;
			}
			FillGrid();
			FillGridPat();
			//User can add their own new row if they want.
			Cursor=Cursors.Default;
			UnlockControls();
		}
		#endregion Methods - Lock

		///<summary>Sets the title of the form to the TabName of the first tab in the cache and then refreshes the current tabs.</summary>
		private void FillTabs() {
			//Set the title of this form to the first tab in the list.  The button to launch the Ortho Chart from the Chart module will be the same.
			Text=_listOrthoChartTabs[0].TabName+" - "+_patient.GetNameFL();//It is considered database corruption if this fails. 25.3: names the patient.
			OrthoChartTab orthoChartTabSelected=null;
			if(tabControl.SelectedIndex >= 0) {
				orthoChartTabSelected=(OrthoChartTab)tabControl.SelectedTab.Tag;
			}
			tabControl.TabPages.Clear();
			for(int i=0;i<_listOrthoChartTabs.Count;i++) {
				OpenPmsDental.UI.TabPage tabPage=new OpenPmsDental.UI.TabPage(_listOrthoChartTabs[i].TabName);
				tabPage.Tag=_listOrthoChartTabs[i];
				LayoutManager.Add(tabPage,tabControl);
				if(orthoChartTabSelected!=null && _listOrthoChartTabs[i].OrthoChartTabNum==orthoChartTabSelected.OrthoChartTabNum) {
					tabControl.SelectedIndex=i;
				}
			}
			if(tabControl.SelectedIndex==-1) {
				tabControl.SelectedIndex=0;
			}
		}

		///<summary>Fills the classwide fields related to Display Fields.</summary>
		private void FillDisplayFields() {
			_listDisplayFieldsOrth=DisplayFields.GetForCategory(DisplayFieldCategory.OrthoChart);//List of display fields and the order they should be displayed in.
			_listDisplayFieldNames=new List<string>();
			for(int i=0;i<_listDisplayFieldsOrth.Count;i++) {
				if(_listDisplayFieldsOrth[i].InternalName=="Signature") {
					_sigTableOrthoColIdx=i;
				}
				_listDisplayFieldNames.Add(_listDisplayFieldsOrth[i].Description);
			}
		}

		///<summary>This does NOT get fresh data from db. The data is always in _listOrthoChartRows and its item ListOrthoCharts (cells).  This method just shows that data differently (by tab, for example).</summary>
//todo: there was a warning on this method that I do not understand: Do not call unless you have saved changes to database first.
		private void FillGrid() {
			if(tabControl.SelectedIndex==-1) {
				return;//This happens when the tab pages are cleared (updating the selected index).
			}
			if(_listOrthoChartTabs is null || _listDisplayFieldsOrth is null){
				return;//This happens on load.
			}
			Cursor=Cursors.WaitCursor;
			//Get all the corresponding fields from the OrthoChartTabLink table that are associated with the currently selected ortho tab.
			OrthoChartTab orthoChartTab=_listOrthoChartTabs[tabControl.SelectedIndex];
			List<DisplayField> listDisplayFields=GetDisplayFieldsForCurrentTab();
			_sigColIdx=-1;//Clear out the signature column index cause it will most likely change or disappear (switching tabs)
			int gridMainScrollValue=gridMain.ScrollValue;
			gridMain.BeginUpdate();
			//Set the title of the grid to the title of the currently selected ortho chart tab.  This is so that medical users don't see Ortho Chart.
			gridMain.Title=orthoChartTab.TabName;
			gridMain.Columns.Clear();
			GridColumn col;
			//First column will always be the date.  gridMain_CellLeave() depends on this fact.
			col=new GridColumn(Lan.g(this,"Date"),135);
			gridMain.Columns.Add(col);
			for(int i=0;i<listDisplayFields.Count;i++) {
				string columnHeader=listDisplayFields[i].Description;
				if(listDisplayFields[i].DescriptionOverride!=""){
					columnHeader=listDisplayFields[i].DescriptionOverride;
				}
				int colWidth=listDisplayFields[i].ColumnWidth;
				OrthoChartTabLink orthoChartTabLink=OrthoChartTabLinks.GetWhere(x => x.OrthoChartTabNum==orthoChartTab.OrthoChartTabNum 
					&& x.DisplayFieldNum==listDisplayFields[i].DisplayFieldNum).FirstOrDefault();
				if(orthoChartTabLink?.ColumnWidthOverride>0) {
					colWidth=orthoChartTabLink.ColumnWidthOverride;
				}
				if(!string.IsNullOrEmpty(listDisplayFields[i].PickList)) {
					List<string> listComboOption=listDisplayFields[i].PickList.Split(new string[] { "\r\n" },StringSplitOptions.None).ToList();
					col=new GridColumn(columnHeader,colWidth){ListDisplayStrings=listComboOption };
				}
				else {
					col=new GridColumn(columnHeader,colWidth,true);
					if(listDisplayFields[i].InternalName=="Signature") {
						_sigColIdx=gridMain.Columns.Count;
						//col.TextAlign=HorizontalAlignment.Center;
						col.IsEditable=false;
					}
					if(listDisplayFields[i].InternalName=="Provider") {
						col.IsEditable=false;
					}
				}
				col.Tag=listDisplayFields[i].Description;
				gridMain.Columns.Add(col);
			}
			_showSigBox=_listDisplayFieldsOrth.Any(x => x.InternalName=="Signature");
			gridMain.ListGridRows.Clear();
			GridRow row;
			DateTime dateTimeFrom=_dateTimeFrom;
			DateTime dateTimeTo=_dateTimeTo;
			if(dateTimeTo==DateTime.MinValue) {//Happens on load, when we add a row and reset grid, and when we choose 'All Dates' in the date range picker.
				dateTimeTo=DateTime.MaxValue;
			}
			for(int r=0;r<_listOrthoChartRows.Count;r++){
				if(!_listOrthoChartRows[r].DateTimeService.Date.Between(dateTimeFrom,dateTimeTo)){
					continue;
				}
				if(_listOrthoChartRows[r].ListOrthoCharts.Count>0){
					if(!_listOrthoChartRows[r].ListOrthoCharts.Any(x => _listDisplayFieldNames.Contains(x.FieldName))){
						continue;
					}
				}
				row=new GridRow();
				//Show Date only by default.
				string dateTimeService=_listOrthoChartRows[r].DateTimeService.ToShortDateString();
				if(_listOrthoChartRows[r].DateTimeService.TimeOfDay!=TimeSpan.Zero) {
					//Show DateTime if not midnight
					dateTimeService=_listOrthoChartRows[r].DateTimeService.ToString();
				}
				row.Cells.Add(dateTimeService);
				for(int i=0;i<listDisplayFields.Count;i++) {
					string cellValue="";
					if(listDisplayFields[i].InternalName=="Signature") {
						//handled separately
					}
					else if(listDisplayFields[i].InternalName=="Provider"){
						cellValue=Providers.GetAbbr(_listOrthoChartRows[r].ProvNum);
					}
					else{
						OrthoChart orthoChart=_listOrthoChartRows[r].ListOrthoCharts.FirstOrDefault(x=>x.FieldName==listDisplayFields[i].Description);
						if(orthoChart!=null) {
							cellValue=orthoChart.FieldValue;
						}
					}
					if(!string.IsNullOrEmpty(listDisplayFields[i].PickList)) {
						List<string> listComboOption=listDisplayFields[i].PickList.Split(new string[] { "\r\n" },StringSplitOptions.None).ToList();
						GridCell cell=new GridCell(cellValue);
						cell.ComboSelectedIndex=listComboOption.FindIndex(x => x==cellValue);
						row.Cells.Add(cell);
					}
					else {
						row.Cells.Add(cellValue);
					}
				}
				if(_listOrthoChartRows[r].IsNew || !row.Cells.Skip(1).All(x => string.IsNullOrWhiteSpace(x.Text))) {
					//Skip the first cell in row(Date field). If at least one of the other cells has a value or the row was added today, then add the row.
					row.Tag=_listOrthoChartRows[r];
					gridMain.ListGridRows.Add(row);
				}
			}
			gridMain.EndUpdate();
			if(gridMainScrollValue==0) {
				gridMain.ScrollToEnd();
			}
			else {
				gridMain.ScrollValue=gridMainScrollValue;
				gridMainScrollValue=0;
			}
			//Show the signature control if a signature display field is present on any tab.
			signatureBoxWrapper.Visible=_showSigBox;//Hide the signature box if this tab does not have the signature column present.
			labelUser.Visible=_showSigBox;
			textUser.Visible=_showSigBox;
			butChangeUser.Visible=_showSigBox;
			if(_showSigBox) {
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {
					DisplaySignature(i,false);
				}
				signatureBoxWrapper.ClearSignature(false);
				signatureBoxWrapper.Enabled=false;//We don't want it to be enabled unless the user has clicked on a row.
				_prevRow=-1;
			}
			Cursor=Cursors.Default;
		}

		private void FillGridPat() {
			gridPat.BeginUpdate();
			gridPat.Columns.Clear();
			GridColumn col;
			col=new GridColumn("Field",150);
			gridPat.Columns.Add(col);
			col=new GridColumn("Value",200);
			gridPat.Columns.Add(col);
			gridPat.ListGridRows.Clear();
			if(IsReadThroughApi) {
				_patFieldArray=_orthoChartData.PatFields.ToArray();//their definitions follow the events
			}
			else {
				_patFieldArray=PatFields.Refresh(_patient.PatNum);
				PatFieldDefs.RefreshCache();
			}
			PatFieldL.AddPatFieldsToGrid(gridPat,_patFieldArray.ToList(),FieldLocations.OrthoChart);
			gridPat.EndUpdate();
		}

		///<summary>Same as FillOrtho() in the ContrAccount.</summary>
		private void FillOrtho() {
			gridOrtho.BeginUpdate();
			gridOrtho.Columns.Clear();
			gridOrtho.Columns.Add(new GridColumn("",(gridOrtho.Width/2)-20,HorizontalAlignment.Right));
			gridOrtho.Columns.Add(new GridColumn("",(gridOrtho.Width/2)+20,HorizontalAlignment.Left));
			gridOrtho.ListGridRows.Clear();
			GridRow row = new GridRow();
			DateTime dateFirstOrthoProc = IsReadThroughApi ? _orthoChartData.DateFirstOrthoProc : Procedures.GetFirstOrthoProcDate(_patientNote);
			DateSpan dateSpan=new DateSpan(dateFirstOrthoProc,DateTime.Today);
			int txMonthsTotal=IsReadThroughApi ? _orthoChartData.MonthsTotal : (_patientNote.OrthoMonthsTreatOverride==-1?PrefC.GetByte(PrefName.OrthoDefaultMonthsTreat):_patientNote.OrthoMonthsTreatOverride);
			int txTimeInMonths=OrthoSchedules.CalculateAutoOrthoTimeInMonths(dateFirstOrthoProc,dateSpan,txMonthsTotal);
			if(dateFirstOrthoProc!=DateTime.MinValue) {
				row.Cells.Add(Lan.g(this,"Total Tx Time")+": "); //Number of Years/Months/Days since the first ortho procedure on this account
				string strDateDiff="";
				if(dateSpan.YearsDiff!=0) {
					strDateDiff+=dateSpan.YearsDiff+" "+Lan.g(this,"year"+(dateSpan.YearsDiff==1 ? "" : "s"));
				}
				if(dateSpan.MonthsDiff!=0) {
					if(strDateDiff!="") {
						strDateDiff+=", ";
					}
					strDateDiff+=dateSpan.MonthsDiff+" "+Lan.g(this,"month"+(dateSpan.MonthsDiff==1 ? "" : "s"));
				}
				if(dateSpan.DaysDiff!=0 || strDateDiff=="") {
					if(strDateDiff!="") {
						strDateDiff+=", ";
					}
					strDateDiff+=dateSpan.DaysDiff+" "+Lan.g(this,"day"+(dateSpan.DaysDiff==1 ? "" : "s"));
				}
				row.Cells.Add(strDateDiff);
				gridOrtho.ListGridRows.Add(row);
				row = new GridRow();
				row.Cells.Add(Lan.g(this,"Date Start")+": "); //Date of the first ortho procedure on this account
				row.Cells.Add(dateFirstOrthoProc.ToShortDateString());
				gridOrtho.ListGridRows.Add(row);

				row = new GridRow();
				row.Cells.Add(Lan.g(this,"Tx Months Total")+": "); //this patient's OrthoClaimMonthsTreatment, or the practice default if 0.
				row.Cells.Add(txMonthsTotal.ToString());
				gridOrtho.ListGridRows.Add(row);

				row = new GridRow();
				row.Cells.Add(Lan.g(this,"Months in Treatment")+": "); //idk what the difference between this and 'Total Tx Time' is.
				row.Cells.Add(txTimeInMonths.ToString());
				gridOrtho.ListGridRows.Add(row);

				row = new GridRow();
				row.Cells.Add(Lan.g(this,"Months Rem")+": "); //Months Total - Total Tx Time
				row.Cells.Add(Math.Max(0,txMonthsTotal-txTimeInMonths).ToString());
				gridOrtho.ListGridRows.Add(row);

			}
			else {
				row = new GridRow();
				row.Cells.Add(""); //idk what the difference between this and 'Total Tx Time' is.
				row.Cells.Add(Lan.g(this,"No ortho procedures charted")+".");
				gridOrtho.ListGridRows.Add(row);
			}
			gridOrtho.EndUpdate();
		}

		///<summary>This method is used to set the Date Range filter start and stop dates for gridMain.</summary>
		private void FillDateRange() {
			textDateRange.Text="";
			if(_dateTimeFrom.Year>1880) {
				textDateRange.Text+=_dateTimeFrom.ToShortDateString();
			}
			if(_dateTimeTo.Year>1880 && _dateTimeFrom!=_dateTimeTo) {
				if(textDateRange.Text!="") {
					textDateRange.Text+="-";
				}
				textDateRange.Text+=_dateTimeTo.ToShortDateString();
			}
			if(textDateRange.Text=="") {
				textDateRange.Text=Lan.g(this,"All Dates");
			}
		}


		private void menuItemSetup_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormDisplayFieldsOrthoChart formDisplayFieldsOrthoChart=new FormDisplayFieldsOrthoChart();
			if(formDisplayFieldsOrthoChart.ShowDialog()==DialogResult.OK) {
				FillTabs();
				FillDisplayFields();
				Logger.LogAction("menuItemSetup_Click",LogPath.OrthoChart,() => {
					FillGrid();
				},"FillGrid");
			}
		}

		private void tabControl_SelectedIndexChanged(object sender,EventArgs e) {
			//This fires when user clicks and also when load.
			Logger.LogAction("tabControl_TabIndexChanged",LogPath.OrthoChart,() => {
				FillGrid();
			},"FillGrid");
		}

		private void signatureBoxWrapper_ClearSignatureClicked(object sender,EventArgs e) {
			if(gridMain.SelectedCell.Y==-1) {
				return;
			}
			ClearSignature(gridMain.SelectedCell.Y);
		}

		private void ClearSignature(int idxRow) {
			OrthoChartRow orthoChartRow=(OrthoChartRow)gridMain.ListGridRows[idxRow].Tag;
			OrthoChartLogs.Log("ClearSignature()",Environment.MachineName,orthoChartRow,_userodCurUser.UserNum);
			if(OrthoSignature.GetSigString(orthoChartRow.Signature)!="") {
				_hasChanged=true;
			}
			orthoChartRow.Signature="";
			DisplaySignature(idxRow);
			_prevRow=idxRow;
		}

		private void signatureBoxWrapper_SignTopazClicked(object sender,EventArgs e) {
			if(gridMain.SelectedCell.Y==-1) {
				return;
			}
			if(OrthoSignature.GetSigString(((OrthoChartRow)gridMain.ListGridRows[gridMain.SelectedCell.Y].Tag).Signature)!="") {
				_hasChanged=true;
			}
			((OrthoChartRow)gridMain.ListGridRows[gridMain.SelectedCell.Y].Tag).Signature="";
			_prevRow=gridMain.SelectedCell.Y;
			_doesTopazNeedSave=true;
		}

		///<summary>Displays the signature for this row. The gridMain_CellEnter event does not fire when the column is not editable.</summary>
		private void gridMain_CellClick(object sender,ODGridClickEventArgs e) {
			SaveAndSetSignatures(e.Row);
			if(textUser.Text!=_userodCurUser.UserName || !_isLockedByMe) {//Don't allow signature to be overwritten if someone else previously signed without first changing users.
				signatureBoxWrapper.Enabled=false;
			}
		}

		///<summary>This is necessary in addition to CellClick for when the user tabs or uses the arrow keys to enter a cell.</summary>
		private void gridMain_CellEnter(object sender,ODGridClickEventArgs e) {
			Logger.LogAction("gridMain_CellEnter",LogPath.OrthoChart,() => {
				SaveAndSetSignatures(e.Row);
			});
		}

		///<summary>Saves the signature to the data table if it hasn't been and displays the signature for this row.</summary>
		private void SaveAndSetSignatures(int currentRow) {
			if(!_showSigBox || currentRow<0) {
				return;
			}
			SetSignatureButtonVisibility(currentRow);
			//Try and save the previous row's signature if needed.
			try {
				SaveSignatureToDict(_prevRow);
			}
			catch(Helper32Exception ex) {
				//S3a-14g: a Topaz signature the 32-bit helper lost is not kept for that row; the user is told, and signs it again there.
				MessageBox.Show(this,ex.Message);
			}
			DisplaySignature(_prevRow);
			if(_doesTopazNeedSave) {
				_doesTopazNeedSave=false;
			}
			//Now that any previous sigs have been saved, display the current row's signature.
			DisplaySignature(currentRow);
			EnableSignatureBox(_userodCurUser);
			_prevRow=currentRow;
		}

		///<summary>TYPED-TEXT: the closing of the window ends an edit too. When the program logs off by itself nobody may be there to answer, and a message would stand in the way of the save after it: it waits for the
		///user's next sign-in.</summary>
		private void SayOrKeep(string text) {
			if(PatientNoteL.IsLogOffForced) {
				_typedTextOwner.Tell(text);
				return;
			}
			MessageBox.Show(this,text);
		}

		private void gridMain_CellLeave(object sender,ODGridClickEventArgs e) {
			OrthoChartRow orthoChartRow=(OrthoChartRow)gridMain.ListGridRows[e.Row].Tag;
			//Get the date for the ortho chart that was just edited.
			string oldText=GetValueFromList(orthoChartRow,(string)gridMain.Columns[e.Col].Tag);
			string newText=gridMain.ListGridRows[e.Row].Cells[e.Col].Text;
			Logger.LogAction("gridMain_CellLeave",LogPath.OrthoChart,() => {
				if(CanEditRow(orthoChartRow)) {
					if(newText != oldText) {
						SetValueInList(orthoChartRow,newText,(string)gridMain.Columns[e.Col].Tag);
						//Cannot be placed in if statement below as we only want to clear the signature when the grid text has changed.
						//We cannot use a textchanged event to call the .dll as this causes massive slowness for certain customers.
						if(_showSigBox) {
							Logger.LogAction("gridMain_CellLeave",LogPath.OrthoChart,() => { signatureBoxWrapper.ClearSignature(false); },"signature.ClearSignature");
						}
						_hasChanged=true;//They had permission and they made a change.
						OrthoChartLogs.Log("gridMain_CellLeave(), old: "+oldText+", new:"+newText,Environment.MachineName,orthoChartRow);
					}
					if(_showSigBox) {
						try {
							SaveSignatureToDict(e.Row);
						}
						catch(Helper32Exception ex) {
							SayOrKeep(ex.Message);//S3a-14g: a Topaz signature the 32-bit helper lost, as in SaveAndSetSignatures
						}
						DisplaySignature(e.Row);
					}
				}
				else {
					//User is not authorized to edit this cell.  Check if they changed the old value and if they did, put it back to the way it was and warn them about security.
					if(newText!=oldText) {
						//The user actually changed the cell's value and we need to change it back and warn them that they don't have permission.
						gridMain.ListGridRows[e.Row].Cells[e.Col].Text=oldText;
						gridMain.Invalidate();
						SayOrKeep(Lan.g(this,"You need either Ortho Chart Edit (full) or Ortho Chart Edit (same user, signed) to edit this ortho chart."));
					}
				}
			});
		}

		private void LogOrthoChartsUsedForSigHash(List<OrthoChart> listOrthoCharts,bool isValidating,bool isForPatNum) {
			string logMsg=$"OrthoCharts used for sig has.  OrthoCharts Count: {listOrthoCharts.Count} values: {string.Join(",",listOrthoCharts.Select(y => $"FieldName={y.FieldName} FieldValue={y.FieldValue}"))}{Environment.NewLine}IsValidating: {isValidating} IsForPatNum: {isForPatNum}";
			OrthoChartLogs.Log(logMsg,Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
		}
		
		///<summary>Displays the signature that is saved in the dictionary in the signature box. Colors the grid row green if the signature is valid, 
		///red if invalid, or white if blank. Puts "Valid" or "Invalid" in the grid's signature column.</summary>
		private void DisplaySignature(int idxRow,bool hasRefresh=true) {
			Logger.LogAction("DisplaySignature",LogPath.OrthoChart,() => {
				textUser.Text=_userodCurUser.UserName;
				if(!_showSigBox || idxRow<0) {
					return;
				}
				OrthoChartRow orthoChartRow=(OrthoChartRow)gridMain.ListGridRows[idxRow].Tag;
				DateTime dateTime=orthoChartRow.DateTimeService;
				List<OrthoChart> listOrthoCharts=orthoChartRow.ListOrthoCharts;
				OrthoSignature orthoSignature=new OrthoSignature(orthoChartRow.Signature);
				if(orthoSignature.SigString=="") {
					Logger.LogAction("DisplaySignature",LogPath.OrthoChart,() => { signatureBoxWrapper.ClearSignature(false); },"signature.ClearSignature2");
					gridMain.ListGridRows[idxRow].ColorBackG=SystemColors.Window;
					//Empty out the signature column displaying to the user.
					if(_sigColIdx > 0) {//User might be viewing a tab that does not have the signature column.  Greater than 0 because index 0 is a Date column.
						gridMain.ListGridRows[idxRow].Cells[_sigColIdx].Text="";
					}
					if(hasRefresh) {
						gridMain.Refresh();
					}
					return;
				}
				//Get the "translated" name for the signature column.
				string sigColumnName="";
				DisplayField displayFieldSig=_listDisplayFieldsOrth.Find(x => x.InternalName=="Signature");
				if(displayFieldSig!=null){
					sigColumnName=displayFieldSig.Description;
				}
				List<OrthoChart> listOrthoChartsForSigHash=listOrthoCharts.FindAll(x => x.FieldValue!="" && x.FieldName!=sigColumnName);
				LogOrthoChartsUsedForSigHash(listOrthoChartsForSigHash,isValidating:true, isForPatNum:false);
				string keyData=OrthoCharts.GetKeyDataForSignatureHash(_patient,listOrthoChartsForSigHash,dateTime);
				Logger.LogAction("DisplaySignature",LogPath.OrthoChart,() => {
					signatureBoxWrapper.FillSignature(orthoSignature.IsTopaz,keyData,orthoSignature.SigString);
				},"signature.FillSignature1 IsTopaz="+(orthoSignature.IsTopaz ? "true" : "false"));
				if(!signatureBoxWrapper.IsValid) {
					//This ortho chart may have been signed when we were using the patient name in the hash. Try hashing the signature with the patient name.
					listOrthoChartsForSigHash=listOrthoCharts.FindAll(x => x.DateService==dateTime && x.FieldValue!="" && x.FieldName!=sigColumnName);
					LogOrthoChartsUsedForSigHash(listOrthoChartsForSigHash,isValidating:true,isForPatNum:true);
					keyData=OrthoCharts.GetKeyDataForSignatureHash(_patient,listOrthoChartsForSigHash,dateTime,doUsePatName:true);
					Logger.LogAction("DisplaySignature",LogPath.OrthoChart,() => {
						signatureBoxWrapper.FillSignature(orthoSignature.IsTopaz,keyData,orthoSignature.SigString);
					},"signature.FillSignature2 IsTopaz="+(orthoSignature.IsTopaz ? "true" : "false"));
				}
				if(signatureBoxWrapper.IsValid) {
					OrthoChartLogs.Log("DisplaySignature(), valid green",Environment.MachineName,orthoChartRow);
					gridMain.ListGridRows[idxRow].ColorBackG=Color.FromArgb(220,255,225);//pale green
					if(_sigColIdx > 0) {//User might be viewing a tab that does not have the signature column.  Greater than 0 because index 0 is a Date column.
						gridMain.ListGridRows[idxRow].Cells[_sigColIdx].Text=Lan.g(this,"Signed");
						if(orthoSignature.SigString=="") {
							textUser.Text="";
						}
						else{
							long userNum=orthoChartRow.UserNum;
							textUser.Text=Userods.GetName(userNum);
						}
					}
				}
				else {
					OrthoChartLogs.Log("DisplaySignature(), invalid red",Environment.MachineName,orthoChartRow);
					gridMain.ListGridRows[idxRow].ColorBackG=Color.FromArgb(255,220,220);//pale pink
					if(_sigColIdx > 0) {//User might be viewing a tab that does not have the signature column.  Greater than 0 because index 0 is a Date column.
						gridMain.ListGridRows[idxRow].Cells[_sigColIdx].Text=Lan.g(this,"Invalid");
					}
				}
				if(hasRefresh) {
					gridMain.Refresh();
				}
			});
		}

		///<summary>Removes the Sign Topaz button and the Clear Signature button from the signature box if the user does not have OrthoChartEdit permissions for that date.</summary>
		private void SetSignatureButtonVisibility(int idxRow) {
			signatureBoxWrapper.SetButtonVisibility(CanEditRow((OrthoChartRow)gridMain.ListGridRows[idxRow].Tag));
		}

		///<summary>Saves the signature to the dictionary. The signature is hashed using the patient name, the date of service, and all ortho chart fields (even the ones not showing).</summary>
		private void SaveSignatureToDict(int idxRow) {
			if(!_showSigBox || idxRow<0) {
				return;
			}
			OrthoChartRow orthoChartRow=(OrthoChartRow)gridMain.ListGridRows[idxRow].Tag;
			OrthoChartLogs.Log("SaveSignatureToDict()",Environment.MachineName,orthoChartRow,_userodCurUser.UserNum);
			DateTime dateTime=orthoChartRow.DateTimeService;
			if(_changedUser) {//Changed user to sign signature box, so update the selected orthochart row to the changed user's UserNum.
				orthoChartRow.UserNum=_userNumLocked;
				_changedUser=false;
			}
			if(!CanEditRow(orthoChartRow)) {
				return;
			}			
			if(!signatureBoxWrapper.GetSigChanged() || !signatureBoxWrapper.IsValid) {
				return;
			}
			string keyData;
			//Get the "translated" name for the signature column.
			string sigColumnName=_listDisplayFieldsOrth.FirstOrDefault(x => x.InternalName=="Signature")?.Description??"";
			List<OrthoChart> listOrthoCharts=orthoChartRow.ListOrthoCharts.FindAll(x => x.FieldName!=sigColumnName && x.FieldValue!="");
			listOrthoCharts.ForEach(x => x.FieldValue=SignedTexts.Value(x.FieldValue));
			LogOrthoChartsUsedForSigHash(listOrthoCharts,isValidating:false,isForPatNum:false);
			keyData=OrthoCharts.GetKeyDataForSignatureSaving(listOrthoCharts,dateTime);
			OrthoSignature orthoSignature=new OrthoSignature();
			orthoSignature.IsTopaz=signatureBoxWrapper.GetSigIsTopaz();
			if(orthoSignature.IsTopaz && !_doesTopazNeedSave) {
				return;//S3a-14g: before the signature is read, which it was not used for here: a Topaz box not signed again is not read from the helper
			}
			//Throws a Helper32Exception for a Topaz signature the 32-bit helper lost (S3a-14f); the callers show it, and nothing is written.
			orthoSignature.SigString=signatureBoxWrapper.GetSignature(keyData);
			if(OrthoSignature.GetSigString(orthoChartRow.Signature)!=orthoSignature.SigString) {
				_hasChanged=true;
				orthoChartRow.Signature=orthoSignature.ToString();
				orthoChartRow.UserNum=_userodCurUser.UserNum;
			}
		}

		///<summary>Asked of the row itself: a day can have rows of several people, and Change User changes whose rows are one's own.</summary>
		private bool CanEditRow(OrthoChartRow orthoChartRow) {
			DateTime dateTime=orthoChartRow.DateTimeService;
			if(!_dictPermissionsByDate.TryGetValue(dateTime,out (bool isFull,bool isSameUser) permissions)) {
				permissions.isFull=Security.IsAuthorized(EnumPermType.OrthoChartEditFull,dateTime,true);
				permissions.isSameUser=permissions.isFull || Security.IsAuthorized(EnumPermType.OrthoChartEditUser,dateTime,true);
				_dictPermissionsByDate[dateTime]=permissions;
			}
			if(permissions.isFull) {
				return true;
			}
			if(!permissions.isSameUser) {
				return false;//User doesn't have permission
			}
			//User has permission to edit the ones that they have signed or ones that no one has signed.
			return !_showSigBox || orthoChartRow.UserNum==_userodCurUser.UserNum || string.IsNullOrEmpty(new OrthoSignature(orthoChartRow.Signature).SigString);
		}

		///<summary>Gets the value from _listOrthoChartRows for the specified date and column heading.  Returns empty string if not found.  Note that the column name showing within the ODGrid could be different than the column heading within _listOrthoChartRows.  Use gridMain.Columns[x].Tag to get the corresponding column header that _listOrthoChartRows uses (displayfield.Description).</summary>
		private string GetValueFromList(OrthoChartRow orthoChartRow,string columnHeading) {
			if(orthoChartRow is null) {
				return "";
			}
			string sigColumnName=_listDisplayFieldsOrth.FirstOrDefault(x => x.InternalName=="Signature")?.Description??"";
			if(columnHeading==sigColumnName) {
				return orthoChartRow.Signature;
			}
			OrthoChart orthoChart=orthoChartRow.ListOrthoCharts.FirstOrDefault(x=>x.FieldName==columnHeading);
			if(orthoChart is null) {
				return "";
			}
			return orthoChart.FieldValue;
		}

		///<summary>Returns a list of displayfields for the current tab.</summary>
		private List<DisplayField> GetDisplayFieldsForCurrentTab() {
			OrthoChartTab orthoChartTab=_listOrthoChartTabs[tabControl.SelectedIndex];
			List<DisplayField> listDisplayFields=
				OrthoChartTabLinks.GetWhere(x => x.OrthoChartTabNum==orthoChartTab.OrthoChartTabNum)//Determines the number of items that will be returned
				.OrderBy(x => x.ItemOrder)//Each tab is ordered based on the ortho tab link entry
				.Select(x => _listDisplayFieldsOrth.FirstOrDefault(y => y.DisplayFieldNum==x.DisplayFieldNum))//Project all corresponding display fields in order
				.Where(x => x!=null)//Can happen when there is an OrthoChartTabLink in the database pointing to an invalid display field.
				.ToList();//Casts the projection to a list of display fields
			return listDisplayFields;
		}

		///<summary>Returns true if the display field column has a pick list</summary>
		private bool HasPickList(string colName) {
			for(int i=0;i<_listDisplayFieldsOrth.Count;i++) {
				if(_listDisplayFieldsOrth[i].Description==colName && !string.IsNullOrEmpty(_listDisplayFieldsOrth[i].PickList)) {
					return true;
				}
			}
			return false;
		}

		///<summary>Returns true if the display field column is provider.</summary>
		private bool HasProvider(string colName) {
			for(int i=0;i<_listDisplayFieldsOrth.Count;i++) {
				if(_listDisplayFieldsOrth[i].Description==colName && _listDisplayFieldsOrth[i].InternalName=="Provider") {
					return true;
				}
			}
			return false;
		}

		///<summary>Sets the value in _listOrthoChartRows for the specified date and column heading.</summary>
		private void SetValueInList(OrthoChartRow orthoChartRow,string newValue,string columnHeading) {
			string sigColumnName=_listDisplayFieldsOrth.FirstOrDefault(x => x.InternalName=="Signature")?.Description??"";
			orthoChartRow.UserNum=_userodCurUser.UserNum;
			if(columnHeading==sigColumnName) {//Signature column was modified
				orthoChartRow.Signature=newValue;
				return;
			}
			OrthoChart orthoChart=orthoChartRow.ListOrthoCharts.FirstOrDefault(x=>x.FieldName==columnHeading);
			if(orthoChart is null) {
				orthoChart=new OrthoChart();
				orthoChart.FieldName=columnHeading;
				orthoChart.FieldValue=newValue;
				orthoChart.OrthoChartRowNum=orthoChartRow.OrthoChartRowNum;
				orthoChart.PatNum=_patient.PatNum;
				orthoChartRow.ListOrthoCharts.Add(orthoChart);
				return;
			}
			orthoChart.FieldValue=newValue;
		}

		private void gridMain_CellSelectionCommitted(object sender,ODGridClickEventArgs e) {
			if(!CanEditRow((OrthoChartRow)gridMain.ListGridRows[gridMain.SelectedCell.Y].Tag)) {
				return;
			}
			_hasChanged=true;
			if(_showSigBox) {
				signatureBoxWrapper.ClearSignature(false);
			}
		}

		private void gridPat_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=Reads_BeginSaves();//READS-ORTHO
			if(gridPat.ListGridRows[e.Row].Tag is PatFieldDef) {//patfield for an existing PatFieldDef
				PatFieldDef patFieldDef=(PatFieldDef)gridPat.ListGridRows[e.Row].Tag;
				PatField patField=PatFields.GetByName(patFieldDef.FieldName,_patFieldArray);
				PatFieldL.OpenPatField(patField,patFieldDef,_patient.PatNum,true);
			}
			else if(gridPat.ListGridRows[e.Row].Tag is PatField) {//PatField for a PatFieldDef that no longer exists
				PatField patField=(PatField)gridPat.ListGridRows[e.Row].Tag;
				using FormPatFieldEdit formPatFieldEdit=new FormPatFieldEdit(patField);
				formPatFieldEdit.IsLaunchedFromOrtho=true;
				formPatFieldEdit.ShowDialog();
			}
			FillGridPat();
		}

		private void butShowDateRange_Click(object sender,EventArgs e) {
			using FormChartViewDateFilter formChartViewDateFilter=new FormChartViewDateFilter();
			formChartViewDateFilter.DateStart=_dateTimeFrom;
			formChartViewDateFilter.DateEnd=_dateTimeTo;
			formChartViewDateFilter.ShowDialog();
			if(formChartViewDateFilter.DialogResult!=DialogResult.OK) {
				return;
			}
			_dateTimeFrom=formChartViewDateFilter.DateStart;
			_dateTimeTo=formChartViewDateFilter.DateEnd; 
			FillDateRange();
			FillGrid();
		}

		private void butAdd_Click(object sender,EventArgs e) {
			FrmOrthoChartAddDate frmOrthoChartAddDate=new FrmOrthoChartAddDate();
			frmOrthoChartAddDate.ShowDialog();
			if(!frmOrthoChartAddDate.IsDialogOK) {
				return;
			}
			SaveAndSetSignatures(gridMain.SelectedCell.Y);
			OrthoChartRow orthoChartRow=new OrthoChartRow();
			orthoChartRow.PatNum=_patient.PatNum;
			orthoChartRow.DateTimeService=frmOrthoChartAddDate.DateSelected;
			orthoChartRow.ProvNum=frmOrthoChartAddDate.ProvNumSelected;
			orthoChartRow.UserNum=_userodCurUser.UserNum;
			orthoChartRow.Signature="";
			orthoChartRow.IsNew=true;
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: added with Save
				orthoChartRow.OrthoChartRowNum=--_orthoChartRowNumNew;
			}
			else {
				OrthoChartRows.Insert(orthoChartRow);
			}
			_listOrthoChartRows.Add(orthoChartRow);
			_listOrthoChartRows=OrthoChartRows.GetInOrder(_listOrthoChartRows);
			OrthoChartLogs.Log($"butAdd_click() New OrthoChartRow was added to the in memory list with OrthoChartNum: {orthoChartRow.OrthoChartRowNum}",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
			_hasChanged=true;
			//Reset date range to show new row.
			_dateTimeFrom=DateTime.MinValue;
			_dateTimeTo=DateTime.MinValue;
			FillDateRange();
			Logger.LogAction("butAdd_Click",LogPath.OrthoChart,() => {
				FillGrid();
			},"FillGrid2");
			gridMain.ScrollToEnd();//When adding a new row, scroll to it.
		}

		private void butUseAutoNote_Click(object sender,EventArgs e) {
			if(gridMain.SelectedCell.X==-1 || gridMain.SelectedCell.X==0 || gridMain.SelectedCell.X==_sigColIdx) {
				MsgBox.Show(this,"Please select an editable Ortho Chart cell first.");
				return;
			}
			if(HasPickList(gridMain.Columns[gridMain.SelectedCell.X].Heading)) {
				MsgBox.Show(this,"Cannot add auto notes to a field with a pick list.");
				return;
			}
			if(HasProvider(gridMain.Columns[gridMain.SelectedCell.X].Heading)) {
				MsgBox.Show(this,"Cannot add auto notes to a field with a provider.");
				return;
			}
			FrmAutoNoteCompose frmAutoNoteCompose=new FrmAutoNoteCompose();
			frmAutoNoteCompose.ShowDialog();
			if(frmAutoNoteCompose.IsDialogOK) {
				Point pointSelectedCell=new Point(gridMain.SelectedCell.X,gridMain.SelectedCell.Y);
				//Add text to current focused cell				
				gridMain.ListGridRows[gridMain.SelectedCell.Y].Cells[gridMain.SelectedCell.X].Text+=frmAutoNoteCompose.StrCompletedNote;
				//Since the redrawing of the row height is dependent on the edit text box built into the ODGrid, we have to manually tell the grid to redraw.
				//This will essentially "refresh" the grid.  We do not want to call FillGrid() because that will lose data in other cells that have not been saved to datatable.
				if(_showSigBox && frmAutoNoteCompose.StrCompletedNote != "") {
					signatureBoxWrapper.ClearSignature(false);
					try {
						SaveSignatureToDict(gridMain.SelectedCell.Y);
					}
					catch(Helper32Exception ex) {
						MessageBox.Show(this,ex.Message);//S3a-14g: a Topaz signature the 32-bit helper lost, as in SaveAndSetSignatures
					}
					DisplaySignature(gridMain.SelectedCell.Y);
				}
				gridMain.BeginUpdate();
				gridMain.EndUpdate();
				gridMain.SetSelected(pointSelectedCell);
				_hasChanged=true;
			}
		}

		private void butChangeUser_Click(object sender,EventArgs e) {
			int idxRow=gridMain.SelectedCell.Y;
			if(idxRow==-1) {
				MsgBox.Show(this,"Please select a ortho chart first.");//This shouldn't happen.
				return;
			}
			if(!CanEditRow((OrthoChartRow)gridMain.ListGridRows[idxRow].Tag)) {
				MsgBox.Show(this,"You need either Ortho Chart Edit (full) or Ortho Chart Edit (same user, signed) to edit this ortho chart.");
				return;
			}
			using FormLogOn formLogOnChangeUser=new FormLogOn(isSimpleSwitch:true,isSigBox:true);
			formLogOnChangeUser.ShowDialog();
			if(formLogOnChangeUser.DialogResult!=DialogResult.OK) {
				return;
			}
			if(!CanSignerChange(formLogOnChangeUser.UserodSimpleSwitch,formLogOnChangeUser.IsDomainAuthenticated)) {
				return;
			}
			if(formLogOnChangeUser.IsDomainAuthenticated && !ClinicalCalls.IsOn()) {//else the API writes it
				SecurityLogs.MakeLogEntry(EnumPermType.OrthoChartEditUser,_patient.PatNum,
					DomainLogin.GetSwitchLogText(Lan.g(this,"Ortho chart"),_userodCurUser,formLogOnChangeUser.UserodSimpleSwitch,isDomainAuthenticated:true));
			}
			long userNumOld=_userodCurUser.UserNum;
			_userodCurUser=formLogOnChangeUser.UserodSimpleSwitch;
			long userNumNew=_userodCurUser.UserNum;//_curUser.UserNum is now the changed user.
			EnableSignatureBox(_userodCurUser);
			ClearSignature(idxRow);
			textUser.Text=_userodCurUser.UserName; //update user textbox.
			if(userNumNew==userNumOld) {//Current user is the same as the changed user. Don't update DB.
				_changedUser=true;//Someone else previously signed an orthorow and the current user wants to sign, even though they're already in control.
				return;
			}
			//Current user had a lock and lost it
			//so we need to also change the userLocked here and in db
			//-5 means user changed locally on form, and is held while the switch is in effect (25.1). Do not call SaveToDb() on other instance of OD.
			if(!SetupListsL.TrySave(() => SetLock(PatientNotes.ORTHO_LOCK_LOCAL_SWITCH))) {
				return;
			}
			_userNumLocked=_userodCurUser.UserNum;			
			labelLocked.Text="Locked by: "+Userods.GetName(_userodCurUser.UserNum);
			_isLockedByMe=true;//Changed user now has a lock.
			_changedUser=true;//User in control has changed locally on this form.
			//controls are already unlocked
			//SaveToDb();//So that other users can see the changes.
			//Decided that the above line was too complex.  Because then we would need to FillGrid followed by adding new OrthoChartRow.
		}

		///<summary>MA-ROUTE-CHART: whether this user signs here from now on: through the OpenPMS API they sign in there too, for this window. The save names everyone who entered or
		///signed a row.</summary>
		private bool CanSignerChange(Userod userod,bool isDomainAuthenticated) {
			if(!ClinicalCalls.IsOn() || userod.UserNum==_userodCurUser.UserNum) {
				return true;
			}
			List<ApiSigner> listSigners=_apiSigners.GetAll();
			if(listSigners.Count>=OrthoSaves.MAX_SIGNERS && userod.UserNum!=Security.CurUser.UserNum && !listSigners.Exists(x => x.UserNum==userod.UserNum)) {
				MsgBox.Show(this,"Ten people have signed in here already. Save this chart and open it again.");
				return false;
			}
			return SignerL.TryChange(this,_apiSigners,1,_userodCurUser,userod,isDomainAuthenticated,ApiSignerPlace.OrthoChart,_patient.PatNum,apiArea:ApiArea.Clinical);
		}

		private void EnableSignatureBox(Userod userodCurUser) {
			bool canUserSignNote=Userods.CanUserSignNote(userodCurUser);//only show if user can sign
			signatureBoxWrapper.Enabled=canUserSignNote;
			labelPermAlert.Visible=!canUserSignNote;
			if(canUserSignNote) {
				signatureBoxWrapper.UserSig=userodCurUser;//For electronic signature stamp. [E]
			}
		}

		private void butAudit_Click(object sender,EventArgs e) {
			List<AuditLine> listAuditLines;
			try {
				listAuditLines=AuditTrails.GetRecord(AuditRecordKind.OrthoChart,_patient.PatNum,0);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"There was a problem loading the Audit Trail."),ex);
				return;
			}
			List<AuditLine> listAuditLinesOrthoChart=listAuditLines.FindAll(x => x.PermName!=EnumPermType.PatientFieldEdit.ToString());
			SortedDictionary<DateTime,List<AuditLine>> dictDatesOfServiceLogEntries=new SortedDictionary<DateTime,List<AuditLine>>();
			//Add all dates from grid first, some may not have audit trail entries, but should be selectable from FormAO
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				DateTime date=((OrthoChartRow)gridMain.ListGridRows[i].Tag).DateTimeService;
				if(dictDatesOfServiceLogEntries.ContainsKey(date)) {
					continue;
				}
				dictDatesOfServiceLogEntries.Add(date,new List<AuditLine>());
			}
			//Add Ortho Audit Trail Entries
			for(int i=0;i<listAuditLinesOrthoChart.Count;i++) {
				DateTime dateCur=listAuditLinesOrthoChart[i].DateService;
				if(!dictDatesOfServiceLogEntries.ContainsKey(dateCur)) {
					dictDatesOfServiceLogEntries.Add(dateCur,new List<AuditLine>());
				}
				dictDatesOfServiceLogEntries[dateCur].Add(listAuditLinesOrthoChart[i]);//add entry to existing list.
			}
			using FormAuditOrtho formAuditOrtho=new FormAuditOrtho();
			formAuditOrtho.DictDateOrthoLogs=dictDatesOfServiceLogEntries;
			formAuditOrtho.ListAuditLines.AddRange(listAuditLines.FindAll(x => x.PermName==EnumPermType.PatientFieldEdit.ToString()));
			formAuditOrtho.ShowDialog();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			OrthoChartRow orthoChartRowSelected=gridMain.SelectedTag<OrthoChartRow>();
			if(orthoChartRowSelected==null) {
				MsgBox.Show(this,"Please select an Ortho Chart row first.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.OrthoChartEditFull,orthoChartRowSelected.DateTimeService,false)) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete entire row?")) {
				return;
			}
			List<DisplayField> listDisplayFields=GetDisplayFieldsForCurrentTab();
			List<string> listFieldNamesToDelete=listDisplayFields.Select(x => x.Description).ToList();
			OrthoChartLogs.Log("butDelete_Click() we have deleted OrthoChartRows",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
			orthoChartRowSelected.ListOrthoCharts.RemoveAll(x => listFieldNamesToDelete.Contains(x.FieldName));
			if(orthoChartRowSelected.ListOrthoCharts.IsNullOrEmpty()) {
				_listOrthoChartRows.RemoveAll(x => x.OrthoChartRowNum==orthoChartRowSelected.OrthoChartRowNum);
			}
			FillGrid();
			_hasChanged=true;
		}

		private int _pagesPrinted;
		private int _headingPrintH;
		private List<OrthoChartTab> _listOrthoChartTabs;

		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			PrintDocument printDocument=new PrintDocument();
			printDocument.PrintPage += new PrintPageEventHandler(this.pd_PrintPage);
			printDocument.DefaultPageSettings.Margins=new Margins(25,25,40,40);
			if(!PrinterL.HasValidSettings()) {
				return;
			}
			if(printDocument.DefaultPageSettings.PrintableArea.Height==0) {
				printDocument.DefaultPageSettings.PaperSize=new PaperSize("default",850,1100);
			}
			if(gridMain.Columns.WidthAll()>800) {
				//a new feature will need to be implemented to handle when columns widths are greater than 1050
				printDocument.DefaultPageSettings.Landscape=true;
			}
			try {
			//TODO: Implement ODprintout pattern
				if(ODBuild.IsDebug()) {
					using FormRpPrintPreview formRpPrintPreview = new FormRpPrintPreview(printDocument);
					formRpPrintPreview.ShowDialog();
				}
				else {
					if(PrinterL.SetPrinter(printDocument,PrintSituation.Default,PrintedItem.OfPatient(PrintedKind.OrthoChart,_patient.PatNum))) {
						printDocument.Print();
					}
				}
			}
			catch {
				MessageBox.Show(Lan.g(this,"Printer not available"));
			}
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangleBounds=e.MarginBounds;
			Graphics g=e.Graphics;
			string text;
			using Font fontHeading = new Font("Arial",13,FontStyle.Bold);
			using Font fontSubHeading = new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangleBounds.Top;
			#region printHeading
			//========== TITLE ==========
			string title=_listOrthoChartTabs[0].TabName;
			g.DrawString(title,fontHeading,Brushes.Black,400-g.MeasureString(title,fontHeading).Width/2,yPos);
			yPos+=(int)g.MeasureString(title,fontHeading).Height;
			if(_listOrthoChartTabs.Count>1) {
				OrthoChartTab orthoChartTab=_listOrthoChartTabs[tabControl.SelectedIndex];
				//========== SUBHEADING ==========
				text=orthoChartTab.TabName;//The tab selected will be the subheading. 
				g.DrawString(text,fontSubHeading,Brushes.Black,400-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				//========== DATE ==========
				text=DateTime.Today.ToShortDateString();
				g.DrawString(text,fontSubHeading,Brushes.Black,800-g.MeasureString(text,fontSubHeading).Width,yPos);
				//========== PATIENT NAME ==========
				yPos+=(int)g.MeasureString(text,fontSubHeading).Height;
				text=_patient.GetNameFL();//name
				if(g.MeasureString(text,fontSubHeading).Width>700) {
					//extremely long name
					text=_patient.GetNameFirst()[0]+". "+_patient.LName;//example: J. Sparks
				}
				string[] stringArrayHeaderText={ text };
				text=stringArrayHeaderText[0];
				g.DrawString(text,fontSubHeading,Brushes.Black,400-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				//========== PAGE NUMBER ==========
				text="Page "+(_pagesPrinted+1);
				g.DrawString(text,fontSubHeading,Brushes.Black,800-g.MeasureString(text,fontSubHeading).Width,yPos);
			}
			else {
				//========== PATIENT NAME ==========
				text=_patient.GetNameFL();//name
				if(g.MeasureString(text,fontSubHeading).Width>700) {
					//extremely long name
					text=_patient.GetNameFirst()[0]+". "+_patient.LName;//example: J. Sparks
				}
				string[] stringArrayHeaderText={ text };
				text=stringArrayHeaderText[0];
				g.DrawString(text,fontSubHeading,Brushes.Black,400-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				//========== DATE ==========
				text=DateTime.Today.ToShortDateString();
				g.DrawString(text,fontSubHeading,Brushes.Black,800-g.MeasureString(text,fontSubHeading).Width,yPos);
				yPos+=(int)g.MeasureString(text,fontSubHeading).Height;
				//========== PAGE NUMBER ==========
				text="Page "+(_pagesPrinted+1);
				g.DrawString(text,fontSubHeading,Brushes.Black,800-g.MeasureString(text,fontSubHeading).Width,yPos);
			}
			yPos+=20;
			_headingPrintH=yPos;
			#endregion
			//========== MAIN GRID ==========
			yPos=gridMain.PrintPage(g,_pagesPrinted,rectangleBounds,_headingPrintH,true);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			//S3a-14g: the selected row's signature is read first, before the lock is released or anything is written: a Topaz signature the 32-bit
			//helper lost stops here, with the message, and the window stays open (before, the failure ended the program).
			if(_showSigBox && gridMain.SelectedCell.Y!=-1) {
				try {
					SaveSignatureToDict(gridMain.SelectedCell.Y);
				}
				catch(Helper32Exception ex) {
					MessageBox.Show(this,ex.Message);
					return;
				}
			}
			//The only way you can click ok is if you have a lock control. It is given back last: a user who takes it loads the chart then, and must get what is saved here.
			if(!_hasChanged && !signatureBoxWrapper.SigChanged) {
				if(!ClinicalL.TrySave(DeleteRowsIfEmpty)) {
					return;
				}
				FreeLock();
				DialogResult=DialogResult.OK;
				CloseIfNonModal();
				return;
			}
			if(!ClinicalL.TrySave(() => SaveToDb(isSignatureInDict:true))) {//the signature was put in the row above
				return;
			}
			FreeLock();
			DialogResult=DialogResult.OK;
			OrthoChartSaved?.Invoke(_patient.PatNum);
			CloseIfNonModal();
		}

		///<summary>Used in 4 places: timerLock_tick (if someone took control from us), OK_click, and FormClosing. It the first case, where the form remains open, it's immediately followed by OrthoChartRows.GetAllForPatient to get data from from db.
		///Throws a Helper32Exception for a Topaz signature the 32-bit helper lost, before anything is written (S3a-14g); isSignatureInDict when the
		///caller already put the selected row's signature in its row (SaveSignatureToDict).</summary>
		private void SaveToDb(bool isSignatureInDict=false,bool isTakenOver=false){
			if(_showSigBox && gridMain.SelectedCell.Y != -1 && !isSignatureInDict) {
				SaveSignatureToDict(gridMain.SelectedCell.Y);
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: what changed, in one save; the API keeps no row without a value. Taken over, the window is not held longer than this.
				OrthoSaves.SaveChart(this,_patient.PatNum,_listOrthoChartRows,_listOrthoChartRowsLoaded,_listDisplayFieldsOrth,isTakenOver,
					isTakenOver || PatientNoteL.IsLogOffForced ? TimeSpan.FromSeconds(10) : (TimeSpan?)null,_apiSigners);//a log-off by the program is not held up either
				return;
			}
			List<OrthoChart> listOrthoChartsNew=new List<OrthoChart>();
			List<long> listOrthChartRowNumsToDelete=new List<long>();
			for(int i=0;i<_listOrthoChartRows.Count;i++){
				if(_listOrthoChartRows[i].ListOrthoCharts.IsNullOrEmpty() || _listOrthoChartRows[i].ListOrthoCharts.All(x => string.IsNullOrEmpty(x.FieldValue))) {
					//Delete orthochartrows that are empty.
					listOrthChartRowNumsToDelete.Add(_listOrthoChartRows[i].OrthoChartRowNum);
					continue;
				}
				listOrthoChartsNew.AddRange(_listOrthoChartRows[i].ListOrthoCharts);//add cells
			}
			List<OrthoChartRow> listOrthoChartRowsFiltered=_listOrthoChartRows.FindAll(x => !listOrthChartRowNumsToDelete.Contains(x.OrthoChartRowNum));
			OrthoChartLogs.Log("SaveToDb(), Individual Insert, Update, and Delete entries will be logged separately.",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
			OrthoCharts.Sync(_patient,_listOrthoChartRows,listOrthoChartsNew,_listDisplayFieldsOrth);
			OrthoChartRows.Sync(listOrthoChartRowsFiltered,_patient.PatNum);//This sync will delete rows not present in the list.
		}

		///<summary>Used when user clicks cancel or [X], so a full sync is not done, but we still need to get rid of any empty rows.</summary>
		private void DeleteRowsIfEmpty() {
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
				if(_listOrthoChartRowsLoaded.Exists(x => x.DateTimeService.Date==DateTime.Today && x.ListOrthoCharts.All(y => string.IsNullOrEmpty(y.FieldValue)))) {
					OrthoSaves.CloseDay(_patient.PatNum,_apiSigners.Get());
				}
				return;
			}
			if(_listOrthoChartRows.Count==0) {
				return;
			}
			for(int i=0;i<_listOrthoChartRows.Count;i++) {
				if(_listOrthoChartRows[i].DateTimeService.Date!=DateTime.Today) {
					continue;
				}
				if(_listOrthoChartRows[i].ListOrthoCharts.IsNullOrEmpty() || _listOrthoChartRows[i].ListOrthoCharts.All(x => string.IsNullOrEmpty(x.FieldValue))) {
					OrthoChartRows.Delete(_listOrthoChartRows[i].OrthoChartRowNum);
				}
			}
		}

		private void FormOrthoChart_FormClosing(object sender,FormClosingEventArgs e) {
			//25.3: the window is non-modal, so DialogResult alone no longer tells a user close from a program close (OrthoChartWindowRules).
			OrthoChartClosingPath orthoChartClosingPath=OrthoChartWindowRules.GetClosingPath(Modal,DialogResult,e.CloseReason,_orthoChartCloseKind);
			if(orthoChartClosingPath==OrthoChartClosingPath.DeferToOwner) {
				return;//The main window's FormClosing calls CloseOpenForms, which asks about unsaved edits and then closes this window.
			}
			if(orthoChartClosingPath==OrthoChartClosingPath.AskThenDiscard) {//[X], Esc, Alt+F4. Before 25.3: DialogResult==DialogResult.Cancel.
				if(_isReadOnly){//Form was opened in read only mode so don't warn about unsaved changes.
					return;
				}
				if(_hasChanged || signatureBoxWrapper.SigChanged){
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Unsaved changes will be lost.")) {
						DialogResult=DialogResult.None;//A window shown with Show() keeps the Cancel that [X] set; a later close must not see it.
						e.Cancel=true;
						return;
					}
				}
				if(_isLockedByMe) {
					ClinicalL.TrySave(DeleteRowsIfEmpty);//refused, the window closes all the same: nothing entered is lost
					FreeLock();
				}
			}
			signatureBoxWrapper?.SetTabletState(0);
			if(orthoChartClosingPath!=OrthoChartClosingPath.Program){//Before 25.3: DialogResult!=DialogResult.None.
				return;
			}
			//Must be closing automatically without user input. Example: auto shutdown.
			//25.3: also log off, program close and a merged or deleted patient, now that the window can stay open in the background.
			if(!_isLockedByMe) {
				//this user does not have a lock, so nothing to save.
				return;//Saving or unlocking here would overwrite or release another user's lock.
			}
			//Form was opened in read only mode so we don't want to SaveToDb or unlock.
			if(_isReadOnly){//Clicking cancel or [X] sets DialogResult.Cancel so we shouldn't get here, but just in case.
				return;
			}
			OrthoChartCloseActions orthoChartCloseActions=OrthoChartWindowRules.GetCloseActions(OrthoChartWindowRules.GetProgramCloseKind(_orthoChartCloseKind),
				_isLockedByMe,_isReadOnly);
			if(orthoChartCloseActions.DoSave) {
				ActiveControl=null;//Ends an edit in progress so it counts (gridMain_CellLeave).
				try {
					SaveToDb();//There may be nothing to save, but this also gets rid of extra empty row.
				}
				catch(Helper32Exception ex) {
					TellNotSaved(ex.Message,isSaidAnyway:true);//S3a-14g: a Topaz signature the 32-bit helper lost; nothing was written
				}
				catch(ApiException ex) {//MA-ROUTE-CHART
					TellNotSaved(SetupListsL.GetText(ex),ex.IsMaybeDone);
				}
			}
			if(orthoChartCloseActions.DoDeleteEmptyRows) {
				ClinicalL.TrySave(DeleteRowsIfEmpty);
			}
			if(orthoChartCloseActions.DoReleaseLock) {
				FreeLock();
				_isLockedByMe=false;//Windows asks before it ends the session; if it then does not, the window stays open and no longer holds the lock.
			}
		}

		///<summary>TYPED-TEXT: the window closes, and what was changed in it was not saved: it is shown to be copied, or, when the program logs off by itself, at the user's next sign-in.
		///Nothing of it is written into the chart later: somebody else may have entered newer values by then.</summary>
		private void TellNotSaved(string reason,bool isMaybeSaved=false,bool isSaidAnyway=false) {
			string text=GetTextNotSaved(reason,isMaybeSaved);
			if(text!="") {//else there was only an empty row to take away
				_typedTextOwner.Tell(text);
			}
			else if(isSaidAnyway) {//the signature alone was changed
				_typedTextOwner.Tell(reason);
			}
		}

		///<summary>"" when nothing was changed.</summary>
		private string GetTextNotSaved(string reason,bool isMaybeSaved) {
			string textChanges=OpenPmsDentalBusiness.Api.Clinical.OrthoSaves.GetTextOfChanges(_listOrthoChartRows,_listOrthoChartRowsLoaded,_listDisplayFieldsOrth);
			if(textChanges=="") {
				return "";
			}
			string heading=isMaybeSaved ? Lan.g(this,"The changes to an ortho chart may have been saved, or not. Look at the ortho chart before you enter them again.")
				: Lan.g(this,"The changes to an ortho chart were not saved.");
			return heading+"\r\n"+reason+"\r\n\r\n"+_patient.GetNameFL()+"\r\n"+textChanges;
		}

		#region Non-modal window (25.3)
		///<summary>The open window of each patient, by PatNum. Open Dental 25.3: the Ortho Chart no longer blocks the rest of the program, and each
		///patient has at most one window.</summary>
		private static Dictionary<long,FormOrthoChart> _dictFormsOpenByPatNum=new Dictionary<long,FormOrthoChart>();
		///<summary>Guards _dictFormsOpenByPatNum: a forced close (MarkAllForForcedClose) can run on a background thread.</summary>
		private static readonly object _lockDictFormsOpen=new object();
		///<summary>Raised with the PatNum after this window wrote the chart to the database.</summary>
		public event Action<long> OrthoChartSaved;
		///<summary>How this window is being closed. UserCancel (a user close, which asks about unsaved edits) unless the program set another kind
		///right before closing it: MarkAllForForcedClose, the log off prompt or the patient check. See OrthoChartWindowRules.GetClosingPath.</summary>
		private OrthoChartCloseKind _orthoChartCloseKind=OrthoChartCloseKind.UserCancel;
		///<summary>The patient's status when the window opened. A change to archived (a merge does that) or deleted closes the window.</summary>
		private PatientStatus _patStatusAtOpen;
		private bool _isClosingForPatientGone;

		///<summary>Opens the patient's ortho chart without blocking the program, owned by formOwner (the main window), on the given tab. If the patient
		///already has a window, brings it to the front on that tab instead. actionSaved (can be null) runs with the PatNum each time the window saves.
		///</summary>
		public static FormOrthoChart ShowNonModal(Form formOwner,Patient patient,int tabIndex,Action<long> actionSaved) {
			if(patient==null) {
				return null;
			}
			FormOrthoChart formOrthoChart=GetOpenForPatient(patient.PatNum);
			if(formOrthoChart!=null) {
				formOrthoChart.OrthoChartSaved-=actionSaved;//Never twice.
				formOrthoChart.OrthoChartSaved+=actionSaved;
				formOrthoChart.SelectTab(tabIndex);
				if(formOrthoChart.WindowState==FormWindowState.Minimized) {
					formOrthoChart.WindowState=FormWindowState.Normal;
				}
				formOrthoChart.BringToFront();
				formOrthoChart.Activate();
				return formOrthoChart;
			}
			formOrthoChart=new FormOrthoChart(patient,tabIndex);
			formOrthoChart.OrthoChartSaved+=actionSaved;
			long patNum=patient.PatNum;
			formOrthoChart.FormClosed+=(sender,e) => {
				lock(_lockDictFormsOpen) {
					if(_dictFormsOpenByPatNum.TryGetValue(patNum,out FormOrthoChart formOrthoChartOpen) && formOrthoChartOpen==sender) {
						_dictFormsOpenByPatNum.Remove(patNum);
					}
				}
			};
			lock(_lockDictFormsOpen) {
				_dictFormsOpenByPatNum[patNum]=formOrthoChart;
			}
			if(formOwner==null || formOwner.IsDisposed) {
				formOrthoChart.Show();
			}
			else {
				formOrthoChart.Show(formOwner);
			}
			return formOrthoChart;
		}

		///<summary>The patient's open window, or null.</summary>
		public static FormOrthoChart GetOpenForPatient(long patNum) {
			lock(_lockDictFormsOpen) {
				if(!_dictFormsOpenByPatNum.TryGetValue(patNum,out FormOrthoChart formOrthoChart)) {
					return null;
				}
				if(formOrthoChart==null || formOrthoChart.IsDisposed) {
					_dictFormsOpenByPatNum.Remove(patNum);
					return null;
				}
				return formOrthoChart;
			}
		}

		///<summary>FB-2d: the open windows as PatientWindows sees them, so a patient change in the main window closes them too, asking first
		///(owner, 2026-12-02: "Yes, same rule"). Yes saves (PromptSave), No and a window without unsaved edits release the lock (PromptDiscard),
		///as the log off prompt does.</summary>
		public static List<IPatientWindow> GetOpenAsPatientWindows() {
			List<IPatientWindow> listPatientWindows=new List<IPatientWindow>();
			List<FormOrthoChart> listFormOrthoCharts=GetOpenWindows();
			for(int i=0;i<listFormOrthoCharts.Count;i++) {
				FormOrthoChart formOrthoChart=listFormOrthoCharts[i];
				listPatientWindows.Add(new PatientWindowOfForm(formOrthoChart,formOrthoChart._patient.PatNum,"Ortho Chart",formOrthoChart._patient.PatNum,
					Lan.g(formOrthoChart,"the ortho chart"),formOrthoChart._patient.GetNameFL(),
					() => OrthoChartWindowRules.NeedsClosePrompt(formOrthoChart._isLockedByMe,formOrthoChart._isReadOnly,
						formOrthoChart._hasChanged || formOrthoChart.signatureBoxWrapper.SigChanged),
					() => formOrthoChart.CloseAs(OrthoChartCloseKind.PromptSave),
					() => formOrthoChart.CloseAs(OrthoChartCloseKind.PromptDiscard)));
			}
			return listPatientWindows;
		}

		///<summary>Closes the window as the given kind (PromptSave or PromptDiscard). False when it is still open; a later close is a user close.</summary>
		private bool CloseAs(OrthoChartCloseKind orthoChartCloseKind) {
			ActiveControl=null;//Ends an edit in progress so it counts (gridMain_CellLeave).
			_orthoChartCloseKind=orthoChartCloseKind;
			Close();
			if(!IsDisposedOrClosed(this)) {
				_orthoChartCloseKind=OrthoChartCloseKind.UserCancel;
				return false;
			}
			return true;
		}

		///<summary>A copy of the open windows, safe to use from any thread.</summary>
		private static List<FormOrthoChart> GetOpenWindows() {
			lock(_lockDictFormsOpen) {
				return _dictFormsOpenByPatNum.Values.Where(x => x!=null && !x.IsDisposed).ToList();
			}
		}

		///<summary>Called by FormOpenDental.CloseOpenForms when the program forces the close (forced or automatic log off, shutdown by another
		///workstation): every open window then closes without asking and keeps its edits, as before 25.3. Can be called from any thread. Without this
		///mark a close is a user close, which asks about unsaved edits.</summary>
		public static void MarkAllForForcedClose() {
			List<FormOrthoChart> listFormOrthoCharts=GetOpenWindows();
			for(int i=0;i<listFormOrthoCharts.Count;i++) {
				FormOrthoChart formOrthoChart=listFormOrthoCharts[i];
				ODException.SwallowAnyException(() => formOrthoChart.InvokeIfRequired(() => formOrthoChart._orthoChartCloseKind=OrthoChartCloseKind.Forced));
			}
		}

		///<summary>Before a log off or program close that the user started: asks about each open window with unsaved edits whether to save them, and
		///closes every window. Returns false when the user chose Cancel, which stops the log off, or a window did not close.</summary>
		public static bool PromptCloseAllForLogOff() {
			List<FormOrthoChart> listFormOrthoCharts=GetOpenWindows();
			for(int i=0;i<listFormOrthoCharts.Count;i++) {
				FormOrthoChart formOrthoChart=listFormOrthoCharts[i];
				bool canClose=true;
				formOrthoChart.InvokeIfRequired(() => canClose=formOrthoChart.PromptCloseForLogOff());
				if(!canClose) {
					return false;
				}
			}
			return true;
		}

		///<summary>Closes this window for a log off or program close that the user started, first asking Save / Don't Save / Cancel when it holds the
		///lock and has unsaved edits. Returns false when the user chose Cancel or the window is still open; a later close is then a user close again.
		///</summary>
		private bool PromptCloseForLogOff() {
			ActiveControl=null;//Ends an edit in progress so it counts (gridMain_CellLeave).
			OrthoChartCloseKind orthoChartCloseKind=OrthoChartCloseKind.PromptDiscard;//Nothing of ours unsaved: release our lock, drop today's empty row.
			if(OrthoChartWindowRules.NeedsClosePrompt(_isLockedByMe,_isReadOnly,_hasChanged || signatureBoxWrapper.SigChanged)) {
				if(WindowState==FormWindowState.Minimized) {
					WindowState=FormWindowState.Normal;
				}
				Activate();
				DialogResult dialogResultSave=MessageBox.Show(this,Lan.g(this,"Save changes to the ortho chart for")+" "+_patient.GetNameFL()+"?",
					Lan.g(this,"Ortho Chart"),MessageBoxButtons.YesNoCancel);
				if(dialogResultSave==DialogResult.Cancel) {
					return false;
				}
				if(dialogResultSave==DialogResult.Yes) {
					orthoChartCloseKind=OrthoChartCloseKind.PromptSave;
				}
			}
			_orthoChartCloseKind=orthoChartCloseKind;
			Close();
			if(!IsDisposedOrClosed(this)) {
				_orthoChartCloseKind=OrthoChartCloseKind.UserCancel;//Never left marked: a later close by the user asks again.
				return false;
			}
			return true;
		}

		///<summary>A window shown with Show() does not close when DialogResult is set.</summary>
		private void CloseIfNonModal() {
			if(!Modal) {
				Close();
			}
		}

		///<summary>Switches to the tab, as asked by a second open of the same patient's chart.</summary>
		private void SelectTab(int tabIndex) {
			if(tabIndex<0 || tabIndex>=tabControl.TabPages.Count || tabControl.SelectedIndex==tabIndex) {
				return;
			}
			tabControl.SelectedIndex=tabIndex;//triggers FillGrid()
		}

		///<summary>Closes the window with a message when its patient was merged into another, archived or deleted while it was open. Returns true when
		///the window is closing. Nothing is saved: the rows belong to another patient after a merge.</summary>
		private bool CloseIfPatientGone() {
			if(_isClosingForPatientGone) {
				return true;
			}
			if(IsReadThroughApi) {//the newest answer says it, and it comes by itself
				if(!_isFilled || !_orthoChartData.IsPatientGone(_patStatusAtOpen)) {
					return false;
				}
				CloseAsPatientGone();
				return true;
			}
			bool isGone;
			try {
				isGone=OrthoChartWindowRules.IsPatientGone(_patStatusAtOpen,
					OrthoChartWindowRules.ToPatientStatus(OrthoChartWindowRules.GetPatStatusNoCache(_patient.PatNum)));
			}
			catch(Exception ex) {
				ex.DoNothing();//For example a lost connection. The lock check below reports that.
				return false;
			}
			if(!isGone) {
				return false;
			}
			CloseAsPatientGone();
			return true;
		}

		private void CloseAsPatientGone() {
			if(_isClosingForPatientGone || IsDisposed) {
				return;
			}
			_isClosingForPatientGone=true;
			timerLocked.Stop();
			OrthoChartLogs.Log("CloseIfPatientGone(), the patient was merged, archived or deleted.",Environment.MachineName,_patient.PatNum,_userodCurUser.UserNum);
			_orthoChartCloseKind=OrthoChartCloseKind.PatientGone;
			MsgBox.Show(this,"This patient was merged into another patient, archived or deleted. The ortho chart will close, and changes that were not saved are not kept.");
			Close();
		}
		#endregion Non-modal window (25.3)

		///<summary>Stores the signature string and whether the signature is Topaz. Use ToString() to store it in the database.
		///This class saves us from adding a IsSigTopaz column to the orthochart table.</summary>
		public class OrthoSignature {
			public bool IsTopaz;
			public string SigString;

			///<summary>Parses a string like "0:ritwq/wV8vlrgUYahhK+RH5UeBFA6W4jCkZdo0cDWd63aZb1S/W3Z4eW5LmchqfgniG23" into a Signature object. 
			///The 1st character is whether or not the signature is Topaz; the 2nd character is a separator; the rest of the string is the signature data.
			///</summary>
			public OrthoSignature(string dbString) {
				if(dbString.Length < 3) {
					IsTopaz=false;
					SigString="";
					return;
				}
				IsTopaz=false;
				if(dbString[0]=='1') {
					IsTopaz=true;
				}
				SigString=dbString.Substring(2);
			}

			public OrthoSignature() {
				IsTopaz=false;
				SigString="";
			}

			///<summary>Gets the signature string from a string like "1:52222559445999975122111500485555". Passing in an empty string will return an empty
			///string.</summary>
			public static string GetSigString(string dbString) {
				if(dbString.Length < 3) {
					return "";
				}
				return dbString.Substring(2);
			}

			///<summary>Converts the object to a string like "0:ritwq/wV8vlrgUYahhK+RH5UeBFA6W4jCkZdo0cDWd63aZb1S/W3Z4eW5LmchqfgniG23". The 1st character
			///is whether or not the signature is Topaz; the 2nd character is a separator; the rest of the string is the signature data.</summary>
			public override string ToString() {
				return (IsTopaz ? "1" : "0")+":"+SigString;
			}
		}
		
	}

}
