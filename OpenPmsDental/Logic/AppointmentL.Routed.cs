// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.5, 4.6 and section 7): what the windows share once appointments are saved through the OpenPMS API: the broken
// procedure's window before the save instead of after it, what stays the program's own after one (the adjustment, the commlog entry, the HL7 message, the
// automations), a question of the API, and a refusal shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.HL7;

namespace OpenPmsDental {
	///<summary>How an appointment is to be broken, as the user settled it before the save.</summary>
	public sealed class AppointmentBreak {
		///<summary>What the save takes: missed or cancelled, and the broken procedure's values.</summary>
		public AppointmentBroken Broken { get; }
		///<summary>The account note typed in the broken procedure's window, which the save does not take: it is stored after it. "" for none.</summary>
		public string BillingNote { get; internal set; }="";
		public long CodeNum { get; internal set; }

		public AppointmentBreak(AppointmentBroken appointmentBroken) {
			Broken=appointmentBroken;
		}
	}

	public partial class AppointmentL {
		#region Questions and refusals
		///<summary>Puts a question of the API to the user, in its words, which are the program's.</summary>
		public static string Ask(ApiQuestion apiQuestion) {
			return AppointmentAnswer.Of(MessageBox.Show(apiQuestion.Text,"",MessageBoxButtons.YesNo)==DialogResult.Yes);
		}

		///<summary>Runs a save of appointments or schedules. A refusal is shown and false is returned: nothing was saved, and what is on the screen is read again.
		///</summary>
		public static bool TrySave(IWin32Window? owner,Action actionSave,TableBase? row=null,TableBase? rowOld=null) {
			return ProceduresQuestionL.TrySave(owner,actionSave,row,rowOld);
		}

