// CRM-1: the communication part of the fake OpenPMS API (docs/specs/crm.md, section 11.7), served by FakeApiServer when a test sets its Comm. In
// memory: contacts with an ETag per version, notes with revisions, inbox items, calls, voicemails and their audio, per-user permissions by the
// specification's x-permission names. Its server clock (ServerNow) can run apart from the workstation's. Synthetic data only: fictional people,
// 555-01xx numbers, example.com addresses.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeCommApi {
		private readonly object _lock=new object();
		private readonly FakeApiServer _fakeApiServer;
		private readonly Dictionary<long,CommContact> _dictContacts=new Dictionary<long,CommContact>();
		private readonly Dictionary<long,int> _dictContactVersions=new Dictionary<long,int>();
		private readonly Dictionary<long,CommNote> _dictNotes=new Dictionary<long,CommNote>();
		private readonly Dictionary<long,int> _dictNoteVersions=new Dictionary<long,int>();
		private readonly Dictionary<long,List<CommNoteRevision>> _dictRevisions=new Dictionary<long,List<CommNoteRevision>>();
		private readonly List<CommInboxItem> _listItems=new List<CommInboxItem>();
		private readonly List<CommCall> _listCalls=new List<CommCall>();
		private readonly List<CommVoicemail> _listVoicemails=new List<CommVoicemail>();
		private readonly List<CommTimelineEntry> _listTimeline=new List<CommTimelineEntry>();
		private readonly Dictionary<long,HashSet<string>> _dictUserPermissions=new Dictionary<long,HashSet<string>>();
		private long _contactNumLast;
		private long _noteNumLast;
		private long _inboxItemNumLast;

		///<summary>The server's clock: ServerDateTime of every list answer, and the time of what it records.</summary>
		public DateTimeOffset ServerNow { get; set; }=new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.FromHours(-8));
		public bool IsPartEnabled { get; set; }=true;
		///<summary>Operations the capabilities leave out (a server that serves only part of the communication part).</summary>
		public HashSet<string> OperationsOmitted { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The charts the duplicate check finds for each contact.</summary>
		public Dictionary<long,List<CommPatientCandidate>> DictCandidates { get; }=new Dictionary<long,List<CommPatientCandidate>>();
		///<summary>The audio answer of every recording and voicemail: its media type and bytes.</summary>
		public string AudioMediaType { get; set; }="audio/wav";
		public byte[] AudioBytes { get; set; }=MakeWav();
		///<summary>The body of the last updateCommContact, as sent.</summary>
		public string LastContactUpdateBody { get; private set; }="";
		public long PatNumNext { get; set; }=9001;
		///<summary>API-PIN2: the communication settings getCommSettings serves (the specification's defaults, two lead sources).</summary>
		public CommSettings Settings { get; }=new CommSettings { InboxClosedDays=4,InboxAmberMinutes=15,InboxRedMinutes=60,
			ExcludedUserNames=new List<string> { "webapp" },LeadSources=new List<string> { "Website","A friend" } };
		private int _settingsVersion=1;
		///<summary>The body of the last updateCommSettings, as sent.</summary>
		public string LastSettingsUpdateBody { get; private set; }="";
		///<summary>API-PIN2: the calls going on now (listCommLiveCalls), whether live calls are on and whether they can be seen now.</summary>
		public List<CommLiveCall> ListLiveCalls { get; }=new List<CommLiveCall>();
		public bool IsLiveCallsEnabled { get; set; }=true;
		public bool IsLiveCallsStale { get; set; }
		///<summary>The practice's own line numbers, which assignCommCallNumber refuses.</summary>
		public HashSet<string> PracticeLineNumbers { get; }=new HashSet<string>(StringComparer.Ordinal) { "+15555550199" };
		///<summary>False: list items carry no ETag of their own, as a server of the older specification answers.</summary>
		public bool IsListItemETagSent { get; set; }=true;

		public FakeCommApi(FakeApiServer fakeApiServer) {
			_fakeApiServer=fakeApiServer;
		}

		#region Data the tests set up
		///<summary>Grants a user exactly these permissions (the specification's names: CommContacts, PatientEdit, ...). A user never set has all.</summary>
		public void SetPermissions(long userNum,params string[] arrayPermissions) {
			lock(_lock) {
				_dictUserPermissions[userNum]=new HashSet<string>(arrayPermissions,StringComparer.Ordinal);
			}
		}

		public CommContact AddContact(string phone,string fName,string lName,string stage="New",long? patNum=null,bool isNoCallerId=false) {
			lock(_lock) {
				_contactNumLast++;
				CommContact commContact=new CommContact {
					ContactNum=_contactNumLast,
					Phone=isNoCallerId ? null : phone,
					IsNoCallerId=isNoCallerId,
					FName=fName=="" ? null : fName,
					LName=lName=="" ? null : lName,
					DisplayName=(fName+" "+lName).Trim()=="" ? phone : (fName+" "+lName).Trim(),
					Category=stage=="Lead" ? "Prospect" : "Unreviewed",
					Stage=stage,
					PatNum=patNum,
					DateTimeCreated=ServerNow.AddDays(-3),
					DateTimeLastInbound=ServerNow.AddHours(-1),
					CreatedFrom="Call",
					Contacted=new CommContactContacted { State="NotYet" },
					Booking=new CommContactBooking { State="None" },
				};
				_dictContacts[commContact.ContactNum]=commContact;
				_dictContactVersions[commContact.ContactNum]=1;
				return commContact;
			}
		}

		public CommInboxItem AddInboxItem(long contactNum,string reason,DateTimeOffset dateTimeLastEvent,bool isOpen=true) {
			lock(_lock) {
				_inboxItemNumLast++;
				CommInboxItem commInboxItem=new CommInboxItem { InboxItemNum=_inboxItemNumLast,ContactNum=contactNum,Reason=reason,IsOpen=isOpen,
					DateTimeOpened=dateTimeLastEvent,DateTimeLastEvent=dateTimeLastEvent,Resolution=isOpen ? null : "Handled",
					DateTimeResolved=isOpen ? (DateTimeOffset?)null : dateTimeLastEvent };
				_listItems.Add(commInboxItem);
				return commInboxItem;
			}
		}

		public void AddTimeline(CommTimelineEntry commTimelineEntry) {
			lock(_lock) {
				_listTimeline.Add(commTimelineEntry);
			}
		}

		public CommCall AddCall(long contactNum,string phone,bool hasRecording) {
			lock(_lock) {
				CommCall commCall=new CommCall { CallNum=_listCalls.Count+1,ContactNum=contactNum,Phone=phone,Direction="Inbound",State="Ended",
					Outcome="AnsweredByStaff",DateTimeStart=ServerNow.AddMinutes(-30),Duration="00:03:12",HasRecording=hasRecording,CallerName="ALEX SAMPLE",
					ContactName=ContactNameOf(contactNum) };
				_listCalls.Add(commCall);
				return commCall;
			}
		}

		public CommVoicemail AddVoicemail(long contactNum,string phone,bool isAvailable=true) {
			lock(_lock) {
				CommVoicemail commVoicemail=new CommVoicemail { VoicemailNum=_listVoicemails.Count+1,CallNum=1,ContactNum=contactNum,Phone=phone,
					Mailbox="Front desk",Duration="00:00:41",DateTimeLeft=ServerNow.AddMinutes(-20),IsAvailable=isAvailable,
					Transcript="Hi, this is a sample message about a cleaning.",ContactName=ContactNameOf(contactNum) };
				_listVoicemails.Add(commVoicemail);
				return commVoicemail;
			}
		}

		private string? ContactNameOf(long contactNum) {
			return _dictContacts.TryGetValue(contactNum,out CommContact? commContact) ? commContact.DisplayName : null;
		}

		///<summary>Makes a note another user's, as a note written on another computer.</summary>
		public void SetNoteAuthor(long noteNum,long authorUserNum) {
			lock(_lock) {
				_dictNotes[noteNum].AuthorUserNum=authorUserNum;
			}
		}

		///<summary>Changes the contact behind the program's back, as another computer would: its ETag moves on.</summary>
		public void ChangeContactElsewhere(long contactNum) {
			lock(_lock) {
				_dictContactVersions[contactNum]++;
			}
		}

		public CommContact GetContactStored(long contactNum) {
			lock(_lock) {
				return _dictContacts[contactNum];
			}
		}

		public bool HasContact(long contactNum) {
			lock(_lock) {
				return _dictContacts.ContainsKey(contactNum);
			}
		}

		public CommInboxItem GetItem(long inboxItemNum) {
			lock(_lock) {
				return _listItems.Single(x => x.InboxItemNum==inboxItemNum);
			}
		}

		///<summary>A short mono 8 kHz 16-bit PCM WAV of silence (synthetic).</summary>
		public static byte[] MakeWav() {
			int lengthData=800;
			byte[] arrayBytes=new byte[44+lengthData];
			void Ascii(int offset,string text) {
				for(int i=0;i<text.Length;i++) {
					arrayBytes[offset+i]=(byte)text[i];
				}
			}
			Ascii(0,"RIFF");
			BitConverter.GetBytes(36+lengthData).CopyTo(arrayBytes,4);
			Ascii(8,"WAVE");
			Ascii(12,"fmt ");
			BitConverter.GetBytes(16).CopyTo(arrayBytes,16);
			BitConverter.GetBytes((short)1).CopyTo(arrayBytes,20);
			BitConverter.GetBytes((short)1).CopyTo(arrayBytes,22);
			BitConverter.GetBytes(8000).CopyTo(arrayBytes,24);
			BitConverter.GetBytes(16000).CopyTo(arrayBytes,28);
			BitConverter.GetBytes((short)2).CopyTo(arrayBytes,32);
			BitConverter.GetBytes((short)16).CopyTo(arrayBytes,34);
			Ascii(36,"data");
			BitConverter.GetBytes(lengthData).CopyTo(arrayBytes,40);
			return arrayBytes;
		}
		#endregion Data the tests set up

		///<summary>Adds the communication part, every comm operation of the generated table but those omitted, to the capabilities.</summary>
		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			SystemPart systemPart=new SystemPart { Name="comm",Enabled=IsPartEnabled };
			List<string> listOperations=ApiOperations.All.Where(x => x.PathTemplate.StartsWith("/comm/",StringComparison.Ordinal))
				.Select(x => x.OperationId).Where(x => !OperationsOmitted.Contains(x)).ToList();
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/comm",Since="1.0",Operations=listOperations });
			systemCapabilities.Parts.Add(systemPart);
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path,long sessionNum) {
			long userNum=_fakeApiServer.GetUserNumOfSession(sessionNum);
			Dictionary<string,string> dictQuery=ParseQuery(recordedRequest.PathAndQuery);
			string[] arrayParts=path.Trim('/').Split('/');
			lock(_lock) {
				if(arrayParts.Length==3 && arrayParts[1]=="softphones") {
					return AnswerSoftphone(recordedRequest,userNum,method,ParseNum(arrayParts[2]));//CRM-3c: FakeCommApi.Softphones.cs
				}
				//CRM-3b: who is calling and the softphone's calls (FakeCommApi.PlacedCalls.cs).
				if(arrayParts.Length==3 && arrayParts[1]=="contacts" && arrayParts[2]=="Match" && method=="GET") {
					return Granted(userNum,"CommContacts") ?? MatchPhone(dictQuery);
				}
				if(arrayParts.Length>=2 && arrayParts[1]=="placedcalls") {
					return AnswerPlacedCalls(recordedRequest,userNum,method,arrayParts);
				}
				if(arrayParts.Length>=2 && (arrayParts[1]=="texts"|| arrayParts[1]=="optouts" || arrayParts[1]=="lines")) {
					return AnswerTexts(recordedRequest,userNum,method,arrayParts,dictQuery);//CRM-2: FakeCommApi.Texts.cs
				}
				switch(arrayParts.Length) {
					case 2 when arrayParts[1]=="contacts" && method=="GET":
						return Granted(userNum,"CommContacts") ?? ListContacts(dictQuery);
					case 2 when arrayParts[1]=="contacts" && method=="POST":
						return Granted(userNum,"CommContacts") ?? CreateContact(recordedRequest.Body);
					case 3 when arrayParts[1]=="contacts":
						return Granted(userNum,"CommContacts") ?? ContactOne(recordedRequest,method,ParseNum(arrayParts[2]));
					case 4 when arrayParts[1]=="contacts":
						return ContactAction(recordedRequest,userNum,method,ParseNum(arrayParts[2]),arrayParts[3],dictQuery);
					case 2 when arrayParts[1]=="notes" && method=="POST":
						return Granted(userNum,"CommContacts") ?? CreateNote(recordedRequest.Body,userNum);
					case 3 when arrayParts[1]=="notes":
						return Granted(userNum,"CommContacts") ?? NoteOne(recordedRequest,method,ParseNum(arrayParts[2]),userNum);
					case 4 when arrayParts[1]=="notes" && arrayParts[3]=="revisions":
						return Granted(userNum,"CommContacts") ?? Json(200,new ListCommNoteRevisionsResponse {
							Items=_dictRevisions.TryGetValue(ParseNum(arrayParts[2]),out List<CommNoteRevision>? listRevisions) ? listRevisions : new List<CommNoteRevision>() });
					case 2 when arrayParts[1]=="calls":
						return Granted(userNum,"CommContacts") ?? Json(200,new CommCallList { Items=Page(_listCalls,dictQuery),ServerDateTime=ServerNow });
					case 3 when arrayParts[1]=="calls" && arrayParts[2]=="Live":
						return Granted(userNum,"CommContacts") ?? Json(200,new CommLiveCallList { Items=IsLiveCallsEnabled && !IsLiveCallsStale
							? ListLiveCalls.ToList() : new List<CommLiveCall>(),IsEnabled=IsLiveCallsEnabled,IsStale=IsLiveCallsStale,
							DateTimeRead=IsLiveCallsEnabled ? ServerNow.AddSeconds(-2) : (DateTimeOffset?)null,ServerDateTime=ServerNow });
					case 4 when arrayParts[1]=="calls" && arrayParts[3]=="AssignNumber" && method=="POST":
						return Granted(userNum,"CommContacts") ?? AssignNumber(ParseNum(arrayParts[2]),recordedRequest.Body);
					case 2 when arrayParts[1]=="settings" && method=="GET":
						return Granted(userNum,"CommContacts") ?? JsonWithETag(200,Settings,SettingsETag());
					case 2 when arrayParts[1]=="settings" && method=="PUT":
						return Granted(userNum,"Setup") ?? UpdateSettings(recordedRequest);
					case 3 when arrayParts[1]=="calls":
						return Granted(userNum,"CommContacts") ?? Json(200,_listCalls.Single(x => x.CallNum==ParseNum(arrayParts[2])));
					case 4 when arrayParts[1]=="calls" && arrayParts[3]=="recording":
						return Granted(userNum,"CallRecordingListen") ?? Audio(_listCalls.Any(x => x.CallNum==ParseNum(arrayParts[2]) && x.HasRecording==true));
					case 2 when arrayParts[1]=="voicemails":
						return Json(200,new CommVoicemailList { Items=Page(_listVoicemails,dictQuery),ServerDateTime=ServerNow });
					case 4 when arrayParts[1]=="voicemails" && arrayParts[3]=="audio":
						return Audio(_listVoicemails.Any(x => x.VoicemailNum==ParseNum(arrayParts[2]) && x.IsAvailable!=false));
					case 2 when arrayParts[1]=="inbox" && method=="GET":
						return Granted(userNum,"CommContacts") ?? ListInbox(dictQuery);
					case 2 when arrayParts[1]=="inbox" && method=="POST":
						return Granted(userNum,"CommContacts") ?? PutInInbox(recordedRequest.Body,userNum);
					case 3 when arrayParts[1]=="inbox" && arrayParts[2]=="Count":
						return Granted(userNum,"CommContacts") ?? Count();
					case 5 when arrayParts[1]=="inbox" && arrayParts[2]=="items" && arrayParts[4]=="Reopen":
						return Granted(userNum,"CommContacts") ?? Reopen(ParseNum(arrayParts[3]));
					case 4 when arrayParts[1]=="inbox" && arrayParts[3]=="Handle":
						return Granted(userNum,"CommContacts") ?? Handle(ParseNum(arrayParts[2]),recordedRequest.Body,userNum);
					case 4 when arrayParts[1]=="inbox" && arrayParts[3]=="NotAFit":
						return Granted(userNum,"CommContacts") ?? NotAFit(ParseNum(arrayParts[2]),recordedRequest.Body);
					case 2 when arrayParts[1]=="status":
						GetCommStatusResponse getCommStatusResponse=new GetCommStatusResponse { ServerDateTime=ServerNow };
						getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="CallHistory",State="Ok",DateTimeLastSuccess=ServerNow });
						return Json(200,getCommStatusResponse);
				}
			}
			return Problem(404,"not_found","No such communication path.");
		}

		#region Contacts
		private (int,string,string,string,bool,bool) ListContacts(Dictionary<string,string> dictQuery) {
			IEnumerable<CommContact> enumerableContacts=_dictContacts.Values;
			if(dictQuery.TryGetValue("Q",out string? q)) {
				string digits=new string(q.Where(char.IsDigit).ToArray());
				enumerableContacts=enumerableContacts.Where(x => (x.DisplayName??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0
					|| (digits.Length>=3 && (x.Phone??"").Contains(digits)));
			}
			if(dictQuery.TryGetValue("Stage",out string? stage)) {
				//CRM-1b's Patient tab: Stage Patient lists new and existing patients (the specification's "Patient": a patient of either kind).
				enumerableContacts=stage=="Patient" ? enumerableContacts.Where(x => x.Stage=="NewPatient" || x.Stage=="ExistingPatient")
					: enumerableContacts.Where(x => x.Stage==stage);
			}
			if(dictQuery.TryGetValue("AssignedUserNum",out string? assigned)) {
				long assignedUserNum=ParseNum(assigned);
				enumerableContacts=enumerableContacts.Where(x => (x.AssignedUserNum??0)==assignedUserNum);
			}
			if(dictQuery.TryGetValue("PatNum",out string? patNum)) {
				enumerableContacts=enumerableContacts.Where(x => x.PatNum==ParseNum(patNum));
			}
			if(dictQuery.TryGetValue("Contacted",out string? contacted)) {
				enumerableContacts=enumerableContacts.Where(x => x.Contacted?.State==contacted);
			}
			if(dictQuery.TryGetValue("Booking",out string? booking)) {
				enumerableContacts=enumerableContacts.Where(x => x.Booking?.State==booking);
			}
			if(dictQuery.TryGetValue("ReferralSource",out string? referralSource)) {
				enumerableContacts=referralSource=="" ? enumerableContacts.Where(x => string.IsNullOrEmpty(x.ReferralSource))
					: enumerableContacts.Where(x => string.Equals(x.ReferralSource,referralSource,StringComparison.OrdinalIgnoreCase));
			}
			List<CommContact> listContacts=dictQuery.TryGetValue("Sort",out string? sort) && sort=="Source"
				? enumerableContacts.OrderBy(x => string.IsNullOrEmpty(x.ReferralSource)).ThenBy(x => x.ReferralSource,StringComparer.OrdinalIgnoreCase)
					.ThenByDescending(x => x.DateTimeLastInbound).ToList()
				: enumerableContacts.OrderBy(x => x.ContactNum).ToList();
			List<CommContact> listPage=Page(listContacts,dictQuery);
			foreach(CommContact commContact in listPage) {
				//A list item's own ETag: in a list only, never in the answer of a read of one contact.
				commContact.ETag=IsListItemETagSent ? ContactETag(commContact.ContactNum) : null;
				commContact.IsReferralSourceListed=string.IsNullOrEmpty(commContact.ReferralSource) ? (bool?)null
					: Settings.LeadSources!.Contains(commContact.ReferralSource!,StringComparer.OrdinalIgnoreCase);
			}
			(int,string,string,string,bool,bool) answer=Json(200,new CommContactList { Items=listPage,ServerDateTime=ServerNow });
			foreach(CommContact commContact in listPage) {
				commContact.ETag=null;
			}
			return answer;
		}

		private (int,string,string,string,bool,bool) CreateContact(string body) {
			CommContactCreate commContactCreate=JsonSerializer.Deserialize<CommContactCreate>(body,ApiJson.Options)!;
			string phone="+1"+new string(commContactCreate.Phone.Where(char.IsDigit).ToArray()).TrimStart('1');
			CommContact? commContactExisting=_dictContacts.Values.FirstOrDefault(x => x.Phone==phone);
			if(commContactExisting!=null) {
				return JsonWithETag(200,commContactExisting,ContactETag(commContactExisting.ContactNum));
			}
			_contactNumLast++;
			CommContact commContact=new CommContact { ContactNum=_contactNumLast,Phone=phone,FName=commContactCreate.FName,LName=commContactCreate.LName,
				DisplayName=((commContactCreate.FName??"")+" "+(commContactCreate.LName??"")).Trim(),Category="Unreviewed",Stage="New",
				DateTimeCreated=ServerNow,CreatedFrom="Staff" };
			_dictContacts[commContact.ContactNum]=commContact;
			_dictContactVersions[commContact.ContactNum]=1;
			return JsonWithETag(201,commContact,ContactETag(commContact.ContactNum));
		}

		private (int,string,string,string,bool,bool) ContactOne(RecordedRequest recordedRequest,string method,long contactNum) {
			if(!_dictContacts.TryGetValue(contactNum,out CommContact? commContact)) {
				return Problem(404,"not_found","No such contact.");
			}
			if(method=="GET") {
				return JsonWithETag(200,commContact,ContactETag(contactNum));
			}
			if(method!="PUT") {
				return Problem(405,"method_not_allowed","Not here.");
			}
			if(recordedRequest.GetHeader("If-Match")!=ContactETag(contactNum)) {
				return Problem(412,"precondition_failed","The contact changed since it was read.");
			}
			if(commContact.IsNoCallerId) {
				return Problem(409,"no_caller_id","The contact for callers with no caller ID has no details.");
			}
			LastContactUpdateBody=recordedRequest.Body;
			using(JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body)) {
				//API-PIN2: a lead source is one of the practice's (stored as the list spells it), the contact's own, or null; other text is refused.
				string? referralSourceNew=null;
				if(jsonDocument.RootElement.TryGetProperty("ReferralSource",out JsonElement jsonElementSource) && jsonElementSource.ValueKind==JsonValueKind.String) {
					string referralSource=jsonElementSource.GetString()!;
					referralSourceNew=Settings.LeadSources!.FirstOrDefault(x => string.Equals(x,referralSource,StringComparison.OrdinalIgnoreCase))
						?? (referralSource==commContact.ReferralSource ? referralSource : null);
					if(referralSourceNew==null) {
						return Problem(400,"validation_failed","The request is invalid.",new List<FieldError> { new FieldError { Field="ReferralSource",
							Code="not_a_lead_source",Message="Not one of the practice's lead sources." } });
					}
				}
				foreach(JsonProperty jsonProperty in jsonDocument.RootElement.EnumerateObject()) {
					bool isNull=jsonProperty.Value.ValueKind==JsonValueKind.Null;
					switch(jsonProperty.Name) {
						case "FName": commContact.FName=isNull ? null : jsonProperty.Value.GetString(); break;
						case "LName": commContact.LName=isNull ? null : jsonProperty.Value.GetString(); break;
						case "Email": commContact.Email=isNull ? null : jsonProperty.Value.GetString(); break;
						case "City": commContact.City=isNull ? null : jsonProperty.Value.GetString(); break;
						case "AssignedUserNum": commContact.AssignedUserNum=isNull ? (long?)null : jsonProperty.Value.GetInt64(); break;
						case "FollowUpAt": commContact.FollowUpAt=isNull ? (DateTimeOffset?)null : jsonProperty.Value.GetDateTimeOffset(); break;
						case "ReferralSource": commContact.ReferralSource=isNull ? null : referralSourceNew; break;
					}
				}
			}
			_dictContactVersions[contactNum]++;
			return JsonWithETag(200,commContact,ContactETag(contactNum));
		}

		private (int,string,string,string,bool,bool) ContactAction(RecordedRequest recordedRequest,long userNum,string method,long contactNum,string action,
			Dictionary<string,string> dictQuery)
		{
			if(!_dictContacts.TryGetValue(contactNum,out CommContact? commContact)) {
				return Problem(404,"not_found","No such contact.");
			}
			switch(action) {
				case "timeline":
					return Granted(userNum,"CommContacts") ?? Json(200,new CommTimelineList {
						Items=Page(_listTimeline.OrderByDescending(x => x.DateTime).ToList(),dictQuery),ServerDateTime=ServerNow });
				case "PatientMatches":
					return Granted(userNum,"CommContacts") ?? Json(200,new ListCommContactPatientMatchesResponse {
						Items=DictCandidates.TryGetValue(contactNum,out List<CommPatientCandidate>? listCandidates) ? listCandidates : new List<CommPatientCandidate>() });
				case "Classify": {
					(int,string,string,string,bool,bool)? denied=Granted(userNum,"CommContacts");
					if(denied!=null) {
						return denied.Value;
					}
					CommClassifyRequest commClassifyRequest=JsonSerializer.Deserialize<CommClassifyRequest>(recordedRequest.Body,ApiJson.Options)!;
					if(commContact.IsNoCallerId && commClassifyRequest.Stage!="New" && commClassifyRequest.Stage!="Spam" && commClassifyRequest.Stage!="Business") {
						return Problem(409,"no_caller_id","The contact for callers with no caller ID may only be New, Spam or Business.");
					}
					if(commClassifyRequest.Stage=="Lost" && string.IsNullOrEmpty(commClassifyRequest.LostReason)) {
						return Problem(422,"validation_failed","A lost lead needs the reason.");
					}
					commContact.Stage=commClassifyRequest.Stage=="Patient" ? "NewPatient" : commClassifyRequest.Stage;
					commContact.LostReason=commClassifyRequest.LostReason;
					//CRM-1c: sorting as spam or business closes what waits for the contact (crm.md 12.10's How words), so the inbox count drops.
					if(commClassifyRequest.Stage=="Spam" || commClassifyRequest.Stage=="Business") {
						CloseOpenItemsLocked(contactNum,commClassifyRequest.Stage=="Spam" ? "MarkedSpam" : "NotALead",userNum,x => true);
					}
					_dictContactVersions[contactNum]++;
					return JsonWithETag(200,commContact,ContactETag(contactNum));
				}
				case "Merge": {
					(int,string,string,string,bool,bool)? denied=Granted(userNum,"CommContacts");
					if(denied!=null) {
						return denied.Value;
					}
					if(recordedRequest.GetHeader("If-Match")!=ContactETag(contactNum)) {
						return Problem(412,"precondition_failed","The contact changed since it was read.");
					}
					MergeCommContactsRequest mergeCommContactsRequest=JsonSerializer.Deserialize<MergeCommContactsRequest>(recordedRequest.Body,ApiJson.Options)!;
					if(!_dictContacts.TryGetValue(mergeCommContactsRequest.FromContactNum,out CommContact? commContactFrom)) {
						return Problem(404,"not_found","No such contact to merge.");
					}
					commContact.OtherPhones=(commContact.OtherPhones??new List<string>()).Append(commContactFrom.Phone??"").ToList();
					_dictContacts.Remove(mergeCommContactsRequest.FromContactNum);
					_dictContactVersions[contactNum]++;
					return JsonWithETag(200,commContact,ContactETag(contactNum));
				}
				case "LinkPatient":
				case "UnlinkPatient": {
					(int,string,string,string,bool,bool)? denied=Granted(userNum,"PatientEdit");
					if(denied!=null) {
						return denied.Value;
					}
					if(recordedRequest.GetHeader("If-Match")!=ContactETag(contactNum)) {
						return Problem(412,"precondition_failed","The contact changed since it was read.");
					}
					if(action=="LinkPatient") {
						LinkCommContactPatientRequest linkCommContactPatientRequest=JsonSerializer.Deserialize<LinkCommContactPatientRequest>(recordedRequest.Body,
							ApiJson.Options)!;
						commContact.PatNum=linkCommContactPatientRequest.PatNum;
						commContact.LinkedHow="Linked";
					}
					else {
						commContact.PatNum=null;
						commContact.LinkedHow=null;
					}
					_dictContactVersions[contactNum]++;
					return JsonWithETag(200,commContact,ContactETag(contactNum));
				}
				case "CreatePatient": {
					(int,string,string,string,bool,bool)? denied=Granted(userNum,"PatientCreate");
					if(denied!=null) {
						return denied.Value;
					}
					CreateCommContactPatientRequest createCommContactPatientRequest=JsonSerializer.Deserialize<CreateCommContactPatientRequest>(
						recordedRequest.Body,ApiJson.Options)!;
					List<long> listCandidateNums=DictCandidates.TryGetValue(contactNum,out List<CommPatientCandidate>? listCandidatesNow)
						? listCandidatesNow.Select(x => x.PatNum).ToList() : new List<long>();
					if(listCandidateNums.Any(x => !createCommContactPatientRequest.ShownPatNums.Contains(x))) {
						return Problem(409,"duplicates_changed","A matching chart appeared since the check.");
					}
					if(commContact.PatNum!=null) {
						return Problem(409,"already_linked","The contact is already linked.");
					}
					commContact.PatNum=PatNumNext;
					commContact.LinkedHow="Created";
					commContact.Stage="NewPatient";
					_dictContactVersions[contactNum]++;
					return Json(201,new CreateCommContactPatientResponse { PatNum=PatNumNext,Contact=commContact,EmailLeftOut=commContact.Email!=null });
				}
			}
			return Problem(404,"not_found","No such contact action.");
		}

		private string ContactETag(long contactNum) {
			return "\"c"+contactNum.ToString(CultureInfo.InvariantCulture)+"-v"+_dictContactVersions[contactNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}
		#endregion Contacts

		#region Notes
		private (int,string,string,string,bool,bool) CreateNote(string body,long userNum) {
			CommNoteCreate commNoteCreate=JsonSerializer.Deserialize<CommNoteCreate>(body,ApiJson.Options)!;
			_noteNumLast++;
			CommNote commNote=new CommNote { NoteNum=_noteNumLast,ContactNum=commNoteCreate.ContactNum,CallNum=commNoteCreate.CallNum,AuthorUserNum=userNum,
				Body=commNoteCreate.Body,DateTimeCreated=ServerNow,RevisionCount=0 };
			_dictNotes[commNote.NoteNum]=commNote;
			_dictNoteVersions[commNote.NoteNum]=1;
			if(commNoteCreate.PutInInbox==true) {
				AddInboxItemLocked(commNoteCreate.ContactNum,"PutInInbox",commNote.NoteNum);
			}
			//CRM-1c: a note on an answered call closes the contact's "Answered: needs a note" item (Note written).
			if(commNoteCreate.CallNum!=null) {
				CloseOpenItemsLocked(commNoteCreate.ContactNum,"Noted",userNum,x => x.Reason=="CallNote");
			}
			return JsonWithETag(201,commNote,NoteETag(commNote.NoteNum));
		}

		///<summary>Closes the contact's open items that match, with the resolution, as the server does after an action.</summary>
		private void CloseOpenItemsLocked(long contactNum,string resolution,long userNum,Func<CommInboxItem,bool> funcMatch) {
			foreach(CommInboxItem commInboxItem in _listItems.Where(x => x.ContactNum==contactNum && x.IsOpen).Where(funcMatch)) {
				commInboxItem.IsOpen=false;
				commInboxItem.Resolution=resolution;
				commInboxItem.ResolvedByUserNum=userNum;
				commInboxItem.DateTimeResolved=ServerNow;
			}
		}

		private (int,string,string,string,bool,bool) NoteOne(RecordedRequest recordedRequest,string method,long noteNum,long userNum) {
			if(!_dictNotes.TryGetValue(noteNum,out CommNote? commNote)) {
				return Problem(404,"not_found","No such note.");
			}
			if(method=="GET") {
				return JsonWithETag(200,commNote,NoteETag(noteNum));
			}
			if(commNote.AuthorUserNum!=userNum && !Has(userNum,"CommlogEdit")) {
				return Problem(403,"not_author","Another user's note also needs Commlog Edit.");
			}
			if(recordedRequest.GetHeader("If-Match")!=NoteETag(noteNum)) {
				return Problem(412,"precondition_failed","The note changed since it was read.");
			}
			UpdateCommNoteRequest updateCommNoteRequest=JsonSerializer.Deserialize<UpdateCommNoteRequest>(recordedRequest.Body,ApiJson.Options)!;
			if(!_dictRevisions.TryGetValue(noteNum,out List<CommNoteRevision>? listRevisions)) {
				listRevisions=new List<CommNoteRevision>();
				_dictRevisions[noteNum]=listRevisions;
			}
			listRevisions.Insert(0,new CommNoteRevision { NoteNum=noteNum,Body=commNote.Body,DateTimeReplaced=ServerNow,ReplacedByUserNum=userNum });
			commNote.Body=updateCommNoteRequest.Body;
			commNote.RevisionCount=listRevisions.Count;
			_dictNoteVersions[noteNum]++;
			return JsonWithETag(200,commNote,NoteETag(noteNum));
		}

		private string NoteETag(long noteNum) {
			return "\"n"+noteNum.ToString(CultureInfo.InvariantCulture)+"-v"+_dictNoteVersions[noteNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}
		#endregion Notes

		#region Inbox
		private (int,string,string,string,bool,bool) ListInbox(Dictionary<string,string> dictQuery) {
			bool isClosed=dictQuery.TryGetValue("State",out string? state) && state=="Closed";
			List<CommInboxRow> listRows=new List<CommInboxRow>();
			foreach(IGrouping<long,CommInboxItem> grouping in _listItems.Where(x => x.IsOpen!=isClosed).GroupBy(x => x.ContactNum)) {
				if(!_dictContacts.TryGetValue(grouping.Key,out CommContact? commContact)) {
					continue;
				}
				listRows.Add(new CommInboxRow { Contact=commContact,Items=grouping.ToList(),DateTimeWaitingSince=grouping.Min(x => x.DateTimeOpened),
					LatestInboundSummary="Missed call" });
			}
			return Json(200,new CommInboxList { Items=listRows,ServerDateTime=ServerNow });
		}

		private (int,string,string,string,bool,bool) Count() {
			List<CommInboxItem> listOpen=_listItems.Where(x => x.IsOpen).ToList();
			return Json(200,new CountCommInboxResponse { Contacts=listOpen.Select(x => x.ContactNum).Distinct().Count(),Items=listOpen.Count,
				NewestItemNum=listOpen.Count==0 ? (long?)null : listOpen.Max(x => x.InboxItemNum),ServerDateTime=ServerNow });
		}

		private (int,string,string,string,bool,bool) PutInInbox(string body,long userNum) {
			PutCommContactInInboxRequest putCommContactInInboxRequest=JsonSerializer.Deserialize<PutCommContactInInboxRequest>(body,ApiJson.Options)!;
			_noteNumLast++;
			_dictNotes[_noteNumLast]=new CommNote { NoteNum=_noteNumLast,ContactNum=putCommContactInInboxRequest.ContactNum,AuthorUserNum=userNum,
				Body=putCommContactInInboxRequest.Note,DateTimeCreated=ServerNow };
			_dictNoteVersions[_noteNumLast]=1;
			return Json(201,AddInboxItemLocked(putCommContactInInboxRequest.ContactNum,"PutInInbox",_noteNumLast));
		}

		private CommInboxItem AddInboxItemLocked(long contactNum,string reason,long? noteNum) {
			_inboxItemNumLast++;
			CommInboxItem commInboxItem=new CommInboxItem { InboxItemNum=_inboxItemNumLast,ContactNum=contactNum,Reason=reason,IsOpen=true,
				DateTimeOpened=ServerNow,DateTimeLastEvent=ServerNow,NoteNum=noteNum };
			_listItems.Add(commInboxItem);
			return commInboxItem;
		}

		private (int,string,string,string,bool,bool) Reopen(long inboxItemNum) {
			CommInboxItem? commInboxItem=_listItems.FirstOrDefault(x => x.InboxItemNum==inboxItemNum);
			if(commInboxItem==null) {
				return Problem(404,"not_found","No such item.");
			}
			commInboxItem.IsOpen=true;
			commInboxItem.Resolution=null;
			commInboxItem.DateTimeResolved=null;
			return Json(200,commInboxItem);
		}

		///<summary>Closes the listed items as Handled, refusing with 409 changed_since_read when one had an event after SeenAt (by the server's clock).
		///</summary>
		private (int,string,string,string,bool,bool) Handle(long contactNum,string body,long userNum) {
			HandleCommInboxContactRequest handleCommInboxContactRequest=JsonSerializer.Deserialize<HandleCommInboxContactRequest>(body,ApiJson.Options)!;
			List<CommInboxItem> listItems=_listItems.Where(x => x.ContactNum==contactNum && handleCommInboxContactRequest.InboxItemNums.Contains(x.InboxItemNum))
				.ToList();
			if(listItems.Any(x => x.DateTimeLastEvent>handleCommInboxContactRequest.SeenAt)) {
				return Problem(409,"changed_since_read","An item had a new event after it was seen.");
			}
			foreach(CommInboxItem commInboxItem in listItems) {
				commInboxItem.IsOpen=false;
				commInboxItem.Resolution="Handled";
				commInboxItem.ResolvedByUserNum=userNum;
				commInboxItem.DateTimeResolved=ServerNow;
			}
			return Json(200,new CommInboxItemList { Items=listItems,ServerDateTime=ServerNow });
		}

		private (int,string,string,string,bool,bool) NotAFit(long contactNum,string body) {
			if(!_dictContacts.TryGetValue(contactNum,out CommContact? commContact)) {
				return Problem(404,"not_found","No such contact.");
			}
			MarkCommContactNotAFitRequest markCommContactNotAFitRequest=JsonSerializer.Deserialize<MarkCommContactNotAFitRequest>(body,ApiJson.Options)!;
			commContact.Stage="Lost";
			commContact.LostReason=markCommContactNotAFitRequest.LostReason;
			foreach(CommInboxItem commInboxItem in _listItems.Where(x => x.ContactNum==contactNum && x.IsOpen)) {
				commInboxItem.IsOpen=false;
				commInboxItem.Resolution="NotALead";
				commInboxItem.DateTimeResolved=ServerNow;
			}
			_dictContactVersions[contactNum]++;
			return Json(200,commContact);//no ETag, as the specification answers it
		}
		#endregion Inbox

		#region Settings and calls going on now (API-PIN2)
		private string SettingsETag() {
			return "\"s-v"+_settingsVersion.ToString(CultureInfo.InvariantCulture)+"\"";
		}

		///<summary>Only the fields sent change, each checked against the specification's limits (400 validation_failed with field errors, as the
		///service answers), then red after amber (422 red_not_after_amber, a field error on InboxRedMinutes).</summary>
		private (int,string,string,string,bool,bool) UpdateSettings(RecordedRequest recordedRequest) {
			if(recordedRequest.GetHeader("If-Match")!=SettingsETag()) {
				return Problem(412,"precondition_failed","The settings changed since they were read.");
			}
			LastSettingsUpdateBody=recordedRequest.Body;
			CommSettings commSettingsSent=JsonSerializer.Deserialize<CommSettings>(recordedRequest.Body,ApiJson.Options)!;
			List<FieldError> listFieldErrors=new List<FieldError>();
			void Range(string field,int? value,int minimum,int maximum) {
				if(value!=null && (value<minimum || value>maximum)) {
					listFieldErrors.Add(new FieldError { Field=field,Code="out_of_range",Message="Must be from "+minimum+" to "+maximum+"." });
				}
			}
			Range("InboxClosedDays",commSettingsSent.InboxClosedDays,1,60);
			Range("InboxAmberMinutes",commSettingsSent.InboxAmberMinutes,1,1440);
			Range("InboxRedMinutes",commSettingsSent.InboxRedMinutes,2,10080);
			Range("TextPollSeconds",commSettingsSent.TextPollSeconds,15,3600);
			bool isTextPollCleared;
			using(JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body)) {
				isTextPollCleared=jsonDocument.RootElement.TryGetProperty("TextPollSeconds",out JsonElement jsonElement) && jsonElement.ValueKind==JsonValueKind.Null;
			}
			if(commSettingsSent.LeadSources!=null && (commSettingsSent.LeadSources.Any(x => x.Length<1 || x.Length>100)
				|| commSettingsSent.LeadSources.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=commSettingsSent.LeadSources.Count))
			{
				listFieldErrors.Add(new FieldError { Field="LeadSources",Code="invalid",Message="Each lead source is 1 to 100 characters, and unique." });
			}
			if(listFieldErrors.Count>0) {
				return Problem(400,"validation_failed","The request is invalid.",listFieldErrors);
			}
			int amber=commSettingsSent.InboxAmberMinutes??Settings.InboxAmberMinutes??15;
			int red=commSettingsSent.InboxRedMinutes??Settings.InboxRedMinutes??60;
			if(red<=amber) {
				return Problem(422,"red_not_after_amber","The red threshold must be greater than the amber one.",new List<FieldError> {
					new FieldError { Field="InboxRedMinutes",Code="red_not_after_amber",Message="Must be greater than InboxAmberMinutes." } });
			}
			Settings.InboxClosedDays=commSettingsSent.InboxClosedDays??Settings.InboxClosedDays;
			Settings.InboxAmberMinutes=amber;
			Settings.InboxRedMinutes=red;
			Settings.TextPollSeconds=isTextPollCleared ? null : (commSettingsSent.TextPollSeconds??Settings.TextPollSeconds);
			Settings.ExcludedUserNames=commSettingsSent.ExcludedUserNames??Settings.ExcludedUserNames;
			Settings.LeadSources=commSettingsSent.LeadSources??Settings.LeadSources;
			Settings.DateTimeModified=ServerNow;
			_settingsVersion++;
			return JsonWithETag(200,Settings,SettingsETag());
		}

		///<summary>Moves a call to the number's contact (made when there is none); a practice line's own number is refused.</summary>
		private (int,string,string,string,bool,bool) AssignNumber(long callNum,string body) {
			CommCall? commCall=_listCalls.FirstOrDefault(x => x.CallNum==callNum);
			if(commCall==null) {
				return Problem(404,"not_found","No such call.");
			}
			AssignCommCallNumberRequest assignCommCallNumberRequest=JsonSerializer.Deserialize<AssignCommCallNumberRequest>(body,ApiJson.Options)!;
			string phone="+1"+new string(assignCommCallNumberRequest.Phone.Where(char.IsDigit).ToArray()).TrimStart('1');
			if(phone.Length!=12 || PracticeLineNumbers.Contains(phone)) {
				return Problem(422,"validation_failed","The request is invalid.",new List<FieldError> { new FieldError { Field="Phone",
					Code=phone.Length!=12 ? "invalid_phone" : "practice_line",Message=phone.Length!=12 ? "Not a phone number." : "That is one of the practice's own lines." } });
			}
			CommContact? commContact=_dictContacts.Values.FirstOrDefault(x => x.Phone==phone);
			if(commContact==null) {
				_contactNumLast++;
				commContact=new CommContact { ContactNum=_contactNumLast,Phone=phone,DisplayName=phone,Category="Unreviewed",Stage="New",
					DateTimeCreated=ServerNow,CreatedFrom="Call",Contacted=new CommContactContacted { State="NotYet" },Booking=new CommContactBooking { State="None" } };
				_dictContacts[commContact.ContactNum]=commContact;
				_dictContactVersions[commContact.ContactNum]=1;
			}
			commCall.ContactNum=commContact.ContactNum;
			commCall.Phone=phone;
			commCall.ContactName=commContact.DisplayName;
			return Json(200,commCall);
		}
		#endregion Settings and calls going on now

		#region Helpers
		///<summary>Null when the user has the permission; otherwise the 403 answer.</summary>
		private (int,string,string,string,bool,bool)? Granted(long userNum,string permission) {
			if(Has(userNum,permission)) {
				return null;
			}
			return Problem(403,"not_granted","Not permitted.");
		}

		private bool Has(long userNum,string permission) {
			return !_dictUserPermissions.TryGetValue(userNum,out HashSet<string>? hashSetPermissions) || hashSetPermissions.Contains(permission);
		}

		private (int,string,string,string,bool,bool) Audio(bool exists) {
			if(!exists) {
				return Problem(404,"not_found","The phone system no longer has it.");
			}
			//The bytes go through the answer as Base64 (FakeApiServer writes an audio/ answer's body decoded).
			return (200,Convert.ToBase64String(AudioBytes),"",AudioMediaType,false,false);
		}

		private static List<T> Page<T>(List<T> list,Dictionary<string,string> dictQuery) {
			int offset=dictQuery.TryGetValue("Offset",out string? textOffset) ? (int)ParseNum(textOffset) : 0;
			int limit=dictQuery.TryGetValue("Limit",out string? textLimit) ? (int)ParseNum(textLimit) : 100;
			return list.Skip(offset).Take(limit).ToList();
		}

		private static Dictionary<string,string> ParseQuery(string pathAndQuery) {
			Dictionary<string,string> dictQuery=new Dictionary<string,string>(StringComparer.Ordinal);
			int index=pathAndQuery.IndexOf('?');
			if(index<0) {
				return dictQuery;
			}
			foreach(string pair in pathAndQuery.Substring(index+1).Split('&',StringSplitOptions.RemoveEmptyEntries)) {
				string[] arrayPair=pair.Split('=',2);
				dictQuery[Uri.UnescapeDataString(arrayPair[0])]=arrayPair.Length>1 ? Uri.UnescapeDataString(arrayPair[1]) : "";
			}
			return dictQuery;
		}

		private static long ParseNum(string text) {
			return long.Parse(text,CultureInfo.InvariantCulture);
		}

		///<summary>The fake's answers write nulls, as a server following the specification does for a required property that is null (Next on the last
		///page, the no-caller-ID contact's Phone); the client's options leave nulls out of what it sends.</summary>
		private static readonly JsonSerializerOptions _jsonSerializerOptionsAnswers=CreateAnswerOptions();

		private static JsonSerializerOptions CreateAnswerOptions() {
			JsonSerializerOptions jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options);
			jsonSerializerOptions.DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.Never;
			jsonSerializerOptions.MakeReadOnly();
			return jsonSerializerOptions;
		}

		private static (int,string,string,string,bool,bool) Json(int status,object value) {
			return (status,JsonSerializer.Serialize(value,value.GetType(),_jsonSerializerOptionsAnswers),"","application/json; charset=utf-8",false,false);
		}

		private static (int,string,string,string,bool,bool) JsonWithETag(int status,object value,string eTag) {
			return (status,JsonSerializer.Serialize(value,value.GetType(),_jsonSerializerOptionsAnswers),eTag,"application/json; charset=utf-8",false,false);
		}

		private static (int,string,string,string,bool,bool) Problem(int status,string code,string title,List<FieldError>? listFieldErrors=null) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-comm-"+status,
				Detail="Synthetic detail that must never reach the log.",Errors=listFieldErrors };
			return (status,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
		}
		#endregion Helpers
	}
}
