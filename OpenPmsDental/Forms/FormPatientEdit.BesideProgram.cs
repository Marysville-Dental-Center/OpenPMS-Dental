// FB-2d-2 (docs/specs/fb2d-windows-beside-the-program.md, section 3, Edit Patient): what a patient change asks of Edit Patient open beside the
// program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormPatientEdit {
		///<summary>The user's edits since the window was shown; null until then (and in a blocking window).</summary>
		private UnsavedEditWatch? _unsavedEditWatch;

		///<summary>Starts noting the user's edits; called when the window is first shown beside the program.</summary>
		public void WatchUnsavedEdits() {
			if(_patientEditParts==null) {//READS-EDITPAT: what the answer fills in is no edit
				_isWatchWanted=true;
				return;
			}
			_unsavedEditWatch=UnsavedEditWatch.Attach(this,nameof(butSave),nameof(butShowMap),nameof(butViewSSN),nameof(butViewBirthdate));
		}

		///<summary>True when closing now could lose edits.</summary>
		public bool HasUnsavedChanges() {
			return _unsavedEditWatch?.IsChanged??false;
		}

		///<summary>Save with every check, then close. False when a check refused: the window stays open.</summary>
		public bool SaveAndClose() {
			butSave_Click(this,EventArgs.Empty);
			if(DialogResult==DialogResult.None) {
				return false;
			}
			Close();
			return true;
		}
	}
}
