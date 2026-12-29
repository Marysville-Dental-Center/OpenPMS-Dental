// READS-L5 (docs/specs/api-reads.md, sections 9 and 15.2): may a program that is running go on with the practice's database? One rule, whether the facts were read from the database
// (FormOpenDental.IsDbConnectionSafe) or come from the OpenPMS API (getProgramStatus, Api.ProgramGate).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>The facts about the practice's release and database that a program is judged by.</summary>
	public sealed class RunningProgramFacts {
		public ForkDbState State { get; set; }=new ForkDbState();
		///<summary>The published manifest of the release that the state's marker names, asked for only when another build is published (ForkReleases.GetManifestOrMarker); null when it is not readable.</summary>
		public Func<ReleaseIdentity,ReleaseManifest?> FuncGetManifest { get; set; }=x => null;
		public Func<UpdateServerRole> FuncGetUpdateServerRole { get; set; }=() => UpdateServerRole.OtherComputer;
		///<summary>The computer on which an update is running now; "" for none.</summary>
		public string UpdateComputerName { get; set; }="";
		public Func<bool> FuncIsUpdateFailed { get; set; }=() => false;
	}

	public sealed class RunningProgramCheck {
		public bool CanGoOn { get; private set; }
		///<summary>With CanGoOn: this very build is the published one (or it is a Debug build, whose release is not compared). False for one that may run although another is published: at its start
		///it may have to publish itself.</summary>
		public bool IsPublishedBuild { get; private set; }
		///<summary>UPDATE-CHECK: another build is published that this computer may not keep running; it can be pulled at once.</summary>
		public bool IsNewBuildPublished { get; private set; }
		///<summary>With IsNewBuildPublished: which.</summary>
		public string BuildIdPublished { get; private set; }="";
		///<summary>An update is running on UpdateComputerName: when it has finished, the program can be started again.</summary>
		public bool IsUpdateRunning { get; private set; }
		///<summary>What the user reads; "" when the program may go on.</summary>
		public string Message { get; private set; }="";

		private static string Lang(string text) {
			return Lans.g("FormOpenDental",text);
		}

		///<summary>releaseIdentityRunning: null in a Debug build, whose release is not compared.</summary>
		public static RunningProgramCheck Judge(RunningProgramFacts facts,ReleaseIdentity? releaseIdentityRunning,string softwareName) {
			//The fork version guard, as at startup (Debug builds too). DataBaseVersion and ProgramVersion are not compared with this program's version:
			//on an adopted database they hold the sentinel, and the release version is our own scheme.
			ForkGuardResult forkGuardResult=ForkVersionGuard.Evaluate(facts.State);
			if(!forkGuardResult.CanProceed || forkGuardResult.HasPendingMigrations) {
				return new RunningProgramCheck { Message=(forkGuardResult.Message=="" ? Lang("The database was updated by another workstation.") : forkGuardResult.Message)+"\r\n\r\n"
					+Lang("You will have to restart")+" "+softwareName+" "+Lang("to correct the version mismatch.") };
			}
			bool isPublishedBuild=releaseIdentityRunning==null;
			if(releaseIdentityRunning!=null) {
				//A different build was published since this one started (ForkProgramVersion holds "release+buildId"). Only a workstation that may
				//publish its own build keeps running it: the named update server, or (blank WebServiceServerName) a build known to be newer than the
				//published one. The same rule as at startup (ForkReleases.Decide), so a stale build never keeps running.
				ReleaseIdentity releaseIdentityPublished=ForkReleases.ParseProgramVersion(facts.State.ForkProgramVersion);
				isPublishedBuild=releaseIdentityPublished!=null && releaseIdentityPublished.BuildId==releaseIdentityRunning.BuildId;
				bool isOtherBuildPublished=releaseIdentityPublished!=null && releaseIdentityPublished.BuildId!=releaseIdentityRunning.BuildId;
				if(isOtherBuildPublished && !SignedReleasesOnly.IsRefused(releaseIdentityPublished!.BuildId) && !ForkReleases.MayRunUnpublishedBuild(facts.FuncGetManifest(releaseIdentityPublished!),releaseIdentityRunning,facts.FuncGetUpdateServerRole())) {
					return new RunningProgramCheck { IsNewBuildPublished=true,BuildIdPublished=releaseIdentityPublished!.BuildId,Message=Lang("You are running release")+" "+releaseIdentityRunning+", "
						+Lang("but the update server published release")+" "+releaseIdentityPublished+".\r\n\r\n"
						+Lang("You will have to restart")+" "+softwareName+" "+Lang("to correct the version mismatch.") };
				}
			}
			if(!string.IsNullOrEmpty(facts.UpdateComputerName)) {
				return new RunningProgramCheck { IsUpdateRunning=true,Message=Lang("An update is in progress on workstation")+": '"+facts.UpdateComputerName+"'.\r\n\r\n"
					+Lang("You will have to restart")+" "+softwareName+" "+Lang("once the update has finished.") };
			}
			if(facts.FuncIsUpdateFailed()) {
				//only happens if the UpdateInProgressOnComputerName is blank and the CorruptedDatabase flag is set, i.e. an update has failed
				return new RunningProgramCheck { Message=Lang("Your database is corrupted because an update failed.  Please contact us.  This database is unusable and you will "
					+"need to restore from a backup.") };
			}
			return new RunningProgramCheck { CanGoOn=true,IsPublishedBuild=isPublishedBuild };
		}
	}
}
