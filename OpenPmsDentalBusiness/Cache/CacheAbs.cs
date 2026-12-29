using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	///<summary>What Cache needs of a cache object whose type it does not know.</summary>
	internal interface ICacheOfList {
		///<summary>The class that has the cache, for example Defs; the list of the OpenPMS API's getReferenceData has the same name.</summary>
		string ListName { get; }
		void ClearCache();
	}

	///<summary>API-READS, L1: a cache as the lists of getReferenceData fill it (Api.ReferenceData), without its row's type.</summary>
	public interface IRowsCache {
		Type TypeRow { get; }
		///<summary>Replaces the whole cache with these rows, in their order.</summary>
		void FillFromRows(List<TableBase> listRows);
		///<summary>Copies of the rows that the cache holds, null while it holds none.</summary>
		List<TableBase> GetRowsKept();
	}

	///<summary>The purpose of this class is to provide a shared read lock and an exclusive write lock on a cache.</summary>
	public abstract class CacheAbs<T> : ICacheOfList,IRowsCache where T : TableBase {
		///<summary>Called at the end of FillCache which tells all implementors to refresh their caches with the new items within listItemsAll.</summary>
		protected abstract void OnNewCacheReceived(List<T> listItemsAll);
		///<summary>This method queries the database for the list of objects and return it. Remoting role does not need to be checked.</summary>
		protected abstract List<T> GetCacheFromDb();
		///<summary>This method takes in a DataTable and turns it into a list of objects.</summary>
		protected abstract List<T> TableToList(DataTable table);
		///<summary></summary>
		protected abstract T Copy(T tableBase);
		///<summary>Returns the main cache entity as a DataTable.  This is for middle tier purposes, see Cache.GetCacheDs() for details.</summary>
		protected abstract DataTable CacheToTable();
		///<summary>After this method has run, both the client's and the server's cache should be initialized.</summary>
		protected abstract void FillCacheIfNeeded();
		///<summary>Return true if the cache entity is null.</summary>
		protected abstract bool IsCacheNull();
		///<summary>Clears out this cache by setting the cache entity to null. IsCacheNull() should yield true after this method is invoked which will cause the cache to automatically refresh the next time it is used.</summary>
		public abstract void ClearCache();

		///<summary>RD-1: see ICacheOfList. A cache class stands inside the class that has it.</summary>
		string ICacheOfList.ListName {
			get {
				return ListName;
			}
		}

		private string ListName {
			get {
				return GetType().DeclaringType?.Name??"";
			}
		}

		///<summary>RD-1: for whoever empties this cache: the next use has to ask again, also while the lists are read through the OpenPMS API, which keeps them.</summary>
		protected void NoteCleared() {
			Api.ApiLists.NoteCleared(ListName);
		}

		public CacheAbs() {
			Cache.TrackCacheObject(this); //So we can keep track of all cache objects in one place
		}

		///<summary>Fills the cache using the specified source. If source is Database, then table can be null.</summary>
		private void FillCache(FillCacheSource source,DataTable table) {
			//Get a list that can be used later to quickly set the cache.
			List<T> listItemsAll=new List<T>();
			Logger.LogToPath(""+typeof(T).Name,LogPath.Signals,LogPhase.Start);
			if(source==FillCacheSource.Database) {
				listItemsAll=GetCacheFromDb();
			}
			else if(source==FillCacheSource.DataTable) {
				listItemsAll=TableToList(table);
			}
			OnNewCacheReceived(listItemsAll);
			Logger.LogToPath(""+typeof(T).Name,LogPath.Signals,LogPhase.End,"Got "+listItemsAll.Count.ToString()+" items");
		}
		
		#region READS-SETUP
		///<summary>Whether the rows of this cache come through the OpenPMS API. Throws when they do and it cannot be used.</summary>
		public bool IsFromApi() {
			return Api.ApiLists.GetIfOn()?.Has(ListName)==true;
		}

		///<summary>READS-SETUP (docs/port-notes/READS-SETUP.md): every row of the list as it is now, for a window that must not show what another computer has changed since. Through the OpenPMS API it is the
		///list in memory, which follows the changes; else the table is read, past the cache, which stays as it is. Copies, in the order of the cache. For a small list: one of many thousand rows that is asked
		///for a single row uses IsFromApi. The caller has done the Middle Tier check.</summary>
		public List<T> GetRowsNow() {
			return IsFromApi() ? GetRowsKept() : GetCacheFromDb();
		}
		#endregion READS-SETUP

		#region API-READS, L1
		Type IRowsCache.TypeRow => typeof(T);

		void IRowsCache.FillFromRows(List<TableBase> listRows) {
			OnNewCacheReceived(PrepareRows(listRows.Cast<T>().ToList()));
		}

		List<TableBase> IRowsCache.GetRowsKept() {
			return IsCacheNull() ? null : GetRowsKept()?.Cast<TableBase>().ToList();
		}

		///<summary>What this cache's own reading does beside selecting the table, for rows that come from the OpenPMS API: another order, something of another cache in each row.</summary>
		protected virtual List<T> PrepareRows(List<T> listRows) {
			return listRows;
		}

		///<summary>Copies of the rows of the cache, which is filled first when it is empty.</summary>
		protected abstract List<T> GetRowsKept();
		#endregion API-READS, L1

		///<summary>Fills the cache using the provided DataTable. Thread safe. This can be called from ClientWeb.</summary>
		public void FillCacheFromTable(DataTable table) {
			FillCache(FillCacheSource.DataTable,table);
		}

		///<summary>Gets the table from the cache. This should not be called from ClientWeb.</summary>
		public DataTable GetTableFromCache(bool doRefreshCache) {
			if(FillFromApi(doRefreshCache)) {
				return new DataTable();//only a Middle Tier client reads it, and a row can be without some of the table's columns
			}
			//Always go to the database in order to initialize this cache if it is null.
			if(IsCacheNull()) {
				//Throw an exception when there is no database connection which is required in order to fill this cache.
				//Open Dental has custom controls that ask the preference cache questions in event handlers. E.g. ContentsResized() for spell checking within our custom text box control.
				//These types of events will get fired prior to the database connection getting set.
				if(!DataConnection.HasDatabaseConnection) {
					throw new Exception("No database context has been set.");
				}
				//Force this cache to be refreshed from the database since it is null and there is a database connection.
				doRefreshCache=true;
			}
			//Conditionally refresh this cache from the database before returning it in DataTable format.
			if(doRefreshCache) {
				//Prefer running cache queries against the Read-Only server if one is set up and the current application is ready to invoke ReportsComplex.RunFuncOnReadOnlyServer().
				if(PrefC.HasReadOnlyServer()) {
					try {
						ReportsComplex.RunFuncOnReadOnlyServer(() => {
							FillCache(FillCacheSource.Database,null);
							return true;
						});
						return CacheToTable();
					}
					catch(Exception ex) {
						//This catch will prevent the situation where the Read-Only server was set up incorrectly.
						//Do not crash the program here so that the user is given a chance to fix the problem within the UI.
						string message = "CacheAbs failed to fill cache from read-only server: " + MiscUtils.GetExceptionText(ex);
						Logger.LogToPath(message,LogPath.Threads,LogPhase.Unspecified);
					}
				}
				//Either no Read-Only server is set up or there was a problem making a connecting to the Read-Only database.
				//Fall back to filling this cache from the local database connection since cache is so important for Open Dental to function properly.
				FillCache(FillCacheSource.Database,null);
			}
			return CacheToTable();
		}

		///<summary>RD-1 (docs/specs/api-reads.md, section 3.3): fills this cache through the OpenPMS API. False while the lists are read from the database, and for the few that the API has no list for.
		///Throws when the API cannot be used, and leaves the cache as it was: never the database instead.</summary>
		private bool FillFromApi(bool doRefreshCache) {
			Api.ListsInMemory listsInMemory=Api.ApiLists.GetIfOn();
			if(listsInMemory==null) {
				Api.ApiLists.NoteWithoutUser(ListName);
				return false;
			}
			if(!listsInMemory.Has(ListName)) {
				return false;
			}
			if(doRefreshCache || IsCacheNull()) {
				listsInMemory.Use(ListName,doRefreshCache);
			}
			return true;
		}

		///<summary>The source that the cache will be filled from.</summary>
		private enum FillCacheSource {
			///<summary>Cache is to be filled from the database.</summary>
			Database,
			///<summary>Cache is to be filled using the provided DataTable.</summary>
			DataTable
		}
	}

}
