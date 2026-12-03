// FB-2d-1 (docs/specs/fb2d-windows-beside-the-program.md, sections 3 and 5): Perio Chart and Lab Case opened beside the program from the
// modules, one window per record, through PatientWindows. Callers inside another blocking window keep ShowDialog.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class BesideProgramWindows {
		public const string KIND_PERIO="Perio Chart";
		public const string KIND_LAB_CASE="Lab Case";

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
