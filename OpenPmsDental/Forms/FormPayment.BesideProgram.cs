// FB-2d-3 (docs/specs/fb2d-windows-beside-the-program.md, section 3, Payment): what a patient change asks of Payment open beside the program.
// A card already charged in the window counts as unsaved: closing without Save asks to void it, as before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>The user's edits since the window was shown; null until then (and in a blocking window).</summary>
		private UnsavedEditWatch? _unsavedEditWatch;

		///<summary>Starts noting the user's edits; called when the window is first shown beside the program.</summary>
		public void WatchUnsavedEdits() {
			if(_apiDialog!=null && !_apiDialog.IsFilled) {
				_isWatchAsked=true;//Reads_Fill starts it: what the window is filled with is no edit
				return;
			}
			_unsavedEditWatch=UnsavedEditWatch.Attach(this,nameof(butSave));
		}

		///<summary>True when closing now could lose edits, or would void a card charged in the window.</summary>
		public bool HasUnsavedChanges() {
			return _wasCreditCardSuccessful || (_unsavedEditWatch?.IsChanged??false);
		}

		///<summary>Save with every check, then close. False when a check refused: the window stays open.</summary>
		public bool SaveAndCloseBeside() {
			butSave_Click(this,EventArgs.Empty);
			if(DialogResult!=DialogResult.OK) {
				return false;
			}
			if(!IsDisposed) {
				Close();
			}
			return IsDisposed;
		}
	}
}
