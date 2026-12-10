// API-SET-3 (docs/specs/api-practice-settings.md, sections 2.3 and 5): the online scheduling booking rule sets the OpenPMS API keeps, as Setup >
// Appointments > Online Scheduling and its rule set window show them. The logic the windows share, testable without a window or a database: a rule set
// to the rows of the window's eight tabs (a draft) and back, the checks before sending (in the window's words, with the tab they are on), the draft to
// the JSON sent (createSchedulingRule; updateSchedulingRule with only the fields changed, a list or a part sent whole, a cleared value sent as null),
// the grid's texts (who may book, the open days, the clinic), the permission a save needs and a refusal's message by the window's labels. The window
// never shows or sends Links or Requests.MaxPreferredTimes (constants, design 2.3); an update that sends Requests carries the rule set's own
// MaxPreferredTimes back. SREL-2 added the Releases tab (SchedulingReleaseRulesLogic): Releases is sent whole when it changed, the providers' defaults
// (Releases.Presets) carried back as read. The practice's records are SchedulingRuleChoices.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Scheduling {
	///<summary>The specification's SchedulingAudience values: who books.</summary>
	public static class SchedulingAudiences {
		public const string ExistingPatient="ExistingPatient";
		public const string NewPatient="NewPatient";
		public const string Link="Link";
		public const string Staff="Staff";
		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[] { ExistingPatient,NewPatient,Link,Staff });

		///<summary>The window's words for who books ("Links in messages").</summary>
		public static string GetText(string audience) {
			switch(audience) {
				case ExistingPatient: return "Existing patients";
				case NewPatient: return "New patients";
				case Link: return "Links in messages";
				case Staff: return "Staff";
			}
			return audience;
		}
	}

	///<summary>The specification's SchedulingVisitTypeRule.Mode values.</summary>
	public static class SchedulingVisitModes {
		public const string Book="Book";
		public const string Request="Request";
		public const string Both="Both";
		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[] { Book,Request,Both });

		public static string GetText(string mode) {
			switch(mode) {
				case Book: return "Book a time";
				case Request: return "Request a time";
				case Both: return "Book or request";
			}
			return mode;
		}
	}

	///<summary>The specification's SchedulingCancellationRule.FeeMode values.</summary>
	public static class SchedulingFeeModes {
		public const string PerHourOfVisit="PerHourOfVisit";
		public const string Flat="Flat";
		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[] { PerHourOfVisit,Flat });

		public static string GetText(string feeMode) {
			switch(feeMode) {
				case PerHourOfVisit: return "The code's fee per hour of the visit";
				case Flat: return "The code's fee, once";
			}
			return feeMode;
		}
	}

	///<summary>The specification's SchedulingWeekday values, Monday first.</summary>
	public static class SchedulingWeekdays {
		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[] { "Monday","Tuesday","Wednesday","Thursday","Friday","Saturday","Sunday" });

		///<summary>"Mon" for "Monday".</summary>
		public static string GetShortText(string day) {
			return day.Length>3 ? day.Substring(0,3) : day;
		}
	}

	///<summary>The tabs of the rule set window, by their headers; a check's problem names the tab it is on.</summary>
	public static class SchedulingRuleTabs {
		public const string General="General";
		public const string VisitTypes="Visit types";
		public const string Hours="Hours";
		public const string Booking="Booking";
		public const string Statuses="Statuses";
		public const string Cancellation="Cancellation";
		public const string Requests="Requests and waitlist";
		public const string StaffTasks="Staff tasks";
		///<summary>SREL-2: how the rule set treats scheduling releases (docs/specs/scheduling-releases.md, section 5).</summary>
		public const string Releases="Releases";
		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[] { General,VisitTypes,Hours,Booking,Statuses,Cancellation,Requests,StaffTasks,
			Releases });
	}

	///<summary>One weekday's row of the Hours tab, as typed.</summary>
	public sealed class SchedulingDayDraft {
		public string Day="";
		public bool IsOpen;
		public string OpenText="";
		public string CloseText="";
		///<summary>Blank: no latest start (a visit may start at any time that lets it end by the close).</summary>
		public string LatestStartText="";
		///<summary>"12:00-13:00, 15:00-15:15"; blank for no break.</summary>
		public string BreaksText="";
	}

	///<summary>One visit type of the Visit types tab, as typed.</summary>
	public sealed class SchedulingVisitTypeDraft {
		public long AppointmentTypeNum;
		///<summary>The name patients see; blank: the appointment type's name.</summary>
		public string Label="";
		public string Description="";
		public List<string> Audiences=new List<string>();
		public string Mode=SchedulingVisitModes.Book;
		///<summary>True: every operatory of the rule set; false: only OperatoryNums.</summary>
		public bool IsAllOperatories=true;
		public List<long> OperatoryNums=new List<long>();
		///<summary>True: any provider scheduled in an allowed operatory; false: only ProvNums.</summary>
		public bool IsAnyProvider=true;
		public List<long> ProvNums=new List<long>();
		///<summary>Offered first.</summary>
		public bool IsDefault;

		public SchedulingVisitTypeDraft Copy() {
			SchedulingVisitTypeDraft schedulingVisitTypeDraft=(SchedulingVisitTypeDraft)MemberwiseClone();
			schedulingVisitTypeDraft.Audiences=Audiences.ToList();
			schedulingVisitTypeDraft.OperatoryNums=OperatoryNums.ToList();
			schedulingVisitTypeDraft.ProvNums=ProvNums.ToList();
			return schedulingVisitTypeDraft;
		}
	}

	///<summary>One reason a patient may give with a request, mapped to a visit type (Requests and waitlist tab).</summary>
	public sealed class SchedulingReasonDraft {
		public string Reason="";
		public long AppointmentTypeNum;
		///<summary>The patient picks treatment-planned procedures.</summary>
		public bool NeedsProcedures;

		public SchedulingReasonDraft Copy() {
			return (SchedulingReasonDraft)MemberwiseClone();
		}
	}

	///<summary>The rule set window's rows, tab by tab, as typed (numbers and times as text, checked by SchedulingRuleLogic.Check). A record's number 0 is
	///none.</summary>
	public sealed class SchedulingRuleDraft {
		//General
		public string Name="";
		public bool IsEnabled=true;
		public long ClinicNum;
		public List<string> Audiences=new List<string>();
		public List<long> OperatoryNums=new List<long>();
		///<summary>True: an appointment blocks a time only in its own operatory (BusyOperatoryNums null); false: also in BusyOperatoryNums.</summary>
		public bool IsBusyOnlyBooked=true;
		public List<long> BusyOperatoryNums=new List<long>();
		///<summary>True: every blockout blocks a time (BlockingBlockoutTypes null); false: only the BlockingBlockoutTypes.</summary>
		public bool IsEveryBlockout=true;
		public List<long> BlockingBlockoutTypes=new List<long>();
		//Visit types
		public List<SchedulingVisitTypeDraft> VisitTypes=new List<SchedulingVisitTypeDraft>();
		//Hours: the seven weekdays, Monday first
		public List<SchedulingDayDraft> Days=new List<SchedulingDayDraft>();
		//Booking
		public string SlotStepText="";
		public string LeadTimeText="";
		public string MaxDaysAheadText="";
		///<summary>Blank: no limit.</summary>
		public string MaxFutureAppointmentsText="";
		public bool IsPackingEnabled;
		public string MaxDeadAirText="";
		public string MinUsableGapText="";
		public bool IsEmptyDayWallsOnly;
		//Statuses (confirmation status definitions)
		public long ConfirmExistingPatient;
		public long ConfirmNewPatient;
		public long ConfirmLink;
		public long ConfirmStaff;
		public long ConfirmConfirmed;
		//Cancellation
		public bool PatientMayCancel=true;
		///<summary>True: the late window is the practice's broken appointment interval (Window null); false: CancelWindowText.</summary>
		public bool IsBrokenApptWindow=true;
		public string CancelWindowText="";
		public bool ExemptIfBookedInsideWindow=true;
		public bool MoveInsideWindowIsLate=true;
		///<summary>Blank: no late fee.</summary>
		public string FeeProcCode="";
		public string FeeMode=SchedulingFeeModes.PerHourOfVisit;
		public bool RecordOnTimeCancellation=true;
		//Requests and waitlist
		public long RequestTaskListNum;
		public long RequestTaskPriority;
		public string RequestLengthText="";
		public string RecallHoldDaysText="";
		public List<SchedulingReasonDraft> Reasons=new List<SchedulingReasonDraft>();
		public bool IsWaitlistEnabled=true;
		public string WaitlistMinDaysOutText="";
		//Staff tasks
		public bool TaskBooked=true;
		public bool TaskCancelled=true;
		public bool TaskBookedFromLink=true;
		public bool TaskWaitlistJoined=true;
		public bool TaskBookedFromRelease=true;
		///<summary>The task list the tasks go to (0: none, so no task is filed unless a kind has its own).</summary>
		public long TaskListNum;
		//A task list per kind of event (0: the task list above)
		public long TaskListNewPatientBooked;
		public long TaskListBooked;
		public long TaskListBookedFromLink;
		public long TaskListCancelled;
		public long TaskListWaitlistJoined;
		public long TaskListBookedFromRelease;
		//Releases (SREL-2; SchedulingReleaseRulesLogic): the specification's defaults until read
		public bool ReleasesEnabled;
		public string DefaultLatestDaysText=SchedulingReleaseRulesLogic.DefaultLatestDays.ToString(CultureInfo.InvariantCulture);
		public string SoonDaysText=SchedulingReleaseRulesLogic.DefaultSoonDays.ToString(CultureInfo.InvariantCulture);
		public bool ReopenOnCancel=true;
		public bool NotifyStaffSchedule=true;
		public bool NotifyWaitingSignature=true;
		public bool ExpiryStaffTask=true;
		///<summary>Where the exhaustion task goes for a provider with no user of their own (0: the Staff tasks tab's task list).</summary>
		public long ExhaustedTaskListNum;
		public List<SchedulingAutoRuleDraft> AutoRules=new List<SchedulingAutoRuleDraft>();
		///<summary>The providers' defaults as read: not edited in this window (each provider's window edits its own), sent back unchanged.</summary>
		public List<SchedulingReleasePreset> Presets=new List<SchedulingReleasePreset>();

		///<summary>The weekday's row (Days holds all seven once made by SchedulingRuleLogic).</summary>
		public SchedulingDayDraft GetDay(string day) {
			return Days.First(x => x.Day==day);
		}
	}

	///<summary>The practice's records the rule set window picks from and the grid names: clinics (empty when clinics are off), operatories, appointment
	///types, providers, blockout types, confirmation statuses, task lists, task priorities, and the procedure codes for the late fee. Read from the
	///program's caches when the window opens; fixed lists in the tests and the gallery.</summary>
	public sealed class SchedulingRuleChoices {
		public List<ApiSettingChoice> Clinics { get; set; }=new List<ApiSettingChoice>();
		public List<ApiSettingChoice> Operatories { get; set; }=new List<ApiSettingChoice>();
		public List<ApiSettingChoice> AppointmentTypes { get; set; }=new List<ApiSettingChoice>();
		public List<ApiSettingChoice> Providers { get; set; }=new List<ApiSettingChoice>();
		///<summary>Definitions of the category BlockoutTypes.</summary>
		public List<ApiSettingChoice> BlockoutTypes { get; set; }=new List<ApiSettingChoice>();
		///<summary>Definitions of the category ApptConfirmed.</summary>
		public List<ApiSettingChoice> ConfirmStatuses { get; set; }=new List<ApiSettingChoice>();
		public List<ApiSettingChoice> TaskLists { get; set; }=new List<ApiSettingChoice>();
		///<summary>Definitions of the category TaskPriorities.</summary>
		public List<ApiSettingChoice> Priorities { get; set; }=new List<ApiSettingChoice>();
		///<summary>Whether a code is a procedure code of this database; null: not checked here (the API checks it).</summary>
		public Func<string,bool>? FuncIsProcCode { get; set; }
		///<summary>A procedure code's description ("" when not known); null: none shown.</summary>
		public Func<string,string>? FuncGetProcCodeText { get; set; }

		///<summary>Clinics are on: a rule set has a clinic.</summary>
		public bool HasClinics {
			get {
				return Clinics.Count>0;
			}
		}

		///<summary>The program's records, from the caches of this database (the same lists the settings catalog's pickers offer).</summary>
		public static SchedulingRuleChoices ForThisDatabase() {
			ApiSettingReferences apiSettingReferences=ApiSettingReferences.ForThisDatabase();
			SchedulingRuleChoices schedulingRuleChoices=new SchedulingRuleChoices();
			if(PrefC.HasClinicsEnabled) {
				schedulingRuleChoices.Clinics=apiSettingReferences.GetChoices("Clinic",null);
			}
			schedulingRuleChoices.Operatories=apiSettingReferences.GetChoices("Operatory",null);
			schedulingRuleChoices.AppointmentTypes=apiSettingReferences.GetChoices("AppointmentType",null);
			schedulingRuleChoices.Providers=apiSettingReferences.GetChoices("Provider",null);
			schedulingRuleChoices.BlockoutTypes=apiSettingReferences.GetChoices("Definition",nameof(DefCat.BlockoutTypes));
			schedulingRuleChoices.ConfirmStatuses=apiSettingReferences.GetChoices("Definition",nameof(DefCat.ApptConfirmed));
			schedulingRuleChoices.TaskLists=apiSettingReferences.GetChoices("TaskList",null);
			schedulingRuleChoices.Priorities=apiSettingReferences.GetChoices("Definition",nameof(DefCat.TaskPriorities));
			schedulingRuleChoices.FuncIsProcCode=ProcedureCodes.IsValidCode;
			schedulingRuleChoices.FuncGetProcCodeText=code => ProcedureCodes.IsValidCode(code) ? ProcedureCodes.GetProcCode(code).Descript : "";
			return schedulingRuleChoices;
		}

		///<summary>A record's name in a list ("(hidden)" after a hidden one), else the kind's word and its number.</summary>
		public static string GetName(List<ApiSettingChoice> listChoices,long num,string kindText) {
			ApiSettingChoice? apiSettingChoice=listChoices.FirstOrDefault(x => x.Num==num);
			return apiSettingChoice?.ToString()??kindText+" "+num.ToString(CultureInfo.CurrentCulture);
		}
	}

	public static class SchedulingRuleLogic {
		public const int MaxName=100;
		public const int MaxLabel=100;
		public const int MaxDescription=500;
		public const int MaxReason=100;
		public const int MaxFeeCode=15;
		public const int MinDaysAhead=1;
		public const int MaxDaysAhead=730;
		///<summary>The most future appointments the window takes (the specification has no maximum).</summary>
		public const int MaxFutureAppointments=999;
		public const int MaxRecallHoldDays=365;
		///<summary>The most days out the window takes for the waitlist (the specification has no maximum).</summary>
		public const int MaxWaitlistDaysOut=3650;
		public const int MaxBreaks=10;
		public const int MaxVisitTypes=100;
		public const int MaxReasons=100;
		///<summary>The longest duration the window takes, 999:59 (the specification's durations have at most three digits of hours).</summary>
		public static readonly TimeSpan MaxDuration=new TimeSpan(999,59,0);
		///<summary>The longest slot step the window takes (a day).</summary>
		public static readonly TimeSpan MaxSlotStep=new TimeSpan(24,0,0);
		//What a new rule set starts with: the specification's examples and defaults.
		public const string DefaultSlotStep="0:30";
		public const string DefaultLeadTime="1:00";
		public const string DefaultMaxDaysAhead="90";
		public const string DefaultMaxDeadAir="0:30";
		public const string DefaultMinUsableGap="1:00";
		public const string DefaultRequestLength="1:00";
		public const string DefaultRecallHoldDays="30";
		public const string DefaultWaitlistMinDaysOut="7";
		private static readonly Regex _regexDuration=new Regex(@"^(\d{1,3}):([0-5]\d)$",RegexOptions.CultureInvariant);
		private static readonly Regex _regexApiDuration=new Regex(@"^(\d{1,3}):([0-5]\d):([0-5]\d)$",RegexOptions.CultureInvariant);
		private static readonly Regex _regexTimeOfDay=new Regex(@"^(\d{1,2}):([0-5]\d)$",RegexOptions.CultureInvariant);
		///<summary>The fields updateSchedulingRule takes that the window edits, in the specification's order; never Links. Releases since SREL-2.</summary>
		public static IReadOnlyList<string> FieldsEdited { get; }=Array.AsReadOnly(new[] { "Name","IsEnabled","ClinicNum","Audiences","OperatoryNums",
			"BusyOperatoryNums","BlockingBlockoutTypes","VisitTypes","Days","SlotStep","LeadTime","MaxDaysAhead","MaxFutureAppointments","Packing",
			"Confirmation","Cancellation","Requests","Waitlist","StaffTasks","Releases" });
		///<summary>The members of a part sent whole that may be null: written as null when they are, so a part replaces the one the API has.</summary>
		private static readonly Dictionary<string,string[]> _dictPartNullables=new Dictionary<string,string[]>(StringComparer.Ordinal) {
			{ "Confirmation",new[] { "ExistingPatient","NewPatient","Link","Staff","Confirmed" } },
			{ "Cancellation",new[] { "Window","FeeProcCode" } },
			{ "Requests",new[] { "TaskListNum","TaskPriority" } },
			{ "StaffTasks",new[] { "TaskListNum" } },
			{ "Releases",new[] { "ExhaustedTaskListNum" } },
		};
		private static readonly string[] _arrayTaskListKinds={ "NewPatientBooked","Booked","BookedFromLink","Cancelled","WaitlistJoined","BookedFromRelease" };

		///<summary>Setup > Appointments > Online Scheduling: shown whenever this computer has an OpenPMS API address (U8); the window says why when the
		///API does not serve the rule sets.</summary>
		public static bool IsMenuShown(bool hasAddress) {
			return hasAddress;
		}

		#region Times
		///<summary>A duration typed as h:mm ("0:30", "24:00", "100:00"), 0 to 999:59.</summary>
		public static bool TryParseDuration(string? text,out TimeSpan timeSpan) {
			timeSpan=TimeSpan.Zero;
			Match match=_regexDuration.Match((text??"").Trim());
			if(!match.Success) {
				return false;
			}
			timeSpan=new TimeSpan(int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture),int.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture),0);
			return true;
		}

		///<summary>A duration as the window shows it: h:mm ("0:30", "24:00").</summary>
		public static string FormatDuration(TimeSpan timeSpan) {
			int minutes=(int)Math.Floor(timeSpan.TotalMinutes);
			return (minutes/60).ToString(CultureInfo.InvariantCulture)+":"+(minutes%60).ToString("00",CultureInfo.InvariantCulture);
		}

		///<summary>A duration as the specification writes it (duration-hms): "00:30:00", "100:00:00".</summary>
		public static string ToApiDuration(TimeSpan timeSpan) {
			int minutes=(int)Math.Floor(timeSpan.TotalMinutes);
			return (minutes/60).ToString("00",CultureInfo.InvariantCulture)+":"+(minutes%60).ToString("00",CultureInfo.InvariantCulture)+":00";
		}

		///<summary>An API duration (hh:mm:ss) as the window shows it (h:mm; seconds dropped); the text itself when it is not one; textDefault when empty.
		///</summary>
		public static string FromApiDuration(string? text,string textDefault) {
			if(string.IsNullOrWhiteSpace(text)) {
				return textDefault;
			}
			Match match=_regexApiDuration.Match(text!.Trim());
			if(!match.Success) {
				return text;
			}
			return FormatDuration(new TimeSpan(int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture),int.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture),0));
		}

		///<summary>A time of day typed as H:MM or HH:MM, in minutes from midnight; 24:00 only where allow24 (a close or a break's end).</summary>
		public static bool TryParseTimeOfDay(string? text,bool allow24,out int minutes) {
			minutes=0;
			Match match=_regexTimeOfDay.Match((text??"").Trim());
			if(!match.Success) {
				return false;
			}
			int hour=int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
			int minute=int.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture);
			if(hour>24 || (hour==24 && (minute>0 || !allow24))) {
				return false;
			}
			minutes=hour*60+minute;
			return true;
		}

		///<summary>A time of day as the specification writes it: HH:MM ("08:00", "24:00").</summary>
		public static string ToApiTimeOfDay(int minutes) {
			return (minutes/60).ToString("00",CultureInfo.InvariantCulture)+":"+(minutes%60).ToString("00",CultureInfo.InvariantCulture);
		}

		///<summary>The breaks typed ("12:00-13:00, 15:00-15:15"; commas, semicolons or lines between them), each from its start to its end; null with the
		///problem when one is not.</summary>
		public static List<SchedulingTimeRange>? ParseBreaks(string? text,out string problem) {
			problem="";
			List<SchedulingTimeRange> listRanges=new List<SchedulingTimeRange>();
			string[] arrayItems=(text??"").Split(new[] { ',',';','\r','\n' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!="").ToArray();
			if(arrayItems.Length>MaxBreaks) {
				problem="at most "+MaxBreaks+" breaks a day.";
				return null;
			}
			foreach(string item in arrayItems) {
				string[] arrayEnds=item.Split(new[] { '-','\u2013' },StringSplitOptions.None);
				if(arrayEnds.Length!=2 || !TryParseTimeOfDay(arrayEnds[0],allow24:false,out int start) || !TryParseTimeOfDay(arrayEnds[1],allow24:true,out int end)) {
					problem="the break "+item+" is not Start-End (12:00-13:00).";
					return null;
				}
				if(end<=start) {
					problem="the break "+item+" ends before it starts.";
					return null;
				}
				listRanges.Add(new SchedulingTimeRange { Start=ToApiTimeOfDay(start),End=ToApiTimeOfDay(end) });
			}
			return listRanges;
		}

		///<summary>The breaks as the window shows them: "12:00-13:00, 15:00-15:15".</summary>
		public static string FormatBreaks(IEnumerable<SchedulingTimeRange>? listRanges) {
			return string.Join(", ",(listRanges??Enumerable.Empty<SchedulingTimeRange>()).Where(x => x!=null).Select(x => x.Start+"-"+x.End));
		}
		#endregion Times

		#region Rule and draft
		///<summary>A new rule set's rows: enabled, every audience, Monday to Friday 08:00 to 17:00, and the specification's examples and defaults
		///(slot step 0:30, least notice 1:00, 90 days ahead, packing off, patients may cancel within the practice's interval, staff tasks on).</summary>
		public static SchedulingRuleDraft NewDraft() {
			SchedulingRuleDraft schedulingRuleDraft=new SchedulingRuleDraft();
			schedulingRuleDraft.Audiences=SchedulingAudiences.All.ToList();
			foreach(string day in SchedulingWeekdays.All) {
				bool isWeekday=day!="Saturday" && day!="Sunday";
				schedulingRuleDraft.Days.Add(new SchedulingDayDraft { Day=day,IsOpen=isWeekday,OpenText=isWeekday ? "08:00" : "",CloseText=isWeekday ? "17:00" : "" });
			}
			schedulingRuleDraft.SlotStepText=DefaultSlotStep;
			schedulingRuleDraft.LeadTimeText=DefaultLeadTime;
			schedulingRuleDraft.MaxDaysAheadText=DefaultMaxDaysAhead;
			schedulingRuleDraft.MaxDeadAirText=DefaultMaxDeadAir;
			schedulingRuleDraft.MinUsableGapText=DefaultMinUsableGap;
			schedulingRuleDraft.RequestLengthText=DefaultRequestLength;
			schedulingRuleDraft.RecallHoldDaysText=DefaultRecallHoldDays;
			schedulingRuleDraft.WaitlistMinDaysOutText=DefaultWaitlistMinDaysOut;
			return schedulingRuleDraft;
		}

		///<summary>The rows of a rule set as the API has it. A part the API leaves out shows the specification's defaults.</summary>
		public static SchedulingRuleDraft FromRule(SchedulingRule schedulingRule) {
			SchedulingRuleDraft schedulingRuleDraft=new SchedulingRuleDraft();
			schedulingRuleDraft.Name=schedulingRule.Name;
			schedulingRuleDraft.IsEnabled=schedulingRule.IsEnabled;
			schedulingRuleDraft.ClinicNum=schedulingRule.ClinicNum??0;
			schedulingRuleDraft.Audiences=(schedulingRule.Audiences??new List<string>()).Distinct().ToList();
			schedulingRuleDraft.OperatoryNums=(schedulingRule.OperatoryNums??new List<long>()).ToList();
			schedulingRuleDraft.IsBusyOnlyBooked=schedulingRule.BusyOperatoryNums==null;
			schedulingRuleDraft.BusyOperatoryNums=(schedulingRule.BusyOperatoryNums??new List<long>()).ToList();
			schedulingRuleDraft.IsEveryBlockout=schedulingRule.BlockingBlockoutTypes==null;
			schedulingRuleDraft.BlockingBlockoutTypes=(schedulingRule.BlockingBlockoutTypes??new List<long>()).ToList();
			foreach(SchedulingVisitTypeRule schedulingVisitTypeRule in (schedulingRule.VisitTypes??new List<SchedulingVisitTypeRule>()).Where(x => x!=null)) {
				schedulingRuleDraft.VisitTypes.Add(new SchedulingVisitTypeDraft {
					AppointmentTypeNum=schedulingVisitTypeRule.AppointmentTypeNum,
					Label=schedulingVisitTypeRule.Label??"",
					Description=schedulingVisitTypeRule.Description??"",
					Audiences=(schedulingVisitTypeRule.Audiences??new List<string>()).Distinct().ToList(),
					Mode=schedulingVisitTypeRule.Mode,
					IsAllOperatories=schedulingVisitTypeRule.OperatoryNums==null,
					OperatoryNums=(schedulingVisitTypeRule.OperatoryNums??new List<long>()).ToList(),
					IsAnyProvider=schedulingVisitTypeRule.ProvNums==null,
					ProvNums=(schedulingVisitTypeRule.ProvNums??new List<long>()).ToList(),
					IsDefault=schedulingVisitTypeRule.IsDefault==true,
				});
			}
			foreach(string day in SchedulingWeekdays.All) {
				SchedulingDayRule? schedulingDayRule=(schedulingRule.Days??new List<SchedulingDayRule>()).FirstOrDefault(x => x!=null && x.Day==day);
				schedulingRuleDraft.Days.Add(schedulingDayRule==null ? new SchedulingDayDraft { Day=day } : new SchedulingDayDraft {
					Day=day,
					IsOpen=true,
					OpenText=schedulingDayRule.Open,
					CloseText=schedulingDayRule.Close,
					LatestStartText=schedulingDayRule.LatestStart??"",
					BreaksText=FormatBreaks(schedulingDayRule.Breaks),
				});
			}
			schedulingRuleDraft.SlotStepText=FromApiDuration(schedulingRule.SlotStep,"");
			schedulingRuleDraft.LeadTimeText=FromApiDuration(schedulingRule.LeadTime,"");
			schedulingRuleDraft.MaxDaysAheadText=schedulingRule.MaxDaysAhead.ToString(CultureInfo.InvariantCulture);
			schedulingRuleDraft.MaxFutureAppointmentsText=schedulingRule.MaxFutureAppointments?.ToString(CultureInfo.InvariantCulture)??"";
			SchedulingPacking schedulingPacking=schedulingRule.Packing??new SchedulingPacking();
			schedulingRuleDraft.IsPackingEnabled=schedulingPacking.Enabled==true;
			schedulingRuleDraft.MaxDeadAirText=FromApiDuration(schedulingPacking.MaxDeadAir,DefaultMaxDeadAir);
			schedulingRuleDraft.MinUsableGapText=FromApiDuration(schedulingPacking.MinUsableGap,DefaultMinUsableGap);
			schedulingRuleDraft.IsEmptyDayWallsOnly=schedulingPacking.EmptyDayWallsOnly==true;
			SchedulingConfirmation schedulingConfirmation=schedulingRule.Confirmation??new SchedulingConfirmation();
			schedulingRuleDraft.ConfirmExistingPatient=schedulingConfirmation.ExistingPatient??0;
			schedulingRuleDraft.ConfirmNewPatient=schedulingConfirmation.NewPatient??0;
			schedulingRuleDraft.ConfirmLink=schedulingConfirmation.Link??0;
			schedulingRuleDraft.ConfirmStaff=schedulingConfirmation.Staff??0;
			schedulingRuleDraft.ConfirmConfirmed=schedulingConfirmation.Confirmed??0;
			SchedulingCancellationRule schedulingCancellationRule=schedulingRule.Cancellation??new SchedulingCancellationRule();
			schedulingRuleDraft.PatientMayCancel=schedulingCancellationRule.PatientMayCancel??true;
			schedulingRuleDraft.IsBrokenApptWindow=string.IsNullOrWhiteSpace(schedulingCancellationRule.Window);
			schedulingRuleDraft.CancelWindowText=FromApiDuration(schedulingCancellationRule.Window,"");
			schedulingRuleDraft.ExemptIfBookedInsideWindow=schedulingCancellationRule.ExemptIfBookedInsideWindow??true;
			schedulingRuleDraft.MoveInsideWindowIsLate=schedulingCancellationRule.MoveInsideWindowIsLate??true;
			schedulingRuleDraft.FeeProcCode=schedulingCancellationRule.FeeProcCode??"";
			schedulingRuleDraft.FeeMode=schedulingCancellationRule.FeeMode??SchedulingFeeModes.PerHourOfVisit;
			schedulingRuleDraft.RecordOnTimeCancellation=schedulingCancellationRule.RecordOnTimeCancellation??true;
			SchedulingRequestRules schedulingRequestRules=schedulingRule.Requests??new SchedulingRequestRules();
			schedulingRuleDraft.RequestTaskListNum=schedulingRequestRules.TaskListNum??0;
			schedulingRuleDraft.RequestTaskPriority=schedulingRequestRules.TaskPriority??0;
			schedulingRuleDraft.RequestLengthText=FromApiDuration(schedulingRequestRules.Length,DefaultRequestLength);
			schedulingRuleDraft.RecallHoldDaysText=(schedulingRequestRules.RecallHoldDays??30).ToString(CultureInfo.InvariantCulture);
			schedulingRuleDraft.Reasons=(schedulingRequestRules.ReasonTypes??new List<SchedulingRequestRulesReasonTypesItem>()).Where(x => x!=null)
				.Select(x => new SchedulingReasonDraft { Reason=x.Reason,AppointmentTypeNum=x.AppointmentTypeNum,NeedsProcedures=x.NeedsProcedures==true }).ToList();
			SchedulingWaitlistRules schedulingWaitlistRules=schedulingRule.Waitlist??new SchedulingWaitlistRules();
			schedulingRuleDraft.IsWaitlistEnabled=schedulingWaitlistRules.Enabled??true;
			schedulingRuleDraft.WaitlistMinDaysOutText=(schedulingWaitlistRules.MinDaysOut??7).ToString(CultureInfo.InvariantCulture);
			SchedulingStaffTasks schedulingStaffTasks=schedulingRule.StaffTasks??new SchedulingStaffTasks();
			schedulingRuleDraft.TaskBooked=schedulingStaffTasks.Booked??true;
			schedulingRuleDraft.TaskCancelled=schedulingStaffTasks.Cancelled??true;
			schedulingRuleDraft.TaskBookedFromLink=schedulingStaffTasks.BookedFromLink??true;
			schedulingRuleDraft.TaskWaitlistJoined=schedulingStaffTasks.WaitlistJoined??true;
			schedulingRuleDraft.TaskBookedFromRelease=schedulingStaffTasks.BookedFromRelease??true;
			schedulingRuleDraft.TaskListNum=schedulingStaffTasks.TaskListNum??0;
			SchedulingStaffTasksTaskLists schedulingStaffTasksTaskLists=schedulingStaffTasks.TaskLists??new SchedulingStaffTasksTaskLists();
			schedulingRuleDraft.TaskListNewPatientBooked=schedulingStaffTasksTaskLists.NewPatientBooked??0;
			schedulingRuleDraft.TaskListBooked=schedulingStaffTasksTaskLists.Booked??0;
			schedulingRuleDraft.TaskListBookedFromLink=schedulingStaffTasksTaskLists.BookedFromLink??0;
			schedulingRuleDraft.TaskListCancelled=schedulingStaffTasksTaskLists.Cancelled??0;
			schedulingRuleDraft.TaskListWaitlistJoined=schedulingStaffTasksTaskLists.WaitlistJoined??0;
			schedulingRuleDraft.TaskListBookedFromRelease=schedulingStaffTasksTaskLists.BookedFromRelease??0;
			SchedulingReleaseRulesLogic.LoadReleases(schedulingRuleDraft,schedulingRule.Releases);
			return schedulingRuleDraft;
		}
		#endregion Rule and draft

		#region Checks
		///<summary>"" when the draft can be sent, else the first problem in staff words, beginning with the tab it is on; tab: that tab's header.</summary>
		public static string Check(SchedulingRuleDraft schedulingRuleDraft,SchedulingRuleChoices schedulingRuleChoices,out string tab) {
			tab=SchedulingRuleTabs.General;
			string problem=CheckGeneral(schedulingRuleDraft);
			if(problem!="") {
				return SchedulingRuleTabs.General+": "+problem;
			}
			tab=SchedulingRuleTabs.VisitTypes;
			problem=CheckVisitTypes(schedulingRuleDraft,schedulingRuleChoices);
			if(problem!="") {
				return SchedulingRuleTabs.VisitTypes+": "+problem;
			}
			tab=SchedulingRuleTabs.Hours;
			problem=CheckHours(schedulingRuleDraft);
			if(problem!="") {
				return SchedulingRuleTabs.Hours+", "+problem;
			}
			tab=SchedulingRuleTabs.Booking;
			problem=CheckBooking(schedulingRuleDraft);
			if(problem!="") {
				return SchedulingRuleTabs.Booking+": "+problem;
			}
			tab=SchedulingRuleTabs.Cancellation;
			problem=CheckCancellation(schedulingRuleDraft,schedulingRuleChoices);
			if(problem!="") {
				return SchedulingRuleTabs.Cancellation+": "+problem;
			}
			tab=SchedulingRuleTabs.Requests;
			problem=CheckRequests(schedulingRuleDraft);
			if(problem!="") {
				return SchedulingRuleTabs.Requests+": "+problem;
			}
			tab=SchedulingRuleTabs.Releases;
			problem=SchedulingReleaseRulesLogic.CheckReleases(schedulingRuleDraft,schedulingRuleChoices);
			if(problem!="") {
				return SchedulingRuleTabs.Releases+": "+problem;
			}
			tab="";
			return "";
		}

		///<summary>"" when the draft can be sent, else its first problem (Check without the tab).</summary>
		public static string Check(SchedulingRuleDraft schedulingRuleDraft,SchedulingRuleChoices schedulingRuleChoices) {
			return Check(schedulingRuleDraft,schedulingRuleChoices,out string _);
		}

		private static string CheckGeneral(SchedulingRuleDraft schedulingRuleDraft) {
			string name=schedulingRuleDraft.Name.Trim();
			if(name=="") {
				return "type a name for the rule set.";
			}
			if(name.Length>MaxName) {
				return "the name is longer than "+MaxName+" characters.";
			}
			if(schedulingRuleDraft.IsEnabled && schedulingRuleDraft.OperatoryNums.Count==0) {
				return "check the operatories that may be booked online.";
			}
			if(!schedulingRuleDraft.IsBusyOnlyBooked && schedulingRuleDraft.BusyOperatoryNums.Count==0) {
				return "check the operatories whose appointments also block a time, or choose the booked operatory only.";
			}
			if(!schedulingRuleDraft.IsEveryBlockout && schedulingRuleDraft.BlockingBlockoutTypes.Count==0) {
				return "check the blockout types that block a time, or choose every blockout.";
			}
			return "";
		}

		private static string CheckVisitTypes(SchedulingRuleDraft schedulingRuleDraft,SchedulingRuleChoices schedulingRuleChoices) {
			if(schedulingRuleDraft.IsEnabled && schedulingRuleDraft.VisitTypes.Count==0) {
				return "add the visit types patients may book.";
			}
			if(schedulingRuleDraft.VisitTypes.Count>MaxVisitTypes) {
				return "at most "+MaxVisitTypes+" visit types.";
			}
			HashSet<long> hashSetTypes=new HashSet<long>();
			for(int i=0;i<schedulingRuleDraft.VisitTypes.Count;i++) {
				SchedulingVisitTypeDraft schedulingVisitTypeDraft=schedulingRuleDraft.VisitTypes[i];
				string row="row "+(i+1).ToString(CultureInfo.CurrentCulture);
				if(schedulingVisitTypeDraft.AppointmentTypeNum<=0) {
					return row+": choose the appointment type.";
				}
				string nameType=SchedulingRuleChoices.GetName(schedulingRuleChoices.AppointmentTypes,schedulingVisitTypeDraft.AppointmentTypeNum,"Appointment type");
				if(!hashSetTypes.Add(schedulingVisitTypeDraft.AppointmentTypeNum)) {
					return nameType+" is offered twice.";
				}
				if(schedulingVisitTypeDraft.Label.Trim().Length>MaxLabel) {
					return nameType+": the name patients see is longer than "+MaxLabel+" characters.";
				}
				if(schedulingVisitTypeDraft.Description.Trim().Length>MaxDescription) {
					return nameType+": the description is longer than "+MaxDescription+" characters.";
				}
				if(schedulingVisitTypeDraft.Audiences.Count==0) {
					return nameType+": check who may book it.";
				}
				if(!SchedulingVisitModes.All.Contains(schedulingVisitTypeDraft.Mode)) {
					return nameType+": choose whether patients book a time, request one, or both.";
				}
				if(!schedulingVisitTypeDraft.IsAllOperatories && schedulingVisitTypeDraft.OperatoryNums.Count==0) {
					return nameType+": check its operatories, or choose all of the rule set's.";
				}
				if(!schedulingVisitTypeDraft.IsAnyProvider && schedulingVisitTypeDraft.ProvNums.Count==0) {
					return nameType+": check its providers, or choose any provider.";
				}
			}
			return "";
		}

		private static string CheckHours(SchedulingRuleDraft schedulingRuleDraft) {
			if(schedulingRuleDraft.IsEnabled && !schedulingRuleDraft.Days.Any(x => x.IsOpen)) {
				return "check the days online booking is open.";
			}
			foreach(SchedulingDayDraft schedulingDayDraft in schedulingRuleDraft.Days.Where(x => x.IsOpen)) {
				string day=schedulingDayDraft.Day;
				if(!TryParseTimeOfDay(schedulingDayDraft.OpenText,allow24:false,out int open)) {
					return day+": type the open time as HH:MM (08:00).";
				}
				if(!TryParseTimeOfDay(schedulingDayDraft.CloseText,allow24:true,out int close)) {
					return day+": type the close time as HH:MM (17:00).";
				}
				if(close<=open) {
					return day+": the close time is not after the open time.";
				}
				if(schedulingDayDraft.LatestStartText.Trim()!="") {
					if(!TryParseTimeOfDay(schedulingDayDraft.LatestStartText,allow24:false,out int latestStart)) {
						return day+": type the latest start as HH:MM, or leave it blank.";
					}
					if(latestStart<open || latestStart>=close) {
						return day+": the latest start is not between the open and close times.";
					}
				}
				List<SchedulingTimeRange>? listBreaks=ParseBreaks(schedulingDayDraft.BreaksText,out string problemBreaks);
				if(listBreaks==null) {
					return day+": "+problemBreaks;
				}
				foreach(SchedulingTimeRange schedulingTimeRange in listBreaks) {
					TryParseTimeOfDay(schedulingTimeRange.Start,allow24:false,out int start);
					TryParseTimeOfDay(schedulingTimeRange.End,allow24:true,out int end);
					if(start<open || end>close) {
						return day+": the break "+schedulingTimeRange.Start+"-"+schedulingTimeRange.End+" is not inside the open hours.";
					}
				}
			}
			return "";
		}

		private static string CheckBooking(SchedulingRuleDraft schedulingRuleDraft) {
			if(!TryParseDuration(schedulingRuleDraft.SlotStepText,out TimeSpan slotStep) || slotStep<=TimeSpan.Zero || slotStep>MaxSlotStep) {
				return "type how often times are offered as h:mm, more than 0:00 and at most 24:00 (0:30).";
			}
			if(!TryParseDuration(schedulingRuleDraft.LeadTimeText,out TimeSpan _)) {
				return "type the least notice as h:mm (1:00; 0:00 for none).";
			}
			if(!TryParseWhole(schedulingRuleDraft.MaxDaysAheadText,MinDaysAhead,MaxDaysAhead,out int? maxDaysAhead) || maxDaysAhead==null) {
				return "type the last bookable day as days ahead, "+MinDaysAhead+" to "+MaxDaysAhead+".";
			}
			if(!TryParseWhole(schedulingRuleDraft.MaxFutureAppointmentsText,1,MaxFutureAppointments,out int? _)) {
				return "type the most future appointments a patient may hold, 1 to "+MaxFutureAppointments+", or leave it blank for no limit.";
			}
			if(!TryParseDuration(schedulingRuleDraft.MaxDeadAirText,out TimeSpan maxDeadAir) || !TryParseDuration(schedulingRuleDraft.MinUsableGapText,
				out TimeSpan minUsableGap))
			{
				return "type the gaps packing does not allow as h:mm (0:30 to 1:00).";
			}
			if(schedulingRuleDraft.IsPackingEnabled && (maxDeadAir<=TimeSpan.Zero || minUsableGap<=maxDeadAir)) {
				return "the gaps packing does not allow start above 0:00 and end after they start (0:30 to 1:00).";
			}
			return "";
		}

		private static string CheckCancellation(SchedulingRuleDraft schedulingRuleDraft,SchedulingRuleChoices schedulingRuleChoices) {
			if(!schedulingRuleDraft.IsBrokenApptWindow && (!TryParseDuration(schedulingRuleDraft.CancelWindowText,out TimeSpan window) || window<=TimeSpan.Zero)) {
				return "type the late window as h:mm (24:00), or choose the practice's broken appointment interval.";
			}
			string code=schedulingRuleDraft.FeeProcCode.Trim();
			if(code.Length>MaxFeeCode) {
				return "the late fee code is longer than "+MaxFeeCode+" characters.";
			}
			if(code!="" && schedulingRuleChoices.FuncIsProcCode!=null && !schedulingRuleChoices.FuncIsProcCode(code)) {
				return code+" is not a procedure code.";
			}
			if(!SchedulingFeeModes.All.Contains(schedulingRuleDraft.FeeMode)) {
				return "choose how the late fee is charged.";
			}
			return "";
		}

		private static string CheckRequests(SchedulingRuleDraft schedulingRuleDraft) {
			if(!TryParseDuration(schedulingRuleDraft.RequestLengthText,out TimeSpan length) || length<=TimeSpan.Zero) {
				return "type the length used to check preferred times as h:mm (1:00).";
			}
			if(!TryParseWhole(schedulingRuleDraft.RecallHoldDaysText,0,MaxRecallHoldDays,out int? recallHoldDays) || recallHoldDays==null) {
				return "type the recall hold as days, 0 to "+MaxRecallHoldDays+".";
			}
			if(schedulingRuleDraft.Reasons.Count>MaxReasons) {
				return "at most "+MaxReasons+" reasons.";
			}
			for(int i=0;i<schedulingRuleDraft.Reasons.Count;i++) {
				SchedulingReasonDraft schedulingReasonDraft=schedulingRuleDraft.Reasons[i];
				string row="reason "+(i+1).ToString(CultureInfo.CurrentCulture);
				if(schedulingReasonDraft.Reason.Trim()=="") {
					return row+": type the reason a patient gives.";
				}
				if(schedulingReasonDraft.Reason.Trim().Length>MaxReason) {
					return row+": the reason is longer than "+MaxReason+" characters.";
				}
				if(schedulingReasonDraft.AppointmentTypeNum<=0) {
					return row+": choose the visit type it is booked as.";
				}
			}
			if(!TryParseWhole(schedulingRuleDraft.WaitlistMinDaysOutText,0,MaxWaitlistDaysOut,out int? minDaysOut) || minDaysOut==null) {
				return "type the days out for the waitlist, 0 to "+MaxWaitlistDaysOut+".";
			}
			return "";
		}

		///<summary>A whole number from min to max; blank is null (true).</summary>
		private static bool TryParseWhole(string text,int min,int max,out int? value) {
			value=null;
			text=(text??"").Trim();
			if(text=="") {
				return true;
			}
			if(!int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out int parsed) || parsed<min || parsed>max) {
				return false;
			}
			value=parsed;
			return true;
		}

		///<summary>"" when the user may save rule sets, else which permission is missing.</summary>
		public static string GetMissingPermission(Func<EnumPermType,bool> funcIsAuthorized) {
			if(funcIsAuthorized(EnumPermType.PatientServicesSetup)) {
				return "";
			}
			return "Saving online scheduling rule sets needs the permission "+GroupPermissions.GetDesc(EnumPermType.PatientServicesSetup)+".";
		}

		///<summary>A refused save (409, 422, 403) as the window says it: the API's message, and each field it names by the window's tab and label.</summary>
		public static string GetSaveProblem(ApiException apiException) {
			if(apiException.FieldErrors.Count==0) {
				return apiException.Message;
			}
			List<string> listLines=new List<string> { apiException.Message };
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				listLines.Add(GetFieldLabel(apiFieldError.Field)+": "+apiFieldError.Message);
			}
			return string.Join("\r\n",listLines);
		}

		///<summary>The window's tab and label for a field the API names ("VisitTypes[1].Mode" is "Visit types, row 2"; "Cancellation.FeeProcCode" is
		///"Cancellation, late fee code").</summary>
		public static string GetFieldLabel(string field) {
			string[] arrayParts=(field??"").Split('.');
			Match matchIndex=Regex.Match(arrayParts[0],@"^(?<name>\w+)\[(?<index>\d+)\]$",RegexOptions.CultureInvariant);
			string name=matchIndex.Success ? matchIndex.Groups["name"].Value : arrayParts[0];
			string row=matchIndex.Success && int.TryParse(matchIndex.Groups["index"].Value,NumberStyles.None,CultureInfo.InvariantCulture,out int index)
				? ", row "+(index+1).ToString(CultureInfo.CurrentCulture) : "";
			string member=arrayParts.Length>1 ? arrayParts[1].Split('[')[0] : "";
			switch(name) {
				case "Name": return SchedulingRuleTabs.General+", name";
				case "IsEnabled": return SchedulingRuleTabs.General+", enabled";
				case "ClinicNum": return SchedulingRuleTabs.General+", clinic";
				case "Audiences": return SchedulingRuleTabs.General+", who may book";
				case "OperatoryNums": return SchedulingRuleTabs.General+", operatories that may be booked";
				case "BusyOperatoryNums": return SchedulingRuleTabs.General+", appointments that block a time";
				case "BlockingBlockoutTypes": return SchedulingRuleTabs.General+", blockouts that block a time";
				case "VisitTypes": return SchedulingRuleTabs.VisitTypes+row;
				case "Days": return SchedulingRuleTabs.Hours;
				case "SlotStep": return SchedulingRuleTabs.Booking+", times offered every";
				case "LeadTime": return SchedulingRuleTabs.Booking+", least notice";
				case "MaxDaysAhead": return SchedulingRuleTabs.Booking+", last bookable day";
				case "MaxFutureAppointments": return SchedulingRuleTabs.Booking+", appointments a patient may hold";
				case "Packing": return SchedulingRuleTabs.Booking+", packing";
				case "Confirmation": return SchedulingRuleTabs.Statuses;
				case "Cancellation": return SchedulingRuleTabs.Cancellation+(member=="FeeProcCode" ? ", late fee code" : member=="Window" ? ", late window" : "");
				case "Requests": return SchedulingRuleTabs.Requests+(member=="ReasonTypes" ? ", reasons" : ", requests");
				case "Waitlist": return SchedulingRuleTabs.Requests+", waitlist";
				case "StaffTasks": return SchedulingRuleTabs.StaffTasks;
				case "Releases": return GetReleasesLabel(arrayParts.Length>1 ? arrayParts[1] : "");
			}
			return field??"";
		}

		///<summary>The Releases tab's label for a member the API names ("AutoRules[1]" is "Releases, automatic rule 2"; "Presets[0]" a provider's
		///defaults, kept in the provider's window).</summary>
		private static string GetReleasesLabel(string member) {
			Match matchIndex=Regex.Match(member,@"^(?<name>\w+)\[(?<index>\d+)\]$",RegexOptions.CultureInvariant);
			string name=matchIndex.Success ? matchIndex.Groups["name"].Value : member;
			string row=matchIndex.Success && int.TryParse(matchIndex.Groups["index"].Value,NumberStyles.None,CultureInfo.InvariantCulture,out int index)
				? " "+(index+1).ToString(CultureInfo.CurrentCulture) : "";
			switch(name) {
				case "DefaultLatestDays": return SchedulingRuleTabs.Releases+", stays open for";
				case "SoonDays": return SchedulingRuleTabs.Releases+", Soon means";
				case "ExhaustedTaskListNum": return SchedulingRuleTabs.Releases+", options all taken task list";
				case "AutoRules": return SchedulingRuleTabs.Releases+", automatic rule"+row;
				case "Presets": return "a provider's online scheduling defaults";
			}
			return SchedulingRuleTabs.Releases;
		}
		#endregion Checks

		#region The JSON sent
		///<summary>createSchedulingRule's body: every row of the window, the Releases tab's too (SREL-2); no Links or Requests.MaxPreferredTimes (the API's
		///defaults). Throws ArgumentException when Check finds a problem.</summary>
		public static SchedulingRuleCreate ToCreate(SchedulingRuleDraft schedulingRuleDraft,SchedulingRuleChoices schedulingRuleChoices) {
			string problem=Check(schedulingRuleDraft,schedulingRuleChoices);
			if(problem!="") {
				throw new ArgumentException(problem,nameof(schedulingRuleDraft));
			}
			return Build(schedulingRuleDraft);
		}

		///<summary>updateSchedulingRule's body: only the fields whose rows changed since the rule set was read (schedulingRuleOld), a list or a part
		///(Packing, Cancellation, Releases ...) sent whole, a cleared value as null; null when nothing changed. Never Links; Requests carries the rule set's
		///own MaxPreferredTimes, Releases the providers' defaults as read. Throws ArgumentException when Check finds a problem.</summary>
		public static JsonObject? ToUpdate(SchedulingRuleDraft schedulingRuleDraft,SchedulingRuleChoices schedulingRuleChoices,SchedulingRule schedulingRuleOld) {
			string problem=Check(schedulingRuleDraft,schedulingRuleChoices);
			if(problem!="") {
				throw new ArgumentException(problem,nameof(schedulingRuleDraft));
			}
			JsonObject jsonObjectNew=ToJsonObject(Build(schedulingRuleDraft));
			JsonObject jsonObjectOld=ToJsonObject(Build(FromRule(schedulingRuleOld)));
			JsonObject jsonObjectUpdate=new JsonObject();
			foreach(string field in FieldsEdited) {
				jsonObjectNew.TryGetPropertyValue(field,out JsonNode? jsonNodeNew);
				jsonObjectOld.TryGetPropertyValue(field,out JsonNode? jsonNodeOld);
				if(JsonNode.DeepEquals(jsonNodeNew,jsonNodeOld)) {
					continue;
				}
				JsonNode? jsonNodeSent=jsonNodeNew?.DeepClone();
				if(jsonNodeSent is JsonObject jsonObjectPart) {
					AddPartNulls(field,jsonObjectPart,schedulingRuleOld);
				}
				jsonObjectUpdate[field]=jsonNodeSent;
			}
			if(jsonObjectUpdate.Count==0) {
				return null;
			}
			return jsonObjectUpdate;
		}

		///<summary>A part sent whole replaces the API's: each member that may be null is written, as null when it is; Requests carries the rule set's own
		///MaxPreferredTimes (a constant the window never shows).</summary>
		private static void AddPartNulls(string field,JsonObject jsonObjectPart,SchedulingRule schedulingRuleOld) {
			if(_dictPartNullables.TryGetValue(field,out string[]? arrayNullables)) {
				foreach(string name in arrayNullables.Where(x => !jsonObjectPart.ContainsKey(x))) {
					jsonObjectPart[name]=null;
				}
			}
			if(field=="StaffTasks") {
				if(!(jsonObjectPart["TaskLists"] is JsonObject jsonObjectTaskLists)) {
					jsonObjectTaskLists=new JsonObject();
					jsonObjectPart["TaskLists"]=jsonObjectTaskLists;
				}
				foreach(string name in _arrayTaskListKinds.Where(x => !jsonObjectTaskLists.ContainsKey(x))) {
					jsonObjectTaskLists[name]=null;
				}
			}
			if(field=="Requests" && schedulingRuleOld.Requests?.MaxPreferredTimes!=null) {
				jsonObjectPart["MaxPreferredTimes"]=schedulingRuleOld.Requests.MaxPreferredTimes.Value;
			}
		}

		private static JsonObject ToJsonObject(SchedulingRuleCreate schedulingRuleCreate) {
			return JsonSerializer.SerializeToNode(schedulingRuleCreate,ApiJson.Options)!.AsObject();
		}

		///<summary>The whole rule set the rows describe (a draft that passed Check; a row that does not parse is left at its zero value).</summary>
		private static SchedulingRuleCreate Build(SchedulingRuleDraft schedulingRuleDraft) {
			SchedulingRuleCreate schedulingRuleCreate=new SchedulingRuleCreate();
			schedulingRuleCreate.Name=schedulingRuleDraft.Name.Trim();
			schedulingRuleCreate.IsEnabled=schedulingRuleDraft.IsEnabled;
			schedulingRuleCreate.ClinicNum=schedulingRuleDraft.ClinicNum>0 ? schedulingRuleDraft.ClinicNum : (long?)null;
			schedulingRuleCreate.Audiences=SortAudiences(schedulingRuleDraft.Audiences);
			schedulingRuleCreate.OperatoryNums=SortNums(schedulingRuleDraft.OperatoryNums);
			schedulingRuleCreate.BusyOperatoryNums=schedulingRuleDraft.IsBusyOnlyBooked ? null : SortNums(schedulingRuleDraft.BusyOperatoryNums);
			schedulingRuleCreate.BlockingBlockoutTypes=schedulingRuleDraft.IsEveryBlockout ? null : SortNums(schedulingRuleDraft.BlockingBlockoutTypes);
			schedulingRuleCreate.VisitTypes=schedulingRuleDraft.VisitTypes.Select(x => new SchedulingVisitTypeRule {
				AppointmentTypeNum=x.AppointmentTypeNum,
				Label=x.Label.Trim()=="" ? null : x.Label.Trim(),
				Description=x.Description.Trim()=="" ? null : x.Description.Trim(),
				Audiences=SortAudiences(x.Audiences),
				Mode=x.Mode,
				OperatoryNums=x.IsAllOperatories ? null : SortNums(x.OperatoryNums),
				ProvNums=x.IsAnyProvider ? null : SortNums(x.ProvNums),
				IsDefault=x.IsDefault,
			}).ToList();
			foreach(string day in SchedulingWeekdays.All) {
				SchedulingDayDraft? schedulingDayDraft=schedulingRuleDraft.Days.FirstOrDefault(x => x.Day==day);
				if(schedulingDayDraft==null || !schedulingDayDraft.IsOpen) {
					continue;
				}
				TryParseTimeOfDay(schedulingDayDraft.OpenText,allow24:false,out int open);
				TryParseTimeOfDay(schedulingDayDraft.CloseText,allow24:true,out int close);
				SchedulingDayRule schedulingDayRule=new SchedulingDayRule { Day=day,Open=ToApiTimeOfDay(open),Close=ToApiTimeOfDay(close) };
				if(TryParseTimeOfDay(schedulingDayDraft.LatestStartText,allow24:false,out int latestStart)) {
					schedulingDayRule.LatestStart=ToApiTimeOfDay(latestStart);
				}
				List<SchedulingTimeRange>? listBreaks=ParseBreaks(schedulingDayDraft.BreaksText,out string _);
				schedulingDayRule.Breaks=listBreaks==null || listBreaks.Count==0 ? null : listBreaks;
				schedulingRuleCreate.Days.Add(schedulingDayRule);
			}
			schedulingRuleCreate.SlotStep=ToApiDurationOrText(schedulingRuleDraft.SlotStepText);
			schedulingRuleCreate.LeadTime=ToApiDurationOrText(schedulingRuleDraft.LeadTimeText);
			TryParseWhole(schedulingRuleDraft.MaxDaysAheadText,MinDaysAhead,MaxDaysAhead,out int? maxDaysAhead);
			schedulingRuleCreate.MaxDaysAhead=maxDaysAhead??0;
			TryParseWhole(schedulingRuleDraft.MaxFutureAppointmentsText,1,MaxFutureAppointments,out int? maxFutureAppointments);
			schedulingRuleCreate.MaxFutureAppointments=maxFutureAppointments;
			schedulingRuleCreate.Packing=new SchedulingPacking {
				Enabled=schedulingRuleDraft.IsPackingEnabled,
				MaxDeadAir=ToApiDurationOrText(schedulingRuleDraft.MaxDeadAirText),
				MinUsableGap=ToApiDurationOrText(schedulingRuleDraft.MinUsableGapText),
				EmptyDayWallsOnly=schedulingRuleDraft.IsEmptyDayWallsOnly,
			};
			schedulingRuleCreate.Confirmation=new SchedulingConfirmation {
				ExistingPatient=ToNum(schedulingRuleDraft.ConfirmExistingPatient),
				NewPatient=ToNum(schedulingRuleDraft.ConfirmNewPatient),
				Link=ToNum(schedulingRuleDraft.ConfirmLink),
				Staff=ToNum(schedulingRuleDraft.ConfirmStaff),
				Confirmed=ToNum(schedulingRuleDraft.ConfirmConfirmed),
			};
			schedulingRuleCreate.Cancellation=new SchedulingCancellationRule {
				PatientMayCancel=schedulingRuleDraft.PatientMayCancel,
				Window=schedulingRuleDraft.IsBrokenApptWindow ? null : ToApiDurationOrText(schedulingRuleDraft.CancelWindowText),
				ExemptIfBookedInsideWindow=schedulingRuleDraft.ExemptIfBookedInsideWindow,
				MoveInsideWindowIsLate=schedulingRuleDraft.MoveInsideWindowIsLate,
				FeeProcCode=schedulingRuleDraft.FeeProcCode.Trim()=="" ? null : schedulingRuleDraft.FeeProcCode.Trim(),
				FeeMode=schedulingRuleDraft.FeeMode,
				RecordOnTimeCancellation=schedulingRuleDraft.RecordOnTimeCancellation,
			};
			TryParseWhole(schedulingRuleDraft.RecallHoldDaysText,0,MaxRecallHoldDays,out int? recallHoldDays);
			schedulingRuleCreate.Requests=new SchedulingRequestRules {
				TaskListNum=ToNum(schedulingRuleDraft.RequestTaskListNum),
				TaskPriority=ToNum(schedulingRuleDraft.RequestTaskPriority),
				Length=ToApiDurationOrText(schedulingRuleDraft.RequestLengthText),
				RecallHoldDays=recallHoldDays,
				ReasonTypes=schedulingRuleDraft.Reasons.Select(x => new SchedulingRequestRulesReasonTypesItem { Reason=x.Reason.Trim(),
					AppointmentTypeNum=x.AppointmentTypeNum,NeedsProcedures=x.NeedsProcedures }).ToList(),
			};
			TryParseWhole(schedulingRuleDraft.WaitlistMinDaysOutText,0,MaxWaitlistDaysOut,out int? minDaysOut);
			schedulingRuleCreate.Waitlist=new SchedulingWaitlistRules { Enabled=schedulingRuleDraft.IsWaitlistEnabled,MinDaysOut=minDaysOut };
			schedulingRuleCreate.StaffTasks=new SchedulingStaffTasks {
				Booked=schedulingRuleDraft.TaskBooked,
				Cancelled=schedulingRuleDraft.TaskCancelled,
				BookedFromLink=schedulingRuleDraft.TaskBookedFromLink,
				WaitlistJoined=schedulingRuleDraft.TaskWaitlistJoined,
				BookedFromRelease=schedulingRuleDraft.TaskBookedFromRelease,
				TaskListNum=ToNum(schedulingRuleDraft.TaskListNum),
				TaskLists=new SchedulingStaffTasksTaskLists {
					NewPatientBooked=ToNum(schedulingRuleDraft.TaskListNewPatientBooked),
					Booked=ToNum(schedulingRuleDraft.TaskListBooked),
					BookedFromLink=ToNum(schedulingRuleDraft.TaskListBookedFromLink),
					Cancelled=ToNum(schedulingRuleDraft.TaskListCancelled),
					WaitlistJoined=ToNum(schedulingRuleDraft.TaskListWaitlistJoined),
					BookedFromRelease=ToNum(schedulingRuleDraft.TaskListBookedFromRelease),
				},
			};
			schedulingRuleCreate.Releases=SchedulingReleaseRulesLogic.BuildReleases(schedulingRuleDraft);
			return schedulingRuleCreate;
		}

		private static string ToApiDurationOrText(string text) {
			return TryParseDuration(text,out TimeSpan timeSpan) ? ToApiDuration(timeSpan) : (text??"").Trim();
		}

		private static long? ToNum(long num) {
			return num>0 ? num : (long?)null;
		}

		///<summary>Who books, in the specification's order; a value this build does not know is kept after them.</summary>
		private static List<string> SortAudiences(IEnumerable<string> listAudiences) {
			List<string> list=listAudiences.Distinct().ToList();
			return SchedulingAudiences.All.Where(x => list.Contains(x)).Concat(list.Where(x => !SchedulingAudiences.All.Contains(x))).ToList();
		}

		///<summary>A list of records sent: its order means nothing, so it is sent in number order and compared that way.</summary>
		private static List<long> SortNums(IEnumerable<long> listNums) {
			return listNums.Distinct().OrderBy(x => x).ToList();
		}
		#endregion The JSON sent

		#region Texts
		///<summary>The list's order: by name, then number.</summary>
		public static List<SchedulingRule> Sort(IEnumerable<SchedulingRule> listRules) {
			return listRules.OrderBy(x => x.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.RuleNum).ToList();
		}

		///<summary>Who may book, as the grid shows it: "Existing patients, new patients, links, staff"; "Nobody" when none.</summary>
		public static string GetAudiencesText(IEnumerable<string>? listAudiences) {
			List<string> list=SortAudiences(listAudiences??Enumerable.Empty<string>());
			if(list.Count==0) {
				return "Nobody";
			}
			List<string> listWords=list.Select(x => x==SchedulingAudiences.Link ? "links" : SchedulingAudiences.GetText(x).ToLowerInvariant()).ToList();
			string text=string.Join(", ",listWords);
			return char.ToUpperInvariant(text[0])+text.Substring(1);
		}

		///<summary>The open days, as the grid shows them: three or more days in a row as a range ("Mon-Fri"), others listed ("Mon-Thu, Sat"); "Closed"
		///when none.</summary>
		public static string GetOpenDaysText(IEnumerable<SchedulingDayRule>? listDays) {
			HashSet<string> hashSetOpen=new HashSet<string>((listDays??Enumerable.Empty<SchedulingDayRule>()).Where(x => x!=null).Select(x => x.Day));
			List<string> listParts=new List<string>();
			int i=0;
			IReadOnlyList<string> listWeekdays=SchedulingWeekdays.All;
			while(i<listWeekdays.Count) {
				if(!hashSetOpen.Contains(listWeekdays[i])) {
					i++;
					continue;
				}
				int j=i;
				while(j+1<listWeekdays.Count && hashSetOpen.Contains(listWeekdays[j+1])) {
					j++;
				}
				if(j-i>=2) {
					listParts.Add(SchedulingWeekdays.GetShortText(listWeekdays[i])+"-"+SchedulingWeekdays.GetShortText(listWeekdays[j]));
				}
				else {
					for(int k=i;k<=j;k++) {
						listParts.Add(SchedulingWeekdays.GetShortText(listWeekdays[k]));
					}
				}
				i=j+1;
			}
			return listParts.Count==0 ? "Closed" : string.Join(", ",listParts);
		}

		///<summary>The clinic a rule set applies to: "All" when it names none.</summary>
		public static string GetClinicText(long? clinicNum,SchedulingRuleChoices schedulingRuleChoices) {
			if(clinicNum==null || clinicNum<=0) {
				return "All";
			}
			return SchedulingRuleChoices.GetName(schedulingRuleChoices.Clinics,clinicNum.Value,"Clinic");
		}

		///<summary>A visit type's name as the Visit types tab lists it: the name patients see, and the appointment type's name after it when they differ.
		///</summary>
		public static string GetVisitTypeText(SchedulingVisitTypeDraft schedulingVisitTypeDraft,SchedulingRuleChoices schedulingRuleChoices) {
			if(schedulingVisitTypeDraft.AppointmentTypeNum<=0) {
				return "(choose the appointment type)";
			}
			ApiSettingChoice? apiSettingChoice=schedulingRuleChoices.AppointmentTypes.FirstOrDefault(x => x.Num==schedulingVisitTypeDraft.AppointmentTypeNum);
			string nameType=SchedulingRuleChoices.GetName(schedulingRuleChoices.AppointmentTypes,schedulingVisitTypeDraft.AppointmentTypeNum,"Appointment type");
			string label=schedulingVisitTypeDraft.Label.Trim();
			if(label=="" || (apiSettingChoice!=null && label==apiSettingChoice.Name)) {
				return nameType;
			}
			return label+" ("+nameType+")";
		}
		#endregion Texts
	}
}
