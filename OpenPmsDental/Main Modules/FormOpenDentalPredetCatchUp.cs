// PREDET-CATCHUP (docs/specs/catch-up-program.md, section 4; owner, 2026-12-13: "At next sign-in (Recommended)"): at each sign-in, on a thread of its
// own, the deferred predeterminations a closed program left waiting are made and sent once (PredetL.RunCatchUp: the OpenPMS API's list of what is
// due across patients, one computer at a time through the lease in forksetting). The Treatment Plan module's per-patient catch-up and its run on
// module close or patient change are unchanged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>Starts the catch-up of this sign-in: one run on a worker thread (never the UI thread). Nothing when this computer has no API address
		///or no one is signed in. Stopped with the other threads at log off (it also stops between patients once the user signed out).</summary>
		private void BeginPredetCatchUpThread() {
			if(ApiConnection.GetAddress()==null || Security.CurUser==null || IsThreadAlreadyRunning(FormODThreadNames.PredetCatchUp)) {
				return;
			}
			ODThread odThread=new ODThread((o) => {
				PredetL.RunCatchUp();
			});
			odThread.AddExceptionHandler((ex) => ApiLog.Write("PREDET: the catch-up at sign-in failed: "+ex.GetType().Name));
			odThread.GroupName=FormODThreadNames.PredetCatchUp.GetDescription();
			odThread.Name=FormODThreadNames.PredetCatchUp.GetDescription();
			odThread.Start(true);
		}
	}
}
