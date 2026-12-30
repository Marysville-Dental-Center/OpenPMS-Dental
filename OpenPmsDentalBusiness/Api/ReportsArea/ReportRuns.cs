// API-READS, piece RD-8 (docs/specs/api-reads.md, section 3.4; docs/port-notes/READS-REPORTS.md): the one way in which the program's reports are read through the OpenPMS API: asks runReport, waits for the
// run with getReportRun, fetches every page with listReportRunRows, and ends a run that nobody waits for any more with cancelReportRun.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ReportsArea {
	public enum ReportProgressStep {
		///<summary>Not begun: too many are under way. Ahead: how many are before it; -1 when that is not known.</summary>
		Waiting,
		///<summary>Done of Total portions; Total is 0 when that is not known.</summary>
		Reading,
		///<summary>The report is done: Done of Total rows are here.</summary>
		FetchingRows,
	}

	public sealed class ReportProgress {
		public ReportProgressStep Step { get; set; }
		public int Ahead { get; set; }=-1;
		public int Done { get; set; }
		public int Total { get; set; }

		public string GetText() {
			switch(Step) {
				case ReportProgressStep.Waiting:
					return Ahead>0 ? Lans.g("ReportProgress","Waiting for other reports to finish. Ahead of this one:")+" "+Ahead
						: Lans.g("ReportProgress","Waiting for other reports to finish...");
				case ReportProgressStep.FetchingRows:
					return Lans.g("ReportProgress","Fetching the rows...")+" "+Done.ToString("n0")+" "+Lans.g("ReportProgress","of")+" "+Total.ToString("n0");
				default:
					return Lans.g("ReportProgress","Running the report...");
			}
		}
	}

	///<summary>Runs reports, one after the other, on a thread that may wait: never the window's (ReportRunL shows the progress).</summary>
	public sealed class ReportRuns {
		public const string CODE_RUN_GONE="run_gone";
		public const string CODE_TOO_MANY_RUNS="too_many_runs";
		public const string CODE_TIMED_OUT="timed_out";
		public const string CODE_TOO_LARGE="too_large";
		///<summary>How long the service holds one question while the report runs. Short, so that the first answer, with the number that Cancel needs, and the progress come soon.</summary>
		private const int WAIT_SECONDS=2;
		///<summary>A run whose result went before all rows were here is made again, this many in all.</summary>
		private const int RUNS_MAX=3;
		private static readonly TimeSpan _timeSpanPause=TimeSpan.FromMilliseconds(250);

		#region Which reports
		///<summary>The reports that the program reads this way while ApiRouting has ApiArea.Reports on, by their names there: that of the menu (DisplayReport.InternalName) without OD, but for
		///_dictReportsOfEntries. Each is added with its window.</summary>
		public static IReadOnlyCollection<string> ReportsInThisBuild { get; }=new[] { "Payments","AgingAR","OutstandingInsClaims","ProductionIncome","ProviderPayroll","NetProductionDetail",
			"MonthlyProductionGoal","Adjustments","Writeoffs","ProductionByProcedure","Procedures","HiddenPaySplits","ProcOverpaid","IncompleteProcNotes","PatPortionUncollected","UnfinalizedInsPay",
			"RoutingSlips","Capitation","FinanceCharge","PPOWriteoffs","InsuranceOverpaid","PaymentPlans","ReceivablesBreakdown","UnearnedIncome","ClaimsNotSent","ProcsNotBilled","DynamicPayPlanOvercharged",
			"InsPendingSupplementals","InsuranceAging","InsurancePayPlansPastDue","CustomAging","PresentedTreatmentProd","TreatmentPresentationStats","BalanceSheet","ProfitLoss","GeneralLedger","ActivePatients",
			"Appointments","Birthdays","BrokenAppointments","InsurancePlans","NewPatients","Prescriptions","DiscountPlan","ProcedureCodes","ReferralAnalysis","TreatmentFinder","PatientsSharingEmail",
			"PatientNotes","RawPopulationData","RawScreeningData","DentalSealantMeasure","UdsPlus","PatientsRaw","ReferralsRaw","RecallsRaw","ConfirmationsRaw","EligibilityFile","EncounterFile",EhrPatientList.REPORT,
			"Graph.Adjustments","Graph.BrokenAdjustments","Graph.BrokenAppointments","Graph.BrokenProcs","Graph.InsurancePayments","Graph.CompletedProcs","Graph.NewPatients","Graph.PatientPayments","Graph.WriteOffs",
			"Graph.AccountsReceivable" };

		///<summary>The entries of the menu that open a report of another name: several may open the same one, each with its own choices.</summary>
		private static readonly Dictionary<string,string> _dictReportsOfEntries=new Dictionary<string,string>(StringComparer.Ordinal) {
			["Today"]="ProductionIncome",
			["Yesterday"]="ProductionIncome",
			["ThisMonth"]="ProductionIncome",
			["LastMonth"]="ProductionIncome",
			["ThisYear"]="ProductionIncome",
			["MoreOptions"]="ProductionIncome",
			["ProviderPayrollSummary"]="ProviderPayroll",
			["ProviderPayrollDetailed"]="ProviderPayroll",
			["NetProdDetailDaily"]="NetProductionDetail",
			["ProceduresIndividual"]="Procedures",
			["InsAging"]="InsuranceAging",
		};

		///<summary>Whether the report is read through the API. Asks nothing, so it is for the window's thread. report: with or without OD.</summary>
		public static bool IsByApi(string report) {
			return ReportsInThisBuild.Contains(GetName(report)) && ApiRouting.IsReadInThisBuild(ApiArea.Reports);
		}

		private static string GetName(string report) {
			string name=report.StartsWith("OD",StringComparison.Ordinal) ? report.Substring(2) : report;
			return _dictReportsOfEntries.GetValueOrDefault(name,name);
		}
		#endregion Which reports

		///<summary>Tests of the windows only, which have a database and no API: answers the question with the whole run, or throws the refusal.</summary>
		public static Func<string,ReportRunRequest,ReportRun>? FuncAnswerOverride { get; set; }

		///<summary>Waits this long, or until the token is cancelled. A test does not wait.</summary>
		public Action<TimeSpan,CancellationToken> ActionWait { get; set; }=(timeSpan,cancellationToken) => cancellationToken.WaitHandle.WaitOne(timeSpan);

		///<summary>The report with all its rows. Throws ApiException, whose Message is for the user, and OperationCanceledException once the token is cancelled: the run is ended at the service then.</summary>
		public ReportAnswer Run(string report,ReportRunRequest reportRunRequest,CancellationToken cancellationToken=default,Action<ReportProgress>? actionProgress=null) {
			if(FuncAnswerOverride!=null) {
				return new ReportAnswer(FuncAnswerOverride(report,reportRunRequest));
			}
			ApiRouting.IsReadRouted(ApiArea.Reports);//throws when the API cannot be used
			reportRunRequest.Wait=WAIT_SECONDS;
			for(int i=1;;i++) {
				try {
					return RunOnce(report,reportRunRequest,cancellationToken,actionProgress??(x => { }));
				}
				catch(ApiException ex) when(ex.Code==CODE_RUN_GONE && i<RUNS_MAX) {
					ApiLog.Write("The report "+report+" runs again: "+ex.ToLogLine());//with all rows from the new run: rows of two are never put together
				}
			}
		}

		private ReportAnswer RunOnce(string report,ReportRunRequest reportRunRequest,CancellationToken cancellationToken,Action<ReportProgress> actionProgress) {
			ReportRun reportRun=Start(report,reportRunRequest,cancellationToken,actionProgress);
			if(string.IsNullOrEmpty(reportRun.RunId)) {
				throw ReportAnswer.MakeInvalid("RunId");
			}
			string runId=reportRun.RunId;
			try {
				while(reportRun.State=="Queued" || reportRun.State=="Running") {
					actionProgress(reportRun.State=="Queued" ? new ReportProgress { Step=ReportProgressStep.Waiting,Ahead=reportRun.Ahead??-1 }
						: new ReportProgress { Step=ReportProgressStep.Reading,Done=reportRun.Done??0,Total=reportRun.Total??0 });
					Wait(_timeSpanPause,cancellationToken);
					reportRun=Send<ReportRun>(new ApiCall(ApiOperations.GetReportRun) { PathTexts=ToPath("RunId",runId),Query=ToQuery(("Wait",ToText(WAIT_SECONDS))) },cancellationToken);
				}
				CheckSucceeded(report,reportRun);
				FetchRows(runId,reportRun,cancellationToken,actionProgress);
			}
			catch(OperationCanceledException) {
				End(runId);
				throw;
			}
			return new ReportAnswer(reportRun);
		}

		///<summary>With too many of the user's under way, asks again until one of them has ended or the user cancels.</summary>
		private ReportRun Start(string report,ReportRunRequest reportRunRequest,CancellationToken cancellationToken,Action<ReportProgress> actionProgress) {
			actionProgress(new ReportProgress { Step=ReportProgressStep.Reading });
			while(true) {
				try {
					return Send<ReportRun>(new ApiCall(ApiOperations.RunReport) { PathTexts=ToPath("Report",report),Body=reportRunRequest },cancellationToken);
				}
				catch(ApiException ex) when(ex.Status==429 && ex.Code==CODE_TOO_MANY_RUNS) {
					actionProgress(new ReportProgress { Step=ReportProgressStep.Waiting });
					Wait(TimeSpan.FromSeconds(Math.Clamp(ex.RetryAfterSeconds??5,1,30)),cancellationToken);
				}
			}
		}

		///<summary>A Message for the user; nothing of the database is in it.</summary>
		private static void CheckSucceeded(string report,ReportRun reportRun) {
			switch(reportRun.State) {
				case "Succeeded":
					return;
				case "Cancelled"://by another window of the same user that had asked the same, and joined this run
					throw new ApiException(ApiOperations.GetReportRun.OperationId,404,CODE_RUN_GONE,"",Lans.g("ReportRuns","The report was cancelled. Please run it again."));
				case "Failed":
					string code=reportRun.Error?.Code??"";
					string message=Lans.g("ReportRuns","The report could not be made. Please try again; if it stays, tell your administrator:")+" "+report;
					if(code==CODE_TIMED_OUT) {
						message=Lans.g("ReportRuns","The report took too long and was stopped. Choose a shorter period, or fewer clinics or providers, and run it again.");
					}
					else if(code==CODE_TOO_LARGE) {
						message=Lans.g("ReportRuns","The report has too many rows")+(reportRun.Error?.RowCount==null ? "" : " ("+reportRun.Error.RowCount.Value.ToString("n0")+")")
							+". "+Lans.g("ReportRuns","Choose a shorter period, or fewer clinics or providers, and run it again.");
					}
					throw new ApiException(ApiOperations.RunReport.OperationId,200,code=="" ? "report_failed" : code,"",message);
				default:
					throw ReportAnswer.MakeInvalid("State");
			}
		}

		///<summary>Until every table is whole. A page that does not go on is an answer that cannot be used, not an endless question.</summary>
		private static void FetchRows(string runId,ReportRun reportRun,CancellationToken cancellationToken,Action<ReportProgress> actionProgress) {
			int total=reportRun.Tables.Sum(x => x.Count);
			foreach(ReportTable reportTable in reportRun.Tables) {
				int? next=reportTable.RowsNext;
				while(next!=null) {
					cancellationToken.ThrowIfCancellationRequested();
					actionProgress(new ReportProgress { Step=ReportProgressStep.FetchingRows,Done=reportRun.Tables.Sum(x => x.Rows.Count),Total=total });
					if(next!=reportTable.Rows.Count) {
						throw ReportAnswer.MakeInvalid("RowsNext of "+reportTable.Key);
					}
					ReportRows reportRows=Send<ReportRows>(new ApiCall(ApiOperations.ListReportRunRows) { PathTexts=ToPath("RunId",runId),
						Query=ToQuery(("Table",reportTable.Key),("After",ToText(next.Value))) },cancellationToken);
					if(reportRows.Table!=reportTable.Key || reportRows.Rows.Count==0) {
						throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListReportRunRows.OperationId,"the rows of "+reportTable.Key);
					}
					reportTable.Rows.AddRange(reportRows.Rows);
					next=reportRows.RowsNext;
				}
			}
		}

		///<summary>The user cancelled. In the background: nobody waits for it. Without an answer the service ends the run by itself, two minutes after the last question.</summary>
		private static void End(string runId) {
			System.Threading.Tasks.Task.Run(() => {
				try {
					SetupListCalls.GetSession().Send<ApiEmpty>(new ApiCall(ApiOperations.CancelReportRun) { PathTexts=ToPath("RunId",runId),Timeout=TimeSpan.FromSeconds(10) });
				}
				catch(ApiException ex) {
					ApiLog.Write("A cancelled report's run was not ended: "+ex.ToLogLine());
				}
			});
		}

		private void Wait(TimeSpan timeSpan,CancellationToken cancellationToken) {
			ActionWait(timeSpan,cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();
		}

		private static T Send<T>(ApiCall apiCall,CancellationToken cancellationToken) where T:class {
			apiCall.CancellationToken=cancellationToken;
			return SetupListCalls.GetSession().Send<T>(apiCall).Value??throw ApiRowValues.MakeInvalidAnswer(apiCall.Operation.OperationId,"the answer");
		}

		private static Dictionary<string,string> ToPath(string name,string value) {
			return new Dictionary<string,string> { { name,value } };
		}

		private static KeyValuePair<string,string>[] ToQuery(params (string name,string value)[] arrayQuery) {
			return arrayQuery.Select(x => new KeyValuePair<string,string>(x.name,x.value)).ToArray();
		}

		private static string ToText(int number) {
			return number.ToString(CultureInfo.InvariantCulture);
		}
	}
}