		///<summary>After the save of a window that closes was refused: whether it closes all the same, and its changes are lost.</summary>
		public static bool IsClosedUnsaved(IWin32Window? owner) {
			return MessageBox.Show(owner,Lan.g("Appointments","The changes were not saved. Close the window and lose them?"),"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		///<summary>After a save of the appointment book's setup. The API signals the other computers itself: this computer's lists alone are read again. Else
		///DataValid.SetInvalid, as before.</summary>
		public static void SetInvalid(params InvalidType[] arrayInvalidTypes) {
			if(AppointmentCalls.IsOn()) {
				DataValid.SetInvalidNoSignal(arrayInvalidTypes);
				return;
			}
			DataValid.SetInvalid(arrayInvalidTypes);
		}

		///<summary>What the API left undone, if anything.</summary>
		public static void ShowWarnings(IWin32Window? owner,AppointmentPlacedResult appointmentPlacedResult) {
			if(appointmentPlacedResult.Warnings.Count>0) {
				MessageBox.Show(owner,string.Join("\r\n",appointmentPlacedResult.Warnings));
			}
		}

		///<summary>Whether the appointment is still where the schedule or the pinboard drew it. When not, someone else moved it: the user is told, and nothing is
		///done. isStatusCompared: not for the pinboard, whose row can be older than the break that came before it.</summary>
		public static bool IsWhereShown(IWin32Window? owner,Appointment appointment,DataRow? dataRowShown,bool isStatusCompared=true) {
			if(AppointmentSaves.IsWhereShown(appointment,dataRowShown,isStatusCompared)) {
				return true;
			}
			MessageBox.Show(owner,Lan.g("Appointments",AppointmentSaves.TextMovedElsewhere));
			return false;
		}

		///<summary>Whether the appointment would start on a blockout its type may not start on, as the schedule checks after a save.</summary>
		public static bool IsStartOnBlockout(Appointment appointment) {
			return Appointments.GetBlockoutsOverlappingNoSchedule(appointment).Exists(x => appointment.AptDateTime>=x.DateTimeStart && appointment.AptDateTime<x.DateTimeStop);
		}

		///<summary>What a save that fits an appointment into its place did with it, in the schedule's words; "" when it was kept. apptStatusSent: the status it was saved
		///with, since one sent to the unscheduled list by the user is there for that. isOnBlockout: IsStartOnBlockout before the save.</summary>
		public static string GetPlacementText(AppointmentPlacedResult appointmentPlacedResult,ApptStatus apptStatusSent,bool isOnBlockout) {
			if(appointmentPlacedResult.Placement==AppointmentPlacedResult.PlacementShortened) {
				return "Appointment is too long and would overlap another appointment or blockout.  Automatically shortened to fit.";
			}
			if(appointmentPlacedResult.Placement!=AppointmentPlacedResult.PlacementUnscheduled || apptStatusSent!=ApptStatus.Scheduled) {
				return "";
			}
			return isOnBlockout ? "Appointment type cannot be scheduled on this blockout.  Moving appointment to pinboard."
				: "Appointment start time would overlap another appointment.  Moving appointment to pinboard.";
		}
		#endregion Questions and refusals

		#region Recalls
		///<summary>A recall's appointment through the API: for the pinboard, or at a place (dateTime, opNum) with the checks and questions of a move. Throws
		///ApplicationException when it is refused, as CreateRecallApt does; ProcedureCalls.GetTextShown gives its text. recallNum: 0 for the prophy or perio recall that is
		///due.</summary>
		public static AppointmentPlacedResult CreateRecallRouted(Patient patient,long recallNum,DateTime dateTime,long opNum) {
			try {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				AppointmentPlacedResult appointmentPlacedResult=AppointmentSaves.CreateRecall(patient.PatNum,recallNum,opNum==0 ? DateTime.MinValue : dateTime,opNum,Ask);
				if(appointmentPlacedResult.Appointment==null) {
					throw new ApplicationException(Lan.g("AppointmentL","No special type recall is due."));
				}
				ShowWarnings(null,appointmentPlacedResult);
				return appointmentPlacedResult;
			}
			catch(ApiException ex) {
				throw new ApplicationException(ProcedureCalls.GetPlainText(ex),ex);
			}
		}

		///<summary>The text of an exception of CreateRecallApt; nothing is shown for a save the user stopped.</summary>
		public static void ShowRecallRefusal(Exception ex) {
			string text=ProcedureCalls.GetTextShown(ex);
			if(text!="") {
				MessageBox.Show(text);
			}
		}
		#endregion Recalls

		#region Broken
		///<summary>Whether the practice wants the appointment broken before it leaves its place (BrokenApptRequiredOnMove), and then how: missed or cancelled, and the
		///broken procedure's window. False when the user cancelled. appointmentBreak is null when it need not be broken.</summary>
		public static bool AskBreakRequired(Appointment appointment,Patient? patient,out AppointmentBreak? appointmentBreak) {
			appointmentBreak=null;
			if(!PrefC.GetBool(PrefName.BrokenApptRequiredOnMove) || appointment.AptStatus!=ApptStatus.Scheduled) {
				return true;
			}
			FrmApptBreakRequired frmApptBreakRequired=new FrmApptBreakRequired();
			frmApptBreakRequired.ShowDialog();
			if(!frmApptBreakRequired.IsDialogOK) {
				return false;
			}
			appointmentBreak=GatherBreak(appointment,patient??Patients.GetPat(appointment.PatNum),frmApptBreakRequired.ProcedureCodeBrokenSelected,
				frmApptBreakRequired.IsMissed);
			return true;
		}

		///<summary>The values of the break: with a code, the broken procedure's window is shown on a procedure that is not stored; Cancel there breaks the appointment
		///without it, as before. isMissed: null when the practice charts neither and nothing was asked.</summary>
		public static AppointmentBreak? GatherBreak(Appointment appointment,Patient patient,ProcedureCode? procedureCode,bool? isMissed=null) {
			if(isMissed==null && procedureCode!=null) {
				isMissed=procedureCode.ProcCode=="D9986";
			}
			if(isMissed==null) {
				return null;
			}
			AppointmentBreak appointmentBreak=new AppointmentBreak(new AppointmentBroken { BreakType=isMissed.Value ? "Missed" : "Cancelled" });
			if(procedureCode==null || procedureCode.CodeNum==0) {
				return appointmentBreak;//the practice does not have the code
			}
			List<Procedure> listProcedures=new List<Procedure>();
			List<PaySplit> listPaySplits=new List<PaySplit>();
			if(PrefC.GetYN(PrefName.PrePayAllowedForTpProcs) && appointment.AptNum>0) {
				listProcedures=Procedures.GetProcsForSingle(appointment.AptNum,false);
				if(listProcedures.Count>0) {
					listPaySplits=BrokenApptPrepayments.GetForProcs(listProcedures);
				}
			}
			bool isNonRefundable=false;
			Procedure procedureBroken=new Procedure();
			FillBrokenProcedure(procedureBroken,appointment,patient,procedureCode,listProcedures,listPaySplits,ref isNonRefundable);
			ChartEntry.MakeUnsaved(procedureBroken);
			using FormProcBroken formProcBroken=new FormProcBroken(procedureBroken,isNonRefundable);
			formProcBroken.IsNew=true;
			formProcBroken.IsUnsaved=true;
			formProcBroken.ShowDialog();
			if(formProcBroken.IsProcDeleted) {
				appointmentBreak.Broken.IsProcedureCharted=false;
				return appointmentBreak;
			}
			appointmentBreak.Broken.IsProcedureCharted=true;
			appointmentBreak.Broken.ProcDate=DateOnly.FromDateTime(procedureBroken.ProcDate);
			appointmentBreak.Broken.ProcFee=(decimal)procedureBroken.ProcFee;
			appointmentBreak.Broken.ProvNum=procedureBroken.ProvNum;
			appointmentBreak.Broken.ClinicNum=procedureBroken.ClinicNum;
			appointmentBreak.Broken.Note=procedureBroken.Note;
			appointmentBreak.BillingNote=procedureBroken.BillingNote;
			appointmentBreak.CodeNum=procedureCode.CodeNum;
			return appointmentBreak;
		}

		///<summary>What stays the program's own once the API broke an appointment, in the order it had: the HL7 message, the account note, the adjustment, the commlog
		///entry, the automation. appointmentBroken: the appointment as it was broken, at its old place.</summary>
		public static void AfterBroken(Appointment appointmentBroken,Patient patient,AppointmentBreak? appointmentBreak,AppointmentPlacedResult appointmentPlacedResult) {
			appointmentBroken=appointmentBroken.Copy();
			appointmentBroken.AptStatus=ApptStatus.Broken;
			SendSiu(patient,EventTypeHL7.S15,appointmentBroken);
			if(!string.IsNullOrEmpty(appointmentBreak?.BillingNote)) {
				foreach(long procNum in appointmentPlacedResult.ProcNumsCompleted) {
					Procedure procedure=Procedures.GetOneProc(procNum,includeNote:false);
					if(procedure==null || procedure.CodeNum!=appointmentBreak!.CodeNum) {
						continue;
					}
					Procedure procedureOld=procedure.Copy();
					procedure.BillingNote=appointmentBreak.BillingNote;
					TrySave(null,() => Procedures.UpdateFields(procedure,procedureOld));
				}
			}
			ShowBrokenAdjustment(appointmentBroken,patient);
			ShowBrokenCommlog(appointmentBroken,patient);
			ODEvent.Fire(ODEventType.AppointmentEdited,appointmentBroken);
			AutomationL.Trigger(EnumAutomationTrigger.ApptBreak,null,patient.PatNum);
		}

		///<summary>Breaks the appointment through the API, with its windows before and after. then: "Stay", "Unscheduled" or "Pinboard". False when it was refused, which
		///the user has been told; appointment then is as it was. appointment else has the columns as stored.</summary>
		public static bool BreakRouted(Appointment appointment,Patient patient,ProcedureCode? procedureCode,string then,AppointmentBreak? appointmentBreak=null) {
			appointmentBreak??=GatherBreak(appointment,patient,procedureCode);
			Appointment appointmentOld=appointment.Copy();
			AppointmentPlacedResult? appointmentPlacedResult=null;
			if(!TrySave(null,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				appointmentPlacedResult=AppointmentSaves.Break(appointment,appointmentBreak?.Broken,then,Ask);
			})) {
				return false;
			}
			ShowWarnings(null,appointmentPlacedResult!);
			AfterBroken(appointmentOld,patient,appointmentBreak,appointmentPlacedResult!);
			if(appointmentPlacedResult!.Placement==AppointmentPlacedResult.PlacementUnscheduled) {
				SendSiu(patient,EventTypeHL7.S15,appointment);//SetApptUnschedHelper sends its own
			}
			return true;
		}

		///<summary>The appointment to the Unscheduled List, broken first when the practice wants that. False when it was refused, which the user has been told.</summary>
		public static bool UnscheduleRouted(Appointment appointment,Patient patient,AppointmentBreak? appointmentBreak,bool doFireApptEvent=true) {
			Appointment appointmentOld=appointment.Copy();
			AppointmentPlacedResult? appointmentPlacedResult=null;
			if(!TrySave(null,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				appointmentPlacedResult=AppointmentSaves.Unschedule(appointment,appointmentBreak?.Broken,Ask);
			})) {
				return false;
			}
			ShowWarnings(null,appointmentPlacedResult!);
			if(appointmentBreak!=null) {
				AfterBroken(appointmentOld,patient,appointmentBreak,appointmentPlacedResult!);
			}
			SendSiu(patient,appointmentPlacedResult!.Placement==AppointmentPlacedResult.PlacementDeleted ? EventTypeHL7.S17 : EventTypeHL7.S15,appointment);
			if(doFireApptEvent) {
				ODEvent.Fire(ODEventType.AppointmentEdited,appointment);
			}
			return true;
		}

