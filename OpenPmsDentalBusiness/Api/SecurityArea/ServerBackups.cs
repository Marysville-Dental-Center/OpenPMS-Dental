// READS-SETUP (docs/port-notes/READS-SETUP.md, section 11; READS-RD9.md, section 5): the backups of the practice's records once the program reads through the OpenPMS API. The server's host makes them;
// the program shows how they went, asks for one where it can, and looks before a step that can't be taken back.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	public static class ServerBackups {
		private const string LAN="FormBackup";
		#region The steps that logStepWithoutBackup knows
		public const string StepDatabaseMaintenance="DatabaseMaintenance";
		public const string StepFamilyBalancer="FamilyBalancer";
		public const string StepRemoveOldData="RemoveOldData";
		public const string StepHideUnusedFeeSchedules="HideUnusedFeeSchedules";
		#endregion The steps that logStepWithoutBackup knows
		///<summary>So many times in a row the service may not answer while a backup is waited for.</summary>
		private const int FailuresMax=12;
		///<summary>A good backup that ended no longer ago is the server's answer to the wish for a new one.</summary>
		private static readonly TimeSpan TimeSpanJustMade=TimeSpan.FromMinutes(10);
		///<summary>How long to wait before the status is asked for again. Shorter in the tests.</summary>
		public static TimeSpan TimeSpanBetween { get; set; }=TimeSpan.FromSeconds(5);

		///<summary>False: the program copies the database itself, as before.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Security);
		}

		///<summary>Throws ApiException.</summary>
		public static SystemBackupStatus GetStatus() {
			return SetupListCalls.Send<SystemBackupStatus>(new ApiCall(ApiOperations.GetBackupStatus)).Value!;
		}

		///<summary>Whether this user may ask for a backup; who may only edit fee schedules can't.</summary>
		public static bool CanAskForOne(SystemBackupStatus systemBackupStatus) {
			return systemBackupStatus.CanStart && new[] { EnumPermType.Backup,EnumPermType.Setup,EnumPermType.SecurityAdmin }.Any(x => Security.IsAuthorized(x,suppressMessage:true));
		}

		///<summary>Asks for a backup and waits until it has ended, good or not: the status then. Throws ApiException, and OperationCanceledException when the user no longer waits; the server goes on with it.</summary>
		public static SystemBackupStatus MakeAndWait(CancellationToken cancellationToken) {
			SystemBackupStatus systemBackupStatusBefore=SecurityCalls.Save<SystemBackupStatus>(new object(),ApiOperations.StartBackup,null).Value!;
			if(systemBackupStatusBefore.LastRunResult=="Good" && systemBackupStatusBefore.LastRunAt>systemBackupStatusBefore.ServerDateTime-TimeSpanJustMade) {
				return systemBackupStatusBefore;//the server makes no other one so soon
			}
			int countFailures=0;
			while(true) {
				cancellationToken.WaitHandle.WaitOne(TimeSpanBetween);
				cancellationToken.ThrowIfCancellationRequested();
				try {
					SystemBackupStatus systemBackupStatus=GetStatus();
					countFailures=0;
					if(systemBackupStatus.LastRunAt!=null && (systemBackupStatusBefore.LastRunAt==null || systemBackupStatus.LastRunAt>systemBackupStatusBefore.LastRunAt)) {
						return systemBackupStatus;
					}
				}
				catch(ApiUnavailableException) when(++countFailures<FailuresMax) {
					//a backup can keep the server busy: asked again
				}
			}
		}

		///<summary>Enters in the Audit Trail that somebody goes on without a recent backup. Throws ApiException; the step is then not begun.</summary>
		public static void LogStepWithout(string step) {
			SecurityCalls.Save<ApiEmpty>(step,ApiOperations.LogStepWithoutBackup,new JsonObject { [nameof(SystemStepWithoutBackup.Step)]=step });
		}

		#region Words
		///<summary>One sentence for the state.</summary>
		public static string GetHeadline(SystemBackupStatus systemBackupStatus) {
			switch(systemBackupStatus.State) {
				case "Good":
					return Lans.g(LAN,"The backups are as they should be.");
				case "Late":
					if(systemBackupStatus.LastGoodAt!=null && !systemBackupStatus.Covers.Contains("PracticeRecords")) {
						return Lans.g(LAN,"The practice's records are not in the backup. Tell whoever looks after the server.");
					}
					return Lans.g(LAN,"The last good backup is older than it should be. Tell whoever looks after the server.");
				case "Failed":
					return Lans.g(LAN,"The last backup failed. Tell whoever looks after the server.");
				case "Unknown":
					return Lans.g(LAN,"It is not known how the last backup went. Tell whoever looks after the server.");
				case "NotSetUp":
					return Lans.g(LAN,"The server knows of no backups. Tell whoever looks after the server.");
				default:
					return systemBackupStatus.State;
			}
		}

		///<summary>What is known, each with its name. Of a server that knows of no backups nothing.</summary>
		public static List<(string name,string text)> GetLines(SystemBackupStatus systemBackupStatus) {
			List<(string name,string text)> listLines=new List<(string name,string text)>();
			if(systemBackupStatus.State=="NotSetUp") {
				return listLines;
			}
			listLines.Add((Lans.g(LAN,"Last good backup"),GetText(systemBackupStatus.LastGoodAt)));
			listLines.Add((Lans.g(LAN,"Last run"),GetText(systemBackupStatus.LastRunAt)+GetResultText(systemBackupStatus.LastRunResult,systemBackupStatus.LastFailure)));
			listLines.Add((Lans.g(LAN,"What is backed up"),systemBackupStatus.Covers.Count==0 ? Lans.g(LAN,"not known") : string.Join(", ",systemBackupStatus.Covers.Select(GetCoveredText))));
			listLines.Add((Lans.g(LAN,"How often"),systemBackupStatus.ExpectedEveryHours==null ? Lans.g(LAN,"not known")
				: Lans.g(LAN,"every")+" "+systemBackupStatus.ExpectedEveryHours.Value.ToString(CultureInfo.CurrentCulture)+" "+Lans.g(LAN,"hours")+(string.IsNullOrWhiteSpace(systemBackupStatus.Label) ? "" : " ("+systemBackupStatus.Label+")")));
			listLines.Add((Lans.g(LAN,"Last copy outside the building"),GetText(systemBackupStatus.LastElsewhereAt)));
			listLines.Add((Lans.g(LAN,"Last time a backup was restored for a trial"),GetText(systemBackupStatus.LastTrialAt)+GetResultText(systemBackupStatus.LastTrialResult,null)));
			return listLines;
		}

		///<summary>"The last backup failed: there was no space left."</summary>
		public static string GetTextFailed(SystemBackupStatus systemBackupStatus) {
			string reason=GetFailureText(systemBackupStatus.LastFailure);
			return Lans.g(LAN,"The backup failed")+(reason=="" ? "." : ": "+reason+".");
		}

		///<summary>"The last good backup is of today, 2:15 AM."</summary>
		public static string GetTextLastGood(SystemBackupStatus systemBackupStatus) {
			if(systemBackupStatus.LastGoodAt==null) {
				return Lans.g(LAN,"No good backup is known.");
			}
			DateTime dateTime=PracticeClock.FromApi(systemBackupStatus.LastGoodAt);
			string text=dateTime.Date==PracticeClock.FromApi(systemBackupStatus.ServerDateTime).Date ? Lans.g(LAN,"today")+", "+dateTime.ToShortTimeString() : GetText(systemBackupStatus.LastGoodAt);
			return Lans.g(LAN,"The last good backup is of")+" "+text+".";
		}

		///<summary>For the question before a step without a new backup. isStopped: the user did not wait for the new one.</summary>
		public static string GetTextNotRecent(SystemBackupStatus systemBackupStatus,bool isStopped) {
			string text=isStopped ? Lans.g(LAN,"The server goes on with the backup, and it is not known yet how it ends.")
				: Lans.g(LAN,"There is no good backup of the last")+" "+systemBackupStatus.RecentEnoughHours.ToString(CultureInfo.CurrentCulture)+" "+Lans.g(LAN,"hours.");
			return text+" "+GetTextLastGood(systemBackupStatus);
		}

		private static string GetText(DateTimeOffset? dateTimeOffset) {
			if(dateTimeOffset==null) {
				return Lans.g(LAN,"not known");
			}
			DateTime dateTime=PracticeClock.FromApi(dateTimeOffset);
			return dateTime.ToShortDateString()+" "+dateTime.ToShortTimeString();
		}

		private static string GetResultText(string? result,string? failure) {
			if(result=="Good") {
				return ", "+Lans.g(LAN,"good");
			}
			if(result!="Failed") {
				return "";
			}
			string reason=GetFailureText(failure);
			return ", "+Lans.g(LAN,"failed")+(reason=="" ? "" : ": "+reason);
		}

		private static string GetFailureText(string? failure) {
			switch(failure) {
				case "NoSpace":
					return Lans.g(LAN,"there was no space left");
				case "NotReachable":
					return Lans.g(LAN,"the place for the backup, or what is backed up, could not be reached");
				case "CheckFailed":
					return Lans.g(LAN,"it was made, and the check found it bad");
				default:
					return "";
			}
		}

		private static string GetCoveredText(string covered) {
			switch(covered) {
				case "PracticeRecords":
					return Lans.g(LAN,"the practice's records");
				case "ServerRecords":
					return Lans.g(LAN,"the server's own records");
				case "Files":
					return Lans.g(LAN,"the practice's files");
				default:
					return covered;
			}
		}
		#endregion Words
	}
}
