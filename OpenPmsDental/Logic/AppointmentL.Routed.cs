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
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.HL7;

namespace OpenPmsDental {
	///<summary>How an appointment is to be broken, as the user settled it before the save.</summary>
	public sealed class AppointmentBreak {
		///<summary>What the save takes: missed or cancelled, and the broken procedure's values.</summary>
		public AppointmentBroken Broken { get; }
		public long CodeNum { get; internal set; }
		///<summary>What the broken procedure's window holds, to open it again with after a refusal; null when there is none in the break.</summary>
		public Procedure? ProcedureBroken { get; internal set; }
		public bool IsNonRefundable { get; internal set; }

		public AppointmentBreak(AppointmentBroken appointmentBroken,Procedure? procedureBroken=null) {
			Broken=appointmentBroken;
			if(procedureBroken!=null) {
				SetProcedure(procedureBroken);
			}
		}

		///<summary>Puts the values of the broken procedure into what the save takes; null for a break without one.</summary>
		internal void SetProcedure(Procedure? procedureBroken) {
			ProcedureBroken=procedureBroken;
			Broken.IsProcedureCharted=procedureBroken!=null;
			Broken.ProcDate=procedureBroken==null ? (DateOnly?)null : DateOnly.FromDateTime(procedureBroken.ProcDate);
			Broken.ProcFee=(decimal?)procedureBroken?.ProcFee;
			Broken.ProvNum=procedureBroken?.ProvNum;
			Broken.ClinicNum=procedureBroken?.ClinicNum;
			Broken.Note=procedureBroken?.Note;
			Broken.BillingNote=procedureBroken?.BillingNote;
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
		public static bool IsClosedUnsaved(Form owner) {
			return LogOffL.IsClosedUnsaved(owner.Text,
				() => MessageBox.Show(owner,Lan.g("Appointments","The changes were not saved. Close the window and lose them?"),"",MessageBoxButtons.YesNo)==DialogResult.Yes);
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
		///<param name="isProviderTold">The user was told before the save why the provider of completed procedures stays.</param>
		public static void ShowWarnings(IWin32Window? owner,AppointmentPlacedResult appointmentPlacedResult,bool isProviderTold=false) {
			List<string> listWarnings=AppointmentAnswer.GetWarningsUntold(appointmentPlacedResult.Warnings,isProviderTold);
			if(listWarnings.Count>0) {
				MessageBox.Show(owner,string.Join("\r\n",listWarnings));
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

		///<summary>For an appointment that was there already: one just made goes to the pinboard instead.</summary>
		public const string TEXT_START_TAKEN="The start of this appointment is taken by another appointment.  It was left where it is, with its length: move one of them.";

		///<summary>What a save that fits an appointment into its place did with it, and why, in the schedule's words; "" when it was kept, or went where the user sent it.</summary>
		public static string GetPlacementText(AppointmentPlacedResult appointmentPlacedResult) {
			if(appointmentPlacedResult.Placement==AppointmentPlacedResult.PlacementKept) {
				return appointmentPlacedResult.PlacementReason==AppointmentPlacedResult.ReasonStartTaken && appointmentPlacedResult.Appointment?.AptStatus==ApptStatus.Scheduled
					? TEXT_START_TAKEN : "";
			}
			return appointmentPlacedResult.PlacementReason switch {
				AppointmentPlacedResult.ReasonTooLong => "Appointment is too long and would overlap another appointment or blockout.  Automatically shortened to fit.",
				AppointmentPlacedResult.ReasonBlockout => "Appointment type cannot be scheduled on this blockout.  Moving appointment to pinboard.",
				AppointmentPlacedResult.ReasonStartTaken => "Appointment start time would overlap another appointment.  Moving appointment to pinboard.",
				_ => "",
			};
		}
		#endregion Questions and refusals

		#region New appointments
		///<summary>Stores a new appointment as Edit Appointment opens on it, as the program does: nobody else can take its time meanwhile. appointment gets its number; it has
		///none when the API does not take it before the window's Save, which then stores it. False when it cannot be made at all, which the user has been told.</summary>
		public static bool TryStoreDraft(IWin32Window? owner,Appointment appointment) {
			return TrySave(owner,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				AppointmentEdits.StoreDraft(appointment,Ask);
			});
		}

		///<summary>Edit Appointment on what TryStoreDraft left.</summary>
		public static FormApptEdit MakeEditOfNew(Appointment appointment,Patient patient,List<long>? listProcNumsPreSelected=null) {
			return appointment.AptNum>0 ? new FormApptEdit(appointment.AptNum,listProcNumsPreSelected:listProcNumsPreSelected,appointmentStored:ApiRouting.IsReadInThisBuild(ApiArea.Appointments) ? appointment : null)//closed before its answer, the window takes the draft back
				: new FormApptEdit(0,patient:patient,listProcNumsPreSelected:listProcNumsPreSelected,appointmentNew:appointment);
		}
		#endregion New appointments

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
			return TryGatherBreak(appointment,patient??Patients.GetPat(appointment.PatNum),frmApptBreakRequired.ProcedureCodeBrokenSelected,out appointmentBreak,frmApptBreakRequired.IsMissed);
		}

		///<summary>The values of the break: with a code, the broken procedure's window is shown on a procedure that is not stored; Cancel there breaks the appointment
		///without it, as before. isMissed: null when the practice charts neither and nothing was asked.</summary>
		///<param name="appointmentBreakAgain">The break a refused save was made with: its window opens with what was typed.</param>
		///<returns>False, having said why, when what was prepaid cannot be read: nothing is broken then.</returns>
		public static bool TryGatherBreak(Appointment appointment,Patient patient,ProcedureCode? procedureCode,out AppointmentBreak? appointmentBreakGathered,bool? isMissed=null,
			AppointmentBreak? appointmentBreakAgain=null)
		{
			appointmentBreakGathered=null;
			if(isMissed==null && procedureCode!=null) {
				if(string.IsNullOrEmpty(procedureCode.ProcCode)) {//the practice does not have the code of the one that was chosen, so the code does not say which it was
					BrokenApptProcedure brokenApptProcedure=(BrokenApptProcedure)PrefC.GetInt(PrefName.BrokenApptProcedure);
					isMissed=brokenApptProcedure==BrokenApptProcedure.Missed || (brokenApptProcedure!=BrokenApptProcedure.Cancelled && !ProcedureCodes.HasMissedCode());
				}
				else {
					isMissed=procedureCode.ProcCode=="D9986";
				}
			}
			if(isMissed==null) {
				return true;
			}
			AppointmentBreak appointmentBreak=new AppointmentBreak(new AppointmentBroken { BreakType=isMissed.Value ? "Missed" : "Cancelled" });
			if(procedureCode==null || procedureCode.CodeNum==0) {
				appointmentBreak.SetProcedure(null);//the practice does not have the code: no procedure was shown to the user, so the API charts none, and charges nothing
				appointmentBreakGathered=appointmentBreak;
				return true;
			}
			if(appointmentBreakAgain?.ProcedureBroken!=null && appointmentBreakAgain.CodeNum==procedureCode.CodeNum) {
				ShowBrokenProcedure(appointmentBreakAgain);
				appointmentBreakGathered=appointmentBreakAgain;
				return true;
			}
			double amtPrepaid=0;
			if(PrefC.GetYN(PrefName.PrePayAllowedForTpProcs) && appointment.AptNum>0 && IsPrepaidKept(procedureCode)) {
				if(UI.ApiListWindow.IsReadThroughApi) {//READS-APPT, part 7 f
					if(!UI.ApiListWindow.TryRead(Form.ActiveForm,() => amtPrepaid=AppointmentPrepaid.Read(appointment.AptNum))) {
						return false;
					}
				}
				else {
					List<Procedure> listProcedures=Procedures.GetProcsForSingle(appointment.AptNum,false);
					amtPrepaid=listProcedures.Count==0 ? 0 : BrokenApptPrepayments.GetTotal(listProcedures,BrokenApptPrepayments.GetForProcs(listProcedures));
				}
			}
			bool isNonRefundable=false;
			Procedure procedureBroken=new Procedure();
			FillBrokenProcedure(procedureBroken,appointment,patient,procedureCode,amtPrepaid,ref isNonRefundable);
			ChartEntry.MakeUnsaved(procedureBroken);
			appointmentBreak.CodeNum=procedureCode.CodeNum;
			appointmentBreak.ProcedureBroken=procedureBroken;
			appointmentBreak.IsNonRefundable=isNonRefundable;
			ShowBrokenProcedure(appointmentBreak);
			appointmentBreakGathered=appointmentBreak;
			return true;
		}

		///<summary>Tests only: instead of the broken procedure's window; false for its Cancel.</summary>
		public static Func<Procedure,bool>? FuncShowBrokenOverride { get; set; }

		///<summary>The broken procedure's window on the values the break has, and what it then has.</summary>
		private static void ShowBrokenProcedure(AppointmentBreak appointmentBreak) {
			Procedure procedureBroken=appointmentBreak.ProcedureBroken!;
			bool isKept;
			if(FuncShowBrokenOverride!=null) {
				isKept=FuncShowBrokenOverride(procedureBroken);
			}
			else {
				using FormProcBroken formProcBroken=new FormProcBroken(procedureBroken,appointmentBreak.IsNonRefundable);
				formProcBroken.IsNew=true;
				formProcBroken.IsUnsaved=true;
				formProcBroken.ShowDialog();
				isKept=!formProcBroken.IsProcDeleted;
			}
			appointmentBreak.SetProcedure(isKept ? procedureBroken : null);
		}

		///<summary>Runs a save that breaks an appointment. Refused, the user is told why and asked whether to go on: the broken procedure's window then opens again with what was
		///typed, and the save is tried again. Not when the appointment itself was changed elsewhere, or the user stopped the save: the texts typed are shown to copy then. False
		///when it was not saved. funcAskAgain: asks with the refusal's text; null for a message box.</summary>
		public static bool TrySaveBreak(IWin32Window? owner,AppointmentBreak? appointmentBreak,Action actionSave,Func<string,bool>? funcAskAgain=null) {
			funcAskAgain??=text => MessageBox.Show(owner,text+"\r\n\r\n"+Lan.g("Appointments","Open the broken procedure again, with what you entered?"),"",
				MessageBoxButtons.YesNo)==DialogResult.Yes;
			while(true) {
				try {
					actionSave();
					return true;
				}
				catch(ApiException ex) {
					if(appointmentBreak?.ProcedureBroken==null || ex is ApiConfirmDeclinedException) {
						ProceduresQuestionL.ShowRefusal(owner,ex);
						return false;
					}
					if(ex is ApiPreconditionFailedException) {
						ProceduresQuestionL.ShowRefusal(owner,ex);
						ShowTextsTyped(appointmentBreak.ProcedureBroken);
						return false;
					}
					if(!funcAskAgain(ProcedureCalls.GetUserText(ex))) {
						return false;
					}
					ShowBrokenProcedure(appointmentBreak);
				}
			}
		}

		private static void ShowTextsTyped(Procedure procedureBroken) {
			string text=string.Join("\r\n\r\n",new[] { procedureBroken.Note,procedureBroken.BillingNote }.Where(x => !string.IsNullOrWhiteSpace(x)));
			if(text!="") {
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(Lan.g("Appointments","The broken procedure was not saved. Its notes, to copy:")+"\r\n"+text);
				msgBoxCopyPaste.ShowDialog();
			}
		}

		///<summary>What stays the program's own once the API broke an appointment, in the order it had: the HL7 message, the adjustment, the commlog
		///entry, the automation. appointmentBroken: the appointment as it was broken, at its old place.</summary>
		public static void AfterBroken(Appointment appointmentBroken,Patient patient) {
			appointmentBroken=appointmentBroken.Copy();
			appointmentBroken.AptStatus=ApptStatus.Broken;
			SendSiu(patient,EventTypeHL7.S15,appointmentBroken);
			ShowBrokenAdjustment(appointmentBroken,patient);
			ShowBrokenCommlog(appointmentBroken,patient);
			ODEvent.Fire(ODEventType.AppointmentEdited,appointmentBroken);
			AutomationL.Trigger(EnumAutomationTrigger.ApptBreak,null,patient.PatNum);
		}

		///<summary>Breaks the appointment through the API, with its windows before and after. then: "Stay", "Unscheduled" or "Pinboard". False when it was refused, which
		///the user has been told; appointment then is as it was. appointment else has the columns as stored.</summary>
		///<param name="isMissed">As the user chose, also when the practice does not have the code. Null: nobody was asked, or appointmentBreak says it.</param>
		public static bool BreakRouted(Appointment appointment,Patient patient,ProcedureCode? procedureCode,string then,AppointmentBreak? appointmentBreak=null,bool? isMissed=null) {
			if(appointmentBreak==null && !TryGatherBreak(appointment,patient,procedureCode,out appointmentBreak,isMissed)) {
				return false;
			}
			Appointment appointmentOld=appointment.Copy();
			AppointmentPlacedResult? appointmentPlacedResult=null;
			if(!TrySaveBreak(null,appointmentBreak,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				appointmentPlacedResult=AppointmentSaves.Break(appointment,appointmentBreak?.Broken,then,Ask);
			})) {
				return false;
			}
			ShowWarnings(null,appointmentPlacedResult!);
			AfterBroken(appointmentOld,patient);
			if(appointmentPlacedResult!.Placement==AppointmentPlacedResult.PlacementUnscheduled) {
				SendSiu(patient,EventTypeHL7.S15,appointment);//SetApptUnschedHelper sends its own
			}
			return true;
		}

		///<summary>The appointment to the Unscheduled List, broken first when the practice wants that. False when it was refused, which the user has been told.</summary>
		public static bool UnscheduleRouted(Appointment appointment,Patient patient,AppointmentBreak? appointmentBreak,bool doFireApptEvent=true) {
			Appointment appointmentOld=appointment.Copy();
			AppointmentPlacedResult? appointmentPlacedResult=null;
			if(!TrySaveBreak(null,appointmentBreak,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				appointmentPlacedResult=AppointmentSaves.Unschedule(appointment,appointmentBreak?.Broken,Ask);
			})) {
				return false;
			}
			ShowWarnings(null,appointmentPlacedResult!);
			if(appointmentBreak!=null) {
				AfterBroken(appointmentOld,patient);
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
			if(!TrySaveBreak(null,appointmentBreak,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				AppointmentSaves.Delete(new List<long> { appointment.AptNum },appointmentDeletePlace,isNoteKept,appointmentBreak?.Broken);
			})) {
				return false;
			}
			if(appointmentBreak!=null) {
				AfterBroken(appointment,patient);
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
			if(!HL7Msgs.IsToBeSent(patient.PatNum,appointment.AptNum)) {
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
