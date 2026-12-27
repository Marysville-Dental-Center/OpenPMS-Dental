// MA-ROUTE-PAT (docs/specs/api-patients.md, section 7): the notes the modules save when their box is left or the program loses the focus. Through the OpenPMS API
// nobody waits for a save nobody asked for, and a note that is refused stays in its box as changed, or is shown to copy when the box goes to another patient.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	///<summary>Why a note is saved now.</summary>
	public enum EnumNoteSave {
		///<summary>The user left the box: a refusal is shown.</summary>
		BoxLeft,
		///<summary>Nobody did anything to it: the program lost the focus, or the mouse left the box.</summary>
		Unasked,
		///<summary>The box goes to another patient, or the module closes.</summary>
		BoxReplaced,
	}

	public static class PatientNoteL {
		///<summary>Saves the note. actionSave uses no control: it can run in the background. actionNotSaved makes the note unsaved again, on the control's thread, when it was
		///refused or the API did not answer; it is then saved when the box is left again.</summary>
		public static void Save(Control control,EnumNoteSave noteSave,string text,Action actionSave,Action actionNotSaved) {
			if(PatientCalls.IsDirect()) {
				actionSave();
				return;
			}
			if(noteSave==EnumNoteSave.Unasked || BackgroundSaves.Shared.IsBusy()) {
				BackgroundSaves.Shared.Run(actionSave,() => control.BeginInvoke(actionNotSaved));
				return;
			}
			if(noteSave==EnumNoteSave.BoxLeft) {
				if(!SetupListsL.TrySave(actionSave)) {
					actionNotSaved();
				}
				return;
			}
			try {
				actionSave();
			}
			catch(ApiException ex) {
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste((ex.IsMaybeSaved ? "" : Lan.g("PatientNoteL","This note was not saved:")+" ")+SetupListsL.GetText(ex)+"\r\n\r\n"+text);
				msgBoxCopyPaste.ShowDialog();
			}
		}
	}
}
