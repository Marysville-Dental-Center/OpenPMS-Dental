// The Perio Chart's saves (docs/specs/api-chart-clinical.md, 3.6 and section 9): the save of the exam shown, at the window's own moments and every so many
// seconds while charting (PerioAutoSave), and what follows when another user changed the exam meanwhile and the readings went into a new one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using PerioExam=OpenPmsDentalBusiness.PerioExam;

namespace OpenPmsDental {
	public partial class FormPerio {
		///<summary>The clock of the saves while charting; a test gives its own before the window loads.</summary>
		public TimeProvider TimeProviderAutoSave=TimeProvider.System;
		private PerioAutoSave? _perioAutoSave;
		private Timer? _timerAutoSave;
		private bool _isAutoSaveFailed;
		///<summary>A mouse button is down (a drag over cells, the exam list's scroll bar), or a message or window is open over the chart, which can be about the exam selected: no new
		///exam then.</summary>
		public Func<bool>? FuncIsUserBusy;
		///<summary>The exam list still has the order AutoSaveCurExam gave it, the new exam before the other user's: until the chart is loaded again.</summary>
		private bool _isExamListKept;
		///<summary>The exam that labelSavedAsNew is about.</summary>
		private long _perioExamNumSavedAsNew;

		private void LoadAutoSave() {
			_perioAutoSave=new PerioAutoSave(TimeProviderAutoSave);
			FuncIsUserBusy??=() => MouseButtons!=MouseButtons.None || !NativeMethods.IsWindowEnabled(Handle);
			_timerAutoSave=new Timer { Interval=1000 };
			_timerAutoSave.Tick+=(sender,e) => AutoSaveTick();
			FormClosed+=(sender,e) => EndAutoSave();
			Disposed+=(sender,e) => EndAutoSave();//a window the program closes by force
			_timerAutoSave.Start();
		}

		private void EndAutoSave() {
			_timerAutoSave?.Dispose();
			_timerAutoSave=null;
		}

