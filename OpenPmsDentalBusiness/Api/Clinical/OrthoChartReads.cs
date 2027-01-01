// READS-ORTHO, part 1 (docs/port-notes/READS-ORTHO.md, part 9 for the design): what the Ortho Chart shows, from one answer (getOrthoChartWindow): the rows with their cells, who holds the chart, the patient's status
// and custom fields, and the figures of the treatment. Taking the chart and beginning a day bring the same. By the switch of the area (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbPatField=OpenPmsDentalBusiness.PatField;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class OrthoChartReads {
		///<summary>Whether this build reads the Ortho Chart through the API, answered without the API. It belongs to the chart's clinical records, as its saves do.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Clinical);
		}

		///<summary>For a caller that waits for the answer. Null: there is no such patient any more. Throws ApiException.</summary>
		public static OrthoChartData? Read(OrthoChartQuestion orthoChartQuestion) {
			try {
				return new OrthoChartData(orthoChartQuestion,SetupListCalls.Send<JsonObject>(orthoChartQuestion.MakeCall()).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>As OrthoCharts.IsInUse: whether any chart has a value in this column. It waits for the answer. Throws ApiException.</summary>
		public static bool IsFieldInUse(string fieldName) {
			ApiOperation apiOperation=ApiOperations.ListRecordUses;
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(apiOperation) { Query=new[] { KeyValuePair.Create("Kind","OrthoChartField"),KeyValuePair.Create("FieldName",fieldName) } }).Value!;
			try {
				return (jsonObject.Deserialize<RecordUses>(ApiJson.Options)??throw new JsonException()).Uses.Single(x => x.Use=="Entries").Count>0;
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Uses");//none said is not none there
			}
		}
	}

	///<summary>The question for one patient's chart. Two are equal when they ask the same.</summary>
	public sealed class OrthoChartQuestion:IApiScreenAsked,IEquatable<OrthoChartQuestion> {
		public long PatNum { get; }
		///<summary>With the date of the first banding and the months of treatment.</summary>
		public bool HasOrtho { get; }

		public OrthoChartQuestion(long patNum,bool hasOrtho) {
			PatNum=patNum;
			HasOrtho=hasOrtho;
		}

		private KeyValuePair<string,string>[] ToParameters() {
			return HasOrtho ? new[] { KeyValuePair.Create("Parts","Ortho") } : Array.Empty<KeyValuePair<string,string>>();
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetOrthoChartWindow) { PathValues=SetupListCalls.Path("PatNum",PatNum),Query=ToParameters() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest(ToParameters().Select(x => x.Key),funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)),key:PatNum);
		}

		public bool Equals(OrthoChartQuestion? other) {
			return other!=null && PatNum==other.PatNum && HasOrtho==other.HasOrtho;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as OrthoChartQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(PatNum,HasOrtho);
		}
	}

	///<summary>An answer, made off the window's thread.</summary>
	public sealed class OrthoChartData {
		private readonly List<OrthoChartRow> _listOrthoChartRows;

		///<summary>As patientnote.UserNumOrthoLocked has it: a user, or one of PatientNotes.ORTHO_LOCK_...</summary>
		public long UserNumLocked { get; }
		public PatientStatus PatStatus { get; }
		///<summary>The chart of somebody who was merged into another patient is archived.</summary>
		public bool IsMerged { get; }
		public IReadOnlyList<DbPatField> PatFields { get; }
		///<summary>Of the first banding; year 1 for none, and when it was not asked for.</summary>
		public DateTime DateFirstOrthoProc { get; }
		///<summary>The patient's own number of months, or the practice's.</summary>
		public int MonthsTotal { get; }

		///<summary>Throws ApiException when something is missing or cannot be read: missing is not empty.</summary>
		public OrthoChartData(OrthoChartQuestion orthoChartQuestion,JsonObject jsonObject) {
			OrthoChartWindow orthoChartWindow;
			try {
				orthoChartWindow=jsonObject.Deserialize<OrthoChartWindow>(ApiJson.Options)??throw new JsonException();
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw MakeInvalid("the answer");//the reason could quote a value
			}
			if(orthoChartWindow.PatNum!=orthoChartQuestion.PatNum) {
				throw MakeInvalid("PatNum");
			}
			_listOrthoChartRows=OrthoChartRows.GetInOrder(orthoChartWindow.Rows.Select(ToRow).ToList());
			UserNumLocked=PatientSaves.ToUserNum(orthoChartWindow.Lock,ApiOperations.GetOrthoChartWindow);
			PatStatus=Enum.TryParse(orthoChartWindow.Patient.PatStatus,out PatientStatus patientStatus) && Enum.IsDefined(patientStatus) ? patientStatus : throw MakeInvalid("PatStatus");
			IsMerged=orthoChartWindow.Patient.IsMerged;
			PatFields=jsonObject["PatFields"]!.AsArray().Select(x => (DbPatField)ApiRowValues.FromRead(ApiRowTables.Get<DbPatField>(),x!.AsObject(),ApiOperations.GetOrthoChartWindow.OperationId)).ToList();
			if(orthoChartQuestion.HasOrtho) {
				OrthoChartWindowOrtho orthoChartWindowOrtho=orthoChartWindow.Ortho??throw MakeInvalid("Ortho");
				DateFirstOrthoProc=orthoChartWindowOrtho.DateFirstProc?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
				MonthsTotal=orthoChartWindowOrtho.MonthsTotal;
			}
		}

		///<summary>The rows in the window's order, a copy for each caller: the window writes into them.</summary>
		public List<OrthoChartRow> CopyRows() {
			return OrthoSaves.CopyRows(_listOrthoChartRows);
		}

		///<summary>Whether the patient was merged, archived or deleted since the window was opened (OrthoChartWindowRules.IsPatientGone).</summary>
		public bool IsPatientGone(PatientStatus patientStatusAtOpen) {
			return IsMerged || OrthoChartWindowRules.IsPatientGone(patientStatusAtOpen,PatStatus);
		}

		private static OrthoChartRow ToRow(OrthoChartRowWhole row) {
			if((row.OrthoChartRowNum??0)==0) {
				throw MakeInvalid("OrthoChartRowNum");
			}
			OrthoChartRow orthoChartRow=new OrthoChartRow { OrthoChartRowNum=row.OrthoChartRowNum!.Value,PatNum=row.PatNum??0,DateTimeService=PracticeClock.FromApi(row.DateTimeService),
				ProvNum=row.ProvNum??0,UserNum=row.UserNum??0,Signature=row.Signature??"" };
			//As OrthoChartRows.GetAllForPatient: by their numbers, and the first of two of a name is the one shown.
			orthoChartRow.ListOrthoCharts=row.Cells.OrderBy(x => x.OrthoChartNum??0).Select(x => new OrthoChart { OrthoChartNum=x.OrthoChartNum??0,OrthoChartRowNum=orthoChartRow.OrthoChartRowNum,
				PatNum=orthoChartRow.PatNum,DateService=x.DateService?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,FieldName=x.FieldName??"",FieldValue=x.FieldValue??"",ProvNum=x.ProvNum??0,
				UserNum=x.UserNum??0 }).ToList();
			return orthoChartRow;
		}

		private static ApiException MakeInvalid(string what) => ApiRowValues.MakeInvalidAnswer(ApiOperations.GetOrthoChartWindow.OperationId,what);
	}
}
