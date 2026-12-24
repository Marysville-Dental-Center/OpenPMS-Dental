// What Copy and Export of the image display ask of Windows: the clipboard, the Save dialog and the message that Export is done, as fields, so that a test
// runs both without the user's clipboard and without a dialog (IMG-16ALL; tests/BPROCTests/DicomXrayWindowsDbTests.cs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class ControlImageDisplay {
		private Action<System.Windows.DataObject> _actionSetClipboard=dataObject => System.Windows.Clipboard.SetDataObject(dataObject);
		private Func<SaveFileDialog,DialogResult> _funcShowSaveDialog=saveFileDialog => saveFileDialog.ShowDialog();
		private Action _actionShowExportDone;

		private void ShowExportDone() {
			if(_actionShowExportDone!=null) {
				_actionShowExportDone();
				return;
			}
			MsgBox.Show(this,"Done.");
		}
	}
}
