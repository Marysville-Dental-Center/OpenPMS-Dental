// CRM-1 and CRM-1b: the gallery and the layout audit of the CRM's module and windows (docs/specs/crm.md, sections 11.7, 12.12 and 12.13): each in its
// states with fictional values, built without a server. The layout audit runs everywhere: in each state, every named control shown is inside its container,
// no two siblings overlap, and no label's or button's text is cut. The gallery draws them off screen (a hidden HwndSource, RenderTargetBitmap) at
// 100% and 150%; opt-in (OPMS_CRM1_GALLERY names the folder; OPMS_UI_DOC_SCREENSHOTS the how-to pictures) and inconclusive where WPF draws nothing
// (a disconnected or locked desktop). As API-0's ApiSetupWindowGallery. Fictional people, 555-01xx numbers, example.com addresses.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class CrmWindowGallery {
		private static readonly DateTimeOffset _now=new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.FromHours(-8));
		///<summary>Every state of crm.md 12.13 drawn and audited: the module (the Inbox tab in its views, boxes and bands, the contact tabs, Calls,
		///Voicemail and Sync), the contact window in each status and situation, and the other windows (Add to Open PMS, Add a number, earlier versions,
		///the merge picker, the patient's Communication window, Setup > CRM and Setup > OpenPMS API > Practice settings with its list editor).</summary>
		private static readonly string[] _arrayStates={ "inbox","inbox-live","inbox-live-stale","inbox-box-handled","inbox-box-callnote",
			"inbox-box-notafit","inbox-empty","inbox-closed","inbox-closed-empty","tab-lead","tab-patient","tab-lost","tab-spam","tab-business","tab-all",
			"tab-all-facts","contacts-empty","contacts-nomatch","calls","voicemail","sync","sync-down",
			"contact-new","contact-lead","contact-lost","contact-patient-new","contact-patient-matched","contact-nocallerid","contact-oncall",
			"contact-needsnote","contact-note-edit","contact-stop","contact-history-empty","contact-api-down",
			"addtoopms-matches","addtoopms-none","addtoopms-missing-name","add-number","note-versions","contact-pick","patient-comm","patient-comm-none",
			"settings","practice-settings-sources",
			//UI-ORG-1 (ui-organization.md #3, #9 and #13): Setup > CRM with the Communication settings, and the module's empty state.
			"settings-api-down","module-unavailable-checking","module-unavailable-not-answering","module-unavailable-not-served",
			//CRM-2 (crm.md 14.16): the Send a text band in each state, the History's conversations, the Picture window, the patient's Communication window
			//with texts, and the Communication window opened where Open Dental's own patient text window opened (14.18, answer 5).
			"text-ready","text-typing","text-unicode","text-long","text-toolong","text-picture","text-picture-preparing","text-from","text-quiet","text-stop",
			"text-noconsent","text-nottextable","text-stopped","text-testmode","text-limit","text-refused","text-sending","text-noanswer","text-sent",
			"text-optout-box","text-api-down","text-noview","text-nosend","text-templates","texts-thread","texts-pending","text-picture-window",
			"patient-comm-texts","patient-comm-nocontact-text","patient-comm-entry",
			//The box grows with the window (crm.md 14.14): the same windows larger.
			"text-typing-large","text-quiet-large","patient-comm-texts-large",
			//GRID-RESIZE (grid-column-resize.md): columns staff resized; with every column fitted, the horizontal scroll bar.
			"inbox-closed-resized","tab-all-resized" };

		[TestMethod]
		public void LayoutAudit_EveryState_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			RunSta(() => {
				foreach(string state in _arrayStates) {
					System.Windows.FrameworkElement frameworkElement=Create(state);
					listProblems.AddRange(Audit(frameworkElement).Select(x => state+": "+x));
				}
			});
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"CrmLayoutAudit.txt"),listProblems);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		///<summary>Draws one state (OPMS_CRM1_STATE) or every state, one after another, at 100% and 150%: crm-<state>-<100|150>.png.</summary>
		[TestMethod]
		public void Gallery_Crm_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_CRM1_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_CRM1_GALLERY names the folder for the CRM's pictures.");
			}
			Directory.CreateDirectory(folder!);
			string? stateOnly=Environment.GetEnvironmentVariable("OPMS_CRM1_STATE");
			RunSta(() => {
				if(!RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a "
						+"connected desktop.");
				}
				foreach(string state in _arrayStates.Where(x => string.IsNullOrEmpty(stateOnly) || x==stateOnly)) {
					foreach(float scale in new[] { 1f,1.5f }) {
						Render(Create(state),Path.Combine(folder!,"crm-"+state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>The how-to pictures (docs/how-to/use-the-crm.md), at 100%.</summary>
		[TestMethod]
		public void HowToScreenshots_Crm() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder!);
			RunSta(() => {
				if(!RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run it on a connected desktop.");
				}
				Render(Create("inbox"),Path.Combine(folder!,"howto-crm-inbox.png"),1f);
				Render(Create("tab-lead"),Path.Combine(folder!,"howto-crm-leads.png"),1f);
				Render(Create("contact-lead"),Path.Combine(folder!,"howto-crm-contact.png"),1f);
				Render(Create("addtoopms-matches"),Path.Combine(folder!,"howto-crm-add-to-open-pms.png"),1f);
				Render(Create("settings"),Path.Combine(folder!,"howto-crm-setup.png"),1f);//UI-ORG-1: Setup > CRM
				Render(Create("texts-thread"),Path.Combine(folder!,"howto-crm-text.png"),1f);//CRM-2: Text a contact
			});
		}

		#region The states
		///<summary>A clock fixed at the gallery's now (the inbox's wait).</summary>
		private sealed class FixedTimeProvider:TimeProvider {
			public override DateTimeOffset GetUtcNow() {
				return _now.ToUniversalTime();
			}
		}

		private static CrmUi CreateUi() {
			HashSet<string> hashSetAll=new HashSet<string>(ApiOperations.All.Select(x => x.OperationId));
			CrmPermissions crmPermissions=new CrmPermissions(hashSetAll,x => true);
			TimeZoneInfo timeZoneInfo=CommFormat.ResolveTimeZone("America/Los_Angeles",null);
			CrmSession crmSession=CrmSession.ForTests(crmPermissions,timeZoneInfo,7,() => throw new InvalidOperationException("The gallery reads nothing."));
			CrmUi crmUi=new CrmUi(crmSession);
			crmUi.IsPreview=true;
			crmUi.TimeProvider=new FixedTimeProvider();
			crmUi.ListUsers=new List<CrmUser> { new CrmUser(3,"alex"),new CrmUser(7,"jordan"),new CrmUser(9,"sam") };
			crmUi.FuncUserName=x => crmUi.ListUsers.FirstOrDefault(y => y.UserNum==x)?.Name??"";
			crmUi.FuncPatientName=x => x==501 ? "Robin Sample" : (x==601 ? "Casey Example" : "");
			crmUi.FuncNow=() => _now;
			crmUi.SetSettingsForPreview(Settings());
			//CRM-3c: OPMS_CRM1_CLICKTOCALL (off, ready, notregistered) draws the windows with this workstation's click to call in that state.
			string? clickToCallState=Environment.GetEnvironmentVariable("OPMS_CRM1_CLICKTOCALL");
			if(!string.IsNullOrEmpty(clickToCallState)) {
				crmUi.ClickToCallDialer=new GalleryClickToCallDialer(clickToCallState);
			}
			return crmUi;
		}

		///<summary>The communication settings as the OpenPMS API keeps them (the catalog's defaults and a practice's list of lead sources).</summary>
		private static CommPracticeSettings Settings() {
			return CommPracticeSettings.FromValues(SettingsSection().Values);
		}

		///<summary>API-SET-1: the communication part's section of the settings catalog, as Setup > CRM reads it.</summary>
		private static ApiSettingsSection SettingsSection() {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.SetValue("Comm","Comm.LeadSources",new System.Text.Json.Nodes.JsonArray("Website","A friend","Insurance directory","Sign out front"));
			return fakeSettingsApi.MakeSection("Comm");
		}

		private static CommContact Contact(long contactNum,string phone,string fName,string lName,string stage,long? assigned=null,
			params string[] arrayReasons)
		{
			return new CommContact {
				ContactNum=contactNum,
				Phone=phone,
				FName=fName=="" ? null : fName,
				LName=lName=="" ? null : lName,
				DisplayName=(fName+" "+lName).Trim()=="" ? CommFormat.FormatPhone(phone) : (fName+" "+lName).Trim(),
				Stage=stage,
				Category=stage=="Lead" ? "Prospect" : "Unreviewed",
				AssignedUserNum=assigned,
				DateTimeCreated=_now.AddDays(-6),
				DateTimeLastInbound=_now.AddHours(-contactNum),
				CreatedFrom="Call",
				OpenInboxReasons=arrayReasons.ToList(),
				IsOptedOut=false,
			};
		}

		///<summary>Contacts of every status; with the derived facts and the listed lead sources when hasFacts (a server of CRM-1b's specification).
		///</summary>
		private static List<CommContact> Contacts(bool hasFacts) {
			List<CommContact> listContacts=new List<CommContact> {
				Contact(1,"+15555550101","Alex","Sample","Lead",3,"MissedCall"),
				Contact(2,"+15555550102","","","New",null,"NewNumber"),
				Contact(3,"+15555550103","Riley","Sample","NewPatient",7),
				Contact(4,"+15555550104","Casey","Example","ExistingPatient"),
				Contact(5,"+15555550105","Morgan","Sample","Lost",9),
				Contact(6,"+15555550106","","","Spam"),
				Contact(7,"+15555550107","Example","Dental Lab","Business"),
			};
			listContacts[0].ReferralSource="A friend";
			listContacts[0].FollowUpAt=_now.AddHours(-2);
			listContacts[1].CallerName="JORDAN EXAMPLE";
			listContacts[2].PatNum=1234;
			listContacts[3].PatNum=601;
			listContacts[4].LostReason="Cost";
			if(hasFacts) {
				//The derived facts and the listed lead sources (crm.md 11.8, generated since API-PIN2), as a server with them answers.
				string[] arrayContacted={ "Tried","NotYet","Reached","Reached","Tried","NotYet","Reached" };
				string[] arrayBooking={ "None","None","Scheduled","FirstVisitDone","None","None","None" };
				string?[] arraySources={ "A friend","Website","Insurance directory","Website","Radio ad",null,null };
				DateTimeOffset dateTimeContacted=new DateTimeOffset(2026,11,28,15,30,0,TimeSpan.FromHours(-8));
				DateTimeOffset dateTimeApt=new DateTimeOffset(2026,12,3,9,0,0,TimeSpan.FromHours(-8));
				for(int i=0;i<listContacts.Count;i++) {
					listContacts[i].Contacted=new CommContactContacted { State=arrayContacted[i],DateTime=arrayContacted[i]=="NotYet" ? (DateTimeOffset?)null : dateTimeContacted };
					listContacts[i].Booking=new CommContactBooking { State=arrayBooking[i],AptDateTime=arrayBooking[i]=="None" ? (DateTimeOffset?)null : dateTimeApt };
					listContacts[i].ReferralSource=arraySources[i];
					listContacts[i].IsReferralSourceListed=arraySources[i]==null ? (bool?)null : Settings().LeadSources!.Contains(arraySources[i]!);
				}
			}
			return listContacts;
		}

		private static CommInboxItem Item(long inboxItemNum,long contactNum,string reason,DateTimeOffset dateTimeOpened) {
			return new CommInboxItem { InboxItemNum=inboxItemNum,ContactNum=contactNum,Reason=reason,IsOpen=true,DateTimeOpened=dateTimeOpened,
				DateTimeLastEvent=dateTimeOpened };
		}

		///<summary>Needs attention: a row under the first threshold, one amber, one red (Overdue), one waiting a day, one waiting only for a call's note,
		///and the contact for callers with no caller ID.</summary>
		private static List<CommInboxRow> InboxRows() {
			List<CommContact> listContacts=Contacts(true);
			CommContact commContactNoCallerId=new CommContact { ContactNum=99,Phone=null,IsNoCallerId=true,DisplayName="(no caller ID)",Stage="New",
				Category="Unreviewed",DateTimeCreated=_now.AddDays(-30) };
			return new List<CommInboxRow> {
				new CommInboxRow { Contact=listContacts[1],CallerName="JORDAN EXAMPLE",DateTimeWaitingSince=_now.AddMinutes(-5),LatestInboundSummary="Missed call, 0:12",
					Items=new List<CommInboxItem> { Item(21,2,"NewNumber",_now.AddMinutes(-5)),Item(22,2,"MissedCall",_now.AddMinutes(-5)) } },
				new CommInboxRow { Contact=listContacts[0],DateTimeWaitingSince=_now.AddMinutes(-25),LatestInboundSummary="Voicemail, 0:41: about a cleaning",
					Items=new List<CommInboxItem> { Item(23,1,"Voicemail",_now.AddMinutes(-25)) } },
				new CommInboxRow { Contact=listContacts[4],DateTimeWaitingSince=_now.AddMinutes(-130),LatestInboundSummary="Text: Is Saturday open?",
					Items=new List<CommInboxItem> { Item(24,5,"InboundText",_now.AddMinutes(-130)) } },
				new CommInboxRow { Contact=listContacts[3],DateTimeWaitingSince=_now.AddMinutes(-40),
					Items=new List<CommInboxItem> { Item(25,4,"CallNote",_now.AddMinutes(-40)) } },
				new CommInboxRow { Contact=commContactNoCallerId,DateTimeWaitingSince=_now.AddDays(-1),LatestInboundSummary="Hung up at the greeting",
					Items=new List<CommInboxItem> { Item(26,99,"RepeatHangup",_now.AddDays(-1)) } },
			};
		}

		///<summary>Recently closed: items closed on their own and by people.</summary>
		private static List<CommInboxRow> ClosedRows() {
			List<CommContact> listContacts=Contacts(true);
			CommInboxItem Closed(long inboxItemNum,long contactNum,string reason,string resolution,long? byUserNum,double hoursAgo,string? closedBy=null,
				string? note=null)
			{
				return new CommInboxItem { InboxItemNum=inboxItemNum,ContactNum=contactNum,Reason=reason,IsOpen=false,Resolution=resolution,
					ResolvedByUserNum=byUserNum,ClosedByResource=closedBy,ResolutionNote=note,DateTimeOpened=_now.AddHours(-hoursAgo-1),
					DateTimeLastEvent=_now.AddHours(-hoursAgo-1),DateTimeResolved=_now.AddHours(-hoursAgo) };
			}
			return new List<CommInboxRow> {
				new CommInboxRow { Contact=listContacts[0],Items=new List<CommInboxItem> {
					Closed(31,1,"MissedCall","Responded",null,1,"/comm/calls/42"),Closed(32,1,"NewNumber","Handled",3,26) } },
				new CommInboxRow { Contact=listContacts[2],Items=new List<CommInboxItem> { Closed(33,3,"Voicemail","Booked",null,3),
					Closed(37,3,"InboundText","Responded",null,2,"/comm/texts/77") } },
				new CommInboxRow { Contact=listContacts[4],Items=new List<CommInboxItem> { Closed(34,5,"InboundText","NotALead",7,5) } },
				new CommInboxRow { Contact=listContacts[6],Items=new List<CommInboxItem> { Closed(35,7,"MissedCall","Handled",9,8,null,"Left VM about the case") } },
				new CommInboxRow { Contact=listContacts[5],Items=new List<CommInboxItem> { Closed(36,6,"MissedCall","MarkedSpam",3,30) } },
			};
		}

		private static CommLiveCallList LiveCalls() {
			return new CommLiveCallList { IsEnabled=true,ServerDateTime=_now,Items=new List<CommLiveCall> {
				new CommLiveCall { CallNum=50,ContactNum=1,ContactName="Alex Sample",Phone="+15555550101",State="Answered",AnsweredByUserNum=7,
					DateTimeStart=_now.AddSeconds(-151) },
				new CommLiveCall { CallNum=51,Phone="+15555550111",CallerName="SAM EXAMPLE",State="Ringing",DateTimeStart=_now.AddSeconds(-9) } } };
		}

		private static List<CommTimelineEntry> Timeline() {
			return new List<CommTimelineEntry> {
				new CommTimelineEntry { Kind="Call",Resource="/comm/calls/12",Key=12,DateTime=_now.AddMinutes(-40),Direction="Inbound",
					Summary="Missed call, 0:12",Notes=new List<CommNote> { new CommNote { NoteNum=4,ContactNum=1,AuthorUserNum=3,RevisionCount=1,
					Body="Called back, left a message about a cleaning next week.",DateTimeCreated=_now.AddMinutes(-30) } } },
				new CommTimelineEntry { Kind="Voicemail",Resource="/comm/voicemails/3",Key=3,DateTime=_now.AddMinutes(-41),Direction="Inbound",
					Summary="Voicemail, 0:41" },
				new CommTimelineEntry { Kind="Text",Resource="/comm/texts/8",Key=8,DateTime=_now.AddHours(-20),Direction="Outbound",
					Summary="Thanks for calling! Reply with a good time for a call back.",UserNum=7 },
				new CommTimelineEntry { Kind="Change",Resource="/audit/88",DateTime=_now.AddDays(-1),UserNum=3,Summary="Sorted as lead by a user",
					Change=new CommTimelineChange { Action="Classified",From="New",To="Lead" } },
				new CommTimelineEntry { Kind="Change",Resource="/audit/89",DateTime=_now.AddDays(-1).AddMinutes(1),UserNum=3,Summary="Assigned",
					Change=new CommTimelineChange { Action="Assigned",AssigneeUserNum=3 } },
				new CommTimelineEntry { Kind="Note",Resource="/comm/notes/2",Key=2,DateTime=_now.AddDays(-2),UserNum=7,
					Summary="Asked about insurance; sent our list of plans." },
				new CommTimelineEntry { Kind="Call",Resource="/comm/calls/9",Key=9,DateTime=_now.AddDays(-3),Direction="Inbound",
					Summary="Answered, 3:12",UserNum=7,Notes=new List<CommNote> { new CommNote { NoteNum=5,ContactNum=1,AuthorUserNum=7,
					Body="Wants a cleaning; works days, prefers Saturdays.",DateTimeCreated=_now.AddDays(-3).AddMinutes(4) } } },
			};
		}

		private static CtrlCrm Module(CrmUi crmUi) {
			CtrlCrm ctrlCrm=new CtrlCrm { Width=1100,Height=620 };
			//Docs for 0.2: OPMS_CRM1_MODULE_SIZE (<width>x<height>, e.g. 1100x400) draws the module at another size, for the project site's picture.
			string? moduleSize=Environment.GetEnvironmentVariable("OPMS_CRM1_MODULE_SIZE");
			if(!string.IsNullOrEmpty(moduleSize)) {
				string[] arrayParts=moduleSize.Split('x');
				ctrlCrm.Width=double.Parse(arrayParts[0],System.Globalization.CultureInfo.InvariantCulture);
				ctrlCrm.Height=double.Parse(arrayParts[1],System.Globalization.CultureInfo.InvariantCulture);
			}
			ctrlCrm.Initialize(crmUi);
			ctrlCrm.SetInboxCount("4");
			return ctrlCrm;
		}

		private static System.Windows.FrameworkElement Create(string state) {
			if(state.EndsWith(SuffixResized,StringComparison.Ordinal)) {
				return CreateResized(state);//GRID-RESIZE: CrmWindowGallery.Resize.cs
			}
			if(state.EndsWith(SuffixLarge,StringComparison.Ordinal)) {
				return CreateLarge(state);//crm.md 14.14: CrmWindowGallery.TextBox.cs
			}
			if(IsTextState(state)) {
				return CreateTextState(state);//CRM-2: CrmWindowGallery.Texts.cs
			}
			if(state.StartsWith("module-unavailable-",StringComparison.Ordinal)) {
				//NO-API-QUESTION (no-api-question.md, section 2): what the module shows until the CRM is there, as the other modules.
				CtrlCrm ctrlCrmUnavailable=new CtrlCrm { Width=1100,Height=620 };
				ctrlCrmUnavailable.ShowLoadState(ScreenLoadState.Failed,state=="module-unavailable-not-served" ? CrmEntry.TextNotServed
					: CrmEntry.GetNoAnswerText(new ApiUnavailableException("getCapabilities","The OpenPMS API is not answering.")));
				if(state=="module-unavailable-checking") {
					ctrlCrmUnavailable.ShowLoadState(ScreenLoadState.Loading);//after a failure it says so at once
				}
				return ctrlCrmUnavailable;
			}
			CrmUi crmUi=CreateUi();
			if(state.StartsWith("inbox",StringComparison.Ordinal)) {
				CtrlCrm ctrlCrm=Module(crmUi);
				ctrlCrm.SelectTab(0);
				switch(state) {
					case "inbox-live":
						ctrlCrm.ShowLive(LiveCalls());
						break;
					case "inbox-live-stale":
						ctrlCrm.ShowLive(new CommLiveCallList { IsEnabled=true,IsStale=true,ServerDateTime=_now });
						break;
				}
				if(state=="inbox-closed" || state=="inbox-closed-empty") {
					ctrlCrm.ShowClosedView();
					ctrlCrm.ShowClosed(state=="inbox-closed" ? ClosedRows() : new List<CommInboxRow>(),_now,new Dictionary<long,CommCall> {
						{ 42,new CommCall { CallNum=42,Direction="Outbound",State="Ended",Outcome="OutboundUnanswered",Extension="104",Duration="00:00:31",
							DateTimeStart=_now.AddHours(-1) } } },
						//CRM-2 (14.7): the text that closed an item, read with getCommText.
						new Dictionary<long,CommText> { { 77,new CommText { TextNum=77,ContactNum=3,Direction="Outbound",Channel="Sms",Phone="+15555550103",
							Body="Yes, Saturday 9 is open.",State="Delivered",SentBy="Staff",SentByUserNum=7,DateTime=_now.AddHours(-2).AddMinutes(-3) } } });
					ctrlCrm.SelectClosedRow(0);
					return ctrlCrm;
				}
				ctrlCrm.ShowInbox(state=="inbox-empty" ? new List<CommInboxRow>() : InboxRows(),_now);
				switch(state) {
					case "inbox":
					case "inbox-live":
					case "inbox-live-stale":
						ctrlCrm.SelectInboxRow(1);
						break;
					case "inbox-box-handled":
						ctrlCrm.SelectInboxRow(1);
						ctrlCrm.OpenBox(CrmInboxBox.MarkHandled,null,"Left VM, will try again after 3");
						break;
					case "inbox-box-callnote":
						ctrlCrm.SelectInboxRow(3);
						ctrlCrm.OpenBox(CrmInboxBox.AddNote,null,"Asked to move Thursday's visit; moved to the 9th");
						break;
					case "inbox-box-notafit":
						ctrlCrm.SelectInboxRow(1);
						ctrlCrm.OpenBox(CrmInboxBox.NotAFit,null,"Looking for an office closer to work",lostReason:"TooFar");
						break;
				}
				return ctrlCrm;
			}
			if(state.StartsWith("tab-",StringComparison.Ordinal) || state.StartsWith("contacts-",StringComparison.Ordinal)) {
				CtrlCrm ctrlCrm=Module(crmUi);
				List<CommContact> listContacts=Contacts(state=="tab-all-facts" || state=="tab-lost");
				switch(state) {
					case "tab-lead":
						ctrlCrm.ShowContactTab(CrmContactTab.Lead,null,listContacts.Where(x => x.Stage=="Lead").Concat(new[] {
							Contact(11,"+15555550111","Sam","Example","Lead",null,"Voicemail"),Contact(12,"+15555550112","Taylor","Sample","Lead",7) }).ToList());
						break;
					case "tab-patient":
						ctrlCrm.ShowContactTab(CrmContactTab.Patient,null,listContacts.Where(x => x.Stage=="NewPatient" || x.Stage=="ExistingPatient").ToList());
						break;
					case "tab-lost":
						List<CommContact> listLost=listContacts.Where(x => x.Stage=="Lost").ToList();
						CommContact commContactLost=Contact(13,"+15555550113","Jamie","Example","Lost");
						commContactLost.LostReason="InNetworkOnly";
						listLost.Add(commContactLost);
						ctrlCrm.ShowContactTab(CrmContactTab.Lost,null,listLost);
						break;
					case "tab-spam":
						ctrlCrm.ShowContactTab(CrmContactTab.Spam,null,listContacts.Where(x => x.Stage=="Spam").ToList());
						break;
					case "tab-business":
						ctrlCrm.ShowContactTab(CrmContactTab.Business,null,listContacts.Where(x => x.Stage=="Business").ToList());
						break;
					case "tab-all":
						ctrlCrm.ShowContactTab(CrmContactTab.All,new CrmContactFilters { Status="",Sort="Name" },Contacts(false));
						break;
					case "tab-all-facts":
						ctrlCrm.ShowContactTab(CrmContactTab.All,new CrmContactFilters { Reached="Reached",Sort="Heard" },listContacts);
						break;
					case "contacts-empty":
						ctrlCrm.ShowContactTab(CrmContactTab.All,null,new List<CommContact>());
						break;
					case "contacts-nomatch":
						ctrlCrm.ShowContactTab(CrmContactTab.Lead,new CrmContactFilters { Search="(555) 555-0123" },new List<CommContact>());
						break;
				}
				return ctrlCrm;
			}
			switch(state) {
				case "calls": {
					CtrlCrm ctrlCrm=Module(crmUi);
					ctrlCrm.ShowCalls(new List<CommCall> {
						new CommCall { CallNum=12,ContactNum=1,Phone="+15555550101",Direction="Inbound",State="Ended",Outcome="RingHangup",
							DateTimeStart=_now.AddMinutes(-40),Duration="00:00:12",CallerName="ALEX SAMPLE" },
						new CommCall { CallNum=11,ContactNum=4,PatNum=601,Phone="+15555550104",Direction="Inbound",State="Ended",
							Outcome="AnsweredByStaff",DateTimeStart=_now.AddHours(-2),Duration="00:03:12",AnsweredByUserNum=7,HasRecording=true,CallerName="EXAMPLE FAMILY" },
						new CommCall { CallNum=10,ContactNum=3,Phone="+15555550103",Direction="Outbound",State="Ended",Outcome="OutboundAnswered",
							DateTimeStart=_now.AddHours(-3),Duration="00:01:45",AnsweredByUserNum=3 },
					},isAppend:false);
					ctrlCrm.SelectTab(7);
					return ctrlCrm;
				}
				case "voicemail": {
					CtrlCrm ctrlCrm=Module(crmUi);
					ctrlCrm.ShowVoicemails(new List<CommVoicemail> {
						new CommVoicemail { VoicemailNum=3,CallNum=13,ContactNum=1,Phone="+15555550101",Mailbox="Front desk",Duration="00:00:41",
							DateTimeLeft=_now.AddMinutes(-41),IsAvailable=true,Transcript="Hi, this is Alex, calling about a cleaning next week." },
						new CommVoicemail { VoicemailNum=2,CallNum=8,ContactNum=4,PatNum=601,Phone="+15555550104",Mailbox="Front desk",
							Duration="00:00:20",DateTimeLeft=_now.AddDays(-1),IsAvailable=false,HeardByUserNums=new List<long> { 7 } },
					},isAppend:false);
					ctrlCrm.SelectTab(8);
					return ctrlCrm;
				}
				case "sync":
				case "sync-down": {
					CtrlCrm ctrlCrm=Module(crmUi);
					GetCommStatusResponse getCommStatusResponse=new GetCommStatusResponse { ServerDateTime=_now };
					bool isDown=state=="sync-down";
					getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="CallHistory",State=isDown ? "Failing" : "Ok",
						DateTimeLastSuccess=isDown ? _now.AddMinutes(-25) : _now.AddMinutes(-1),ConsecutiveFailures=isDown ? 3 : 0,
						DateTimeLastError=isDown ? _now.AddMinutes(-2) : (DateTimeOffset?)null,LastError=isDown ? "The phone system did not answer." : null,StoredRecords=12480,UnparsedRecords=2 });
					getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="LiveCalls",State="Ok",DateTimeLastSuccess=_now.AddSeconds(-5) });
					getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="Texts",State="Ok",DateTimeLastSuccess=_now.AddMinutes(-1),StoredRecords=3310,
						DateTimeLastWarning=_now.AddHours(-3),LastWarning="One message had no sender number." });
					getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="Fax",State="Disabled" });
					getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="ChartMatching",State="Ok",DateTimeLastSuccess=_now.AddMinutes(-3) });
					getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="Inbox",State="Ok",DateTimeLastSuccess=_now.AddMinutes(-1) });
					ctrlCrm.ShowSync(getCommStatusResponse);
					if(isDown) {
						ctrlCrm.ShowBanner(CommFormat.StatusBannerText(getCommStatusResponse,crmUi.Session.TimeZone),isSyncProblem:true);
						ctrlCrm.SelectTab(0);
						ctrlCrm.ShowInbox(InboxRows(),_now);
					}
					else {
						ctrlCrm.SelectTab(9);
					}
					return ctrlCrm;
				}
			}
			if(state.StartsWith("contact-",StringComparison.Ordinal) && state!="contact-pick") {
				List<CommContact> listContacts=Contacts(true);
				CommContact commContact=listContacts[0];
				commContact.Email="alex.sample@example.com";
				commContact.City="Exampleville";
				commContact.State="WA";
				commContact.Zip="98101";
				commContact.OtherPhones=new List<string> { "+15555550109" };
				List<CommTimelineEntry> listEntries=Timeline();
				CommLiveCallList? commLiveCallList=null;
				switch(state) {
					case "contact-new":
						commContact=listContacts[1];
						commContact.OpenInboxReasons=new List<string> { "NewNumber","MissedCall" };
						listEntries=listEntries.Take(2).ToList();
						listEntries[0].Notes=null;
						break;
					case "contact-lost":
						commContact=listContacts[4];
						break;
					case "contact-patient-new":
						commContact=listContacts[2];
						commContact.LinkedHow="AutoBooked";
						commContact.PatientName="Riley Sample";
						break;
					case "contact-patient-matched":
						commContact=listContacts[3];
						commContact.LinkedHow="AutoMatched";
						commContact.FName=null;
						commContact.LName=null;
						commContact.PatientName="Casey Example";
						commContact.DisplayName="Casey Example";
						break;
					case "contact-nocallerid":
						commContact=new CommContact { ContactNum=99,Phone=null,IsNoCallerId=true,DisplayName="(no caller ID)",Stage="New",
							Category="Unreviewed",DateTimeCreated=_now.AddDays(-30),IsOptedOut=null,OpenInboxReasons=new List<string> { "RepeatHangup" } };
						listEntries=new List<CommTimelineEntry> {
							new CommTimelineEntry { Kind="Call",Resource="/comm/calls/30",Key=30,DateTime=_now.AddMinutes(-15),Direction="Inbound",Summary="Hung up at the greeting" },
							new CommTimelineEntry { Kind="Call",Resource="/comm/calls/29",Key=29,DateTime=_now.AddDays(-1),Direction="Inbound",Summary="Missed call, 0:20" },
						};
						break;
					case "contact-oncall":
						commLiveCallList=LiveCalls();
						break;
					case "contact-needsnote":
						commContact.OpenInboxReasons=new List<string> { "CallNote" };
						listEntries.Insert(0,new CommTimelineEntry { Kind="Call",Resource="/comm/calls/14",Key=14,DateTime=_now.AddMinutes(-18),Direction="Inbound",
							Summary="Answered, 4:05",UserNum=7 });
						break;
					case "contact-stop":
						commContact.IsOptedOut=true;
						break;
					case "contact-history-empty":
						commContact=listContacts[1];
						listEntries=new List<CommTimelineEntry>();
						break;
					case "contact-api-down":
						crmUi.Session.ApplyRefresh(false,null);
						break;
				}
				FrmCrmContact frmCrmContact=new FrmCrmContact(crmUi,commContact.ContactNum,new CommVersioned<CommContact>(commContact,"\"c1-v1\""),listEntries);
				RaiseLoad(frmCrmContact);
				if(commLiveCallList!=null) {
					frmCrmContact.ShowLive(commLiveCallList);
				}
				if(state=="contact-note-edit") {
					frmCrmContact.SelectHistoryRow(1);
					frmCrmContact.OpenBox(CrmHistoryBox.EditNote,listEntries[0],4,"\"n4-v2\"","Called back, left a message about a cleaning next week; will try Friday.");
				}
				if(state=="contact-nocallerid") {
					frmCrmContact.SelectHistoryRow(0);
					frmCrmContact.OpenBox(CrmHistoryBox.GotNumber,listEntries[0],0,"","(555) 555-0131");
				}
				return frmCrmContact;
			}
			switch(state) {
				case "addtoopms-matches":
				case "addtoopms-none":
				case "addtoopms-missing-name": {
					CommContact commContact=Contacts(true)[0];
					commContact.Email="alex.sample@example.com";
					commContact.Birthdate=new DateOnly(1988,4,2);
					commContact.Gender="Female";
					commContact.Address="100 Example St";
					commContact.City="Exampleville";
					commContact.State="WA";
					commContact.Zip="98101";
					if(state=="addtoopms-missing-name") {
						commContact=Contacts(true)[1];
					}
					FrmCrmPatientMatch frmCrmPatientMatch=new FrmCrmPatientMatch(crmUi,commContact,"\"c1-v1\"",isReadOnLoad:false);
					RaiseLoad(frmCrmPatientMatch);
					frmCrmPatientMatch.FillGrid(state!="addtoopms-matches" ? new List<CommPatientCandidate>() : new List<CommPatientCandidate> {
						new CommPatientCandidate { PatNum=501,Name="Alex Sample",Birthdate=new DateOnly(1988,4,2),PatStatus="Inactive",Guarantor=501,
							MatchedOn=new List<string> { "Name","Phone" } },
						new CommPatientCandidate { PatNum=502,Name="Alexandra Sample",Birthdate=new DateOnly(1961,9,14),PatStatus="Patient",Guarantor=500,
							MatchedOn=new List<string> { "Phone","Email" } },
					});
					return frmCrmPatientMatch;
				}
				case "patient-comm":
				case "patient-comm-none": {
					List<CommContact> listContacts=state=="patient-comm" ? new List<CommContact> { Contacts(false)[3] } : new List<CommContact>();
					FrmCrmPatientComm frmCrmPatientComm=new FrmCrmPatientComm(crmUi,601,"Casey Example",listContacts,
						state=="patient-comm" ? Timeline() : new List<CommTimelineEntry>());
					RaiseLoad(frmCrmPatientComm);
					return frmCrmPatientComm;
				}
				case "note-versions": {
					FrmCrmNoteVersions frmCrmNoteVersions=new FrmCrmNoteVersions(crmUi,4,isReadOnLoad:false);
					RaiseLoad(frmCrmNoteVersions);
					frmCrmNoteVersions.FillHistory(new List<CommNoteRevision> {
						new CommNoteRevision { NoteNum=4,Body="Called back.",DateTimeReplaced=_now.AddMinutes(-20),ReplacedByUserNum=3 },
						new CommNoteRevision { NoteNum=4,Body="Called back, no answer.",DateTimeReplaced=_now.AddMinutes(-26),ReplacedByUserNum=3 },
					});
					return frmCrmNoteVersions;
				}
				case "add-number": {
					FrmCrmAddContact frmCrmAddContact=new FrmCrmAddContact(crmUi);
					RaiseLoad(frmCrmAddContact);
					return frmCrmAddContact;
				}
				case "contact-pick": {
					FrmCrmContactPick frmCrmContactPick=new FrmCrmContactPick(crmUi,Contacts(false)[0]);
					RaiseLoad(frmCrmContactPick);
					frmCrmContactPick.SetSearch("Sample");
					frmCrmContactPick.FillGrid(Contacts(false).Where(x => x.LName=="Sample").ToList());
					return frmCrmContactPick;
				}
				case "settings":
				case "settings-api-down":
				case "practice-settings-sources": {
					ApiSettingsWindowData apiSettingsWindowData=new ApiSettingsWindowData { Address="api.example.com",FuncIsAuthorized=x => true };
					ApiSettingsSection apiSettingsSection=SettingsSection();
					if(state=="settings" || state=="settings-api-down") {
						//UI-ORG-1 (ui-organization.md #13): Setup > CRM holds the refresh settings and the Communication settings the API keeps; API-SET-1 draws
						//them from the settings catalog.
						if(state=="settings-api-down") {
							apiSettingsSection=ApiSettingsSection.NotServed("Comm","The OpenPMS API at api.example.com is not answering.");
						}
						FrmCrmSettings frmCrmSettings=new FrmCrmSettings(60,10,(x,y) => false,apiSettingsWindowData,apiSettingsSection);
						RaiseLoad(frmCrmSettings);
						return frmCrmSettings;
					}
					ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection,ApiSettingReferences.None);
					FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(apiSettingsEditor,apiSettingsEditor.GetRow("Comm.LeadSources"));
					RaiseLoad(frmApiSettingEdit);
					return frmApiSettingEdit;
				}
			}
			throw new ArgumentException("No such state: "+state);
		}
		#endregion The states

		#region Drawing and auditing
		private static void RunSta(Action action) {
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if(exception is AssertInconclusiveException || exception is AssertFailedException) {
				throw exception;
			}
			if(exception!=null) {
				throw new AssertFailedException("The window could not be laid out: "+exception,exception);
			}
		}

		///<summary>Raises the Frm's Load as FrmODBase's frame raises it when the window opens.</summary>
		private static void RaiseLoad(System.Windows.FrameworkElement frm) {
			for(Type? type=frm.GetType();type!=null;type=type.BaseType) {
				FieldInfo? fieldInfo=type.GetField("Load",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
				if(fieldInfo!=null) {
					((EventHandler?)fieldInfo.GetValue(frm))?.Invoke(frm,EventArgs.Empty);
					return;
				}
			}
			throw new AssertFailedException("No Load event on the Frm.");
		}

		private static void LayOut(System.Windows.FrameworkElement frm) {
			for(int i=0;i<3;i++) {
				frm.Measure(new System.Windows.Size(frm.Width,frm.Height));
				frm.Arrange(new System.Windows.Rect(0,0,frm.Width,frm.Height));
				frm.UpdateLayout();
			}
		}

		///<summary>The audit of every Panel in the element's visual tree: its named children shown are inside it and do not overlap each other, and no
		///label's or button's text is cut.</summary>
		private static List<string> Audit(System.Windows.FrameworkElement frameworkElement) {
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("AuditCrm",
				(int)Math.Ceiling(frameworkElement.Width),(int)Math.Ceiling(frameworkElement.Height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			List<string> listProblems=new List<string>();
			try {
				hwndSource.RootVisual=frameworkElement;
				LayOut(frameworkElement);
				foreach(System.Windows.Controls.Panel panel in Descendants(frameworkElement).OfType<System.Windows.Controls.Panel>()) {
					//Only the window's own controls (its XAML's names): the parts inside a control's template have names of their own, in another
					//namescope, and are the control's business.
					List<System.Windows.FrameworkElement> listElements=panel.Children.OfType<System.Windows.FrameworkElement>()
						.Where(x => x.Visibility==System.Windows.Visibility.Visible && x.Name!="" && x.ActualWidth>0
							&& ReferenceEquals(frameworkElement.FindName(x.Name),x)
							&& x.Name!="borderNotice"//it stands over the list on purpose, as ScreenNoticePanel in the other modules
							//A tab's header is placed by the tab control itself (the selected one 2 px larger, over its neighbours), not by the window.
							&& !(x is System.Windows.Controls.TabItem))
						.ToList();
					if(listElements.Count==0) {
						continue;
					}
					Dictionary<string,System.Windows.Rect> dictRects=new Dictionary<string,System.Windows.Rect>();
					foreach(System.Windows.FrameworkElement element in listElements) {
						System.Windows.Point point=element.TranslatePoint(new System.Windows.Point(0,0),panel);
						System.Windows.Rect rect=new System.Windows.Rect(point,new System.Windows.Size(element.ActualWidth,element.ActualHeight));
						dictRects[element.Name]=rect;
						if(rect.Left<-0.5 || rect.Top<-0.5 || rect.Right>panel.ActualWidth+0.5 || rect.Bottom>panel.ActualHeight+0.5) {
							listProblems.Add(element.Name+" is outside its container ("+rect+" in "+panel.ActualWidth+" x "+panel.ActualHeight+").");
						}
					}
					List<string> listNames=dictRects.Keys.ToList();
					for(int i=0;i<listNames.Count;i++) {
						for(int j=i+1;j<listNames.Count;j++) {
							System.Windows.Rect rectIntersect=System.Windows.Rect.Intersect(dictRects[listNames[i]],dictRects[listNames[j]]);
							if(!rectIntersect.IsEmpty && rectIntersect.Width>0.5 && rectIntersect.Height>0.5) {
								string? onStrip=GetOnTabStrip(frameworkElement,panel,listNames[i],listNames[j]);
								if(onStrip==null) {
									listProblems.Add(listNames[i]+" overlaps "+listNames[j]+".");
								}
								else if(onStrip!="") {
									listProblems.Add(onStrip);
								}
							}
						}
					}
					foreach(System.Windows.FrameworkElement element in listElements.Where(x => x is WpfControls.UI.Label || x is WpfControls.UI.Button)) {
						listProblems.AddRange(CheckText(element));
					}
				}
				listProblems.AddRange(WpfGalleryKit.LoneToolbarButtons(frameworkElement));//TOOLBAR-ROWS: no button alone on a row above content
			}
			finally {
				hwndSource.RootVisual=null;
				hwndSource.Dispose();
			}
			return listProblems;
		}

		///<summary>TOOLBAR-ROWS (docs/specs/toolbar-rows.md): the module's Refresh is drawn on the tab strip, at its right end. For a pair of which one is
		///a tab control and the other lies on its strip (above its page): "" when the tab headers keep clear of the control, the problem when they run
		///under it. null for any other pair (an overlap).</summary>
		private static string? GetOnTabStrip(System.Windows.FrameworkElement root,System.Windows.Controls.Panel panel,string name1,string name2) {
			System.Windows.Controls.TabControl? tabControl=root.FindName(name1) as System.Windows.Controls.TabControl;
			string nameOther=name2;
			if(tabControl==null) {
				tabControl=root.FindName(name2) as System.Windows.Controls.TabControl;
				nameOther=name1;
			}
			if(tabControl==null || !(root.FindName(nameOther) is System.Windows.FrameworkElement elementOther)) {
				return null;
			}
			if(!(tabControl.Template.FindName("contentPanel",tabControl) is System.Windows.FrameworkElement contentPanel)
				|| !(tabControl.Template.FindName("headerPanel",tabControl) is System.Windows.FrameworkElement headerPanel))
			{
				return null;
			}
			System.Windows.Rect rectOther=new System.Windows.Rect(elementOther.TranslatePoint(new System.Windows.Point(0,0),panel),
				new System.Windows.Size(elementOther.ActualWidth,elementOther.ActualHeight));
			double yContent=contentPanel.TranslatePoint(new System.Windows.Point(0,0),panel).Y;
			if(rectOther.Bottom>yContent+0.5) {
				return null;//on the page: an overlap
			}
			foreach(System.Windows.Controls.TabItem tabItem in tabControl.Items.OfType<System.Windows.Controls.TabItem>().Where(x => x.IsVisible && x.ActualWidth>0)) {
				System.Windows.Rect rectHeader=new System.Windows.Rect(tabItem.TranslatePoint(new System.Windows.Point(0,0),panel),
					new System.Windows.Size(tabItem.ActualWidth,tabItem.ActualHeight));
				System.Windows.Rect rectIntersect=System.Windows.Rect.Intersect(rectHeader,rectOther);
				if(!rectIntersect.IsEmpty && rectIntersect.Width>0.5 && rectIntersect.Height>0.5) {
					return "The tab header "+tabItem.Header+" runs under "+nameOther+".";
				}
			}
			System.Windows.Rect rectStrip=new System.Windows.Rect(headerPanel.TranslatePoint(new System.Windows.Point(0,0),panel),
				new System.Windows.Size(headerPanel.ActualWidth,headerPanel.ActualHeight));
			if(rectStrip.Right>rectOther.Left+0.5) {
				return "The tab headers' panel ("+rectStrip+") reaches under "+nameOther+" ("+rectOther+").";
			}
			return "";
		}

		private static IEnumerable<string> CheckText(System.Windows.FrameworkElement element) {
			foreach(System.Windows.Controls.TextBlock textBlock in Descendants(element).OfType<System.Windows.Controls.TextBlock>()) {
				if(string.IsNullOrEmpty(textBlock.Text)) {
					continue;
				}
				double widthAvailable=Math.Max(1,element.ActualWidth-textBlock.Margin.Left-textBlock.Margin.Right-textBlock.Padding.Left
					-textBlock.Padding.Right);
				System.Windows.Controls.TextBlock textBlockMeasured=new System.Windows.Controls.TextBlock {
					Text=textBlock.Text,
					FontFamily=textBlock.FontFamily,
					FontSize=textBlock.FontSize,
					FontWeight=textBlock.FontWeight,
					TextWrapping=textBlock.TextWrapping,
				};
				textBlockMeasured.Measure(new System.Windows.Size(textBlock.TextWrapping==System.Windows.TextWrapping.NoWrap ? double.PositiveInfinity
					: widthAvailable,double.PositiveInfinity));
				System.Windows.Size sizeNeeded=textBlockMeasured.DesiredSize;
				if(sizeNeeded.Height>element.ActualHeight+0.5 || (textBlock.TextWrapping==System.Windows.TextWrapping.NoWrap
					&& sizeNeeded.Width>widthAvailable+0.5))
				{
					yield return element.Name+" cuts its text ("+Math.Ceiling(sizeNeeded.Width)+" x "+Math.Ceiling(sizeNeeded.Height)+" needed, "
						+element.ActualWidth+" x "+element.ActualHeight+" there): "+textBlock.Text;
				}
			}
		}

		private static IEnumerable<System.Windows.DependencyObject> Descendants(System.Windows.DependencyObject parent) {
			int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
			for(int i=0;i<count;i++) {
				System.Windows.DependencyObject child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
				yield return child;
				foreach(System.Windows.DependencyObject descendant in Descendants(child)) {
					yield return descendant;
				}
			}
		}

		private static bool RendersWpf() {
			return WpfGalleryKit.RendersWpf();//also on a computer whose desktop is disconnected
		}

		private static void Render(System.Windows.FrameworkElement frm,string path,float scale) {
			double width=frm.Width;
			double height=frm.Height;
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("GalleryCrm",
				(int)Math.Ceiling(width),(int)Math.Ceiling(height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frm;
				LayOut(frm);
				//The grids size their dynamic columns on a 150 ms timer after their size changes: let it run, as it does on screen, then lay out again.
				System.Windows.Threading.DispatcherFrame dispatcherFrame=new System.Windows.Threading.DispatcherFrame();
				System.Windows.Threading.DispatcherTimer dispatcherTimer=new System.Windows.Threading.DispatcherTimer {
					Interval=TimeSpan.FromMilliseconds(400) };
				dispatcherTimer.Tick+=(sender,e) => {
					dispatcherTimer.Stop();
					dispatcherFrame.Continue=false;
				};
				dispatcherTimer.Start();
				System.Windows.Threading.Dispatcher.PushFrame(dispatcherFrame);
				LayOut(frm);
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(width*scale),
					(int)Math.Ceiling(height*scale),96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(UiThemeBrushes.Surface,null,new System.Windows.Rect(0,0,width,height));
				}
				renderTargetBitmap.Render(drawingVisual);
				renderTargetBitmap.Render(frm);
				System.Windows.Media.Imaging.PngBitmapEncoder pngBitmapEncoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
				pngBitmapEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(renderTargetBitmap));
				using(FileStream fileStream=File.Create(path)) {
					pngBitmapEncoder.Save(fileStream);
				}
			}
			finally {
				hwndSource.RootVisual=null;
				hwndSource.Dispose();
			}
		}

		///<summary>The theme's window colour for the picture's background (no colour literal).</summary>
		private static class UiThemeBrushes {
			public static System.Windows.Media.Brush Surface => CodeBase.UiTheme.GetBrushWpf(CodeBase.EnumUiColor.Surface);
		}
		#endregion Drawing and auditing
	}
}
