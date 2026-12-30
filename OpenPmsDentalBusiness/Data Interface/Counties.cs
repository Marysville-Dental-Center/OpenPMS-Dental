using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness{
  ///<summary></summary>
	public class Counties{
		#region CachePattern
		///<summary>Filled from the lists in memory of the OpenPMS API, which hears of every change. A window that reads from the database reads there (Refresh, GetAll): no signal renews this.</summary>
		private class CountyCache:CacheListAbs<County> {
			protected override List<County> GetCacheFromDb() {
				return GetAll();
			}
			protected override List<County> TableToList(DataTable table) {
				return Crud.CountyCrud.TableToList(table);
			}
			protected override County Copy(County county) {
				County countyCopy=county.Copy();
				countyCopy.CountyNameOld=countyCopy.CountyName;
				return countyCopy;
			}
			protected override DataTable ListToTable(List<County> listCounties) {
				return Crud.CountyCrud.ListToTable(listCounties,"County");
			}
			protected override void FillCacheIfNeeded() {
				Counties.GetTableFromCache(false);
			}
		}

		private static CountyCache _countyCache=new CountyCache();

		///<summary>By name.</summary>
		public static List<County> GetDeepCopy(bool isShort=false) {
			return _countyCache.GetDeepCopy(isShort);
		}

		public static List<County> GetWhere(Predicate<County> match,bool isShort=false) {
			return _countyCache.GetWhere(match,isShort);
		}

		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		public static void FillCacheFromTable(DataTable table) {
			Meth.NoCheckMiddleTierRole();
			_countyCache.FillCacheFromTable(table);
		}

		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_countyCache.FillCacheFromTable(table);
				return table;
			}
			return _countyCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_countyCache.ClearCache();
		}
		#endregion CachePattern

		///<summary>Gets county names similar to the one provided.</summary>
		public static List<County> Refresh(string name){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<County>>(MethodBase.GetCurrentMethod(),name);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP: a county's name is typed for a patient, so it stays out of the call
				return GetAll().FindAll(x => DatabaseText.StartsWith(x.CountyName,name));
			}
			string command=
				"SELECT * from county "
				+"WHERE CountyName LIKE '"+POut.String(name)+"%' "
				+"ORDER BY CountyName";
			List<County> listCounties=Crud.CountyCrud.SelectMany(command);
			for(int i=0;i<listCounties.Count;i++) {
				listCounties[i].CountyNameOld=listCounties[i].CountyName;
			}
			return listCounties;
		}

		///<summary>Gets all counties.</summary>
		public static List<County> GetAll(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<County>>(MethodBase.GetCurrentMethod());
			}
			List<County> listCounties;
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				listCounties=ApiRows.List<County>().OrderBy(x => x.CountyName,DatabaseText.Comparer).ToList();
			}
			else {
				listCounties=Crud.CountyCrud.SelectMany("SELECT * from county ORDER BY CountyName");
			}
			for(int i=0;i<listCounties.Count;i++) {
				listCounties[i].CountyNameOld=listCounties[i].CountyName;
			}
			return listCounties;
		}

		///<summary>Gets an array of strings containing all the counties in alphabetical order.  Used for the screening interface which must be simpler than the usual interface.</summary>
		public static List<string> GetListNames(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<string>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return GetAll().Select(x => x.CountyName).ToList();
			}
			string command =
				"SELECT CountyName from county "
				+"ORDER BY CountyName";
			DataTable table=Db.GetTable(command);
			List<string> listStringNames=new List<string>();
			for(int i=0;i<table.Rows.Count;i++){
				listStringNames.Add(PIn.String(table.Rows[i]["CountyName"].ToString()));
			}
			return listStringNames;
		}

		///<summary>Why a county cannot be saved with this name, or "". countyNum is 0 for a new county; the county's own name never stands in the way,
		///so the case or an accent of its name can be corrected.</summary>
		public static string GetNameProblem(string countyName,long countyNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetString(MethodBase.GetCurrentMethod(),countyName,countyNum);
			}
			if(string.IsNullOrWhiteSpace(countyName)) {
				return "Please enter a county name.";
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return GetAll().Exists(x => x.CountyNum!=countyNum && DatabaseText.IsSame(x.CountyName,countyName)) ? "County name already exists. Duplicate not allowed." : "";
			}
			string command="SELECT COUNT(*) FROM county WHERE CountyName='"+POut.String(countyName)+"' AND CountyNum!="+POut.Long(countyNum);
			if(Db.GetCount(command)!="0") {
				return "County name already exists. Duplicate not allowed.";
			}
			return "";
		}

		///<summary>Need to make sure Countyname not already in db.</summary>
		public static long Insert(County county){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				county.CountyNum=Meth.GetLong(MethodBase.GetCurrentMethod(),county);
				return county.CountyNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.Rows.ApiRows.Insert(county);
			}
			return Crud.CountyCrud.Insert(county);
		}

		///<summary>Updates the Countyname and code in the County table, and also updates all patients that were using the oldCounty name.
		///countyOld is the row as the window loaded it: a routed save (MA-ROUTE-1) is refused when someone else changed it since; the OpenPMS API updates the
		///patients too.</summary>
		public static void Update(County county,County countyOld){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),county,countyOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Update(county,countyOld);
				return;
			}
			//Can't use CRUD here because we're updating by the OldCountyName
			string command = "UPDATE county SET "
				+"CountyName ='"  +POut.String(county.CountyName)+"'"
				+",CountyCode ='" +POut.String(county.CountyCode)+"'"
				+" WHERE CountyName = '"+POut.String(county.CountyNameOld)+"'";
			Db.NonQ(command);
			if(string.IsNullOrWhiteSpace(county.CountyNameOld)) {//the column takes spaces only for blank
				return;//A county saved without a name before names were checked: the patients with no county are not its patients.
			}
			//then, update all patients using that County
			command = "UPDATE patient SET "
				+"County ='"  +POut.String(county.CountyName)+"'"
				+" WHERE County = '"+POut.String(county.CountyNameOld)+"'";
			Db.NonQ(command);
		}

		///<summary>Must run UsedBy before running this.</summary>
		public static void Delete(County county){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),county);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				try {
					Api.Rows.ApiRows.Delete(county);
				}
				catch(Api.ApiInUseException ex) {//a patient moved there since UsedBy
					throw new Api.ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,
						Lans.g("FormCounties","Cannot delete County because it is already in use by the following patients: \r")
						+Api.SetupLists.SetupListRefusal.GetUsedBy(ex,"\r"),null,ex);
				}
				return;
			}
			string command= "DELETE from county WHERE CountyName = '"+POut.String(county.CountyName)+"'";
			Db.NonQ(command);
		}

		///<summary>Use before DeleteCur to determine if this County name is in use. Returns a formatted string that can be used to quickly display the names of all patients using the Countyname.</summary>
		public static string UsedBy(string countyName){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetString(MethodBase.GetCurrentMethod(),countyName);
			}
			if(RecordUseReads.IsAskedByDelete(Api.ApiArea.SetupLists)) {//READS-SETUP: deleteCounty refuses, with the names
				return "";
			}
			if(string.IsNullOrWhiteSpace(countyName)) {
				return "";//The patients without a county do not use a county without a name, which can then be deleted.
			}
			string command=
				"SELECT LName,FName FROM patient "
				+"WHERE County = '"+POut.String(countyName)+"'";
			DataTable table=Db.GetTable(command);
			if(table.Rows.Count==0) {
				return "";
			}
			string retVal="";
			for(int i=0;i<table.Rows.Count;i++){
				retVal+=PIn.String(table.Rows[i][0].ToString())+", "
					+PIn.String(table.Rows[i][1].ToString());
				if(i<table.Rows.Count-1){//if not the last row
					retVal+="\r";
				}
			}
			return retVal;
		}

		///<summary>Use before Insert to determine if this County name already exists. Also used when closing patient edit window to validate that the Countyname exists.</summary>
		public static bool DoesExist(string countyName){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),countyName);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {//PLAIN-READS: the list in memory
				return GetWhere(x => DatabaseText.IsSame(x.CountyName,countyName)).Count>0;
			}
			string command=
				"SELECT * FROM county "
				+"WHERE CountyName = '"+POut.String(countyName)+"' ";
			DataTable table=Db.GetTable(command);
			if(table.Rows.Count==0) {
				return false;
			}
			return true;
		}
	}

	

}













