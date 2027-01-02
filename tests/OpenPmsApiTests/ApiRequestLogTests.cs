// PARITY-WEB (docs/specs/parity-web.md, section 4): what the program has asked the server, for Diagnostics: the operation's name, when, how long and how it ended, and nothing that could tell of a patient.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiRequestLogTests {
		///<summary>The first request is refused, each later one finds no server.</summary>
		private sealed class Handler:HttpMessageHandler {
			private int _count;

			protected override HttpResponseMessage Send(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				if(++_count>1) {
					throw new HttpRequestException(HttpRequestError.ConnectionError,"synthetic");
				}
				return new HttpResponseMessage(HttpStatusCode.NotFound) { Content=new StringContent("{\"title\":\"Synthetic Secretname\"}",System.Text.Encoding.UTF8,"application/problem+json") };
			}

			protected override System.Threading.Tasks.Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				return System.Threading.Tasks.Task.FromResult(Send(httpRequestMessage,cancellationToken));
			}
		}

		private static string GetText(ApiRequestLog apiRequestLog) {
			LocalDiagnostics.DiagnosticsText diagnosticsText=new LocalDiagnostics.DiagnosticsText();
			LocalDiagnostics.AddRequests(diagnosticsText,apiRequestLog);
			return diagnosticsText.ToString();
		}

		[TestMethod]
		public void Requests_AreListedByName_TheNewestFirst_WithNothingOfThePatient() {
			ApiRequestLog apiRequestLog=new ApiRequestLog();
			StringAssert.Contains(GetText(apiRequestLog),"  Requests: none");
			using ApiTransport apiTransport=new ApiTransport(ApiAddress.Parse("127.0.0.1:1"),new HttpClient(new Handler()) { Timeout=Timeout.InfiniteTimeSpan },null,x => { },apiRequestLog:apiRequestLog);
			for(int i=0;i<2;i++) {
				Assert.Throws<ApiException>(() => apiTransport.Send<System.Text.Json.Nodes.JsonObject>(new ApiCall(ApiOperations.GetPatient) { AccessToken="synthetic-token",
					PathValues=new Dictionary<string,long> { ["PatNum"]=987654 } }));
			}
			string text=GetText(apiRequestLog);
			List<string> listLines=text.Split(new[] { Environment.NewLine },StringSplitOptions.RemoveEmptyEntries).Where(x => x.Contains("getPatient")).ToList();
			Assert.IsTrue(listLines.Count>=2,text);
			StringAssert.Matches(listLines[^1],new Regex(@"^  \d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3} getPatient: 404, [\d,]+ ms$"));
			StringAssert.Matches(listLines[0],new Regex(@" getPatient: no answer, [\d,]+ ms$"));
			foreach(string secret in new[] { "987654","synthetic-token","Secretname","127.0.0.1","patients/" }) {
				Assert.IsFalse(text.Contains(secret),secret);
			}
		}

		[TestMethod]
		public void OnlyTheLastOnesAreKept_AndOneWithoutAnEndSaysSo() {
			ApiRequestLog apiRequestLog=new ApiRequestLog();
			for(int i=0;i<ApiRequestLog.COUNT_MAX+5;i++) {
				apiRequestLog.Begin(i<5 ? ApiOperations.GetHealth : ApiOperations.GetCapabilities,TimeProvider.System);
			}
			List<ApiRequestNoted> listApiRequestsNoted=apiRequestLog.GetAll();
			Assert.AreEqual(ApiRequestLog.COUNT_MAX,listApiRequestsNoted.Count);
			Assert.IsTrue(listApiRequestsNoted.All(x => x.OperationId=="getCapabilities"));
			Assert.AreEqual("still waiting",listApiRequestsNoted[0].GetOutcomeText());
		}
	}
}
