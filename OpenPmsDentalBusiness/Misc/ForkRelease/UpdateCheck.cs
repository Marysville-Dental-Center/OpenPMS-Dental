// What Help > Update shows and offers, and the notice a running program puts in Alerts (UPDATE-CHECK, docs/specs/update-check.md sections 4
// and 5): the release this computer runs, the one published in the database and what follows from the startup rules (ForkReleases.Decide).
// No window and no database: the callers read the published release and pass it in.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;

namespace OpenPmsDentalBusiness {
	///<summary>Help > Update's state, from ForkReleases.Decide.</summary>
	public enum UpdateCheckState {
		///<summary>This computer runs the published build.</summary>
		UpToDate,
		///<summary>A build is published that this computer updates to (Decide: Pull). The window offers Update.</summary>
		UpdateAvailable,
		///<summary>This computer may publish its own build (Decide: Publish). The window offers Publish This Build.</summary>
		PublishAvailable,
		///<summary>Neither: the published release is not readable, is for another runtime, or this computer runs a newer build it may not publish.</summary>
		Refused,
		///<summary>Nothing is published and this computer may not publish.</summary>
		NothingPublished,
		///<summary>A Debug build: it never publishes or pulls.</summary>
		DebugBuild,
		///<summary>UPDATE-SVC: this computer runs the published build, is the named update server and holds the office's release key, and the
		///published release is not signed with it (published before the key was made, or with an earlier key). The window offers Sign and Publish.
		///</summary>
		SignAvailable,
	}

	///<summary>What Help > Update shows: three lines of facts, the state line and the one action, if any.</summary>
	public sealed class UpdateCheckResult {
		public UpdateCheckState State;
		///<summary>This computer's release, build and build time.</summary>
		public string ThisComputer="";
		///<summary>The published release, build, build time, and when and where it was published; or that none is.</summary>
		public string Published="";
		///<summary>The update server: named (this computer or another) or any workstation.</summary>
		public string UpdateServer="";
		///<summary>The state in words.</summary>
		public string Message="";
		///<summary>The action button's text: "Update", "Publish This Build", or "" for none.</summary>
		public string ActionText="";
		///<summary>UPDATE-SVC: how this computer installs the published release, with or without an administrator (design section 8.1).</summary>
		public string UpdatesHere="";
		///<summary>UPDATE-SVC: Trust Release Key is shown (the updater is installed and does not trust the published key).</summary>
		public bool ShowTrust;
	}

	public static class UpdateCheck {
		///<summary>The program's setting (forksetting) for how often a running program checks the database for a newer build, in minutes.</summary>
		public const string KEY_INTERVAL_MINUTES="UpdateCheckMinutes";
		///<summary>The owner's default (2026-12-12): every 30 minutes.</summary>
		public const int INTERVAL_MINUTES_DEFAULT=30;
		///<summary>The longest interval accepted: one day.</summary>
		public const int INTERVAL_MINUTES_MAX=1440;
		public const string ActionUpdate="Update";
		public const string ActionPublish="Publish This Build";
		public const string ActionSign="Sign and Publish";
		public const string MessageUpToDate="This computer is up to date.";
		public const string MessageSign="The published release is not signed with the office's release key. Sign and Publish signs it, so the other "
			+"computers update without an administrator.";

		///<summary>The interval from the setting's stored value: the default when there is no row or the value does not read, 0 (never) or a number
		///of minutes up to INTERVAL_MINUTES_MAX.</summary>
		public static int ParseIntervalMinutes(string? value) {
			if(!int.TryParse((value??"").Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int minutes) || minutes>INTERVAL_MINUTES_MAX) {
				return INTERVAL_MINUTES_DEFAULT;
			}
			return minutes;
		}

