// TYPED-TEXT (docs/port-notes/TYPED-TEXT.md): the treatment note under the patient's information keeps what is typed until it is saved: a drawing of the same patient never takes it away, and its save starts from
// the text that the box was filled with, so that a colleague's note is asked about and never written over.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Threading;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDental {
	public partial class ControlChart {
		///<summary>What the box was filled with, and the saves of it that are on their way.</summary>
		private sealed class TreatmentNoteShown {
			///<summary>With the text that is stored, as far as this box knows: each save that is done puts its own in.</summary>
			public readonly PatientNote PatientNoteOld;
			public int CountSaves;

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
			PatientNote patientNoteDrawn=Pd.PatientNote;
			patientNoteDrawn.Treatment=patientNote.Treatment;
			long guarantor=Pd.Patient.Guarantor;
			IsTreatmentNoteChanged=false;
			Interlocked.Increment(ref treatmentNoteShown.CountSaves);
			if(noteSave==EnumNoteSave.BoxReplaced) {
				_treatmentNoteShown=null;//refused, the box cannot take it back
			}
			string noteOf=Lan.g(this,"Treatment note of")+" "+Pd.Patient.GetNameLF();
			PatientNoteL.Save(this,noteSave,patientNote.Treatment,() => {
				PatientNotes.UpdateTreatment(patientNote,treatmentNoteShown.PatientNoteOld,guarantor);
				Interlocked.Decrement(ref treatmentNoteShown.CountSaves);
			},() => {
				Interlocked.Decrement(ref treatmentNoteShown.CountSaves);
				patientNoteDrawn.Treatment=treatmentNoteShown.PatientNoteOld.Treatment;
				if(_treatmentNoteShown!=treatmentNoteShown) {
					return false;//another patient, or nobody
				}
				IsTreatmentNoteChanged=true;//the box has this text still, or one that was typed on from it
				return true;
			},noteOf,actionLeft:apiFieldsChangedException => {//the colleague's note stays, and takes the place of the typed one, which the question has shown
				apiFieldsChangedException.Accept();
				Interlocked.Decrement(ref treatmentNoteShown.CountSaves);
				patientNoteDrawn.Treatment=treatmentNoteShown.PatientNoteOld.Treatment;
				if(_treatmentNoteShown==treatmentNoteShown) {
					textTreatmentNotes.Text=treatmentNoteShown.PatientNoteOld.Treatment;
					IsTreatmentNoteChanged=false;
				}
			});
		}

		///<summary>The program closes, and nothing else leaves the module: what is typed is saved, or shown to be copied.</summary>
		public void ProgramCloses() {
			if(Security.CurUser==null) {
				return;
			}
			NoteRow_BeforePatientOrModuleChange(0);
			UpdateTreatmentNote(EnumNoteSave.BoxReplaced);
			NoteRow_UserLeaves();
		}
	}
}
