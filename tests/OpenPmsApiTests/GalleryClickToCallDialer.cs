// CRM-3c: a click to call dialer in a fixed state for the CRM windows' gallery and layout audit (OPMS_CRM1_CLICKTOCALL); it places nothing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsApi.Tests {
	internal sealed class GalleryClickToCallDialer:IClickToCallDialer {
		public GalleryClickToCallDialer(string state) {
			State=state=="ready" ? ClickToCallState.Ready : state=="notregistered" ? ClickToCallState.NotRegistered : ClickToCallState.Absent;
		}

		public ClickToCallState State { get; }
#pragma warning disable CS0067 //the state is fixed: never raised
		public event EventHandler? StateChanged;
#pragma warning restore CS0067

		public bool Dial(CallTarget callTarget,string sourceWindow) {
			return false;
		}
	}
}
