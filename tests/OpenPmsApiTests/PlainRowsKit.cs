// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the fake API's rows with a session on them, for the tests of the plain readers. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class PlainRowsKit:IDisposable {
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		private readonly ApiTransport _transport;
		public FakeApiServer Server { get; }
		public FakeRowsApi Rows => Server.Rows!;

		///<summary>arrayApiAreas: those that are read through the API.</summary>
		public PlainRowsKit(params ApiArea[] arrayApiAreas) {
			Server=ApiTestKit.StartServer();
			Server.Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			_transport=ApiTestKit.CreateTransport(Server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsReadRoutedOverride=x => arrayApiAreas.Contains(x);
			Server.ClearRequests();
		}

		public void Dispose() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_transport.Dispose();
			Server.Dispose();
			_prefsFilled.Dispose();
		}

		///<summary>Adds a row and returns its key.</summary>
		public long Add<T>(JsonObject jsonObject) where T:B.TableBase {
			return Rows.Add(ApiRowTables.Get(typeof(T)),jsonObject);
		}

		///<summary>"GET path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+Uri.UnescapeDataString(x.PathAndQuery.Substring("/api/v1".Length)).Replace("&Limit=1000","",StringComparison.Ordinal)).ToList();
			Server.ClearRequests();
			return listRequests;
		}
	}
}
