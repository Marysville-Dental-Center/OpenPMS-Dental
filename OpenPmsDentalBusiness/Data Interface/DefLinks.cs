using CodeBase;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class DefLinks{
		#region Get Methods
		///<summary>Gets list of all DefLinks by defLinkType .</summary>
		public static List<DefLink> GetDefLinksByType(DefLinkType defLinkType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<DefLink>>(MethodBase.GetCurrentMethod(),defLinkType);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return GetListByFKeys(GetFKeys(defLinkType),defLinkType);
			}
			string command="SELECT * FROM deflink WHERE LinkType="+POut.Int((int)defLinkType);
			return Crud.DefLinkCrud.SelectMany(command);
		}

		///<summary>READS-SETUP: whatever a link of the type can lead to, from the lists in memory: a list of links is asked for by its keys, since the table has the specialty of every patient's clone as well.</summary>
		private static List<long> GetFKeys(DefLinkType defLinkType) {
			switch(defLinkType) {
				case DefLinkType.ClinicSpecialty:
					return Clinics.GetDeepCopy().ConvertAll(x => x.ClinicNum);
				case DefLinkType.AppointmentType:
					return AppointmentTypes.GetDeepCopy().ConvertAll(x => x.AppointmentTypeNum);
				case DefLinkType.Operatory:
					return Operatories.GetDeepCopy().ConvertAll(x => x.OperatoryNum);
				case DefLinkType.BlockoutType:
					return Defs.GetDefsForCategory(DefCat.BlockoutTypes).ConvertAll(x => x.DefNum);
				case DefLinkType.RecallType:
					return RecallTypes.GetDeepCopy().ConvertAll(x => x.RecallTypeNum);
				default:
					throw new ArgumentException("The links of this type are asked for by their keys.");
			}
		}

		///<summary>Gets list of all DefLinks for the definition and defLinkType passed in.</summary>
		public static List<DefLink> GetDefLinksByType(DefLinkType defLinkType,long defNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<DefLink>>(MethodBase.GetCurrentMethod(),defLinkType,defNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return ApiRows.List(new DefLinkFilter { DefNum=defNum }).Where(x => x.LinkType==defLinkType).ToList();
			}
			string command="SELECT * FROM deflink "
				+"WHERE LinkType="+POut.Int((int)defLinkType)+" "
				+"AND DefNum="+POut.Long(defNum);
			return Crud.DefLinkCrud.SelectMany(command);
		}

		///<summary>Gets list of all DefLinks for the definitions and defLinkType passed in.</summary>
		public static List<DefLink> GetDefLinksByTypeAndDefs(DefLinkType defLinkType,List<long> listDefNums) {
			if(listDefNums.IsNullOrEmpty()) {
				return new List<DefLink>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<DefLink>>(MethodBase.GetCurrentMethod(),defLinkType,listDefNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return GetDefLinksByType(defLinkType).Where(x => listDefNums.Contains(x.DefNum)).ToList();
			}
			string command="SELECT * FROM deflink "
				+"WHERE LinkType="+POut.Int((int)defLinkType)+" "
				+"AND DefNum IN("+string.Join(",",listDefNums.Select(x => POut.Long(x)))+")";
			return Crud.DefLinkCrud.SelectMany(command);
		}

		///<summary>Gets List of DefLinks from db of a clinics specialties using clinicNum</summary>
		public static List<DefLink> GetDefLinksForClinicSpecialties(long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			return GetListByFKey(clinicNum,DefLinkType.ClinicSpecialty);
		}

		///<summary>Gets list of all operatory specific DefLinks associated to any definitions for the category provided.
		///Set isShort true if hidden definitions need to be considered.</summary>
		public static List<DefLink> GetOperatoryDefLinksForCategory(DefCat defCat,bool isShort=false) {
			Meth.NoCheckMiddleTierRole();
			//Get all definitions that are associated to the category.
			List<Def> listDefs=Defs.GetDefsForCategory(defCat,isShort);
			//Return all of the deflinks that are of type Operatory in order to get the operatory specific deflinks.
			return DefLinks.GetDefLinksByTypeAndDefs(DefLinkType.Operatory,listDefs.Select(x => x.DefNum).ToList());
		}

		///<summary>Gets list of all appointment type specific DefLinks associated to the WebSchedNewPatApptTypes definition category.</summary>
		public static List<DefLink> GetDefLinksForWebSchedNewPatApptApptTypes() {
			Meth.NoCheckMiddleTierRole();
			//Get all definitions that are associated to the WebSchedNewPatApptTypes category that are linked to an operatory.
			List<Def> listWebSchedNewPatApptApptTypesDefs=Defs.GetDefsForCategory(DefCat.WebSchedNewPatApptTypes);//Cannot hide defs of this category at this time.
			//Return all of the deflinks that are of type Operatory in order to get the operatory specific deflinks.
			return DefLinks.GetDefLinksByTypeAndDefs(DefLinkType.AppointmentType,listWebSchedNewPatApptApptTypesDefs.Select(x => x.DefNum).ToList());
		}

		/// <summary>Gets all DefLinks for a list of Clones' PatNums.</summary>
		public static List<DefLink> GetForPatsAndType(List<long> listPatNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<DefLink>>(MethodBase.GetCurrentMethod(),listPatNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return GetListByFKeys(listPatNums,DefLinkType.Patient);
			}
			string command="SELECT * FROM deflink WHERE LinkType="+POut.Int((int)DefLinkType.Patient)+" AND FKey IN ("+String.Join<long>(",",listPatNums)+") ";
			List<DefLink> listDefLinks=Crud.DefLinkCrud.SelectMany(command);
			return listDefLinks;
		}

		///<summary>Gets one DefLinks by FKey. Must provide DefLinkType.  Returns null if not found.</summary>
		public static DefLink GetOneByFKey(long fKey,DefLinkType defLinkType) {
			Meth.NoCheckMiddleTierRole();
			return GetListByFKeys(new List<long>() { fKey },defLinkType).FirstOrDefault();
		}

		///<summary>Gets list of DefLinks by FKey. Must provide DefLinkType.</summary>
		public static List<DefLink> GetListByFKey(long fKey,DefLinkType defLinkType) {
			Meth.NoCheckMiddleTierRole();
			return GetListByFKeys(new List<long>() { fKey },defLinkType);
		}

		///<summary>Gets list of DefLinks by FKeys. Must provide DefLinkType.</summary>
		public static List<DefLink> GetListByFKeys(List<long> listFKeys,DefLinkType defLinkType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<DefLink>>(MethodBase.GetCurrentMethod(),listFKeys,defLinkType);
			}
			if(listFKeys.Count==0) {
				return new List<DefLink>();
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				List<long> listFKeysStored=listFKeys.FindAll(x => x>0);//a record that is only being added has the number 0, and no links yet
				return listFKeysStored.Count==0 ? new List<DefLink>() : ApiRows.List(new DefLinkFilter { FKeys=listFKeysStored }).Where(x => x.LinkType==defLinkType).ToList();
			}
			string command="SELECT * FROM deflink WHERE FKey IN("+string.Join(",",listFKeys.Select(x => POut.Long(x)))+")"
				+" AND LinkType ="+POut.Int((int)defLinkType);
			return Crud.DefLinkCrud.SelectMany(command);
		}

		///<summary>Gets one DefLink from the db.</summary>
		public static DefLink GetOne(long defLinkNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<DefLink>(MethodBase.GetCurrentMethod(),defLinkNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return ApiRows.Get<DefLink>(defLinkNum);
			}
			return Crud.DefLinkCrud.SelectOne(defLinkNum);
		}
		#endregion

		///<summary>The record's links of the type become exactly these definitions, by the difference; listDefLinksOld are its links as the window showed them. The record is saved before
		///(MA-ROUTE-1: through the OpenPMS API this is one call, and a link that somebody else added or took out meanwhile stays so). True when anything changed.</summary>
		public static bool SetLinks(DefLinkType defLinkType,long fKey,List<long> listDefNums,List<DefLink> listDefLinksOld) {
			Meth.NoCheckMiddleTierRole();
			List<DefLink> listDefLinksRemoved=listDefLinksOld.FindAll(x => !listDefNums.Contains(x.DefNum));
			List<long> listDefNumsAdded=listDefNums.FindAll(x => !listDefLinksOld.Exists(y => y.DefNum==x));
			if(listDefLinksRemoved.Count==0 && listDefNumsAdded.Count==0) {
				return false;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.ApiDefinitions.SetLinks(defLinkType,fKey,listDefNums,listDefLinksOld.ConvertAll(x => x.DefNum),() => GetListByFKey(fKey,defLinkType).Select(x => x.DefNum));
				return true;
			}
			if(listDefLinksRemoved.Any(x => x.DefLinkNum==0)) {//a window that knows only the definitions
				listDefLinksRemoved=GetListByFKey(fKey,defLinkType).FindAll(x => listDefLinksRemoved.Exists(y => y.DefNum==x.DefNum));
			}
			DeleteDefLinks(listDefLinksRemoved.Select(x => x.DefLinkNum).ToList());
			InsertDefLinksForDefs(listDefNumsAdded,fKey,defLinkType);
			return true;
		}

		#region Insert
		///<summary></summary>
		public static long Insert(DefLink defLink) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				defLink.DefLinkNum=Meth.GetLong(MethodBase.GetCurrentMethod(),defLink);
				return defLink.DefLinkNum;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("deflink");
			return Crud.DefLinkCrud.Insert(defLink);
		}

		///<summary>Inserts or updates the FKey entry for the corresponding definition passed in.
		///This is a helper method that should only be used when there can only be a one to one relationship between DefNum and FKey.</summary>
		public static void SetFKeyForDef(long defNum,long fKey,DefLinkType defLinkType) {
			Meth.NoCheckMiddleTierRole();
			//Look for the def link first to decide if we need to run an update or an insert statement.
			List<DefLink> listDefLinks=GetDefLinksByType(defLinkType,defNum);
			if(listDefLinks.Count > 0) {
				UpdateDefWithFKey(defNum,fKey,defLinkType);
			}
			else {
				Insert(new DefLink() {
					DefNum=defNum,
					FKey=fKey,
					LinkType=defLinkType,
				});
			}
		}

		///<summary>Sync method for inserting all necessary DefNums associated to the operatory passed in.
		///Does nothing if operatory.ListWSNPAOperatoryDefNums/ListWSEPOperatoryDefNums is null.  Will delete
		///all deflinks if the list is empty. Optionally pass in the list of deflinks to consider in order to 
		///save database calls.</summary>
		public static void SyncWebSchedOpLinks(Operatory operatory,DefCat defCat,List<DefLink> listDefLinks=null) {
			Meth.NoCheckMiddleTierRole();
			if((defCat==DefCat.WebSchedNewPatApptTypes && operatory.ListWSNPAOperatoryDefNums==null)
				|| (defCat==DefCat.WebSchedExistingApptTypes && operatory.ListWSEPOperatoryDefNums==null))
			{
				return;//null means that this column was never even considered.  Save time by simply returning.
			}
			List<long> listDefNumsWSOps=(defCat==DefCat.WebSchedNewPatApptTypes) ? operatory.ListWSNPAOperatoryDefNums : operatory.ListWSEPOperatoryDefNums;
			//Get all operatory deflinks from the database if a specific list was not passed in.
			listDefLinks=listDefLinks??GetOperatoryDefLinksForCategory(defCat);
			//Filter the deflinks down in order to get the current DefNums that are linked to the operatory passed in.
			listDefLinks=listDefLinks.Where(x => x.FKey==operatory.OperatoryNum).ToList();
			//Delete all def links that are associated to DefNums that are not in listDefNums.
			List<DefLink> listDefLinksToDelete=listDefLinks.Where(x => !listDefNumsWSOps.Contains(x.DefNum)).ToList();
			DeleteDefLinks(listDefLinksToDelete.Select(x => x.DefLinkNum).ToList());
			//Insert new DefLinks for all DefNums that were passed in that are not in listOpDefLinks.
			List<long> listDefNumsToInsert=listDefNumsWSOps.Where(x => !listDefLinks.Select(y => y.DefNum).Contains(x)).ToList();
			InsertDefLinksForDefs(listDefNumsToInsert,operatory.OperatoryNum,DefLinkType.Operatory);
			//There is no reason to "update" deflinks so there is nothing else to do.
		}

		public static void InsertDefLinksForDefs(List<long> listDefNums,long fKey,DefLinkType defLinkType) {
			if(listDefNums==null || listDefNums.Count < 1) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {//Remoting role check to save on middle tier calls due to loop.
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listDefNums,fKey,defLinkType);
				return;
			}
			foreach(long defNum in listDefNums) {
				Insert(new DefLink() {
					DefNum=defNum,
					FKey=fKey,
					LinkType=defLinkType,
				});
			}
		}
		
		///<summary>Creates multiple rows from a list of foreign keys using a single defnum and link type.</summary>
		public static void InsertDefLinksForFKeys(long defNum,List<long> listFKeys,DefLinkType defLinkType) {
			if(listFKeys.IsNullOrEmpty()) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),defNum,listFKeys,defLinkType);
				return;
			}
			Crud.DefLinkCrud.InsertMany(listFKeys.Select(x => new DefLink() { DefNum=defNum,FKey=x,LinkType=defLinkType }).ToList());
		}

		#endregion

		#region Update
		///<summary></summary>
		public static void Update(DefLink defLink) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),defLink);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("deflink");
			Crud.DefLinkCrud.Update(defLink);
		}

		///<summary>Updates the FKey column on all deflink rows for the corresponding definition and type.</summary>
		public static void UpdateDefWithFKey(long defNum,long fKey,DefLinkType defLinkType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),defNum,fKey,defLinkType);
				return;
			}
			string command="UPDATE deflink SET FKey="+POut.Long(fKey)+" "
				+"WHERE LinkType="+POut.Int((int)defLinkType)+" "
				+"AND DefNum="+POut.Long(defNum);
			Db.NonQ(command);
		}

		///<summary>Syncs two supplied lists of DefLink.</summary>
		public static bool Sync(List<DefLink> listDefLinksNew,List<DefLink> listDefLinksOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),listDefLinksNew,listDefLinksOld);
			}
			return Crud.DefLinkCrud.Sync(listDefLinksNew,listDefLinksOld);
		}
		#endregion

		#region Delete
		///<summary></summary>
		public static void Delete(long defLinkNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),defLinkNum);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("deflink");
			Crud.DefLinkCrud.Delete(defLinkNum);
		}

		///<summary>Deletes all links for the specified FKey and defLink type.</summary>
		public static void DeleteAllForFKey(long fKey,DefLinkType defLinkType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),fKey,defLinkType);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("deflink");
			string command="DELETE FROM deflink "
				+"WHERE LinkType="+POut.Int((int)defLinkType)+" "
				+"AND FKey="+POut.Long(fKey);
			Db.NonQ(command);
		}


		///<summary>Deletes all links for the specified FKey and link type.</summary>
		public static void DeleteAllForFKeys(List<long> listFKeys,DefLinkType defLinkType) {
			if(listFKeys==null || listFKeys.Count < 1) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listFKeys,defLinkType);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("deflink");
			string command="DELETE FROM deflink "
				+"WHERE LinkType="+POut.Int((int)defLinkType)+" "
				+"AND FKey IN("+string.Join(",",listFKeys.Select(x => POut.Long(x)))+")";
			Db.NonQ(command);
		}

		/// <summary>Deletes all deflinks for a given defnum. This also handles the cases where the DefNum is used in the FKey field.</summary>
		public static void DeleteAllForDef(long defNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),defNum);
				return;
			}
			string command="DELETE FROM deflink "
				+"WHERE DefNum="+POut.Long(defNum)+" "
				+"OR ("
					+"LinkType="+POut.Int((int)DefLinkType.BlockoutType)+" "
					+"AND FKey="+POut.Long(defNum)+" "
				+")";
			Db.NonQ(command);
		}

		///<summary>Deletes all links for the specified definition and link type.</summary>
		public static void DeleteAllForDef(long defNum,DefLinkType defLinkType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),defNum,defLinkType);
				return;
			}
			string command="DELETE FROM deflink "
				+"WHERE LinkType="+POut.Int((int)defLinkType)+" "
				+"AND DefNum="+POut.Long(defNum);
			Db.NonQ(command);
		}

		public static void DeleteDefLinks(List<long> listDefLinkNums) {
			if(listDefLinkNums==null || listDefLinkNums.Count < 1) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listDefLinkNums);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("deflink");
			string command="DELETE FROM deflink WHERE DefLinkNum IN ("+string.Join(",",listDefLinkNums)+")";
			Db.NonQ(command);
		}
		#endregion
	}
}




