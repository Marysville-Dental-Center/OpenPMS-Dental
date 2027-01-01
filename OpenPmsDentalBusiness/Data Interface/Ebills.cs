using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Ebills{
		#region CachePattern

		private class EbillCache : CacheListAbs<Ebill> {
			protected override List<Ebill> GetCacheFromDb() {
				string command="SELECT * FROM ebill";
				return Crud.EbillCrud.SelectMany(command);
			}
			protected override List<Ebill> TableToList(DataTable table) {
				return Crud.EbillCrud.TableToList(table);
			}
			protected override Ebill Copy(Ebill Ebill) {
				return Ebill.Copy();
			}
			protected override DataTable ListToTable(List<Ebill> listEbills) {
				return Crud.EbillCrud.ListToTable(listEbills,"Ebill");
			}
			protected override void FillCacheIfNeeded() {
				Ebills.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static EbillCache _EbillCache=new EbillCache();

		public static List<Ebill> GetDeepCopy(bool isShort=false) {
			return _EbillCache.GetDeepCopy(isShort);
		}

		public static Ebill GetFirstOrDefault(Func<Ebill,bool> match,bool isShort=false) {
			return _EbillCache.GetFirstOrDefault(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_EbillCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_EbillCache.FillCacheFromTable(table);
				return table;
			}
			return _EbillCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_EbillCache.ClearCache();
		}
		#endregion

		/*
		 
		///<summary></summary>
		public static List<Ebill> GetForPat(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Ebill>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM ebill WHERE PatNum = "+POut.Long(patNum);
			return Crud.EbillCrud.SelectMany(command);
		}

		///<summary>Gets one Ebill from the db.</summary>
		public static Ebill GetOne(long ebillNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<Ebill>(MethodBase.GetCurrentMethod(),ebillNum);
			}
			return Crud.EbillCrud.SelectOne(ebillNum);
		}

		///<summary></summary>
		public static long Insert(Ebill ebill){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				ebill.EbillNum=Meth.GetLong(MethodBase.GetCurrentMethod(),ebill);
				return ebill.EbillNum;
			}
			return Crud.EbillCrud.Insert(ebill);
		}

		///<summary></summary>
		public static void Update(Ebill ebill){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ebill);
				return;
			}
			Crud.EbillCrud.Update(ebill);
		}
		
		 ///<summary></summary>
		public static void Delete(long ebillNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ebillNum);
				return;
			}
			Crud.EbillCrud.Delete(ebillNum);
		} 
		 
		*/

		///<summary>To get the defaults, use clinicNum=0.</summary>
		public static Ebill GetForClinic(long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			return GetFirstOrDefault(x => x.ClinicNum==clinicNum);
		}

		///<summary>SP-STMT: through the OpenPMS API when the area is routed (createEbill, updateEbill, deleteEbill for the rows that differ). The sign-ins
		///(ElectUserName, ElectPassword) are not sent: they go to the API's key store through Api.ApiStatements.SetEbillCredentials, and the columns
		///stay empty.</summary>
		public static bool Sync(List<Ebill> listEbillsNew,List<Ebill> listEbillsOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),listEbillsNew,listEbillsOld);
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Statements)) {
				return SyncThroughApi(listEbillsNew,listEbillsOld);
			}
			return Crud.EbillCrud.Sync(listEbillsNew,listEbillsOld);
		}

		///<summary>SP-STMT: Sync through the OpenPMS API, one row after the other. A new row's EbillNum is set from the API's answer. listEbillsOld then has what is saved, also when a later row is refused: the same
		///Save again goes on from there, and adds nothing twice.</summary>
		private static bool SyncThroughApi(List<Ebill> listEbillsNew,List<Ebill> listEbillsOld) {
			bool isChanged=false;
			for(int i=0;i<listEbillsNew.Count;i++) {
				Ebill ebillNew=listEbillsNew[i];
				Ebill ebillOld=listEbillsOld.Find(x => x.EbillNum==ebillNew.EbillNum && ebillNew.EbillNum!=0);
				if(ebillOld==null) {
					Api.ApiStatements.CreateEbill(ebillNew,out ebillOld);
					listEbillsOld.Add(ebillOld);
					Api.ApiStatements.UpdateEbill(ebillNew,ebillOld);//what was changed in the window since a try that got no answer; nothing otherwise
					isChanged=true;
					continue;
				}
				isChanged|=Api.ApiStatements.UpdateEbill(ebillNew,ebillOld);
			}
			foreach(Ebill ebillDeleted in listEbillsOld.FindAll(x => !listEbillsNew.Exists(y => y.EbillNum==x.EbillNum))) {
				Api.ApiStatements.DeleteEbill(ebillDeleted.EbillNum);
				listEbillsOld.Remove(ebillDeleted);
				isChanged=true;
			}
			return isChanged;
		}
	}
}