		///<summary>Deletes an appointment through the API, broken first when the practice wants that. isNoteKept: its note goes into a commlog entry. False when it was
		///refused, which the user has been told.</summary>
		public static bool DeleteRouted(Appointment appointment,Patient patient,AppointmentDeletePlace appointmentDeletePlace,bool isNoteKept,AppointmentBreak? appointmentBreak) {
			if(!TrySave(null,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				AppointmentSaves.Delete(new List<long> { appointment.AptNum },appointmentDeletePlace,isNoteKept,appointmentBreak?.Broken);
			})) {
				return false;
			}
			if(appointmentBreak!=null) {
				//The answer names no procedures: the broken one's account note stays off (docs/port-notes/MA-ROUTE-APPT.md).
				AfterBroken(appointment,patient,appointmentBreak,new AppointmentPlacedResult());
			}
			return true;
		}

		private static void ShowBrokenAdjustment(Appointment appointment,Patient patient) {
			if(!PrefC.GetBool(PrefName.BrokenApptAdjustment)) {
				return;
			}
			Adjustment adjustment=new Adjustment();
			adjustment.DateEntry=DateTime.Today;
			adjustment.AdjDate=DateTime.Today;
			adjustment.ProcDate=DateTime.Today;
			adjustment.ProvNum=appointment.ProvNum;
			adjustment.PatNum=patient.PatNum;
			adjustment.AdjType=PrefC.GetLong(PrefName.BrokenAppointmentAdjustmentType);
			adjustment.ClinicNum=appointment.ClinicNum;
			using FormAdjust formAdjust=new FormAdjust(patient,adjustment);
			formAdjust.IsNew=true;
			formAdjust.ShowDialog();
		}

