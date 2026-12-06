// The sensor software's display image beside the 16-bit original (docs/specs/xray-display-rendering.md, package IMG-DISP-2): the link between
// the two documents of one X-ray. A fork table; Open Dental has no such table.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness {
	///<summary>One X-ray kept twice (documentpair; one row per pair, each document in at most one pair): the 16-bit original (DICOM, in the
	///device's category for 16-bit originals, no mount item) and the working image staff use (the sensor software's 8-bit display image, PNG, in
	///the slot). Written by the capture saver (RadiographImport) after both documents; deleted with either document (Documents.Delete). No
	///PatNum: both documents carry it. A row whose documents are gone or belong to different patients is a broken link (DocumentPairs).</summary>
	[Serializable]
	[CrudTable]
	public class DocumentPair:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long DocumentPairNum;
		///<summary>FK to document.DocNum: the 16-bit original (.dcm). Unique.</summary>
		public long DocNumOriginal;
		///<summary>FK to document.DocNum: the working image, the source's display image (.png). Unique.</summary>
		public long DocNumDisplay;
		///<summary>The capture metadata's captureId (the same for both images), "" when the image had no metadata.</summary>
		public string CaptureId;
		///<summary>display.rendering (vendor8-hd, vendor8, window8, or another name as sent, at most 32 characters), "" when not reported.</summary>
		public string Rendering;
		///<summary>display.adjustments as name=value pairs separated by ';', in the order received, at most 1000 characters; "" when none.</summary>
		public string Adjustments;
		///<summary>FK to imagingdevice.ImagingDeviceNum: the device that took the X-ray.</summary>
		public long ImagingDeviceNum;
		///<summary>When the pair was linked (the capture's save).</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.DateT)]
		public DateTime DateTCreated;

		///<summary></summary>
		public DocumentPair Copy() {
			return (DocumentPair)this.MemberwiseClone();
		}
	}
}