		///<summary>"" when the text a person typed is an interval Update Setup saves (0 to INTERVAL_MINUTES_MAX whole minutes), else why not.</summary>
		public static string GetIntervalProblem(string? text) {
			if(!int.TryParse((text??"").Trim(),NumberStyles.None,CultureInfo.CurrentCulture,out int minutes) || minutes>INTERVAL_MINUTES_MAX) {
				return "Check for a new version: enter whole minutes from 0 (never) to "+INTERVAL_MINUTES_MAX.ToString(CultureInfo.CurrentCulture)+".";
			}
			return "";
		}

		///<summary>Help > Update's content. releaseManifestPublished and errorPublished as ForkReleases.GetPublishedManifest gives them; the rest as
		///the startup check passes them to Decide, so the window offers exactly what the next start would do.</summary>
		public static UpdateCheckResult Evaluate(ReleaseManifest? releaseManifestPublished,string? errorPublished,ReleaseIdentity releaseIdentityRunning,
			UpdateServerRole updateServerRole,bool isDebugBuild,string? updateServerName)
		{
			UpdateCheckResult updateCheckResult=new UpdateCheckResult();
			updateCheckResult.ThisComputer=FormatRelease(releaseIdentityRunning.ReleaseVersion,releaseIdentityRunning.BuildId,releaseIdentityRunning.BuildUtc);
			if(releaseManifestPublished!=null) {
				updateCheckResult.Published=FormatRelease(releaseManifestPublished.ReleaseVersion,releaseManifestPublished.BuildId,releaseManifestPublished.BuildUtc);
				if(releaseManifestPublished.PublishedUtc!=DateTime.MinValue) {
					updateCheckResult.Published+=", published "+FormatTime(releaseManifestPublished.PublishedUtc);
					if(!string.IsNullOrWhiteSpace(releaseManifestPublished.PublishedBy)) {
						updateCheckResult.Published+=" by "+releaseManifestPublished.PublishedBy.Trim();
					}
				}
			}
			else if(!string.IsNullOrEmpty(errorPublished)) {
				updateCheckResult.Published="Not readable";
			}
			else {
				updateCheckResult.Published="None";
			}
			switch(updateServerRole) {
				case UpdateServerRole.ThisComputer:
					updateCheckResult.UpdateServer=(updateServerName??"").Trim()+" (this computer)";
					break;
				case UpdateServerRole.OtherComputer:
					updateCheckResult.UpdateServer=(updateServerName??"").Trim();
					break;
				default:
					updateCheckResult.UpdateServer="Not named: any computer with a newer build publishes it";
					break;
			}
			ReleaseDecision releaseDecision=ForkReleases.Decide(releaseManifestPublished!,errorPublished??"",releaseIdentityRunning,updateServerRole,isDebugBuild,
				updateServerName??"");
			if(isDebugBuild) {
				updateCheckResult.State=UpdateCheckState.DebugBuild;
				updateCheckResult.Message="This is a Debug build: it never updates or publishes.";
				return updateCheckResult;
			}
			switch(releaseDecision.Action) {
				case ReleaseAction.Pull:
					updateCheckResult.State=UpdateCheckState.UpdateAvailable;
					updateCheckResult.Message="A new version is published. Update installs it on this computer and starts the program again.";
					updateCheckResult.ActionText=ActionUpdate;
					break;
				case ReleaseAction.Publish:
					updateCheckResult.State=UpdateCheckState.PublishAvailable;
					updateCheckResult.Message=(releaseManifestPublished==null ? "No version is published yet." : "This computer runs a newer build than the "
						+"published one.")+" Publish This Build stores it in the database; the other computers then update to it.";
					updateCheckResult.ActionText=ActionPublish;
					break;
				case ReleaseAction.None:
					if(releaseManifestPublished==null) {
						updateCheckResult.State=UpdateCheckState.NothingPublished;
						updateCheckResult.Message="No version is published yet. The update server publishes its build when it starts.";
					}
					else {
						updateCheckResult.State=UpdateCheckState.UpToDate;
						updateCheckResult.Message=MessageUpToDate;
					}
					break;
				default:
					updateCheckResult.State=UpdateCheckState.Refused;
					updateCheckResult.Message=releaseDecision.Message;
					break;
			}
			return updateCheckResult;
		}

