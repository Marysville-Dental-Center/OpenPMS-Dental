// CRM-1: the gallery and the layout audit of the CRM's module and windows (docs/specs/crm.md, sections 11.2 and 11.7): each in its states with
// fictional values, built without a server. The layout audit runs everywhere: in each state, every named control shown is inside its container,
// no two siblings overlap, and no label's or button's text is cut. The gallery draws them off screen (a hidden HwndSource, RenderTargetBitmap) at
// 100% and 150%; opt-in (OPMS_CRM1_GALLERY names the folder; OPMS_UI_DOC_SCREENSHOTS the how-to pictures) and inconclusive where WPF draws nothing
// (a disconnected or locked desktop). As API-0's ApiSetupWindowGallery. Fictional people, 555-01xx numbers, example.com addresses.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CrmWindowGallery {
		private static readonly DateTimeOffset _now=new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.FromHours(-8));
		///<summary>Every state drawn and audited: the module's four tabs (and its contacts with the derived facts), the contact window (a lead, a
		///linked patient, the contact for callers with no caller ID), the patient matches, the patient's Communication window (with contacts and with
		///none), a note (new, and edited with its history), the inbox actions, Add contact, the merge picker and Setup > CRM.</summary>
		private static readonly string[] _arrayStates={ "module-contacts","module-contacts-facts","module-inbox","module-calls","module-voicemail",
			"contact-lead","contact-patient","contact-nocallerid","patient-match","patient-comm","patient-comm-none","note-new","note-edit",
			"inbox-handled","inbox-notafit","inbox-put","add-contact","contact-pick","settings" };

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
				Render(Create("module-inbox"),Path.Combine(folder!,"howto-crm-inbox.png"),1f);
				Render(Create("contact-lead"),Path.Combine(folder!,"howto-crm-contact.png"),1f);
				Render(Create("patient-match"),Path.Combine(folder!,"howto-crm-make-patient.png"),1f);
			});
		}

		#region The states
		private static CrmUi CreateUi() {
			HashSet<string> hashSetAll=new HashSet<string>(ApiOperations.All.Select(x => x.OperationId));
			CrmPermissions crmPermissions=new CrmPermissions(hashSetAll,x => true);
			TimeZoneInfo timeZoneInfo=CommFormat.ResolveTimeZone("America/Los_Angeles",null);
			CrmSession crmSession=CrmSession.ForTests(crmPermissions,timeZoneInfo,7,() => throw new InvalidOperationException("The gallery reads nothing."));
			CrmUi crmUi=new CrmUi(crmSession);
			crmUi.ListUsers=new List<CrmUser> { new CrmUser(3,"alex"),new CrmUser(7,"jordan"),new CrmUser(9,"sam") };
			crmUi.FuncUserName=x => crmUi.ListUsers.FirstOrDefault(y => y.UserNum==x)?.Name??"";
			crmUi.FuncPatientName=x => x==501 ? "Robin Sample" : (x==601 ? "Casey Example" : "");
			crmUi.FuncNow=() => _now;
			return crmUi;
		}

		private static CommContact Contact(long contactNum,string phone,string fName,string lName,string stage,long? assigned=null,
			params string[] arrayReasons)
		{
			return new CommContact {
				ContactNum=contactNum,
				Phone=phone,
				FName=fName,
				LName=lName,
				DisplayName=(fName+" "+lName).Trim(),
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

		private static List<CommContact> Contacts(bool hasFacts) {
			List<CommContact> listContacts=new List<CommContact> {
				Contact(1,"+15555550101","Alex","Sample","Lead",3,"MissedCall"),
				Contact(2,"+15555550102","Jordan","Example","New",null,"NewNumber"),
				Contact(3,"+15555550103","Riley","Sample","NewPatient",7),
				Contact(4,"+15555550104","Casey","Example","ExistingPatient"),
				Contact(5,"+15555550105","Morgan","Sample","Lost",9),
				Contact(6,"+15555550106","","","Spam"),
			};
			listContacts[0].ReferralSource="A friend";
			listContacts[0].FollowUpAt=_now.AddDays(1);
			listContacts[5].DisplayName="(555) 555-0106";
			if(hasFacts) {
				//The derived facts and the listed lead sources (crm.md 11.8, generated since API-PIN2), as a server with them answers.
				string[] arrayContacted={ "Tried","NotYet","Reached","Reached","Tried","NotYet" };
				string[] arrayBooking={ "None","None","Scheduled","FirstVisitDone","None","None" };
				DateTimeOffset dateTimeContacted=new DateTimeOffset(2026,11,28,15,30,0,TimeSpan.FromHours(-8));
				DateTimeOffset dateTimeApt=new DateTimeOffset(2026,12,3,9,0,0,TimeSpan.FromHours(-8));
				for(int i=0;i<listContacts.Count;i++) {
					listContacts[i].Contacted=new CommContactContacted { State=arrayContacted[i],DateTime=dateTimeContacted };
					listContacts[i].Booking=new CommContactBooking { State=arrayBooking[i],AptDateTime=dateTimeApt };
					listContacts[i].ReferralSource=i%2==0 ? "Website" : "Referral";
					listContacts[i].IsReferralSourceListed=true;
				}
			}
			return listContacts;
		}

		private static List<CommTimelineEntry> Timeline() {
			return new List<CommTimelineEntry> {
				new CommTimelineEntry { Kind="Call",Resource="/comm/calls/12",Key=12,DateTime=_now.AddMinutes(-40),Direction="Inbound",
					Summary="Missed call, 0:12",Notes=new List<CommNote> { new CommNote { NoteNum=4,ContactNum=1,AuthorUserNum=3,
					Body="Called back, left a message about a cleaning next week.",DateTimeCreated=_now.AddMinutes(-30) } } },
				new CommTimelineEntry { Kind="Voicemail",Resource="/comm/voicemails/3",Key=3,DateTime=_now.AddMinutes(-41),Direction="Inbound",
					Summary="Voicemail, 0:41" },
				new CommTimelineEntry { Kind="Change",Resource="/audit/88",DateTime=_now.AddDays(-1),UserNum=3,Summary="Sorted as lead by a user",
					Change=new CommTimelineChange { Action="Classified",From="New",To="Lead" } },
				new CommTimelineEntry { Kind="Change",Resource="/audit/89",DateTime=_now.AddDays(-1).AddMinutes(1),UserNum=3,Summary="Assigned",
					Change=new CommTimelineChange { Action="Assigned",AssigneeUserNum=3 } },
				new CommTimelineEntry { Kind="Note",Resource="/comm/notes/2",Key=2,DateTime=_now.AddDays(-2),UserNum=7,
					Summary="Asked about insurance; sent our list of plans." },
				new CommTimelineEntry { Kind="Call",Resource="/comm/calls/9",Key=9,DateTime=_now.AddDays(-3),Direction="Inbound",
					Summary="Answered, 3:12",UserNum=7 },
			};
		}

		private static System.Windows.FrameworkElement Create(string state) {
			CrmUi crmUi=CreateUi();
			switch(state) {
				case "module-contacts":
				case "module-contacts-facts":
				case "module-inbox":
				case "module-calls":
				case "module-voicemail": {
					CtrlCrm ctrlCrm=new CtrlCrm { Width=1100,Height=620 };
					ctrlCrm.Initialize(crmUi);
					if(state.StartsWith("module-contacts",StringComparison.Ordinal)) {
						ctrlCrm.ShowContacts(Contacts(state=="module-contacts-facts"),isAppend:false);
						ctrlCrm.SelectTab(0);
					}
					if(state=="module-inbox") {
						List<CommContact> listContacts=Contacts(false);
						List<CommInboxRow> listRows=new List<CommInboxRow> {
							new CommInboxRow { Contact=listContacts[0],DateTimeWaitingSince=_now.AddHours(-2),LatestInboundSummary="Missed call",
								Items=new List<CommInboxItem> { new CommInboxItem { InboxItemNum=21,ContactNum=1,Reason="MissedCall",IsOpen=true,
								DateTimeOpened=_now.AddHours(-2),DateTimeLastEvent=_now.AddHours(-2) } } },
							new CommInboxRow { Contact=listContacts[1],DateTimeWaitingSince=_now.AddHours(-5),LatestInboundSummary="Voicemail",
								IsOnCallNow=true,Items=new List<CommInboxItem> {
								new CommInboxItem { InboxItemNum=22,ContactNum=2,Reason="NewNumber",IsOpen=true,DateTimeOpened=_now.AddHours(-5),
									DateTimeLastEvent=_now.AddHours(-5) },
								new CommInboxItem { InboxItemNum=23,ContactNum=2,Reason="Voicemail",IsOpen=true,DateTimeOpened=_now.AddHours(-5),
									DateTimeLastEvent=_now.AddHours(-4) } } },
							new CommInboxRow { Contact=listContacts[4],DateTimeWaitingSince=_now.AddDays(-1),LatestInboundSummary="Answered by the service",
								Items=new List<CommInboxItem> { new CommInboxItem { InboxItemNum=24,ContactNum=5,Reason="FollowUpDue",IsOpen=true,
								DateTimeOpened=_now.AddDays(-1),DateTimeLastEvent=_now.AddDays(-1) } } },
						};
						ctrlCrm.ShowInbox(listRows,_now);
						ctrlCrm.ShowBanner("The phone system's call history has not been read since "+CommFormat.DateTimeText(_now.AddMinutes(-25),
							crmUi.Session.TimeZone)+": the inbox may be missing calls.");
						ctrlCrm.SelectTab(1);
					}
					if(state=="module-calls") {
						ctrlCrm.ShowCalls(new List<CommCall> {
							new CommCall { CallNum=12,ContactNum=1,Phone="+15555550101",Direction="Inbound",State="Ended",Outcome="RingHangup",
								DateTimeStart=_now.AddMinutes(-40),Duration="00:00:12",CallerName="ALEX SAMPLE" },
							new CommCall { CallNum=11,ContactNum=4,PatNum=601,Phone="+15555550104",Direction="Inbound",State="Ended",
								Outcome="AnsweredByStaff",DateTimeStart=_now.AddHours(-2),Duration="00:03:12",AnsweredByUserNum=7,HasRecording=true },
							new CommCall { CallNum=10,ContactNum=3,Phone="+15555550103",Direction="Outbound",State="Ended",Outcome="OutboundAnswered",
								DateTimeStart=_now.AddHours(-3),Duration="00:01:45",AnsweredByUserNum=3 },
						},isAppend:false);
						ctrlCrm.SelectTab(2);
					}
					if(state=="module-voicemail") {
						ctrlCrm.ShowVoicemails(new List<CommVoicemail> {
							new CommVoicemail { VoicemailNum=3,CallNum=13,ContactNum=1,Phone="+15555550101",Mailbox="Front desk",Duration="00:00:41",
								DateTimeLeft=_now.AddMinutes(-41),IsAvailable=true,Transcript="Hi, this is Alex, calling about a cleaning next week." },
							new CommVoicemail { VoicemailNum=2,CallNum=8,ContactNum=4,PatNum=601,Phone="+15555550104",Mailbox="Front desk",
								Duration="00:00:20",DateTimeLeft=_now.AddDays(-1),IsAvailable=false,HeardByUserNums=new List<long> { 7 } },
						},isAppend:false);
						ctrlCrm.SelectTab(3);
					}
					return ctrlCrm;
				}
				case "contact-lead":
				case "contact-patient":
				case "contact-nocallerid": {
					CommContact commContact=Contacts(false)[0];
					commContact.Email="alex.sample@example.com";
					commContact.City="Exampleville";
					commContact.State="WA";
					commContact.Zip="98101";
					commContact.OtherPhones=new List<string> { "+15555550109" };
					if(state=="contact-patient") {
						commContact=Contacts(false)[3];
						commContact.PatNum=601;
						commContact.PatientName="Casey Example";
						commContact.LinkedHow="AutoMatched";
					}
					if(state=="contact-nocallerid") {
						commContact=new CommContact { ContactNum=99,Phone=null,IsNoCallerId=true,DisplayName="(no caller ID)",Stage="New",
							Category="Unreviewed",DateTimeCreated=_now.AddDays(-30),IsOptedOut=null };
					}
					FrmCrmContact frmCrmContact=new FrmCrmContact(crmUi,commContact.ContactNum,new CommVersioned<CommContact>(commContact,"\"c1-v1\""),
						Timeline());
					RaiseLoad(frmCrmContact);
					return frmCrmContact;
				}
				case "patient-match": {
					FrmCrmPatientMatch frmCrmPatientMatch=new FrmCrmPatientMatch(crmUi,Contacts(false)[0],"\"c1-v1\"",isMakeFirst:true,isReadOnLoad:false);
					RaiseLoad(frmCrmPatientMatch);
					frmCrmPatientMatch.FillGrid(new List<CommPatientCandidate> {
						new CommPatientCandidate { PatNum=501,Name="Alex Sample",Birthdate=new DateOnly(1988,4,2),PatStatus="Inactive",Guarantor=501,
							MatchedOn=new List<string> { "Name","Phone" } },
						new CommPatientCandidate { PatNum=502,Name="Alexandra Sample",Birthdate=new DateOnly(1961,9,14),PatStatus="Patient",Guarantor=500,
							MatchedOn=new List<string> { "Phone" } },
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
				case "note-new": {
					FrmCrmNoteEdit frmCrmNoteEdit=new FrmCrmNoteEdit(crmUi,1,0);
					RaiseLoad(frmCrmNoteEdit);
					frmCrmNoteEdit.ShowBody("Asked about a cleaning next week; will call back Friday.");
					return frmCrmNoteEdit;
				}
				case "note-edit": {
					FrmCrmNoteEdit frmCrmNoteEdit=new FrmCrmNoteEdit(crmUi,1,4,null,isReadOnLoad:false);
					RaiseLoad(frmCrmNoteEdit);
					frmCrmNoteEdit.ShowBody("Called back, left a message about a cleaning next week.");
					frmCrmNoteEdit.FillHistory(new List<CommNoteRevision> {
						new CommNoteRevision { NoteNum=4,Body="Called back.",DateTimeReplaced=_now.AddMinutes(-20),ReplacedByUserNum=3 },
					});
					return frmCrmNoteEdit;
				}
				case "inbox-handled":
				case "inbox-notafit":
				case "inbox-put": {
					CrmInboxActionKind crmInboxActionKind=state=="inbox-handled" ? CrmInboxActionKind.Handled
						: (state=="inbox-notafit" ? CrmInboxActionKind.NotAFit : CrmInboxActionKind.PutInInbox);
					FrmCrmInboxAction frmCrmInboxAction=new FrmCrmInboxAction(crmUi,crmInboxActionKind,1,"Alex Sample",new List<long> { 21 },_now);
					RaiseLoad(frmCrmInboxAction);
					return frmCrmInboxAction;
				}
				case "add-contact": {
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
				case "settings": {
					FrmCrmSettings frmCrmSettings=new FrmCrmSettings(60,10,(x,y) => false);
					RaiseLoad(frmCrmSettings);
					return frmCrmSettings;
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
								listProblems.Add(listNames[i]+" overlaps "+listNames[j]+".");
							}
						}
					}
					foreach(System.Windows.FrameworkElement element in listElements.Where(x => x is WpfControls.UI.Label || x is WpfControls.UI.Button)) {
						listProblems.AddRange(CheckText(element));
					}
				}
			}
			finally {
				hwndSource.RootVisual=null;
				hwndSource.Dispose();
			}
			return listProblems;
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
			System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
			using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
				drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black,null,new System.Windows.Rect(2,2,12,12));
			}
			System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(16,16,96,96,
				System.Windows.Media.PixelFormats.Pbgra32);
			renderTargetBitmap.Render(drawingVisual);
			byte[] arrayPixels=new byte[16*16*4];
			renderTargetBitmap.CopyPixels(arrayPixels,16*4,0);
			return arrayPixels[(8*16+8)*4+3]>=128;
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
