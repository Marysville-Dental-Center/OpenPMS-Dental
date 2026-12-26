// SIGNED-TEXTS (docs/port-notes/SIGNED-TEXTS.md): a signature is sealed over what is written beside it, and is valid as long as that is the same to the letter. The database keeps one replacement
// character for a sign that it can't hold (an emoji), and a note with one kind of line end, so a text is put in that form before it is signed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	///<summary>Texts as the database will give them back. Only for signing: what is stored already is checked as it is, so that a signature made before stays what it was.</summary>
	public static class SignedTexts {
		///<summary>A note: a commlog's or a procedure's (the columns with CrudSpecialColType.CleanText).</summary>
		public static string Note(string? note) {
			return SOut.StringNote(note);
		}

		///<summary>Any other text: an answer of a form, a field of a sheet, a cell of the orthodontic chart, a typed name, the note of an image.</summary>
		public static string Value(string? text) {
			return SOut.StringParam(text);
		}
	}
}
