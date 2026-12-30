// READS-FORMS (docs/port-notes/READS-FORMS.md, section 8): the procedures to choose from, from the database at once, or in the background from the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class FormSheetProcSelect {
		private void ReadProcs() {
			if(!SheetRecords.IsOn) {
				ShowProcs(SheetRecords.GetProcedures(PatNum));
				return;
			}
			ApiWindowRead.Open(this,LayoutManager,() => SheetRecords.GetProcedures(PatNum),ShowProcs,apiException => {
				SetupListsL.ShowRefusal(apiException);
				DialogResult=DialogResult.Cancel;
			});
		}

		private void ShowProcs(List<ProcedureForSheet> listProcedureForSheets) {
			FillGridProcs(listProcedureForSheets);
			gridProcs.ScrollToEnd();
		}
	}
}
