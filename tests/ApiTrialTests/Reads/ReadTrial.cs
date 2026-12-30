// READS-G10 (docs/port-notes/READS-G10.md; docs/specs/api-reads.md, section 10): one read of the program that the OpenPMS API can answer, as the trial compares it: what it is called with, taken from the data,
// and what of the direct answer the user is shown. README.md, "Add a read", says how a line is added.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Reads {
	///<summary>One call with its arguments. A list among them is copied for each call: some of the program's methods add to it.</summary>
	public sealed class ReadCase {
		///<summary>What it asks for, by numbers and dates. It tells the case apart from the read's others.</summary>
		public string Name { get; }
		public Func<object?> Direct { get; }
		///<summary>The same method for a read of the program: ApiRouting.IsReadRouted decides within it.</summary>
		public Func<object?> Routed { get; }
		public ReadRules Rules { get; set; }=new ReadRules();
		///<summary>With ReadTrial.IsReread: the second reading is not marked either, so it is a second opening with a line of its own.</summary>
		public bool IsOpenedTwice { get; set; }

		public ReadCase(string name,Func<object?> direct,Func<object?>? routed=null) {
			Name=name;
			Direct=direct;
			Routed=routed??direct;
		}
	}

	///<summary>What a read's arguments are taken from: the database, by the program's own way, as the user who is signed in.</summary>
	public sealed class ReadData {
		public Userod User { get; }
		///<summary>The moment that both ways take for now.</summary>
		public DateTime Now { get; }

		public ReadData(Userod userod,DateTime now) {
			User=userod;
			Now=now;
		}

		///<summary>The first column of each row.</summary>
		public List<long> GetNums(string command) {
			using DataTable table=new DataConnection().GetTable(command);
			return table.Rows.Cast<DataRow>().Select(x => Convert.ToInt64(x[0],CultureInfo.InvariantCulture)).ToList();
		}

		public List<DateTime> GetDates(string command) {
			using DataTable table=new DataConnection().GetTable(command);
			return table.Rows.Cast<DataRow>().Select(x => Convert.ToDateTime(x[0],CultureInfo.InvariantCulture)).ToList();
		}

		///<summary>The clinics whose data the program lets this user open: 0 is "all of them", which a user limited to some has not.</summary>
		public List<long> GetClinicNums() {
			if(!PrefC.HasClinicsEnabled) {
				return new List<long> { 0 };
			}
			List<long> listClinicNums=Clinics.GetForUserod(User).Select(x => x.ClinicNum).ToList();
			return User.ClinicIsRestricted ? listClinicNums : listClinicNums.Prepend(0).ToList();
		}
	}

	///<summary>A read's result by the program's own way, before it is compared: AsShown makes of it what the window shows this user.</summary>
	public sealed class ReadShown {
		public ReadResult Result { get; }
		public ReadCase Case { get; }
		public Userod User { get; }

		public ReadShown(ReadResult readResult,ReadCase readCase,Userod userod) {
			Result=readResult;
			Case=readCase;
			User=userod;
		}
	}

	public sealed class ReadTrial {
		///<summary>Unique. Also the word by which a run is limited to it.</summary>
		public string Name { get; }
		///<summary>The methods of the program with a routed line (ApiRouting.IsReadRouted) that it goes through: "Class.Method". tests/ProjectFileTests looks for these words in this folder. Empty for
		///a read that has no such line yet: then Routed says how the API is asked.</summary>
		public string[] Covers { get; set; }=Array.Empty<string>();
		///<summary>The permissions of the window that shows it, any one of which is enough, as the specification has them for the operations; empty for whoever is signed in. The API must refuse a user
		///without them, and nobody else.</summary>
		public EnumPermType[] Rights { get; set; }=Array.Empty<EnumPermType>();
		///<summary>The operations it asks, for the test that holds Rights against the specification.</summary>
		public ApiOperation[] Operations { get; set; }=Array.Empty<ApiOperation>();
		///<summary>With its arguments taken from the data. None at all is a fault: then nothing was compared.</summary>
		public Func<ReadData,IEnumerable<ReadCase>> Cases { get; set; }=x => Array.Empty<ReadCase>();
		public Action<ReadShown>? AsShown { get; set; }
		///<summary>The lines of the Audit Trail that opening it writes, by design: one for each patient or report within 30 minutes (docs/specs/api-reads.md, section 4). Anything else that is written while
		///it is read is a fault.</summary>
		public EnumPermType[] Writes { get; set; }=Array.Empty<EnumPermType>();
		///<summary>Each asking writes its line, also the same one again within the 30 minutes: a masked number that somebody asks to see.</summary>
		public bool IsLineEachTime { get; set; }
		///<summary>A report: the program writes a line each time its window is opened from the menu, the service one for all runs of the same user within an hour, whatever is chosen (the specification's runReport,
		///"The audit trail").</summary>
		public bool IsLineEachHour { get; set; }
		///<summary>Reads with the same one share that line: the four forms of Unearned Income are one report. "": the read's own.</summary>
		public string NameOfLine { get; set; }="";
		///<summary>A raw report: the program logs each run of its query, the service the report ("... report run.") as all others (READS-REPORTS, group 4).</summary>
		public bool IsRawReport { get; set; }

		///<summary>What a time alone is wanted of (ListReads): both ways are measured and have to answer, and nothing is compared.</summary>
		public bool IsOnlyTimed { get; set; }

		///<summary>Each opening writes its line, and a second reading that the client marks as a reread writes none (the specification's parameter Openpms-Background): it is asked again so. With IsLineEachTime.
		///</summary>
		public bool IsReread { get; set; }

		///<summary>The time of the first reading, when the lists in memory are empty; else that of a second one, right after the first.</summary>
		public bool IsMeasuredCold { get; set; }

		public ReadTrial(string name) {
			Name=name;
		}

		///<summary>What the window asks of the user beside a permission, as the specification has it for the operations: to be a provider, say. The API must refuse whoever is not.</summary>
		public Func<bool>? IsForUser { get; set; }

		///<summary>For something of today: some rights (DepositSlips) are refused without a day, and a user whose rights are limited in days has them today.</summary>
		public bool IsAllowed() {
			return (IsForUser==null || IsForUser()) && (Rights.Length==0 || Rights.Any(x => Security.IsAuthorized(x,DateTime.Today,true)));
		}
	}

	///<summary>Every read of the trial.</summary>
	///<summary>The reads by the project that compares them with themselves and with the stand-in, so that the projects can run at the same time and take about as long.</summary>
	public enum ReadGroup {
		///<summary>ApiTrialReadsTests: the windows and the lists, all that is no report.</summary>
		Windows,
		///<summary>ApiTrialReportsTests: the reports of the groups 1 and 2 of docs/port-notes/READS-REPORTS.md, and Referred Procedure Tracking.</summary>
		Reports,
		///<summary>ApiTrialReportListsTests: those of the groups 3 to 5, monthly, lists, raw, accounting and the graphs.</summary>
		ReportLists,
	}

	public static class ReadLists {
		private static readonly Lazy<ReadTrial[]> _lazyAll=new Lazy<ReadTrial[]>(() => ScheduleReads.Get().Concat(FamilyReads.Get()).Concat(PlainReads.Get()).Concat(PatientEditTrialReads.Get()).Concat(ChartReads.Get()).Concat(ClinicalReads.Get()).Concat(SearchReads.Get()).Concat(AuditReads.Get()).Concat(TaskAreaReads.Get()).Concat(AppointmentWindowReads.Get()).Concat(AccountReads.Get()).Concat(PatientListReads.Get()).Concat(WindowReads.Get()).Concat(OpeningReads.Get()).Concat(LedgerRestReads.Get()).Concat(SupplyAreaReads.Get()).Concat(AccountingAreaReads.Get()).Concat(TimeClockAreaReads.Get()).Concat(EhrReads.Get()).Concat(OrthoReads.Get()).Concat(ListReads.Get()).Concat(ReportReads.Get()).Concat(InsuranceReads.Get()).Concat(ProgramLinkReads.Get()).Concat(InsPlanEditReads.Get()).Concat(SetupReads.Get()).Concat(ImagesReads.Get()).Concat(FormTrialReads.Get()).Concat(TreatPlanReads.Get()).Concat(ClaimWindowReads.Get()).Concat(ClaimListReadTrials.Get()).Concat(ClaimPartReads.Get()).Concat(EraReadTrials.Get()).Concat(EraWindowReads.Get()).Concat(InsPlanListReads.Get()).Concat(CoverageReads.Get()).Concat(VerifyListReads.Get()).Concat(TransworldReads.Get()).Concat(InsPaymentReads.Get()).Concat(AccountPaymentReads.Get()).Concat(PayPlanTrialReads.Get()).Concat(PaymentTrialReads.Get()).Concat(LetterReads.Get()).Concat(AppointmentListsRestReads.Get()).Concat(RestReads.Get()).ToArray());

		public static IReadOnlyList<ReadTrial> All => _lazyAll.Value;

		///<summary>Each read is in exactly one group: what no list of reports has is of the windows.</summary>
		public static List<ReadTrial> Get(ReadGroup readGroup) {
			HashSet<string> hashSetReports=ReportReads.Get().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
			HashSet<string> hashSetReportLists=ReportReads.GetGroups3To5().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
			return All.Where(x => readGroup==(hashSetReportLists.Contains(x.Name) ? ReadGroup.ReportLists : hashSetReports.Contains(x.Name) ? ReadGroup.Reports : ReadGroup.Windows)).ToList();
		}

		public static ReadTrial Find(string name) {
			return All.Single(x => x.Name==name);
		}

		///<summary>Whether the name has one of the words, separated by ";;", and none of those after "!": "!Report, " is every read but the reports. "": every name.</summary>
		public static bool IsAskedFor(string name,string words) {
			bool Has(string word) => name.Contains(word,StringComparison.OrdinalIgnoreCase);
			ILookup<bool,string> lookupWords=words.Split(";;",StringSplitOptions.RemoveEmptyEntries).ToLookup(x => x.StartsWith('!'));
			return !lookupWords[true].Any(x => Has(x.Substring(1))) && (!lookupWords[false].Any() || lookupWords[false].Any(Has));
		}

		///<summary>Those of listReadTrials whose name has one of the parts, which | separates; all when there is no part. A part that no read at all has is most likely a slip, so it is an error.</summary>
		public static List<ReadTrial> Choose(IEnumerable<ReadTrial> listReadTrials,string? parts) {
			string[] arrayParts=(parts??"").Split('|').Select(x => x.Trim()).Where(x => x!="").ToArray();
			List<string> listNowhere=arrayParts.Where(x => !All.Any(y => y.Name.Contains(x,StringComparison.OrdinalIgnoreCase))).ToList();
			if(listNowhere.Count>0) {
				throw new ArgumentException("No read has this in its name: "+string.Join(", ",listNowhere)+".");
			}
			return listReadTrials.Where(x => arrayParts.Length==0 || arrayParts.Any(y => x.Name.Contains(y,StringComparison.OrdinalIgnoreCase))).ToList();
		}
	}
}