		private static void ShowBrokenCommlog(Appointment appointment,Patient patient) {
			if(!PrefC.GetBool(PrefName.BrokenApptCommLog)) {
				return;
			}
			Commlog commlog=new Commlog();
			commlog.PatNum=patient.PatNum;
			commlog.CommDateTime=DateTime.Now;
			commlog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.APPT);
			commlog.Note=Lan.g("Appointment","Appt BROKEN for")+" ";
			if(!string.IsNullOrWhiteSpace(appointment.ProcDescript)) {
				commlog.Note+=appointment.ProcDescript+" ";
			}
			commlog.Note+=appointment.AptDateTime.ToString("ddd")+" "+appointment.AptDateTime.ToString();
			commlog.Mode_=CommItemMode.None;
			commlog.UserNum=Security.CurUser.UserNum;
			commlog.IsNew=true;
			FrmCommItem frmCommItem=new FrmCommItem(commlog);
			frmCommItem.ShowDialog();
		}
		#endregion Broken

		#region HL7
		///<summary>The scheduling message to another program, when an HL7 definition sends one. The API writes none (its docs/core-writes.md): it stays the program's
		///until HL7 moves.</summary>
		public static void SendSiu(Patient patient,EventTypeHL7 eventTypeHL7,Appointment appointment) {
			if(!HL7Defs.IsExistingHL7Enabled()) {
				return;
			}
			MessageHL7 messageHL7=MessageConstructor.GenerateSIU(patient,Patients.GetPat(patient.Guarantor),eventTypeHL7,appointment);
			if(messageHL7==null) {//no outbound SIU message is defined
				return;
			}
			HL7Msgs.Insert(new HL7Msg { AptNum=appointment.AptNum,HL7Status=HL7MessageStatus.OutPending,MsgText=messageHL7.ToString(),PatNum=patient.PatNum });
		}
		#endregion HL7
	}
}
