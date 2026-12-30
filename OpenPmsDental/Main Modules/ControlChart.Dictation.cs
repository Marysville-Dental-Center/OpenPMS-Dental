// SCRIBE-1c (docs/specs/scribe-1-dictation.md, section 4; port note SCRIBE-1c): dictation into a group note typed in its row of Progress Notes
// (ControlChart.NoteInRow.cs): Dictate on the typing box's right-click menu beside Insert Auto Note..., the text put in at the cursor as if typed, and
// the dictations of each draft remembered until the note is saved. The row's box can hold another note by the time the text comes, so the note is
// always asked for by its procedure: the text never goes into another note than the one it was dictated for.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public partial class ControlChart {
		private DictationHost? _dictationHost;
		private DictationRowPlace? _dictationRowPlace;
		private ToolStripMenuItem? _menuItemBoxDictate;
		private DictationHold? _dictationHold;
		///<summary>The dictations put into each unsaved draft, by the group note's ProcNum.</summary>
		private readonly Dictionary<long,DictationNoteInserts> _dictDictationInserts=new Dictionary<long,DictationNoteInserts>();

		///<summary>The main window gives its host once, when it is made.</summary>
		public void StartDictation(DictationHost dictationHost) {
			_dictationHost=dictationHost;
			_dictationRowPlace=new DictationRowPlace(this);
			_dictationHost.AddPlace(_dictationRowPlace);
			Observations_Start();
			Disposed+=(sender,e) => _dictationHold?.Dispose();
			_dictationHost.Changed+=() => {
				if(!_dictationHost.IsShown) {
					_dictDictationInserts.Clear();//logged off: a draft kept in memory is no longer this user's dictation
				}
			};
		}

		///<summary>SCRIBE-5b: the toolbar's Perio Chart, for the worn microphone: where the button is there and can be pressed.</summary>
		public void OpenPerioChart() {
			if(ToolBarMain.Buttons["Perio"]?.Enabled==true && !IsHoldingCommands) {
				Tool_Perio_Click();
			}
		}

		///<summary>The typing box's menu item, before Insert Auto Note... (NoteRow_AddBoxMenuItems).</summary>
		private ToolStripMenuItem NoteRow_CreateDictateItem() {
			_menuItemBoxDictate=new ToolStripMenuItem(Lan.g(this,DictationNoteBox.TextDictate),null,(sender,e) => {
				if(_dictationHost!=null && _dictationRowPlace!=null) {
					_dictationHost.Dictate(_dictationRowPlace);
				}
			});
			return _menuItemBoxDictate;
		}

		///<summary>As the menu opens: there while dictation is and the note can be typed in, greyed with the reason while it cannot be used.</summary>
		private void NoteRow_ShowDictateItem() {
			if(_menuItemBoxDictate==null) {
				return;
			}
			bool isThere=_dictationHost!=null && _dictationHost.IsShown && _dictationRowPlace?.GetTarget()!=null;
			_menuItemBoxDictate.Visible=isThere;
			if(!isThere) {
				return;
			}
			bool isRecording=_dictationHost!.IsRecordingFor(_dictationRowPlace!);
			_menuItemBoxDictate.Text=isRecording ? Lan.g(this,"Stop and Send Dictation") : Lan.g(this,DictationNoteBox.TextDictate);
			_menuItemBoxDictate.Enabled=_dictationHost.UnavailableText=="" || isRecording;
			_menuItemBoxDictate.ToolTipText=_dictationHost.UnavailableText;
		}

		///<summary>The typing box's key for Dictate, pressed or held (DictationHold). True when it was that.</summary>
		private bool NoteRow_DictateKeyDown(KeyEventArgs e) {
			if(_dictationHost==null || !_dictationHost.IsShown || _dictationRowPlace==null || e.KeyData!=_dictationHost.KeyDictate) {
				return false;
			}
			e.SuppressKeyPress=true;
			e.Handled=true;
			_dictationHold??=new DictationHold(_dictationHost,_dictationRowPlace);
			_dictationHold.KeyDown(e.KeyCode);
			return true;
		}

		///<summary>The group note was saved with this text: its dictations still in it are accepted.</summary>
		private void NoteRow_DictationsSaved(long procNum,string noteTextSaved) {
			if(_dictDictationInserts.Remove(procNum,out DictationNoteInserts? dictationNoteInserts)) {
				_dictationHost?.NoteSaved(dictationNoteInserts.TakeAccepted(noteTextSaved));
			}
		}

		///<summary>The draft was dropped (Esc, a deleted note): its dictations stay in My dictations.</summary>
		private void NoteRow_DictationsDropped(long procNum) {
			_dictDictationInserts.Remove(procNum);
		}

		///<summary>Before dictation opens the window of note procNum: the note open in its row is saved first, with its questions, as every other way to
		///that window does (NoteRow_TryCommit). "" when the window may open; else why not: the user went back to the row, or note procNum has a draft
		///kept here, which the window would not know of and which would overwrite, when saved later, what the window wrote.</summary>
		public string PrepareNoteWindow(long procNum) {
			return !NoteRow_TryCommit() || _dictNoteDrafts.ContainsKey(procNum) ? DictationTexts.NoteHasDraft : "";
		}

		///<summary>The typing box of Progress Notes as a place that takes dictation.</summary>
		private sealed class DictationRowPlace:IDictationNotePlace {
			private readonly ControlChart _controlChart;

			public DictationRowPlace(ControlChart controlChart) {
				_controlChart=controlChart;
			}

			///<summary>The main window, or the Chart's own.</summary>
			public Form? Window {
				get {
					return _controlChart.FindForm();
				}
			}

			public DictationTarget? GetTarget() {
				NoteInRowState? noteInRow=_controlChart._noteInRow;
				if(noteInRow==null || !noteInRow.IsGroupNote || !noteInRow.Check.CanEdit || _controlChart.checkAudit.Checked) {
					return null;//leaving the module closes the row too
				}
				return new DictationTarget(DictationPlaceKind.GroupNote,noteInRow.PatNum,noteInRow.ProcNum);
			}

			public DictationProcedure? GetProcedure() {
				return null;
			}

			public Rectangle GetNoteBounds() {
				ODtextBox? textBox=_controlChart._textNoteRow;
				if(textBox==null || !textBox.IsHandleCreated) {
					return Rectangle.Empty;
				}
				Rectangle rectangle=Rectangle.Intersect(textBox.Bounds,_controlChart.gridProg.GetRowsArea());
				return _controlChart.gridProg.RectangleToScreen(rectangle);
			}

			public bool TryOpen(DictationTarget dictationTarget) {
				if(GetTarget()?.ProcNum==dictationTarget.ProcNum) {
					return true;
				}
				if(!_controlChart.Visible || _controlChart.checkAudit.Checked || _controlChart.IsPatientNull() || _controlChart.Pd.PatNum!=dictationTarget.PatNum) {
					return false;
				}
				int rowIndex=_controlChart.NoteRow_FindRowIndex(dictationTarget.ProcNum);
				return rowIndex>=0 && _controlChart.NoteRow_Open(rowIndex) && GetTarget()?.ProcNum==dictationTarget.ProcNum;
			}

			public void Insert(long jobNum,string text) {
				long procNum=_controlChart._noteInRow.ProcNum;
				if(!_controlChart._dictDictationInserts.TryGetValue(procNum,out DictationNoteInserts? dictationNoteInserts)) {
					dictationNoteInserts=new DictationNoteInserts();
					_controlChart._dictDictationInserts[procNum]=dictationNoteInserts;
				}
				_controlChart._textNoteRow.Visible=true;//a scroll can have put it aside
				DictationNoteBox.InsertInto(_controlChart._textNoteRow,dictationNoteInserts,jobNum,text);
			}
		}
	}
}
