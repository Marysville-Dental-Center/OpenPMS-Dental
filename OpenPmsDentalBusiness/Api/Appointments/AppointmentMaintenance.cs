// MA-ROUTE-APPT (docs/specs/api-appointments.md, 3.12): Database Maintenance's checks whose fixes write appointments, schedules, operatories, appointment views, lab
// cases or laboratories, through the OpenPMS API (runAppointmentsMaintenanceCheck), each the program's own query, fix and maintenance log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class AppointmentMaintenance {
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(5);

		///<summary>Whether a check goes to the API: its Fix. Check and Breakdown only read, and stay the program's.</summary>
		public static bool IsRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && AppointmentCalls.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words (no patient data).</summary>
		public static string Run(string checkName,bool verbose) {
			ApiOperation apiOperation=ApiOperations.RunAppointmentsMaintenanceCheck;
			try {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				JsonObject body=new JsonObject { ["Check"]=checkName,["Mode"]=nameof(DbmMode.Fix) };
				if(verbose) {
					body["Verbose"]=true;
				}
				JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(new object(),apiOperation,body,timeout:_timeout).Value!;
				return jsonObject["Log"] is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text??"" : throw Rows.ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Log");
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-APPT: runAppointmentsMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}
	}
}
