// RD-1 (docs/specs/api-reads.md, sections 3.3 and 15.2): a stand-in for getReferenceData, for the tests of the caches (L2) and of following the events (L4): what the service would answer, how often it
// was asked and for what, and the filling of a cache with rows, without a service and without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	///<summary>Holds the lists of a made-up practice. A list's version follows from its rows, as the service's does.</summary>
	public sealed class ListsStandIn:IReferenceData {
		private readonly object _lock=new object();
		private readonly Dictionary<string,ReferenceDataKind> _dictKinds=new Dictionary<string,ReferenceDataKind>(StringComparer.Ordinal);
		private readonly Dictionary<string,(string version,List<TableBase> rows)> _dictNow=new Dictionary<string,(string,List<TableBase>)>(StringComparer.Ordinal);
		private readonly Dictionary<string,List<TableBase>> _dictByVersion=new Dictionary<string,List<TableBase>>(StringComparer.Ordinal);
		private int _version;
		private static List<(object? cache,FieldInfo fieldInfo,object? value)>? _listBefore;

		public string Series="series1";
		public long Num=1;
		///<summary>The lists of each call with the versions that it named, in the order of the calls.</summary>
		public readonly List<IReadOnlyDictionary<string,string>> ListCalls=new List<IReadOnlyDictionary<string,string>>();
		///<summary>The lists of each Fill.</summary>
		public readonly List<string[]> ListFills=new List<string[]>();
		///<summary>Called with the finished answer before it is given back; it may wait, throw, or put another in its place.</summary>
		public Func<ReferenceDataAnswer,ReferenceDataAnswer>? FuncAnswer;
		public Action<string[]>? ActionFill;

		public IReadOnlyDictionary<string,ReferenceDataKind> Kinds => _dictKinds;

		///<summary>Every list that getReferenceData has and that a class of the program keeps in memory.</summary>
		public static IEnumerable<string> GetNamesAll() {
			string[] arrayNot={ "ApiSubscriptions","ClinicErxs","EhrSummaryCcds","LimitedBetaFeatures","UserQueries" };
			return ReferenceDataLists.Kept.Concat(ReferenceDataLists.LeftOut.Keys.Except(arrayNot));
		}

		///<summary>With all lists, empty.</summary>
		public static ListsStandIn MakeWithAll() {
			ListsStandIn listsStandIn=new ListsStandIn();
			string[] arrayPerUser={ "GroupPermissions","ProgramProperties","UserOdPrefs" };
			foreach(string name in GetNamesAll().Append(ListsInMemory.PREFS_OF_JOBS)) {
				string[] arrayEvents=name.StartsWith(ListsInMemory.PREFS,StringComparison.Ordinal) ? new[] { "preference.*" } : new[] { name.ToLowerInvariant()+".*" };
				listsStandIn.Add(name,arrayPerUser.Contains(name),arrayEvents);
			}
			return listsStandIn;
		}

		public void Add(string name,bool isPerUser,params string[] arrayEvents) {
			_dictKinds[name]=new ReferenceDataKind(name,isPerUser,arrayEvents,Array.Empty<string>());
			Set(name);
		}

		///<summary>The list has these rows from now on; the next number.</summary>
		public void Set(string name,params TableBase[] arrayRows) {
			lock(_lock) {
				string version="v"+(++_version);
				_dictNow[name]=(version,arrayRows.ToList());
				_dictByVersion[name+":"+version]=arrayRows.ToList();
				Num++;
			}
		}

		public string GetVersion(string name) {
			lock(_lock) {
				return _dictNow[name].version;
			}
		}

		public int CountCalls {
			get {
				lock(_lock) {
					return ListCalls.Count;
				}
			}
		}

		public ReferenceDataAnswer Read(IReadOnlyDictionary<string,string> dictVersions,bool isBackground,CancellationToken cancellationToken) {
			cancellationToken.ThrowIfCancellationRequested();
			ReferenceDataAnswer referenceDataAnswer;
			lock(_lock) {
				ListCalls.Add(new Dictionary<string,string>(dictVersions));
				referenceDataAnswer=new ReferenceDataAnswer(new ApiAsOf(Series,Num),dictVersions.Select(x => new ReferenceDataList(x.Key,_dictNow[x.Key].version,
					_dictNow[x.Key].version==x.Value ? (JsonElement?)null : JsonSerializer.SerializeToElement(_dictNow[x.Key].rows.Select(ToJson)))).ToList());
			}
			return FuncAnswer==null ? referenceDataAnswer : FuncAnswer(referenceDataAnswer);
		}

		///<summary>As the service writes a row: its columns by name.</summary>
		private static Dictionary<string,object?> ToJson(TableBase row) {
			return TableColumns.GetFields(row.GetType()).Where(x => !x.IsLiteral && (x.FieldType==typeof(string) || x.FieldType==typeof(long) || x.FieldType==typeof(bool) || x.FieldType.IsEnum))
				.ToDictionary(x => x.Name,x => x.FieldType.IsEnum ? x.GetValue(row)!.ToString() : x.GetValue(row));
		}

		public IReadOnlyList<TableBase> ToRows(ReferenceDataList referenceDataList) {
			lock(_lock) {
				return _dictByVersion[referenceDataList.Name+":"+referenceDataList.Version];
			}
		}

		public void Fill(IReadOnlyDictionary<string,IReadOnlyList<TableBase>> dictRows) {
			lock(_lock) {
				ListFills.Add(dictRows.Keys.OrderBy(x => x,StringComparer.Ordinal).ToArray());
			}
			ActionFill?.Invoke(dictRows.Keys.ToArray());
			foreach(string cacheName in dictRows.Keys.Select(ListsInMemory.GetCacheName).Distinct()) {
				List<TableBase> listRows=ListsInMemory.GetListNames(cacheName).SelectMany(x => dictRows[x]).ToList();
				if(cacheName==nameof(WikiPages)) {
					WikiPages.WikiPageMaster=(WikiPage)listRows[0];
					continue;
				}
				object cache=GetCache(cacheName);
				Type typeRow=GetTypeRow(cache);
				IList list=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(typeRow))!;
				listRows.ForEach(x => list.Add(x));
				try {
					FindMethod(cache.GetType(),"OnNewCacheReceived").Invoke(cache,new object[] { list });
				}
				catch(TargetInvocationException ex) {
					System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException!).Throw();
				}
			}
		}

		private static MethodInfo FindMethod(Type type,string name) {
			return type.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).First(x => x.Name==name);
		}

		///<summary>The class that keeps a list in memory.</summary>
		public static Type GetClass(string name) {
			return typeof(Cache).Assembly.GetType("OpenPmsDentalBusiness."+name)??throw new InvalidOperationException("No class "+name+".");
		}

		///<summary>The cache object of a class.</summary>
		public static object GetCache(string name) {
			string field=name==nameof(Prefs) ? "_prefCacheDefault" : "";
			return GetClass(name).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Where(x => field=="" || x.Name==field).Select(x => x.GetValue(null)).First(x => x!=null && FindTypeRow(x.GetType())!=null)!;
		}

		///<summary>The class of the cache's rows.</summary>
		public static Type GetTypeRow(object cache) {
			return FindTypeRow(cache.GetType())??throw new InvalidOperationException(cache.GetType()+" is no cache.");
		}

		private static Type? FindTypeRow(Type typeCache) {
			for(Type? type=typeCache;type!=null;type=type.BaseType) {
				if(type.IsGenericType && type.GetGenericTypeDefinition()==typeof(CacheAbs<>)) {
					return type.GetGenericArguments()[0];
				}
			}
			return null;
		}

		///<summary>Switches the lists on, read from this stand-in, with every cache empty.</summary>
		public ListsInMemory SwitchOn(ReferenceDataStore? referenceDataStore=null) {
			KeepCaches();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			ListsInMemory listsInMemory=new ListsInMemory(this,() => referenceDataStore);
			ApiLists.ListsOverride=listsInMemory;
			ClearCaches();
			return listsInMemory;
		}

		///<summary>As the test process was: other tests filled some of the caches for all that come after them.</summary>
		public static void SwitchOff() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiLists.ListsOverride=null;
			RestoreCaches();
		}

		///<summary>Before a test that fills caches: what other tests of this process filled for all that come after them.</summary>
		public static void KeepCaches() {
			_listBefore??=GetFieldsOfCaches().Select(x => (x.cache,x.fieldInfo,x.fieldInfo.GetValue(x.cache))).ToList();
		}

		public static void ClearCaches() {
			Cache.ClearCaches();
			WikiPages.ClearCache();
		}

		public static void RestoreCaches() {
			ClearCaches();
			foreach((object? cache,FieldInfo fieldInfo,object? value) in _listBefore??new List<(object?,FieldInfo,object?)>()) {
				fieldInfo.SetValue(cache,value);
			}
			_listBefore=null;
		}

		///<summary>What the caches hold: every field of theirs that can change, and the wiki's one page.</summary>
		private static IEnumerable<(object? cache,FieldInfo fieldInfo)> GetFieldsOfCaches() {
			List<object> listCaches=(List<object>)typeof(Cache).GetField("_listCacheAbssAll",BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
			foreach(object cache in listCaches.ToList()) {
				for(Type? type=cache.GetType();type!=null;type=type.BaseType) {
					foreach(FieldInfo fieldInfo in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)) {
						if(!fieldInfo.IsInitOnly && fieldInfo.FieldType!=typeof(ReaderWriterLockSlim)) {
							yield return (cache,fieldInfo);
						}
					}
				}
			}
			yield return (null,typeof(WikiPages).GetField("_wikiPageMaster",BindingFlags.Static | BindingFlags.NonPublic)!);
		}
	}
}
