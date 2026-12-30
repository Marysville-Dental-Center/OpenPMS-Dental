// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 13): a patient's races and ethnicities, each with its name, for the summary of care and other documents.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class PatientRaceReads {
		//FALLBACK until PatientRace's rows are in the generated client: the operation written by hand.
		//NOT TO BE SWITCHED ON before its rows have the names (Description, HeirarchicalCode, IsEthnicity) and somebody with the Chart alone may read it: until then the answer is refused as incomplete, never read as "no race".
		public static ApiOperation ListPatientRaces { get; }=new ApiOperation("listPatientRaces","GET","/patientraces","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
			permission:"FamilyModule,ChartModule",typeRequest:null,typeResponse:typeof(JsonObject));

		///<summary>By their numbers. Throws ApiException.</summary>
		public static List<PatientRace> Read(long patNum) {
			if(patNum<=0) {
				return new List<PatientRace>();
			}
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ListPatientRaces) { Query=new List<KeyValuePair<string,string>> { KeyValuePair.Create(nameof(PatientRace.PatNum),patNum.ToString()),
				KeyValuePair.Create("Limit","1000") } }).Value!;//no patient has as many
			JsonArray jsonArray=jsonObject["Items"] as JsonArray??throw ApiRowValues.MakeInvalidAnswer(ListPatientRaces.OperationId,"Items");
			return jsonArray.Select(x => {
				JsonObject jsonObjectRace=x as JsonObject??throw ApiRowValues.MakeInvalidAnswer(ListPatientRaces.OperationId,"Items");
				string Text(string name) => jsonObjectRace[name] is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text??"" : throw ApiRowValues.MakeInvalidAnswer(ListPatientRaces.OperationId,name);
				bool isEthnicity=jsonObjectRace[nameof(PatientRace.IsEthnicity)] is JsonValue jsonValueEthnicity && jsonValueEthnicity.TryGetValue(out bool isOn) ? isOn
					: throw ApiRowValues.MakeInvalidAnswer(ListPatientRaces.OperationId,nameof(PatientRace.IsEthnicity));
				PatientRace patientRace=new PatientRace(patNum,Text(nameof(PatientRace.CdcrecCode))) { PatientRaceNum=SetupListsApi.GetLong(jsonObjectRace[nameof(PatientRace.PatientRaceNum)]) };
				//Both texts are there and empty for the program's own three codes (declined, multiracial), whose words SetNames has, and for a code that the practice's list lacks. Left out is not empty.
				PatientRaces.SetNames(patientRace,Text(nameof(PatientRace.Description)),isEthnicity,Text(nameof(PatientRace.HeirarchicalCode)));
				return patientRace;
			}).OrderBy(x => x.PatientRaceNum).ToList();
		}
	}
}
