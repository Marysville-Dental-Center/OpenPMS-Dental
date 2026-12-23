// Database Maintenance's checks of procedures, group notes and procedure codes (docs/specs/api-procedures.md, 7.1): their fixes through the OpenPMS API
// (runProceduresMaintenanceCheck), each the program's own query, fix and maintenance log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class ProcedureMaintenance {
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(5);

		///<summary>Whether a check goes to the API: its Fix. Check and Breakdown only read, and stay the program's.</summary>
		public static bool IsRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && ProceduresArea.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words (no patient data). patNum: one
		///patient's procedures only, for the two checks that take one.</summary>
		public static string Run(string checkName,bool verbose,long patNum=0) {
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				return ProcedureCalls.Send<ProceduresMaintenanceCheckResult>(new ApiCall(ApiOperations.RunProceduresMaintenanceCheck) { Timeout=_timeout,
					Body=new RunProceduresMaintenanceCheckRequest { Check=checkName,Mode=nameof(DbmMode.Fix),PatNum=patNum>0 ? patNum : (long?)null,
						Verbose=verbose ? true : (bool?)null } }).Value!.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-PROC: runProceduresMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}
	}
}
