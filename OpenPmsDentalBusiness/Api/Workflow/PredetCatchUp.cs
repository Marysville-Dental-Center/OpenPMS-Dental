// PREDET-CATCHUP (docs/specs/catch-up-program.md, section 4; owner, 2026-12-13: "At next sign-in (Recommended)", and "This release" for its API
// part): the deferred predeterminations a closed program left waiting, made and sent at the next sign-in on one computer at a time. The program
// reads every procedure due across patients from the OpenPMS API (listDueWorkflowPredeterminations, specification f29ce4c), groups them by patient
// and runs each patient once as the Treatment Plan module's per-patient catch-up does (PredetPreAuths.RunAndReport), under a lease in the program's
// settings table (forksetting, PredetCatchUpLease) taken with a compare-and-set on the database server's clock. Never twice: the lease, and the
// run's own guard (a preauthorization only for procedures not already in one). The log gets numbers and status codes, never patient data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>Why a read of the due predeterminations gave nothing to run, or Read when it gave the list.</summary>
	public enum PredetDueOutcome {
		///<summary>Every page was read (the list may be empty).</summary>
		Read,
		///<summary>The capabilities do not list listDueWorkflowPredeterminations, or are not known: nothing was asked; the per-patient catch-up remains.</summary>
		NotServed,
		///<summary>403: the signed-in user lacks the permission (Treatment Plan or Appointments module); the next sign-in by someone with it runs them.</summary>
		Forbidden,
		///<summary>The API is not answering (or no session could be opened).</summary>
		NotAnswering,
		///<summary>Another failure of the API's (logged with its status and code).</summary>
		Failed,
	}

	///<summary>The procedures due across patients (listDueWorkflowPredeterminations, every page), or why none were read.</summary>
	public sealed class PredetDueRead {
		public PredetDueOutcome Outcome { get; set; }
		public List<WorkflowPredeterminationDue> Items { get; set; }=new List<WorkflowPredeterminationDue>();
		///<summary>The DecidedBefore sent: the API's time (an answer's ServerDateTime) less the quiet time. Null when nothing was read.</summary>
		public DateTimeOffset? DecidedBefore { get; set; }
	}

	///<summary>The lease row's value: "{owner}|{expiry, UTC, round-trip format}"; blank or unreadable text is a free lease.</summary>
	public sealed class PredetCatchUpLeaseValue {
		public string Owner { get; set; }="";
		public DateTime ExpiresUtc { get; set; }

		public override string ToString() {
			return Owner+"|"+ExpiresUtc.ToString("o",CultureInfo.InvariantCulture);
		}

		///<summary>Null for blank or unreadable text, which counts as free.</summary>
		public static PredetCatchUpLeaseValue? Parse(string? text) {
			if(string.IsNullOrEmpty(text)) {
				return null;
			}
			int indexBar=text.LastIndexOf('|');
			if(indexBar<=0) {
				return null;
			}
			if(!DateTime.TryParse(text.Substring(indexBar+1),CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out DateTime dateTimeExpires)) {
				return null;
			}
			return new PredetCatchUpLeaseValue { Owner=text.Substring(0,indexBar),ExpiresUtc=dateTimeExpires.ToUniversalTime() };
		}

		///<summary>The value to write to take or renew the lease, or null when another owner holds one that has not expired. Owners compare exactly
		///(ordinal), so two programs on one terminal server never share a lease.</summary>
		public static PredetCatchUpLeaseValue? GetNext(string? textCurrent,string owner,DateTime dateTimeNowUtc,TimeSpan timeSpanDuration) {
			PredetCatchUpLeaseValue? predetCatchUpLeaseValue=Parse(textCurrent);
			if(predetCatchUpLeaseValue!=null && predetCatchUpLeaseValue.ExpiresUtc>dateTimeNowUtc
				&& !string.Equals(predetCatchUpLeaseValue.Owner,owner,StringComparison.Ordinal))
			{
				return null;
			}
			return new PredetCatchUpLeaseValue { Owner=owner,ExpiresUtc=dateTimeNowUtc.Add(timeSpanDuration) };
		}
	}

	///<summary>The one-computer-at-a-time lease of the catch-up: one row of forksetting (KEY), taken, renewed and released with a compare-and-set,
	///so of two computers signing in together one runs and the other skips. Its expiry frees it when the program holding it is killed.</summary>
	public sealed class PredetCatchUpLease {
		///<summary>The forksetting key of the lease row (not a setting: never in Setup, written only here, no security-log entry, no signal).</summary>
		public const string KEY="PredetCatchUpLease";
		///<summary>How long a lease holds without renewal. A technical bound, not a practice behaviour: it only frees the lease of a program that was
		///killed while it ran; the run renews it before each patient, so a long run keeps it.</summary>
		public static readonly TimeSpan Duration=TimeSpan.FromMinutes(10);
		private readonly Func<string?> _funcRead;
		private readonly Func<string?,string,bool> _funcCompareAndSet;
		private readonly Func<DateTime> _funcNowUtc;
		///<summary>Through the OpenPMS API, which keeps the same row; null on the database.</summary>
		private readonly Func<ApiSession>? _funcSession;
		private string? _valueHeld;

		///<summary>funcRead: the row's value, null when it has none. funcCompareAndSet(old, new): writes new only when the row still holds old (null:
		///only when it has no row) and says whether it wrote. funcNowUtc: the database server's clock, so workstation clocks do not matter. owner:
		///this process (GetOwner).</summary>
		public PredetCatchUpLease(Func<string?> funcRead,Func<string?,string,bool> funcCompareAndSet,Func<DateTime> funcNowUtc,string owner) {
			_funcRead=funcRead;
			_funcCompareAndSet=funcCompareAndSet;
			_funcNowUtc=funcNowUtc;
			Owner=owner;
		}

		private PredetCatchUpLease(Func<ApiSession> funcSession,string owner)
			:this(() => null,(valueOld,valueNew) => false,() => DateTime.MinValue,owner)
		{
			_funcSession=funcSession;
		}

		public string Owner { get; }

		public bool IsHeld {
			get {
				return _valueHeld!=null;
			}
		}

		///<summary>The lease on the database (ForkSettings.UpdateValueIfUnchanged, the server's clock through MiscData.GetNowDateTime).</summary>
		public static PredetCatchUpLease CreateForDatabase(string owner) {
			return new PredetCatchUpLease(() => ForkSettings.GetValue(KEY),(valueOld,valueNew) => ForkSettings.UpdateValueIfUnchanged(KEY,valueOld,valueNew),
				() => PracticeClock.ToApiOrByThisComputer(MiscData.GetNowDateTime())!.Value.UtcDateTime,owner);
		}

		///<summary>MA-ROUTE-2: the lease through the OpenPMS API (takeWorkflowPredeterminationCatchUp), which writes the same row in the same form by the database server's
		///clock: a computer with an earlier version, which writes it itself, is kept out, and keeps this one out. The session is the run's own (ApiConnection.OpenApart):
		///the lease is released also when the user signed out meanwhile.</summary>
		public static PredetCatchUpLease CreateForApi(Func<ApiSession> funcSession,string owner) {
			return new PredetCatchUpLease(funcSession,owner);
		}

		///<summary>An owner for this process: "{computer}/{process ID}/{random}", unique per process.</summary>
		public static string GetOwner(string computerName,int processId) {
			return computerName+"/"+processId.ToString(CultureInfo.InvariantCulture)+"/"+Guid.NewGuid().ToString("N");
		}

		///<summary>Takes the lease, or renews it when this owner holds it. False when another owner holds one that has not expired, or another
		///computer wrote the row in between.</summary>
		public bool TryTake() {
			if(_funcSession!=null) {
				return TryTakeThroughApi(_funcSession);
			}
			string? valueCurrent=_funcRead();
			PredetCatchUpLeaseValue? predetCatchUpLeaseValue=PredetCatchUpLeaseValue.GetNext(valueCurrent,Owner,_funcNowUtc(),Duration);
			if(predetCatchUpLeaseValue==null) {
				_valueHeld=null;
				return false;
			}
			string valueNew=predetCatchUpLeaseValue.ToString();
			if(!_funcCompareAndSet(valueCurrent,valueNew)) {
				_valueHeld=null;
				return false;
			}
			_valueHeld=valueNew;
			return true;
		}

		///<summary>False also when the API refuses or does not answer, which is logged: nothing runs without the lease.</summary>
		private bool TryTakeThroughApi(Func<ApiSession> funcSession) {
			_valueHeld=null;
			try {
				bool isTaken=funcSession().Send<WorkflowPredeterminationCatchUp>(new ApiCall(ApiOperations.TakeWorkflowPredeterminationCatchUp) { IsBackground=true,
					Body=new WorkflowPredeterminationCatchUpOwner { Owner=Owner } }).Value!.IsTaken;
				if(isTaken) {
					_valueHeld=Owner;
				}
				return isTaken;
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: the catch-up's lease could not be asked for: "+ex.ToLogLine());
				return false;
			}
		}

		///<summary>Frees the lease when this owner still holds it (the row is set blank); nothing when another took it after it expired.</summary>
		public void Release() {
			if(_valueHeld==null) {
				return;
			}
			if(_funcSession!=null) {
				_funcSession().Send<ApiEmpty>(new ApiCall(ApiOperations.ReleaseWorkflowPredeterminationCatchUp) { IsBackground=true,
					Body=new WorkflowPredeterminationCatchUpOwner { Owner=Owner } });
			}
			else {
				_funcCompareAndSet(_valueHeld,"");
			}
			_valueHeld=null;
		}
	}

	///<summary>What one catch-up did, for the log and the tests.</summary>
	public sealed class PredetCatchUpResult {
		///<summary>False when another computer held the lease (nothing was read).</summary>
		public bool IsLeaseTaken { get; set; }
		public PredetDueOutcome Outcome { get; set; }=PredetDueOutcome.NotServed;
		///<summary>The patients run, in order (each once).</summary>
		public List<long> ListPatNumsRun { get; }=new List<long>();
		///<summary>The patients whose run threw (logged with the number only); tried again at the next catch-up.</summary>
		public List<long> ListPatNumsFailed { get; }=new List<long>();
		///<summary>True when the run stopped early because the lease was lost (another computer took it after it expired).</summary>
		public bool IsLeaseLost { get; set; }
	}

	public static class PredetCatchUp {
		///<summary>The page size of the read (the specification allows up to 1000).</summary>
		public const int PAGE_SIZE=500;
		///<summary>The most pages one read follows: a bound against an answer that never ends (500,000 procedures).</summary>
		public const int PAGES_MAX=1000;

		///<summary>The patients of the due items, each once, in the order the API listed them (by PatNum).</summary>
		public static List<long> GroupByPatient(IEnumerable<WorkflowPredeterminationDue> listItems) {
			List<long> listPatNums=new List<long>();
			HashSet<long> hashSetPatNums=new HashSet<long>();
			foreach(WorkflowPredeterminationDue workflowPredeterminationDue in listItems) {
				if(workflowPredeterminationDue==null || workflowPredeterminationDue.PatNum<=0) {
					continue;
				}
				if(hashSetPatNums.Add(workflowPredeterminationDue.PatNum)) {
					listPatNums.Add(workflowPredeterminationDue.PatNum);
				}
			}
			return listPatNums;
		}

		///<summary>DecidedBefore: the API's time less the quiet time.</summary>
		public static DateTimeOffset GetDecidedBefore(DateTimeOffset dateTimeServer,int quietMinutes) {
			return dateTimeServer.AddMinutes(-quietMinutes);
		}

		///<summary>The catch-up (design section 4): takes the lease (another computer holding it: nothing), reads every due procedure (funcReadDue;
		///every page before any run), then runs each patient once (funcRunPatient: PredetPreAuths.RunAndReport in the program), renewing the lease
		///before each, and releases the lease. A patient whose run throws is logged with its number and tried again at the next catch-up. Stops
		///before the next patient when funcIsSignedIn says the user signed out. Never throws for the API's or a patient's failures; the lease is
		///released whatever happens.</summary>
		public static PredetCatchUpResult Run(PredetCatchUpLease predetCatchUpLease,Func<PredetDueRead> funcReadDue,Func<long,PredetRunResult> funcRunPatient,
			Action<string> actionLog,Func<bool>? funcIsSignedIn=null)
		{
			PredetCatchUpResult predetCatchUpResult=new PredetCatchUpResult();
			if(!predetCatchUpLease.TryTake()) {
				actionLog("PREDET: the catch-up at sign-in is running on another computer; skipped here.");
				return predetCatchUpResult;
			}
			predetCatchUpResult.IsLeaseTaken=true;
			try {
				PredetDueRead predetDueRead=funcReadDue();
				predetCatchUpResult.Outcome=predetDueRead.Outcome;
				if(predetDueRead.Outcome!=PredetDueOutcome.Read) {
					return predetCatchUpResult;
				}
				List<long> listPatNums=GroupByPatient(predetDueRead.Items);
				actionLog("PREDET: the catch-up at sign-in found "+predetDueRead.Items.Count.ToString(CultureInfo.InvariantCulture)+" procedure(s) of "
					+listPatNums.Count.ToString(CultureInfo.InvariantCulture)+" patient(s) due.");
				foreach(long patNum in listPatNums) {
					if(funcIsSignedIn!=null && !funcIsSignedIn()) {
						actionLog("PREDET: the catch-up stopped: the user signed out; the next sign-in runs the rest.");
						break;
					}
					if(!predetCatchUpLease.TryTake()) {
						predetCatchUpResult.IsLeaseLost=true;
						actionLog("PREDET: the catch-up stopped: its lease was taken by another computer.");
						break;
					}
					predetCatchUpResult.ListPatNumsRun.Add(patNum);
					try {
						PredetRunResult predetRunResult=funcRunPatient(patNum);
						actionLog("PREDET: the catch-up ran patient "+patNum.ToString(CultureInfo.InvariantCulture)+": "
							+predetRunResult.ListClaimNumsCreated.Count.ToString(CultureInfo.InvariantCulture)+" made, "
							+predetRunResult.ListClaimNumsSent.Count.ToString(CultureInfo.InvariantCulture)+" sent, "
							+predetRunResult.ListNotSent.Count.ToString(CultureInfo.InvariantCulture)+" reported not sent.");
					}
					catch(Exception ex) when(!(ex is OutOfMemoryException)) {
						//A database, clearinghouse or API failure of this patient: logged with the number and the type only; the next catch-up tries again.
						predetCatchUpResult.ListPatNumsFailed.Add(patNum);
						actionLog("PREDET: the catch-up could not run patient "+patNum.ToString(CultureInfo.InvariantCulture)+": "
							+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
					}
				}
			}
			finally {
				try {
					predetCatchUpLease.Release();
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					actionLog("PREDET: the catch-up's lease could not be released; it expires by itself: "+ex.GetType().Name);
				}
			}
			return predetCatchUpResult;
		}
	}
}
