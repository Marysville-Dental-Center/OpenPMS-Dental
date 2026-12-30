// PLAIN-READS (docs/port-notes/PLAIN-READS.md, "The members of an enrollment file"): which patients the members of an 834 file are, asked of the OpenPMS API for the whole file at once (searchPatients, Members) in
// place of reading every patient. It answers numbers alone, so a user who may not see birth dates finds the same patients.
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
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class MemberMatches {
		///<summary>The most members of one question that asks for nothing else.</summary>
		public const int MEMBERS_MAX=1000;

		///<summary>Tests only: whether the API can be asked.</summary>
		public static Func<bool>? FuncIsServedOverride { get; set; }

		///<summary>FALLBACK until searchPatients.Members: false, and the import reads every patient (Patients.GetAllPatsFor834Imports).</summary>
		private static bool IsServed => FuncIsServedOverride?.Invoke()??false;

		public static bool IsOn() {
			return IsServed && FamilyRows.IsOn();
		}

		///<summary>A row for each patient that one of these members can be, sorted, with the member's own name and birth date, so that the import finds it by them. The API's rule is the import's own: the last name, the
		///first name and the birth date, capitals and blanks at the ends ignored; nobody without all three; never a deleted patient, and an archived or deceased one only when nobody else matches.</summary>
		public static List<PatientFor834Import> Find(IEnumerable<DbPatient> enumerableMembers) {
			List<DbPatient> listMembers=enumerableMembers.Where(x => !string.IsNullOrWhiteSpace(x.LName) && !string.IsNullOrWhiteSpace(x.FName) && x.Birthdate.Year>=1880)
				.GroupBy(x => (x.LName.Trim().ToLower(),x.FName.Trim().ToLower(),x.Birthdate.Date)).Select(x => x.First()).ToList();
			List<PatientFor834Import> listPatients=new List<PatientFor834Import>();
			for(int i=0;i<listMembers.Count;i+=MEMBERS_MAX) {
				List<DbPatient> listAsked=listMembers.Skip(i).Take(MEMBERS_MAX).ToList();
				List<List<long>> listMatches=Ask(listAsked);
				listPatients.AddRange(listAsked.SelectMany((x,index) => listMatches[index].Select(y => new PatientFor834Import { PatNum=y,LName=x.LName,FName=x.FName,Birthdate=x.Birthdate,PatStatus=PatientStatus.Patient })));
			}
			listPatients.Sort();
			return listPatients;
		}

		///<summary>For the import, some time after the preview: whoever of these members had no match is asked for once more, and a patient who was added since is put into the list, which stays sorted.</summary>
		public static void AddNewOnes(IEnumerable<DbPatient> enumerableMembers,List<PatientFor834Import> listPatients) {
			List<PatientFor834Import> listFound=Find(enumerableMembers.Where(x => x.PatNum==0 && PatientFor834Import.GetPatientLimitedsByNameAndBirthday(x,listPatients).Count==0));
			if(listFound.Count==0) {
				return;
			}
			listPatients.AddRange(listFound);
			listPatients.Sort();
		}

		///<summary>The patients' numbers of each, in the same order. Names and birth dates stand in the body, never in a URL.</summary>
		private static List<List<long>> Ask(List<DbPatient> listMembers) {
			JsonObject body=new JsonObject { ["Members"]=new JsonArray(listMembers.Select(x => (JsonNode?)new JsonObject { ["LName"]=x.LName,["FName"]=x.FName,
				["Birthdate"]=x.Birthdate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) }).ToArray()) };
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.SearchPatients) { Body=body }).Value!;
			List<List<long>> listMatches;
			try {
				listMatches=jsonObject["Matches"]!.AsArray().Select(x => x!["PatNums"]!.AsArray().Select(y => (long)y!).ToList()).ToList();
			}
			catch(Exception ex) when(ex is NullReferenceException || ex is InvalidOperationException || ex is FormatException || ex is JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SearchPatients.OperationId,"Matches");//an API that does not know the question answers something else, never "nobody"
			}
			if(listMatches.Count!=listMembers.Count) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SearchPatients.OperationId,"Matches");
			}
			return listMatches;
		}
	}
}
