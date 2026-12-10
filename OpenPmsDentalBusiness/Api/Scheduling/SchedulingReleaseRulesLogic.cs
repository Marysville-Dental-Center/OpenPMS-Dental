// SREL-2 (docs/specs/scheduling-releases.md, section 5): how a booking rule set treats scheduling releases (SchedulingRule.Releases), as the rule set
// window's Releases tab and the provider's window edit it, testable without a window or a database. The Releases tab: on or off, how long a release
// stays open, what Soon means, the notices and tasks, where the exhaustion task goes, and the automatic rules (the codes they cover, patient books or
// staff schedule, the provider's defaults or their own times, the latest date, the longest visit, staff's preferences). The provider's window: the
// rule sets that cover the provider (SchedulingPresetRow) and the provider's defaults in each (Releases.Presets: operatories, times, latest date),
// written back as the whole Releases part, the other providers' defaults kept as read. SREL-3 (owner, 2026-12-09): the provider's window edits one
// set of defaults and Save writes it into every rule set that covers the provider, each getting the chosen operatories it offers. Times are typed
// "Mo-Fr 08:00-12:00", one per line or separated by semicolons; codes "D1110, D2140-D2394". The rule sets are the practice's setup, not patient data.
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
	///<summary>One automatic release rule of the Releases tab, as typed.</summary>
	public sealed class SchedulingAutoRuleDraft {
		public string Name="";
		public bool IsEnabled=true;
		///<summary>"D1110, D2140-D2394".</summary>
		public string ProcCodesText="";
		public string Mode=SchedulingReleaseLogic.ModeSelf;
		///<summary>The provider's defaults supply the operatories and times.</summary>
		public bool UseProviderPreset=true;
		///<summary>The times when not the provider's defaults ("Mo-Fr 08:00-12:00; Sa 09:00-12:00"); blank: any time in the provider's schedule.</summary>
		public string WindowsText="";
		///<summary>Blank: the provider's defaults, else the rule set's.</summary>
		public string LatestDaysText="";
		public string MaxMinutesText=SchedulingReleaseRulesLogic.DefaultMaxMinutes.ToString(CultureInfo.InvariantCulture);
		public string Urgency=SchedulingReleaseLogic.UrgencyRoutine;
		public List<string> PartsOfDay=new List<string>();
		public bool WithNextRecall;
		public bool NeedsAssistant;

		public SchedulingAutoRuleDraft Copy() {
			SchedulingAutoRuleDraft schedulingAutoRuleDraft=(SchedulingAutoRuleDraft)MemberwiseClone();
			schedulingAutoRuleDraft.PartsOfDay=PartsOfDay.ToList();
			return schedulingAutoRuleDraft;
		}
	}

	///<summary>A provider's defaults in one rule set, as typed in the provider's window.</summary>
	public sealed class SchedulingPresetDraft {
		public List<long> OperatoryNums=new List<long>();
		///<summary>One window per line ("Mo-Fr 08:00-12:00"); blank: any time in the provider's schedule.</summary>
		public string WindowsText="";
		///<summary>Blank: the rule set's DefaultLatestDays.</summary>
		public string LatestDaysText="";

		public SchedulingPresetDraft Copy() {
			SchedulingPresetDraft schedulingPresetDraft=(SchedulingPresetDraft)MemberwiseClone();
			schedulingPresetDraft.OperatoryNums=OperatoryNums.ToList();
			return schedulingPresetDraft;
		}
	}

	///<summary>One rule set that covers a provider, as the provider's window lists it: the rule set as read (or as the API answered a save) with its
	///ETag, and the provider's defaults saved in it. SREL-3: the window edits one set for the provider (SchedulingReleaseRulesLogic.GetSharedDraft) and
	///Save writes it into every row.</summary>
	public sealed class SchedulingPresetRow {
		public SchedulingRule Rule { get; set; }=new SchedulingRule();
		public string ETag { get; set; }="";
		///<summary>The provider's defaults saved in the rule set (FromPreset of Rule's entry).</summary>
		public SchedulingPresetDraft Draft { get; set; }=new SchedulingPresetDraft();
		///<summary>SREL-3: the operatories the rule set offers to the defaults (SetOperatoriesOffered); null: not known, every operatory chosen is sent.
		///</summary>
		public List<long>? OperatoryNumsOffered { get; set; }
		///<summary>SREL-3: why the last Save did not write the defaults into this rule set, in staff words ("" when it did or was not asked to).</summary>
		public string Problem { get; set; }="";
	}

	///<summary>The rule sets covering a provider, or why they are not shown (NotServedMessage).</summary>
	public sealed class SchedulingPresetsRead {
		public List<SchedulingPresetRow> Rows { get; set; }=new List<SchedulingPresetRow>();
		public string NotServedMessage { get; set; }="";

		public bool IsServed {
			get {
				return NotServedMessage=="";
			}
		}

		public static SchedulingPresetsRead NotServed(string message) {
			return new SchedulingPresetsRead { NotServedMessage=message };
		}
	}

	///<summary>What saving the provider's defaults did: how many rule sets were written, and those that were not, each with why ("" when every change was
	///saved). SREL-3: a refusal in one rule set does not stop the others; the next Save tries the ones not saved again.</summary>
	public sealed class SchedulingPresetSaveResult {
		public int CountSaved { get; set; }
		///<summary>One line per rule set not saved: "Rule set Main office: ..." ("" when every change was saved).</summary>
		public string Problem { get; set; }="";
		///<summary>A rule set had changed on another computer (412): it was read again; the defaults typed are kept.</summary>
		public bool IsChangedElsewhere { get; set; }
		///<summary>The names of the rule sets not saved, in the list's order.</summary>
		public List<string> ListNotSaved { get; set; }=new List<string>();
	}

	public static class SchedulingReleaseRulesLogic {
		//The specification's limits and defaults (SchedulingReleaseRules, SchedulingReleaseAutoRule, SchedulingReleasePreset).
		public const int MinLatestDays=1;
		public const int MaxLatestDays=365;
		public const int DefaultLatestDays=45;
		public const int MinSoonDays=1;
		public const int MaxSoonDays=90;
		public const int DefaultSoonDays=14;
		public const int MinMaxMinutes=10;
		public const int MaxMaxMinutes=600;
		public const int DefaultMaxMinutes=90;
		public const int MaxAutoRuleName=60;
		public const int MaxProcCodeItem=31;
		///<summary>The most automatic rules and times the windows take (the specification has no maximum; a release takes 50 windows).</summary>
		public const int MaxAutoRules=50;
		public const int MaxWindows=SchedulingReleaseLogic.MaxWindows;
		public const string PartMorning="Morning";
		public const string PartAfternoon="Afternoon";
		public const string PartEvening="Evening";
		public static IReadOnlyList<string> ListPartsOfDay { get; }=Array.AsReadOnly(new[] { PartMorning,PartAfternoon,PartEvening });
		public static IReadOnlyList<string> ListModes { get; }=Array.AsReadOnly(new[] { SchedulingReleaseLogic.ModeSelf,SchedulingReleaseLogic.ModeStaff });
		///<summary>A 412 on a provider's defaults, in staff words (SREL-3: the defaults typed are kept).</summary>
		public const string MessagePresetChanged="It was changed on another computer and is read again. Save again to write these defaults into it.";
		///<summary>SREL-3: the API stopped answering during the save; the rule sets after it were not tried.</summary>
		public const string MessagePresetNotReached="The OpenPMS API did not answer. Save again to try again.";
		private static readonly string[] _arrayDayAbbrs={ "Mo","Tu","We","Th","Fr","Sa","Su" };
		private static readonly Regex _regexWindow=new Regex(@"^(?<days>.*?)\s*(?<start>\d{1,2}:[0-5]\d)\s*[-–]\s*(?<end>\d{1,2}:[0-5]\d)$",
			RegexOptions.CultureInvariant);
		private static readonly Regex _regexCode=new Regex(@"^[A-Za-z0-9.]{1,15}$",RegexOptions.CultureInvariant);

		#region Days, times and codes
		///<summary>The weekdays of "Mo We Fr", "Mo-Fr", "Mon, Thu" (two letters or more of a day's name, any case; a range with a dash; spaces or commas
		///between), Monday first; empty for none (every day); null when a word is not a day.</summary>
		public static List<string>? ParseDays(string? text) {
			HashSet<int> hashSetDays=new HashSet<int>();
			string textNormal=Regex.Replace(text??"",@"\s*[-–]\s*","-");
			foreach(string word in textNormal.Split(new[] { ' ',',' },StringSplitOptions.RemoveEmptyEntries)) {
				string[] arrayEnds=word.Split('-');
				if(arrayEnds.Length>2) {
					return null;
				}
				int indexFirst=GetDayIndex(arrayEnds[0]);
				int indexLast=arrayEnds.Length==2 ? GetDayIndex(arrayEnds[1]) : indexFirst;
				if(indexFirst<0 || indexLast<0 || indexLast<indexFirst) {
					return null;
				}
				for(int i=indexFirst;i<=indexLast;i++) {
					hashSetDays.Add(i);
				}
			}
			return hashSetDays.OrderBy(x => x).Select(x => SchedulingWeekdays.All[x]).ToList();
		}

		///<summary>The weekday's index (Monday 0) of "Mo", "Mon", "monday"; -1 when the word is not a day's.</summary>
		private static int GetDayIndex(string word) {
			if(word.Length<2) {
				return -1;
			}
			for(int i=0;i<SchedulingWeekdays.All.Count;i++) {
				if(SchedulingWeekdays.All[i].StartsWith(word,StringComparison.OrdinalIgnoreCase)) {
					return i;
				}
			}
			return -1;
		}

		///<summary>The days as typed: three or more in a row as a range ("Mo-Fr"), others listed ("Mo We"); "" for none or all seven (every day).</summary>
		public static string FormatDays(IEnumerable<string>? listDays) {
			HashSet<int> hashSetDays=new HashSet<int>((listDays??Enumerable.Empty<string>()).Select(x => SchedulingWeekdays.All.ToList().IndexOf(x)).Where(x => x>=0));
			if(hashSetDays.Count==0 || hashSetDays.Count==7) {
				return "";
			}
			List<string> listParts=new List<string>();
			int i=0;
			while(i<7) {
				if(!hashSetDays.Contains(i)) {
					i++;
					continue;
				}
				int j=i;
				while(j+1<7 && hashSetDays.Contains(j+1)) {
					j++;
				}
				if(j-i>=2) {
					listParts.Add(_arrayDayAbbrs[i]+"-"+_arrayDayAbbrs[j]);
				}
				else {
					for(int k=i;k<=j;k++) {
						listParts.Add(_arrayDayAbbrs[k]);
					}
				}
				i=j+1;
			}
			return string.Join(" ",listParts);
		}

		///<summary>The times typed: one per line or separated by semicolons, each the days (none for every day) and the hours, "Mo-Fr 08:00-12:00"; empty
		///for none (any time in the provider's schedule); null with the problem when one cannot be read.</summary>
		public static List<SchedulingReleaseWindowPattern>? ParseWindows(string? text,out string problem) {
			problem="";
			List<SchedulingReleaseWindowPattern> listWindows=new List<SchedulingReleaseWindowPattern>();
			string[] arrayItems=(text??"").Split(new[] { ';','\r','\n' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!="").ToArray();
			if(arrayItems.Length>MaxWindows) {
				problem="at most "+MaxWindows+" times.";
				return null;
			}
			foreach(string item in arrayItems) {
				Match match=_regexWindow.Match(item);
				if(!match.Success) {
					problem="\""+item+"\" is not days and hours (Mo-Fr 08:00-12:00).";
					return null;
				}
				List<string>? listDays=ParseDays(match.Groups["days"].Value);
				if(listDays==null) {
					problem="\""+item+"\": days are written Mo Tu We Th Fr Sa Su, or a range such as Mo-Fr.";
					return null;
				}
				if(!SchedulingRuleLogic.TryParseTimeOfDay(match.Groups["start"].Value,allow24:false,out int start)
					|| !SchedulingRuleLogic.TryParseTimeOfDay(match.Groups["end"].Value,allow24:true,out int end))
				{
					problem="\""+item+"\": the hours are not times of day (08:00-12:00).";
					return null;
				}
				if(end<=start) {
					problem="\""+item+"\" ends before it starts.";
					return null;
				}
				listWindows.Add(new SchedulingReleaseWindowPattern {
					Days=listDays.Count==0 || listDays.Count==7 ? null : listDays,
					Start=SchedulingRuleLogic.ToApiTimeOfDay(start),
					End=SchedulingRuleLogic.ToApiTimeOfDay(end),
				});
			}
			return listWindows;
		}

		///<summary>The times as typed ("Mo-Fr 08:00-12:00"), separated by separator ("\r\n" for a box of lines, "; " for one line).</summary>
		public static string FormatWindows(IEnumerable<SchedulingReleaseWindowPattern>? listWindows,string separator) {
			return string.Join(separator,(listWindows??Enumerable.Empty<SchedulingReleaseWindowPattern>()).Where(x => x!=null)
				.Select(x => (FormatDays(x.Days)+" "+x.Start+"-"+x.End).Trim()));
		}

		///<summary>The codes typed ("D1110, D2140-D2394": commas, semicolons or spaces between; a range with a dash), in the order typed, once each; null with
		///the problem when one cannot be read, or none is typed. funcIsProcCode: a single code must be a procedure code of this database (null: not checked
		///here); the ends of a range need not be.</summary>
		public static List<string>? ParseProcCodes(string? text,Func<string,bool>? funcIsProcCode,out string problem) {
			problem="";
			string textNormal=Regex.Replace(text??"",@"\s*[-–]\s*","-");
			List<string> listCodes=new List<string>();
			foreach(string item in textNormal.Split(new[] { ',',';',' ','\t','\r','\n' },StringSplitOptions.RemoveEmptyEntries)) {
				string[] arrayEnds=item.Split('-');
				if(arrayEnds.Length>2 || arrayEnds.Any(x => !_regexCode.IsMatch(x)) || item.Length>MaxProcCodeItem) {
					problem="\""+item+"\" is not a procedure code or a range of them (D2140-D2394).";
					return null;
				}
				if(arrayEnds.Length==2 && string.CompareOrdinal(arrayEnds[0],arrayEnds[1])>0) {
					problem="the range "+item+" ends before it starts.";
					return null;
				}
				if(arrayEnds.Length==1 && funcIsProcCode!=null && !funcIsProcCode(item)) {
					problem=item+" is not a procedure code.";
					return null;
				}
				if(!listCodes.Contains(item)) {
					listCodes.Add(item);
				}
			}
			if(listCodes.Count==0) {
				problem="type the procedure codes the rule covers (D1110, D2140-D2394).";
				return null;
			}
			return listCodes;
		}

		public static string FormatProcCodes(IEnumerable<string>? listCodes) {
			return string.Join(", ",(listCodes??Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)));
		}

		///<summary>A whole number from min to max; blank is null (true).</summary>
		private static bool TryParseWhole(string? text,int min,int max,out int? value) {
			value=null;
			string textTrimmed=(text??"").Trim();
			if(textTrimmed=="") {
				return true;
			}
			if(!int.TryParse(textTrimmed,NumberStyles.None,CultureInfo.InvariantCulture,out int parsed) || parsed<min || parsed>max) {
				return false;
			}
			value=parsed;
			return true;
		}
		#endregion Days, times and codes

		#region The Releases tab
		///<summary>The Releases tab's rows of a rule set (draft) from the API's part; a part left out shows the specification's defaults.</summary>
		public static void LoadReleases(SchedulingRuleDraft schedulingRuleDraft,SchedulingReleaseRules? schedulingReleaseRules) {
			SchedulingReleaseRules releases=schedulingReleaseRules??new SchedulingReleaseRules();
			schedulingRuleDraft.ReleasesEnabled=releases.Enabled==true;
			schedulingRuleDraft.DefaultLatestDaysText=(releases.DefaultLatestDays??DefaultLatestDays).ToString(CultureInfo.InvariantCulture);
			schedulingRuleDraft.SoonDaysText=(releases.SoonDays??DefaultSoonDays).ToString(CultureInfo.InvariantCulture);
			schedulingRuleDraft.ReopenOnCancel=releases.ReopenOnCancel??true;
			schedulingRuleDraft.NotifyStaffSchedule=releases.NotifyStaffSchedule??true;
			schedulingRuleDraft.NotifyWaitingSignature=releases.NotifyWaitingSignature??true;
			schedulingRuleDraft.ExpiryStaffTask=releases.ExpiryStaffTask??true;
			schedulingRuleDraft.ExhaustedTaskListNum=releases.ExhaustedTaskListNum??0;
			schedulingRuleDraft.AutoRules=(releases.AutoRules??new List<SchedulingReleaseAutoRule>()).Where(x => x!=null).Select(FromAutoRule).ToList();
			schedulingRuleDraft.Presets=CopyPresets(releases.Presets);
		}

		///<summary>The part the rows describe (rows that passed CheckReleases; a row that does not parse is left at its zero value). The providers' defaults
		///go back as read: each provider's window edits its own.</summary>
		public static SchedulingReleaseRules BuildReleases(SchedulingRuleDraft schedulingRuleDraft) {
			TryParseWhole(schedulingRuleDraft.DefaultLatestDaysText,MinLatestDays,MaxLatestDays,out int? defaultLatestDays);
			TryParseWhole(schedulingRuleDraft.SoonDaysText,MinSoonDays,MaxSoonDays,out int? soonDays);
			return new SchedulingReleaseRules {
				Enabled=schedulingRuleDraft.ReleasesEnabled,
				DefaultLatestDays=defaultLatestDays,
				SoonDays=soonDays,
				ReopenOnCancel=schedulingRuleDraft.ReopenOnCancel,
				NotifyStaffSchedule=schedulingRuleDraft.NotifyStaffSchedule,
				NotifyWaitingSignature=schedulingRuleDraft.NotifyWaitingSignature,
				ExpiryStaffTask=schedulingRuleDraft.ExpiryStaffTask,
				ExhaustedTaskListNum=schedulingRuleDraft.ExhaustedTaskListNum>0 ? schedulingRuleDraft.ExhaustedTaskListNum : (long?)null,
				Presets=CopyPresets(schedulingRuleDraft.Presets),
				AutoRules=schedulingRuleDraft.AutoRules.Select(ToAutoRule).ToList(),
			};
		}

		///<summary>"" when the Releases tab can be sent, else its first problem in staff words (the tab's name not included).</summary>
		public static string CheckReleases(SchedulingRuleDraft schedulingRuleDraft,SchedulingRuleChoices schedulingRuleChoices) {
			if(!TryParseWhole(schedulingRuleDraft.DefaultLatestDaysText,MinLatestDays,MaxLatestDays,out int? defaultLatestDays) || defaultLatestDays==null) {
				return "type how many days a release stays open, "+MinLatestDays+" to "+MaxLatestDays+".";
			}
			if(!TryParseWhole(schedulingRuleDraft.SoonDaysText,MinSoonDays,MaxSoonDays,out int? soonDays) || soonDays==null) {
				return "type what Soon means in days, "+MinSoonDays+" to "+MaxSoonDays+".";
			}
			if(schedulingRuleDraft.AutoRules.Count>MaxAutoRules) {
				return "at most "+MaxAutoRules+" automatic rules.";
			}
			for(int i=0;i<schedulingRuleDraft.AutoRules.Count;i++) {
				string problem=CheckAutoRule(schedulingRuleDraft.AutoRules[i],schedulingRuleChoices.FuncIsProcCode);
				if(problem!="") {
					return "automatic rule "+(i+1).ToString(CultureInfo.CurrentCulture)+": "+problem;
				}
			}
			return "";
		}

		///<summary>"" when the automatic rule can be sent, else its first problem.</summary>
		public static string CheckAutoRule(SchedulingAutoRuleDraft schedulingAutoRuleDraft,Func<string,bool>? funcIsProcCode) {
			string name=schedulingAutoRuleDraft.Name.Trim();
			if(name=="") {
				return "type a name for the rule.";
			}
			if(name.Length>MaxAutoRuleName) {
				return "the name is longer than "+MaxAutoRuleName+" characters.";
			}
			if(ParseProcCodes(schedulingAutoRuleDraft.ProcCodesText,funcIsProcCode,out string problemCodes)==null) {
				return problemCodes;
			}
			if(!ListModes.Contains(schedulingAutoRuleDraft.Mode)) {
				return "choose whether the patient books online or staff schedule it.";
			}
			if(!schedulingAutoRuleDraft.UseProviderPreset && ParseWindows(schedulingAutoRuleDraft.WindowsText,out string problemWindows)==null) {
				return "the times: "+problemWindows;
			}
			if(!TryParseWhole(schedulingAutoRuleDraft.LatestDaysText,MinLatestDays,MaxLatestDays,out int? _)) {
				return "type the latest date as days, "+MinLatestDays+" to "+MaxLatestDays+", or leave it blank.";
			}
			if(!TryParseWhole(schedulingAutoRuleDraft.MaxMinutesText,MinMaxMinutes,MaxMaxMinutes,out int? maxMinutes) || maxMinutes==null) {
				return "type the longest visit in minutes, "+MinMaxMinutes+" to "+MaxMaxMinutes+".";
			}
			if(!SchedulingReleaseLogic.ListUrgencies.Contains(schedulingAutoRuleDraft.Urgency)) {
				return "choose the urgency.";
			}
			return "";
		}

		///<summary>A new automatic rule: on, the patient books online in the provider's defaults, at most 90 minutes.</summary>
		public static SchedulingAutoRuleDraft NewAutoRule() {
			return new SchedulingAutoRuleDraft();
		}

		public static SchedulingAutoRuleDraft FromAutoRule(SchedulingReleaseAutoRule schedulingReleaseAutoRule) {
			SchedulingReleasePreferences schedulingReleasePreferences=schedulingReleaseAutoRule.Preferences??new SchedulingReleasePreferences();
			return new SchedulingAutoRuleDraft {
				Name=schedulingReleaseAutoRule.Name,
				IsEnabled=schedulingReleaseAutoRule.IsEnabled??true,
				ProcCodesText=FormatProcCodes(schedulingReleaseAutoRule.ProcCodes),
				Mode=schedulingReleaseAutoRule.Mode,
				UseProviderPreset=schedulingReleaseAutoRule.UseProviderPreset??true,
				WindowsText=FormatWindows(schedulingReleaseAutoRule.Windows,"; "),
				LatestDaysText=schedulingReleaseAutoRule.LatestDays?.ToString(CultureInfo.InvariantCulture)??"",
				MaxMinutesText=(schedulingReleaseAutoRule.MaxMinutes??DefaultMaxMinutes).ToString(CultureInfo.InvariantCulture),
				Urgency=string.IsNullOrEmpty(schedulingReleasePreferences.Urgency) ? SchedulingReleaseLogic.UrgencyRoutine : schedulingReleasePreferences.Urgency!,
				PartsOfDay=(schedulingReleasePreferences.PartsOfDay??new List<string>()).Distinct().ToList(),
				WithNextRecall=schedulingReleasePreferences.WithNextRecall==true,
				NeedsAssistant=schedulingReleasePreferences.NeedsAssistant==true,
			};
		}

		///<summary>The rule as sent. Its own times are sent only when it does not use the provider's defaults (an empty list: any time in the provider's
		///schedule).</summary>
		public static SchedulingReleaseAutoRule ToAutoRule(SchedulingAutoRuleDraft schedulingAutoRuleDraft) {
			TryParseWhole(schedulingAutoRuleDraft.LatestDaysText,MinLatestDays,MaxLatestDays,out int? latestDays);
			TryParseWhole(schedulingAutoRuleDraft.MaxMinutesText,MinMaxMinutes,MaxMaxMinutes,out int? maxMinutes);
			List<SchedulingReleaseWindowPattern>? listWindows=ParseWindows(schedulingAutoRuleDraft.WindowsText,out string _);
			return new SchedulingReleaseAutoRule {
				Name=schedulingAutoRuleDraft.Name.Trim(),
				IsEnabled=schedulingAutoRuleDraft.IsEnabled,
				ProcCodes=ParseProcCodes(schedulingAutoRuleDraft.ProcCodesText,null,out string _)??new List<string>(),
				Mode=schedulingAutoRuleDraft.Mode,
				UseProviderPreset=schedulingAutoRuleDraft.UseProviderPreset,
				Windows=schedulingAutoRuleDraft.UseProviderPreset ? null : listWindows??new List<SchedulingReleaseWindowPattern>(),
				LatestDays=latestDays,
				MaxMinutes=maxMinutes,
				Preferences=new SchedulingReleasePreferences {
					Urgency=schedulingAutoRuleDraft.Urgency,
					PartsOfDay=ListPartsOfDay.Where(x => schedulingAutoRuleDraft.PartsOfDay.Contains(x))
						.Concat(schedulingAutoRuleDraft.PartsOfDay.Where(x => !ListPartsOfDay.Contains(x))).Distinct().ToList(),
					WithNextRecall=schedulingAutoRuleDraft.WithNextRecall,
					NeedsAssistant=schedulingAutoRuleDraft.NeedsAssistant,
				},
			};
		}

		///<summary>How the visit gets scheduled, in the appointment window's words.</summary>
		public static string GetModeText(string mode) {
			switch(mode) {
				case SchedulingReleaseLogic.ModeSelf: return "Patient books online";
				case SchedulingReleaseLogic.ModeStaff: return "Staff schedule it";
			}
			return mode;
		}

		///<summary>How an automatic rule's visits get scheduled, as the list shows it: "Online, defaults" (the provider's), "Online, own times", "Online, any
		///time"; a staff rule's urgency ("Staff, Soon").</summary>
		public static string GetAutoRuleHowText(SchedulingAutoRuleDraft schedulingAutoRuleDraft) {
			if(schedulingAutoRuleDraft.Mode==SchedulingReleaseLogic.ModeStaff) {
				return "Staff, "+SchedulingReleaseLogic.GetUrgencyText(schedulingAutoRuleDraft.Urgency);
			}
			if(schedulingAutoRuleDraft.UseProviderPreset) {
				return "Online, defaults";
			}
			List<SchedulingReleaseWindowPattern>? listWindows=ParseWindows(schedulingAutoRuleDraft.WindowsText,out string _);
			return listWindows!=null && listWindows.Count==0 ? "Online, any time" : "Online, own times";
		}
		#endregion The Releases tab

		#region A provider's defaults
		///<summary>The provider's window's Online Scheduling tab: shown whenever this computer has an OpenPMS API address (U8); the group says why when the
		///API does not serve the rule sets. A deleted provider's window shows no tab.</summary>
		public static bool IsProviderTabShown(bool hasAddress,bool isDeleted) {
			return hasAddress && !isDeleted;
		}

		///<summary>Whether a rule set covers a provider: every rule set without clinics; with clinics, a rule set for all clinics, or for one of the
		///provider's (listClinicNumsProv: the provider's clinic links; empty for all clinics, -1 alone for none).</summary>
		public static bool CoversProvider(SchedulingRule schedulingRule,bool hasClinics,IReadOnlyCollection<long> listClinicNumsProv) {
			if(!hasClinics || schedulingRule.ClinicNum==null || schedulingRule.ClinicNum<=0) {
				return true;
			}
			if(listClinicNumsProv.Count==0) {
				return true;
			}
			return listClinicNumsProv.Contains(schedulingRule.ClinicNum.Value);
		}

		///<summary>The rule sets that cover a provider, by name.</summary>
		public static List<SchedulingRule> GetRulesForProvider(IEnumerable<SchedulingRule> listRules,bool hasClinics,IReadOnlyCollection<long> listClinicNumsProv) {
			return SchedulingRuleLogic.Sort(listRules.Where(x => CoversProvider(x,hasClinics,listClinicNumsProv)));
		}

		///<summary>The provider's entry in the rule set's Releases.Presets (null when none).</summary>
		public static SchedulingReleasePreset? GetPreset(SchedulingRule schedulingRule,long provNum) {
			return schedulingRule.Releases?.Presets?.FirstOrDefault(x => x!=null && x.ProvNum==provNum);
		}

		public static SchedulingPresetDraft FromPreset(SchedulingReleasePreset? schedulingReleasePreset) {
			if(schedulingReleasePreset==null) {
				return new SchedulingPresetDraft();
			}
			return new SchedulingPresetDraft {
				OperatoryNums=(schedulingReleasePreset.OperatoryNums??new List<long>()).Distinct().ToList(),
				WindowsText=FormatWindows(schedulingReleasePreset.Windows,"\r\n"),
				LatestDaysText=schedulingReleasePreset.LatestDays?.ToString(CultureInfo.InvariantCulture)??"",
			};
		}

		///<summary>The row of a rule set as read: the provider's defaults in it.</summary>
		public static SchedulingPresetRow ToRow(SchedulingRule schedulingRule,string eTag,long provNum) {
			return new SchedulingPresetRow { Rule=schedulingRule,ETag=eTag,Draft=FromPreset(GetPreset(schedulingRule,provNum)) };
		}

		///<summary>"" when the defaults can be sent, else the first problem.</summary>
		public static string CheckPreset(SchedulingPresetDraft schedulingPresetDraft) {
			if(ParseWindows(schedulingPresetDraft.WindowsText,out string problemWindows)==null) {
				return "times: "+problemWindows;
			}
			if(!TryParseWhole(schedulingPresetDraft.LatestDaysText,MinLatestDays,MaxLatestDays,out int? _)) {
				return "type the latest date as days, "+MinLatestDays+" to "+MaxLatestDays+", or leave it blank for the rule set's.";
			}
			return "";
		}

		///<summary>The provider's entry as sent; null when nothing is set (the provider has no defaults in the rule set).</summary>
		public static SchedulingReleasePreset? ToPreset(SchedulingPresetDraft schedulingPresetDraft,long provNum) {
			List<long> listOperatoryNums=schedulingPresetDraft.OperatoryNums.Distinct().OrderBy(x => x).ToList();
			List<SchedulingReleaseWindowPattern> listWindows=ParseWindows(schedulingPresetDraft.WindowsText,out string _)??new List<SchedulingReleaseWindowPattern>();
			TryParseWhole(schedulingPresetDraft.LatestDaysText,MinLatestDays,MaxLatestDays,out int? latestDays);
			if(listOperatoryNums.Count==0 && listWindows.Count==0 && latestDays==null) {
				return null;
			}
			return new SchedulingReleasePreset {
				ProvNum=provNum,
				OperatoryNums=listOperatoryNums.Count==0 ? null : listOperatoryNums,
				Windows=listWindows.Count==0 ? null : listWindows,
				LatestDays=latestDays,
			};
		}

		///<summary>Whether the defaults as typed differ from the rule set's as read.</summary>
		public static bool IsPresetChanged(SchedulingPresetDraft schedulingPresetDraft,SchedulingRule schedulingRuleOld,long provNum) {
			JsonNode? jsonNodeNew=ToJsonNode(ToPreset(schedulingPresetDraft,provNum));
			JsonNode? jsonNodeOld=ToJsonNode(ToPreset(FromPreset(GetPreset(schedulingRuleOld,provNum)),provNum));
			return !JsonNode.DeepEquals(jsonNodeNew,jsonNodeOld);
		}

		///<summary>updateSchedulingRule's body for the provider's defaults: the whole Releases part as read, with the provider's entry replaced (added at the
		///end when new, taken out when nothing is set), the other providers' kept; null when nothing changed. Throws ArgumentException when CheckPreset finds
		///a problem.</summary>
		public static JsonObject? ToPresetUpdate(SchedulingPresetDraft schedulingPresetDraft,SchedulingRule schedulingRuleOld,long provNum) {
			string problem=CheckPreset(schedulingPresetDraft);
			if(problem!="") {
				throw new ArgumentException(problem,nameof(schedulingPresetDraft));
			}
			if(!IsPresetChanged(schedulingPresetDraft,schedulingRuleOld,provNum)) {
				return null;
			}
			SchedulingReleaseRules schedulingReleaseRules=schedulingRuleOld.Releases==null ? new SchedulingReleaseRules()
				: JsonSerializer.Deserialize<SchedulingReleaseRules>(JsonSerializer.Serialize(schedulingRuleOld.Releases,ApiJson.Options),ApiJson.Options)!;
			List<SchedulingReleasePreset> listPresets=(schedulingReleaseRules.Presets??new List<SchedulingReleasePreset>()).Where(x => x!=null).ToList();
			SchedulingReleasePreset? schedulingReleasePresetNew=ToPreset(schedulingPresetDraft,provNum);
			int index=listPresets.FindIndex(x => x.ProvNum==provNum);
			listPresets.RemoveAll(x => x.ProvNum==provNum);
			if(schedulingReleasePresetNew!=null) {
				listPresets.Insert(index<0 ? listPresets.Count : Math.Min(index,listPresets.Count),schedulingReleasePresetNew);
			}
			schedulingReleaseRules.Presets=listPresets;
			return new JsonObject { ["Releases"]=ToReleasesJson(schedulingReleaseRules) };
		}

		///<summary>The Releases part as sent whole: its member that may be null (ExhaustedTaskListNum) written, as null when it is, so the part replaces the
		///one the API has.</summary>
		public static JsonObject ToReleasesJson(SchedulingReleaseRules schedulingReleaseRules) {
			JsonObject jsonObject=JsonSerializer.SerializeToNode(schedulingReleaseRules,ApiJson.Options)!.AsObject();
			if(!jsonObject.ContainsKey("ExhaustedTaskListNum")) {
				jsonObject["ExhaustedTaskListNum"]=null;
			}
			return jsonObject;
		}

		private static JsonNode? ToJsonNode(SchedulingReleasePreset? schedulingReleasePreset) {
			return schedulingReleasePreset==null ? null : JsonSerializer.SerializeToNode(schedulingReleasePreset,ApiJson.Options);
		}

		private static List<SchedulingReleasePreset> CopyPresets(IEnumerable<SchedulingReleasePreset>? listPresets) {
			List<SchedulingReleasePreset> list=(listPresets??Enumerable.Empty<SchedulingReleasePreset>()).Where(x => x!=null).ToList();
			return JsonSerializer.Deserialize<List<SchedulingReleasePreset>>(JsonSerializer.Serialize(list,ApiJson.Options),ApiJson.Options)
				??new List<SchedulingReleasePreset>();
		}

		///<summary>"" when the user may save a provider's defaults, else which permission is missing.</summary>
		public static string GetPresetMissingPermission(Func<EnumPermType,bool> funcIsAuthorized) {
			if(funcIsAuthorized(EnumPermType.PatientServicesSetup)) {
				return "";
			}
			return "Saving a provider's online scheduling defaults needs the permission "+GroupPermissions.GetDesc(EnumPermType.PatientServicesSetup)+".";
		}

		///<summary>A rule set as the provider's window lists it: its name, "(off)" after one not enabled.</summary>
		public static string GetRuleSetText(SchedulingRule schedulingRule) {
			return schedulingRule.IsEnabled ? schedulingRule.Name : schedulingRule.Name+" (off)";
		}

		///<summary>The operatories by name ("OP1, OP2"); "Not set" when none.</summary>
		public static string GetOperatoriesText(IEnumerable<long> listOperatoryNums,List<ApiSettingChoice> listOperatories) {
			List<long> list=listOperatoryNums.Distinct().ToList();
			if(list.Count==0) {
				return "Not set";
			}
			return string.Join(", ",list.Select(x => SchedulingRuleChoices.GetName(listOperatories,x,"Operatory")));
		}

		///<summary>The defaults' times as the list shows them ("Mo-Fr 08:00-12:00; Sa 09:00-12:00"); "Any time" when none; the text as typed when it cannot be
		///read.</summary>
		public static string GetPresetWindowsText(SchedulingPresetDraft schedulingPresetDraft) {
			List<SchedulingReleaseWindowPattern>? listWindows=ParseWindows(schedulingPresetDraft.WindowsText,out string _);
			if(listWindows==null) {
				return schedulingPresetDraft.WindowsText.Replace("\r\n","; ").Replace("\n","; ");
			}
			return listWindows.Count==0 ? "Any time" : FormatWindows(listWindows,"; ");
		}

		///<summary>The defaults' latest date as the list shows it: "30 days", or the rule set's "45 days (rule set)" when blank.</summary>
		public static string GetPresetLatestText(SchedulingPresetDraft schedulingPresetDraft,SchedulingRule schedulingRule) {
			string text=schedulingPresetDraft.LatestDaysText.Trim();
			if(text!="") {
				return text+" days";
			}
			return GetRuleLatestDays(schedulingRule).ToString(CultureInfo.CurrentCulture)+" days (rule set)";
		}

		///<summary>The rule set's DefaultLatestDays (the specification's 45 when left out).</summary>
		public static int GetRuleLatestDays(SchedulingRule schedulingRule) {
			return schedulingRule.Releases?.DefaultLatestDays??DefaultLatestDays;
		}

		///<summary>A refused save of the provider's defaults (409, 422, 403) as the window says it: the rule set's name, the API's message, and each field it
		///names.</summary>
		public static string GetPresetSaveProblem(ApiException apiException,SchedulingRule schedulingRule) {
			return "Rule set "+schedulingRule.Name+": "+GetPresetRefusal(apiException);
		}

		///<summary>A refusal without the rule set's name: the API's message, then each field it names ("; " between).</summary>
		public static string GetPresetRefusal(ApiException apiException) {
			List<string> listParts=new List<string> { apiException.Message };
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				listParts.Add(SchedulingRuleLogic.GetFieldLabel(apiFieldError.Field)+": "+apiFieldError.Message);
			}
			return string.Join(" ",listParts.Select(x => x.Trim()).Where(x => x!="")
				.Select(x => char.ToUpperInvariant(x[0])+x.Substring(1))
				.Select(x => x.EndsWith(".",StringComparison.Ordinal) ? x : x+"."));
		}
		#endregion A provider's defaults

		#region One set per provider (SREL-3)
		//The owner, 2026-12-09: "One set, copied". The provider's window edits one set of defaults and Save writes it into every rule set that covers the
		//provider; each rule set gets the chosen operatories it offers. Nothing is written until the set is changed, or a rule set the last Save could not
		//write is tried again.

		///<summary>The operatories a rule set offers to a provider's defaults: its own operatories, else those of its clinic (every operatory for a rule
		///set of all clinics, or without clinics), and the ones its entry for the provider already names. listOperatories: the program's, not hidden.
		///</summary>
		public static List<long> GetOperatoriesOffered(SchedulingRule schedulingRule,SchedulingPresetDraft schedulingPresetDraftSaved,
			IEnumerable<Operatory> listOperatories)
		{
			List<long> listOperatoryNums=(schedulingRule.OperatoryNums??new List<long>()).Distinct().ToList();
			if(listOperatoryNums.Count==0) {
				long clinicNum=schedulingRule.ClinicNum??0;
				listOperatoryNums=listOperatories.Where(x => clinicNum<=0 || x.ClinicNum==0 || x.ClinicNum==clinicNum).Select(x => x.OperatoryNum).Distinct().ToList();
			}
			listOperatoryNums.AddRange(schedulingPresetDraftSaved.OperatoryNums.Where(x => !listOperatoryNums.Contains(x)).Distinct());
			return listOperatoryNums;
		}

		///<summary>Sets every row's OperatoryNumsOffered (GetOperatoriesOffered).</summary>
		public static void SetOperatoriesOffered(IEnumerable<SchedulingPresetRow> listRows,IEnumerable<Operatory> listOperatories) {
			List<Operatory> list=listOperatories.ToList();
			foreach(SchedulingPresetRow schedulingPresetRow in listRows) {
				schedulingPresetRow.OperatoryNumsOffered=GetOperatoriesOffered(schedulingPresetRow.Rule,schedulingPresetRow.Draft,list);
			}
		}

		///<summary>The operatories the window's list offers: every operatory a row offers, in the rows' order; the operatories of listOperatories when no
		///row says (OperatoryNumsOffered null).</summary>
		public static List<long> GetOperatoriesOfferedAll(IEnumerable<SchedulingPresetRow> listRows,IEnumerable<Operatory> listOperatories) {
			List<SchedulingPresetRow> list=listRows.ToList();
			if(list.Count==0 || list.Any(x => x.OperatoryNumsOffered==null)) {
				return listOperatories.Select(x => x.OperatoryNum).Concat(list.SelectMany(x => x.Draft.OperatoryNums)).Distinct().ToList();
			}
			return list.SelectMany(x => x.OperatoryNumsOffered!).Distinct().ToList();
		}

		public static bool IsPresetEmpty(SchedulingPresetDraft schedulingPresetDraft) {
			return ToPreset(schedulingPresetDraft,1)==null;
		}

		///<summary>The one set the window shows, from the rows as read: the operatories every rule set's entry names (each rule set holds those it offers),
		///the times and latest date of the first rule set that has defaults (rowShown; null when none has).</summary>
		public static SchedulingPresetDraft GetSharedDraft(IReadOnlyList<SchedulingPresetRow> listRows,out SchedulingPresetRow? rowShown) {
			rowShown=listRows.FirstOrDefault(x => !IsPresetEmpty(x.Draft));
			SchedulingPresetDraft schedulingPresetDraft=rowShown==null ? new SchedulingPresetDraft() : rowShown.Draft.Copy();
			schedulingPresetDraft.OperatoryNums=listRows.SelectMany(x => x.Draft.OperatoryNums).Distinct().ToList();
			return schedulingPresetDraft;
		}

		///<summary>What Save writes into one rule set: the set, with the chosen operatories that rule set offers.</summary>
		public static SchedulingPresetDraft ForRule(SchedulingPresetDraft schedulingPresetDraftShared,SchedulingPresetRow schedulingPresetRow) {
			SchedulingPresetDraft schedulingPresetDraft=schedulingPresetDraftShared.Copy();
			if(schedulingPresetRow.OperatoryNumsOffered!=null) {
				schedulingPresetDraft.OperatoryNums=schedulingPresetDraft.OperatoryNums.Where(schedulingPresetRow.OperatoryNumsOffered.Contains).ToList();
			}
			return schedulingPresetDraft;
		}

		///<summary>Whether the rule set holds what Save would write into it (the set is in it).</summary>
		public static bool IsRowSame(SchedulingPresetDraft schedulingPresetDraftShared,SchedulingPresetRow schedulingPresetRow,long provNum) {
			return !IsPresetChanged(ForRule(schedulingPresetDraftShared,schedulingPresetRow),schedulingPresetRow.Rule,provNum);
		}

		///<summary>Whether two sets are the same as sent (operatories in any order, times as parsed, latest days); times or days that cannot be read are
		///compared as typed.</summary>
		public static bool IsSameSet(SchedulingPresetDraft schedulingPresetDraft1,SchedulingPresetDraft schedulingPresetDraft2) {
			if(CheckPreset(schedulingPresetDraft1)!="" || CheckPreset(schedulingPresetDraft2)!="") {
				return schedulingPresetDraft1.OperatoryNums.Distinct().OrderBy(x => x).SequenceEqual(schedulingPresetDraft2.OperatoryNums.Distinct().OrderBy(x => x))
					&& NormalizeTyped(schedulingPresetDraft1.WindowsText)==NormalizeTyped(schedulingPresetDraft2.WindowsText)
					&& schedulingPresetDraft1.LatestDaysText.Trim()==schedulingPresetDraft2.LatestDaysText.Trim();
			}
			return JsonNode.DeepEquals(ToJsonNode(ToPreset(schedulingPresetDraft1,1)),ToJsonNode(ToPreset(schedulingPresetDraft2,1)));
		}

		private static string NormalizeTyped(string text) {
			return string.Join("\n",(text??"").Split(new[] { ';','\r','\n' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!=""));
		}

		///<summary>Whether Save has anything to write: the set was changed from the one shown when read (isEdited), or a rule set the last Save could not
		///write still differs. Rule sets that merely hold different defaults are not written until the set is changed.</summary>
		public static bool IsSaveNeeded(SchedulingPresetDraft schedulingPresetDraftShared,IEnumerable<SchedulingPresetRow> listRows,long provNum,bool isEdited) {
			List<SchedulingPresetRow> list=listRows.ToList();
			if(isEdited) {
				return list.Any(x => !IsRowSame(schedulingPresetDraftShared,x,provNum));
			}
			return list.Any(x => x.Problem!="" && !IsRowSame(schedulingPresetDraftShared,x,provNum));
		}

		///<summary>A rule set's state in the window's list: "Not saved" (the last Save could not write it), "Same" (it holds the set), "Different".</summary>
		public static string GetRowStatusText(SchedulingPresetDraft schedulingPresetDraftShared,SchedulingPresetRow schedulingPresetRow,long provNum) {
			if(schedulingPresetRow.Problem!="") {
				return "Not saved";
			}
			return IsRowSame(schedulingPresetDraftShared,schedulingPresetRow,provNum) ? "Same" : "Different";
		}

		///<summary>The line between the set and the list: which rule sets were not saved and why; which hold different defaults (rowShown: the rule set
		///whose times and latest date are shown); else where Save writes the set.</summary>
		public static string GetSharedMessage(SchedulingPresetDraft schedulingPresetDraftShared,IReadOnlyList<SchedulingPresetRow> listRows,
			SchedulingPresetRow? rowShown,long provNum,bool isEdited)
		{
			List<SchedulingPresetRow> listNotSaved=listRows.Where(x => x.Problem!="").ToList();
			if(listNotSaved.Count>0) {
				return "Not saved in "+string.Join(", ",listNotSaved.Select(x => x.Rule.Name))+" (the message after Save said why). "
					+(listNotSaved.Count==listRows.Count ? "" : "The other rule sets hold these defaults. ")
					+"Save again to try "+(listNotSaved.Count==1 ? "it" : "them")+" again.";
			}
			string where=listRows.Count==1 ? "the rule set below" : "every rule set below";
			List<SchedulingPresetRow> listDifferent=listRows.Where(x => !IsRowSame(schedulingPresetDraftShared,x,provNum)).ToList();
			if(isEdited) {
				return listDifferent.Count==0 ? "These defaults are in "+where+"." : "Save writes these defaults into "+where+".";
			}
			if(listDifferent.Count==0) {
				return listRows.Count==1 ? "The rule set below holds these defaults." : "Every rule set below holds these defaults.";
			}
			string shown=rowShown==null ? "" : " The times and latest date shown are those of "+rowShown.Rule.Name+".";
			return "Different defaults in "+string.Join(", ",listDifferent.Select(x => x.Rule.Name))+"."+shown+" Change the defaults and Save to write one "
				+"set into "+where+".";
		}

		///<summary>The words after the latest days box: blank takes the rule set's DefaultLatestDays ("each rule set's own" when they differ).</summary>
		public static string GetLatestUnitText(IEnumerable<SchedulingPresetRow> listRows) {
			List<int> listDays=listRows.Select(x => GetRuleLatestDays(x.Rule)).Distinct().ToList();
			if(listDays.Count==0) {
				return "days after the release is made (blank: the rule set's)";
			}
			if(listDays.Count==1) {
				return "days after the release is made (blank: the rule set's "+listDays[0].ToString(CultureInfo.CurrentCulture)+")";
			}
			return "days after the release is made (blank: each rule set's own, "+string.Join(" or ",listDays.Select(x => x.ToString(CultureInfo.CurrentCulture)))+")";
		}
		#endregion One set per provider (SREL-3)
	}
}
