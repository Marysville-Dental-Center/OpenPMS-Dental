// FB-2d-1, FB-2d-2 and FB-2d-3 (docs/specs/fb2d-windows-beside-the-program.md, sections 3 and 5): Perio Chart, Lab Case, Edit Claim, Commlog,
// Insurance Plan, Edit Patient, Edit Procedure, Edit Appointment and Payment opened beside the program from the modules, one window per record, through PatientWindows. Callers inside another
// blocking window, and callers that use the window's result to go on, keep ShowDialog.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Claim=OpenPmsDentalBusiness.Claim;
using PatientEditReads=OpenPmsDentalBusiness.Api.PatientsArea.PatientEditReads;

namespace OpenPmsDental {
	public static class BesideProgramWindows {
		public const string KIND_PERIO="Perio Chart";
		public const string KIND_LAB_CASE="Lab Case";
		public const string KIND_CLAIM="Edit Claim";
		public const string KIND_COMMLOG="Commlog";
		public const string KIND_INS_PLAN="Insurance Plan";
		public const string KIND_PATIENT="Edit Patient";
		public const string KIND_PROCEDURE="Edit Procedure";
		public const string KIND_APPOINTMENT="Edit Appointment";
		public const string KIND_PAYMENT="Payment";

		///<summary>What follows the closing of a window that nobody waits for (Show, not ShowDialog), in its FormClosed: the module or the list behind it is read again. It runs at once. An exception that left
		///FormClosed kept the window open for good: what was saved looked unsaved, and the X after it was a Cancel, which deletes a new lab case and offers to void a new payment's card. So the window goes, and
		///the failure is raised right after, where every unhandled one is said. When the program logs off by itself nobody may be there for a message, and it would stop the log-off: the log has it, and the next
		///sign-in reads everything anew.</summary>
		public static void RunAtClosing(Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				if(ex is ApiException apiException && PatientNoteL.IsLogOffForced) {
					ApiLog.Write("What is behind a closed window was not read again: "+apiException.ToLogLine());
					return;
				}
				//This thread's own, also where a WPF window or DoEvents has left another one or none as the current one. Never disposed: that would dispose the control by which the whole thread is reached.
				new WindowsFormsSynchronizationContext().Post(x => Application.OnThreadException(ex),null);
			}
		}

