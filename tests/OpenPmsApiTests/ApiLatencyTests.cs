// SPEED (docs/specs/speed.md, section 6): what a call to the OpenPMS API costs over a network, and what two calls in a row cost that one could be.
// Opt-in (OPMS_PERF=1, OPMS_PERF_OUT a folder for the results), as PerfTests: the program's own transport, TLS 1.3 with both certificates, against the
// fake API behind a relay on this computer that adds a network's round trip. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiLatencyTests {
		[TestMethod]
		public void MeasureCalls() {
			string folder=Environment.GetEnvironmentVariable("OPMS_PERF_OUT")??"";
			if(Environment.GetEnvironmentVariable("OPMS_PERF")!="1" || folder=="") {
				Assert.Inconclusive("Measurements are opt-in: set OPMS_PERF=1 and OPMS_PERF_OUT to a folder for the results.");
			}
			using PrefsFilled prefsFilled=new PrefsFilled();
			using FakeApiServer server=ApiTestKit.StartServer();
			server.Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			long key=server.Rows.Add(ApiRowTables.Get(typeof(B.ZipCode)),new JsonObject { ["ZipCodeDigits"]="98270",["City"]="Town0",["State"]="WA",["IsFrequent"]=true });
			using LatencyRelay relay=new LatencyRelay(int.Parse(server.Address.Split(':')[1],CultureInfo.InvariantCulture));
			StringBuilder stringBuilder=new StringBuilder("roundTripMs\twhat\trequests\tturns\tconnections\tms\r\n");
			try {
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
				int town=0;
				foreach(double latency in new[] { 0,0.3,3,10 }) {
					relay.LatencyMs=latency;
					for(int pass=0;pass<2;pass++) {//the first pass compiles
						using ApiTransport transport=ApiTestKit.CreateTransport("127.0.0.1:"+relay.Port,new List<string>());
						ApiSession? apiSession=null;
						Measure("sign-in: a new connection and createAuthSession",1,
							() => apiSession=ApiSession.Open(transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null));
						ApiRows.FuncGetSessionOverride=() => apiSession!;
						Measure("one read on the open connection",20,
							() => apiSession!.Send<JsonObject>(new ApiCall(ApiRowTables.Get(typeof(B.ZipCode)).Get!) { PathValues=new Dictionary<string,long> { ["ZipCodeNum"]=key } }));
						Measure("one save: a read for the ETag, then the write",20,() => {
							B.ZipCode zipCodeOld=new B.ZipCode { ZipCodeNum=key,ZipCodeDigits="98270",City="Town"+town,State="WA",IsFrequent=true };
							B.ZipCode zipCode=new B.ZipCode { ZipCodeNum=key,ZipCodeDigits="98270",City="Town"+(town+1),State="WA",IsFrequent=true };
							Assert.IsTrue(ApiRows.Update(zipCode,zipCodeOld));
							town++;
						});
						void Measure(string what,int count,Action action) {
							server.ClearRequests();
							int turns=relay.Turns;
							int connections=relay.Connections;
							Stopwatch stopwatch=Stopwatch.StartNew();
							for(int i=0;i<count;i++) {
								action();
							}
							double ms=stopwatch.Elapsed.TotalMilliseconds/count;
							if(pass==0) {
								return;
							}
							stringBuilder.Append(string.Join("\t",new object[] { latency,what,(double)server.GetRequests().Count/count,(double)(relay.Turns-turns)/count,
								relay.Connections-connections,Math.Round(ms,2) }.Select(x => Convert.ToString(x,CultureInfo.InvariantCulture)))+"\r\n");
						}
					}
				}
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
				ApiRows.FuncGetSessionOverride=null;
			}
			Directory.CreateDirectory(folder);
			File.WriteAllText(Path.Combine(folder,"api-calls.tsv"),stringBuilder.ToString());
		}
	}
}
