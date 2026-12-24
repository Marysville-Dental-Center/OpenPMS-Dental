// IMG-16ALL (docs/specs/xray-16bit-originals.md, section 11): Export of a DICOM X-ray offers the picture on the screen, or the file.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.IO;

namespace OpenPmsDentalBusiness {
	///<summary>What Export in the Imaging module writes. An ordinary picture is drawn as it is on the screen, as always. A DICOM X-ray used to be copied as
	///it is stored, whatever name was typed, so an "x-ray.jpeg" was a DICOM file no picture program opens. Now the type chosen decides: a picture as on the
	///screen (JPEG first, which is what people send), or the DICOM file with all its bits.</summary>
	public static class ImageExportRules {
		///<summary>The types of the Save dialog for a DICOM X-ray.</summary>
		public const string FILTER_DICOM="JPEG picture|*.jpg|PNG picture|*.png|TIFF picture|*.tiff|BMP picture|*.bmp|DICOM, the stored file|*.dcm";

		///<summary>The name the dialog starts with for a DICOM X-ray: a JPEG.</summary>
		public static string GetSuggestedName(string fileNameStored) {
			return Path.ChangeExtension(fileNameStored??"",".jpg");
		}

		///<summary>True when the export draws the image as on the screen; false when it copies the stored file: a file that is no picture, or a DICOM whose
		///chosen name says DICOM.</summary>
		public static bool IsPicture(string fileNameStored,string pathChosen) {
			if(ImageHelper.IsDicomPath(fileNameStored)) {
				return !ImageHelper.IsDicomPath(pathChosen);
			}
			return ImageHelper.HasImageExtension(fileNameStored);
		}
	}
}
