// CRM-1: the CRM's words and times for people (docs/specs/crm.md, sections 11.2 and 11.6): phone numbers, stages, reasons, outcomes, durations, the
// practice's wall-clock time; the contact card's checks and its update; the timeline's and the inbox's rows. No window, no database.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>What people read. The API's enum values are kept as strings (the specification adds values within v1); an unknown one is shown as it
	///is.</summary>
	public static class CommFormat {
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

		public static string StageText(string? stage) {
			switch(stage) {
				case null: return "";
				case "NewPatient": return "New patient";
				case "ExistingPatient": return "Existing patient";
				case "Patient": return "Patient";
				default: return stage;
			}
		}

		public static string LostReasonText(string? lostReason) {
			switch(lostReason) {
				case null: return "";
				case "InNetworkOnly": return "Wants a practice in their plan's network";
				case "PublicCoverage": return "Has public coverage the practice does not take";
				case "InsuranceNotTaken": return "Insurance not taken";
				case "TreatmentNotOffered": return "Treatment not offered";
				case "TooFar": return "Too far";
				case "Cost": return "Cost";
				case "ChoseElsewhere": return "Chose another practice";
				case "NoResponse": return "No response";
				case "Other": return "Other (see the notes)";
				default: return lostReason;
			}
		}

		public static string InboxReasonText(string? reason) {
			switch(reason) {
				case null: return "";
				case "NewNumber": return "New number";
				case "MissedCall": return "Missed call";
				case "AnsweredByService": return "Answering service took it";
				case "Voicemail": return "Voicemail";
				case "InboundText": return "Text";
				case "RepeatHangup": return "Hung up twice";
				case "FollowUpDue": return "Follow-up due";
				case "CallNote": return "Call needs a note";
				case "PutInInbox": return "Put in the inbox";
				case "IncomingFax": return "Fax to file";
				case "WebMessage": return "Web message";
				default: return reason;
			}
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
				switch(commSourceStatus.Source) {
					case "CallHistory": what="The phone system's call history"; missing="calls"; break;
					case "LiveCalls": what="The phone system's live calls"; missing="calls happening now"; break;
					case "Texts": what="The texts"; missing="texts"; break;
					case "Email": what="The e-mail"; missing="e-mail"; break;
					case "Fax": what="The faxes"; missing="faxes"; break;
					case "ChartMatching": what="Matching numbers to patients"; missing="patient links"; break;
					case "Inbox": what="The inbox"; missing="items"; break;
					default: what="A source ("+commSourceStatus.Source+")"; missing="items"; break;
				}
				string since=commSourceStatus.DateTimeLastSuccess==null ? "has not been read yet"
					: "has not been read since "+DateTimeText(commSourceStatus.DateTimeLastSuccess,timeZoneInfo);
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
			List<string> listProblems=new List<string>();
			CheckLength(listProblems,"First name",FName);
			CheckLength(listProblems,"Last name",LName);
			CheckLength(listProblems,"Preferred name",Preferred);
			CheckLength(listProblems,"Address",Address);
			CheckLength(listProblems,"Address 2",Address2);
			CheckLength(listProblems,"City",City);
			CheckLength(listProblems,"How they heard of us",ReferralSource);
			string email=Email.Trim();
			if(email!="") {
				int indexAt=email.IndexOf('@');
				bool isEmailOk=email.Length<=MaxEmailLength && indexAt>0 && indexAt==email.LastIndexOf('@') && indexAt<email.Length-1
					&& email.Substring(indexAt+1).Contains('.') && !email.Substring(indexAt+1).StartsWith(".",StringComparison.Ordinal)
					&& !email.EndsWith(".",StringComparison.Ordinal) && !email.Any(char.IsWhiteSpace);
				if(!isEmailOk) {
					listProblems.Add("The e-mail address needs one @ and a domain with a dot, for example name@example.com.");
				}
			}
			if(Birthdate!=null && (Birthdate.Value<new DateOnly(1900,1,1) || Birthdate.Value>today)) {
				listProblems.Add("The birth date must be between 1900 and today.");
			}
			string state=State.Trim().ToUpperInvariant();
			if(state!="" && !_regexState.IsMatch(state)) {
				listProblems.Add("The state is two letters, for example WA.");
			}
			string zip=Zip.Trim();
			if(zip!="" && !_regexZip.IsMatch(zip)) {
				listProblems.Add("The ZIP code is 5 digits or ZIP+4 (12345-6789).");
			}
			if(FollowUpAt!=null && FollowUpAt!=commContactOriginal.FollowUpAt && (FollowUpAt.Value<now || FollowUpAt.Value>now.AddYears(2))) {
				listProblems.Add("The follow-up must be between now and two years ahead.");
			}
			return listProblems;
		}

		private static void CheckLength(List<string> listProblems,string label,string value) {
			if(value.Trim().Length>MaxNameLength) {
				listProblems.Add(label+" is at most "+MaxNameLength+" characters.");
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
		public bool IsNote { get; set; }
		public CommTimelineEntry? Entry { get; set; }
		public CommNote? Note { get; set; }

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
		///<summary>funcUserName: a user's name by UserNum ("" when unknown).</summary>
		public static List<CommTimelineRow> Build(IEnumerable<CommTimelineEntry> listEntries,TimeZoneInfo timeZoneInfo,Func<long,string> funcUserName) {
			List<CommTimelineRow> listRows=new List<CommTimelineRow>();
			foreach(CommTimelineEntry commTimelineEntry in listEntries) {
				CommTimelineRow commTimelineRow=new CommTimelineRow {
					When=CommFormat.DateTimeText(commTimelineEntry.DateTime,timeZoneInfo),
					What=CommFormat.KindText(commTimelineEntry.Kind),
					InOut=CommFormat.DirectionText(commTimelineEntry.Direction),
					Text=GetText(commTimelineEntry,timeZoneInfo,funcUserName),
					By=commTimelineEntry.UserNum>0 ? funcUserName(commTimelineEntry.UserNum!.Value) : "",
					Entry=commTimelineEntry,
				};
				listRows.Add(commTimelineRow);
				if(commTimelineEntry.Kind=="Note") {
					continue;//a note entry is the note itself
				}
				foreach(CommNote commNote in commTimelineEntry.Notes??new List<CommNote>()) {
					listRows.Add(new CommTimelineRow {
						When=CommFormat.DateTimeText(commNote.DateTimeCreated,timeZoneInfo),
						What="Note",
						Text=OneLine(commNote.Body),
						By=funcUserName(commNote.AuthorUserNum),
						IsNote=true,
						Entry=commTimelineEntry,
						Note=commNote,
					});
				}
			}
			return listRows;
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
						return "Sorted as "+CommFormat.StageText(commTimelineChange.To)
							+(string.IsNullOrEmpty(commTimelineChange.Reason) ? "" : " ("+CommFormat.LostReasonText(commTimelineChange.Reason)+")");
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

	///<summary>One row of the inbox grid (11.2), with the items Handled closes and the item Reopen opens.</summary>
	public sealed class CommInboxGridRow {
		public string Name { get; set; }="";
		public string Phone { get; set; }="";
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
		///<summary>serverDateTime: the answer's ServerDateTime, kept with each row as its SeenAt.</summary>
		public static List<CommInboxGridRow> Build(IEnumerable<CommInboxRow> listRows,TimeZoneInfo timeZoneInfo,DateTimeOffset serverDateTime) {
			List<CommInboxGridRow> listGridRows=new List<CommInboxGridRow>();
			foreach(CommInboxRow commInboxRow in listRows) {
				List<CommInboxItem> listOpen=commInboxRow.Items.Where(x => x.IsOpen).ToList();
				List<CommInboxItem> listShown=listOpen.Count>0 ? listOpen : commInboxRow.Items;
				CommInboxItem? commInboxItemLastClosed=commInboxRow.Items.Where(x => !x.IsOpen)
					.OrderByDescending(x => x.DateTimeResolved??x.DateTimeLastEvent).FirstOrDefault();
				string name=CommFormat.ContactName(commInboxRow.Contact);
				if(string.IsNullOrWhiteSpace(commInboxRow.Contact.DisplayName) && !string.IsNullOrWhiteSpace(commInboxRow.CallerName)) {
					name=commInboxRow.CallerName!.Trim();
				}
				string why=string.Join(", ",listShown.Select(x => CommFormat.InboxReasonText(x.Reason)).Distinct());
				if(listOpen.Count==0 && commInboxItemLastClosed!=null) {
					why+=" - "+CommFormat.ResolutionText(commInboxItemLastClosed.Resolution);
				}
				listGridRows.Add(new CommInboxGridRow {
					Name=name,
					Phone=CommFormat.FormatPhone(commInboxRow.Contact.Phone),
					Why=why,
					WaitingSince=CommFormat.DateTimeText(commInboxRow.DateTimeWaitingSince,timeZoneInfo),
					Latest=CommTimelineRows.OneLine(commInboxRow.LatestInboundSummary),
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
