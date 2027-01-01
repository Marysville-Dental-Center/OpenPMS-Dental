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
		///<summary>The event stream says at least this often that it lives. An answer that nobody vouched for in that time is read again before Save.</summary>
		private static readonly TimeSpan _timeSpanVouched=TimeSpan.FromSeconds(15);
		///<summary>By number, whether each procedure is stored on this appointment, as of the last answer or of the window's own last save.</summary>
		private Dictionary<long,bool> _dictProcsStored=new Dictionary<long,bool>();
		///<summary>Opened in Edit Procedure from this window since the last answer, and changed there.</summary>
		private readonly HashSet<long> _hashSetProcNumsOwn=new HashSet<long>();
		///<summary>What others did with the procedures while the window was open, taken into the grid already, and neither told nor saved yet.</summary>
		private List<Procedure> _listProcsAddedElsewhere=new List<Procedure>();
		private List<Procedure> _listProcsRemovedElsewhere=new List<Procedure>();
		private List<Procedure> _listProcsGone=new List<Procedure>();
		///<summary>By number, each procedure as the user of this window knows it: as it was first shown, as this window changed it, or as they were told.</summary>
		private readonly Dictionary<long,Procedure> _dictProcsKnown=new Dictionary<long,Procedure>();
		///<summary>What the window's own save may have changed (the provider, the fee, the status): the next answer has it, and it is no news.</summary>
		private readonly HashSet<long> _hashSetProcNumsOwnSave=new HashSet<long>();
		///<summary>Read at the start of this save: the one before it, which got no answer, is not stored.</summary>
		private bool _isUnansweredNotStored;
		///<summary>When the procedures were last read for a save (Environment.TickCount64).</summary>
		private long _tickReadForSave;
		///<summary>The user can answer questions and fill in the broken procedure between the start of a save and its sending: longer than this, and the procedures are looked at once more.</summary>
		private const int MS_READ_FOR_SAVE=2000;
		///<summary>The last save was refused: something may have changed that no event has told yet.</summary>
		private bool _isSaveRefused;
		///<summary>The procedures of a save that may have been done, though no answer came, and the appointment as it was to be: what is stored like that is this window's own change, not somebody else's. Null for none.
		///</summary>
		private HashSet<long>? _hashSetProcNumsInDoubt;
		private Appointment? _appointmentInDoubt;
		///<summary>The description of the appointment's procedures as of the last answer or of the window's own last save. Null: not read.</summary>
		private string? _procDescriptRead;
		///<summary>Read just before a save, ahead of the window's own reading: an answer asked for earlier can still come, and is not drawn.</summary>
		private bool _isReadAhead;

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
			if(_isReadAhead) {
				Reads_Invoke(() => {//whether it is the newest is known once it is drawn
					if(IsDisposed || !_isReadAhead || appointmentEditData!=_apiScreen!.Shown || !_apiScreen.IsCurrent) {
						return;//a newer one is on its way
					}
					_isReadAhead=false;
					Reads_Draw(appointmentEditData);
				});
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
					_procDescriptRead=_appointment.ProcDescript;
				}
				OpeningWindow.Fill(this,() => {
					//each control draws itself again for each value, and when it is enabled: here all of them once
					using(Reads_IsAskedWhileFilling() ? null : new DrawPause(butSave.Parent!)) {
						_listControlsCovered.ForEach(x => x.Enabled=true);
						_listControlsCovered.Clear();
						if(!Fill()) {
							return;
						}
						_isFilled=true;
						Reads_KeepStoredProcedures();
						_listProceduresForAppointment.ForEach(x => _dictProcsKnown[x.ProcNum]=x.Copy());
						_screenLoadNotice!.Tell(ScreenLoadState.Shown);
						_screenNoticePanel!.SetNotice(ScreenLoadNoticeKind.None,"");
					}
				},() => Reads_Disable(butSave.Parent!));
				if(!_isFilled) {
					return;//it said why, and closes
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
				Reads_Draw(appointmentEditData);
			}
		}

		///<summary>Everything but what is typed, chosen or ticked; the ticks follow what others did with a procedure that the user left as it was (AppointmentProceduresMerge).</summary>
		private void Reads_Take(AppointmentEditData appointmentEditData) {
			ApptEdit.LoadData loadData=appointmentEditData.LoadData;
			loadData.ListClaimProcHists=_loadData.ListClaimProcHists;
			_appointmentEditData=appointmentEditData;
			_loadData=loadData;
			if(!_isCoverageRead) {
				_patient=appointmentEditData.Patient;
			}
			Reads_KeepKnownProcedures(appointmentEditData);
			if(appointmentEditData.Appointment!=null && appointmentEditData.Appointment.AptNum==_appointment.AptNum) {
				_appointment.ProcDescript=_appointmentOld.ProcDescript=appointmentEditData.Appointment.ProcDescript;
				_appointment.ProcsColored=_appointmentOld.ProcsColored=appointmentEditData.Appointment.ProcsColored;
				_procDescriptRead=appointmentEditData.Appointment.ProcDescript;
				//Another change of it is somebody else's: the window's save then goes with the old version, and is told.
				if(_appointmentStored!=null && (AppointmentEditData.IsSameButProcedures(_appointmentStored,appointmentEditData.Appointment)
					|| (_appointmentInDoubt!=null && AppointmentEditData.IsSameButProcedures(_appointmentInDoubt,appointmentEditData.Appointment))))
				{
					_appointmentStored=appointmentEditData.Appointment.Copy();
					_appointmentStored.ETagShown=appointmentEditData.Appointment.ETagShown;
				}
			}
			foreach(Procedure procedure in loadData.ListProceduresForAppointment.Where(x => _hashSetProcNumsInDoubt!=null && _hashSetProcNumsInDoubt.Contains(x.ProcNum)==Reads_IsOnAppointment(x))) {
				_dictProcsStored[procedure.ProcNum]=Reads_IsOnAppointment(procedure);//as the save without an answer was to leave it
			}
			AppointmentProceduresMerge appointmentProceduresMerge=new AppointmentProceduresMerge(_dictProcsStored,_listProceduresForAppointment,loadData.ListProceduresForAppointment,Reads_IsOnAppointment,
				gridProc.SelectedTags<Procedure>().Select(x => x.ProcNum).ToHashSet(),_hashSetProcNumsOwn);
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
			Reads_TakeMerge(appointmentProceduresMerge);
			if(_isPatternToCalculate) {
				_isPatternToCalculate=false;
				CalculatePatternFromProcs();
			}
			FillPatient();
			CalcEstPatientPortion();
		}

		#region Procedures that others changed
		private bool Reads_IsOnAppointment(Procedure procedure) {
			return _appointment.AptNum>0 && (_isPlanned ? procedure.PlannedAptNum : procedure.AptNum)==_appointment.AptNum;
		}

		///<summary>After an answer and after the window's own save: _listProceduresForAppointment is as stored.</summary>
		private void Reads_KeepStoredProcedures() {
			_dictProcsStored=_listProceduresForAppointment.GroupBy(x => x.ProcNum).ToDictionary(x => x.Key,x => Reads_IsOnAppointment(x.First()));
			_hashSetProcNumsOwn.Clear();
		}

		///<summary>Of an answer that is being taken: what is new in the grid, and what this window changed itself, the user knows. Anything else that is another now stays news until they are told.</summary>
		private void Reads_KeepKnownProcedures(AppointmentEditData appointmentEditData) {
			//A save that got no answer is stored, by its status or by all of its values: a status or a provider that it chose is the procedures' too.
			bool isInDoubtStored=_appointmentInDoubt!=null && _hashSetProcNumsInDoubt!=null && appointmentEditData.Appointment!=null
				&& ((_appointmentStored!=null && _appointmentInDoubt.AptStatus!=_appointmentStored.AptStatus && _appointmentInDoubt.AptStatus==appointmentEditData.Appointment.AptStatus)
					|| AppointmentEditData.IsSameButProcedures(_appointmentInDoubt,appointmentEditData.Appointment));
			bool isAllOfInDoubt=isInDoubtStored && (_appointmentStored==null || _appointmentInDoubt!.AptStatus!=_appointmentStored.AptStatus || _appointmentInDoubt.ProvNum!=_appointmentStored.ProvNum
				|| _appointmentInDoubt.ProvHyg!=_appointmentStored.ProvHyg);
			foreach(Procedure procedure in appointmentEditData.LoadData.ListProceduresForAppointment) {
				bool isOfInDoubt=isInDoubtStored && _hashSetProcNumsInDoubt!.Contains(procedure.ProcNum) && (isAllOfInDoubt || !(_dictProcsStored.TryGetValue(procedure.ProcNum,out bool isOn) && isOn));
				if(isOfInDoubt || _hashSetProcNumsOwn.Contains(procedure.ProcNum) || _hashSetProcNumsOwnSave.Contains(procedure.ProcNum) || !_dictProcsKnown.ContainsKey(procedure.ProcNum)) {
					_dictProcsKnown[procedure.ProcNum]=procedure.Copy();
				}
			}
			_hashSetProcNumsOwnSave.Clear();
		}

		///<summary>Of those that are ticked and still there, what is another now than the user knows it.</summary>
		private List<ProcedureChangedElsewhere> Reads_GetChanged(IEnumerable<Procedure> enumerableProceduresNow) {
			HashSet<long> hashSetTicked=gridProc.SelectedTags<Procedure>().Select(x => x.ProcNum).ToHashSet();
			return enumerableProceduresNow.Where(x => hashSetTicked.Contains(x.ProcNum) && _dictProcsKnown.ContainsKey(x.ProcNum) && !_hashSetProcNumsOwn.Contains(x.ProcNum))
				.Select(x => ProcedureChangedElsewhere.Compare(_dictProcsKnown[x.ProcNum],x)).OfType<ProcedureChangedElsewhere>().ToList();
		}

		///<summary>The grid has the new rows, ticked as before.</summary>
		private void Reads_TakeMerge(AppointmentProceduresMerge appointmentProceduresMerge) {
			Reads_KeepStoredProcedures();
			void Tick(List<Procedure> listProcedures,bool isTicked) {
				HashSet<long> hashSetProcNums=listProcedures.Select(x => x.ProcNum).ToHashSet();
				for(int i=0;i<gridProc.ListGridRows.Count;i++) {
					if(hashSetProcNums.Contains(((Procedure)gridProc.ListGridRows[i].Tag).ProcNum)) {
						gridProc.SetSelected(i,isTicked);
					}
				}
			}
			Tick(appointmentProceduresMerge.Added,true);
			Tick(appointmentProceduresMerge.Removed,false);
			_listProcNumsAttachedStart.AddRange(appointmentProceduresMerge.Added.Select(x => x.ProcNum).Except(_listProcNumsAttachedStart).ToList());//not scheduled by this window: no automation for them
			void Remember(List<Procedure> listTo,List<Procedure> listOpposite,List<Procedure> listProcedures) {
				foreach(Procedure procedure in listProcedures) {
					if(listOpposite.RemoveAll(x => x.ProcNum==procedure.ProcNum)==0) {//else it is as it was
						listTo.Add(procedure);
					}
				}
			}
			Remember(_listProcsAddedElsewhere,_listProcsRemovedElsewhere,appointmentProceduresMerge.Added);
			Remember(_listProcsRemovedElsewhere,_listProcsAddedElsewhere,appointmentProceduresMerge.Removed);
			foreach(Procedure procedure in appointmentProceduresMerge.Gone) {
				_listProcsAddedElsewhere.RemoveAll(x => x.ProcNum==procedure.ProcNum);
				_listProcsGone.Add(procedure);
			}
			if(appointmentProceduresMerge.Added.Count+appointmentProceduresMerge.Removed.Count+appointmentProceduresMerge.Gone.Count>0 && _appointmentStored!=null
				&& contrApptProvSlider.Pattern!=_appointmentStored.Pattern)
			{
				_isPatternToCalculate=true;//the length worked out in this window goes by all of them; one that nobody changed here stays as it is stored
			}
		}

		///<summary>Nothing was told since the answer, and the event stream lives.</summary>
		private bool Reads_IsCurrent() {
			return !_isSaveRefused && !_isChangedElsewhere && _apiScreen!.IsCurrent && _apiScreen.ShownAsOf is ApiShownAsOf apiShownAsOf && !apiShownAsOf.IsUnanswered
				&& DateTimeOffset.Now-apiShownAsOf.DateTime<_timeSpanVouched;
		}

		///<summary>Whether this save completes the visit or breaks it. It then goes by nothing that the user has not seen.</summary>
		private bool Reads_IsToBeSeen() {
			ApptStatus apptStatus=GetApptStatusSelected();
			return apptStatus==ApptStatus.Complete || (apptStatus==ApptStatus.Broken && _appointmentOld.AptStatus!=ApptStatus.Broken)
				|| (apptStatus==ApptStatus.UnschedList && _appointmentOld.AptStatus==ApptStatus.Scheduled && PrefC.GetBool(PrefName.BrokenApptRequiredOnMove));
		}

		///<summary>What is stored now. False when there is no answer, which the user has been told. appointmentEditData is null when the appointment is gone: the save says so.</summary>
		private bool Reads_TryReadForSave(out AppointmentEditData? appointmentEditData) {
			AppointmentEditQuestion appointmentEditQuestion=_apiScreen!.Question!;
			AppointmentEditData? appointmentEditDataRead=null;
			bool isAnswered=ApiListWindow.TryRead(this,() => {
				try {
					appointmentEditDataRead=AppointmentEditData.ReadAgain(appointmentEditQuestion);
				}
				catch(ApiException ex) when(ex.Status==404) {
					ApiLog.Write("Edit Appointment: it was not there any more before the save: "+ex.ToLogLine());
				}
			});
			appointmentEditData=appointmentEditDataRead;
			_tickReadForSave=Environment.TickCount64;
			return isAnswered;
		}

		private void Reads_TakeAhead(AppointmentEditData? appointmentEditData) {
			_isSaveRefused=false;
			if(appointmentEditData!=null) {
				_isReadAhead=true;
				_appointmentEditDataWaiting=null;//older
				Reads_Take(appointmentEditData);
			}
		}

		///<summary>At the start of each save of the window: what others did with its procedures meanwhile is read and taken over. False, having said why, when nothing is saved now: there is no answer, or the save would
		///complete the visit or break it, with procedures that the user has not seen so. For such a save they are always read; for another one when something may have changed.</summary>
		private bool Reads_TakeProceduresBeforeSave() {
			bool isUnanswered=AppointmentEdits.IsUnanswered(_appointment);
			_isUnansweredNotStored=false;
			//A save without an answer goes once more, word for word (AppointmentEdits.Save). When it never arrived it is done only then: is it one that completes or breaks, what changed since is told before, and it does
			//not go when something else is wanted now.
			bool isToBeSeen=Reads_IsToBeSeen() || (isUnanswered && _appointmentInDoubt!=null && _appointmentStored!=null && _appointmentInDoubt.AptStatus!=_appointmentStored.AptStatus
				&& _appointmentInDoubt.AptStatus.In(ApptStatus.Complete,ApptStatus.Broken,ApptStatus.UnschedList));
			//Else not after a save that got no answer: that request goes before anything is read. A new appointment without a number is not found by what is read.
			if(isUnanswered ? isToBeSeen && _appointment.AptNum>0 : isToBeSeen || !Reads_IsCurrent()) {
				if(!Reads_TryReadForSave(out AppointmentEditData? appointmentEditData)) {
					return false;//nobody knows what became of the save before, and it is said that there is no answer: nothing goes
				}
				_isUnansweredNotStored=_appointmentInDoubt!=null && _appointmentStored!=null && appointmentEditData?.Appointment!=null
					&& AppointmentEdits.IsNotStored(_appointment,_appointmentStored,_appointmentInDoubt,appointmentEditData.Appointment);
				Reads_TakeAhead(appointmentEditData);
			}
			if(isToBeSeen) {
				return !Reads_TellChanges(isUnanswered && !_isUnansweredNotStored);
			}
			if(_listProcsGone.Count>0) {
				string gone=Reads_GetTextOfGone();
				_listProcsGone=new List<Procedure>();
				MessageBox.Show(this,Lan.g(this,"The procedures of this appointment were changed in another window or on another computer while it was open here.")+"\r\n\r\n"+gone);
			}
			return true;//anything else is kept until the window closes: this save can still be refused, and the next one complete the visit
		}

		///<summary>Just before a save that completes the visit or breaks it is sent: the user may have answered questions, or filled in the broken procedure, for minutes since the procedures were read. False when nothing is
		///saved now, which they have been told: the window shows what is stored, and _appointment is as it was before (appointmentBefore).</summary>
		private bool Reads_IsStillAsSeen(Appointment appointmentBefore) {
			if(!IsReadThroughApi || !Reads_IsToBeSeen() || Environment.TickCount64-_tickReadForSave<MS_READ_FOR_SAVE || AppointmentEdits.IsUnanswered(_appointment)) {
				return true;
			}
			if(!Reads_TryReadForSave(out AppointmentEditData? appointmentEditData)) {
				AppointmentSaves.CopyInto(_appointment,appointmentBefore);
				return false;
			}
			if(appointmentEditData==null) {
				return true;
			}
			List<Procedure> listProceduresNow=appointmentEditData.LoadData.ListProceduresForAppointment;
			AppointmentProceduresMerge appointmentProceduresMerge=new AppointmentProceduresMerge(_dictProcsStored,_listProceduresForAppointment,listProceduresNow,Reads_IsOnAppointment,
				gridProc.SelectedTags<Procedure>().Select(x => x.ProcNum).ToHashSet(),_hashSetProcNumsOwn);
			if(!appointmentProceduresMerge.IsAnything && Reads_GetChanged(listProceduresNow).Count==0) {
				return true;
			}
			AppointmentSaves.CopyInto(_appointment,appointmentBefore);
			Reads_TakeAhead(appointmentEditData);
			Reads_TellChanges(isUnanswered:false);
			return false;
		}

		///<summary>Names each procedure that others changed since the user saw it, with what happened to it, and says that nothing is saved yet. The window shows them so already. False when there is none.</summary>
		private bool Reads_TellChanges(bool isUnanswered) {
			HashSet<long> hashSetTicked=gridProc.SelectedTags<Procedure>().Select(x => x.ProcNum).ToHashSet();
			List<string> listLines=new List<string>();
			//What the user ticked or unticked themselves since, they know.
			listLines.AddRange(_listProcsRemovedElsewhere.Where(x => !hashSetTicked.Contains(x.ProcNum)).Select(x => Reads_GetProcedureText(x)+": "+Lan.g(this,"was taken off this appointment")));
			if(_listProcsGone.Count>0) {
				listLines.Add(Reads_GetTextOfGone());
			}
			listLines.AddRange(_listProcsAddedElsewhere.Where(x => hashSetTicked.Contains(x.ProcNum)).Select(x => Reads_GetProcedureText(x)+": "+Lan.g(this,"was put on this appointment")));
			HashSet<long> hashSetAdded=_listProcsAddedElsewhere.Select(x => x.ProcNum).ToHashSet();
			listLines.AddRange(Reads_GetChanged(_listProceduresForAppointment).Where(x => !hashSetAdded.Contains(x.Now.ProcNum)).Select(Reads_GetTextOfChange));
			Reads_ForgetChangesElsewhere();
			if(listLines.Count==0) {
				return false;
			}
			MessageBox.Show(this,Lan.g(this,"The procedures of this appointment were changed in another window or on another computer while it was open here.")+"\r\n\r\n"+string.Join("\r\n",listLines)+"\r\n\r\n"
				+(isUnanswered ? Lan.g(this,"Your last save got no answer, and may be stored. Please look at the procedures, and save again.")
					: Lan.g(this,"Nothing was saved yet. Please look at the procedures, and save again.")));
			return true;
		}

		private string Reads_GetTextOfGone() {
			return string.Join("\r\n",_listProcsGone.Select(x => Reads_GetProcedureText(x)+": "+Lan.g(this,"was deleted, or is on another appointment now, and is taken off this one")));
		}

		private string Reads_GetTextOfChange(ProcedureChangedElsewhere procedureChangedElsewhere) {
			Procedure procedureBefore=procedureChangedElsewhere.Before;
			Procedure procedureNow=procedureChangedElsewhere.Now;
			string GetNowAndBefore(string now,string before) {
				return now+" ("+Lan.g(this,"before:")+" "+before+")";
			}
			List<string> listChanges=new List<string>();
			if(procedureChangedElsewhere.IsWorkChanged) {
				string GetWork(Procedure procedure) => Reads_GetProcedureText(procedure)+(string.IsNullOrEmpty(procedure.Surf) ? "" : " "+procedure.Surf)
					+(string.IsNullOrEmpty(procedure.ToothRange) ? "" : " "+Tooth.DisplayRange(procedure.ToothRange));
				listChanges.Add(Lan.g(this,"is now")+" "+GetWork(procedureNow));
			}
			if(procedureChangedElsewhere.IsStatusChanged) {
				listChanges.Add(procedureNow.ProcStatus==ProcStat.C ? Lan.g(this,"was set complete")
					: Lan.g(this,"status")+" "+GetNowAndBefore(Lan.g("enumProcStat",procedureNow.ProcStatus.GetDescription()),Lan.g("enumProcStat",procedureBefore.ProcStatus.GetDescription())));
			}
			if(procedureChangedElsewhere.IsFeeChanged) {
				listChanges.Add(Lan.g(this,"fee")+" "+GetNowAndBefore(procedureNow.ProcFeeTotal.ToStringNetFx("n"),procedureBefore.ProcFeeTotal.ToStringNetFx("n")));
			}
			if(procedureChangedElsewhere.IsDiscountChanged) {
				listChanges.Add(Lan.g(this,"discount")+" "+GetNowAndBefore(procedureNow.Discount.ToStringNetFx("n"),procedureBefore.Discount.ToStringNetFx("n")));
			}
			if(procedureChangedElsewhere.IsProviderChanged) {
				listChanges.Add(Lan.g(this,"provider")+" "+GetNowAndBefore(Providers.GetAbbr(procedureNow.ProvNum,includeHidden:true),Providers.GetAbbr(procedureBefore.ProvNum,includeHidden:true)));
			}
			return Reads_GetProcedureText(procedureBefore)+": "+string.Join(", ",listChanges);
		}

		///<summary>They were told, or the window closes.</summary>
		private void Reads_ForgetChangesElsewhere() {
			_listProcsGone=new List<Procedure>();
			_listProcsAddedElsewhere=new List<Procedure>();
			_listProcsRemovedElsewhere=new List<Procedure>();
			_listProceduresForAppointment.ForEach(x => _dictProcsKnown[x.ProcNum]=x.Copy());
		}

		private string Reads_GetProcedureText(Procedure procedure) {
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
			return procedureCode.ProcCode+(string.IsNullOrEmpty(procedure.ToothNum) ? "" : " #"+Tooth.Display(procedure.ToothNum))+" "+procedureCode.Descript;
		}

		///<summary>A save of the window failed: everything is looked at once more before the next. _appointment is as it was to be saved. One before it, which had no answer, can be stored all the same: then the window
		///goes by that (appointmentBefore: what _appointment is put back to).</summary>
		private void Reads_NoteSaveFailed(ApiException apiException,AppointmentEditSave appointmentEditSave,Appointment appointmentBefore) {
			_isSaveRefused=true;
			if(appointmentEditSave.IsUnansweredGivenUp) {
				_hashSetProcNumsInDoubt=null;
				_appointmentInDoubt=null;
			}
			if(appointmentEditSave.ProcNumsStored!=null) {
				_appointmentStored=appointmentEditSave.AppointmentStored;
				appointmentBefore.AptDateTime=_appointmentStored!.AptDateTime;
				appointmentBefore.Op=_appointmentStored.Op;
				if(IsReadThroughApi) {
					_procDescriptRead=_appointmentStored.ProcDescript;
				}
				foreach(long procNum in _dictProcsStored.Keys.ToList()) {
					_dictProcsStored[procNum]=appointmentEditSave.ProcNumsStored.Contains(procNum);
				}
				if(appointmentEditSave.StatusOfStoredBreak!=null) {
					_apptStatusBreakStored=appointmentEditSave.StatusOfStoredBreak;
					_breakTypeStored=appointmentEditSave.BreakTypeStored;
				}
				_hashSetProcNumsInDoubt=null;
				_appointmentInDoubt=null;
			}
			if(apiException.IsMaybeDone) {
				_hashSetProcNumsInDoubt=appointmentEditSave.ProcNums.ToHashSet();
				_appointmentInDoubt=_appointment.Copy();
			}
		}
		#endregion Procedures that others changed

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
		///<param name="appointmentStoredBefore">As it was stored before this save, as far as the window knew; null for a new one.</param>
		private void Reads_AfterSave(AppointmentPlacedResult appointmentPlacedResult,bool isClosing,Appointment? appointmentStoredBefore) {
			//Another status or provider of the appointment is that of its procedures too, and the provider can bring another fee.
			bool isAllChanged=appointmentStoredBefore==null || appointmentStoredBefore.AptStatus!=_appointment.AptStatus || appointmentStoredBefore.ProvNum!=_appointment.ProvNum
				|| appointmentStoredBefore.ProvHyg!=_appointment.ProvHyg;
			HashSet<long> hashSetProcNumsTicked=gridProc.SelectedTags<Procedure>().Select(x => x.ProcNum).ToHashSet();
			foreach(Procedure procedure in _listProceduresForAppointment) {
				bool isTicked=hashSetProcNumsTicked.Contains(procedure.ProcNum);
				bool isChangedBySave=appointmentPlacedResult.ProcNumsCompleted.Contains(procedure.ProcNum) || (isTicked && (isAllChanged || !Reads_IsOnAppointment(procedure)));
				if(isChangedBySave && _dictProcsKnown.TryGetValue(procedure.ProcNum,out Procedure? procedureKnown) && ProcedureChangedElsewhere.Compare(procedureKnown,procedure)==null) {
					_hashSetProcNumsOwnSave.Add(procedure.ProcNum);//else somebody changed it before, and the user has not been told yet
				}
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
			Reads_KeepStoredProcedures();
			if(isClosing) {
				Reads_ForgetChangesElsewhere();//a save that keeps the window open tells nothing: what others changed is still told before the visit is completed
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

		///<summary>False when the window did not open, which was said.</summary>
		private bool Reads_AddProc(long codeNum) {
			if(Reads_ComposeProc(codeNum) is (Procedure procedure,Family family)) {
				Routed_AddProc(procedure,family);
				return true;
			}
			return false;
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
