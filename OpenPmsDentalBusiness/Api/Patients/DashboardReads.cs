// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 10): what the patient dashboard shows with one layout, in one answer of the OpenPMS API. The layout decides which parts there are, and the answer
// names them (Parts); events are judged by them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbTreatPlan=OpenPmsDentalBusiness.TreatPlan;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public sealed class DashboardQuestion:IApiScreenAsked,IEquatable<DashboardQuestion> {
		public long PatNum { get; }
		public long SheetDefNum { get; }
		///<summary>The one that the user works in, for the words of the layout that name it.</summary>
		public long ClinicNum { get; }

		public DashboardQuestion(long patNum,long sheetDefNum,long clinicNum) {
			PatNum=patNum;
			SheetDefNum=sheetDefNum;
			ClinicNum=clinicNum;
		}

		public ApiCall MakeCall() {
			string ToText(long number) => number.ToString(CultureInfo.InvariantCulture);
			return new ApiCall(ApiOperations.GetPatientDashboard) { PathValues=new Dictionary<string,long> { [nameof(PatNum)]=PatNum },
				Query=new[] { KeyValuePair.Create(nameof(SheetDefNum),ToText(SheetDefNum)),KeyValuePair.Create(nameof(ClinicNum),ToText(ClinicNum)) } };
		}

		///<summary>No save brings it: the module beside it is what a save brings.</summary>
		public ApiNamedScreen? ToNamed() {
			return null;
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest(new[] { nameof(SheetDefNum),nameof(ClinicNum) });
		}

		public bool Equals(DashboardQuestion? other) {
			return other!=null && PatNum==other.PatNum && SheetDefNum==other.SheetDefNum && ClinicNum==other.ClinicNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as DashboardQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(PatNum,SheetDefNum,ClinicNum);
		}
	}

	public static class DashboardReads {
		private const string TEXTS="Texts";
		private const string PICTURES="Pictures";
		private const string APPOINTMENTS="Appointments";
		private const string TOOTH_CHART="ToothChart";
		private const string COVERAGES="Coverages";
		private static readonly ApiOperation _apiOperation=ApiOperations.GetPatientDashboard;

		///<summary>Whether this build reads it through the API, answered without the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Patients);
		}

		///<summary>Whether a dashboard that could not be opened at sign-in stays closed at the next ones too. Not when the OpenPMS API did not answer or refused: that says nothing of the dashboard.</summary>
		public static bool IsToStayClosed(Exception exception) {
			for(Exception? ex=exception;ex!=null;ex=ex.InnerException) {
				if(ex is ApiException) {
					return false;
				}
			}
			return true;
		}

		///<summary>Off the window's thread. Throws ApiException for an answer that cannot be used: a part that Parts names and that is not there is not taken for one with nothing in it.</summary>
		public static DashboardFacts Read(DashboardQuestion dashboardQuestion,JsonObject jsonObject) {
			ApiException Invalid(string name) => ApiRowValues.MakeInvalidAnswer(_apiOperation.OperationId,name);
			IReadOnlyCollection<string> parts=ApiCovers.ReadParts(_apiOperation,jsonObject)??throw Invalid("Parts");
			JsonArray GetArray(string name) => jsonObject[name] as JsonArray??throw Invalid(name);
			if(SetupListsApi.GetLong(jsonObject["PatNum"])!=dashboardQuestion.PatNum || SetupListsApi.GetLong(jsonObject["SheetDefNum"])!=dashboardQuestion.SheetDefNum) {
				throw Invalid("PatNum");
			}
			DashboardFacts dashboardFacts=new DashboardFacts { PictureAccess=ImageAccess.OfDashboard(dashboardQuestion.SheetDefNum,dashboardQuestion.PatNum),
				Patient=new DbPatient { PatNum=dashboardQuestion.PatNum,PatStatus=SetupListCalls.ToEnum<PatientStatus>(jsonObject["PatStatus"]?.GetValue<string>(),_apiOperation.OperationId,"PatStatus"),
					PriProv=SetupListsApi.GetLong(jsonObject["PriProv"]) } };
			Dictionary<long,T> ReadFields<T>(string name,string nameValue,Func<JsonNode?,T> func) {
				Dictionary<long,T> dictFields=new Dictionary<long,T>();
				foreach(JsonNode? jsonNode in GetArray(name)) {
					if(!(jsonNode is JsonObject jsonObjectField) || !jsonObjectField.TryGetPropertyValue(nameValue,out JsonNode? jsonNodeValue)) {
						throw Invalid(name);
					}
					dictFields[SetupListsApi.GetLong(jsonObjectField["SheetFieldDefNum"])]=func(jsonNodeValue);
				}
				return dictFields;
			}
			try {
				dashboardFacts.DictTexts=!parts.Contains(TEXTS) ? new Dictionary<long,string>() : ReadFields(TEXTS,"FieldValue",x => x?.GetValue<string>()??"");
				if(parts.Contains(PICTURES)) {
					dashboardFacts.DictPictures=ReadFields<DbDocument?>(PICTURES,"Picture",x => FamilyModuleData.MakePicture(x?.Deserialize<ApiDocument>(ApiJson.Options)));
				}
				if(parts.Contains(APPOINTMENTS)) {
					List<DbAppointment> listAppointments=AppointmentsArea.AppointmentsOfPatient.ReadItems(dashboardQuestion.PatNum,GetArray(APPOINTMENTS),_apiOperation.OperationId);
					dashboardFacts.ListApptOthers=listAppointments.ConvertAll(x => new ApptOther(x));
					dashboardFacts.ListPlannedAppts=listAppointments.FindAll(x => x.AptStatus==ApptStatus.Planned);
				}
				if(parts.Contains(COVERAGES)) {
					dashboardFacts.ListCoverages=TreatPlanModuleData.MakeCoverages(GetArray(COVERAGES).Deserialize<List<PatPlanBenefitsLeft>>(ApiJson.Options)!);
				}
				if(parts.Contains(TOOTH_CHART)) {
					JsonNode jsonNodeToothChart=jsonObject[TOOTH_CHART]??throw Invalid(TOOTH_CHART);
					dashboardFacts.ToothChart=TreatPlanModuleData.MakeToothChart(dashboardQuestion.PatNum,jsonNodeToothChart.Deserialize<ToothChartDrawn>(ApiJson.Options)!,jsonNodeToothChart);
					dashboardFacts.TreatPlanActive=(jsonObject["HasActivePlan"]??throw Invalid("HasActivePlan")).GetValue<bool>() ? new DbTreatPlan() : null;
					dashboardFacts.ListApptsToday=GetArray("ProvNumsToday").Select(x => new DbAppointment { PatNum=dashboardQuestion.PatNum,AptDateTime=DateTime.Today,ProvNum=SetupListsApi.GetLong(x) }).ToList();
				}
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw Invalid("a part");//the reason could quote a value
			}
			return dashboardFacts;
		}
	}
}
