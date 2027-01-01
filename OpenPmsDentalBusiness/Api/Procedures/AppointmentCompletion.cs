// MA-ROUTE-PROC (docs/specs/api-procedures.md, 5.3): an appointment set complete through the OpenPMS API (completeAppointment), one operation for the Appointments
// module and the Chart: the appointment, its procedures with the per visit ones, estimates, default notes, encounters, recalls, sales tax, the family's aging and
// the log. The HL7 message and the automation stay the program's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class AppointmentCompletion {
		///<summary>Completes the appointment, which is then as it is stored. One that the schedule drew has its version (ETagShown), and is read before the save only when it was changed since. isChangingCompletedProviders: its procedures already complete take its provider, as the user has
		///answered (ProcedureL.DoRemoveCompletedProcs). Returns what the API left undone, in words. Throws ApiPreconditionFailedException when the appointment is
		///not any more as the caller has it.</summary>
		public static List<string> Complete(Appointment appointment,bool isChangingCompletedProviders) {
			Dictionary<string,long> dictPath=ProcedureCalls.Path("AptNum",appointment.AptNum);
			//ProcedureETags goes into this request too, once the API says that it takes them (LOST-CHANGES.md, "Left").
			JsonObject jsonObjectAnswer=ProcedureCalls.Save<JsonObject>(appointment,ApiOperations.CompleteAppointment,
				ProcedureCalls.ToBody(new CompleteAppointmentRequest { ChangeCompletedProviders=isChangingCompletedProviders }),null,dictPath,
				() => ReadETag(appointment,dictPath),eTagShown:appointment.ETagShown).Value!;
			string operationId=ApiOperations.CompleteAppointment.OperationId;
			if(!(jsonObjectAnswer["Appointment"] is JsonObject jsonObjectAppointment)) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"Appointment");
			}
			AppointmentsArea.AppointmentSaves.TakeStored(appointment,jsonObjectAppointment,operationId);
			ProcedureSaves.RefreshMultiVisits();
			foreach(JsonNode? jsonNode in jsonObjectAnswer["ProcNumsCompleted"] as JsonArray??new JsonArray()) {
				InventoryTracking.NotifyProcSetComplete(SetupListsApi.GetLong(jsonNode));//Materials used and the attachments prompt
			}
			List<string> listWarnings=new List<string>();
			foreach(JsonNode? jsonNode in jsonObjectAnswer["Warnings"] as JsonArray??new JsonArray()) {
				if(jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out string? warning) && !string.IsNullOrEmpty(warning)) {
					listWarnings.Add(warning!);
				}
			}
			return listWarnings;
		}

		private static string ReadETag(Appointment appointment,Dictionary<string,long> dictPath) {
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetAppointment) { PathValues=dictPath });
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAppointment.OperationId,"its ETag");
			}
			JsonObject jsonObject=apiResponse.Value!;
			//What the completion follows: the status, the time and the providers its procedures take.
			DateTime? dateTime=DateTimeOffset.TryParse((string?)jsonObject["AptDateTime"],CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTimeOffset dateTimeOffset)
				? PracticeClock.FromApi(dateTimeOffset) : (DateTime?)null;
			if((string?)jsonObject["AptStatus"]!=appointment.AptStatus.ToString() || (dateTime??DateTime.MinValue)!=ToWholeSeconds(appointment.AptDateTime)
				|| SetupListsApi.GetLong(jsonObject["ProvNum"])!=appointment.ProvNum || SetupListsApi.GetLong(jsonObject["ProvHyg"])!=appointment.ProvHyg
				|| SetupListsApi.GetLong(jsonObject["ClinicNum"])!=appointment.ClinicNum)
			{
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.CompleteAppointment,"appointment");
			}
			ThrowIfProceduresChanged(appointment.ProcDescript,(string?)jsonObject["ProcDescript"]);
			return apiResponse.ETag;
		}

		///<summary>The API completes, and charges, the procedures that are stored on the appointment. Throws ApiPreconditionFailedException when they are others than the screen shows, by the appointment's description of
		///them (each one's tooth and short name): the user looks at them first.</summary>
		public static void ThrowIfProceduresChanged(string? procDescriptShown,string? procDescriptStored) {
			procDescriptShown=procDescriptShown??"";
			procDescriptStored=procDescriptStored??"";
			if(procDescriptShown==procDescriptStored) {
				return;
			}
			string GetText(string procDescript) => procDescript=="" ? Lans.g("Appointments","none") : procDescript;
			ApiPreconditionFailedException apiPreconditionFailedException=ApiPreconditionFailedException.WithMessage(ApiOperations.CompleteAppointment.OperationId,"changed_elsewhere","",
				Lans.g("Appointments","The procedures of this appointment were changed in another window or on another computer, so it was not set complete.")
				+"\r\n\r\n"+Lans.g("Appointments","This screen showed:")+" "+GetText(procDescriptShown)+"\r\n"+Lans.g("Appointments","The appointment has now:")+" "+GetText(procDescriptStored)
				+"\r\n\r\n"+Lans.g("Appointments","Please look at it, and set it complete again."));
			ApiLog.Write(apiPreconditionFailedException.ToLogLine());
			throw apiPreconditionFailedException;
		}

		private static DateTime ToWholeSeconds(DateTime dateTime) {
			return dateTime.Year<1880 ? DateTime.MinValue : dateTime.AddTicks(-(dateTime.Ticks%TimeSpan.TicksPerSecond));
		}
	}
}
