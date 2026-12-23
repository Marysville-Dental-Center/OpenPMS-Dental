// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.1 to 3.8 "Maintenance"): Database Maintenance's checks of the chart and clinical records: their fixes through the
// OpenPMS API (runClinicalMaintenanceCheck), each the program's own query, fix and maintenance log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class ClinicalMaintenance {
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(5);

		///<summary>Whether a check goes to the API: its Fix. Check and Breakdown only read, and stay the program's.</summary>
		public static bool IsRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && ClinicalCalls.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words (no patient data). patNum: one
		///patient's drawings only, for the check that takes one.</summary>
		public static string Run(string checkName,bool verbose,long patNum=0) {
			ApiOperation apiOperation=ApiOperations.RunClinicalMaintenanceCheck;
			try {
				return ClinicalCalls.GetSession().Send<RunClinicalMaintenanceCheckResponse>(new ApiCall(apiOperation) { Timeout=_timeout,
					Body=new RunClinicalMaintenanceCheckRequest { Check=checkName,Mode=nameof(DbmMode.Fix),PatNum=patNum>0 ? patNum : (long?)null,
						Verbose=verbose ? true : (bool?)null } }).Value!.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-CHART: runClinicalMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}
	}
}