		///<summary>Saves what was charted when it has waited long enough. Nothing on the chart changes, so typing and voice charting go on. When another user changed the exam, the
		///readings become a new exam (owner, 2026-12-22), which the list then shows, and a label says so; while the user is busy that is tried again every second.</summary>
		private void AutoSaveTick() {
			bool hasUnsavedReadings=_perioExam!=null && contrPerio.HasUnsavedReadings;
			if(_timerAutoSave==null || !_perioAutoSave!.IsDue(hasUnsavedReadings,PerioAutoSave.GetSeconds())) {
				return;
			}
			long perioExamNumBefore=_perioExam!.PerioExamNum;
			try {
				PerioAutoSaveResult perioAutoSaveResult=contrPerio.AutoSaveCurExam(_perioExam,!FuncIsUserBusy!());
				_isAutoSaveFailed=false;
				if(perioAutoSaveResult==PerioAutoSaveResult.Waiting) {
					return;
				}
				_perioAutoSave.Restart();
				if(perioAutoSaveResult==PerioAutoSaveResult.SavedAsNew) {
					ShowSavedAsNew(perioExamNumBefore);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_perioAutoSave.Restart();
				if(!_isAutoSaveFailed) {//once, not every minute
					ApiLog.Write("Perio Chart: the readings could not be saved while charting: "+ex.GetType().Name);//a database message can quote values
				}
				_isAutoSaveFailed=true;//the readings stay on the screen, to be saved the next time
			}
		}

		///<summary>After a save while charting made a new exam: only the exam list is filled again, where it was scrolled to, and the label is shown.</summary>
		private void ShowSavedAsNew(long perioExamNumBefore) {
			ReplaceExamNumForVoice(perioExamNumBefore);
			if(_perioExamNumShown==perioExamNumBefore) {
				_perioExamNumShown=_perioExam.PerioExamNum;//for voice charting it is the same exam
			}
			_perioVoiceSession?.ExamSavedAsNew();
			_isExamListKept=true;
			int scrollValue=gridODExam.ScrollValue;
			FillListExams();
			gridODExam.SetSelected(contrPerio.IdxExamSelected,true);
			gridODExam.ScrollValue=scrollValue;
			_perioExamNumSavedAsNew=_perioExam.PerioExamNum;
			labelSavedAsNew.Visible=true;
		}

		private void ReplaceExamNumForVoice(long perioExamNumBefore) {
			if(_perioExamNumNote==perioExamNumBefore) {
				_perioExamNumNote=_perioExam.PerioExamNum;//what is typed in the box goes with the readings
			}
			if(_perioExamNumAccepted==perioExamNumBefore) {
				_perioExamNumAccepted=_perioExam.PerioExamNum;//SCRIBE-5b: the same readings
			}
		}

		///<summary>Saves the readings of the exam shown. When they went into a new exam, the list shows it, and it is selected in place of the old one; an exam the user has just
		///clicked stays selected.</summary>
		private void SaveExamShown() {
			if(_perioExam==null) {
				return;
			}
			int idxSelected=gridODExam.GetSelectedIndex();
			long perioExamNumSelected=idxSelected>=0 && idxSelected<contrPerio.ListPerioExams.Count ? contrPerio.ListPerioExams[idxSelected].PerioExamNum : 0;
			long perioExamNumBefore=_perioExam.PerioExamNum;
			if(!contrPerio.SaveCurExam(_perioExam) && !_isExamListKept) {
				return;
			}
			ReplaceExamNumForVoice(perioExamNumBefore);
			RefreshListExams();//in its own order again
			int idxShown=GetIdxExamOrLast(_perioExam.PerioExamNum);
			contrPerio.MoveToExam(idxShown);
			bool isAnotherSelected=perioExamNumSelected!=perioExamNumBefore && contrPerio.ListPerioExams.Exists(x => x.PerioExamNum==perioExamNumSelected);
			gridODExam.SetSelected(isAnotherSelected ? GetIdxExamOrLast(perioExamNumSelected) : idxShown,true);
		}

		///<summary>The last one when another user has deleted it; -1 without exams.</summary>
		private int GetIdxExamOrLast(long perioExamNum) {
			int idx=contrPerio.ListPerioExams.FindIndex(x => x.PerioExamNum==perioExamNum);
			return idx==-1 ? contrPerio.ListPerioExams.Count-1 : idx;
		}

		#region The exam's note
		///<summary>The exam whose note the box shows, and the note as it was put there: its save goes on from that one (TYPED-TEXT).</summary>
		private long _perioExamNumNote;
		private string _noteFilled="";

		private bool IsNoteTyped() {
			return !textExamNotes.ReadOnly && textExamNotes.Text.Replace("\r","")!=_noteFilled.Replace("\r","");
		}

		///<summary>The note of the exam that is shown now. One that is typed for the same exam and not saved yet stays.</summary>
		private void FillNote() {
			if(_perioExam!.PerioExamNum==_perioExamNumNote && IsNoteTyped()) {
				return;
			}
			_perioExamNumNote=_perioExam.PerioExamNum;
			_noteFilled=_perioExam.Note??"";
			textExamNotes.Text=_noteFilled;
		}

		///<summary>Saves the exam's note when it was changed. The box is read only with the chart. False when it is typed and not saved: it is too long, or the save was refused, which was said; it stays in its box, and
		///the caller neither closes the window nor shows another exam. isChanged: the exam has another note now.</summary>
		private bool TrySaveNote(out bool isChanged) {
			isChanged=false;
			if(_perioExam==null || gridODExam.GetSelectedIndex()==-1 || textExamNotes.ReadOnly) {//no exam selected: the last one was deleted, and _perioExam is still that one
				return true;
			}
			if(!IsNoteTyped()) {
				return true;
			}
			if(!PatientNoteL.IsLogOffForced && _textLimits.IsTooLong()) {
				return false;
			}
			PerioExam perioExamOld=_perioExam.Copy();
			perioExamOld.Note=_noteFilled;
			PerioExam perioExam=_perioExam.Copy();
			perioExam.Note=textExamNotes.Text;
			bool isSaved=false;
			TypedTextOwner typedTextOwner=new TypedTextOwner();
			using IDisposable? scope=Reads_Saves();
			try {
				if(PatientNoteL.IsLogOffForced) {//nobody is there to be asked
					PerioExams.UpdateNote(perioExam,perioExamOld);
					TakeNote(perioExam.Note);//a new exam for the readings has it too
					return true;
				}
				ChangedElsewhereL.Save(this,() => isSaved=PerioExams.UpdateNote(perioExam,perioExamOld),entered:perioExam.Note);
			}
			catch(ApiConfirmDeclinedException ex) when(!typedTextOwner.IsGone && ex.InnerException is ApiFieldsChangedException) {//the colleague's note stays, and takes the place of the typed one, which the question has shown
				((ApiFieldsChangedException)ex.InnerException).Accept();
				TakeNote(perioExamOld.Note);
				textExamNotes.Text=_noteFilled;
				isChanged=true;
				return true;
			}
			catch(ApiException ex) {//MA-ROUTE-CHART
				if(typedTextOwner.IsGone) {
					if(IsNoteTyped()) {//else told already, as the window was closed under the question
						string heading=PatientNoteL.GetHeading(ex,Lan.g(this,"This note was not saved:"),Lan.g(this,"This note may have been saved, or not. Look there before you enter it again."));
						typedTextOwner.Tell((heading+" "+SetupListsL.GetText(ex)).Trim()+"\r\n\r\n"+GetExamOf()+":\r\n\r\n"+perioExam.Note);
						_noteFilled=perioExam.Note;
					}
					return true;
				}
				SetupListsL.ShowRefusal(ex);
				return false;
			}
			if(isSaved) {
				TakeNote(perioExam.Note);
				Reads_Saved();
				isChanged=true;
			}
			return true;
		}

		///<summary>For a message that is read later: which exam of whom.</summary>
		private string GetExamOf() {
			return Lan.g(this,"Perio exam of")+" "+_patient.GetNameLF()+", "+_perioExam!.ExamDate.ToShortDateString();
		}

		///<summary>The program logs off by itself: the note and the readings are saved without a message, which would stand on the screen and keep the user signed in.</summary>
		private void SaveAtForcedLogOff() {
			TrySaveNote(out _);
			if(_perioExam==null || gridODExam.GetSelectedIndex()==-1) {
				return;
			}
			try {
				contrPerio.AutoSaveCurExam(_perioExam,isNewExamAllowed:true);
			}
			catch(ApiException ex) {
				string heading=PatientNoteL.GetHeading(ex,Lan.g(this,"The last readings of this exam were not saved:"),
					Lan.g(this,"The last readings of this exam may have been saved, or not. Look at the exam before you enter them again."));
				PatientNoteL.Tell((heading+" "+SetupListsL.GetText(ex)).Trim()+"\r\n\r\n"+GetExamOf());
			}
		}

		private void TakeNote(string note) {
			_perioExam!.Note=note;
			_noteFilled=note;
		}
		#endregion The exam's note
	}
}
