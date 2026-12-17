// CH-AUTO (docs/specs/clearinghouse-automation-program.md, part A): with the API's ReportImport listed (feature on /workflow/jobs), Get Reports
// leaves every report of the OpenPMS API clearinghouse but the ERAs to the API; with EraPosting also listed it leaves them all, fetching no
// report; IsEveryReportImportedByApi needs both, and is false when the API cannot be asked. Against the fake API; fictional numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReportImportTests {
		private const long UserNum=7;

		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public FakeBillingChargesApi Billing { get; }=new FakeBillingChargesApi();
			public ApiTransport ApiTransport { get; }
			public ClearinghouseApiClient Client { get; }

			public Rig(bool isReportImportListed,bool isEraPostingListed) {
				FakeApiServer=ApiTestKit.StartServer();
				FakeApiServer.Clearinghouse=Fake;
				if(isReportImportListed) {
					Billing.Features.Add(BillingChargesClient.FeatureReportImport);
				}
				if(!isEraPostingListed) {
					Billing.Features.Remove(BillingChargesClient.FeatureEraPosting);
				}
				FakeApiServer.Billing=Billing;
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession apiSession=ApiSession.Open(ApiTransport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new ClearinghouseApiClient(() => apiSession);
				//One report of each kind the API's job imports, and an ERA.
				foreach((long reportNum,string type,string id,string set) in new[] { (1L,"Ack999","FA","999"),(2L,"ClaimAck277CA","HN","277"),
					(3L,"Remittance835","HP","835"),(4L,"TA1","FA","999") })
				{
					string x12=FakeClearinghouseApi.MakeInterchange(id,set,(int)reportNum);
					Fake.ListReports.Add(new ClearinghouseReport { ReportNum=reportNum,Type=type,State="Waiting",DateTimeAvailable=DateTimeOffset.UtcNow,
						Bytes=x12.Length });
					Fake.DictReportX12[reportNum]=x12;
				}
			}

			public List<long> Retrieve() {
				List<long> listImported=new List<long>();
				Assert.AreEqual("",OpenPmsApiClearinghouse.RetrieveReports(Client,null,(x,x12) => listImported.Add(x.ReportNum)));
				return listImported;
			}

			public int CountX12Fetched() {
				return FakeApiServer.GetRequests().Count(x => x.PathAndQuery.StartsWith("/api/v1/clearinghouse/reports/",StringComparison.Ordinal)
					&& x.PathAndQuery.EndsWith("/x12",StringComparison.OrdinalIgnoreCase));
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		[TestMethod]
		public void ReportImportListed_LeavesAllButTheErasToTheApi() {
			using Rig rig=new Rig(isReportImportListed:true,isEraPostingListed:false);
			CollectionAssert.AreEqual(new long[] { 3 },rig.Retrieve(),"Only the ERA is the program's while the API does not post them.");
			CollectionAssert.AreEqual(new long[] { 3 },rig.Fake.ListAcks.Select(x => x.reportNum).ToList(),"The program acknowledges only what it imported.");
		}

		[TestMethod]
		public void BothListed_NothingIsFetched() {
			using Rig rig=new Rig(isReportImportListed:true,isEraPostingListed:true);
			Assert.AreEqual(0,rig.Retrieve().Count);
			Assert.AreEqual(0,rig.CountX12Fetched(),"No report is fetched: the API imports them all.");
			Assert.AreEqual(0,rig.Fake.ListAcks.Count);
			Assert.IsTrue(rig.Client.IsEveryReportImportedByApi());
		}

		[TestMethod]
		public void NeitherListed_TheProgramImportsEveryReportAsBefore() {
			using Rig rig=new Rig(isReportImportListed:false,isEraPostingListed:false);
			CollectionAssert.AreEqual(new long[] { 1,2,3,4 },rig.Retrieve());
			Assert.IsFalse(rig.Client.IsEveryReportImportedByApi());
		}

		[TestMethod]
		public void EraPostingAlone_IsNotEveryReport() {
			using Rig rig=new Rig(isReportImportListed:false,isEraPostingListed:true);
			CollectionAssert.AreEqual(new long[] { 1,2,4 },rig.Retrieve(),"The API posts the ERA; the rest are still the program's.");
			Assert.IsFalse(rig.Client.IsEveryReportImportedByApi());
		}

		[TestMethod]
		public void IsEveryReportImportedByApiOrFalse_IsFalseWhenTheApiCannotBeAsked() {
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(
				() => throw new ClearinghouseApiNotServedException(ClearinghouseApiClient.MessageNotServed));
			Assert.IsFalse(OpenPmsApiClearinghouse.IsEveryReportImportedByApiOrFalse(clearinghouseApiClient));
			using Rig rig=new Rig(isReportImportListed:true,isEraPostingListed:true);
			Assert.IsTrue(OpenPmsApiClearinghouse.IsEveryReportImportedByApiOrFalse(rig.Client));
		}

		[TestMethod]
		public void TheMessages_SayWhatTheApiDoes() {
			StringAssert.Contains(OpenPmsApiClearinghouse.MessageReportsImportedByApi,"imports this clearinghouse's reports itself");
			StringAssert.Contains(OpenPmsApiClearinghouse.MessageReportSettingsForOthers,"for the other clearinghouses");
		}
	}
}
