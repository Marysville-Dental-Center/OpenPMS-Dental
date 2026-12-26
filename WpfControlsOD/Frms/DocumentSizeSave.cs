// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.3): the save of the two Size windows, whose caller logs it when the API does not.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	internal static class DocumentSizeSave {
		///<summary>False when it was refused: the document is as it was, and the window stays open. An image that is gone is as it was too, and the window closes. sizeRaw: the image's own size, which the API asks for when it cannot read it.</summary>
		public static bool Save(Document document,Document documentOld,Size sizeRaw) {
			if(!ImagesCalls.IsOn()) {
				Documents.Update(document,documentOld);
				return true;
			}
			EnumImageSaved imageSaved=ImageSaveL.Save(() => DocumentSaves.Change(document,documentOld,DocumentGesture.Size,funcGetSize:() => sizeRaw));
			if(imageSaved!=EnumImageSaved.Saved) {
				DocumentSaves.PutBack(document,documentOld);
			}
			return imageSaved!=EnumImageSaved.Refused;
		}
	}
}
