// MA-ROUTE-APPT (docs/specs/api-appointments.md, 3.12): Database Maintenance's checks whose fixes write appointments, schedules, operatories, appointment views, lab
// cases or laboratories, through the OpenPMS API (runAppointmentsMaintenanceCheck), each the program's own query, fix and maintenance log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class AppointmentMaintenance {
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(5);
		private static readonly Regex _regexRemoved=new Regex(@"^Removed ProvNum (\d+) from Appointment Views: ([\d, ]+)",RegexOptions.Multiline);
		private static readonly Regex _regexDeleted=new Regex(@"^(Appointment Views deleted for having no remaining items: )([\d, ]+)",RegexOptions.Multiline);

		///<summary>Whether a check goes to the API: its Fix. Check and Breakdown only read, and stay the program's.</summary>
		public static bool IsRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && AppointmentCalls.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words (no patient data).</summary>
		public static string Run(string checkName,bool verbose) {
			ApiOperation apiOperation=AppointmentOperations.RunAppointmentsMaintenanceCheck;
			try {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				JsonObject body=new JsonObject { ["Check"]=checkName,["Mode"]=nameof(DbmMode.Fix) };
				if(verbose) {
					body["Verbose"]=true;
				}
				JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(new object(),apiOperation,body,timeout:_timeout).Value!;
				string log=jsonObject["Log"] is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text??"" : throw Rows.ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Log");
				return checkName==nameof(DatabaseMaintenances.ProviderHiddenOnAppointmentView)
					? NameViews(log,Providers.GetFormalName,x => ApptViews.GetApptView(x)?.Description??"") : log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-APPT: runAppointmentsMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}

		///<summary>The log of ProviderHiddenOnAppointmentView names the providers and views, as the program's does: the API's has their numbers. The views deleted are still in
		///this computer's list.</summary>
		public static string NameViews(string log,Func<long,string> funcGetProvider,Func<long,string> funcGetView) {
			string GetViews(string numbers) {
				return string.Join(", ",numbers.Split(',').Select(x => long.Parse(x.Trim(),CultureInfo.InvariantCulture)).Select(x => {
					string name=funcGetView(x);
					return name=="" ? x.ToString(CultureInfo.InvariantCulture) : name;
				}).Distinct());
			}
			log=_regexRemoved.Replace(log,x => "Removed '"+funcGetProvider(long.Parse(x.Groups[1].Value,CultureInfo.InvariantCulture))+"' from Appointment Views: "+GetViews(x.Groups[2].Value));
			return _regexDeleted.Replace(log,x => x.Groups[1].Value+GetViews(x.Groups[2].Value));
		}
	}
}
