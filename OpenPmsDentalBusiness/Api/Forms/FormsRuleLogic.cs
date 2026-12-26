// API-SET-2 (docs/specs/api-practice-settings.md, section 5): the forms due rules the OpenPMS API keeps (when each form is due), as Setup > Forms and Notes > eForms'
// Due Rules tab and Edit Due Rule show them. The logic the windows share, testable without a window: a rule to the rows of the edit window (a draft),
// the checks before sending, the draft to the JSON sent (createFormsRule, or updateFormsRule with only the fields changed and the ones cleared sent as
// null), the summary texts (the grid's "Due when" and "Ages", the Forms tab's "Due when" column), the order the Up and Down buttons give, the
// permission a save needs, and a refusal's message by the window's labels. The practice's records the window picks from are FormsRuleChoices.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Forms {
	///<summary>The specification's FormsTrigger values: what makes a form due.</summary>
	public static class FormsTriggers {
		public const string Patient="Patient";
		public const string Appointment="Appointment";
		public const string Treatment="Treatment";
		public const string DiscountPlan="DiscountPlan";
		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[] { Patient,Appointment,Treatment,DiscountPlan });

		///<summary>The trigger as the edit window's "Due for" list names it.</summary>
		public static string GetText(string trigger) {
			switch(trigger) {
				case Patient: return "Every patient";
				case Appointment: return "Appointments";
				case Treatment: return "Planned treatment";
				case DiscountPlan: return "Discount plan";
			}
			return trigger;
		}
	}

	///<summary>The specification's FormsFrequency values: how often a form is due again.</summary>
	public static class FormsFrequencies {
		public const string Once="Once";
		public const string EachVisit="EachVisit";
		public const string Interval="Interval";
		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[] { Once,EachVisit,Interval });

		///<summary>The frequency as the edit window's "How often" list names it.</summary>
		public static string GetText(string frequency) {
			switch(frequency) {
				case Once: return "Once";
				case EachVisit: return "Each visit";
				case Interval: return "Every so many days";
			}
			return frequency;
		}
	}

	///<summary>The rows of Edit Due Rule as typed: numbers as text (checked by FormsRuleLogic.Check), lists of record numbers, the choices made. Only the
	///rows of the chosen trigger are sent.</summary>
	public sealed class FormsRuleDraft {
		public long EFormDefNum;
		///<summary>0 for every clinic.</summary>
		public long ClinicNum;
		public string Trigger=FormsTriggers.Patient;
		public string Frequency=FormsFrequencies.Once;
		public string IntervalDaysText="";
		public string MinAgeText="";
		public string MaxAgeText="";
		///<summary>Appointment: due before every visit (true) or only before visits of AppointmentTypeNums.</summary>
		public bool IsEveryVisit=true;
		public List<long> AppointmentTypeNums=new List<long>();
		///<summary>Treatment: one range a line, From-To ("D2330-D2335"), or one code.</summary>
		public string CodeRangesText="";
		///<summary>DiscountPlan: any plan (true) or only DiscountPlanNums.</summary>
		public bool IsAnyPlan=true;
		public List<long> DiscountPlanNums=new List<long>();
		public List<long> ExcludeDiscountPlanNums=new List<long>();
		public DateOnly? JoinedSince;
		public string UndatedSubsAfterText="";
		public bool RequiredBeforeVisit=true;
		public bool StaffPresentOnly;
		///<summary>When signed, file a task.</summary>
		public bool HasTask;
		public long TaskListNum;
		///<summary>0 for no priority.</summary>
		public long PriorityDefNum;
		public string TaskText="";
		///<summary>The ReportableNames of the answers the task names.</summary>
		public List<string> IncludeFields=new List<string>();
	}

	///<summary>A form the rules may name: its eForm definition, its title, and the ReportableNames of its fields (what a task may name).</summary>
	public sealed class FormsRuleForm {
		public long EFormDefNum { get; }
		public string Description { get; }
		public IReadOnlyList<string> ReportableNames { get; }

		public FormsRuleForm(long eFormDefNum,string description,IEnumerable<string>? reportableNames=null) {
			EFormDefNum=eFormDefNum;
			Description=description;
			ReportableNames=(reportableNames??Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim())
				.Distinct(StringComparer.Ordinal).ToList().AsReadOnly();
		}
	}

	///<summary>The practice's records Edit Due Rule picks from and the grids name: forms, clinics (empty when clinics are off), appointment types,
	///discount plans, task lists, task priorities, and whether a code is a procedure code here. Read from the program's caches when the window opens;
	///fixed lists in the tests and the gallery.</summary>
	public sealed class FormsRuleChoices {
		public List<FormsRuleForm> Forms { get; set; }=new List<FormsRuleForm>();
		public List<ApiSettingChoice> Clinics { get; set; }=new List<ApiSettingChoice>();
		public List<ApiSettingChoice> AppointmentTypes { get; set; }=new List<ApiSettingChoice>();
		public List<ApiSettingChoice> DiscountPlans { get; set; }=new List<ApiSettingChoice>();
		public List<ApiSettingChoice> TaskLists { get; set; }=new List<ApiSettingChoice>();
		public List<ApiSettingChoice> Priorities { get; set; }=new List<ApiSettingChoice>();
		///<summary>Whether a code is a procedure code of this database; null: not checked here (the API checks it).</summary>
		public Func<string,bool>? FuncIsProcCode { get; set; }

		///<summary>Clinics are on: the rules have a clinic.</summary>
		public bool HasClinics {
			get {
				return Clinics.Count>0;
			}
		}

		///<summary>The program's records, from the caches of this database (discount plans from the database: they have no cache).</summary>
		public static FormsRuleChoices ForThisDatabase() {
			FormsRuleChoices formsRuleChoices=new FormsRuleChoices();
			ILookup<long,EFormFieldDef> lookupFields=EFormFieldDefs.GetDeepCopy().ToLookup(x => x.EFormDefNum);
			formsRuleChoices.Forms=EFormDefs.GetDeepCopy().Select(x => new FormsRuleForm(x.EFormDefNum,x.Description,
				lookupFields[x.EFormDefNum].OrderBy(y => y.ItemOrder).Select(y => y.ReportableName))).ToList();
			if(PrefC.HasClinicsEnabled) {
				formsRuleChoices.Clinics=OpenPmsDentalBusiness.Clinics.GetDeepCopy().Select(x => new ApiSettingChoice(x.ClinicNum,x.Abbr,x.IsHidden)).ToList();
			}
			formsRuleChoices.AppointmentTypes=OpenPmsDentalBusiness.AppointmentTypes.GetDeepCopy().Select(x => new ApiSettingChoice(x.AppointmentTypeNum,x.AppointmentTypeName,
				x.IsHidden)).ToList();
			formsRuleChoices.DiscountPlans=OpenPmsDentalBusiness.DiscountPlans.GetAll(includeHidden:true)
				.OrderBy(x => x.Description,StringComparer.CurrentCultureIgnoreCase).Select(x => new ApiSettingChoice(x.DiscountPlanNum,x.Description,x.IsHidden))
				.ToList();
			formsRuleChoices.TaskLists=OpenPmsDentalBusiness.TaskLists.GetAll().OrderBy(x => x.Descript,StringComparer.CurrentCultureIgnoreCase)
				.Select(x => new ApiSettingChoice(x.TaskListNum,x.Descript,x.TaskListStatus==TaskListStatusEnum.Archived)).ToList();
			formsRuleChoices.Priorities=Defs.GetDefsForCategory(DefCat.TaskPriorities).Select(x => new ApiSettingChoice(x.DefNum,x.ItemName,x.IsHidden)).ToList();
			formsRuleChoices.FuncIsProcCode=ProcedureCodes.IsValidCode;
			return formsRuleChoices;
		}

		public FormsRuleForm? GetForm(long eFormDefNum) {
			return Forms.FirstOrDefault(x => x.EFormDefNum==eFormDefNum);
		}

		///<summary>A form's title: the rule's own (the API's Description), else this computer's, else "eForm 12".</summary>
		public string GetFormName(long eFormDefNum,string? description=null) {
			if(!string.IsNullOrWhiteSpace(description)) {
				return description!;
			}
			return GetForm(eFormDefNum)?.Description??"eForm "+eFormDefNum.ToString(CultureInfo.CurrentCulture);
		}

		///<summary>A record's name in a list ("(hidden)" after a hidden one), else the kind's word and its number.</summary>
		public static string GetName(List<ApiSettingChoice> listChoices,long num,string kindText) {
			ApiSettingChoice? apiSettingChoice=listChoices.FirstOrDefault(x => x.Num==num);
			return apiSettingChoice?.ToString()??kindText+" "+num.ToString(CultureInfo.CurrentCulture);
		}
	}

	///<summary>What a draft becomes once checked: the numbers and code ranges it holds.</summary>
	internal sealed class FormsRuleParsed {
		public int? IntervalDays;
		public int? MinAge;
		public int? MaxAge;
		public List<FormsCodeRange> CodeRanges=new List<FormsCodeRange>();
		public long? UndatedSubsAfter;
	}

	public static class FormsRuleLogic {
		public const int MaxAge=150;
		public const int MaxIntervalDays=3650;
		public const int MaxCodeRanges=100;
		public const int MaxCodeLength=15;
		public const int MaxTaskText=1000;
		public const int MaxIncludeFields=20;
		///<summary>The most names a summary lists before "and 3 more".</summary>
		public const int MaxNamesInSummary=3;

		#region Rule and draft
		///<summary>A new rule's rows: the form given, every patient, once, required before the visit (the API's defaults).</summary>
		public static FormsRuleDraft NewDraft(long eFormDefNum) {
			return new FormsRuleDraft { EFormDefNum=eFormDefNum };
		}

		///<summary>A rule's rows as the edit window shows them.</summary>
		public static FormsRuleDraft FromRule(FormsRule formsRule) {
			FormsRuleDraft formsRuleDraft=new FormsRuleDraft();
			formsRuleDraft.EFormDefNum=formsRule.EFormDefNum;
			formsRuleDraft.ClinicNum=formsRule.ClinicNum??0;
			formsRuleDraft.Trigger=formsRule.Trigger;
			formsRuleDraft.Frequency=formsRule.Frequency;
			formsRuleDraft.IntervalDaysText=ToText(formsRule.IntervalDays);
			formsRuleDraft.MinAgeText=ToText(formsRule.MinAge);
			formsRuleDraft.MaxAgeText=ToText(formsRule.MaxAge);
			formsRuleDraft.IsEveryVisit=formsRule.AppointmentTypeNums==null;
			formsRuleDraft.AppointmentTypeNums=(formsRule.AppointmentTypeNums??new List<long>()).Distinct().ToList();
			formsRuleDraft.CodeRangesText=FormatCodeRanges(formsRule.CodeRanges);
			formsRuleDraft.IsAnyPlan=formsRule.DiscountPlanNums==null;
			formsRuleDraft.DiscountPlanNums=(formsRule.DiscountPlanNums??new List<long>()).Distinct().ToList();
			formsRuleDraft.ExcludeDiscountPlanNums=(formsRule.ExcludeDiscountPlanNums??new List<long>()).Distinct().ToList();
			formsRuleDraft.JoinedSince=formsRule.JoinedSince;
			formsRuleDraft.UndatedSubsAfterText=formsRule.UndatedSubsAfter==null ? "" : formsRule.UndatedSubsAfter.Value.ToString(CultureInfo.InvariantCulture);
			formsRuleDraft.RequiredBeforeVisit=formsRule.RequiredBeforeVisit??true;
			formsRuleDraft.StaffPresentOnly=formsRule.StaffPresentOnly??false;
			formsRuleDraft.HasTask=formsRule.OnSigned!=null;
			if(formsRule.OnSigned!=null) {
				formsRuleDraft.TaskListNum=formsRule.OnSigned.TaskListNum??0;
				formsRuleDraft.PriorityDefNum=formsRule.OnSigned.PriorityDefNum??0;
				formsRuleDraft.TaskText=formsRule.OnSigned.Text??"";
				formsRuleDraft.IncludeFields=(formsRule.OnSigned.IncludeFields??new List<string>()).ToList();
			}
			return formsRuleDraft;
		}

		private static string ToText(int? value) {
			return value==null ? "" : value.Value.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>Code ranges one a line: "D2330-D2335", or one code when From and To are the same.</summary>
		public static string FormatCodeRanges(List<FormsCodeRange>? listCodeRanges) {
			return string.Join("\r\n",(listCodeRanges??new List<FormsCodeRange>()).Select(FormatCodeRange));
		}

		private static string FormatCodeRange(FormsCodeRange formsCodeRange) {
			if(formsCodeRange.From==formsCodeRange.To) {
				return formsCodeRange.From;
			}
			//A code with a hyphen of its own is written with "to", so it reads back the same.
			string separator=formsCodeRange.From.Contains('-') || formsCodeRange.To.Contains('-') ? " to " : "-";
			return formsCodeRange.From+separator+formsCodeRange.To;
		}

		///<summary>Reads code ranges, one a line: "From-To", "From to To", or one code (From and To the same). Blank lines are skipped. problem: "" or
		///why not, in staff words.</summary>
		public static List<FormsCodeRange> ParseCodeRanges(string text,Func<string,bool>? funcIsProcCode,out string problem) {
			problem="";
			List<FormsCodeRange> listCodeRanges=new List<FormsCodeRange>();
			string[] arrayLines=(text??"").Replace("\r\n","\n").Split('\n');
			foreach(string lineRaw in arrayLines) {
				string line=lineRaw.Trim();
				if(line=="") {
					continue;
				}
				string from;
				string to;
				int indexTo=line.IndexOf(" to ",StringComparison.OrdinalIgnoreCase);
				if(indexTo>0) {
					from=line.Substring(0,indexTo).Trim();
					to=line.Substring(indexTo+4).Trim();
				}
				else if(line.Count(x => x=='-')==1) {
					from=line.Substring(0,line.IndexOf('-')).Trim();
					to=line.Substring(line.IndexOf('-')+1).Trim();
				}
				else if(!line.Contains('-')) {
					from=line;
					to=line;
				}
				else {
					problem="Procedure codes: write \""+Cut(line)+"\" as From-To, or From to To.";
					return listCodeRanges;
				}
				if(from=="" || to=="") {
					problem="Procedure codes: \""+Cut(line)+"\" needs a code on each side.";
					return listCodeRanges;
				}
				if(from.Length>MaxCodeLength || to.Length>MaxCodeLength || from.Any(char.IsWhiteSpace) || to.Any(char.IsWhiteSpace)) {
					problem="Procedure codes: \""+Cut(line)+"\" is not a code or a range of codes.";
					return listCodeRanges;
				}
				if(from.Length!=to.Length) {
					problem="Procedure codes: in "+from+"-"+to+" both codes must have the same length.";
					return listCodeRanges;
				}
				if(string.CompareOrdinal(from,to)>0) {
					problem="Procedure codes: "+from+"-"+to+" runs backwards; put the lower code first.";
					return listCodeRanges;
				}
				foreach(string code in new[] { from,to }.Distinct(StringComparer.Ordinal)) {
					if(funcIsProcCode!=null && !funcIsProcCode(code)) {
						problem="Procedure codes: "+code+" is not a procedure code here.";
						return listCodeRanges;
					}
				}
				listCodeRanges.Add(new FormsCodeRange { From=from,To=to });
				if(listCodeRanges.Count>MaxCodeRanges) {
					problem="Procedure codes: at most "+MaxCodeRanges+" ranges.";
					return listCodeRanges;
				}
			}
			return listCodeRanges;
		}

		private static string Cut(string text) {
			return text.Length<=40 ? text : text.Substring(0,40)+"...";
		}
		#endregion Rule and draft

		#region Checks
		///<summary>"" when the draft can be sent, else the first problem in staff words (by the window's labels).</summary>
		public static string Check(FormsRuleDraft formsRuleDraft,FormsRuleChoices formsRuleChoices) {
			Parse(formsRuleDraft,formsRuleChoices,out string problem);
			return problem;
		}

		internal static FormsRuleParsed Parse(FormsRuleDraft formsRuleDraft,FormsRuleChoices formsRuleChoices,out string problem) {
			FormsRuleParsed formsRuleParsed=new FormsRuleParsed();
			problem="";
			if(formsRuleDraft.EFormDefNum<=0) {
				problem="Form: choose the form this rule makes due.";
				return formsRuleParsed;
			}
			if(!FormsTriggers.All.Contains(formsRuleDraft.Trigger)) {
				problem="Due for: choose what makes the form due.";
				return formsRuleParsed;
			}
			if(!FormsFrequencies.All.Contains(formsRuleDraft.Frequency)) {
				problem="How often: choose how often the form is due.";
				return formsRuleParsed;
			}
			if(formsRuleDraft.Frequency==FormsFrequencies.Interval) {
				if(!TryParseWhole(formsRuleDraft.IntervalDaysText,0,MaxIntervalDays,out int? intervalDays) || intervalDays==null) {
					problem="How often: type the number of days, 0 to "+MaxIntervalDays+".";
					return formsRuleParsed;
				}
				formsRuleParsed.IntervalDays=intervalDays;
			}
			if(!TryParseWhole(formsRuleDraft.MinAgeText,0,MaxAge,out formsRuleParsed.MinAge)
				|| !TryParseWhole(formsRuleDraft.MaxAgeText,0,MaxAge,out formsRuleParsed.MaxAge))
			{
				problem="Ages: type whole years, 0 to "+MaxAge+", or leave a box blank for no bound.";
				return formsRuleParsed;
			}
			if(formsRuleParsed.MinAge!=null && formsRuleParsed.MaxAge!=null && formsRuleParsed.MinAge>formsRuleParsed.MaxAge) {
				problem="Ages: the first age is above the second.";
				return formsRuleParsed;
			}
			switch(formsRuleDraft.Trigger) {
				case FormsTriggers.Appointment:
					if(!formsRuleDraft.IsEveryVisit && formsRuleDraft.AppointmentTypeNums.Count==0) {
						problem="Due for: check at least one appointment type, or choose every visit.";
						return formsRuleParsed;
					}
					break;
				case FormsTriggers.Treatment:
					formsRuleParsed.CodeRanges=ParseCodeRanges(formsRuleDraft.CodeRangesText,formsRuleChoices.FuncIsProcCode,out problem);
					if(problem!="") {
						return formsRuleParsed;
					}
					if(formsRuleParsed.CodeRanges.Count==0) {
						problem="Procedure codes: type at least one code or range.";
						return formsRuleParsed;
					}
					break;
				case FormsTriggers.DiscountPlan:
					if(!formsRuleDraft.IsAnyPlan && formsRuleDraft.DiscountPlanNums.Count==0) {
						problem="Due for: check at least one discount plan, or choose any plan.";
						return formsRuleParsed;
					}
					if(!formsRuleDraft.IsAnyPlan) {
						long discountPlanNumBoth=formsRuleDraft.DiscountPlanNums.Intersect(formsRuleDraft.ExcludeDiscountPlanNums).FirstOrDefault();
						if(discountPlanNumBoth!=0) {
							problem="Never ask members of: "+FormsRuleChoices.GetName(formsRuleChoices.DiscountPlans,discountPlanNumBoth,"Discount plan")
								+" is also a plan the form is due for.";
							return formsRuleParsed;
						}
					}
					string undated=(formsRuleDraft.UndatedSubsAfterText??"").Trim();
					if(undated!="") {
						if(!long.TryParse(undated,NumberStyles.None,CultureInfo.InvariantCulture,out long undatedSubsAfter)) {
							problem="Undated after: type a membership number, or leave it blank.";
							return formsRuleParsed;
						}
						if(formsRuleDraft.JoinedSince==null) {
							problem="Undated after: only with a date in Joined on or after.";
							return formsRuleParsed;
						}
						formsRuleParsed.UndatedSubsAfter=undatedSubsAfter;
					}
					break;
			}
			if(formsRuleDraft.HasTask) {
				if(formsRuleDraft.TaskListNum<=0) {
					problem="When signed: choose the task list the task goes to.";
					return formsRuleParsed;
				}
				if((formsRuleDraft.TaskText??"").Length>MaxTaskText) {
					problem="When signed: the task's text is longer than "+MaxTaskText+" characters.";
					return formsRuleParsed;
				}
				if(formsRuleDraft.IncludeFields.Count>MaxIncludeFields) {
					problem="When signed: the task names at most "+MaxIncludeFields+" answers.";
					return formsRuleParsed;
				}
			}
			return formsRuleParsed;
		}

		///<summary>A whole number from min to max; blank is null (no bound). False for anything else.</summary>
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

		///<summary>"" when the user may save due rules, else which permission is missing.</summary>
		public static string GetMissingPermission(Func<EnumPermType,bool> funcIsAuthorized) {
			if(funcIsAuthorized(EnumPermType.PatientServicesSetup)) {
				return "";
			}
			return "Saving due rules needs the permission "+GroupPermissions.GetDesc(EnumPermType.PatientServicesSetup)+".";
		}

		///<summary>A refused save (409, 422, 403) as the window says it: the API's message, and each field it names by the window's label.</summary>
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

		///<summary>The window's label for a field the API names ("CodeRanges[1].To" is "Procedure codes").</summary>
		public static string GetFieldLabel(string field) {
			string name=field.Split('.','[')[0];
			switch(name) {
				case "EFormDefNum": return "Form";
				case "ClinicNum": return "Clinic";
				case "Trigger": return "Due for";
				case "Frequency":
				case "IntervalDays": return "How often";
				case "MinAge":
				case "MaxAge": return "Ages";
				case "AppointmentTypeNums": return "Appointment types";
				case "CodeRanges": return "Procedure codes";
				case "DiscountPlanNums": return "Discount plans";
				case "ExcludeDiscountPlanNums": return "Never ask members of";
				case "JoinedSince": return "Joined on or after";
				case "UndatedSubsAfter": return "Undated after";
				case "RequiredBeforeVisit": return "Required before the visit";
				case "StaffPresentOnly": return "Only with staff present";
				case "OnSigned": return "When signed";
				case "ItemOrder": return "Order";
			}
			return field;
		}
		#endregion Checks

		#region The JSON sent
		///<summary>createFormsRule's body: the rows of the draft's trigger only, at itemOrder. Throws ArgumentException when Check finds a problem.</summary>
		public static FormsRuleCreate ToCreate(FormsRuleDraft formsRuleDraft,FormsRuleChoices formsRuleChoices,int itemOrder) {
			FormsRuleParsed formsRuleParsed=Parse(formsRuleDraft,formsRuleChoices,out string problem);
			if(problem!="") {
				throw new ArgumentException(problem,nameof(formsRuleDraft));
			}
			FormsRuleCreate formsRuleCreate=new FormsRuleCreate {
				EFormDefNum=formsRuleDraft.EFormDefNum,
				Trigger=formsRuleDraft.Trigger,
				Frequency=formsRuleDraft.Frequency,
				IntervalDays=formsRuleParsed.IntervalDays,
				MinAge=formsRuleParsed.MinAge,
				MaxAge=formsRuleParsed.MaxAge,
				ClinicNum=formsRuleDraft.ClinicNum>0 ? formsRuleDraft.ClinicNum : (long?)null,
				RequiredBeforeVisit=formsRuleDraft.RequiredBeforeVisit,
				StaffPresentOnly=formsRuleDraft.StaffPresentOnly,
				OnSigned=ToOnSigned(formsRuleDraft),
				ItemOrder=itemOrder,
			};
			switch(formsRuleDraft.Trigger) {
				case FormsTriggers.Appointment:
					formsRuleCreate.AppointmentTypeNums=GetAppointmentTypeNums(formsRuleDraft);
					break;
				case FormsTriggers.Treatment:
					formsRuleCreate.CodeRanges=formsRuleParsed.CodeRanges;
					break;
				case FormsTriggers.DiscountPlan:
					formsRuleCreate.DiscountPlanNums=GetDiscountPlanNums(formsRuleDraft);
					formsRuleCreate.ExcludeDiscountPlanNums=formsRuleDraft.ExcludeDiscountPlanNums.Distinct().OrderBy(x => x).ToList();
					formsRuleCreate.JoinedSince=formsRuleDraft.JoinedSince;
					formsRuleCreate.UndatedSubsAfter=formsRuleParsed.UndatedSubsAfter;
					break;
			}
			return formsRuleCreate;
		}

		///<summary>updateFormsRule's body: only the fields the draft changes from formsRule as read (the form and the trigger cannot change: the
		///specification's FormsRuleUpdate has neither). A field cleared is named in listNullFields, to be sent as null. Null when nothing changed. Throws
		///ArgumentException when Check finds a problem, or when the draft names another form or trigger.</summary>
		public static FormsRuleUpdate? ToUpdate(FormsRuleDraft formsRuleDraft,FormsRuleChoices formsRuleChoices,FormsRule formsRule,
			out List<string> listNullFields)
		{
			listNullFields=new List<string>();
			FormsRuleParsed formsRuleParsed=Parse(formsRuleDraft,formsRuleChoices,out string problem);
			if(problem!="") {
				throw new ArgumentException(problem,nameof(formsRuleDraft));
			}
			if(formsRuleDraft.EFormDefNum!=formsRule.EFormDefNum || formsRuleDraft.Trigger!=formsRule.Trigger) {
				throw new ArgumentException("A saved rule's form and trigger cannot change.",nameof(formsRuleDraft));
			}
			FormsRuleUpdate formsRuleUpdate=new FormsRuleUpdate();
			bool isChanged=false;
			if(formsRuleDraft.Frequency!=formsRule.Frequency) {
				formsRuleUpdate.Frequency=formsRuleDraft.Frequency;
				isChanged=true;
			}
			isChanged|=SetNullable(formsRuleParsed.IntervalDays,formsRule.IntervalDays,x => formsRuleUpdate.IntervalDays=x,"IntervalDays",listNullFields);
			isChanged|=SetNullable(formsRuleParsed.MinAge,formsRule.MinAge,x => formsRuleUpdate.MinAge=x,"MinAge",listNullFields);
			isChanged|=SetNullable(formsRuleParsed.MaxAge,formsRule.MaxAge,x => formsRuleUpdate.MaxAge=x,"MaxAge",listNullFields);
			long? clinicNumOld=formsRule.ClinicNum>0 ? formsRule.ClinicNum : null;
			isChanged|=SetNullable(formsRuleDraft.ClinicNum>0 ? formsRuleDraft.ClinicNum : (long?)null,clinicNumOld,x => formsRuleUpdate.ClinicNum=x,"ClinicNum",
				listNullFields);
			switch(formsRule.Trigger) {
				case FormsTriggers.Appointment: {
					List<long>? listNew=GetAppointmentTypeNums(formsRuleDraft);
					if(!IsSameSet(listNew,formsRule.AppointmentTypeNums)) {
						if(listNew==null) {
							listNullFields.Add("AppointmentTypeNums");
						}
						else {
							formsRuleUpdate.AppointmentTypeNums=listNew;
						}
						isChanged=true;
					}
					break;
				}
				case FormsTriggers.Treatment: {
					List<FormsCodeRange> listOld=formsRule.CodeRanges??new List<FormsCodeRange>();
					if(!formsRuleParsed.CodeRanges.Select(x => x.From+"\n"+x.To).SequenceEqual(listOld.Select(x => x.From+"\n"+x.To))) {
						formsRuleUpdate.CodeRanges=formsRuleParsed.CodeRanges;
						isChanged=true;
					}
					break;
				}
				case FormsTriggers.DiscountPlan: {
					List<long>? listNew=GetDiscountPlanNums(formsRuleDraft);
					if(!IsSameSet(listNew,formsRule.DiscountPlanNums)) {
						if(listNew==null) {
							listNullFields.Add("DiscountPlanNums");
						}
						else {
							formsRuleUpdate.DiscountPlanNums=listNew;
						}
						isChanged=true;
					}
					List<long> listExclude=formsRuleDraft.ExcludeDiscountPlanNums.Distinct().OrderBy(x => x).ToList();
					if(!IsSameSet(listExclude,formsRule.ExcludeDiscountPlanNums??new List<long>())) {
						formsRuleUpdate.ExcludeDiscountPlanNums=listExclude;
						isChanged=true;
					}
					isChanged|=SetNullable(formsRuleDraft.JoinedSince,formsRule.JoinedSince,x => formsRuleUpdate.JoinedSince=x,"JoinedSince",listNullFields);
					isChanged|=SetNullable(formsRuleParsed.UndatedSubsAfter,formsRule.UndatedSubsAfter,x => formsRuleUpdate.UndatedSubsAfter=x,"UndatedSubsAfter",
						listNullFields);
					break;
				}
			}
			if(formsRule.RequiredBeforeVisit!=formsRuleDraft.RequiredBeforeVisit) {
				formsRuleUpdate.RequiredBeforeVisit=formsRuleDraft.RequiredBeforeVisit;
				isChanged=true;
			}
			if(formsRule.StaffPresentOnly!=formsRuleDraft.StaffPresentOnly) {
				formsRuleUpdate.StaffPresentOnly=formsRuleDraft.StaffPresentOnly;
				isChanged=true;
			}
			FormsOnSigned? formsOnSignedNew=ToOnSigned(formsRuleDraft);
			if(!IsSameOnSigned(formsOnSignedNew,formsRule.OnSigned)) {
				if(formsOnSignedNew==null) {
					listNullFields.Add("OnSigned");
				}
				else {
					formsRuleUpdate.OnSigned=formsOnSignedNew;
				}
				isChanged=true;
			}
			return isChanged ? formsRuleUpdate : null;
		}

		///<summary>Sets a nullable field when it changed: the new value, or its name in listNullFields when cleared. Returns whether it changed.</summary>
		private static bool SetNullable<T>(T? valueNew,T? valueOld,Action<T?> actionSet,string name,List<string> listNullFields) where T:struct {
			if(Nullable.Equals(valueNew,valueOld)) {
				return false;
			}
			if(valueNew==null) {
				listNullFields.Add(name);
			}
			else {
				actionSet(valueNew);
			}
			return true;
		}

		private static bool IsSameSet(List<long>? listA,List<long>? listB) {
			if(listA==null || listB==null) {
				return listA==null && listB==null;
			}
			return new HashSet<long>(listA).SetEquals(listB);
		}

		private static bool IsSameOnSigned(FormsOnSigned? formsOnSignedA,FormsOnSigned? formsOnSignedB) {
			if(formsOnSignedA==null || formsOnSignedB==null) {
				return formsOnSignedA==null && formsOnSignedB==null;
			}
			return formsOnSignedA.TaskListNum==formsOnSignedB.TaskListNum
				&& (formsOnSignedA.PriorityDefNum??0)==(formsOnSignedB.PriorityDefNum??0)
				&& (formsOnSignedA.Text??"")==(formsOnSignedB.Text??"")
				&& (formsOnSignedA.IncludeFields??new List<string>()).SequenceEqual(formsOnSignedB.IncludeFields??new List<string>(),StringComparer.Ordinal);
		}

		private static List<long>? GetAppointmentTypeNums(FormsRuleDraft formsRuleDraft) {
			return formsRuleDraft.IsEveryVisit ? null : formsRuleDraft.AppointmentTypeNums.Distinct().OrderBy(x => x).ToList();
		}

		private static List<long>? GetDiscountPlanNums(FormsRuleDraft formsRuleDraft) {
			return formsRuleDraft.IsAnyPlan ? null : formsRuleDraft.DiscountPlanNums.Distinct().OrderBy(x => x).ToList();
		}

		private static FormsOnSigned? ToOnSigned(FormsRuleDraft formsRuleDraft) {
			if(!formsRuleDraft.HasTask) {
				return null;
			}
			return new FormsOnSigned {
				TaskListNum=formsRuleDraft.TaskListNum,
				PriorityDefNum=formsRuleDraft.PriorityDefNum>0 ? formsRuleDraft.PriorityDefNum : (long?)null,
				Text=(formsRuleDraft.TaskText??"").Trim(),
				IncludeFields=formsRuleDraft.IncludeFields.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToList(),
			};
		}
		#endregion The JSON sent

		#region Texts
		///<summary>The rules in the API's order: by ItemOrder (a rule without one last), then by number.</summary>
		public static List<FormsRule> Sort(IEnumerable<FormsRule> listRules) {
			return listRules.OrderBy(x => x.ItemOrder??int.MaxValue).ThenBy(x => x.RuleNum).ToList();
		}

		///<summary>When the rule makes its form due: the trigger and how often ("Before visits of Cleaning, each visit"; "Every patient, once").</summary>
		public static string GetWhenText(FormsRule formsRule,FormsRuleChoices formsRuleChoices) {
			return GetTriggerSummary(formsRule,formsRuleChoices)+", "+GetFrequencySummary(formsRule);
		}

		private static string GetTriggerSummary(FormsRule formsRule,FormsRuleChoices formsRuleChoices) {
			switch(formsRule.Trigger) {
				case FormsTriggers.Patient:
					return "Every patient";
				case FormsTriggers.Appointment:
					if(formsRule.AppointmentTypeNums==null) {
						return "Before every visit";
					}
					return "Before visits of "+JoinNames(formsRule.AppointmentTypeNums.Select(x => FormsRuleChoices.GetName(formsRuleChoices.AppointmentTypes,x,
						"Appointment type")));
				case FormsTriggers.Treatment:
					return "Planned treatment "+JoinNames((formsRule.CodeRanges??new List<FormsCodeRange>()).Select(FormatCodeRange));
				case FormsTriggers.DiscountPlan:
					string plans=formsRule.DiscountPlanNums==null ? "Joining any discount plan"
						: "Joining "+JoinNames(formsRule.DiscountPlanNums.Select(x => FormsRuleChoices.GetName(formsRuleChoices.DiscountPlans,x,"Discount plan")));
					if(formsRule.JoinedSince!=null) {
						plans+=" on or after "+formsRule.JoinedSince.Value.ToString("d",CultureInfo.CurrentCulture);
					}
					return plans;
			}
			return formsRule.Trigger;
		}

		private static string GetFrequencySummary(FormsRule formsRule) {
			switch(formsRule.Frequency) {
				case FormsFrequencies.Once:
					return "once";
				case FormsFrequencies.EachVisit:
					return "each visit";
				case FormsFrequencies.Interval:
					int days=formsRule.IntervalDays??0;
					if(days<=0) {
						return "once";
					}
					return days==1 ? "every day" : "every "+days.ToString(CultureInfo.CurrentCulture)+" days";
			}
			return formsRule.Frequency;
		}

		///<summary>Names in a sentence: at most MaxNamesInSummary, then "and 2 more".</summary>
		private static string JoinNames(IEnumerable<string> names) {
			List<string> listNames=names.ToList();
			if(listNames.Count<=MaxNamesInSummary) {
				return string.Join(", ",listNames);
			}
			return string.Join(", ",listNames.Take(MaxNamesInSummary))+" and "+(listNames.Count-MaxNamesInSummary).ToString(CultureInfo.CurrentCulture)+" more";
		}

		///<summary>The ages a rule applies to: "Any", "18 and older", "up to 17", "6 to 17", or "17".</summary>
		public static string GetAgesText(int? minAge,int? maxAge) {
			if(minAge==null && maxAge==null) {
				return "Any";
			}
			if(maxAge==null) {
				return minAge!.Value.ToString(CultureInfo.CurrentCulture)+" and older";
			}
			if(minAge==null) {
				return "up to "+maxAge.Value.ToString(CultureInfo.CurrentCulture);
			}
			if(minAge==maxAge) {
				return minAge.Value.ToString(CultureInfo.CurrentCulture);
			}
			return minAge.Value.ToString(CultureInfo.CurrentCulture)+" to "+maxAge.Value.ToString(CultureInfo.CurrentCulture);
		}

		///<summary>The clinic a rule applies to: "All" for every clinic.</summary>
		public static string GetClinicText(long? clinicNum,FormsRuleChoices formsRuleChoices) {
			if(clinicNum==null || clinicNum<=0) {
				return "All";
			}
			return FormsRuleChoices.GetName(formsRuleChoices.Clinics,clinicNum.Value,"Clinic");
		}

		///<summary>The Forms tab's "Due when" of one form: each of its rules in order ("Every patient, once, ages 18 and older; Before every visit, each
		///visit"); "" when it has none.</summary>
		public static string GetDueWhenOfForm(IEnumerable<FormsRule> listRules,long eFormDefNum,FormsRuleChoices formsRuleChoices) {
			List<string> listTexts=new List<string>();
			foreach(FormsRule formsRule in Sort(listRules.Where(x => x.EFormDefNum==eFormDefNum))) {
				string text=GetWhenText(formsRule,formsRuleChoices);
				if(formsRule.MinAge!=null || formsRule.MaxAge!=null) {
					text+=", ages "+GetAgesText(formsRule.MinAge,formsRule.MaxAge);
				}
				listTexts.Add(text);
			}
			return string.Join("; ",listTexts);
		}
		#endregion Texts

		#region Order
		///<summary>The ItemOrder a new rule gets: after the last.</summary>
		public static int GetItemOrderNew(IEnumerable<FormsRule> listRules) {
			List<FormsRule> list=listRules.ToList();
			if(list.Count==0) {
				return 0;
			}
			return Math.Max(list.Max(x => x.ItemOrder??0),list.Count-1)+1;
		}

		///<summary>What Up (isUp) or Down on the rule at index of listRulesSorted (in Sort's order) changes: the rules and their new ItemOrder. Two
		///neighbours with orders of their own trade them; otherwise (an order missing or shared) every rule is numbered by its place, and only those whose
		///number changes are listed. Empty at either end.</summary>
		public static List<KeyValuePair<long,int>> GetOrderChanges(List<FormsRule> listRulesSorted,int index,bool isUp) {
			List<KeyValuePair<long,int>> listChanges=new List<KeyValuePair<long,int>>();
			int indexOther=isUp ? index-1 : index+1;
			if(index<0 || index>=listRulesSorted.Count || indexOther<0 || indexOther>=listRulesSorted.Count) {
				return listChanges;
			}
			FormsRule formsRule=listRulesSorted[index];
			FormsRule formsRuleOther=listRulesSorted[indexOther];
			bool isEveryOrderOwn=listRulesSorted.All(x => x.ItemOrder!=null) && listRulesSorted.Select(x => x.ItemOrder).Distinct().Count()==listRulesSorted.Count;
			if(isEveryOrderOwn) {
				listChanges.Add(new KeyValuePair<long,int>(formsRule.RuleNum,formsRuleOther.ItemOrder!.Value));
				listChanges.Add(new KeyValuePair<long,int>(formsRuleOther.RuleNum,formsRule.ItemOrder!.Value));
				return listChanges;
			}
			List<FormsRule> listMoved=listRulesSorted.ToList();
			listMoved[index]=formsRuleOther;
			listMoved[indexOther]=formsRule;
			for(int i=0;i<listMoved.Count;i++) {
				if(listMoved[i].ItemOrder!=i) {
					listChanges.Add(new KeyValuePair<long,int>(listMoved[i].RuleNum,i));
				}
			}
			return listChanges;
		}
		#endregion Order
	}
}
