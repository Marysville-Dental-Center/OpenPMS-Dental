using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;
using System.Linq;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Cvxs{
		//If this table type will exist as cached data, uncomment the CachePattern region below.
		/*
		#region CachePattern

		private class CvxCache : CacheListAbs<Cvx> {
			protected override List<Cvx> GetCacheFromDb() {
				string command="SELECT * FROM Cvx ORDER BY ItemOrder";
				return Crud.CvxCrud.SelectMany(command);
			}
			protected override List<Cvx> TableToList(DataTable table) {
				return Crud.CvxCrud.TableToList(table);
			}
			protected override Cvx Copy(Cvx Cvx) {
				return Cvx.Clone();
			}
			protected override DataTable ListToTable(List<Cvx> listCvxs) {
				return Crud.CvxCrud.ListToTable(listCvxs,"Cvx");
			}
			protected override void FillCacheIfNeeded() {
				Cvxs.GetTableFromCache(false);
			}
			protected override bool IsInListShort(Cvx Cvx) {
				return !Cvx.IsHidden;
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static CvxCache _CvxCache=new CvxCache();

		///<summary>A list of all Cvxs. Returns a deep copy.</summary>
		public static List<Cvx> ListDeep {
			get {
				return _CvxCache.ListDeep;
			}
		}

		///<summary>A list of all visible Cvxs. Returns a deep copy.</summary>
		public static List<Cvx> ListShortDeep {
			get {
				return _CvxCache.ListShortDeep;
			}
		}

		///<summary>A list of all Cvxs. Returns a shallow copy.</summary>
		public static List<Cvx> ListShallow {
			get {
				return _CvxCache.ListShallow;
			}
		}

		///<summary>A list of all visible Cvxs. Returns a shallow copy.</summary>
		public static List<Cvx> ListShort {
			get {
				return _CvxCache.ListShallowShort;
			}
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_CvxCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_CvxCache.FillCacheFromTable(table);
				return table;
			}
			return _CvxCache.GetTableFromCache(doRefreshCache);
		}

		#endregion
		*/

		///<summary></summary>
		public static long Insert(Cvx cvx){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				cvx.CvxNum=Meth.GetLong(MethodBase.GetCurrentMethod(),cvx);
				return cvx.CvxNum;
			}
			return Crud.CvxCrud.Insert(cvx);
		}

		///<summary></summary>
		public static void Update(Cvx cvx) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),cvx);
				return;
			}
			Crud.CvxCrud.Update(cvx);
		}

		public static List<Cvx> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Cvx>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return ListApi(null);
			}
			string command="SELECT * FROM cvx";			
			return Crud.CvxCrud.SelectMany(command);
		}

		///<summary>Returns a list of just the codes for use in update or insert logic.</summary>
		public static List<string> GetAllCodes() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<string>>(MethodBase.GetCurrentMethod());
			}
			List<string> listCvxCodes=new List<string>();
			string command="SELECT CvxCode FROM cvx";
			DataTable table=DataCore.GetTable(command);
			for(int i=0;i<table.Rows.Count;i++){
				listCvxCodes.Add(table.Rows[i][0].ToString());
			}
			return listCvxCodes;
		}

		///<summary>The names of the vaccine codes that the practice's list has, by code.</summary>
		public static Dictionary<string,string> GetNames(List<string> listCodes) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Dictionary<string,string>>(MethodBase.GetCurrentMethod(),listCodes);
			}
			if(listCodes.Count==0) {
				return new Dictionary<string,string>();
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return GetNamesApi(listCodes);
			}
			string command="SELECT * FROM cvx WHERE CvxCode IN("+string.Join(",",listCodes.Select(x => "'"+POut.String(x)+"'"))+") ORDER BY CvxNum";
			return Crud.CvxCrud.SelectMany(command).GroupBy(x => x.CvxCode).ToDictionary(x => x.Key,x => x.First().Description);
		}

		///<summary>One code is asked for by itself; of several the whole list is read, which has a few hundred.</summary>
		private static Dictionary<string,string> GetNamesApi(List<string> listCodes) {
			Meth.NoCheckMiddleTierRole();
			return ListApi(listCodes.Count==1 ? listCodes[0] : null).Where(x => listCodes.Contains(x.CvxCode)).GroupBy(x => x.CvxCode).ToDictionary(x => x.Key,x => x.First().Description);
		}

		///<summary>READS-CLINICAL: by their numbers. Null for every code. rowsMax: no more than so many.</summary>
		private static List<Cvx> ListApi(string cvxCode,int rowsMax=int.MaxValue) {
			Meth.NoCheckMiddleTierRole();
			const int countPage=1000;
			List<Cvx> listCvxs=new List<Cvx>();
			for(int offset=0;listCvxs.Count<rowsMax;offset+=countPage) {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { KeyValuePair.Create("Limit",Math.Min(countPage,rowsMax).ToString()) };
				if(offset>0) {
					listQuery.Add(KeyValuePair.Create("Offset",offset.ToString()));
				}
				if(cvxCode!=null) {
					listQuery.Add(KeyValuePair.Create("CvxCode",cvxCode));
				}
				Api.CvxList cvxList=Api.SetupLists.SetupListCalls.Send<Api.CvxList>(new Api.ApiCall(Api.ApiOperations.ListCvxs) { Query=listQuery }).Value;
				listCvxs.AddRange(cvxList.Items.Select(x => new Cvx { CvxNum=x.CvxNum??0,CvxCode=x.CvxCode??"",Description=x.Description??"" }));
				if(string.IsNullOrEmpty(cvxList.Next) || cvxList.Items.Count==0) {
					break;
				}
			}
			return listCvxs.OrderBy(x => x.CvxNum).ToList();
		}

		///<summary>Null without a code, for which nobody is asked.</summary>
		private static Cvx GetByCodeApi(string cvxCode) {
			Meth.NoCheckMiddleTierRole();
			if(string.IsNullOrWhiteSpace(cvxCode)) {
				return null;
			}
			return (Api.SetupLists.CodeSystemReads.GetWholeIfRemembering(() => ListApi(null))??ListApi(cvxCode.TrimEnd())).Find(x => DatabaseText.IsSame(x.CvxCode,cvxCode));
		}

		///<summary>Whether the practice's list has any.</summary>
		public static bool HasCodes() {
			Meth.NoCheckMiddleTierRole();
			return Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical) ? ListApi(null,rowsMax:1).Count>0 : GetCodeCount()>0;
		}

		///<summary>Gets one Cvx object directly from the database by CodeValue.  If code does not exist, returns null.</summary>
		public static Cvx GetByCode(string cvxCode) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Cvx>(MethodBase.GetCurrentMethod(),cvxCode);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return GetByCodeApi(cvxCode);
			}
			string command="SELECT * FROM cvx WHERE CvxCode='"+POut.String(cvxCode)+"'";
			return Crud.CvxCrud.SelectOne(command);
		}

		///<summary>Gets one Cvx by CvxNum directly from the db.</summary>
		public static Cvx GetOneFromDb(string cvxCode) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Cvx>(MethodBase.GetCurrentMethod(),cvxCode);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return GetByCodeApi(cvxCode);
			}
			string command="SELECT * FROM cvx WHERE CvxCode='"+POut.String(cvxCode)+"'";
			return Crud.CvxCrud.SelectOne(command);
		}

		///<summary>Directly from db.</summary>
		public static bool CodeExists(string cvxCode) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),cvxCode);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return GetByCodeApi(cvxCode)!=null;
			}
			string command="SELECT COUNT(*) FROM cvx WHERE CvxCode='"+POut.String(cvxCode)+"'";
			string count=Db.GetCount(command);
			if(count=="0") {
				return false;
			}
			return true;
		}

		///<summary>Returns the total count of CVX codes.  CVS codes cannot be hidden, but might in the future be set active/inactive using the IsActive flag.</summary>
		public static long GetCodeCount() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod());
			}
			string command="SELECT COUNT(*) FROM cvx";
			return PIn.Long(Db.GetCount(command));
		}

		public static List<Cvx> GetBySearchText(string searchText) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Cvx>>(MethodBase.GetCurrentMethod(),searchText);
			}
			List<string> listSearchTokens=searchText.Split(' ').ToList();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL: listCvxs has no search; the list is short
				return ListApi(null).FindAll(x => listSearchTokens.All(y => DatabaseText.Contains(x.CvxCode,y) || DatabaseText.Contains(x.Description,y)));
			}
			string command=@"SELECT * FROM cvx WHERE ";
			for(int i=0;i<listSearchTokens.Count;i++) {
				if(i>0){
					command+="AND ";
				}
				command+="(CvxCode LIKE '%"+POut.String(listSearchTokens[i])+"%' OR Description LIKE '%"+POut.String(listSearchTokens[i])+"%') ";
			}
			return Crud.CvxCrud.SelectMany(command);
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<Cvx> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Cvx>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM cvx WHERE PatNum = "+POut.Long(patNum);
			return Crud.CvxCrud.SelectMany(command);
		}

		///<summary>Gets one Cvx from the db.</summary>
		public static Cvx GetOne(long cvxNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<Cvx>(MethodBase.GetCurrentMethod(),cvxNum);
			}
			return Crud.CvxCrud.SelectOne(cvxNum);
		}

		///<summary></summary>
		public static void Delete(long cvxNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),cvxNum);
				return;
			}
			string command= "DELETE FROM cvx WHERE CvxNum = "+POut.Long(cvxNum);
			Db.NonQ(command);
		}
		*/
	}
}