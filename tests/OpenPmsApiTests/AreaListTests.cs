// docs/specs/api-areas.json: what the program asks an API's capabilities for before it saves or reads an area through it (ApiRouting). An implementation of the API can hold what it lists against it: one operation that is
// missing refuses the whole area. Made from the program's own lists.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AreaListTests {
		///<summary>Set to 1 to write the list anew.</summary>
		private const string ENV_WRITE="OPMS_WRITE_API_AREAS";
		private const string ABOUT="What Open PMS - Dental looks for in getCapabilities before it uses an area of the API. Saves: every operation of saves, the feature on its path (null: none) and the jobs' features on theirs. "
			+"Reads: every operation of reads, and readFeatures on their paths; the area's own feature is not asked. An area without saves or reads has none. Made by AreaListTests; write it anew with "+ENV_WRITE+"=1.";

		[TestMethod]
		public void List_IsWhatTheProgramAsksFor() {
			string pathList=Path.Combine(ApiAreaTests.FindRepoRoot(),"docs","specs","api-areas.json");
			string[] arrayLines=MakeText().Split('\n');
			if(Environment.GetEnvironmentVariable(ENV_WRITE)=="1") {
				File.WriteAllText(pathList,string.Join("\r\n",arrayLines)+"\r\n",new UTF8Encoding(false));
				Assert.Inconclusive("api-areas.json written anew: "+arrayLines.Length+" lines.");
			}
			Assert.IsTrue(File.Exists(pathList),"docs/specs/api-areas.json is missing: write it with "+ENV_WRITE+"=1.");
			string[] arrayStored=File.ReadAllLines(pathList);
			Assert.AreEqual("",string.Join("\r\n",arrayStored.Except(arrayLines).Select(x => "no longer so: "+x.Trim()).Concat(arrayLines.Except(arrayStored).Select(x => "not in the list: "+x.Trim()))),
				"The API's side reads this list. Write it anew with "+ENV_WRITE+"=1 and tell them.");
			CollectionAssert.AreEqual(arrayLines,arrayStored,"The order, or an operation of one area that another has too.");
		}

		[TestMethod]
		public void List_HasEveryAreaOnce_AndNothingEmptyThatIsUsed() {
			JsonArray jsonArray=JsonNode.Parse(MakeText())!["areas"]!.AsArray();
			CollectionAssert.AreEqual(Enum.GetNames<ApiArea>(),jsonArray.Select(x => (string)x!["area"]!).ToArray());
			foreach(JsonNode? jsonNode in jsonArray) {
				string area=(string)jsonNode!["area"]!;
				Assert.IsTrue(jsonNode["saves"]!.AsArray().Count>0 || jsonNode["reads"]!.AsArray().Count>0,area);
			}
			JsonNode ledger=jsonArray.Single(x => (string)x!["area"]! =="Ledger")!;
			Assert.AreEqual("/payments LedgerArea",(string)ledger["path"]!+" "+(string)ledger["feature"]!);
			CollectionAssert.AreEqual(new[] { "/workflow/jobs FinanceCharges","/workflow/jobs LateCharges" },ledger["jobs"]!.AsArray().Select(x => (string)x!["path"]!+" "+(string)x!["feature"]!).ToArray());
			Assert.AreEqual(ApiRouting.GetReadFeatures(ApiArea.ReferenceData).Count,jsonArray.Single(x => (string)x!["area"]! =="ReferenceData")!["readFeatures"]!.AsArray().Count);
			Assert.IsNull(jsonArray.Single(x => (string)x!["area"]! =="Maintenance")!["feature"]);
		}

		///<summary>One operation on a line, so that a difference names it.</summary>
		private static string MakeText() {
			JsonArray jsonArray=new JsonArray();
			foreach(ApiArea apiArea in Enum.GetValues<ApiArea>()) {
				(string path,string feature)? feature=ApiRouting.GetFeature(apiArea);
				jsonArray.Add(new JsonObject {
					["area"]=apiArea.ToString(),
					["path"]=feature?.path,
					["feature"]=feature?.feature,
					["jobs"]=new JsonArray(ApiRouting.GetJobFeatures(apiArea).Select(x => (JsonNode)new JsonObject { ["path"]=x.path,["feature"]=x.feature }).ToArray()),
					["saves"]=ToArray(ApiRouting.GetOperationIds(apiArea)),
					["reads"]=ToArray(ApiRouting.GetReadOperationIds(apiArea)),
					["readFeatures"]=new JsonArray(ApiRouting.GetReadFeatures(apiArea).Select(x => (JsonNode)new JsonObject { ["path"]=x.path,["feature"]=x.feature }).ToArray()),
				});
			}
			JsonObject jsonObject=new JsonObject { ["about"]=ABOUT,["areas"]=jsonArray };
			return jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Replace("\r\n","\n");
		}

		private static JsonArray ToArray(IEnumerable<string> enumerableOperationIds) {
			return new JsonArray(enumerableOperationIds.Distinct().OrderBy(x => x,StringComparer.Ordinal).Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());
		}
	}
}
