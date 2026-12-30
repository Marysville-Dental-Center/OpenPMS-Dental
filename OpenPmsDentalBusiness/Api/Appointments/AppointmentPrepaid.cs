// READS-APPT (docs/port-notes/READS-APPT.md, part 7 f): what was prepaid for the procedures of an appointment, for the window of a broken appointment's procedure.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class AppointmentPrepaid {
		///<summary>As BrokenApptPrepayments.GetTotal of the appointment's procedures. The part of getAppointmentEdit that is left out unless it is asked for, and nothing else of what may be left out.</summary>
		public static double Read(long aptNum) {
			ApiOperation apiOperation=ApiOperations.GetAppointmentEdit;
			JsonObject jsonObject=AppointmentCalls.Send<JsonObject>(new ApiCall(apiOperation) { PathValues=AppointmentCalls.Path("AptNum",aptNum),
				Query=new[] { new KeyValuePair<string,string>("Parts","Prepaid") } }).Value!;
			return jsonObject["PrepaidAmount"] is JsonValue jsonValue && jsonValue.GetValueKind()==JsonValueKind.Number ? (double)jsonValue.GetValue<decimal>()
				: throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"PrepaidAmount");
		}
	}
}
