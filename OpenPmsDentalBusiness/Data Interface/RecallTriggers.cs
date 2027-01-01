using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class RecallTriggers{
		#region CachePattern

		private class RecallTriggerCache : CacheListAbs<RecallTrigger> {
			protected override List<RecallTrigger> GetCacheFromDb() {
				string command="SELECT * FROM recalltrigger";
				return Crud.RecallTriggerCrud.SelectMany(command);
			}
			protected override List<RecallTrigger> TableToList(DataTable table) {
				return Crud.RecallTriggerCrud.TableToList(table);
			}
			protected override RecallTrigger Copy(RecallTrigger recallTrigger) {
				return recallTrigger.Copy();
			}
			protected override DataTable ListToTable(List<RecallTrigger> listRecallTriggers) {
				return Crud.RecallTriggerCrud.ListToTable(listRecallTriggers,"RecallTrigger");
			}
			protected override void FillCacheIfNeeded() {
				RecallTriggers.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static RecallTriggerCache _recallTriggerCache=new RecallTriggerCache();

		public static List<RecallTrigger> GetWhere(Predicate<RecallTrigger> match,bool isShort=false) {
			return _recallTriggerCache.GetWhere(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_recallTriggerCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_recallTriggerCache.FillCacheFromTable(table);
				return table;
			}
			return _recallTriggerCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_recallTriggerCache.ClearCache();
		}
		#endregion

		///<summary>A test on a database only (fixtures; the program writes triggers with SetForType, through the OpenPMS API).</summary>
		public static long Insert(RecallTrigger trigger) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				trigger.RecallTriggerNum=Meth.GetLong(MethodBase.GetCurrentMethod(),trigger);
				return trigger.RecallTriggerNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Recalls)) {
				throw new ApplicationException("Recall triggers are written through the OpenPMS API (RecallTriggers.SetForType).");
			}
			return Crud.RecallTriggerCrud.Insert(trigger);
		}

		/*
		///<summary></summary>
		public static void Update(RecallTrigger trigger) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),trigger);
				return;
			}
			Crud.RecallTriggerCrud.Update(trigger);
		}*/

		public static List<RecallTrigger> GetForType(long recallTypeNum) {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => x.RecallTypeNum==recallTypeNum);
		}

		///<summary>The type's triggers become exactly these. SP-RECALL: through the OpenPMS API (setRecallTypeTriggers, one transaction), which writes
		///the refresh signal. Directly only for a test on a database (ApiRouting.FuncIsRoutedOverride).</summary>
		public static void SetForType(long recallTypeNum,List<RecallTrigger> triggerList) {
			SetForType(recallTypeNum,triggerList,null);
		}

		///<summary>The same for a window that showed triggerListShown (null: a new type): through the OpenPMS API a trigger that somebody else added or took out meanwhile stays so.</summary>
		public static void SetForType(long recallTypeNum,List<RecallTrigger> triggerList,List<RecallTrigger> triggerListShown) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),recallTypeNum,triggerList,triggerListShown);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Recalls)) {
				if(triggerListShown!=null) {
					Api.ApiRecalls.SetTriggers(recallTypeNum,triggerList.Select(x => x.CodeNum),triggerListShown.Select(x => x.CodeNum),() => {
						RefreshCache();
						return GetForType(recallTypeNum).Select(x => x.CodeNum);
					});
					return;
				}
				Api.ApiRecalls.SetTriggers(recallTypeNum,triggerList.Select(x => x.CodeNum));
				return;
			}
			string command="DELETE FROM recalltrigger WHERE RecallTypeNum="+POut.Long(recallTypeNum);
			Db.NonQ(command);
			for(int i=0;i<triggerList.Count;i++){
				triggerList[i].RecallTypeNum=recallTypeNum;
				Insert(triggerList[i]);
			}
		}
	}
}