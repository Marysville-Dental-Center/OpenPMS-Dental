using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml;
using CodeBase;
using DataConnectionBase;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDental.UI;
using System.Net;
using OpenPmsDentalBusiness.Misc;

namespace OpenPmsDental {
	///<summary>Startup version checks and the fork's release channel. Two meanings of "version" are kept apart (backlog Risk R1): the release
	///version ("0.0", AssemblyInformationalVersion, shown in About and in release manifests) and the Open Dental compatibility version (24.3.63.0,
	///ForkVersions.CompatVersion), which the legacy conversion chain and the DataBaseVersion and ProgramVersion preferences use until the fork markers
	///take over. Open Dental's update files (documentmisc UpdateFiles rows) are never read, and no downgrade is ever offered.</summary>
	public class PrefL {

		///<summary>True when this workstation may act as the update server: the WebServiceServerName preference is blank or names this computer. Only
		///the update server converts the database and publishes releases. Whether it may replace a release that is already published depends on
		///GetUpdateServerRole: with a blank preference only by a build known to be newer (ForkReleases.Decide).</summary>
		public static bool IsUpdateServer() {
			return GetUpdateServerRole()!=UpdateServerRole.OtherComputer;
		}

		///<summary>Whether WebServiceServerName names this computer, another computer, or is blank (any workstation).</summary>
		public static UpdateServerRole GetUpdateServerRole() {
			return ForkReleases.GetUpdateServerRole(GetUpdateServerName(),x => ODEnvironment.IdIsThisComputer(x.ToLower()));
		}

		///<summary>RD-9: at a start without a database the preferences are not here yet, and the program's status names the update server.</summary>
		private static string GetUpdateServerName() {
			return StartWithoutDatabase.IsOn ? ApiConnection.ProgramGateCur?.StatusLast?.UpdateServerName??"" : PrefC.GetString(PrefName.WebServiceServerName);
		}

		#region Version guard
		///<summary>Runs at startup before any conversion, in Debug and Release builds alike (Open Dental skipped its version check in Debug builds;
		///the fork does not). Refuses unadopted Open Dental databases above 24.3.63, adopted databases whose markers disagree, and adopted databases
		///that a newer release has updated (after trying to pull that release). Normal startup never adopts: for a database on the adoption allowlist
		///it only offers to open the adoption tool. Returns false if the program must exit. forkDbState: the state the caller has just read; null reads it.</summary>
		public static bool CheckForkVersionGuard(Form form,bool isSilent,ForkDbState forkDbState=null) {
			ForkGuardResult forkGuardResult=ForkVersionGuard.Evaluate(forkDbState??ForkVersions.ReadState());
			if(forkGuardResult.CanProceed) {
				return true;
			}
			if(forkGuardResult.Action==ForkGuardAction.NeedsNewerBuild && !isSilent) {
				ReleaseManifest releaseManifestPublished=ForkReleases.GetPublishedManifest(out string errorPublished);
				ReleaseIdentity releaseIdentityRunning=ForkReleases.GetRunningIdentity();
				//The release that updated the database cannot be pulled when its manifest is not readable or it is for another runtime (S3a-10): say
				//why, with the guard's message, instead of saying nothing about it.
				string refusal=ForkReleases.GetRefusal(releaseManifestPublished,errorPublished,releaseIdentityRunning);
				if(!ODBuild.IsDebug() && refusal!="") {
					FormOpenDental.ExitCode=forkGuardResult.ExitCode;
					MessageBox.Show(forkGuardResult.Message+"\r\n\r\n"+refusal);
					return false;
				}
				if(!ODBuild.IsDebug() && releaseManifestPublished!=null && releaseManifestPublished.BuildId!=releaseIdentityRunning.BuildId
					&& ForkVersions.CompareReleaseVersions(releaseManifestPublished.ReleaseVersion,releaseIdentityRunning.ReleaseVersion)>=0)
				{
					MessageBox.Show(forkGuardResult.Message);
					PullRelease(releaseManifestPublished,releaseIdentityRunning,isSilent);
					return false;
				}
			}
			FormOpenDental.ExitCode=forkGuardResult.ExitCode;
			if(isSilent) {
				return false;
			}
			if(forkGuardResult.Action==ForkGuardAction.NeedsAdoption) {
				OfferAdoption(form,forkGuardResult);
				return false;//Adopted or not, the program starts again so the guard sees the new state.
			}
			MessageBox.Show(forkGuardResult.Message);
			return false;
		}

