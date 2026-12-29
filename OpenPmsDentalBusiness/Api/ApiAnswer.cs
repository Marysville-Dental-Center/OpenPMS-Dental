// API-READS (docs/specs/api-reads.md, RD-7): an answer of the OpenPMS API as a window of supplies or accounting takes it: rows of the program's classes, single values, and lists that are longer than a page.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One object of an answer. Everything that is taken from it is checked: what is missing, or is not what it should be, throws ApiException (invalid_answer), which names the member and never its value.</summary>
	internal sealed class ApiAnswer {
		private readonly JsonObject _jsonObject;
		internal string OperationId { get; }

		internal ApiAnswer(JsonObject jsonObject,string operationId) {
			_jsonObject=jsonObject;
			OperationId=operationId;
		}

		#region Asking
		internal static ApiAnswer Send(ApiOperation apiOperation,Dictionary<string,long>? dictPath=null,params (string name,string? value)[] arrayQuery) {
			return new ApiAnswer(SetupListCalls.Send<JsonObject>(new ApiCall(apiOperation) { PathValues=dictPath,Query=ToQuery(arrayQuery) }).Value!,apiOperation.OperationId);
		}

		///<summary>Null when what is asked for by its number is not there any more.</summary>
		internal static ApiAnswer? SendOrNull(ApiOperation apiOperation,Dictionary<string,long> dictPath,params (string name,string? value)[] arrayQuery) {
			try {
				return Send(apiOperation,dictPath,arrayQuery);
			}
			catch(ApiException ex) when(ex.Status==404 && ex.Code=="not_found") {
				return null;
			}
		}

		internal static string? ToText(long number) {
			return number==0 ? null : number.ToString(CultureInfo.InvariantCulture);
		}

		internal static string? ToText(IEnumerable<long> numbers) {
			string text=string.Join(",",numbers.Distinct().Select(x => x.ToString(CultureInfo.InvariantCulture)));
			return text=="" ? null : text;
		}

		internal static string? ToText(DateTime date) {
			return date.Year<1880 ? null : date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		///<summary>The day as it is, also one long ago.</summary>
		internal static string ToTextOfDay(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static List<KeyValuePair<string,string>> ToQuery(IEnumerable<(string name,string? value)> enumerableQuery) {
			return enumerableQuery.Where(x => x.value!=null).Select(x => new KeyValuePair<string,string>(x.name,x.value!)).ToList();
		}
		#endregion Asking

		#region Taking
		internal T Row<T>() where T:TableBase {
			return (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),_jsonObject,OperationId);
		}

		private JsonNode? GetNode(string name) {
			if(!_jsonObject.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
				throw MakeInvalid(name);
			}
			return jsonNode;
		}

		internal ApiException MakeInvalid(string name) {
			return ApiRowValues.MakeInvalidAnswer(OperationId,name);
		}

		internal bool IsNull(string name) {
			return GetNode(name)==null;
		}

		internal ApiAnswer Part(string name) {
			return PartOrNull(name)??throw MakeInvalid(name);
		}

		internal ApiAnswer? PartOrNull(string name) {
			JsonNode? jsonNode=GetNode(name);
			return jsonNode==null ? null : new ApiAnswer(jsonNode as JsonObject??throw MakeInvalid(name),OperationId);
		}

		internal List<ApiAnswer> Parts(string name) {
			return (GetNode(name) as JsonArray??throw MakeInvalid(name)).Select(x => new ApiAnswer(x as JsonObject??throw MakeInvalid(name),OperationId)).ToList();
		}

		internal List<T> Rows<T>(string name) where T:TableBase {
			return Parts(name).Select(x => x.Row<T>()).ToList();
		}

		private T Take<T>(string name,Func<JsonNode,T> funcTake,T valueOfNull) {
			JsonNode? jsonNode=GetNode(name);
			if(jsonNode==null) {
				return valueOfNull;
			}
			try {
				return funcTake(jsonNode);
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is FormatException || ex is OverflowException || ex is JsonException) {
				throw MakeInvalid(name);//the reason could quote the value
			}
		}

		///<summary>"" for null.</summary>
		internal string Text(string name) {
			return Take(name,x => x.GetValue<string>(),"");
		}

		///<summary>0 for null.</summary>
		internal long Number(string name) {
			return Take(name,x => x.GetValue<long>(),0);
		}

		///<summary>An amount or a quantity; 0 for null.</summary>
		internal double Amount(string name) {
			return Take(name,x => x.GetValue<double>(),0);
		}

		internal bool YesNo(string name) {
			return Take(name,x => x.GetValue<bool>(),false);
		}

		///<summary>0001-01-01 for null.</summary>
		internal DateTime Date(string name) {
			return Take(name,x => DateTime.ParseExact(x.GetValue<string>(),"yyyy-MM-dd",CultureInfo.InvariantCulture),DateTime.MinValue);
		}

		///<summary>On the practice's clock; 0001-01-01 for null.</summary>
		internal DateTime Moment(string name) {
			return Take(name,x => PracticeClock.FromApi(x.Deserialize<DateTimeOffset>()),DateTime.MinValue);
		}

		///<summary>0 for null.</summary>
		internal TimeSpan Hours(string name) {
			return Take(name,x => ApiRowValues.ToTimeSpan(x.GetValue<string>()),TimeSpan.Zero);
		}
		#endregion Taking
	}

	///<summary>All rows of a list that comes in pages, and the first page's own members (a sum, what the list belongs to).</summary>
	internal sealed class ApiAnswerPages {
		public const int ROWS_OF_PAGE=1000;
		///<summary>So often a list is read again from its start because it changed meanwhile.</summary>
		private const int TRIES=5;
		internal ApiAnswer First { get; }
		internal IReadOnlyList<ApiAnswer> Items { get; }

		private ApiAnswerPages(ApiAnswer first,IReadOnlyList<ApiAnswer> items) {
			First=first;
			Items=items;
		}

		///<summary>funcKey tells a row from the others. When a row came or went between two pages, the places have moved, and the list is read again: no row is missing or there twice.</summary>
		internal static ApiAnswerPages Read(ApiOperation apiOperation,Func<ApiAnswer,(long,long)> funcKey,Dictionary<string,long>? dictPath=null,params (string name,string? value)[] arrayQuery) {
			for(int i=0;i<TRIES;i++) {
				ApiAnswerPages? apiAnswerPages=ReadOnce(apiOperation,funcKey,dictPath,arrayQuery);
				if(apiAnswerPages!=null) {
					return apiAnswerPages;
				}
			}
			throw new ApiException(apiOperation.OperationId,200,"changed_while_read","","The list was changed again and again while it was read. Try again.");
		}

		private static ApiAnswerPages? ReadOnce(ApiOperation apiOperation,Func<ApiAnswer,(long,long)> funcKey,Dictionary<string,long>? dictPath,(string name,string? value)[] arrayQuery) {
			ApiAnswer? first=null;
			long count=0;
			List<ApiAnswer> listItems=new List<ApiAnswer>();
			HashSet<(long,long)> hashSetKeys=new HashSet<(long,long)>();
			while(true) {
				List<(string,string?)> listQuery=arrayQuery.Append(("Limit",ApiAnswer.ToText(ROWS_OF_PAGE))).Append(("Offset",ApiAnswer.ToText(listItems.Count))).ToList();
				ApiAnswer page=ApiAnswer.Send(apiOperation,dictPath,listQuery.ToArray());
				if(first==null) {
					first=page;
					count=page.Number("Count");
				}
				List<ApiAnswer> listPage=page.Parts("Items");
				if(page.Number("Count")!=count || !listPage.All(x => hashSetKeys.Add(funcKey(x)))) {
					return null;
				}
				listItems.AddRange(listPage);
				if(page.IsNull("Next")) {
					return listItems.Count==count ? new ApiAnswerPages(first,listItems) : null;
				}
				if(listPage.Count==0) {
					throw page.MakeInvalid("Next");//more is to come, and none of it comes
				}
			}
		}
	}
}
