// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, section 7): a setup window's save through the OpenPMS API: refused, the user reads why, the row the list
// behind the window shows is what is stored again, and the window stays open (SetupListRefusal).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public static class SetupSaveL {
		///<summary>Tests only: takes the text of a refusal instead of the message box.</summary>
		public static Action<string>? ActionShowOverride { get; set; }

		///<summary>Runs a save. False when the API refused it, which was shown; also, with nothing shown, when the user answered No to its question.</summary>
		public static bool TrySave(Action actionSave) {
			bool isSaved=SetupListRefusal.TrySave(actionSave,out string refusal);
			Show(refusal);
			return isSaved;
		}

		///<summary>The same for a save that comes after another one, which stays: textSaved, shown after the refusal, says what was saved and what was not.</summary>
		public static bool TrySaveAfter(Action actionSave,string textSaved) {
			bool isSaved=SetupListRefusal.TrySave(actionSave,out string refusal);
			Show(refusal=="" ? "" : refusal+"\r\n"+textSaved);
			return isSaved;
		}

		///<summary>The same for a window that edits row, loaded as rowOld (SetupListRefusal.CopyOf): refused, row is rowOld again.</summary>
		public static bool TrySave<T>(Action actionSave,T row,T rowOld) where T:TableBase {
			bool isSaved=SetupListRefusal.TrySave(actionSave,row,rowOld,out string refusal);
			Show(refusal);
			return isSaved;
		}

		private static void Show(string refusal) {
			if(refusal=="") {
				return;
			}
			if(ActionShowOverride!=null) {
				ActionShowOverride(refusal);
				return;
			}
			MsgBox.Show(refusal);
		}
	}
}
