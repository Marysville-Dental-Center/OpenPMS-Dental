// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.3): the save of the two Size windows, whose caller logs it when the API does not.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	internal static class DocumentSizeSave {
		///<summary>False when it was refused: the document is as it was, and the window stays open.</summary>
		public static bool Save(Document document,Document documentOld) {
			if(!ImagesCalls.IsOn()) {
				Documents.Update(document,documentOld);
				return true;
			}
			if(SetupListsL.TrySave(() => DocumentSaves.Change(document,documentOld,DocumentGesture.Size))) {
				return true;
			}
			DocumentSaves.PutBack(document,documentOld);
			return false;
		}
	}
}
