// READS-L1 (docs/port-notes/READS-L1.md): the line about the monitoring service's client certificate in the setup windows, asked of the server beside the window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Task=System.Threading.Tasks.Task;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public static class PdmpCertificateL {
		///<summary>What to show at once: the text itself, or that it is being read; then it comes with actionShow, on the window's thread, unless isStillWanted says no (another clinic was chosen).
		///</summary>
		public static string Get(Control owner,Program program,long clinicNum,Func<bool> isStillWanted,Action<string> actionShow) {
			if(!PdmpCalls.IsOn()) {
				return GetOwn(program,clinicNum);
			}
			_=ShowLater(owner,program,clinicNum,isStillWanted,actionShow);
			return Lan.g("PDMP","Loading...");
		}

		private static string GetOwn(Program program,long clinicNum) {
			return PdmpProperty.GetCertificateStatusText(PdmpProperty.LoadBambooForSetup(program,clinicNum),DateTime.UtcNow);
		}

		private static async Task ShowLater(Control owner,Program program,long clinicNum,Func<bool> isStillWanted,Action<string> actionShow) {
			string? text=null;
			try {
				text=await Task.Run(() => PdmpCalls.GetCertificateText(program.ProgramNum,clinicNum,DateTime.UtcNow));
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-L1: the client certificate's details are not known: "+ex.ToLogLine());
			}
			if(owner.IsDisposed || !isStillWanted()) {
				return;
			}
			actionShow(text??GetOwn(program,clinicNum));//as far as this computer knows it
		}
	}
}
