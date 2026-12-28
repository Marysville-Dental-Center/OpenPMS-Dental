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
					Cases=x => new[] { new ReadCase("all rows",() => Read(apiReferenceList)) { Rules=GetRules(apiReferenceList) } } };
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
			return new ReadRules { ColumnsLeftOut=apiReferenceList.Table.NotServed.Keys.ToList(),RowsLeftOut=apiReferenceList.RowsLeftOut,
				ColumnsLeftOutBy=apiReferenceList.Name==nameof(ProgramProperties) ? new Dictionary<string,string> { [nameof(ProgramProperty.PropertyValue)]=nameof(ProgramProperty.IsMasked)+","+nameof(ProgramProperty.IsHighSecurity) } : new Dictionary<string,string>(),
				ColumnOfRowsLeftOut=apiReferenceList.Name==nameof(Prefs) ? nameof(Pref.PrefName) : apiReferenceList.Name==nameof(ForkSettings) ? nameof(ForkSetting.SettingKey) : "" };
		}

		private static List<TableBase> Read(ApiReferenceList apiReferenceList) {
			return ReadRows(apiReferenceList,isAnew:true)??throw new InvalidOperationException("The cache of "+apiReferenceList.Name+" is empty after it was filled.");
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
