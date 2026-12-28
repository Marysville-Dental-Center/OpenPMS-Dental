// API-READS, L1 (docs/specs/api-reads.md, section 3.3): the lists that the program keeps in memory, read in one call (getReferenceData), and the caches filled with their rows. Nothing calls it yet: L2
// decides when a cache is filled from here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api {
	public sealed class ReferenceData:IReferenceData {
		private const string OPERATION="getReferenceData";
		///<summary>The preferences that the practice's jobs write. The program keeps them in the cache of Prefs.</summary>
		private const string PREFS_OF_JOBS="PrefsOfJobs";
		private static readonly Regex _regexVersion=new Regex("^[A-Za-z0-9_-]{1,40}$",RegexOptions.Compiled|RegexOptions.CultureInvariant);
		private static readonly Lazy<IReadOnlyDictionary<string,ReferenceDataKind>> _lazyKinds=new Lazy<IReadOnlyDictionary<string,ReferenceDataKind>>(
			() => ApiReferenceLists.All.ToDictionary(x => x.Name,x => new ReferenceDataKind(x.Name,x.IsPerUser,x.Events,x.RowsLeftOut),StringComparer.Ordinal));
		///<summary>A cache that holds something of other lists: it is made again when one of them is filled. In the order in which they are filled, after all others.</summary>
		private static readonly (string name,string[] arrayFrom)[] _arrayDependents=new[] {
			(nameof(ForkSettings),new string[0]),//only after the preferences, which clear it while the lists come from the database
			(nameof(Clinics),new[] { nameof(Prefs) }),//their order
			(nameof(Providers),new[] { nameof(Prefs) }),//their order
			(nameof(ClaimForms),new[] { nameof(ClaimFormItems) }),
			(nameof(Operatories),new[] { nameof(ApptViews),nameof(ApptViewItems) }),
		};
		private static readonly ConcurrentDictionary<string,IRowsCache> _dictCaches=new ConcurrentDictionary<string,IRowsCache>(StringComparer.Ordinal);
		///<summary>One filling at a time, whoever asks: a cache that is made again from the rows it keeps would else put them over newer ones.</summary>
		private static readonly object _lockFill=new object();
		private readonly Func<ApiSession> _funcGetSession;

		public ReferenceData(Func<ApiSession> funcGetSession) {
			_funcGetSession=funcGetSession;
		}

		public IReadOnlyDictionary<string,ReferenceDataKind> Kinds => _lazyKinds.Value;

		#region The call
		public ReferenceDataAnswer Read(IReadOnlyDictionary<string,string> dictVersions,bool isBackground,CancellationToken cancellationToken) {
			if(dictVersions.Count==0) {
				throw new ArgumentException("No list is asked for.",nameof(dictVersions));//without Lists the API answers all of them
			}
			List<string> listNames=ApiReferenceLists.All.Select(x => x.Name).Where(dictVersions.ContainsKey).ToList();
			if(listNames.Count!=dictVersions.Count) {
				throw new ArgumentException("The specification has no list "+string.Join(", ",dictVersions.Keys.Except(listNames))+".",nameof(dictVersions));
			}
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(listNames.Count<ApiReferenceLists.CountOfSpecification) {//without names the API answers every list, also those that this program does not take
				listQuery.Add(new KeyValuePair<string,string>("Lists",string.Join(",",listNames)));
			}
			List<string> listHave=listNames.Where(x => _regexVersion.IsMatch(dictVersions[x])).ToList();//"" for none
			if(listHave.Count>0) {
				listQuery.Add(new KeyValuePair<string,string>("Have",string.Join(",",listHave.Select(x => x+":"+dictVersions[x]))));
			}
			ApiResponse<ReferenceLists> apiResponse=_funcGetSession().Send<ReferenceLists>(new ApiCall(ApiOperations.GetReferenceData) {
				Query=listQuery,IsBackground=isBackground,CancellationToken=cancellationToken });
			Dictionary<string,ReferenceDataList> dictLists=new Dictionary<string,ReferenceDataList>(StringComparer.Ordinal);
			foreach(ReferenceList? referenceList in apiResponse.Value?.Items??throw ApiRowValues.MakeInvalidAnswer(OPERATION,"Items")) {
				if(referenceList?.Name==null) {
					throw ApiRowValues.MakeInvalidAnswer(OPERATION,"Name");
				}
				if(ApiReferenceLists.Find(referenceList.Name)==null) {
					continue;//of a newer server
				}
				string name=referenceList.Name;
				if(referenceList.Version==null || !_regexVersion.IsMatch(referenceList.Version)) {
					throw ApiRowValues.MakeInvalidAnswer(OPERATION,"The version of "+name);
				}
				if(referenceList.Rows==null && (!listHave.Contains(name) || dictVersions[name]!=referenceList.Version)) {
					throw ApiRowValues.MakeInvalidAnswer(OPERATION,"The list "+name+", without rows and without the version that is held,");
				}
				if(!dictLists.TryAdd(name,new ReferenceDataList(name,referenceList.Version,referenceList.Rows==null ? (JsonElement?)null : JsonSerializer.SerializeToElement(referenceList.Rows)))) {
					throw ApiRowValues.MakeInvalidAnswer(OPERATION,"The list "+name);
				}
			}
			return new ReferenceDataAnswer(apiResponse.AsOf??throw ApiRowValues.MakeInvalidAnswer(OPERATION,"Openpms-As-Of"),
				listNames.Select(x => dictLists.TryGetValue(x,out ReferenceDataList? referenceDataList) ? referenceDataList : throw ApiRowValues.MakeInvalidAnswer(OPERATION,"The list "+x)).ToList());
		}

		public IReadOnlyList<TableBase> ToRows(ReferenceDataList referenceDataList) {
			ApiRowTable apiRowTable=ApiReferenceLists.Get(referenceDataList.Name).Table;
			if(referenceDataList.Rows==null || referenceDataList.Rows.Value.ValueKind!=JsonValueKind.Array) {
				throw ApiRowValues.MakeInvalidAnswer(OPERATION,"The list "+referenceDataList.Name);
			}
			List<TableBase> listRows=new List<TableBase>(referenceDataList.Rows.Value.GetArrayLength());
			foreach(JsonElement jsonElement in referenceDataList.Rows.Value.EnumerateArray()) {
				if(jsonElement.ValueKind!=JsonValueKind.Object) {
					throw ApiRowValues.MakeInvalidAnswer(OPERATION,"A row of "+referenceDataList.Name);
				}
				listRows.Add(ApiRowValues.FromRead(apiRowTable,JsonObject.Create(jsonElement)!,OPERATION+" ("+referenceDataList.Name+")"));
			}
			return listRows;
		}
		#endregion The call

		#region The caches
		///<summary>The rows are handed over, not copied. A cache is replaced whole; the caches of one call are filled one after the other, as a refresh of several does.</summary>
		public void Fill(IReadOnlyDictionary<string,IReadOnlyList<TableBase>> dictRows) {
			if(dictRows.ContainsKey(nameof(Prefs))!=dictRows.ContainsKey(PREFS_OF_JOBS)) {
				throw new ArgumentException("The preferences' cache is made of both lists, "+nameof(Prefs)+" and "+PREFS_OF_JOBS+".",nameof(dictRows));
			}
			lock(_lockFill) {
				FillLocked(dictRows);
			}
		}

		private static void FillLocked(IReadOnlyDictionary<string,IReadOnlyList<TableBase>> dictRows) {
			Dictionary<string,List<TableBase>> dictToFill=dictRows.Where(x => x.Key!=PREFS_OF_JOBS)
				.ToDictionary(x => x.Key,x => AddRowsLeftOut(ApiReferenceLists.Get(x.Key),x.Key==nameof(Prefs) ? x.Value.Concat(dictRows[PREFS_OF_JOBS]).ToList() : x.Value.ToList()));
			foreach((string name,string[] arrayFrom) in _arrayDependents) {
				if(!dictToFill.ContainsKey(name) && arrayFrom.Any(x => dictToFill.ContainsKey(x)) && GetCache(name).GetRowsKept() is List<TableBase> listRowsKept) {
					dictToFill.Add(name,listRowsKept);
				}
			}
			foreach(KeyValuePair<string,List<TableBase>> keyValuePair in dictToFill.OrderBy(x => Array.FindIndex(_arrayDependents,y => y.name==x.Key))) {
				if(keyValuePair.Key==nameof(WikiPages)) {//the master page alone is kept, in no cache of the others' kind
					WikiPages.WikiPageMaster=(WikiPage?)keyValuePair.Value.FirstOrDefault();
					continue;
				}
				GetCache(keyValuePair.Key).FillFromRows(keyValuePair.Value);
			}
		}

		///<summary>A preference or setting that the list comes without stands in it as a row whose value is not known: whoever reads it is told the reason (TableBase.GetIfKnown), and does not take it for one that
		///the practice never set.</summary>
		private static List<TableBase> AddRowsLeftOut(ApiReferenceList apiReferenceList,List<TableBase> listRows) {
			if(apiReferenceList.Name==nameof(Prefs)) {
				HashSet<string> hashSetNames=new HashSet<string>(listRows.Select(x => ((Pref)x).PrefName),StringComparer.OrdinalIgnoreCase);
				//One that only the jobs write and that PrefsOfJobs has not was never written: it is missing, as in the database.
				hashSetNames.UnionWith(ApiReferenceLists.Get(PREFS_OF_JOBS).OnlyRows);
				return listRows.Concat(apiReferenceList.RowsLeftOut.Where(x => !hashSetNames.Contains(x)).Select(x => MakeNotKnown(new Pref { PrefName=x,ValueString="",Comments="" },nameof(Pref.PrefName)))).ToList();
			}
			if(apiReferenceList.Name==nameof(ForkSettings)) {
				HashSet<string> hashSetKeys=new HashSet<string>(listRows.Select(x => ((ForkSetting)x).SettingKey),StringComparer.OrdinalIgnoreCase);
				return listRows.Concat(apiReferenceList.RowsLeftOut.Where(x => !hashSetKeys.Contains(x))
					.Select(x => MakeNotKnown(new ForkSetting { SettingKey=x,SettingValue="" },nameof(ForkSetting.SettingKey)))).ToList();
			}
			return listRows;//a clinic's own value of a left-out preference is of no known clinic; the practice's then says so
		}

		private static TableBase MakeNotKnown(TableBase row,string columnName) {
			row.SetColumnsNotKnown(ApiRowTable.GetDbFields(row.GetType()).Select(x => x.Name).Where(x => x!=columnName).ToArray());
			return row;
		}

		///<summary>The cache of a list: the static field of the class with the list's name. Prefs has one for each connection.</summary>
		private static IRowsCache GetCache(string name) {
			if(name==nameof(Prefs)) {
				return Prefs.GetRowsCache();
			}
			return _dictCaches.GetOrAdd(name,x => typeof(ReferenceData).Assembly.GetType("OpenPmsDentalBusiness."+x)?.GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)
				.Where(y => typeof(IRowsCache).IsAssignableFrom(y.FieldType)).Select(y => (IRowsCache?)y.GetValue(null))
				.SingleOrDefault(y => y!.TypeRow==ApiReferenceLists.Get(x).Table.TypeRow)??throw new InvalidOperationException("No cache for the list "+x+"."));
		}
		#endregion The caches
	}
}
