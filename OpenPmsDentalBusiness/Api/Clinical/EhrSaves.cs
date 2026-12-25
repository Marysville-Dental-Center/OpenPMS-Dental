// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.9, 4.12 and 4.13): the saves of a patient's EHR records that are more than one row: a vaccine with its observations,
// the scan of an amendment, and the encounters made from completed procedures. The other tables are plain rows (HealthSaves.SaveRow, Rows.ApiRows).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class EhrSaves {
		private const string WHAT_VACCINE="vaccine";

		#region Vaccines
		///<summary>A vaccine with its observations, as it is stored now, for the window that edits it. eTag: what its save takes.</summary>
		public static VaccinePat GetVaccine(long vaccinePatNum,out List<VaccineObs> listVaccineObses,out string eTag) {
			ApiOperation apiOperation=ApiOperations.GetVaccinePatWhole;
			ApiResponse<JsonObject> apiResponse=ClinicalCalls.Read<JsonObject>(apiOperation,ClinicalCalls.Path("VaccinePatNum",vaccinePatNum));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			VaccinePat vaccinePat=ClinicalCalls.ToRow<VaccinePat>(apiResponse.Value!,apiOperation);
			listVaccineObses=ClinicalCalls.ToRows<VaccineObs>(apiResponse.Value!["Observations"],apiOperation,"Observations");
			eTag=apiResponse.ETag;
			return vaccinePat;
		}

		///<summary>Save of the vaccine's window. listGroups: for each observation the one that names its group, which can be itself. eTag: of GetVaccine, "" for a new vaccine, which
		///is entered by the signed-in user. The new keys are put into the rows.</summary>
		public static void SaveVaccine(VaccinePat vaccinePat,List<VaccineObs> listVaccineObses,List<VaccineObs> listGroups,string eTag) {
			ApiOperation apiOperation=ApiOperations.SaveVaccinePat;
			bool isNew=eTag=="";
			ApiRowTable apiRowTable=ApiRowTables.Get<VaccinePat>();
			JsonObject jsonObjectBody=PatientCalls.ToBody(apiRowTable,vaccinePat,apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(isNew ? ApiRowUse.Create : ApiRowUse.Update)));
			jsonObjectBody["VaccinePatNum"]=ClinicalCalls.ToKey(vaccinePat.VaccinePatNum);
			ApiRowTable apiRowTableObs=ApiRowTables.Get<VaccineObs>();
			JsonArray jsonArray=new JsonArray();
			for(int i=0;i<listVaccineObses.Count;i++) {
				JsonObject jsonObjectObs=PatientCalls.ToBody(apiRowTableObs,listVaccineObses[i],apiRowTableObs.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create)
					&& x.Column.Name!="VaccinePatNum" && x.Column.Name!="VaccineObsNumGroup"));
				jsonObjectObs["VaccineObsNum"]=ClinicalCalls.ToKey(listVaccineObses[i].VaccineObsNum);
				jsonObjectObs["Group"]=listVaccineObses.IndexOf(listGroups[i]);
				jsonArray.Add((JsonNode)jsonObjectObs);
			}
			jsonObjectBody["Observations"]=jsonArray;
			JsonObject jsonObjectAnswer=ClinicalCalls.Save<JsonObject>(vaccinePat,apiOperation,jsonObjectBody,funcReadETag:() => eTag,isCreating:isNew,what:WHAT_VACCINE).Value!;
			vaccinePat.VaccinePatNum=ClinicalCalls.ToRow<VaccinePat>(jsonObjectAnswer,apiOperation).VaccinePatNum;
		}
		#endregion Vaccines

		#region The scan of an amendment
		///<summary>Stores the scan of an amendment in place of the one it has. extension: with its dot. Returns the amendment as stored.</summary>
		public static EhrAmendment SaveAmendmentFile(EhrAmendment ehrAmendment,byte[] arrayFile,string extension) {
			ApiOperation apiOperation=ApiOperations.SaveEhrAmendmentFile;
			ApiCall apiCall=ImagesCalls.MakeFileCall(apiOperation,"Scan",new JsonObject { ["Extension"]=extension },arrayFile,Guid.NewGuid(),
				ClinicalCalls.Path("EhrAmendmentNum",ehrAmendment.EhrAmendmentNum));
			apiCall.IfMatch=ReadETagOfFile(ehrAmendment);
			return ClinicalCalls.ToRow<EhrAmendment>(ImagesCalls.SendFile<JsonObject>(ClinicalCalls.GetSession(),apiCall).Value!,apiOperation);
		}

		///<summary>Deletes the scan; the amendment stays, without a file.</summary>
		public static void DeleteAmendmentFile(EhrAmendment ehrAmendment) {
			ClinicalCalls.Save<ApiEmpty>(ehrAmendment,ApiOperations.DeleteEhrAmendmentFile,null,ClinicalCalls.Path("EhrAmendmentNum",ehrAmendment.EhrAmendmentNum),
				() => ReadETagOfFile(ehrAmendment),what:"amendment");
			ehrAmendment.FileName="";
			ehrAmendment.DateTAppend=DateTime.MinValue;
			ehrAmendment.RawBase64="";
		}

		///<summary>Whoever has changed the amendment's words meanwhile does not matter to its file; another file does: it is not the one the user agreed to replace or delete.</summary>
		private static string ReadETagOfFile(EhrAmendment ehrAmendment) {
			ApiOperation apiOperation=ApiRowTables.Get<EhrAmendment>().Get!;
			ApiResponse<JsonObject> apiResponse=ClinicalCalls.Read<JsonObject>(apiOperation,ClinicalCalls.Path("EhrAmendmentNum",ehrAmendment.EhrAmendmentNum));
			if((ClinicalCalls.ToRow<EhrAmendment>(apiResponse.Value!,apiOperation).FileName??"")!=(ehrAmendment.FileName??"")) {
				throw new ApiPreconditionFailedException(apiOperation.OperationId,"changed_elsewhere","","amendment");
			}
			return apiResponse.ETag;
		}
		#endregion The scan of an amendment

		#region Encounters
		///<summary>The encounter tool: one for each patient, provider and day with a completed procedure, unless they have one of that code on that day. Returns how many.</summary>
		public static long CreateEncounters(DateTime dateFrom,DateTime dateTo,string codeValue,string codeSystem) {
			return ClinicalCalls.Save<CreateEncountersFromProceduresResponse>(new object(),ApiOperations.CreateEncountersFromProcedures,new CreateEncountersFromProceduresRequest {
				DateFrom=DateOnly.FromDateTime(dateFrom),DateTo=DateOnly.FromDateTime(dateTo),CodeValue=codeValue,CodeSystem=codeSystem },timeout:TimeSpan.FromMinutes(5)).Value!.Count;
		}
		#endregion Encounters
	}
}
