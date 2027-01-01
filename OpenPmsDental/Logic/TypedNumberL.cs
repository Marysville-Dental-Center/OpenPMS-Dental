// A number that is typed in a cell of a list. A text that is no number was taken for 0 and saved as 0.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>Reads numbers as PIn does, blank as 0, and says when a text is none.</summary>
	public static class TypedNumberL {
		public static bool TryInt(string text,out int number) {
			number=0;
			try {
				number=PIn.Int(text.Trim());
				return true;
			}
			catch(Exception ex) when(ex is FormatException || ex is OverflowException) {
				return false;
			}
		}

		public static bool TryFloat(string text,out float number) {
			number=0;
			try {
				float numberTyped=PIn.Float(text.Trim());
				if(!float.IsFinite(numberTyped)) {
					return false;
				}
				number=numberTyped;
				return true;
			}
			catch(Exception ex) when(ex is FormatException || ex is OverflowException) {
				return false;
			}
		}

		public static bool TryDouble(string text,out double number) {
			number=0;
			string textTrimmed=text.Trim();
			try {
				if(textTrimmed!="" && !double.IsFinite(Convert.ToDouble(textTrimmed))) {
					return false;
				}
			}
			catch(Exception ex) when(ex is FormatException || ex is OverflowException) {
				return false;//PIn.Double gives 0 for it
			}
			number=PIn.Double(textTrimmed);
			return true;
		}

		///<summary>After the list shows again what is stored.</summary>
		public static void TellNotSaved(string text,bool isWhole) {
			SetupListsL.Tell("\""+text.Trim()+"\" "+(isWhole ? Lan.g(nameof(TypedNumberL),"is not a whole number.") : Lan.g(nameof(TypedNumberL),"is not a number."))+" "
				+Lan.g(nameof(TypedNumberL),"Nothing was saved."));
		}
	}
}
