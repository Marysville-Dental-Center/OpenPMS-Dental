// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.6 and 4.5): perio exams through the OpenPMS API: a new one (Add, Default, Copy Previous, the readings of an exam
// another user changed), the readings charted since the last save in one request, the skipped teeth, the exam's own fields, and a delete.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using SetupListCalls=OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class PerioSaves {
		///<summary>What a new exam holds: nothing but its skipped teeth and the readings sent, the practice's default depths, or the readings of another exam.</summary>
		public const string KindNew="New";
		public const string KindDefault="Default";
		public const string KindCopy="Copy";
		private const string WHAT="perio exam";
		private const int COUNT_TRIES_MAX=3;

		///<summary>A new exam of perioExam's patient, date, provider and note, with its line in the security log. perioExam gets its number and the time of its readings. saved:
		///what the user saves, with which the save's key is kept while no answer came. Returns the readings stored, the skipped teeth not among them.</summary>
		public static List<PerioMeasure> Create(object saved,PerioExam perioExam,string kind,List<int> listSkippedTeeth,List<PerioMeasure>? listPerioMeasures=null,
			long perioExamNumCopied=0)
		{
			ApiOperation apiOperation=ApiOperations.CreatePerioExam;
			PerioExamWhole perioExamWhole=ClinicalCalls.Save<PerioExamWhole>(saved,apiOperation,new PerioExamNew { PatNum=perioExam.PatNum,
				ExamDate=ClinicalCalls.ToDate(perioExam.ExamDate),ProvNum=ClinicalCalls.ToKey(perioExam.ProvNum),Note=perioExam.Note??"",Kind=kind,
				CopyFrom=ClinicalCalls.ToKey(perioExamNumCopied),SkippedTeeth=ToTeeth(listSkippedTeeth),
				Measures=listPerioMeasures==null ? null : ToReadings(listPerioMeasures) }).Value!;
			perioExam.PerioExamNum=perioExamWhole.PerioExamNum is long perioExamNum && perioExamNum>0 ? perioExamNum
				: throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(PerioExam.PerioExamNum));
			perioExam.DateTMeasureEdit=ToTime(perioExamWhole);
			perioExam.ProvNum=perioExamWhole.ProvNum??0;
			perioExam.Note=perioExamWhole.Note??"";//the window lists the exam at once, without reading it again
			return perioExamWhole.Measures.Select(x => ToMeasure(x,perioExam.PerioExamNum)).ToList();
		}

		///<summary>Stores the readings charted since the last save, unless another user changed or deleted the exam since it was loaded: then nothing is stored and false is
		///returned. perioExam gets the new time of its readings.</summary>
		public static bool TrySaveReadings(PerioExam perioExam,List<PerioMeasure> listPerioMeasures,TimeSpan? timeout=null) {
			ApiOperation apiOperationGet=ApiRowTables.Get<PerioExam>().Get!;
			SavePerioExamRequest savePerioExamRequest=new SavePerioExamRequest { Measures=ToReadings(listPerioMeasures) };
			Dictionary<string,long> dictPath=ClinicalCalls.Path("PerioExamNum",perioExam.PerioExamNum);
			ApiResponse<PerioExamWhole> apiResponse;
			try {
				//An earlier save without an answer may be stored, and would look like another user's: it is sent again first, as it was.
				ApiResponse<PerioExamWhole>? apiResponseKept=ClinicalCalls.FinishKept<PerioExamWhole>(perioExam,ApiOperations.SavePerioExam,dictPath,savePerioExamRequest,
					out bool isSame,timeout);
				if(apiResponseKept!=null) {
					perioExam.DateTMeasureEdit=ToTime(apiResponseKept.Value!);
					if(isSame) {
						return true;
					}
				}
				ApiResponse<JsonObject> apiResponseGet=ClinicalCalls.Read<JsonObject>(apiOperationGet,dictPath);
				if(apiResponseGet.ETag=="") {
					throw ApiRowValues.MakeInvalidAnswer(apiOperationGet.OperationId,"its ETag");
				}
				if(ClinicalCalls.ToRow<PerioExam>(apiResponseGet.Value!,apiOperationGet).DateTMeasureEdit!=perioExam.DateTMeasureEdit) {
					return false;
				}
				apiResponse=ClinicalCalls.Save<PerioExamWhole>(perioExam,ApiOperations.SavePerioExam,savePerioExamRequest,dictPath,() => apiResponseGet.ETag,what:WHAT,
					timeout:timeout);
			}
			catch(ApiPreconditionFailedException) {//changed between the read and the save
				return false;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return false;
			}
			perioExam.DateTMeasureEdit=ToTime(apiResponse.Value!);
			return true;
		}

		///<summary>Makes these teeth, and no others, the skipped ones of the exam.</summary>
		public static void SetSkipped(long perioExamNum,List<int> listSkippedTeeth) {
			PerioExam perioExam=new PerioExam { PerioExamNum=perioExamNum };
			ClinicalCalls.Save<PerioExamWhole>(new object(),ApiOperations.SetPerioExamSkippedTeeth,new SetPerioExamSkippedTeethRequest { ToothNums=ToTeeth(listSkippedTeeth) },
				ClinicalCalls.Path("PerioExamNum",perioExamNum),() => ClinicalCalls.ReadETag(perioExam,null,WHAT),what:WHAT);
		}

		///<summary>Adds to the exam's skipped teeth what was marked here, and takes away what was unmarked: listSkippedTeeth beside listSkippedTeethShown, those that the window showed before. What somebody else marked
		///or unmarked since stays. Returns the skipped teeth as they are stored now. Throws ApiException.</summary>
		public static List<int> ChangeSkipped(long perioExamNum,long patNum,List<int> listSkippedTeeth,List<int> listSkippedTeethShown) {
			ApiOperation apiOperation=ApiOperations.SetPerioExamSkippedTeeth;
			for(int i=1;;i++) {
				PerioChartExamsItem perioChartExamsItem=ClinicalCalls.Read<PerioChart>(ApiOperations.GetPerioChart,ClinicalCalls.Path("PatNum",patNum)).Value!.Exams.Find(x => x.PerioExamNum==perioExamNum)
					??throw SetupListCalls.MakeChangedElsewhere(apiOperation,WHAT);//deleted
				List<int> listTeeth=PerioMeasures.MergeSkipped(perioChartExamsItem.SkippedTeeth,listSkippedTeeth,listSkippedTeethShown);
				if(listTeeth.SequenceEqual(ToTeeth(perioChartExamsItem.SkippedTeeth))) {
					return listTeeth;//somebody else did the same
				}
				try {
					return ToTeeth(ClinicalCalls.Save<PerioExamWhole>(new object(),apiOperation,new SetPerioExamSkippedTeethRequest { ToothNums=listTeeth },ClinicalCalls.Path("PerioExamNum",perioExamNum),
						() => perioChartExamsItem.ETag,what:WHAT).Value!.SkippedTeeth);
				}
				catch(ApiPreconditionFailedException) when(i<COUNT_TRIES_MAX) {
					//changed between the read and the save: the same change to what is there now
				}
			}
		}

		///<summary>Saves what changed of the exam's date, provider and note, whatever another user changed of the others. False when nothing changed.</summary>
		public static bool Update(PerioExam perioExam,PerioExam perioExamOld) {
			ClinicalCalls.IsRouted();//throws when the API cannot be used
			ApiRowTable apiRowTable=ApiRowTables.Get<PerioExam>();
			PerioExam perioExamNew=perioExam.Copy();
			perioExamNew.DateTMeasureEdit=perioExamOld.DateTMeasureEdit;//the API's
			List<ApiRowField> listChanged=PatientCalls.GetChanged(apiRowTable,perioExamNew,perioExamOld);
			PatientCalls.SaveChanged(apiRowTable,perioExamNew,listChanged,perioExamOld,WHAT);
			return listChanged.Count>0;
		}

		#region Values
		private static DateTime ToTime(PerioExamWhole perioExamWhole) {
			return PracticeClock.FromApi(perioExamWhole.DateTMeasureEdit);
		}

		private static List<int> ToTeeth(List<int> listTeeth) {
			return listTeeth.Distinct().OrderBy(x => x).ToList();
		}

		private static List<ApiPerioReading> ToReadings(List<PerioMeasure> listPerioMeasures) {
			return listPerioMeasures.Select(x => new ApiPerioReading { SequenceType=x.SequenceType.ToString(),IntTooth=x.IntTooth,ToothValue=x.ToothValue,MBvalue=x.MBvalue,
				Bvalue=x.Bvalue,DBvalue=x.DBvalue,MLvalue=x.MLvalue,Lvalue=x.Lvalue,DLvalue=x.DLvalue }).ToList();
		}

		internal static PerioMeasure ToMeasure(ApiPerioReading apiPerioReading,long perioExamNum) {
			return new PerioMeasure { PerioExamNum=perioExamNum,SequenceType=Enum.Parse<PerioSequenceType>(apiPerioReading.SequenceType),IntTooth=apiPerioReading.IntTooth,
				ToothValue=apiPerioReading.ToothValue??-1,MBvalue=apiPerioReading.MBvalue??-1,Bvalue=apiPerioReading.Bvalue??-1,DBvalue=apiPerioReading.DBvalue??-1,
				MLvalue=apiPerioReading.MLvalue??-1,Lvalue=apiPerioReading.Lvalue??-1,DLvalue=apiPerioReading.DLvalue??-1 };
		}
		#endregion Values
	}
}
