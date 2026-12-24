// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, section 11): what the tests of the time clock, supplies and accounting share: a session to the fake API with one
// area routed, a signed-in user, and stored rows with their ETags. No database exists in this suite, so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TimeClock;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class AreaKit:IDisposable {
		public const long UserNumMe=7;
		private readonly ApiTransport _transport;
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		private readonly B.Userod? _userodWas=B.Security.CurUser;
		public FakeApiServer Server { get; }
		public FakeSetupListsApi Api { get; }=new FakeSetupListsApi();
		public FakeRowsApi Rows { get; }
		public List<string> ListLog { get; }=new List<string>();
		///<summary>Where this test's punches wait.</summary>
		public string FolderPunches { get; }=Path.Combine(Path.GetTempPath(),"opms-punches-"+Guid.NewGuid().ToString("N"));
		public DateTime DateTimeNow { get; set; }=new DateTime(2026,3,4,8,2,0);

		public AreaKit(ApiArea apiArea) {
			Server=ApiTestKit.StartServer();
			Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			Server.Rows=Rows;
			Server.SetupLists=Api;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,UserNumMe,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==apiArea;
			Punches.FolderOverride=FolderPunches;
			Punches.FuncGetNowOverride=() => DateTimeNow;
			B.Security.CurUser=new B.Userod { UserNum=UserNumMe,UserName="Example" };
			Server.ClearRequests();
		}

		public void Dispose() {
			B.Security.CurUser=_userodWas;
			Punches.FolderOverride=null;
			Punches.FuncGetNowOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_prefsFilled.Dispose();
			_transport.Dispose();
			Server.Dispose();
			if(Directory.Exists(FolderPunches)) {
				Directory.Delete(FolderPunches,recursive:true);
			}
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
		public string Store<T>(T row) where T:B.TableBase {
			string path=ClinicalKit.PathOf(row);
			Api.Documents[path]=ClinicalKit.ToJson(row);
			return path;
		}
	}
}
