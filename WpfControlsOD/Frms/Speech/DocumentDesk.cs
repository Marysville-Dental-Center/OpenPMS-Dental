// SCRIBE-7: what a WPF window of this project asks the main window for: whether documents drafted from the chart are there, and a referral's letter. The
// main window has the sign-in, the OpenPMS API's session and the sheets (OpenPmsDental/Dictation/DocumentWindows.cs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>The main window, as Referrals sees it.</summary>
	public interface IDocumentDesk {
		bool AreDocumentsShown { get; }
		///<summary>Opens the letter of a "referred to", or brings its open window forward.</summary>
		void WriteLetter(RefAttach refAttach);
	}

	public static class DocumentDesk {
		///<summary>The main window, found among the open windows; null in the tests of one window.</summary>
		public static IDocumentDesk? Find() {
			return System.Windows.Forms.Application.OpenForms.OfType<IDocumentDesk>().FirstOrDefault();
		}
	}
}
