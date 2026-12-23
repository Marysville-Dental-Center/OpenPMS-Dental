using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class FieldDefLinks{
		#region CachePattern
		private class FieldDefLinkCache : CacheListAbs<FieldDefLink> {
			protected override List<FieldDefLink> GetCacheFromDb() {
				string command="SELECT * FROM fielddeflink";
				return Crud.FieldDefLinkCrud.SelectMany(command);
			}
			protected override List<FieldDefLink> TableToList(DataTable table) {
				return Crud.FieldDefLinkCrud.TableToList(table);
			}
			protected override FieldDefLink Copy(FieldDefLink fieldDefLink) {
				return fieldDefLink.Clone();
			}
			protected override DataTable ListToTable(List<FieldDefLink> listFieldDefLinks) {
				return Crud.FieldDefLinkCrud.ListToTable(listFieldDefLinks,"FieldDefLink");
			}
			protected override void FillCacheIfNeeded() {
				FieldDefLinks.GetTableFromCache(false);
			}
		}

		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static FieldDefLinkCache _fieldDefLinkCache=new FieldDefLinkCache();

		public static bool GetExists(Predicate<FieldDefLink> match,bool isShort=false) {
			return _fieldDefLinkCache.GetExists(match,isShort);
		}

		public static List<FieldDefLink> GetDeepCopy(bool isShort=false) {
			return _fieldDefLinkCache.GetDeepCopy(isShort);
		}

		public static FieldDefLink GetFirstOrDefault(Func<FieldDefLink,bool> match,bool isShort=false) {
			return _fieldDefLinkCache.GetFirstOrDefault(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_fieldDefLinkCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_fieldDefLinkCache.FillCacheFromTable(table);
				return table;
			}
			return _fieldDefLinkCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_fieldDefLinkCache.ClearCache();
		}
		#endregion

		///<summary>Saves the whole list. listFieldDefLinksOld is the list as the window loaded it: a routed save (MA-ROUTE-1) is refused when someone else
		///changed it since; the program's own compares with the database as it is now.</summary>
		public static bool Sync(List<FieldDefLink> listFieldDefLinksNew,List<FieldDefLink> listFieldDefLinksOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),listFieldDefLinksNew,listFieldDefLinksOld);
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.SetupLists.ApiSetupWholeLists.SaveFieldDefLinks(listFieldDefLinksNew,listFieldDefLinksOld);
			}
			string command="SELECT * FROM fielddeflink";
			List<FieldDefLink> listFieldDefLinksDb=Crud.FieldDefLinkCrud.SelectMany(command);
			return Crud.FieldDefLinkCrud.Sync(listFieldDefLinksNew,listFieldDefLinksDb);
		}

		///<summary>Deletes all fieldDefLink rows that are associated to the given fieldDefNum and fieldDefType.</summary>
		public static void DeleteForFieldDefNum(long fieldDefNum,FieldDefTypes fieldDefTypes) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),fieldDefNum,fieldDefTypes);
				return;
			}
			if(fieldDefNum==0) {
				return;
			}
			//Only delete records of the correct fieldDefType (Pat vs Appt)
			Db.NonQ("DELETE FROM fielddeflink WHERE FieldDefNum="+POut.Long(fieldDefNum)+" AND FieldDefType="+POut.Int((int)fieldDefTypes));
		}
	}
}