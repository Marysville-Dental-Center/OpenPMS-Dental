// The parts of the release channel that the program and the updater service (UPDATE-SVC, docs/specs/update-service.md section 6.1) share:
// the identity of a build, the decision of ForkReleases.Decide, the runtime files of a folder and the download and check of a published
// release over a row source. Moved unchanged from ForkReleases.cs (UPDATE-SVC build step 2), so the updater runs the program's own code;
// it depends on nothing but .NET and CodeBase (ODZip, ProgramNames), and is linked into OpenPmsDentalUpdater. The moved code keeps the
// nullable context of ForkReleases.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>Which build is running or was published: the release version ("0.0"), the build id and the build time.</summary>
	[Serializable]
	public class ReleaseIdentity {
		public string ReleaseVersion="";
		public string BuildId="";
		///<summary>When the build was compiled (UTC), from the ForkBuildUtc assembly metadata that OpenPmsDental.csproj writes. Orders two builds of the
		///same release version. DateTime.MinValue when unknown.</summary>
		public DateTime BuildUtc=DateTime.MinValue;
		///<summary>The runtime the build runs on (ReleaseRuntime.GetRunning for the running program). Null when unknown, as for an identity read from
		///the ForkProgramVersion marker: then no release is refused for its runtime (ForkReleases.GetRuntimeRefusal).</summary>
		public ReleaseRuntime Runtime;

		public override string ToString() {
			return ReleaseVersion+" (build "+(BuildId.Length>12?BuildId.Substring(0,12):BuildId)
				+(BuildUtc==DateTime.MinValue?"":", built "+BuildUtc.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)+" UTC")+")";
		}
	}

	///<summary>How this workstation relates to the update server, from the WebServiceServerName preference.</summary>
	public enum UpdateServerRole {
		///<summary>WebServiceServerName names another computer. This workstation never publishes.</summary>
		OtherComputer,
		///<summary>WebServiceServerName is blank (the default), so any workstation may act as the update server. A workstation may publish when
		///nothing is published yet or when its build is known to be newer than the published one; it never replaces a published build that is newer or
		///whose order is unknown.</summary>
		AnyWorkstation,
		///<summary>WebServiceServerName names this computer: the update server chosen by the office. It may replace the published build.</summary>
		ThisComputer,
	}

	public enum ReleaseAction {
		///<summary>Nothing to do: this workstation runs the published build, or nothing applies.</summary>
		None,
		///<summary>Offer to store this workstation's binaries as the published release: nothing is published yet, this is the named update server, or
		///(blank WebServiceServerName) this build is known to be newer than the published one.</summary>
		Publish,
		///<summary>A different build is published that is newer, or whose order is unknown and that this workstation may not replace: update this
		///workstation from it.</summary>
		Pull,
		///<summary>This workstation runs a newer release or build than the one published and may not publish it. Refused; no downgrade is offered.
		///</summary>
		RefuseNewerThanPublished,
		///<summary>The published manifest is not readable or names another product. This workstation neither publishes over it nor pulls; it keeps
		///running its build and says so. A newer program may have published it (S3a-10 of docs/specs/net10-plan.md).</summary>
		RefuseUnreadable,
		///<summary>The published release is for another runtime or architecture than this installation (the .NET 10 release is x64 and carries its
		///own runtime; decisions 19 and 20 of docs/specs/net10-plan.md). This workstation neither publishes over it nor pulls; it keeps running its
		///build and says to run the new setup.</summary>
		RefuseOtherRuntime,
	}

	public class ReleaseDecision {
		public ReleaseAction Action;
		public string Message="";
	}

	///<summary>What Recopy did with a published manifest that is not readable (ForkReleases.ReplaceUnreadableRelease, S3a-10f).</summary>
	public enum ReleaseReplaceOutcome {
		///<summary>No offer: the published manifest is readable or none is published, this computer is not the named update server, or the run is
		///silent. Nothing was asked and nothing changed; Recopy goes on with its usual rules (and refuses the unreadable manifest).</summary>
		NotOffered,
		///<summary>The person answered No. Nothing changed.</summary>
		Declined,
		///<summary>The published manifest changed while the question was shown (another computer published, or the row changed). Nothing was
		///replaced.</summary>
		Changed,
		///<summary>The person answered Yes, but publishing did not finish (the caller showed why). The previous rows stay.</summary>
		Failed,
		///<summary>The rows of types ForkReleaseManifest and ForkReleaseSegment were replaced by this build, published as for a first release.</summary>
		Replaced,
	}

	public class ReleaseReplaceResult {
		public ReleaseReplaceOutcome Outcome;
		///<summary>The manifest now published; null unless Replaced.</summary>
		public ReleaseManifest Manifest;
		///<summary>Why nothing was replaced, for Changed; "" otherwise.</summary>
		public string Message="";
	}

	public class ReleaseDownloadResult {
		public bool IsOk;
		public ReleaseManifest Manifest;
		public List<string> ListProblems=new List<string>();
		///<summary>UPDATE-API, section 5: the code for which this computer may not install the release (SignedReleasesOnly.GetRefusal); nothing was downloaded then. "" otherwise.</summary>
		public string CodeRefused="";
		///<summary>True when the download folder holds the runtime part too (its files and ReleaseRuntimePart.MANIFEST_FILE_NAME), because the
		///published runtime key differs from this workstation's (S3b-7). False when the program part alone was downloaded.</summary>
		public bool IsRuntimeIncluded;
	}

	///<summary>Where a published release's rows are read from (UPDATE-SVC): the program reads them through ForkReleaseParts
	///(ForkReleasePartsRowSource), the updater service with its own connection. Each value is a row's RawBase64.</summary>
	public interface IReleaseRowSource {
		///<summary>The manifest row of the part (isRuntime: the runtime part), or null when none is published.</summary>
		string GetManifestBase64(bool isRuntime);
		///<summary>Every segment row of the part's archive, in segment order.</summary>
		List<string> GetSegmentsBase64(bool isRuntime);
	}

	///<summary>Orders release versions of our own scheme ("0.0", "0.1", "1.0.2"); ForkVersions uses it too.</summary>
	public static class ReleaseVersionOrder {
		///<summary>Parses a version. Returns null for blank or malformed values instead of throwing; missing parts are 0, so 25.3.48 and
		///25.3.48.0 compare equal.</summary>
		public static Version Parse(string value) {
			Version version;
			if(string.IsNullOrWhiteSpace(value) || !Version.TryParse(value.Trim(),out version)) {
				return null;
			}
			return new Version(version.Major,version.Minor,Math.Max(version.Build,0),Math.Max(version.Revision,0));
		}

		///<summary>Compares two release versions. Malformed values sort lowest. Returns &lt;0, 0 or &gt;0.</summary>
		public static int Compare(string releaseVersionA,string releaseVersionB) {
			Version versionA=Parse(releaseVersionA);
			Version versionB=Parse(releaseVersionB);
			if(versionA==null && versionB==null) {
				return 0;
			}
			if(versionA==null) {
				return -1;
			}
			if(versionB==null) {
				return 1;
			}
			return versionA.CompareTo(versionB);
		}
	}

	public partial class ForkReleases {
		///<summary>The sub folder of the installation folder with the 32-bit helper program and its x86 runtime (CodeBase's Helper32Client starts it
		///from there; Build-Release accepts this one sub folder).</summary>
		public const string HELPER32_FOLDER_NAME="Helper32";
		///<summary>The program's own assemblies. The build id is the SHA-256 over their names and SHA-256 values, so any rebuilt assembly gives a new
		///build id while third-party files are not hashed at every startup. ComputeBuildId skips a missing file silently, so the program-named
		///files come from ProgramNames (the one place a rename changes them), and ReleaseFlowTests checks that every file is in the build output.
		///</summary>
		public static readonly List<string> ListBuildIdFiles=new List<string>() {
			ProgramNames.ExeFileName,
			//On .NET the exe is the apphost and the program's code is in its .dll (S3b-7); on the .NET Framework build ComputeBuildId skips it.
			ProgramNames.ProcessName+".dll",
			ProgramNames.BusinessDllFileName,
			"CodeBase.dll",
			"DataConnectionBase.dll",
			"WpfControlsOD.dll",
			ProgramNames.GraphDllFileName,
			ProgramNames.StorageDllFileName,
			"SparksToothChart.dll",
			"ODCrypt.dll",
			"PasswordVaultWrapper.dll",
			"ImagingDeviceManager.dll",
			"ImagingCapture.dll",
			ProgramNames.UpdateFileCopierExeFileName,
			//UPDATE-SVC: the updater service's and the release signer's code (their .exe files are apphosts), so a change to either is a new build.
			Path.GetFileNameWithoutExtension(ProgramNames.UpdaterExeFileName)+".dll",
			Path.GetFileNameWithoutExtension(ProgramNames.ReleaseSignerExeFileName)+".dll",
		};
		///<summary>The updater's number, a file of the updater's beside its own four. Its assembly carries the release's version number, so its bytes are others in every release; this file's are not. A release with
		///the same number leaves the updater on a computer as it is, and the updater service can install that release.</summary>
		public const string UPDATER_NUMBER_FILE_NAME="OpenPmsDentalUpdater.number.txt";
		///<summary>Key of the AssemblyMetadata attribute that holds the build time of OpenPmsDental.exe (written by OpenPmsDental.csproj).</summary>
		public const string BUILD_UTC_METADATA_KEY="ForkBuildUtc";

		#region Identity (moved)
		///<summary>The build id of the files in the folder (see ListBuildIdFiles). Lower-case hex.</summary>
		public static string ComputeBuildId(string folder) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(string fileName in ListBuildIdFiles.OrderBy(x => x,StringComparer.OrdinalIgnoreCase)) {
				string path=Path.Combine(folder,fileName);
				if(!File.Exists(path)) {
					continue;
				}
				stringBuilder.Append(fileName.ToLowerInvariant()+"|"+ReleaseManifest.ComputeSha256File(path)+"\n");
			}
			return ReleaseManifest.ComputeSha256(Encoding.UTF8.GetBytes(stringBuilder.ToString()));
		}

		///<summary>Parses a build time in the form yyyy-MM-ddTHH:mm:ssZ. DateTime.MinValue when blank or malformed.</summary>
		public static DateTime ParseBuildUtc(string value) {
			DateTime dateTime;
			if(string.IsNullOrWhiteSpace(value) || !DateTime.TryParseExact(value.Trim(),"yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture,
				DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out dateTime))
			{
				return DateTime.MinValue;
			}
			return dateTime;
		}

		///<summary>The ForkProgramVersion marker value for a release: "releaseVersion+buildId".</summary>
		public static string FormatProgramVersion(ReleaseIdentity releaseIdentity) {
			return releaseIdentity.ReleaseVersion+"+"+releaseIdentity.BuildId;
		}

		///<summary>Parses a ForkProgramVersion marker value. Returns null when blank or malformed.</summary>
		public static ReleaseIdentity ParseProgramVersion(string value) {
			if(string.IsNullOrWhiteSpace(value)) {
				return null;
			}
			int indexPlus=value.IndexOf('+');
			if(indexPlus<=0 || indexPlus==value.Length-1) {
				return null;
			}
			ReleaseIdentity releaseIdentity=new ReleaseIdentity();
			releaseIdentity.ReleaseVersion=value.Substring(0,indexPlus);
			releaseIdentity.BuildId=value.Substring(indexPlus+1);
			return releaseIdentity;
		}
		#endregion Identity (moved)

		#region Decision (moved)
		///<summary>The role of this workstation from the WebServiceServerName preference: blank means any workstation, otherwise the named computer
		///is the update server and every other computer is not.</summary>
		public static UpdateServerRole GetUpdateServerRole(string updateServerName,Func<string,bool> funcIsThisComputer) {
			if(string.IsNullOrWhiteSpace(updateServerName)) {
				return UpdateServerRole.AnyWorkstation;
			}
			return funcIsThisComputer(updateServerName.Trim()) ? UpdateServerRole.ThisComputer : UpdateServerRole.OtherComputer;
		}

		///<summary>Orders the published build and the running build. Greater than 0 when the published one is newer, less than 0 when the running one
		///is newer, null when the order is unknown. A higher release version is newer. Within one release version (it is pinned at "0.0" for now), the
		///build times decide; if either is missing or they are equal, the order is unknown.</summary>
		public static int? CompareBuilds(ReleaseManifest releaseManifestPublished,ReleaseIdentity releaseIdentityRunning) {
			int compare=ReleaseVersionOrder.Compare(releaseManifestPublished.ReleaseVersion,releaseIdentityRunning.ReleaseVersion);
			if(compare!=0) {
				return compare;
			}
			if(releaseManifestPublished.BuildUtc==DateTime.MinValue || releaseIdentityRunning.BuildUtc==DateTime.MinValue
				|| releaseManifestPublished.BuildUtc==releaseIdentityRunning.BuildUtc)
			{
				return null;
			}
			return releaseManifestPublished.BuildUtc.CompareTo(releaseIdentityRunning.BuildUtc);
		}

		///<summary>True only when the published build is known to be newer than the installed one (CompareBuilds above 0): a higher release
		///version, or the same version with both build times and a later one. The updater service installs only such a build (UPDATE-SVC,
		///docs/specs/update-service.md section 6.3 step 4), whatever trust signed it, so a database writer cannot replay an older signed release.
		///</summary>
		public static bool IsKnownNewer(ReleaseManifest releaseManifestPublished,ReleaseIdentity releaseIdentityInstalled) {
			if(releaseManifestPublished==null || releaseIdentityInstalled==null || releaseManifestPublished.BuildId==releaseIdentityInstalled.BuildId) {
				return false;
			}
			int? compare=CompareBuilds(releaseManifestPublished,releaseIdentityInstalled);
			return compare!=null && compare.Value>0;
		}

		///<summary>What this workstation does with the published release. No case ever offers a downgrade:
		///- Nothing published: the update server (named, or any workstation when WebServiceServerName is blank) offers to publish.
		///- A newer build is published: pull it.
		///- The named update server (WebServiceServerName is this computer) may replace the published build: it offers to publish.
		///- This build is known to be newer (higher release version, or same release and later build time): with a blank WebServiceServerName it offers
		///to publish, otherwise it is refused until the update server publishes it.
		///- Same release and the order is unknown: pull. Only the named update server replaces a build it cannot prove older, so a workstation that
		///still runs an old build never publishes it over the office's release.
		///Debug builds never publish or pull; the version guard still runs for them.
		///This overload is for a published manifest that was read (or none is published); see the other for one that is not readable.</summary>
		public static ReleaseDecision Decide(ReleaseManifest releaseManifestPublished,ReleaseIdentity releaseIdentityRunning,
			UpdateServerRole updateServerRole,bool isDebugBuild,string updateServerName="")
		{
			return Decide(releaseManifestPublished,"",releaseIdentityRunning,updateServerRole,isDebugBuild,updateServerName);
		}

		///<summary>Decide with the error GetPublishedManifest gave. Before the rules above, two refusals (S3a-10 of docs/specs/net10-plan.md), for every
		///update server role:
		///- A published manifest that is not readable or names another product (errorPublished, with a null manifest) is not "nothing published":
		///RefuseUnreadable. This workstation never publishes over it and never pulls.
		///- A release for another runtime or architecture than this build (GetRuntimeRefusal): RefuseOtherRuntime, "run the new setup". One
		///exception, the forward switch (IsForwardRuntimeSwitch: this build runs on .NET and the published release is a .NET Framework one): the rules
		///above may still publish this build over it, as on the update server whose first start after the .NET 10 setup publishes the .NET 10 release
		///(docs/specs/net10-plan.md, section 10 step 3). Only Publish survives; a pull, or any other decision, is RefuseOtherRuntime. Nothing ever
		///publishes a .NET Framework release over a .NET one.
		///Both refusals keep this workstation on its build; the message says why.</summary>
		public static ReleaseDecision Decide(ReleaseManifest releaseManifestPublished,string errorPublished,ReleaseIdentity releaseIdentityRunning,
			UpdateServerRole updateServerRole,bool isDebugBuild,string updateServerName="")
		{
			ReleaseDecision releaseDecision=new ReleaseDecision();
			if(isDebugBuild) {
				releaseDecision.Message="Debug builds do not publish or pull releases.";
				return releaseDecision;
			}
			if(releaseManifestPublished==null && !string.IsNullOrEmpty(errorPublished)) {
				releaseDecision.Action=ReleaseAction.RefuseUnreadable;
				releaseDecision.Message=GetUnreadableMessage(errorPublished);
				return releaseDecision;
			}
			if(releaseManifestPublished==null) {
				if(updateServerRole!=UpdateServerRole.OtherComputer) {
					releaseDecision.Action=ReleaseAction.Publish;
					releaseDecision.Message="No release is published yet.";
				}
				return releaseDecision;
			}
			if(releaseManifestPublished.BuildId==releaseIdentityRunning.BuildId) {
				return releaseDecision;
			}
			string refusalRuntime=GetRuntimeRefusal(releaseManifestPublished,releaseIdentityRunning);
			ReleaseDecision releaseDecisionByRole=DecideByRole(releaseManifestPublished,releaseIdentityRunning,updateServerRole,updateServerName);
			if(refusalRuntime=="") {
				return releaseDecisionByRole;
			}
			if(IsForwardRuntimeSwitch(releaseManifestPublished,releaseIdentityRunning) && releaseDecisionByRole.Action==ReleaseAction.Publish) {
				releaseDecisionByRole.Message+="\r\nThe published release is for "+DescribeRuntime(releaseManifestPublished.GetRuntimeOrDefault())
					+" and this build runs on "+DescribeRuntime(releaseIdentityRunning.Runtime)+". Once this build is published, the workstations that "
					+"still run the old release keep running it until the new setup runs on them.";
				return releaseDecisionByRole;
			}
			releaseDecision.Action=ReleaseAction.RefuseOtherRuntime;
			releaseDecision.Message=refusalRuntime;
			if(updateServerRole==UpdateServerRole.ThisComputer && IsForwardRuntimeSwitch(releaseManifestPublished,releaseIdentityRunning)) {
				//The update server on .NET whose rules would pull: the published .NET Framework release is newer than this build. Never a downgrade.
				releaseDecision.Message+="\r\nThis computer is the update server, but the published release is newer than this build, so this build "
					+"does not replace it. Install a newer release for "+DescribeRuntime(releaseIdentityRunning.Runtime)+" on this computer.";
			}
			return releaseDecision;
		}

		///<summary>The rules of Decide (see the first overload) for a readable published manifest of another build, without the refusals.</summary>
		private static ReleaseDecision DecideByRole(ReleaseManifest releaseManifestPublished,ReleaseIdentity releaseIdentityRunning,
			UpdateServerRole updateServerRole,string updateServerName)
		{
			ReleaseDecision releaseDecision=new ReleaseDecision();
			int? compare=CompareBuilds(releaseManifestPublished,releaseIdentityRunning);
			if(compare>0) {
				releaseDecision.Action=ReleaseAction.Pull;
				releaseDecision.Message="A newer build is published: "+Describe(releaseManifestPublished)+".";
				return releaseDecision;
			}
			if(updateServerRole==UpdateServerRole.ThisComputer) {
				releaseDecision.Action=ReleaseAction.Publish;
				releaseDecision.Message="This build is not the published one ("+Describe(releaseManifestPublished)+").";
				return releaseDecision;
			}
			if(compare<0) {
				if(updateServerRole==UpdateServerRole.AnyWorkstation) {
					releaseDecision.Action=ReleaseAction.Publish;
					releaseDecision.Message="This build is newer than the published one ("+Describe(releaseManifestPublished)+").";
					return releaseDecision;
				}
				releaseDecision.Action=ReleaseAction.RefuseNewerThanPublished;
				releaseDecision.Message="This workstation runs "+releaseIdentityRunning+", which is newer than the published release "
					+Describe(releaseManifestPublished)+".\r\n"
					+"Run the new release on the update server"+(string.IsNullOrEmpty(updateServerName)?"":" ("+updateServerName+")")
					+" first so it is published, or install the published release on this workstation.";
				return releaseDecision;
			}
			//Same release version and no build order. Only the named update server may replace the published build, so pull it.
			releaseDecision.Action=ReleaseAction.Pull;
			releaseDecision.Message="The update server published "+Describe(releaseManifestPublished)+".";
			if(updateServerRole==UpdateServerRole.AnyWorkstation) {
				releaseDecision.Message+="\r\nTo publish this build instead, name this computer as the update server (Update Setup) and start it again.";
			}
			return releaseDecision;
		}

		///<summary>True when this workstation may keep running a build other than the published one: the decision would offer to publish it (the
		///named update server, or a build known to be newer with a blank WebServiceServerName). Any other different build must update, except one
		///that cannot: a release for another runtime or architecture (RefuseOtherRuntime) leaves this workstation on its build until the new setup
		///runs, so a restart would not change anything. The forward switch (IsForwardRuntimeSwitch) that Decide publishes is a Publish here too.
		///</summary>
		public static bool MayRunUnpublishedBuild(ReleaseManifest releaseManifestPublished,ReleaseIdentity releaseIdentityRunning,
			UpdateServerRole updateServerRole)
		{
			if(releaseManifestPublished==null || releaseManifestPublished.BuildId==releaseIdentityRunning.BuildId) {
				return true;
			}
			ReleaseAction releaseAction=Decide(releaseManifestPublished,releaseIdentityRunning,updateServerRole,isDebugBuild:false).Action;
			return releaseAction==ReleaseAction.Publish || releaseAction==ReleaseAction.RefuseOtherRuntime;
		}

		///<summary>Why this build cannot update itself to the published release, or "" when it can: the release names another framework or
		///architecture (ReleaseManifest.GetRuntimeOrDefault; a manifest without a Runtime line is the .NET Framework 4.8 x86 build) than the running
		///build (ReleaseIdentity.Runtime). Such a release needs the new setup, which installs the program for that runtime in its own program folder
		///(decisions 19 and 20 of docs/specs/net10-plan.md). "" when the running build's runtime is unknown.</summary>
		public static string GetRuntimeRefusal(ReleaseManifest releaseManifestPublished,ReleaseIdentity releaseIdentityRunning) {
			if(releaseManifestPublished==null || releaseIdentityRunning?.Runtime==null) {
				return "";
			}
			ReleaseRuntime releaseRuntimePublished=releaseManifestPublished.GetRuntimeOrDefault();
			if(releaseRuntimePublished.IsSameFrameworkAndArchitecture(releaseIdentityRunning.Runtime)) {
				return "";
			}
			if(IsForwardRuntimeSwitch(releaseManifestPublished,releaseIdentityRunning)) {
				//This workstation already had the new setup. It never goes back to the .NET Framework release; the update server replaces that.
				return "The update server published "+Describe(releaseManifestPublished)+" for "+DescribeRuntime(releaseRuntimePublished)
					+", but this workstation runs on "+DescribeRuntime(releaseIdentityRunning.Runtime)+".\r\n"
					+"This workstation does not go back to that release. It keeps running "+releaseIdentityRunning+", and nothing was changed on it, "
					+"until the release for its runtime is published: run the new setup on the update server and start the program there.";
			}
			return "The update server published "+Describe(releaseManifestPublished)+" for "+DescribeRuntime(releaseRuntimePublished)
				+", but this workstation runs on "+DescribeRuntime(releaseIdentityRunning.Runtime)+".\r\n"
				+"This workstation cannot update itself to that release: run the new setup on it. Until then it keeps running "
				+releaseIdentityRunning+", and nothing was changed on it.";
		}

		///<summary>True for the one runtime switch a release may be published across: this build runs on .NET (Microsoft.NETCore.App) and the
		///published release is a .NET Framework one (a manifest without a Runtime line is). Decide still applies its role rules to it and lets only
		///Publish through. The other way round (a .NET Framework build over a .NET release) is never true, so the bridge release never publishes
		///over the .NET 10 release. False when either runtime is unknown.</summary>
		public static bool IsForwardRuntimeSwitch(ReleaseManifest releaseManifestPublished,ReleaseIdentity releaseIdentityRunning) {
			if(releaseManifestPublished==null || releaseIdentityRunning?.Runtime==null) {
				return false;
			}
			return releaseIdentityRunning.Runtime.Framework.Equals(ReleaseRuntime.FRAMEWORK_NET_CORE_APP,StringComparison.OrdinalIgnoreCase)
				&& releaseManifestPublished.GetRuntimeOrDefault().Framework.Equals(ReleaseRuntime.FRAMEWORK_NET_FRAMEWORK,StringComparison.OrdinalIgnoreCase);
		}

		///<summary>Why this build may neither pull nor publish over the published release, or "" when nothing stands in the way: the two refusals of
		///Decide (RefuseUnreadable, RefuseOtherRuntime) for the places that act outside it, the version guard's pull and Update Setup's Recopy.
		///updateServerRolePublishing is null for a pull (the version guard). For a publish (Recopy) it is this computer's role: then the forward
		///switch of Decide (IsForwardRuntimeSwitch) is not refused when Decide would publish, so the .NET 10 update server can Recopy over the
		///.NET Framework release.</summary>
		public static string GetRefusal(ReleaseManifest releaseManifestPublished,string errorPublished,ReleaseIdentity releaseIdentityRunning,
			UpdateServerRole? updateServerRolePublishing=null)
		{
			if(releaseManifestPublished==null) {
				return string.IsNullOrEmpty(errorPublished) ? "" : GetUnreadableMessage(errorPublished);
			}
			if(releaseManifestPublished.BuildId==releaseIdentityRunning.BuildId) {
				return "";
			}
			if(updateServerRolePublishing!=null && IsForwardRuntimeSwitch(releaseManifestPublished,releaseIdentityRunning)) {
				ReleaseDecision releaseDecision=Decide(releaseManifestPublished,errorPublished,releaseIdentityRunning,updateServerRolePublishing.Value,
					isDebugBuild:false);
				if(releaseDecision.Action==ReleaseAction.Publish) {
					return "";
				}
				return releaseDecision.Message;
			}
			return GetRuntimeRefusal(releaseManifestPublished,releaseIdentityRunning);
		}

		///<summary>The message for a published manifest that is not readable or names another product (the error of GetPublishedManifest).</summary>
		public static string GetUnreadableMessage(string errorPublished) {
			return errorPublished+"\r\n"
				+"This workstation neither updates from it nor publishes over it, and keeps running its own build. A newer version of the program may "
				+"have published it: if a newer version was installed on the update server, run the new setup on this workstation too. Otherwise "
				+"tell the person who looks after the program, and do not publish a release until they have looked at it.";
		}

		///<summary>A runtime for people: ".NET Framework 4.8 (win-x86)" or ".NET 10.0.14 (win-x64)"; another framework by its own name.</summary>
		public static string DescribeRuntime(ReleaseRuntime releaseRuntime) {
			string framework=releaseRuntime.Framework;
			if(framework.Equals(ReleaseRuntime.FRAMEWORK_NET_FRAMEWORK,StringComparison.OrdinalIgnoreCase)) {
				framework=".NET Framework";
			}
			else if(framework.Equals(ReleaseRuntime.FRAMEWORK_NET_CORE_APP,StringComparison.OrdinalIgnoreCase)) {
				framework=".NET";
			}
			return framework+" "+releaseRuntime.Version+" ("+releaseRuntime.Architecture+")";
		}

		private static string Describe(ReleaseManifest releaseManifest) {
			ReleaseIdentity releaseIdentity=new ReleaseIdentity();
			releaseIdentity.ReleaseVersion=releaseManifest.ReleaseVersion;
			releaseIdentity.BuildId=releaseManifest.BuildId;
			releaseIdentity.BuildUtc=releaseManifest.BuildUtc;
			return releaseIdentity.ToString();
		}
		#endregion Decision (moved)

		#region Runtime files (moved)
		///<summary>The runtime files of a self-contained build in the folder, by path relative to it (backslashes), each with the runtime identifier
		///and version of its runtime pack: every file that a .deps.json at the top of the folder or in Helper32\ names as an asset (runtime or native)
		///of a library of type "runtimepack" (runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.15 and the WindowsDesktop one). That is the
		///list the SDK copied from the runtime packs' own file lists (data/RuntimeList.xml) when it built the program. Empty for a .NET Framework
		///build, whose folder has no .deps.json. Throws InvalidDataException for a .deps.json that cannot be read.</summary>
		public static Dictionary<string,ReleaseRuntime> GetRuntimeFileNames(string folder) {
			Dictionary<string,ReleaseRuntime> dictionaryFiles=new Dictionary<string,ReleaseRuntime>(StringComparer.OrdinalIgnoreCase);
			List<string> listDeps=Directory.GetFiles(folder,"*.deps.json").OrderBy(x => x,StringComparer.OrdinalIgnoreCase).ToList();
			string folderHelper=Path.Combine(folder,HELPER32_FOLDER_NAME);
			if(Directory.Exists(folderHelper)) {
				listDeps.AddRange(Directory.GetFiles(folderHelper,"*.deps.json").OrderBy(x => x,StringComparer.OrdinalIgnoreCase));
			}
			foreach(string pathDeps in listDeps) {
				string prefix=Path.GetDirectoryName(pathDeps).TrimEnd('\\').Equals(folderHelper.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)
					? HELPER32_FOLDER_NAME+"\\" : "";
				foreach(KeyValuePair<string,ReleaseRuntime> pair in ReadDepsRuntimeFiles(pathDeps)) {
					//Two programs of one folder share its runtime files, so they must name them at one version (decision 20: one runtime per folder).
					if(dictionaryFiles.TryGetValue(prefix+pair.Key,out ReleaseRuntime releaseRuntimeOther) && releaseRuntimeOther.Version!=pair.Value.Version) {
						throw new InvalidDataException("The runtime file "+prefix+pair.Key+" is named at "+releaseRuntimeOther.Version+" and at "
							+pair.Value.Version+" (in "+Path.GetFileName(pathDeps)+"). The programs of one folder run on one runtime version.");
					}
					dictionaryFiles[prefix+pair.Key]=pair.Value;
				}
			}
			return dictionaryFiles;
		}

		///<summary>The runtime files one .deps.json names (file name to the runtime pack's runtime identifier and version), from the libraries of type
		///"runtimepack" in its runtime target. Empty when it names none (a framework-dependent program). Throws InvalidDataException when the file
		///is not a .deps.json this reads, or a runtime pack's name has no version.</summary>
		public static Dictionary<string,ReleaseRuntime> ReadDepsRuntimeFiles(string pathDeps) {
			Dictionary<string,ReleaseRuntime> dictionaryFiles=new Dictionary<string,ReleaseRuntime>(StringComparer.OrdinalIgnoreCase);
			try {
				using(System.Text.Json.JsonDocument jsonDocument=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(pathDeps))) {
					System.Text.Json.JsonElement root=jsonDocument.RootElement;
					string target=root.GetProperty("runtimeTarget").GetProperty("name").GetString();
					System.Text.Json.JsonElement elementTarget=root.GetProperty("targets").GetProperty(target);
					foreach(System.Text.Json.JsonProperty jsonPropertyLibrary in root.GetProperty("libraries").EnumerateObject()) {
						if(!jsonPropertyLibrary.Value.TryGetProperty("type",out System.Text.Json.JsonElement elementType)
							|| elementType.GetString()!="runtimepack")
						{
							continue;
						}
						//runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.15
						string[] arrayNameParts=jsonPropertyLibrary.Name.Split('/');
						int indexRid=arrayNameParts[0].LastIndexOf(".Runtime.",StringComparison.OrdinalIgnoreCase);
						if(arrayNameParts.Length!=2 || indexRid<0) {
							throw new InvalidDataException("The runtime pack "+jsonPropertyLibrary.Name+" has no version or runtime identifier.");
						}
						ReleaseRuntime releaseRuntime=new ReleaseRuntime(ReleaseRuntime.FRAMEWORK_NET_CORE_APP,arrayNameParts[1],
							arrayNameParts[0].Substring(indexRid+".Runtime.".Length));
						if(!elementTarget.TryGetProperty(jsonPropertyLibrary.Name,out System.Text.Json.JsonElement elementLibrary)) {
							continue;
						}
						foreach(string section in new[] { "runtime","native" }) {
							if(!elementLibrary.TryGetProperty(section,out System.Text.Json.JsonElement elementSection)) {
								continue;
							}
							foreach(System.Text.Json.JsonProperty jsonPropertyAsset in elementSection.EnumerateObject()) {
								dictionaryFiles[jsonPropertyAsset.Name.Split('/').Last()]=releaseRuntime;
							}
						}
					}
				}
			}
			catch(Exception ex) when(ex is System.Text.Json.JsonException || ex is KeyNotFoundException || ex is InvalidOperationException) {
				throw new InvalidDataException("The file "+pathDeps+" is not a .deps.json that names its runtime: "+ex.Message,ex);
			}
			return dictionaryFiles;
		}

		///<summary>The runtime part of the self-contained build in the folder (S3b-7, decision 20): its runtime files (GetRuntimeFileNames) with
		///their sizes and SHA-256, the version and the architectures (the program's first, then the helper's), and the key over them. Null for a
		///.NET Framework build (no runtime files). Throws InvalidDataException when the folder's runtime files are of more than one version (a
		///workstation must never mix runtime versions) or a named runtime file is missing.</summary>
		public static ReleaseRuntimePart GetRuntimePart(string folder) {
			Dictionary<string,ReleaseRuntime> dictionaryFiles=GetRuntimeFileNames(folder);
			if(dictionaryFiles.Count==0) {
				return null;
			}
			List<string> listVersions=dictionaryFiles.Values.Select(x => x.Version).Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
			if(listVersions.Count>1) {
				throw new InvalidDataException("The runtime files in "+folder+" are of more than one version ("+string.Join(", ",listVersions)
					+"). Run the setup, which carries the full runtime.");
			}
			ReleaseRuntimePart releaseRuntimePart=new ReleaseRuntimePart();
			releaseRuntimePart.Version=listVersions[0];
			//The program's architecture first (the files at the top of the folder), then the helper's.
			releaseRuntimePart.ListArchitectures=dictionaryFiles
				.OrderBy(x => x.Key.StartsWith(HELPER32_FOLDER_NAME+"\\",StringComparison.OrdinalIgnoreCase) ? 1 : 0)
				.Select(x => x.Value.Architecture).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			foreach(string relative in dictionaryFiles.Keys.OrderBy(x => x,StringComparer.OrdinalIgnoreCase)) {
				string path=Path.Combine(folder,relative);
				if(!File.Exists(path)) {
					throw new InvalidDataException("The runtime file "+relative+" is missing from "+folder+". Run the setup, which carries the full runtime.");
				}
				ReleaseManifestFile releaseManifestFile=new ReleaseManifestFile();
				releaseManifestFile.RelativePath=relative;
				releaseManifestFile.Size=new FileInfo(path).Length;
				releaseManifestFile.Sha256=ReleaseManifest.ComputeSha256File(path);
				releaseRuntimePart.ListFiles.Add(releaseManifestFile);
			}
			releaseRuntimePart.Key=releaseRuntimePart.ComputeKey();
			return releaseRuntimePart;
		}

		#endregion Runtime files (moved)

		#region Pull (moved)
		///<summary>The published release manifest, or null. Null with error "" when none is published. A manifest that does not parse or names another
		///product is null too, with error saying why: that is not "nothing published", and Decide refuses it (RefuseUnreadable).</summary>
		public static ReleaseManifest GetPublishedManifest(IReleaseRowSource releaseRowSource,out string error) {
			error="";
			string rawBase64=releaseRowSource.GetManifestBase64(isRuntime:false);
			if(rawBase64==null) {
				return null;
			}
			ReleaseManifest releaseManifest;
			try {
				releaseManifest=ReleaseManifest.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(rawBase64)));
			}
			catch(Exception ex) {
				error="The published release manifest is not readable: "+ex.Message;
				return null;
			}
			if(!releaseManifest.IsOurProduct()) {
				error="The published release manifest is for another product ("+releaseManifest.Product+").";
				return null;
			}
			return releaseManifest;
		}

		///<summary>The published runtime part (its manifest row, ForkReleasePartType.RuntimeManifest, S3b-7), or null. Null with error "" when none
		///is published; null with error saying why when the row does not parse (ReleaseRuntimePart.ParseManifest).</summary>
		public static ReleaseRuntimePart GetPublishedRuntimePart(IReleaseRowSource releaseRowSource,out string error) {
			error="";
			string rawBase64=releaseRowSource.GetManifestBase64(isRuntime:true);
			if(rawBase64==null) {
				return null;
			}
			try {
				return ReleaseRuntimePart.ParseManifest(Encoding.UTF8.GetString(Convert.FromBase64String(rawBase64)));
			}
			catch(Exception ex) {
				error="The published runtime part manifest is not readable: "+ex.Message;
				return null;
			}
		}

		///<summary>The runtime key of the installation folder (S3b-7): the runtime part its release manifest (ForkRelease.manifest, which
		///UpdateFileCopier writes after it checked every runtime file) names; for a folder without one (a fresh install by the setup) the key over its
		///runtime files (GetRuntimePart). "" when it has neither, or they cannot be read: then a pull downloads the runtime part.</summary>
		public static string GetInstalledRuntimeKey(string folderInstall) {
			if(string.IsNullOrEmpty(folderInstall) || !Directory.Exists(folderInstall)) {
				return "";
			}
			try {
				string pathManifest=Path.Combine(folderInstall,ReleaseManifest.FILE_NAME);
				if(File.Exists(pathManifest)) {
					ReleaseManifest releaseManifestInstalled=ReleaseManifest.Parse(File.ReadAllText(pathManifest));
					if(releaseManifestInstalled.RuntimePart!=null) {
						return releaseManifestInstalled.RuntimePart.Key;
					}
				}
				return GetRuntimePart(folderInstall)?.Key??"";
			}
			//InvalidDataException: mixed runtime versions, a missing runtime file or an unreadable .deps.json (GetRuntimePart). The pull then
			//downloads the runtime part, which repairs the folder.
			catch(Exception ex) when(ex is FormatException || ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) {
				return "";
			}
		}

		///<summary>Downloads the published release into the empty or missing folder and checks it: product name, archive SHA-256, only listed files,
		///safe paths, the archive's own manifest equal to the published one, and every file's size and SHA-256. On any problem IsOk is false and the
		///folder must not be used. With releaseIdentityRunning (the program passes its own), a release for another framework or architecture is
		///refused before anything is downloaded (GetRuntimeRefusal); null, or an identity without a runtime, skips that check.
		///A release with a runtime part (S3b-7): when its runtime key equals folderInstall's (GetInstalledRuntimeKey) only the program part is
		///downloaded, and the folder must hold no runtime file. Otherwise the runtime part is downloaded into the same folder too and checked in full
		///before anything is copied: its manifest row must be the one the program part names (key, version, architectures, archive SHA-256), its
		///archive must match that SHA-256, its own manifest inside must equal the published one, and every runtime file must have its size and
		///SHA-256, which give the key (IsRuntimeIncluded). A runtime file that does not belong to that one key fails the check, so nothing of it is
		///copied.</summary>
		public static ReleaseDownloadResult DownloadAndVerify(IReleaseRowSource releaseRowSource,string folderDest,ReleaseIdentity releaseIdentityRunning=null,
			string folderInstall=null)
		{
			ReleaseDownloadResult releaseDownloadResult=new ReleaseDownloadResult();
			ReleaseManifest releaseManifest=GetPublishedManifest(releaseRowSource,out string error);
			if(releaseManifest==null) {
				releaseDownloadResult.ListProblems.Add(error==""?"No release is published.":error);
				return releaseDownloadResult;
			}
			releaseDownloadResult.Manifest=releaseManifest;
			string refusalRuntime=GetRuntimeRefusal(releaseManifest,releaseIdentityRunning);
			if(refusalRuntime!="") {
				releaseDownloadResult.ListProblems.Add(refusalRuntime);
				return releaseDownloadResult;
			}
			List<string> listSegments=releaseRowSource.GetSegmentsBase64(isRuntime:false);
			byte[] arrayArchive;
			try {
				arrayArchive=JoinSegments(listSegments);
			}
			catch(Exception ex) {
				releaseDownloadResult.ListProblems.Add("The release archive is not readable: "+ex.Message);
				return releaseDownloadResult;
			}
			if(ReleaseManifest.ComputeSha256(arrayArchive)!=releaseManifest.ArchiveSha256.ToLowerInvariant()) {
				releaseDownloadResult.ListProblems.Add("The release archive does not match its SHA-256. It may be incomplete; publish it again from the "
					+"update server.");
				return releaseDownloadResult;
			}
			releaseDownloadResult.ListProblems.AddRange(ExtractArchive(arrayArchive,folderDest,releaseManifest));
			if(releaseDownloadResult.ListProblems.Count>0) {
				return releaseDownloadResult;
			}
			if(releaseManifest.RuntimePart!=null && GetInstalledRuntimeKey(folderInstall)!=releaseManifest.RuntimePart.Key) {
				releaseDownloadResult.IsRuntimeIncluded=true;
				releaseDownloadResult.ListProblems.AddRange(DownloadRuntimePart(releaseRowSource,folderDest,releaseManifest.RuntimePart));
				if(releaseDownloadResult.ListProblems.Count>0) {
					return releaseDownloadResult;
				}
			}
			releaseDownloadResult.ListProblems.AddRange(releaseManifest.VerifyFolder(folderDest,releaseDownloadResult.IsRuntimeIncluded));
			releaseDownloadResult.IsOk=releaseDownloadResult.ListProblems.Count==0;
			return releaseDownloadResult;
		}

		///<summary>Downloads the published runtime part into folderDest, beside the program part already there, and checks it against the runtime
		///part the program part names (releaseRuntimePartNeeded): the manifest row names the same key, version and architectures and archive SHA-256,
		///the joined segments match that SHA-256, and the archive holds only the listed runtime files and its own manifest, equal to the published one.
		///Writes the runtime part's manifest (ReleaseRuntimePart.MANIFEST_FILE_NAME) into the folder. Returns the problems found; the files' sizes
		///and SHA-256 are checked afterwards by ReleaseManifest.VerifyFolder.</summary>
		private static List<string> DownloadRuntimePart(IReleaseRowSource releaseRowSource,string folderDest,ReleaseRuntimePart releaseRuntimePartNeeded) {
			List<string> listProblems=new List<string>();
			ReleaseRuntimePart releaseRuntimePartPublished=GetPublishedRuntimePart(releaseRowSource,out string error);
			if(releaseRuntimePartPublished==null) {
				listProblems.Add((error=="" ? "The runtime part this release needs is not published." : error)
					+" Publish the release again from the update server.");
				return listProblems;
			}
			if(!releaseRuntimePartPublished.IsSameAs(releaseRuntimePartNeeded)
				|| releaseRuntimePartPublished.ArchiveSha256!=releaseRuntimePartNeeded.ArchiveSha256)
			{
				listProblems.Add("The published runtime part (.NET "+releaseRuntimePartPublished.Version+", key "
					+releaseRuntimePartPublished.Key.Substring(0,Math.Min(12,releaseRuntimePartPublished.Key.Length))+") is not the one this release needs (.NET "
					+releaseRuntimePartNeeded.Version+", key "+releaseRuntimePartNeeded.Key.Substring(0,Math.Min(12,releaseRuntimePartNeeded.Key.Length))
					+"). Publish the release again from the update server.");
				return listProblems;
			}
			byte[] arrayArchive;
			try {
				arrayArchive=JoinSegments(releaseRowSource.GetSegmentsBase64(isRuntime:true));
			}
			catch(Exception ex) {
				listProblems.Add("The runtime part's archive is not readable: "+ex.Message);
				return listProblems;
			}
			if(ReleaseManifest.ComputeSha256(arrayArchive)!=releaseRuntimePartNeeded.ArchiveSha256.ToLowerInvariant()) {
				listProblems.Add("The runtime part's archive does not match its SHA-256. It may be incomplete; publish the release again from the update "
					+"server.");
				return listProblems;
			}
			listProblems.AddRange(ExtractEntries(arrayArchive,folderDest,releaseRuntimePartNeeded.ListFiles,ReleaseRuntimePart.MANIFEST_FILE_NAME,
				releaseRuntimePartNeeded.SerializeManifest(includeArchiveHash:false),"runtime part"));
			if(listProblems.Count>0) {
				return listProblems;
			}
			File.WriteAllText(Path.Combine(folderDest,ReleaseRuntimePart.MANIFEST_FILE_NAME),releaseRuntimePartNeeded.SerializeManifest(),
				new UTF8Encoding(false));
			return listProblems;
		}

		///<summary>The segment rows' base64 joined into the archive bytes. Throws FormatException for a row that is not base64.</summary>
		private static byte[] JoinSegments(List<string> listSegmentsBase64) {
			using(MemoryStream memoryStream=new MemoryStream()) {
				foreach(string segmentBase64 in listSegmentsBase64) {
					byte[] arrayBytes=Convert.FromBase64String(segmentBase64??"");
					memoryStream.Write(arrayBytes,0,arrayBytes.Length);
				}
				return memoryStream.ToArray();
			}
		}

		///<summary>The largest manifest read from a release archive. A real one is a few hundred bytes per file.</summary>
		private const long MAX_MANIFEST_BYTES=16*1024*1024;

		///<summary>Extracts the release archive into folderDest, which is emptied first, and returns the problems found; none means every listed file
		///was written. Nothing is ever written outside folderDest: an entry with an unsafe path (absolute, a drive, "..", invalid characters), one
		///that appears twice, one the manifest does not list, or one that inflates beyond its listed size is refused, and the archive's own manifest
		///must equal the published one. File sizes and SHA-256 are checked afterwards by ReleaseManifest.VerifyFolder.</summary>
		public static List<string> ExtractArchive(byte[] arrayArchive,string folderDest,ReleaseManifest releaseManifest) {
			if(Directory.Exists(folderDest)) {
				Directory.Delete(folderDest,true);
			}
			Directory.CreateDirectory(folderDest);
			List<string> listProblems=ExtractEntries(arrayArchive,folderDest,releaseManifest.ListFiles,ReleaseManifest.FILE_NAME,
				releaseManifest.Serialize(includeArchiveHash:false),"release");
			if(listProblems.Count>0) {
				return listProblems;
			}
			File.WriteAllText(Path.Combine(folderDest,ReleaseManifest.FILE_NAME),releaseManifest.Serialize(),new UTF8Encoding(false));
			return listProblems;
		}

		///<summary>Extracts the entries of a release part's archive (the program part's or the runtime part's, what) into folderDest, which exists, and
		///returns the problems found: an entry with an unsafe path, one that appears twice, one that listFiles does not list, one that inflates beyond
		///its listed size, and an archive whose manifest entry (manifestFileName) is missing or differs from manifestExpected. Writes nothing outside
		///folderDest and does not write the manifest itself.</summary>
		private static List<string> ExtractEntries(byte[] arrayArchive,string folderDest,List<ReleaseManifestFile> listFiles,string manifestFileName,
			string manifestExpected,string what)
		{
			List<string> listProblems=new List<string>();
			Dictionary<string,ReleaseManifestFile> dictionaryListed=new Dictionary<string,ReleaseManifestFile>(StringComparer.OrdinalIgnoreCase);
			foreach(ReleaseManifestFile releaseManifestFile in listFiles) {
				dictionaryListed[releaseManifestFile.RelativePath.Replace('/','\\')]=releaseManifestFile;
			}
			HashSet<string> hashSetSeen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			string manifestInside=null;
			try {
				using(MemoryStream memoryStream=new MemoryStream(arrayArchive))
				using(ZipArchive zipArchive=new ZipArchive(memoryStream,ZipArchiveMode.Read)) {
					foreach(ZipArchiveEntry zipArchiveEntry in zipArchive.Entries) {
						if(ODZip.IsDirectory(zipArchiveEntry)) {
							continue;
						}
						string relative=zipArchiveEntry.FullName.Replace('/','\\');
						if(!ReleaseManifest.IsSafeRelativePath(relative)) {
							listProblems.Add("Unsafe path in the "+what+" archive: "+zipArchiveEntry.FullName);
							continue;
						}
						if(!hashSetSeen.Add(relative)) {
							listProblems.Add("In the "+what+" archive twice: "+relative);
							continue;
						}
						if(relative.Equals(manifestFileName,StringComparison.OrdinalIgnoreCase)) {
							manifestInside=Encoding.UTF8.GetString(ODZip.ReadEntry(zipArchiveEntry,MAX_MANIFEST_BYTES));
							continue;
						}
						if(!dictionaryListed.TryGetValue(relative,out ReleaseManifestFile releaseManifestFile)) {
							listProblems.Add("Not in the manifest: "+relative);
							continue;
						}
						string pathDest=ODZip.GetSafeExtractPath(folderDest,relative);
						if(pathDest==null) {
							listProblems.Add("Unsafe path in the "+what+" archive: "+zipArchiveEntry.FullName);
							continue;
						}
						Directory.CreateDirectory(Path.GetDirectoryName(pathDest));
						try {
							using(Stream stream=zipArchiveEntry.Open())
							using(FileStream fileStream=new FileStream(pathDest,FileMode.Create,FileAccess.Write)) {
								ODZip.CopyBounded(stream,fileStream,releaseManifestFile.Size);
							}
						}
						catch(ODZip.EntryTooLargeException) {
							File.Delete(pathDest);
							listProblems.Add("Larger in the "+what+" archive than the manifest says: "+relative);
						}
					}
				}
			}
			catch(Exception ex) when(ex is InvalidDataException || ex is ODZip.EntryTooLargeException) {
				//A corrupt archive, or a manifest entry that inflates beyond MAX_MANIFEST_BYTES.
				listProblems.Add("The "+what+" archive is not a readable zip archive: "+ex.Message);
				return listProblems;
			}
			if(manifestInside==null) {
				listProblems.Add("The "+what+" archive has no manifest.");
				return listProblems;
			}
			if(manifestInside!=manifestExpected) {
				listProblems.Add("The manifest inside the "+what+" archive differs from the published manifest.");
				return listProblems;
			}
			return listProblems;
		}
		#endregion Pull (moved)
	}
}
