// SCRIBE-6 (docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-6.md): Dictate in a window that a dictation of its own kind fills (Edit Lab Case,
// Medical): its button, what comes back into the window, and the closing of the recording's job once the window was saved. As DictationNoteBox does for a note. The window's
// own Save saves what was filled in; cancelled, the dictation stays in Dictations.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed class DictationDraftBox:IDictationDraftPlace {
		private readonly Form _form;
		private readonly UI.Button _button;
		private readonly DictationTarget _dictationTarget;
		private readonly DictationHost? _dictationHost;
		private readonly Action<DictationListResult> _actionTake;
		private readonly Action<string> _actionInsert;
		private readonly ToolTip _toolTip=new ToolTip();
		private readonly string _toolTipText;
		private readonly HashSet<long> _hashSetJobNums=new HashSet<long>();
		private bool _isEnded;

		///<summary>dictationHost: the main window's, null in a window without it: there is no button then. actionTake: puts a draft into the window's fields; actionInsert: the text as
		///dictated, when there is no draft.</summary>
		public DictationDraftBox(Form form,UI.Button button,DictationTarget dictationTarget,DictationHost? dictationHost,string toolTipText,Action<DictationListResult> actionTake,
			Action<string> actionInsert)
		{
			_form=form;
			_button=button;
			_dictationTarget=dictationTarget;
			_dictationHost=dictationHost;
			_toolTipText=toolTipText;
			_actionTake=actionTake;
			_actionInsert=actionInsert;
			_button.Visible=false;
			_form.FormClosed+=(sender,e) => End();
			_form.Disposed+=(sender,e) => End();//a window the program closes by force
			if(_dictationHost==null) {
				return;
			}
			_button.Click+=(sender,e) => _dictationHost.DictateInto(this);
			_form.KeyDown+=form_KeyDown;
			_button.Parent!.MouseMove+=parent_MouseMove;//a greyed button gets no mouse, so its parent says why
			_dictationHost.Changed+=ShowButton;
			ShowButton();
		}

		private void ShowButton() {
			if(_isEnded) {
				return;
			}
			_button.Visible=_dictationHost!.IsShown;
			bool isRecording=_dictationHost.IsRecordingFor(this);
			_button.Enabled=_dictationHost.UnavailableText=="" || isRecording;
			_button.Text=isRecording ? DictationNoteBox.TextStop : DictationNoteBox.TextDictate;
			string toolTip=isRecording ? "Stop and send the recording" : _toolTipText;
			if(_toolTip.GetToolTip(_button)!=toolTip) {
				_toolTip.SetToolTip(_button,toolTip);
			}
		}

		private void parent_MouseMove(object? sender,MouseEventArgs e) {
			if(_isEnded) {
				return;
			}
			string toolTip=_button.Visible && !_button.Enabled && _button.Bounds.Contains(e.Location) ? _dictationHost!.UnavailableText : "";
			Control parent=(Control)sender!;
			if(_toolTip.GetToolTip(parent)!=toolTip) {
				_toolTip.SetToolTip(parent,toolTip);
			}
		}

		private void form_KeyDown(object? sender,KeyEventArgs e) {
			if(e.KeyData==Keys.None || e.KeyData!=_dictationHost!.KeyDictate || !_button.Visible) {
				return;
			}
			e.Handled=true;
			e.SuppressKeyPress=true;
			_dictationHost.DictateInto(this);
		}

		#region The place
		public Form? Window {
			get {
				return _form;
			}
		}

		public DictationTarget? GetTarget() {
			return _isEnded ? null : _dictationTarget;
		}

		public DictationProcedure? GetProcedure() {
			return null;
		}

		public Rectangle GetNoteBounds() {
			return Rectangle.Empty;
		}

		public bool TryOpen(DictationTarget dictationTarget) {
			return !_isEnded;
		}

		public void Insert(long jobNum,string text) {
			_actionInsert(text);
			_hashSetJobNums.Add(jobNum);
		}

		public bool TryTakeDraft(DictationListResult dictationListResult) {
			if(_isEnded || dictationListResult.Target.PatNum!=_dictationTarget.PatNum || dictationListResult.Target.Kind!=_dictationTarget.Kind) {
				return false;
			}
			_actionTake(dictationListResult);
			_hashSetJobNums.Add(dictationListResult.JobNum);
			return true;
		}
		#endregion The place

		///<summary>First in the window's Save and closing: false while its dictation is recorded; the Dictation window then asks what to do with it.</summary>
		public bool CanClose() {
			return _isEnded || _dictationHost==null || _dictationHost.CanClose(this,isSaving:false);
		}

		///<summary>The window was saved: the dictations that filled it are done.</summary>
		public void Saved() {
			_dictationHost?.NoteSaved(new List<long>(_hashSetJobNums));
			_hashSetJobNums.Clear();
		}

		private void End() {
			if(_isEnded) {
				return;
			}
			_isEnded=true;
			_toolTip.Dispose();
			if(_dictationHost!=null) {
				_dictationHost.Changed-=ShowButton;
				_dictationHost.PlaceClosed(this);
			}
		}
	}
}
