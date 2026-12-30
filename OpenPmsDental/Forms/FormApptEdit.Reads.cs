// READS-APPT (docs/port-notes/READS-APPT.md, part 5): Edit Appointment filled from one answer of the OpenPMS API, asked for in the background. Until it is there the window is covered and nothing can be saved.
// A later answer comes only with a save made from the window: it brings the procedures, communications, lab cases, fields and amounts anew and never touches what is typed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TasksArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormApptEdit {
		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Appointments);
		///<summary>0 for a new one that nothing has stored.</summary>
		private readonly long _aptNumOpened;
		private ApiScreen<AppointmentEditQuestion,AppointmentEditData>? _apiScreen;
		private ScreenLoadNotice? _screenLoadNotice;
		private ScreenNoticePanel? _screenNoticePanel;
		///<summary>What the cover keeps from the keyboard; enabled again before the window is filled.</summary>
		private readonly List<Control> _listControlsCovered=new List<Control>();
		///<summary>The newest that the window has taken. Null while the program reads from the database.</summary>
		private AppointmentEditData? _appointmentEditData;
		private bool _isFilling;
		private bool _isFilled;
		private bool _isWatchWanted;
		private bool _isChangedElsewhere;
		///<summary>The window sent a scheduling message after its answer was made.</summary>
		private bool _isSiuSentHere;
		private bool _isCoverageRead;
		///<summary>A procedure was edited: the length is worked out again when the answer has it.</summary>
		private bool _isPatternToCalculate;
		///<summary>Handlers at work; an answer that comes meanwhile is taken after the last of them.</summary>
		private int _countHeld;
		private AppointmentEditData? _appointmentEditDataWaiting;
		private List<Commlog> _listCommlogsOlder=new List<Commlog>();
		private readonly HashSet<long> _hashSetInsSubNumsRepaired=new HashSet<long>();

		#region Opening
		///<summary>Before the controls have handles: later each one, and each one in it, tells Windows by itself that it is disabled, and draws itself again (CLICKS).</summary>
		protected override void SetVisibleCore(bool value) {
			if(value && !IsHandleCreated && IsReadThroughApi) {
				Reads_Disable(this);
			}
			base.SetVisibleCore(value);
		}

		///<summary>Those that are enabled, until the appointment is there: or Tab and Enter would reach them under the cover.</summary>
		private void Reads_Disable(Control controlParent) {
			List<Control> listControls=controlParent.Controls.Cast<Control>().Where(x => x.Enabled).ToList();
			listControls.ForEach(x => x.Enabled=false);
			_listControlsCovered.AddRange(listControls);
		}

		private void Reads_Open() {
			_=Handle;//BeginInvoke needs it
			Control controlParent=butSave.Parent!;
			Reads_Disable(controlParent);//what is not disabled yet
			_screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => controlParent.ClientRectangle) { Bounds=controlParent.ClientRectangle,Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
			LayoutManager.Add(_screenNoticePanel,controlParent);
			_screenNoticePanel.SetNotice(ScreenLoadNoticeKind.Loading,"");//an empty window, not one with empty boxes
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,Reads_Invoke,(screenLoadNoticeKind,text) => {
				if(!_isFilled && screenLoadNoticeKind.In(ScreenLoadNoticeKind.Loading,ScreenLoadNoticeKind.Failed)) {
					_screenNoticePanel.SetNotice(screenLoadNoticeKind,text);
				}
			},Lan.g(this,"Loading..."));
			_apiScreen=new ApiScreen<AppointmentEditQuestion,AppointmentEditData>(new ApiScreenSurroundings { ActionInvoke=Reads_Invoke },"Edit Appointment",
				(appointmentEditQuestion,jsonObject) => new AppointmentEditData(appointmentEditQuestion,jsonObject),Reads_Draw,Reads_StateChanged,x => _isChangedElsewhere=x);
			Disposed+=(sender,e) => {
				_apiScreen.Dispose();
				_screenLoadNotice.Dispose();
			};
			_apiScreen.Ask(_aptNumOpened>0 ? AppointmentEditQuestion.ForStored(_aptNumOpened) : AppointmentEditQuestion.ForNew(_appointment));
		}

		private void Reads_Invoke(Action action) {
			if(IsDisposed || !IsHandleCreated) {
				return;
			}
			try {
				BeginInvoke(action);
			}
			catch(InvalidOperationException) {//closed meanwhile
				return;
			}
		}

		private void Reads_StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(_isFilled || _isFilling) {
				return;//what it shows stays, and can be saved
			}
			if(screenLoadState==ScreenLoadState.Failed && (exception as ApiException)?.Status==404) {
				Reads_Invoke(() => {
					_screenLoadNotice!.Dispose();
					MsgBox.Show(this,"Appointment no longer exists.");
					Reads_CloseUnfilled();
				});
				return;
			}
			_screenLoadNotice!.Tell(screenLoadState,screenLoadState!=ScreenLoadState.Failed ? "" : Lan.g(this,"The appointment cannot be shown now.")+"\r\n"
				+ApiException.GetNoticeText(exception)+"\r\n\r\n"+Lan.g(this,"Open PMS keeps trying. The appointment shows here as soon as there is an answer."));
		}

		///<summary>"" until the window is filled.</summary>
		public string GetPatientName() {
			return _patient?.GetNameLF()??"";
		}

		private void Reads_CloseUnfilled() {
			DialogResult=DialogResult.Cancel;
			if(!Modal) {
				Close();
			}
		}

		private void Reads_Draw(AppointmentEditData appointmentEditData) {
			if(!_isFilled || _countHeld>0) {
				_appointmentEditDataWaiting=appointmentEditData;
				if(!_isFilled && !_isFilling) {
					Reads_Invoke(Reads_Fill);//it can ask and save (an appointment type and its procedures), which a drawing must not
				}
				return;
			}
			Reads_Take(appointmentEditData);
		}

		private void Reads_Fill() {
			AppointmentEditData? appointmentEditData=_appointmentEditDataWaiting;
			if(_isFilled || _isFilling || appointmentEditData==null || IsDisposed || DialogResult!=DialogResult.None) {
				return;
			}
			_appointmentEditDataWaiting=null;
			_isFilling=true;
			_countHeld++;
			try {
				_appointmentEditData=appointmentEditData;
				if(appointmentEditData.Appointment!=null) {
					_appointment=appointmentEditData.Appointment;
				}
				//each control draws itself again for each value, and when it is enabled: here all of them once
				using(Reads_IsAskedWhileFilling() ? null : new DrawPause(butSave.Parent!)) {
					_listControlsCovered.ForEach(x => x.Enabled=true);
					_listControlsCovered.Clear();
					if(!Fill()) {
						return;
					}
					_isFilled=true;
					_screenLoadNotice!.Tell(ScreenLoadState.Shown);
					_screenNoticePanel!.SetNotice(ScreenLoadNoticeKind.None,"");
				}
			}
			finally {
				_isFilling=false;
				if(!_isFilled) {
					_countHeld--;
				}
			}
			textNote.Focus();
			if(_isWatchWanted) {
				WatchUnsavedEdits();
			}
			Reads_EndHold();
			Reads_ReadOlderComms();
			Reads_Repair();
		}

		///<summary>Whether Fill can stop at a window or a message: which appointment type a new one gets, or that the user may not change this one. The window behind it is drawn meanwhile.</summary>
		private bool Reads_IsAskedWhileFilling() {
			if(IsNew) {
				return PrefC.GetBool(PrefName.AppointmentTypeShowPrompt) || _appointment.AppointmentTypeNum!=0;
			}
			return !Security.IsAuthorized(ApptPermissionRules.GetPermToEdit(_appointment.AptStatus),suppressMessage:true);
		}

		private void Reads_FillInsPlans(AppointmentEditData appointmentEditData) {
			bool isOfAppointment=_appointment.AptStatus.In(ApptStatus.Complete,ApptStatus.Broken,ApptStatus.PtNote,ApptStatus.PtNoteCompleted);
			AppointmentEditPlanShown plan1=isOfAppointment ? appointmentEditData.PlanAppt1 : appointmentEditData.PlanPat1;
			AppointmentEditPlanShown plan2=isOfAppointment ? appointmentEditData.PlanAppt2 : appointmentEditData.PlanPat2;
			textInsPlan1.Text=plan1.CarrierName;
			textInsPlan2.Text=plan2.CarrierName;
			if(isOfAppointment) {
				return;
			}
			butInsPlan1.Enabled=false;
			butInsPlan2.Enabled=false;
			_appointment.InsPlan1=plan1.PlanNum;
			_appointment.InsPlan2=plan2.PlanNum;
		}

		///<summary>A coverage of the patient whose plan is gone. The program mends it as a step of its own, once for each.</summary>
		private void Reads_Repair() {
			if(!InsuranceCalls.IsOn() || _appointmentEditData==null) {
				return;
			}
			using IDisposable saves=Reads_Saves();
			foreach(long insSubNum in _appointmentEditData.ListInsSubNumsToRepair.Where(_hashSetInsSubNumsRepaired.Add)) {
				CoverageCalls.Repair(insSubNum);
			}
		}
		#endregion Opening

		#region A later answer
		///<summary>For the whole of a handler that saves or opens a window that does: the save's answer brings this window, and it is taken when the handler has ended. Does nothing while the program reads
		///from the database.</summary>
		private IDisposable Reads_Saves() {
			_countHeld++;
			return new SavesOfWindow(this,ApiSaveScope.For(_apiScreen?.Saved));
		}

		private sealed class SavesOfWindow:IDisposable {
			private readonly FormApptEdit _formApptEdit;
			private readonly ApiSaveScope? _apiSaveScope;
			private readonly AppointmentEditQuestion? _appointmentEditQuestion;
			private bool _isDisposed;

			public SavesOfWindow(FormApptEdit formApptEdit,ApiSaveScope? apiSaveScope) {
				_formApptEdit=formApptEdit;
				_apiSaveScope=apiSaveScope;
				_appointmentEditQuestion=formApptEdit._apiScreen?.Question;
			}

			public void Dispose() {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
				_apiSaveScope?.Dispose();
				if(_formApptEdit._apiScreen?.Question!=_appointmentEditQuestion) {//the appointment was stored on the way: what the handler saved after that did not bring the new question
					_formApptEdit.Reads_AskAnew();
				}
				_formApptEdit.Reads_EndHold();
			}
		}

		private void Reads_EndHold() {
			_countHeld--;
			AppointmentEditData? appointmentEditData=_appointmentEditDataWaiting;
			if(_countHeld>0 || !_isFilled || appointmentEditData==null) {
				return;
			}
			_appointmentEditDataWaiting=null;
			if(!IsDisposed && appointmentEditData==_apiScreen!.Shown) {
				Reads_Take(appointmentEditData);
			}
		}

		///<summary>Everything but what is typed, chosen or ticked.</summary>
		private void Reads_Take(AppointmentEditData appointmentEditData) {
			ApptEdit.LoadData loadData=appointmentEditData.LoadData;
			loadData.ListClaimProcHists=_loadData.ListClaimProcHists;
			_appointmentEditData=appointmentEditData;
			_loadData=loadData;
			if(!_isCoverageRead) {
				_patient=appointmentEditData.Patient;
			}
			if(appointmentEditData.Appointment!=null && appointmentEditData.Appointment.AptNum==_appointment.AptNum) {
				_appointment.ProcDescript=_appointmentOld.ProcDescript=appointmentEditData.Appointment.ProcDescript;
				_appointment.ProcsColored=_appointmentOld.ProcsColored=appointmentEditData.Appointment.ProcsColored;
				//Another change of it is somebody else's: the window's save then goes with the old version, and is told.
				if(_appointmentStored!=null && AppointmentEditData.IsSameButProcedures(_appointmentStored,appointmentEditData.Appointment)) {
					_appointmentStored=appointmentEditData.Appointment.Copy();
					_appointmentStored.ETagShown=appointmentEditData.Appointment.ETagShown;
				}
			}
			_listProceduresForAppointment=loadData.ListProceduresForAppointment;
			_listProcPortions=loadData.ListProcPortions;
			_listAppointments=loadData.ListAppointments;
			_listAppointments.Add(_appointment);
			_tableFields=loadData.TableApppointmentFields;
			FillFields();
			_listLabCases=loadData.ListLabCases;
			textLabCase.Text=GetLabCaseDescript();
			if(!PrefC.GetBool(PrefName.EasyHideDentalSchools)) {
				textRequirement.Text=GetRequirementsText(loadData.ListReqStudents);
			}
			Reads_FillComms();
			FillProcedures();
			if(_isPatternToCalculate) {
				_isPatternToCalculate=false;
				CalculatePatternFromProcs();
			}
			FillPatient();
			CalcEstPatientPortion();
		}

		///<summary>Whether another program knows the appointment from a message. The answer says it; asked for only when that is "no" and a message may have gone out since.</summary>
		private bool Reads_WasHL7MessageSent() {
			if(_appointmentEditData!=null && (_appointmentEditData.IsHL7MessageSent || (!_isChangedElsewhere && !_isSiuSentHere))) {
				return _appointmentEditData.IsHL7MessageSent;
			}
			return HL7Msgs.MessageWasSent(_appointment.AptNum);
		}

		///<summary>For what comes from elsewhere and changes this window's amounts.</summary>
		private void Reads_AskAnew() {
			if(_isFilled && _apiScreen?.Question!=null) {
				_apiScreen.Ask(_apiScreen.Question,isAnew:true);
			}
		}

		///<summary>Added a moment ago: they are in the grid at once, and the answer of the save brings the same rows with their amounts.</summary>
		private void Reads_AddRows(List<Procedure> listProcedures) {
			HashSet<long> hashSetProcNums=_listProceduresForAppointment.Select(x => x.ProcNum).ToHashSet();
			_listProceduresForAppointment.AddRange(listProcedures.Where(x => hashSetProcNums.Add(x.ProcNum)));
		}

		///<summary>What the window's own save did with the procedures. They are not asked for again: with a window that closes nobody needs them, and with one that stays the answer has them.</summary>
		private void Reads_AfterSave(AppointmentPlacedResult appointmentPlacedResult,bool isClosing) {
			HashSet<long> hashSetProcNumsTicked=gridProc.SelectedTags<Procedure>().Select(x => x.ProcNum).ToHashSet();
			foreach(Procedure procedure in _listProceduresForAppointment) {
				bool isTicked=hashSetProcNumsTicked.Contains(procedure.ProcNum);
				if(_isPlanned) {
					procedure.PlannedAptNum=isTicked ? _appointment.AptNum : procedure.PlannedAptNum==_appointment.AptNum ? 0 : procedure.PlannedAptNum;
				}
				else {
					procedure.AptNum=isTicked ? _appointment.AptNum : procedure.AptNum==_appointment.AptNum ? 0 : procedure.AptNum;
				}
				if(appointmentPlacedResult.ProcNumsCompleted.Contains(procedure.ProcNum)) {
					procedure.ProcStatus=ProcStat.C;
				}
			}
			if(!isClosing && appointmentPlacedResult.Appointment!=null) {
				_apiScreen!.Ask(AppointmentEditQuestion.ForStored(_appointment.AptNum));//another question once it is stored; otherwise it costs no call
			}
		}
		#endregion A later answer

		#region Communications
		private void Reads_FillComms() {
			DataTable tableComms=AppointmentEditData.AddOlderComms(_appointmentEditData!.LoadData.TableComms,_listCommlogsOlder);
			if(GetText(tableComms)==GetText(_tableComms)) {
				return;//the grid stays where it is
			}
			_tableComms=tableComms;
			FillComm();
			static string GetText(DataTable table) {
				return string.Join("\n",table.Rows.Cast<DataRow>().Select(x => string.Join("\t",x.ItemArray)));
			}
		}

		///<summary>The answer has the newest; the others follow in the background when there are any.</summary>
		private async void Reads_ReadOlderComms() {
			if(_appointmentEditData?.HasMoreComms!=true) {
				return;
			}
			long patNum=_appointment.PatNum;
			try {
				List<Commlog> listCommlogs=await Task.Run(() => ApiRows.List(new CommlogFilter { PatNum=patNum }));
				if(!IsDisposed) {
					_listCommlogsOlder=listCommlogs;
					Reads_FillComms();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the newest stay
				ApiLog.Write("Edit Appointment: the older communications could not be read: "+ex.GetType().Name);
			}
		}
		#endregion Communications

		#region What only some handlers need
		///<summary>The family, the coverage and its history: once, before a procedure is added or opened. It waits.</summary>
		private void Reads_NeedCoverage() {
			if(!IsReadThroughApi || _isCoverageRead) {
				return;
			}
			ApptEdit.LoadData loadData=ApptEdit.GetCoverage(_appointment.PatNum);
			TakeCoverage(loadData);
			_loadData.ListClaimProcHists=loadData.ListClaimProcHists;
			_isCoverageRead=true;
		}

		///<summary>For procedures that are entered without a window of their own: only while their fees are worked out here (ProcedureSaves.IsLeftToApi).</summary>
		private void Reads_NeedCoverageForEntry() {
			if(!ProcedureSaves.IsLeftToApi(ApiArea.Appointments)) {
				Reads_NeedCoverage();
			}
		}

		///<summary>Edit Procedure for a stored procedure of the appointment. A window that reads it itself (READS-CHART) needs the coverage and what was used of the benefits only for the window of an estimate: read then.
		///</summary>
		private FormProcEdit Reads_MakeProcEdit(Procedure procedure) {
			(List<ClaimProcHist>,List<ClaimProcHist>) GetHists() {
				Reads_NeedCoverage();
				return (_loadData.ListClaimProcHists,FormProcEdit.GetHistsLoopOfPatient(procedure.ProcNum,_appointment.PatNum));
			}
			if(ProcedureReads.IsOn()) {
				Family family=Patients.GetFamily(_appointment.PatNum);//the appointment's answer has not the columns that the fees need
				return new FormProcEdit(procedure,family.GetPatient(_appointment.PatNum)??_patient,family) { FuncGetClaimProcHists=GetHists };
			}
			(List<ClaimProcHist> listClaimProcHists,List<ClaimProcHist> listClaimProcHistsLoop)=GetHists();
			return new FormProcEdit(procedure,_patient,_family) { ListClaimProcHists=listClaimProcHists,ListClaimProcHistsLoop=listClaimProcHistsLoop };
		}

		///<summary>The description of the appointment, from these procedures. Of the answer the window has what it needs for it.</summary>
		private void Reads_SetProcDescript(List<Procedure> listProcedures) {
			if(IsReadThroughApi) {
				Appointments.SetProcDescriptShown(_appointment,listProcedures,_appointmentEditData?.ProcNumsLingualClassV??new HashSet<long>());
				return;
			}
			Appointments.SetProcDescript(_appointment,listProcedures);
		}

		///<summary>Add: the API works out what a new procedure's fee is, and the window of the procedure reads the coverage itself: nothing of it is asked for here.</summary>
		private static bool IsFeeOfAddFromApi => IsReadThroughApi && AppointmentCalls.IsOn() && ProcedureReads.IsOn();

		private void Reads_AddProc(long codeNum) {
			if(Reads_ComposeProc(codeNum) is (Procedure procedure,Family family)) {
				Routed_AddProc(procedure,family);
			}
		}

		///<summary>A new procedure with its fee, and the family for its window. Null, having said why, without a fee: no window then that would show 0.</summary>
		private (Procedure procedure,Family family)? Reads_ComposeProc(long codeNum) {
			Appointment appointmentShown=GetAppointmentForNewProcs();
			(Procedure procedure,Family family)? composed=null;
			ApiListWindow.TryRead(this,() => {
				Family family=Patients.GetFamily(appointmentShown.PatNum);//the appointment's answer has not all of the patient's columns
				composed=(Procedures.ConstructProcedureForAppt(codeNum,appointmentShown,family.GetPatient(appointmentShown.PatNum)??_patient,ProcedureFees.Lookup),family);
			});
			return composed;
		}

		///<summary>The tasks of the appointment, done or not. False, having said why, when there is no answer.</summary>
		private bool Reads_GetTasks(out List<OpenPmsDentalBusiness.Task> listTasks) {
			if(!TaskReads.IsOn()) {
				listTasks=Tasks.GetMany(_appointment.AptNum);
				return true;
			}
			List<OpenPmsDentalBusiness.Task> listTasksRead=new List<OpenPmsDentalBusiness.Task>();
			long aptNum=_appointment.AptNum;
			bool isRead=ApiListWindow.TryRead(this,() => listTasksRead=TaskSideReads.ReadAppointmentAsync(aptNum,System.Threading.CancellationToken.None).GetAwaiter().GetResult().Select(x => x.Task).ToList());
			listTasks=listTasksRead;
			return isRead;
		}

		///<summary>The answer has the columns that the window shows; a message or another window can need the others.</summary>
		private Patient Reads_GetWholePatient() {
			return !IsReadThroughApi || _isCoverageRead ? _patient : Patients.GetPat(_appointment.PatNum)??_patient;
		}
		#endregion What only some handlers need
	}
}
