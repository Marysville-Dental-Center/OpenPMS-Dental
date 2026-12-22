// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2): the main window's part of the documents drafted from the chart: the windows a document
// starts in find it here (DocumentWindows for Edit Claim, Edit Appointment and the Chart; IDocumentDesk for Referrals, a WPF window of the project below).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormOpenDental:IDocumentWindowsHost,IDocumentDesk {
		private DocumentWindows? _documentWindows;

		public DocumentWindows? DocumentWindows {
			get {
				return _documentWindows;
			}
		}

		public bool AreDocumentsShown {
			get {
				return _documentWindows?.IsShown??false;
			}
		}

		public void WriteLetter(RefAttach refAttach) {
			_documentWindows?.WriteLetter(refAttach);
		}

		///<summary>With the dictation host, whose sign-in it uses.</summary>
		private void InitializeDocuments(DictationHost dictationHost) {
			_documentWindows=new DocumentWindows(dictationHost,this);
			controlChart.StartVisitSummary(_documentWindows);
		}
	}
}
