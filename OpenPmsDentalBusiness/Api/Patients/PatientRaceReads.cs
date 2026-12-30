// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 13): a patient's races and ethnicities, each with its name, for the summary of care and other documents.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class PatientRaceReads {
		///<summary>By their numbers. Throws ApiException.</summary>
		public static List<PatientRace> Read(long patNum) {
			if(patNum<=0) {
				return new List<PatientRace>();
			}
			PatientRaceList patientRaceList=SetupListCalls.Send<PatientRaceList>(new ApiCall(ApiOperations.ListPatientRaces) { Query=new List<KeyValuePair<string,string>> {
				KeyValuePair.Create(nameof(PatientRace.PatNum),patNum.ToString()),KeyValuePair.Create("Limit","1000") } }).Value!;//no patient has as many
			return patientRaceList.Items.Select(x => {
				PatientRace patientRace=new PatientRace(patNum,Told(x.CdcrecCode,nameof(x.CdcrecCode))) { PatientRaceNum=x.PatientRaceNum??throw ApiRowValues.MakeInvalidAnswer(OperationId,nameof(x.PatientRaceNum)) };
				//Both texts are there and empty for the program's own three codes (declined, multiracial), whose words SetNames has, and for a code that the practice's list lacks. Left out is not empty.
				PatientRaces.SetNames(patientRace,Told(x.Description,nameof(x.Description)),x.IsEthnicity??throw ApiRowValues.MakeInvalidAnswer(OperationId,nameof(x.IsEthnicity)),
					Told(x.HeirarchicalCode,nameof(x.HeirarchicalCode)));
				return patientRace;
			}).OrderBy(x => x.PatientRaceNum).ToList();
		}

		private static string OperationId => ApiOperations.ListPatientRaces.OperationId;

		private static string Told(string? text,string name) {
			return text??throw ApiRowValues.MakeInvalidAnswer(OperationId,name);
		}
	}
}
