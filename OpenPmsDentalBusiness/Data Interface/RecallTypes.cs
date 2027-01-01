using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class RecallTypes{
		#region CachePattern

		private class RecallTypeCache : CacheListAbs<RecallType> {
			protected override List<RecallType> GetCacheFromDb() {
				string command="SELECT * FROM recalltype ORDER BY Description";
				return Crud.RecallTypeCrud.SelectMany(command);
			}
			protected override List<RecallType> TableToList(DataTable table) {
				return Crud.RecallTypeCrud.TableToList(table);
			}
			protected override RecallType Copy(RecallType recallType) {
				return recallType.Copy();
			}
			protected override DataTable ListToTable(List<RecallType> listRecallTypes) {
				return Crud.RecallTypeCrud.ListToTable(listRecallTypes,"RecallType");
			}
			protected override void FillCacheIfNeeded() {
				RecallTypes.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static RecallTypeCache _recallTypeCache=new RecallTypeCache();

		public static List<RecallType> GetDeepCopy(bool isShort=false) {
			return _recallTypeCache.GetDeepCopy(isShort);
		}

		public static List<RecallType> GetWhere(Predicate<RecallType> match,bool isShort=false) {
			return _recallTypeCache.GetWhere(match,isShort);
		}

		public static RecallType GetFirstOrDefault(Func<RecallType,bool> match,bool isShort=false) {
			return _recallTypeCache.GetFirstOrDefault(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			Meth.NoCheckMiddleTierRole();
			List<RecallType> list=Crud.RecallTypeCrud.TableToList(table);
			//reorder rows for better usability
			List<RecallType> listRecallTypes=new List<RecallType>();
			for(int i=0;i<list.Count;i++){
				if(list[i].RecallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialProphy)){
					listRecallTypes.Add(list[i]);
					break;
				}
			}
			for(int i=0;i<list.Count;i++){
				if(list[i].RecallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy)){
					listRecallTypes.Add(list[i]);
					break;
				}
			}
			for(int i=0;i<list.Count;i++){
				if(list[i].RecallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialPerio)){
					listRecallTypes.Add(list[i]);
					break;
				}
			}
			for(int i=0;i<list.Count;i++){//now add the rest
				if(!listRecallTypes.Contains(list[i])){
					listRecallTypes.Add(list[i]);
				}
			}
			DataTable tableRecallTypes=Crud.RecallTypeCrud.ListToTable(listRecallTypes);
			_recallTypeCache.FillCacheFromTable(tableRecallTypes);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_recallTypeCache.FillCacheFromTable(table);
				return table;
			}
			return _recallTypeCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_recallTypeCache.ClearCache();
		}
		#endregion

		///<summary>SP-RECALL: through the OpenPMS API (createRecallType), which writes the security log entry and the refresh signal. Directly only for
		///a test on a database (ApiRouting.FuncIsRoutedOverride): the program has no direct mode for recall types.</summary>
		public static long Insert(RecallType recallType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				recallType.RecallTypeNum=Meth.GetLong(MethodBase.GetCurrentMethod(),recallType);
				return recallType.RecallTypeNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Recalls)) {
				return Api.ApiRecalls.InsertType(recallType);
			}
			return Crud.RecallTypeCrud.Insert(recallType);
		}

		///<summary>SP-RECALL: through the OpenPMS API (updateRecallType), which writes the security log entry and the refresh signal.
		///recallTypeOld: the type as the window read it. Only what differs from it is saved, and ApiFieldsChangedException when somebody else changed the same since.</summary>
		public static void Update(RecallType recallType,RecallType recallTypeOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),recallType,recallTypeOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Recalls)) {
				Api.ApiRecalls.UpdateType(recallType,recallTypeOld);
				return;
			}
			Crud.RecallTypeCrud.Update(recallType);
		}

		public static string GetDescription(long recallTypeNum) {
			Meth.NoCheckMiddleTierRole();
			RecallType recallType=GetFirstOrDefault(x => x.RecallTypeNum==recallTypeNum);
			return (recallType==null ? "" : recallType.Description);
		}

		public static Interval GetInterval(long recallTypeNum) {
			Meth.NoCheckMiddleTierRole();
			RecallType recallType=GetFirstOrDefault(x => x.RecallTypeNum==recallTypeNum);
			return (recallType==null ? new Interval(0,0,0,0) : recallType.DefaultInterval);
		}

		///<summary>Returns a collection of proccodes (D####).  Count could be zero.</summary>
		public static List<string> GetProcs(long recallTypeNum) {
			Meth.NoCheckMiddleTierRole();
			RecallType recallType=GetFirstOrDefault(x => x.RecallTypeNum==recallTypeNum);
			return (recallType==null || string.IsNullOrEmpty(recallType.Procedures)?new List<string>():recallType.Procedures.Split(',').ToList());
		}

		///<summary>Also makes sure both types are defined as special types.</summary>
		public static bool PerioAndProphyBothHaveTriggers(){
			Meth.NoCheckMiddleTierRole();
			if(RecallTypes.PerioType==0 || RecallTypes.ProphyType==0){
				return false;
			}
			if(RecallTriggers.GetForType(RecallTypes.PerioType).Count==0){
				return false;
			}
			if(RecallTriggers.GetForType(RecallTypes.ProphyType).Count==0){
				return false;
			}
			return true;
		}

		public static string GetTimePattern(long recallTypeNum) {
			Meth.NoCheckMiddleTierRole();
			RecallType recallType=GetFirstOrDefault(x => x.RecallTypeNum==recallTypeNum);
			return (recallType==null ? "" : recallType.TimePattern);
		}

		///<summary>Converts the passed in time pattern into 5 minute increments.
		///The time pattern returned is altered based on the AppointmentTimeIncrement preference.
		///E.g. "/XX/" passed in with 10 minute increments set will return "//XXXX//"
		///If an empty timePattern is passed in, a default pattern of //XX// will be returned (unless using 15 min inc, then ///XXX///)</summary>
		public static string ConvertTimePattern(string timePattern) {
			//convert time pattern to 5 minute increment
			StringBuilder patternConverted=new StringBuilder();
			for(int i=0;i<timePattern.Length;i++) {
				patternConverted.Append(timePattern.Substring(i,1));
				if(PrefC.GetLong(PrefName.AppointmentTimeIncrement)==10) {
					patternConverted.Append(timePattern.Substring(i,1));
				}
				if(PrefC.GetLong(PrefName.AppointmentTimeIncrement)==15) {
					patternConverted.Append(timePattern.Substring(i,1));
					patternConverted.Append(timePattern.Substring(i,1));
				}
			}
			if(patternConverted.ToString()=="") {
				if(PrefC.GetLong(PrefName.AppointmentTimeIncrement)==15) {
					patternConverted.Append("///XXX///");
				}
				else {
					patternConverted.Append("//XX//");
				}
			}
			return patternConverted.ToString();
		}

		public static string GetSpecialTypeStr(long recallTypeNum) {
			Meth.NoCheckMiddleTierRole();
			if(recallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialProphy)){
				return Lans.g("FormRecallTypeEdit","Prophy");
			}
			if(recallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy)){
				return Lans.g("FormRecallTypeEdit","ChildProphy");
			}
			if(recallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialPerio)){
				return Lans.g("FormRecallTypeEdit","Perio");
			}
			return "";
		}

		public static bool IsSpecialRecallType(long recallTypeNum) {
			Meth.NoCheckMiddleTierRole();
			if(recallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialProphy)) {
				return true;
			}
			if(recallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy)) {
				return true;
			}
			if(recallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialPerio)) {
				return true;
			}
			return false;
		}

		///<summary>Gets a list of all active recall types.  Those without triggers are excluded.  Perio and Prophy are both included.  One of them should later be removed from the collection.</summary>
		public static List<RecallType> GetActive(){
			Meth.NoCheckMiddleTierRole();
			List<RecallType> retVal=new List<RecallType>();
			List<RecallTrigger> triggers;
			List<RecallType> listRecallTypes=RecallTypes.GetDeepCopy();
			for(int i=0;i<listRecallTypes.Count;i++){
				triggers=RecallTriggers.GetForType(listRecallTypes[i].RecallTypeNum);
				if(triggers.Count>0) {
					retVal.Add(listRecallTypes[i].Copy());
				}
			}
			return retVal;
		}

		///<summary>Gets one RecallType from the DB. Returns null if not found.</summary>
		public static RecallType GetOne(long recallTypeNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<RecallType>(MethodBase.GetCurrentMethod(),recallTypeNum);
			}
			string command="SELECT * FROM recalltype WHERE RecallTypeNum="+POut.Long(recallTypeNum);
			return Crud.RecallTypeCrud.SelectOne(command);
		}

		///<summary>Gets a list of RecallTypes from database. Returns null if not found.</summary>
		public static List<RecallType> GetRecallTypesForApi(int limit,int offset) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RecallType>>(MethodBase.GetCurrentMethod(),limit,offset);
			}
			string command="SELECT * FROM recalltype ";
			command+="ORDER BY RecallTypeNum "//Ensure order for limit and offset.
			+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			return Crud.RecallTypeCrud.SelectMany(command);
		}

		/*
		///<summary>Gets a list of all inactive recall types.  Only those without triggers are included.</summary>
		public static List<RecallType> GetInactive(){
			Meth.NoCheckMiddleTierRole();
			List<RecallType> retVal=new List<RecallType>();
			List<RecallTrigger> triggers;
			for(int i=0;i<RecallTypes.ListShallow.Count;i++){
				triggers=RecallTriggers.GetForType(RecallTypes.ListShallow[i].RecallTypeNum);
				if(triggers.Count==0){
					retVal.Add(RecallTypes.ListShallow[i].Clone());
				}
			}
			return retVal;
		}*/

		///<summary>Gets the pref table RecallTypeSpecialProphy RecallTypeNum.</summary>
		public static long ProphyType{
			//No need to check MiddleTierRole; no call to db.
			get{
				return PrefC.GetLong(PrefName.RecallTypeSpecialProphy);
			}
		}

		///<summary>Gets the pref table RecallTypeSpecialPerio RecallTypeNum.</summary>
		public static long PerioType{
			//No need to check MiddleTierRole; no call to db.
			get{
				return PrefC.GetLong(PrefName.RecallTypeSpecialPerio);
			}
		}

		///<summary>Gets the pref table RecallTypeSpecialChildProphy RecallTypeNum.</summary>
		public static long ChildProphyType{
			//No need to check MiddleTierRole; no call to db.
			get{
				return PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy);
			}
		}

		///<summary>Returns true if any recall types that are not the default types are in use in patient recalls.</summary>
		public static bool IsUsingManuallyAddedTypes() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod());
			}
			string command="SELECT COUNT(*) "
				+"FROM recall "
				+"WHERE RecallTypeNum < 1 OR RecallTypeNum > 6";//1 through 6 are the default recall types
			if(Db.GetCount(command)=="0") {
				return false;
			}
			return true;
		}
	}
}