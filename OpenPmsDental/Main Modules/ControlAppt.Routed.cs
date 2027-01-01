// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.2 to 4.6): the Appointments module with appointments saved through the OpenPMS API: a drag, a drop from the
// pinboard, a break, an unschedule and a delete are one request each. The schedule changes only once it is stored; refused, it is read again, so the appointment is
// back where it was, and the reason is shown. An appointment someone else moved since the schedule was drawn is not moved from there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.HL7;

namespace OpenPmsDental {
	public partial class ControlAppt {
		///<summary>What Edit Appointment's save did with the appointment's place, for the user; "" for nothing.</summary>
		private string _textPlacement="";

		#region Edit Appointment
		///<summary>Before Edit Appointment opens on an appointment of the schedule: its save fits it into its place, as this module did after it, whatever its status there. One whose
		///start another appointment covers was there before, and stays with its length, which the user is told.</summary>
		private void Routed_PrepareEdit(FormApptEdit formApptEdit,long aptNum) {
			if(!AppointmentCalls.IsOn()) {
				return;
			}
			_textPlacement="";
			formApptEdit.FuncGetSavedScreen=() => _appointmentPeriodScreen?.Saved;//READS-S2
			formApptEdit.SetETagShown(GetETagShown(aptNum));
			formApptEdit.FuncIsPlaceFitted=x => true;
			formApptEdit.FormClosed+=(sender,e) => _textPlacement=formApptEdit.TextPlacement;
		}

		///<summary>Says what the save did with the appointment's place, and puts it on the pinboard when it could not stay there.</summary>
		private void Routed_ShowPlacement(long aptNum) {
			if(_textPlacement=="") {
				return;
			}
			string text=_textPlacement;
			_textPlacement="";
			MsgBox.Show(this,text);
			Appointment appointment=Appointments.GetOneApt(aptNum);
			if(appointment!=null && appointment.AptStatus==ApptStatus.UnschedList) {
				SendToPinBoardAptNums(new List<long> { aptNum });
			}
		}

