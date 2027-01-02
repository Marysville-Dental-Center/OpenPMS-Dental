// The letters of an image category (definition.ItemValue) as its window saves them: the boxes' letters, and those that no box shows, which stay as they are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Text;

namespace OpenPmsDental {
	public static class ImageCategoryLetters {
		///<summary>The boxes of FormDefEditImages, by their letters. L (the category shows in the patient portal) is not among them: nothing reads it. What a patient sees is decided image by
		///image (docs/specs/share-images.md).</summary>
		public const string WithBox="XMFPSTRACBUYN";
		///<summary>The order in which the window writes the letters, L in its old place.</summary>
		private const string ORDER="XMFLPSTRACBUYN";

		///<summary>lettersTicked: those of the ticked boxes. lettersStored: the category's as it was opened; of these, the ones without a box are kept.</summary>
		public static string GetToSave(string lettersTicked,string? lettersStored) {
			string lettersKept=new string((lettersStored??"").Where(x => !WithBox.Contains(x)).Distinct().ToArray());
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char letter in ORDER) {
				if(lettersTicked.Contains(letter) || lettersKept.Contains(letter)) {
					stringBuilder.Append(letter);
				}
			}
			stringBuilder.Append(lettersKept.Where(x => !ORDER.Contains(x)).ToArray());
			return stringBuilder.ToString();
		}
	}
}
