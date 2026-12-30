// READS-FORMS (docs/port-notes/READS-FORMS.md): the list of a patient's forms from getPatientForms, made into the tables that Patient Forms draws from the database, and a whole sheet or eForm.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbEForm=OpenPmsDentalBusiness.EForm;
using DbEFormField=OpenPmsDentalBusiness.EFormField;
using DbSheet=OpenPmsDentalBusiness.Sheet;
using DbSheetField=OpenPmsDentalBusiness.SheetField;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>What Patient Forms draws.</summary>
	public sealed class PatientFormsData {
		///<summary>As PatientFormsList.GetTable.</summary>
		public DataTable TableForms { get; }
		///<summary>As FormSubmittedDates.GetForPatient.</summary>
		public DataTable TableSubmitted { get; }

		public PatientFormsData(DataTable tableForms,DataTable tableSubmitted) {
			TableForms=tableForms;
			TableSubmitted=tableSubmitted;
		}
	}

	public static class PatientFormsReads {
		private static readonly string _operationId=ApiOperations.GetPatientForms.OperationId;

		///<summary>Whether this build reads the forms through the API, answered without the API.</summary>
		public static bool IsOn => ImageFiles.IsOn;

		public static ApiListQuestion Ask(long patNum) {
			return new ApiListQuestion(ApiOperations.GetPatientForms,Array.Empty<(string,string?)>(),path:(nameof(PatientForms.PatNum),patNum));
		}

		///<summary>Throws ApiException for an answer that cannot be used, never a list in part.</summary>
		public static PatientFormsData Read(JsonObject jsonObject) {
			PatientForms patientForms;
			try {
				patientForms=jsonObject.Deserialize<PatientForms>(ApiJson.Options)??throw new JsonException();
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(PatientForms.Forms));//the reason could quote a value
			}
			DataTable tableForms=Sheets.MakePatientFormsTable();
			DataTable tableStatus=PatientFormsList.MakeStatusTable();
			DataTable tableSubmitted=new DataTable();
			tableSubmitted.Columns.Add("SheetNum",typeof(long));
			tableSubmitted.Columns.Add("EFormNum",typeof(long));
			tableSubmitted.Columns.Add("DateTimeSubmitted",typeof(DateTime));
			//As the database gives them: sheets, documents, eForms, each by number
			foreach(PatientFormRow row in patientForms.Forms.OrderBy(x => x.SheetNum>0 ? 0 : x.DocNum>0 ? 1 : 2).ThenBy(x => x.SheetNum??0).ThenBy(x => x.DocNum??0).ThenBy(x => x.EFormNum??0)) {
				long sheetNum=row.SheetNum??0,docNum=row.DocNum??0,eFormNum=row.EFormNum??0;
				if((sheetNum>0 ? 1 : 0)+(docNum>0 ? 1 : 0)+(eFormNum>0 ? 1 : 0)!=1) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,"a row that is not one form");
				}
				int showInTerminal=row.ShowInTerminal??0;
				Sheets.AddPatientForm(tableForms,ToDate(row.DateTime),ToDate(row.DateTEdited),row.Description,sheetNum,docNum,eFormNum,docNum>0 ? Defs.GetName(DefCat.ImageCats,row.DocCategory??0) : "",showInTerminal);
				if(sheetNum>0) {
					PatientFormsList.AddStatus(tableStatus,EnumPatientFormRowType.Sheet,sheetNum,showInTerminal>0,row.IsWebForm==true,SheetDefs.IsWebFormAllowed(ToEnum<SheetTypeEnum>(row.SheetType,nameof(row.SheetType))),
						EnumEFormStatus.None,row.IsImported==true);
				}
				else if(eFormNum>0) {
					PatientFormsList.AddStatus(tableStatus,EnumPatientFormRowType.EForm,eFormNum,false,false,true,ToEnum<EnumEFormStatus>(row.Status,nameof(row.Status)),row.IsImported==true);
				}
				if(row.DateTimeSubmitted!=null) {
					tableSubmitted.Rows.Add(sheetNum,eFormNum,ToDate(row.DateTimeSubmitted));
				}
			}
			tableForms=Sheets.SortPatientForms(tableForms);
			PatientFormsList.AddStatusColumns(tableForms,tableStatus);
			return new PatientFormsData(tableForms,tableSubmitted);
		}

		private static DateTime ToDate(DateTimeOffset? dateTimeOffset) {
			return dateTimeOffset==null ? DateTime.MinValue : PracticeClock.FromApi(dateTimeOffset.Value);
		}

		private static TEnum ToEnum<TEnum>(string? name,string field) where TEnum:struct,Enum {
			if(!Enum.TryParse(name,out TEnum value) || !Enum.IsDefined(typeof(TEnum),value)) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,field);
			}
			return value;
		}
	}

	///<summary>A whole sheet or eForm. Each throws ApiException, and waits for the answer.</summary>
	public static class FormReads {
		///<summary>The patient's exam sheets by their time, without the deleted ones and without their fields.</summary>
		public static List<DbSheet> GetExamSheets(long patNum) {
			return ApiRows.List(new SheetFilter { PatNum=patNum }).Where(x => x.SheetType==SheetTypeEnum.ExamSheet && !x.IsDeleted).OrderBy(x => x.DateTimeSheet).ThenBy(x => x.SheetNum).ToList();
		}

		///<summary>With its fields and parameters, as Sheets.GetSheet gives it, also one that is marked as deleted. Null when there is none.</summary>
		public static DbSheet? GetSheet(long sheetNum) {
			JsonObject? answer=Read(ApiOperations.GetSheetWhole,nameof(DbSheet.SheetNum),sheetNum);
			if(answer==null) {
				return null;
			}
			DbSheet sheet=ImagesCalls.ToRow<DbSheet>(answer["Sheet"],ApiOperations.GetSheetWhole,"Sheet");
			SheetFields.GetFieldsAndParameters(sheet,ImagesCalls.ToRows<DbSheetField>(answer["Fields"],ApiOperations.GetSheetWhole,"Fields"));
			TakeBeside(sheet,ApiOperations.GetSheetWhole,answer);
			return sheet;
		}

		///<summary>What an answer has beside the sheet and its fields, and the program would ask for when it draws or sends it.</summary>
		internal static void TakeBeside(DbSheet sheet,ApiOperation apiOperation,JsonObject answer) {
			sheet.DictGrids=ReadGrids(apiOperation,answer["Grids"]);
			sheet.LaboratoryEmail=(string?)answer["LaboratoryEmail"];
		}

		///<summary>By the name of their field. Left out when the sheet has none.</summary>
		internal static Dictionary<string,List<SheetGridRowsItem>> ReadGrids(ApiOperation apiOperation,JsonNode? jsonNode) {
			try {
				return (jsonNode?.Deserialize<List<SheetGrid>>(ApiJson.Options)??new List<SheetGrid>()).GroupBy(x => x.FieldName).ToDictionary(x => x.Key,x => x.First().Rows);
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Grids");//the reason could quote a value
			}
		}

		///<summary>With its fields, as EForms.GetEForm gives it. Null when there is none.</summary>
		public static DbEForm? GetEForm(long eFormNum) {
			JsonObject? answer=Read(ApiOperations.GetEFormWhole,nameof(DbEForm.EFormNum),eFormNum);
			if(answer==null) {
				return null;
			}
			DbEForm eForm=ImagesCalls.ToRow<DbEForm>(answer["EForm"],ApiOperations.GetEFormWhole,"EForm");
			eForm.ListEFormFields=ImagesCalls.ToRows<DbEFormField>(answer["Fields"],ApiOperations.GetEFormWhole,"Fields");
			return eForm;
		}

		private static JsonObject? Read(ApiOperation apiOperation,string pathName,long key) {
			if(key<=0) {
				return null;
			}
			try {
				return ImagesCalls.ReadWhole(apiOperation,pathName,key).answer;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}
	}
}