		///<summary>Copy Appointment Structure: a new unscheduled appointment without procedures. False, having said why, when it was not stored.</summary>
		private bool Routed_StoreCopy(Appointment appointment) {
			return AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				AppointmentEdits.Save(new AppointmentEditSave(appointment,null) { IsNew=true },AppointmentL.Ask);
			});
		}

		///<summary>A double click on the schedule for a patient just added: the appointment has its time from now on (a draft), with the patient's status when the operatory is for
		///prospective patients; Edit Appointment's Save enters it, its Cancel takes it back.</summary>
		private void Routed_NewPatientAppt(Operatory operatory,DateTime dateTime,DateTime dateTimeAskedToArrive) {
			Appointment appointment=Appointments.ComposeNewAppointment(_patient,operatory,dateTime,dateTimeAskedToArrive,null,contrApptPanel.ListSchedules);
			if(!AppointmentL.TryStoreDraft(this,appointment)) {
				RefreshPeriod();
				return;
			}
			using FormApptEdit formApptEdit=AppointmentL.MakeEditOfNew(appointment,_patient);
			formApptEdit.IsNew=true;
			formApptEdit.FuncIsPlaceFitted=x => true;
			formApptEdit.ShowDialog();
			if(formApptEdit.DialogResult==DialogResult.OK) {
				appointment=formApptEdit.GetAppointmentCur();
				if(appointment.IsNewPatient) {
					AutomationL.Trigger(EnumAutomationTrigger.ApptNewPatCreate,null,appointment.PatNum,appointment.AptNum);
				}
				AutomationL.Trigger(EnumAutomationTrigger.ApptCreate,null,appointment.PatNum,appointment.AptNum);
				RefreshModuleDataPatient(_patient.PatNum);
				GlobalFormOpenDental.PatientSelected(_patient,true,false);
				_textPlacement=formApptEdit.TextPlacement;
				Routed_ShowPlacement(appointment.AptNum);
				contrApptPanel.SelectedAptNum=appointment.AptNum;
			}
			RefreshPeriod();
			RefreshModuleScreenButtonsRight();
		}
		#endregion Edit Appointment

		#region Move
		///<summary>contrApptPanel_ApptMoved. appointment has the place it was dropped on.</summary>
		private void Routed_ApptMoved(Appointment appointment,Appointment appointmentOld) {
			if(!AppointmentL.IsWhereShown(this,appointmentOld,contrApptPanel.GetDataRowForSelected()) || !MoveAppointment(appointment,appointmentOld)) {
				RefreshPeriod();//Refused or cancelled: nothing was moved. Show what the schedule holds now.
				return;
			}
			if(_isPatientMaybeChanged || !IsPatientShownKept(appointment.PatNum)) {//CLICKS: else the move left the patient as they are on the screen
				RefreshModuleDataPatient(appointment.PatNum);
			}
			GlobalFormOpenDental.PatientSelected(_patient,true,false);
			RefreshPeriod();
			ODEvent.Fire(ODEventType.AppointmentEdited,appointment);
			Plugins.HookAddCode(this,"ContrAppt.ContrApptSheet2_MouseUp_end",appointment,appointmentOld);
			Plugins.HookAddCode(this,"ContrAppt.contrApptPanel_ApptMoved_end",appointment,appointmentOld);
		}

		///<summary>CLICKS: the last move broke the appointment first, or asked whether the patient's status follows the operatory and was told Yes: nothing else of a move changes the patient.</summary>
		private bool _isPatientMaybeChanged;

		private string AskOfMove(OpenPmsDentalBusiness.Api.ApiQuestion apiQuestion) {
			string answer=AppointmentL.Ask(apiQuestion);
			_isPatientMaybeChanged|=answer==AppointmentAnswer.Yes && (apiQuestion.Code==AppointmentAnswer.Prospective || apiQuestion.Code==AppointmentAnswer.NotProspective);
			return answer;
		}

		///<summary>The last part of MoveAppointment: the save. appointmentToBreak: the appointment as it was, when the practice wants it broken first. False when it was
		///refused or stopped: the user has been told, and nothing is stored.</summary>
		private bool Routed_Move(Appointment appointment,Appointment appointmentOld,Patient patient,Appointment appointmentToBreak,ProcedureCode procedureCodeBroken,
			bool isBrokenMissed)
		{
			AppointmentBreak appointmentBreak=null;
			if(appointmentToBreak!=null && !AppointmentL.TryGatherBreak(appointmentToBreak,patient,procedureCodeBroken,out appointmentBreak,isBrokenMissed)) {
				return false;
			}
			_isPatientMaybeChanged=appointmentBreak!=null;
			AppointmentPlacedResult appointmentPlacedResult=null;
			if(!AppointmentL.TrySaveBreak(this,appointmentBreak,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				appointmentPlacedResult=AppointmentSaves.Move(appointment,appointmentOld,isFromPinboard:false,appointmentBreak?.Broken,AskOfMove);
			})) {
				return false;
			}
			AppointmentL.ShowWarnings(this,appointmentPlacedResult);
			if(appointmentBreak!=null) {
				AppointmentL.AfterBroken(appointmentToBreak,patient);
			}
			AppointmentL.SendSiu(patient,EventTypeHL7.S13,appointment);
			return true;
		}

		///<summary>The last part of the drop from the pinboard. Refused, the appointment stays on the pinboard.</summary>
		private void Routed_DropFromPinboard(DataRow dataRowPinned,Appointment appointment,Appointment appointmentOld) {
			bool isPlanned=appointmentOld.AptStatus==ApptStatus.Planned;
			_isPatientMaybeChanged=false;
			AppointmentPlacedResult appointmentPlacedResult=null;
			if(!AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				appointmentPlacedResult=isPlanned ? AppointmentSaves.SchedulePlanned(appointment,appointmentOld,AskOfMove,dataRowPinned)
					: AppointmentSaves.Move(appointment,appointmentOld,isFromPinboard:true,null,AskOfMove,dataRowPinned);
			})) {
				RefreshPeriod();
				pinBoard_ApptMovedFromPinboard_Cleanup();
				return;
			}
			AppointmentL.ShowWarnings(this,appointmentPlacedResult);
			bool isCreate=isPlanned || appointmentOld.AptStatus==ApptStatus.UnschedList;
			AppointmentL.SendSiu(_patient,isCreate ? EventTypeHL7.S12 : EventTypeHL7.S13,appointment);
			if(appointmentPlacedResult.ProcNumsElsewhere.Count>0) {
				MsgBox.Show(this,"One or more procedures could not be scheduled because they were already attached to another appointment. Someone probably forgot to update the planned appointment in the Chart Module.");
				using FormApptEdit formApptEdit=new FormApptEdit(appointment.AptNum);
				CheckStatus();
				formApptEdit.IsNew=true;
				formApptEdit.ShowDialog();
				_isPatientMaybeChanged=true;
				if(formApptEdit.DialogResult!=DialogResult.OK) {//the window took the appointment back
					RefreshModuleScreenButtonsRight();
					RefreshPeriod();
					pinBoard_ApptMovedFromPinboard_Cleanup();
					return;
				}
			}
			pinBoard.ClearApt(PIn.Long(dataRowPinned["AptNum"].ToString()));//a planned one: appointment is the one made from it
			contrApptPanel.SelectedAptNum=appointment.AptNum;
			if(_isPatientMaybeChanged || !IsPatientShownKept(appointment.PatNum)) {//the operatory can have changed the patient's status
				RefreshModuleDataPatient(appointment.PatNum);
			}
			RefreshPeriod();
			RefreshModuleScreenButtonsRight();
			if(isCreate && Automations.GetFirstOrDefault(x => x.Autotrigger==EnumAutomationTrigger.ProcSchedule)!=null) {//else nobody asks for the procedures
				List<string> listProcCodes=Procedures.GetProcsForSingle(appointment.AptNum,false).Select(x => ProcedureCodes.GetProcCode(x.CodeNum).ProcCode).ToList();
				AutomationL.Trigger(EnumAutomationTrigger.ProcSchedule,listProcCodes,appointment.PatNum);
			}
			ODEvent.Fire(ODEventType.AppointmentEdited,appointment);
			Plugins.HookAddCode(this,"ContrAppt.pinBoard_MouseUp_end",appointment,_patient);//hook name is historical
			pinBoard_ApptMovedFromPinboard_Cleanup();
		}
		#endregion Move

		#region Break, unschedule and delete
		///<summary>Where a broken appointment goes, as the operation takes it: the user's choice, unless they may not send it there.</summary>
		private static string Routed_GetThen(Appointment appointment,ApptBreakSelection apptBreakSelection) {
			Appointment appointmentBroken=appointment.Copy();
			appointmentBroken.AptStatus=ApptStatus.Broken;//as it is when it goes there
			if(apptBreakSelection==ApptBreakSelection.Unsched && AppointmentL.ValidateApptUnsched(appointmentBroken)) {
				return "Unscheduled";
			}
			return apptBreakSelection==ApptBreakSelection.Pinboard && AppointmentL.ValidateApptToPinboard(appointmentBroken) ? "Pinboard" : "Stay";
		}

		private void Routed_Break(Appointment appointment,Patient patient,ProcedureCode procedureCode,bool? isMissed,ApptBreakSelection apptBreakSelection) {
			string then=Routed_GetThen(appointment,apptBreakSelection);
			if(AppointmentL.BreakRouted(appointment,patient,procedureCode,then,isMissed:isMissed) && then=="Pinboard") {
				AppointmentL.CopyAptToPinboardHelper(appointment);
			}
			ModuleSelected(patient.PatNum);
			Plugins.HookAddCode(this,"ContrAppt.OnBreak_Click_end",appointment,_patient);
		}

		private void Routed_Unschedule(Appointment appointment,Patient patient) {
			if(AppointmentL.AskBreakRequired(appointment,patient,out AppointmentBreak appointmentBreak)) {
				AppointmentL.UnscheduleRouted(appointment,patient,appointmentBreak);
				ModuleSelected(patient.PatNum);
				Plugins.HookAddCode(this,"ContrAppt.OnUnsched_Click_end",appointment,_patient);
			}
		}

		private void Routed_Delete(Appointment appointment,DataRow dataRowShown,bool showPrompt) {
			if(!AppointmentL.IsWhereShown(this,appointment,dataRowShown,isStatusCompared:showPrompt)) {//without its prompt it comes after a break
				RefreshPeriod();
				return;
			}
			bool isNote=appointment.AptStatus.In(ApptStatus.PtNote,ApptStatus.PtNoteCompleted);
			if(showPrompt && !MsgBox.Show(this,MsgBoxButtons.OKCancel,isNote ? "Delete Patient Note?" : "Delete Appointment?")) {
				return;
			}
			if(!AppointmentL.AskBreakRequired(appointment,_patient,out AppointmentBreak appointmentBreak)) {
				return;
			}
			bool isNoteKept=appointment.Note!="" && MessageBox.Show(Commlogs.GetDeleteApptCommlogMessage(appointment.Note,appointment.AptStatus),
				Lan.g(this,"Question..."),MessageBoxButtons.YesNo)==DialogResult.Yes;
			if(!AppointmentL.DeleteRouted(appointment,_patient,AppointmentDeletePlace.Schedule,isNoteKept,appointmentBreak)) {
				RefreshPeriod();
				return;
			}
			if(!isNote) {
				AppointmentL.SendSiu(_patient,EventTypeHL7.S17,appointment);
			}
			ODEvent.Fire(ODEventType.AppointmentEdited,appointment);
			contrApptPanel.SelectedAptNum=-1;
			pinBoard.SelectedIndex=-1;
			for(int i=pinBoard.ListPinBoardItems.Count-1;i>=0;i--) {
				if(appointment.AptNum==pinBoard.ListPinBoardItems[i].AptNum) {
					pinBoard.ClearAt(i);
				}
			}
			ModuleSelected(_patient==null ? 0 : _patient.PatNum);
			Plugins.HookAddCode(this,"ContrAppt.OnDelete_Click_end",appointment,_patient);
		}

		///<summary>Clears a new appointment that never made it off the pinboard: it is deleted. False when that was refused, which the user has been told: it is still stored.</summary>
		private bool Routed_ClearFromPinboard(long aptNum) {
			if(!AppointmentCalls.IsOn()) {
				Appointments.Delete(aptNum,true);
				return true;
			}
			return AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				AppointmentSaves.Delete(new List<long> { aptNum },AppointmentDeletePlace.PinboardClear);
			});
		}
		#endregion Break, unschedule and delete
	}
}
