// The question about text that does not fit into its field (SheetTextCutL), before this window prints, e-mails or makes a PDF.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDental {
	public partial class FormSheetFillEdit {
		///<summary>False when nothing is to be made of the sheet: the window stays open for the text to be changed. isReadAgain: SheetCur was read again after it was saved, so that the controls still belong to the one before.</summary>
		private bool MayTextBeCut(bool isPaper,bool isPdf,bool isReadAgain) {
			if(SheetTextCutL.MayGoOn(SheetCur,isPaper,isPdf,IsStatement ? DataSet_ : null,StatementCur,MedLabCur)) {
				return true;
			}
			if(isReadAgain) {
				LayoutFields();
			}
			return false;
		}
	}
}
