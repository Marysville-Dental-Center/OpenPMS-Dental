// OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5; the service's design docs/program-links.md, section 11): the program links in the
// OpenPMS API against the fake API (FakeProgramLinksApi): the practice's own identifiers (Podium's integration name, CareCredit's partner code)
// required with Open Dental's refused, credentials sent write-only and shown as set or not set, the connection test with typed values, CareCredit's
// pages, pullbacks and batch actions, PaySimple's ACH checks and webhooks, Transworld's placements and status updates and their summaries, and a
// feature the API does not list refused with a clear message and no request. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ProgramLinks;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProgramLinksTests {
		private const long UserNum=7;
		private const long ProgramNumPodium=31;
		private const long ProgramNumCareCredit=32;
		private const long ProgramNumPaySimple=33;
		private const long ProgramNumTransworld=34;

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public ProgramLinksClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();

			public Rig(Action<FakeProgramLinksApi>? actionSetUp=null) {
				Server=ApiTestKit.StartServer();
				Server.ProgramLinks=new FakeProgramLinksApi { Workflow=Server.Workflow };
				Server.ProgramLinks.AddLink(ProgramNumPodium,"Podium",ProgramLinksClient.CredentialPodiumApiToken);
				Server.ProgramLinks.AddLink(ProgramNumCareCredit,"CareCredit",ProgramLinksClient.CredentialCareCreditClientId,
					ProgramLinksClient.CredentialCareCreditClientSecret);
				Server.ProgramLinks.AddLink(ProgramNumPaySimple,"PaySimple",ProgramLinksClient.CredentialPaySimpleApiUserName,
					ProgramLinksClient.CredentialPaySimpleApiKey);
				Server.ProgramLinks.AddLink(ProgramNumTransworld,"Transworld",ProgramLinksClient.CredentialTransworldSftpPassword);
				actionSetUp?.Invoke(Server.ProgramLinks);
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new ProgramLinksClient(() => Session,() => null);
			}

			public FakeProgramLinksApi Fake {
				get {
					return Server.ProgramLinks!;
				}
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		#region The practice's own identifiers
		[TestMethod]
		public void Identifiers_RequiredWithOpenDentalsRefused() {
			foreach(string value in new[] { "","  ","opendental","OpenDental"," OPENDENTAL " }) {
				Assert.AreEqual(ProgramLinkRules.ProblemPodiumIntegrationName,ProgramLinkRules.GetPodiumIntegrationNameProblem(value),"'"+value+"'");
				Assert.IsFalse(ProgramLinkRules.IsPodiumIntegrationNameUsable(value));
			}
			Assert.AreEqual(ProgramLinkRules.ProblemPodiumIntegrationName,ProgramLinkRules.GetPodiumIntegrationNameProblem(null));
			foreach(string value in new[] { ""," ","1065"," 1065 " }) {
				Assert.AreEqual(ProgramLinkRules.ProblemCareCreditPartnerCode,ProgramLinkRules.GetCareCreditPartnerCodeProblem(value),"'"+value+"'");
				Assert.IsFalse(ProgramLinkRules.IsCareCreditPartnerCodeUsable(value));
			}
			Assert.IsTrue(ProgramLinkRules.IsPodiumIntegrationNameUsable("example-dental"));
			Assert.IsTrue(ProgramLinkRules.IsCareCreditPartnerCodeUsable("OFFICE42"));
			Assert.IsTrue(ProgramLinkRules.IsCareCreditPartnerCodeUsable("10650"),"Only Open Dental's own code is refused.");
			StringAssert.Contains(ProgramLinkRules.GetPodiumIntegrationNameProblem(new string('a',ProgramLinkRules.IdentifierLengthMax+1)),"longer than 100");
			StringAssert.Contains(ProgramLinkRules.GetCareCreditPartnerCodeProblem("OFFICE\t42"),"not printable");
			//Open Dental's values are never shown as if they were the practice's; the practice's own are.
			Assert.AreEqual("",ProgramLinkRules.GetIdentifierShown("OpenDental",isPodium:true));
			Assert.AreEqual("",ProgramLinkRules.GetIdentifierShown("1065",isPodium:false));
			Assert.AreEqual("1065",ProgramLinkRules.GetIdentifierShown("1065",isPodium:true),"Podium's rule is its own.");
			Assert.AreEqual("example-dental",ProgramLinkRules.GetIdentifierShown(" example-dental ",isPodium:true));
		}
		#endregion The practice's own identifiers

		#region Credentials and tests
		[TestMethod]
		public void Credentials_AreSentWriteOnly_AndShownAsSetOrNotSet() {
			using Rig rig=new Rig();
			SystemProgramLink systemProgramLink=rig.Client.GetLink(ProgramLinksClient.PartPaySimple,ProgramNumPaySimple);
			Assert.AreEqual("Not set",ProgramLinkRules.GetCredentialStateText(systemProgramLink,ProgramLinksClient.CredentialPaySimpleApiKey,0));
			Dictionary<string,string?> dictValues=ProgramLinkRules.GetCredentialsToSend(new[] {
				new KeyValuePair<string,string>(ProgramLinksClient.CredentialPaySimpleApiUserName,"example-user"),
				new KeyValuePair<string,string>(ProgramLinksClient.CredentialPaySimpleApiKey,""),//left empty: keeps what the API has
			});
			CollectionAssert.AreEqual(new[] { ProgramLinksClient.CredentialPaySimpleApiUserName },dictValues.Keys.ToArray());
			systemProgramLink=rig.Client.SetCredentials(ProgramLinksClient.PartPaySimple,ProgramNumPaySimple,0,dictValues);
			Assert.AreEqual("Set 2026-12-12",ProgramLinkRules.GetCredentialStateText(systemProgramLink,ProgramLinksClient.CredentialPaySimpleApiUserName,0));
			Assert.AreEqual("Not set (uses the default)",
				ProgramLinkRules.GetCredentialStateText(systemProgramLink,ProgramLinksClient.CredentialPaySimpleApiUserName,2),"A clinic without its own.");
			Assert.IsFalse(ProgramLinkRules.IsCredentialSet(systemProgramLink,ProgramLinksClient.CredentialPaySimpleApiUserName,2));
			Assert.AreEqual("Unknown",ProgramLinkRules.GetCredentialStateText(null,ProgramLinksClient.CredentialPaySimpleApiKey,0),"The API not read.");
			//A clinic's key, and a cleared one (null).
			rig.Client.SetCredentials(ProgramLinksClient.PartPaySimple,ProgramNumPaySimple,2,new Dictionary<string,string?> {
				[ProgramLinksClient.CredentialPaySimpleApiKey]="synthetic-key-2" });
			systemProgramLink=rig.Client.SetCredentials(ProgramLinksClient.PartPaySimple,ProgramNumPaySimple,2,new Dictionary<string,string?> {
				[ProgramLinksClient.CredentialPaySimpleApiKey]=null });
			Assert.AreEqual("Not set",ProgramLinkRules.GetCredentialStateText(systemProgramLink,ProgramLinksClient.CredentialPaySimpleApiKey,2));
			CollectionAssert.AreEqual(new[] { "example-user","synthetic-key-2",null },rig.Fake.ListCredentialsSent.Select(x => x.Item4).ToArray());
			//The values went to the API only: never answered back, never logged.
			RecordedRequest recordedRequestRead=rig.Server.GetRequests().Last(x => x.Method=="POST");
			Assert.IsFalse(rig.Server.GetRequests().Where(x => x.Method=="GET").Any(x => x.GetAllText().Contains("synthetic-key-2")));
			Assert.IsFalse(string.Join("\n",rig.ListLog).Contains("synthetic-key-2"),"The transport's log has no credential.");
			Assert.IsTrue(recordedRequestRead.GetHeader("Idempotency-Key")!="","A credential change carries an idempotency key.");
		}

		[TestMethod]
		public void Test_TypedValuesOrTheStoredOnes_AndItsText() {
			using Rig rig=new Rig();
			SystemProgramLinkTest systemProgramLinkTest=rig.Client.Test(ProgramLinksClient.PartTransworld,ProgramNumTransworld,5);
			Assert.IsTrue(systemProgramLinkTest.Passed);
			Assert.AreEqual(0,rig.Fake.ListTests.Last().Item3.Count,"No values: the stored credentials.");
			Assert.AreEqual(5,rig.Fake.ListTests.Last().Item2);
			Assert.AreEqual("The connection test passed.",ProgramLinkRules.GetTestText(systemProgramLinkTest));
			Assert.IsNull(systemProgramLinkTest.FailureCode);
			Assert.IsFalse(ProgramLinkRules.IsHostKeyRefused(systemProgramLinkTest));
			rig.Fake.IsTestPassed=false;
			rig.Fake.TestMessage="The SFTP server refused the user name or password.";
			rig.Fake.TestFailureCode=ProgramLinksClient.FailureCredentialsRejected;
			systemProgramLinkTest=rig.Client.Test(ProgramLinksClient.PartCareCredit,ProgramNumCareCredit,0,new Dictionary<string,string> {
				[ProgramLinksClient.CredentialCareCreditClientId]="typed-id",[ProgramLinksClient.CredentialCareCreditClientSecret]="typed-secret" });
			CollectionAssert.AreEquivalent(new[] { "ClientId","ClientSecret" },rig.Fake.ListTests.Last().Item3);
			Assert.AreEqual("credentials_rejected",systemProgramLinkTest.FailureCode);
			Assert.IsFalse(ProgramLinkRules.IsHostKeyRefused(systemProgramLinkTest));
			Assert.AreEqual("The connection test failed: The SFTP server refused the user name or password.",ProgramLinkRules.GetTestText(systemProgramLinkTest));
		}

		[TestMethod]
		public void Test_HostKeyRefusal_ByFailureCode_NeverByMessage() {
			using Rig rig=new Rig();
			rig.Fake.IsTestPassed=false;
			//A host-key refusal: the code says so, whatever the message's words.
			rig.Fake.TestMessage="The SFTP server's key changed: stored SHA256:synthetic-a, presented SHA256:synthetic-b.";
			rig.Fake.TestFailureCode=ProgramLinksClient.FailureHostKeyRefused;
			SystemProgramLinkTest systemProgramLinkTest=rig.Client.Test(ProgramLinksClient.PartTransworld,ProgramNumTransworld,0);
			Assert.AreEqual("host_key_refused",systemProgramLinkTest.FailureCode);
			Assert.IsTrue(ProgramLinkRules.IsHostKeyRefused(systemProgramLinkTest));
			Assert.AreEqual("The connection test failed: "+rig.Fake.TestMessage,ProgramLinkRules.GetTestText(systemProgramLinkTest),
				"The window shows the message for staff, as before.");
			//A message naming a host key is not a refusal without the code: an answer without FailureCode is the generic failure.
			rig.Fake.TestMessage="The SFTP server's host key could not be read.";
			rig.Fake.TestFailureCode=null;
			systemProgramLinkTest=rig.Client.Test(ProgramLinksClient.PartTransworld,ProgramNumTransworld,0);
			Assert.IsNull(systemProgramLinkTest.FailureCode);
			Assert.IsFalse(ProgramLinkRules.IsHostKeyRefused(systemProgramLinkTest));
			Assert.AreEqual("The connection test failed: The SFTP server's host key could not be read.",ProgramLinkRules.GetTestText(systemProgramLinkTest));
			//Other codes are not host-key refusals; a passed test never is, whatever it carries.
			foreach(string failureCode in new[] { ProgramLinksClient.FailureUnreachable,ProgramLinksClient.FailureCredentialsMissing,"HOST_KEY_REFUSED" }) {
				Assert.IsFalse(ProgramLinkRules.IsHostKeyRefused(new SystemProgramLinkTest { Passed=false,FailureCode=failureCode }),failureCode);
			}
			Assert.IsFalse(ProgramLinkRules.IsHostKeyRefused(new SystemProgramLinkTest { Passed=true,FailureCode=ProgramLinksClient.FailureHostKeyRefused }));
		}

		[TestMethod]
		public void LinkStatus_UsableOrItsProblems() {
			Assert.AreEqual("",ProgramLinkRules.GetLinkStatusText(null));
			SystemProgramLink systemProgramLink=new SystemProgramLink { Usable=true };
			Assert.AreEqual("Usable.",ProgramLinkRules.GetLinkStatusText(systemProgramLink));
			systemProgramLink=new SystemProgramLink { Usable=false,Problems=new List<string> { "Enter the partner code Synchrony issued the practice." },
				LastError=" CareCredit refused the credentials. " };
			Assert.AreEqual("Not usable: Enter the partner code Synchrony issued the practice. Last error: CareCredit refused the credentials.",
				ProgramLinkRules.GetLinkStatusText(systemProgramLink));
		}

		[TestMethod]
		public void FeatureNotListed_IsRefusedWithoutARequest() {
			using Rig rig=new Rig(x => x.Features.Remove("CareCredit"));
			ProgramLinkNotServedException ex=Assert.ThrowsExactly<ProgramLinkNotServedException>(() => rig.Client.OpenCareCreditPage(
				ProgramLinkRules.GetCareCreditPageRequest("AP","C",4001,0,0,false,null,0,0,0,null,null,null,0)));
			Assert.AreEqual(ProgramLinksClient.GetMessageNotServed(ProgramLinksClient.PartCareCredit),ex.Message);
			StringAssert.Contains(ex.Message,"CareCredit");
			Assert.IsFalse(rig.Fake.ListCalls.Any(x => x.Contains("/carecredit/")),"Nothing was sent: there is no fallback.");
			//The other links are still served.
			Assert.IsTrue(rig.Client.IsServed(ProgramLinksClient.PartTransworld));
			Assert.IsFalse(rig.Client.IsServed(ProgramLinksClient.PartCareCredit));
		}

		[TestMethod]
		public void Refusal_TheApisMessageForTheCodesItExplains() {
			using Rig rig=new Rig(x => x.Refusal=Tuple.Create(422,ProgramLinksClient.CodeNotUsable,"CareCredit is not usable: enter the partner code."));
			ApiException ex=Assert.Throws<ApiException>(() => rig.Client.ReprocessCareCreditBatches(new long[] { 501 }));
			Assert.AreEqual(ProgramLinksClient.CodeNotUsable,ex.Code);
			Assert.AreEqual(ex.Message.Trim(),ProgramLinkRules.GetRefusalText(ex,"Reprocessing"));
			StringAssert.Contains(ProgramLinkRules.GetRefusalText(ex,"Reprocessing"),"not usable");
		}

		[TestMethod]
		public void Refusal_CredentialAndBillingTypeAnswersShowTheApisMessage() {
			//Spec 54b174d and 6e4caae: these answers already say what staff should do; any other code is prefixed with the action.
			foreach(string code in new[] { ProgramLinksClient.CodeCredentialsMissing,ProgramLinksClient.CodeCredentialsRejected,ProgramLinksClient.CodeCollectionBillingTypeMissing }) {
				ApiException ex=new ApiException("op",409,code,"req","Set the credentials in the setup window.");
				Assert.AreEqual("Set the credentials in the setup window.",ProgramLinkRules.GetRefusalText(ex,"Sending"));
			}
			ApiException exOther=new ApiException("op",502,"upstream_failed","req","The vendor did not answer.");
			StringAssert.StartsWith(ProgramLinkRules.GetRefusalText(exOther,"Sending"),"Sending was refused by the OpenPMS API: ");
		}
		#endregion Credentials and tests

		#region CareCredit
		[TestMethod]
		public void CareCredit_PageRequest_AmountsTextsAndMerchant() {
			SystemCareCreditPageRequest systemCareCreditPageRequest=ProgramLinkRules.GetCareCreditPageRequest("PR","C",4001,2,11,true,null,80.005,0,-1,
				" INV-9 ","  ",null,700);
			Assert.AreEqual("PR",systemCareCreditPageRequest.LandingPage);
			Assert.AreEqual(4001,systemCareCreditPageRequest.PatNum);
			Assert.AreEqual(700,systemCareCreditPageRequest.PayNum);
			Assert.AreEqual(11,systemCareCreditPageRequest.ProvNum);
			Assert.AreEqual(true,systemCareCreditPageRequest.IsProvOverride);
			Assert.IsNull(systemCareCreditPageRequest.MerchantNumber,"The API finds the merchant number.");
			Assert.AreEqual(80.01m,systemCareCreditPageRequest.PurchaseAmount);
			Assert.IsNull(systemCareCreditPageRequest.RefundAmount);
			Assert.IsNull(systemCareCreditPageRequest.EstimatedFeeAmount);
			Assert.AreEqual("INV-9",systemCareCreditPageRequest.InvoiceNumber);
			Assert.IsNull(systemCareCreditPageRequest.NoteMemo);
			systemCareCreditPageRequest=ProgramLinkRules.GetCareCreditPageRequest("HM","A",0,0,11,false," 5348120000000001 ",0,0,0,null,null,null,0);
			Assert.AreEqual("5348120000000001",systemCareCreditPageRequest.MerchantNumber,"The admin page of a chosen merchant number.");
			Assert.IsNull(systemCareCreditPageRequest.ProvNum);
			Assert.IsNull(systemCareCreditPageRequest.PatNum);
			systemCareCreditPageRequest=ProgramLinkRules.GetCareCreditRefundRequest(512,2,CareCreditPageSource.Payment);
			Assert.AreEqual("RF",systemCareCreditPageRequest.LandingPage);
			Assert.AreEqual(512,systemCareCreditPageRequest.RefundOfCareCreditWebResponseNum);
		}

		///<summary>The window a refund comes from, for the permission the API asks: sent to an API that lists the feature, left out for an older one.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void CareCredit_RefundSaysItsWindow_OnlyToAnApiThatTakesIt(bool isListed) {
			using Rig rig=new Rig(x => {
				if(isListed) {
					x.FeaturesCareCreditPages.Add("CareCreditPageSource");
				}
			});
			foreach(string source in new[] { CareCreditPageSource.TransactionList,CareCreditPageSource.Payment }) {
				rig.Client.OpenCareCreditPage(ProgramLinkRules.GetCareCreditRefundRequest(512,2,source));
				Assert.AreEqual(isListed ? source : null,rig.Fake.ListPageRequests.Last().Source);
				Assert.AreEqual(512,rig.Fake.ListPageRequests.Last().RefundOfCareCreditWebResponseNum);
			}
			Assert.HasCount(2,rig.Fake.ListPageRequests);
		}

		[TestMethod]
		public void CareCredit_PurchaseThroughTheApi_PageThenPullbackThenClear() {
			using Rig rig=new Rig();
			SystemCareCreditPage systemCareCreditPage=rig.Client.OpenCareCreditPage(ProgramLinkRules.GetCareCreditPageRequest("PR","C",4001,2,11,false,null,
				80,0,0,null,null,null,700));
			StringAssert.StartsWith(systemCareCreditPage.PageUrl,"https://pages.carecredit-sandbox.test/");
			Assert.AreEqual(80m,rig.Fake.ListPageRequests.Single().PurchaseAmount);
			SystemCareCreditResponse systemCareCreditResponse=rig.Client.PullbackCareCreditResponse(systemCareCreditPage.CareCreditWebResponseNum,false);
			Assert.AreEqual(false,rig.Fake.ListPullbacks.Single().Item2,"The payment window applies the purchase itself.");
			Assert.AreEqual("Completed",systemCareCreditResponse.ProcessingStatus);
			Assert.AreEqual(4.4m,systemCareCreditResponse.MerchantFee);
			StringAssert.Contains(systemCareCreditResponse.PaymentNote??"","CareCredit purchase");
			systemCareCreditResponse=rig.Client.ClearCareCreditResponsePayment(systemCareCreditPage.CareCreditWebResponseNum);
			Assert.AreEqual(0,systemCareCreditResponse.PayNum,"A payment window closed without its payment.");
			Assert.AreEqual(systemCareCreditPage.CareCreditWebResponseNum,rig.Client.GetCareCreditResponse(systemCareCreditPage.CareCreditWebResponseNum)
				.CareCreditWebResponseNum);
		}

		[TestMethod]
		public void CareCredit_AcknowledgeAndReprocess_CountWhatChanged() {
			using Rig rig=new Rig();
			long num=rig.Client.OpenCareCreditPage(ProgramLinkRules.GetCareCreditPageRequest("QS","C",4001,0,0,false,null,0,0,0,null,null,null,0))
				.CareCreditWebResponseNum;
			SystemCareCreditResponseChanges systemCareCreditResponseChanges=rig.Client.AcknowledgeCareCreditErrors(new[] { num,9999L });
			Assert.AreEqual(1,systemCareCreditResponseChanges.Changed);
			Assert.AreEqual(1,systemCareCreditResponseChanges.Unchanged);
			systemCareCreditResponseChanges=rig.Client.ReprocessCareCreditBatches(new[] { num });
			Assert.AreEqual(1,systemCareCreditResponseChanges.SkippedMerchantClosed);
		}
		#endregion CareCredit

		#region PaySimple
		[TestMethod]
		public void PaySimple_AchRun_WaitedForAndSummarized() {
			using Rig rig=new Rig();
			SystemProgramLinkRunStarted systemProgramLinkRunStarted=rig.Client.CheckPaySimpleAchPayments();
			int countSleeps=0;
			AchRunOutcome? achRunOutcome=rig.Client.WaitForAchRun(systemProgramLinkRunStarted.RunNum,TimeSpan.FromSeconds(5),x => countSleeps++);
			Assert.IsNotNull(achRunOutcome);
			Assert.AreEqual(0,countSleeps,"The run had ended.");
			string summary=ProgramLinkRules.GetAchRunSummary(achRunOutcome);
			StringAssert.StartsWith(summary,rig.Fake.AchSummary);
			StringAssert.Contains(summary,"Clinic 2: PaySimple refused the credentials.");
			StringAssert.Contains(ProgramLinkRules.GetAchRunSummary(null),"Workflow, Runs","Still running: where to find it.");
			//A run still going is not waited for past the wait.
			rig.Server.Workflow.ListRuns.First(x => x.RunNum==systemProgramLinkRunStarted.RunNum).State="Running";
			Assert.IsNull(rig.Client.WaitForAchRun(systemProgramLinkRunStarted.RunNum,TimeSpan.Zero,x => countSleeps++));
		}

		[TestMethod]
		public void PaySimple_OnePaymentsCheck_AndItsText() {
			using Rig rig=new Rig(x => {
				x.DictAchChecks[4401]=new SystemPaySimpleAchCheck { PayNum=4401,Checked=true,PaymentStatusBefore="Posted",PaymentStatus="Failed",
					Problems=new List<string> { "The payment was returned: R01 Insufficient Funds." } };
				x.DictAchChecks[4402]=new SystemPaySimpleAchCheck { PayNum=4402,Checked=false,SkippedNoCredentials=true };
			});
			Assert.AreEqual("The payment's status changed from Posted to Failed.\r\nThe payment was returned: R01 Insufficient Funds.",
				ProgramLinkRules.GetAchCheckText(rig.Client.CheckPaySimpleAchPayment(4401)));
			StringAssert.Contains(ProgramLinkRules.GetAchCheckText(rig.Client.CheckPaySimpleAchPayment(4402)),"no PaySimple credentials");
			Assert.AreEqual("PaySimple has no change for this payment.",ProgramLinkRules.GetAchCheckText(new SystemPaySimpleAchCheck { Checked=true,
				PaymentStatusBefore="Settled",PaymentStatus="Settled" }));
			Assert.AreEqual("The payment was not checked: Not a PaySimple ACH payment.",ProgramLinkRules.GetAchCheckText(new SystemPaySimpleAchCheck {
				SkipReason="Not a PaySimple ACH payment." }));
		}

		[TestMethod]
		public void PaySimple_Webhooks_ListedAndDeletedPerClinic() {
			using Rig rig=new Rig(x => x.ListWebhooks.Add(new SystemPaySimpleWebhook { Id="wh-1",Url="https://hooks.example.com/paysimple",IsActive=true,
				EventTypes=new List<string> { "payment_returned" } }));
			List<SystemPaySimpleWebhook> listWebhooks=rig.Client.ListPaySimpleWebhooks(2);
			Assert.AreEqual("wh-1",listWebhooks.Single().Id);
			StringAssert.Contains(rig.Server.GetRequests().Last().PathAndQuery,"ClinicNum=2");
			rig.Client.DeletePaySimpleWebhook(2,"wh-1");
			Assert.AreEqual(Tuple.Create(2L,"wh-1"),rig.Fake.ListWebhooksDeleted.Single());
			Assert.AreEqual(0,rig.Client.ListPaySimpleWebhooks(2).Count);
		}
		#endregion PaySimple

		#region Transworld
		[TestMethod]
		public void Transworld_Placements_ServiceTypeAndSummary() {
			using Rig rig=new Rig(x => {
				x.DictPatNumsRefused[4002]="The guarantor's clinic has no Transworld client ID.";
				x.DictPatNumsRefused[4003]="The guarantor's clinic has no Transworld client ID.";
			});
			Assert.AreEqual("ProfessionalCollections",ProgramLinkRules.GetTransworldServiceType("Collection"));
			Assert.AreEqual("Accelerator",ProgramLinkRules.GetTransworldServiceType("Accelerator"));
			Assert.AreEqual("ProfitRecovery",ProgramLinkRules.GetTransworldServiceType("ProfitRecovery"));
			Assert.ThrowsExactly<ArgumentException>(() => ProgramLinkRules.GetTransworldServiceType("Other"));
			List<long> listPatNums=new List<long> { 4001,4002,4003 };
			SystemTransworldSendResult systemTransworldSendResult=rig.Client.SendTransworldPlacements(listPatNums,
				ProgramLinkRules.GetTransworldServiceType("Accelerator"));
			Assert.AreEqual("Accelerator",rig.Fake.ListPlacements.Single().ServiceType);
			TransworldSendSummary transworldSendSummary=ProgramLinkRules.GetTransworldSendSummary(systemTransworldSendResult,listPatNums);
			CollectionAssert.AreEqual(new long[] { 4002,4003 },transworldSendSummary.PatNumsNotSent);
			Assert.AreEqual("2 accounts were not sent to Transworld and must be sent again.\r\nThe guarantor's clinic has no Transworld client ID. (2 accounts)",
				transworldSendSummary.Message);
			Assert.AreEqual("",ProgramLinkRules.GetTransworldSendSummary(systemTransworldSendResult,new long[] { 4001 }).Message,"All sent: no message.");
		}

		///<summary>An account placed today, or in a file nobody knows the end of, isn't placed twice without a question; nothing of the request is sent before the answer.</summary>
		[TestMethod]
		public void Transworld_Placements_SentBefore_AsksWhoAndWhen_AndSendsAllOnlyAfterYes() {
			DateTimeOffset dateTimeOffset=new DateTimeOffset(2026,12,27,17,14,0,TimeSpan.Zero);
			using Rig rig=new Rig(x => {
				x.ListSentBefore.Add(new ProblemAccountsItem { PatNum=4002,SentAt=dateTimeOffset });
				x.ListSentBefore.Add(new ProblemAccountsItem { PatNum=4003,SentAt=dateTimeOffset,IsUnsettled=true });
			});
			List<long> listPatNums=new List<long> { 4001,4002,4003 };
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => rig.Client.SendTransworldPlacements(listPatNums,"Accelerator"));
			Assert.IsFalse(ex.IsMaybeDone);
			Assert.IsNull(rig.Fake.ListPlacements.Single().Confirm,"no yes before the question");
			List<ProblemAccountsItem> listSentBefore=ProgramLinkRules.GetSentBefore(ex,listPatNums);
			CollectionAssert.AreEqual(new long[] { 4002,4003 },listSentBefore.Select(x => x.PatNum).ToList());
			string when=dateTimeOffset.ToLocalTime().ToString("g");
			string text=ProgramLinkRules.GetSentBeforeText(listSentBefore,x => "Patient"+x,listPatNums.Count);
			StringAssert.StartsWith(text,"These accounts may have been placed with Transworld already:\r\n\r\nPatient4002, sent "+when+"\r\nPatient4003, sent "+when+" (not known yet whether it arrived)\r\n");
			StringAssert.Contains(text,"Press No to leave these out and send the others.");
			Assert.IsFalse(ProgramLinkRules.GetSentBeforeText(listSentBefore,x => "Patient"+x,2).Contains("Press No"),"There are no others.");
			Assert.IsTrue(rig.Client.SendTransworldPlacements(listPatNums,"Accelerator",isSentBeforeConfirmed:true).Items.All(x => x.Sent));
			Assert.AreEqual("sent_before",rig.Fake.ListPlacements.Last().Confirm!.Single());
			Assert.IsFalse(string.Join("\n",rig.ListLog).Contains("4002"),"The accounts are for the question alone.");
			rig.Fake.Refusal=Tuple.Create(422,"collection_billing_type_missing","No billing type is marked for collections.");
			Assert.AreEqual(0,ProgramLinkRules.GetSentBefore(Assert.ThrowsExactly<ApiException>(() => rig.Client.SendTransworldPlacements(listPatNums,"Accelerator")),listPatNums).Count);
		}

		[TestMethod]
		public void Transworld_Note_SaysWhatFollows_AndThatTheAccountIsNotSentAgain() {
			using Rig rig=new Rig(x => x.DictNotes[4001]="The billing type is set later.");
			TransworldSendSummary transworldSendSummary=ProgramLinkRules.GetTransworldSendSummary(rig.Client.SendTransworldPlacements(new long[] { 4001,4002 },"Accelerator"),new long[] { 4001,4002 });
			Assert.AreEqual(0,transworldSendSummary.PatNumsNotSent.Count);
			Assert.AreEqual("1 account was sent to Transworld and must not be sent again. The billing type is set later.",transworldSendSummary.Message);
		}

		[TestMethod]
		public void Transworld_StatusUpdates_FromTheArManagerAndTheAccountModule() {
			using Rig rig=new Rig();
			rig.Client.UpdateTransworldAccountStatus(new long[] { 4001 },"CN",88,"ArManager");
			rig.Client.UpdateTransworldAccountStatus(new long[] { 4001 },"SS",null,"AccountModule");
			SystemTransworldStatusRequest systemTransworldStatusRequestManager=rig.Fake.ListStatusUpdates[0];
			Assert.AreEqual("CN",systemTransworldStatusRequestManager.TransType);
			Assert.AreEqual(88,systemTransworldStatusRequestManager.NewBillingType);
			Assert.AreEqual("ArManager",systemTransworldStatusRequestManager.Source);
			SystemTransworldStatusRequest systemTransworldStatusRequestSuspend=rig.Fake.ListStatusUpdates[1];
			Assert.AreEqual("SS",systemTransworldStatusRequestSuspend.TransType,"The payment plan's suspend message.");
			Assert.IsNull(systemTransworldStatusRequestSuspend.NewBillingType);
			Assert.AreEqual("AccountModule",systemTransworldStatusRequestSuspend.Source);
			Assert.IsFalse(rig.Server.GetRequests().Last().Body.Contains("NewBillingType"),"A null is left out.");
		}
		#endregion Transworld
	}
}
