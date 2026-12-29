// READS-FILES (docs/specs/api-practice-files.md): opens a letter's template in Word.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDental {
	public static class LetterTemplateWord {
		private const int ALERTS_NONE=0;//wdAlertsNone

		///<summary>Without Word's question about the data file that the template was last used with: the caller attaches the merge's own. word_Application: Word, late bound.</summary>
		public static dynamic Open(dynamic word_Application,string path) {
			object alerts=word_Application.DisplayAlerts;
			word_Application.DisplayAlerts=ALERTS_NONE;
			try {
				return word_Application.Documents.Open(path);
			}
			finally {
				word_Application.DisplayAlerts=alerts;
			}
		}
	}
}
