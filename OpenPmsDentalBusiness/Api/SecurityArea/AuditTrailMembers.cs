// READS-SETUP (docs/port-notes/READS-SETUP.md, "The lines of the Audit Trail"): what only the program knows of a save (that required fields were left out, that an eForm, the provider or a dictation asked for it)
// goes with the save, and the OpenPMS API writes the line in the Audit Trail with it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	///<summary>Whoever sends such a member writes no line of their own; whoever doesn't, does.</summary>
	public static class AuditTrailMembers {
		///<summary>Tests only: an API that doesn't know them.</summary>
		public static Func<bool>? FuncAreTakenOverride { get; set; }

		///<summary>Whether the server's version takes these members: one before it refuses the whole save because of them. Sends nothing.</summary>
		public static bool AreTaken() {
			if(FuncAreTakenOverride!=null) {
				return FuncAreTakenOverride();
			}
			if(ApiRouting.FuncIsRoutedOverride!=null) {
				return true;
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			return systemCapabilities!=null && ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.GetTreatPlanModule.OperationId });//came with the same version
		}
	}
}
