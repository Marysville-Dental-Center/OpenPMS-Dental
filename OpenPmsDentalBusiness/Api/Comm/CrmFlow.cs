// CRM-1b: the CRM module's flow after the practice's CRM website (docs/specs/crm.md, section 12), the logic out of the windows (12.7): a status tab and
// its filters to listCommContacts' query, the Status buttons and the patient line of a contact, the inbox's action strip, the wait's words and colour,
// how a closed item closed, the empty lists' words, the calls going on now, the History's rows and the Sync tab's rows. No window, no database, no
// static mutable state; each is tested without a window (CommLogicTests).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Comm {
	#region The contact tabs (12.4)
	///<summary>The module's contact tabs, in the website's order.</summary>
	public enum CrmContactTab {
		Lead,
		Patient,
		///<summary>Not going ahead (the API's Lost).</summary>
		Lost,
		Spam,
		Business,
		///<summary>Every contact, with the Status filter.</summary>
		All,
	}

	///<summary>A choice of a filter or sort list: the words shown and the API's value.</summary>
	public sealed class CrmChoice {
		public string Text { get; }
		public string Value { get; }

		public CrmChoice(string text,string value) {
			Text=text;
			Value=value;
		}
	}

	///<summary>The contact tabs' filters as the user set them (12.4). Choosing a tab clears them (Clear).</summary>
	public sealed class CrmContactFilters {
		///<summary>Name or number (Q).</summary>
		public string Search { get; set; }="";
		///<summary>All only: "" any status, or a stage (New, Lead, Patient, Lost, Spam, Business).</summary>
		public string Status { get; set; }="";
		///<summary>Null anyone, 0 nobody, else the user.</summary>
		public long? AssignedUserNum { get; set; }
		///<summary>"" reached or not, else Contacted.State (NotYet, Tried, Reached).</summary>
		public string Reached { get; set; }="";
		///<summary>"" booked or not, else Booking.State (None, Scheduled, FirstVisitDone).</summary>
		public string Booked { get; set; }="";
		///<summary>Null any way, "" not known (the contacts with none), else the source.</summary>
		public string? Source { get; set; }
		public bool IsFollowUpDue { get; set; }
		///<summary>The API's sort: Heard (the default), Name, Added, FollowUp, Status, Source.</summary>
		public string Sort { get; set; }="Heard";

		///<summary>Whether anything but the sort narrows the list (Clear shows; the empty list says "No contacts match.").</summary>
		public bool IsFiltered {
			get {
				return Search.Trim()!="" || Status!="" || AssignedUserNum!=null || Reached!="" || Booked!="" || Source!=null || IsFollowUpDue;
			}
		}

		///<summary>Whether only the search narrows the list (Add a number is offered for a whole number then).</summary>
		public bool IsOnlySearch {
			get {
				return Search.Trim()!="" && Status=="" && AssignedUserNum==null && Reached=="" && Booked=="" && Source==null && !IsFollowUpDue;
			}
		}

		public void Clear() {
			Search="";
			Status="";
			AssignedUserNum=null;
			Reached="";
			Booked="";
			Source=null;
			IsFollowUpDue=false;
			Sort="Heard";
		}
	}

	///<summary>A tab and its filters to listCommContacts' parameters (12.4), and the lists' words.</summary>
	public static class CrmContactQuery {
		public static IReadOnlyList<CrmContactTab> Tabs { get; }=Array.AsReadOnly(new[] { CrmContactTab.Lead,CrmContactTab.Patient,CrmContactTab.Lost,
			CrmContactTab.Spam,CrmContactTab.Business,CrmContactTab.All });
		public const string SourceAny="Any way they heard of us";
		public const string SourceNotKnown="Not known";
		public const string MessageSearchDigits="Search a number with at least three digits.";

		public static string TabText(CrmContactTab crmContactTab) {
			switch(crmContactTab) {
				case CrmContactTab.Lost: return "Not going ahead";
				default: return crmContactTab.ToString();
			}
		}

		///<summary>The stage a tab fixes; null for All. Patient is the API's "Patient": new and existing patients.</summary>
		public static string? TabStage(CrmContactTab crmContactTab) {
			switch(crmContactTab) {
				case CrmContactTab.All: return null;
				default: return crmContactTab.ToString();
			}
		}

		public static IReadOnlyList<CrmChoice> StatusChoices { get; }=Array.AsReadOnly(new[] { new CrmChoice("Any status",""),new CrmChoice("New","New"),
			new CrmChoice("Lead","Lead"),new CrmChoice("Patient","Patient"),new CrmChoice("Not going ahead","Lost"),new CrmChoice("Spam","Spam"),
			new CrmChoice("Business","Business") });
		public static IReadOnlyList<CrmChoice> ReachedChoices { get; }=Array.AsReadOnly(new[] { new CrmChoice("Reached or not",""),
			new CrmChoice("Not reached yet","NotYet"),new CrmChoice("Called, no answer","Tried"),new CrmChoice("Reached","Reached") });
		public static IReadOnlyList<CrmChoice> BookedChoices { get; }=Array.AsReadOnly(new[] { new CrmChoice("Booked or not",""),
			new CrmChoice("Not booked","None"),new CrmChoice("Booked","Scheduled"),new CrmChoice("First visit done","FirstVisitDone") });

		///<summary>The sorts in the website's words; How they heard of us only when the server sorts by source.</summary>
		public static List<CrmChoice> SortChoices(bool isSourceServed) {
			List<CrmChoice> listChoices=new List<CrmChoice> { new CrmChoice("Last heard from (newest first)","Heard"),new CrmChoice("Name (A-Z)","Name"),
				new CrmChoice("Newest added","Added"),new CrmChoice("Follow-up date","FollowUp"),new CrmChoice("Status","Status") };
			if(isSourceServed) {
				listChoices.Add(new CrmChoice("How they heard of us","Source"));
			}
			return listChoices;
		}

		///<summary>"" when the search can be sent; a number needs at least three digits (the API's rule for Q).</summary>
		public static string GetProblem(CrmContactFilters crmContactFilters) {
			string search=crmContactFilters.Search.Trim();
			if(search!="" && search.All(x => char.IsDigit(x) || " ()-.+".IndexOf(x)>=0) && search.Count(char.IsDigit)<3) {
				return MessageSearchDigits;
			}
			return "";
		}

		///<summary>The query of a tab, its filters and a page. isFactsServed: the server's contacts carry Contacted and Booking (the Reached and Booked
		///filters are sent only then); isSourceServed: the server filters and sorts by lead source. Status is sent on All only.</summary>
		public static CommContactQuery Build(CrmContactTab crmContactTab,CrmContactFilters crmContactFilters,int offset,bool isFactsServed,bool isSourceServed)
		{
			CommContactQuery commContactQuery=new CommContactQuery {
				Q=crmContactFilters.Search.Trim(),
				Stage=crmContactTab==CrmContactTab.All ? crmContactFilters.Status : TabStage(crmContactTab),
				AssignedUserNum=crmContactFilters.AssignedUserNum,
				IsFollowUpDue=crmContactFilters.IsFollowUpDue,
				Sort=crmContactFilters.Sort=="Source" && !isSourceServed ? "Heard" : crmContactFilters.Sort,
				Offset=Math.Max(0,offset),
			};
			if(isFactsServed) {
				commContactQuery.Contacted=crmContactFilters.Reached;
				commContactQuery.Booking=crmContactFilters.Booked;
			}
			if(isSourceServed) {
				commContactQuery.ReferralSource=crmContactFilters.Source;
			}
			return commContactQuery;
		}

		///<summary>The digits of a search that is a whole phone number (ten digits, or eleven with the leading 1) as E.164; "" otherwise.</summary>
		public static string GetWholeNumber(string search) {
			string text=search.Trim();
			if(text=="" || !text.All(x => char.IsDigit(x) || " ()-.+".IndexOf(x)>=0)) {
				return "";
			}
			string digits=new string(text.Where(char.IsDigit).ToArray());
			if(digits.Length==11 && digits[0]=='1') {
				digits=digits.Substring(1);
			}
			return digits.Length==10 ? "+1"+digits : "";
		}
	}

	///<summary>What a list shows in its place when it is empty (12.3, 12.4, 12.5.2).</summary>
	public sealed class CrmEmpty {
		public string Title { get; }
		public string Detail { get; }
		///<summary>A status tab's filtered empty list: the same search on All.</summary>
		public bool IsSearchAllShown { get; }
		///<summary>The number to add (E.164) when the search is a whole number and nothing else is filtered; "" otherwise.</summary>
		public string AddNumberPhone { get; }

		public CrmEmpty(string title,string detail,bool isSearchAllShown=false,string addNumberPhone="") {
			Title=title;
			Detail=detail;
			IsSearchAllShown=isSearchAllShown;
			AddNumberPhone=addNumberPhone;
		}

		///<summary>"Add (555) 555-0123".</summary>
		public string AddNumberText {
			get {
				return AddNumberPhone=="" ? "" : "Add "+CommFormat.FormatPhone(AddNumberPhone);
			}
		}
	}

	public static class CrmEmptyState {
		public static CrmEmpty ForContacts(CrmContactTab crmContactTab,CrmContactFilters crmContactFilters) {
			if(!crmContactFilters.IsFiltered) {
				if(crmContactTab==CrmContactTab.All) {
					return new CrmEmpty("No contacts yet.","Calls and texts from new numbers will show up here.");
				}
				return new CrmEmpty("Nobody here yet.","");
			}
			string phone=crmContactFilters.IsOnlySearch ? CrmContactQuery.GetWholeNumber(crmContactFilters.Search) : "";
			return new CrmEmpty("No contacts match.","",isSearchAllShown:crmContactTab!=CrmContactTab.All,addNumberPhone:phone);
		}

		public static CrmEmpty NeedsAttention() {
			return new CrmEmpty("All caught up.","Missed calls, voicemails and texts show up here until someone follows up, and calls staff answered until "
				+"someone writes a note.");
		}

		public static CrmEmpty RecentlyClosed(int days) {
			return new CrmEmpty("Nothing closed in the last "+days.ToString(CultureInfo.CurrentCulture)+(days==1 ? " day." : " days."),"");
		}

		public static CrmEmpty History() {
			return new CrmEmpty("No calls, texts or notes yet.","");
		}
	}
	#endregion The contact tabs

	#region The Status buttons and the patient line (12.5.1)
	///<summary>The contact window's Status toolbar, in its order.</summary>
	public enum CrmStatusButton {
		New,
		Lead,
		Patient,
		///<summary>The drop-down of the lost reasons in their two groups.</summary>
		WhyNotGoingAhead,
		NotGoingAhead,
		Spam,
		Business,
	}

	///<summary>A classify request: the stage, the lost reason, whether it corrects a mistaken sort. Problem is set (and nothing sent) when it cannot
	///be sent.</summary>
	public sealed class CrmStatusPress {
		public string Stage { get; }
		public string? LostReason { get; }
		public bool IsCorrection { get; }
		public string Problem { get; }

		public CrmStatusPress(string stage,string? lostReason,bool isCorrection,string problem="") {
			Stage=stage;
			LostReason=lostReason;
			IsCorrection=isCorrection;
			Problem=problem;
		}
	}

	///<summary>A correction of the patient line: its link's words and the stage it classifies as (IsCorrection).</summary>
	public sealed class CrmCorrection {
		public string Text { get; }
		public string Stage { get; }

		public CrmCorrection(string text,string stage) {
			Text=text;
			Stage=stage;
		}
	}

	public static class CrmStatusRow {
		public const string MessagePickWhy="Pick why first.";
		public const string LineNoCallerIdFollowUp="Calls that hid their number are collected here, from many people. There is no number to call back: add notes "
			+"to the calls themselves.";
		public const string LineNoCallerIdDetails="Calls without caller ID are grouped here and can't be given a name. Use Add a number for the caller.";
		public const string TipAddOnlyNewAndLead="Only new numbers and leads are added. Mark this number as a Lead first.";
		private static readonly CrmStatusButton[] _arrayAll={ CrmStatusButton.New,CrmStatusButton.Lead,CrmStatusButton.Patient,
			CrmStatusButton.WhyNotGoingAhead,CrmStatusButton.NotGoingAhead,CrmStatusButton.Spam,CrmStatusButton.Business };
		private static readonly CrmStatusButton[] _arrayNoCallerId={ CrmStatusButton.New,CrmStatusButton.Spam,CrmStatusButton.Business };

		///<summary>The buttons the contact offers: all, or New, Spam and Business for the contact for callers with no caller ID (the API's rule).</summary>
		public static IReadOnlyList<CrmStatusButton> Buttons(CommContact commContact) {
			return commContact.IsNoCallerId ? _arrayNoCallerId : _arrayAll;
		}

		public static string ButtonText(CrmStatusButton crmStatusButton,string? lostReasonPicked) {
			switch(crmStatusButton) {
				case CrmStatusButton.WhyNotGoingAhead:
					return string.IsNullOrEmpty(lostReasonPicked) ? "Why not going ahead..." : "Why: "+CommFormat.LostReasonText(lostReasonPicked);
				case CrmStatusButton.NotGoingAhead: return "Not going ahead";
				default: return crmStatusButton.ToString();
			}
		}

		public static string ButtonTip(CrmStatusButton crmStatusButton) {
			switch(crmStatusButton) {
				case CrmStatusButton.WhyNotGoingAhead: return "Pick why they are not going ahead, then press Not going ahead.";
				case CrmStatusButton.NotGoingAhead: return CommFormat.StatusMeaning("Lost");
				default: return CommFormat.StatusMeaning(crmStatusButton.ToString());
			}
		}

		///<summary>The button pushed for a stage (both kinds of patient push Patient); null for a stage the program does not know.</summary>
		public static CrmStatusButton? Pushed(string? stage) {
			switch(stage) {
				case "New": return CrmStatusButton.New;
				case "Lead": return CrmStatusButton.Lead;
				case "NewPatient":
				case "ExistingPatient":
				case "Patient": return CrmStatusButton.Patient;
				case "Lost": return CrmStatusButton.NotGoingAhead;
				case "Spam": return CrmStatusButton.Spam;
				case "Business": return CrmStatusButton.Business;
				default: return null;
			}
		}

		///<summary>The classify request of a press. Pressing the pushed button again sends it again (the API closes what was reopened since). Not going
		///ahead needs a reason picked first.</summary>
		public static CrmStatusPress Press(CrmStatusButton crmStatusButton,CommContact commContact,string? lostReasonPicked) {
			if(!Buttons(commContact).Contains(crmStatusButton) || crmStatusButton==CrmStatusButton.WhyNotGoingAhead) {
				return new CrmStatusPress("",null,false,"This contact cannot be sorted that way.");
			}
			if(crmStatusButton==CrmStatusButton.NotGoingAhead) {
				string? lostReason=string.IsNullOrEmpty(lostReasonPicked) ? commContact.LostReason : lostReasonPicked;
				if(string.IsNullOrEmpty(lostReason)) {
					return new CrmStatusPress("Lost",null,false,MessagePickWhy);
				}
				return new CrmStatusPress("Lost",lostReason,false);
			}
			return new CrmStatusPress(crmStatusButton.ToString(),null,false);
		}

		///<summary>A reason picked: applied at once while Not going ahead is pushed and the reason differs; null (only remembered) otherwise.</summary>
		public static CrmStatusPress? PickReason(CommContact commContact,string lostReason) {
			if(commContact.Stage!="Lost" || string.IsNullOrEmpty(lostReason) || lostReason==commContact.LostReason) {
				return null;
			}
			return new CrmStatusPress("Lost",lostReason,false);
		}

		///<summary>The patient line (12.5.1, item 4): what kind of patient, and the chart; "" for any other status.</summary>
		public static string PatientLine(CommContact commContact) {
			bool isAuto=commContact.LinkedHow=="AutoMatched" || commContact.LinkedHow=="AutoBooked";
			string chart=commContact.PatNum>0 ? CommFormat.ChartText(commContact.PatNum!.Value,commContact.PatientName) : "";
			if(commContact.Stage=="NewPatient") {
				if(chart=="") {
					return "New patient (no chart linked yet).";
				}
				return commContact.LinkedHow=="AutoBooked" ? "New patient: booked on "+chart+" (found automatically)." : "New patient: on "+chart+".";
			}
			if(commContact.Stage=="ExistingPatient") {
				if(chart=="") {
					return "Already a patient.";
				}
				return isAuto ? "Already a patient: this number is on "+chart+" (found automatically)." : "Already a patient: "+chart+".";
			}
			return "";
		}

		///<summary>The patient line's corrections, each a classify with IsCorrection.</summary>
		public static List<CrmCorrection> Corrections(CommContact commContact) {
			List<CrmCorrection> listCorrections=new List<CrmCorrection>();
			if(commContact.Stage=="NewPatient") {
				listCorrections.Add(new CrmCorrection("It was already a patient","ExistingPatient"));
			}
			else if(commContact.Stage=="ExistingPatient") {
				listCorrections.Add(new CrmCorrection("They're a new patient we won","NewPatient"));
				listCorrections.Add(commContact.LinkedHow=="AutoMatched"
					? new CrmCorrection("Someone new calling from that number? Make them a Lead","Lead")
					: new CrmCorrection("Not a patient after all? Make them a Lead","Lead"));
			}
			return listCorrections;
		}

		public static CrmStatusPress Correct(CrmCorrection crmCorrection) {
			return new CrmStatusPress(crmCorrection.Stage,null,true);
		}

		///<summary>The chart row's link (12.5.1, item 6): the patient ("Sampleton, Alex, Patient #N", NAMES-2), "created from the CRM" and how it
		///was linked; "" with none.</summary>
		public static string ChartLine(CommContact commContact) {
			if(!(commContact.PatNum>0)) {
				return "";
			}
			string chart=CommFormat.ChartText(commContact.PatNum!.Value,commContact.PatientName);
			switch(commContact.LinkedHow) {
				case "Created": return chart+", created from the CRM";
				case "Linked": return chart+", linked by staff";
				case "AutoBooked": return chart+", found when they booked";
				case "AutoMatched": return chart+", found by the number";
				default: return chart;
			}
		}

		///<summary>Add to Open PMS is enabled for New and Lead only, as on the website.</summary>
		public static bool CanAddToOpenPms(CommContact commContact) {
			return !commContact.IsNoCallerId && !(commContact.PatNum>0) && (commContact.Stage=="New" || commContact.Stage=="Lead");
		}
	}
	#endregion The Status buttons and the patient line

	#region The inbox (12.3)
	///<summary>The action strip under the Needs attention list for the selected row: always all there in the same order (only what the server does
	///not serve, or the user may not do, is hidden), enabled for the row.</summary>
	public sealed class CrmInboxStrip {
		public const string TextMarkHandled="Mark handled";
		public const string TextAddNote="Add note";
		public bool IsStatusShown { get; private set; }
		public bool IsLeadEnabled { get; private set; }
		public bool IsPatientEnabled { get; private set; }
		public bool IsSpamEnabled { get; private set; }
		public bool IsBusinessEnabled { get; private set; }
		///<summary>The row's status button pushed (Lead, Patient, Spam, Business), or null.</summary>
		public string? Pushed { get; private set; }
		public bool IsOpenEnabled { get; private set; }
		public bool IsHandleShown { get; private set; }
		public bool IsHandleEnabled { get; private set; }
		///<summary>Mark handled, or Add note for a row waiting only for a call's note.</summary>
		public string HandleText { get; private set; }=TextMarkHandled;
		public bool IsNotAFitShown { get; private set; }
		public bool IsNotAFitEnabled { get; private set; }

		///<summary>commInboxRow: the selected row, or null; canWrite: the API answering (writes are disabled otherwise, 11.1).</summary>
		public static CrmInboxStrip For(CommInboxRow? commInboxRow,CrmPermissions crmPermissions,bool canWrite) {
			CrmInboxStrip crmInboxStrip=new CrmInboxStrip();
			crmInboxStrip.IsStatusShown=crmPermissions.CanClassify;
			crmInboxStrip.IsHandleShown=crmPermissions.CanHandle;
			crmInboxStrip.IsNotAFitShown=crmPermissions.CanNotAFit;
			if(commInboxRow==null) {
				return crmInboxStrip;
			}
			bool isNoCallerId=commInboxRow.Contact.IsNoCallerId;
			crmInboxStrip.IsOpenEnabled=true;
			crmInboxStrip.IsLeadEnabled=canWrite && !isNoCallerId;
			crmInboxStrip.IsPatientEnabled=canWrite && !isNoCallerId;
			crmInboxStrip.IsSpamEnabled=canWrite;
			crmInboxStrip.IsBusinessEnabled=canWrite;
			CrmStatusButton? crmStatusButton=CrmStatusRow.Pushed(commInboxRow.Contact.Stage);
			if(crmStatusButton==CrmStatusButton.Lead || crmStatusButton==CrmStatusButton.Patient || crmStatusButton==CrmStatusButton.Spam
				|| crmStatusButton==CrmStatusButton.Business)
			{
				crmInboxStrip.Pushed=crmStatusButton.ToString();
			}
			List<CommInboxItem> listOpen=commInboxRow.Items.Where(x => x.IsOpen).ToList();
			crmInboxStrip.IsHandleEnabled=canWrite && listOpen.Count>0;
			crmInboxStrip.HandleText=listOpen.Count>0 && listOpen.All(x => x.Reason=="CallNote") ? TextAddNote : TextMarkHandled;
			//Not a fit is not for the contact for callers with no caller ID (it is last in the strip, so nothing moves).
			crmInboxStrip.IsNotAFitShown=crmPermissions.CanNotAFit && !isNoCallerId;
			crmInboxStrip.IsNotAFitEnabled=canWrite;
			return crmInboxStrip;
		}
	}

	///<summary>How long a contact has waited, in words, and its colour (12.3): none under the practice's first threshold, amber until the second, red
	///after it, with "Overdue". The thresholds are the OpenPMS API's practice setting (Comm.Inbox.AmberMinutes and Comm.Inbox.RedMinutes; crm.md 12.15,
	///answer 5); without them there is no colour. Now is the workstation's clock moved by how far the server's was ahead at the read.</summary>
	public sealed class CrmInboxAge {
		public const string WordOverdue="Overdue";
		private readonly TimeProvider _timeProvider;
		private readonly TimeSpan _timeSpanServerAhead;
		private readonly int? _amberMinutes;
		private readonly int? _redMinutes;

		public CrmInboxAge(TimeProvider timeProvider,TimeSpan timeSpanServerAhead,int? amberMinutes,int? redMinutes) {
			_timeProvider=timeProvider;
			_timeSpanServerAhead=timeSpanServerAhead;
			_amberMinutes=amberMinutes;
			_redMinutes=redMinutes;
		}

		///<summary>The server's clock now, as far as the workstation can tell.</summary>
		public DateTimeOffset Now {
			get {
				return _timeProvider.GetUtcNow()+_timeSpanServerAhead;
			}
		}

		public CrmWaitLevel Level(DateTimeOffset dateTimeWaitingSince) {
			double minutes=(Now-dateTimeWaitingSince).TotalMinutes;
			if(_redMinutes!=null && minutes>=_redMinutes.Value) {
				return CrmWaitLevel.Red;
			}
			if(_amberMinutes!=null && minutes>=_amberMinutes.Value) {
				return CrmWaitLevel.Amber;
			}
			return CrmWaitLevel.None;
		}

		///<summary>The Waiting column: "just now", "12 min", "3 h 5 min", "2 days", with ", Overdue" once red.</summary>
		public string WaitingText(DateTimeOffset dateTimeWaitingSince) {
			string text=DurationWords(Now-dateTimeWaitingSince);
			return Level(dateTimeWaitingSince)==CrmWaitLevel.Red ? text+", "+WordOverdue : text;
		}

		public static string DurationWords(TimeSpan timeSpan) {
			if(timeSpan<TimeSpan.FromMinutes(1)) {
				return "just now";
			}
			if(timeSpan<TimeSpan.FromHours(1)) {
				return ((int)timeSpan.TotalMinutes).ToString(CultureInfo.CurrentCulture)+" min";
			}
			if(timeSpan<TimeSpan.FromDays(1)) {
				int hours=(int)timeSpan.TotalHours;
				int minutes=timeSpan.Minutes;
				return hours.ToString(CultureInfo.CurrentCulture)+" h"+(minutes==0 ? "" : " "+minutes.ToString(CultureInfo.CurrentCulture)+" min");
			}
			int days=(int)timeSpan.TotalDays;
			return days.ToString(CultureInfo.CurrentCulture)+(days==1 ? " day" : " days");
		}
	}

	public enum CrmWaitLevel {
		None,
		Amber,
		Red,
	}

	///<summary>One row of Recently closed (12.3, item 6): one closed item, not one contact.</summary>
	public sealed class CrmClosedRow {
		public string Contact { get; set; }="";
		public string CallerId { get; set; }="";
		public string Was { get; set; }="";
		public string Closed { get; set; }="";
		public string How { get; set; }="";
		public string By { get; set; }="";
		public string Note { get; set; }="";
		public CommInboxItem Item { get; set; }=new CommInboxItem();
		public CommContact ContactValue { get; set; }=new CommContact();
	}

	///<summary>How an item closed (12.10), and Recently closed's rows.</summary>
	public static class CrmClosedWords {
		public const string ResourceCalls="/comm/calls/";
		public const string ResourceTexts="/comm/texts/";

		///<summary>The call that closed an item on its own (Responded by a call): its CallNum, or null. Read with getCommCall for the rows shown (12.9).
		///</summary>
		public static long? GetClosingCallNum(CommInboxItem commInboxItem) {
			if(commInboxItem.Resolution!="Responded" || commInboxItem.ClosedByResource==null
				|| !commInboxItem.ClosedByResource.StartsWith(ResourceCalls,StringComparison.Ordinal))
			{
				return null;
			}
			if(long.TryParse(commInboxItem.ClosedByResource.Substring(ResourceCalls.Length),NumberStyles.None,CultureInfo.InvariantCulture,out long callNum)) {
				return callNum;
			}
			return null;
		}

		///<summary>CRM-2 (crm.md 14.7): the text that closed an item on its own (Responded by a text): its TextNum, or null. Read with getCommText for
		///the rows shown, each once.</summary>
		public static long? GetClosingTextNum(CommInboxItem commInboxItem) {
			if(commInboxItem.Resolution!="Responded" || commInboxItem.ClosedByResource==null
				|| !commInboxItem.ClosedByResource.StartsWith(ResourceTexts,StringComparison.Ordinal))
			{
				return null;
			}
			if(long.TryParse(commInboxItem.ClosedByResource.Substring(ResourceTexts.Length),NumberStyles.None,CultureInfo.InvariantCulture,out long textNum)) {
				return textNum;
			}
			return null;
		}

		///<summary>The How column. commContact: the contact as listed (its status says how a person sorted it); commCall: the call that closed it, when
		///read; commText: the text that closed it, when read (CRM-2), and funcUserName who sent it.</summary>
		public static string How(CommInboxItem commInboxItem,CommContact commContact,CommCall? commCall,TimeZoneInfo timeZoneInfo,CommText? commText=null,
			Func<long,string>? funcUserName=null)
		{
			bool isByPerson=commInboxItem.ResolvedByUserNum>0;
			switch(commInboxItem.Resolution) {
				case "Responded":
					if(commInboxItem.ClosedByResource!=null && commInboxItem.ClosedByResource.StartsWith(ResourceTexts,StringComparison.Ordinal)) {
						if(commText!=null) {
							//CRM-2 (14.7): from the text itself: who sent it and when.
							string sender=commText.SentByUserNum>0 && funcUserName!=null ? funcUserName(commText.SentByUserNum!.Value) : "";
							return "Closed automatically: "+(sender=="" ? "staff" : sender)+" texted them at "+CommFormat.TimeText(commText.DateTime,timeZoneInfo);
						}
						//Not read (no Text Message View, or gone): its time is the item's close time (12.9).
						return "Closed automatically: staff texted them"
							+(commInboxItem.DateTimeResolved==null ? "" : " at "+CommFormat.TimeText(commInboxItem.DateTimeResolved.Value,timeZoneInfo));
					}
					if(commCall==null) {
						return "Closed automatically: staff called back"
							+(commInboxItem.DateTimeResolved==null ? "" : " at "+CommFormat.TimeText(commInboxItem.DateTimeResolved.Value,timeZoneInfo));
					}
					List<string> listParts=new List<string>();
					if(!string.IsNullOrWhiteSpace(commCall.Extension)) {
						listParts.Add("ext. "+ApiTransport.CleanText(commCall.Extension,20));
					}
					if(commCall.Outcome=="OutboundUnanswered" || commCall.DateTimeAnswered==null) {
						listParts.Add("no answer");
					}
					string duration=CommFormat.DurationText(commCall.Duration);
					if(duration!="") {
						listParts.Add(duration);
					}
					return "Closed automatically: staff called back at "+CommFormat.TimeText(commCall.DateTimeStart,timeZoneInfo)
						+(listParts.Count==0 ? "" : " ("+string.Join(", ",listParts)+")");
				case "Booked":
					return isByPerson ? "Sorted as patient (new patient)" : "Closed automatically: booked";
				case "NotALead":
					if(!isByPerson) {
						return "Closed automatically: found to be a patient";
					}
					switch(commContact.Stage) {
						case "ExistingPatient": return "Sorted as patient (already a patient)";
						case "Business": return "Sorted as business";
						case "Lost": return "Not going ahead: "+CommFormat.LostReasonText(commContact.LostReason);
						default: return "Sorted as not a lead";
					}
				case "Handled":
					//Sorting a new number as a Lead closes its NewNumber item as Handled, with no note (the API's Classify).
					if(commInboxItem.Reason=="NewNumber" && string.IsNullOrWhiteSpace(commInboxItem.ResolutionNote)) {
						return "Sorted as lead";
					}
					return "Marked handled";
				case "MarkedSpam": return "Marked spam";
				case "FollowUpChanged": return "Follow-up date changed";
				case "Noted": return "Note written";
				case "Filed": return "Fax filed";
				default: return CommFormat.ResolutionText(commInboxItem.Resolution);
			}
		}

		///<summary>Recently closed's rows: every closed item of the rows, newest first. dictCalls: the calls read for the items a call closed.</summary>
		public static List<CrmClosedRow> Build(IEnumerable<CommInboxRow> listRows,TimeZoneInfo timeZoneInfo,Func<long,string> funcUserName,
			IReadOnlyDictionary<long,CommCall> dictCalls,IReadOnlyDictionary<long,CommText>? dictTexts=null)
		{
			List<CrmClosedRow> listClosedRows=new List<CrmClosedRow>();
			foreach(CommInboxRow commInboxRow in listRows) {
				foreach(CommInboxItem commInboxItem in commInboxRow.Items.Where(x => !x.IsOpen)) {
					long? callNum=GetClosingCallNum(commInboxItem);
					CommCall? commCall=callNum!=null && dictCalls.TryGetValue(callNum.Value,out CommCall? commCallRead) ? commCallRead : null;
					long? textNum=GetClosingTextNum(commInboxItem);
					CommText? commText=textNum!=null && dictTexts!=null && dictTexts.TryGetValue(textNum.Value,out CommText? commTextRead) ? commTextRead : null;
					listClosedRows.Add(new CrmClosedRow {
						Contact=CrmInboxRows.ContactText(commInboxRow.Contact),
						CallerId=CrmInboxRows.CallerIdText(commInboxRow.Contact,commInboxRow.CallerName),
						Was=CommFormat.InboxReasonText(commInboxItem.Reason),
						Closed=CommFormat.DateTimeText(commInboxItem.DateTimeResolved??commInboxItem.DateTimeLastEvent,timeZoneInfo),
						How=How(commInboxItem,commInboxRow.Contact,commCall,timeZoneInfo,commText,funcUserName),
						By=commInboxItem.ResolvedByUserNum>0 ? funcUserName(commInboxItem.ResolvedByUserNum!.Value) : "",
						Note=CommTimelineRows.OneLine(commInboxItem.ResolutionNote),
						Item=commInboxItem,
						ContactValue=commInboxRow.Contact,
					});
				}
			}
			return listClosedRows.OrderByDescending(x => x.Item.DateTimeResolved??x.Item.DateTimeLastEvent).ThenByDescending(x => x.Item.InboxItemNum).ToList();
		}
	}

	///<summary>The Contact and Phone columns of the inbox and the contact lists (12.3, 12.4).</summary>
	public static class CrmInboxRows {
		///<summary>Whether the contact has a name of its own or its chart's (DisplayName is otherwise the formatted number).</summary>
		public static bool HasName(CommContact commContact) {
			return !string.IsNullOrWhiteSpace(commContact.FName) || !string.IsNullOrWhiteSpace(commContact.LName)
				|| !string.IsNullOrWhiteSpace(commContact.PatientName);
		}

		///<summary>The name; without one the number.</summary>
		public static string ContactText(CommContact commContact) {
			if(HasName(commContact) && !string.IsNullOrWhiteSpace(commContact.DisplayName)) {
				return ApiTransport.CleanText(commContact.DisplayName,200).Trim();
			}
			return CommFormat.FormatPhone(commContact.Phone);
		}

		///<summary>The Caller ID column (docs/specs/no-api-question.md, section 3): the name that the phone company sends, of the row's own call when it has one; "" for none.</summary>
		public static string CallerIdText(CommContact commContact,string? callerNameRow=null) {
			return CallerIdText(!string.IsNullOrWhiteSpace(callerNameRow) ? callerNameRow : commContact.CallerName);
		}

		public static string CallerIdText(string? callerName) {
			return ApiTransport.CleanText(callerName,100).Trim();
		}

		///<summary>The Phone column: the number when the row shows a name, else "".</summary>
		public static string PhoneText(CommContact commContact) {
			return HasName(commContact) ? CommFormat.FormatPhone(commContact.Phone) : "";
		}
	}
	#endregion The inbox

	#region Calls going on now (12.3, 12.5.2)
	public enum CrmLiveBandMode {
		///<summary>Live calls are off, or no call is going on: nothing shows.</summary>
		Hidden,
		///<summary>"Calls in progress can't be seen right now."</summary>
		Stale,
		Rows,
	}

	public sealed class CrmLiveRow {
		public string Caller { get; set; }="";
		public string CallerId { get; set; }="";
		public string State { get; set; }="";
		public string Time { get; set; }="";
		///<summary>Open for a contact the API knows; Add and open for a new number.</summary>
		public bool IsKnownContact { get; set; }
		public CommLiveCall Call { get; set; }=new CommLiveCall();
	}

	public static class CrmLiveCalls {
		public const string LineStale="Calls in progress can't be seen right now.";
		public const string TextOpen="Open";
		public const string TextAddAndOpen="Add and open";
		///<summary>How often On a call now is read while the Inbox tab or a contact window is on screen and the user is active (crm.md 12.15, answer 4).
		///</summary>
		public const int PollSeconds=10;

		public static CrmLiveBandMode Mode(CommLiveCallList? commLiveCallList) {
			if(commLiveCallList==null || commLiveCallList.IsEnabled==false) {
				return CrmLiveBandMode.Hidden;
			}
			if(commLiveCallList.IsStale) {
				return CrmLiveBandMode.Stale;
			}
			return commLiveCallList.Items.Count==0 ? CrmLiveBandMode.Hidden : CrmLiveBandMode.Rows;
		}

		public static List<CrmLiveRow> Rows(CommLiveCallList commLiveCallList) {
			List<CrmLiveRow> listRows=new List<CrmLiveRow>();
			foreach(CommLiveCall commLiveCall in commLiveCallList.Items.OrderBy(x => x.DateTimeStart)) {
				string contactName=ApiTransport.CleanText(commLiveCall.ContactName,200).Trim();
				listRows.Add(new CrmLiveRow {
					Caller=contactName!="" ? contactName : CommFormat.FormatPhone(commLiveCall.Phone),
					CallerId=CrmInboxRows.CallerIdText(commLiveCall.CallerName),
					State=commLiveCall.State=="Answered" ? "Answered" : "Not answered yet",
					Time=ElapsedText(commLiveCall.DateTimeStart,commLiveCallList.ServerDateTime),
					IsKnownContact=commLiveCall.ContactNum>0,
					Call=commLiveCall,
				});
			}
			return listRows;
		}

		///<summary>"2:31" (minutes and seconds), "1:02:31" past an hour; "0:00" for a start after the answer's time.</summary>
		public static string ElapsedText(DateTimeOffset dateTimeStart,DateTimeOffset dateTimeNow) {
			TimeSpan timeSpan=dateTimeNow-dateTimeStart;
			if(timeSpan<TimeSpan.Zero) {
				timeSpan=TimeSpan.Zero;
			}
			if(timeSpan.TotalHours>=1) {
				return ((int)timeSpan.TotalHours).ToString(CultureInfo.InvariantCulture)+":"+timeSpan.Minutes.ToString("00",CultureInfo.InvariantCulture)+":"
					+timeSpan.Seconds.ToString("00",CultureInfo.InvariantCulture);
			}
			return ((int)timeSpan.TotalMinutes).ToString(CultureInfo.InvariantCulture)+":"+timeSpan.Seconds.ToString("00",CultureInfo.InvariantCulture);
		}

		///<summary>The contact window's call bar (12.5.2, item 2): on a call now, else an answered call waiting for its note, else "".</summary>
		public static string CallBar(CommContact commContact,CommLiveCallList? commLiveCallList,IReadOnlyList<CommTimelineEntry> listEntries,
			TimeZoneInfo timeZoneInfo)
		{
			if(commLiveCallList!=null && Mode(commLiveCallList)==CrmLiveBandMode.Rows) {
				CommLiveCall? commLiveCall=commLiveCallList.Items.FirstOrDefault(x => x.ContactNum==commContact.ContactNum);
				if(commLiveCall!=null) {
					return "On a call with the office now, "+ElapsedText(commLiveCall.DateTimeStart,commLiveCallList.ServerDateTime)
						+". Write what they say in the note below as you talk.";
				}
			}
			CommTimelineEntry? commTimelineEntry=GetCallWaitingForNote(commContact,listEntries);
			if(commTimelineEntry!=null) {
				return "No note yet for the call answered at "+CommFormat.TimeText(commTimelineEntry.DateTime,timeZoneInfo)
					+". Write one below: saving it clears it from the inbox.";
			}
			return "";
		}

		///<summary>Whether the contact is on a call with the office now.</summary>
		public static bool IsOnCall(CommContact commContact,CommLiveCallList? commLiveCallList) {
			return commLiveCallList!=null && Mode(commLiveCallList)==CrmLiveBandMode.Rows
				&& commLiveCallList.Items.Any(x => x.ContactNum==commContact.ContactNum);
		}

		///<summary>The answered call waiting for its note: with an open CallNote reason, the newest call in the history that staff answered (By) and that
		///has no note. The timeline does not say which call the inbox item is about, so the newest answered call without a note is taken.</summary>
		public static CommTimelineEntry? GetCallWaitingForNote(CommContact commContact,IReadOnlyList<CommTimelineEntry> listEntries) {
			if(commContact.OpenInboxReasons==null || !commContact.OpenInboxReasons.Contains("CallNote")) {
				return null;
			}
			return listEntries.Where(x => x.Kind=="Call" && x.Direction=="Inbound" && x.UserNum>0 && (x.Notes==null || x.Notes.Count==0) && x.Key>0)
				.OrderByDescending(x => x.DateTime).FirstOrDefault();
		}
	}
	#endregion Calls going on now

	#region The Sync tab (12.4.2)
	public sealed class CrmSyncRow {
		public string Source { get; set; }="";
		public string State { get; set; }="";
		public string LastGoodRead { get; set; }="";
		public string Problem { get; set; }="";
		public string Stored { get; set; }="";
		public string Unusable { get; set; }="";
		///<summary>Behind or Down: the row is coloured.</summary>
		public bool IsProblem { get; set; }
	}

	public static class CrmSyncRows {
		public const string Note="The OpenPMS API reads these sources; one shows as down when it has had no good read for longer than it should take.";
		public const string Empty="No calls or texts sync yet.";

		public static string SourceText(string source) {
			switch(source) {
				case "CallHistory": return "Call history";
				case "LiveCalls": return "Calls going on now";
				case "Texts": return "Texts";
				case "Email": return "Email";
				case "Fax": return "Fax";
				case "ChartMatching": return "Chart matching";
				case "Inbox": return "Inbox";
				default: return ApiTransport.CleanText(source,40);
			}
		}

		public static string StateText(string state) {
			switch(state) {
				case "Ok": return "OK";
				case "Stale": return "Behind";
				case "Failing": return "Down";
				case "Disabled": return "Off";
				default: return ApiTransport.CleanText(state,40);
			}
		}

		public static List<CrmSyncRow> Build(GetCommStatusResponse getCommStatusResponse,TimeZoneInfo timeZoneInfo) {
			List<CrmSyncRow> listRows=new List<CrmSyncRow>();
			foreach(CommSourceStatus commSourceStatus in getCommStatusResponse.Sources) {
				List<string> listProblems=new List<string>();
				if(commSourceStatus.ConsecutiveFailures>0) {
					string failed=commSourceStatus.ConsecutiveFailures.Value.ToString(CultureInfo.CurrentCulture)+" failed in a row";
					if(commSourceStatus.DateTimeLastError!=null) {
						failed+=", last "+CommFormat.TimeText(commSourceStatus.DateTimeLastError.Value,timeZoneInfo);
					}
					string error=ApiTransport.CleanText(commSourceStatus.LastError,200).Trim();
					listProblems.Add(error=="" ? failed : failed+": "+error);
				}
				string warning=ApiTransport.CleanText(commSourceStatus.LastWarning,200).Trim();
				if(warning!="") {
					listProblems.Add("Warning"+(commSourceStatus.DateTimeLastWarning==null ? "" : " at "
						+CommFormat.TimeText(commSourceStatus.DateTimeLastWarning.Value,timeZoneInfo))+": "+warning);
				}
				listRows.Add(new CrmSyncRow {
					Source=SourceText(commSourceStatus.Source),
					State=StateText(commSourceStatus.State),
					LastGoodRead=CommFormat.DateTimeText(commSourceStatus.DateTimeLastSuccess,timeZoneInfo),
					Problem=string.Join("; ",listProblems),
					Stored=commSourceStatus.StoredRecords==null ? "" : commSourceStatus.StoredRecords.Value.ToString("N0",CultureInfo.CurrentCulture),
					Unusable=commSourceStatus.UnparsedRecords==null ? "" : commSourceStatus.UnparsedRecords.Value.ToString("N0",CultureInfo.CurrentCulture),
					IsProblem=commSourceStatus.State=="Stale" || commSourceStatus.State=="Failing",
				});
			}
			return listRows;
		}
	}
	#endregion The Sync tab

	#region Saved apart (12.5.1, item 5) and the inbox's wait for a box (12.3)
	///<summary>Assigned to and Follow up each save at once on their own, as the website saves them: an update of that one field (null clears it).
	///</summary>
	public static class CrmContactUpdates {
		///<summary>The update of Assigned to; null when it is what the contact has (nothing to send).</summary>
		public static CommContactUpdate? Assigned(CommContact commContact,long? assignedUserNum) {
			long? assignedOriginal=commContact.AssignedUserNum>0 ? commContact.AssignedUserNum : null;
			long? assigned=assignedUserNum>0 ? assignedUserNum : null;
			if(assigned==assignedOriginal) {
				return null;
			}
			CommContactUpdate commContactUpdate=new CommContactUpdate();
			if(assigned==null) {
				commContactUpdate.Clear("AssignedUserNum");
			}
			else {
				commContactUpdate.AssignedUserNum=assigned;
			}
			return commContactUpdate;
		}

		///<summary>The update of Follow up (null clears it); problem says why it cannot be sent (from now to two years ahead, the API's rule).</summary>
		public static CommContactUpdate? FollowUp(DateTimeOffset? followUpAt,DateTimeOffset now,out string problem) {
			problem="";
			CommContactUpdate commContactUpdate=new CommContactUpdate();
			if(followUpAt==null) {
				commContactUpdate.Clear("FollowUpAt");
				return commContactUpdate;
			}
			if(followUpAt.Value<now || followUpAt.Value>now.AddYears(2)) {
				problem="The follow-up must be between now and two years ahead.";
				return null;
			}
			commContactUpdate.FollowUpAt=followUpAt;
			return commContactUpdate;
		}
	}

	///<summary>The refresh of the inbox waits while a box is open, at most two minutes; then it reads the list and the box stays with what was typed and
	///the SeenAt it was opened with (12.3).</summary>
	public static class CrmInboxBoxWait {
		public static readonly TimeSpan MaxWait=TimeSpan.FromMinutes(2);

		///<summary>dateTimeBoxOpened: when the open box was opened, or null with none open.</summary>
		public static bool IsWaiting(DateTimeOffset? dateTimeBoxOpened,DateTimeOffset now) {
			return dateTimeBoxOpened!=null && now-dateTimeBoxOpened.Value<MaxWait;
		}
	}
	#endregion Saved apart

	#region Paging (12.15, answer 3)
	///<summary>Previous and Next under a list, as the website pages: one page at a time, by Offset.</summary>
	public sealed class CrmPager {
		public int PageSize { get; }
		public int Offset { get; private set; }
		///<summary>Whether the last page read was full (so a next page may exist).</summary>
		public bool HasNext { get; private set; }

		public CrmPager(int pageSize=CommClient.PageSize) {
			PageSize=pageSize;
		}

		public bool HasPrevious {
			get {
				return Offset>0;
			}
		}

		public void First() {
			Offset=0;
			HasNext=false;
		}

		public int NextOffset {
			get {
				return Offset+PageSize;
			}
		}

		public int PreviousOffset {
			get {
				return Math.Max(0,Offset-PageSize);
			}
		}

		///<summary>A page was read at offset with this many items (and the API's Next link, when it gives one).</summary>
		public void Read(int offset,int count,string? next=null) {
			Offset=Math.Max(0,offset);
			HasNext=next!=null ? next!="" : count>=PageSize;
		}

		///<summary>"1-100", "101-140"; "" for an empty first page.</summary>
		public string RangeText(int count) {
			if(count==0) {
				return Offset==0 ? "" : "None from "+(Offset+1).ToString(CultureInfo.CurrentCulture);
			}
			return (Offset+1).ToString(CultureInfo.CurrentCulture)+"-"+(Offset+count).ToString(CultureInfo.CurrentCulture);
		}
	}
	#endregion Paging
}
