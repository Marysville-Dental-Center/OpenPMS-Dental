// The request of an operation that no action of an area sends, for a run of refusals (docs/specs/api-trial.md, 4.11): made from the operation's own types and from a row that is there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	public static class RefusalRequest {
		///<summary>So deep are the objects of a body filled that nobody has a row for.</summary>
		private const int MAX_DEPTH=4;

		///<summary>funcGetKey: a key that is there, by the name of its column, 0 when there is none. What is no key in the path becomes "x".</summary>
		public static string GetPath(string pathTemplate,Func<string,long> funcGetKey) {
			return Regex.Replace(pathTemplate,@"\{([^}]+)\}",x => IsKey(x.Groups[1].Value) ? funcGetKey(x.Groups[1].Value).ToString(CultureInfo.InvariantCulture) : "x",RegexOptions.CultureInvariant);
		}

		///<summary>What reads the row that the operation changes, or one like the row that it makes; null when no operation does.</summary>
		public static ApiOperation? FindRead(ApiOperation apiOperation,IEnumerable<ApiOperation> operations) {
			List<ApiOperation> listReads=operations.Where(x => x.Method=="GET").ToList();
			return listReads.FirstOrDefault(x => x.PathTemplate==apiOperation.PathTemplate && x.PathTemplate.EndsWith("}",StringComparison.Ordinal))
				??listReads.FirstOrDefault(x => Regex.IsMatch(x.PathTemplate,"^"+Regex.Escape(apiOperation.PathTemplate)+@"/\{[^/}]+\}$",RegexOptions.CultureInvariant))
				//An action on one row, /claims/{ClaimNum}/Split
				??listReads.Where(x => x.PathTemplate.EndsWith("}",StringComparison.Ordinal) && apiOperation.PathTemplate.StartsWith(x.PathTemplate+"/",StringComparison.Ordinal))
					.OrderByDescending(x => x.PathTemplate.Length).FirstOrDefault();
		}

		///<summary>The row's own values in the fields that the request has, and something of the right type in those it needs beside them.</summary>
		public static JsonObject MakeBody(Type typeRequest,JsonObject? jsonObjectRow,Func<string,long> funcGetKey) {
			return MakeObject(typeRequest,jsonObjectRow,funcGetKey,0);
		}

		private static bool IsKey(string name) {
			return name.EndsWith("Num",StringComparison.Ordinal);
		}

		private static JsonObject MakeObject(Type type,JsonObject? jsonObjectRow,Func<string,long> funcGetKey,int depth) {
			JsonObject jsonObject=new JsonObject();
			foreach(PropertyInfo propertyInfo in type.GetProperties(BindingFlags.Public|BindingFlags.Instance)) {
				string? name=propertyInfo.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name;
				if(name==null) {
					continue;
				}
				if(jsonObjectRow!=null && jsonObjectRow.ContainsKey(name)) {
					jsonObject[name]=jsonObjectRow[name]?.DeepClone();
				}
				else if(propertyInfo.GetCustomAttribute<JsonRequiredAttribute>()!=null) {
					jsonObject[name]=MakeValue(name,propertyInfo.PropertyType,funcGetKey,depth);
				}
			}
			return jsonObject;
		}

		private static JsonNode? MakeValue(string name,Type type,Func<string,long> funcGetKey,int depth) {
			type=Nullable.GetUnderlyingType(type)??type;
			if(type==typeof(string)) {
				return JsonValue.Create("x");
			}
			if(type==typeof(bool)) {
				return JsonValue.Create(false);
			}
			if(type==typeof(long) || type==typeof(int) || type==typeof(short) || type==typeof(byte) || type==typeof(decimal) || type==typeof(double)) {
				return JsonValue.Create(IsKey(name) ? funcGetKey(name) : 1);
			}
			if(type==typeof(DateTimeOffset) || type==typeof(DateTime)) {
				return JsonValue.Create(DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture));
			}
			if(type==typeof(DateOnly)) {
				return JsonValue.Create(DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
			}
			if(type.IsGenericType && type.GetGenericTypeDefinition()==typeof(List<>)) {
				return depth>=MAX_DEPTH ? new JsonArray() : new JsonArray(MakeValue(name.EndsWith("Nums",StringComparison.Ordinal) ? name.Substring(0,name.Length-1) : name,type.GetGenericArguments()[0],funcGetKey,depth+1));
			}
			return !type.IsClass || type.Namespace?.StartsWith("System",StringComparison.Ordinal)!=false || depth>=MAX_DEPTH ? new JsonObject() : MakeObject(type,null,funcGetKey,depth+1);
		}
	}
}
