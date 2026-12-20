// PAYER-FREQ (docs/specs/payer-history-frequencies.md, section 1.6): the Appointments module's marks for a visit the payer's limits affect, as
// logic with no window. One listWorkflowFrequencyChecks read per view (DateFrom and DateTo, at most 31 days a read, every page), kept by AptNum;
// the mark of each appointment ("$" the patient owes for a line over its limit, "?" not read or a line to check by hand, none otherwise), its
// bubble line and what a double-click on it opens. A failed read leaves no marks and is logged once with its code. Shown only while the API
// lists the operation (feature PayerHistory on /workflow/jobs) and the user has TPModule and AppointmentsModule. Names are never logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>What a double-click on the mark opens: the Treatment Plan module on the patient ("$", as OpenTreatPlan) or Edit Appointment ("?").
	///</summary>
	public enum PayerHistoryMarkOpen {
		None,
		TreatPlan,
		ApptEdit,
	}

	///<summary>The checks of one view, by AptNum; IsFailed: the read failed and the view shows no marks.</summary>
	public sealed class PayerHistoryView {
		public static readonly PayerHistoryView Empty=new PayerHistoryView(new Dictionary<long,WorkflowFrequencyCheck>(),false);
		public IReadOnlyDictionary<long,WorkflowFrequencyCheck> ByAptNum { get; }
		public bool IsFailed { get; }

		public PayerHistoryView(IReadOnlyDictionary<long,WorkflowFrequencyCheck> byAptNum,bool isFailed) {
			ByAptNum=byAptNum;
			IsFailed=isFailed;
		}

		public WorkflowFrequencyCheck? Get(long aptNum) {
			return ByAptNum.TryGetValue(aptNum,out WorkflowFrequencyCheck? workflowFrequencyCheck) ? workflowFrequencyCheck : null;
		}
	}

	public sealed class PayerHistoryMarks {
		public const string MarkOwes="$";
		public const string MarkCheck="?";
		public const string HowCheck="Check";
		///<summary>The longest span one read asks for (the operation's limit).</summary>
		public const int MaxDaysPerRead=31;
		public const int PageLimit=200;
		public const int MaxPages=50;
		public const string TextOwes="Payer history: patient owes {0}";
		public const string TextUnread="Payer history: not read, check the payer's site";
		public const string TextCheck="Payer history: check by hand ({0})";
		public const string TextMore="and {0} more";

		private readonly Func<ApiSession> _funcSession;
		private readonly Action<string> _actionLog;
		private string _codeLastLogged="";

		///<summary>funcSession: ApiConnection.GetSession in the program. actionLog: ApiLog.Write unless a test gives its own.</summary>
		public PayerHistoryMarks(Func<ApiSession> funcSession,Action<string>? actionLog=null) {
			_funcSession=funcSession;
			_actionLog=actionLog??ApiLog.Write;
		}

		#region Capabilities and permission
		///<summary>The marks need the feature and listWorkflowFrequencyChecks, at a supported version.</summary>
		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsFeatureServed(systemCapabilities,PayerHistoryClient.ResourcePath,PayerHistoryClient.Feature)
				&& ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.ListWorkflowFrequencyChecks.OperationId });
		}

		///<summary>IsServed for this computer from what the session read; sends nothing, never throws. PayerHistoryClient.FuncIsServedOverride
		///decides it in tests and the gallery.</summary>
		public static bool IsServedKept() {
			if(PayerHistoryClient.FuncIsServedOverride!=null) {
				return PayerHistoryClient.FuncIsServedOverride();
			}
			if(ApiConnection.GetAddress()==null) {
				return false;
			}
			return IsServed(ApiConnection.GetCapabilities());
		}

		///<summary>Whether the module shows marks: the API lists the operation and the user has both of its permissions.</summary>
		public static bool IsShown(bool isServed,bool hasTreatPlanModule,bool hasAppointmentsModule) {
			return isServed && hasTreatPlanModule && hasAppointmentsModule;
		}
		#endregion Capabilities and permission

		#region The mark, the bubble, the double-click
		///<summary>"$": read (now or at booking) and the patient owes for a line over its limit; "?": not read, or a line to check by hand; "" for
		///waiting, missed, nothing owed or not listed. Owing wins over a line to check (the money is known).</summary>
		public static string GetMark(WorkflowFrequencyCheck? workflowFrequencyCheck) {
			if(workflowFrequencyCheck==null) {
				return "";
			}
			string state=workflowFrequencyCheck.State??"";
			bool isRead=state==PayerHistoryClient.StateRead || state==PayerHistoryClient.StateReadEarlier;
			if(isRead && workflowFrequencyCheck.PatientOwes>0) {
				return MarkOwes;
			}
			if(state==PayerHistoryClient.StateUnread || GetLines(workflowFrequencyCheck).Any(x => x.How==HowCheck)) {
				return MarkCheck;
			}
			return "";
		}

		public static PayerHistoryMarkOpen GetOpen(string mark) {
			if(mark==MarkOwes) {
				return PayerHistoryMarkOpen.TreatPlan;
			}
			if(mark==MarkCheck) {
				return PayerHistoryMarkOpen.ApptEdit;
			}
			return PayerHistoryMarkOpen.None;
		}

		private static List<WorkflowFrequencyLine> GetLines(WorkflowFrequencyCheck workflowFrequencyCheck) {
			return (workflowFrequencyCheck.Lines??new List<WorkflowFrequencyLine>()).Where(x => x!=null).ToList();
		}

		///<summary>The bubble's one line for the mark, "" for none: "Payer history: patient owes $508.00 (D1110 over limit: 2 per year, last
		///6/15/2026)", the first line over its limit and "and 2 more" for the rest; "Payer history: not read, check the payer's site"; "Payer
		///history: check by hand (D0274: the payer names no tooth)". The code, the limit and the latest service from the item's lines.</summary>
		public static string GetBubbleLine(WorkflowFrequencyCheck? workflowFrequencyCheck,CultureInfo cultureInfo,Func<string,string>? translate=null) {
			translate??=(x => x);
			string mark=GetMark(workflowFrequencyCheck);
			if(mark=="" || workflowFrequencyCheck==null) {
				return "";
			}
			List<WorkflowFrequencyLine> listLines=GetLines(workflowFrequencyCheck);
			if(mark==MarkOwes) {
				string text=string.Format(cultureInfo,translate(TextOwes),Math.Max(0m,workflowFrequencyCheck.PatientOwes).ToString("C",cultureInfo));
				List<WorkflowFrequencyLine> listOver=listLines.Where(x => x.Over && x.How!=HowCheck && x.How!="None").ToList();
				if(listOver.Count==0) {
					return text;
				}
				return text+" ("+GetOverText(listOver[0],cultureInfo,translate)+GetMoreText(listOver.Count-1,cultureInfo,translate)+")";
			}
			if(workflowFrequencyCheck.State==PayerHistoryClient.StateUnread) {
				return translate(TextUnread);
			}
			List<WorkflowFrequencyLine> listCheck=listLines.Where(x => x.How==HowCheck).ToList();
			string textCheck=listCheck[0].ProcCode+": "+GetCheckReasonText(listCheck[0].CheckReason,translate)+GetMoreText(listCheck.Count-1,cultureInfo,translate);
			return string.Format(cultureInfo,translate(TextCheck),textCheck);
		}

		private static string GetMoreText(int countMore,CultureInfo cultureInfo,Func<string,string> translate) {
			return countMore<=0 ? "" : ", "+string.Format(cultureInfo,translate(TextMore),countMore);
		}

		///<summary>"D1110: Frequency limit 2 per year, last 06/15/2026, per the payer", the API's Reason as it wrote it (the same words as the
		///estimate's remark, the Treatment Plan row's reason and the patient-owes alert; spec b94ae07); from an API without it, "D1110 over
		///limit: 2 per year, last 6/15/2026" (the limit or the last service left out when the payer gave none).</summary>
		public static string GetOverText(WorkflowFrequencyLine workflowFrequencyLine,CultureInfo cultureInfo,Func<string,string>? translate=null) {
			translate??=(x => x);
			string reason=ApiTransport.CleanText(workflowFrequencyLine.Reason??"",200).Trim();
			if(reason!="") {
				return workflowFrequencyLine.ProcCode+": "+reason;
			}
			string text=workflowFrequencyLine.ProcCode+" "+translate("over limit");
			string limit=GetLimitText(workflowFrequencyLine.Limit,cultureInfo,translate);
			if(limit!="") {
				text+=": "+limit;
			}
			List<WorkflowFrequencyService> listServices=(workflowFrequencyLine.Services??new List<WorkflowFrequencyService>()).Where(x => x!=null).ToList();
			if(listServices.Count>0) {
				DateOnly dateLast=listServices.Max(x => x.Date);
				text+=(limit!="" ? ", " : ": ")+translate("last")+" "+dateLast.ToString("d",cultureInfo);
			}
			return text;
		}

		///<summary>The payer's limit in words: "2 per year", "1 per 5 years per tooth", "2 per benefit year", "1 per lifetime"; "" for none.</summary>
		public static string GetLimitText(WorkflowFrequencyLimit? workflowFrequencyLimit,CultureInfo cultureInfo,Func<string,string>? translate=null) {
			translate??=(x => x);
			if(workflowFrequencyLimit==null) {
				return "";
			}
			int periods=Math.Max(1,workflowFrequencyLimit.Periods);
			string count=workflowFrequencyLimit.Quantity.ToString(cultureInfo);
			string period;
			switch(workflowFrequencyLimit.Period) {
				case "Years":
					period=periods==1 ? translate("per year") : string.Format(cultureInfo,translate("per {0} years"),periods);
					break;
				case "Months":
					period=periods==1 ? translate("per month") : string.Format(cultureInfo,translate("per {0} months"),periods);
					break;
				case "Days":
					period=periods==1 ? translate("per day") : string.Format(cultureInfo,translate("per {0} days"),periods);
					break;
				case "ServiceYear":
					period=translate("per benefit year");
					break;
				case "CalendarYear":
					period=translate("per calendar year");
					break;
				case "Last12Months":
					period=translate("in the last 12 months");
					break;
				case "Lifetime":
					period=translate("per lifetime");
					break;
				default:
					period="";
					break;
			}
			string text=count+(period=="" ? "" : " "+period);
			switch(workflowFrequencyLimit.Per) {
				case "Tooth":
					return text+" "+translate("per tooth");
				case "Quadrant":
					return text+" "+translate("per quadrant");
				case "Arch":
					return text+" "+translate("per arch");
				default:
					return text;
			}
		}

		public static string GetCheckReasonText(string? checkReason,Func<string,string>? translate=null) {
			translate??=(x => x);
			switch(checkReason) {
				case "NoTooth":
					return translate("the payer names no tooth");
				case "NoQuadrant":
					return translate("the payer names no quadrant");
				case "NotHeld":
					return translate("a limit Open PMS cannot hold");
				case "NotCovered":
					return translate("the payer's limit is not covered");
				default:
					return translate("the payer's limit could not be shown");
			}
		}
		#endregion The mark, the bubble, the double-click

		#region The read
		///<summary>The view's days in reads of at most MaxDaysPerRead days: (first day, last day) each.</summary>
		public static List<(DateTime DateFrom,DateTime DateTo)> GetSpans(DateTime dateStart,DateTime dateEnd) {
			List<(DateTime,DateTime)> listSpans=new List<(DateTime,DateTime)>();
			DateTime dateFrom=dateStart.Date;
			DateTime dateLast=dateEnd.Date<dateFrom ? dateFrom : dateEnd.Date;
			while(dateFrom<=dateLast) {
				DateTime dateTo=dateFrom.AddDays(MaxDaysPerRead-1);
				if(dateTo>dateLast) {
					dateTo=dateLast;
				}
				listSpans.Add((dateFrom,dateTo));
				dateFrom=dateTo.AddDays(1);
			}
			return listSpans;
		}

		///<summary>The view's checks: one read for each span of at most 31 days, every page (Offset and Limit while Next is given). A failure gives a
		///view with no marks (IsFailed), logged once with its code (again only after a read that succeeds or another code). Never throws for the
		///API's failures.</summary>
		public PayerHistoryView ReadView(DateTime dateStart,DateTime dateEnd) {
			Dictionary<long,WorkflowFrequencyCheck> dictByAptNum=new Dictionary<long,WorkflowFrequencyCheck>();
			try {
				foreach((DateTime DateFrom,DateTime DateTo) span in GetSpans(dateStart,dateEnd)) {
					int offset=0;
					for(int page=0;page<MaxPages;page++) {
						List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
							new KeyValuePair<string,string>("DateFrom",span.DateFrom.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),
							new KeyValuePair<string,string>("DateTo",span.DateTo.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),
							new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)),
							new KeyValuePair<string,string>("Limit",PageLimit.ToString(CultureInfo.InvariantCulture)),
						};
						WorkflowFrequencyCheckList? workflowFrequencyCheckList=_funcSession().Send<WorkflowFrequencyCheckList>(
							new ApiCall(ApiOperations.ListWorkflowFrequencyChecks) { Query=listQuery }).Value;
						List<WorkflowFrequencyCheck> listItems=(workflowFrequencyCheckList?.Items??new List<WorkflowFrequencyCheck>()).Where(x => x!=null).ToList();
						foreach(WorkflowFrequencyCheck workflowFrequencyCheck in listItems) {
							dictByAptNum[workflowFrequencyCheck.AptNum]=workflowFrequencyCheck;
						}
						if(string.IsNullOrEmpty(workflowFrequencyCheckList?.Next) || listItems.Count==0) {
							break;
						}
						offset+=listItems.Count;
					}
				}
			}
			catch(ApiException ex) {
				string code=ex.Code??"";
				if(code!=_codeLastLogged || code=="") {
					_actionLog("PAYER-FREQ: the Appointments module's payer history could not be read: "+ex.ToLogLine());
				}
				_codeLastLogged=code;
				return new PayerHistoryView(new Dictionary<long,WorkflowFrequencyCheck>(),true);
			}
			_codeLastLogged="";
			return new PayerHistoryView(dictByAptNum,false);
		}
		#endregion The read
	}
}
