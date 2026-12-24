// MA-ROUTE-PREFS (docs/specs/api-preferences.md, section 5): the operation the area calls, which the server must list before the area is served, and its feature.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.PreferencesArea {
	public static class PreferenceOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API saves every preference of the list that is its own.</summary>
		public const string ResourcePath="/preferences";
		public const string FeaturePreferencesArea="PreferencesArea";

		public static IReadOnlyList<string> OperationIds { get; }=new[] { ApiOperations.SavePreferences.OperationId };
	}
}
