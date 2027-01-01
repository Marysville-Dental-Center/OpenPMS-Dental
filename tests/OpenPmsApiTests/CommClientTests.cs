// CRM-1: the CRM's client against the fake API's communication part (docs/specs/crm.md, section 11.7): availability, list and search, the card
// and its update (only changed fields, cleared ones as null, the window's own ETag, 412), classify and merge, notes and their revisions, make and
// link patient, the inbox (Handled's SeenAt by the server's clock, Not a fit, Reopen, count), calls, voicemail and their audio, permissions, and a
// call refused after the signed-in user changed. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CommClientTests {
		private const long UserNum=7;

		///<summary>A server with the communication part, a session for UserNum, and a client on it.</summary>
		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public FakeCommApi Comm { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public ApiETags ETags { get; }=new ApiETags();
			public CommClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();

			public Rig(Action<FakeCommApi>? actionSetUp=null) {
				Server=ApiTestKit.StartServer();
				Comm=new FakeCommApi(Server);
				actionSetUp?.Invoke(Comm);
				Server.Comm=Comm;
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new CommClient(() => Session,ETags);
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		#region Availability
		[TestMethod]
		public void Availability_NoPermission_NoSessionOpened() {
			int countSessions=0;
			CrmSession crmSession=CrmSession.Check(UserNum,x => x!=EnumPermType.CommContacts,() => { countSessions++; throw new InvalidOperationException(); },
				new ApiETags());
			Assert.AreEqual(CrmState.NoPermission,crmSession.State);
			Assert.AreEqual(0,countSessions,"A user without Communication Contacts opens no API session.");
		}

		[TestMethod]
		public void Availability_Served_PartOff_OperationMissing() {
			using Rig rig=new Rig();
			Assert.AreEqual(CrmState.Available,CrmSession.Check(UserNum,x => true,() => rig.Session,rig.ETags).State);
			rig.Comm.IsPartEnabled=false;
			Assert.AreEqual(CrmState.NotServed,CrmSession.Check(UserNum,x => true,() => rig.Session,rig.ETags).State,"A part turned off.");
			rig.Comm.IsPartEnabled=true;
			rig.Comm.OperationsOmitted.Add("countCommInbox");
			Assert.AreEqual(CrmState.NotServed,CrmSession.Check(UserNum,x => true,() => rig.Session,rig.ETags).State,"A core operation missing.");
		}

		[TestMethod]
		public void Availability_ApiDown_Unavailable_ThenServedWhenBack_AndStaysOnceAvailable() {
			using Rig rig=new Rig();
			bool isDown=true;
			Func<ApiSession> funcSession=() => isDown ? throw new ApiUnavailableException("getCapabilities","The OpenPMS API is not answering.") : rig.Session;
			CrmSession crmSession=CrmSession.Check(UserNum,x => true,funcSession,rig.ETags);
			Assert.AreEqual(CrmState.Unavailable,crmSession.State);
			Assert.AreEqual("getCapabilities",(crmSession.ExceptionLast as ApiException)?.OperationId,"The module says why.");
			isDown=false;
			Assert.IsTrue(crmSession.Recheck(x => true,funcSession));
			Assert.AreEqual(CrmState.Available,crmSession.State);
			Assert.IsNull(crmSession.ExceptionLast);
			//Once there, an outage keeps the module (review finding 5): only a refresh's banner changes.
			isDown=true;
			Assert.IsFalse(crmSession.Recheck(x => true,funcSession),"Presence is fixed at sign-in.");
			Assert.AreEqual(CrmState.Available,crmSession.State);
			Assert.IsTrue(crmSession.ApplyRefresh(false,new ApiUnavailableException("countCommInbox","not answering")));
			Assert.AreEqual(CrmState.Available,crmSession.State);
			Assert.IsFalse(crmSession.CanWrite,"Writes are disabled while the API is not answering.");
		}

		///<summary>Whatever goes wrong with the check: the module says that the CRM cannot be shown, and it is asked again. It said "Loading..." for the rest of the sign-in.</summary>
		[TestMethod]
		public void Availability_AnotherFault_IsNoAnswer_AndAskedAgain() {
			using Rig rig=new Rig();
			bool isBroken=true;
			CrmSession crmSession=CrmSession.Check(UserNum,x => true,() => isBroken ? throw new InvalidOperationException("synthetic") : rig.Session,rig.ETags);
			Assert.AreEqual(CrmState.Unavailable,crmSession.State);
			Assert.IsTrue(crmSession.IsRecheckDue);
			isBroken=false;
			Assert.IsTrue(crmSession.Recheck(x => true,() => rig.Session));
			Assert.AreEqual(CrmState.Available,crmSession.State);
		}

		[TestMethod]
		public void Availability_SessionEnded_IsFinal() {
			using Rig rig=new Rig();
			CrmSession crmSession=CrmSession.Check(UserNum,x => true,() => rig.Session,rig.ETags);
			Assert.IsTrue(crmSession.ApplyRefresh(false,new ApiException("countCommInbox",401,"session_ended","",ApiSession.MessageEnded)));
			Assert.AreEqual(CrmState.Ended,crmSession.State);
			Assert.IsFalse(crmSession.CanWrite);
			Assert.IsFalse(crmSession.ApplyRefresh(true,null),"An ended session does not come back.");
		}

		[TestMethod]
		public void Client_UserChanged_RefusedBeforeSending() {
			using Rig rig=new Rig();
			long userNumCurrent=UserNum;
			CommClient commClient=new CommClient(() => rig.Session,rig.ETags,UserNum,() => userNumCurrent);
			commClient.CountInbox();
			userNumCurrent=8;//a user switch while a call of user 7 was still to be sent
			rig.Server.ClearRequests();
			ApiConfigurationException ex=Assert.ThrowsExactly<ApiConfigurationException>(() => commClient.CountInbox());
			Assert.AreEqual(CommClient.MessageUserChanged,ex.Message);
			Assert.AreEqual(0,rig.Server.GetRequests().Count,"Nothing was sent for the earlier user.");
		}
		#endregion Availability

		#region Contacts
		[TestMethod]
		public void ListContacts_SearchAndQuery_FormattedInvariantly() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550101","Alex","Sample","Lead");
				x.AddContact("+15555550102","Jordan","Example");
			});
			rig.Server.ClearRequests();
			CommContactList commContactList=rig.Client.ListContacts(new CommContactQuery { Q="0102",Stage=null,AssignedUserNum=0,Sort="Name",Offset=100 });
			string pathAndQuery=rig.Server.GetRequests().Single().PathAndQuery;
			StringAssert.Contains(pathAndQuery,"Q=0102");
			StringAssert.Contains(pathAndQuery,"AssignedUserNum=0");
			StringAssert.Contains(pathAndQuery,"Sort=Name");
			StringAssert.Contains(pathAndQuery,"Offset=100");
			StringAssert.Contains(pathAndQuery,"Limit=100");
			Assert.AreEqual(0,commContactList.Items.Count,"Offset 100 is past the two contacts.");
			commContactList=rig.Client.ListContacts(new CommContactQuery { Q="0102" });
			Assert.AreEqual("Jordan Example",commContactList.Items.Single().DisplayName);
			Assert.AreEqual("(555) 555-0102",CommFormat.FormatPhone(commContactList.Items.Single().Phone));
		}

		[TestMethod]
		public void CreateContact_ExistingNumber_ReturnsItsContact() {
			using Rig rig=new Rig(x => x.AddContact("+15555550103","Riley","Sample"));
			CommContact commContact=rig.Client.CreateContact("(555) 555-0103","","");
			Assert.AreEqual(1,commContact.ContactNum,"The number's contact, not a second one.");
		}

		[TestMethod]
		public void UpdateContact_SendsOnlyChanged_ClearedAsNull_WithTheWindowsETag() {
			using Rig rig=new Rig(x => {
				CommContact commContactSetUp=x.AddContact("+15555550104","Casey","Sample");
				commContactSetUp.City="Exampleville";
				commContactSetUp.AssignedUserNum=3;
			});
			CommVersioned<CommContact> commVersioned=rig.Client.GetContact(1);
			CommContactEdit commContactEdit=CommContactEdit.From(commVersioned.Value);
			commContactEdit.Email="casey.sample@example.com";
			commContactEdit.City="";//emptied: cleared
			commContactEdit.AssignedUserNum=null;//unassigned
			CommContactUpdate commContactUpdate=commContactEdit.BuildUpdate(commVersioned.Value);
			rig.Server.ClearRequests();
			CommVersioned<CommContact> commVersionedSaved=rig.Client.UpdateContact(1,commContactUpdate,commVersioned.ETag);
			RecordedRequest recordedRequest=rig.Server.GetRequests().Single();
			Assert.AreEqual(commVersioned.ETag,recordedRequest.GetHeader("If-Match"));
			using(JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body)) {
				List<string> listNames=jsonDocument.RootElement.EnumerateObject().Select(x => x.Name).OrderBy(x => x).ToList();
				CollectionAssert.AreEqual(new[] { "AssignedUserNum","City","Email" },listNames,"Only what changed is sent: "+recordedRequest.Body);
				Assert.AreEqual(JsonValueKind.Null,jsonDocument.RootElement.GetProperty("City").ValueKind,"An emptied field is sent as null.");
				Assert.AreEqual(JsonValueKind.Null,jsonDocument.RootElement.GetProperty("AssignedUserNum").ValueKind,"Unassigned is null.");
			}
			Assert.IsNull(rig.Comm.GetContactStored(1).City);
			Assert.IsNull(rig.Comm.GetContactStored(1).AssignedUserNum);
			Assert.AreNotEqual(commVersioned.ETag,commVersionedSaved.ETag,"The answer's ETag is the window's next.");
		}

		[TestMethod]
		public void UpdateContact_ChangedElsewhere_412WordedForTheContact() {
			using Rig rig=new Rig(x => x.AddContact("+15555550105","Morgan","Example"));
			CommVersioned<CommContact> commVersioned=rig.Client.GetContact(1);
			rig.Comm.ChangeContactElsewhere(1);
			CommContactUpdate commContactUpdate=new CommContactUpdate { FName="Morgana" };
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => rig.Client.UpdateContact(1,commContactUpdate,commVersioned.ETag));
			Assert.AreEqual(ApiPreconditionFailedException.GetUserMessage("contact"),ex.Message);
		}

		[TestMethod]
		public void UpdateContact_SendsTheWindowsETag_NotANewerOneFromTheStore() {
			//Review finding 9: a newer ETag in the shared store (another tab read the contact) is never used for this window's update.
			using Rig rig=new Rig(x => x.AddContact("+15555550106","Avery","Sample"));
			CommVersioned<CommContact> commVersionedWindow=rig.Client.GetContact(1);
			rig.Comm.ChangeContactElsewhere(1);
			rig.Client.GetContact(1);//another read refreshes the store
			Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => rig.Client.UpdateContact(1,new CommContactUpdate { FName="Ava" },commVersionedWindow.ETag),
				"The window's ETag is the one of what it shows, so the save is refused, not sent over unseen values.");
		}

		[TestMethod]
		public void UpdateContact_WithoutAnETag_NothingSent() {
			using Rig rig=new Rig(x => x.AddContact("+15555550107","Quinn","Example"));
			rig.Server.ClearRequests();
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.UpdateContact(1,new CommContactUpdate { FName="Q" },""));
			Assert.AreEqual(0,rig.Server.GetRequests().Count);
		}

		[TestMethod]
		public void Classify_LostNeedsReason_NoCallerIdOnlyThreeStages() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550108","Taylor","Sample","Lead");
				x.AddContact("","","","New",null,isNoCallerId:true);
			});
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.Classify(1,"Lost",null,false));
			Assert.AreEqual("Lost",rig.Client.Classify(1,"Lost","TooFar",false).Value.Stage);
			Assert.AreEqual(409,Assert.ThrowsExactly<ApiException>(() => rig.Client.Classify(2,"Lead",null,false)).Status);
			Assert.AreEqual("Spam",rig.Client.Classify(2,"Spam",null,false).Value.Stage);
			Assert.AreEqual(CommFormat.NoCallerId,CommFormat.FormatPhone(rig.Comm.GetContactStored(2).Phone));
		}

		[TestMethod]
		public void Merge_IfMatch_TheMergedContactForgotten_And404WordedAsMerged() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550109","Jamie","Sample");
				x.AddContact("+15555550110","Jamie","Sample");
			});
			CommVersioned<CommContact> commVersioned=rig.Client.GetContact(1);
			rig.Client.GetContact(2);
			rig.Server.ClearRequests();
			CommContact commContact=rig.Client.Merge(1,2,commVersioned.ETag).Value;
			Assert.AreEqual(commVersioned.ETag,rig.Server.GetRequests().Single().GetHeader("If-Match"));
			CollectionAssert.Contains(commContact.OtherPhones,"+15555550110");
			Assert.AreEqual("",rig.ETags.Get(CommClient.ContactResource(2)),"The merged-away contact's ETag is forgotten.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => rig.Client.GetContact(2));
			Assert.AreEqual(CommClient.MessageMerged,ex.Message,"A contact's 404 is worded as merged.");
		}

		[TestMethod]
		public void Timeline_PagesByOffset_AndRefreshReplacesByKey() {
			using Rig rig=new Rig(x => x.AddContact("+15555550111","Drew","Example"));
			DateTimeOffset dateTimeSame=rig.Comm.ServerNow.AddHours(-2);
			for(int i=0;i<3;i++) {
				rig.Comm.AddTimeline(new CommTimelineEntry { Kind="Call",Resource="/comm/calls/"+(i+1),DateTime=dateTimeSame,Summary="Missed call, 0:12" });
			}
			List<CommTimelineEntry> listShown=rig.Client.ListTimeline(1,0,2).Items;
			Assert.AreEqual(2,listShown.Count);
			//More with Offset: the third entry shares the oldest time, which Before (exclusive) would skip.
			listShown=CommTimelineMerge.AppendOlder(listShown,rig.Client.ListTimeline(1,2,2).Items);
			Assert.AreEqual(3,listShown.Select(CommTimelineRow.KeyOf).Distinct().Count());
			//A refresh: the same call read again with its outcome changed replaces the shown one; a new Change is reported.
			List<CommTimelineEntry> listFresh=new List<CommTimelineEntry> {
				new CommTimelineEntry { Kind="Change",Resource="/audit/9",DateTime=rig.Comm.ServerNow,Summary="Sorted as lead by a user" },
				new CommTimelineEntry { Kind="Call",Resource="/comm/calls/1",DateTime=dateTimeSame,Summary="Answered, 3:12" },
			};
			List<CommTimelineEntry> listMerged=CommTimelineMerge.MergeFirstPage(listShown,listFresh,out bool hasNewChange);
			Assert.IsTrue(hasNewChange);
			Assert.AreEqual(4,listMerged.Count);
			Assert.AreEqual("Answered, 3:12",listMerged.Single(x => x.Resource=="/comm/calls/1").Summary,"Replaced, not added twice.");
		}
		#endregion Contacts

		#region Notes
		///<summary>api-ledger.md, section 9, number 80.</summary>
		[TestMethod]
		public void Notes_ACardNumber_IsMaskedBeforeItIsSent_AndAnUnchangedNoteStays() {
			OpenPmsDentalBusiness.TypedNotes.FuncGetNumbersOverride=(patNum,isFamily) => new List<string> { OpenPmsDentalTests.TypedNoteCases.MemberId };
			try {
				using Rig rig=new Rig(x => x.AddContact("+15555550112","Sam","Sample"));
				CommNote commNote=rig.Client.CreateNote(1,OpenPmsDentalTests.TypedNoteCases.Typed,isPutInInbox:false,patNum:5);
				Assert.AreEqual(OpenPmsDentalTests.TypedNoteCases.Stored,commNote.Body);
				Assert.AreEqual(OpenPmsDentalTests.TypedNoteCases.StoredWithoutPlan,rig.Client.CreateNote(1,OpenPmsDentalTests.TypedNoteCases.Typed,isPutInInbox:false).Body,
					"A contact that is no patient has no plan.");
				string eTag=rig.Client.GetNote(commNote.NoteNum).ETag;
				CommVersioned<CommNote> commVersioned=rig.Client.UpdateNote(commNote.NoteNum,"Again: "+OpenPmsDentalTests.TypedNoteCases.Typed,eTag,commNote.Body,patNum:5);
				Assert.AreEqual("Again: "+OpenPmsDentalTests.TypedNoteCases.Stored,commVersioned.Value.Body);
				string old=OpenPmsDentalTests.TypedNoteCases.Typed;
				Assert.AreEqual(old,rig.Client.UpdateNote(commNote.NoteNum,old,commVersioned.ETag,bodyOld:old,patNum:5).Value.Body);
			}
			finally {
				OpenPmsDentalBusiness.TypedNotes.FuncGetNumbersOverride=null;
			}
		}

		[TestMethod]
		public void Notes_CreateEditWithETag_412_Revisions_AndAnotherUsersNoteForbidden() {
			using Rig rig=new Rig(x => x.AddContact("+15555550112","Sam","Sample"));
			CommNote commNote=rig.Client.CreateNote(1,"Asked about a cleaning next week.",isPutInInbox:true);
			Assert.AreEqual(1,rig.Client.CountInbox().Contacts,"Also put in the inbox.");
			CommVersioned<CommNote> commVersioned=rig.Client.GetNote(commNote.NoteNum);
			CommNote commNoteEdited=rig.Client.UpdateNote(commNote.NoteNum,"Will call back Friday.",commVersioned.ETag).Value;
			Assert.AreEqual("Will call back Friday.",commNoteEdited.Body);
			Assert.AreEqual("Asked about a cleaning next week.",rig.Client.ListNoteRevisions(commNote.NoteNum).Single().Body);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.UpdateNote(commNote.NoteNum,"Again.",commVersioned.ETag),
				"The old ETag: the note changed since it was read.");
			//Another user without Commlog Edit: the API refuses, worded as who may change it (not the operation's two permission names).
			rig.Comm.SetPermissions(UserNum,"CommContacts");
			CommNote commNoteOther=rig.Client.CreateNote(1,"A note.",false);
			rig.Comm.SetNoteAuthor(commNoteOther.NoteNum,99);
			CommVersioned<CommNote> commVersionedOther=rig.Client.GetNote(commNoteOther.NoteNum);
			ApiForbiddenException ex=Assert.ThrowsExactly<ApiForbiddenException>(
				() => rig.Client.UpdateNote(commNoteOther.NoteNum,"Changed.",commVersionedOther.ETag));
			Assert.AreEqual(CommClient.MessageNoteEditForbidden,ex.Message);
		}
		#endregion Notes

		#region Patients
		[TestMethod]
		public void MakePatient_ShownPatNums_DuplicatesChanged_EmailLeftOut() {
			using Rig rig=new Rig(x => {
				CommContact commContactSetUp=x.AddContact("+15555550113","Robin","Sample","Lead");
				commContactSetUp.Email="robin.sample@example.com";
				x.DictCandidates[1]=new List<CommPatientCandidate> { new CommPatientCandidate { PatNum=501,Name="Robin Sample",MatchedOn=new List<string> { "Name" } } };
			});
			List<CommPatientCandidate> listCandidates=rig.Client.ListPatientMatches(1);
			//A chart added since the list was shown: refused with the CRM's words.
			rig.Comm.DictCandidates[1].Add(new CommPatientCandidate { PatNum=502,Name="Robin Sample",MatchedOn=new List<string> { "Phone" } });
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => rig.Client.CreatePatient(1,listCandidates.Select(x => x.PatNum)));
			Assert.AreEqual(409,ex.Status);
			Assert.AreEqual(CommClient.MessageDuplicatesChanged,ex.Message);
			listCandidates=rig.Client.ListPatientMatches(1);
			CreateCommContactPatientResponse createCommContactPatientResponse=rig.Client.CreatePatient(1,listCandidates.Select(x => x.PatNum));
			Assert.AreEqual(9001,createCommContactPatientResponse.PatNum);
			Assert.AreEqual(true,createCommContactPatientResponse.EmailLeftOut);
			Assert.AreEqual("Created",rig.Comm.GetContactStored(1).LinkedHow);
		}

		[TestMethod]
		public void LinkAndUnlink_IfMatch_PatientEditNeeded() {
			using Rig rig=new Rig(x => x.AddContact("+15555550114","Jesse","Example"));
			CommVersioned<CommContact> commVersioned=rig.Client.GetContact(1);
			commVersioned=rig.Client.LinkPatient(1,601,true,commVersioned.ETag);
			Assert.AreEqual(601,commVersioned.Value.PatNum);
			commVersioned=rig.Client.UnlinkPatient(1,commVersioned.ETag);
			Assert.IsNull(commVersioned.Value.PatNum);
			rig.Comm.SetPermissions(UserNum,"CommContacts");
			ApiForbiddenException ex=Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.LinkPatient(1,601,true,commVersioned.ETag));
			StringAssert.StartsWith(ex.Message,"Not authorized for ");
			Assert.IsFalse(ex.Message.Contains("PatientEdit"),"The permission by its display name, not its enum name: "+ex.Message);
		}
		#endregion Patients

		#region Inbox
		[TestMethod]
		public void Inbox_HandledSendsTheServersSeenAt_WithTheClocksApart() {
			//Review finding 4: SeenAt is the ServerDateTime of the answer that showed the row. The workstation's clock is hours ahead here; had the
			//program sent its own time, the item with an event after the person saw it would have been closed.
			using Rig rig=new Rig(x => x.AddContact("+15555550115","Kai","Sample"));
			CommInboxItem commInboxItem=rig.Comm.AddInboxItem(1,"MissedCall",rig.Comm.ServerNow.AddMinutes(-5));
			CommInboxList commInboxList=rig.Client.ListInbox(new CommInboxQuery());
			CommInboxGridRow commInboxGridRow=CommInboxRows.Build(commInboxList.Items,TimeZoneInfo.Utc,commInboxList.ServerDateTime).Single();
			Assert.AreEqual(rig.Comm.ServerNow,commInboxGridRow.SeenAt);
			//A new event after the row was seen (by the server's clock), while the workstation's clock reads hours later.
			rig.Comm.ServerNow=rig.Comm.ServerNow.AddMinutes(2);
			commInboxItem.DateTimeLastEvent=rig.Comm.ServerNow;
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => rig.Client.Handle(1,commInboxGridRow.ListOpenItemNums,"Called back.",
				commInboxGridRow.SeenAt));
			Assert.AreEqual(CommClient.MessageChangedSinceRead,ex.Message);
			Assert.IsTrue(rig.Comm.GetItem(commInboxItem.InboxItemNum).IsOpen,"Not closed: the person had not seen the new event.");
			//Read again and handle: closed.
			commInboxList=rig.Client.ListInbox(new CommInboxQuery());
			commInboxGridRow=CommInboxRows.Build(commInboxList.Items,TimeZoneInfo.Utc,commInboxList.ServerDateTime).Single();
			rig.Client.Handle(1,commInboxGridRow.ListOpenItemNums,"Called back.",commInboxGridRow.SeenAt);
			Assert.IsFalse(rig.Comm.GetItem(commInboxItem.InboxItemNum).IsOpen);
			Assert.AreEqual(0,rig.Client.CountInbox().Contacts);
		}

		[TestMethod]
		public void Inbox_NotAFit_Reopen_Closed_PutInInbox() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550116","Rowan","Example","Lead");
				x.AddInboxItem(1,"MissedCall",x.ServerNow.AddMinutes(-9));
			});
			Assert.AreEqual("Lost",rig.Client.NotAFit(1,"InsuranceNotTaken","Wants an in-network practice.").Stage);
			CommInboxList commInboxListClosed=rig.Client.ListInbox(new CommInboxQuery { IsClosed=true,ClosedDays=4 });
			CommInboxGridRow commInboxGridRow=CommInboxRows.Build(commInboxListClosed.Items,TimeZoneInfo.Utc,commInboxListClosed.ServerDateTime).Single();
			Assert.IsNotNull(commInboxGridRow.InboxItemNumLastClosed);
			Assert.IsTrue(rig.Client.ReopenItem(commInboxGridRow.InboxItemNumLastClosed!.Value).IsOpen);
			Assert.AreEqual("PutInInbox",rig.Client.PutInInbox(1,"Please call about the estimate.").Reason);
			Assert.AreEqual(1,rig.Client.CountInbox().Contacts);
		}

		[TestMethod]
		public void Inbox_WithoutCommunicationContacts_403() {
			using Rig rig=new Rig();
			rig.Comm.SetPermissions(UserNum);
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.CountInbox());
		}
		#endregion Inbox

		#region Calls and voicemail
		[TestMethod]
		public void Recording_PlaysOnlyWithThePermission_404WordedAsGone_206AndOtherTypesRefused() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550117","Emery","Sample");
				x.AddCall(1,"+15555550117",hasRecording:true);
				x.AddCall(1,"+15555550117",hasRecording:false);
			});
			ApiMedia apiMedia=rig.Client.GetCallRecording(1);
			Assert.AreEqual("audio/wav",apiMedia.MediaType);
			CollectionAssert.AreEqual(FakeCommApi.MakeWav(),apiMedia.Bytes);
			Assert.AreEqual(CommAudio.MessageGone,Assert.ThrowsExactly<ApiException>(() => rig.Client.GetCallRecording(2)).Message,
				"A recording's 404 is the phone system's, not a merged contact's.");
			rig.Comm.AudioMediaType="video/mp4";
			Assert.ThrowsExactly<ApiException>(() => rig.Client.GetCallRecording(1),"Another media type is refused as a whole.");
			rig.Comm.AudioMediaType="audio/wav";
			rig.Comm.SetPermissions(UserNum,"CommContacts");
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.GetCallRecording(1),"Listen to Call Recordings is needed.");
		}

		[TestMethod]
		public void Voicemail_ListAndAudio_NoPermissionNeeded() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550118","Harper","Example");
				x.AddVoicemail(1,"+15555550118");
				x.AddVoicemail(1,"+15555550118",isAvailable:false);
			});
			rig.Comm.SetPermissions(UserNum);//no permission at all: voicemail needs none
			Assert.AreEqual(2,rig.Client.ListVoicemails(new CommCallQuery()).Items.Count);
			Assert.AreEqual("audio/wav",rig.Client.GetVoicemailAudio(1).MediaType);
			Assert.AreEqual(CommAudio.MessageGone,Assert.ThrowsExactly<ApiException>(() => rig.Client.GetVoicemailAudio(2)).Message);
		}

		[TestMethod]
		public void Calls_ListedWithTheirFilters() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550119","Reese","Sample");
				x.AddCall(1,"+15555550119",false);
			});
			rig.Server.ClearRequests();
			CommCallList commCallList=rig.Client.ListCalls(new CommCallQuery { Direction="Inbound",
				From=new DateTimeOffset(2026,11,28,0,0,0,TimeSpan.FromHours(-8)) });
			StringAssert.Contains(rig.Server.GetRequests().Single().PathAndQuery,"From=2026-11-28T00%3A00%3A00-08%3A00");
			Assert.AreEqual("3:12",CommFormat.DurationText(commCallList.Items.Single().Duration));
		}
		#endregion Calls and voicemail

		#region API-PIN2 (openpms-api-mode.md 3.12)
		[TestMethod]
		public void ListContacts_FactsSourceAndItemETag_FiltersSentAndApplied() {
			using Rig rig=new Rig(x => {
				CommContact commContactAlex=x.AddContact("+15555550121","Alex","Sample","Lead");
				commContactAlex.ReferralSource="Website";
				commContactAlex.Contacted=new CommContactContacted { State="Reached",DateTime=x.ServerNow.AddDays(-1) };
				commContactAlex.Booking=new CommContactBooking { State="Scheduled",AptNum=77,AptDateTime=x.ServerNow.AddDays(4) };
				CommContact commContactJordan=x.AddContact("+15555550122","Jordan","Example","Lead");
				commContactJordan.ReferralSource="Old flyer";
				x.AddContact("+15555550123","Riley","Sample","Lead");
			});
			CommContactList commContactList=rig.Client.ListContacts(new CommContactQuery());
			CommContact commContactListed=commContactList.Items.Single(x => x.ContactNum==1);
			Assert.AreEqual("Reached",CommExtras.GetContacted(commContactListed)!.State);
			Assert.AreEqual("Scheduled",CommExtras.GetBooking(commContactListed)!.State);
			Assert.AreEqual("Website",CommExtras.GetFilterSource(commContactListed));
			Assert.AreEqual(true,commContactListed.IsReferralSourceListed);
			Assert.AreEqual(false,commContactList.Items.Single(x => x.ContactNum==2).IsReferralSourceListed,"Text from before the list.");
			Assert.IsNull(commContactList.Items.Single(x => x.ContactNum==3).IsReferralSourceListed,"No source.");
			Assert.AreEqual("\"c1-v1\"",CommExtras.GetItemETag(commContactListed),"A list item's own ETag.");
			Assert.AreEqual("",CommExtras.GetItemETag(rig.Client.GetContact(1).Value),"Only in a list.");
			rig.Server.ClearRequests();
			commContactList=rig.Client.ListContacts(new CommContactQuery { ReferralSource="website",Contacted="Reached",Booking="Scheduled",Sort="Source" });
			string pathAndQuery=rig.Server.GetRequests().Single().PathAndQuery;
			StringAssert.Contains(pathAndQuery,"ReferralSource=website");
			StringAssert.Contains(pathAndQuery,"Contacted=Reached");
			StringAssert.Contains(pathAndQuery,"Booking=Scheduled");
			StringAssert.Contains(pathAndQuery,"Sort=Source");
			Assert.IsFalse(pathAndQuery.Contains("?Source=") || pathAndQuery.Contains("&Source="),"Never the name CRM-1 guessed.");
			Assert.AreEqual(1,commContactList.Items.Single().ContactNum);
			rig.Server.ClearRequests();
			commContactList=rig.Client.ListContacts(new CommContactQuery { ReferralSource="" });
			StringAssert.Contains(rig.Server.GetRequests().Single().PathAndQuery,"ReferralSource=&");
			Assert.AreEqual(3,commContactList.Items.Single().ContactNum,"Empty: the contacts with no source.");
			rig.Server.ClearRequests();
			rig.Client.ListContacts(new CommContactQuery());
			pathAndQuery=rig.Server.GetRequests().Single().PathAndQuery;
			Assert.IsFalse(pathAndQuery.Contains("ReferralSource") || pathAndQuery.Contains("Contacted") || pathAndQuery.Contains("Booking"),pathAndQuery);
		}

		[TestMethod]
		public void UpdateContact_SourceNotOnTheList_RefusedWithTheFieldsReason() {
			//The service answers 400 validation_failed with a field error (updateCommContact has no 422).
			using Rig rig=new Rig(x => x.AddContact("+15555550124","Casey","Sample","Lead"));
			CommVersioned<CommContact> commVersioned=rig.Client.GetContact(1);
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.UpdateContact(1,new CommContactUpdate { ReferralSource="Billboard" },
				commVersioned.ETag));
			Assert.AreEqual(400,apiException.Status);
			Assert.AreEqual("validation_failed",apiException.Code);
			Assert.AreEqual("ReferralSource",apiException.FieldErrors.Single().Field);
			commVersioned=rig.Client.UpdateContact(1,new CommContactUpdate { ReferralSource="a friend" },commVersioned.ETag);
			Assert.AreEqual("A friend",commVersioned.Value.ReferralSource,"Stored as the practice's list spells it.");
		}

		///<summary>API-SET-1: the CRM's own reads of the communication settings come from the settings catalog's values (part Comm), with their ETag.
		///</summary>
		[TestMethod]
		public void Settings_ReadFromTheCatalog_WithTheirETag() {
			using Rig rig=new Rig();
			CommVersioned<CommPracticeSettings> commVersioned=rig.Client.GetSettings();
			Assert.AreEqual(15,commVersioned.Value.InboxAmberMinutes);
			Assert.AreEqual(60,commVersioned.Value.InboxRedMinutes);
			CollectionAssert.AreEqual(new[] { "Website","A friend" },commVersioned.Value.LeadSources);
			CollectionAssert.AreEqual(new[] { "webapp" },commVersioned.Value.ExcludedUserNames);
			Assert.AreEqual(rig.Server.Settings.GetETag("Comm"),commVersioned.ETag);
			Assert.AreEqual(commVersioned.ETag,rig.ETags.Get(CommClient.SettingsResource));
			Assert.IsTrue(rig.Server.GetRequests().Any(x => x.Method=="GET" && x.PathAndQuery=="/api/v1/settings/values?Part=Comm"),
				"The catalog's values, not the deprecated getCommSettings.");
			Assert.IsFalse(rig.Server.GetRequests().Any(x => x.PathAndQuery.StartsWith("/api/v1/comm/settings",StringComparison.Ordinal)));
		}

		///<summary>API-SET-1: the communication settings saved through the catalog: only the keys changed, with If-Match; 412 in staff words; red after
		///amber (422, by the setting's label); Setup needed (403).</summary>
		[TestMethod]
		public void Settings_SavedThroughTheCatalog_412_422_403() {
			using Rig rig=new Rig();
			ApiSettingsClient apiSettingsClient=new ApiSettingsClient(() => rig.Session,rig.ETags);
			ApiSettingsSection apiSettingsSection=apiSettingsClient.ReadSection(ApiSettingsParts.Comm);
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection,ApiSettingReferences.None);
			Assert.AreEqual("",apiSettingsEditor.SetValue(CommPracticeSettings.KeyAmberMinutes,"20"));
			ApiSettingsSection apiSettingsSectionSaved=apiSettingsClient.SaveValues(ApiSettingsParts.Comm,apiSettingsEditor.GetChanges(),
				apiSettingsSection.ETag,apiSettingsSection.Entries);
			Assert.AreEqual("{\"Values\":{\"Comm.Inbox.AmberMinutes\":20}}",rig.Server.Settings.BodyLast,"Only the key changed.");
			Assert.AreEqual(20,rig.Client.GetSettings().Value.InboxAmberMinutes);
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => apiSettingsClient.SaveValues(ApiSettingsParts.Comm,new System.Text.Json.Nodes.JsonObject { [CommPracticeSettings.KeyRedMinutes]=90 },
					apiSettingsSection.ETag,apiSettingsSection.Entries));
			Assert.AreEqual(ApiSettingsClient.MessageChanged,apiPreconditionFailedException.Message);
			apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSectionSaved,ApiSettingReferences.None);
			Assert.AreEqual("",apiSettingsEditor.SetValue(CommPracticeSettings.KeyRedMinutes,"20"));
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => apiSettingsClient.SaveValues(ApiSettingsParts.Comm,
				apiSettingsEditor.GetChanges(),apiSettingsSectionSaved.ETag,apiSettingsSectionSaved.Entries));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual("red_not_after_amber",apiException.Code);
			Assert.AreEqual("... and red (overdue) after: Must be more than the amber minutes.",apiSettingsEditor.GetSaveProblem(apiException));
			rig.Comm.SetPermissions(UserNum,"CommContacts");
			Assert.ThrowsExactly<ApiForbiddenException>(() => apiSettingsClient.SaveValues(ApiSettingsParts.Comm,
				new System.Text.Json.Nodes.JsonObject { [CommPracticeSettings.KeyLeadSources]=new System.Text.Json.Nodes.JsonArray("Website") },
				apiSettingsSectionSaved.ETag,apiSettingsSectionSaved.Entries));
		}

		///<summary>API-SET-1: the closed items' days and how often texts are read are the API's constants now: in the catalog, never shown or sent.
		///</summary>
		[TestMethod]
		public void Settings_ConstantsHidden() {
			using Rig rig=new Rig();
			ApiSettingsSection apiSettingsSection=new ApiSettingsClient(() => rig.Session,rig.ETags).ReadSection(ApiSettingsParts.Comm);
			Assert.IsTrue(apiSettingsSection.Entries.Any(x => x.Key=="Comm.TextPollSeconds" && x.Kind=="Constant"));
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection,ApiSettingReferences.None);
			Assert.IsNull(apiSettingsEditor.FindRow("Comm.TextPollSeconds"));
			Assert.IsNull(apiSettingsEditor.FindRow("Comm.Inbox.ClosedDays"));
			Assert.IsNull(apiSettingsEditor.FindRow("Comm.Email.UnsubscribeLinkDays"));
			//OS-OPTOUT: the Email group holds the unsubscribe page, a setting.
			CollectionAssert.AreEqual(new[] { "Follow-up inbox","People and sources","Email" },apiSettingsEditor.Groups.ToList());
		}

		[TestMethod]
		public void LiveCalls_Live_Stale_Off() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550125","Morgan","Sample","Lead");
				x.ListLiveCalls.Add(new CommLiveCall { CallNum=40,ContactNum=1,ContactName="Morgan Sample",Phone="+15555550125",State="Answered",
					AnsweredByUserNum=UserNum,DateTimeStart=x.ServerNow.AddMinutes(-2) });
			});
			CommLiveCallList commLiveCallList=rig.Client.ListLiveCalls();
			Assert.AreEqual(true,commLiveCallList.IsEnabled);
			Assert.IsFalse(commLiveCallList.IsStale);
			Assert.AreEqual("Morgan Sample",commLiveCallList.Items.Single().ContactName);
			Assert.AreEqual(rig.Comm.ServerNow,commLiveCallList.ServerDateTime);
			rig.Comm.IsLiveCallsStale=true;
			commLiveCallList=rig.Client.ListLiveCalls();
			Assert.IsTrue(commLiveCallList.IsStale);
			Assert.AreEqual(0,commLiveCallList.Items.Count);
			rig.Comm.IsLiveCallsEnabled=false;
			Assert.AreEqual(false,rig.Client.ListLiveCalls().IsEnabled);
		}

		[TestMethod]
		public void AssignCallNumber_MovesTheCall_PracticeLineRefused() {
			using Rig rig=new Rig(x => {
				x.AddContact("","","","New",null,isNoCallerId:true);
				x.AddCall(1,"",false);
			});
			rig.Server.ClearRequests();
			CommCall commCall=rig.Client.AssignCallNumber(1,"(555) 555-0126");
			Assert.AreEqual("+15555550126",commCall.Phone);
			Assert.AreNotEqual(1L,commCall.ContactNum,"The number's own contact.");
			Assert.IsTrue(rig.Comm.HasContact(commCall.ContactNum!.Value));
			Assert.AreNotEqual("",rig.Server.GetRequests().Single().GetHeader("Idempotency-Key"),"An action carries its Idempotency-Key.");
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.AssignCallNumber(1,"(555) 555-0199"));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual("Phone",apiException.FieldErrors.Single().Field);
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.AssignCallNumber(1," "));
		}
		#endregion API-PIN2

		#region CRM-1b (crm.md 12.12, against the fake API)
		[TestMethod]
		public void CrmOneB_StatusTabs_PatientTabListsBothKinds_ReachedFilterSentWhenServed() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550141","Riley","Sample","NewPatient");
				x.AddContact("+15555550142","Casey","Example","ExistingPatient");
				x.AddContact("+15555550143","Alex","Sample","Lead");
			});
			CommContactList commContactList=rig.Client.ListContacts(CrmContactQuery.Build(CrmContactTab.Patient,new CrmContactFilters(),0,true,true));
			CollectionAssert.AreEquivalent(new[] { "NewPatient","ExistingPatient" },commContactList.Items.Select(x => x.Stage).ToList());
			rig.Server.ClearRequests();
			rig.Client.ListContacts(CrmContactQuery.Build(CrmContactTab.All,new CrmContactFilters { Reached="NotYet",Booked="None" },0,true,true));
			string pathAndQuery=rig.Server.GetRequests().Single().PathAndQuery;
			StringAssert.Contains(pathAndQuery,"Contacted=NotYet");
			StringAssert.Contains(pathAndQuery,"Booking=None");
			Assert.IsFalse(pathAndQuery.Contains("Stage="),"All with any status sends no stage.");
		}

		[TestMethod]
		public void CrmOneB_LiveCalls_BandAndCallBar_AddAndOpenANewNumber() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550125","Morgan","Sample","Lead");
				x.ListLiveCalls.Add(new CommLiveCall { CallNum=40,ContactNum=1,ContactName="Morgan Sample",Phone="+15555550125",State="Answered",
					DateTimeStart=x.ServerNow.AddSeconds(-90) });
				x.ListLiveCalls.Add(new CommLiveCall { CallNum=41,Phone="+15555550144",CallerName="NEW CALLER",State="Ringing",DateTimeStart=x.ServerNow.AddSeconds(-4) });
			});
			CommLiveCallList commLiveCallList=rig.Client.ListLiveCalls();
			List<CrmLiveRow> listRows=CrmLiveCalls.Rows(commLiveCallList);
			Assert.AreEqual(2,listRows.Count);
			Assert.IsTrue(listRows[0].IsKnownContact,"Open.");
			Assert.AreEqual("1:30",listRows[0].Time);
			Assert.IsFalse(listRows[1].IsKnownContact,"Add and open.");
			StringAssert.StartsWith(CrmLiveCalls.CallBar(rig.Comm.GetContactStored(1),commLiveCallList,new List<CommTimelineEntry>(),TimeZoneInfo.Utc),
				"On a call with the office now, 1:30.");
			CommContact commContactAdded=rig.Client.CreateContact(listRows[1].Call.Phone!,null,null);
			Assert.AreEqual("+15555550144",commContactAdded.Phone,"Add and open: the new number's contact.");
			rig.Comm.IsLiveCallsStale=true;
			Assert.AreEqual(CrmLiveBandMode.Stale,CrmLiveCalls.Mode(rig.Client.ListLiveCalls()));
		}

		[TestMethod]
		public void CrmOneB_PushedSortPressedAgain_SendsClassifyAgain() {
			using Rig rig=new Rig(x => x.AddContact("+15555550145","Alex","Sample","Lead"));
			CommContact commContact=rig.Client.GetContact(1).Value;
			rig.Server.ClearRequests();
			CrmStatusPress crmStatusPress=CrmStatusRow.Press(CrmStatusButton.Lead,commContact,null);
			rig.Client.Classify(1,crmStatusPress.Stage,crmStatusPress.LostReason,crmStatusPress.IsCorrection);
			Assert.AreEqual(1,rig.Server.GetRequests().Count,"The pushed one pressed again is sent: the API closes what was reopened since.");
			StringAssert.Contains(rig.Server.GetRequests().Single().Body,"\"Stage\":\"Lead\"");
			CrmStatusPress crmStatusPressCorrection=CrmStatusRow.Correct(new CrmCorrection("It was already a patient","ExistingPatient"));
			rig.Client.Classify(1,crmStatusPressCorrection.Stage,null,crmStatusPressCorrection.IsCorrection);
			StringAssert.Contains(rig.Server.GetRequests().Last().Body,"\"IsCorrection\":true");
		}

		[TestMethod]
		public void CrmOneB_AssignedAndFollowUp_EachSentAloneWithTheWindowsETag() {
			using Rig rig=new Rig(x => x.AddContact("+15555550146","Alex","Sample","Lead"));
			CommVersioned<CommContact> commVersioned=rig.Client.GetContact(1);
			rig.Server.ClearRequests();
			commVersioned=rig.Client.UpdateContact(1,CrmContactUpdates.Assigned(commVersioned.Value,3)!,commVersioned.ETag);
			Assert.AreEqual("{\"AssignedUserNum\":3}",rig.Comm.LastContactUpdateBody,"Assigned to alone.");
			Assert.AreEqual("\"c1-v1\"",rig.Server.GetRequests().Single().GetHeader("If-Match"),"The ETag the window shows.");
			Assert.IsNull(CrmContactUpdates.Assigned(commVersioned.Value,3),"Unchanged: nothing to send.");
			DateTimeOffset dateTimeFollowUp=rig.Comm.ServerNow.AddDays(1);
			CommContactUpdate? commContactUpdate=CrmContactUpdates.FollowUp(dateTimeFollowUp,rig.Comm.ServerNow,out string problem);
			Assert.AreEqual("",problem);
			commVersioned=rig.Client.UpdateContact(1,commContactUpdate!,commVersioned.ETag);
			StringAssert.StartsWith(rig.Comm.LastContactUpdateBody,"{\"FollowUpAt\":");
			Assert.IsFalse(rig.Comm.LastContactUpdateBody.Contains("AssignedUserNum"),"Follow up alone.");
			rig.Client.UpdateContact(1,CrmContactUpdates.FollowUp(null,rig.Comm.ServerNow,out _)!,commVersioned.ETag);
			Assert.AreEqual("{\"FollowUpAt\":null}",rig.Comm.LastContactUpdateBody,"Clear: sent as null.");
			Assert.IsNull(CrmContactUpdates.FollowUp(rig.Comm.ServerNow.AddYears(3),rig.Comm.ServerNow,out string problemFar));
			Assert.AreNotEqual("",problemFar);
		}

		[TestMethod]
		public void CrmOneB_PutInInboxFromTheNoteBox_AndANoteOnAText() {
			using Rig rig=new Rig(x => x.AddContact("+15555550147","Alex","Sample","Lead"));
			CommNote commNote=rig.Client.CreateNote(1,"Call back after the holiday.",isPutInInbox:true);
			Assert.IsTrue(rig.Comm.GetItem(1).IsOpen);
			Assert.AreEqual("PutInInbox",rig.Comm.GetItem(1).Reason);
			Assert.AreEqual(commNote.NoteNum,rig.Comm.GetItem(1).NoteNum);
			rig.Client.CreateNote(1,"Sent the forms.",isPutInInbox:true,callNum:null,textNum:8);
			StringAssert.Contains(rig.Server.GetRequests().Last().Body,"\"TextNum\":8");
			Assert.IsFalse(rig.Server.GetRequests().Last().Body.Contains("PutInInbox"),"Only a general note goes in the inbox.");
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.CreateNote(1,"x",false,callNum:3,textNum:8));
		}

		[TestMethod]
		public void CrmOneB_RecentlyClosedPerItem_ReopenTheSelectedOne() {
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550148","Alex","Sample","Lead");
				x.AddInboxItem(1,"MissedCall",x.ServerNow.AddHours(-3),isOpen:false);
				x.AddInboxItem(1,"Voicemail",x.ServerNow.AddHours(-2),isOpen:false);
			});
			CommInboxList commInboxList=rig.Client.ListInbox(new CommInboxQuery { IsClosed=true,ClosedDays=4 });
			List<CrmClosedRow> listRows=CrmClosedWords.Build(commInboxList.Items,TimeZoneInfo.Utc,x => "",new Dictionary<long,CommCall>());
			Assert.AreEqual(2,listRows.Count,"One row per closed item, not one per contact.");
			Assert.AreEqual("Voicemail",listRows[0].Was,"Newest first.");
			rig.Client.ReopenItem(listRows[1].Item.InboxItemNum);
			Assert.IsTrue(rig.Comm.GetItem(listRows[1].Item.InboxItemNum).IsOpen,"The selected item, not the contact's latest.");
			Assert.IsFalse(rig.Comm.GetItem(listRows[0].Item.InboxItemNum).IsOpen);
		}

		[TestMethod]
		public void CrmOneB_RefreshWaitsForAnOpenBox_AtMostTwoMinutes_KeepingItsSeenAt() {
			DateTimeOffset dateTimeOpened=new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.FromHours(-8));
			Assert.IsFalse(CrmInboxBoxWait.IsWaiting(null,dateTimeOpened),"No box: the refresh reads.");
			Assert.IsTrue(CrmInboxBoxWait.IsWaiting(dateTimeOpened,dateTimeOpened.AddSeconds(90)));
			Assert.IsFalse(CrmInboxBoxWait.IsWaiting(dateTimeOpened,dateTimeOpened.AddMinutes(2)),"Not past two minutes.");
			using Rig rig=new Rig(x => {
				x.AddContact("+15555550149","Alex","Sample","Lead");
				x.AddInboxItem(1,"MissedCall",x.ServerNow.AddMinutes(-10));
			});
			CommInboxGridRow commInboxGridRowBox=CommInboxRows.Build(rig.Client.ListInbox(new CommInboxQuery()).Items,TimeZoneInfo.Utc,rig.Comm.ServerNow)[0];
			rig.Comm.ServerNow=rig.Comm.ServerNow.AddMinutes(3);//the list is read again past the two minutes; the box keeps its own row
			rig.Client.ListInbox(new CommInboxQuery());
			rig.Client.Handle(1,commInboxGridRowBox.ListOpenItemNums,"Left VM",commInboxGridRowBox.SeenAt);
			StringAssert.Contains(rig.Server.GetRequests().Last().Body,"\"SeenAt\":\"2026-11-29T10:00:00-08:00\"","The SeenAt the box was opened with.");
		}
		#endregion CRM-1b

		[TestMethod]
		public void NoTokenOrBodyInTheLog_OnlyTheConfiguredHost() {
			using Rig rig=new Rig(x => x.AddContact("+15555550120","Blake","Example"));
			rig.Comm.SetPermissions(UserNum);
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.GetContact(1));
			string log=string.Join("\n",rig.ListLog);
			Assert.IsFalse(log.Contains("Bearer") || log.Contains("at-") || log.Contains("Synthetic detail"),"The log: "+log);
			Assert.IsTrue(rig.Server.GetRequests().All(x => x.Host==rig.Server.Address));
		}
	}
}
