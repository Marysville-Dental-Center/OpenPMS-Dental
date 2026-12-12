// SP-RECALL (docs/specs/scheduled-processes-api.md, section 3): Recall Sync for all patients is the OpenPMS API's RecallSync job. The Recall Types
// window starts a run (synchAllRecalls) and follows it (getRecallSynchProgress) every RecallSynchFollower.IntervalDefault; this is that logic, kept
// out of the window so it is tested without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	///<summary>What the Recall Types window does with a run of Recall Sync: start it, follow it, and say where it is.</summary>
	public static class RecallSynchFollower {
		///<summary>How often the window asks for the run's progress while it runs.</summary>
		public static readonly TimeSpan IntervalDefault=TimeSpan.FromMilliseconds(1500);
		///<summary>Reads that may fail in a row (the API restarting, a moment without the network) before following stops with the last failure.
		///</summary>
		public const int ReadFailuresAllowed=3;
		public const string StateNone="None";
		public const string StateQueued="Queued";
		public const string StateRunning="Running";
		public const string StateSucceeded="Succeeded";
		public const string StatePartlySucceeded="PartlySucceeded";
		public const string StateFailed="Failed";
		public const string StateCancelled="Cancelled";
		///<summary>The window's text when no run is being followed (Open Dental's words).</summary>
		public const string TextIdle="Forces a resynchronization of recall for all patients.";
		public const string TextPaused="Recall Sync is off in Workflow Setup: turn it on there, then try again.";
		///<summary>The Recall Types window's line when the API cannot be used now or does not serve the recalls area; the API's reason is shown once
		///in a message (too long for the line).</summary>
		public const string TextUnavailable="Recall Sync and recall changes need the OpenPMS API, which cannot be used now.";

		///<summary>True while the run has not ended (queued or running).</summary>
		public static bool IsActive(RecallSynchProgress? progress) {
			return progress!=null && (progress.State==StateQueued || progress.State==StateRunning);
		}

		///<summary>The line the window shows for the run, in the user's culture (counts only; never a patient).</summary>
		public static string GetText(RecallSynchProgress? progress) {
			if(progress==null) {
				return TextIdle;
			}
			string added=Count(progress.RecallsAdded);
			string changed=Count(progress.RecallsChanged);
			switch(progress.State) {
				case StateQueued:
					return "Recall Sync is starting in the OpenPMS API...";
				case StateRunning:
					if(progress.PatientsTotal<=0) {
						return "Recall Sync is running in the OpenPMS API...";
					}
					return "Recall Sync: "+Count(progress.PatientsDone)+" of "+Count(progress.PatientsTotal)+" patients ("+GetPercent(progress)+"), "
						+added+" recalls added, "+changed+" changed.";
				case StateSucceeded:
					return "Recall Sync done: "+Count(progress.PatientsTotal)+" patients, "+added+" recalls added, "+changed+" changed.";
				case StatePartlySucceeded:
					return "Recall Sync done; "+Count(progress.PatientsFailed)+" patients failed (see Workflow Setup); "+added+" recalls added, "
						+changed+" changed.";
				case StateFailed:
					return "Recall Sync failed (see Workflow Setup); "+added+" recalls added, "+changed+" changed before it stopped.";
				case StateCancelled:
					return "Recall Sync was stopped; "+added+" recalls added, "+changed+" changed before it stopped.";
				default://None, or a state this program does not know
					return TextIdle;
			}
		}

		///<summary>Whole percent of the patients done, 0 to 100, rounded down (never 100% before the end). Whole numbers only, so no fractional
		///number is formatted.</summary>
		public static string GetPercent(RecallSynchProgress progress) {
			long percent=0;
			if(progress.PatientsTotal>0) {
				percent=Math.Min(100L,Math.Max(0L,(long)progress.PatientsDone*100L/progress.PatientsTotal));
			}
			return percent.ToString(CultureInfo.CurrentCulture)+"%";
		}

		private static string Count(int count) {
			return count.ToString("N0",CultureInfo.CurrentCulture);
		}

		///<summary>What to do when starting a run was refused: Follow when a run is already going (409 run_in_progress, from this or another
		///computer), Paused when the job is turned off (409 job_disabled), otherwise Refused (show the exception's message).</summary>
		public static EnumRecallSynchStartRefusal GetStartRefusal(ApiException apiException) {
			if(apiException.Status==409 && apiException.Code=="run_in_progress") {
				return EnumRecallSynchStartRefusal.Follow;
			}
			if(apiException.Status==409 && apiException.Code=="job_disabled") {
				return EnumRecallSynchStartRefusal.Paused;
			}
			return EnumRecallSynchStartRefusal.Refused;
		}

		///<summary>Starts a run, or finds the one already running. Returns the run's progress, or null when the job is paused (the caller shows
		///TextPaused). Throws ApiException for any other refusal. Blocks: call it off the UI thread.</summary>
		public static RecallSynchProgress? Start(Func<RecallSynchProgress> funcStart,Func<RecallSynchProgress> funcRead) {
			try {
				return funcStart();
			}
			catch(ApiException ex) {
				switch(GetStartRefusal(ex)) {
					case EnumRecallSynchStartRefusal.Follow:
						return funcRead();
					case EnumRecallSynchStartRefusal.Paused:
						return null;
					default:
						throw;
				}
			}
		}

		///<summary>Reads the run's progress off the calling thread until it ends, reporting each read (IProgress posts to the window's thread when made
		///there). Waits interval between reads (timeProvider's clock). A read that fails is tried again up to ReadFailuresAllowed times in a row; then
		///the failure is thrown. Returns the last progress read. Cancelling (the window closing) stops following; the run goes on in the API.</summary>
		public static async System.Threading.Tasks.Task<RecallSynchProgress> FollowAsync(Func<RecallSynchProgress> funcRead,IProgress<RecallSynchProgress> progress,
			TimeSpan interval,TimeProvider timeProvider,CancellationToken cancellationToken)
		{
			int failures=0;
			while(true) {
				cancellationToken.ThrowIfCancellationRequested();
				RecallSynchProgress recallSynchProgress;
				try {
					recallSynchProgress=await System.Threading.Tasks.Task.Run(funcRead,cancellationToken).ConfigureAwait(false);
					failures=0;
				}
				catch(ApiException ex) {
					failures++;
					ApiLog.Write("SP-RECALL: the Recall Sync progress could not be read ("+failures.ToString(CultureInfo.InvariantCulture)+"): "+ex.ToLogLine());
					if(failures>ReadFailuresAllowed) {
						throw;
					}
					await System.Threading.Tasks.Task.Delay(interval,timeProvider,cancellationToken).ConfigureAwait(false);
					continue;
				}
				cancellationToken.ThrowIfCancellationRequested();
				progress.Report(recallSynchProgress);
				if(!IsActive(recallSynchProgress)) {
					return recallSynchProgress;
				}
				await System.Threading.Tasks.Task.Delay(interval,timeProvider,cancellationToken).ConfigureAwait(false);
			}
		}
	}

	///<summary>What the Recall Types window does when the API refuses to start Recall Sync.</summary>
	public enum EnumRecallSynchStartRefusal {
		///<summary>A run is already going: follow it.</summary>
		Follow,
		///<summary>The job is turned off in Workflow Setup.</summary>
		Paused,
		///<summary>Any other refusal: show its message.</summary>
		Refused,
	}
}
