// What a window showed before a command that names its records by number alone (a merge, a deletion, the end of a group): so that the API can refuse it when somebody has changed one of them since.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>The window says what it showed (Of, OfETag, OfNums) and makes the command within Begin; the command's own code then sends it along. Where the API does not compare (AsReadCompared), or the window said
	///nothing, nothing is read and nothing is sent: the last one wins, as before.</summary>
	public sealed class ShownRecords {
		///<summary>Each record is read once more for its version. A command of more than that many goes without: it would take longer than it takes somebody else to change something.</summary>
		public const int RecordsMax=100;
		private static readonly AsyncLocal<Scope?> _asyncLocalScope=new AsyncLocal<Scope?>();
		private readonly List<TableBase> _listRows=new List<TableBase>();
		private readonly Dictionary<(Type type,long num),string> _dictETags=new Dictionary<(Type,long),string>();
		private readonly Dictionary<string,string> _dictETagsOfOperations=new Dictionary<string,string>(StringComparer.Ordinal);
		private readonly Dictionary<string,List<long>> _dictNumsOfOperations=new Dictionary<string,List<long>>(StringComparer.Ordinal);

		private sealed class Scope:IDisposable {
			public ShownRecords ShownRecords { get; }
			private readonly Scope? _scopeOuter;

			public Scope(ShownRecords shownRecords) {
				ShownRecords=shownRecords;
				_scopeOuter=_asyncLocalScope.Value;
				_asyncLocalScope.Value=this;
			}

			public void Dispose() {
				_asyncLocalScope.Value=_scopeOuter;
			}
		}

		#region What was shown
		///<summary>The rows as the window has them. They are compared with what is stored when the command is made.</summary>
		public static ShownRecords Of<T>(IEnumerable<T?> enumerableRows) where T:TableBase {
			ShownRecords shownRecords=new ShownRecords();
			shownRecords._listRows.AddRange(enumerableRows.Where(x => x!=null).Select(x => x!));
			return shownRecords;
		}

		public static ShownRecords Of<T>(params T?[] arrayRows) where T:TableBase {
			return Of((IEnumerable<T?>)arrayRows);
		}

		///<summary>For records that a window shows in its own way: their versions as they are now, before it asks the person. Throws ApiException.</summary>
		public static ShownRecords ReadNow<T>(params long[] arrayNums) where T:TableBase {
			ShownRecords shownRecords=new ShownRecords();
			if(ChangedWhole.IsAsReadCompared()) {
				foreach(long num in arrayNums.Distinct()) {
					shownRecords._dictETags[(typeof(T),num)]=ApiRows.ReadETag<T>(num);
				}
			}
			return shownRecords;
		}

		///<summary>The version of what the window read, for a command that takes one If-Match.</summary>
		public static ShownRecords OfETag(ApiOperation apiOperation,string? eTag) {
			ShownRecords shownRecords=new ShownRecords();
			if(!string.IsNullOrEmpty(eTag)) {
				shownRecords._dictETagsOfOperations[apiOperation.OperationId]=eTag!;
			}
			return shownRecords;
		}

		///<summary>The members of a group as the window showed them. Null: it does not know them.</summary>
		public static ShownRecords OfNums(ApiOperation apiOperation,IEnumerable<long>? enumerableNums) {
			ShownRecords shownRecords=new ShownRecords();
			if(enumerableNums!=null) {
				shownRecords._dictNumsOfOperations[apiOperation.OperationId]=enumerableNums.Distinct().ToList();
			}
			return shownRecords;
		}

		///<summary>The commands until it is disposed, on this thread and those that it starts, are made by who saw this.</summary>
		public IDisposable Begin() {
			return new Scope(this);
		}
		#endregion What was shown

		#region What the command sends
		///<summary>The versions of the records as they were shown, by their numbers, or null. Throws ApiPreconditionFailedException, with nothing sent, when one is another by now. One that is gone is left out: the API
		///says so, or ends a merge that stopped part-way.</summary>
		internal static Dictionary<string,string>? GetETags<T>(ApiOperation apiOperation,string what,IEnumerable<long> enumerableNums) where T:TableBase {
			ShownRecords? shownRecords=_asyncLocalScope.Value?.ShownRecords;
			if(shownRecords==null || !ChangedWhole.IsAsReadCompared()) {
				return null;
			}
			List<long> listNums=enumerableNums.Where(x => x>0).Distinct().ToList();
			if(listNums.Count>RecordsMax) {
				return null;
			}
			Dictionary<string,string> dictETags=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(long num in listNums) {
				string eTag=shownRecords.GetETagOfRow<T>(apiOperation,what,num);
				if(eTag!="") {
					dictETags[num.ToString(CultureInfo.InvariantCulture)]=eTag;
				}
			}
			return dictETags.Count==0 ? null : dictETags;
		}

		///<summary>The same as JSON, for a body made by hand.</summary>
		internal static void AddETags<T>(JsonObject body,ApiOperation apiOperation,string what,IEnumerable<long> enumerableNums) where T:TableBase {
			Dictionary<string,string>? dictETags=GetETags<T>(apiOperation,what,enumerableNums);
			if(dictETags!=null) {
				body["ETags"]=new JsonObject(dictETags.Select(x => KeyValuePair.Create(x.Key,(JsonNode?)x.Value)));
			}
		}

		///<summary>The If-Match of a command on one record, or "" for none.</summary>
		internal static string GetETag<T>(ApiOperation apiOperation,string what,long num) where T:TableBase {
			ShownRecords? shownRecords=_asyncLocalScope.Value?.ShownRecords;
			return shownRecords==null || !ChangedWhole.IsAsReadCompared() ? "" : shownRecords.GetETagOfRow<T>(apiOperation,what,num);
		}

		///<summary>The If-Match of a command on what the window read as a whole, or "" for none.</summary>
		internal static string GetETag(ApiOperation apiOperation) {
			ShownRecords? shownRecords=_asyncLocalScope.Value?.ShownRecords;
			return shownRecords!=null && ChangedWhole.IsAsReadCompared() && shownRecords._dictETagsOfOperations.TryGetValue(apiOperation.OperationId,out string? eTag) ? eTag : "";
		}

		///<summary>The members of the group, or null.</summary>
		internal static List<long>? GetNums(ApiOperation apiOperation) {
			ShownRecords? shownRecords=_asyncLocalScope.Value?.ShownRecords;
			return shownRecords!=null && ChangedWhole.IsAsReadCompared() && shownRecords._dictNumsOfOperations.TryGetValue(apiOperation.OperationId,out List<long>? listNums) ? listNums : null;
		}

		private string GetETagOfRow<T>(ApiOperation apiOperation,string what,long num) where T:TableBase {
			if(_dictETags.TryGetValue((typeof(T),num),out string? eTag)) {
				return eTag;
			}
			T? row=_listRows.OfType<T>().FirstOrDefault(x => ApiRows.GetNum(x)==num);
			if(row==null) {
				return "";
			}
			try {
				return ApiRows.ReadETagAsShown(row,apiOperation,what);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return "";
			}
		}
		#endregion What the command sends
	}
}
