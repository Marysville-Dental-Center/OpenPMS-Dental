// Scheduling releases: what the appointment window's Scheduling group, the Chart's Scheduling column and the tracker's Released filter show and
// send. Package SREL-1 (docs/specs/scheduling-releases.md, sections 3 and 4). No window and no database, so it is tested on its own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Scheduling {
	///<summary>How a planned appointment gets scheduled, as the Scheduling group edits it.</summary>
	public enum SchedulingReleaseChoice {
		///<summary>Not released: as Open Dental has it (requests only).</summary>
		NotReleased,
		///<summary>The patient books online from the options (SelfSchedule).</summary>
		PatientBooks,
		///<summary>Staff schedule it with the preferences (StaffSchedule).</summary>
		StaffSchedule,
	}

	///<summary>The Scheduling group's values. Windows or operatories empty take the provider's defaults (the API's rule since SREL-2).</summary>
	public sealed class SchedulingReleaseDraft {
		public SchedulingReleaseChoice Choice;
		///<summary>SREL-3 (owner, 2026-12-09: "Add 'Any time'"): PatientBooks at any time in the provider's schedule, in any operatory the provider is
		///scheduled in, the provider's defaults set aside (the API's AnyTime); the windows and operatories are not sent.</summary>
		public bool IsAnyTime;
		public long ProvNum;
		public List<long> ListOperatoryNums=new List<long>();
		public List<SchedulingReleaseWindow> ListWindows=new List<SchedulingReleaseWindow>();
		public DateTime? DateEarliest;
		public DateTime? DateLatest;
		///<summary>0 for none.</summary>
		public long AfterAptNum;
		public int AfterMinDays;
		public int? AfterMaxDays;
		public string NotePatient="";
		public string NoteStaff="";
		public bool Notify=true;
		public string Urgency=SchedulingReleaseLogic.UrgencyRoutine;
		public List<string> ListPartsOfDay=new List<string>();
		public bool NeedsAssistant;
		public bool WithNextRecall;
	}

	public static class SchedulingReleaseLogic {
		public const string ModeSelf="SelfSchedule";
		public const string ModeStaff="StaffSchedule";
		public const string StateWaiting="Waiting";
		public const string StateOpen="Open";
		public const string StateExhausted="Exhausted";
		public const string StateBooked="Booked";
		public const string StateExpired="Expired";
		public const string StateWithdrawn="Withdrawn";
		public const string WaitingSignature="Signature";
		public const string WaitingPriorVisit="PriorVisit";
		///<summary>A procedure is on no open or chosen treatment option: the provider has not saved one yet, or it is on declined options only
		///(TP-DECLINE; the API's spec 62d1955).</summary>
		public const string WaitingSavedPlan="SavedPlan";
		public const string UrgencyRoutine="Routine";
		public const string UrgencySoon="Soon";
		public const string UrgencyAsap="Asap";
		public const string UrgencyByDate="ByDate";
		///<summary>The API's limits (SchedulingReleaseCreate).</summary>
		public const int MaxNotePatientLength=500;
		public const int MaxNoteStaffLength=1000;
		public const int MaxWindows=50;
		///<summary>The preview's span, the design's "next three weeks" (the operation's own limit).</summary>
		public const int PreviewDays=21;
		///<summary>The states in which a release still asks for something: shown first, and the only ones that can be changed or withdrawn.</summary>
		public static IReadOnlyList<string> ListOpenStates { get; }=Array.AsReadOnly(new[] { StateExhausted,StateWaiting,StateOpen });
		public static IReadOnlyList<string> ListUrgencies { get; }=Array.AsReadOnly(new[] { UrgencyRoutine,UrgencySoon,UrgencyAsap,UrgencyByDate });
		public static IReadOnlyList<string> ListWeekdays { get; }=Array.AsReadOnly(new[] { "Monday","Tuesday","Wednesday","Thursday","Friday","Saturday","Sunday" });

		public static bool IsOpen(SchedulingRelease schedulingRelease) {
			return ListOpenStates.Contains(schedulingRelease.State);
		}

		///<summary>Urgency and the appointment's priority are one concept (owner, 2026-12-07): Soon and ASAP are ASAP.</summary>
		public static bool IsAsap(string? urgency) {
			return urgency==UrgencySoon || urgency==UrgencyAsap;
		}

		///<summary>The urgency after staff tick or clear the window's ASAP box: ticking makes Routine or By date ASAP; clearing makes Soon or ASAP
		///Routine; otherwise it stays.</summary>
		public static string UrgencyAfterAsapBox(bool isAsapChecked,string? urgency) {
			string urgencyNow=string.IsNullOrEmpty(urgency) ? UrgencyRoutine : urgency!;
			if(isAsapChecked && !IsAsap(urgencyNow)) {
				return UrgencyAsap;
			}
			if(!isAsapChecked && IsAsap(urgencyNow)) {
				return UrgencyRoutine;
			}
			return urgencyNow;
		}

		///<summary>What staff read for an urgency.</summary>
		public static string GetUrgencyText(string? urgency) {
			switch(urgency) {
				case UrgencySoon: return "Soon";
				case UrgencyAsap: return "ASAP";
				case UrgencyByDate: return "By date";
				default: return "Routine";
			}
		}

		///<summary>The one release a planned appointment shows, by PlannedAptNum: an open one (Exhausted, Waiting, Open), else the latest Booked or
		///Expired; a withdrawn release shows nothing (the visit is not released).</summary>
		public static Dictionary<long,SchedulingRelease> GetShownByPlannedApt(IEnumerable<SchedulingRelease> listReleases) {
			Dictionary<long,SchedulingRelease> dict=new Dictionary<long,SchedulingRelease>();
			foreach(IGrouping<long,SchedulingRelease> group in listReleases.GroupBy(x => x.PlannedAptNum)) {
				SchedulingRelease? schedulingRelease=group.Where(IsOpen).OrderByDescending(x => x.DateTimeCreated).FirstOrDefault()
					??group.Where(x => x.State==StateBooked || x.State==StateExpired).OrderByDescending(x => x.DateTimeCreated).FirstOrDefault();
				if(schedulingRelease!=null) {
					dict[group.Key]=schedulingRelease;
				}
			}
			return dict;
		}

		///<summary>The state line of the Chart's column and the group: "Online until Jan 30", "Waiting for a saved plan", "Waiting for signature", "Waiting for prior visit",
		///"Options all taken", "Staff - ASAP", "Booked Jan 12", "Expired Jan 30"; an automatic release is prefixed "Auto: Fillings, ". funcGetAptDate
		///gives a booked appointment's date (null when not found). Dates in the current culture: a person reads them.</summary>
		public static string GetStateText(SchedulingRelease? schedulingRelease,Func<long,DateTime?> funcGetAptDate) {
			if(schedulingRelease==null || schedulingRelease.State==StateWithdrawn) {
				return "";
			}
			string text;
			switch(schedulingRelease.State) {
				case StateWaiting:
					//What the release waits for, in the order it comes: a saved plan, its signature, the prior visit. An unknown reason or none reads
					//as signature, as before.
					List<string> listWaits=new List<string>();
					if(schedulingRelease.WaitingFor.Contains(WaitingSavedPlan)) {
						listWaits.Add("a saved plan");
					}
					if(schedulingRelease.WaitingFor.Contains(WaitingSignature)) {
						listWaits.Add("signature");
					}
					if(schedulingRelease.WaitingFor.Contains(WaitingPriorVisit)) {
						listWaits.Add("prior visit");
					}
					if(listWaits.Count==0) {
						listWaits.Add("signature");
					}
					text="Waiting for "+(listWaits.Count==1 ? listWaits[0]
						: string.Join(", ",listWaits.Take(listWaits.Count-1))+" and "+listWaits[listWaits.Count-1]);
					break;
				case StateExhausted:
					text="Options all taken";
					break;
				case StateBooked:
					DateTime? dateBooked=schedulingRelease.BookedAptNum==null ? (DateTime?)null : funcGetAptDate(schedulingRelease.BookedAptNum.Value);
					text=dateBooked==null ? "Booked" : "Booked "+FormatDay(dateBooked.Value);
					break;
				case StateExpired:
					text="Expired "+FormatDay(ToDateTime(schedulingRelease.DateLatest));
					break;
				default://Open
					text=schedulingRelease.Mode==ModeStaff
						? "Staff - "+GetUrgencyText(schedulingRelease.Preferences?.Urgency)
						: "Online until "+FormatDay(ToDateTime(schedulingRelease.DateLatest));
					break;
			}
			if(!string.IsNullOrEmpty(schedulingRelease.RuleName)) {
				text="Auto: "+schedulingRelease.RuleName+", "+char.ToLower(text[0],CultureInfo.CurrentCulture)+text.Substring(1);
			}
			return text;
		}

		private static string FormatDay(DateTime date) {
			return date.ToString("MMM d",CultureInfo.CurrentCulture);
		}

		public static DateTime ToDateTime(DateOnly dateOnly) {
			return dateOnly.ToDateTime(TimeOnly.MinValue);
		}

		public static DateOnly ToDateOnly(DateTime dateTime) {
			return DateOnly.FromDateTime(dateTime);
		}

		///<summary>The group's values for a release already made.</summary>
		public static SchedulingReleaseDraft ToDraft(SchedulingRelease schedulingRelease) {
			return new SchedulingReleaseDraft {
				Choice=schedulingRelease.Mode==ModeStaff ? SchedulingReleaseChoice.StaffSchedule : SchedulingReleaseChoice.PatientBooks,
				IsAnyTime=schedulingRelease.Mode!=ModeStaff && schedulingRelease.AnyTime==true,
				ProvNum=schedulingRelease.ProvNum??0,
				ListOperatoryNums=schedulingRelease.OperatoryNums?.ToList()??new List<long>(),
				ListWindows=schedulingRelease.Windows?.Select(CopyWindow).ToList()??new List<SchedulingReleaseWindow>(),
				DateEarliest=ToDateTime(schedulingRelease.DateEarliest),
				DateLatest=ToDateTime(schedulingRelease.DateLatest),
				AfterAptNum=schedulingRelease.After?.AptNum??0,
				AfterMinDays=schedulingRelease.After?.MinDays??0,
				AfterMaxDays=schedulingRelease.After?.MaxDays,
				NotePatient=schedulingRelease.NotePatient??"",
				NoteStaff=schedulingRelease.NoteStaff??"",
				Notify=false,//a change tells the patient only when staff tick it again
				Urgency=string.IsNullOrEmpty(schedulingRelease.Preferences?.Urgency) ? UrgencyRoutine : schedulingRelease.Preferences!.Urgency!,
				ListPartsOfDay=schedulingRelease.Preferences?.PartsOfDay?.ToList()??new List<string>(),
				NeedsAssistant=schedulingRelease.Preferences?.NeedsAssistant??false,
				WithNextRecall=schedulingRelease.Preferences?.WithNextRecall??false,
			};
		}

		private static SchedulingReleaseWindow CopyWindow(SchedulingReleaseWindow window) {
			return new SchedulingReleaseWindow { DateFrom=window.DateFrom,DateTo=window.DateTo,Days=window.Days?.ToList(),Start=window.Start,End=window.End };
		}

		///<summary>What is wrong with the group's values, each a sentence for staff; empty when they can be sent. today: the practice's date.</summary>
		public static List<string> Validate(SchedulingReleaseDraft draft,DateTime today) {
			List<string> listErrors=new List<string>();
			if(draft.Choice==SchedulingReleaseChoice.NotReleased) {
				return listErrors;
			}
			if(draft.DateEarliest!=null && draft.DateLatest!=null && draft.DateLatest.Value.Date<draft.DateEarliest.Value.Date) {
				listErrors.Add("The latest date is before the earliest date.");
			}
			if(draft.DateLatest!=null && draft.DateLatest.Value.Date<today.Date) {
				listErrors.Add("The latest date has passed.");
			}
			if(draft.AfterAptNum>0) {
				if(draft.AfterMinDays<0) {
					listErrors.Add("The days after the other visit cannot be negative.");
				}
				if(draft.AfterMaxDays!=null && draft.AfterMaxDays.Value<draft.AfterMinDays) {
					listErrors.Add("The most days after the other visit are fewer than the least.");
				}
			}
			if(draft.NotePatient.Length>MaxNotePatientLength) {
				listErrors.Add("The note to the patient is longer than "+MaxNotePatientLength+" characters.");
			}
			if(draft.NoteStaff.Length>MaxNoteStaffLength) {
				listErrors.Add("The note to staff is longer than "+MaxNoteStaffLength+" characters.");
			}
			if(draft.Choice==SchedulingReleaseChoice.PatientBooks) {
				if(draft.ListWindows.Count>MaxWindows) {
					listErrors.Add("At most "+MaxWindows+" options.");
				}
				for(int i=0;i<draft.ListWindows.Count;i++) {
					string error=ValidateWindow(draft.ListWindows[i]);
					if(error!="") {
						listErrors.Add("Option "+(i+1)+": "+error);
					}
				}
			}
			return listErrors;
		}

		///<summary>"" when the window is whole: dates in order, times HH:MM with the start before the end, known weekdays.</summary>
		public static string ValidateWindow(SchedulingReleaseWindow window) {
			if(window.DateTo<window.DateFrom) {
				return "the last day is before the first.";
			}
			if(!TryParseTime(window.Start,isEnd:false,out int minutesStart) || !TryParseTime(window.End,isEnd:true,out int minutesEnd)) {
				return "times are written HH:MM.";
			}
			if(minutesEnd<=minutesStart) {
				return "the end is not after the start.";
			}
			if(window.Days!=null && window.Days.Any(x => !ListWeekdays.Contains(x))) {
				return "a day is not a weekday.";
			}
			return "";
		}

		///<summary>HH:MM, 00:00 to 23:59, and 24:00 for an end.</summary>
		public static bool TryParseTime(string? text,bool isEnd,out int minutes) {
			minutes=0;
			if(text==null || text.Length!=5 || text[2]!=':') {
				return false;
			}
			if(!int.TryParse(text.Substring(0,2),NumberStyles.None,CultureInfo.InvariantCulture,out int hours)
				|| !int.TryParse(text.Substring(3,2),NumberStyles.None,CultureInfo.InvariantCulture,out int mins) || mins>59)
			{
				return false;
			}
			if(hours>23 && !(isEnd && hours==24 && mins==0)) {
				return false;
			}
			minutes=hours*60+mins;
			return true;
		}

		private static SchedulingReleasePreferences? ToPreferences(SchedulingReleaseDraft draft) {
			if(draft.Choice!=SchedulingReleaseChoice.StaffSchedule) {
				return null;
			}
			return new SchedulingReleasePreferences { Urgency=draft.Urgency,PartsOfDay=draft.ListPartsOfDay.ToList(),NeedsAssistant=draft.NeedsAssistant,
				WithNextRecall=draft.WithNextRecall };
		}

		private static SchedulingReleaseSequence? ToSequence(SchedulingReleaseDraft draft) {
			if(draft.AfterAptNum<=0) {
				return null;
			}
			return new SchedulingReleaseSequence { AptNum=draft.AfterAptNum,MinDays=draft.AfterMinDays,MaxDays=draft.AfterMaxDays };
		}

		///<summary>The request that makes the release. A value staff left empty is sent as null, so the server takes the provider's preset (operatories,
		///windows, latest date: SREL-3, owner 2026-12-09, a release by hand takes the provider's latest date) or its default (earliest tomorrow, latest from
		///the rule set). Windows: only for PatientBooks; an empty list is sent as null too, the preset's windows. IsAnyTime (PatientBooks only): AnyTime,
		///with no operatories and no windows; otherwise AnyTime is left out, so a server without it reads the request as before.</summary>
		public static SchedulingReleaseCreate ToCreate(SchedulingReleaseDraft draft,long plannedAptNum) {
			bool isSelf=draft.Choice==SchedulingReleaseChoice.PatientBooks;
			bool isAnyTime=isSelf && draft.IsAnyTime;
			return new SchedulingReleaseCreate {
				PlannedAptNum=plannedAptNum,
				Mode=isSelf ? ModeSelf : ModeStaff,
				ProvNum=draft.ProvNum>0 ? draft.ProvNum : (long?)null,
				OperatoryNums=!isAnyTime && draft.ListOperatoryNums.Count>0 ? draft.ListOperatoryNums.ToList() : null,
				Windows=!isSelf || isAnyTime ? null : draft.ListWindows.Count>0 ? draft.ListWindows.Select(CopyWindow).ToList() : null,
				AnyTime=isAnyTime ? true : (bool?)null,
				DateEarliest=draft.DateEarliest==null ? (DateOnly?)null : ToDateOnly(draft.DateEarliest.Value),
				DateLatest=draft.DateLatest==null ? (DateOnly?)null : ToDateOnly(draft.DateLatest.Value),
				After=ToSequence(draft),
				NotePatient=draft.NotePatient=="" ? null : draft.NotePatient,
				NoteStaff=draft.NoteStaff=="" ? null : draft.NoteStaff,
				Notify=draft.Notify,
				Preferences=ToPreferences(draft),
			};
		}

		///<summary>The change to send for an open release (updateSchedulingRelease sends only what changed), and the fields to send as null
		///(listNullFields: After or a note cleared). Null when nothing changed. The mode cannot change this way: a different Choice is a withdrawal and
		///a new release (IsModeChange).</summary>
		public static SchedulingReleaseUpdate? ToUpdate(SchedulingReleaseDraft draft,SchedulingRelease schedulingRelease,out List<string> listNullFields) {
			listNullFields=new List<string>();
			SchedulingReleaseDraft draftOld=ToDraft(schedulingRelease);
			SchedulingReleaseUpdate update=new SchedulingReleaseUpdate();
			bool isChanged=false;
			if(draft.ProvNum>0 && draft.ProvNum!=draftOld.ProvNum) {
				update.ProvNum=draft.ProvNum;
				isChanged=true;
			}
			//SREL-3: any time on or off. On: the operatories and windows are not sent (the API clears them). Off: those typed are sent, and the API takes the
			//provider's defaults for those left empty.
			bool isSelf=draft.Choice==SchedulingReleaseChoice.PatientBooks;
			bool isAnyTime=isSelf && draft.IsAnyTime;
			if(isSelf && isAnyTime!=draftOld.IsAnyTime) {
				update.AnyTime=isAnyTime;
				isChanged=true;
			}
			//An update names at least one operatory (the API's rule); emptying the list keeps the release's operatories.
			if(!isAnyTime && draft.ListOperatoryNums.Count>0 && !draft.ListOperatoryNums.OrderBy(x => x).SequenceEqual(draftOld.ListOperatoryNums.OrderBy(x => x))) {
				update.OperatoryNums=draft.ListOperatoryNums.ToList();
				isChanged=true;
			}
			if(isSelf && !isAnyTime && !WindowsEqual(draft.ListWindows,draftOld.ListWindows)) {
				update.Windows=draft.ListWindows.Select(CopyWindow).ToList();
				isChanged=true;
			}
			if(draft.DateEarliest!=null && draft.DateEarliest.Value.Date!=draftOld.DateEarliest?.Date) {
				update.DateEarliest=ToDateOnly(draft.DateEarliest.Value);
				isChanged=true;
			}
			if(draft.DateLatest!=null && draft.DateLatest.Value.Date!=draftOld.DateLatest?.Date) {
				update.DateLatest=ToDateOnly(draft.DateLatest.Value);
				isChanged=true;
			}
			if(draft.AfterAptNum!=draftOld.AfterAptNum || draft.AfterMinDays!=draftOld.AfterMinDays || draft.AfterMaxDays!=draftOld.AfterMaxDays) {
				update.After=ToSequence(draft);
				if(update.After==null) {
					listNullFields.Add("After");
				}
				isChanged=true;
			}
			if(draft.NotePatient!=draftOld.NotePatient) {
				update.NotePatient=draft.NotePatient=="" ? null : draft.NotePatient;
				if(update.NotePatient==null) {
					listNullFields.Add("NotePatient");
				}
				isChanged=true;
			}
			if(draft.NoteStaff!=draftOld.NoteStaff) {
				update.NoteStaff=draft.NoteStaff=="" ? null : draft.NoteStaff;
				if(update.NoteStaff==null) {
					listNullFields.Add("NoteStaff");
				}
				isChanged=true;
			}
			if(draft.Choice==SchedulingReleaseChoice.StaffSchedule && (draft.Urgency!=draftOld.Urgency || draft.NeedsAssistant!=draftOld.NeedsAssistant
				|| draft.WithNextRecall!=draftOld.WithNextRecall || !draft.ListPartsOfDay.OrderBy(x => x,StringComparer.Ordinal)
					.SequenceEqual(draftOld.ListPartsOfDay.OrderBy(x => x,StringComparer.Ordinal),StringComparer.Ordinal)))
			{
				update.Preferences=ToPreferences(draft);
				isChanged=true;
			}
			if(!isChanged) {
				return null;
			}
			update.Notify=draft.Notify;
			return update;
		}

		///<summary>True when the group's choice differs from the release's mode, or is Not released, for an open release: then it is withdrawn (and a
		///new one made for the other mode).</summary>
		public static bool IsModeChange(SchedulingReleaseDraft draft,SchedulingRelease schedulingRelease) {
			SchedulingReleaseChoice choiceOld=schedulingRelease.Mode==ModeStaff ? SchedulingReleaseChoice.StaffSchedule : SchedulingReleaseChoice.PatientBooks;
			return draft.Choice!=choiceOld;
		}

		private static bool WindowsEqual(List<SchedulingReleaseWindow> list1,List<SchedulingReleaseWindow> list2) {
			if(list1.Count!=list2.Count) {
				return false;
			}
			for(int i=0;i<list1.Count;i++) {
				SchedulingReleaseWindow window1=list1[i];
				SchedulingReleaseWindow window2=list2[i];
				if(window1.DateFrom!=window2.DateFrom || window1.DateTo!=window2.DateTo || window1.Start!=window2.Start || window1.End!=window2.End
					|| !(window1.Days??new List<string>()).SequenceEqual(window2.Days??new List<string>(),StringComparer.Ordinal))
				{
					return false;
				}
			}
			return true;
		}

		///<summary>The tracker's Release column (section 4): the state line, then a staff release's preferences and the note to staff, "; " between.
		///</summary>
		public static string GetTrackerText(SchedulingRelease schedulingRelease,Func<long,DateTime?> funcGetAptDate) {
			List<string> listParts=new List<string> { GetStateText(schedulingRelease,funcGetAptDate) };
			SchedulingReleasePreferences? preferences=schedulingRelease.Preferences;
			if(schedulingRelease.Mode==ModeStaff && preferences!=null) {
				List<string> listNeeds=new List<string>();
				if(preferences.PartsOfDay!=null && preferences.PartsOfDay.Count>0) {
					listNeeds.Add(string.Join(", ",preferences.PartsOfDay.Select(x => x.ToLowerInvariant()+"s"))+" only");
				}
				if(preferences.NeedsAssistant==true) {
					listNeeds.Add("needs an assistant");
				}
				if(preferences.WithNextRecall==true) {
					listNeeds.Add("with the next hygiene visit");
				}
				if(preferences.Urgency==UrgencyByDate) {
					listNeeds.Add("by "+FormatDay(ToDateTime(schedulingRelease.DateLatest)));
				}
				if(listNeeds.Count>0) {
					listParts.Add(string.Join(", ",listNeeds));
				}
			}
			if(!string.IsNullOrEmpty(schedulingRelease.NoteStaff)) {
				listParts.Add(schedulingRelease.NoteStaff!);
			}
			return string.Join("; ",listParts.Where(x => x!=""));
		}

		///<summary>The tracker's order of open releases: options all taken first, then waiting, then open.</summary>
		public static int GetTrackerRank(SchedulingRelease schedulingRelease) {
			switch(schedulingRelease.State) {
				case StateExhausted: return 0;
				case StateWaiting: return 1;
				default: return 2;
			}
		}

		///<summary>The preview line under the options: "12 open times in the next 3 weeks", with why the release would wait, or "No open times in the
		///next 3 weeks: give more options or a later date."</summary>
		public static string GetPreviewText(SchedulingReleasePreview preview) {
			string text=preview.Count==0 ? "No open times in the next 3 weeks: give more options or a later date."
				: preview.Count==1 ? "1 open time in the next 3 weeks."
				: preview.Count.ToString(CultureInfo.CurrentCulture)+" open times in the next 3 weeks.";
			List<string> listWaiting=new List<string>();
			if(preview.WaitingFor.Contains(WaitingSignature)) {
				listWaiting.Add("the treatment plan is signed");
			}
			if(preview.WaitingFor.Contains(WaitingPriorVisit)) {
				listWaiting.Add("the prior visit is scheduled");
			}
			if(listWaiting.Count>0) {
				text+=" The patient can book once "+string.Join(" and ",listWaiting)+".";
			}
			return text;
		}
	}
}
