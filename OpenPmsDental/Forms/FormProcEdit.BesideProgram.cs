// FB-2d-3 (docs/specs/fb2d-windows-beside-the-program.md, section 3, Edit Procedure): what a patient change asks of Edit Procedure open beside
// the program. A note saved meanwhile by someone else (or typed in the chart note's row, FB-2a) goes through the Procedure Note Merge window
// as before (FormProcEdit.NoteMerge.cs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormProcEdit {
		///<summary>The user's edits since the window was shown; null until then (and in a blocking window).</summary>
		private UnsavedEditWatch? _unsavedEditWatch;

		///<summary>Starts noting the user's edits; called when the window is first shown beside the program.</summary>
		public void WatchUnsavedEdits() {
			if(IsReadsWaiting) {
				_isWatchWanted=true;//once it is filled
				return;
			}
			_unsavedEditWatch=UnsavedEditWatch.Attach(this,nameof(butSave));
		}

		///<summary>True when closing now could lose edits.</summary>
		public bool HasUnsavedChanges() {
			return _unsavedEditWatch?.IsChanged??false;
		}

		///<summary>Save with every check, then close. False when a check refused: the window stays open.</summary>
		public bool SaveAndCloseBeside() {
			if(IsReadsWaiting) {
				Close();
				return IsDisposed;
			}
			butSave_Click(this,EventArgs.Empty);
			if(DialogResult==DialogResult.None) {
				return false;
			}
			if(!IsDisposed) {
				Close();
			}
			return IsDisposed;
		}
	}
}
