// MA-ROUTE-PROC (docs/specs/api-procedures.md, section 11): what the procedures area's tests share: a session to the fake API with the area routed, stored
// procedures served as the API serves them, and the questions the API asks. No database exists in this suite, so a routed writer that touches one fails.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class ProceduresApiKit:IDisposable {
		private readonly ApiTransport _transport;
		public FakeApiServer Server { get; }
		public FakeRowsApi Rows { get; }
		public FakeSetupListsApi Api { get; }
		public List<string> ListLog { get; }=new List<string>();
		///<summary>How often this computer read its cache of multi-visit groups again.</summary>
		public int CountMultiVisitsRefreshed { get; private set; }
		///<summary>The procedures of which the program was told that they are complete now (Materials used, the attachments prompt).</summary>
		public List<long> ListProcNumsCompleted { get; }=new List<long>();

		private readonly bool _isPrefsFilled;

		public ProceduresApiKit() {
			if(B.Prefs.DictIsNull()) {//no database, and a new Procedure asks for DxIcdVersion
				_isPrefsFilled=true;
				B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
			}
			Server=ApiTestKit.StartServer();
			Rows=new FakeRowsApi(ProcedureTables.Code,ProcedureTables.ProcCodeNote,ProcedureTables.CodeGroup);
			Api=new FakeSetupListsApi();
			Server.Rows=Rows;
			Server.SetupLists=Api;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Procedures;
			ProcedureSaves.ActionRefreshMultiVisitsOverride=() => CountMultiVisitsRefreshed++;
			B.InventoryTracking.ProcCompleted+=ListProcNumsCompleted.Add;
			B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
			Server.ClearRequests();
		}

		public void Dispose() {
			B.Security.CurUser=null;
			B.InventoryTracking.ProcCompleted-=ListProcNumsCompleted.Add;
			ProcedureSaves.ActionRefreshMultiVisitsOverride=null;
			ProcedureNotesApi.FuncReadNewestOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			if(_isPrefsFilled) {
				B.Prefs.ClearCache();
			}
			_transport.Dispose();
			Server.Dispose();
		}

		///<summary>A planned procedure as the program reads one: no text is null.</summary>
		public static B.Procedure MakeProcedure(long procNum,Action<B.Procedure>? action=null) {
			B.Procedure procedure=new B.Procedure { PatNum=5,CodeNum=31,ProvNum=2,ClinicNum=3,ProcStatus=B.ProcStat.TP,ProcFee=120,ProcDate=new DateTime(2026,12,1),
				DateTP=new DateTime(2026,12,1),ToothNum="3",Surf="MO",IcdVersion=10 };
			ChartEntry.MakeUnsaved(procedure);//fills the texts
			procedure.ProcNum=procNum;
			procedure.DateEntryC=new DateTime(2026,12,1);
			action?.Invoke(procedure);
			return procedure;
		}

		public static string PathOf(long procNum) {
			return "/procedurelogs/"+procNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>The procedure as it is stored.</summary>
		public void Store(B.Procedure procedure) {
			Api.Documents[PathOf(procedure.ProcNum)]=ApiRowValues.ToJson(ProcedureTables.Procedure,procedure);
		}

		///<summary>Someone else's change of one column.</summary>
		public void ChangeElsewhere(long procNum,string column,JsonNode? value) {
			Api.Documents[PathOf(procNum)][column]=value;
		}

		public JsonObject GetStored(long procNum) {
			return Api.Documents[PathOf(procNum)];
		}

		///<summary>Serves saveProcedure: the fields sent are stored, and what action does beside them.</summary>
		public void ServeSave(Action<FakeSetupListsApi.Call,JsonObject>? action=null) {
			Api.Serve(ApiOperations.SaveProcedure,call => {
				JsonObject jsonObject=Api.Documents["/procedurelogs/"+call.Values[0]].DeepClone().AsObject();
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body["Procedure"] as JsonObject??new JsonObject()) {
					jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				action?.Invoke(call,jsonObject);
				Api.Documents["/procedurelogs/"+call.Values[0]]=jsonObject;
				return jsonObject.DeepClone();
			},call => "/procedurelogs/"+call.Values[0]);
		}

		///<summary>Serves createProcedures: each entry is stored with a number.</summary>
		public void ServeCreate(Action<FakeSetupListsApi.Call>? action=null) {
			Api.Serve(ApiOperations.CreateProcedures,call => {
				action?.Invoke(call);
				JsonArray jsonArray=new JsonArray();
				foreach(JsonNode? jsonNodeEntry in call.Body["Entries"]!.AsArray()) {
					JsonObject jsonObject=ApiRowValues.ToJson(ProcedureTables.Procedure,new B.Procedure());
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonNodeEntry!.AsObject().Where(x => jsonObject.ContainsKey(x.Key))) {
						jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					jsonObject["ProcNum"]=Api.NextKey();
					jsonObject["PatNum"]=call.Body["PatNum"]!.DeepClone();
					jsonObject["DiscountPlanAmt"]=12.5;//the API's own column
					Api.Documents[PathOf((long)jsonObject["ProcNum"]!)]=jsonObject;
					jsonArray.Add(jsonObject.DeepClone());
				}
				return new JsonObject { ["Items"]=jsonArray,["Warnings"]=new JsonArray() };
			});
		}

		///<summary>An operation whose answer is the procedures named in ProcNums, as they are stored after action.</summary>
		public void ServeMany(ApiOperation apiOperation,Action<JsonObject,JsonObject> actionOne,params string[] arrayWarnings) {
			Api.Serve(apiOperation,call => {
				JsonArray jsonArray=new JsonArray();
				foreach(JsonNode? jsonNode in call.Body["ProcNums"]!.AsArray()) {
					JsonObject jsonObject=GetStored((long)jsonNode!);
					actionOne(call.Body,jsonObject);
					jsonArray.Add(jsonObject.DeepClone());
				}
				return new JsonObject { ["Items"]=jsonArray,["Warnings"]=new JsonArray(arrayWarnings.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) };
			});
		}

		///<summary>409 question, as the service asks it.</summary>
		public static FakeSetupListsApi.Refusal Question(string code,string text,params (string name,JsonNode? value)[] arrayMembers) {
			return new FakeSetupListsApi.Refusal(409,"question","A question to answer before going on",x => {
				x["question"]=new JsonObject { ["code"]=code,["text"]=text,["choices"]=new JsonArray(new JsonObject { ["value"]="Yes",["label"]="Yes" },
					new JsonObject { ["value"]="No",["label"]="No" }) };
				foreach((string name,JsonNode? value) in arrayMembers) {
					x[name]=value;
				}
			});
		}

		///<summary>A refusal with the program's words as its detail.</summary>
		public static FakeSetupListsApi.Refusal Refused(int status,string code,string words) {
			return new FakeSetupListsApi.Refusal(status,code,"The procedure cannot be changed this way",x => x["detail"]=words);
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		public void AssertRequests(params string[] arrayRequests) {
			CollectionAssert.AreEqual(arrayRequests,TakeRequests());
		}

		///<summary>The bodies of the requests that had one, in their order.</summary>
		public List<JsonObject> GetBodies() {
			return Server.GetRequests().Where(x => x.Body!="").Select(x => JsonNode.Parse(x.Body)!.AsObject()).ToList();
		}

		public JsonObject GetBody() {
			return GetBodies().Last();
		}

		public static void AssertJson(string expected,JsonNode? jsonNode) {
			Assert.AreEqual(expected.Replace('\'','"'),jsonNode?.ToJsonString());
		}

		///<summary>No detail of a refusal is in the log.</summary>
		public void AssertNotLogged(string words) {
			Assert.IsFalse(ListLog.Any(x => x.Contains(words,StringComparison.Ordinal)),words);
		}
	}
}
