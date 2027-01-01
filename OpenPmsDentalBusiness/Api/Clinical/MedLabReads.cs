// READS-EHR, part 6 (docs/port-notes/READS-EHR.md): the list of Medical Labs from listMedLabOrders, one question in place of one for the list, one for the names and one for each row that is not preliminary by its own
// status. By the switch of the area (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbMedLab=OpenPmsDentalBusiness.MedLab;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>One row of Medical Labs, whichever way it was read.</summary>
	public sealed class MedLabOrderShown {
		///<summary>Of the latest report of the row.</summary>
		public long MedLabNum { get; set; }
		///<summary>0: attached to no patient.</summary>
		public long PatNum { get; set; }
		public DateTime DateTimeReported { get; set; }
		public DateTime DateTimeEntered { get; set; }
		///<summary>"" when the laboratory sent none.</summary>
		public string Status { get; set; }="";
		public string PatientName { get; set; }="";
		public long ProvNum { get; set; }
		public string SpecimenID { get; set; }="";
		public string SpecimenIDFiller { get; set; }="";
		///<summary>Each test ordered once, in lines.</summary>
		public string Tests { get; set; }="";
		public string Clinic { get; set; }="";
	}

	///<summary>The answers throw ApiException (invalid_answer) when they cannot be used.</summary>
	public static class MedLabReads {
		///<summary>Whether this build reads the medical labs through the API, answered without the API. They belong to the chart's clinical records, as their saves do.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Clinical);
		}

		///<param name="patNum">0 for all patients.</param>
		///<param name="dateFrom">Year 1 for no limit, as dateTo.</param>
		///<param name="clinicNum">0 for the labs that belong to none; null for all that the user may see.</param>
		public static ApiListQuestion AskOrders(long patNum,bool isWithoutPatientToo,bool isWithoutPatientOnly,DateTime dateFrom,DateTime dateTo,long? clinicNum) {
			return new ApiListQuestion(ApiOperations.ListMedLabOrders,new[] { ("PatNum",patNum==0 || isWithoutPatientOnly ? null : patNum.ToString(CultureInfo.InvariantCulture)),
				("Unmatched",isWithoutPatientOnly ? "Only" : isWithoutPatientToo ? "Also" : null),("DateFrom",ToText(dateFrom)),("DateTo",ToText(dateTo)),("ClinicNums",clinicNum?.ToString(CultureInfo.InvariantCulture)) });
		}

		///<summary>The list, in the order of the API.</summary>
		public static List<MedLabOrderShown> ReadOrders(JsonObject jsonObject) {
			List<MedLabOrder> listItems;
			try {
				listItems=(jsonObject.Deserialize<MedLabOrders>(ApiJson.Options)??throw new JsonException()).Items;
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw MakeInvalid("Items");//the reason could quote a value
			}
			return listItems.DistinctBy(x => x.MedLabNum).Select(ToShown).ToList();//one that moved between two pages meanwhile
		}

		///<summary>How many specimens have reports that are attached to no patient. It waits for the answer. Throws ApiException.</summary>
		public static int CountWithoutPatient() {
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.ListMedLabOrders) { Query=new[] { KeyValuePair.Create("Unmatched","Only"),KeyValuePair.Create("Limit","0") } }).Value!;
			return jsonObject["Count"] is JsonValue jsonValue && jsonValue.TryGetValue(out int count) ? count : throw MakeInvalid("Count");
		}

		///<summary>The orders of one specimen, newest report first, for who has no number of one of them: found in the patient's list, and then read as a report. It waits for the answers. Throws ApiException.</summary>
		public static List<DbMedLab> ReadOfSpecimen(long patNum,string specimenID,string specimenIDFiller) {
			const int COUNT_PAGE=1000;
			for(int offset=0;;offset+=COUNT_PAGE) {
				JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.ListMedLabOrders) { Query=new[] {
					patNum==0 ? KeyValuePair.Create("Unmatched","Only") : KeyValuePair.Create("PatNum",patNum.ToString(CultureInfo.InvariantCulture)),
					KeyValuePair.Create("Limit",COUNT_PAGE.ToString(CultureInfo.InvariantCulture)),KeyValuePair.Create("Offset",offset.ToString(CultureInfo.InvariantCulture)) } }).Value!;
				MedLabOrderShown? medLabOrderShown=ReadOrders(jsonObject).Find(x => x.SpecimenID==specimenID && x.SpecimenIDFiller==specimenIDFiller);
				if(medLabOrderShown!=null) {
					return MedLabReportData.Read(medLabOrderShown.MedLabNum)?.MedLabs??new List<DbMedLab>();
				}
				if(jsonObject["Next"]==null) {
					return new List<DbMedLab>();
				}
			}
		}

		private static MedLabOrderShown ToShown(MedLabOrder medLabOrder) {
			string status="";
			if(medLabOrder.IsPreliminary) {
				status=MedLabs.GetStatusDescript(ResultStatus.P);
			}
			else if(medLabOrder.ResultStatus!=null) {
				status=Enum.TryParse(medLabOrder.ResultStatus,out ResultStatus resultStatus) && Enum.IsDefined(resultStatus) ? MedLabs.GetStatusDescript(resultStatus) : throw MakeInvalid("ResultStatus");
			}
			return new MedLabOrderShown { MedLabNum=medLabOrder.MedLabNum,PatNum=medLabOrder.PatNum??0,DateTimeReported=PracticeClock.FromApi(medLabOrder.DateTimeReported),
				DateTimeEntered=PracticeClock.FromApi(medLabOrder.DateTimeEntered),Status=status,ProvNum=medLabOrder.ProvNum??0,SpecimenID=medLabOrder.SpecimenID,SpecimenIDFiller=medLabOrder.SpecimenIDFiller,
				PatientName=medLabOrder.PatNum==null ? "" : new Patient { LName=medLabOrder.LName,FName=medLabOrder.FName,MiddleI=medLabOrder.MiddleI }.GetNameFLnoPref(),
				Tests=string.Join("\r\n",medLabOrder.ObsTestDescripts),Clinic=medLabOrder.ClinicNum==null ? "" : Clinics.GetClinic(medLabOrder.ClinicNum.Value)?.Description??"" };
		}

		private static string? ToText(DateTime date) => date.Year<1880 ? null : date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);

		private static ApiException MakeInvalid(string what) => ApiRowValues.MakeInvalidAnswer(ApiOperations.ListMedLabOrders.OperationId,what);
	}
}
