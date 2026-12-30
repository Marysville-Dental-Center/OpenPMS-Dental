// READS-APPT (docs/port-notes/READS-APPT.md, part 7 c): the lab cases of an appointment and those of a patient that can be attached to one, read through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>getLabCaseEdit's answer.</summary>
	public sealed class LabCaseWindow {
		public LabCase LabCase { get; }
		public List<LabCaseProduct> ListLabCaseProducts { get; }
		public LabCaseStored Stored { get; }=new LabCaseStored();
		///<summary>With the names alone; null when the patient is gone.</summary>
		public Patient? Patient { get; }
		///<summary>With the number, the status, the time and the procedures' names alone; null for none, and for one that is gone.</summary>
		public Appointment? Appointment { get; }
		public Appointment? AppointmentPlanned { get; }
		///<summary>0: none.</summary>
		public long LabSlipSheetNum { get; }

		internal LabCaseWindow(JsonObject jsonObject,string operationId) {
			ApiException Invalid(string name) => ApiRowValues.MakeInvalidAnswer(operationId,name);
			JsonObject jsonObjectCase=jsonObject["LabCase"] as JsonObject??throw Invalid("LabCase");
			string eTag=(string?)jsonObjectCase["ETag"]??"";
			if(eTag=="" || !(jsonObjectCase["Products"] is JsonArray jsonArrayProducts)) {
				throw Invalid("LabCase");
			}
			LabCase=(LabCase)ApiRowValues.FromRead(ApiRowTables.Get<LabCase>(),jsonObjectCase,operationId);
			ListLabCaseProducts=jsonArrayProducts.Select(x => (LabCaseProduct)ApiRowValues.FromRead(ApiRowTables.Get<LabCaseProduct>(),x as JsonObject??throw Invalid("Products"),operationId)).ToList();
			Stored.Take(jsonObjectCase,eTag);
			if(jsonObject["Patient"] is JsonObject jsonObjectPatient) {
				string Text(string name) => (string?)jsonObjectPatient[name]??"";
				Patient=new Patient { PatNum=SetupListsApi.GetLong(jsonObjectPatient["PatNum"]),LName=Text("LName"),FName=Text("FName"),MiddleI=Text("MiddleI"),Preferred=Text("Preferred") };
			}
			Appointment? ToAppointment(string name) {
				if(!(jsonObject[name] is JsonObject jsonObjectAppointment)) {
					return null;
				}
				return new Appointment { AptNum=SetupListsApi.GetLong(jsonObjectAppointment["AptNum"]),ProcDescript=(string?)jsonObjectAppointment["ProcDescript"]??"",
					AptStatus=SetupListCalls.ToEnum<ApptStatus>((string?)jsonObjectAppointment["AptStatus"],operationId,"AptStatus"),
					AptDateTime=PracticeClock.FromApi(jsonObjectAppointment["AptDateTime"]?.GetValue<DateTimeOffset>()) };
			}
			Appointment=ToAppointment("Appointment");
			AppointmentPlanned=ToAppointment("PlannedAppointment");
			LabSlipSheetNum=SetupListsApi.GetLong(jsonObject["LabSlipSheetNum"]);
		}
	}

	///<summary>What LabCases reads through the API; each has the rows of its method there, in the order of LabCaseNum.</summary>
	public static class LabCaseReads {
		///<summary>What Edit Lab Case shows of a stored lab case, in one answer; null when it is gone.</summary>
		public static LabCaseWindow? GetWindow(long labCaseNum) {
			ApiOperation apiOperation=ApiOperations.GetLabCaseEdit;
			ApiResponse<JsonObject> apiResponse;
			try {
				apiResponse=AppointmentCalls.Send<JsonObject>(new ApiCall(apiOperation) { PathValues=AppointmentCalls.Path("LabCaseNum",labCaseNum) });
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
			return new LabCaseWindow(apiResponse.Value!,apiOperation.OperationId);
		}

		///<summary>The appointment that a new lab case is for; null when it is gone.</summary>
		public static Appointment? GetAppointment(long aptNum) {
			return aptNum==0 ? null : ApiRows.Get<Appointment>(aptNum);
		}

		internal static List<LabCase> GetForApt(long aptNum) {
			return ApiRows.List<LabCase>(new LabCasesShownFilter { AptNum=aptNum });
		}

		internal static List<LabCase> GetForAppointment(Appointment appointment) {
			return appointment.AptStatus==ApptStatus.Planned ? GetForPlanned(appointment.AptNum) : GetForApt(appointment.AptNum);
		}

		internal static List<LabCase> GetForPlanned(long aptNum) {
			return ApiRows.List<LabCase>(new LabCasesShownFilter { PlannedAptNum=aptNum });
		}

		///<summary>Those on no appointment; isPlanned: on no planned one either.</summary>
		internal static List<LabCase> GetForPat(long patNum,bool isPlanned) {
			if(patNum<=0) {
				return new List<LabCase>();//nobody's, and the API takes no such number
			}
			return ApiRows.List<LabCase>(new LabCasesShownFilter { PatNum=patNum,AptNum=0,PlannedAptNum=isPlanned ? 0 : (long?)null });
		}

		///<summary>The generated filter of lab cases has AptNum alone: it leaves out what no index of the database serves. The list takes these too, and a patient has few lab cases.</summary>
		private sealed class LabCasesShownFilter:ApiRowFilter<LabCase> {
			public long? PatNum { get; set; }
			public long? AptNum { get; set; }
			public long? PlannedAptNum { get; set; }

			public override void Fill(ApiRowQuery apiRowQuery) {
				apiRowQuery.Add(nameof(PatNum),PatNum,minimum:1);
				apiRowQuery.Add(nameof(AptNum),AptNum);
				apiRowQuery.Add(nameof(PlannedAptNum),PlannedAptNum);
			}
		}
	}
}
