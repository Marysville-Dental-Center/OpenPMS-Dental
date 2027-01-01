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
	///<summary>The fork's own release channel. The update server stores its binaries in the program's release table forkreleasepart (FORK-ROWS;
	///ForkReleaseParts: the program part's manifest and segments, and the runtime part's), with a manifest that names our product and the SHA-256 of the archive and of every file. Other
	///workstations pull that release on startup through UpdateFileCopier. Open Dental's UpdateFiles rows are never read, and there is never a
	///downgrade prompt. See docs/develop/release-process.md.</summary>
	public partial class ForkReleases {
		///<summary>Bytes of archive per segment row. 786,432 bytes is 1MB of base64, well under the default max_allowed_packet.</summary>
		public const int SEGMENT_BYTES=786432;
		///<summary>Sub folders of the installation folder that are published too (not recursive), the same ones UpdateFileCopier copies. Helper32 is
		///the 32-bit helper program with its own x86 runtime (S3a-13, decision 20; its runtime files belong to the runtime part, S3b-7).</summary>
		public static readonly List<string> ListSpecialDirs=new List<string>() {
			"OpenDentalReplicationService",
			HELPER32_FOLDER_NAME,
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
			//The speech layer of SCRIBE-0 (v0.2 to v0.5.3), which no screen used: Whisper.net and its dependency (2026-12-21; docs/port-notes/SCRIBE-0.md).
			"Whisper.net.dll",
			"Microsoft.Extensions.AI.Abstractions.dll",
		};
		private static ReleaseIdentity _releaseIdentityRunning;

		#region Identity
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

		#endregion Identity

		#region Decision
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
		///manifest last, as before. A .NET Framework build has no runtime part and writes no runtime row.
		///UPDATE-SVC (docs/specs/update-service.md section 5): with releasePublishSigner, the program part's manifest is signed with the office's
		///release key when this computer holds it (ReleaseKeys.GetSigningPlan), before any row is written, so a failed signing replaces nothing
		///unless releasePublishSigner.FuncConfirmUnsigned answers Yes (null, as in a silent run: never); then ForkReleaseParts.Replace writes the
		///signature before the manifest. Without a key, or on a computer that does not hold it, the release is published unsigned, as before. The
		///runtime part's rows are written only after the signing, for the same reason. releaseManifest.IsSigned says which.</summary>
		public static ReleaseManifest Publish(string folder,ReleaseIdentity releaseIdentity,string publishedBy,DateTime? dateTimeUtc=null,
			ReleasePublishSigner releasePublishSigner=null)
		{
			Meth.NoCheckMiddleTierRole();
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				//The whole archive would travel as one Middle Tier payload. Publishing stays a direct-connection operation, as before S0-T.
				throw new ApplicationException("Releases can only be published over a direct database connection.");
			}
			if(Api.ReleasesThroughApi.IsOn) {//UPDATE-API, section 6
				return new Api.ReleasePublisher(folder,releaseIdentity,publishedBy,releasePublishSigner,dateTimeUtc).Publish();
			}
			ReleaseRuntimePart releaseRuntimePart=GetRuntimePart(folder);
			List<string> listRuntimeSegments=null;//The runtime part's rows when this publish writes them.
			if(releaseRuntimePart!=null) {
				ReleaseRuntimePart releaseRuntimePartPublished=GetPublishedRuntimePart(out string errorRuntime);
				if(releaseRuntimePartPublished!=null && releaseRuntimePartPublished.IsSameAs(releaseRuntimePart)) {
					releaseRuntimePart.ArchiveSha256=releaseRuntimePartPublished.ArchiveSha256;//Unchanged: no runtime row is written.
				}
				else {
					byte[] arrayRuntime=BuildRuntimeArchive(folder,releaseRuntimePart);
					listRuntimeSegments=SplitSegments(arrayRuntime);
				}
			}
			byte[] arrayArchive;
			ReleaseManifest releaseManifest=BuildRelease(folder,releaseIdentity,publishedBy,dateTimeUtc??DateTime.UtcNow,out arrayArchive,releaseRuntimePart);
			byte[] arrayManifest=Encoding.UTF8.GetBytes(releaseManifest.Serialize());
			string signatureBase64=ReleaseKeys.SignForPublish(arrayManifest,releasePublishSigner,out bool isSigned);//Throws when it must not publish.
			if(listRuntimeSegments!=null) {
				ForkReleaseParts.Replace(isRuntime:true,Convert.ToBase64String(Encoding.UTF8.GetBytes(releaseRuntimePart.SerializeManifest())),
					listRuntimeSegments);
			}
			string manifestBase64=Convert.ToBase64String(arrayManifest);
			List<string> listSegments=SplitSegments(arrayArchive);
			ForkReleaseParts.Replace(isRuntime:false,manifestBase64,listSegments,signatureBase64);
			releaseManifest.IsSigned=isSigned;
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
			Func<Func<ReleaseManifest>,ReleaseManifest> funcRunPublish=null,DateTime? dateTimeUtc=null,ReleasePublishSigner releasePublishSigner=null)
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
			Func<ReleaseManifest> funcPublish=() => Publish(folder,releaseIdentity,publishedBy,dateTimeUtc,releasePublishSigner);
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
			Api.SecurityArea.AuditTrailLines.EnterOwn(() => SecurityLogs.MakeLogEntry(securityLog));//else the OpenPMS API's, with the release
			releaseReplaceResult.Outcome=ReleaseReplaceOutcome.Replaced;
			releaseReplaceResult.Manifest=releaseManifest;
			return releaseReplaceResult;
		}
		#endregion Publish

		#region Pull
		///<summary>The published release manifest, or null (ForkReleases.GetPublishedManifest over the release table's rows, ForkReleaseParts).
		///</summary>
		public static ReleaseManifest GetPublishedManifest(out string error) {
			return GetPublishedManifest(ForkReleasePartsRowSource.Instance,out error);
		}

		///<summary>The published runtime part, or null (GetPublishedRuntimePart over ForkReleaseParts).</summary>
		public static ReleaseRuntimePart GetPublishedRuntimePart(out string error) {
			return GetPublishedRuntimePart(ForkReleasePartsRowSource.Instance,out error);
		}

		///<summary>Downloads the published release from the release table (ForkReleaseParts) and checks it (DownloadAndVerify over a row source). UPDATE-API, section 5: a release that this computer
		///may not install is not downloaded (CodeRefused), and the published signature goes beside the folder for the copier.</summary>
		public static ReleaseDownloadResult DownloadAndVerify(string folderDest,ReleaseIdentity releaseIdentityRunning=null,string folderInstall=null) {
			ForkReleasePartsRowSource forkReleasePartsRowSource=ForkReleasePartsRowSource.Instance;
			string signatureRowText=ReleaseSigning.DecodeRow(forkReleasePartsRowSource.GetSingleBase64(ForkReleasePartType.ProgramManifestSignature));
			if(SignedReleasesOnly.IsOn) {
				byte[] arrayManifest;
				try {
					arrayManifest=Convert.FromBase64String(forkReleasePartsRowSource.GetManifestBase64(isRuntime:false)??"");
				}
				catch(FormatException) {
					arrayManifest=Array.Empty<byte>();//no key has signed what can't be read; without a key the download below refuses it with its reason
				}
				bool isKeyPublished=ReleaseKeyRow.TryParse(ReleaseSigning.DecodeRow(forkReleasePartsRowSource.GetSingleBase64(ForkReleasePartType.ReleaseKey)))!=null;
				string code=SignedReleasesOnly.GetRefusal(SignedReleasesOnly.ReadTrustedKey(),isKeyPublished,arrayManifest,signatureRowText);
				if(code!="") {
					return new ReleaseDownloadResult { CodeRefused=code };
				}
			}
			ReleaseDownloadResult releaseDownloadResult=DownloadAndVerify(forkReleasePartsRowSource,folderDest,releaseIdentityRunning,folderInstall);
			if(releaseDownloadResult.IsOk) {
				SignedReleasesOnly.HandOver(folderDest,signatureRowText);
			}
			return releaseDownloadResult;
		}

		///<summary>The published manifest (for its build time and runtime), or, when it is missing or another build's, a manifest with only the
		///release version and build id of the ForkProgramVersion marker, whose build order is then unknown. Null when the published manifest is not
		///readable or names another product: this workstation can neither pull nor publish then (RefuseUnreadable), so MayRunUnpublishedBuild lets it
		///keep running.</summary>
		public static ReleaseManifest GetPublishedManifestOrMarker(ReleaseIdentity releaseIdentityMarker) {
			ReleaseManifest releaseManifest=GetPublishedManifest(out string error);
			return GetManifestOrMarker(releaseManifest,error,releaseIdentityMarker);
		}

		///<summary>READS-L5: GetPublishedManifestOrMarker for a manifest that was read already, from the database or from the OpenPMS API's answer: null when it is there and not readable.</summary>
		public static ReleaseManifest GetManifestOrMarker(ReleaseManifest releaseManifest,string error,ReleaseIdentity releaseIdentityMarker) {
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
