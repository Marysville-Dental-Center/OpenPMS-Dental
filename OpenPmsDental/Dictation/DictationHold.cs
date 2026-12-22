// SCRIBE-1c (docs/specs/scribing.md, 8.1; scribe-1-dictation.md, section 8): press to start and stop, or hold to talk, each user's own choice, for a place's
// Dictate button and its key. While it is held, whether it still is held is asked of Windows, not waited for as an event: the Dictation window that
// opens meanwhile takes the mouse and the keyboard, and the release would go to it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenPmsDental {
	public sealed class DictationHold:IDisposable {
		private readonly DictationHost _dictationHost;
		private readonly IDictationNotePlace _dictationNotePlace;
		private readonly Func<Keys,bool> _funcIsDown;
		private readonly Timer _timer=new Timer { Interval=30 };
		///<summary>What is held: the left mouse button or a key; None while nothing is.</summary>
		private Keys _keyHeld;
		///<summary>The click that ends a held press of the button is not another press.</summary>
		private bool _isClickOfHold;
		///<summary>Press to start and stop: a key kept down for a moment is one press, though Windows repeats it.</summary>
		private bool _isKeyRepeated;
		private Keys _keyPressed;

		///<summary>funcIsDown: whether a key or mouse button is down now; Windows' answer when null (the tests give their own).</summary>
		public DictationHold(DictationHost dictationHost,IDictationNotePlace dictationNotePlace,Func<Keys,bool>? funcIsDown=null) {
			_dictationHost=dictationHost;
			_dictationNotePlace=dictationNotePlace;
			_funcIsDown=funcIsDown??IsDown;
			_timer.Tick+=(sender,e) => CheckReleased();
		}

		///<summary>As the note's window opens: Dictate's key can still be down from the window before (Edit Procedure), and Windows goes on repeating it to
		///this one. That is no press here: the key counts again once it was let go.</summary>
		public void IgnoreKeyStillDown() {
			Keys keyCode=_dictationHost.KeyDictate & Keys.KeyCode;
			if(keyCode!=Keys.None && _funcIsDown(keyCode)) {
				_isKeyRepeated=true;
				_keyPressed=keyCode;
				_timer.Start();
			}
		}

		///<summary>The button pressed with the mouse: starts now when the user holds to talk; else its click does.</summary>
		public void MouseDown() {
			_isClickOfHold=false;
			if(_dictationHost.IsHeldFor(_dictationNotePlace) && _keyHeld==Keys.None) {
				_isClickOfHold=true;
				Hold(Keys.LButton);
			}
		}

		///<summary>The button clicked, or pressed with the keyboard.</summary>
		public void Click() {
			if(_isClickOfHold) {
				_isClickOfHold=false;
				return;
			}
			_dictationHost.Dictate(_dictationNotePlace);
		}

		///<summary>Dictate's key went down; Windows repeats it while it is held.</summary>
		public void KeyDown(Keys keyCode) {
			if(_isKeyRepeated) {
				return;
			}
			if(!_dictationHost.IsHeldFor(_dictationNotePlace)) {
				_isKeyRepeated=true;
				_keyPressed=keyCode;
				_timer.Start();
				_dictationHost.Dictate(_dictationNotePlace);
				return;
			}
			if(_keyHeld==Keys.None) {
				Hold(keyCode);
			}
		}

		private void Hold(Keys key) {
			if(_dictationHost.IsRecordingFor(_dictationNotePlace)) {
				_dictationHost.Dictate(_dictationNotePlace);//started another way (the menu, a worn button): this press ends it
				return;
			}
			_keyHeld=key;
			_timer.Start();
			_dictationHost.Dictate(_dictationNotePlace);
		}

		///<summary>By the timer, and by the tests.</summary>
		public void CheckReleased() {
			if(_isKeyRepeated && !_funcIsDown(_keyPressed)) {
				_isKeyRepeated=false;
			}
			if(_keyHeld!=Keys.None && !_funcIsDown(_keyHeld)) {
				_keyHeld=Keys.None;
				_dictationHost.Release(_dictationNotePlace);
			}
			if(_keyHeld==Keys.None && !_isKeyRepeated) {
				_timer.Stop();
			}
		}

		private static bool IsDown(Keys key) {
			if(key==Keys.LButton) {
				return (Control.MouseButtons & MouseButtons.Left)!=0;//follows swapped mouse buttons, which GetAsyncKeyState does not
			}
			return (NativeMethods.GetAsyncKeyState((int)key) & 0x8000)!=0;
		}

		public void Dispose() {
			_timer.Dispose();
		}

		private static class NativeMethods {
			[DllImport("user32.dll")]
			internal static extern short GetAsyncKeyState(int vKey);
		}
	}
}
