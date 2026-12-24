// MA-ROUTE-LEDGER (docs/specs/api-ledger.md): the ledger against the fake API: the session, rows stored under their paths, the operations served from the request, and what went out. No
// database exists in this suite: a direct write fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class LedgerApiKit:IDisposable {
		private readonly ApiTransport _transport;
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		///<summary>The thread's own: the first control a test makes puts Windows Forms' in its place, which the next test on the thread must not inherit.</summary>
		private readonly SynchronizationContext? _synchronizationContext=SynchronizationContext.Current;
		public FakeApiServer Server { get; }
		public FakeSetupListsApi Api { get; }=new FakeSetupListsApi();
		public List<string> ListLog { get; }=new List<string>();
		///<summary>The codes of the questions put to the user, in their order.</summary>
		public List<string> ListAsked { get; }=new List<string>();

		public LedgerApiKit() {
			Server=ApiTestKit.StartServer();
			Server.SetupLists=Api;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Ledger;
			B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
			Server.ClearRequests();
		}

		public void Dispose() {
			SynchronizationContext.SetSynchronizationContext(_synchronizationContext);
			B.Security.CurUser=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_prefsFilled.Dispose();
			_transport.Dispose();
			Server.Dispose();
		}

		///<summary>Puts a question to a user who answers Yes.</summary>
		public string? Yes(ApiQuestion apiQuestion) {
			ListAsked.Add(apiQuestion.Code);
			return "Yes";
		}

		///<summary>And to one who presses Cancel.</summary>
		public string? Cancel(ApiQuestion apiQuestion) {
			ListAsked.Add(apiQuestion.Code);
			return null;
		}

		#region Rows
		public static string PathOf(string resource,long key) {
			return "/"+resource+"/"+key.ToString(CultureInfo.InvariantCulture);
		}

		public void Store<T>(string resource,long key,T row) where T:B.TableBase {
			Api.Documents[PathOf(resource,key)]=ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);
		}

		public JsonObject GetStored(string resource,long key) {
			return Api.Documents[PathOf(resource,key)];
		}

		public bool IsStored(string resource,long key) {
			return Api.Documents.ContainsKey(PathOf(resource,key));
		}

		///<summary>The columns a body has are put on the stored row; members that are no column are left.</summary>
		public static void Merge(JsonObject jsonObjectRow,JsonObject jsonObjectBody) {
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectBody.Where(x => jsonObjectRow.ContainsKey(x.Key)).ToList()) {
				jsonObjectRow[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
		}

		///<summary>A new row of what the body has, stored under a number of its own.</summary>
		public JsonObject Add<T>(string resource,JsonObject jsonObjectBody,Action<JsonObject>? action=null) where T:B.TableBase,new() {
			long key=Api.NextKey();
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<T>(),new T());
			Merge(jsonObject,jsonObjectBody);
			jsonObject[ApiRowTables.Get<T>().Key]=key;
			action?.Invoke(jsonObject);
			Api.Documents[PathOf(resource,key)]=jsonObject;
			return jsonObject;
		}

		///<summary>Serves a create of one row.</summary>
		public void ServeCreate<T>(ApiOperation apiOperation,string resource,Action<JsonObject>? action=null) where T:B.TableBase,new() {
			Api.Serve(apiOperation,call => Add<T>(resource,call.Body,action).DeepClone());
		}

		///<summary>Serves an update of one row, whose key is the path's.</summary>
		public void ServeUpdate(ApiOperation apiOperation,string resource) {
			Api.Serve(apiOperation,call => {
				JsonObject jsonObject=Api.Documents["/"+resource+"/"+call.Values[0]].DeepClone().AsObject();
				Merge(jsonObject,call.Body);
				Api.Documents["/"+resource+"/"+call.Values[0]]=jsonObject;
				return jsonObject.DeepClone();
			},call => "/"+resource+"/"+call.Values[0]);
		}

		public void ServeDelete(ApiOperation apiOperation,string resource,Action<FakeSetupListsApi.Call>? action=null) {
			Api.Serve(apiOperation,call => {
				action?.Invoke(call);
				Api.Documents.Remove("/"+resource+"/"+call.Values[0]);
				return null;
			},call => "/"+resource+"/"+call.Values[0]);
		}
		#endregion Rows

		#region Requests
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

		///<summary>The Idempotency-Keys of the requests that had one, in their order.</summary>
		public List<string> GetKeys() {
			return Server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Where(x => x!="").ToList();
		}
		#endregion Requests

		public static void AssertJson(string expected,JsonNode? jsonNode) {
			Assert.AreEqual(expected.Replace('\'','"'),jsonNode?.ToJsonString());
		}

		///<summary>No direct write: the direct code of these methods would ask for a database, which this suite has none of.</summary>
		public static void AssertStops(string method,Action action) {
			StringAssert.StartsWith(Assert.ThrowsExactly<InvalidOperationException>(action,method).Message,method+" writes the database");
		}
	}
}
