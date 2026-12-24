// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, section 5): the operations the time clock calls, which the server must list all before the area is served, its
// feature, and the maintenance checks of its tables.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.TimeClock {
	public static class TimeClockOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/clockevents";
		public const string FeatureTimeClockArea="TimeClockArea";

		///<summary>A punch is the only thing that makes a clock event (createClockEvent is not served).</summary>
		public static IReadOnlyList<string> OperationIds { get; }=new[] { ApiOperations.PunchClockEvent,ApiRowTables.Get<ClockEvent>().Get!,ApiRowTables.Get<ClockEvent>().Update!,
			ApiRowTables.Get<ClockEvent>().Delete!,ApiOperations.SetPayPeriodNote,ApiOperations.CalculateClockEventOvertime,ApiOperations.ClearClockEventCalculations,
			ApiOperations.DeleteUnusedEmployees,ApiOperations.CreatePayPeriods,ApiOperations.DeletePayPeriods,ApiOperations.CreateTimeCardRules,ApiOperations.DeleteTimeCardRules,
			ApiOperations.RunTimeCardMaintenanceCheck }
			.Concat(new[] { typeof(TimeAdjust),typeof(Employee),typeof(PayPeriod),typeof(TimeCardRule) }.SelectMany(x => ApiRowTables.Get(x).GetOperations()))
			.Select(x => x.OperationId).Distinct().ToArray();
	}

	///<summary>Database Maintenance's checks of the time clock: their fixes through runTimeCardMaintenanceCheck, each with the program's own log text.</summary>
	public static class TimeClockMaintenance {
		///<summary>Whether a check goes to the API: its Fix. Check and Breakdown only read, and stay the program's.</summary>
		public static bool IsRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && TimeClockCalls.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words.</summary>
		public static string Run(string checkName,bool verbose) {
			try {
				return TimeClockCalls.Area.GetSession().Send<TimeCardMaintenanceCheckResult>(new ApiCall(ApiOperations.RunTimeCardMaintenanceCheck) { Timeout=TimeSpan.FromMinutes(5),
					Body=new RunTimeCardMaintenanceCheckRequest { Check=checkName,Mode=nameof(DbmMode.Fix),Verbose=verbose ? true : (bool?)null } }).Value!.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-ACCT: runTimeCardMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}
	}
}
