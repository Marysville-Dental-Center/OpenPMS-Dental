// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.11, 4.12 and 4.13): the dental school through the OpenPMS API: a grading scale with its grades, an evaluation form and an
// evaluation with their rows, each opened and saved as one, and the student requirements of an appointment. The other tables are plain rows (Rows.ApiRows).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class SchoolSaves {
		private const string ITEMS="Items";
		private const string CRITERIONS="Criterions";

		#region Grading scales
		///<summary>A grading scale with its grades, as it is stored now, for the window that edits it. eTag: what its save takes.</summary>
		public static GradingScale GetGradingScale(long gradingScaleNum,out List<GradingScaleItem> listGradingScaleItems,out string eTag) {
			return GetWhole<GradingScale,GradingScaleItem>(ApiOperations.GetGradingScaleWhole,ITEMS,gradingScaleNum,out listGradingScaleItems,out eTag);
		}

		///<summary>The scale with the grades it is to have; only a pick list has any. eTag: of GetGradingScale, "" for a new scale.</summary>
		public static void SaveGradingScale(GradingScale gradingScale,List<GradingScaleItem> listGradingScaleItems,string eTag) {
			SaveWhole<GradingScale,GradingScaleSave,GradingScaleItem,GradingScaleItemSave>(ApiOperations.SaveGradingScale,ITEMS,gradingScale,
				gradingScale.ScaleType==EnumScaleType.PickList ? listGradingScaleItems : new List<GradingScaleItem>(),eTag,"grading scale");
		}
		#endregion Grading scales

		#region Evaluation forms
		public static EvaluationDef GetEvaluationDef(long evaluationDefNum,out List<EvaluationCriterionDef> listEvaluationCriterionDefs,out string eTag) {
			return GetWhole<EvaluationDef,EvaluationCriterionDef>(ApiOperations.GetEvaluationDefWhole,CRITERIONS,evaluationDefNum,out listEvaluationCriterionDefs,out eTag);
		}

		///<summary>The form with its rows, in this order.</summary>
		public static void SaveEvaluationDef(EvaluationDef evaluationDef,List<EvaluationCriterionDef> listEvaluationCriterionDefs,string eTag) {
			SaveWhole<EvaluationDef,EvaluationDefSave,EvaluationCriterionDef,EvaluationCriterionDefSave>(ApiOperations.SaveEvaluationDef,CRITERIONS,evaluationDef,
				listEvaluationCriterionDefs,eTag,"evaluation");
		}

		///<summary>A copy of the form with its rows, "-copy" after its title.</summary>
		public static void CopyEvaluationDef(long evaluationDefNum) {
			ClinicalCalls.Save<EvaluationDefWhole>(new object(),ApiOperations.CopyEvaluationDef,null,ClinicalCalls.Path("EvaluationDefNum",evaluationDefNum));
		}
		#endregion Evaluation forms

		#region Evaluations
		public static Evaluation GetEvaluation(long evaluationNum,out List<EvaluationCriterion> listEvaluationCriterions,out string eTag) {
			return GetWhole<Evaluation,EvaluationCriterion>(ApiOperations.GetEvaluationWhole,CRITERIONS,evaluationNum,out listEvaluationCriterions,out eTag);
		}

		///<summary>The evaluation with its rows. A new one is given by the signed-in user, who is an instructor.</summary>
		public static void SaveEvaluation(Evaluation evaluation,List<EvaluationCriterion> listEvaluationCriterions,string eTag) {
			SaveWhole<Evaluation,EvaluationSave,EvaluationCriterion,EvaluationCriterionSave>(ApiOperations.SaveEvaluation,CRITERIONS,evaluation,listEvaluationCriterions,eTag,
				"evaluation");
		}
		#endregion Evaluations

		#region Requirements
		///<summary>The requirements of an appointment (ReqStudents.SynchApt): those it is to have, new ones without a number, and those taken off, which are deleted.</summary>
		public static void SaveAppointmentRequirements(List<ReqStudent> listReqStudentsAttached,List<ReqStudent> listReqStudentsRemoved,long aptNum) {
			ClinicalCalls.Save<ReqStudentList>(listReqStudentsAttached,ApiOperations.SaveAppointmentRequirements,new SaveAppointmentRequirementsRequest { AptNum=aptNum,
				Items=listReqStudentsAttached.Select(x => new SaveAppointmentRequirementsRequestItemsItem { ReqStudentNum=ClinicalCalls.ToKey(x.ReqStudentNum),
					ReqNeededNum=x.ReqStudentNum==0 ? x.ReqNeededNum : (long?)null,ProvNum=x.ReqStudentNum==0 ? x.ProvNum : (long?)null,InstructorNum=x.InstructorNum }).ToList(),
				Removed=listReqStudentsRemoved.Where(x => x.ReqStudentNum!=0).Select(x => x.ReqStudentNum).ToList() });
		}
		#endregion Requirements

		#region A record with its rows
		private static T GetWhole<T,TRow>(ApiOperation apiOperation,string field,long key,out List<TRow> listRows,out string eTag) where T:TableBase where TRow:TableBase {
			ApiResponse<JsonObject> apiResponse=ClinicalCalls.Read<JsonObject>(apiOperation,ClinicalCalls.Path(ApiRowTables.Get<T>().Key,key));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			T row=ClinicalCalls.ToRow<T>(apiResponse.Value!,apiOperation);
			listRows=ClinicalCalls.ToRows<TRow>(apiResponse.Value![field],apiOperation,field);
			eTag=apiResponse.ETag;
			return row;
		}

		///<summary>eTag: "" for a new record, whose key is put into it.</summary>
		private static void SaveWhole<T,TSave,TRow,TRowSave>(ApiOperation apiOperation,string field,T row,List<TRow> listRows,string eTag,string what)
			where T:TableBase where TRow:TableBase
		{
			JsonObject jsonObjectBody=ToBody<T,TSave>(row);
			jsonObjectBody[field]=new JsonArray(listRows.Select(x => (JsonNode?)ToBody<TRow,TRowSave>(x)).ToArray());
			JsonObject jsonObjectAnswer=ClinicalCalls.Save<JsonObject>(row,apiOperation,jsonObjectBody,funcReadETag:() => eTag,isCreating:eTag=="",what:what).Value!;
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			apiRowTable.FieldKey.FieldInfo.SetValue(row,apiRowTable.FieldKey.GetValue(ClinicalCalls.ToRow<T>(jsonObjectAnswer,apiOperation)));
		}

		///<summary>The columns the save takes, the key among them (null for a new row).</summary>
		private static JsonObject ToBody<T,TSave>(T row) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			HashSet<string> hashSetNames=new HashSet<string>(typeof(TSave).GetProperties().Select(x => x.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name),StringComparer.Ordinal);
			return PatientCalls.ToBody(apiRowTable,row,apiRowTable.Fields.Where(x => hashSetNames.Contains(x.Column.Name)));
		}
		#endregion A record with its rows
	}
}
