// FB-2d-2 (docs/specs/fb2d-windows-beside-the-program.md, section 3, Commlog): what a patient change asks of a Commlog open beside the
// program. Unsaved edits: the fields as shown differ from what they showed after Load, the signature changed, or a new commlog was already
// autosaved (closing it without Save deletes it, as Cancel does today). Save and close is the Save button with its checks; close without saving
// is the window's own close (an autosaved new commlog is deleted).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FrmCommItem {
		///<summary>True when the commlog was new when the window opened (autosave later makes it not new).</summary>
		private bool _isNewAtOpen;
		///<summary>The fields as the window showed them after its Load; null when they did not read (an invalid date).</summary>
		private Commlog? _commlogShownAtLoad;
		private bool _isLoaded;

		private void BesideProgram_Load(object? sender,EventArgs e) {
			_commlogShownAtLoad=GetShown();
			_isLoaded=true;
		}

		///<summary>True when closing now would lose edits. A window that cannot save (persistent, history, no permission) has none.</summary>
		public bool HasUnsavedChanges() {
			if(!_isLoaded || IsPersistent || IsHistoric || !butSave.IsEnabled) {
				return false;
			}
			if(_isNewAtOpen && _commlog.CommlogNum!=0) {
				return true;//autosaved: closing without Save deletes it
			}
			if(_sigChanged) {
				return true;
			}
			Commlog? commlogShown=GetShown();
			if(commlogShown==null || _commlogShownAtLoad==null) {
				return true;//a field that does not read was typed
			}
			return !_commlogShownAtLoad.Compare(commlogShown) || _commlogShownAtLoad.DateTimeEnd!=commlogShown.DateTimeEnd;
		}

		///<summary>The Save button: every check it makes, then closes. False when a check refused (the window stays open, its message shown).</summary>
		public bool SaveAndClose() {
			if(!butSave.IsEnabled || IsPersistent) {
				return false;
			}
			if(!SaveCommItem(true)) {
				return false;
			}
			IsDialogOK=true;//closes
			return true;
		}

		///<summary>Closes as the window's close button does: a new commlog that autosaved is deleted.</summary>
		public void CloseWithoutSaving() {
			Close();
		}

		///<summary>The commlog as the fields show it, read into a copy (the window's own commlog is unchanged); null when a field does not read.
		///The signature is not read (its own flag says whether it changed).</summary>
		private Commlog? GetShown() {
			Commlog commlogKept=_commlog;
			bool isSigChanged=_sigChanged;
			_commlog=commlogKept.Copy();
			_sigChanged=false;
			try {
				return SyncCommlogWithUI(false) ? _commlog : null;
			}
			finally {
				_commlog=commlogKept;
				_sigChanged=isSigChanged;
			}
		}
	}
}
