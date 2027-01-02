// READS-S2 (docs/port-notes/READS-S2.md; docs/specs/api-reads.md, section 15): the Appointments module with its days read through the OpenPMS API: one question for the days on screen, asked for in the
// background (AppointmentPeriodScreen). The module says which days it shows and draws what comes; it never waits. What changes anywhere comes by itself, and what is saved here comes with the save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class ControlAppt {
		///<summary>Null until the first days are asked for, and for good while the schedule is read from the database.</summary>
		private AppointmentPeriodScreen? _appointmentPeriodScreen;
		private ScreenLoadNotice? _screenLoadNotice;
		///<summary>The last answer, for the waiting room, which is today's whatever days are shown.</summary>
		private AppointmentPeriodData? _appointmentPeriodDataLast;
		private int _countPeriodDraws;

		///<summary>READS-ASOF: until when what is shown is known to be right, for the line across the main window; null while nothing is, or the module is read from the database.</summary>
		public ApiShownAsOf? ShownAsOf => IsPeriodReadThroughApi ? _appointmentPeriodScreen?.ShownAsOf : null;

		private static bool IsPeriodReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Appointments);

		///<summary>Around what a handler saves: the answer of a save brings the schedule. Null, which does nothing, while the schedule is read from the database.</summary>
		private ApiSaveScope? SavesOfPeriod() {
			return ApiSaveScope.For(_appointmentPeriodScreen?.Saved);
		}

		#region Before an appointment is made (READS-APPT, part 7 d)
		///<summary>What Other Appointments shows, for the buttons that ask about the patient first: one question for all of them. patientAppointments is null while the database is read. False, having said
		///why, when there is no answer.</summary>
		private bool ReadPatientAppointments(out AppointmentsOfPatient? patientAppointments) {
			patientAppointments=null;
			if(!PatientAppointmentsL.IsReadThroughApi) {
				return true;
			}
			patientAppointments=PatientAppointmentsL.Read(FindForm(),_patient.PatNum);
			return patientAppointments!=null;
		}

		///<summary>Restricted, merged into another patient (who is selected when the user wants so), archived or deceased. False, having said why, when no appointment can be made.</summary>
		private bool CanMakeAppt(out AppointmentsOfPatient? patientAppointments) {
			if(!ReadPatientAppointments(out patientAppointments)) {
				return false;
			}
			if(patientAppointments==null ? PatRestrictionL.IsRestricted(_patient.PatNum,PatRestrict.ApptSchedule)
				: PatRestrictionL.Tell(patientAppointments.IsScheduleRestricted,PatRestrict.ApptSchedule))
			{
				return false;
			}
			Patient? patient=patientAppointments==null ? AppointmentL.GetPatientMergePrompt(_patient.PatNum) : AppointmentL.GetPatientMergePrompt(patientAppointments.ListMergedInto);
			if(patient!=null) {
				_patient=patient;
				RefreshModuleDataPatient(_patient.PatNum);
				GlobalFormOpenDental.PatientSelected(_patient,isRefreshCurModule:true,isApptRefreshDataPat:false);
				if(!ReadPatientAppointments(out patientAppointments)) {
					return false;
				}
			}
			if(_patient.PatStatus==PatientStatus.Archived || _patient.PatStatus==PatientStatus.Deceased) {
				MsgBox.Show(Lans.g(this,"Appointments cannot be scheduled for")+" "+_patient.PatStatus.ToString().ToLower()+" "+Lans.g(this,"patients."));
				return false;
			}
			return true;
		}

		private bool HasOutstandingAppts(AppointmentsOfPatient? patientAppointments,bool isWithoutPlanned=false) {
			return patientAppointments?.HasOutstanding(DateTime.Today,isWithoutPlanned)??Appointments.HasOutstandingAppts(_patient.PatNum,isWithoutPlanned);
		}
		#endregion Before an appointment is made (READS-APPT, part 7 d)

		#region Asking
		///<summary>In place of RefreshModuleDataPeriod and RefreshModuleScreenPeriod: the days, the view and the pinboard as they are now. listAptNumsPin: about to be put on the pinboard. isAnew: asks also
		///when nothing is known to have changed.</summary>
		private void PeriodAsk(List<long>? listAptNumsPin=null,bool isAnew=false) {
			AppointmentPeriodScreen appointmentPeriodScreen=GetPeriodScreen();
			if(contrApptPanel.TableAppointments==null || appointmentPeriodScreen.IsOfAnotherSignIn) {
				PeriodClear();
				_appointmentPeriodDataLast=null;
			}
			//Appointments saved past the API, or blockouts: nothing says that they changed.
			isAnew|=!AppointmentCalls.IsOn();
			AppointmentPeriodQuestion appointmentPeriodQuestion=MakePeriodQuestion();
			if(listAptNumsPin!=null && appointmentPeriodScreen.Question is AppointmentPeriodQuestion questionBefore
				&& (questionBefore.DateFrom!=appointmentPeriodQuestion.DateFrom || questionBefore.DateTo!=appointmentPeriodQuestion.DateTo))
			{//else WhenHere asks for them, unless the answer of the save that made them is about to bring them
				appointmentPeriodQuestion=appointmentPeriodQuestion.WithPinned(appointmentPeriodQuestion.PinnedAptNums.Concat(listAptNumsPin).Distinct().Take(AppointmentPeriodQuestion.PINNED_MAX).ToArray());
			}
			appointmentPeriodScreen.Ask(appointmentPeriodQuestion,isAnew);
			SetPeriodDateLabels();
			UpdateToolbarButtons();
			if(appointmentPeriodScreen.State==ScreenLoadState.Shown) {
				PeriodDrawAgain();
			}
		}

		///<summary>For the Refresh of the notice line, and after something was found that the schedule does not show.</summary>
		public void RefreshPeriodAnew() {
			if(!IsPeriodReadThroughApi) {
				RefreshPeriod();
				return;
			}
			if(!IsHqNoneView()) {
				PeriodAsk(isAnew:true);
			}
		}

		///<summary>For the same days as before: what the setup says of the drawing may have changed though the days have not. Not drawn twice when a save's answer is on its way to this window.</summary>
		private void PeriodDrawAgain() {
			int countDraws=_countPeriodDraws;
			PeriodInvoke(() => {
				if(!IsDisposed && countDraws==_countPeriodDraws && _appointmentPeriodScreen?.Shown is AppointmentPeriodData appointmentPeriodData) {
					PeriodDraw(appointmentPeriodData);
				}
			});
		}

		private AppointmentPeriodScreen GetPeriodScreen() {
			if(_appointmentPeriodScreen==null) {
				_=Handle;//BeginInvoke needs it
				_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,PeriodInvoke,PeriodNoticeShow,Lan.g(this,"Loading..."));
				_appointmentPeriodScreen=new AppointmentPeriodScreen(new ApiScreenSurroundings { ActionInvoke=PeriodInvoke },PeriodDraw,PeriodStateChanged);
				contrApptPanel.FuncGetAppointment=GetAppointmentShown;
				contrApptPanel.FuncGetPictureDocNum=x => GetRowShown(x)?.PictureDocNum??0;
				contrApptPanel.FuncBeginSaves=SavesOfPeriod;
				pinBoard.FuncBeginSaves=SavesOfPeriod;
				Disposed+=(sender,e) => {
					_appointmentPeriodScreen.Dispose();
					_screenLoadNotice.Dispose();
				};
			}
			return _appointmentPeriodScreen;
		}

		private void PeriodInvoke(Action action) {
			BeginInvoke(action);
		}

		private AppointmentPeriodQuestion MakePeriodQuestion() {
			ApptView? apptView=GetApptViewCur();
			return new AppointmentPeriodQuestion(contrApptPanel.DateStart,contrApptPanel.DateEnd) {
				ApptViewNum=ApptViews.IsNoneView(apptView) ? 0 : apptView!.ApptViewNum,
				ClinicNum=PrefC.HasClinicsEnabled ? Clinics.ClinicNum : 0,
				PinnedAptNums=pinBoard.ListPinBoardItems.Select(x => x.AptNum).Distinct().Take(AppointmentPeriodQuestion.PINNED_MAX).ToArray(),
				Parts=GetPeriodParts(apptView),
			};
		}

		///<summary>Only what the view shows.</summary>
		private AppointmentPeriodParts GetPeriodParts(ApptView? apptView) {
			ApptViewItemL.FillForApptView(contrApptPanel.IsWeeklyView,apptView,out _,out _,out List<ApptViewItem> listApptViewItems,out List<ApptViewItem> listApptViewItemsRows,out _);
			AppointmentPeriodParts parts=AppointmentPeriodParts.Appointments|AppointmentPeriodParts.Schedules|AppointmentPeriodParts.LabCases|AppointmentPeriodParts.WaitingRoom;
			if(!contrApptPanel.IsWeeklyView) {
				parts|=AppointmentPeriodParts.Employees|AppointmentPeriodParts.Providers;
			}
			if(listApptViewItemsRows.Exists(x => x.ElementDesc.In("Production","NetProduction"))) {
				parts|=AppointmentPeriodParts.ProductionGoal;
			}
			if(listApptViewItems.Exists(x => x.ElementDesc==EnumApptViewElement.VerifyIns_V.GetDescription())) {
				parts|=AppointmentPeriodParts.VerifyInsurance;
			}
			if(OpenPmsDentalBusiness.Api.ImagesArea.ImageShareCalls.IsServed()) {
				parts|=AppointmentPeriodParts.ReadyComparisons;
			}
			return parts;
		}
		#endregion Asking

		#region Showing
		///<summary>An answer: everything of the module that is about these days. It must not save or wait.</summary>
		private void PeriodDraw(AppointmentPeriodData appointmentPeriodData) {
			_countPeriodDraws++;
			_appointmentPeriodDataLast=appointmentPeriodData;
			contrApptPanel.BeginUpdate();
			try {
				_screenLoadNotice!.Tell(ScreenLoadState.Shown);
				SetDrawingPrefs();
				contrApptPanel.SetOpsNotShown(appointmentPeriodData.OperatoryNumsNotShown);
				contrApptPanel.FuncGetCountReadyComparisons=appointmentPeriodData.GetCountReadyComparisons;
				contrApptPanel.TableEmpSched=appointmentPeriodData.TableEmpSched;
				contrApptPanel.TableProvSched=appointmentPeriodData.TableProvSched;
				contrApptPanel.TableSchedule=appointmentPeriodData.TableSchedule;
				RefreshWaitingRoomShown();
				GetForCurView(GetApptViewCur(),contrApptPanel.IsWeeklyView,contrApptPanel.ListSchedules);
				contrApptPanel.TableAppointments=appointmentPeriodData.TableAppointments;
				contrApptPanel.TableApptFields=appointmentPeriodData.TableApptFields;
				contrApptPanel.TablePatFields=appointmentPeriodData.TablePatFields;
				PayerHistoryRequestView(contrApptPanel.DateStart,contrApptPanel.DateEnd);
				RefreshModuleScreenPeriod();
				SetInitialStartTime();//only runs once
			}
			finally {
				contrApptPanel.EndUpdate();
			}
			RefreshPinboardImages();//what is on it is in the answer too
			UpdateToolbarButtons();
		}

		///<summary>What stands beside the schedule: the lab cases not back yet, of the clinic's operatories. Null: the days have not come yet.</summary>
		private int? CountLabCasesOut() {
			List<long>? listOperatoryNums=PrefC.HasClinicsEnabled && !Clinics.IsHeadquarters() ? Operatories.GetOpsForClinic(Clinics.ClinicNum).Select(x => x.OperatoryNum).ToList() : null;
			if(IsPeriodReadThroughApi) {
				return _appointmentPeriodScreen?.Shown?.CountLabCasesOut(listOperatoryNums);
			}
			return LabCases.GetForPeriod(contrApptPanel.DateStart,contrApptPanel.DateEnd,listOperatoryNums).Count(x => x.DateTimeChecked.Year<=1880 && x.DateTimeRecd.Year<=1880);
		}

		private void PeriodStateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			string text="";
			_exceptionPeriod=exception;
			if(screenLoadState==ScreenLoadState.Failed) {
				string reason=ApiException.GetNoticeText(exception);
				text=Lan.g(this,"The schedule cannot be shown now.")+"\r\n"+reason+"\r\n\r\n"+Lan.g(this,"Open PMS keeps trying. The schedule shows here by itself as soon as it is there.");
			}
			_screenLoadNotice!.Tell(screenLoadState,text);
			UpdateToolbarButtons();
		}

		private void PeriodNoticeShow(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			contrApptPanel.SetNotice(screenLoadNoticeKind,text);
			if(screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed) {
				PeriodClearSides();//the numbers and hours of other days do not stay beside the text
			}
			ScheduleCopyOffer(screenLoadNoticeKind,text);
		}

		///<summary>Nothing of any day: before the first answer, and when somebody else has signed in.</summary>
		private void PeriodClear() {
			contrApptPanel.BeginUpdate();
			try {
				AppointmentPeriodData appointmentPeriodData=AppointmentPeriodData.MakeEmpty(new AppointmentPeriodQuestion(contrApptPanel.DateStart,contrApptPanel.DateEnd));
				contrApptPanel.SetOpsNotShown(appointmentPeriodData.OperatoryNumsNotShown);
				contrApptPanel.TableSchedule=appointmentPeriodData.TableSchedule;
				contrApptPanel.TableAppointments=appointmentPeriodData.TableAppointments;
				contrApptPanel.TableApptFields=appointmentPeriodData.TableApptFields;
				contrApptPanel.TablePatFields=appointmentPeriodData.TablePatFields;
				contrApptPanel.TableWaitingRoom=appointmentPeriodData.GetWaitingRoom(DateTime.Now);
				PeriodClearSides();
				FillWaitingRoom();
			}
			finally {
				contrApptPanel.EndUpdate();
			}
		}

		private void PeriodClearSides() {
			AppointmentPeriodData appointmentPeriodData=AppointmentPeriodData.MakeEmpty(new AppointmentPeriodQuestion(contrApptPanel.DateStart,contrApptPanel.DateEnd));
			contrApptPanel.TableEmpSched=appointmentPeriodData.TableEmpSched;
			contrApptPanel.TableProvSched=appointmentPeriodData.TableProvSched;
			FillEmpSched(hasNotes:true);
			FillProvSched(hasNotes:true);
			textLab.Text="";
			textProduction.Text="";
			textProdGoal.Text="";
		}

		///<summary>Who is waiting at this moment, by the API's clock: somebody whose arrival is entered for later shows from then on.</summary>
		private void RefreshWaitingRoomShown() {
			if(_appointmentPeriodDataLast!=null) {
				contrApptPanel.TableWaitingRoom=_appointmentPeriodDataLast.GetWaitingRoom(AppointmentPeriodReads.GetNow());
				_dateTimeWaitingRmRefreshed=DateTime.Now;
			}
		}
		#endregion Showing

		#region What the user does
		///<summary>For what the user does with an appointment on the schedule: as it is drawn, with its version, so a save needs no read before and is refused when somebody else changed its place. One that
		///is not drawn is read. Not after a save: the schedule is drawn anew only when the handler has ended.</summary>
		private Appointment? GetAppointmentShown(long aptNum) {
			if(_appointmentPeriodScreen?.Shown is AppointmentPeriodData appointmentPeriodData && appointmentPeriodData.DictRows.TryGetValue(aptNum,out AppointmentPeriodRow? appointmentPeriodRow)) {
				return appointmentPeriodRow.Appointment.Copy();
			}
			return Appointments.GetOneApt(aptNum);
		}

		///<summary>CLICKS: whose appointment is moved. The patient on the screen, with the minutes to come early that the schedule has now, which follows the changes of others; another patient is read.</summary>
		private Patient GetPatientToMove(Appointment appointment) {
			if(!OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.IsOn() || _patient?.PatNum!=appointment.PatNum || !(GetRowShown(appointment.AptNum) is AppointmentPeriodRow appointmentPeriodRow)) {
				return Patients.GetPat(appointment.PatNum);
			}
			Patient patient=_patient.Copy();
			patient.AskToArriveEarly=appointmentPeriodRow.AskToArriveEarly;
			return patient;
		}

		///<summary>CLICKS: this patient is on the screen, read through the API: a change of an appointment that leaves them as they are needs no other read of them.</summary>
		private bool IsPatientShownKept(long patNum) {
			return OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.IsOn() && _patient?.PatNum==patNum;
		}

		///<summary>CLICKS: the patient on the screen, read again without the window waiting. Until the answer is there, and when there is none, they stay as they are. False: it is somebody else, or patients are not
		///read through the API.</summary>
		private bool TryRefreshPatientBehind(long patNum) {
			if(!OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.IsOn() || patNum==0 || _patient?.PatNum!=patNum) {
				return false;
			}
			ReadPatientBehind(patNum);
			return true;
		}

		private async void ReadPatientBehind(long patNum) {
			try {
				Patient? patient=await System.Threading.Tasks.Task.Run(() => Patients.GetPat(patNum));
				if(IsDisposed || patient==null || _patient?.PatNum!=patNum) {//another one was chosen meanwhile
					return;
				}
				_patient=patient;
				Plugins.HookAddCode(this,"ContrAppt.RefreshModuleDataPatient_end");
				LeavePatientWhoIsGone();
				RefreshModuleScreenButtonsRight();
			}
			catch(ApiException ex) {
				ApiLog.Write("Appointments: the patient could not be read again after a save: "+ex.ToLogLine());
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//nothing leaves an async void
				ApiLog.Write("Appointments: the patient could not be shown again after a save: "+ex.GetType().Name);
			}
		}

		private AppointmentPeriodRow? GetRowShown(long aptNum) {
			return _appointmentPeriodScreen?.Shown is AppointmentPeriodData appointmentPeriodData && appointmentPeriodData.DictRows.TryGetValue(aptNum,out AppointmentPeriodRow? appointmentPeriodRow) ? appointmentPeriodRow : null;
		}

		private bool IsRecallAppointmentShown(Appointment appointment) {
			AppointmentPeriodRow? appointmentPeriodRow=GetRowShown(appointment?.AptNum??0);
			return appointmentPeriodRow==null ? Appointments.IsRecallAppointment(appointment) : appointmentPeriodRow.IsRecallAppointment==true;
		}

		///<summary>For CareCredit: what the patient is expected to pay for the appointment.</summary>
		private decimal GetPatientPortionShown(Appointment appointment) {
			return IsPeriodReadThroughApi ? GetRowShown(appointment.AptNum)?.PatientPortion??0 : Appointments.GetEstPatientPortion(appointment);
		}

		///<summary>Somebody took it off the schedule while its menu was open: what the patient would pay for it is not known any more. Says so.</summary>
		private bool IsGoneFromSchedule(Appointment appointment) {
			if(!IsPeriodReadThroughApi || GetRowShown(appointment.AptNum)!=null) {
				return false;
			}
			MsgBox.Show(this,"Appointment not found.");
			return true;
		}

		///<summary>The hours on the screen are those that a dragged appointment gets its provider by, too, and they follow what others change. While the schedule is read or saved past the API, the window
		///reads them.</summary>
		private void GiveSchedulesShown(FormApptsOther formApptsOther) {
			if(IsPeriodReadThroughApi && AppointmentCalls.IsOn()) {
				formApptsOther.FuncGetSchedulesShown=() => contrApptPanel.ListSchedules;
			}
		}

		///<summary>A blockout is moved or pasted among those that are drawn: its save looks for the others by itself, and is refused when the blockout is no longer as drawn. False while the schedule is
		///read or saved past the API: everything is read before.</summary>
		private static bool IsBlockoutSavedAsDrawn => IsPeriodReadThroughApi && AppointmentCalls.IsOn();

		///<summary>Where a blockout of that day is looked for that is in the way.</summary>
		private List<Schedule> GetSchedulesInTheWay(DateTime dateSched) {
			return IsBlockoutSavedAsDrawn ? contrApptPanel.ListSchedules : Schedules.GetDayList(dateSched);
		}

		///<summary>For the tabs of the tasks: read through the API they bring the notes themselves.</summary>
		private static List<TaskNote> GetNotesOfReminder(long taskNum) {
			return TaskReads.IsOn() ? new List<TaskNote>() : TaskNotes.GetForTask(taskNum);
		}

		///<summary>The version of the appointment as the schedule shows it; "" when it came from the database.</summary>
		private string GetETagShown(long aptNum) {
			return _appointmentPeriodScreen?.Shown is AppointmentPeriodData appointmentPeriodData && appointmentPeriodData.DictRows.TryGetValue(aptNum,out AppointmentPeriodRow? appointmentPeriodRow)
				? appointmentPeriodRow.ETag : "";
		}

		///<summary>Once the days asked for are shown and what is on its way to the pinboard is there; at once while the schedule is read from the database.</summary>
		private void WhenPeriodShown(Action action) {
			if(IsPeriodReadThroughApi && _appointmentPeriodScreen!=null) {
				_appointmentPeriodScreen.WhenShown(action);
				return;
			}
			action();
		}

		///<summary>For the pinboard: the custom fields that came with the schedule. Null, and the pinboard reads them, while the schedule is read from the database.</summary>
		private DataTable? GetFieldsShown(bool isPatFields,DataRow dataRowAppt) {
			if(_appointmentPeriodScreen?.Shown==null) {
				return null;
			}
			DataTable tableAll=isPatFields ? contrApptPanel.TablePatFields : contrApptPanel.TableApptFields;
			string columnName=isPatFields ? "PatNum" : "AptNum";
			DataTable table=tableAll.Clone();
			foreach(DataRow dataRow in tableAll.Rows.Cast<DataRow>().Where(x => x[columnName].ToString()==dataRowAppt[columnName].ToString())) {
				table.ImportRow(dataRow);
			}
			return table;
		}
		#endregion What the user does
	}
}
