// UPDATE-CHECK (docs/specs/update-check.md section 5; owner, 2026-12-12, "Auto + alert"): while someone works, the main window checks the
// database every UpdateCheckMinutes (the program's setting, default 30, 0 = off, edited in Update Setup) for a build the startup rules would
// update this computer to, and puts "A new version is available" in Alerts (n): a row of this computer's own, not stored, whose Open opens
// Help > Update. It never updates by itself while someone works; startup and re-activation do (PrefL.PullRelease, IsDbConnectionSafe).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>This computer's notice that a new version is available (UpdateCheck.GetNotice), counted in Alerts (n) and listed first in the Alerts
		///window; "" for none. Set on the UI thread only.</summary>
		private string _updateNotice="";
		///<summary>When the update check last read the database (UTC); MinValue before the first check of this sign-in. The check thread's own.</summary>
		private DateTime _dateTimeUpdateCheckLastUtc=DateTime.MinValue;

		///<summary>Starts the update check for this sign-in: a thread that wakes every minute and reads the version rows when UpdateCheckMinutes have
		///passed since its last read (the setting read each time, so a change in Update Setup applies at once; 0 stops the reads). Stopped with the
		///other threads at log off.</summary>
		private void BeginUpdateCheckThread() {
			if(ODBuild.IsDebug() || IsThreadAlreadyRunning(FormODThreadNames.UpdateCheck)) {
				return;//A Debug build never pulls, so it has nothing to announce.
			}
			_dateTimeUpdateCheckLastUtc=DateTime.MinValue;
			ODThread odThread=new ODThread((int)TimeSpan.FromMinutes(1).TotalMilliseconds,(o) => {
				int minutes=UpdateCheck.ParseIntervalMinutes(ForkSettings.GetCachedOrDefault(UpdateCheck.KEY_INTERVAL_MINUTES,null));
				if(minutes==0) {
					return;
				}
				DateTime dateTimeNowUtc=DateTime.UtcNow;
				if(_dateTimeUpdateCheckLastUtc!=DateTime.MinValue && dateTimeNowUtc-_dateTimeUpdateCheckLastUtc<TimeSpan.FromMinutes(minutes)) {
					return;
				}
				_dateTimeUpdateCheckLastUtc=dateTimeNowUtc;
				string notice=GetUpdateNotice();
				this.InvokeIfRequired(() => SetUpdateNotice(notice));
			});
			odThread.AddExceptionHandler((ex) => Logger.WriteLine("Update check failed: "+ex.GetType().Name,"UpdateCheck"));
			odThread.GroupName=FormODThreadNames.UpdateCheck.GetDescription();
			odThread.Name=FormODThreadNames.UpdateCheck.GetDescription();
			odThread.Start(true);
		}

		///<summary>Reads the version rows (ForkVersions.ReadState: ForkProgramVersion and the markers) and, only when another build is named, the
		///published manifest, and returns the notice for this computer or "". Where this build reads through the OpenPMS API, it says which build is published (ProgramGate); without an answer this
		///throws, and what Alerts say stays as it is until the next check. Off the UI thread.</summary>
		private static string GetUpdateNotice() {
			if(ApiRouting.IsReadOn()) {
				ProgramGate? programGate=ApiConnection.ProgramGateCur;
				if(programGate==null) {
					return "";//the program closes, or has no address of the API
				}
				return programGate.AskUpdateNoticeAsync(ForkReleases.GetRunningIdentity(),x => ODEnvironment.IdIsThisComputer(x.ToLower()),ODBuild.IsDebug(),
					System.Threading.CancellationToken.None).GetAwaiter().GetResult();
			}
			ForkDbState forkDbState=ForkVersions.ReadState();
			ReleaseIdentity releaseIdentityPublished=ForkReleases.ParseProgramVersion(forkDbState.ForkProgramVersion);
			return UpdateCheck.GetNotice(releaseIdentityPublished,() => ForkReleases.GetPublishedManifestOrMarker(releaseIdentityPublished),
				ForkReleases.GetRunningIdentity(),PrefL.GetUpdateServerRole(),ODBuild.IsDebug());
		}

		///<summary>Shows the notice in Alerts (n) (SetAlertsMenuText counts it), on the UI thread.</summary>
		private void SetUpdateNotice(string notice) {
			if(_updateNotice==notice) {
				return;
			}
			_updateNotice=notice;
			SetAlertsMenuText();
		}

		///<summary>1 when this computer has the notice, for Alerts (n).</summary>
		private int GetUpdateNoticeCount() {
			return _updateNotice=="" ? 0 : 1;
		}
	}
}
