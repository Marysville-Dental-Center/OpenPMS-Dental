// READS-G10: the lists in memory (docs/port-notes/READS-L1.md, READS-L2-L4.md): each cache filled from the database and from the OpenPMS API, row by row.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public static class ListReads {
		private const BindingFlags STATIC=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>PrefsOfJobs is part of the cache of the preferences.</summary>
		public static IEnumerable<ApiReferenceList> Lists => ApiReferenceLists.All.Where(x => x.Name!=ListsInMemory.PREFS_OF_JOBS);

		public static IEnumerable<ReadTrial> Get() {
			//One read for each, so that each has its line in the report. The lines behind them are those of the caches: Cache, CacheAbs, Prefs and WikiPages ask ApiLists.GetIfOn.
			foreach(ApiReferenceList apiReferenceList in Lists) {
				yield return new ReadTrial("List "+apiReferenceList.Name) { Operations=new[] { ApiOperations.GetReferenceData },
					Cases=x => new[] { new ReadCase("all rows",() => Read(apiReferenceList)) { Rules=GetRules(apiReferenceList) } },AsShown=x => Show(apiReferenceList.Name,x) };
			}
			yield return new ReadTrial("Lists, all at once") { Covers=new[] { "ApiLists.GetIfOn" },Operations=new[] { ApiOperations.GetReferenceData },
				Cases=x => new[] { new ReadCase("the caches filled",() => FillAll(),() => {
					ApiLists.GetIfOn()!.Load(Lists.Select(y => y.Name),isAgain:true,isBackground:false);//one call, as at the start of the program
					return FillAll();
				}) } };
		}

		///<summary>The names of the lists whose caches then have something in them.</summary>
		private static List<string> FillAll() {
			return Lists.Where(x => ReadRows(x,isAnew:false)!=null).Select(x => x.Name).ToList();
		}

		///<summary>What the list comes without: the columns of its table that the specification does not serve, and the preferences and settings that it withholds.</summary>
		private static ReadRules GetRules(ApiReferenceList apiReferenceList) {
			//The cache of the preferences has those of the jobs too, which the API answers as a list of their own.
			List<string> listRowsLeftOut=apiReferenceList.RowsLeftOut.Where(x => apiReferenceList.Name!=nameof(Prefs) || !ApiReferenceLists.Get(ListsInMemory.PREFS_OF_JOBS).OnlyRows.Contains(x)).ToList();
			ReadRules readRules=new ReadRules { ColumnsLeftOut=apiReferenceList.Table.NotServed.Keys.ToList(),RowsLeftOut=listRowsLeftOut,
				OrderColumns={ [ReadResult.NAME]=string.Join(",",apiReferenceList.Order) },
				ColumnsLeftOutBy=apiReferenceList.Name==nameof(ProgramProperties) ? new Dictionary<string,string> { [nameof(ProgramProperty.PropertyValue)]=nameof(ProgramProperty.IsMasked)+","+nameof(ProgramProperty.IsHighSecurity) } : new Dictionary<string,string>(),
				//No order named: neither the program's question nor the API's has one. The permissions are looked up by group and kind, and their key in the API is no column.
				TablesWithoutOrder=apiReferenceList.Order.Count==0 || apiReferenceList.Name==nameof(GroupPermissions) ? new[] { ReadResult.NAME } : Array.Empty<string>(),
				ColumnOfRowsLeftOut=apiReferenceList.Name==nameof(Prefs) || apiReferenceList.Name==nameof(ClinicPrefs) ? nameof(Pref.PrefName) : apiReferenceList.Name==nameof(ForkSettings) ? nameof(ForkSetting.SettingKey) : "" };
			if(apiReferenceList.Name==nameof(ForkSettings)) {//these two come without their numbers
				readRules.Keys[ReadResult.NAME]=nameof(ForkSetting.SettingKey);
			}
			else if(apiReferenceList.Name==nameof(GroupPermissions)) {
				readRules.Keys[ReadResult.NAME]="UserGroupNum,PermType,FKey,NewerDate,NewerDays";
			}
			return readRules;
		}

		///<summary>What the specification's "Rows" says of a list: the program's own way reads for every user what only some may have, or need.</summary>
		private static void Show(string name,ReadShown readShown) {
			ReadTable readTable=readShown.Result.Get(ReadResult.NAME);
			switch(name) {
				case nameof(GroupPermissions):
					if(!Security.IsAuthorized(EnumPermType.SecurityAdmin,suppressMessage:true)) {
						HashSet<string> hashSetGroups=new HashSet<string>(UserGroupAttaches.GetForUser(readShown.User.UserNum).Select(x => ReadResult.ToText(x.UserGroupNum)!));
						readTable.RemoveWhere(x => !hashSetGroups.Contains(readTable.Get(x,nameof(GroupPermission.UserGroupNum))!));
					}
					break;
				case nameof(UserOdPrefs):
					readTable.RemoveWhere(x => readTable.Get(x,nameof(UserOdPref.UserNum))!=ReadResult.ToText(readShown.User.UserNum));
					break;
				case nameof(Lans):
					if(IsEnglish(PrefC.GetString(PrefName.LanguageAndRegion))) {//nothing is translated then
						readTable.RemoveWhere(x => true);
					}
					break;
				case nameof(Prefs):
					foreach(string?[] row in readTable.Rows.Where(x => readTable.Get(x,nameof(Pref.PrefName))==nameof(PrefName.DistributorKey))) {//a yes or no, never the stored text
						row[readTable.GetPosition(nameof(Pref.ValueString))]=ToYesNo(readTable.Get(row,nameof(Pref.ValueString))??"");
						row[readTable.GetPosition(nameof(Pref.Comments))]="";
					}
					break;
			}
		}

		public static bool IsEnglish(string languageAndRegion) {
			return languageAndRegion=="" || languageAndRegion=="en-US";
		}

		public static string ToYesNo(string value) {
			return value.Trim()=="" || value=="0" || value.Equals("false",StringComparison.OrdinalIgnoreCase) ? "0" : "1";
		}

		///<summary>An array of the table's own class, so that a list without rows has its columns too.</summary>
		private static Array Read(ApiReferenceList apiReferenceList) {
			List<TableBase> listRows=ReadRows(apiReferenceList,isAnew:true)??throw new InvalidOperationException("The cache of "+apiReferenceList.Name+" is empty after it was filled.");
			Array arrayRows=Array.CreateInstance(apiReferenceList.Table.TypeRow,listRows.Count);
			for(int i=0;i<listRows.Count;i++) {
				arrayRows.SetValue(listRows[i],i);
			}
			return arrayRows;
		}

		///<summary>The rows as the cache holds them.</summary>
		private static List<TableBase>? ReadRows(ApiReferenceList apiReferenceList,bool isAnew) {
			Type type=typeof(Cache).Assembly.GetType("OpenPmsDentalBusiness."+apiReferenceList.Name,throwOnError:true)!;
			if(apiReferenceList.Name==nameof(WikiPages)) {//the master page alone is kept, in no cache of the others' kind
				if(isAnew) {
					WikiPages.ClearCache();
				}
				return WikiPages.WikiPageMaster is WikiPage wikiPage ? new List<TableBase> { wikiPage } : new List<TableBase>();
			}
			IRowsCache iRowsCache=type.GetFields(STATIC).Where(x => typeof(IRowsCache).IsAssignableFrom(x.FieldType)).Select(x => (IRowsCache)x.GetValue(null)!)
				.Single(x => x.TypeRow==apiReferenceList.Table.TypeRow);
			try {
				iRowsCache.GetType().GetMethod("GetTableFromCache")!.Invoke(iRowsCache,new object[] { isAnew });
			}
			catch(TargetInvocationException ex) when(ex.InnerException!=null) {
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
			}
			return iRowsCache.GetRowsKept();
		}
	}
}
