// CRM-3b against the fake API (docs/specs/crm.md, sections 13.3, 13.5 to 13.8 and 13.13): Match for each kind through ApiCallerLookup; a 403
// and a user without Communication Contacts (nothing sent); the placed call's create (by Phone with PatNum, the number's contact made, the API's
// dial string with the workstation's prefix), answered and ended with If-Match on the server's clock; the Idempotency-Key kept on the
// transport's retry; 422 dialled unreported; 409 already_on_a_call cleared by the pending end; a 412 read again; a 409 when the API ended it;
// updates kept while the API is down and dropped after 15 minutes; an answered call reported from the live calls; Got their number?; another
// user's update refused after a switch; the line text and its 404; and no number or name in the log. Synthetic data only: fictional people,
// 555-01xx numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CommCallerTests {
		private const long UserNum=7;
		private const long ComputerNum=3;
		private const string PhoneJane="+15555550142";

		///<summary>A monotonic clock the test steps, and a wall clock an hour off the server's (the workstation's clock is never used for the times).
		///</summary>
		private sealed class SteppedClock:TimeProvider {
			private long _ticks;
			public override long TimestampFrequency => TimeSpan.TicksPerSecond;
			public override long GetTimestamp() => Interlocked.Read(ref _ticks);
			public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026,11,29,19,0,0,TimeSpan.Zero);//the server's 10:00 -8 is 18:00 UTC
			public void Advance(TimeSpan timeSpan) {
				Interlocked.Add(ref _ticks,timeSpan.Ticks);
			}
		}

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public FakeCommApi Comm { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public List<string> ListLog { get; }=new List<string>();
			public CrmSession CrmSession { get; }
			public SteppedClock Clock { get; }=new SteppedClock();
			public ApiPlacedCallReporter Reporter { get; }
			public ApiCallerLookup Lookup { get; }
			public long UserNumSignedIn=UserNum;

			public Rig(Func<EnumPermType,bool>? funcIsAuthorized=null) {
				Server=ApiTestKit.StartServer();
				Comm=new FakeCommApi(Server);
				Server.Comm=Comm;
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				CrmSession=CrmSession.Check(true,UserNum,funcIsAuthorized??(x => true),() => Session,new ApiETags(),Log,() => UserNumSignedIn);
				Reporter=new ApiPlacedCallReporter(CrmSession,() => ComputerNum,Log,Clock);
				Lookup=new ApiCallerLookup(CrmSession,x => x!=9999,x => x==7 ? "frontdesk" : "",Log);
			}

			public void Log(string line) {
				lock(ListLog) {
					ListLog.Add(line);
				}
			}

			public CallerView Look(string number,long patNumPreferred=0) {
				return Lookup.LookupAsync(number,patNumPreferred,CancellationToken.None).GetAwaiter().GetResult();
			}

			public string? Start(string number,long patNum=0,long contactNum=0,Guid clientCallKey=default) {
				return Reporter.StartOutboundAsync(new SoftphoneDialRequest(number,patNum,contactNum),clientCallKey==default ? Guid.NewGuid() : clientCallKey,
					CancellationToken.None).GetAwaiter().GetResult();
			}

			public void AssertLogClean() {
				lock(ListLog) {
					foreach(string line in ListLog) {
						//A call's key is a random GUID, which can hold "0123" by chance: it is no phone number, so it is left out of the check.
						string lineNoGuids=System.Text.RegularExpressions.Regex.Replace(line,"[0-9a-fA-F]{32}|[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}","<guid>");
						foreach(string secret in new[] { "0142","0123","0147","Jane","Example Dental","5550" }) {
							Assert.IsFalse(lineNoGuids.Contains(secret),"'"+secret+"' in the log: "+line);
						}
					}
				}
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		[TestMethod]
		public void GeneratedClient_HasTheOperationsOfCrm3b() {
			foreach(ApiOperation apiOperation in new[] { ApiOperations.MatchCommPhoneNumber,ApiOperations.CreateCommPlacedCall,ApiOperations.UpdateCommPlacedCall,
				ApiOperations.GetCommPlacedCall,ApiOperations.GetCommSoftphone,ApiOperations.ListCommLines })
			{
				Assert.IsTrue(ApiOperations.All.Contains(apiOperation),apiOperation.OperationId);
			}
			Assert.IsTrue(ApiOperations.CreateCommPlacedCall.TakesIdempotencyKey);
			Assert.IsTrue(ApiOperations.UpdateCommPlacedCall.RequiresIfMatch);
		}

		[TestMethod]
		public void Lookup_EachKind() {
			using Rig rig=new Rig();
			Assert.AreEqual(CrmState.Available,rig.CrmSession.State);
			Assert.AreEqual(CallerViewState.LookingUp,rig.Lookup.GetInitialView("5555550142").State);
			Assert.AreEqual(CallerViewState.NoCallerId,rig.Lookup.GetInitialView("").State,"a hidden number: no request");
			Assert.AreEqual(CallerViewState.NoMatch,rig.Look("5555550142").State,"a new number");
			rig.Comm.MatchPatients[PhoneJane]=new List<CommPhoneMatchPatientsItem> { new CommPhoneMatchPatientsItem { PatNum=11,Name="Jane Example",PhoneField="HmPhone" } };
			CallerView callerViewPatient=rig.Look("(555) 555-0142");
			Assert.AreEqual("Jane Example",callerViewPatient.Name);
			Assert.AreEqual(11,callerViewPatient.PatNum);
			Assert.AreEqual(PhoneJane,callerViewPatient.Phone);
			rig.Comm.MatchPatients[PhoneJane].Add(new CommPhoneMatchPatientsItem { PatNum=9999,Name="John Example",PhoneField="WkPhone" });
			CallerView callerViewSeveral=rig.Look("5555550142");
			Assert.IsTrue(callerViewSeveral.IsList);
			Assert.AreEqual(0,callerViewSeveral.GetPatNumToOpen(1),"a chart this database does not have: no Open chart");
			rig.Comm.MatchPatients.Clear();
			CommContact commContact=rig.Comm.AddContact(PhoneJane,"Alex","Sample","Lead");
			CallerView callerViewContact=rig.Look("5555550142");
			Assert.AreEqual(commContact.ContactNum,callerViewContact.ContactNum);
			Assert.AreEqual(0,callerViewContact.PatNum);
			Assert.AreEqual(CallerViewState.PracticeLine,rig.Look("5555550199").State);
			Assert.AreEqual(CallerViewState.NotANumber,rig.Look("911").State);
			StringAssert.Contains(rig.Server.GetRequests().Last(x => x.PathAndQuery.Contains("/comm/contacts/Match")).PathAndQuery,"Phone=911");
			rig.AssertLogClean();
		}

		[TestMethod]
		public void Lookup_Refused403_NotAllowed_AndNoPermission_NothingSent() {
			using Rig rig=new Rig();
			rig.Comm.SetPermissions(UserNum,"Setup");
			Assert.AreEqual(CallerViewState.NotAllowed,rig.Look("5555550142").State);
			Assert.AreEqual(CallerView.TextNotAllowed,rig.Look("5555550142").Lines[0].Text);
			using Rig rigNoPermission=new Rig(x => x!=EnumPermType.CommContacts);
			Assert.AreEqual(CrmState.NoPermission,rigNoPermission.CrmSession.State);
			Assert.AreEqual(CallerViewState.None,rigNoPermission.Lookup.GetInitialView("5555550142").State,"only the number, as CRM-3a");
			Assert.IsNull(rigNoPermission.Start("5555550142"),"not reported");
			Assert.AreEqual(0,rigNoPermission.Comm.CountMatches+rigNoPermission.Comm.CountPlacedCallCreates,"nothing sent for a user without Communication Contacts");
		}

		[TestMethod]
		public void Outbound_ByPhoneAndPatNum_DialString_AnsweredAndEnded_OnTheServersClock() {
			using Rig rig=new Rig();
			rig.Comm.AddSoftphone(ComputerNum,"9");
			Guid clientCallKey=Guid.NewGuid();
			string? dialString=rig.Start("5555550123",patNum:42,clientCallKey:clientCallKey);
			Assert.AreEqual("95555550123",dialString,"the API's dial string, with the workstation's prefix");
			CommPlacedCall commPlacedCall=rig.Comm.PlacedCalls.Values.Single();
			Assert.AreEqual("Outbound",commPlacedCall.Direction);
			Assert.AreEqual(42,commPlacedCall.PatNum);
			Assert.AreEqual(ComputerNum,commPlacedCall.ComputerNum);
			Assert.AreEqual("New",rig.Comm.GetContactStored(commPlacedCall.ContactNum).Stage,"the number's contact, made for it");
			RecordedRequest recordedRequestCreate=rig.Server.GetRequests().Single(x => x.Method=="POST" && x.PathAndQuery.Contains("/comm/placedcalls"));
			Assert.AreEqual(PlacedCallReport.MakeIdempotencyKey(clientCallKey),recordedRequestCreate.GetHeader("Idempotency-Key"));
			StringAssert.Contains(recordedRequestCreate.Body,"\"Phone\":\"5555550123\"");
			Assert.IsFalse(recordedRequestCreate.Body.Contains("ContactNum"),"Phone or ContactNum, not both");
			Assert.IsTrue(rig.Reporter.IsReported(clientCallKey));
			rig.Clock.Advance(TimeSpan.FromSeconds(5));
			rig.Reporter.AnsweredAsync(clientCallKey,CancellationToken.None).GetAwaiter().GetResult();
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.Reporter.EndedAsync(clientCallKey,PlacedCallEndReason.TheyHungUp,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(commPlacedCall.DateTimeStart.AddSeconds(5),commPlacedCall.DateTimeAnswered,"the server's start plus the time elapsed here");
			Assert.AreEqual(commPlacedCall.DateTimeStart.AddSeconds(65),commPlacedCall.DateTimeEnded);
			Assert.AreEqual("TheyHungUp",commPlacedCall.EndReason);
			Assert.IsTrue(rig.Server.GetRequests().Where(x => x.Method=="PUT").All(x => x.GetHeader("If-Match")!=""),"updates send If-Match");
			Assert.IsFalse(rig.Reporter.IsReported(clientCallKey),"ended");
			rig.AssertLogClean();
		}

		[TestMethod]
		public void Outbound_ByContactNum_AndTheTransportsRetry_KeepsTheKey() {
			using Rig rig=new Rig();
			CommContact commContact=rig.Comm.AddContact(PhoneJane,"Alex","Sample","Lead");
			rig.Comm.IsNextCreateAborted=true;
			Assert.AreEqual("5555550142",rig.Start("5555550142",contactNum:commContact.ContactNum));
			Assert.AreEqual(2,rig.Comm.CountPlacedCallCreates,"the transport tried once more");
			Assert.AreEqual(1,rig.Comm.PlacedCalls.Count,"one record: the same Idempotency-Key");
			List<RecordedRequest> listCreates=rig.Server.GetRequests().Where(x => x.Method=="POST" && x.PathAndQuery.Contains("/comm/placedcalls")).ToList();
			Assert.AreEqual(listCreates[0].GetHeader("Idempotency-Key"),listCreates[1].GetHeader("Idempotency-Key"));
			StringAssert.Contains(listCreates[0].Body,"\"ContactNum\":"+commContact.ContactNum);
		}

		[TestMethod]
		public void Outbound_422_DialledUnreported() {
			using Rig rig=new Rig();
			Assert.IsNull(rig.Start("5555550199"),"a practice line: 422, the softphone dials it unreported");
			rig.Comm.MissingPatNums.Add(77);
			Assert.IsNull(rig.Start("5555550123",patNum:77),"no_such_patient");
			Assert.AreEqual(0,rig.Comm.PlacedCalls.Count);
			Assert.IsTrue(rig.ListLog.Any(x => x.Contains("status=422")));
			rig.AssertLogClean();
		}

		[TestMethod]
		public void Outbound_409AlreadyOnACall_ClearedByThePendingEnd_ElseUnreported() {
			using Rig rig=new Rig();
			Guid clientCallKeyFirst=Guid.NewGuid();
			Assert.IsNotNull(rig.Start("5555550123",clientCallKey:clientCallKeyFirst));
			rig.Comm.PlacedCallUpdateStatus=503;
			rig.Reporter.EndedAsync(clientCallKeyFirst,PlacedCallEndReason.HungUp,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(1,rig.Reporter.CountPending,"the end the API did not take is kept");
			rig.Comm.PlacedCallUpdateStatus=0;
			Assert.IsNotNull(rig.Start("5555550124"),"the kept end is sent first, then the create goes");
			Assert.AreEqual(0,rig.Reporter.CountPending);
			Assert.IsNotNull(rig.Comm.PlacedCalls[1].DateTimeEnded);
			//The user is on a call on another workstation (another reporter's open call): this one is placed unreported.
			ApiPlacedCallReporter apiPlacedCallReporterOther=new ApiPlacedCallReporter(rig.CrmSession,() => 4,rig.Log);
			Assert.IsNull(apiPlacedCallReporterOther.StartOutboundAsync(new SoftphoneDialRequest("5555550125"),Guid.NewGuid(),CancellationToken.None).GetAwaiter().GetResult());
			Assert.IsTrue(rig.ListLog.Any(x => x.Contains("already_on_a_call")));
		}

		[TestMethod]
		public void Update_412ReadAgain_409EndedByTheApi_Final() {
			using Rig rig=new Rig();
			Guid clientCallKey=Guid.NewGuid();
			rig.Start("5555550123",clientCallKey:clientCallKey);
			long placedCallNum=rig.Comm.PlacedCalls.Keys.Single();
			rig.Comm.ChangePlacedCallElsewhere(placedCallNum);
			rig.Reporter.AnsweredAsync(clientCallKey,CancellationToken.None).GetAwaiter().GetResult();
			Assert.IsNotNull(rig.Comm.PlacedCalls[placedCallNum].DateTimeAnswered,"a 412 reads the record again and sends once more");
			Assert.IsTrue(rig.Server.GetRequests().Any(x => x.Method=="GET" && x.PathAndQuery.EndsWith("/comm/placedcalls/"+placedCallNum,StringComparison.Ordinal)));
			rig.Comm.EndPlacedCallElsewhere(placedCallNum,"TooLong");
			rig.Reporter.EndedAsync(clientCallKey,PlacedCallEndReason.HungUp,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual("TooLong",rig.Comm.PlacedCalls[placedCallNum].EndReason,"the API's end stands");
			Assert.AreEqual(0,rig.Reporter.CountPending,"a 409 is final: nothing kept");
			Assert.IsTrue(rig.ListLog.Any(x => x.Contains("already ended by the API")));
		}

		[TestMethod]
		public void Pending_KeptWhileDown_SentInOrder_DroppedAfter15Minutes() {
			using Rig rig=new Rig();
			Guid clientCallKey=Guid.NewGuid();
			rig.Start("5555550123",clientCallKey:clientCallKey);
			rig.Comm.PlacedCallUpdateStatus=503;
			rig.Reporter.AnsweredAsync(clientCallKey,CancellationToken.None).GetAwaiter().GetResult();
			rig.Reporter.EndedAsync(clientCallKey,PlacedCallEndReason.HungUp,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(2,rig.Reporter.CountPending,"the answer and the end are kept, in order");
			rig.Comm.PlacedCallUpdateStatus=0;
			rig.Reporter.FlushAsync(CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(0,rig.Reporter.CountPending);
			Assert.IsNotNull(rig.Comm.PlacedCalls.Values.Single().DateTimeAnswered,"the kept answer was sent at the refresh");
			Assert.AreEqual("HungUp",rig.Comm.PlacedCalls.Values.Single().EndReason,"then the kept end");
			//A second call whose end is never taken: dropped after 15 minutes, logged, and nothing more is sent for it.
			Guid clientCallKeySecond=Guid.NewGuid();
			rig.Start("5555550124",clientCallKey:clientCallKeySecond);
			rig.Comm.PlacedCallUpdateStatus=503;
			rig.Reporter.EndedAsync(clientCallKeySecond,PlacedCallEndReason.HungUp,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(1,rig.Reporter.CountPending);
			rig.Clock.Advance(TimeSpan.FromMinutes(16));
			int countPuts=rig.Comm.ListPlacedCallUpdateBodies.Count;
			rig.Reporter.FlushAsync(CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(0,rig.Reporter.CountPending);
			Assert.AreEqual(countPuts,rig.Comm.ListPlacedCallUpdateBodies.Count,"dropped, not sent");
			Assert.IsTrue(rig.ListLog.Any(x => x.Contains("dropped after 15 minutes")));
			Assert.AreEqual(2,rig.ListLog.Count(x => x.Contains("kept to be sent again")),"each outage is logged once, until the next success");
		}

		[TestMethod]
		public void Inbound_FromTheLiveCalls_AnsweredHere_AndGotTheirNumber() {
			using Rig rig=new Rig();
			rig.Comm.ListLiveCalls.Add(new CommLiveCall { CallNum=50,Phone=PhoneJane,State="Ringing",DateTimeStart=rig.Comm.ServerNow });
			Guid clientCallKey=Guid.NewGuid();
			rig.Reporter.StartInboundAsync(clientCallKey,"5555550142",0,CancellationToken.None).GetAwaiter().GetResult();
			CommPlacedCall commPlacedCall=rig.Comm.PlacedCalls.Values.Single();
			Assert.AreEqual("Inbound",commPlacedCall.Direction);
			Assert.AreEqual(50,commPlacedCall.CallNum);
			Assert.AreEqual(commPlacedCall.DateTimeStart,commPlacedCall.DateTimeAnswered,"answered as it was recorded");
			Assert.AreEqual(UserNum,rig.Comm.ListLiveCalls[0].AnsweredByUserNum);
			Assert.AreEqual(ComputerNum,rig.Comm.ListLiveCalls[0].AnsweredByComputerNum);
			rig.Reporter.EndedAsync(clientCallKey,PlacedCallEndReason.HungUp,CancellationToken.None).GetAwaiter().GetResult();
			//A hidden caller: the one live call without a number; Got their number? moves it to the number's contact.
			rig.Comm.ListLiveCalls.Add(new CommLiveCall { CallNum=51,Phone=null,State="Ringing",DateTimeStart=rig.Comm.ServerNow });
			Guid clientCallKeyHidden=Guid.NewGuid();
			rig.Reporter.StartInboundAsync(clientCallKeyHidden,"",0,CancellationToken.None).GetAwaiter().GetResult();
			Assert.IsTrue(rig.Reporter.IsReported(clientCallKeyHidden));
			Assert.AreEqual("Type the caller's number: 7 to 15 digits.",rig.Reporter.MoveToNumberAsync(clientCallKeyHidden,"12",CancellationToken.None).GetAwaiter().GetResult());
			Assert.AreEqual("",rig.Reporter.MoveToNumberAsync(clientCallKeyHidden,"(555) 555-0147",CancellationToken.None).GetAwaiter().GetResult());
			CommPlacedCall commPlacedCallHidden=rig.Comm.PlacedCalls.Values.Single(x => x.CallNum==51);
			Assert.AreEqual("+15555550147",rig.Comm.GetContactStored(commPlacedCallHidden.ContactNum).Phone);
			//Two hidden callers at once: not reported.
			rig.Reporter.EndedAsync(clientCallKeyHidden,PlacedCallEndReason.HungUp,CancellationToken.None).GetAwaiter().GetResult();
			rig.Comm.ListLiveCalls.Add(new CommLiveCall { CallNum=52,Phone=null,State="Ringing",DateTimeStart=rig.Comm.ServerNow });
			rig.Comm.ListLiveCalls.Add(new CommLiveCall { CallNum=53,Phone=null,State="Ringing",DateTimeStart=rig.Comm.ServerNow });
			Guid clientCallKeyTwo=Guid.NewGuid();
			rig.Reporter.StartInboundAsync(clientCallKeyTwo,"",0,CancellationToken.None).GetAwaiter().GetResult();
			Assert.IsFalse(rig.Reporter.IsReported(clientCallKeyTwo));
			rig.AssertLogClean();
		}

		[TestMethod]
		public void UserSwitch_AnotherUsersUpdate_IsRefusedBeforeSending() {
			using Rig rig=new Rig();
			Guid clientCallKey=Guid.NewGuid();
			rig.Start("5555550123",clientCallKey:clientCallKey);
			rig.UserNumSignedIn=8;
			int countPuts=rig.Comm.ListPlacedCallUpdateBodies.Count;
			rig.Reporter.EndedAsync(clientCallKey,PlacedCallEndReason.HungUp,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual(countPuts,rig.Comm.ListPlacedCallUpdateBodies.Count,"nothing sent for the earlier user");
			Assert.AreEqual(0,rig.Reporter.CountPending,"not kept either: the API ends it itself");
			Assert.IsTrue(rig.ListLog.Any(x => x.Contains("refused")));
		}

		[TestMethod]
		public void Inbox_ACallWaitingForItsNote_SaysWhoAnswered() {
			CommInboxRow commInboxRow=new CommInboxRow { Contact=new CommContact { ContactNum=5,DisplayName="Alex Sample",Stage="Lead" },
				DateTimeWaitingSince=new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.Zero),LatestInboundAnsweredByUserNum=UserNum };
			commInboxRow.Items.Add(new CommInboxItem { InboxItemNum=1,ContactNum=5,Reason="CallNote",IsOpen=true,DateTimeOpened=commInboxRow.DateTimeWaitingSince,
				DateTimeLastEvent=commInboxRow.DateTimeWaitingSince });
			Assert.AreEqual("Answered by frontdesk: needs a note",
				CommInboxRows.Build(new[] { commInboxRow },TimeZoneInfo.Utc,DateTimeOffset.UtcNow,x => x==UserNum ? "frontdesk" : "").Single().Latest);
			Assert.AreEqual("Answered: needs a note",CommInboxRows.Build(new[] { commInboxRow },TimeZoneInfo.Utc,DateTimeOffset.UtcNow).Single().Latest,
				"no name: as before");
		}

		[TestMethod]
		public void LineText_FromTheSoftphoneRecord_And404() {
			using Rig rig=new Rig();
			ApiSoftphoneLineSource apiSoftphoneLineSource=new ApiSoftphoneLineSource(rig.CrmSession,() => ComputerNum,rig.Log);
			Assert.IsNull(apiSoftphoneLineSource.GetLineTextAsync(CancellationToken.None).GetAwaiter().GetResult(),"404: the account line stays");
			rig.Comm.AddSoftphone(ComputerNum,"");
			rig.Comm.DictSoftphones[ComputerNum].DisplayName="Front desk";
			rig.Comm.DictSoftphones[ComputerNum].Extension="201";
			ApiSoftphoneLineSource apiSoftphoneLineSourceNew=new ApiSoftphoneLineSource(rig.CrmSession,() => ComputerNum,rig.Log);
			SoftphoneLineText? softphoneLineText=apiSoftphoneLineSourceNew.GetLineTextAsync(CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual("Front desk, extension 201",softphoneLineText?.Text);
			Assert.IsFalse(rig.ListLog.Any(x => x.Contains("could not be read")),"a 404 is not an error");
		}
	}
}
