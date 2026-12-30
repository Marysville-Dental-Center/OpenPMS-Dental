// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md, "Windows that keep a document without Image Create"): which part of the program a new document comes from.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness {
	///<summary>The Origin of a new document through the OpenPMS API, by name: the API asks the permission of that work, not Image Create. It means nothing while the images area is
	///switched off.</summary>
	public enum DocumentOrigin {
		///<summary>A scan, an import, a photo and everything else: Image Create.</summary>
		None,
		TreatPlan,
		PayPlan,
		///<summary>A sheet, a lab slip, the PDF of a referral letter.</summary>
		Sheet,
		EForm,
		LetterMerge,
		MedLab,
		///<summary>Of the perio chart or the graphical one.</summary>
		PerioChart,
		ToothChart,
		TaskAttachment,
		ClaimAttachment,
		ClaimResponse,
		ServiceDateView,
		///<summary>A blank form of the Forms menu.</summary>
		ImagesForm,
		///<summary>A file dropped into a mount.</summary>
		MountDrop,
		///<summary>A file that a document's note names; only with the upload.</summary>
		NoteFile,
		TigerView,
		///<summary>A statement as a CSV file.</summary>
		StatementCsv,
	}
}
