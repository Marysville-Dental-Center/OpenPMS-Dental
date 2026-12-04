// FB-2d-1 (docs/specs/fb2d-windows-beside-the-program.md, sections 3 and 5): Perio Chart, Lab Case and Edit Claim opened beside the program from the
// modules, one window per record, through PatientWindows. Callers inside another blocking window keep ShowDialog.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class BesideProgramWindows {
		public const string KIND_PERIO="Perio Chart";
		public const string KIND_LAB_CASE="Lab Case";
		public const string KIND_CLAIM="Edit Claim";

		///<summary>The patient's Perio Chart beside the program (one per patient). It saves on every close, so it never asks: a patient change
		///closes it with a save. actionClosed runs after it closed (the Chart refreshes the perio status).</summary>
		public static void ShowPerio(PatientWindows patientWindows,Form? formMain,Patient patient,List<Procedure> listProcedures,Action actionClosed) {
			if(patientWindows.TryBringForward(KIND_PERIO,patient.PatNum)) {
				return;
			}
			FormPerio formPerio=new FormPerio(patient,listProcedures);
			formPerio.FormClosed+=(sender,e) => actionClosed();
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formPerio,patient.PatNum,KIND_PERIO,patient.PatNum,
				Lan.g(nameof(FormPerio),"the perio chart"),patient.GetNameLF(),
				() => false,
				() => { formPerio.Close(); return true; },
				formPerio.Close));
		}

		///<summary>The claim in Edit Claim beside the program (one window per claim; FB-2d-1 part C, design 3.2 and FB-2a 4.3). Opened from the
		///Account module and the three non-blocking reports, where nothing waits for its result. Edit now (after someone else gave the claim back)
		///opens a fresh window the same way. actionClosed runs after it closed (the module or report refreshes).</summary>
		public static void ShowClaimEdit(PatientWindows patientWindows,Form? formMain,Claim claim,Patient patient,Family family,Action actionClosed) {
			if(patientWindows.TryBringForward(KIND_CLAIM,claim.ClaimNum)) {
				return;
			}
			FormClaimEdit formClaimEdit=new FormClaimEdit(claim,patient,family);
			formClaimEdit.IsNew=false;
			formClaimEdit.ActionReopen=claimFresh => ShowClaimEdit(patientWindows,formMain,claimFresh,patient,family,actionClosed);
			formClaimEdit.FormClosed+=(sender,e) => actionClosed();
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formClaimEdit,claim.PatNum,KIND_CLAIM,claim.ClaimNum,
				Lan.g(nameof(FormClaimEdit),"the claim"),patient.GetNameLF(),
				formClaimEdit.HasUnsavedChanges,
				formClaimEdit.SaveAndClose,
				formClaimEdit.CloseWithoutSaving));
		}

		///<summary>The main window's registry, for a window that has no module to give it one (the reports). Null without the main window (a
		///test): the caller then blocks, as before.</summary>
		public static PatientWindows? GetMainPatientWindows(out Form? formMain) {
			FormOpenDental? formOpenDental=Application.OpenForms.OfType<FormOpenDental>().FirstOrDefault();
			formMain=formOpenDental;
			return formOpenDental?.PatientWindowsOpen;
		}

		///<summary>The lab case beside the program (one per lab case). A new lab case (inserted by the caller, as today) is deleted when it is
		///closed without saving, as before. actionClosed runs after it closed (the module refreshes, as after the blocking window).</summary>
		public static void ShowLabCase(PatientWindows patientWindows,Form? formMain,LabCase labCase,bool isNew,Action actionClosed,
			List<long>? listProcCodeNums=null)
		{
			if(patientWindows.TryBringForward(KIND_LAB_CASE,labCase.LabCaseNum)) {
				return;
			}
			Patient? patient=Patients.GetPat(labCase.PatNum);
			FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit();
			formLabCaseEdit.LabCaseCur=labCase;
			formLabCaseEdit.IsNew=isNew;
			if(listProcCodeNums!=null) {
				formLabCaseEdit.ListProcCodeNums=listProcCodeNums;
			}
			formLabCaseEdit.FormClosed+=(sender,e) => actionClosed();
			PatientWindowOfForm.Show(patientWindows,formMain,new PatientWindowOfForm(formLabCaseEdit,labCase.PatNum,KIND_LAB_CASE,labCase.LabCaseNum,
				Lan.g(nameof(FormLabCaseEdit),"the lab case"),patient?.GetNameLF()??"",
				formLabCaseEdit.HasUnsavedChanges,
				formLabCaseEdit.SaveAndClose,
				formLabCaseEdit.Close));
		}
	}
}
