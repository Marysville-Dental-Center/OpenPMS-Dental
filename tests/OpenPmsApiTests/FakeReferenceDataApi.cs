// API-READS, L1 (docs/specs/api-reads.md, section 3.3): the fake OpenPMS API's getReferenceData: every list of the specification with the rows that a test gives it, each with a version that follows
// from its rows. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	public sealed class FakeReferenceDataApi {
		///<summary>The rows of each list, as they are answered.</summary>
		public Dictionary<string,JsonArray> DictRows { get; }=ApiReferenceLists.All.ToDictionary(x => x.Name,x => new JsonArray(),StringComparer.Ordinal);
		///<summary>Changes the answer before it goes out.</summary>
		public Action<JsonArray>? ActionOnItems { get; set; }

		public string GetVersion(string name) {
			return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(DictRows[name].ToJsonString()))).Substring(0,12);
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest) {
			Dictionary<string,string[]> dictQuery=recordedRequest.PathAndQuery.Split('?').Skip(1).SelectMany(x => x.Split('&')).Select(x => x.Split('='))
				.ToDictionary(x => Uri.UnescapeDataString(x[0]),x => Uri.UnescapeDataString(x[1]).Split(','),StringComparer.Ordinal);
			string[] arrayNames=dictQuery.TryGetValue("Lists",out string[]? arrayLists) ? arrayLists : DictRows.Keys.ToArray();
			if(dictQuery.Keys.Any(x => x!="Lists" && x!="Have") || arrayNames.Any(x => !DictRows.ContainsKey(x))) {
				return (400,new JsonObject { ["title"]="Not a list.",["status"]=400,["code"]="validation_failed" }.ToJsonString(),"","application/problem+json",false,false);
			}
			HashSet<string> hashSetHave=new HashSet<string>(dictQuery.TryGetValue("Have",out string[]? arrayHave) ? arrayHave : Array.Empty<string>(),StringComparer.Ordinal);
			JsonArray jsonArray=new JsonArray();
			foreach(string name in DictRows.Keys.Where(x => arrayNames.Contains(x))) {
				JsonObject jsonObject=new JsonObject { ["Name"]=name,["Version"]=GetVersion(name) };
				if(!hashSetHave.Contains(name+":"+GetVersion(name))) {
					jsonObject["Rows"]=DictRows[name].DeepClone();
				}
				jsonArray.Add(jsonObject);
			}
			ActionOnItems?.Invoke(jsonArray);
			return (200,new JsonObject { ["Items"]=jsonArray,["ServerDateTime"]="2026-12-01T00:00:00Z" }.ToJsonString(),"","application/json",false,false);
		}
	}
}
