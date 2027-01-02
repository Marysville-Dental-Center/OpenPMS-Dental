// PARITY-WEB (docs/specs/parity-web.md, section 12): the question before a message goes to several patients says who gets it, and who is left out.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class RecipientNames {
		private const string LAN="RecipientNames";
		///<summary>More would make the message box higher than a small screen.</summary>
		public const int NAMES_MAX=20;

		///<summary>one and several: the question, several with {0} for how many. A patient who stands in the list twice is named and counted once. leftOut: why some are left out, with {0} for how many.</summary>
		public static string GetQuestion(string one,string several,IEnumerable<(long patNum,string name)> recipients,string leftOut="",IEnumerable<(long patNum,string name)>? recipientsLeftOut=null) {
			List<string> listNames=GetNames(recipients);
			string text=(listNames.Count==1 ? Lans.g(LAN,one) : string.Format(Lans.g(LAN,several),listNames.Count.ToString("N0")))+"\r\n\r\n"+Show(listNames);
			List<string> listNamesLeftOut=GetNames(recipientsLeftOut??Enumerable.Empty<(long,string)>());
			if(listNamesLeftOut.Count>0) {
				text+="\r\n\r\n"+string.Format(Lans.g(LAN,leftOut),listNamesLeftOut.Count.ToString("N0"))+"\r\n"+Show(listNamesLeftOut);
			}
			return text;
		}

		private static List<string> GetNames(IEnumerable<(long patNum,string name)> recipients) {
			return recipients.GroupBy(x => x.patNum).Select(x => x.First().name).ToList();
		}

		private static string Show(List<string> listNames) {
			if(listNames.Count<=NAMES_MAX) {
				return string.Join("\r\n",listNames);
			}
			return string.Join("\r\n",listNames.Take(NAMES_MAX-1))+"\r\n"+string.Format(Lans.g(LAN,"and {0} more"),(listNames.Count-NAMES_MAX+1).ToString("N0"));
		}
	}
}
