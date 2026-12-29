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
	public class GradingScaleItems{
		//If this table type will exist as cached data, uncomment the CachePattern region below and edit.
		/*
		#region CachePattern

		private class GradingScaleItemCache : CacheListAbs<GradingScaleItem> {
			protected override List<GradingScaleItem> GetCacheFromDb() {
				string command="SELECT * FROM GradingScaleItem ORDER BY ItemOrder";
				return Crud.GradingScaleItemCrud.SelectMany(command);
			}
			protected override List<GradingScaleItem> TableToList(DataTable table) {
				return Crud.GradingScaleItemCrud.TableToList(table);
			}
			protected override GradingScaleItem Copy(GradingScaleItem GradingScaleItem) {
				return GradingScaleItem.Clone();
			}
			protected override DataTable ListToTable(List<GradingScaleItem> listGradingScaleItems) {
				return Crud.GradingScaleItemCrud.ListToTable(listGradingScaleItems,"GradingScaleItem");
			}
			protected override void FillCacheIfNeeded() {
				GradingScaleItems.GetTableFromCache(false);
			}
			protected override bool IsInListShort(GradingScaleItem GradingScaleItem) {
				return !GradingScaleItem.IsHidden;
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static GradingScaleItemCache _GradingScaleItemCache=new GradingScaleItemCache();

		///<summary>A list of all GradingScaleItems. Returns a deep copy.</summary>
		public static List<GradingScaleItem> ListDeep {
			get {
				return _GradingScaleItemCache.ListDeep;
			}
		}

		///<summary>A list of all visible GradingScaleItems. Returns a deep copy.</summary>
		public static List<GradingScaleItem> ListShortDeep {
			get {
				return _GradingScaleItemCache.ListShortDeep;
			}
		}

		///<summary>A list of all GradingScaleItems. Returns a shallow copy.</summary>
		public static List<GradingScaleItem> ListShallow {
			get {
				return _GradingScaleItemCache.ListShallow;
			}
		}

		///<summary>A list of all visible GradingScaleItems. Returns a shallow copy.</summary>
		public static List<GradingScaleItem> ListShort {
			get {
				return _GradingScaleItemCache.ListShallowShort;
			}
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_GradingScaleItemCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_GradingScaleItemCache.FillCacheFromTable(table);
				return table;
			}
			return _GradingScaleItemCache.GetTableFromCache(doRefreshCache);
		}

		#endregion
		*/

		///<summary>Gets all grading scale items ordered by GradeNumber descending.</summary>
		public static List<GradingScaleItem> Refresh(long gradingScaleNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<GradingScaleItem>>(MethodBase.GetCurrentMethod(),gradingScaleNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List(new GradingScaleItemFilter { GradingScaleNum=gradingScaleNum }).OrderByDescending(x => x.GradeNumber).ToList();
			}
			string command="SELECT * FROM gradingscaleitem WHERE GradingScaleNum = "+POut.Long(gradingScaleNum)
				+" ORDER BY GradeNumber DESC";
			return Crud.GradingScaleItemCrud.SelectMany(command);
		}

		///<summary>The items of all these scales by one question, each scale's in the order of Refresh.</summary>
		public static List<GradingScaleItem> GetForScales(List<long> listGradingScaleNums) {
			if(listGradingScaleNums.Count==0) {
				return new List<GradingScaleItem>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<GradingScaleItem>>(MethodBase.GetCurrentMethod(),listGradingScaleNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List<GradingScaleItem>().Where(x => listGradingScaleNums.Contains(x.GradingScaleNum)).OrderByDescending(x => x.GradeNumber).ToList();
			}
			string command="SELECT * FROM gradingscaleitem WHERE GradingScaleNum IN("+string.Join(",",listGradingScaleNums.Select(x => POut.Long(x)))+")"
				+" ORDER BY GradeNumber DESC";
			return Crud.GradingScaleItemCrud.SelectMany(command);
		}

		///<summary>Gets one GradingScaleItem from the db.</summary>
		public static GradingScaleItem GetOne(long gradingScaleItemNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<GradingScaleItem>(MethodBase.GetCurrentMethod(),gradingScaleItemNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.Get<GradingScaleItem>(gradingScaleItemNum);
			}
			return Crud.GradingScaleItemCrud.SelectOne(gradingScaleItemNum);
		}

		///<summary></summary>
		public static long Insert(GradingScaleItem gradingScaleItem){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				gradingScaleItem.GradingScaleItemNum=Meth.GetLong(MethodBase.GetCurrentMethod(),gradingScaleItem);
				return gradingScaleItem.GradingScaleItemNum;
			}
			ClinicalCalls.CheckDirect("GradingScaleItems.Insert");//MA-ROUTE-CHART: SchoolSaves.SaveGradingScale
			return Crud.GradingScaleItemCrud.Insert(gradingScaleItem);
		}

		///<summary></summary>
		public static void Update(GradingScaleItem gradingScaleItem){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),gradingScaleItem);
				return;
			}
			ClinicalCalls.CheckDirect("GradingScaleItems.Update");
			Crud.GradingScaleItemCrud.Update(gradingScaleItem);
		}

		///<summary></summary>
		public static void DeleteAllByGradingScale(long gradingScaleNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),gradingScaleNum);
				return;
			}
			ClinicalCalls.CheckDirect("GradingScaleItems.DeleteAllByGradingScale");
			string command= "DELETE FROM gradingscaleitem WHERE GradingScaleNum = "+POut.Long(gradingScaleNum);
			Db.NonQ(command);
		}

		///<summary></summary>
		public static void Delete(long gradingScaleItemNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),gradingScaleItemNum);
				return;
			}
			ClinicalCalls.CheckDirect("GradingScaleItems.Delete");
			string command= "DELETE FROM gradingscaleitem WHERE GradingScaleItemNum = "+POut.Long(gradingScaleItemNum);
			Db.NonQ(command);
		}
	}
}