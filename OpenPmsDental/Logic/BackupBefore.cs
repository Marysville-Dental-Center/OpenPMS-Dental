// READS-SETUP (docs/port-notes/READS-SETUP.md, section 11): what a window does before a step that can't be taken back, once the server's host makes the backups: a new one where the server can start one; else
// the last good one, named in the question, while it is recent enough; else the user decides, and going on is entered in the Audit Trail.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDental {
	///<summary>One for each window that has such steps, made as it opens: a backup that ended since then counts as the new one, and the question about the last one is asked once.</summary>
	public sealed class BackupBefore {
		private const string LAN="FormBackup";
		///<summary>By the server's clock; null until the server has said its time.</summary>
		private DateTimeOffset? _dateTimeOpened=ApiConnection.ServerClock.GetNow();
		private bool _isLastOneAccepted;
		///<summary>Tests only: answers a question or takes a message in place of the message box.</summary>
		public static Func<string,bool>? FuncAskOverride { get; set; }
		///<summary>Tests only: makes the backup in place of the progress window; null: the user stopped waiting.</summary>
		public static Func<SystemBackupStatus?>? FuncMakeOverride { get; set; }

		///<summary>True when the step may begin. step: one of ServerBackups' (Step...).</summary>
		public bool TryBefore(string step) {
			SystemBackupStatus? systemBackupStatus=null;
			if(!InsuranceL.TrySave(() => systemBackupStatus=ServerBackups.GetStatus())) {
				return false;
			}
			_dateTimeOpened??=systemBackupStatus!.ServerDateTime;
			if(IsNew(systemBackupStatus!)) {
				return true;
			}
			string textFailed="";
			bool isStopped=false;
			if(ServerBackups.CanAskForOne(systemBackupStatus!)) {
				SystemBackupStatus? systemBackupStatusMade=null;
				if(!InsuranceL.TrySave(() => systemBackupStatusMade=MakeUnlessByHost())) {
					return false;
				}
				if(systemBackupStatusMade==null) {
					isStopped=true;
				}
				else {
					systemBackupStatus=systemBackupStatusMade;
					if(IsNew(systemBackupStatus)) {
						return true;
					}
					if(systemBackupStatus.LastRunResult=="Failed") {
						textFailed=ServerBackups.GetTextFailed(systemBackupStatus)+"\r\n\r\n";
					}
				}
			}
			if(systemBackupStatus!.IsRecentEnough && !isStopped) {
				if(_isLastOneAccepted && textFailed=="") {
					return true;
				}
				_isLastOneAccepted=Ask(textFailed+GetQuestionLastGood(systemBackupStatus));
				return _isLastOneAccepted;
			}
			if(!Ask((textFailed=="" && !isStopped ? ServerBackups.GetHeadline(systemBackupStatus)+"\r\n" : textFailed)+ServerBackups.GetTextNotRecent(systemBackupStatus,isStopped)+"\r\n\r\n"
				+Lan.g(LAN,"What this step changes can't be brought back without a new backup. Go on without one? It is entered in the Audit Trail.")))
			{
				return false;
			}
			return SecurityAreaL.TrySave(() => ServerBackups.LogStepWithout(step));
		}

		///<summary>The question that names the last good backup. Also drawn by the gallery.</summary>
		public static string GetQuestionLastGood(SystemBackupStatus systemBackupStatus) {
			return ServerBackups.GetTextLastGood(systemBackupStatus)+"\r\n"+Lan.g(LAN,"What was entered since then is not in it, and could not be brought back if this step went wrong. Go on?");
		}

		private bool IsNew(SystemBackupStatus systemBackupStatus) {
			return systemBackupStatus.IsRecentEnough && systemBackupStatus.LastRunResult=="Good" && systemBackupStatus.LastRunAt>=_dateTimeOpened;
		}

		///<summary>The status as it is when the host makes the backups alone, which the server says only now.</summary>
		private static SystemBackupStatus? MakeUnlessByHost() {
			try {
				return Make();
			}
			catch(ApiException ex) when(ex.Status==409 && (ex.Code=="backup_by_host" || ex.Code=="backup_not_set_up")) {
				return ServerBackups.GetStatus();
			}
		}

		///<summary>Asks the server for a backup and waits for its end, good or not. Null when the user stopped waiting. Throws ApiException.</summary>
		public static SystemBackupStatus? Make() {
			if(FuncMakeOverride!=null) {
				return FuncMakeOverride();
			}
			SystemBackupStatus? systemBackupStatus=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(LAN,"The server makes a backup. This can take a while.");
			progressWin.ActionMain=() => systemBackupStatus=ServerBackups.MakeAndWait(progressWin.CancellationToken);
			progressWin.ShowDialog();
			return progressWin.IsCancelled ? null : systemBackupStatus;
		}

		private static bool Ask(string question) {
			if(FuncAskOverride!=null) {
				return FuncAskOverride(question);
			}
			return MessageBox.Show(question,"",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}
	}
}