		///<summary>UPDATE-SVC (design section 8.1): adds the published manifest's signature to the Published row and fills Updates here and
		///Trust Release Key from this computer's updater (its service, the key it trusts) and the published key. Informational: the service
		///decides for itself.</summary>
		public static void AddUpdater(UpdateCheckResult updateCheckResult,PublishedSignatureState publishedSignatureState,ReleaseKeyRow? releaseKeyRow,
			UpdaterServiceInfo updaterServiceInfo,string trustedFingerprint)
		{
			string signature=ReleaseKeys.DescribeSignatureState(publishedSignatureState,releaseKeyRow);
			if(signature!="") {
				updateCheckResult.Published+=", "+signature;
			}
			UpdaterReadiness updaterReadiness=UpdaterReadinessRules.Get(updaterServiceInfo,trustedFingerprint,releaseKeyRow);
			updateCheckResult.UpdatesHere=UpdaterReadinessRules.Describe(updaterReadiness,trustedFingerprint);
			updateCheckResult.ShowTrust=updaterReadiness==UpdaterReadiness.TrustNeeded;
			//The updater would trust the key, but this release is not signed with it: this update needs an administrator (the service refuses it).
			if(updaterReadiness==UpdaterReadiness.WithoutAdministrator && publishedSignatureState!=PublishedSignatureState.SignedWithPublishedKey
				&& publishedSignatureState!=PublishedSignatureState.NothingPublished)
			{
				updateCheckResult.UpdatesHere="With an administrator for this release: it is not signed with the key the updater trusts";
			}
		}

		///<summary>UPDATE-SVC (docs/specs/update-service.md section 5.6): whether this computer offers to sign the published release, which is its
		///own build. Only the named update server (updateServerRole ThisComputer) that holds the published release key (releaseSigningPlan
		///ThisComputer), and only when the published release is this build and is not signed with that key: not signed, signed with another key,
		///or with a signature that does not match it. A release of another build is the publish rules' (Publish This Build signs it).</summary>
		public static bool IsSignOffered(ReleaseManifest? releaseManifestPublished,ReleaseIdentity releaseIdentityRunning,
			PublishedSignatureState publishedSignatureState,ReleaseSigningPlan releaseSigningPlan,UpdateServerRole updateServerRole,bool isDebugBuild)
		{
			if(isDebugBuild || releaseManifestPublished==null || updateServerRole!=UpdateServerRole.ThisComputer
				|| releaseSigningPlan!=ReleaseSigningPlan.ThisComputer)
			{
				return false;
			}
			if(string.IsNullOrEmpty(releaseManifestPublished.BuildId) || releaseManifestPublished.BuildId!=releaseIdentityRunning.BuildId) {
				return false;
			}
			return publishedSignatureState==PublishedSignatureState.NotSigned || publishedSignatureState==PublishedSignatureState.SignedWithOtherKey
				|| publishedSignatureState==PublishedSignatureState.WrongSignature;
		}

		///<summary>UPDATE-SVC (section 5.6): turns an up-to-date result into Sign and Publish when IsSignOffered. Call after Evaluate; the other
		///states are left as they are.</summary>
		public static void AddSigning(UpdateCheckResult updateCheckResult,ReleaseManifest? releaseManifestPublished,ReleaseIdentity releaseIdentityRunning,
			PublishedSignatureState publishedSignatureState,ReleaseSigningPlan releaseSigningPlan,UpdateServerRole updateServerRole,bool isDebugBuild)
		{
			if(updateCheckResult.State!=UpdateCheckState.UpToDate || !IsSignOffered(releaseManifestPublished,releaseIdentityRunning,publishedSignatureState,
				releaseSigningPlan,updateServerRole,isDebugBuild))
			{
				return;
			}
			updateCheckResult.State=UpdateCheckState.SignAvailable;
			updateCheckResult.Message=MessageSign;
			updateCheckResult.ActionText=ActionSign;
		}

