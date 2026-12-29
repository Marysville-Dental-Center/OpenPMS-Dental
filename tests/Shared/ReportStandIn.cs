// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): a report's answer as the OpenPMS API gives it, made from the rows that a test has: the columns as they are named here, the sums over all rows and
// over each group. Made-up data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsTestsShared {
	public sealed class ReportStandInTable {
		private readonly List<(string key,string kind,string flags)> _listColumns;
		private readonly List<object?[]> _listRows=new List<object?[]>();
		private readonly string _groupBy;

		///<param name="arrayColumns">"Key:Kind", with ":Sum", ":List" or ":Masked" after it.</param>
		public ReportStandInTable(string key,string groupBy,params string[] arrayColumns) {
			Key=key;
			_groupBy=groupBy;
			_listColumns=arrayColumns.Select(x => x.Split(':')).Select(x => (x[0],x[1],x.Length>2 ? x[2] : "")).ToList();
		}

		public string Key { get; }
		public int Count => _listRows.Count;
		public IReadOnlyList<(string key,string kind,string flags)> Columns => _listColumns;

		public ReportStandInTable Add(params object?[] arrayValues) {
			if(arrayValues.Length!=_listColumns.Count) {
				throw new ArgumentException(Key+" has "+_listColumns.Count+" columns.");
			}
			_listRows.Add(arrayValues);
			return this;
		}

		public decimal Sum(string keyColumn) {
			return Sums(_listRows)[keyColumn]!.GetValue<decimal>();
		}

		private JsonObject Sums(List<object?[]> listRows) {
			JsonObject jsonObject=new JsonObject();
			for(int i=0;i<_listColumns.Count;i++) {
				if(_listColumns[i].flags=="Sum") {
					jsonObject[_listColumns[i].key]=listRows.Sum(x => Convert.ToDecimal(x[i]??0m,CultureInfo.InvariantCulture));
				}
			}
			return jsonObject;
		}

		public JsonArray GetRows(int skip,int take) {
			return new JsonArray(_listRows.Skip(skip).Take(take).Select(x => (JsonNode)new JsonArray(x.Select((value,i) => ToNode(value,_listColumns[i].kind)).ToArray())).ToArray());
		}

		private static JsonNode? ToNode(object? value,string kind) {
			switch(value) {
				case null:
					return null;
				case DateTime dateTime:
					return kind=="DateTime" ? new DateTimeOffset(dateTime,TimeSpan.FromHours(-8)).ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture)
						: dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
				case string text:
					return text;
				case bool isYes:
					return isYes;
				case IEnumerable list:
					return new JsonArray(list.Cast<object>().Select(x => ToNode(x,kind)).ToArray());
				default:
					return JsonSerializer.SerializeToNode(value);
			}
		}

		///<param name="countFirst">How many rows come with the run; the others are for listReportRunRows.</param>
		public JsonObject ToJson(int countFirst=5000) {
			JsonArray jsonArrayGroups=new JsonArray();
			int indexGroup=_listColumns.FindIndex(x => x.key==_groupBy);
			if(_groupBy!="") {
				foreach(IGrouping<string,object?[]> grouping in _listRows.GroupBy(x => Convert.ToString(x[indexGroup],CultureInfo.InvariantCulture)??"")) {
					jsonArrayGroups.Add(new JsonObject { ["Value"]=ToNode(grouping.First()[indexGroup],_listColumns[indexGroup].kind),["Count"]=grouping.Count(),["Sums"]=Sums(grouping.ToList()) });
				}
			}
			return new JsonObject {
				["Key"]=Key,
				["Columns"]=new JsonArray(_listColumns.Select(x => (JsonNode)new JsonObject { ["Key"]=x.key,["Kind"]=x.kind,["IsList"]=x.flags=="List",["IsSum"]=x.flags=="Sum",["IsMasked"]=x.flags=="Masked" })
					.ToArray()),
				["Rows"]=GetRows(0,countFirst),
				["RowsNext"]=_listRows.Count>countFirst ? countFirst : (int?)null,
				["Count"]=_listRows.Count,
				["Sums"]=Sums(_listRows),
				["GroupBy"]=_groupBy=="" ? null : _groupBy,
				["Groups"]=jsonArrayGroups,
			};
		}
	}

	public static class ReportStandIn {
		public const string RUN_ID="run-7f3a";

		///<summary>A run that has succeeded, read on December 28, 2026 at 9:12 in Los Angeles.</summary>
		public static JsonObject MakeRun(string report,IEnumerable<ReportStandInTable> tables,int countFirst=5000,string runId=RUN_ID) {
			JsonObject jsonObject=MakeRunState(report,"Succeeded",runId);
			jsonObject["DateTimeAsOf"]="2026-12-28T09:12:00-08:00";
			jsonObject["Tables"]=new JsonArray(tables.Select(x => (JsonNode)x.ToJson(countFirst)).ToArray());
			return jsonObject;
		}

		public static JsonObject MakeRunState(string report,string state,string runId=RUN_ID) {
			return new JsonObject {
				["RunId"]=runId,["Report"]=report,["State"]=state,["Ahead"]=null,["Done"]=null,["Total"]=null,["DateTimeAsOf"]=null,["Error"]=null,["Tables"]=new JsonArray(),["Totals"]=new JsonArray(),
				["Notes"]=new JsonArray(),
				["Used"]=new JsonObject { ["DateFrom"]=null,["DateTo"]=null,["AsOf"]=null,["ClinicNums"]=null,["IsAllClinics"]=true,["ProvNums"]=null,["IsAllProviders"]=true,["PatNums"]=null,["Text"]=null,
					["Options"]=new JsonObject(),["IsCopy"]=false },
			};
		}

		public static void AddTotal(JsonObject jsonObjectRun,string key,decimal value) {
			jsonObjectRun["Totals"]!.AsArray().Add(new JsonObject { ["Key"]=key,["Kind"]="Money",["Value"]=value });
		}

		public static ReportRun ToRun(JsonObject jsonObjectRun) {
			return JsonSerializer.Deserialize<ReportRun>(jsonObjectRun.ToJsonString(),ApiJson.Options)!;
		}
	}
}
