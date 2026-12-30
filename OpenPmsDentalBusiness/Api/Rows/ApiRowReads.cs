// API-READS (docs/specs/api-reads.md, section 3.2): plain reads through the OpenPMS API: a row by its key, many by their keys, and the rows of a table
// by the filters that the specification declares for its list (Generated/ApiRowFilters.g.cs). A list that is longer than a page is read page by page.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Rows {
	public static partial class ApiRows {
		private static ApiRowReader<T> ReaderFor<T>() where T:TableBase {
			return new ApiRowReader<T>(ApiRowTables.Get(typeof(T)),FuncGetSessionOverride??ApiConnection.GetSession);
		}

		///<summary>The row, or null when there is none with this key (as Crud.SelectOne). Nothing is asked for a key of 0 or below.</summary>
		public static T? Get<T>(long key) where T:TableBase {
			return ReaderFor<T>().Get(key);
		}

		///<summary>The rows with these keys, in the order of their keys, each once; a key without a row is passed over. One call for each ApiTransport.ValuesPerCall keys. Throws InvalidOperationException
		///for a table of whose list the specification does not say (x-filter) that it can be asked by many of its own keys.</summary>
		public static List<T> GetMany<T>(IEnumerable<long> keys) where T:TableBase {
			return ReaderFor<T>().GetMany(keys);
		}

		///<summary>Every row that the filter lets through, all of them without one: new PatientFilter { PatStatus=... }. A list that leaves rows out by itself (deleted procedures) does so here too. In the order of the API's list, but where a filter has more values than one call takes: then
		///the rows of the first values come first. What a caller needs in an order it sorts. A filter with an empty list of values gives no rows and asks nothing. Throws ArgumentException for a
		///value that the filter does not take, before anything is sent.</summary>
		public static List<T> List<T>(ApiRowFilter<T>? apiRowFilter=null) where T:TableBase {
			return ReaderFor<T>().List(apiRowFilter);
		}

		///<summary>READS-SETUP: the first rows of the list, for a window that shows no more than so many. No page is asked for once they are there.</summary>
		public static List<T> List<T>(ApiRowFilter<T>? apiRowFilter,int rowsMax) where T:TableBase {
			return ReaderFor<T>().List(apiRowFilter,rowsMax);
		}

		///<summary>As List, with more members of each row that are yes or no and no columns of the table. One that is missing is refused: it is not "no".</summary>
		public static List<(T row,bool[] arrayIsOn)> ListWithFlags<T>(ApiRowFilter<T> apiRowFilter,params string[] members) where T:TableBase {
			Dictionary<T,bool[]> dictFlags=new Dictionary<T,bool[]>(ReferenceEqualityComparer.Instance);
			ApiRowReader<T> apiRowReader=ReaderFor<T>();
			apiRowReader.ActionRead=(row,jsonObject) => dictFlags[row]=Array.ConvertAll(members,x => jsonObject[x] is JsonValue jsonValue && jsonValue.TryGetValue(out bool isOn) ? isOn
				: throw ApiRowValues.MakeInvalidAnswer(ApiRowTables.Get<T>().List!.OperationId,x));
			return apiRowReader.List(apiRowFilter).ConvertAll(x => (x,dictFlags[x]));
		}

		///<summary>READS-CLINICAL: as List, each row with a text that the answer has beside the table's columns, as the name of its code; null as the answer has it.</summary>
		public static List<(T row,string? text)> ListWithText<T>(ApiRowFilter<T> apiRowFilter,string member) where T:TableBase {
			Dictionary<T,string?> dictTexts=new Dictionary<T,string?>(ReferenceEqualityComparer.Instance);
			ApiRowReader<T> apiRowReader=ReaderFor<T>();
			apiRowReader.ActionRead=(row,jsonObject) => dictTexts[row]=jsonObject[member]?.GetValue<string>();
			return apiRowReader.List(apiRowFilter).ConvertAll(x => (x,dictTexts[x]));
		}

		///<summary>READS-SETUP: whether the filter lets any row through. One row is asked for.</summary>
		public static bool Any<T>(ApiRowFilter<T> apiRowFilter) where T:TableBase {
			return ReaderFor<T>().Any(apiRowFilter);
		}
	}

	///<summary>The filters of a table's list: a class for each table is generated from the specification, so a filter that is not declared there does not compile.</summary>
	public abstract class ApiRowFilter<T> where T:TableBase {
		///<summary>Puts each filter that is set into the query.</summary>
		public abstract void Fill(ApiRowQuery apiRowQuery);
	}

	///<summary>The query of a list: the values as the API reads them, checked against what the specification says of each filter. A message has the filter's name and never its value.</summary>
	public sealed class ApiRowQuery {
		private readonly string _operationId;
		private readonly List<KeyValuePair<string,string>> _listPairs=new List<KeyValuePair<string,string>>();
		private KeyValuePair<string,List<string>>? _valuesLong;
		private int _valuesOfCall;

		///<summary>A filter has an empty list of values: no row can have one of them.</summary>
		public bool IsNothingAsked { get; private set; }

		public ApiRowQuery(string operationId) {
			_operationId=operationId;
		}

		#region One value
		internal void Add(string name,long? value,long minimum=long.MinValue,long maximum=long.MaxValue,bool isRequired=false) {
			AddOne(name,value==null ? null : ToText(name,value.Value,minimum,maximum),isRequired);
		}

		internal void Add(string name,bool? value,bool isRequired=false) {
			AddOne(name,value==null ? null : value.Value ? "true" : "false",isRequired);
		}

		internal void Add(string name,string? value,int minLength=0,int maxLength=int.MaxValue,string[]? arrayNames=null,bool isRequired=false) {
			AddOne(name,value==null ? null : ToText(name,value,minLength,maxLength,arrayNames),isRequired);
		}

		///<summary>A date, or a moment on the practice's clock.</summary>
		internal void Add(string name,DateTime? value,bool hasTime,bool isRequired=false) {
			string? text=null;
			if(value!=null) {
				text=hasTime ? PracticeClock.ToApiText(value.Value)??throw MakeRefused(name,"it has no date") : value.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			}
			AddOne(name,text,isRequired);
		}

		internal void Add<TEnum>(string name,TEnum? value,ApiRowEnum apiRowEnum,bool isRequired=false) where TEnum:struct,Enum {
			AddOne(name,value==null ? null : ToText(name,value.Value,apiRowEnum),isRequired);
		}

		private void AddOne(string name,string? text,bool isRequired) {
			if(text!=null) {
				_listPairs.Add(new KeyValuePair<string,string>(name,text));
			}
			else if(isRequired) {
				throw MakeRefused(name,"the list is not given without it");
			}
		}
		#endregion One value

		#region Many values
		internal void Add(string name,IReadOnlyCollection<long>? values,long minimum=long.MinValue,long maximum=long.MaxValue,int maxItems=int.MaxValue,bool isRequired=false) {
			AddMany(name,values?.Select(x => ToText(name,x,minimum,maximum)),maxItems,isRequired);
		}

		internal void Add(string name,IReadOnlyCollection<string>? values,int minLength=0,int maxLength=int.MaxValue,string[]? arrayNames=null,int maxItems=int.MaxValue,bool isRequired=false) {
			//The API parts the values at the commas.
			AddMany(name,values?.Select(x => x.Trim()=="" || x.Contains(',') ? throw MakeRefused(name,"one of the texts is empty or has a comma") : ToText(name,x,minLength,maxLength,arrayNames)),
				maxItems,isRequired);
		}

		internal void Add<TEnum>(string name,IReadOnlyCollection<TEnum>? values,ApiRowEnum apiRowEnum,int maxItems=int.MaxValue,bool isRequired=false) where TEnum:struct,Enum {
			AddMany(name,values?.Select(x => ToText(name,x,apiRowEnum)),maxItems,isRequired);
		}

		private void AddMany(string name,IEnumerable<string>? enumerableTexts,int maxItems,bool isRequired) {
			maxItems=Math.Min(maxItems,ApiTransport.ValuesPerCall);
			if(enumerableTexts==null) {
				AddOne(name,null,isRequired);
				return;
			}
			List<string> listTexts=enumerableTexts.Distinct(StringComparer.Ordinal).ToList();
			if(listTexts.Count==0) {
				IsNothingAsked=true;
			}
			else if(listTexts.Count<=maxItems) {
				AddOne(name,Join(listTexts),isRequired);
			}
			else if(_valuesLong!=null) {
				throw MakeRefused(name,"another filter of this list has more values than one call takes, too");
			}
			else {
				_valuesLong=new KeyValuePair<string,List<string>>(name,listTexts);
				_valuesOfCall=maxItems;
			}
		}

		private static string Join(IEnumerable<string> enumerableTexts) {
			return string.Join(",",enumerableTexts);
		}
		#endregion Many values

		///<summary>The query of each list to read: one, or several when a filter has more values than one call takes. A row can be in two of them, when the filter compares two columns or the row is changed meanwhile.</summary>
		public IEnumerable<List<KeyValuePair<string,string>>> GetQueries() {
			if(IsNothingAsked) {
				yield break;
			}
			if(_valuesLong==null) {
				yield return _listPairs.ToList();
				yield break;
			}
			for(int i=0;i<_valuesLong.Value.Value.Count;i+=_valuesOfCall) {
				yield return _listPairs.Append(new KeyValuePair<string,string>(_valuesLong.Value.Key,Join(_valuesLong.Value.Value.Skip(i).Take(_valuesOfCall)))).ToList();
			}
		}

		private string ToText(string name,long value,long minimum,long maximum) {
			if(value<minimum || value>maximum) {
				throw MakeRefused(name,"the number is out of the range that the specification gives");
			}
			return value.ToString(CultureInfo.InvariantCulture);
		}

		private string ToText(string name,string value,int minLength,int maxLength,string[]? arrayNames) {
			if(value.Length<minLength || value.Length>maxLength) {
				throw MakeRefused(name,"the text is shorter or longer than the specification says");
			}
			if(arrayNames!=null && !arrayNames.Contains(value,StringComparer.Ordinal)) {
				throw MakeRefused(name,"it is none of the names that the specification has");
			}
			if(value.Length>0 && char.IsWhiteSpace(value[0])) {
				throw MakeRefused(name,"it starts with a blank, which the API does not compare");
			}
			return value;
		}

		private string ToText<TEnum>(string name,TEnum value,ApiRowEnum apiRowEnum) where TEnum:struct,Enum {
			return apiRowEnum.GetName(Convert.ToInt64(value,CultureInfo.InvariantCulture))??throw MakeRefused(name,"its number has no name in the specification");
		}

		private ArgumentException MakeRefused(string name,string reason) {
			return new ArgumentException(_operationId+" cannot be asked by this "+name+": "+reason+".",name);
		}
	}

	///<summary>The reads of ApiRows for one described table and session.</summary>
	public sealed class ApiRowReader<T> where T:TableBase {
		private const string ITEMS="Items";
		private const string NEXT="Next";
		///<summary>So many answers in a row without a new row, or so many places lost in all, and the reading ends with an error: the list changes faster than it can be read.</summary>
		private const int CALLS_WITHOUT_ROWS=20;
		private const int PLACES_LOST=100;
		///<summary>How far the reading goes back first when the place where it stopped is gone.</summary>
		private const int ROWS_BACK=100;
		private readonly ApiRowTable _apiRowTable;
		private readonly Func<ApiSession> _funcGetSession;
		///<summary>Gets each row of a list with what the answer has of it.</summary>
		public Action<T,JsonObject>? ActionRead { get; set; }

		public ApiRowReader(ApiRowTable apiRowTable,Func<ApiSession> funcGetSession) {
			if(apiRowTable.TypeRow!=typeof(T)) {
				throw new ArgumentException("The description of "+apiRowTable.TypeRow.Name+" is not "+typeof(T).Name+"'s.",nameof(apiRowTable));
			}
			_apiRowTable=apiRowTable;
			_funcGetSession=funcGetSession;
		}

		public T? Get(long key) {
			ApiOperation apiOperation=Require(_apiRowTable.Get,"get");
			if(key<=0) {
				return null;
			}
			JsonObject jsonObject;
			try {
				jsonObject=_funcGetSession().Send<JsonObject>(new ApiCall(apiOperation) { PathValues=new Dictionary<string,long> { [_apiRowTable.Key]=key } }).Value!;
			}
			catch(ApiException ex) when(ex.Status==404 && ex.Code=="not_found") {
				return null;
			}
			if(GetKey(jsonObject,apiOperation.OperationId)!=key) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,_apiRowTable.Key);
			}
			return (T)ApiRowValues.FromRead(_apiRowTable,jsonObject,apiOperation.OperationId);
		}

		public List<T> GetMany(IEnumerable<long> keys) {
			ApiOperation apiOperation=Require(_apiRowTable.List,"list");
			if(_apiRowTable.KeysFilter=="") {//A call for each would be slow without anybody seeing why.
				throw new InvalidOperationException(apiOperation.OperationId+" has no filter by many "+_apiRowTable.Key+" that the specification describes (docs/specs/api-reads.md, section 13, item 7).");
			}
			ApiRowQuery apiRowQuery=new ApiRowQuery(apiOperation.OperationId);
			apiRowQuery.Add(_apiRowTable.KeysFilter,keys.Where(x => x>0).ToList(),maxItems:_apiRowTable.KeysMaximum);
			return Read(apiOperation,apiRowQuery).OrderBy(x => (long)_apiRowTable.FieldKey.GetValue(x)!).ToList();
		}

		public List<T> List(ApiRowFilter<T>? apiRowFilter,int rowsMax=int.MaxValue) {
			ApiOperation apiOperation=Require(_apiRowTable.List,"list");
			ApiRowQuery apiRowQuery=new ApiRowQuery(apiOperation.OperationId);
			apiRowFilter?.Fill(apiRowQuery);
			return Read(apiOperation,apiRowQuery,rowsMax);
		}

		public bool Any(ApiRowFilter<T> apiRowFilter) {
			ApiOperation apiOperation=Require(_apiRowTable.List,"list");
			ApiRowQuery apiRowQuery=new ApiRowQuery(apiOperation.OperationId);
			apiRowFilter.Fill(apiRowQuery);
			return apiRowQuery.GetQueries().Any(x => GetItems(_funcGetSession().Send<JsonObject>(new ApiCall(apiOperation) {
				Query=x.Append(new KeyValuePair<string,string>("Limit","1")).ToList() }).Value!,apiOperation.OperationId).Count>0);
		}

		private List<T> Read(ApiOperation apiOperation,ApiRowQuery apiRowQuery,int rowsMax=int.MaxValue) {
			List<T> listRows=new List<T>();
			Dictionary<long,int> dictPlaces=new Dictionary<long,int>();
			foreach(List<KeyValuePair<string,string>> listQuery in apiRowQuery.GetQueries()) {
				foreach(T row in ReadPages(apiOperation,listQuery,rowsMax)) {
					long key=(long)_apiRowTable.FieldKey.GetValue(row)!;
					if(dictPlaces.TryGetValue(key,out int place)) {//once, as it was read last
						listRows[place]=row;
						continue;
					}
					dictPlaces.Add(key,listRows.Count);
					listRows.Add(row);
				}
			}
			return listRows.Take(rowsMax).ToList();
		}

		///<summary>Every page of a list. A page is asked for by its place (Offset), and the places move when somebody adds or deletes a row meanwhile. So each page starts with the last row of the one before: when
		///it does not, rows before it are gone, the next ones have moved up, and the reading goes back until it finds a row that it has. A row that is met again is taken once, as it is now. With an order that
		///does not change for a row, no row that is there the whole time is lost or doubled.</summary>
		private List<T> ReadPages(ApiOperation apiOperation,List<KeyValuePair<string,string>> listQuery,int rowsMax) {
			ApiSession apiSession=_funcGetSession();
			List<T> listRows=new List<T>();
			Dictionary<long,int> dictPlaces=new Dictionary<long,int>();
			long offset=0;
			int rowsBack=ROWS_BACK;
			int callsWithoutRows=0;
			int placesLost=0;
			while(true) {
				List<KeyValuePair<string,string>> listQueryPage=listQuery.ToList();
				listQueryPage.Add(new KeyValuePair<string,string>("Limit",_apiRowTable.RowsOfPage.ToString(CultureInfo.InvariantCulture)));
				if(offset>0) {
					listQueryPage.Add(new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)));
				}
				JsonObject jsonObject=apiSession.Send<JsonObject>(new ApiCall(apiOperation) { Query=listQueryPage }).Value!;
				List<(long key,JsonObject row)> listPage=GetItems(jsonObject,apiOperation.OperationId);
				bool isNext=HasNext(jsonObject,listPage.Count,apiOperation.OperationId);
				int countBefore=listRows.Count;
				bool isJoined=offset==0 || (listPage.Count>0 && dictPlaces.ContainsKey(listPage[0].key));
				if(isJoined) {
					foreach((long key,JsonObject jsonObjectRow) in listPage) {
						T row=(T)ApiRowValues.FromRead(_apiRowTable,jsonObjectRow,apiOperation.OperationId);
						ActionRead?.Invoke(row,jsonObjectRow);
						if(dictPlaces.TryGetValue(key,out int place)) {
							listRows[place]=row;
							continue;
						}
						dictPlaces.Add(key,listRows.Count);
						listRows.Add(row);
					}
					if(!isNext || listRows.Count>=rowsMax) {
						return listRows.Take(rowsMax).ToList();
					}
					if(listPage.Count<2) {
						throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,NEXT);//more is to come, and a page of one row never gets there
					}
					offset+=listPage.Count-1;
					rowsBack=ROWS_BACK;
				}
				else {
					placesLost++;
					offset=Math.Max(0,offset-rowsBack);
					rowsBack=Math.Min(rowsBack*4,Math.Max(1,_apiRowTable.RowsOfPage-1));
				}
				callsWithoutRows=listRows.Count>countBefore ? 0 : callsWithoutRows+1;
				if(callsWithoutRows>=CALLS_WITHOUT_ROWS || placesLost>=PLACES_LOST) {
					throw new ApiException(apiOperation.OperationId,200,"changed_while_read","","The list was changed again and again while it was read. Try again.");
				}
			}
		}

		private List<(long key,JsonObject row)> GetItems(JsonObject jsonObject,string operationId) {
			if(!(jsonObject[ITEMS] is JsonArray jsonArray) || jsonArray.Any(x => !(x is JsonObject))) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,ITEMS);
			}
			return jsonArray.Select(x => (GetKey(x!.AsObject(),operationId),x!.AsObject())).ToList();
		}

		private long GetKey(JsonObject jsonObject,string operationId) {
			return ApiRowValues.FromAnswer(_apiRowTable.FieldKey,jsonObject,operationId) as long?
				??throw ApiRowValues.MakeInvalidAnswer(operationId,_apiRowTable.Key);
		}

		///<summary>Whether more rows follow. Next is a link when there are; the place is worked out here and the link is not followed. The specification leaves Next out of two lists: there a full page may have more.
		///</summary>
		private bool HasNext(JsonObject jsonObject,int count,string operationId) {
			if(!jsonObject.TryGetPropertyValue(NEXT,out JsonNode? jsonNode)) {
				return count>=_apiRowTable.RowsOfPage;
			}
			if(jsonNode!=null && jsonNode.GetValueKind()!=JsonValueKind.String) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,NEXT);
			}
			return jsonNode!=null;
		}

		private ApiOperation Require(ApiOperation? apiOperation,string what) {
			return apiOperation??throw new InvalidOperationException("The specification has no \""+what+"\" for "+_apiRowTable.TypeRow.Name+".");
		}
	}
}
