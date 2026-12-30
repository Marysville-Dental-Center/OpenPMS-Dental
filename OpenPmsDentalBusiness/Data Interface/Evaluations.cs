using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Evaluations{
		/*
		///<summary></summary>
		public static List<Evaluation> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Evaluation>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM evaluation WHERE PatNum = "+POut.Long(patNum);
			return Crud.EvaluationCrud.SelectMany(command);
		}
		*/
		///<summary>Gets one Evaluation from the db.</summary>
		public static Evaluation GetOne(long evaluationNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<Evaluation>(MethodBase.GetCurrentMethod(),evaluationNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SCHOOL
				return Api.Rows.ApiRows.Get<Evaluation>(evaluationNum);
			}
			return Crud.EvaluationCrud.SelectOne(evaluationNum);
		}

		///<summary>Gets all Evaluations from the DB.  Multiple filters are available.  Dates must be valid before calling this.</summary>
		public static DataTable GetFilteredList(DateTime dateStart,DateTime dateEnd,string lastName,string firstName,long uniqueID,long courseNum,long instructorNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateStart,dateEnd,lastName,firstName,uniqueID,courseNum,instructorNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SCHOOL
				return Api.SetupLists.SchoolReads.GetEvaluations(dateStart,dateEnd,lastName,firstName,uniqueID,courseNum,instructorNum);
			}
			string command="SELECT evaluation.EvaluationNum,evaluation.EvalTitle,evaluation.DateEval,evaluation.StudentNum,evaluation.InstructNum,"
			+"stu.LName,stu.FName,"+SchoolCourses.GetSqlCourseID()+",gradingscale.Description,evaluation.OverallGradeShowing FROM evaluation "
				+"INNER JOIN provider ins ON ins.ProvNum=evaluation.InstructNum "
				+"INNER JOIN provider stu ON stu.ProvNum=evaluation.StudentNum "
				+"LEFT JOIN schoolcourse ON schoolcourse.SchoolCourseNum=evaluation.SchoolCourseNum "
				+"INNER JOIN gradingscale ON gradingscale.GradingScaleNum=evaluation.GradingScaleNum "
				+"WHERE TRUE";
			if(!String.IsNullOrWhiteSpace(lastName)) {
				command+=" AND stu.LName LIKE '%"+POut.String(lastName)+"%'";
			}
			if(!String.IsNullOrWhiteSpace(firstName)) {
				command+=" AND stu.FName LIKE '%"+POut.String(firstName)+"%'";
			}
			if(uniqueID!=0) {
				command+=" AND evaluation.StudentNum = '"+POut.Long(uniqueID)+"'";
			}
			if(courseNum!=0) {
				command+=" AND schoolcourse.SchoolCourseNum = '"+POut.Long(courseNum)+"'";
			}
			if(instructorNum!=0) {
				command+=" AND evaluation.InstructNum = '"+POut.Long(instructorNum)+"'";
			}
			command+=" AND evaluation.DateEval BETWEEN "+POut.Date(dateStart)+" AND "+POut.Date(dateEnd);
			command+=" ORDER BY DateEval,LName";
			return Db.GetTable(command);
		}

		///<summary>Whether the user sees only the evaluations that they gave: whoever has not the permission for all of them. As the list of evaluations.</summary>
		public static bool IsOwnOnly() {
			Meth.NoCheckMiddleTierRole();
			return !GroupPermissions.HasPermission(Security.CurUser,EnumPermType.AdminDentalEvaluations,0);
		}

		///<summary>For the report: the instructors that were chosen, or the user alone (IsOwnOnly).</summary>
		private static List<long> GetInstructorNumsShown(List<long> instructorNums) {
			return IsOwnOnly() ? new List<long> { Security.CurUser.ProvNum } : instructorNums;
		}

		///<summary>For the Evaluation Report: the students who have evaluations in these courses from these instructors. None given: all. A user who sees only their own evaluations gets the students of those.</summary>
		public static DataTable GetFilteredList(List<long> courseNums,List<long> instructorNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),courseNums,instructorNums);
			}
			instructorNums=GetInstructorNumsShown(instructorNums);
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SCHOOL
				return Api.SetupLists.SchoolReads.GetStudentsWithEvaluations(courseNums,instructorNums);
			}
			string command="SELECT DISTINCT evaluation.StudentNum,stu.LName,stu.FName FROM evaluation "
				+"INNER JOIN provider ins ON ins.ProvNum=evaluation.InstructNum "
				+"INNER JOIN provider stu ON stu.ProvNum=evaluation.StudentNum "
				+"LEFT JOIN schoolcourse ON schoolcourse.SchoolCourseNum=evaluation.SchoolCourseNum "
				+"WHERE TRUE";
			if(courseNums!=null && courseNums.Count!=0) {
				command+=" AND schoolcourse.SchoolCourseNum IN (";
				for(int i=0;i<courseNums.Count;i++) {
					command+="'"+POut.Long(courseNums[i])+"'";
					if(i!=courseNums.Count-1) {
						command+=",";
						continue;
					}
					command+=")";
				}
			}
			if(instructorNums!=null && instructorNums.Count!=0) {
				command+=" AND ins.ProvNum IN (";
				for(int i=0;i<instructorNums.Count;i++) {
					command+="'"+POut.Long(instructorNums[i])+"'";
					if(i!=instructorNums.Count-1) {
						command+=",";
						continue;
					}
					command+=")";
				}
			}
			command+=" ORDER BY LName,FName";
			return Db.GetTable(command);
		}

		///<summary>The rows of the Evaluation Report, by the student's name and the day: StudentName, DateEval, CourseID, InstructorName, EvalTitle, ScaleType, OverallGradeShowing, OverallGradeNumber.
		///schoolCourseNums, instructorNums: null for all, those of deleted courses too. A user who sees only their own evaluations gets those.</summary>
		public static DataTable GetForReport(DateTime dateStart,DateTime dateEnd,List<long> schoolCourseNums,List<long> instructorNums,List<long> studentNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateStart,dateEnd,schoolCourseNums,instructorNums,studentNums);
			}
			instructorNums=GetInstructorNumsShown(instructorNums);
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SCHOOL
				return Api.SetupLists.SchoolReads.GetForReport(dateStart,dateEnd,schoolCourseNums,instructorNums,studentNums);
			}
			string command="SELECT "+DbHelper.NameLF("students","ProvNum")+" StudentName,evaluation.DateEval,"
				+SchoolCourses.GetSqlCourseID("courses")+","+DbHelper.NameLF("instructors","ProvNum")+" InstructorName,"
				+"evaluation.EvalTitle,gradeScales.ScaleType,evaluation.OverallGradeShowing,evaluation.OverallGradeNumber"
				+" FROM evaluation"
				+" INNER JOIN provider students ON evaluation.StudentNum=students.ProvNum"
				+" INNER JOIN provider instructors ON evaluation.InstructNum=instructors.ProvNum"
				+" INNER JOIN gradingscale gradeScales ON evaluation.GradingScaleNum=gradeScales.GradingScaleNum"
				+" LEFT JOIN schoolcourse courses ON evaluation.SchoolCourseNum=courses.SchoolCourseNum"
				+" WHERE evaluation.DateEval BETWEEN "+POut.Date(dateStart)+" AND "+POut.Date(dateEnd);
			if(schoolCourseNums!=null) {
				command+=" AND evaluation.SchoolCourseNum IN("+string.Join(",",schoolCourseNums)+")";
			}
			if(instructorNums!=null) {
				command+=" AND evaluation.InstructNum IN("+string.Join(",",instructorNums)+")";
			}
			command+=" AND evaluation.StudentNum IN("+string.Join(",",studentNums)+")"
				+" ORDER BY StudentName,evaluation.DateEval";
			return Reports.GetTable(command);
		}

		///<summary></summary>
		public static long Insert(Evaluation evaluation){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				evaluation.EvaluationNum=Meth.GetLong(MethodBase.GetCurrentMethod(),evaluation);
				return evaluation.EvaluationNum;
			}
			ClinicalCalls.CheckDirect("Evaluations.Insert");//MA-ROUTE-CHART: SchoolSaves.SaveEvaluation
			return Crud.EvaluationCrud.Insert(evaluation);
		}

		///<summary>True when the stored grade number is not the calculated one, so it was typed over it.  The database keeps about six digits of a grade like 83.33333.</summary>
		public static bool IsGradeNumberOverridden(float gradeNumberCalculated,float gradeNumberStored) {
			Meth.NoCheckMiddleTierRole();
			return Math.Abs(gradeNumberCalculated-gradeNumberStored)>0.00002f*Math.Max(1,Math.Abs(gradeNumberCalculated));
		}

		///<summary>Inserts a new evaluation with its criteria.</summary>
		public static void InsertWithCriterions(Evaluation evaluation,List<EvaluationCriterion> listEvaluationCriterions) {
			Meth.NoCheckMiddleTierRole();
			evaluation.EvaluationNum=Insert(evaluation);
			for(int i=0;i<listEvaluationCriterions.Count;i++) {
				listEvaluationCriterions[i].EvaluationNum=evaluation.EvaluationNum;
				EvaluationCriterions.Insert(listEvaluationCriterions[i]);
			}
		}

		///<summary></summary>
		public static void Update(Evaluation evaluation){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),evaluation);
				return;
			}
			ClinicalCalls.CheckDirect("Evaluations.Update");
			Crud.EvaluationCrud.Update(evaluation);
		}

		///<summary></summary>
		public static void Delete(long evaluationNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),evaluationNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART: with its rows (bug 15)
				HealthSaves.DeleteRow<Evaluation>(evaluationNum);
				return;
			}
			string command= "DELETE FROM evaluation WHERE EvaluationNum = "+POut.Long(evaluationNum);
			Db.NonQ(command);
		}
	}
}