//If this table type will exist as cached data, uncomment the Cache Pattern region below and edit.
/*
#region Cache Pattern
//This region can be eliminated if this is not a table type with cached data.
//If leaving this region in place, be sure to add GetTableFromCache and FillCacheFromTable to the Cache.cs file with all the other Cache types.
//Also, consider making an invalid type for this class in Cache.GetAllCachedInvalidTypes() if needed.

private class DefLinkCache : CacheListAbs<DefLink> {
	protected override List<DefLink> GetCacheFromDb() {
		string command="SELECT * FROM deflink";
		return Crud.DefLinkCrud.SelectMany(command);
	}
	protected override List<DefLink> TableToList(DataTable table) {
		return Crud.DefLinkCrud.TableToList(table);
	}
	protected override DefLink Copy(DefLink defLink) {
		return defLink.Copy();
	}
	protected override DataTable ListToTable(List<DefLink> listDefLinks) {
		return Crud.DefLinkCrud.ListToTable(listDefLinks,"DefLink");
	}
	protected override void FillCacheIfNeeded() {
		DefLinks.GetTableFromCache(false);
	}
	protected override bool IsInListShort(DefLink defLink) {
		return true;//Either change this method or delete it.
	}
}

///<summary>The object that accesses the cache in a thread-safe manner.</summary>
private static DefLinkCache _defLinkCache=new DefLinkCache();

///<summary>A list of all DefLinks. Returns a deep copy.</summary>
public static List<DefLink> ListDeep {
	get {
		return _defLinkCache.ListDeep;
	}
}

///<summary>A list of all non-hidden DefLinks. Returns a deep copy.</summary>
public static List<DefLink> ListShortDeep {
	get {
		return _defLinkCache.ListShortDeep;
	}
}

///<summary>A list of all DefLinks. Returns a shallow copy.</summary>
public static List<DefLink> ListShallow {
	get {
		return _defLinkCache.ListShallow;
	}
}

///<summary>A list of all non-hidden DefLinks. Returns a shallow copy.</summary>
public static List<DefLink> ListShortShallow {
	get {
		return _defLinkCache.ListShallowShort;
	}
}

///<summary>Fills the local cache with the passed in DataTable.</summary>
public static void FillCacheFromTable(DataTable table) {
	_defLinkCache.FillCacheFromTable(table);
}

///<summary>Returns the cache in the form of a DataTable. Always refreshes the ClientWeb's cache.</summary>
///<param name="doRefreshCache">If true, will refresh the cache if RemotingRole is ClientDirect or ServerWeb.</param> 
public static DataTable GetTableFromCache(bool doRefreshCache) {
	if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
		DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
		_defLinkCache.FillCacheFromTable(table);
		return table;
	}
	return _defLinkCache.GetTableFromCache(doRefreshCache);
}
#endregion Cache Pattern
*/
