using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Clinical;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class EvaluationDefs{
		//If this table type will exist as cached data, uncomment the CachePattern region below and edit.
		/*
		#region CachePattern

		private class EvaluationDefCache : CacheListAbs<EvaluationDef> {
			protected override List<EvaluationDef> GetCacheFromDb() {
				string command="SELECT * FROM EvaluationDef ORDER BY ItemOrder";
				return Crud.EvaluationDefCrud.SelectMany(command);
			}
			protected override List<EvaluationDef> TableToList(DataTable table) {
				return Crud.EvaluationDefCrud.TableToList(table);
			}
			protected override EvaluationDef Copy(EvaluationDef EvaluationDef) {
				return EvaluationDef.Clone();
			}
			protected override DataTable ListToTable(List<EvaluationDef> listEvaluationDefs) {
				return Crud.EvaluationDefCrud.ListToTable(listEvaluationDefs,"EvaluationDef");
			}
			protected override void FillCacheIfNeeded() {
				EvaluationDefs.GetTableFromCache(false);
			}
			protected override bool IsInListShort(EvaluationDef EvaluationDef) {
				return !EvaluationDef.IsHidden;
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static EvaluationDefCache _EvaluationDefCache=new EvaluationDefCache();

		///<summary>A list of all EvaluationDefs. Returns a deep copy.</summary>
		public static List<EvaluationDef> ListDeep {
			get {
				return _EvaluationDefCache.ListDeep;
			}
		}

		///<summary>A list of all visible EvaluationDefs. Returns a deep copy.</summary>
		public static List<EvaluationDef> ListShortDeep {
			get {
				return _EvaluationDefCache.ListShortDeep;
			}
		}

		///<summary>A list of all EvaluationDefs. Returns a shallow copy.</summary>
		public static List<EvaluationDef> ListShallow {
			get {
				return _EvaluationDefCache.ListShallow;
			}
		}

		///<summary>A list of all visible EvaluationDefs. Returns a shallow copy.</summary>
		public static List<EvaluationDef> ListShort {
			get {
				return _EvaluationDefCache.ListShallowShort;
			}
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_EvaluationDefCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_EvaluationDefCache.FillCacheFromTable(table);
				return table;
			}
			return _EvaluationDefCache.GetTableFromCache(doRefreshCache);
		}

		#endregion
		*/

		///<summary>Gets all EvaluationDefs from the DB.</summary>
		public static List<EvaluationDef> Refresh(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EvaluationDef>>(MethodBase.GetCurrentMethod());
			}
			string command="SELECT * FROM evaluationdef";
			return Crud.EvaluationDefCrud.SelectMany(command);
		}

		///<summary>Gets all EvaluationDefs from the DB that are attached to the specified course. If course is blank then it will get all of the defs.</summary>
		public static DataTable GetAllByCourse(long schoolCourseNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),schoolCourseNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return MakeTable(ApiRows.List(schoolCourseNum==0 ? null : new EvaluationDefFilter { SchoolCourseNum=schoolCourseNum }),schoolCourseNum);
			}
			string command="SELECT evaluationdef.EvaluationDefNum, evaluationdef.EvalTitle, "+SchoolCourses.GetSqlCourseID()+" FROM evaluationdef "
				+"LEFT JOIN schoolcourse ON schoolcourse.SchoolCourseNum=evaluationdef.SchoolCourseNum "
				+"WHERE evaluationdef.SchoolCourseNum!=0";//0: a new one that is not saved yet
			if(schoolCourseNum!=0) {
				command+=" AND schoolcourse.SchoolCourseNum = '"+POut.Long(schoolCourseNum)+"'";
			}
			command+=" ORDER BY CourseID,EvalTitle";
			return Db.GetTable(command);
		}

		///<summary>READS-SETUP: the forms with the ID of their course, which is in memory, as GetAllByCourse's statement joins them.</summary>
		private static DataTable MakeTable(List<EvaluationDef> listEvaluationDefs,long schoolCourseNum) {
			DataTable table=new DataTable();
			table.Columns.Add("EvaluationDefNum",typeof(long));
			table.Columns.Add("EvalTitle");
			table.Columns.Add("CourseID");
			Dictionary<long,string> dictionaryCourseIDs=SchoolCourses.GetDeepCopy().ToDictionary(x => x.SchoolCourseNum,x => x.CourseID);
			foreach((EvaluationDef evaluationDef,string courseID) in listEvaluationDefs
				.Where(x => x.SchoolCourseNum!=0 && (schoolCourseNum==0 || dictionaryCourseIDs.ContainsKey(schoolCourseNum)))//0: a new one that is not saved yet
				.Select(x => (x,dictionaryCourseIDs.TryGetValue(x.SchoolCourseNum,out string courseIDFound) ? courseIDFound : Lans.g("SchoolCourses","(deleted course)")))
				.OrderBy(x => x.Item2,DatabaseText.Comparer).ThenBy(x => x.Item1.EvalTitle,DatabaseText.Comparer))
			{
				table.Rows.Add(evaluationDef.EvaluationDefNum,evaluationDef.EvalTitle,courseID);
			}
			return table;
		}

		///<summary>Gets one EvaluationDef from the db.</summary>
		public static EvaluationDef GetOne(long evaluationDefNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<EvaluationDef>(MethodBase.GetCurrentMethod(),evaluationDefNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.Get<EvaluationDef>(evaluationDefNum);
			}
			return Crud.EvaluationDefCrud.SelectOne(evaluationDefNum);
		}

		///<summary></summary>
		public static long Insert(EvaluationDef evaluationDef){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				evaluationDef.EvaluationDefNum=Meth.GetLong(MethodBase.GetCurrentMethod(),evaluationDef);
				return evaluationDef.EvaluationDefNum;
			}
			ClinicalCalls.CheckDirect("EvaluationDefs.Insert");//MA-ROUTE-CHART: SchoolSaves.SaveEvaluationDef
			return Crud.EvaluationDefCrud.Insert(evaluationDef);
		}

		///<summary></summary>
		public static void Update(EvaluationDef evaluationDef){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),evaluationDef);
				return;
			}
			ClinicalCalls.CheckDirect("EvaluationDefs.Update");
			Crud.EvaluationDefCrud.Update(evaluationDef);
		}

		///<summary>Deletes an EvaluationDef and all EvaluationCriterionDefs attached to it.</summary>
		public static void Delete(long evaluationDefNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),evaluationDefNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART: with its rows
				HealthSaves.DeleteRow<EvaluationDef>(evaluationDefNum);
				return;
			}
			string command= "DELETE FROM evaluationdef WHERE EvaluationDefNum = "+POut.Long(evaluationDefNum);
			Db.NonQ(command);
			command= "DELETE FROM evaluationcriteriondef WHERE EvaluationDefNum = "+POut.Long(evaluationDefNum);
			Db.NonQ(command);
		}
	}
}