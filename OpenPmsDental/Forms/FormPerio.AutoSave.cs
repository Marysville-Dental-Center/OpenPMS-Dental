// The Perio Chart's saves (docs/specs/api-chart-clinical.md, 3.6 and section 9): the save of the exam shown, at the window's own moments and every so many
// seconds while charting (PerioAutoSave), and what follows when another user changed the exam meanwhile and the readings went into a new one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FormPerio {
		///<summary>The clock of the saves while charting; a test gives its own before the window loads.</summary>
		public TimeProvider TimeProviderAutoSave=TimeProvider.System;
		private PerioAutoSave? _perioAutoSave;
		private Timer? _timerAutoSave;
		private bool _isAutoSaveFailed;

		private void LoadAutoSave() {
			_perioAutoSave=new PerioAutoSave(TimeProviderAutoSave);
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

		///<summary>Saves what was charted when it has waited long enough. Nothing on the screen changes, so typing and voice charting go on. When another user changed the
		///exam, nothing is saved here: the next of the window's own saves says so and makes the new exam.</summary>
		private void AutoSaveTick() {
			bool hasUnsavedReadings=_perioExam!=null && contrPerio.HasUnsavedReadings;
			if(_timerAutoSave==null || !_perioAutoSave!.IsDue(hasUnsavedReadings,PerioAutoSave.GetSeconds())) {
				return;
			}
			try {
				contrPerio.AutoSaveCurExam(_perioExam);
				_isAutoSaveFailed=false;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				if(!_isAutoSaveFailed) {//once, not every minute
					ApiLog.Write("Perio Chart: the readings could not be saved while charting: "+ex.GetType().Name);//a database message can quote values
				}
				_isAutoSaveFailed=true;//the readings stay on the screen, to be saved the next time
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
			if(!contrPerio.SaveCurExam(_perioExam)) {
				return;
			}
			if(_perioExamNumAccepted==perioExamNumBefore) {
				_perioExamNumAccepted=_perioExam.PerioExamNum;//SCRIBE-5b: the same readings
			}
			RefreshListExams();
			contrPerio.IdxExamSelected=contrPerio.ListPerioExams.FindIndex(x => x.PerioExamNum==_perioExam.PerioExamNum);
			if(perioExamNumSelected==perioExamNumBefore || !contrPerio.ListPerioExams.Exists(x => x.PerioExamNum==perioExamNumSelected)) {
				perioExamNumSelected=_perioExam.PerioExamNum;
			}
			gridODExam.SetSelected(contrPerio.ListPerioExams.FindIndex(x => x.PerioExamNum==perioExamNumSelected),true);
		}

		///<summary>Saves the exam's note when it was changed. The box is read only with the chart. True when it changed.</summary>
		private bool SaveNote() {
			if(_perioExam==null || textExamNotes.ReadOnly) {
				return false;
			}
			PerioExam perioExamOld=_perioExam.Copy();
			_perioExam.Note=textExamNotes.Text;
			return PerioExams.Update(_perioExam,perioExamOld);
		}
	}
}
