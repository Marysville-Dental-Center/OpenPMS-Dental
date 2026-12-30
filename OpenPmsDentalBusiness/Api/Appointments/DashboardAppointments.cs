// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 10): the rows of the patient dashboard's appointments. Until AppointmentsOfPatient.ReadItems (READS-APPT) is here, which reads the same rows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbAppointment=OpenPmsDentalBusiness.Appointment;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	internal static class DashboardAppointments {
		public static List<DbAppointment> ReadItems(long patNum,JsonArray jsonArray,string operationId) {
			return jsonArray.Select(x => {
				JsonObject jsonObject=x as JsonObject??throw ApiRowValues.MakeInvalidAnswer(operationId,"Items");
				string Text(string name) => jsonObject[name]?.GetValue<string>()??"";
				long Num(string name) => SetupListsApi.GetLong(jsonObject[name]);
				string time=Text("AptDateTime");
				return new DbAppointment { AptNum=Num("AptNum"),PatNum=patNum,AptStatus=SetupListCalls.ToEnum<ApptStatus>(jsonObject["AptStatus"]?.GetValue<string>(),operationId,"AptStatus"),NextAptNum=Num("NextAptNum"),
					ProvNum=Num("ProvNum"),ClinicNum=Num("ClinicNum"),AptDateTime=time=="" ? DateTime.MinValue : PracticeClock.FromApi(DateTimeOffset.Parse(time,CultureInfo.InvariantCulture)),Pattern=Text("Pattern"),
					ProcDescript=Text("ProcDescript"),Note=Text("Note"),Op=Num("Op"),ItemOrderPlanned=(int)Num("ItemOrderPlanned") };
			}).ToList();
		}
	}
}
