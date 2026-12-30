// The pull through the updater service (UPDATE-SVC, docs/specs/update-service.md sections 8.3 and 8.4): status, update, the trust step
// when the service does not trust the published key, and the fallback to the copier with UAC. No window: PrefL passes its questions, its
// progress window and its elevated start in.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>How the pull goes on after the service was asked.</summary>
	public enum UpdaterPullOutcome {
		///<summary>The service answered ok installing: the program exits and the service starts it again.</summary>
		Installing,
		///<summary>The service is not used (not installed, not running, another database, the updater itself changes, the pipe is not the
		///service's): the copier with UAC, as before UPDATE-SVC, without a message.</summary>
		UseCopier,
		///<summary>The service refused: its message (UpdaterPullResult.Message) is shown, then the copier with UAC.</summary>
		RefusedUseCopier,
	}

	public class UpdaterPullResult {
		public UpdaterPullOutcome Outcome;
		///<summary>The refusal code, "" for none.</summary>
		public string Code="";
		///<summary>What the person reads before the copier starts (8.4), "" for none.</summary>
		public string Message="";
		///<summary>Why the service was not used, for the log.</summary>
		public string Reason="";

		public static UpdaterPullResult Copier(string reason) {
			return new UpdaterPullResult { Outcome=UpdaterPullOutcome.UseCopier,Reason=reason };
		}
	}

	public static class UpdaterPull {
		public const string MESSAGE_ADMINISTRATOR="An administrator can install it now.";

		///<summary>The updater's own files, which only install changes (6.1): a release that changes one of them goes through the copier, whose
		///end runs install.</summary>
		public static List<string> ListUpdaterOwnFiles() {
			string baseName=Path.GetFileNameWithoutExtension(CodeBase.ProgramNames.UpdaterExeFileName);
			return new List<string> { baseName+".exe",baseName+".dll",baseName+".runtimeconfig.json",baseName+".deps.json" };
		}

		///<summary>True when the release needs another updater than the one in folderUpdater. A release that lists the updater's number is asked by that alone: other than the installed one, or none installed
		///(an updater of a release before). Its assembly's bytes say nothing, as they hold the release's version number. A release before the number: true when it lists an updater file whose size or SHA-256
		///differs from the copy in folderUpdater (or that copy is missing). A release that lists none of them (before UPDATE-SVC) changes nothing of the updater.</summary>
		public static bool IsUpdaterChanged(ReleaseManifest releaseManifest,string folderUpdater) {
			ReleaseManifestFile? releaseManifestFileNumber=releaseManifest.ListFiles.FirstOrDefault(x => string.Equals(x.RelativePath,ForkReleases.UPDATER_NUMBER_FILE_NAME,StringComparison.OrdinalIgnoreCase));
			if(releaseManifestFileNumber!=null) {
				return ReleaseManifest.VerifyFile(folderUpdater,releaseManifestFileNumber,"File").Count>0;
			}
			foreach(string fileName in ListUpdaterOwnFiles()) {
				ReleaseManifestFile? releaseManifestFile=releaseManifest.ListFiles.FirstOrDefault(x => string.Equals(x.RelativePath,fileName,
					StringComparison.OrdinalIgnoreCase));
				if(releaseManifestFile==null) {
					continue;
				}
				if(ReleaseManifest.VerifyFile(folderUpdater,releaseManifestFile,"File").Count>0) {
					return true;
				}
			}
			return false;
		}

		///<summary>The line of a refusal code (8.4), followed by MESSAGE_ADMINISTRATOR.</summary>
		public static string GetRefusalMessage(string code) {
			string line;
			switch(code) {
				case UpdaterCodes.NOT_SIGNED:
					line="This release is not signed with the office's release key.";
					break;
				case UpdaterCodes.WRONG_SIGNATURE:
					line="This release's signature does not match it; it may have been changed after it was published.";
					break;
				case UpdaterCodes.NOT_NEWER:
					line="The updater installs only a newer build.";
					break;
				case UpdaterCodes.OTHER_SERVICE:
					line="Another service runs from the program folder.";
					break;
				case UpdaterCodes.OTHER_SESSION:
					line="The program is open in another user's session.";
					break;
				default:
					line="The updater could not install it ("+code+").";
					break;
			}
			return line+" "+MESSAGE_ADMINISTRATOR;
		}

		///<summary>True for the refusals that also write the security log entry (6.7).</summary>
		public static bool IsSignatureRefusal(string code) {
			return code==UpdaterCodes.NOT_SIGNED || code==UpdaterCodes.WRONG_SIGNATURE;
		}

		///<summary>True for the refusals the trust step answers (8.3 step 3), when a key is published.</summary>
		public static bool IsTrustRefusal(string code) {
			return code==UpdaterCodes.NO_TRUSTED_KEY || code==UpdaterCodes.OTHER_KEY;
		}

		///<summary>What the program says before the trust step (8.3 step 3; 4.5 for a new key).</summary>
		public static string GetTrustMessage(ReleaseKeyRow releaseKeyRow) {
			return "This computer's updater does not trust the release key yet ("+ReleaseKeys.ShortGroups(releaseKeyRow.Fingerprint)+"). An "
				+"administrator confirms it once; after that updates need no administrator.";
		}

		///<summary>The pull through the service (8.3). isSameDatabase: the program is connected directly to the database FreeDentalConfig.xml
		///names. isUpdaterChanged: the release changes the updater's own files. funcSendUpdate sends update (the caller shows its progress window
		///around it). actionTell shows the trust message; funcTrust runs the trust step elevated and returns true when it ran to its end.</summary>
		public static UpdaterPullResult Run(IUpdaterProbe updaterProbe,bool isSameDatabase,bool isUpdaterChanged,ReleaseKeyRow? releaseKeyRow,
			Func<UpdaterAnswer?> funcSendUpdate,Action<string> actionTell,Func<bool> funcTrust)
		{
			if(!isSameDatabase) {
				return UpdaterPullResult.Copier("the program is not connected to the database of FreeDentalConfig.xml");
			}
			if(isUpdaterChanged) {
				return UpdaterPullResult.Copier("the release changes the updater");
			}
			UpdaterServiceInfo updaterServiceInfo=updaterProbe.GetService();
			if(!updaterServiceInfo.IsInstalled || !updaterServiceInfo.IsRunning) {
				return UpdaterPullResult.Copier(updaterServiceInfo.IsInstalled ? "the updater is not running" : "the updater is not installed");
			}
			UpdaterAnswer? updaterAnswerStatus=updaterProbe.Send(UpdaterCodes.REQUEST_STATUS);
			if(updaterAnswerStatus==null) {
				return UpdaterPullResult.Copier("the updater did not answer");
			}
			if(updaterAnswerStatus.IsOk && updaterAnswerStatus.State==UpdaterCodes.STATE_INSTALLING) {
				return Refused(UpdaterCodes.BUSY);
			}
			UpdaterAnswer? updaterAnswer=funcSendUpdate();
			if(updaterAnswer!=null && !updaterAnswer.IsOk && IsTrustRefusal(updaterAnswer.Code) && releaseKeyRow!=null) {
				actionTell(GetTrustMessage(releaseKeyRow));
				if(funcTrust()) {
					updaterAnswer=funcSendUpdate();
				}
			}
			if(updaterAnswer==null) {
				return UpdaterPullResult.Copier("the updater did not answer");
			}
			if(updaterAnswer.IsOk && updaterAnswer.State==UpdaterCodes.STATE_INSTALLING) {
				return new UpdaterPullResult { Outcome=UpdaterPullOutcome.Installing };
			}
			return Refused(updaterAnswer.IsOk ? UpdaterCodes.CHECK_FAILED : updaterAnswer.Code);
		}

		private static UpdaterPullResult Refused(string code) {
			return new UpdaterPullResult { Outcome=UpdaterPullOutcome.RefusedUseCopier,Code=code,Message=GetRefusalMessage(code),Reason="refused "+code };
		}
	}
}
