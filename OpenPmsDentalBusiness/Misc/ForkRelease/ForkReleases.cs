// Publishing a fork release to the database and pulling it on the other workstations (decoupling plan Phase 4, backlog Risk R1).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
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
		///<summary>True when the download folder holds the runtime part too (its files and ReleaseRuntimePart.MANIFEST_FILE_NAME), because the
		///published runtime key differs from this workstation's (S3b-7). False when the program part alone was downloaded.</summary>
		public bool IsRuntimeIncluded;
	}

	///<summary>The fork's own release channel. The update server stores its binaries in the program's release table forkreleasepart (FORK-ROWS;
	///ForkReleaseParts: the program part's manifest and segments, and the runtime part's), with a manifest that names our product and the SHA-256 of the archive and of every file. Other
	///workstations pull that release on startup through UpdateFileCopier. Open Dental's UpdateFiles rows are never read, and there is never a
	///downgrade prompt. See docs/develop/release-process.md.</summary>
	public class ForkReleases {
		///<summary>Bytes of archive per segment row. 786,432 bytes is 1MB of base64, well under the default max_allowed_packet.</summary>
		public const int SEGMENT_BYTES=786432;
		///<summary>Sub folders of the installation folder that are published too (not recursive), the same ones UpdateFileCopier copies. Helper32 is
		///the 32-bit helper program with its own x86 runtime (S3a-13, decision 20; its runtime files belong to the runtime part, S3b-7).</summary>
		public static readonly List<string> ListSpecialDirs=new List<string>() {
			"OpenDentalReplicationService",
			HELPER32_FOLDER_NAME,
		};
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
		};
		///<summary>Files that an earlier release put in the installation folder and this one no longer ships. UpdateFileCopier copies a release over
		///the installation folder and never deletes a file, so a workstation updated from such a release keeps them; no assembly references them,
		///so nothing loads them. They are never published again (ShouldPublishFile), so a workstation that still has one cannot pass it on. Setup
		///deletes each one on an upgrade ([InstallDelete] in installer\OpenPmsDental.iss) and Build-Release.ps1 refuses to stage one; ReleaseFlowTests
		///checks both lists against this one.</summary>
		public static readonly List<string> ListRetiredFiles=new List<string>() {
			ProgramNames.LegacyCloudDllFileName,//The storage library of v0.0, renamed on 2026-11-02.
			//Libraries of v0.0 that the tier 1 library updates removed (2026-11-02).
			"Tamir.SharpSSH.dll",//SharpSSH, replaced by SSH.NET.
			"Org.Mentalis.Security.dll",//SharpSSH's cryptography library.
			"DiffieHellman.dll",//SharpSSH's key exchange library.
			"OpenPop.dll",//OpenPop.NET, replaced by MailKit's POP3 client.
			"Dicom.Core.dll",//fo-dicom 4, replaced by the in-house DICOM reader (2026-11-02).
			"Dicom.Native.dll",//fo-dicom 4's native codecs.
			"NDde.dll",//NDde (its licence does not fit the GPL), removed on 2026-11-07; the DentX, Dexis Integrator and Vipersoft links use CodeBase.ODDdeClient (2026-11-08).
			//PDFsharp and MigraDoc 1.2, which 6.5 replaces under other file names (2026-11-02).
			"PdfSharp.dll",
			"PdfSharp.Charting.dll",
			"MigraDoc.Rendering.dll",
			//NHunspell and its native Hunspell, replaced by the managed WeCantSpell.Hunspell (2026-11-02).
			"NHunspell.dll",
			"Hunspellx86.dll",
			//SharpDX and the Tao Framework, the libraries of the DirectX and OpenGL tooth charts that TC-9a retired; the WPF 3D chart needs neither
			//them nor the DirectX End-User Runtime (TC-9b, 2026-11-15).
			"SharpDX.dll",
			"SharpDX.Direct3D9.dll",
			"SharpDX.Mathematics.dll",
			"Tao.OpenGl.dll",
			"Tao.Platform.Windows.dll",
			//The .NET Framework settings files of the programs (S3b-7): on .NET the SDK writes <name>.dll.config instead, and the helper moved into
			//Helper32\ without one.
			ProgramNames.ExeFileName+".config",
			"ServiceManager.exe.config",
			ProgramNames.DbSettingsExeFileName+".config",
			"OpenPmsDentalHelper32.exe.config",
			//Packages of the .NET Framework build whose types are part of .NET 10, so the restore prunes them and nothing ships them (S3b-7). The
			//other packages the .NET Framework build shipped for the same reason (System.Memory.dll, System.Text.Json.dll and others) are not
			//retired: the runtime part has files of those names.
			"Microsoft.Bcl.AsyncInterfaces.dll",
			"Microsoft.Bcl.Cryptography.dll",
		};
		///<summary>Key of the AssemblyMetadata attribute that holds the build time of OpenPmsDental.exe (written by OpenPmsDental.csproj).</summary>
		public const string BUILD_UTC_METADATA_KEY="ForkBuildUtc";
		private static ReleaseIdentity _releaseIdentityRunning;

		#region Identity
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

		///<summary>The running program's identity: release version and build time from OpenPmsDental.exe, and build id of the installation folder.
		///Computed once.</summary>
		public static ReleaseIdentity GetRunningIdentity() {
			if(_releaseIdentityRunning==null) {
				ReleaseIdentity releaseIdentity=new ReleaseIdentity();
				releaseIdentity.ReleaseVersion=ForkVersions.GetReleaseVersion();
				releaseIdentity.BuildId=ComputeBuildId(AppDomain.CurrentDomain.BaseDirectory);
				releaseIdentity.BuildUtc=GetBuildUtc();
				releaseIdentity.Runtime=ReleaseRuntime.GetRunning();
				_releaseIdentityRunning=releaseIdentity;
			}
			return _releaseIdentityRunning;
		}

		///<summary>The build time (UTC) that OpenPmsDental.csproj stamps into OpenPmsDental.exe as [assembly: AssemblyMetadata("ForkBuildUtc",...)] each time
		///the program is compiled. Reads the given assembly, else the entry assembly. DateTime.MinValue when it has no readable stamp.</summary>
		public static DateTime GetBuildUtc(Assembly assembly=null) {
			assembly=assembly??Assembly.GetEntryAssembly();
			if(assembly==null) {
				return DateTime.MinValue;
			}
			AssemblyMetadataAttribute assemblyMetadataAttribute=assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
				.FirstOrDefault(x => x.Key==BUILD_UTC_METADATA_KEY);
			return ParseBuildUtc(assemblyMetadataAttribute?.Value);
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
		#endregion Identity

		#region Decision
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
			int compare=ForkVersions.CompareReleaseVersions(releaseManifestPublished.ReleaseVersion,releaseIdentityRunning.ReleaseVersion);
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

		///<summary>The question Recopy asks before it replaces a published manifest that is not readable (S3a-10f, the owner's decision of
		///2026-11-15), or "" when it does not offer that: only on the named update server (WebServiceServerName is this computer), only for a
		///manifest that is not readable or names another product (Decide's RefuseUnreadable: a null manifest with an error), and never in a silent
		///run, so it is never automatic. Every other computer, and the blank WebServiceServerName, keeps refusing it as before.</summary>
		public static string GetReplaceUnreadableQuestion(ReleaseManifest releaseManifestPublished,string errorPublished,
			ReleaseIdentity releaseIdentityRunning,UpdateServerRole updateServerRole,bool isSilent)
		{
			if(isSilent || updateServerRole!=UpdateServerRole.ThisComputer || releaseManifestPublished!=null || string.IsNullOrEmpty(errorPublished)) {
				return "";
			}
			return errorPublished+"\r\n\r\n"
				+"This computer is the update server. Replace the published release with this build?\r\n"
				+"Yes deletes the published release from the database (the release manifest and its archive: the program part's rows of the release "
				+"table forkreleasepart, and their copy in the documentmisc rows of types "+(int)DocumentMiscType.ForkReleaseManifest+" and "
				+(int)DocumentMiscType.ForkReleaseSegment+" that earlier releases read) and publishes this build, "
				+releaseIdentityRunning+", as for a first release. The other workstations then update to this build when they start.\r\n"
				+"If a newer version of the program published that release (a newer version installed on another computer), click No: Yes would "
				+"replace that release with this older build. Click Yes only when the person who looks after the program has looked at it.\r\n"
				+"No changes nothing.";
		}

		///<summary>The line the startup message of RefuseUnreadable gets on the named update server, where Recopy offers to replace the manifest
		///(GetReplaceUnreadableQuestion); "" wherever it does not.</summary>
		public static string GetReplaceUnreadableHint(ReleaseManifest releaseManifestPublished,string errorPublished,UpdateServerRole updateServerRole) {
			if(GetReplaceUnreadableQuestion(releaseManifestPublished,errorPublished,new ReleaseIdentity(),updateServerRole,isSilent:false)=="") {
				return "";
			}
			return "This computer is the update server. Once that has been looked at, Recopy in Update Setup offers to replace the published "
				+"release with this build.";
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
		#endregion Decision

		#region Publish
		///<summary>True for files of the installation folder that are published. Local settings, logs and files a plugin marks with a double underscore
		///stay local (the same rules Open Dental used for its update files). Files an earlier release shipped and this one does not
		///(ListRetiredFiles) are never published.</summary>
		public static bool ShouldPublishFile(string fileName) {
			if(fileName.In(ProgramNames.ConfigFileName,ProgramNames.MiddleTierConfigFileName,"ProximitySettings.txt",
				ProgramNames.ReplicationServiceConfigFileName,
				ReleaseManifest.FILE_NAME,ReleaseRuntimePart.MANIFEST_FILE_NAME,"Manifest.txt"))
			{
				return false;
			}
			if(ListRetiredFiles.Contains(fileName,StringComparer.OrdinalIgnoreCase)) {
				return false;
			}
			if(fileName.StartsWith("openlog",StringComparison.OrdinalIgnoreCase) || fileName.Contains("__")) {
				return false;
			}
			return true;
		}

		///<summary>Lists the files of the installation folder that a release's program part contains, as paths relative to the folder. The runtime
		///files (GetRuntimeFileNames: what the .deps.json files of a self-contained build name from the runtime packs) are left out: they are the
		///runtime part, published apart (S3b-7). A .NET Framework build has none.</summary>
		public static List<string> GetReleaseFiles(string folder) {
			HashSet<string> hashSetRuntime=new HashSet<string>(GetRuntimeFileNames(folder).Keys,StringComparer.OrdinalIgnoreCase);
			List<string> listRelative=new List<string>();
			foreach(string path in Directory.GetFiles(folder)) {
				string name=Path.GetFileName(path);
				if(ShouldPublishFile(name) && !hashSetRuntime.Contains(name)) {
					listRelative.Add(name);
				}
			}
			foreach(string specialDir in ListSpecialDirs) {
				string folderSpecial=Path.Combine(folder,specialDir);
				if(!Directory.Exists(folderSpecial)) {
					continue;
				}
				foreach(string path in Directory.GetFiles(folderSpecial)) {
					string name=Path.GetFileName(path);
					if(ShouldPublishFile(name) && !hashSetRuntime.Contains(specialDir+"\\"+name)) {
						listRelative.Add(specialDir+"\\"+name);
					}
				}
			}
			return listRelative.OrderBy(x => x,StringComparer.OrdinalIgnoreCase).ToList();
		}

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

		///<summary>Builds the zipped archive of the runtime part: every runtime file under its relative path ('/' separators), then the runtime part's
		///manifest without the archive hash (ReleaseRuntimePart.MANIFEST_FILE_NAME). Sets the part's ArchiveSha256 and returns the archive. Each file
		///is read once and must still have the size and SHA-256 the part lists.</summary>
		public static byte[] BuildRuntimeArchive(string folder,ReleaseRuntimePart releaseRuntimePart) {
			byte[] arrayArchive;
			using(MemoryStream memoryStream=new MemoryStream()) {
				using(ZipArchive zipArchive=new ZipArchive(memoryStream,ZipArchiveMode.Create,leaveOpen:true)) {
					foreach(ReleaseManifestFile releaseManifestFile in releaseRuntimePart.ListFiles.OrderBy(x => x.RelativePath,StringComparer.OrdinalIgnoreCase)) {
						byte[] arrayBytes=File.ReadAllBytes(Path.Combine(folder,releaseManifestFile.RelativePath));
						if(arrayBytes.LongLength!=releaseManifestFile.Size || ReleaseManifest.ComputeSha256(arrayBytes)!=releaseManifestFile.Sha256) {
							throw new InvalidDataException("The runtime file "+releaseManifestFile.RelativePath+" changed while the release was built.");
						}
						ODZip.AddEntry(zipArchive,releaseManifestFile.RelativePath.Replace('\\','/'),arrayBytes);
					}
					ODZip.AddEntry(zipArchive,ReleaseRuntimePart.MANIFEST_FILE_NAME,
						Encoding.UTF8.GetBytes(releaseRuntimePart.SerializeManifest(includeArchiveHash:false)));
				}
				arrayArchive=memoryStream.ToArray();
			}
			releaseRuntimePart.ArchiveSha256=ReleaseManifest.ComputeSha256(arrayArchive);
			return arrayArchive;
		}

		///<summary>Builds the manifest and zipped archive for the files of the folder. The archive holds the files and a copy of the manifest without
		///the archive hash; the returned manifest has it. With releaseRuntimePart (S3b-7, a self-contained build: GetRuntimePart, with its
		///ArchiveSha256 set), the manifest names the runtime part the release needs (its five lines) and the Runtime line its runtime: the version
		///and the program's architecture of its files. The runtime files are never in this archive (GetReleaseFiles).</summary>
		public static ReleaseManifest BuildRelease(string folder,ReleaseIdentity releaseIdentity,string publishedBy,DateTime dateTimeUtc,
			out byte[] arrayArchive,ReleaseRuntimePart releaseRuntimePart=null)
		{
			ReleaseManifest releaseManifest=new ReleaseManifest();
			releaseManifest.ReleaseVersion=releaseIdentity.ReleaseVersion;
			releaseManifest.BuildId=releaseIdentity.BuildId;
			releaseManifest.BuildUtc=releaseIdentity.BuildUtc;
			releaseManifest.CompatVersion=ForkVersions.CompatVersion.ToString(4);
			releaseManifest.PublishedUtc=new DateTime(dateTimeUtc.Year,dateTimeUtc.Month,dateTimeUtc.Day,dateTimeUtc.Hour,dateTimeUtc.Minute,
				dateTimeUtc.Second,DateTimeKind.Utc);
			releaseManifest.PublishedBy=publishedBy??"";
			//A build for any other runtime than .NET Framework 4.8 x86 names its runtime, so a workstation on the bridge release refuses it ("run the
			//new setup") instead of reading it as one of its own. A bridge release writes no Runtime line, as before. S3b-7 adds the runtime part.
			if(releaseIdentity.Runtime!=null && !releaseIdentity.Runtime.IsSameFrameworkAndArchitecture(ReleaseRuntime.NetFramework48X86)) {
				releaseManifest.Runtime=releaseIdentity.Runtime;
			}
			if(releaseRuntimePart!=null) {
				//The runtime the release's files carry (S3b-7): what a workstation that pulls it will run on.
				releaseManifest.Runtime=new ReleaseRuntime(ReleaseRuntime.FRAMEWORK_NET_CORE_APP,releaseRuntimePart.Version,
					releaseRuntimePart.ListArchitectures[0]);
				releaseManifest.RuntimePart=releaseRuntimePart;
			}
			//The archive layout: every file under its relative path with '/' separators, in GetReleaseFiles order, then the manifest at the root.
			using(MemoryStream memoryStream=new MemoryStream()) {
				using(ZipArchive zipArchive=new ZipArchive(memoryStream,ZipArchiveMode.Create,leaveOpen:true)) {
					foreach(string relative in GetReleaseFiles(folder)) {
						string path=Path.Combine(folder,relative);
						byte[] arrayBytes=File.ReadAllBytes(path);//Read once, so the hash and the archive hold the same bytes.
						ReleaseManifestFile releaseManifestFile=new ReleaseManifestFile();
						releaseManifestFile.RelativePath=relative;
						releaseManifestFile.Size=arrayBytes.LongLength;
						releaseManifestFile.Sha256=ReleaseManifest.ComputeSha256(arrayBytes);
						releaseManifest.ListFiles.Add(releaseManifestFile);
						ODZip.AddEntry(zipArchive,relative.Replace('\\','/'),arrayBytes);
					}
					ODZip.AddEntry(zipArchive,ReleaseManifest.FILE_NAME,Encoding.UTF8.GetBytes(releaseManifest.Serialize(includeArchiveHash:false)));
				}
				arrayArchive=memoryStream.ToArray();
			}
			releaseManifest.ArchiveSha256=ReleaseManifest.ComputeSha256(arrayArchive);
			return releaseManifest;
		}

		///<summary>Publishes the files of the folder as the current release: stores the archive segments and the manifest, then sets the
		///ForkProgramVersion marker. Direct connection only. Callers set UpdateInProgressOnComputerName around it so other workstations wait.
		///A self-contained build (S3b-7, decision 20) is published in two parts. The runtime part (GetRuntimePart: the runtime files of both
		///architectures) is written first, and only when its key differs from the published runtime part's (ForkReleaseParts.Replace, its
		///manifest last); with the same key no runtime row is written and the program part names the published one. Then the program part, its
		///manifest last, as before. A .NET Framework build has no runtime part and writes no runtime row.</summary>
		public static ReleaseManifest Publish(string folder,ReleaseIdentity releaseIdentity,string publishedBy,DateTime? dateTimeUtc=null) {
			Meth.NoCheckMiddleTierRole();
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				//The whole archive would travel as one Middle Tier payload. Publishing stays a direct-connection operation, as before S0-T.
				throw new ApplicationException("Releases can only be published over a direct database connection.");
			}
			ReleaseRuntimePart releaseRuntimePart=GetRuntimePart(folder);
			List<string> listRuntimeSegments=null;//The runtime part's rows when this publish wrote them.
			if(releaseRuntimePart!=null) {
				ReleaseRuntimePart releaseRuntimePartPublished=GetPublishedRuntimePart(out string errorRuntime);
				if(releaseRuntimePartPublished!=null && releaseRuntimePartPublished.IsSameAs(releaseRuntimePart)) {
					releaseRuntimePart.ArchiveSha256=releaseRuntimePartPublished.ArchiveSha256;//Unchanged: no runtime row is written.
				}
				else {
					byte[] arrayRuntime=BuildRuntimeArchive(folder,releaseRuntimePart);
					listRuntimeSegments=SplitSegments(arrayRuntime);
					ForkReleaseParts.Replace(isRuntime:true,Convert.ToBase64String(Encoding.UTF8.GetBytes(releaseRuntimePart.SerializeManifest())),
						listRuntimeSegments);
				}
			}
			byte[] arrayArchive;
			ReleaseManifest releaseManifest=BuildRelease(folder,releaseIdentity,publishedBy,dateTimeUtc??DateTime.UtcNow,out arrayArchive,releaseRuntimePart);
			string manifestBase64=Convert.ToBase64String(Encoding.UTF8.GetBytes(releaseManifest.Serialize()));
			List<string> listSegments=SplitSegments(arrayArchive);
			ForkReleaseParts.Replace(isRuntime:false,manifestBase64,listSegments);
			releaseManifest.PublishWarning=PublishForOlderReleases(releaseRuntimePart,listRuntimeSegments,manifestBase64,listSegments);
			ForkVersions.SetMarker(ForkVersions.PREF_FORK_PROGRAM_VERSION,FormatProgramVersion(releaseIdentity));
			return releaseManifest;
		}

		///<summary>FORK-ROWS-1's window (docs/specs/fork-rows.md, section 4.5): releases before FORK-ROWS look for their update in documentmisc (types
		///100 to 103), so the same rows are written there too, after forkreleasepart, which is the release. The runtime part is written there only
		///when documentmisc's own runtime part is not the one the program part names (its key and archive SHA-256), with the very rows
		///forkreleasepart holds, so both name the same archive. A failure here does not undo the publish: returns why, for the person publishing,
		///"" when both tables hold the release. FORK-ROWS-2 removes this.</summary>
		private static string PublishForOlderReleases(ReleaseRuntimePart releaseRuntimePart,List<string> listRuntimeSegments,string manifestBase64,
			List<string> listSegments)
		{
			try {
				if(releaseRuntimePart!=null) {
					ReleaseRuntimePart releaseRuntimePartOld=null;
					DocumentMisc documentMiscRuntime=DocumentMiscs.GetForkRuntimeManifest();
					if(documentMiscRuntime!=null) {
						try {
							releaseRuntimePartOld=ReleaseRuntimePart.ParseManifest(Encoding.UTF8.GetString(Convert.FromBase64String(documentMiscRuntime.RawBase64??"")));
						}
						catch(FormatException) {
							releaseRuntimePartOld=null;//Not readable: written again below.
						}
					}
					if(releaseRuntimePartOld==null || !releaseRuntimePartOld.IsSameAs(releaseRuntimePart)
						|| releaseRuntimePartOld.ArchiveSha256!=releaseRuntimePart.ArchiveSha256)
					{
						ForkReleasePart forkReleasePartRuntime=ForkReleaseParts.GetManifest(isRuntime:true);
						if(forkReleasePartRuntime==null) {
							return "The runtime part is not in the new release table, so it was not written for computers on earlier releases.";
						}
						List<string> listRuntime=listRuntimeSegments??ForkReleaseParts.GetSegments(isRuntime:true).Select(x => x.RawBase64).ToList();
						DocumentMiscs.ReplaceForkRuntime(forkReleasePartRuntime.RawBase64,listRuntime);
					}
				}
				DocumentMiscs.ReplaceForkRelease(manifestBase64,listSegments);
				return "";
			}
			catch(Exception ex) when(ex is MySqlConnector.MySqlException || ex is InvalidOperationException) {
				return "The release is published, but writing it where earlier releases look for it failed ("+ex.Message+"). Computers on releases "
					+"before this one cannot update until Recopy in Update Setup writes it again.";
			}
		}

		///<summary>The archive as base64 segments of SEGMENT_BYTES bytes each, the rows of a release part.</summary>
		private static List<string> SplitSegments(byte[] arrayArchive) {
			List<string> listSegments=new List<string>();
			for(int offset=0;offset<arrayArchive.Length;offset+=SEGMENT_BYTES) {
				int length=Math.Min(SEGMENT_BYTES,arrayArchive.Length-offset);
				listSegments.Add(Convert.ToBase64String(arrayArchive,offset,length));
			}
			return listSegments;
		}

		///<summary>Recopy over a published manifest that is not readable (S3a-10f, docs/port-notes/S3a-10.md section 12). When
		///GetReplaceUnreadableQuestion offers it (the named update server, a manifest Decide refuses as RefuseUnreadable, not silent), asks
		///funcConfirm with that question; on Yes it reads the manifest again, and only when it is still unreadable for the same reason it replaces
		///the program part's rows (ForkReleaseParts, and their copy in documentmisc for earlier releases) with this build through Publish (as for a
		///first release: Publish deletes every row of the part and writes the new ones) and writes a security log entry. funcConfirm is the seam the program answers with a Yes/No box
		///whose default is No, and the tests answer themselves. funcRunPublish runs the publish (the program wraps it with
		///UpdateInProgressOnComputerName and its progress window, and returns null when it failed); null runs Publish directly. Nothing is asked and
		///nothing changes for NotOffered, Declined and Changed.</summary>
		public static ReleaseReplaceResult ReplaceUnreadableRelease(string folder,ReleaseIdentity releaseIdentity,string publishedBy,string compName,
			UpdateServerRole updateServerRole,bool isSilent,Func<string,bool> funcConfirm,
			Func<Func<ReleaseManifest>,ReleaseManifest> funcRunPublish=null,DateTime? dateTimeUtc=null)
		{
			Meth.NoCheckMiddleTierRole();
			ReleaseReplaceResult releaseReplaceResult=new ReleaseReplaceResult();
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return releaseReplaceResult;//Releases are published over a direct connection only (Publish); Recopy then refuses as before.
			}
			ReleaseManifest releaseManifestPublished=GetPublishedManifest(out string errorPublished);
			string question=GetReplaceUnreadableQuestion(releaseManifestPublished,errorPublished,releaseIdentity,updateServerRole,isSilent);
			if(question=="" || funcConfirm==null) {
				return releaseReplaceResult;
			}
			if(!funcConfirm(question)) {
				releaseReplaceResult.Outcome=ReleaseReplaceOutcome.Declined;
				return releaseReplaceResult;
			}
			ReleaseManifest releaseManifestNow=GetPublishedManifest(out string errorNow);
			if(releaseManifestNow!=null || errorNow!=errorPublished) {
				releaseReplaceResult.Outcome=ReleaseReplaceOutcome.Changed;
				releaseReplaceResult.Message="The published release changed while the question was shown, so nothing was replaced. Click Recopy again "
					+"to see what is published now.";
				return releaseReplaceResult;
			}
			Func<ReleaseManifest> funcPublish=() => Publish(folder,releaseIdentity,publishedBy,dateTimeUtc);
			ReleaseManifest releaseManifest=funcRunPublish==null ? funcPublish() : funcRunPublish(funcPublish);
			if(releaseManifest==null) {
				releaseReplaceResult.Outcome=ReleaseReplaceOutcome.Failed;
				return releaseReplaceResult;
			}
			SecurityLog securityLog=new SecurityLog();
			securityLog.PermType=EnumPermType.UpdateInstall;
			securityLog.UserNum=Security.CurUser?.UserNum??0;
			securityLog.LogDateTime=DateTime.Now;
			securityLog.LogText="Recopy on the update server replaced a published release manifest that was not readable ("+errorPublished
				.Replace("\r"," ").Replace("\n"," ")+"). Release "+releaseIdentity+" published as for a first release with "+releaseManifest.ListFiles.Count
				+" files.";
			securityLog.CompName=compName??"";
			SecurityLogs.MakeLogEntry(securityLog);
			releaseReplaceResult.Outcome=ReleaseReplaceOutcome.Replaced;
			releaseReplaceResult.Manifest=releaseManifest;
			return releaseReplaceResult;
		}
		#endregion Publish

		#region Pull
		///<summary>The published release manifest, or null. Null with error "" when none is published. A manifest that does not parse or names another
		///product is null too, with error saying why: that is not "nothing published", and Decide refuses it (RefuseUnreadable).</summary>
		public static ReleaseManifest GetPublishedManifest(out string error) {
			error="";
			ForkReleasePart forkReleasePart=ForkReleaseParts.GetManifest(isRuntime:false);
			if(forkReleasePart==null) {
				return null;
			}
			ReleaseManifest releaseManifest;
			try {
				releaseManifest=ReleaseManifest.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(forkReleasePart.RawBase64??"")));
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
		public static ReleaseRuntimePart GetPublishedRuntimePart(out string error) {
			error="";
			ForkReleasePart forkReleasePart=ForkReleaseParts.GetManifest(isRuntime:true);
			if(forkReleasePart==null) {
				return null;
			}
			try {
				return ReleaseRuntimePart.ParseManifest(Encoding.UTF8.GetString(Convert.FromBase64String(forkReleasePart.RawBase64??"")));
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

		///<summary>The published manifest (for its build time and runtime), or, when it is missing or another build's, a manifest with only the
		///release version and build id of the ForkProgramVersion marker, whose build order is then unknown. Null when the published manifest is not
		///readable or names another product: this workstation can neither pull nor publish then (RefuseUnreadable), so MayRunUnpublishedBuild lets it
		///keep running.</summary>
		public static ReleaseManifest GetPublishedManifestOrMarker(ReleaseIdentity releaseIdentityMarker) {
			ReleaseManifest releaseManifest=GetPublishedManifest(out string error);
			if(releaseManifest==null && error!="") {
				return null;
			}
			if(releaseManifest!=null && releaseManifest.BuildId==releaseIdentityMarker.BuildId) {
				return releaseManifest;
			}
			releaseManifest=new ReleaseManifest();
			releaseManifest.ReleaseVersion=releaseIdentityMarker.ReleaseVersion;
			releaseManifest.BuildId=releaseIdentityMarker.BuildId;
			return releaseManifest;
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
		public static ReleaseDownloadResult DownloadAndVerify(string folderDest,ReleaseIdentity releaseIdentityRunning=null,string folderInstall=null) {
			ReleaseDownloadResult releaseDownloadResult=new ReleaseDownloadResult();
			ReleaseManifest releaseManifest=GetPublishedManifest(out string error);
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
			List<ForkReleasePart> listSegments=ForkReleaseParts.GetSegments(isRuntime:false);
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
				releaseDownloadResult.ListProblems.AddRange(DownloadRuntimePart(folderDest,releaseManifest.RuntimePart));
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
		private static List<string> DownloadRuntimePart(string folderDest,ReleaseRuntimePart releaseRuntimePartNeeded) {
			List<string> listProblems=new List<string>();
			ReleaseRuntimePart releaseRuntimePartPublished=GetPublishedRuntimePart(out string error);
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
				arrayArchive=JoinSegments(ForkReleaseParts.GetSegments(isRuntime:true));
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
		private static byte[] JoinSegments(List<ForkReleasePart> listSegments) {
			using(MemoryStream memoryStream=new MemoryStream()) {
				foreach(ForkReleasePart forkReleasePart in listSegments) {
					byte[] arrayBytes=Convert.FromBase64String(forkReleasePart.RawBase64??"");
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
		#endregion Pull

		#region File copier
		///<summary>The sub folder of the program's temp folder that UpdateFileCopier runs from during a pull (PrefL.OpenFileCopier). It holds only
		///the copier's own files (CopyFileCopier), never the program's, because the copier replaces the program's files while it runs.</summary>
		public const string FILE_COPIER_FOLDER_NAME="ForkReleaseCopier";
		///<summary>What UpdateFileCopier needs beside its exe, by the ending of the file name after "UpdateFileCopier": its .NET Framework settings
		///(.exe.config, which a release does not ship today: the copier runs without it), and the files of a .NET program (.dll, .runtimeconfig.json,
		///.deps.json; the .exe is then the apphost), so a pull of the .NET 10 release starts a copier that runs (S3a-10 (iii), S3b-7, which adds the
		///runtime files). ReleaseFlowTests checks that every file the copier's build writes, apart from symbols, is one of these.</summary>
		public static readonly List<string> ListFileCopierEndings=new List<string>() {
			".exe",
			".exe.config",
			".dll",
			".runtimeconfig.json",
			".deps.json",
		};

		///<summary>The names of UpdateFileCopier's files in the folder (ListFileCopierEndings), the exe first. Throws FileNotFoundException when the
		///folder has no UpdateFileCopier.exe.</summary>
		public static List<string> GetFileCopierFiles(string folder) {
			string baseName=Path.GetFileNameWithoutExtension(ProgramNames.UpdateFileCopierExeFileName);
			if(!File.Exists(Path.Combine(folder,ProgramNames.UpdateFileCopierExeFileName))) {
				throw new FileNotFoundException(ProgramNames.UpdateFileCopierExeFileName+" is not in "+folder+".",
					Path.Combine(folder,ProgramNames.UpdateFileCopierExeFileName));
			}
			List<string> listFileNames=new List<string>();
			foreach(string ending in ListFileCopierEndings) {
				if(File.Exists(Path.Combine(folder,baseName+ending))) {
					listFileNames.Add(baseName+ending);
				}
			}
			return listFileNames;
		}

		///<summary>Copies every file UpdateFileCopier needs (GetFileCopierFiles) from folderSource into folderDest, which is emptied first, so it
		///never mixes the files of two copiers. Returns the path of the copied exe. Throws when the exe is missing or a file cannot be copied (an
		///earlier copier still running from folderDest, for example).
		///With folderRuntime (S3b-7: the .NET 10 copier is self-contained and runs on the x64 runtime beside it), the runtime files that the
		///copier's .deps.json names are copied too, from folderRuntime: the download folder when the pull brought a new runtime part, otherwise the
		///program folder, whose runtime then has the same version. So the copier runs from the temp folder on one x64 runtime and holds no file of
		///the program folder. Throws InvalidDataException when the copier names another runtime version than folderRuntime's program
		///(ProgramNames.ProcessName.deps.json there), and FileNotFoundException when a runtime file it names is missing.</summary>
		public static string CopyFileCopier(string folderSource,string folderDest,string folderRuntime=null) {
			List<string> listFileNames=GetFileCopierFiles(folderSource);
			Dictionary<string,ReleaseRuntime> dictionaryRuntime=new Dictionary<string,ReleaseRuntime>(StringComparer.OrdinalIgnoreCase);
			string baseName=Path.GetFileNameWithoutExtension(ProgramNames.UpdateFileCopierExeFileName);
			string pathDepsCopier=Path.Combine(folderSource,baseName+".deps.json");
			if(folderRuntime!=null && File.Exists(pathDepsCopier)) {
				dictionaryRuntime=ReadDepsRuntimeFiles(pathDepsCopier);
				string pathDepsProgram=Path.Combine(folderRuntime,ProgramNames.ProcessName+".deps.json");
				if(dictionaryRuntime.Count>0 && File.Exists(pathDepsProgram)) {
					List<string> listVersionsProgram=ReadDepsRuntimeFiles(pathDepsProgram).Values.Select(x => x.Version).Distinct().ToList();
					List<string> listVersionsCopier=dictionaryRuntime.Values.Select(x => x.Version).Distinct().ToList();
					if(listVersionsProgram.Count>0 && !listVersionsCopier.SequenceEqual(listVersionsProgram)) {
						throw new InvalidDataException("The update file copier runs on .NET "+string.Join(", ",listVersionsCopier)+", but the runtime files in "
							+folderRuntime+" are .NET "+string.Join(", ",listVersionsProgram)+". Nothing was copied; run the setup, which carries the full runtime.");
					}
				}
			}
			if(Directory.Exists(folderDest)) {
				Directory.Delete(folderDest,true);
			}
			Directory.CreateDirectory(folderDest);
			foreach(string fileName in listFileNames) {
				File.Copy(Path.Combine(folderSource,fileName),Path.Combine(folderDest,fileName),false);
			}
			foreach(string fileName in dictionaryRuntime.Keys.OrderBy(x => x,StringComparer.OrdinalIgnoreCase)) {
				string pathRuntime=Path.Combine(folderRuntime,fileName);
				if(!File.Exists(pathRuntime)) {
					throw new FileNotFoundException("The runtime file "+fileName+" that the update file copier needs is not in "+folderRuntime+".",pathRuntime);
				}
				File.Copy(pathRuntime,Path.Combine(folderDest,fileName),true);
			}
			return Path.Combine(folderDest,ProgramNames.UpdateFileCopierExeFileName);
		}

		///<summary>How PrefL.OpenFileCopier starts UpdateFileCopier: through ShellExecute (UseShellExecute=true). The copier's manifest asks for
		///requireAdministrator, and only ShellExecute asks for consent; CreateProcess, which UseShellExecute=false means, refuses such a program with
		///ERROR_ELEVATION_REQUIRED (740) for a standard user. True is the .NET Framework default, so nothing changes today; on .NET the default is
		///false (S3a-10 (iv) of docs/specs/net10-plan.md).
		///The arguments go into ArgumentList (UPDATE-CHECK F1, docs/specs/update-check.md section 3), which .NET quotes the way Windows splits a
		///command line, also for ShellExecute: a program folder ending in a backslash stays one argument. Releases 0.1 to 0.3.1 quoted it by hand
		///as "folder\", whose \" Windows reads as a literal quote, so the copier got three arguments and copied nothing.</summary>
		public static System.Diagnostics.ProcessStartInfo GetFileCopierStartInfo(string pathExe,List<string> listArguments) {
			System.Diagnostics.ProcessStartInfo processStartInfo=new System.Diagnostics.ProcessStartInfo();
			processStartInfo.FileName=pathExe;
			foreach(string argument in listArguments) {
				processStartInfo.ArgumentList.Add(argument);
			}
			processStartInfo.UseShellExecute=true;
			return processStartInfo;
		}

		///<summary>The arguments a pull gives UpdateFileCopier (CopierArguments.ToList): the download folder, this process's id, the program folder,
		///whether to stop the processes that run from it, whether to start the program again, and with serverName the connection to start it with
		///(mySqlPassHash only for a server on this computer, as the caller decides). Five arguments, or nine with a server.</summary>
		public static List<string> GetFileCopierArguments(string folderUpdate,int processId,string folderDest,bool doKillProcesses,bool doLaunchProgram,
			string serverName="",string databaseName="",string mySqlUser="",string mySqlPassHash="")
		{
			CopierArguments copierArguments=new CopierArguments();
			copierArguments.FolderSource=folderUpdate??"";
			copierArguments.ProcessId=processId;
			copierArguments.FolderDest=folderDest??"";
			copierArguments.DoKillProcesses=doKillProcesses;
			copierArguments.DoLaunchProgram=doLaunchProgram;
			copierArguments.ServerName=serverName??"";
			copierArguments.DatabaseName=databaseName??"";
			copierArguments.MySqlUser=mySqlUser??"";
			copierArguments.MySqlPassHash=mySqlPassHash??"";
			return copierArguments.ToList();
		}
		#endregion File copier
	}
}