		///<summary>The question Create Release Key asks right after the key is made, when IsSignOffered (section 5.6). Its default answer is Yes.
		///</summary>
		public static string GetSignNowQuestion() {
			return "Sign the published release now? It was published without this key, so every computer needs an administrator to install it "
				+"until it is signed.";
		}

		///<summary>v0.4 recorded the Remote Desktop client's name as the publisher of a release published over Remote Desktop (fixed in the next
		///release: ReleaseKeys.GetThisComputerName). When the Published row names this session's client (remoteClientName, ODEnvironment.MachineName,
		///differs from thisComputerName, Environment.MachineName), says so, so nobody takes it for the update server's name.</summary>
		public static void MarkRemoteClientPublisher(UpdateCheckResult updateCheckResult,ReleaseManifest? releaseManifestPublished,string thisComputerName,
			string remoteClientName)
		{
			string publishedBy=(releaseManifestPublished?.PublishedBy??"").Trim();
			if(publishedBy=="" || string.IsNullOrWhiteSpace(remoteClientName)
				|| string.Equals(remoteClientName.Trim(),(thisComputerName??"").Trim(),StringComparison.OrdinalIgnoreCase)
				|| !string.Equals(publishedBy,remoteClientName.Trim(),StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
			updateCheckResult.Published+=" (this Remote Desktop session's client: version 0.4 recorded it in place of the computer that published)";
		}

		///<summary>The notice a running program puts in Alerts when the database names another build than the one it runs (ForkProgramVersion,
		///releaseIdentityPublished) and the startup rules would update this computer to it, or "" for none. releaseManifestPublished is the published
		///manifest or the marker for it (ForkReleases.GetPublishedManifestOrMarker); it is only read when the builds differ. Debug builds get none.
		///</summary>
		public static string GetNotice(ReleaseIdentity? releaseIdentityPublished,Func<ReleaseManifest?> funcReleaseManifestPublished,
			ReleaseIdentity releaseIdentityRunning,UpdateServerRole updateServerRole,bool isDebugBuild)
		{
			if(isDebugBuild || releaseIdentityPublished==null || releaseIdentityPublished.BuildId==""
				|| releaseIdentityPublished.BuildId==releaseIdentityRunning.BuildId)
			{
				return "";
			}
			ReleaseManifest? releaseManifestPublished=funcReleaseManifestPublished();
			ReleaseDecision releaseDecision=ForkReleases.Decide(releaseManifestPublished!,releaseIdentityRunning,updateServerRole,isDebugBuild);
			if(releaseDecision.Action!=ReleaseAction.Pull) {
				return "";
			}
			return GetNoticeText(releaseIdentityPublished.ReleaseVersion);
		}

		///<summary>The notice's words, with the published release version.</summary>
		public static string GetNoticeText(string releaseVersion) {
			return "A new version is available ("+releaseVersion+"). It is installed when the program starts or after this computer was idle; "
				+"Help > Update installs it now.";
		}

		///<summary>"0.3.1, build 1a2b3c4d5e6f, built 12/1/2026 2:02 PM": the version, the build id's first twelve characters and the build time in
		///this computer's time and culture (a person reads it); "build time not known" for a build without one.</summary>
		public static string FormatRelease(string? releaseVersion,string? buildId,DateTime buildUtc) {
			string build=(buildId??"").Trim();
			if(build.Length>12) {
				build=build.Substring(0,12);
			}
			string text=((releaseVersion??"").Trim()=="" ? "?" : releaseVersion!.Trim())+", build "+(build=="" ? "?" : build);
			if(buildUtc==DateTime.MinValue) {
				return text+", build time not known";
			}
			return text+", built "+FormatTime(buildUtc);
		}

		private static string FormatTime(DateTime dateTimeUtc) {
			return DateTime.SpecifyKind(dateTimeUtc,DateTimeKind.Utc).ToLocalTime().ToString("g",CultureInfo.CurrentCulture);
		}
	}
}
