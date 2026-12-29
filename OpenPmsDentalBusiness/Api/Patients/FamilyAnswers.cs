// READS-S3 and READS-EDITPAT (docs/specs/api-reads.md, section 15): the family as several answers of the OpenPMS API have it (the Family module's, Edit Patient's): the members' rows, and beside them what a
// client that may not see a birth date cannot find out itself. Made into the program's rows in one place.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbFamily=OpenPmsDentalBusiness.Family;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>Family with its Members, and MemberFacts. Each method throws ApiException (invalid_answer) for what is missing or cannot be read.</summary>
	internal static class FamilyAnswers {
		public static T? ReadRow<T>(JsonNode? jsonNode,string operationId) where T:TableBase {
			return jsonNode==null ? null
				: (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),(jsonNode as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(operationId,"a row"),operationId);
		}

		public static List<T> ReadRows<T>(JsonNode? jsonNode,string operationId) where T:TableBase {
			return jsonNode==null ? new List<T>() : ((jsonNode as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(operationId,"a list"))
				.Select(x => ReadRow<T>(x,operationId)??throw ApiRowValues.MakeInvalidAnswer(operationId,"a row")).ToList();
		}

		public static T ReadPart<T>(JsonNode? jsonNode,string operationId,string what) where T:class {
			try {
				return jsonNode?.Deserialize<T>(ApiJson.Options)??throw ApiRowValues.MakeInvalidAnswer(operationId,what);//missing is not empty
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,what);//the reason could quote a value
			}
		}

		///<summary>The members in the answer's order, each with the age and the specialty that the facts tell.</summary>
		public static DbFamily ReadFamily(JsonObject jsonObject,IReadOnlyCollection<PatientMemberFacts> collectionFacts,string operationId) {
			List<DbPatient> listPatients=ReadRows<DbPatient>(jsonObject["Family"]?["Members"]??throw ApiRowValues.MakeInvalidAnswer(operationId,"Family"),operationId);
			Dictionary<long,PatientMemberFacts> dictFacts=collectionFacts.ToDictionary(x => x.PatNum);
			foreach(DbPatient patient in listPatients) {
				if(!dictFacts.TryGetValue(patient.PatNum,out PatientMemberFacts? patientMemberFacts)) {
					throw ApiRowValues.MakeInvalidAnswer(operationId,"MemberFacts");
				}
				if(patient.Birthdate.Year<1880) {//left out for a user who may not see it; the age is told all the same
					patient.AgeTold=patientMemberFacts.AgeYears;
				}
				patient.Specialty=patientMemberFacts.Specialty==null ? "" : Defs.GetName(DefCat.ClinicSpecialty,patientMemberFacts.Specialty.Value);
			}
			return new DbFamily(listPatients);
		}
	}
}
