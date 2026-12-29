using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class InsFilingCodes{
		#region CachePattern

		private class InsFilingCodeCache : CacheListAbs<InsFilingCode> {
			protected override List<InsFilingCode> GetCacheFromDb() {
				string command="SELECT * FROM insfilingcode ORDER BY ItemOrder";
				return Crud.InsFilingCodeCrud.SelectMany(command);
			}
			protected override List<InsFilingCode> TableToList(DataTable table) {
				return Crud.InsFilingCodeCrud.TableToList(table);
			}
			protected override InsFilingCode Copy(InsFilingCode iInsFilingCode) {
				return iInsFilingCode.Clone();
			}
			protected override DataTable ListToTable(List<InsFilingCode> listInsFilingCodes) {
				return Crud.InsFilingCodeCrud.ListToTable(listInsFilingCodes,"InsFilingCode");
			}
			protected override void FillCacheIfNeeded() {
				InsFilingCodes.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static InsFilingCodeCache _insFilingCodeCache=new InsFilingCodeCache();

		public static List<InsFilingCode> GetDeepCopy(bool isShort=false) {
			return _insFilingCodeCache.GetDeepCopy(isShort);
		}

		public static InsFilingCode GetFirstOrDefault(Func<InsFilingCode,bool> match,bool isShort=false) {
			return _insFilingCodeCache.GetFirstOrDefault(match,isShort);
		}

		public static InsFilingCode GetOne(long insFilingCodeNum) {
			return _insFilingCodeCache.GetFirstOrDefault(x => x.InsFilingCodeNum==insFilingCodeNum);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_insFilingCodeCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_insFilingCodeCache.FillCacheFromTable(table);
				return table;
			}
			return _insFilingCodeCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_insFilingCodeCache.ClearCache();
		}
		#endregion

		public static string GetEclaimCode(long insFilingCodeNum) {
			Meth.NoCheckMiddleTierRole();
			InsFilingCode insFilingCode=GetFirstOrDefault(x => x.InsFilingCodeNum==insFilingCodeNum);
			return (insFilingCode==null ? "CI" : insFilingCode.EclaimCode);
		}

		///<summary>Gets the InsFilingCode for the specified eclaimCode, or creates one if the eclaimCodes does not exist.</summary>
		public static InsFilingCode GetOrInsertForEclaimCode(string descript,string eclaimCode) {
			Meth.NoCheckMiddleTierRole();
			int itemOrderMax=0;
			List<InsFilingCode> listInsFilingCodes=GetDeepCopy();
			for(int i=0;i<listInsFilingCodes.Count;i++) {
				if(listInsFilingCodes[i].ItemOrder > itemOrderMax) {
					itemOrderMax=listInsFilingCodes[i].ItemOrder;
				}
				if(listInsFilingCodes[i].EclaimCode != eclaimCode) {
					continue;
				}
				return listInsFilingCodes[i];
			}
			InsFilingCode insFilingCode=new InsFilingCode();
			insFilingCode.Descript=descript;
			insFilingCode.EclaimCode=eclaimCode;
			insFilingCode.ItemOrder=(itemOrderMax+1);
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS: only read here; importInsPlanMember makes it, for a plan that needs it
				return insFilingCode;
			}
			Insert(insFilingCode);
			//Into the cache here and at the other computers: an 834 asks for the same code for every member and would make one for each.
			RefreshCache();
			Signalods.SetInvalid(InvalidType.InsFilingCodes);
			return insFilingCode;
		}

		public static List<InsFilingCode> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<InsFilingCode>>(MethodBase.GetCurrentMethod());
			}
			return _insFilingCodeCache.GetRowsNow().OrderBy(x => x.ItemOrder).ThenBy(x => x.InsFilingCodeNum).ToList();
		}

		///<summary></summary>
		public static long Insert(InsFilingCode insFilingCode) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				insFilingCode.InsFilingCodeNum=Meth.GetLong(MethodBase.GetCurrentMethod(),insFilingCode);
				return insFilingCode.InsFilingCodeNum;
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				return InsuranceCalls.Rows<InsFilingCode>().Insert(insFilingCode);
			}
			return Crud.InsFilingCodeCrud.Insert(insFilingCode);
		}

		///<summary>The same for a window that keeps the row as it was loaded: through the OpenPMS API, a change made elsewhere meanwhile is then refused instead of
		///overwritten.</summary>
		public static void Update(InsFilingCode insFilingCode,InsFilingCode insFilingCodeOld) {
			Meth.NoCheckMiddleTierRole();
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				InsuranceCalls.Rows<InsFilingCode>().Update(insFilingCode,insFilingCodeOld);
				return;
			}
			Update(insFilingCode);
		}

		///<summary>Up or Down in the setup list: the row at index trades places with its neighbour, and the whole list gets the places it is shown in. Written to the
		///practice database; through the OpenPMS API the window sends the order.</summary>
		public static void Move(List<InsFilingCode> listInsFilingCodes,int index,bool isUp) {
			Meth.NoCheckMiddleTierRole();
			ListOrder.Number(ListOrder.GetMoved(listInsFilingCodes,index,isUp),x => x.ItemOrder,(insFilingCode,place) => {
				insFilingCode.ItemOrder=place;
				Update(insFilingCode);
			});
		}

		///<summary></summary>
		public static void Update(InsFilingCode insFilingCode) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),insFilingCode);
				return;
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				InsuranceCalls.Rows<InsFilingCode>().Update(insFilingCode);
				return;
			}
			Crud.InsFilingCodeCrud.Update(insFilingCode);
		}

		///<summary>Surround with try/catch</summary>
		public static void Delete(long insFilingCodeNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),insFilingCodeNum);
				return;
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				try {
					InsuranceCalls.Delete<InsFilingCode>(insFilingCodeNum);//its subtypes too
				}
				catch(Api.ApiInUseException ex) {
					throw new ApplicationException(Lans.g("InsFilingCode","Already in use by insplans."),ex);
				}
				return;
			}
			string command="SELECT COUNT(*) FROM insplan WHERE FilingCode="+POut.Long(insFilingCodeNum);
			if(Db.GetScalar(command) != "0") {
				throw new ApplicationException(Lans.g("InsFilingCode","Already in use by insplans."));
			}
			Crud.InsFilingCodeCrud.Delete(insFilingCodeNum);
		}
	}
}