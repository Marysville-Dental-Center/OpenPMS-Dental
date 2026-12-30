// READS-SETUP and READS-SCHOOL (docs/port-notes/READS-SCHOOL.md): what the dental school's windows show, through the OpenPMS API: requirements, evaluations and their report, grading scales in use.
// Students and instructors are providers, and courses are a list too: both are in memory, so an answer needs no names.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class SchoolReads {
		///<summary>ReqStudents.RefreshOneStudent: a student's requirements by course and text, each with the patient's name and the appointment as the window shows them.</summary>
		public static DataTable GetRequirements(long provNum) {
			StudentRequirements studentRequirements=SetupListCalls.Send<StudentRequirements>(new ApiCall(ApiOperations.ListStudentRequirements) { 
				Query=new[] { KeyValuePair.Create("ProvNum",provNum.ToString(CultureInfo.InvariantCulture)) } }).Value!;
			DataTable table=new DataTable();
			foreach(string column in new[] { "appointment","course","done","patient","ReqStudentNum","requirement" }) {
				table.Columns.Add(column);
			}
			foreach(StudentRequirement studentRequirement in studentRequirements.Items) {
				DateTime dateTimeAppt=PracticeClock.FromApi(studentRequirement.AptDateTime);
				table.Rows.Add(dateTimeAppt.Year>1880 ? dateTimeAppt.ToShortDateString()+" "+dateTimeAppt.ToShortTimeString()+" "+studentRequirement.ProcDescript : "",studentRequirement.CourseID,
					studentRequirement.DateCompleted?.Year>1880 ? "X" : "",
					PatientLogic.GetNameLF(studentRequirement.LName,studentRequirement.FName,studentRequirement.Preferred,studentRequirement.MiddleI),studentRequirement.ReqStudentNum,studentRequirement.Descript);
			}
			return table;
		}

		#region Requirements
		///<summary>ReqStudents.GetForAppt.</summary>
		public static List<ReqStudent> GetForAppointment(long aptNum) {
			return ApiRows.List(new ReqStudentFilter { AptNum=aptNum }).OrderBy(x => x.ProvNum).ThenBy(x => x.Descript,DatabaseText.Comparer).ThenBy(x => x.ReqStudentNum).ToList();
		}

		///<summary>ReqStudents.GetForCourseClass. 0: those of no class, or of no course, for which the list has no filter; an old row can be so, and a window without a class or a course shows it.</summary>
		public static List<ReqNeeded> GetNeeded(long schoolClassNum,long schoolCourseNum) {
			List<ReqNeeded> listReqNeededs=ApiRows.List(new ReqNeededFilter { SchoolClassNum=schoolClassNum==0 ? (long?)null : schoolClassNum,SchoolCourseNum=schoolCourseNum==0 ? (long?)null : schoolCourseNum });
			return listReqNeededs.FindAll(x => x.SchoolClassNum==schoolClassNum && x.SchoolCourseNum==schoolCourseNum).OrderBy(x => x.Descript,DatabaseText.Comparer).ThenBy(x => x.ReqNeededNum).ToList();
		}

		///<summary>ReqStudents.RefreshManyStudents: each student of the class with how many requirements of the course they have, and have done.</summary>
		public static List<ClassRequirementCount> GetClassCounts(long schoolClassNum,long schoolCourseNum) {
			if(schoolClassNum==0 || schoolCourseNum==0) {
				return new List<ClassRequirementCount>();
			}
			return SetupListCalls.Send<ClassRequirements>(new ApiCall(ApiOperations.ListClassRequirements) { Query=new[] {
				KeyValuePair.Create("SchoolClassNum",schoolClassNum.ToString(CultureInfo.InvariantCulture)),
				KeyValuePair.Create("SchoolCourseNum",schoolCourseNum.ToString(CultureInfo.InvariantCulture)) } }).Value!.Items;
		}
		#endregion Requirements

		#region Evaluations
		///<summary>An evaluation with what the database's questions join to it. One whose student or instructor is no provider any more is in none of them, as there.</summary>
		private sealed class Joined {
			public Evaluation Evaluation=null!;
			public Provider Student=null!;
			public Provider Instructor=null!;
			public string CourseID="";
		}

		private static IEnumerable<Joined> Join(List<Evaluation> listEvaluations) {
			Dictionary<long,Provider> dictProviders=Providers.GetWhere(x => true).ToDictionary(x => x.ProvNum);
			Dictionary<long,string> dictCourseIDs=SchoolCourses.GetDeepCopy().ToDictionary(x => x.SchoolCourseNum,x => x.CourseID);
			foreach(Evaluation evaluation in listEvaluations) {
				if(dictProviders.TryGetValue(evaluation.StudentNum,out Provider? providerStudent) && dictProviders.TryGetValue(evaluation.InstructNum,out Provider? providerInstructor)) {
					yield return new Joined { Evaluation=evaluation,Student=providerStudent,Instructor=providerInstructor,
						CourseID=dictCourseIDs.TryGetValue(evaluation.SchoolCourseNum,out string? courseID) ? courseID : Lans.g("SchoolCourses","(deleted course)") };
				}
			}
		}

		///<summary>A course that was deleted has no evaluations of its own in the database's questions: they join the course.</summary>
		private static IReadOnlyCollection<long>? ToExisting(IReadOnlyCollection<long>? schoolCourseNums) {
			return schoolCourseNums==null || schoolCourseNums.Count==0 ? null : SchoolCourses.GetDeepCopy().Select(x => x.SchoolCourseNum).Intersect(schoolCourseNums).ToList();
		}

		///<summary>None, or the 0 of a user who is no provider: no filter. The API then says who may not see them.</summary>
		private static IReadOnlyCollection<long>? NullIfNone(IReadOnlyCollection<long>? nums) {
			return nums==null || !nums.Any(x => x>0) ? null : nums;
		}

		///<summary>Evaluations.GetFilteredList of the Evaluations window.</summary>
		public static DataTable GetEvaluations(DateTime dateStart,DateTime dateEnd,string lastName,string firstName,long studentNum,long schoolCourseNum,long instructNum) {
			DataTable table=new DataTable();
			table.Columns.Add("EvaluationNum",typeof(long));
			table.Columns.Add("EvalTitle");
			table.Columns.Add("DateEval",typeof(DateTime));
			table.Columns.Add("StudentNum",typeof(long));
			table.Columns.Add("InstructNum",typeof(long));
			foreach(string column in new[] { "LName","FName","CourseID","Description","OverallGradeShowing" }) {
				table.Columns.Add(column);
			}
			List<Evaluation> listEvaluations=ApiRows.List(new EvaluationFilter { DateStart=dateStart,DateEnd=dateEnd,StudentNum=studentNum==0 ? (long?)null : studentNum,
				SchoolCourseNums=schoolCourseNum==0 ? null : ToExisting(new[] { schoolCourseNum }),InstructNums=instructNum==0 ? null : new[] { instructNum } });
			if(listEvaluations.Count==0) {
				return table;
			}
			Dictionary<long,string> dictScales=GradingScales.RefreshList().ToDictionary(x => x.GradingScaleNum,x => x.Description);
			foreach(Joined joined in Join(listEvaluations)
				.Where(x => dictScales.ContainsKey(x.Evaluation.GradingScaleNum) && (string.IsNullOrWhiteSpace(lastName) || DatabaseText.Contains(x.Student.LName,lastName))
					&& (string.IsNullOrWhiteSpace(firstName) || DatabaseText.Contains(x.Student.FName,firstName)))
				.OrderBy(x => x.Evaluation.DateEval).ThenBy(x => x.Student.LName,DatabaseText.Comparer).ThenBy(x => x.Evaluation.EvaluationNum))
			{
				table.Rows.Add(joined.Evaluation.EvaluationNum,joined.Evaluation.EvalTitle,joined.Evaluation.DateEval,joined.Evaluation.StudentNum,joined.Evaluation.InstructNum,joined.Student.LName,
					joined.Student.FName,joined.CourseID,dictScales[joined.Evaluation.GradingScaleNum],joined.Evaluation.OverallGradeShowing);
			}
			return table;
		}

		///<summary>Evaluations.GetFilteredList of the report's window: the students who have evaluations in these courses from these instructors. None given: all.</summary>
		public static DataTable GetStudentsWithEvaluations(IReadOnlyCollection<long>? schoolCourseNums,IReadOnlyCollection<long>? instructNums) {
			DataTable table=new DataTable();
			table.Columns.Add("StudentNum",typeof(long));
			table.Columns.Add("LName");
			table.Columns.Add("FName");
			foreach(Provider provider in Join(ApiRows.List(new EvaluationFilter { SchoolCourseNums=ToExisting(schoolCourseNums),InstructNums=NullIfNone(instructNums) })).Select(x => x.Student)
				.GroupBy(x => x.ProvNum).Select(x => x.First()).OrderBy(x => x.LName,DatabaseText.Comparer).ThenBy(x => x.FName,DatabaseText.Comparer).ThenBy(x => x.ProvNum))
			{
				table.Rows.Add(provider.ProvNum,provider.LName,provider.FName);
			}
			return table;
		}

		///<summary>Evaluations.GetForReport. schoolCourseNums, instructNums: null for all.</summary>
		public static DataTable GetForReport(DateTime dateStart,DateTime dateEnd,IReadOnlyCollection<long>? schoolCourseNums,IReadOnlyCollection<long>? instructNums,IReadOnlyCollection<long> studentNums) {
			DataTable table=new DataTable();
			table.Columns.Add("StudentName");
			table.Columns.Add("DateEval",typeof(DateTime));
			table.Columns.Add("CourseID");
			table.Columns.Add("InstructorName");
			table.Columns.Add("EvalTitle");
			table.Columns.Add("ScaleType",typeof(sbyte));//as the database gives it
			table.Columns.Add("OverallGradeShowing");
			table.Columns.Add("OverallGradeNumber",typeof(float));
			List<Evaluation> listEvaluations=ApiRows.List(new EvaluationFilter { DateStart=dateStart,DateEnd=dateEnd,SchoolCourseNums=schoolCourseNums,InstructNums=NullIfNone(instructNums) });
			if(listEvaluations.Count==0) {
				return table;
			}
			HashSet<long> hashSetStudents=studentNums.ToHashSet();
			Dictionary<long,EnumScaleType> dictScales=GradingScales.RefreshList().ToDictionary(x => x.GradingScaleNum,x => x.ScaleType);
			foreach((Joined joined,string name) in Join(listEvaluations).Where(x => hashSetStudents.Contains(x.Evaluation.StudentNum) && dictScales.ContainsKey(x.Evaluation.GradingScaleNum))
				.Select(x => (x,GetNameLF(x.Student))).OrderBy(x => x.Item2,DatabaseText.Comparer).ThenBy(x => x.x.Evaluation.DateEval).ThenBy(x => x.x.Evaluation.EvaluationNum))
			{
				table.Rows.Add(name,joined.Evaluation.DateEval,joined.CourseID,GetNameLF(joined.Instructor),joined.Evaluation.EvalTitle,(sbyte)dictScales[joined.Evaluation.GradingScaleNum],
					joined.Evaluation.OverallGradeShowing,joined.Evaluation.OverallGradeNumber);
			}
			return table;
		}

		///<summary>As DbHelper.NameLF.</summary>
		private static string GetNameLF(Provider provider) {
			return (provider.LName??"")+", "+(provider.FName??"");
		}

		///<summary>GradingScales.IsInUseByEvaluation.</summary>
		public static bool IsGradingScaleInUse(long gradingScaleNum) {
			return SetupListCalls.Send<GradingScaleWhole>(new ApiCall(ApiOperations.GetGradingScaleWhole) { PathValues=new Dictionary<string,long> { ["GradingScaleNum"]=gradingScaleNum } }).Value!.IsInUse==true;
		}
		#endregion Evaluations
	}
}
