// READS-ASOF (docs/port-notes/READS-ASOF.md; docs/specs/api-reads.md, section 6.1): the Manage module while its lists are read through the OpenPMS API: its employees stay when the API does not answer, and it
// says until when they are known to be right.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class ControlManage {
		private ApiShownAsOf? _shownAsOf;

		///<summary>READS-ASOF: until when the employees and their status are known to be right, for the line across the main window; null while they are read from the database.</summary>
		public ApiShownAsOf? ShownAsOf => ApiLists.IsOn() ? _shownAsOf : null;

		///<summary>A punch works without an answer, and this comes right after it: then the employees shown stay.</summary>
		private void RefreshEmployees() {
			if(!ApiLists.IsOn()) {
				Employees.RefreshCache();
				return;
			}
			try {
				Employees.RefreshCache();
				_shownAsOf=new ApiShownAsOf(DateTimeOffset.Now,isUnanswered:false);
			}
			catch(ApiException ex) {
				ApiLog.Write("Manage: the employees could not be read again: "+ex.ToLogLine());
			}
		}
	}
}
