// CRM-1: the CRM's words and times for people (docs/specs/crm.md, sections 11.2 and 11.6): phone numbers, stages, reasons, outcomes, durations, the
// practice's wall-clock time; the contact card's checks and its update; the timeline's and the inbox's rows. No window, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>What people read. The API's enum values are kept as strings (the specification adds values within v1); an unknown one is shown as it
	///is.</summary>
	public static partial class CommFormat {
		public const string NoCallerId="(no caller ID)";
		public static readonly IReadOnlyList<string> Stages=Array.AsReadOnly(new[] { "New","Lead","NewPatient","ExistingPatient","Lost","Spam","Business" });
		///<summary>The stages Classify takes, in the order the card offers them ("Patient": a lead becomes a new patient, anyone else an existing one).
		///</summary>
		public static readonly IReadOnlyList<string> StagesToSortAs=Array.AsReadOnly(new[] { "New","Lead","Patient","Lost","Spam","Business" });
		public static readonly IReadOnlyList<string> LostReasons=Array.AsReadOnly(new[] { "InNetworkOnly","PublicCoverage","InsuranceNotTaken",
			"TreatmentNotOffered","TooFar","Cost","ChoseElsewhere","NoResponse","Other" });
		public static readonly IReadOnlyList<string> InboxReasons=Array.AsReadOnly(new[] { "NewNumber","MissedCall","AnsweredByService","Voicemail",
			"InboundText","RepeatHangup","FollowUpDue","CallNote","PutInInbox","IncomingFax","WebMessage" });

		///<summary>A number as the practice reads it: a North American E.164 number as (555) 555-0123, any other as the API gives it, none as "(no caller
		///ID)".</summary>
		public static string FormatPhone(string? phone) {
			if(string.IsNullOrWhiteSpace(phone)) {
				return NoCallerId;
			}
			string text=phone!.Trim();
			if(text.Length==12 && text.StartsWith("+1",StringComparison.Ordinal) && text.Substring(2).All(x => x>='0' && x<='9')) {
				return "("+text.Substring(2,3)+") "+text.Substring(5,3)+"-"+text.Substring(8,4);
			}
			return text;
		}

		///<summary>A stage as its status (crm.md 12.10, the words staff know from the practice's CRM website): New, Lead, Patient (new patient), Patient
		///(already a patient), Not going ahead, Spam, Business.</summary>
		public static string StageText(string? stage) {
			switch(stage) {
				case null: return "";
				case "NewPatient": return "Patient (new patient)";
				case "ExistingPatient": return "Patient (already a patient)";
				case "Patient": return "Patient";
				case "Lost": return "Not going ahead";
				default: return stage;
			}
		}

		///<summary>The contact's status, a Not going ahead with its reason in brackets: "Not going ahead (Cost)".</summary>
		public static string StatusText(CommContact commContact) {
			string text=StageText(commContact.Stage);
			if(commContact.Stage=="Lost" && !string.IsNullOrEmpty(commContact.LostReason)) {
				text+=" ("+LostReasonText(commContact.LostReason)+")";
			}
			return text;
		}

		///<summary>What a status means (the Status buttons' and labels' tool tips, crm.md 12.10).</summary>
		public static string StatusMeaning(string? stage) {
			switch(stage) {
				case "New": return "New: not sorted yet.";
				case "Lead": return "Lead: could become a new patient.";
				case "Patient":
				case "NewPatient":
				case "ExistingPatient": return "Patient: a lead who booked, or a number already a patient.";
				case "Lost": return "Not going ahead: a lead who will not book; nothing of theirs comes to the inbox until they call or text again.";
				case "Spam": return "Spam: sales calls, robocalls and the like.";
				case "Business": return "Business: a lab, an insurer, a pharmacy; not a lead.";
				default: return "";
			}
		}

		///<summary>The lost reasons that mean the practice was not a fit (the first group of the reason list).</summary>
		public static readonly IReadOnlyList<string> LostReasonsNotAFit=Array.AsReadOnly(new[] { "InNetworkOnly","PublicCoverage","InsuranceNotTaken",
			"TreatmentNotOffered","TooFar" });
		///<summary>The lost reasons that were the person's own choice (the second group).</summary>
		public static readonly IReadOnlyList<string> LostReasonsTheirChoice=Array.AsReadOnly(new[] { "Cost","ChoseElsewhere","NoResponse","Other" });
		public const string LostGroupNotAFit="Not a good fit for us";
		public const string LostGroupTheirChoice="Their choice";

		public static string LostReasonText(string? lostReason) {
			switch(lostReason) {
				case null: return "";
				case "InNetworkOnly": return "Wants in-network only";
				case "PublicCoverage": return "Public coverage we don't take";
				case "InsuranceNotTaken": return "Insurance we don't take";
				case "TreatmentNotOffered": return "Treatment we don't offer";
				case "TooFar": return "Too far away";
				case "Cost": return "Cost";
				case "ChoseElsewhere": return "Chose another office";
				case "NoResponse": return "Stopped responding";
				case "Other": return "Other (see notes)";
				default: return lostReason;
			}
		}

		public static string InboxReasonText(string? reason) {
			switch(reason) {
				case null: return "";
				case "NewNumber": return "New number to sort";
				case "MissedCall": return "Missed call";
				case "AnsweredByService": return "Answering service took the call";
				case "Voicemail": return "Voicemail";
				case "InboundText": return "Text";
				case "RepeatHangup": return "Called twice, hung up";
				case "FollowUpDue": return "Follow-up due";
				case "CallNote": return "Answered: needs a note";
				case "PutInInbox": return "Put in inbox";
				case "IncomingFax": return "Fax";
				case "WebMessage": return "Web message";
				default: return reason;
			}
		}

		///<summary>A text from the server, cleaned for showing (control characters removed, at most maxLength): the windows' use of the transport's
		///cleaning (the server's text is untrusted).</summary>
		public static string Clean(string? text,int maxLength) {
			return ApiTransport.CleanText(text,maxLength);
		}

		///<summary>A short date as people read it ("Nov 28"), in the current culture.</summary>
		public static string ShortDateText(DateTimeOffset dateTimeOffset,TimeZoneInfo timeZoneInfo) {
			return ToPractice(dateTimeOffset,timeZoneInfo).ToString("MMM d",CultureInfo.CurrentCulture);
		}

		///<summary>A moment in a list's narrow column (CRM-1b), in the practice's time: "10:42 AM" today, "Nov 28 10:42 AM" this year, the short date and
		///time otherwise; "" for none.</summary>
		public static string CompactDateTimeText(DateTimeOffset? dateTimeOffset,TimeZoneInfo timeZoneInfo,DateTimeOffset now) {
			if(dateTimeOffset==null) {
				return "";
			}
			DateTime dateTime=ToPractice(dateTimeOffset.Value,timeZoneInfo);
			DateTime dateTimeNow=ToPractice(now,timeZoneInfo);
			string time=dateTime.ToString("t",CultureInfo.CurrentCulture);
			if(dateTime.Date==dateTimeNow.Date) {
				return time;
			}
			if(dateTime.Year==dateTimeNow.Year) {
				return dateTime.ToString("MMM d",CultureInfo.CurrentCulture)+" "+time;
			}
			return dateTime.ToString("d",CultureInfo.CurrentCulture)+" "+time;
		}

		///<summary>A time of day as people read it ("10:42 AM"), in the practice's time.</summary>
		public static string TimeText(DateTimeOffset dateTimeOffset,TimeZoneInfo timeZoneInfo) {
			return ToPractice(dateTimeOffset,timeZoneInfo).ToString("t",CultureInfo.CurrentCulture);
		}

		///<summary>Reached (crm.md 12.10): "Not reached yet", "Called Nov 28, no answer", "Reached Nov 28"; "" when the server does not send it.</summary>
		public static string ReachedText(CommContact commContact,TimeZoneInfo timeZoneInfo) {
			CommContactFact? commContactFact=CommExtras.GetContacted(commContact);
			if(commContactFact==null) {
				return "";
			}
			string date=commContactFact.DateTime==null ? "" : " "+ShortDateText(commContactFact.DateTime.Value,timeZoneInfo);
			switch(commContactFact.State) {
				case "NotYet": return "Not reached yet";
				case "Tried": return "Called"+date+", no answer";
				case "Reached": return "Reached"+date;
				default: return commContactFact.State;
			}
		}

		///<summary>Booked (crm.md 12.10): "Not booked", "Booked Mar 4", "First visit Dec 1"; "" when the server does not send it.</summary>
		public static string BookedText(CommContact commContact,TimeZoneInfo timeZoneInfo) {
			CommContactFact? commContactFact=CommExtras.GetBooking(commContact);
			if(commContactFact==null) {
				return "";
			}
			string date=commContactFact.DateTime==null ? "" : " "+ShortDateText(commContactFact.DateTime.Value,timeZoneInfo);
			switch(commContactFact.State) {
				case "None": return "Not booked";
				case "Scheduled": return "Booked"+date;
				case "FirstVisitDone": return "First visit"+date;
				default: return commContactFact.State;
			}
		}

		///<summary>The program's chart: the patient's name as the OpenPMS API gives it, with its number, "Sampleton, Alex, Patient #1234"
		///(NAMES-2, record-names-2.md, section 6.1); "Patient #1234" when the API gives no name. Never another program's name.</summary>
		public static string ChartText(long patNum,string? patientName) {
			string patient="Patient #"+patNum.ToString(CultureInfo.InvariantCulture);
			string name=Clean(patientName,200).Trim();
			return name=="" ? patient : name+", "+patient;
		}

		public static string ResolutionText(string? resolution) {
			switch(resolution) {
				case null: return "";
				case "Responded": return "Called or texted back";
				case "Booked": return "Booked";
				case "Handled": return "Handled";
				case "MarkedSpam": return "Spam";
				case "NotALead": return "Not a lead";
				case "FollowUpChanged": return "Follow-up changed";
				case "Noted": return "Noted";
				case "Filed": return "Filed";
				default: return resolution;
			}
		}

		public static string OutcomeText(string? outcome) {
			switch(outcome) {
				case null: return "";
				case "GreetingHangup": return "Hung up at the greeting";
				case "RingHangup": return "Not answered";
				case "AnsweredByService": return "Answering service";
				case "AnsweredByStaff": return "Answered";
				case "MenuVoicemail":
				case "DirectVoicemail": return "Voicemail";
				case "MenuVoicemailEmpty":
				case "DirectVoicemailEmpty": return "Reached voicemail, no message";
				case "OutboundAnswered": return "Answered";
				case "OutboundUnanswered": return "Not answered";
				case "Other": return "Other";
				default: return outcome;
			}
		}

		public static string KindText(string? kind) {
			switch(kind) {
				case null: return "";
				case "PlacedCall": return "Placed call";
				case "Email": return "E-mail";
				case "InboxItem": return "Inbox";
				default: return kind;
			}
		}

		public static string DirectionText(string? direction) {
			switch(direction) {
				case "Inbound": return "In";
				case "Outbound": return "Out";
				default: return direction??"";
			}
		}

		///<summary>"00:03:12" (the specification's duration-hms) as 3:12, "01:03:12" as 1:03:12; anything else as it is.</summary>
		public static string DurationText(string? duration) {
			if(string.IsNullOrWhiteSpace(duration)) {
				return "";
			}
			string[] arrayParts=duration!.Trim().Split(':');
			if(arrayParts.Length!=3 || !arrayParts.All(x => x.Length>0 && x.All(c => c>='0' && c<='9'))) {
				return duration.Trim();
			}
			int hours=int.Parse(arrayParts[0],CultureInfo.InvariantCulture);
			int minutes=int.Parse(arrayParts[1],CultureInfo.InvariantCulture);
			string seconds=arrayParts[2].PadLeft(2,'0');
			if(hours>0) {
				return hours.ToString(CultureInfo.InvariantCulture)+":"+minutes.ToString("00",CultureInfo.InvariantCulture)+":"+seconds;
			}
			return minutes.ToString(CultureInfo.InvariantCulture)+":"+seconds;
		}

		///<summary>The practice's time zone from capabilities' IANA name; the workstation's zone when the name is empty or unknown here (logged once by the
		///caller's actionLog).</summary>
		public static TimeZoneInfo ResolveTimeZone(string? name,Action<string>? actionLog) {
			if(!string.IsNullOrWhiteSpace(name) && TimeZoneInfo.TryFindSystemTimeZoneById(name!.Trim(),out TimeZoneInfo? timeZoneInfo)) {
				return timeZoneInfo;
			}
			actionLog?.Invoke("The practice time zone '"+(name??"")+"' is not known on this computer; the CRM shows this computer's time.");
			return TimeZoneInfo.Local;
		}

		///<summary>The practice's wall-clock time of a moment.</summary>
		public static DateTime ToPractice(DateTimeOffset dateTimeOffset,TimeZoneInfo timeZoneInfo) {
			return TimeZoneInfo.ConvertTime(dateTimeOffset,timeZoneInfo).DateTime;
		}

		///<summary>The moment of a practice wall-clock time (a time that does not exist in a spring-forward gap moves on by the gap).</summary>
		public static DateTimeOffset FromPractice(DateTime dateTimeWall,TimeZoneInfo timeZoneInfo) {
			DateTime dateTimeUnspecified=DateTime.SpecifyKind(dateTimeWall,DateTimeKind.Unspecified);
			if(timeZoneInfo.IsInvalidTime(dateTimeUnspecified)) {
				dateTimeUnspecified=dateTimeUnspecified.AddHours(1);
			}
			TimeSpan timeSpanOffset=timeZoneInfo.GetUtcOffset(dateTimeUnspecified);
			return new DateTimeOffset(dateTimeUnspecified,timeSpanOffset);
		}

		///<summary>A moment as people read it, in the practice's time: the current culture's short date and short time; "" for none.</summary>
		public static string DateTimeText(DateTimeOffset? dateTimeOffset,TimeZoneInfo timeZoneInfo) {
			if(dateTimeOffset==null) {
				return "";
			}
			DateTime dateTime=ToPractice(dateTimeOffset.Value,timeZoneInfo);
			return dateTime.ToString("d",CultureInfo.CurrentCulture)+" "+dateTime.ToString("t",CultureInfo.CurrentCulture);
		}

		///<summary>The name to show for a contact: the API's DisplayName, else the caller ID name, else the number.</summary>
		public static string ContactName(CommContact commContact) {
			if(!string.IsNullOrWhiteSpace(commContact.DisplayName)) {
				return commContact.DisplayName!.Trim();
			}
			if(!string.IsNullOrWhiteSpace(commContact.CallerName)) {
				return commContact.CallerName!.Trim();
			}
			return FormatPhone(commContact.Phone);
		}

		///<summary>The module's banner from comm/status (11.2): the first source that is stale or failing, said as what the inbox may be missing; ""
		///when every source is fine or turned off.</summary>
		public static string StatusBannerText(GetCommStatusResponse getCommStatusResponse,TimeZoneInfo timeZoneInfo) {
			foreach(CommSourceStatus commSourceStatus in getCommStatusResponse.Sources) {
				if(commSourceStatus.State!="Stale" && commSourceStatus.State!="Failing") {
					continue;
				}
				string what;
				string missing;
				bool isPlural=false;//"The texts have", "The faxes have"; the others "has"
				switch(commSourceStatus.Source) {
					case "CallHistory": what="The phone system's call history"; missing="calls"; break;
					case "LiveCalls": what="The phone system's live calls"; missing="calls happening now"; break;
					case "Texts": what="The texts"; missing="texts"; isPlural=true; break;
					case "Email": what="The e-mail"; missing="e-mail"; break;
					case "Fax": what="The faxes"; missing="faxes"; isPlural=true; break;
					case "ChartMatching": what="Matching numbers to patients"; missing="patient links"; break;
					case "Inbox": what="The inbox"; missing="items"; break;
					default: what="A source ("+commSourceStatus.Source+")"; missing="items"; break;
				}
				string verb=isPlural ? "have" : "has";
				string since=commSourceStatus.DateTimeLastSuccess==null ? verb+" not been read yet"
					: verb+" not been read since "+DateTimeText(commSourceStatus.DateTimeLastSuccess,timeZoneInfo);
				return what+" "+since+": the inbox may be missing "+missing+".";
			}
			return "";
		}

		///<summary>The Source column: how they heard of the practice, else how the contact was created.</summary>
		public static string SourceText(CommContact commContact) {
			if(!string.IsNullOrWhiteSpace(commContact.ReferralSource)) {
				return commContact.ReferralSource!.Trim();
			}
			return commContact.CreatedFrom??"";
		}
	}

	///<summary>The contact card's editable values (11.2), their checks (the specification's, before sending), and the update that sends only what
	///changed, an emptied field as null.</summary>
	public sealed class CommContactEdit {
		private static readonly Regex _regexState=new Regex("^[A-Z]{2}$",RegexOptions.CultureInvariant);
		private static readonly Regex _regexZip=new Regex("^[0-9]{5}(-[0-9]{4})?$",RegexOptions.CultureInvariant);
		public const int MaxNameLength=100;
		public const int MaxEmailLength=255;

		public string FName { get; set; }="";
		public string LName { get; set; }="";
		public string Preferred { get; set; }="";
		public string Email { get; set; }="";
		public DateOnly? Birthdate { get; set; }
		///<summary>Female, Male, Unknown, or "" for none.</summary>
		public string Gender { get; set; }="";
		public string Address { get; set; }="";
		public string Address2 { get; set; }="";
		public string City { get; set; }="";
		public string State { get; set; }="";
		public string Zip { get; set; }="";
		public string ReferralSource { get; set; }="";
		///<summary>The user it is assigned to, or null.</summary>
		public long? AssignedUserNum { get; set; }
		public DateTimeOffset? FollowUpAt { get; set; }

		public static CommContactEdit From(CommContact commContact) {
			return new CommContactEdit {
				FName=commContact.FName??"",
				LName=commContact.LName??"",
				Preferred=commContact.Preferred??"",
				Email=commContact.Email??"",
				Birthdate=commContact.Birthdate,
				Gender=commContact.Gender??"",
				Address=commContact.Address??"",
				Address2=commContact.Address2??"",
				City=commContact.City??"",
				State=commContact.State??"",
				Zip=commContact.Zip??"",
				ReferralSource=commContact.ReferralSource??"",
				AssignedUserNum=commContact.AssignedUserNum>0 ? commContact.AssignedUserNum : null,
				FollowUpAt=commContact.FollowUpAt,
			};
		}

		///<summary>What is wrong, one line each; empty when it can be sent. now and today (the practice's date) bound the follow-up and the birth date;
		///the follow-up is checked only when it changed (an old one may stay).</summary>
		public List<string> GetProblems(CommContact commContactOriginal,DateTimeOffset now,DateOnly today) {
			return GetFieldProblems(commContactOriginal,now,today).Select(x => x.Value).ToList();
		}

		///<summary>What is wrong, by the field's specification name (FName, Email, ...), so the Details column says each refused field's reason under it
		///(crm.md 12.5.3); in the fields' order.</summary>
		public List<KeyValuePair<string,string>> GetFieldProblems(CommContact commContactOriginal,DateTimeOffset now,DateOnly today) {
			List<KeyValuePair<string,string>> listProblems=new List<KeyValuePair<string,string>>();
			CheckLength(listProblems,"FName","First name",FName);
			CheckLength(listProblems,"LName","Last name",LName);
			CheckLength(listProblems,"Preferred","Goes by",Preferred);
			string email=Email.Trim();
			if(email!="") {
				int indexAt=email.IndexOf('@');
				bool isEmailOk=email.Length<=MaxEmailLength && indexAt>0 && indexAt==email.LastIndexOf('@') && indexAt<email.Length-1
					&& email.Substring(indexAt+1).Contains('.') && !email.Substring(indexAt+1).StartsWith(".",StringComparison.Ordinal)
					&& !email.EndsWith(".",StringComparison.Ordinal) && !email.Any(char.IsWhiteSpace);
				if(!isEmailOk) {
					listProblems.Add(Problem("Email","The email address needs one @ and a domain with a dot, for example name@example.com."));
				}
			}
			if(Birthdate!=null && (Birthdate.Value<new DateOnly(1900,1,1) || Birthdate.Value>today)) {
				listProblems.Add(Problem("Birthdate","The date of birth must be between 1900 and today."));
			}
			CheckLength(listProblems,"Address","Address",Address);
			CheckLength(listProblems,"Address2","Address line 2",Address2);
			CheckLength(listProblems,"City","City",City);
			string state=State.Trim().ToUpperInvariant();
			if(state!="" && !_regexState.IsMatch(state)) {
				listProblems.Add(Problem("State","The state is two letters, for example WA."));
			}
			string zip=Zip.Trim();
			if(zip!="" && !_regexZip.IsMatch(zip)) {
				listProblems.Add(Problem("Zip","The ZIP code is 5 digits or ZIP+4 (12345-6789)."));
			}
			CheckLength(listProblems,"ReferralSource","How they heard of us",ReferralSource);
			if(FollowUpAt!=null && FollowUpAt!=commContactOriginal.FollowUpAt && (FollowUpAt.Value<now || FollowUpAt.Value>now.AddYears(2))) {
				listProblems.Add(Problem("FollowUpAt","The follow-up must be between now and two years ahead."));
			}
			return listProblems;
		}

		private static KeyValuePair<string,string> Problem(string field,string message) {
			return new KeyValuePair<string,string>(field,message);
		}

		private static void CheckLength(List<KeyValuePair<string,string>> listProblems,string field,string label,string value) {
			if(value.Trim().Length>MaxNameLength) {
				listProblems.Add(Problem(field,label+" is at most "+MaxNameLength+" characters."));
			}
		}

		///<summary>The update: each field that differs from the contact as read, a value sent as it is, an emptied one as null. Its CountFieldsSent is 0
		///when nothing changed.</summary>
		public CommContactUpdate BuildUpdate(CommContact commContactOriginal) {
			CommContactUpdate commContactUpdate=new CommContactUpdate();
			SetText(commContactUpdate,"FName",commContactOriginal.FName,FName,x => commContactUpdate.FName=x);
			SetText(commContactUpdate,"LName",commContactOriginal.LName,LName,x => commContactUpdate.LName=x);
			SetText(commContactUpdate,"Preferred",commContactOriginal.Preferred,Preferred,x => commContactUpdate.Preferred=x);
			SetText(commContactUpdate,"Email",commContactOriginal.Email,Email,x => commContactUpdate.Email=x);
			SetText(commContactUpdate,"Gender",commContactOriginal.Gender,Gender,x => commContactUpdate.Gender=x);
			SetText(commContactUpdate,"Address",commContactOriginal.Address,Address,x => commContactUpdate.Address=x);
			SetText(commContactUpdate,"Address2",commContactOriginal.Address2,Address2,x => commContactUpdate.Address2=x);
			SetText(commContactUpdate,"City",commContactOriginal.City,City,x => commContactUpdate.City=x);
			SetText(commContactUpdate,"State",commContactOriginal.State,State.Trim().ToUpperInvariant(),x => commContactUpdate.State=x);
			SetText(commContactUpdate,"Zip",commContactOriginal.Zip,Zip,x => commContactUpdate.Zip=x);
			SetText(commContactUpdate,"ReferralSource",commContactOriginal.ReferralSource,ReferralSource,x => commContactUpdate.ReferralSource=x);
			if(Birthdate!=commContactOriginal.Birthdate) {
				if(Birthdate==null) {
					commContactUpdate.Clear("Birthdate");
				}
				else {
					commContactUpdate.Birthdate=Birthdate;
				}
			}
			long? assignedOriginal=commContactOriginal.AssignedUserNum>0 ? commContactOriginal.AssignedUserNum : null;
			long? assigned=AssignedUserNum>0 ? AssignedUserNum : null;
			if(assigned!=assignedOriginal) {
				if(assigned==null) {
					commContactUpdate.Clear("AssignedUserNum");
				}
				else {
					commContactUpdate.AssignedUserNum=assigned;
				}
			}
			if(FollowUpAt!=commContactOriginal.FollowUpAt) {
				if(FollowUpAt==null) {
					commContactUpdate.Clear("FollowUpAt");
				}
				else {
					commContactUpdate.FollowUpAt=FollowUpAt;
				}
			}
			return commContactUpdate;
		}

		private static void SetText(CommContactUpdate commContactUpdate,string fieldName,string? valueOriginal,string valueNew,Action<string> actionSet) {
			string textOriginal=(valueOriginal??"").Trim();
			string textNew=valueNew.Trim();
			if(textOriginal==textNew) {
				return;
			}
			if(textNew=="") {
				commContactUpdate.Clear(fieldName);
				return;
			}
			actionSet(textNew);
		}
	}

	///<summary>One row of a timeline grid: a timeline entry, or a note under the call or text it is about (IsNote, indented).</summary>
	public sealed class CommTimelineRow {
		public string When { get; set; }="";
		public string What { get; set; }="";
		public string InOut { get; set; }="";
		public string Text { get; set; }="";
		public string By { get; set; }="";
		///<summary>A note row's text, spanning the list under its header line (Text).</summary>
		public string NoteText { get; set; }="";
		public bool IsNote { get; set; }
		public CommTimelineEntry? Entry { get; set; }
		public CommNote? Note { get; set; }
		///<summary>CRM-2 (crm.md 14.6): the text a Text in or Text out row is (with Entry its timeline entry, or one made for a text not yet on the
		///timeline); null for any other row.</summary>
		public CommText? TextMessage { get; set; }
		///<summary>CRM-2: the head row of a conversation of several texts ("Texts", "3 texts").</summary>
		public bool IsConversationHead { get; set; }
		///<summary>CRM-2: a text's row is drawn in Danger (Not sent).</summary>
		public bool IsDanger { get; set; }

		///<summary>The entry's key: entries have no ID of their own, so (Kind, Resource) identifies one across reads (review finding 8).</summary>
		public static string KeyOf(CommTimelineEntry commTimelineEntry) {
			return commTimelineEntry.Kind+"|"+commTimelineEntry.Resource;
		}
	}

	///<summary>Merging a fresh read of the timeline into what is shown (11.5): an entry whose key is shown is replaced (its outcome or notes may have
	///changed), a new key is added, in the API's newest-first order; nothing shown is dropped. Paging back drops keys already shown.</summary>
	public static class CommTimelineMerge {
		///<summary>listShown: the entries on screen, newest first; listFresh: a new read of the first page. Returns the entries to show and whether a new
		///Change entry arrived (the card is then read again when it has no unsaved edits).</summary>
		public static List<CommTimelineEntry> MergeFirstPage(IReadOnlyList<CommTimelineEntry> listShown,IReadOnlyList<CommTimelineEntry> listFresh,
			out bool hasNewChange)
		{
			hasNewChange=false;
			HashSet<string> hashSetShown=new HashSet<string>(listShown.Select(CommTimelineRow.KeyOf),StringComparer.Ordinal);
			Dictionary<string,CommTimelineEntry> dictFresh=new Dictionary<string,CommTimelineEntry>(StringComparer.Ordinal);
			foreach(CommTimelineEntry commTimelineEntry in listFresh) {
				string key=CommTimelineRow.KeyOf(commTimelineEntry);
				dictFresh[key]=commTimelineEntry;
				if(!hashSetShown.Contains(key) && commTimelineEntry.Kind=="Change") {
					hasNewChange=true;
				}
			}
			List<CommTimelineEntry> listMerged=new List<CommTimelineEntry>();
			HashSet<string> hashSetAdded=new HashSet<string>(StringComparer.Ordinal);
			foreach(CommTimelineEntry commTimelineEntry in listFresh) {
				if(hashSetAdded.Add(CommTimelineRow.KeyOf(commTimelineEntry))) {
					listMerged.Add(commTimelineEntry);
				}
			}
			foreach(CommTimelineEntry commTimelineEntry in listShown) {
				string key=CommTimelineRow.KeyOf(commTimelineEntry);
				if(hashSetAdded.Add(key)) {
					listMerged.Add(commTimelineEntry);//older than the fresh page: kept as shown
				}
			}
			return listMerged;
		}

		///<summary>An older page appended under what is shown, without the keys already shown.</summary>
		public static List<CommTimelineEntry> AppendOlder(IReadOnlyList<CommTimelineEntry> listShown,IReadOnlyList<CommTimelineEntry> listOlder) {
			HashSet<string> hashSetShown=new HashSet<string>(listShown.Select(CommTimelineRow.KeyOf),StringComparer.Ordinal);
			List<CommTimelineEntry> listMerged=listShown.ToList();
			foreach(CommTimelineEntry commTimelineEntry in listOlder) {
				if(hashSetShown.Add(CommTimelineRow.KeyOf(commTimelineEntry))) {
					listMerged.Add(commTimelineEntry);
				}
			}
			return listMerged;
		}
	}

	///<summary>The timeline's rows (11.2): entries newest first as the API lists them, the notes of a call or text under it, a Change worded from what it
	///changed where the program knows the action, else the API's summary.</summary>
	public static class CommTimelineRows {
		///<summary>The History's rows (crm.md 12.5.2): What, the line and When; a call's or text's notes as rows under it, "<author>, <time>, edited" with
		///the note's text spanning the list (NoteText). funcUserName: a user's name by UserNum ("" when unknown); commTimelineEntryWaiting: the answered
		///call waiting for its note (CrmLiveCalls.GetCallWaitingForNote), whose line says "No note yet".</summary>
		public static List<CommTimelineRow> Build(IEnumerable<CommTimelineEntry> listEntries,TimeZoneInfo timeZoneInfo,Func<long,string> funcUserName,
			CommTimelineEntry? commTimelineEntryWaiting=null)
		{
			List<CommTimelineRow> listRows=new List<CommTimelineRow>();
			foreach(CommTimelineEntry commTimelineEntry in listEntries) {
				string line=GetText(commTimelineEntry,timeZoneInfo,funcUserName);
				string by=commTimelineEntry.UserNum>0 ? funcUserName(commTimelineEntry.UserNum!.Value) : "";
				if(commTimelineEntry.Kind=="Call" && commTimelineEntry.Direction=="Inbound" && by!="") {
					line+=(line=="" ? "Answered by " : ", answered by ")+by;
				}
				if(commTimelineEntryWaiting!=null && ReferenceEquals(commTimelineEntry,commTimelineEntryWaiting)) {
					line+=(line=="" ? "" : ". ")+"No note yet";
				}
				if(commTimelineEntry.Kind=="Note" && by!="") {
					line=by+": "+line;
				}
				CommTimelineRow commTimelineRow=new CommTimelineRow {
					When=CommFormat.DateTimeText(commTimelineEntry.DateTime,timeZoneInfo),
					What=WhatText(commTimelineEntry),
					InOut=CommFormat.DirectionText(commTimelineEntry.Direction),
					Text=line,
					By=by,
					Entry=commTimelineEntry,
				};
				listRows.Add(commTimelineRow);
				if(commTimelineEntry.Kind=="Note") {
					continue;//a note entry is the note itself
				}
				foreach(CommNote commNote in commTimelineEntry.Notes??new List<CommNote>()) {
					bool isEdited=commNote.RevisionCount>0 || commNote.DateTimeModified!=null;
					string author=funcUserName(commNote.AuthorUserNum);
					listRows.Add(new CommTimelineRow {
						When="",
						What="",
						Text=(author=="" ? "Note" : author)+", "+CommFormat.DateTimeText(commNote.DateTimeCreated,timeZoneInfo)+(isEdited ? ", edited" : ""),
						NoteText=OneLine(commNote.Body),
						By=author,
						IsNote=true,
						Entry=commTimelineEntry,
						Note=commNote,
					});
				}
			}
			return listRows;
		}

		///<summary>The What column (12.5.2): Call in, Call out, Voicemail, Text in, Text out, Note, empty for a change.</summary>
		public static string WhatText(CommTimelineEntry commTimelineEntry) {
			string inOut=commTimelineEntry.Direction=="Outbound" ? " out" : " in";
			switch(commTimelineEntry.Kind) {
				case "Call": return "Call"+inOut;
				case "PlacedCall": return "Call out";
				case "Voicemail": return "Voicemail";
				case "Text": return "Text"+inOut;
				case "Email": return "Email"+inOut;
				case "Fax": return "Fax"+inOut;
				case "Note": return "Note";
				case "Change": return "";
				case "InboxItem": return "Inbox";
				default: return commTimelineEntry.Kind;
			}
		}

		public static string GetText(CommTimelineEntry commTimelineEntry,TimeZoneInfo timeZoneInfo,Func<long,string> funcUserName) {
			string summary=OneLine(commTimelineEntry.Summary);
			CommTimelineChange? commTimelineChange=commTimelineEntry.Change;
			if(commTimelineEntry.Kind!="Change" || commTimelineChange==null) {
				return summary;
			}
			switch(commTimelineChange.Action) {
				case "Classified":
				case "StatusChanged":
					if(!string.IsNullOrEmpty(commTimelineChange.To)) {
						//crm.md 12.10: "<user> marked as Lead", "Found automatically: marked as Patient (already a patient)", "No longer booked: back to Lead".
						string status=CommFormat.StageText(commTimelineChange.To)
							+(string.IsNullOrEmpty(commTimelineChange.Reason) ? "" : " ("+CommFormat.LostReasonText(commTimelineChange.Reason)+")");
						string user=commTimelineEntry.UserNum>0 ? funcUserName(commTimelineEntry.UserNum!.Value) : "";
						if(commTimelineEntry.UserNum>0) {
							return (user=="" ? "Marked" : user+" marked")+" as "+status;
						}
						if(commTimelineChange.To=="Lead" && commTimelineChange.From=="NewPatient") {
							return "No longer booked: back to Lead";
						}
						return "Found automatically: marked as "+status;
					}
					break;
				case "Assigned":
					if(commTimelineChange.AssigneeUserNum>0) {
						string name=funcUserName(commTimelineChange.AssigneeUserNum!.Value);
						if(name!="") {
							return "Assigned to "+name;
						}
					}
					else {
						return "Unassigned";
					}
					break;
				case "FollowUpSet":
					return commTimelineChange.FollowUpAt==null ? "Follow-up cleared"
						: "Follow-up set for "+CommFormat.DateTimeText(commTimelineChange.FollowUpAt,timeZoneInfo);
				case "ChartCreated":
					return "Patient created from this contact"+(commTimelineChange.EmailLeftOut==true ? " (the e-mail was left off: another chart has it)" : "");
				case "ChartLinked":
					return "Linked to a patient";
				case "ChartUnlinked":
					return "Unlinked from its patient";
				case "Merged":
					return summary!="" ? summary : "Another contact was merged into this one";
			}
			return summary;
		}

		///<summary>A text on one line (line breaks to spaces), at most 300 characters.</summary>
		public static string OneLine(string? text) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			string textOneLine=new string(text!.Select(x => char.IsControl(x) ? ' ' : x).ToArray()).Trim();
			while(textOneLine.Contains("  ")) {
				textOneLine=textOneLine.Replace("  "," ");
			}
			return textOneLine.Length>300 ? textOneLine.Substring(0,300)+"..." : textOneLine;
		}
	}

	///<summary>One row of Needs attention (crm.md 12.3), with the items Mark handled closes. Its Waiting words and colour come from CrmInboxAge when
	///drawn.</summary>
	public sealed class CommInboxGridRow {
		public string Name { get; set; }="";
		public string Phone { get; set; }="";
		public string Status { get; set; }="";
		public string Reached { get; set; }="";
		public string Booked { get; set; }="";
		public string Why { get; set; }="";
		public string WaitingSince { get; set; }="";
		public string Latest { get; set; }="";
		public bool IsOnCallNow { get; set; }
		public CommInboxRow Row { get; set; }=new CommInboxRow();
		///<summary>The open items shown (Handled closes these, the ones the person saw).</summary>
		public List<long> ListOpenItemNums { get; set; }=new List<long>();
		///<summary>The item closed most recently (Reopen), or null.</summary>
		public long? InboxItemNumLastClosed { get; set; }
		///<summary>When the person saw the row, by the server's clock: the ServerDateTime of the listCommInbox answer that showed it. Handled sends it as
		///SeenAt, never the workstation's time (crm.md 11.2, review finding 4).</summary>
		public DateTimeOffset SeenAt { get; set; }
	}

	public static class CommInboxRows {
		///<summary>serverDateTime: the answer's ServerDateTime, kept with each row as its SeenAt. funcUserName (CRM-3b): a user's name by UserNum, for "Answered
		///by <user>" on a call waiting for its note (crm.md 12.3; the API names who answered a call this softphone reported); null: not named.</summary>
		public static List<CommInboxGridRow> Build(IEnumerable<CommInboxRow> listRows,TimeZoneInfo timeZoneInfo,DateTimeOffset serverDateTime,
			Func<long,string>? funcUserName=null)
		{
			List<CommInboxGridRow> listGridRows=new List<CommInboxGridRow>();
			foreach(CommInboxRow commInboxRow in listRows) {
				List<CommInboxItem> listOpen=commInboxRow.Items.Where(x => x.IsOpen).ToList();
				List<CommInboxItem> listShown=listOpen.Count>0 ? listOpen : commInboxRow.Items;
				CommInboxItem? commInboxItemLastClosed=commInboxRow.Items.Where(x => !x.IsOpen)
					.OrderByDescending(x => x.DateTimeResolved??x.DateTimeLastEvent).FirstOrDefault();
				string why=string.Join(", ",listShown.Select(x => CommFormat.InboxReasonText(x.Reason)).Distinct());
				if(listOpen.Count==0 && commInboxItemLastClosed!=null) {
					why+=" - "+CommFormat.ResolutionText(commInboxItemLastClosed.Resolution);
				}
				string latest=CommTimelineRows.OneLine(commInboxRow.LatestInboundSummary);
				if(latest=="" && listOpen.Count>0 && listOpen.All(x => x.Reason=="CallNote")) {
					string answeredBy=commInboxRow.LatestInboundAnsweredByUserNum>0 && funcUserName!=null
						? CommTimelineRows.OneLine(funcUserName(commInboxRow.LatestInboundAnsweredByUserNum!.Value)) : "";
					latest=answeredBy=="" ? "Answered: needs a note" : "Answered by "+answeredBy+": needs a note";
				}
				listGridRows.Add(new CommInboxGridRow {
					Name=CrmInboxRows.ContactText(commInboxRow.Contact,commInboxRow.CallerName),
					Phone=CrmInboxRows.PhoneText(commInboxRow.Contact),
					Status=CommFormat.StatusText(commInboxRow.Contact),
					Reached=CommFormat.ReachedText(commInboxRow.Contact,timeZoneInfo),
					Booked=CommFormat.BookedText(commInboxRow.Contact,timeZoneInfo),
					Why=why,
					WaitingSince=CommFormat.DateTimeText(commInboxRow.DateTimeWaitingSince,timeZoneInfo),
					Latest=latest,
					IsOnCallNow=commInboxRow.IsOnCallNow==true,
					Row=commInboxRow,
					ListOpenItemNums=listOpen.Select(x => x.InboxItemNum).ToList(),
					InboxItemNumLastClosed=commInboxItemLastClosed?.InboxItemNum,
					SeenAt=serverDateTime,
				});
			}
			return listGridRows;
		}
	}
}
