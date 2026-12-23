// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, section 11): what the tests of the chart and clinical area share: a session to the fake API with the area routed. No
// database exists in this suite, so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class ClinicalKit:IDisposable {
		private readonly ApiTransport _transport;
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		public FakeApiServer Server { get; }
		public FakeRowsApi Rows { get; }
		public FakeSetupListsApi Api { get; }=new FakeSetupListsApi();
		public List<string> ListLog { get; }=new List<string>();

		public ClinicalKit() {
			Server=ApiTestKit.StartServer();
			Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			Server.Rows=Rows;
			Server.SetupLists=Api;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Clinical;
			B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
			Server.ClearRequests();
		}

		public void Dispose() {
			B.Security.CurUser=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_prefsFilled.Dispose();
			_transport.Dispose();
			Server.Dispose();
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		///<summary>The body of the last request that had one, of the requests not taken yet.</summary>
		public JsonObject GetBody() {
			return JsonNode.Parse(Server.GetRequests().Last(x => x.Body!="").Body)!.AsObject();
		}

		///<summary>Stores the row as the API has it, under its path, with its own ETag; the plain read of that path answers it.</summary>
		public void Store<T>(T row) where T:B.TableBase {
			Api.Documents[PathOf(row)]=ToJson(row);
		}

		public static string PathOf<T>(T row) where T:B.TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			return apiRowTable.Collection+"/"+apiRowTable.FieldKey.GetValue(row);
		}

		public static JsonObject ToJson<T>(T row) where T:B.TableBase {
			return ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);
		}

		///<summary>Serves an operation on a stored row (Store): the columns sent are stored, what action does beside them, and the row is the answer.</summary>
		public void ServeRow<T>(ApiOperation apiOperation,Action<FakeSetupListsApi.Call,JsonObject>? action=null) where T:B.TableBase {
			string collection=ApiRowTables.Get<T>().Collection;
			Api.Serve(apiOperation,call => {
				JsonObject jsonObject=Api.Documents[collection+"/"+call.Values[0]].DeepClone().AsObject();
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body.Where(x => jsonObject.ContainsKey(x.Key))) {
					jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				action?.Invoke(call,jsonObject);
				Api.Documents[collection+"/"+call.Values[0]]=jsonObject;
				return jsonObject.DeepClone();
			},call => collection+"/"+call.Values[0]);
		}

		public static void AssertJson(string expected,JsonNode? jsonNode) {
			Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(expected),jsonNode),"Expected "+expected+", got "+jsonNode?.ToJsonString());
		}
	}
}
