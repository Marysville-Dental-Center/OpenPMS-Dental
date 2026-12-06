// CRM-3b, who is calling and the reports (docs/specs/crm.md, sections 13.3 to 13.7, 13.10 and 13.13), without the API and without a window:
// the band of each row of 13.3's table, each permission and a hostile name; the end reason of each row of 13.5's table; the live call an answered
// call is; the line text; and the softphone on CRM-3a's fake library with a fake lookup and reporter: the notice shown before the lookup answers,
// answering while a lookup hangs, a result after the call ended or of an earlier sign-in dropped, the lookup's time limit, the report's start
// bounded to 2 seconds, the API's dial string dialled (a bad one refused), the reporter off the engine thread, an answered call reported, and no
// number or name in the log. Synthetic data only: fictional names, 555-01xx numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class CallerTests {
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(10);

		#region The band (CallerViewBuilder)
		public static CommPhoneMatch Match(params object[] arrayItems) {
			CommPhoneMatch commPhoneMatch=new CommPhoneMatch { Phone="+15555550142" };
			foreach(object item in arrayItems) {
				switch(item) {
					case CommPhoneMatchPatientsItem patient: commPhoneMatch.Patients.Add(patient); break;
					case CommPhoneMatchBusinessesItem business: commPhoneMatch.Businesses.Add(business); break;
					case CommContact commContact: commPhoneMatch.Contact=commContact; break;
				}
			}
			return commPhoneMatch;
		}

		public static CommPhoneMatchPatientsItem Patient(long patNum,string name,string field="HmPhone",bool hasAppointment=false) {
			return new CommPhoneMatchPatientsItem { PatNum=patNum,Name=name,PhoneField=field,HasUpcomingAppointment=hasAppointment };
		}

		public static CommContact Contact(long contactNum,string name,string stage="Lead",params string[] arrayReasons) {
			return new CommContact { ContactNum=contactNum,DisplayName=name,Stage=stage,Phone="+15555550142",OpenInboxReasons=arrayReasons.ToList() };
		}

		[TestMethod]
		public void Band_OnePatient_WithAppointment_AndContact() {
			CallerView callerView=CallerViewBuilder.Build(Match(Patient(11,"Jane Example","WirelessPhone",true),Contact(5,"Jane Example","ExistingPatient","MissedCall")),
				new CallerViewOptions());
			Assert.AreEqual(CallerViewState.Matched,callerView.State);
			Assert.AreEqual("Jane Example",callerView.Lines[0].Text);
			Assert.AreEqual(CallerLineStyle.Name,callerView.Lines[0].Style);
			Assert.AreEqual("Patient, mobile phone. Has an appointment booked",callerView.Lines[1].Text);
			StringAssert.StartsWith(callerView.Lines[2].Text,"In the CRM: Patient (already a patient). In the inbox: ");
			Assert.AreEqual(11,callerView.PatNum,"Open chart");
			Assert.AreEqual(5,callerView.ContactNum,"Open contact");
			Assert.AreEqual("+15555550142",callerView.Phone);
			Assert.AreEqual("Jane Example",callerView.Name);
			CallerView callerViewAlone=CallerViewBuilder.Build(Match(Patient(11,"Jane Example")),new CallerViewOptions());
			Assert.AreEqual(2,callerViewAlone.Lines.Count);
			Assert.AreEqual("Patient, home phone",callerViewAlone.Lines[1].Text);
			Assert.AreEqual(0,callerViewAlone.ContactNum,"no contact: no Open contact");
		}

		[TestMethod]
		public void Band_Several_AndMore() {
			CallerView callerView=CallerViewBuilder.Build(Match(Patient(11,"Jane Example"),Patient(12,"John Example"),
				new CommPhoneMatchBusinessesItem { Kind="Carrier",Key=3,Name="Example Dental Insurance" }),new CallerViewOptions());
			Assert.IsTrue(callerView.IsList);
			CollectionAssert.AreEqual(new[] { "Jane Example, home phone","John Example, home phone","Insurance carrier: Example Dental Insurance" },
				callerView.ListRows.Select(x => x.Text).ToList());
			Assert.AreEqual(11,callerView.GetPatNumToOpen(0));
			Assert.AreEqual(12,callerView.GetPatNumToOpen(1));
			Assert.AreEqual(0,callerView.GetPatNumToOpen(2),"a business has no chart");
			CallerView callerViewMore=CallerViewBuilder.Build(Match(Patient(11,"Jane Example"),Patient(12,"John Example"),Patient(13,"Jamie Example"),
				Patient(14,"Jordan Example"),new CommPhoneMatchBusinessesItem { Kind="Pharmacy",Key=4,Name="Example Pharmacy" }),new CallerViewOptions());
			Assert.AreEqual(3,callerViewMore.ListRows.Count,"three rows high");
			Assert.AreEqual("3 more...",callerViewMore.ListRows[2].Text,"two shown, three more");
			Assert.IsTrue(callerViewMore.ListRows[2].IsMore);
			Assert.AreEqual(3,callerViewMore.ListRows[2].MoreCount);
		}

		[TestMethod]
		public void Band_Contact_Lead_Spam_Lost_AndCallerIdName() {
			CommContact commContactLead=Contact(5,"Alex Sample","Lead","Voicemail");
			commContactLead.AssignedUserNum=7;
			CallerView callerView=CallerViewBuilder.Build(Match(commContactLead),new CallerViewOptions { FuncUserName=x => x==7 ? "frontdesk" : "" });
			Assert.AreEqual("Alex Sample",callerView.Lines[0].Text);
			Assert.AreEqual("Lead. Assigned to frontdesk",callerView.Lines[1].Text);
			StringAssert.StartsWith(callerView.Lines[2].Text,"In the inbox: ");
			Assert.AreEqual(5,callerView.ContactNum);
			Assert.AreEqual(0,callerView.PatNum);
			CallerView callerViewSpam=CallerViewBuilder.Build(Match(Contact(6,"","Spam")),new CallerViewOptions());
			Assert.AreEqual("Marked spam",callerViewSpam.Lines.Last().Text);
			Assert.AreEqual(CallerLineStyle.Danger,callerViewSpam.Lines.Last().Style);
			CommContact commContactLost=Contact(8,"Sam Sample","Lost");
			commContactLost.LostReason="Cost";
			Assert.AreEqual("Not going ahead (Cost)",CallerViewBuilder.Build(Match(commContactLost),new CallerViewOptions()).Lines[1].Text);
			CommContact commContactCallerId=Contact(9,"","New");
			commContactCallerId.CallerName="WIRELESS CALLER";
			Assert.AreEqual("Caller ID: WIRELESS CALLER",CallerViewBuilder.Build(Match(commContactCallerId),new CallerViewOptions()).Lines[0].Text);
		}

		[TestMethod]
		public void Band_Businesses_New_PracticeLine_NotANumber() {
			CallerView callerViewBusiness=CallerViewBuilder.Build(Match(new CommPhoneMatchBusinessesItem { Kind="Referral",Key=2,Name="Example Orthodontics" }),
				new CallerViewOptions());
			Assert.AreEqual("Referral: Example Orthodontics",callerViewBusiness.Lines[0].Text);
			Assert.AreEqual(0,callerViewBusiness.PatNum+callerViewBusiness.ContactNum,"no buttons");
			Assert.IsFalse(callerViewBusiness.IsAddAndOpen);
			CallerView callerViewNew=CallerViewBuilder.Build(Match(),new CallerViewOptions { CanAddContact=true });
			Assert.AreEqual(CallerViewState.NoMatch,callerViewNew.State);
			CollectionAssert.AreEqual(new[] { "New number","Not in Open PMS or the CRM yet." },callerViewNew.Lines.Select(x => x.Text).ToList());
			Assert.IsTrue(callerViewNew.IsAddAndOpen);
			Assert.IsFalse(CallerViewBuilder.Build(Match(),new CallerViewOptions { CanAddContact=false }).IsAddAndOpen,"createCommContact not served or allowed");
			CommPhoneMatch commPhoneMatchLine=Match();
			commPhoneMatchLine.IsPracticeLine=true;
			Assert.AreEqual(CallerView.TextPracticeLine,CallerViewBuilder.Build(commPhoneMatchLine,new CallerViewOptions()).Lines[0].Text);
			CommPhoneMatch commPhoneMatchNotNumber=Match();
			commPhoneMatchNotNumber.Phone=null;
			CallerView callerViewNotNumber=CallerViewBuilder.Build(commPhoneMatchNotNumber,new CallerViewOptions());
			Assert.AreEqual(CallerViewState.NotANumber,callerViewNotNumber.State);
			Assert.AreEqual(CallerView.TextNotANumber,callerViewNotNumber.Lines[0].Text);
		}

		[TestMethod]
		public void Band_PatientNotInTheDatabase_NoOpenChart_LoggedByPatNum() {
			List<string> listLog=new List<string>();
			CallerView callerView=CallerViewBuilder.Build(Match(Patient(9999,"Jane Example")),
				new CallerViewOptions { FuncPatientExists=x => false,ActionLog=listLog.Add });
			Assert.AreEqual(0,callerView.PatNum);
			Assert.AreEqual("Jane Example",callerView.Lines[0].Text,"the name is still shown");
			Assert.IsTrue(listLog.Single().Contains("9999"));
			Assert.IsFalse(listLog.Single().Contains("Jane"),"a name in the log");
		}

		[TestMethod]
		public void Band_PreferredPatient_ForACallPlacedFromIt() {
			CallerView callerView=CallerViewBuilder.Build(Match(Patient(11,"Jane Example"),Patient(12,"John Example")),new CallerViewOptions { PatNumPreferred=12 });
			Assert.IsFalse(callerView.IsList);
			Assert.AreEqual("John Example",callerView.Name);
			Assert.AreEqual(12,callerView.PatNum);
		}

		[TestMethod]
		public void Band_HostileName_IsCleanedAndCut() {
			string hostile="Jane\u0007‮ Example\r\n"+new string('x',10000);
			CallerView callerView=CallerViewBuilder.Build(Match(Patient(11,hostile)),new CallerViewOptions());
			string name=callerView.Lines[0].Text;
			Assert.IsTrue(name.Length<=100,"cut");
			Assert.IsTrue(name.All(CallerView.IsPrintable),"no control or format character");
			StringAssert.StartsWith(name,"Jane Example x");
			StringAssert.EndsWith(name,"...");
		}

		[TestMethod]
		public void Band_States_WithoutARequest() {
			Assert.AreEqual(CallerViewState.None,new NoCallerLookup().GetInitialView("5550142").State,"CRM-3a: nothing");
			Assert.AreEqual(CallerView.TextLookingUp,CallerView.LookingUp.Lines[0].Text);
			Assert.AreEqual(CallerView.TextTimedOut,CallerView.TimedOut.Lines[0].Text);
			Assert.AreEqual(CallerView.TextUnavailable,CallerView.Unavailable.Lines[0].Text);
			Assert.AreEqual(CallerView.TextNoCallerId,CallerView.NoCallerId.Lines[0].Text);
			Assert.IsTrue(CallerView.LookingUp.IsMessage);
			Assert.AreEqual(0,CallerView.None.Lines.Count);
		}
		#endregion The band

		#region The end reason, the live call, the line
		[TestMethod]
		public void EndReason_EveryRowOfTheTable() {
			Assert.AreEqual(PlacedCallEndReason.HungUp,PlacedCallEnd.From(200,true,true,false),"staff hung up a connected call");
			Assert.AreEqual(PlacedCallEndReason.NoAnswer,PlacedCallEnd.From(487,false,true,false),"staff ended one that never connected");
			Assert.AreEqual(PlacedCallEndReason.TheyHungUp,PlacedCallEnd.From(200,true,false,false));
			Assert.AreEqual(PlacedCallEndReason.Busy,PlacedCallEnd.From(486,false,false,false));
			Assert.AreEqual(PlacedCallEndReason.Busy,PlacedCallEnd.From(600,false,false,false));
			Assert.AreEqual(PlacedCallEndReason.NoAnswer,PlacedCallEnd.From(408,false,false,false));
			Assert.AreEqual(PlacedCallEndReason.NoAnswer,PlacedCallEnd.From(480,false,false,false));
			Assert.AreEqual(PlacedCallEndReason.Declined,PlacedCallEnd.From(603,false,false,false));
			foreach(int code in new[] { 404,484,604 }) {
				Assert.AreEqual(PlacedCallEndReason.BadNumber,PlacedCallEnd.From(code,false,false,false),code.ToString());
			}
			foreach(int code in new[] { 403,488,415,606 }) {
				Assert.AreEqual(PlacedCallEndReason.Refused,PlacedCallEnd.From(code,false,false,false),code.ToString());
			}
			foreach(int code in new[] { 0,500,502,503 }) {
				Assert.AreEqual(PlacedCallEndReason.Failed,PlacedCallEnd.From(code,false,false,false),code.ToString());
			}
			Assert.AreEqual(PlacedCallEndReason.Failed,PlacedCallEnd.From(503,true,false,false),"the transport failed during the call");
			Assert.AreEqual(PlacedCallEndReason.HungUp,PlacedCallEnd.From(200,true,true,true),"a blind transfer");
		}

		[TestMethod]
		public void LiveCallPick_One_None_Several_Hidden() {
			CommLiveCall Live(long callNum,string? phone,string state="Ringing",long? answeredBy=null) {
				return new CommLiveCall { CallNum=callNum,Phone=phone,State=state,AnsweredByUserNum=answeredBy };
			}
			List<CommLiveCall> listLive=new List<CommLiveCall> { Live(1,"+15555550142"),Live(2,"+15555550143","Answered",7),Live(3,null),Live(4,"+15555550144","Answered") };
			Assert.AreEqual(1,LiveCallPick.Pick(listLive,"5555550142")!.CallNum,"the same number, written otherwise");
			Assert.AreEqual(1,LiveCallPick.Pick(listLive,"+15555550142")!.CallNum);
			Assert.IsNull(LiveCallPick.Pick(listLive,"+15555550143"),"answered by someone already");
			Assert.AreEqual(4,LiveCallPick.Pick(listLive,"15555550144")!.CallNum,"answered, by nobody named yet");
			Assert.IsNull(LiveCallPick.Pick(listLive,"+15555550199"),"none");
			Assert.AreEqual(3,LiveCallPick.Pick(listLive,"")!.CallNum,"one hidden caller");
			listLive.Add(Live(5,""));
			Assert.IsNull(LiveCallPick.Pick(listLive,""),"two hidden callers at once");
			listLive.Add(Live(6,"+15555550142"));
			Assert.IsNull(LiveCallPick.Pick(listLive,"+15555550142"),"several");
		}

		[TestMethod]
		public void LineText_EveryPart_ALineDown_AndHostileValues() {
			List<CommLine> listLines=new List<CommLine> {
				new CommLine { LineNum=1,Name="Main line",PhoneNumber="+15555550100",CanCall=true,State="Ok" },
				new CommLine { LineNum=2,Name="Second line",PhoneNumber="+15555550101",CanCall=true,State="Ok" },
				new CommLine { LineNum=3,Name="Fax",PhoneNumber="+15555550102",CanCall=false,State="Down",StateDetail="not registered" },
			};
			CommSoftphone commSoftphone=new CommSoftphone { ComputerNum=3,Server="pbx.example.com",Transport="Tls",DisplayName="Front desk",Extension="201",
				LineNums=new List<long> { 1,2 } };
			SoftphoneLineText softphoneLineText=SoftphoneLineTextBuilder.Build(commSoftphone,listLines)!;
			Assert.AreEqual("Front desk, extension 201 · calls out on Main line (555) 555-0100, and 1 more",softphoneLineText.Text);
			Assert.IsFalse(softphoneLineText.IsWarning);
			commSoftphone.DisplayName=null;
			commSoftphone.LineNums=new List<long> { 1 };
			Assert.AreEqual("Extension 201 · calls out on Main line (555) 555-0100",SoftphoneLineTextBuilder.Build(commSoftphone,listLines)!.Text);
			commSoftphone.LineNums=new List<long> { 1,3 };
			listLines[0].State="Down";
			listLines[0].StateDetail="not registered";
			SoftphoneLineText softphoneLineTextDown=SoftphoneLineTextBuilder.Build(commSoftphone,listLines)!;
			Assert.IsTrue(softphoneLineTextDown.IsWarning);
			StringAssert.EndsWith(softphoneLineTextDown.Text,"Main line: not registered");
			commSoftphone.Extension=null;
			commSoftphone.LineNums=new List<long>();
			Assert.IsNull(SoftphoneLineTextBuilder.Build(commSoftphone,listLines),"nothing to show: the account line stays");
			commSoftphone.DisplayName="Front\u0000desk‮"+new string('y',5000);
			SoftphoneLineText softphoneLineTextHostile=SoftphoneLineTextBuilder.Build(commSoftphone,listLines)!;
			Assert.IsTrue(softphoneLineTextHostile.Text.Length<=100);
			Assert.IsTrue(softphoneLineTextHostile.Text.All(CallerView.IsPrintable));
		}
		#endregion The end reason, the live call, the line

		#region The softphone with a fake lookup and reporter
		[TestMethod]
		public async Task Incoming_NoticeAtOnce_AnswerWhileTheLookupHangs_ResultShownAfter_AndReported() {
			using Fixture fixture=await Fixture.StartAsync();
			fixture.Lookup.Gate=new TaskCompletionSource<CallerView>();
			fixture.Library.Push(new SipEvent(SipEventKind.IncomingCall,7,0,0,0,"\"Jane Example\" <sip:5555550142@pbx.example.com>"));
			await WaitUntil(() => fixture.Host.ListIncoming.Count==1);
			SoftphoneCall call=fixture.Host.ListIncoming[0];
			Assert.AreEqual(CallerViewState.LookingUp,fixture.Service.GetCallerView(call.ClientCallKey).State,"the band says so at once");
			await fixture.Service.Engine!.AnswerAsync(call.CallId);//answering does not wait for the lookup
			await WaitUntil(() => fixture.Service.Engine!.Calls.Any(x => x.IsConnected));
			CallerView callerView=new CallerView(CallerViewState.Matched,new[] { new CallerLine("Jane Example",CallerLineStyle.Name) },patNum:11,phone:"+15555550142",
				name:"Jane Example");
			fixture.Lookup.Gate.SetResult(callerView);
			await WaitUntil(() => fixture.Service.GetCallerView(call.ClientCallKey).State==CallerViewState.Matched);
			Assert.IsTrue(fixture.ListViewKeys.Contains(call.ClientCallKey),"CallerViewChanged raised");
			await WaitUntil(() => fixture.Reporter.Has("inbound"));
			Assert.AreEqual("inbound "+call.ClientCallKey.ToString("N")+" 5555550142",fixture.Reporter.Steps.First(x => x.StartsWith("inbound",StringComparison.Ordinal)),
				"answered before the lookup answered: the number as the phone system sent it picks the live call");
			fixture.Library.PushRemoteHangup(call.CallId);
			await WaitUntil(() => fixture.Reporter.Has("ended"));
			Assert.AreEqual("ended "+call.ClientCallKey.ToString("N")+" TheyHungUp",fixture.Reporter.Steps.Last());
			Assert.IsTrue(fixture.Reporter.ThreadIds.All(x => x!=fixture.EngineThreadId),"the reporter ran on the engine thread");
			Assert.AreEqual(CallerViewState.None,fixture.Service.GetCallerView(call.ClientCallKey).State,"the band is dropped with the call");
		}

		[TestMethod]
		public async Task Incoming_ResultAfterTheCallEnded_OrOfAnEarlierSignIn_IsDropped() {
			using Fixture fixture=await Fixture.StartAsync();
			fixture.Lookup.Gate=new TaskCompletionSource<CallerView>();
			fixture.Library.Push(new SipEvent(SipEventKind.IncomingCall,7,0,0,0,"<sip:5555550142@pbx.example.com>"));
			await WaitUntil(() => fixture.Host.ListIncoming.Count==1);
			SoftphoneCall call=fixture.Host.ListIncoming[0];
			await fixture.Service.Engine!.DeclineAsync(call.CallId);
			fixture.Library.Push(new SipEvent(SipEventKind.CallState,7,(int)SipCallState.Disconnected,486,0,"Busy Here"));
			await WaitUntil(() => fixture.Service.Engine!.Calls.Count==0);
			fixture.Lookup.Gate.SetResult(new CallerView(CallerViewState.Matched,new[] { new CallerLine("Jane Example",CallerLineStyle.Name) }));
			await Task.Delay(200);
			Assert.IsFalse(fixture.ListViewKeys.Contains(call.ClientCallKey),"a result after the call ended is dropped");
			Assert.IsFalse(fixture.Reporter.Has("inbound"),"a call declined here is not reported");
			//A sign-in moves on while the lookup runs: user A's result never shows for user B.
			fixture.Lookup.Gate=new TaskCompletionSource<CallerView>();
			fixture.Library.Push(new SipEvent(SipEventKind.IncomingCall,8,0,0,0,"<sip:5555550143@pbx.example.com>"));
			await WaitUntil(() => fixture.Host.ListIncoming.Count==2);
			SoftphoneCall call2=fixture.Host.ListIncoming[1];
			fixture.Service.SetProviders(fixture.Lookup,fixture.Reporter,null);
			fixture.Lookup.Gate.SetResult(new CallerView(CallerViewState.Matched,new[] { new CallerLine("John Example",CallerLineStyle.Name) }));
			await Task.Delay(200);
			Assert.AreEqual(CallerViewState.LookingUp,fixture.Service.GetCallerView(call2.ClientCallKey).State,"an earlier sign-in's result is dropped");
		}

		[TestMethod]
		public async Task Incoming_LookupTimeLimit_ThenALateAnswerStillShows() {
			using Fixture fixture=await Fixture.StartAsync();
			fixture.Lookup.Gate=new TaskCompletionSource<CallerView>();
			fixture.Library.Push(new SipEvent(SipEventKind.IncomingCall,7,0,0,0,"<sip:5555550142@pbx.example.com>"));
			await WaitUntil(() => fixture.Host.ListIncoming.Count==1);
			SoftphoneCall call=fixture.Host.ListIncoming[0];
			await WaitUntil(() => fixture.Service.GetCallerView(call.ClientCallKey).State==CallerViewState.TimedOut);
			Assert.AreEqual(CallerView.TextTimedOut,fixture.Service.GetCallerView(call.ClientCallKey).Lines[0].Text);
			fixture.Lookup.Gate.SetResult(new CallerView(CallerViewState.Matched,new[] { new CallerLine("Jane Example",CallerLineStyle.Name) }));
			await WaitUntil(() => fixture.Service.GetCallerView(call.ClientCallKey).State==CallerViewState.Matched);
		}

		[TestMethod]
		public async Task Incoming_HiddenNumber_NoRequest() {
			using Fixture fixture=await Fixture.StartAsync();
			fixture.Library.Push(new SipEvent(SipEventKind.IncomingCall,7,0,0,0,"\"Anonymous\" <sip:anonymous@anonymous.invalid>"));
			await WaitUntil(() => fixture.Host.ListIncoming.Count==1);
			SoftphoneCall call=fixture.Host.ListIncoming[0];
			Assert.AreEqual("",call.Number);
			Assert.AreEqual(CallerViewState.NoCallerId,fixture.Service.GetCallerView(call.ClientCallKey).State);
			await Task.Delay(100);
			Assert.AreEqual(0,fixture.Lookup.CountLookups,"no request for a hidden number");
		}

		[TestMethod]
		public async Task Outgoing_TheApisDialStringIsDialled_AndTheCallReportedThroughItsLife() {
			using Fixture fixture=await Fixture.StartAsync();
			fixture.Reporter.DialString="95555550123";
			SoftphoneCall call=await fixture.Service.PlaceCallAsync(new SoftphoneDialRequest("5555550123",patNum:42) { Kind=CallKind.Home });
			Assert.AreEqual("sip:95555550123@pbx.example.com:5061;transport=tls",fixture.Library.CallUris.Single(),"the API's dial string, prefix included");
			Assert.AreEqual("5555550123",call.Number,"the window shows the number, not the dial string");
			Assert.AreEqual(42,call.PatNum);
			await WaitUntil(() => fixture.Reporter.Has("answered"));
			await fixture.Service.Engine!.HangupAsync(call.CallId);
			await WaitUntil(() => fixture.Reporter.Has("ended"));
			CollectionAssert.AreEqual(new[] { "outbound "+call.ClientCallKey.ToString("N")+" 5555550123 42","answered "+call.ClientCallKey.ToString("N"),
				"ended "+call.ClientCallKey.ToString("N")+" HungUp" },fixture.Reporter.Steps.ToList());
			Assert.IsTrue(fixture.Reporter.ThreadIds.All(x => x!=fixture.EngineThreadId),"the reporter ran on the engine thread");
		}

		[TestMethod]
		public async Task Outgoing_BadDialString_IsRefused_TheNumberDialled_AndTheRecordEnded() {
			using Fixture fixture=await Fixture.StartAsync();
			fixture.Reporter.DialString="9;5555550123@evil.example.com";
			SoftphoneCall call=await fixture.Service.PlaceCallAsync(new SoftphoneDialRequest("5555550123"));
			Assert.AreEqual("sip:5555550123@pbx.example.com:5061;transport=tls",fixture.Library.CallUris.Single());
			await WaitUntil(() => fixture.Reporter.Has("ended"));
			Assert.AreEqual("ended "+call.ClientCallKey.ToString("N")+" Failed",fixture.Reporter.Steps.First(x => x.StartsWith("ended",StringComparison.Ordinal)));
			Assert.IsTrue(fixture.Log.Any(x => x.Contains("dial string was refused")));
		}

		[TestMethod]
		public async Task Outgoing_ReportStartTooSlow_PlacedUnreportedWithin2Seconds_WithTheClickToCallPrefix() {
			using Fixture fixture=await Fixture.StartAsync();
			fixture.Reporter.StartDelay=TimeSpan.FromSeconds(30);
			fixture.Reporter.DialString="95555550123";
			fixture.Service.DialPrefixStore=new ClickToCallDialerTests.FakePrefixStore { Prefix=new SoftphoneDialPrefix(SoftphoneDialPrefixState.Read,"8","\"e1\"") };
			DateTime dateTimeStart=DateTime.UtcNow;
			SoftphoneCall call=await fixture.Service.PlaceCallAsync(new SoftphoneDialRequest("5555550123") { Kind=CallKind.Home });
			TimeSpan timeSpanWaited=DateTime.UtcNow-dateTimeStart;
			Assert.IsTrue(timeSpanWaited<TimeSpan.FromSeconds(4),"waited "+timeSpanWaited);
			Assert.IsTrue(timeSpanWaited>=TimeSpan.FromSeconds(1.9),"the report had its 2 seconds");
			Assert.AreEqual("sip:85555550123@pbx.example.com:5061;transport=tls",fixture.Library.CallUris.Single(),"unreported: the number and the API's prefix");
			Assert.IsTrue(fixture.Reporter.WasCancelled.Task.Wait(_timeout),"the reporter is told it is too late (it ends a late record as Failed)");
			Assert.IsFalse(fixture.Service.IsCallReported(call.ClientCallKey));
			SoftphoneCall callTyped=await PlaceAfterHangup(fixture,call,new SoftphoneDialRequest("5555550124"));
			StringAssert.StartsWith(fixture.Library.CallUris.Last(),"sip:5555550124@","a typed number is dialled as typed when unreported");
			Assert.IsNotNull(callTyped);
		}

		[TestMethod]
		public void TypedNumber_StartingWithThePrefix_IsNotDoubled() {
			//Owner, 2026-11-30: "Don't double it": the prefix typed in front of a complete number is removed; the API's dial string adds it once.
			Assert.AreEqual("5550142",CallNumber.RemoveTypedPrefix("95550142","9"));
			Assert.AreEqual("5555550142",CallNumber.RemoveTypedPrefix("95555550142","9"));
			Assert.AreEqual("15555550142",CallNumber.RemoveTypedPrefix("915555550142","9"));
			Assert.AreEqual("5555550142",CallNumber.RemoveTypedPrefix("*95555550142","*9"),"a prefix with *");
			//A prefix that is also a valid leading digit: a number of a normal length is a number, not prefix and number.
			Assert.AreEqual("9165550142",CallNumber.RemoveTypedPrefix("9165550142","9"),"10 digits: an area code starting with 9");
			Assert.AreEqual("9550142",CallNumber.RemoveTypedPrefix("9550142","9"),"7 digits");
			Assert.AreEqual("19555550142",CallNumber.RemoveTypedPrefix("19555550142","1"),"11 digits starting with 1");
			Assert.AreEqual("955501",CallNumber.RemoveTypedPrefix("955501","9"),"the rest is not a complete number");
			Assert.AreEqual("9555014",CallNumber.RemoveTypedPrefix("9555014","9"),"the rest is 6 digits");
			Assert.AreEqual("95550142#45",CallNumber.RemoveTypedPrefix("95550142#45","9"),"an extension: sent as typed");
			Assert.AreEqual("+15555550142",CallNumber.RemoveTypedPrefix("+15555550142","9"));
			Assert.AreEqual("95555550142",CallNumber.RemoveTypedPrefix("95555550142",""),"no prefix: as typed");
			Assert.AreEqual("95555550142",CallNumber.RemoveTypedPrefix("95555550142",null));
			Assert.AreEqual("85555550142",CallNumber.RemoveTypedPrefix("85555550142","9"),"another prefix: as typed");
		}

		[TestMethod]
		public async Task TypedNumber_WithThePrefix_IsReportedWithoutIt_AndDialledAsTypedUnreported() {
			using Fixture fixture=await Fixture.StartAsync();
			fixture.Service.DialPrefixStore=new ClickToCallDialerTests.FakePrefixStore { Prefix=new SoftphoneDialPrefix(SoftphoneDialPrefixState.Read,"9","\"e1\"") };
			fixture.Reporter.DialString="95555550142";
			SoftphoneCall call=await fixture.Service.DialAsync("9 (555) 555-0142");
			Assert.AreEqual("outbound "+call.ClientCallKey.ToString("N")+" 5555550142 0",fixture.Reporter.Steps.First(x => x.StartsWith("outbound",StringComparison.Ordinal)),"reported without the prefix");
			Assert.AreEqual("sip:95555550142@pbx.example.com:5061;transport=tls",fixture.Library.CallUris.Single(),"the API's dial string: the prefix once");
			fixture.Reporter.DialString=null;//unreported
			SoftphoneCall callUnreported=await PlaceAfterHangup(fixture,call,new SoftphoneDialRequest("95555550143"));
			StringAssert.StartsWith(fixture.Library.CallUris.Last(),"sip:95555550143@","unreported: dialled as typed, the prefix once");
			Assert.AreEqual("outbound "+callUnreported.ClientCallKey.ToString("N")+" 5555550143 0",fixture.Reporter.Steps.First(x => x.StartsWith("outbound "+callUnreported.ClientCallKey.ToString("N"),StringComparison.Ordinal)));
			SoftphoneCall callTen=await PlaceAfterHangup(fixture,callUnreported,new SoftphoneDialRequest("9165550142"));
			Assert.AreEqual("outbound "+callTen.ClientCallKey.ToString("N")+" 9165550142 0",fixture.Reporter.Steps.First(x => x.StartsWith("outbound "+callTen.ClientCallKey.ToString("N"),StringComparison.Ordinal)),"a normal number starting with 9: as typed");
		}

		[TestMethod]
		public async Task Log_HoldsNoNumberNameOrDialString() {
			using Fixture fixture=await Fixture.StartAsync();
			fixture.Reporter.DialString="95555550123";
			SoftphoneCall call=await fixture.Service.PlaceCallAsync(new SoftphoneDialRequest("5555550123",patNum:42));
			await fixture.Service.Engine!.HangupAsync(call.CallId);
			await WaitUntil(() => fixture.Reporter.Has("ended"));
			fixture.Lookup.Result=new CallerView(CallerViewState.Matched,new[] { new CallerLine("Jane Example",CallerLineStyle.Name) },phone:"+15555550142");
			fixture.Library.Push(new SipEvent(SipEventKind.IncomingCall,7,0,0,0,"\"Jane Example\" <sip:5555550142@pbx.example.com>"));
			await WaitUntil(() => fixture.Host.ListIncoming.Count==1);
			await fixture.Service.Engine!.AnswerAsync(fixture.Host.ListIncoming[0].CallId);
			await WaitUntil(() => fixture.Reporter.Has("inbound"));
			fixture.Reporter.DialString="9;bad";
			await PlaceAfterHangup(fixture,fixture.Service.Engine!.Calls.First(),new SoftphoneDialRequest("5555550199"));
			await fixture.Service.StopAsync();
			Assert.IsTrue(fixture.Log.Count>0);
			foreach(string line in fixture.Log) {
				foreach(string secret in new[] { "0123","0142","0199","Jane","Example","9;bad" }) {
					Assert.IsFalse(line.Contains(secret),"'"+secret+"' in the log: "+line);
				}
			}
		}

		private static async Task<SoftphoneCall> PlaceAfterHangup(Fixture fixture,SoftphoneCall callUp,SoftphoneDialRequest softphoneDialRequest) {
			await fixture.Service.Engine!.HangupAsync(callUp.CallId);
			await WaitUntil(() => !fixture.Service.IsCallUp());
			return await fixture.Service.PlaceCallAsync(softphoneDialRequest);
		}
		#endregion The softphone with a fake lookup and reporter

		#region Helpers
		private static async Task WaitUntil(Func<bool> condition) {
			DateTime deadline=DateTime.UtcNow+_timeout;
			while(!condition()) {
				if(DateTime.UtcNow>deadline) {
					Assert.Fail("The condition did not come true in time.");
				}
				await Task.Delay(10);
			}
		}

		///<summary>A started softphone on the fake library (no synchronisation context: events on the engine thread), with a fake lookup and reporter.
		///</summary>
		private sealed class Fixture:IDisposable {
			public readonly string Folder=Path.Combine(Path.GetTempPath(),"CallerTests_"+Guid.NewGuid().ToString("N"));
			public readonly FakeSipLibrary Library=new FakeSipLibrary();
			public readonly FakeLookup Lookup=new FakeLookup();
			public readonly FakeReporter Reporter=new FakeReporter();
			public readonly HostRecording Host=new HostRecording();
			public readonly List<string> Log=new List<string>();
			public readonly List<Guid> ListViewKeys=new List<Guid>();
			public SoftphoneService Service=null!;
			public int EngineThreadId;

			public static async Task<Fixture> StartAsync() {
				Fixture fixture=new Fixture();
				Directory.CreateDirectory(fixture.Folder);
				string pathLibrary=Path.Combine(fixture.Folder,"opms_sip.dll");
				File.WriteAllBytes(pathLibrary,new byte[] { 0 });//only its existence is looked at: the fake is the library
				fixture.Service=new SoftphoneService(SoftphoneSettingsFile.GetPath(fixture.Folder),Path.Combine(fixture.Folder,SoftphoneAudioSettings.FileName),
					() => pathLibrary,x => fixture.Library,null,x => { lock(fixture.Log) { fixture.Log.Add(x); } },null,fixture.Lookup,fixture.Reporter)
					{ WindowHost=fixture.Host };
				fixture.Service.CallerViewChanged+=(sender,e) => { lock(fixture.ListViewKeys) { fixture.ListViewKeys.Add(e.ClientCallKey); } };
				SoftphoneSettings settings=new SoftphoneSettings { IsEnabled=true,Server="pbx.example.com",UserName="frontdesk01" };
				settings.SetPassword("Example-Sip-Secret-0123");
				SoftphoneSettingsFile.Write(fixture.Service.SettingsPath,settings);
				fixture.Service.LoadSettings();
				await fixture.Service.StartAsync();
				await fixture.Service.Engine!.WaitForRegistrationAsync(_timeout);
				fixture.EngineThreadId=fixture.Service.Engine.EngineThread!.ManagedThreadId;
				return fixture;
			}

			public void Dispose() {
				Service.StopAsync().Wait(_timeout);
				Service.Dispose();
				try {
					Directory.Delete(Folder,true);
				}
				catch(IOException) {
					//a temp folder only
				}
			}
		}

		internal sealed class HostRecording:ISoftphoneWindowHost {
			public readonly List<SoftphoneCall> ListIncoming=new List<SoftphoneCall>();
			public void ShowSoftphone() { }
			public void ShowIncomingCall(SoftphoneCall call) { lock(ListIncoming) { ListIncoming.Add(call); } }
			public void ShowMessage(string text) { }
			public void ShowNumberWhileBusy(string number) { }
			public void ShowExtension(string extension) { }
		}

		internal sealed class FakeLookup:ICallerLookup {
			public TaskCompletionSource<CallerView>? Gate;
			public CallerView Result=CallerView.None;
			///<summary>What the band shows at once (null: a hidden number says so, any other is looked up).</summary>
			public CallerView? InitialView;
			public int CountLookups;

			public CallerView GetInitialView(string number) {
				return InitialView??(number=="" ? CallerView.NoCallerId : CallerView.LookingUp);
			}

			public Task<CallerView> LookupAsync(string number,long patNumPreferred,CancellationToken cancellationToken) {
				Interlocked.Increment(ref CountLookups);
				return Gate?.Task??Task.FromResult(Result);
			}
		}

		///<summary>Records each step as "outbound <key> <number> <PatNum>", "inbound <key> <phone>", "answered <key>", "ended <key> <reason>" (the test's
		///own record: the real reporter logs IDs only).</summary>
		internal sealed class FakeReporter:IPlacedCallReporter {
			public readonly ConcurrentQueue<string> Steps=new ConcurrentQueue<string>();
			public readonly ConcurrentBag<int> ThreadIds=new ConcurrentBag<int>();
			private readonly HashSet<Guid> _hashSetReported=new HashSet<Guid>();
			public string? DialString;
			public TimeSpan StartDelay=TimeSpan.Zero;
			public readonly TaskCompletionSource<bool> WasCancelled=new TaskCompletionSource<bool>();

			public bool Has(string step) {
				return Steps.Any(x => x.StartsWith(step,StringComparison.Ordinal));
			}

			public async Task<string?> StartOutboundAsync(SoftphoneDialRequest dialRequest,Guid clientCallKey,CancellationToken cancellationToken) {
				ThreadIds.Add(Environment.CurrentManagedThreadId);
				if(StartDelay>TimeSpan.Zero) {
					try {
						await Task.Delay(StartDelay,cancellationToken);
					}
					catch(TaskCanceledException) {
						WasCancelled.TrySetResult(true);
						return null;
					}
				}
				Steps.Enqueue("outbound "+clientCallKey.ToString("N")+" "+dialRequest.Number+" "+dialRequest.PatNum);
				lock(_hashSetReported) {
					_hashSetReported.Add(clientCallKey);
				}
				return DialString;
			}

			public Task StartInboundAsync(Guid clientCallKey,string phone,long patNum,CancellationToken cancellationToken) {
				ThreadIds.Add(Environment.CurrentManagedThreadId);
				Steps.Enqueue("inbound "+clientCallKey.ToString("N")+" "+phone);
				lock(_hashSetReported) {
					_hashSetReported.Add(clientCallKey);
				}
				return Task.CompletedTask;
			}

			public Task AnsweredAsync(Guid clientCallKey,CancellationToken cancellationToken) {
				ThreadIds.Add(Environment.CurrentManagedThreadId);
				Steps.Enqueue("answered "+clientCallKey.ToString("N"));
				return Task.CompletedTask;
			}

			public Task EndedAsync(Guid clientCallKey,PlacedCallEndReason endReason,CancellationToken cancellationToken) {
				ThreadIds.Add(Environment.CurrentManagedThreadId);
				Steps.Enqueue("ended "+clientCallKey.ToString("N")+" "+endReason);
				return Task.CompletedTask;
			}

			public Task<string> MoveToNumberAsync(Guid clientCallKey,string phone,CancellationToken cancellationToken) {
				Steps.Enqueue("moved "+clientCallKey.ToString("N"));
				return Task.FromResult("");
			}

			public bool IsReported(Guid clientCallKey) {
				lock(_hashSetReported) {
					return _hashSetReported.Contains(clientCallKey);
				}
			}

			public Task FlushAsync(CancellationToken cancellationToken) {
				return Task.CompletedTask;
			}
		}
		#endregion Helpers
	}
}
