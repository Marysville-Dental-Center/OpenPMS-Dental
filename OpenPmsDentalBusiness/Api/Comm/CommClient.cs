// CRM-1: the communication part's operations the CRM module uses (docs/specs/crm.md, section 11.6), one method each, synchronous through API-0's
// transport and the signed-in user's session. ETags for If-Match from the connection's ApiETags by resource path; Idempotency-Key on every create and
// action (the transport); problem details to the CRM's messages.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>What listCommContacts filters by. Null or empty: not sent.</summary>
	public sealed class CommContactQuery {
		public string? Q { get; set; }
		public string? Phone { get; set; }
		public string? Stage { get; set; }
		///<summary>A user's contacts; 0 for the unassigned ones; null for everyone's.</summary>
		public long? AssignedUserNum { get; set; }
		public bool IsFollowUpDue { get; set; }
		public long? PatNum { get; set; }
		///<summary>Heard (the API's default), Name, Added, FollowUp, Status or Source (by lead source, those with none last).</summary>
		public string? Sort { get; set; }
		///<summary>API-PIN2: the contacts with this lead source (ReferralSource, without regard to case). Null: not sent; "": sent empty, the contacts
		///with none.</summary>
		public string? ReferralSource { get; set; }
		///<summary>API-PIN2: Contacted.State, NotYet, Tried or Reached. Null or empty: not sent.</summary>
		public string? Contacted { get; set; }
		///<summary>API-PIN2: Booking.State, None, Scheduled or FirstVisitDone. Null or empty: not sent.</summary>
		public string? Booking { get; set; }
		public int Offset { get; set; }
		public int Limit { get; set; }=CommClient.PageSize;
	}

	///<summary>What listCommInbox filters by.</summary>
	public sealed class CommInboxQuery {
		public bool IsClosed { get; set; }
		///<summary>Closed in the last N days (1 to 30), for IsClosed.</summary>
		public int ClosedDays { get; set; }=4;
		public string? Reason { get; set; }
		public long? AssignedUserNum { get; set; }
		///<summary>Newest (the API's default) or Waiting.</summary>
		public string? Sort { get; set; }
		public int Offset { get; set; }
		public int Limit { get; set; }=CommClient.PageSize;
	}

	///<summary>What listCommCalls and listCommVoicemails filter by.</summary>
	public sealed class CommCallQuery {
		public long? ContactNum { get; set; }
		///<summary>Inbound or Outbound (calls only).</summary>
		public string? Direction { get; set; }
		public DateTimeOffset? From { get; set; }
		public DateTimeOffset? To { get; set; }
		public int Offset { get; set; }
		public int Limit { get; set; }=CommClient.PageSize;
	}

	///<summary>An object as read, with the ETag of that read ("" when the answer carried none): the window keeps the two together and sends that ETag
	///with its next update of the object (crm.md 11.6).</summary>
	public sealed class CommVersioned<T> where T:class {
		public T Value { get; }
		public string ETag { get; }

		public CommVersioned(T value,string eTag) {
			Value=value;
			ETag=eTag;
		}
	}

	///<summary>The CRM's calls to the communication part. Each method sends one request (an update whose ETag was never read reads the object first) and
	///throws ApiException: ApiForbiddenException for a 403 ("Not authorized for" the operation's permission), ApiPreconditionFailedException for a 412
	///(worded for the contact or note), ApiUnavailableException when the API is not answering. Thread-safe as the session and ApiETags are.</summary>
	public sealed class CommClient {
		///<summary>Items per page of every list (the API allows 1 to 1000).</summary>
		public const int PageSize=100;
		///<summary>The media types the audio operations answer with.</summary>
		public static readonly IReadOnlyList<string> AudioMediaTypes=Array.AsReadOnly(new[] { "audio/wav","audio/mpeg" });
		public const string MessageDuplicatesChanged="A chart that may be this person was added since the list was shown. Look at the list again.";
		public const string MessageChangedSinceRead="Something new arrived for this contact after you opened it. Look at it again before marking it "
			+"handled.";
		public const string MessageMerged="This contact was merged into another one.";
		public const string MessageNoteEditForbidden="Only the note's author, or a user with Commlog Edit, can change this note.";
		public const string MessageUserChanged="The signed-in user changed; the CRM request of the earlier user was not sent.";
		private readonly Func<ApiSession> _funcSession;
		private readonly ApiETags _apiETags;
		private readonly long _userNum;
		private readonly Func<long>? _funcCurrentUserNum;

		///<summary>funcSession gives the signed-in user's session (ApiConnection.GetSession in the program); apiETags is the connection's
		///(ApiConnection.ETags), the session's store, cleared at log off. userNum is the user this client serves and funcCurrentUserNum who is signed in
		///now (Security.CurUser in the program): a call made after a log off or user switch is refused before anything is sent (crm.md 11.1, review
		///finding 2). Null funcCurrentUserNum (the tests) skips that check.</summary>
		public CommClient(Func<ApiSession> funcSession,ApiETags apiETags,long userNum=0,Func<long>? funcCurrentUserNum=null) {
			_funcSession=funcSession;
			_apiETags=apiETags;
			_userNum=userNum;
			_funcCurrentUserNum=funcCurrentUserNum;
		}

		public static string ContactResource(long contactNum) {
			return "/comm/contacts/"+contactNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>The resource the communication settings' ETag is kept under.</summary>
		public const string SettingsResource="/comm/settings";

		public static string NoteResource(long noteNum) {
			return "/comm/notes/"+noteNum.ToString(CultureInfo.InvariantCulture);
		}

		#region Contacts
		public CommContactList ListContacts(CommContactQuery commContactQuery) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			AddText(listQuery,"Q",commContactQuery.Q);
			AddText(listQuery,"Phone",commContactQuery.Phone);
			AddText(listQuery,"Stage",commContactQuery.Stage);
			if(commContactQuery.AssignedUserNum!=null) {
				AddLong(listQuery,"AssignedUserNum",commContactQuery.AssignedUserNum.Value);
			}
			if(commContactQuery.IsFollowUpDue) {
				listQuery.Add(Pair("FollowUpDue","true"));
			}
			if(commContactQuery.PatNum!=null) {
				AddLong(listQuery,"PatNum",commContactQuery.PatNum.Value);
			}
			AddText(listQuery,"Contacted",commContactQuery.Contacted);
			AddText(listQuery,"Booking",commContactQuery.Booking);
			if(commContactQuery.ReferralSource!=null) {
				listQuery.Add(Pair("ReferralSource",commContactQuery.ReferralSource.Trim()));
			}
			AddText(listQuery,"Sort",commContactQuery.Sort);
			AddPage(listQuery,commContactQuery.Offset,commContactQuery.Limit);
			return Send<CommContactList>(new ApiCall(ApiOperations.ListCommContacts) { Query=listQuery }).Value!;
		}

		///<summary>Adds a contact for a number, or returns the number's contact when it has one (the API answers 200 then).</summary>
		public CommContact CreateContact(string phone,string? fName,string? lName) {
			CommContactCreate commContactCreate=new CommContactCreate { Phone=phone.Trim(),FName=EmptyToNull(fName),LName=EmptyToNull(lName) };
			ApiResponse<CommContact> apiResponse=Send<CommContact>(new ApiCall(ApiOperations.CreateCommContact) { Body=commContactCreate });
			Remember(ContactResource(apiResponse.Value!.ContactNum),apiResponse.ETag);
			return apiResponse.Value!;
		}

		///<summary>One contact with its ETag, which the window keeps with the contact it shows for that contact's next update (11.6). A 404 here means
		///merged away or gone (MessageMerged).</summary>
		public CommVersioned<CommContact> GetContact(long contactNum) {
			ApiResponse<CommContact> apiResponse;
			try {
				apiResponse=Send<CommContact>(new ApiCall(ApiOperations.GetCommContact) { PathValues=ContactPath(contactNum) });
			}
			catch(ApiException ex) when(ex.Status==404) {
				_apiETags.Forget(ContactResource(contactNum));
				throw new ApiException(ex.OperationId,404,ex.Code,ex.RequestId,MessageMerged,null,ex);
			}
			Remember(ContactResource(contactNum),apiResponse.ETag);
			return new CommVersioned<CommContact>(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>Sends the changed fields (and those to clear) with eTag, the ETag of the contact as the window shows it (never a newer one from the
		///store, review finding 9). Without one nothing is sent and the user is asked to open the contact again.</summary>
		public CommVersioned<CommContact> UpdateContact(long contactNum,CommContactUpdate commContactUpdate,string eTag) {
			if(commContactUpdate.CountFieldsSent()==0) {
				throw new ArgumentException("Nothing to change.",nameof(commContactUpdate));
			}
			string resource=ContactResource(contactNum);
			ApiCall apiCall=new ApiCall(ApiOperations.UpdateCommContact) { PathValues=ContactPath(contactNum),Body=commContactUpdate,
				IfMatch=RequireETag(eTag,"contact",ApiOperations.UpdateCommContact) };
			return SendKeepingETag<CommContact>(apiCall,resource,"contact");
		}

		///<summary>Sorts the contact into a stage (Lost needs lostReason). Classify takes no If-Match; its answer carries the new ETag.</summary>
		public CommVersioned<CommContact> Classify(long contactNum,string stage,string? lostReason,bool isCorrection) {
			if(stage=="Lost" && string.IsNullOrEmpty(lostReason)) {
				throw new ArgumentException("A lost lead needs the reason.",nameof(lostReason));
			}
			CommClassifyRequest commClassifyRequest=new CommClassifyRequest { Stage=stage,LostReason=stage=="Lost" ? lostReason : null,
				IsCorrection=isCorrection ? (bool?)true : null };
			ApiCall apiCall=new ApiCall(ApiOperations.ClassifyCommContact) { PathValues=ContactPath(contactNum),Body=commClassifyRequest };
			return SendKeepingETag<CommContact>(apiCall,ContactResource(contactNum),"contact");
		}

		///<summary>Merges fromContactNum into contactNum, with eTag of contactNum as the window shows it; the merged contact's ETag is forgotten.</summary>
		public CommVersioned<CommContact> Merge(long contactNum,long fromContactNum,string eTag) {
			if(contactNum==fromContactNum) {
				throw new ArgumentException("A contact cannot be merged into itself.",nameof(fromContactNum));
			}
			string resource=ContactResource(contactNum);
			ApiCall apiCall=new ApiCall(ApiOperations.MergeCommContacts) { PathValues=ContactPath(contactNum),
				Body=new MergeCommContactsRequest { FromContactNum=fromContactNum },IfMatch=RequireETag(eTag,"contact",ApiOperations.MergeCommContacts) };
			CommVersioned<CommContact> commVersioned=SendKeepingETag<CommContact>(apiCall,resource,"contact");
			_apiETags.Forget(ContactResource(fromContactNum));
			return commVersioned;
		}

		public List<CommPatientCandidate> ListPatientMatches(long contactNum) {
			return Send<ListCommContactPatientMatchesResponse>(new ApiCall(ApiOperations.ListCommContactPatientMatches) {
				PathValues=ContactPath(contactNum) }).Value!.Items;
		}

		public CommVersioned<CommContact> LinkPatient(long contactNum,long patNum,bool setGuarantor,string eTag) {
			string resource=ContactResource(contactNum);
			ApiCall apiCall=new ApiCall(ApiOperations.LinkCommContactPatient) { PathValues=ContactPath(contactNum),
				Body=new LinkCommContactPatientRequest { PatNum=patNum,SetGuarantor=setGuarantor },
				IfMatch=RequireETag(eTag,"contact",ApiOperations.LinkCommContactPatient) };
			return SendKeepingETag<CommContact>(apiCall,resource,"contact");
		}

		public CommVersioned<CommContact> UnlinkPatient(long contactNum,string eTag) {
			string resource=ContactResource(contactNum);
			ApiCall apiCall=new ApiCall(ApiOperations.UnlinkCommContactPatient) { PathValues=ContactPath(contactNum),
				IfMatch=RequireETag(eTag,"contact",ApiOperations.UnlinkCommContactPatient) };
			return SendKeepingETag<CommContact>(apiCall,resource,"contact");
		}

		///<summary>Creates a chart from the contact and links it. listShownPatNums are the charts the duplicate check showed; a chart added meanwhile is a
		///409 with MessageDuplicatesChanged. The contact's ETag is forgotten (the answer carries none): read it again.</summary>
		public CreateCommContactPatientResponse CreatePatient(long contactNum,IEnumerable<long> listShownPatNums) {
			ApiCall apiCall=new ApiCall(ApiOperations.CreateCommContactPatient) { PathValues=ContactPath(contactNum),
				Body=new CreateCommContactPatientRequest { ShownPatNums=listShownPatNums.ToList() } };
			try {
				ApiResponse<CreateCommContactPatientResponse> apiResponse=Send<CreateCommContactPatientResponse>(apiCall);
				_apiETags.Forget(ContactResource(contactNum));
				return apiResponse.Value!;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code=="duplicates_changed") {
				throw new ApiException(ex.OperationId,409,ex.Code,ex.RequestId,MessageDuplicatesChanged,null,ex);
			}
		}

		///<summary>A page of the contact's timeline, newest first. More pages back with offset (crm.md 11.5): Before is exclusive and would skip
		///entries sharing the oldest shown time, so it is only for a caller that wants entries strictly before a moment.</summary>
		public CommTimelineList ListTimeline(long contactNum,int offset=0,int limit=PageSize,DateTimeOffset? before=null) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(before!=null) {
				listQuery.Add(Pair("Before",FormatDateTime(before.Value)));
			}
			AddPage(listQuery,offset,limit);
			return Send<CommTimelineList>(new ApiCall(ApiOperations.ListCommContactTimeline) { PathValues=ContactPath(contactNum),Query=listQuery }).Value!;
		}
		#endregion Contacts

		#region Notes
		///<summary>Adds a note to the contact, or to one of its calls (callNum) or texts (textNum, CRM-1b); isPutInInbox also opens a PutInInbox item (a
		///general note only).</summary>
		public CommNote CreateNote(long contactNum,string body,bool isPutInInbox,long? callNum=null,long? textNum=null) {
			if(callNum!=null && textNum!=null) {
				throw new ArgumentException("A note is on a call or on a text, not both.",nameof(textNum));
			}
			CommNoteCreate commNoteCreate=new CommNoteCreate { ContactNum=contactNum,Body=body,CallNum=callNum,TextNum=textNum,
				PutInInbox=isPutInInbox && callNum==null && textNum==null ? (bool?)true : null };
			ApiResponse<CommNote> apiResponse=Send<CommNote>(new ApiCall(ApiOperations.CreateCommNote) { Body=commNoteCreate });
			Remember(NoteResource(apiResponse.Value!.NoteNum),apiResponse.ETag);
			return apiResponse.Value!;
		}

		///<summary>One note with its ETag, which the note window keeps for the edit.</summary>
		public CommVersioned<CommNote> GetNote(long noteNum) {
			ApiResponse<CommNote> apiResponse=Send<CommNote>(new ApiCall(ApiOperations.GetCommNote) { PathValues=NotePath(noteNum) });
			Remember(NoteResource(noteNum),apiResponse.ETag);
			return new CommVersioned<CommNote>(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>Replaces the note's text with eTag, the note's as the window read it; the old text becomes a revision. A 403 says who may change it
		///(MessageNoteEditForbidden), not the operation's two permissions.</summary>
		public CommVersioned<CommNote> UpdateNote(long noteNum,string body,string eTag) {
			string resource=NoteResource(noteNum);
			ApiCall apiCall=new ApiCall(ApiOperations.UpdateCommNote) { PathValues=NotePath(noteNum),Body=new UpdateCommNoteRequest { Body=body },
				IfMatch=RequireETag(eTag,"note",ApiOperations.UpdateCommNote) };
			try {
				return SendKeepingETag<CommNote>(apiCall,resource,"note");
			}
			catch(ApiForbiddenException ex) when(!DataConnectionBase.ApiTls.IsCertificateNotRegistered(ex.Code)) {
				throw new ApiForbiddenException(ex.OperationId,ex.Code,ex.RequestId,MessageNoteEditForbidden);
			}
		}

		public List<CommNoteRevision> ListNoteRevisions(long noteNum) {
			return Send<ListCommNoteRevisionsResponse>(new ApiCall(ApiOperations.ListCommNoteRevisions) { PathValues=NotePath(noteNum) }).Value!.Items;
		}
		#endregion Notes

		#region Calls and voicemail
		public CommCallList ListCalls(CommCallQuery commCallQuery) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(commCallQuery.ContactNum!=null) {
				AddLong(listQuery,"ContactNum",commCallQuery.ContactNum.Value);
			}
			AddText(listQuery,"Direction",commCallQuery.Direction);
			AddTimes(listQuery,commCallQuery);
			AddPage(listQuery,commCallQuery.Offset,commCallQuery.Limit);
			return Send<CommCallList>(new ApiCall(ApiOperations.ListCommCalls) { Query=listQuery }).Value!;
		}

		public CommCall GetCall(long callNum) {
			return Send<CommCall>(new ApiCall(ApiOperations.GetCommCall) { PathValues=new Dictionary<string,long> { { "CallNum",callNum } } }).Value!;
		}

		///<summary>The call's recording, in memory (Listen to Call Recordings; the API checks it). A 404: the phone system no longer has it.</summary>
		public ApiMedia GetCallRecording(long callNum) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetCommCallRecording) { PathValues=new Dictionary<string,long> { { "CallNum",callNum } } };
			return SendForMedia(apiCall);
		}

		public CommVoicemailList ListVoicemails(CommCallQuery commCallQuery) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(commCallQuery.ContactNum!=null) {
				AddLong(listQuery,"ContactNum",commCallQuery.ContactNum.Value);
			}
			AddTimes(listQuery,commCallQuery);
			AddPage(listQuery,commCallQuery.Offset,commCallQuery.Limit);
			return Send<CommVoicemailList>(new ApiCall(ApiOperations.ListCommVoicemails) { Query=listQuery }).Value!;
		}

		///<summary>The voicemail's audio, in memory (no permission; the API records the first listen per user).</summary>
		public ApiMedia GetVoicemailAudio(long voicemailNum) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetCommVoicemailAudio) {
				PathValues=new Dictionary<string,long> { { "VoicemailNum",voicemailNum } } };
			return SendForMedia(apiCall);
		}

		///<summary>A media call; its 404 is worded as the phone system no longer having it (never as a merged contact, review finding 12).</summary>
		private ApiMedia SendForMedia(ApiCall apiCall) {
			CheckUser(apiCall.Operation);
			try {
				return _funcSession().SendForMedia(apiCall,AudioMediaTypes);
			}
			catch(ApiException ex) when(ex.Status==404) {
				throw new ApiException(ex.OperationId,404,ex.Code,ex.RequestId,CommAudio.MessageGone,null,ex);
			}
		}
		#endregion Calls and voicemail

		#region Inbox
		public CommInboxList ListInbox(CommInboxQuery commInboxQuery) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(commInboxQuery.IsClosed) {
				listQuery.Add(Pair("State","Closed"));
				AddLong(listQuery,"ClosedDays",Math.Max(1,Math.Min(30,commInboxQuery.ClosedDays)));
			}
			AddText(listQuery,"Reason",commInboxQuery.Reason);
			if(commInboxQuery.AssignedUserNum!=null) {
				AddLong(listQuery,"AssignedUserNum",commInboxQuery.AssignedUserNum.Value);
			}
			AddText(listQuery,"Sort",commInboxQuery.Sort);
			AddPage(listQuery,commInboxQuery.Offset,commInboxQuery.Limit);
			return Send<CommInboxList>(new ApiCall(ApiOperations.ListCommInbox) { Query=listQuery }).Value!;
		}

		public CountCommInboxResponse CountInbox() {
			return Send<CountCommInboxResponse>(new ApiCall(ApiOperations.CountCommInbox)).Value!;
		}

		public CommInboxItem PutInInbox(long contactNum,string note) {
			return Send<CommInboxItem>(new ApiCall(ApiOperations.PutCommContactInInbox) {
				Body=new PutCommContactInInboxRequest { ContactNum=contactNum,Note=note } }).Value!;
		}

		public CommInboxItem ReopenItem(long inboxItemNum) {
			return Send<CommInboxItem>(new ApiCall(ApiOperations.ReopenCommInboxItem) {
				PathValues=new Dictionary<string,long> { { "InboxItemNum",inboxItemNum } } }).Value!;
		}

		///<summary>Closes the items the user saw as Handled, with the note. dateTimeSeen is when the user loaded them; something newer is a 409 with
		///MessageChangedSinceRead.</summary>
		public CommInboxItemList Handle(long contactNum,IEnumerable<long> listInboxItemNums,string note,DateTimeOffset dateTimeSeen) {
			HandleCommInboxContactRequest handleCommInboxContactRequest=new HandleCommInboxContactRequest {
				InboxItemNums=listInboxItemNums.ToList(),Note=note,SeenAt=dateTimeSeen };
			if(handleCommInboxContactRequest.InboxItemNums.Count==0) {
				throw new ArgumentException("No inbox item to close.",nameof(listInboxItemNums));
			}
			try {
				return Send<CommInboxItemList>(new ApiCall(ApiOperations.HandleCommInboxContact) { PathValues=ContactPath(contactNum),
					Body=handleCommInboxContactRequest }).Value!;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code=="changed_since_read") {
				throw new ApiException(ex.OperationId,409,ex.Code,ex.RequestId,MessageChangedSinceRead,null,ex);
			}
		}

		public CommContact NotAFit(long contactNum,string lostReason,string? note) {
			MarkCommContactNotAFitRequest markCommContactNotAFitRequest=new MarkCommContactNotAFitRequest { LostReason=lostReason,Note=EmptyToNull(note) };
			CommContact commContact=Send<CommContact>(new ApiCall(ApiOperations.MarkCommContactNotAFit) { PathValues=ContactPath(contactNum),
				Body=markCommContactNotAFitRequest }).Value!;
			_apiETags.Forget(ContactResource(contactNum));
			return commContact;
		}
		#endregion Inbox

		public GetCommStatusResponse GetStatus() {
			return Send<GetCommStatusResponse>(new ApiCall(ApiOperations.GetCommStatus)).Value!;
		}

		#region Settings and calls going on now (API-PIN2, openpms-api-mode.md 3.12; for CRM-1b)
		///<summary>The communication part's practice settings (lead sources, the inbox's wait colours, ...) with their ETag, kept under SettingsResource for
		///UpdateSettings.</summary>
		public CommVersioned<CommSettings> GetSettings() {
			ApiResponse<CommSettings> apiResponse=Send<CommSettings>(new ApiCall(ApiOperations.GetCommSettings));
			Remember(SettingsResource,apiResponse.ETag);
			return new CommVersioned<CommSettings>(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>Changes the settings: commSettingsChanged is a new body with only the fields to change (only the fields sent change; DateTimeModified is
		///read-only and never sent), with eTag of the settings as the window read them. listNullFields: the fields set back to no value (only
		///TextPollSeconds may be null: the server then chooses). A 412 is worded for the settings; a 422 carries the field errors (red_not_after_amber when
		///InboxRedMinutes would not be greater than InboxAmberMinutes).</summary>
		public CommVersioned<CommSettings> UpdateSettings(CommSettings commSettingsChanged,string eTag,IReadOnlyCollection<string>? listNullFields=null) {
			CommSettings commSettings=new CommSettings { InboxClosedDays=commSettingsChanged.InboxClosedDays,
				InboxAmberMinutes=commSettingsChanged.InboxAmberMinutes,InboxRedMinutes=commSettingsChanged.InboxRedMinutes,
				TextPollSeconds=commSettingsChanged.TextPollSeconds,
				ExcludedUserNames=commSettingsChanged.ExcludedUserNames?.ToList(),LeadSources=commSettingsChanged.LeadSources?.ToList() };
			List<string> listNulls=(listNullFields??Array.Empty<string>()).Distinct(StringComparer.Ordinal).ToList();
			if(listNulls.Any(x => x!="TextPollSeconds")) {
				throw new ArgumentException("Only TextPollSeconds may be set to no value.",nameof(listNullFields));
			}
			if(commSettings.InboxClosedDays==null && commSettings.InboxAmberMinutes==null && commSettings.InboxRedMinutes==null
				&& commSettings.TextPollSeconds==null && commSettings.ExcludedUserNames==null && commSettings.LeadSources==null && listNulls.Count==0)
			{
				throw new ArgumentException("Nothing to change.",nameof(commSettingsChanged));
			}
			ApiCall apiCall=new ApiCall(ApiOperations.UpdateCommSettings) { Body=commSettings,NullFields=listNulls.Count==0 ? null : listNulls,
				IfMatch=RequireETag(eTag,"communication setting",ApiOperations.UpdateCommSettings) };
			return SendKeepingETag<CommSettings>(apiCall,SettingsResource,"communication setting");
		}

		///<summary>The calls going on now (IsEnabled false: live calls are off; IsStale: they cannot be seen right now).</summary>
		public CommLiveCallList ListLiveCalls() {
			return Send<CommLiveCallList>(new ApiCall(ApiOperations.ListCommLiveCalls)).Value!;
		}

		///<summary>Moves a call of the contact for callers with no caller ID to the number given (its contact, made when there is none). A 422 carries the
		///server's reason (a practice line's own number, a number that is not one).</summary>
		public CommCall AssignCallNumber(long callNum,string phone) {
			if(string.IsNullOrWhiteSpace(phone)) {
				throw new ArgumentException("No number.",nameof(phone));
			}
			return Send<CommCall>(new ApiCall(ApiOperations.AssignCommCallNumber) { PathValues=new Dictionary<string,long> { { "CallNum",callNum } },
				Body=new AssignCommCallNumberRequest { Phone=phone.Trim() } }).Value!;
		}
		#endregion Settings and calls going on now

		#region Texts, opt-outs and lines (CRM-2, crm.md 14.12)
		///<summary>The media types a text's picture is read as (getCommTextMedia): anything else is refused as a whole (14.6).</summary>
		public static readonly IReadOnlyList<string> PictureMediaTypes=Array.AsReadOnly(new[] { "image/jpeg","image/png","image/gif" });
		///<summary>The media type of a picture sent with a text: the program sends JPEG only (CommTextPicture makes it).</summary>
		public static readonly IReadOnlyList<string> PictureSendMediaTypes=Array.AsReadOnly(new[] { "image/jpeg" });
		///<summary>sendCommText's time limit: a picture is slow to upload (API-0's 30 seconds are for other calls).</summary>
		public static readonly TimeSpan SendTextTimeout=TimeSpan.FromSeconds(150);
		public const string MessagePictureGone="The text service no longer has this picture.";

		///<summary>A page of texts, newest first (listCommTexts): a contact's (ContactNum), or a patient's (PatNum); with dateTStamp, only those changed
		///since (a refresh).</summary>
		public CommTextList ListTexts(long? contactNum,long? patNum,DateTimeOffset? dateTStamp=null,int offset=0,int limit=PageSize) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(contactNum!=null) {
				AddLong(listQuery,"ContactNum",contactNum.Value);
			}
			if(patNum!=null) {
				AddLong(listQuery,"PatNum",patNum.Value);
			}
			if(dateTStamp!=null) {
				listQuery.Add(Pair("DateTStamp",FormatDateTime(dateTStamp.Value)));
			}
			AddPage(listQuery,offset,limit);
			return Send<CommTextList>(new ApiCall(ApiOperations.ListCommTexts) { Query=listQuery }).Value!;
		}

		public CommText GetText(long textNum) {
			return Send<CommText>(new ApiCall(ApiOperations.GetCommText) { PathValues=TextPath(textNum) }).Value!;
		}

		///<summary>Whether a text to the contact (contactNum) or the patient (patNum) would go now, and why not (checkCommTextable, 14.4).</summary>
		public CommSendCheck CheckTextable(long? contactNum,long? patNum) {
			if((contactNum==null)==(patNum==null)) {
				throw new ArgumentException("Check a contact or a patient.",nameof(contactNum));
			}
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			AddLong(listQuery,contactNum!=null ? "ContactNum" : "PatNum",(contactNum??patNum)!.Value);
			return Send<CommSendCheck>(new ApiCall(ApiOperations.CheckCommTextable) { Query=listQuery }).Value!;
		}

		///<summary>Sends a text (sendCommText, 14.5) with the draft's own Idempotency-Key, so the same draft sent again after a lost answer gets the
		///first attempt's answer back (IsReplayed), never a second text. With a picture (a JPEG, CommTextPicture) the body goes as multipart/form-data:
		///the Text JSON part and the Picture part. Waits up to SendTextTimeout. Throws ApiException (ApiUnavailableException when no answer came: the
		///text may have gone).</summary>
		public CommTextSendAnswer SendText(CommTextSend commTextSend,string idempotencyKey,byte[]? arrayPictureJpeg=null) {
			if(string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length>80) {
				throw new ArgumentException("A text needs its draft's Idempotency-Key (at most 80 characters).",nameof(idempotencyKey));
			}
			int countTargets=(commTextSend.ContactNum!=null ? 1 : 0)+(commTextSend.PatNum!=null ? 1 : 0)+(string.IsNullOrEmpty(commTextSend.Phone) ? 0 : 1);
			if(countTargets!=1) {
				throw new ArgumentException("A text goes to one contact, patient or number.",nameof(commTextSend));
			}
			ApiCall apiCall=new ApiCall(ApiOperations.SendCommText) { Body=commTextSend,IdempotencyKey=idempotencyKey,Timeout=SendTextTimeout };
			ApiResponse<CommText> apiResponse;
			if(arrayPictureJpeg==null) {
				apiResponse=Send<CommText>(apiCall);
			}
			else {
				apiCall.FilePart=new ApiFilePart("Picture","image/jpeg",arrayPictureJpeg);
				apiCall.MultipartJsonName="Text";
				CheckUser(apiCall.Operation);
				apiResponse=_funcSession().SendMultipart<CommText>(apiCall,PictureSendMediaTypes);
			}
			return new CommTextSendAnswer(apiResponse.Value!,apiResponse.IsReplayed);
		}

		///<summary>A text's picture, in memory (getCommTextMedia: JPEG, PNG or GIF, at most the transport's 16 MB; anything else refused as a whole).
		///</summary>
		public ApiMedia GetTextMedia(long textNum,int mediaIndex) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetCommTextMedia) { PathValues=new Dictionary<string,long> { { "TextNum",textNum },
				{ "MediaIndex",mediaIndex } } };
			CheckUser(apiCall.Operation);
			try {
				return _funcSession().SendForMedia(apiCall,PictureMediaTypes);
			}
			catch(ApiException ex) when(ex.Status==404) {
				throw new ApiException(ex.OperationId,404,ex.Code,ex.RequestId,MessagePictureGone,null,ex);
			}
		}

		///<summary>Records that the number asked not to be texted (createCommOptOut, Text, OptedOut; 14.8). Only a START texted from the number undoes it.
		///</summary>
		public CommOptOut RecordTextOptOut(string phone,string? note) {
			if(string.IsNullOrWhiteSpace(phone)) {
				throw new ArgumentException("No number.",nameof(phone));
			}
			string? noteTrimmed=EmptyToNull(note);
			if(noteTrimmed!=null && noteTrimmed.Length>255) {
				throw new ArgumentException("How they asked is at most 255 characters.",nameof(note));
			}
			return Send<CommOptOut>(new ApiCall(ApiOperations.CreateCommOptOut) {
				Body=new CommOptOutCreate { Channel="Text",Address=phone.Trim(),State="OptedOut",Note=noteTrimmed } }).Value!;
		}

		///<summary>Whether a number is opted out now, and since when (getCommOptOutStatus; Unknown when the list cannot be read).</summary>
		public CommOptOutStatus GetOptOutStatus(string address) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { Pair("Address",address.Trim()) };
			return Send<CommOptOutStatus>(new ApiCall(ApiOperations.GetCommOptOutStatus) { Query=listQuery }).Value!;
		}

		///<summary>The practice's lines (listCommLines): the texting lines, the default one, each one's picture limit.</summary>
		public List<CommLine> ListLines() {
			return Send<CommLineList>(new ApiCall(ApiOperations.ListCommLines)).Value!.Items;
		}

		///<summary>The shared text templates (listWorkflowTemplates, JobNum 0, Channel Text; 14.18 answer 2), one page.</summary>
		public List<WorkflowTemplate> ListTextTemplates() {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { Pair("JobNum","0"),Pair("Channel","Text") };
			AddPage(listQuery,0,PageSize);
			return Send<WorkflowTemplateList>(new ApiCall(ApiOperations.ListWorkflowTemplates) { Query=listQuery }).Value!.Items;
		}

		///<summary>A template filled for a patient (previewWorkflowTemplate with PatNum), never sample values: patNum is required.</summary>
		public WorkflowTemplatePreview FillTemplate(long templateNum,long patNum) {
			if(patNum<=0) {
				throw new ArgumentException("A template is filled for a chart only.",nameof(patNum));
			}
			return Send<WorkflowTemplatePreview>(new ApiCall(ApiOperations.PreviewWorkflowTemplate) {
				PathValues=new Dictionary<string,long> { { "TemplateNum",templateNum } },Body=new WorkflowTemplatePreviewRequest { PatNum=patNum } }).Value!;
		}

		///<summary>The quiet hours (getWorkflowCalendar) of a clinic, or the practice's (clinicNum null).</summary>
		public WorkflowCalendar GetCalendar(long? clinicNum) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(clinicNum>0) {
				AddLong(listQuery,"ClinicNum",clinicNum!.Value);
			}
			return Send<WorkflowCalendar>(new ApiCall(ApiOperations.GetWorkflowCalendar) { Query=listQuery }).Value!;
		}

		private static Dictionary<string,long> TextPath(long textNum) {
			return new Dictionary<string,long> { { "TextNum",textNum } };
		}
		#endregion Texts, opt-outs and lines

		#region Who is calling and the softphone's calls (CRM-3b, crm.md 13)
		///<summary>Who a number belongs to (matchCommPhoneNumber): its contact, the patients and businesses with it, whether it is a practice line.
		///timeout: the call's own time limit (the incoming-call notice's 3 seconds), null for the transport's.</summary>
		public CommPhoneMatch MatchPhone(string phone,TimeSpan? timeout=null) {
			if(string.IsNullOrWhiteSpace(phone)) {
				throw new ArgumentException("No number.",nameof(phone));
			}
			string phoneTrimmed=phone.Trim();
			if(phoneTrimmed.Length>32) {
				throw new ArgumentException("A number is at most 32 characters.",nameof(phone));
			}
			return Send<CommPhoneMatch>(new ApiCall(ApiOperations.MatchCommPhoneNumber) { Query=new List<KeyValuePair<string,string>> { Pair("Phone",phoneTrimmed) },
				Timeout=timeout }).Value!;
		}

		///<summary>Records a call this workstation's softphone is about to place (Outbound: ContactNum or Phone) or has just answered (Inbound: the live
		///call's CallNum), with its Idempotency-Key, so a retried create never makes two records. Answers with the record and its ETag.</summary>
		public CommVersioned<CommPlacedCall> CreatePlacedCall(CommPlacedCallCreate commPlacedCallCreate,string idempotencyKey,TimeSpan? timeout=null) {
			if(string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length>80) {
				throw new ArgumentException("A placed call needs its own Idempotency-Key (at most 80 characters).",nameof(idempotencyKey));
			}
			if(commPlacedCallCreate.ContactNum!=null && !string.IsNullOrEmpty(commPlacedCallCreate.Phone)) {
				throw new ArgumentException("A placed call names its contact or its number, not both.",nameof(commPlacedCallCreate));
			}
			ApiResponse<CommPlacedCall> apiResponse=Send<CommPlacedCall>(new ApiCall(ApiOperations.CreateCommPlacedCall) { Body=commPlacedCallCreate,
				IdempotencyKey=idempotencyKey,Timeout=timeout });
			return new CommVersioned<CommPlacedCall>(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>Reports a call's answer or end, or a hidden caller's number (updateCommPlacedCall, If-Match). Throws ApiPreconditionFailedException
		///(412: read it again), ApiException 409 (already ended) and the others.</summary>
		public CommVersioned<CommPlacedCall> UpdatePlacedCall(long placedCallNum,CommPlacedCallUpdate commPlacedCallUpdate,string eTag,TimeSpan? timeout=null) {
			ApiResponse<CommPlacedCall> apiResponse=Send<CommPlacedCall>(new ApiCall(ApiOperations.UpdateCommPlacedCall) { PathValues=PlacedCallPath(placedCallNum),
				Body=commPlacedCallUpdate,IfMatch=RequireETag(eTag,"call",ApiOperations.UpdateCommPlacedCall),Timeout=timeout });
			return new CommVersioned<CommPlacedCall>(apiResponse.Value!,apiResponse.ETag);
		}

		public CommVersioned<CommPlacedCall> GetPlacedCall(long placedCallNum,TimeSpan? timeout=null) {
			ApiResponse<CommPlacedCall> apiResponse=Send<CommPlacedCall>(new ApiCall(ApiOperations.GetCommPlacedCall) { PathValues=PlacedCallPath(placedCallNum),
				Timeout=timeout });
			return new CommVersioned<CommPlacedCall>(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>This workstation's softphone record (getCommSoftphone); null when the API has none for it (404).</summary>
		public CommSoftphone? GetSoftphone(long computerNum,TimeSpan? timeout=null) {
			try {
				return Send<CommSoftphone>(new ApiCall(ApiOperations.GetCommSoftphone) { PathValues=new Dictionary<string,long> { { "ComputerNum",computerNum } },
					Timeout=timeout }).Value;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		private static Dictionary<string,long> PlacedCallPath(long placedCallNum) {
			return new Dictionary<string,long> { { "PlacedCallNum",placedCallNum } };
		}
		#endregion Who is calling and the softphone's calls

		#region Helpers
		private ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			CheckUser(apiCall.Operation);
			return _funcSession().Send<T>(apiCall);
		}

		///<summary>Refuses a call made for a user who is no longer signed in (a call still in flight at a log off or user switch), before anything is
		///sent, so it cannot open a session for the next user before that user's permission check (crm.md 11.1, review finding 2).</summary>
		private void CheckUser(ApiOperation apiOperation) {
			if(_funcCurrentUserNum!=null && _funcCurrentUserNum()!=_userNum) {
				throw new ApiConfigurationException(MessageUserChanged);
			}
		}

		///<summary>Sends an update or action on one object and returns it with the answer's ETag (kept in the session's store too); a 412 is worded for
		///what ("contact", "note"). An answer without an ETag returns "": the window reads the object again before its next update.</summary>
		private CommVersioned<T> SendKeepingETag<T>(ApiCall apiCall,string resource,string what) where T:class {
			ApiResponse<T> apiResponse;
			try {
				apiResponse=Send<T>(apiCall);
			}
			catch(ApiPreconditionFailedException ex) {
				_apiETags.Forget(resource);
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
			}
			if(apiResponse.ETag=="") {
				_apiETags.Forget(resource);
			}
			else {
				_apiETags.Remember(resource,apiResponse.ETag);
			}
			return new CommVersioned<T>(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>The window's ETag for the object it shows. None ("": never read, or the last answer carried none): nothing is sent, and the user is
		///asked to open it again.</summary>
		private static string RequireETag(string eTag,string what,ApiOperation apiOperation) {
			if(string.IsNullOrEmpty(eTag)) {
				throw new ApiPreconditionFailedException(apiOperation.OperationId,"not_read","",what);
			}
			return eTag;
		}

		private void Remember(string resource,string eTag) {
			if(eTag!="") {
				_apiETags.Remember(resource,eTag);
			}
		}

		private static Dictionary<string,long> ContactPath(long contactNum) {
			return new Dictionary<string,long> { { "ContactNum",contactNum } };
		}

		private static Dictionary<string,long> NotePath(long noteNum) {
			return new Dictionary<string,long> { { "NoteNum",noteNum } };
		}

		private static KeyValuePair<string,string> Pair(string key,string value) {
			return new KeyValuePair<string,string>(key,value);
		}

		private static void AddText(List<KeyValuePair<string,string>> listQuery,string key,string? value) {
			if(!string.IsNullOrWhiteSpace(value)) {
				listQuery.Add(Pair(key,value!.Trim()));
			}
		}

		private static void AddLong(List<KeyValuePair<string,string>> listQuery,string key,long value) {
			listQuery.Add(Pair(key,value.ToString(CultureInfo.InvariantCulture)));
		}

		private static void AddPage(List<KeyValuePair<string,string>> listQuery,int offset,int limit) {
			if(offset>0) {
				AddLong(listQuery,"Offset",offset);
			}
			AddLong(listQuery,"Limit",Math.Max(1,Math.Min(1000,limit)));
		}

		private static void AddTimes(List<KeyValuePair<string,string>> listQuery,CommCallQuery commCallQuery) {
			if(commCallQuery.From!=null) {
				listQuery.Add(Pair("From",FormatDateTime(commCallQuery.From.Value)));
			}
			if(commCallQuery.To!=null) {
				listQuery.Add(Pair("To",FormatDateTime(commCallQuery.To.Value)));
			}
		}

		///<summary>A time as the specification's date-time: ISO 8601 with its offset, invariant digits.</summary>
		public static string FormatDateTime(DateTimeOffset dateTimeOffset) {
			return dateTimeOffset.ToString("yyyy-MM-dd'T'HH:mm:sszzz",CultureInfo.InvariantCulture);
		}

		private static string? EmptyToNull(string? text) {
			return string.IsNullOrWhiteSpace(text) ? null : text!.Trim();
		}
		#endregion Helpers
	}
}
