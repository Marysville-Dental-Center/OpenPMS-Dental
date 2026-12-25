// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, section 7, "Caches and signals"): the API signals what it saves, so the program does not signal it a second
// time: the windows' calls for these lists only refresh this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class SetupListSignals {
		///<summary>The signals of lists that only the API writes once the area is routed. Not here, because the program still writes some of their rows itself
		///and must signal those: Defs (procedure code categories), DisplayFields (the ortho chart's fields) and PatFields. A list signalled by both is only
		///read twice.</summary>
		private static readonly HashSet<InvalidType> _hashSetInvalidTypes=new HashSet<InvalidType> { InvalidType.ZipCodes,InvalidType.StateAbbrs,InvalidType.Letters,
			InvalidType.LetterMerge,InvalidType.Sites,InvalidType.DictCustoms,InvalidType.Languages,InvalidType.AutoNotes,InvalidType.Pharmacies,InvalidType.Automation,
			InvalidType.QuickPaste,InvalidType.RequiredFields,InvalidType.DisplayReports,InvalidType.Computers };

		///<summary>Whether the API has already told the other computers of this change. False, and nothing asked of the API, while the area is not routed.
		///</summary>
		public static bool IsSentByApi(InvalidType invalidType) {
			if(invalidType==InvalidType.Prefs) {
				return PreferencesArea.PreferenceSave.IsSignalSentByApi();
			}
			if(invalidType==InvalidType.Security || invalidType==InvalidType.UserClinics || invalidType==InvalidType.UserOdPrefs) {
				return SecurityArea.SecurityCalls.IsSignalSentByApi();//MA-ROUTE-SECURITY
			}
			return _hashSetInvalidTypes.Contains(invalidType) && !SetupListCalls.IsDirect();
		}
	}
}
