// READS-CHART (docs/port-notes/READS-CHART.md, section 4): everything the Perio Chart shows from getPerioChart, in one answer: all exams of the patient with their readings, and what the teeth have.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using OpenPmsDentalBusiness.Api.Rows;
using DbPerioExam=OpenPmsDentalBusiness.PerioExam;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>The question for a patient's perio exams. Two are equal when they ask the same.</summary>
	public sealed class PerioChartQuestion:IApiScreenAsked,IEquatable<PerioChartQuestion> {
		public long PatNum { get; }

		public PerioChartQuestion(long patNum) {
			PatNum=patNum;
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetPerioChart) { PathValues=new Dictionary<string,long> { [nameof(PatNum)]=PatNum } };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum });
		}

		public bool Equals(PerioChartQuestion? other) {
			return other!=null && PatNum==other.PatNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as PerioChartQuestion);
		}

		public override int GetHashCode() {
			return PatNum.GetHashCode();
		}
	}

	///<summary>What of the teeth the graphical chart draws, beside the readings.</summary>
	public sealed class PerioTeeth {
		public IReadOnlyCollection<int> TeethWithImplant { get; }
		public IReadOnlyCollection<int> TeethWithCrown { get; }

		public PerioTeeth(IEnumerable<int> teethWithImplant,IEnumerable<int> teethWithCrown) {
			TeethWithImplant=teethWithImplant.ToHashSet();
			TeethWithCrown=teethWithCrown.ToHashSet();
		}

		///<summary>From the completed and existing procedures. One with hidden graphics is an implant that was removed (24.4).</summary>
		public static PerioTeeth FromProcedures(List<DbProcedure> listProcedures,Func<long,ProcedureCode> funcGetProcCode) {
			HashSet<int> hashSetImplants=new HashSet<int>();
			HashSet<int> hashSetCrowns=new HashSet<int>();
			foreach(DbProcedure procedure in listProcedures.Where(x => x.ProcStatus==ProcStat.C || x.ProcStatus==ProcStat.EC || x.ProcStatus==ProcStat.EO)) {
				int tooth=Enumerable.Range(1,32).FirstOrDefault(x => x.ToString()==procedure.ToothNum);
				if(tooth==0) {
					continue;
				}
				ToothPaintingType toothPaintingType=funcGetProcCode(procedure.CodeNum).PaintType;
				if(toothPaintingType==ToothPaintingType.Implant && !procedure.HideGraphics) {
					hashSetImplants.Add(tooth);
				}
				if(toothPaintingType==ToothPaintingType.CrownDark || toothPaintingType==ToothPaintingType.CrownLight) {
					hashSetCrowns.Add(tooth);
				}
			}
			return new PerioTeeth(hashSetImplants,hashSetCrowns);
		}
	}

	///<summary>An answer, made into the program's rows off the window's thread.</summary>
	public sealed class PerioChartData {
		private static readonly string _operationId=ApiOperations.GetPerioChart.OperationId;
		private readonly List<DbPerioExam> _listPerioExams=new List<DbPerioExam>();
		private readonly List<PerioMeasure> _listPerioMeasures=new List<PerioMeasure>();
		public PerioChartQuestion Question { get; }
		///<summary>"1" to "32", and the letters of primary teeth.</summary>
		public List<string> ListMissingTeeth { get; }
		public PerioTeeth TeethDrawn { get; }

		///<summary>Throws ApiException when a part is missing or cannot be read.</summary>
		public PerioChartData(PerioChartQuestion perioChartQuestion,JsonObject jsonObject) {
			Question=perioChartQuestion;
			foreach(PropertyInfo propertyInfo in typeof(PerioChart).GetProperties(BindingFlags.Public|BindingFlags.Instance)) {//missing is not empty
				if(propertyInfo.IsDefined(typeof(JsonRequiredAttribute)) && jsonObject[propertyInfo.Name]==null) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,propertyInfo.Name);
				}
			}
			foreach(JsonNode? jsonNode in (jsonObject[nameof(PerioChart.Exams)] as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(PerioChart.Exams))) {
				if(jsonNode?[nameof(PerioChartExamsItem.Measures)]==null || jsonNode[nameof(PerioChartExamsItem.SkippedTeeth)]==null) {//an exam without its readings would be saved over
					throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(PerioChartExamsItem.Measures));
				}
			}
			PerioChart facts;
			try {
				facts=jsonObject.Deserialize<PerioChart>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
			foreach(PerioChartExamsItem perioChartExamsItem in facts.Exams) {
				DbPerioExam perioExam=new DbPerioExam { PerioExamNum=perioChartExamsItem.PerioExamNum>0 ? perioChartExamsItem.PerioExamNum.Value : throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(DbPerioExam.PerioExamNum)),
					PatNum=facts.PatNum,ExamDate=ChartRow.ToDate(perioChartExamsItem.ExamDate),ProvNum=perioChartExamsItem.ProvNum??0,Note=perioChartExamsItem.Note??"",
					DateTMeasureEdit=PracticeClock.FromApi(perioChartExamsItem.DateTMeasureEdit) };
				_listPerioExams.Add(perioExam);
				_listPerioMeasures.AddRange(perioChartExamsItem.Measures.Select(x => PerioSaves.ToMeasure(x,perioExam.PerioExamNum)));
				_listPerioMeasures.AddRange(ToSkipped(perioExam.PerioExamNum,perioChartExamsItem.SkippedTeeth));
			}
			_listPerioExams=Sort(_listPerioExams);
			ListMissingTeeth=facts.MissingTeeth;
			TeethDrawn=new PerioTeeth(facts.ImplantTeeth,facts.CrownTeeth);
		}

		///<summary>READS-EHR, part 8: all readings of the patient, for who asks for them without the window. A row that has nothing is not among them, and none has its own number (PerioMeasureNum), which no save through the API
		///needs. Throws ApiException.</summary>
		public static List<PerioMeasure> ReadMeasures(long patNum) {
			if(patNum<=0) {
				return new List<PerioMeasure>();
			}
			return new PerioChartData(new PerioChartQuestion(patNum),ClinicalCalls.Read<JsonObject>(ApiOperations.GetPerioChart,ClinicalCalls.Path("PatNum",patNum)).Value!)._listPerioMeasures;
		}

		///<summary>The same of one exam; none when it is gone.</summary>
		public static List<PerioMeasure> ReadMeasuresOfExam(long perioExamNum) {
			return ReadMeasures(ApiRows.Get<DbPerioExam>(perioExamNum)?.PatNum??0).FindAll(x => x.PerioExamNum==perioExamNum);
		}

		///<summary>As the window lists them: of several exams of one day the one made last is the last.</summary>
		public static List<DbPerioExam> Sort(IEnumerable<DbPerioExam> listPerioExams) {
			return listPerioExams.OrderBy(x => x.ExamDate).ThenBy(x => x.PerioExamNum).ToList();
		}

		public static IEnumerable<PerioMeasure> ToSkipped(long perioExamNum,IEnumerable<int> listSkippedTeeth) {
			return listSkippedTeeth.Distinct().Select(x => new PerioMeasure { PerioExamNum=perioExamNum,SequenceType=PerioSequenceType.SkipTooth,IntTooth=x,ToothValue=1,MBvalue=-1,Bvalue=-1,DBvalue=-1,MLvalue=-1,Lvalue=-1,
				DLvalue=-1 });
		}

		///<summary>For a window to work with: it changes them as it saves.</summary>
		public List<DbPerioExam> MakePerioExams() => _listPerioExams.Select(x => x.Copy()).ToList();

		public List<PerioMeasure> MakePerioMeasures() => _listPerioMeasures.Select(x => x.Copy()).ToList();

		public bool HasExamOf(DateTime date) => _listPerioExams.Any(x => x.ExamDate.Date==date.Date);

		///<summary>Whether a window with these shows what the answer has, in whatever order it lists the exams: then it is not drawn again.</summary>
		public bool IsSame(List<DbPerioExam> listPerioExams,List<PerioMeasure> listPerioMeasures) {
			return Sort(listPerioExams).Select(ToText).SequenceEqual(_listPerioExams.Select(ToText)) && ToTexts(listPerioMeasures).SetEquals(ToTexts(_listPerioMeasures));
		}

		private static (long,DateTime,long,string,DateTime) ToText(DbPerioExam perioExam) {
			return (perioExam.PerioExamNum,perioExam.ExamDate.Date,perioExam.ProvNum,(perioExam.Note??"").Replace("\r",""),perioExam.DateTMeasureEdit);
		}

		///<summary>A row that has nothing says as much as none.</summary>
		private static HashSet<string> ToTexts(IEnumerable<PerioMeasure> listPerioMeasures) {
			return listPerioMeasures.Where(x => x.ToothValue!=-1 || new[] { x.MBvalue,x.Bvalue,x.DBvalue,x.MLvalue,x.Lvalue,x.DLvalue }.Any(y => y!=-1 && (y!=0 || x.SequenceType!=PerioSequenceType.BleedSupPlaqCalc)))
				.Select(x => string.Join(",",x.PerioExamNum,(int)x.SequenceType,x.IntTooth,x.ToothValue,x.MBvalue,x.Bvalue,x.DBvalue,x.MLvalue,x.Lvalue,x.DLvalue)).ToHashSet();
		}
	}
}