		///<summary>FB-2d-3: the procedure beside the program (one window per procedure). actionPrepare sets what the caller set before showing it
		///(the claim histories). actionClosed runs after it closed, with whether it was saved (Chart, Treatment Plan and Account refresh).</summary>
		public static void ShowProcEdit(PatientWindows patientWindows,Form? formMain,Procedure procedure,Patient patient,Family family,
			Action<FormProcEdit>? actionPrepare,Action<bool> actionClosed,List<ToothInitial>? listToothInitials=null)
		{
			if(patientWindows.TryBringForward(KIND_PROCEDURE,procedure.ProcNum)) {
				return;
			}
			FormProcEdit formProcEdit=new FormProcEdit(procedure,patient,family,listToothInitials:listToothInitials);
			actionPrepare?.Invoke(formProcEdit);
			if(formProcEdit.IsDisposed) {
				return;//a plug-in hook took it over
			}
			formProcEdit.Shown+=(sender,e) => formProcEdit.WatchUnsavedEdits();
			formProcEdit.FormClosed+=(sender,e) => RunAtClosing(() => actionClosed(formProcEdit.DialogResult==DialogResult.OK));
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formProcEdit,procedure.PatNum,KIND_PROCEDURE,procedure.ProcNum,
				Lan.g(nameof(FormProcEdit),"the procedure"),patient.GetNameLF(),
				formProcEdit.HasUnsavedChanges,
				formProcEdit.SaveAndCloseBeside,
				formProcEdit.Close),
				isClosedOnDialogResult:true);
		}

		///<summary>FB-2d-3: the appointment beside the program (one window per appointment). Only for an appointment already made: making one keeps
		///the blocking window. On save, an appointment moved elsewhere since the window opened is refused (ApptEditCheck), the window offering to
		///open it again. actionClosed runs after it closed, with whether it was saved (the Appointments module and the pinboard refresh).
		///patNum: whose it is, when the caller shows it: read through the API, nothing is then asked before the window's own question.</summary>
		public static void ShowApptEdit(PatientWindows patientWindows,Form? formMain,long aptNum,Action<bool> actionClosed,
			Action<FormApptEdit>? actionPrepare=null,long patNum=0)
		{
			if(patientWindows.TryBringForward(KIND_APPOINTMENT,aptNum)) {
				return;
			}
			bool isAskedByWindow=patNum>0 && OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Appointments);
			Appointment? appointment=isAskedByWindow ? null : Appointments.GetOneApt(aptNum);
			if(appointment==null && !isAskedByWindow) {
				MsgBox.Show(nameof(FormApptEdit),"The appointment has been deleted.");
				DataConnectionBase.ProgramWrites.Note();//SPEED step 2: another computer's change, met before its signal
				actionClosed(false);
				return;
			}
			Patient? patient=appointment==null ? null : Patients.GetLim(appointment.PatNum);
			FormApptEdit formApptEdit=new FormApptEdit(aptNum,appointmentStored:appointment);
			actionPrepare?.Invoke(formApptEdit);
			formApptEdit.ActionReopen=aptNumAgain => RunAtClosing(() => ShowApptEdit(patientWindows,formMain,aptNumAgain,actionClosed,actionPrepare,patNum));//it runs in FormClosed too
			formApptEdit.Shown+=(sender,e) => formApptEdit.WatchUnsavedEdits();
			formApptEdit.FormClosed+=(sender,e) => RunAtClosing(() => actionClosed(formApptEdit.DialogResult==DialogResult.OK));
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formApptEdit,appointment?.PatNum??patNum,KIND_APPOINTMENT,aptNum,
				Lan.g(nameof(FormApptEdit),"the appointment"),patient?.GetNameLF()??"",
				formApptEdit.HasUnsavedChanges,
				formApptEdit.SaveAndCloseBeside,
				formApptEdit.Close) { FuncGetPatientName=isAskedByWindow ? formApptEdit.GetPatientName : (Func<string>?)null },
				isClosedOnDialogResult:true,isPatientInTitle:true);//its title names the patient, the date and the operatory
		}

		///<summary>FB-2d-3: the payment beside the program (one window per payment). Only from the Account module's Payment button and a payment's
		///double-click; a new payment is inserted by the caller first, as before, and deleted when closed without saving. actionClosed runs after it
		///closed, with whether it was saved (the Account module refreshes).</summary>
		public static void ShowPayment(PatientWindows patientWindows,Form? formMain,Patient patient,Family family,Payment payment,bool isNew,
			Action<bool> actionClosed,Action<FormPayment>? actionPrepare=null,bool preferCurrentPat=false)
		{
			long recordNum=payment.PayNum==0 ? patientWindows.GetRecordNumForNew() : payment.PayNum;//MA-ROUTE-LEDGER: through the API a new payment is not stored before it is saved
			if(patientWindows.TryBringForward(KIND_PAYMENT,recordNum)) {
				return;
			}
			FormPayment formPayment=new FormPayment(patient,family,payment,preferCurrentPat);
			formPayment.IsNew=isNew;
			actionPrepare?.Invoke(formPayment);
			formPayment.Shown+=(sender,e) => formPayment.WatchUnsavedEdits();
			formPayment.FormClosed+=(sender,e) => RunAtClosing(() => actionClosed(formPayment.DialogResult==DialogResult.OK));
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formPayment,patient.PatNum,KIND_PAYMENT,recordNum,
				Lan.g(nameof(FormPayment),"the payment"),patient.GetNameLF(),
				formPayment.HasUnsavedChanges,
				formPayment.SaveAndCloseBeside,
				formPayment.Close),
				isClosedOnDialogResult:true);
		}

		///<summary>FB-2d-2: the commlog beside the program (one window per commlog; each new commlog gets its own). Its timer and signature box work
		///as today. actionClosed runs after it closed, with whether it was saved or deleted (the module that shows commlogs refreshes).</summary>
		public static void ShowCommlog(PatientWindows patientWindows,Commlog commlog,Action<bool> actionClosed,bool doOmitDefaults=false) {
			long recordNum=commlog.IsNew ? patientWindows.GetRecordNumForNew() : commlog.CommlogNum;
			if(patientWindows.TryBringForward(KIND_COMMLOG,recordNum)) {
				return;
			}
			FrmCommItem frmCommItem=new FrmCommItem(commlog);
			frmCommItem.DoOmitDefaults=doOmitDefaults;
			frmCommItem.FormClosed+=(sender,e) => RunAtClosing(() => actionClosed(frmCommItem.IsDialogOK));
			PatientWindowOfFrm.Show(patientWindows,new PatientWindowOfFrm(frmCommItem,commlog.PatNum,KIND_COMMLOG,recordNum,
				Lan.g(nameof(FrmCommItem),"the commlog"),Patients.GetLim(commlog.PatNum)?.GetNameLF()??"",
				frmCommItem.HasUnsavedChanges,
				frmCommItem.SaveAndClose,
				frmCommItem.CloseWithoutSaving));
		}

		///<summary>FB-2d-2: the patient's plan beside the program (one window per patient plan). A plan changed elsewhere since the window opened is
		///refused on save (FormInsPlan, InsPlanEditCheck). actionClosed runs after it closed, with whether it was saved (Family and Account
		///refresh: the estimates change).</summary>
		public static void ShowInsPlan(PatientWindows patientWindows,Form? formMain,InsPlan insPlan,PatPlan patPlan,InsSub insSub,Patient patient,
			Action<bool> actionClosed)
		{
			if(patientWindows.TryBringForward(KIND_INS_PLAN,patPlan.PatPlanNum)) {
				return;
			}
			FormInsPlan formInsPlan=new FormInsPlan(insPlan,patPlan,insSub);
			formInsPlan.Shown+=(sender,e) => formInsPlan.WatchUnsavedEdits();
			formInsPlan.FormClosed+=(sender,e) => RunAtClosing(() => actionClosed(formInsPlan.DialogResult==DialogResult.OK));
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formInsPlan,patPlan.PatNum,KIND_INS_PLAN,patPlan.PatPlanNum,
				Lan.g(nameof(FormInsPlan),"the insurance plan"),patient.GetNameLF(),
				formInsPlan.HasUnsavedChanges,
				formInsPlan.SaveAndClose,
				formInsPlan.Close),
				isClosedOnDialogResult:true);
		}

		///<summary>FB-2d-2: the patient in Edit Patient beside the program (one window per patient). Only for a patient already saved: adding a
		///patient keeps the blocking window, its caller goes on with the result. actionClosed runs after it closed, with whether it was saved (the
		///main window's title and patient button, and the module showing the patient, refresh).</summary>
		public static void ShowPatientEdit(PatientWindows patientWindows,Form? formMain,Patient patient,Family family,Action<Patient?> actionClosed) {
			if(patientWindows.TryBringForward(KIND_PATIENT,patient.PatNum)) {
				return;
			}
			FormPatientEdit formPatientEdit=new FormPatientEdit();
			formPatientEdit.Patient=patient;
			formPatientEdit.Family=family;
			formPatientEdit.IsNew=false;
			formPatientEdit.Shown+=(sender,e) => formPatientEdit.WatchUnsavedEdits();
			formPatientEdit.FormClosed+=(sender,e) => RunAtClosing(() => actionClosed(formPatientEdit.DialogResult==DialogResult.OK ? formPatientEdit.Patient : null));
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formPatientEdit,patient.PatNum,KIND_PATIENT,patient.PatNum,
				Lan.g(nameof(FormPatientEdit),"the patient"),patient.GetNameLF(),
				formPatientEdit.HasUnsavedChanges,
				formPatientEdit.SaveAndClose,
				formPatientEdit.Close),
				isClosedOnDialogResult:true);
		}

		///<summary>The patient's Perio Chart beside the program (one per patient). It saves on every close, so it never asks: a patient change
		///closes it with a save. actionClosed runs after it closed (the Chart refreshes the perio status).</summary>
		public static void ShowPerio(PatientWindows patientWindows,Form? formMain,Patient patient,Action actionClosed) {
			if(patientWindows.TryBringForward(KIND_PERIO,patient.PatNum)) {
				return;
			}
			FormPerio formPerio=new FormPerio(patient);
			formPerio.FormClosed+=(sender,e) => RunAtClosing(() => actionClosed());
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formPerio,patient.PatNum,KIND_PERIO,patient.PatNum,
				Lan.g(nameof(FormPerio),"the perio chart"),patient.GetNameLF(),
				() => false,
				() => { formPerio.CloseByProgram(); return true; },
				formPerio.CloseByProgram));
		}

		///<summary>The claim in Edit Claim beside the program (one window per claim; FB-2d-1 part C, design 3.2 and FB-2a 4.3). Opened from the
		///Account module and the three non-blocking reports, where nothing waits for its result. Edit now (after someone else gave the claim back)
		///opens a fresh window the same way. actionClosed runs after it closed (the module or report refreshes). It is given true after a Save or a Delete;
		///false says only that the window doesn't know: a payment or a send is stored before the window's own Save.</summary>
		public static void ShowClaimEdit(PatientWindows patientWindows,Form? formMain,Claim claim,Patient patient,Family family,Action<bool> actionClosed) {
			if(patientWindows.TryBringForward(KIND_CLAIM,claim.ClaimNum)) {
				return;
			}
			FormClaimEdit formClaimEdit=new FormClaimEdit(claim,patient,family);
			formClaimEdit.IsNew=false;
			formClaimEdit.ActionReopen=claimFresh => ShowClaimEdit(patientWindows,formMain,claimFresh,patient,family,actionClosed);
			formClaimEdit.FormClosed+=(sender,e) => RunAtClosing(() => actionClosed(formClaimEdit.IsSavedAtClosing));
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formClaimEdit,claim.PatNum,KIND_CLAIM,claim.ClaimNum,
				Lan.g(nameof(FormClaimEdit),"the claim"),patient.GetNameLF(),
				formClaimEdit.HasUnsavedChanges,
				formClaimEdit.SaveAndClose,
				formClaimEdit.CloseWithoutSaving));
		}

		///<summary>FB-2d-2: after Edit Patient beside the program closed. A save refreshes the main window's title and patient button, but only while
		///the main window is still on that patient (a Yes to "Save changes ... before switching patients?" saves it on the way to another
		///patient); then actionRefresh refreshes the module. Run after the closing finished, so the patient change it may be part of is done.</summary>
		public static void AfterPatientEdit(Control control,long patNum,Patient? patientSaved,Action actionRefresh) {
			if(control.IsDisposed || !control.IsHandleCreated) {
				return;
			}
			control.BeginInvoke(() => {
				if(control.IsDisposed || FormOpenDental.PatNumCur!=patNum) {
					return;
				}
				if(patientSaved!=null) {
					Patient? patient=PatientEditReads.IsOn() ? patientSaved : Patients.GetPat(patNum);//READS-EDITPAT: as the window has it now, with the masks of the title bar's rule
					if(patient!=null) {
						GlobalFormOpenDental.PatientSelected(patient,false);
					}
				}
				actionRefresh();
			});
		}

		///<summary>The main window's registry, for a window that has no module to give it one (the reports). Null without the main window (a
		///test): the caller then blocks, as before.</summary>
		public static PatientWindows? GetMainPatientWindows(out Form? formMain) {
			FormOpenDental? formOpenDental=Application.OpenForms.OfType<FormOpenDental>().FirstOrDefault();
			formMain=formOpenDental;
			return formOpenDental?.PatientWindowsOpen;
		}

		///<summary>The lab case beside the program (one per lab case). A new lab case (inserted by the caller, as today) is deleted when it is
		///closed without saving, as before. actionClosed runs after it closed (the module refreshes, as after the blocking window). patient: of the lab case, from the
		///module that shows them; null: read here.</summary>
		public static void ShowLabCase(PatientWindows patientWindows,Form? formMain,LabCase labCase,bool isNew,Action actionClosed,
			List<long>? listProcNums=null,Action<FormLabCaseEdit>? actionPrepare=null,Patient? patient=null)
		{
			if(labCase.LabCaseNum!=0 && patientWindows.TryBringForward(KIND_LAB_CASE,labCase.LabCaseNum)) {//0: a new one, not stored yet
				return;
			}
			patient??=Patients.GetPat(labCase.PatNum);
			FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit();
			formLabCaseEdit.LabCaseCur=labCase;
			formLabCaseEdit.PatientCur=patient;
			formLabCaseEdit.IsNew=isNew;
			if(listProcNums!=null) {
				formLabCaseEdit.ListProcNums=listProcNums;
			}
			actionPrepare?.Invoke(formLabCaseEdit);//SCRIBE-6: what it opens with
			formLabCaseEdit.FormClosed+=(sender,e) => RunAtClosing(() => actionClosed());
			long recordNum=labCase.LabCaseNum==0 ? patientWindows.GetRecordNumForNew() : labCase.LabCaseNum;//0: stored by its Save, through the OpenPMS API
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formLabCaseEdit,labCase.PatNum,KIND_LAB_CASE,recordNum,
				Lan.g(nameof(FormLabCaseEdit),"the lab case"),patient?.GetNameLF()??"",
				formLabCaseEdit.HasUnsavedChanges,
				formLabCaseEdit.SaveAndClose,
				formLabCaseEdit.Close));
		}
	}
}
