using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using System.Linq;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class SchoolCourses {
		#region CachePattern

		private class SchoolCourseCache : CacheListAbs<SchoolCourse> {
			protected override List<SchoolCourse> GetCacheFromDb() {
				string command=
					"SELECT * FROM schoolcourse "
					+"ORDER BY CourseID";
				return Crud.SchoolCourseCrud.SelectMany(command);
			}
			protected override List<SchoolCourse> TableToList(DataTable table) {
				return Crud.SchoolCourseCrud.TableToList(table);
			}
			protected override SchoolCourse Copy(SchoolCourse schoolCourse) {
				return schoolCourse.Copy();
			}
			protected override DataTable ListToTable(List<SchoolCourse> listSchoolCourses) {
				return Crud.SchoolCourseCrud.ListToTable(listSchoolCourses,"SchoolCourse");
			}
			protected override void FillCacheIfNeeded() {
				SchoolCourses.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static SchoolCourseCache _schoolCourseCache=new SchoolCourseCache();

		public static List<SchoolCourse> GetDeepCopy(bool isShort=false) {
			return _schoolCourseCache.GetDeepCopy(isShort);
		}

		public static SchoolCourse GetFirstOrDefault(Func<SchoolCourse,bool> funcMatch,bool isShort=false) {
			return _schoolCourseCache.GetFirstOrDefault(funcMatch,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_schoolCourseCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_schoolCourseCache.FillCacheFromTable(table);
				return table;
			}
			return _schoolCourseCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_schoolCourseCache.ClearCache();
		}
		#endregion

		///<summary></summary>
		public static void Update(SchoolCourse schoolCourse){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),schoolCourse);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				ApiRows.Update(schoolCourse);
				return;
			}
			Crud.SchoolCourseCrud.Update(schoolCourse);
		}

		///<summary></summary>
		public static long Insert(SchoolCourse schoolCourse) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				schoolCourse.SchoolCourseNum=Meth.GetLong(MethodBase.GetCurrentMethod(),schoolCourse);
				return schoolCourse.SchoolCourseNum;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				return ApiRows.Insert(schoolCourse);
			}
			return Crud.SchoolCourseCrud.Insert(schoolCourse);
		}

		///<summary></summary>
		public static void InsertOrUpdate(SchoolCourse schoolCourse, bool isNew){
			Meth.NoCheckMiddleTierRole();
			//if(IsRepeating && DateTask.Year>1880){
			//	throw new Exception(Lans.g(this,"Task cannot be tagged repeating and also have a date."));
			//}
			if(isNew){
				Insert(schoolCourse);
			}
			else{
				Update(schoolCourse);
			}
		}

		///<summary>What keeps a course from being deleted, in the order it is said; the API's kinds.</summary>
		private static readonly string[] _arrayKindsInUse=new[] { "ReqNeeded","ReqStudent","EvaluationDef","Evaluation" };

		///<summary>"" for a kind the program does not know.</summary>
		private static string GetTextInUse(string kind) {
			switch(kind) {
				case "ReqNeeded":
					return Lans.g("SchoolCourses","Course already in use by 'requirements needed' table.");
				case "ReqStudent":
					return Lans.g("SchoolCourses","Course already in use by 'student requirements' table.");
				case "EvaluationDef":
					return Lans.g("SchoolCourses","Course is in use by evaluation forms.");
				case "Evaluation":
					return Lans.g("SchoolCourses","Course is in use by evaluations.");
				default:
					return "";
			}
		}

		///<summary>Throws, with the reason for the user, while something has the course.</summary>
		public static void Delete(long courseNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),courseNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART: refused in the program's words while it is in use
				try {
					HealthSaves.DeleteRow<SchoolCourse>(courseNum);
				}
				catch(Api.ApiInUseException ex) when(ex.UsedByKinds.Any(x => GetTextInUse(x.kind)!="")) {
					string kind=_arrayKindsInUse.First(x => ex.UsedByKinds.Any(y => y.kind==x));
					throw new Exception(GetTextInUse(kind),ex);
				}
				return;
			}
			string command;
			//An evaluation form or an evaluation would have a course that no longer exists.
			foreach(string kind in _arrayKindsInUse) {
				command="SELECT COUNT(*) FROM "+kind.ToLowerInvariant()+" WHERE SchoolCourseNum = "+POut.Long(courseNum);//the kinds are the names of the tables
				if(Db.GetCount(command)!="0") {
					throw new Exception(GetTextInUse(kind));
				}
			}
			//delete---------------------------------------------------------------------------------------------
			command= "DELETE from schoolcourse WHERE SchoolCourseNum = '"
				+POut.Long(courseNum)+"'";
 			Db.NonQ(command);
		}

		///<summary>Description is CourseID Descript.</summary>
		public static string GetDescript(long schoolCourseNum) {
			Meth.NoCheckMiddleTierRole();
			SchoolCourse schoolCourse=GetFirstOrDefault(x => x.SchoolCourseNum==schoolCourseNum);
			if (schoolCourse==null) {
				return "";
			}
			return GetDescript(schoolCourse);
		}

		public static string GetDescript(SchoolCourse schoolCourse){
			Meth.NoCheckMiddleTierRole();
			return schoolCourse.CourseID+" "+schoolCourse.Descript;
		}

		///<summary>For a list of evaluations or their forms, joined with LEFT JOIN: the course's ID, or that it was deleted, which was possible while something still had it.</summary>
		public static string GetSqlCourseID(string aliasCourse="schoolcourse") {
			Meth.NoCheckMiddleTierRole();
			return "IFNULL("+aliasCourse+".CourseID,'"+POut.String(Lans.g("SchoolCourses","(deleted course)"))+"') CourseID";
		}

		public static string GetCourseID(long schoolCourseNum) {
			Meth.NoCheckMiddleTierRole();
			SchoolCourse schoolCourse=GetFirstOrDefault(x => x.SchoolCourseNum==schoolCourseNum);
			if (schoolCourse==null) {
				return "";
			}
			return schoolCourse.CourseID;
		}
	}

}