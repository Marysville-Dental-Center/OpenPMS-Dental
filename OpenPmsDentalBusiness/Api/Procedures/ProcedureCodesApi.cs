// MA-ROUTE-PROC (docs/specs/api-procedures.md, 3.11 and 3.12): procedure codes, providers' notes for them and code groups through the OpenPMS API: the plain rows
// and the list by the adapter (Api/Rows), the code groups' reset, T Codes, and the imports of codes from a file, which the program reads and the API applies.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>What an import of codes did, and the rows the API would not take, each a line with its code and the reason.</summary>
	public sealed class ProcedureCodeImportDone {
		public ProcedureCodeImportResult Result { get; }
		public List<string> ListRefused { get; }

		public ProcedureCodeImportDone(ProcedureCodeImportResult result,List<string> listRefused) {
			Result=result;
			ListRefused=listRefused;
		}
	}

	public static class ProcedureCodesApi {
		///<summary>The most rows one import takes, of each kind.</summary>
		public const int ImportRowsMax=10000;
		private static readonly Regex _regexImportRow=new Regex(@"^(Adds|Changes)\[([0-9]{1,5})\]",RegexOptions.CultureInvariant);

		#region Plain rows
		private static ApiRowAdapter<T> For<T>(ApiRowTable apiRowTable) where T:TableBase {
			return new ApiRowAdapter<T>(apiRowTable,ProcedureCalls.GetSession);
		}

		public static long InsertCode(ProcedureCode procedureCode) {
			return For<ProcedureCode>(ApiRowTables.Get<ProcedureCode>()).Insert(procedureCode);
		}

		public static bool UpdateCode(ProcedureCode procedureCode,ProcedureCode procedureCodeOld) {
			return For<ProcedureCode>(ApiRowTables.Get<ProcedureCode>()).Update(procedureCode,procedureCodeOld);
		}

		public static long InsertNote(ProcCodeNote procCodeNote) {
			return For<ProcCodeNote>(ApiRowTables.Get<ProcCodeNote>()).Insert(procCodeNote);
		}

		public static bool UpdateNote(ProcCodeNote procCodeNote,ProcCodeNote procCodeNoteOld) {
			return For<ProcCodeNote>(ApiRowTables.Get<ProcCodeNote>()).Update(procCodeNote,procCodeNoteOld);
		}

		public static void DeleteNote(long procCodeNoteNum) {
			For<ProcCodeNote>(ApiRowTables.Get<ProcCodeNote>()).Delete(new ProcCodeNote { ProcCodeNoteNum=procCodeNoteNum });
		}

		///<summary>The code groups, all of them, in their order. Throws ApiInUseException when one that is left out is used by benefits.</summary>
		public static bool SyncCodeGroups(List<CodeGroup> listCodeGroups,List<CodeGroup> listCodeGroupsOld) {
			return For<CodeGroup>(ApiRowTables.Get<CodeGroup>()).Sync(listCodeGroups,listCodeGroupsOld,null,null);
		}
		#endregion Plain rows

		#region Tools
		///<summary>Replaces the code groups by the default ones of the code system. IsDone false: benefits use a group that no default one matches, and doKeepUnmatched
		///is false; nothing is changed then. isRunEntered, here and below: an earlier tool of the same run of Procedure Code Tools entered the run in the Audit Trail, which has it
		///once.</summary>
		public static CodeGroupResetResult ResetCodeGroups(EnumDentalCodeSystem codeSystem,bool doKeepUnmatched,bool isRunEntered=false) {
			CodeGroupResetResult codeGroupResetResult=new CodeGroupResetResult { CodeSystem=codeSystem };
			ResetCodeGroupsResponse resetCodeGroupsResponse;
			try {
				resetCodeGroupsResponse=ProcedureCalls.Save<ResetCodeGroupsResponse>(new object(),ApiOperations.ResetCodeGroups,
					AddRunEntered(new JsonObject { ["CodeSystem"]=codeSystem.ToString(),["KeepUnmatched"]=doKeepUnmatched },isRunEntered)).Value!;
			}
			catch(ApiException ex) when(ex.Code=="unmatched_groups") {
				return codeGroupResetResult;
			}
			codeGroupResetResult.IsDone=true;
			codeGroupResetResult.CountCreated=resetCodeGroupsResponse.CountCreated;
			codeGroupResetResult.CountDeleted=resetCodeGroupsResponse.CountDeleted;
			codeGroupResetResult.CountKeptRetired=resetCodeGroupsResponse.CountKeptRetired;
			codeGroupResetResult.CountBenefitsRepointed=resetCodeGroupsResponse.CountBenefitsRepointed;
			codeGroupResetResult.CountProcCodesKept=resetCodeGroupsResponse.CountProcCodesKept;
			return codeGroupResetResult;
		}

		///<summary>Deletes the unused T codes and puts the others away.</summary>
		public static void ClearTCodes(bool isRunEntered=false) {
			ProcedureCalls.Save<ClearTCodesResponse>(new object(),ApiOperations.ClearTCodes,AddRunEntered(new JsonObject(),isRunEntered));
		}

		private static JsonObject AddRunEntered(JsonObject body,bool isRunEntered) {
			if(isRunEntered) {
				body["IsRunEntered"]=true;
			}
			return body;
		}
		#endregion Tools

		#region Imports
		///<summary>Applies the import of a CDT or CDA file.</summary>
		public static ProcedureCodeImportDone ApplyImport(ProcCodeImportPlan procCodeImportPlan,bool isRunEntered=false) {
			return ApplyImport(procCodeImportPlan.CodeSystem==EnumDentalCodeSystem.CDA ? "Cda" : "Cdt",
				procCodeImportPlan.ListAdds.Select(x => ToAdd(x.ProcedureCode,x.CategoryName)).ToList(),
				procCodeImportPlan.ListChanges.Select(x => {
					JsonObject jsonObject=new JsonObject { ["CodeNum"]=x.CodeNum };
					if(x.DescriptNew!="") {
						jsonObject["Descript"]=x.DescriptNew;
					}
					if(x.AbbrDescNew!="") {
						jsonObject["AbbrDesc"]=x.AbbrDescNew;
					}
					if(x.IsMoveToObsolete) {
						jsonObject["MoveToObsolete"]=true;
					}
					return (jsonObject,x.ProcCode);
				}).ToList(),AddRunEntered(new JsonObject(),isRunEntered));
		}

		///<summary>Applies the import of Other Procedure Codes.</summary>
		public static ProcedureCodeImportDone ApplyImport(OtherCodeImportPlan otherCodeImportPlan) {
			JsonObject jsonObjectRest=new JsonObject {
				["OtherCodeSystem"]=otherCodeImportPlan.CodeSystem.ToString(),
				["CountSkipped"]=otherCodeImportPlan.CountSkipped,
				["CountNotFound"]=otherCodeImportPlan.CountNotFound,
				["CountRefused"]=otherCodeImportPlan.ListErrors.Count,
			};
			List<string> listUpdates=SetupLists.SetupListCalls.ToFlagNames(otherCodeImportPlan.Updates);
			if(listUpdates.Count>0) {
				jsonObjectRest["Updates"]=new JsonArray(listUpdates.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
			}
			return ApplyImport("Other",otherCodeImportPlan.ListAdds.Select(x => ToAdd(x,"")).ToList(),
				otherCodeImportPlan.ListChanges.Select(x => {
					JsonObject jsonObject=new JsonObject { ["CodeNum"]=x.ProcedureCodeNew.CodeNum };
					if(x.ProcedureCodeNew.Descript!=x.ProcedureCodeOld.Descript) {
						jsonObject["Descript"]=x.ProcedureCodeNew.Descript;
					}
					if(x.ProcedureCodeNew.AbbrDesc!=x.ProcedureCodeOld.AbbrDesc) {
						jsonObject["AbbrDesc"]=x.ProcedureCodeNew.AbbrDesc;
					}
					if(x.ProcedureCodeNew.TreatArea!=x.ProcedureCodeOld.TreatArea) {
						jsonObject["TreatArea"]=x.ProcedureCodeNew.TreatArea.ToString();
					}
					if(x.ProcedureCodeNew.PaintType!=x.ProcedureCodeOld.PaintType) {
						jsonObject["PaintType"]=x.ProcedureCodeNew.PaintType.ToString();
					}
					return (jsonObject,x.ProcedureCodeNew.ProcCode);
				}).ToList(),jsonObjectRest);
		}

		///<summary>Applies the import of a list the program exported, or of Procedure Code Tools' N Codes: each code with its category's name (ProcCatDescript).</summary>
		public static ProcedureCodeImportDone ApplyImport(List<ProcedureCode> listProcedureCodes,bool isNCodes=false) {
			return ApplyImport(isNCodes ? "NCodes" : "Xml",listProcedureCodes.Select(x => ToAdd(x,x.ProcCatDescript)).ToList(),new List<(JsonObject,string)>(),new JsonObject());
		}

		private static (JsonObject jsonObject,string procCode) ToAdd(ProcedureCode procedureCode,string? categoryName) {
			JsonObject jsonObjectCode=new JsonObject();
			foreach(ApiRowField apiRowField in ApiRowTables.Get<ProcedureCode>().Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create))) {
				if(apiRowField.Column.Name!=nameof(ProcedureCode.ProcCat) && apiRowField.Column.Name!=nameof(ProcedureCode.ProvNumDefault)) {
					jsonObjectCode[apiRowField.Column.Name]=ApiRowValues.ToSend(ApiRowTables.Get<ProcedureCode>(),apiRowField,procedureCode);
				}
			}
			JsonObject jsonObject=new JsonObject { ["Code"]=jsonObjectCode };
			if(!string.IsNullOrWhiteSpace(categoryName)) {
				jsonObject["CategoryName"]=categoryName!.Trim();
			}
			return (jsonObject,procedureCode.ProcCode);
		}

		///<summary>Sends the rows. The API checks every one first and takes the whole or nothing, and its refusal names the rows it cannot take: those are left out, as the
		///program leaves out a row it cannot read, and the good ones are sent.</summary>
		private static ProcedureCodeImportDone ApplyImport(string source,List<(JsonObject jsonObject,string procCode)> listAdds,
			List<(JsonObject jsonObject,string procCode)> listChanges,JsonObject jsonObjectRest)
		{
			if(listAdds.Count>ImportRowsMax || listChanges.Count>ImportRowsMax) {
				throw new ApiException(ApiOperations.ApplyProcedureCodeImport.OperationId,0,"too_many_rows","","The file has more than "
					+ImportRowsMax.ToString(CultureInfo.InvariantCulture)+" codes. Import it in parts.");
			}
			List<string> listRefused=new List<string>();
			object saved=new object();
			while(true) {
				JsonObject body=(JsonObject)jsonObjectRest.DeepClone();
				body["Source"]=source;
				if(listAdds.Count>0) {
					body["Adds"]=new JsonArray(listAdds.Select(x => (JsonNode?)x.jsonObject.DeepClone()).ToArray());
				}
				if(listChanges.Count>0) {
					body["Changes"]=new JsonArray(listChanges.Select(x => (JsonNode?)x.jsonObject.DeepClone()).ToArray());
				}
				if(listRefused.Count>0 && jsonObjectRest.ContainsKey("CountRefused")) {
					body["CountRefused"]=(int)jsonObjectRest["CountRefused"]!+listRefused.Count;
				}
				try {
					return new ProcedureCodeImportDone(ProcedureCalls.Save<ProcedureCodeImportResult>(saved,ApiOperations.ApplyProcedureCodeImport,body).Value!,listRefused);
				}
				catch(ApiException ex) when(ex.Status==400) {
					int countBefore=listRefused.Count;
					TakeOut("Adds",listAdds,ex,listRefused);
					TakeOut("Changes",listChanges,ex,listRefused);
					if(listRefused.Count==countBefore) {
						throw;//not about rows
					}
				}
			}
		}

		private static void TakeOut(string list,List<(JsonObject jsonObject,string procCode)> listRows,ApiException apiException,List<string> listRefused) {
			Dictionary<int,string> dictReasons=new Dictionary<int,string>();
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				Match match=_regexImportRow.Match(apiFieldError.Field);
				if(match.Success && match.Groups[1].Value==list) {
					dictReasons.TryAdd(int.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture),apiFieldError.Message);
				}
			}
			foreach(KeyValuePair<int,string> keyValuePair in dictReasons.Where(x => x.Key<listRows.Count).OrderByDescending(x => x.Key).ToList()) {//from the end, so the places stay
				listRefused.Add(listRows[keyValuePair.Key].procCode+": "+keyValuePair.Value);
				listRows.RemoveAt(keyValuePair.Key);
			}
		}
		#endregion Imports
	}
}