		///<summary>Explains why the database needs adoption and lets an administrator open the adoption tool. Nothing is changed unless the
		///administrator goes through the tool's own checks and confirmation.</summary>
		private static void OfferAdoption(Form form,ForkGuardResult forkGuardResult) {
			string message=forkGuardResult.Message+"\r\n\r\n"
				+Lan.g("Prefs","Open the adoption tool? Only adopt a restored copy, and only after taking a backup.");
			if(MessageBox.Show(message,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
				return;
			}
			using FormAdoptDatabase formAdoptDatabase=new FormAdoptDatabase();
			if(formAdoptDatabase.ShowDialog()==DialogResult.OK) {
				MsgBox.Show("Prefs","The database was adopted. Start the program again to use it.");
			}
		}
		#endregion Version guard

		#region Conversion
		///<summary>This ONLY runs when first opening the program.  It returns true if either no conversion is necessary, or if conversion was successful.  False for other situations like corrupt db, trying to convert to older version, etc.  Silent mode is mostly used from internal tools.  It is currently used in the Main Program if the silent command line argument is set.
		///An adopted database never enters the frozen legacy chain: the fork migration runner (M1-01) takes over. Any other database is converted by
		///the legacy chain up to the compatibility version (24.3.63.0), never further.</summary>
		public static bool ConvertDB(bool isSilent,Form form,bool useDynamicMode) {
			return ConvertDB(isSilent,form,useDynamicMode,out ForkDbState _);
		}

		///<summary>forkDbStateUnchanged: the version state as it was read here when nothing was converted and nobody was asked anything, so that the checks which follow at once
		///need not read it again (SPEED step 2). Null otherwise: read it again.</summary>
		public static bool ConvertDB(bool isSilent,Form form,bool useDynamicMode,out ForkDbState forkDbStateUnchanged) {
			forkDbStateUnchanged=null;
			bool isSuccess;
			ForkDbState forkDbState=ForkVersions.ReadState();
			if(forkDbState.IsForkMarked) {
				isSuccess=RunForkMigrations(isSilent,forkDbState,out bool isUnchanged);
				if(isUnchanged) {
					forkDbStateUnchanged=forkDbState;
				}
			}
			else {
				ClassConvertDatabase classConvertDatabase=new ClassConvertDatabase();
				string prefDbVersion=PrefC.GetString(PrefName.DataBaseVersion);
				isSuccess=classConvertDatabase.Convert(prefDbVersion,ForkVersions.CompatVersion.ToString(4),isSilent,form,useDynamicMode);
			}
			if(isSuccess) {
				return true;
			}
			if(FormOpenDental.ExitCode==0) {
				FormOpenDental.ExitCode=200;//Convert Database has failed during execution (Unknown Error)
			}
			Environment.Exit(FormOpenDental.ExitCode);
			return false;
		}

		///<summary>This ONLY runs when first opening the program.  It returns true if either no conversion is necessary, or if conversion was successful.  False for other situations like corrupt db, trying to convert to older version, etc.</summary>
		public static bool ConvertDB(Form form,bool useDynamicMode) {
			return ConvertDB(isSilent: false,form,useDynamicMode);
		}

		///<summary>The hand-off from the frozen legacy chain: runs the pending fork migration steps of an adopted database, every step of this build
		///whose level is not in the database's ForkMigrationsApplied (ForkGuardResult.ListPendingLevels), also one below its ForkSchemaLevel. Only the
		///update server runs them, after a backup (Release builds), with the same in-progress flags as a conversion. Steps are idempotent, so a failed
		///run can be repeated. Returns false if the program must exit. isUnchanged: true when there was nothing to run.</summary>
		private static bool RunForkMigrations(bool isSilent,ForkDbState forkDbState,out bool isUnchanged) {
			isUnchanged=false;
			IForkMigrationRunner runner=ForkMigrationHandOff.Runner;
			ForkGuardResult forkGuardResult=ForkVersionGuard.Evaluate(forkDbState,runner);
			if(!forkGuardResult.CanProceed) {
				FormOpenDental.ExitCode=forkGuardResult.ExitCode;
				if(!isSilent) {
					MessageBox.Show(forkGuardResult.Message);
				}
				return false;
			}
			if(!forkGuardResult.HasPendingMigrations) {
				isUnchanged=true;
				return true;
			}
			if(!IsUpdateServer()) {
				FormOpenDental.ExitCode=141;//Updates are only allowed from a designated web server
				if(!isSilent) {
					MessageBox.Show(Lan.g("Prefs","The database needs an update that only the update server can run:")+" "
						+PrefC.GetString(PrefName.WebServiceServerName));
				}
				return false;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				FormOpenDental.ExitCode=140;//Web client cannot convert database
				if(!isSilent) {
					MsgBox.Show("Prefs","Web client cannot convert database.  Must be using a direct connection.");
				}
				return false;
			}
			if(!CheckHl7Exchange(isSilent,isAfterSteps:false)) {
				return false;
			}
			//UNIQUE-EMAIL (docs/specs/unique-patient-email.md, section 3; owner, 2026-12-05): the step that gives each patient a different e-mail address
			//runs only once no two patients share one. Before the backup and any change, list them and stop; they are corrected in the release run before.
			if(forkGuardResult.ListPendingLevels.Contains(PatientEmailRule.STEP_LEVEL)) {
				List<PatientEmailShared> listShared=PatientEmailRule.GetShared();
				if(listShared.Count>0) {
					FormOpenDental.ExitCode=PatientEmailRule.EXIT_CODE_SHARED_EMAILS;
					Logger.WriteLine("UNIQUE-EMAIL: the update waits; "+listShared.Count+" patients share an e-mail address.","ForkMigrations");
					if(!isSilent) {
						using FormPatientEmailShared formPatientEmailShared=new FormPatientEmailShared(listShared,isUpgrade:true);
						formPatientEmailShared.ShowDialog();
					}
					return false;
				}
			}
			string pendingLevels=string.Join(", ",forkGuardResult.ListPendingLevels);
			if(!isSilent && MessageBox.Show(Lan.g("Prefs","The database will now be updated")+"\r\n"
				+Lan.g("Prefs","from schema level")+" "+forkDbState.ForkSchemaLevel+" "+Lan.g("Prefs","to")+" "+runner.LatestLevel+".\r\n"
				+Lan.g("Prefs","Fork migration steps to run:")+" "+pendingLevels,"",
				MessageBoxButtons.OKCancel)!=DialogResult.OK)
			{
				return false;
			}
			if(!ODBuild.IsDebug() && !Shared.MakeABackup(isSilent,BackupLocation.ConvertScript,false)) {
				FormOpenDental.ExitCode=101;//Database Backup failed
				return false;
			}
			Prefs.UpdateString(PrefName.UpdateInProgressOnComputerName,Environment.MachineName);
			Prefs.UpdateBool(PrefName.CorruptedDatabase,true);
			try {
				if(isSilent) {
					runner.RunPending(x => ODEvent.Fire(ODEventType.ConvertDatabases,x));
				}
				else {
					ProgressWin progressWin=new ProgressWin();
					progressWin.ActionMain=() => runner.RunPending(x => ODEvent.Fire(ODEventType.ConvertDatabases,x));
					progressWin.ShowCancelButton=false;
					progressWin.ShowDialog();
				}
			}
			catch(ForkMigrationCheckException ex) {
				FormOpenDental.ExitCode=ForkVersionGuard.EXIT_CODE_MIGRATION_FAILED;
				Logger.WriteLine("The update waits; "+ex.Message,"ForkMigrations");
				if(!isSilent) {
					MessageBox.Show(Lan.g("Prefs","The database was not updated, and nothing was changed. This has to be put right first:")+"\r\n\r\n"+ex.Message);
				}
				return false;
			}
			catch(Exception ex) {
				FormOpenDental.ExitCode=ForkVersionGuard.EXIT_CODE_MIGRATION_FAILED;
				if(!isSilent) {
					FriendlyException.Show(Lan.g("Prefs","A database update step failed. The steps can be run again; restore the backup if it fails again."),ex);
				}
				return false;
			}
			finally {
				//Fork steps are idempotent, so a failed run leaves the database usable for another attempt instead of flagged as corrupted.
				Prefs.UpdateBool(PrefName.CorruptedDatabase,false,true);
				Prefs.UpdateString(PrefName.UpdateInProgressOnComputerName,"");
			}
			Cache.Refresh(InvalidType.Prefs,InvalidType.Programs);
			SecurityLog securityLog=new SecurityLog {
				PermType=EnumPermType.UpdateInstall,
				UserNum=0,//Created before a user logs in.
				LogDateTime=DateTime.Now,
				LogText="Database updated from fork schema level "+forkDbState.ForkSchemaLevel+" to "+runner.LatestLevel+" (fork migration steps "+pendingLevels
					+").",
				CompName=Security.GetComplexComputerName()
			};
			SecurityLogs.MakeLogEntry(securityLog);
			return true;
		}

		///<summary>HL7-GUARD (docs/specs/api-hl7.md, section 5): false, with the reason, when this practice exchanges HL7 messages and this version saves what
		///they write through the OpenPMS API, which does not exchange them; and before that at a practice in Canada, whose rules for claims the API does not know (legacy-claims-sending.md, section 11). Asked before the update changes anything: before the steps, and before the release
		///is published when the steps ran already.</summary>
		private static bool CheckHl7Exchange(bool isSilent,bool isAfterSteps) {
			string reason=ClaimsLegacySetting.GetCanadaReasonNotToUpdate(isAfterSteps);
			int exitCode=ClaimsLegacySetting.EXIT_CODE_CANADA;
			if(reason=="") {
				reason=OpenPmsDentalBusiness.Api.Hl7InterfaceGuard.GetReasonNotToUpdate(isAfterSteps);
				exitCode=OpenPmsDentalBusiness.Api.Hl7InterfaceGuard.EXIT_CODE_UPDATE;
			}
			if(reason=="") {
				return true;
			}
			FormOpenDental.ExitCode=exitCode;
			Logger.WriteLine((exitCode==ClaimsLegacySetting.EXIT_CODE_CANADA ? "LEGACY-SEND" : "HL7-GUARD")+": the update waits. "+reason,"ForkMigrations");
			if(!isSilent) {
				MessageBox.Show(reason);
			}
			return false;
		}
		#endregion Conversion

		#region Release channel
		///<summary>Called from FormOpenDental.PrefsStartup after conversion. Compares this build with the release the update server published and
		///publishes, pulls or refuses (ForkReleases.Decide). There is never a downgrade prompt, and Open Dental's update files are never read.
		///Debug builds neither publish nor pull. Returns false if the program must exit.</summary>
		///<param name="formCurrent">The form where the method is being called from.</param>
		///<param name="isSilent">Whether this is a silent update. A silent update will have no UI elements appear.</param>
		///<param name="chooseDatabaseInfo">May be null. Dynamic mode (per-version program folders) is not supported by the fork's release channel.</param>
		///<param name="forkDbState">The version state the caller has just read; null reads it.</param>
		public static bool CheckProgramVersion(Form formCurrent,bool isSilent,ChooseDatabaseInfo chooseDatabaseInfo,CommandLineArgs commandLineArgs,ForkDbState forkDbState=null) {
			forkDbState??=ForkVersions.ReadState();
			bool isUpdateServer=IsUpdateServer();
			if(!forkDbState.IsForkMarked && isUpdateServer && !ODBuild.IsDebug()) {
				//Compatibility line: ProgramVersion keeps its Open Dental meaning. After the legacy chain converted an older database, raise it to
				//24.3.63.0. An adopted database keeps its sentinel and is never touched here.
				Version versionProgram=ForkVersions.ParseVersion(forkDbState.ProgramVersion);
				if(versionProgram==null || versionProgram<ForkVersions.CompatVersion) {
					Prefs.UpdateString(PrefName.ProgramVersion,ForkVersions.CompatVersion.ToString(4));
					Cache.Refresh(InvalidType.Prefs);
				}
			}
			ReleaseIdentity releaseIdentityRunning=ForkReleases.GetRunningIdentity();
			ReleaseManifest releaseManifestPublished=ForkReleases.GetPublishedManifest(out string errorPublished);
			ReleaseDecision releaseDecision=ForkReleases.Decide(releaseManifestPublished,errorPublished,releaseIdentityRunning,GetUpdateServerRole(),
				ODBuild.IsDebug(),PrefC.GetString(PrefName.WebServiceServerName));
			switch(releaseDecision.Action) {
				case ReleaseAction.Publish:
					if(isSilent && releaseManifestPublished!=null) {
						//A silent run never replaces a published release: nobody is asked. The first release is still published silently.
						return true;
					}
					if(RemotingClient.MiddleTierRole!=MiddleTierRole.ClientMT && !CheckHl7Exchange(isSilent,isAfterSteps:true)) {
						return false;
					}
					if(ReleasesThroughApi.IsOn) {//only a signed-in person publishes through the API: asked right after the sign-in, and a silent run has none
						if(!isSilent) {
							_actionPublishAfterSignIn=() => PublishRelease(releaseIdentityRunning,isSilent:false,releaseDecision.Message,doAsk:true);
						}
						return true;
					}
					return PublishRelease(releaseIdentityRunning,isSilent,releaseDecision.Message,doAsk:true);
				case ReleaseAction.Pull:
					PullRelease(releaseManifestPublished,releaseIdentityRunning,isSilent);
					//The copier restarts the program, or the user cancelled. A release that this computer may not install (UPDATE-API, section 5) stops nobody: the program goes on in its own.
					return SignedReleasesOnly.IsRefused(releaseManifestPublished.BuildId);
				case ReleaseAction.RefuseNewerThanPublished:
					FormOpenDental.ExitCode=ForkVersionGuard.EXIT_CODE_RELEASE_NEWER_THAN_PUBLISHED;
					if(!isSilent) {
						MessageBox.Show(releaseDecision.Message);
					}
					return false;
				case ReleaseAction.RefuseUnreadable:
				case ReleaseAction.RefuseOtherRuntime:
					//Neither published over nor pulled (S3a-10). This workstation keeps running its build, as a workstation not yet switched to the
					//.NET 10 release does until its setup runs (docs/specs/net10-plan.md, section 10 step 3). On the named update server an unreadable
					//manifest gets a line about Recopy, which offers to replace it (S3a-10f).
					if(!isSilent) {
						string hint=ForkReleases.GetReplaceUnreadableHint(releaseManifestPublished,errorPublished,GetUpdateServerRole());
						MessageBox.Show(releaseDecision.Message+(hint=="" ? "" : "\r\n\r\n"+hint));
					}
					return true;
				default:
					return true;
			}
		}

		///<summary>Recopy (Update Setup): publishes the files of this installation as the current release, on the update server only. The parameters
		///are those of Open Dental's update-file copy and are ignored: the fork stores only its own release rows. Returns true on success.</summary>
		public static bool CopyFromHereToUpdateFiles(Version versionCurrent,bool isSilent,bool hasAtoZ,bool hasConcatFiles) {
			try {
				return Recopy(isSilent);
			}
			catch(IOException ex) when(ReleaseFromApi.IsOn) {//the service said what is published as Recopy began, and no more when it was asked again after a question
				Logger.WriteLine("Recopy: the published release could not be read: "+ex.Message,"Updater");
				if(!isSilent) {
					MessageBox.Show(Lan.g("Prefs",ex.Message));
				}
				return false;
			}
		}

		private static bool Recopy(bool isSilent) {
			if(!IsUpdateServer()) {
				if(!isSilent) {
					MessageBox.Show(Lan.g("Prefs","Only the update server publishes releases:")+" "+PrefC.GetString(PrefName.WebServiceServerName));
				}
				return false;
			}
			if(!isSilent && !PublishedReleaseL.TryLoad(owner:null)) {
				return false;
			}
			ReleaseIdentity releaseIdentityRunning=ForkReleases.GetRunningIdentity();
			//A manifest that is not readable, on the named update server: replace it with this build after a Yes/No question whose default is No
			//(S3a-10f, the owner's decision of 2026-11-15). Never in a silent run; every other computer refuses it below, as before.
			ReleaseReplaceResult releaseReplaceResult=ForkReleases.ReplaceUnreadableRelease(Application.StartupPath,releaseIdentityRunning,
				ReleaseKeys.GetThisComputerName(),Security.GetComplexComputerName(),GetUpdateServerRole(),isSilent,
				//The default button: No unless the person picks Yes. No progress window is showing yet.
				funcConfirm:question => MessageBox.Show(question,Lan.g("Prefs","Replace the published release"),
					MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes,
				funcRunPublish:funcPublish => {
					ReleaseManifest releaseManifestReplaced=null;
					PublishRelease(releaseIdentityRunning,isSilent,"",doAsk:false,funcPublish:() => releaseManifestReplaced=funcPublish());
					return releaseManifestReplaced;
				},
				releasePublishSigner:GetPublishSigner(isSilent));
			switch(releaseReplaceResult.Outcome) {
				case ReleaseReplaceOutcome.Replaced:
					return true;
				case ReleaseReplaceOutcome.Declined:
				case ReleaseReplaceOutcome.Failed://PublishRelease showed why.
					return false;
				case ReleaseReplaceOutcome.Changed:
					MessageBox.Show(releaseReplaceResult.Message);
					return false;
			}
			ReleaseManifest releaseManifestPublished=ForkReleases.GetPublishedManifest(out string errorPublished);
			//Never over a manifest that is not readable or a release for another runtime (S3a-10): a newer program may have published it. The one
			//exception is the forward switch: the .NET 10 update server publishes over the .NET Framework release (ForkReleases.IsForwardRuntimeSwitch).
			string refusal=ForkReleases.GetRefusal(releaseManifestPublished,errorPublished,releaseIdentityRunning,GetUpdateServerRole());
			if(refusal!="") {
				if(!isSilent) {
					MessageBox.Show(refusal);
				}
				return false;
			}
			if(!ForkReleases.MayRunUnpublishedBuild(releaseManifestPublished,releaseIdentityRunning,GetUpdateServerRole())) {
				//Blank WebServiceServerName and a different published build that this one is not known to be newer than: never replace it from here.
				if(!isSilent) {
					MessageBox.Show(Lan.g("Prefs","A different build is published")+" ("+releaseManifestPublished.ReleaseVersion+", "
						+Lan.g("Prefs","build")+" "+releaseManifestPublished.BuildId.Substring(0,Math.Min(12,releaseManifestPublished.BuildId.Length))+").\r\n"
						+Lan.g("Prefs","This build is not known to be newer, so it does not replace it. To publish this build, name this computer as the update server first."));
				}
				return false;
			}
			bool isPublished=false;
			PublishRelease(releaseIdentityRunning,isSilent,"",doAsk:false,actionPublished:() => isPublished=true);
			return isPublished;
		}

		///<summary>Stores this installation's files in the database as the published release, so the other workstations update to it on their next
		///start. Returns false only in silent mode when publishing failed; otherwise this workstation keeps running either way. funcPublish, when
		///given, publishes in place of ForkReleases.Publish (Recopy's replacement of a manifest that is not readable, S3a-10f). actionPublished: told once
		///the release is published, which the return value does not say.</summary>
		private static bool PublishRelease(ReleaseIdentity releaseIdentity,bool isSilent,string reason,bool doAsk,Func<ReleaseManifest> funcPublish=null,Action actionPublished=null) {
			if(funcPublish==null && ReleasesThroughApi.IsOn) {
				//One for all tries: after a lost connection it goes on with what it built and sent.
				ReleasePublisher releasePublisher=new ReleasePublisher(Application.StartupPath,releaseIdentity,ReleaseKeys.GetThisComputerName(),GetPublishSigner(isSilent));
				funcPublish=releasePublisher.Publish;
			}
			if(funcPublish==null) {
				//UPDATE-SVC: signed with the office's release key when this computer holds it (docs/specs/update-service.md section 5).
				ReleasePublishSigner releasePublishSigner=GetPublishSigner(isSilent);
				funcPublish=() => ForkReleases.Publish(Application.StartupPath,releaseIdentity,ReleaseKeys.GetThisComputerName(),null,releasePublishSigner);
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return true;//Releases are published over a direct connection only.
			}
			//UPDATE-SVC (design section 5.5): on a computer that does not hold the published release key the question warns that the release will
			//not be signed; while a key exists it reminds to sign only a setup whose attestation was checked.
			string warningUnsigned="";
			string reminderAttestation="";
			if(!isSilent) {
				if(ReleasesThroughApi.IsOn && !TryLoadForPublish()) {
					return true;//it runs on this computer only, and the next start asks again
				}
				ReleaseKeyRow releaseKeyRow=ReleaseKeys.GetPublishedKeyRow();
				if(ReleaseKeys.IsUnsignedRefused && ReleaseKeys.GetUnsignedRefusal(releaseKeyRow,IsThisComputer)!="") {
					MessageBox.Show(Lan.g("Prefs",ReleaseKeys.GetUnsignedRefusal(releaseKeyRow,IsThisComputer)));
					return true;//it runs on this computer only
				}
				warningUnsigned=ReleaseKeys.GetUnsignedWarning(releaseKeyRow,IsThisComputer);
				reminderAttestation=ReleaseKeys.GetAttestationReminder(releaseKeyRow);
			}
			if(!isSilent && (doAsk || warningUnsigned!="")) {
				string message=(reason==""?"":reason+"\r\n\r\n")
					+Lan.g("Prefs","Publish this build (release")+" "+releaseIdentity+") "
					+Lan.g("Prefs","so the other workstations update to it when they start?")+"\r\n"
					+(warningUnsigned=="" ? "" : "\r\n"+Lan.g("Prefs",warningUnsigned)+"\r\n")
					+(reminderAttestation=="" || !doAsk ? "" : "\r\n"+Lan.g("Prefs",reminderAttestation)+"\r\n")
					+Lan.g("Prefs","Click Cancel to run it on this workstation only.");
				if(MessageBox.Show(message,"",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
					return true;
				}
			}
			if(ReleasesThroughApi.IsOn) {
				return PublishThroughApi(releaseIdentity,isSilent,doAsk,funcPublish,actionPublished);
			}
			ReleaseManifest releaseManifest=null;
			Prefs.UpdateString(PrefName.UpdateInProgressOnComputerName,Environment.MachineName);//Other workstations wait while the rows are replaced.
			try {
				if(isSilent) {
					releaseManifest=funcPublish();
				}
				else {
					ProgressWin progressWin=new ProgressWin();
					progressWin.StartingMessage=Lan.g("Prefs","Publishing the release...");
					progressWin.ActionMain=() => releaseManifest=funcPublish();
					progressWin.ShowCancelButton=false;
					progressWin.ShowDialog();
				}
			}
			catch(ReleaseSigningException ex) {
				//UPDATE-SVC: this computer holds the release key, signing failed and nobody agreed to publish unsigned. Nothing was published.
				FormOpenDental.ExitCode=303;//Failed inserting update files into the database.
				Logger.WriteLine("Publish: "+ex.Message,"Updater");
				if(!isSilent) {
					MessageBox.Show(Lan.g("Prefs",ex.Message));
				}
			}
			catch(Exception ex) {
				FormOpenDental.ExitCode=303;//Failed inserting update files into the database.
				if(!isSilent) {
					FriendlyException.Show(Lan.g("Prefs","Publishing the release failed. The other workstations keep the previous release."),ex);
				}
			}
			finally {
				Prefs.UpdateString(PrefName.UpdateInProgressOnComputerName,"");
			}
			if(releaseManifest==null) {
				return !isSilent;
			}
			if(UpdateHistories.GetForVersion(releaseIdentity.ReleaseVersion)==null) {
				UpdateHistories.Insert(new UpdateHistory(releaseIdentity.ReleaseVersion));
			}
			Cache.Refresh(InvalidType.Prefs);
			SecurityLogs.MakeLogEntry(new SecurityLog {
				PermType=EnumPermType.UpdateInstall,
				UserNum=0,//Created before a user logs in.
				LogDateTime=DateTime.Now,
				LogText="Release "+releaseIdentity+" published with "+releaseManifest.ListFiles.Count+" files"
					+(releaseManifest.IsSigned ? ", signed with the office's release key." : ", not signed.")
					+(releaseManifest.PublishWarning=="" ? "" : " "+releaseManifest.PublishWarning),
				CompName=Security.GetComplexComputerName()
			});
			if(!isSilent && releaseManifest.PublishWarning!="") {//FORK-ROWS-1: the copy for computers on earlier releases failed.
				MessageBox.Show(releaseManifest.PublishWarning);
			}
			if(!isSilent && doAsk) {
				MsgBox.Show("Prefs","Release published. The other workstations update when they start.");
			}
			actionPublished?.Invoke();
			return true;
		}

		///<summary>UPDATE-API: which release and which key are published, asked before the question whether to publish. It comes right after the sign-in, in the middle of the start: without an answer the person reads
		///why, and can ask again or go on. False: they go on, and nothing is published.</summary>
		private static bool TryLoadForPublish() {
			while(!PublishedReleaseL.TryLoad(out string error)) {
				Logger.WriteLine("Publish: "+error,"Updater");
				if(MessageBox.Show(Lan.g("Prefs",error)+"\r\n\r\n"+Lan.g("Prefs","This version is not published yet, and the other workstations keep the previous release. Try again now?"),"",
					MessageBoxButtons.YesNo)!=DialogResult.Yes)
				{
					return false;
				}
			}
			return true;
		}

		///<summary>UPDATE-API (docs/specs/update-through-api.md, section 6; switched off): the service writes the rows, the update history and the audit trail, and keeps the other computers waiting
		///meanwhile. A try that failed can be repeated at once. Returns as PublishRelease.</summary>
		private static bool PublishThroughApi(ReleaseIdentity releaseIdentity,bool isSilent,bool doAsk,Func<ReleaseManifest> funcPublish,Action actionPublished) {
			while(true) {
				string message;
				try {
					if(isSilent) {
						funcPublish();
						actionPublished?.Invoke();
						return true;
					}
					ProgressWin progressWin=new ProgressWin();
					progressWin.StartingMessage=Lan.g("Prefs","Publishing the release...");
					progressWin.ActionMain=() => funcPublish();
					progressWin.ShowCancelButton=false;
					progressWin.ShowDialog();
					Logger.WriteLine("Release "+releaseIdentity+" published through the OpenPMS API.","Updater");
					actionPublished?.Invoke();
					if(doAsk) {
						MsgBox.Show("Prefs","Release published. The other workstations update when they start.");
					}
					return true;
				}
				catch(ReleaseSigningException ex) {
					message=ex.Message;
				}
				catch(ApiException ex) {
					Logger.WriteLine("Publish: "+ex.ToLogLine(),"Updater");
					message=ReleasePublisher.GetMessage(ex);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {//a file of this build that can't be read, for example: the start goes on all the same
					Logger.WriteLine("Publish: "+ex.GetType().Name+": "+ex.Message,"Updater");
					message="Publishing the release failed: "+ex.Message;
				}
				FormOpenDental.ExitCode=303;//as for the database
				if(isSilent) {
					return false;
				}
				if(MessageBox.Show(Lan.g("Prefs",message)+"\r\n\r\n"+Lan.g("Prefs","The other workstations keep the previous release. Try again now?"),"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					return true;
				}
			}
		}

		///<summary>The publish that the start would have asked about (CheckProgramVersion), for the person who has signed in; without Update Install it waits for the next start.</summary>
		private static Action _actionPublishAfterSignIn;

		///<summary>RD-9: a start without a database found that this build is to be published. Null: nothing to publish.</summary>
		public static void NotePublishAfterSignIn(ReleaseDecision releaseDecision) {
			_actionPublishAfterSignIn=releaseDecision==null ? (Action)null : () => PublishRelease(ForkReleases.GetRunningIdentity(),isSilent:false,releaseDecision.Message,doAsk:true);
		}

		///<summary>Whether this computer asks after the sign-in to publish the release that it runs.</summary>
		public static bool IsPublishNoted => _actionPublishAfterSignIn!=null;

		///<summary>UPDATE-API: called once the main window's lists are there, for a person with Update Install. Does nothing in this build.</summary>
		public static void PublishAfterSignIn() {
			Action action=_actionPublishAfterSignIn;
			_actionPublishAfterSignIn=null;
			action?.Invoke();
		}

		///<summary>True when the name is this computer's (the update server's rule, GetUpdateServerRole).</summary>
		private static bool IsThisComputer(string name) {
			return !string.IsNullOrWhiteSpace(name) && ODEnvironment.IdIsThisComputer(name.Trim().ToLower());
		}

		///<summary>UPDATE-SVC (design sections 5.2 and 5.5): how ForkReleases.Publish signs. On the computer that holds the published key the
		///signer helper signs, started elevated (UAC asks); when it fails, the person is asked whether to publish unsigned (default No). A silent
		///run starts no helper and asks nothing, so on the key computer it never publishes unsigned.</summary>
		private static ReleasePublishSigner GetPublishSigner(bool isSilent) {
			ReleasePublishSigner releasePublishSigner=new ReleasePublishSigner();
			releasePublishSigner.FuncIsThisComputer=IsThisComputer;
			if(isSilent) {
				releasePublishSigner.FuncSign=(arrayManifest,shortFingerprint) => ReleaseSignResult.Failed("a silent run does not sign");
				return releasePublishSigner;
			}
			string pathSigner=ODFileUtils.CombinePaths(Application.StartupPath,ProgramNames.ReleaseSignerExeFileName);
			releasePublishSigner.FuncSign=(arrayManifest,shortFingerprint) => new ReleaseSignerClient(pathSigner,new ShellElevatedRunner(),TimeSpan.FromMinutes(5))
				.Sign(arrayManifest,shortFingerprint);
			//The publish runs in the progress window's worker thread: the question goes to the UI thread.
			SynchronizationContext synchronizationContext=SynchronizationContext.Current;
			releasePublishSigner.FuncConfirmUnsigned=question => {
				bool isYes=false;
				SendOrPostCallback sendOrPostCallback=x => isYes=MessageBox.Show(Lan.g("Prefs",question),Lan.g("Prefs","Publish without a signature"),
					MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
				if(synchronizationContext==null) {
					sendOrPostCallback(null);
				}
				else {
					synchronizationContext.Send(sendOrPostCallback,null);
				}
				return isYes;
			};
			return releasePublishSigner;
		}

		///<summary>UPDATE-SVC (design section 8.3): true when the program is connected directly to the database the program folder's
		///FreeDentalConfig.xml names, the one the updater service reads.</summary>
		private static bool IsConfiguredDatabase() {
			if(RemotingClient.MiddleTierRole!=MiddleTierRole.ClientDirect) {
				return false;
			}
			if(StartWithoutDatabase.IsOn) {
				return true;//RD-9: the updater and the program read the same service, that of the program folder's settings
			}
			try {
				DbConnectionConfig dbConnectionConfig=DbConnectionConfig.ReadFile(DbConnectionConfig.GetConfigPath(Application.StartupPath));
				return dbConnectionConfig!=null
					&& string.Equals((dbConnectionConfig.ServerName??"").Trim(),(DataConnection.GetServerName()??"").Trim(),StringComparison.OrdinalIgnoreCase)
					&& string.Equals((dbConnectionConfig.Database??"").Trim(),(DataConnection.GetDatabaseName()??"").Trim(),StringComparison.OrdinalIgnoreCase);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is XmlException || ex is InvalidOperationException
				|| ex is ApplicationException)
			{
				Logger.WriteLine("The connection settings could not be read ("+ex.GetType().Name+"); the update uses the copier.","Updater");
				return false;
			}
		}

		///<summary>UPDATE-SVC (design section 6.2): the updater's trust step, started elevated from the program folder (UAC asks; the administrator
		///compares the fingerprint and answers Yes or No). Returns true when it ran to its end with the key trusted.</summary>
		public static bool RunUpdaterTrustStep() {
			return RunUpdaterTrustStep(ODFileUtils.CombinePaths(Application.StartupPath,ProgramNames.UpdaterExeFileName),new ShellElevatedRunner());
		}

		///<summary>With what starts the updater, for the tests. Windows can refuse to start it (a policy, for example): that is said, and the caller goes on as after a No. It can come in the middle of the
		///start.</summary>
		public static bool RunUpdaterTrustStep(string pathUpdater,IElevatedRunner elevatedRunner) {
			if(!File.Exists(pathUpdater)) {
				return false;
			}
			bool isTrusted=false;
			string problem="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g("Prefs","Waiting for an administrator to confirm the release key...");
			progressWin.ActionMain=() => {
				try {
					using Process process=elevatedRunner.Start(pathUpdater,new List<string> { "trust" });
					if(process==null) {
						return;//UAC declined.
					}
					process.WaitForExit();
					isTrusted=process.ExitCode==0;
				}
				catch(Exception ex) when(ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is IOException) {
					problem=ex.Message;
				}
			};
			progressWin.ShowCancelButton=false;
			progressWin.ShowDialog();
			if(problem!="") {
				Logger.WriteLine("The updater's trust step did not run: "+problem,"Updater");
				MessageBox.Show(Lan.g("Prefs","Windows did not run the step in which an administrator confirms the release key, so this computer does not trust the key yet.")+"\r\n"+problem+"\r\n\r\n"
					+Lan.g("Prefs","Ask an administrator of this computer, then use Trust Release Key in Help > Update."));
			}
			return isTrusted;
		}

		///<summary>UPDATE-SVC (design section 8.3): the pull through the updater service. Returns its outcome; the caller exits on Installing and
		///falls back to the copier otherwise.</summary>
		private static UpdaterPullResult PullThroughUpdater(ReleaseManifest releaseManifestPublished) {
			UpdaterClient updaterClient=new UpdaterClient();
			bool isUpdaterChanged=UpdaterPull.IsUpdaterChanged(releaseManifestPublished,
				ODFileUtils.CombinePaths(Application.StartupPath,ProgramNames.UpdaterFolderName));
			ReleaseKeyRow releaseKeyRow=ReleaseKeys.GetPublishedKeyRow();
			return UpdaterPull.Run(updaterClient,IsConfiguredDatabase(),isUpdaterChanged,releaseKeyRow,
				funcSendUpdate:() => {
					UpdaterAnswer updaterAnswer=null;
					ProgressWin progressWin=new ProgressWin();
					progressWin.StartingMessage=Lan.g("Prefs","Updating this computer to")+" "+releaseManifestPublished.ReleaseVersion+"...";
					progressWin.ActionMain=() => updaterAnswer=updaterClient.Send(UpdaterCodes.REQUEST_UPDATE);
					progressWin.ShowCancelButton=false;
					progressWin.ShowDialog();
					return updaterAnswer;
				},
				actionTell:text => MessageBox.Show(Lan.g("Prefs",text)),
				funcTrust:RunUpdaterTrustStep);
		}

		///<summary>Help > Update's Update and the re-activation's update (UPDATE-CHECK, docs/specs/update-check.md sections 4 and 5): reads the
		///published release and, when the startup rules give Pull for this computer (ForkReleases.Decide), runs the startup pull (PullRelease).
		///Returns true when the copier was started; false when there was nothing to pull or the pull stopped (it said why).</summary>
		public static bool PullPublishedRelease(bool isSilent) {
			bool isPulled=PullPublishedRelease(isSilent,out string notRead,out ReleaseDecision _);
			if(notRead!="" && !isSilent) {
				MessageBox.Show(Lan.g("Prefs",notRead));
			}
			return isPulled;
		}

		///<summary>The same at the start of a program that may not go on without it. whyNot, when it was not pulled: what nobody has been told yet; "" when a message said it already, or there is no more to
		///say.</summary>
		public static bool PullAtStart(out string whyNot) {
			bool isPulled=PullPublishedRelease(isSilent:false,out string notRead,out ReleaseDecision releaseDecision);
			whyNot=isPulled ? "" : notRead!="" ? notRead : releaseDecision.Action==ReleaseAction.Pull ? "" : releaseDecision.Message;
			return isPulled;
		}

		///<summary>notRead: why the service did not give the published release, not said yet; "" when it did. releaseDecision: null then.</summary>
		private static bool PullPublishedRelease(bool isSilent,out string notRead,out ReleaseDecision releaseDecision) {
			notRead="";
			releaseDecision=null;
			ReleaseIdentity releaseIdentityRunning=ForkReleases.GetRunningIdentity();
			try {
				ReleaseManifest releaseManifestPublished=ForkReleases.GetPublishedManifest(out string errorPublished);
				releaseDecision=ForkReleases.Decide(releaseManifestPublished,errorPublished,releaseIdentityRunning,GetUpdateServerRole(),
					ODBuild.IsDebug(),GetUpdateServerName());
				return releaseDecision.Action==ReleaseAction.Pull && PullRelease(releaseManifestPublished,releaseIdentityRunning,isSilent);
			}
			catch(IOException ex) when(StartWithoutDatabase.IsOn) {//the service does not give it, or not the key any more
				Logger.WriteLine("The published release could not be read: "+ex.Message,"Updater");
				notRead=ex.Message;
				return false;
			}
		}

		///<summary>UPDATE-API, section 5 (SignedReleasesOnly): nobody may install this release here. Says so and enters it in the audit trail. The program goes on in its own release, and
		///does not ask about this one again while it runs.</summary>
		private static void TellRefusedForGood(string code,ReleaseManifest releaseManifestPublished,ReleaseIdentity releaseIdentityRunning) {
			SignedReleasesOnly.NoteRefused(releaseManifestPublished.BuildId);
			Logger.WriteLine("Release "+releaseManifestPublished.ReleaseVersion+" is not installed here: "+code,"Updater");
			if(UpdaterPull.IsSignatureRefusal(code)) {
				ReleaseKeys.LogSignatureRefusal(releaseManifestPublished,code,Security.CurUser?.UserNum??0,Security.GetComplexComputerName(),isFinal:true);
			}
			MessageBox.Show(Lan.g("Prefs",SignedReleasesOnly.GetMessage(code,releaseManifestPublished.ReleaseVersion,releaseIdentityRunning.ReleaseVersion)));
		}

		///<summary>Downloads the published release, checks the archive and every file with SHA-256, and starts UpdateFileCopier, which checks the
		///files again, copies them over this installation and restarts the program. On any problem nothing on this workstation changes. No question
		///is asked (owner, 2026-12-12, UPDATE-CHECK): the progress window says which version this computer is updated to. Returns true when the
		///copier was started.</summary>
		public static bool PullRelease(ReleaseManifest releaseManifestPublished,ReleaseIdentity releaseIdentityRunning,bool isSilent) {
			if(isSilent) {
				FormOpenDental.ExitCode=312;//Stored version is higher that client version after an update was successful.
				return false;
			}
			//UPDATE-SVC (design section 8.3): the updater service installs a release signed with the key it trusts, without an administrator.
			UpdaterPullResult updaterPullResult=PullThroughUpdater(releaseManifestPublished);
			if(updaterPullResult.Outcome==UpdaterPullOutcome.Installing) {
				Logger.WriteLine("The updater installs release "+releaseManifestPublished.ReleaseVersion+"; the program exits.","Updater");
				Environment.Exit(0);//The service waits for this process to end, installs and starts the program again.
				return true;
			}
			Logger.WriteLine("Update with the copier: "+updaterPullResult.Reason,"Updater");
			bool isRefusedForGood=SignedReleasesOnly.IsOn && (UpdaterPull.IsSignatureRefusal(updaterPullResult.Code) || UpdaterPull.IsTrustRefusal(updaterPullResult.Code));
			if(updaterPullResult.Outcome==UpdaterPullOutcome.RefusedUseCopier && !isRefusedForGood) {//else the download says it, and no administrator is offered
				if(UpdaterPull.IsSignatureRefusal(updaterPullResult.Code)) {
					ReleaseKeys.LogSignatureRefusal(releaseManifestPublished,updaterPullResult.Code,
						Security.CurUser?.UserNum??0,Security.GetComplexComputerName());
				}
				MessageBox.Show(Lan.g("Prefs",updaterPullResult.Message));
			}
			string folderUpdate=ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),"ForkRelease");
			ReleaseDownloadResult releaseDownloadResult=null;
			try {
				ProgressWin progressWin=new ProgressWin();
				progressWin.StartingMessage=Lan.g("Prefs","Updating this computer to")+" "+releaseManifestPublished.ReleaseVersion+"...";
				//The runtime part comes along only when its key differs from this installation's (S3b-7); both parts are checked before anything is copied.
				progressWin.ActionMain=() => releaseDownloadResult=ForkReleases.DownloadAndVerify(folderUpdate,releaseIdentityRunning,Application.StartupPath);
				progressWin.ShowCancelButton=false;
				progressWin.ShowDialog();
			}
			catch(Exception ex) {
				FormOpenDental.ExitCode=ForkVersionGuard.EXIT_CODE_RELEASE_INVALID;
				FriendlyException.Show(Lan.g("Prefs","The published release could not be downloaded. Nothing was changed on this workstation."),ex);
				return false;
			}
			if(releaseDownloadResult!=null && releaseDownloadResult.CodeRefused!="") {
				TellRefusedForGood(releaseDownloadResult.CodeRefused,releaseManifestPublished,releaseIdentityRunning);
				return false;
			}
			if(releaseDownloadResult==null || !releaseDownloadResult.IsOk) {
				FormOpenDental.ExitCode=ForkVersionGuard.EXIT_CODE_RELEASE_INVALID;
				List<string> listProblems=releaseDownloadResult?.ListProblems??new List<string>();
				MessageBox.Show(Lan.g("Prefs","The published release failed its checks, so it was not installed. Nothing was changed on this workstation.")
					+"\r\n"+string.Join("\r\n",listProblems.Take(10))+(listProblems.Count>10?"\r\n...":"")+"\r\n\r\n"
					+Lan.g("Prefs","Publish the release again from the update server."));
				return false;
			}
			//Never start a copier for a release of another architecture or runtime than this process (decision 19): the download checked it, and it is
			//checked again on what was downloaded, right before the copier starts.
			string refusalArchitecture=ForkReleases.GetRuntimeRefusal(releaseDownloadResult.Manifest,releaseIdentityRunning);
			if(refusalArchitecture!="") {
				FormOpenDental.ExitCode=ForkVersionGuard.EXIT_CODE_RELEASE_INVALID;
				MessageBox.Show(refusalArchitecture);
				return false;
			}
			//No question before the copy (owner, 2026-12-12: "Auto + alert"); the copier's own window shows the copy.
			bool useLocalUpdateFileCopier=!File.Exists(ODFileUtils.CombinePaths(folderUpdate,"UpdateFileCopier.exe"));
			return OpenFileCopier(folderUpdate,Application.StartupPath,killServices:true,useLocalUpdateFileCopier,openCopiedFiles:true);
		}
		#endregion Release channel

		///<summary>This ONLY runs when first opening the program.  Gets run early in the sequence. Returns false if the program should exit.</summary>
		public static bool CheckMySqlVersion() {
			return CheckMySqlVersion(false);
		}

		///<summary>This ONLY runs when first opening the program.  Gets run early in the sequence. Returns false if the program should exit.</summary>
		public static bool CheckMySqlVersion(bool isSilent) {
			return CheckMySqlVersion(isSilent,out string _);
		}

		///<summary>thisVersion: the server's version, for MySqlVersion55Remind; empty when the database is not MySQL.</summary>
		public static bool CheckMySqlVersion(bool isSilent,out string thisVersion) {
			thisVersion="";
			if(DataConnection.DBtype!=DatabaseType.MySql) {
				return true;
			}
			bool hasBackup=false;
			thisVersion=MiscData.GetMySqlVersion();
			Version versionMySQL=new Version(thisVersion);
			if(versionMySQL < new Version(5,0)) {
				FormOpenDental.ExitCode=110;//MySQL version lower than 5.0
				if(!isSilent) {
					//We will force users to upgrade to 5.0, but not yet to 5.5
					MessageBox.Show(Lan.g("Prefs","Your version of MySQL won't work with this program")+": "+thisVersion
						+".  "+Lan.g("Prefs","You should upgrade to MySQL 5.0 using the installer on our website."));
				}
				return false;
			}
			if(!PrefC.ContainsKey("MySqlVersion")) {//db has not yet been updated to store this pref
				//We're going to skip this.  We will recommend that people first upgrade OD, then MySQL, so this won't be an issue.
			}
			else {//Using a version that stores the MySQL version as a preference.
				//There was an old bug where the MySQLVersion preference could be stored as 5,5 instead of 5.5 due to converting the version into a float.
				//Replace any commas with periods before checking if the preference is going to change.
				//This is simply an attempt to avoid making unnecessary backups for users with a corrupt version (e.g. 5,5).
				if(PrefC.GetString(PrefName.MySqlVersion).Contains(",")) {
					Prefs.UpdateString(PrefName.MySqlVersion,PrefC.GetString(PrefName.MySqlVersion).Replace(",","."));
				}
				//Now check to see if the MySQL version has been updated.  If it has, make an automatic backup, repair, and optimize all tables.
				string mysqlVersionPrev=PrefC.GetString(PrefName.MySqlVersion);
				if(Prefs.UpdateString(PrefName.MySqlVersion,(thisVersion))) {
					if(!ODBuild.IsDebug()) {
						if(!isSilent) {
							if(!MsgBox.Show("Prefs",MsgBoxButtons.OKCancel,"Tables will now be backed up, optimized, and repaired.  This will take a minute or two.  Continue?")) {
								//User wanted to cancel, set the MySQL version to previous.
								Prefs.UpdateString(PrefName.MySqlVersion,mysqlVersionPrev);
								FormOpenDental.ExitCode=0;
								return false;
							}
						}
						if(!Shared.BackupRepairAndOptimize(isSilent,BackupLocation.ConvertScript,false)) {
							//Failed. Set the MySQL version to previous version so next time OD is launched, BackupRepairAndOptimize happens again.
							Prefs.UpdateString(PrefName.MySqlVersion,mysqlVersionPrev);
							FormOpenDental.ExitCode=101;//Database Backup failed
							return false;
						}
						hasBackup=true;
					}
				}
			}
			if(PrefC.ContainsKey("DatabaseConvertedForMySql41")) {
				return true;//already converted
			}
			if(!isSilent) {
				if(!MsgBox.Show("Prefs",MsgBoxButtons.OKCancel,"Your database will now be converted for use with MySQL 4.1.")) {
					FormOpenDental.ExitCode=0;
					return false;
				}
			}
			//ClassConvertDatabase CCD=new ClassConvertDatabase();
			if(!hasBackup) {//A backup could have been made if the tables were optimized and repaired above.
				if(!Shared.MakeABackup(isSilent,BackupLocation.ConvertScript,false)) {
					FormOpenDental.ExitCode=101;//Database Backup failed
					return false;//but this should never happen
				}
			}
			if(!isSilent) {
				MsgBox.Show("Prefs","Backup performed");
			}
			Prefs.ConvertToMySqlVersion41();
			if(!isSilent) {
				MsgBox.Show("Prefs","Converted");
			}
			return true;
		}

		///<summary>This runs when first opening the program.  If MySql is not at 5.5 or higher, it reminds the user, but does not force them to upgrade. thisVersion: from CheckMySqlVersion.</summary>
		public static void MySqlVersion55Remind(string thisVersion){
			if(DataConnection.DBtype!=DatabaseType.MySql) {
				return;
			}
			Version versionMySQL=new Version(thisVersion);
			if(versionMySQL < new Version(5,5) && !Programs.IsEnabled(ProgramName.eClinicalWorks)) {//Do not show msg if MySQL version is 5.5 or greater or eCW is enabled
				MsgBox.Show("Prefs","You should upgrade to MySQL 5.5 using the installer posted on our website.  It's not urgent, but until you upgrade, you are likely to get a few errors each day which will require restarting the MySQL service.");
			}
		}

		///<summary>Tries to install the OpenDentalService if needed.  Returns false if failed.
		///Set isSilent to false to show meaningful error messages, otherwise fails silently.</summary>
		public static bool TryInstallOpenDentalService(bool isSilent) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				if(!isSilent) {
					MsgBox.Show("ServicesHelper","Not allowed to install services when using the middle tier.");
				}
				return false;
			}
			List<ServiceController> listServiceControllersOD=new List<ServiceController>();
			FileInfo fileInfoOdServiceExe;
			string odServiceFilePath;
			try {
				listServiceControllersOD=ServicesHelper.GetServicesByExe("OpenDentalService.exe");
				odServiceFilePath=ODFileUtils.CombinePaths(Directory.GetCurrentDirectory(),"OpenDentalService","OpenDentalService.exe");
			}
			catch(Exception e) {
				AlertItems.CreateGenericAlert(Lans.g("ServicesHelper","Open Dental Service Error"),Lans.g("ServicesHelper","Unknown exception:")+" "+e.Message);
				return false;
			}
			if(listServiceControllersOD.Count>0) {
					return true;//An Open Dental Service is already installed.
			}				
			fileInfoOdServiceExe=new FileInfo(odServiceFilePath);
			if(!fileInfoOdServiceExe.Exists) {
				AlertItems.CreateGenericAlert(Lans.g("ServicesHelper","Open Dental Service Error"),(Lans.g("ServicesHelper","Unable to install the OpenDentalService; Cannot find")+$" '{odServiceFilePath}'"));
				return false;
				}
			if(!ServicesHelper.Install("OpenDentalService",fileInfoOdServiceExe)) {
				AlertItems.CreateGenericAlert(Lans.g("ServicesHelper","Open Dental Service Error"),Lans.g("ServicesHelper","Failed to install OpenDentalService, try running	as admin."));
				return false;
			}
			//Create a new OpenDentalServiceConfig.xml file for Open Dental Service if one is not already present.
			if(!CreateConfigForOpenDentalService()) {
				AlertItems.CreateGenericAlert(Lans.g("ServicesHelper","Open Dental Service Error"),Lans.g("ServicesHelper","Failed to create OpenDentalServiceConfig.xml file."));
				return false;
			}
			//Now that the service has finally installed we need to try and start it.
			listServiceControllersOD=ServicesHelper.GetServicesByExe("OpenDentalService.exe");
			if(listServiceControllersOD.Count<1) {
				AlertItems.CreateGenericAlert(Lans.g("ServicesHelper","Open Dental Service Error"),Lans.g("ServicesHelper","OpenDental Service could not be found."));
				return false;
			}
			string openDentalServiceStartingErrors=ServicesHelper.StartServices(listServiceControllersOD);
			if(!string.IsNullOrEmpty(openDentalServiceStartingErrors)) {
				AlertItems.CreateGenericAlert(Lans.g("ServicesHelper","Open Dental Service Error"),Lans.g("ServicesHelper","The following service(s) could not start:")+" "+openDentalServiceStartingErrors);
				return false;
			}
			return true;
		}

		///<summary>Creates a default OpenDentalServiceConfig.xml file for Open Dental Service if one is not already present.
		///Uses the current connection settings in DataConnection.  This method does NOT work if called via middle tier.
		///Users should not be installing Open Dental Service via the middle tier.</summary>
		public static bool CreateConfigForOpenDentalService() {
			string odServiceConfigPath=ODFileUtils.CombinePaths(Directory.GetCurrentDirectory(),"OpenDentalService","OpenDentalServiceConfig.xml");
			//Check to see if there is already a config file present.
			if(File.Exists(odServiceConfigPath)) {
				return true;//Nothing to do.
			}
			//At this point we know that Open Dental Service does not have a config file present.
			string mySqlPassHash;
			Secrets.Encrypt(DataConnection.GetMysqlPass(),out mySqlPassHash);
			return ServicesHelper.CreateServiceConfigFile(odServiceConfigPath
				,DataConnection.GetServerName()
				,DataConnection.GetDatabaseName()
				,DataConnection.GetMysqlUser()
				,DataConnection.GetMysqlPass()
				,mySqlPassHash
				,DataConnection.GetMysqlUserLow()
				,DataConnection.GetMysqlPassLow());
		}

		///<summary>Sets up the executable file and opens the UpdateFileCopier with the correct command line arguments passed in. Returns whether
		///the file copier was successfully started.</summary>
		///<param name="folderUpdate">Where the update files are stored.</param>
		///<param name="destDir">Where the update files will be copied to.</param>
		///<param name="killServices">Will tell the file copier whether to kill all Open Dental services or not.</param>
		///<param name="useLocalUpdateFileCopier">Will use the update file copier in the local installation directory rather than the one downloaded from
		///the server.</param>
		///<param name="openCopiedFiles">Tells the file copier to open the copied files after completion.</param>
		public static bool OpenFileCopier(string folderUpdate,string destDir,bool killServices,bool useLocalUpdateFileCopier,bool openCopiedFiles) {
			string tempDir=PrefC.GetTempFolderPath();
			//copy UpdateFileCopier.exe to the temp directory
			//In the case of using dynamic mode, because we have modified the update file copier when we released this feature, we need to be 
			//guarenteed we are using the correct version. We know that the version in our installation directory has the updates we need as otherwise
			//they would never be able to reach these lines of code.
			string updateFileCopierLocation="";
			if(useLocalUpdateFileCopier) {
				if(Application.StartupPath.Contains("DynamicMode")) {
					//If they are within a different dynamic mode folder, the installation directory will be two directories up.
					updateFileCopierLocation=Directory.GetParent(Directory.GetParent(Application.StartupPath).FullName).FullName;
				}
				else {
					//Otherwise, this is the installation directory.
					updateFileCopierLocation=Application.StartupPath;
				}
			}
			else {//Otherwise use the update file copier from the server.
				updateFileCopierLocation=folderUpdate;
			}
			//Every file the copier needs, not only its exe, into a folder of its own (S3a-10: the .NET 10 copier is an apphost with its .dll and
			//runtime files beside it). The x64 runtime it runs on comes with it (S3b-7): from the download folder when the pull brought a new runtime
			//part (and the copier is the new release's), otherwise from the program folder, whose runtime is then the same version. The copier then
			//holds no file of the program folder while it replaces them.
			string folderRuntime=destDir;
			if(!useLocalUpdateFileCopier && File.Exists(ODFileUtils.CombinePaths(folderUpdate,ReleaseRuntimePart.MANIFEST_FILE_NAME))) {
				folderRuntime=folderUpdate;
			}
			string startFileName;
			try {
				startFileName=ForkReleases.CopyFileCopier(updateFileCopierLocation,ODFileUtils.CombinePaths(tempDir,ForkReleases.FILE_COPIER_FOLDER_NAME),
					folderRuntime);
			}
			catch(Exception ex) {
				FriendlyException.Show(Lans.g("Prefs","Unable to copy ")+"UpdateFileCopier.exe "+Lans.g("Prefs","from ")+updateFileCopierLocation+".",ex);
				return false;
			}
			//wait a moment to make sure the file was copied
			Thread.Sleep(500);
			//launch UpdateFileCopier to copy all files to here.
			//The arguments as a list (UPDATE-CHECK F1): .NET quotes them, so the program folder, which ends in a backslash, stays one argument.
			int processId=Environment.ProcessId;
			string serverName="";
			string databaseName="";
			string mySqlUser="";
			string mySqlDatabasePassHash="";
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientDirect && !string.IsNullOrEmpty(DataConnection.GetServerName())) {
				//The password goes on the command line only for a server on this computer, as before. For a server over the network the restarted
				//program takes the password stored on this computer (DPAPI); it refuses one on the command line (docs/specs/db-connection-security.md).
				if(DbConnectionSecurity.IsLoopbackServer(DataConnection.GetServerName())) {
					Secrets.Encrypt(DataConnection.GetMysqlPass(),out mySqlDatabasePassHash);//sets encryptedPwd ot value or null
				}
				serverName=DataConnection.GetServerName();
				databaseName=DataConnection.GetDatabaseName();
				mySqlUser=DataConnection.GetMysqlUser();
			}
			List<string> listArguments=ForkReleases.GetFileCopierArguments(folderUpdate,processId,destDir,killServices,openCopiedFiles,serverName,
				databaseName,mySqlUser,mySqlDatabasePassHash??"");
			//UseShellExecute=true, so UAC asks for consent for the copier's requireAdministrator manifest (S3a-10, ForkReleases.GetFileCopierStartInfo).
			Process process=new Process();
			process.StartInfo=ForkReleases.GetFileCopierStartInfo(startFileName,listArguments);
			process.StartInfo.UseShellExecute=true;//As GetFileCopierStartInfo sets it, stated where the process starts, as every start states it (S3a-2).
			try {
				process.Start();
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g("Prefs","Unable to start the update file copier. Try closing and reopening the program."),ex);
				FormOpenDental.ExitCode=305;//Unable to start the UpdateFileCopier.exe process.
				Environment.Exit(FormOpenDental.ExitCode);
				return false;
			}
			process.WaitForExit();//Waits for the file copier to be complete.
			return true;
		}

		//IsRegKeyForTesting() was removed. It asked Open Dental HQ whether the registration key was a developer-only key.
	}
}
