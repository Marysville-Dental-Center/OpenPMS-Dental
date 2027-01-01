// Stops and starts the kit's service in the middle of an action: for a run that asks for it, on a kit that nobody else uses.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	public static class ServiceSwitch {
		///<summary>A command that takes "stop" or "start" and comes back when that is done. Without it the actions that need it are not in the lists.</summary>
		public const string VARIABLE="OPMS_API_TRIAL_SERVICE_COMMAND";

		public static bool IsThere => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(VARIABLE));

		///<summary>Only the routed side has a service.</summary>
		public static void Turn(string what) {
			if(!ApiRouting.IsRouted(ApiArea.Email) && !ApiRouting.IsRouted(ApiArea.Claims)) {
				return;
			}
			using Process process=Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable(VARIABLE)!,what) { UseShellExecute=false,CreateNoWindow=true })!;
			if(!process.WaitForExit(90000) || process.ExitCode!=0) {
				throw new InvalidOperationException("The service: "+what+" did not work.");
			}
		}
	}
}
