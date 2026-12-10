// CH-INTERVENE (docs/specs/clearinghouse-followups.md, section 6; docs/port-notes/CH-INTERVENE.md): Payer Site Needs a Person against the fake API.
// The alert recognised by its Resource only; the intervention and its payer read; each answer's body (exactly one of Response, Done and Dismiss)
// with its key, replayed on a retry; the code never in a log line; 409 (no longer waiting) and 503 (the site worker cannot be reached) in the API's
// words; an API that does not offer interventions, refuses the user (403), does not know one (404) or does not answer. Fictional numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InterventionsApiTests {
		private const string Code="483920";

		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ClearinghouseApiClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();

			public Rig(bool isServed=true) {
				FakeApiServer=ApiTestKit.StartServer();
				Fake.IsInterventionsServed=isServed;
				FakeApiServer.Clearinghouse=Fake;
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,ListLog);
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
				Client=new ClearinghouseApiClient(() => ApiSession);
				Fake.ListPayers.Add(new ClearinghousePayer { PayerNum=3,Name="Example Dental Plan",ElectronicClaims="Held" });
			}

			public List<RecordedRequest> GetRequests(string pathStart) {
				return FakeApiServer.GetRequests().Where(x => x.PathAndQuery.StartsWith("/api/v1"+pathStart,StringComparison.Ordinal)).ToList();
			}

			public bool Respond(long interventionNum,InterventionAnswer interventionAnswer,string response,out string message) {
				return OpenPmsApiInterventions.Respond(Client,interventionNum,interventionAnswer,response,out message,line => {
					lock(ListLog) {
						ListLog.Add(line);
					}
				});
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		[TestMethod]
		public void GetInterventionNum_ByTheAlertsResourceOnly() {
			Assert.AreEqual(12,OpenPmsApiInterventions.GetInterventionNum("/clearinghouse/interventions/12"));
			Assert.AreEqual(12,OpenPmsApiInterventions.GetInterventionNum("/api/v1/clearinghouse/interventions/12"));
			Assert.AreEqual(0,OpenPmsApiInterventions.GetInterventionNum("/clearinghouse/interventions/12/Respond"));
			Assert.AreEqual(0,OpenPmsApiInterventions.GetInterventionNum("/clearinghouse/payers/12"));
			Assert.AreEqual(0,OpenPmsApiInterventions.GetInterventionNum("/clearinghouse/interventions/0"));
			Assert.AreEqual(0,OpenPmsApiInterventions.GetInterventionNum("/clearinghouse/interventions/012"));
			Assert.AreEqual(0,OpenPmsApiInterventions.GetInterventionNum("/clearinghouse/interventions/x"));
			Assert.AreEqual(0,OpenPmsApiInterventions.GetInterventionNum("/clearinghouse/interventions/99999999999999999999"));
			Assert.AreEqual(0,OpenPmsApiInterventions.GetInterventionNum(" /clearinghouse/interventions/12"));
			Assert.AreEqual(0,OpenPmsApiInterventions.GetInterventionNum(""));
			Assert.AreEqual(0,OpenPmsApiInterventions.GetInterventionNum(null));
		}

		[TestMethod]
		public void Load_TheInterventionAndItsPayer() {
			using Rig rig=new Rig();
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(5));
			Assert.IsTrue(OpenPmsApiInterventions.Load(rig.Client,5,DateTimeOffset.UtcNow,out InterventionView? interventionView,out string message),message);
			Assert.IsNotNull(interventionView);
			Assert.AreEqual(5,interventionView.InterventionNum);
			Assert.AreEqual("Example Dental Plan",interventionView.PayerName);
			Assert.AreEqual("Enter the code sent to the practice's registered phone.",interventionView.Prompt);
			Assert.AreEqual("2 pieces of work wait on it.",interventionView.Waiting);
			StringAssert.StartsWith(interventionView.Expires,"It expires at ");
			Assert.IsTrue(interventionView.ExpectsResponse);
			Assert.IsTrue(interventionView.IsOpen);
			Assert.AreEqual("",interventionView.Closed);
			Assert.AreEqual(1,rig.GetRequests("/clearinghouse/interventions/5").Count);
		}

		[TestMethod]
		public void GetView_AnsweredOrExpired_SaysSo_PromptBounded() {
			DateTimeOffset now=DateTimeOffset.UtcNow;
			ClearinghouseIntervention clearinghouseIntervention=FakeClearinghouseApi.MakeIntervention(5,isCode:false,state:"Answered");
			InterventionView interventionView=OpenPmsApiInterventions.GetView(clearinghouseIntervention,"",now);
			Assert.IsFalse(interventionView.IsOpen);
			Assert.AreEqual("This request was already answered.",interventionView.Closed);
			Assert.IsFalse(interventionView.ExpectsResponse);
			clearinghouseIntervention=FakeClearinghouseApi.MakeIntervention(6);
			clearinghouseIntervention.DateTimeExpires=now.AddMinutes(-1);
			interventionView=OpenPmsApiInterventions.GetView(clearinghouseIntervention,"",now);
			Assert.IsFalse(interventionView.IsOpen,"Open at the API, but past its time.");
			Assert.AreEqual("It has expired.",interventionView.Expires);
			Assert.AreEqual("This request has expired.",interventionView.Closed);
			clearinghouseIntervention=FakeClearinghouseApi.MakeIntervention(7);
			clearinghouseIntervention.Prompt="Line one\r\nline two"+new string('x',600);
			clearinghouseIntervention.WaitingItems=1;
			interventionView=OpenPmsApiInterventions.GetView(clearinghouseIntervention,"",now);
			Assert.AreEqual(OpenPmsApiInterventions.MaxPromptLength,interventionView.Prompt.Length);
			Assert.IsFalse(interventionView.Prompt.Any(char.IsControl));
			Assert.AreEqual("1 piece of work waits on it.",interventionView.Waiting);
			clearinghouseIntervention.WaitingItems=null;
			clearinghouseIntervention.DateTimeExpires=null;
			interventionView=OpenPmsApiInterventions.GetView(clearinghouseIntervention,"",now);
			Assert.AreEqual("Nothing is waiting on it.",interventionView.Waiting);
			Assert.AreEqual("",interventionView.Expires);
			Assert.IsTrue(interventionView.IsOpen);
		}

		[TestMethod]
		public void Respond_EachAnswer_ExactlyOneField_WithItsKey() {
			using Rig rig=new Rig();
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(5));
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(6,isCode:false));
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(7,isCode:false));
			Assert.IsTrue(rig.Respond(5,InterventionAnswer.Response,"  "+Code+" ",out string message),message);
			Assert.IsTrue(rig.Respond(6,InterventionAnswer.Done,"ignored",out message),message);
			Assert.IsTrue(rig.Respond(7,InterventionAnswer.Dismiss,"",out message),message);
			List<RecordedRequest> listRequests=rig.FakeApiServer.GetRequests().Where(x => x.PathAndQuery.EndsWith("/Respond",StringComparison.Ordinal)).ToList();
			Assert.AreEqual(3,listRequests.Count);
			AssertBody(listRequests[0],"Response",JsonValueKind.String);
			Assert.AreEqual(Code,JsonDocument.Parse(listRequests[0].Body).RootElement.GetProperty("Response").GetString(),"Trimmed.");
			AssertBody(listRequests[1],"Done",JsonValueKind.True);
			AssertBody(listRequests[2],"Dismiss",JsonValueKind.True);
			Assert.AreEqual("opms-int5",listRequests[0].GetHeader("Idempotency-Key"));
			Assert.AreEqual("opms-int6",listRequests[1].GetHeader("Idempotency-Key"));
			Assert.AreEqual("opms-int7",listRequests[2].GetHeader("Idempotency-Key"));
			Assert.AreEqual("Answered",rig.Fake.ListInterventions[0].State);
			Assert.AreEqual("Done",rig.Fake.ListInterventions[1].State);
			Assert.AreEqual("Dismissed",rig.Fake.ListInterventions[2].State);
			//A retry (the first answer's connection dropped after the API took it) replays the first answer: still a success.
			Assert.IsTrue(rig.Respond(5,InterventionAnswer.Response,Code,out message),message);
			Assert.AreEqual(3,rig.Fake.ListInterventionAnswers.Count,"The replay is not a second answer.");
		}

		private static void AssertBody(RecordedRequest recordedRequest,string field,JsonValueKind jsonValueKind) {
			JsonElement jsonElement=JsonDocument.Parse(recordedRequest.Body).RootElement;
			List<string> listNames=jsonElement.EnumerateObject().Select(x => x.Name).ToList();
			CollectionAssert.AreEqual(new List<string> { field },listNames,"Exactly one of Response, Done and Dismiss.");
			Assert.AreEqual(jsonValueKind,jsonElement.GetProperty(field).ValueKind);
			Assert.AreEqual("POST",recordedRequest.Method);
		}

		[TestMethod]
		public void Respond_TheCodeIsNeverLogged_AnsweredOrRefused() {
			using Rig rig=new Rig();
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(5));
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(6,state:"Expired"));
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(8));
			Assert.IsTrue(rig.Respond(5,InterventionAnswer.Response,Code,out _));
			Assert.IsFalse(rig.Respond(6,InterventionAnswer.Response,Code,out _));
			rig.Fake.IsSiteWorkerDown=true;
			Assert.IsFalse(rig.Respond(8,InterventionAnswer.Response,Code,out _));
			lock(rig.ListLog) {
				Assert.IsTrue(rig.ListLog.Count>=4,"The answers and the refusals are logged (number and kind).");
				Assert.IsFalse(rig.ListLog.Any(x => x.Contains(Code,StringComparison.Ordinal)),"The code is in no log line.");
				Assert.IsTrue(rig.ListLog.Any(x => x=="CH-INTERVENE: intervention 5 answered (Response)."));
			}
		}

		[TestMethod]
		public void Respond_ACodeThatIsEmptyTooLongOrHasControls_RefusedBeforeAnyCall() {
			using Rig rig=new Rig();
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(5));
			foreach(string response in new[] { "","   ",new string('1',OpenPmsApiInterventions.MaxResponseLength+1),"12\n34" }) {
				Assert.IsFalse(rig.Respond(5,InterventionAnswer.Response,response,out string message));
				Assert.AreEqual(OpenPmsApiInterventions.MessageCodeRequired,message);
			}
			Assert.IsTrue(OpenPmsApiInterventions.IsResponseValid(new string('1',OpenPmsApiInterventions.MaxResponseLength)));
			Assert.AreEqual(0,rig.GetRequests("/clearinghouse/interventions").Count);
		}

		[TestMethod]
		public void Respond_409NoLongerWaiting_503StaysOpen_InTheApisWords() {
			using Rig rig=new Rig();
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(5,state:"Dismissed"));
			rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(6));
			Assert.IsFalse(rig.Respond(5,InterventionAnswer.Done,"",out string message));
			Assert.AreEqual("This request is no longer waiting: it was dismissed.",message);
			rig.Fake.IsSiteWorkerDown=true;
			Assert.IsFalse(rig.Respond(6,InterventionAnswer.Response,Code,out message));
			Assert.AreEqual("The payer's site cannot be reached now; the request stays open.",message);
			Assert.AreEqual("Open",rig.Fake.ListInterventions[1].State);
			rig.Fake.IsSiteWorkerDown=false;
			Assert.IsTrue(rig.Respond(6,InterventionAnswer.Response,Code,out message),"Answered once the site worker is back: "+message);
		}

		[TestMethod]
		public void NotServed_403_404_NotAnswering_SaySo() {
			using(Rig rig=new Rig(isServed:false)) {
				rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(5));
				Assert.IsFalse(OpenPmsApiInterventions.Load(rig.Client,5,DateTimeOffset.UtcNow,out _,out string message));
				Assert.AreEqual(ClearinghouseApiClient.MessageNotServedInterventions,message);
				Assert.IsFalse(rig.Respond(5,InterventionAnswer.Done,"",out message));
				Assert.AreEqual(ClearinghouseApiClient.MessageNotServedInterventions,message);
				Assert.AreEqual(0,rig.GetRequests("/clearinghouse/interventions").Count);
			}
			using(Rig rig=new Rig()) {
				rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(5));
				Assert.IsFalse(OpenPmsApiInterventions.Load(rig.Client,6,DateTimeOffset.UtcNow,out InterventionView? interventionView,out string message));
				Assert.IsNull(interventionView);
				Assert.AreEqual("No such intervention.",message);
				rig.Fake.IsInterventionsForbidden=true;
				Assert.IsFalse(rig.Respond(5,InterventionAnswer.Done,"",out message));
				Assert.AreNotEqual("",message,"Refused (403): said so.");
				Assert.AreEqual(0,rig.Fake.ListInterventionAnswers.Count,"Nothing answered.");
				rig.Fake.IsInterventionsForbidden=false;
				rig.Fake.IsInterventionsDropped=true;
				Assert.IsFalse(rig.Respond(5,InterventionAnswer.Done,"",out message));
				Assert.AreNotEqual("",message,"Not answering: said so.");
				Assert.AreEqual("Open",rig.Fake.ListInterventions[0].State);
			}
		}

		[TestMethod]
		public void ListInterventions_ByState_PageByPage() {
			using Rig rig=new Rig();
			for(int i=1;i<=120;i++) {
				rig.Fake.ListInterventions.Add(FakeClearinghouseApi.MakeIntervention(i,i%2==0,i<=110 ? "Open" : "Expired"));
			}
			Assert.AreEqual(110,rig.Client.ListInterventions(ClearinghouseApiClient.StateInterventionOpen).Count);
			List<RecordedRequest> listRequests=rig.GetRequests("/clearinghouse/interventions");
			Assert.AreEqual(2,listRequests.Count,"Two pages of 100.");
			Assert.IsTrue(listRequests.All(x => x.PathAndQuery.Contains("State=Open")));
			List<ClearinghouseIntervention> listAll=rig.Client.ListInterventions("");
			Assert.AreEqual(120,listAll.Count);
			Assert.AreEqual("Open",listAll[0].State,"Open ones first.");
			rig.Fake.IsInterventionsForbidden=true;
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.ListInterventions(""));
		}

		[TestMethod]
		public void Load_PayerNotReadable_StillShowsTheIntervention() {
			using Rig rig=new Rig();
			ClearinghouseIntervention clearinghouseIntervention=FakeClearinghouseApi.MakeIntervention(5);
			clearinghouseIntervention.PayerNum=99;
			rig.Fake.ListInterventions.Add(clearinghouseIntervention);
			Assert.IsTrue(OpenPmsApiInterventions.Load(rig.Client,5,DateTimeOffset.UtcNow,out InterventionView? interventionView,out string message),message);
			Assert.AreEqual("",interventionView!.PayerName);
		}
	}
}
