// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 2 and 4; port note SCRIBE-1c): a note box of a WinForms window with its Dictate button: one
// object a window makes at its load, so the three note windows add lines, not logic. It shows the button while dictation is there and the note can be
// typed in (in Edit Procedure always: the visit's group note takes the text then), greys it with the reason while it cannot be used, puts the text at the cursor as if it were typed (a signature is cleared as typing clears
// it, and Ctrl+Z takes the text out), and remembers the jobs until the window saves (Saved) or closes. Without the main window's host (the tests and
// galleries of one window) the button stays hidden.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed class DictationNoteBox:IDictationNotePlace {
		public const string TextDictate="Dictate";
		///<summary>Dictate's text while its own dictation is recorded: the same press ends it.</summary>
		public const string TextStop="Stop";
		private readonly Form _form;
		private readonly ODtextBox _textBox;
		private readonly UI.Button _button;
		private readonly Func<DictationTarget?> _funcTarget;
		private readonly Func<DictationProcedure?>? _funcProcedure;
		private readonly DictationHost? _dictationHost;
		private readonly DictationNoteInserts _dictationNoteInserts=new DictationNoteInserts();
		private readonly ToolTip _toolTip=new ToolTip();
		private readonly DictationHold? _dictationHold;
		private bool _isEnded;

		///<summary>funcTarget: where the text goes, null while the window cannot save the note. Call it once the note box is as it stays (its read-only
		///state is followed after). dictationHost: the main window's. funcProcedure: the window's procedure, whose visit's group note is dictated into while
		///this box takes no text (Edit Procedure); null where Dictate is hidden then.</summary>
		public DictationNoteBox(Form form,ODtextBox textBox,UI.Button button,Func<DictationTarget?> funcTarget,DictationHost? dictationHost,
			Func<DictationProcedure?>? funcProcedure=null)
		{
			_form=form;
			_textBox=textBox;
			_button=button;
			_funcTarget=funcTarget;
			_funcProcedure=funcProcedure;
			_dictationHost=dictationHost;
			_button.Visible=false;
			_form.FormClosed+=(sender,e) => End();
			_form.Disposed+=(sender,e) => End();//a window the program closes by force
			if(_dictationHost==null) {
				return;
			}
			_dictationHold=new DictationHold(_dictationHost,this);
			_dictationHold.IgnoreKeyStillDown();
			_button.MouseDown+=button_MouseDown;
			_button.Click+=button_Click;
			_form.KeyDown+=form_KeyDown;//wherever the keyboard is in the window (FormODBase previews its keys)
			_textBox.ReadOnlyChanged+=textBox_ReadOnlyChanged;
			//A greyed button gets no mouse, so Windows would not show why: its parent's mouse does (parent_MouseMove).
			_button.Parent!.MouseMove+=parent_MouseMove;
			_dictationHost.Changed+=ShowButton;
			_dictationHost.AddPlace(this);
			ShowButton();
		}

		#region The button
		private void ShowButton() {
			if(_isEnded) {
				return;
			}
			bool isVisitNote=GetProcedure()!=null;
			_button.Visible=_dictationHost!.IsShown && (GetTarget()!=null || isVisitNote);
			string unavailable=_dictationHost.UnavailableText;
			bool isRecording=_dictationHost.IsRecordingFor(this);
			_button.Enabled=unavailable=="" || isRecording;
			_button.Text=isRecording ? TextStop : TextDictate;
			string toolTip=unavailable!="" ? unavailable : isRecording ? "Stop and send the recording"
				: isVisitNote ? "Opens the visit's group note and starts recording into it"
				: _dictationHost.IsHoldToTalk ? "Hold it while you speak the note; its text is shown to check first" : "Speak the note; its text is shown to check first";
			if(_toolTip.GetToolTip(_button)!=toolTip) {
				_toolTip.SetToolTip(_button,toolTip);
			}
		}

		private void parent_MouseMove(object? sender,MouseEventArgs e) {
			if(_isEnded) {
				return;
			}
			bool isOver=_button.Visible && !_button.Enabled && _button.Bounds.Contains(e.Location);
			string toolTip=isOver ? _dictationHost!.UnavailableText : "";
			Control parent=(Control)sender!;
			if(_toolTip.GetToolTip(parent)!=toolTip) {
				_toolTip.SetToolTip(parent,toolTip);
			}
		}

		private void textBox_ReadOnlyChanged(object? sender,EventArgs e) {
			ShowButton();
		}

		private void button_MouseDown(object? sender,MouseEventArgs e) {
			if(e.Button==MouseButtons.Left) {
				_dictationHold!.MouseDown();
			}
		}

		private void button_Click(object? sender,EventArgs e) {
			_dictationHold!.Click();
		}

		private void form_KeyDown(object? sender,KeyEventArgs e) {
			if(e.KeyData==Keys.None || e.KeyData!=_dictationHost!.KeyDictate || !_button.Visible) {
				return;
			}
			e.Handled=true;
			e.SuppressKeyPress=true;
			_dictationHold!.KeyDown(e.KeyCode);
		}
		#endregion The button

		#region The place
		public Form? Window {
			get {
				return _form;
			}
		}

		public DictationTarget? GetTarget() {
			return _isEnded || _textBox.ReadOnly || !_textBox.Enabled ? null : _funcTarget();
		}

		public DictationProcedure? GetProcedure() {
			return _isEnded || GetTarget()!=null ? null : _funcProcedure?.Invoke();
		}

		public Rectangle GetNoteBounds() {
			return _textBox.IsHandleCreated ? _textBox.RectangleToScreen(_textBox.ClientRectangle) : Rectangle.Empty;
		}

		public bool TryOpen(DictationTarget dictationTarget) {
			return GetTarget()?.ProcNum==dictationTarget.ProcNum;
		}

		public void Insert(long jobNum,string text) {
			InsertInto(_textBox,_dictationNoteInserts,jobNum,text);
		}

		///<summary>At the cursor, after what is selected: nothing there is replaced. Set as typing does, so the box's own Undo takes it out again.
		///</summary>
		public static void InsertInto(ODtextBox textBox,DictationNoteInserts dictationNoteInserts,long jobNum,string text) {
			string note=textBox.Text;
			int cursor=textBox.SelectionStart+textBox.SelectionLength;
			string textInserted=DictationInsertion.Get(note,cursor,text);
			if(textInserted=="") {
				return;
			}
			textBox.Select(cursor,0);
			textBox.SelectedText=textInserted;
			dictationNoteInserts.Add(jobNum,textInserted,note);
			if(textBox.CanFocus) {
				textBox.Focus();
			}
		}
		#endregion The place

		#region The window saves and closes
		///<summary>First in the window's closing: false while the note's dictation is recorded, or its text was corrected and is not in the note; the
		///window then stays, and the Dictation window asks.</summary>
		public bool CanClose() {
			return _isEnded || _dictationHost==null || _dictationHost.CanClose(this,isSaving:false);
		}

		///<summary>First in the window's Save: also false while a text is there to check and not in the note yet, so a note is not saved without it by
		///mistake.</summary>
		public bool CanSave() {
			return _isEnded || _dictationHost==null || _dictationHost.CanClose(this,isSaving:true);
		}

		///<summary>The note was written with this text (the record's, not the box's): the dictations in it are accepted. One taken out again stays in My
		///dictations. noteTextOutside: what of it was never in this box (Append Note's note so far).</summary>
		public void Saved(string noteTextSaved,string noteTextOutside="") {
			if(_dictationNoteInserts.Count>0) {
				_dictationHost?.NoteSaved(_dictationNoteInserts.TakeAccepted(noteTextSaved,noteTextOutside));
			}
		}

		///<summary>The same for a record that is stored only after this window closed (a quick charge of several): called once it is stored, the action accepts the dictations. Never
		///called, they stay in My dictations.</summary>
		public Action SavedLater(string noteTextSaved) {
			DictationHost? dictationHost=_dictationHost;
			List<long> listJobNums=_dictationNoteInserts.Count>0 ? _dictationNoteInserts.TakeAccepted(noteTextSaved) : new List<long>();
			return () => {
				if(listJobNums.Count>0) {
					dictationHost?.NoteSaved(listJobNums);
				}
			};
		}

		private void End() {
			if(_isEnded) {
				return;
			}
			_isEnded=true;
			_dictationNoteInserts.Clear();
			_toolTip.Dispose();
			_dictationHold?.Dispose();
			if(_dictationHost!=null) {
				_dictationHost.Changed-=ShowButton;
				_dictationHost.PlaceClosed(this);
			}
		}
		#endregion The window saves and closes
	}
}
