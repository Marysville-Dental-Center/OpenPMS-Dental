// TYPED-TEXT (docs/port-notes/TYPED-TEXT.md): the treatment note under the patient's information keeps what is typed until it is saved: a drawing of the same patient never takes it away, and its save starts from
// the text that the box was filled with, so that a colleague's note is asked about and never written over.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDental {
	public partial class ControlChart {
		///<summary>What the box was filled with, and the saves of it that are on their way.</summary>
		private sealed class TreatmentNoteShown {
			///<summary>With the text that is stored, as far as this box knows: each save that is done puts its own in.</summary>
			public readonly PatientNote PatientNoteOld;
			public int CountSaves;
			///<summary>The last save was refused, and the user knows.</summary>
			public bool IsRefused;

			public TreatmentNoteShown(PatientNote patientNote) {
				PatientNoteOld=patientNote.Copy();
			}
		}

		///<summary>Null while the box shows nobody's note.</summary>
		private TreatmentNoteShown? _treatmentNoteShown;

		///<summary>The box has a text of the patient who is drawn that is not saved yet, or whose save may still be refused.</summary>
		private bool TreatmentNote_IsKept() {
			return !IsPatientNull() && _treatmentNoteShown!=null && _treatmentNoteShown.PatientNoteOld.PatNum==Pd.PatNum
				&& (IsTreatmentNoteChanged || Volatile.Read(ref _treatmentNoteShown.CountSaves)>0);
		}

		private void TreatmentNote_Save(EnumNoteSave noteSave) {
			TreatmentNoteShown treatmentNoteShown=_treatmentNoteShown??=new TreatmentNoteShown(Pd.PatientNote);
			PatientNote patientNote=treatmentNoteShown.PatientNoteOld.Copy();
			patientNote.Treatment=textTreatmentNotes.Text;
			Pd.PatientNote.Treatment=patientNote.Treatment;
			long guarantor=Pd.Patient.Guarantor;
			IsTreatmentNoteChanged=false;
			treatmentNoteShown.IsRefused=false;
			Interlocked.Increment(ref treatmentNoteShown.CountSaves);
			if(noteSave==EnumNoteSave.BoxReplaced) {
				_treatmentNoteShown=null;//refused, the box cannot take it back
			}
			PatientNoteL.Save(this,noteSave,patientNote.Treatment,() => {
				PatientNotes.UpdateTreatment(patientNote,treatmentNoteShown.PatientNoteOld,guarantor);
				Interlocked.Decrement(ref treatmentNoteShown.CountSaves);
			},() => {
				Interlocked.Decrement(ref treatmentNoteShown.CountSaves);
				if(_treatmentNoteShown!=treatmentNoteShown) {
					return false;//another patient, or nobody
				}
				treatmentNoteShown.IsRefused=true;
				Pd.PatientNote.Treatment=treatmentNoteShown.PatientNoteOld.Treatment;
				IsTreatmentNoteChanged=true;//the box has this text still, or one that was typed on from it
				return true;
			},TreatmentNote_GetNoteOf(),actionLeft:apiFieldsChangedException => {//the colleague's note stays, and takes the place of the typed one, which the question has shown
				apiFieldsChangedException.Accept();
				Interlocked.Decrement(ref treatmentNoteShown.CountSaves);
				if(_treatmentNoteShown==treatmentNoteShown) {
					Pd.PatientNote.Treatment=treatmentNoteShown.PatientNoteOld.Treatment;
					textTreatmentNotes.Text=treatmentNoteShown.PatientNoteOld.Treatment;
					IsTreatmentNoteChanged=false;
				}
			});
		}

		private string TreatmentNote_GetNoteOf() {
			return Lan.g(this,"Treatment note of")+" "+Pd.Patient.GetNameLF();
		}

		///<summary>The program closes, and nothing else leaves the module: what is typed is saved, or shown to be copied.</summary>
		public void ProgramCloses() {
			if(Security.CurUser==null) {
				return;
			}
			//The question whether the program closes took the focus, so a note can be on its way in the background. Refused, it comes back into its box (or is shown) with a message to this window.
			BackgroundSaves.Shared.WaitForClosing(PatientNoteL.TimeSpanLogOffMax);
			Invoke((Action)(() => { }));//runs what was sent to this module, and nothing else: with every message of the program, a second click on the X would close it in the middle of this
			NoteRow_BeforePatientOrModuleChange(0);
			if(BackgroundSaves.Shared.IsBusy() && TreatmentNote_IsKept()) {//no answer yet, and nobody waits for it any more
				string text=textTreatmentNotes.Text;
				_treatmentNoteShown=null;
				IsTreatmentNoteChanged=false;
				PatientNoteL.Tell(Lan.g(this,"It is not known whether this note was saved. Look at it when Open PMS is open again.")+"\r\n\r\n"+TreatmentNote_GetNoteOf()+":\r\n\r\n"+text);
			}
			UpdateTreatmentNote(EnumNoteSave.BoxReplaced);
			NoteRow_UserLeaves();
		}
	}
}
