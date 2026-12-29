// The claims area: Edit Claim, one person at a time, and the lines that the security log gets for a claim's form. The window keeps the hold only while the claim is read through the OpenPMS API
// (FormClaimEdit.LockReads.cs), so what it does is done here by the same calls, beside the program's own (RecordLocks). What the forms themselves show is in Reads/ClaimWindowReads.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using static ApiTrialTests.Actions.ClaimsWindows;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;

namespace ApiTrialTests.Actions {
	public static class ClaimsLockActions {
		private const string OTHER_COMPUTER="FRONT-2";

		public static readonly TrialAction[] Actions=new[] {
			#region One person at a time
			new TrialAction("Edit Claim opens a claim that nobody has",ArrangeSent,Take) { Permission=EnumPermType.ClaimView },
			new TrialAction("Edit Claim opens a claim that the same person has at this computer",x => {
				ArrangeSent(x);
				Hold(x,TrialUser.FrontDesk,ODEnvironment.MachineName,minutesTaken:3,minutesSeen:2);
			},Take) { Permission=EnumPermType.ClaimView },
			new TrialAction("Edit Claim opens a claim that somebody else has",x => {
				ArrangeSent(x);
				Hold(x,TrialUser.Administrator,OTHER_COMPUTER,minutesTaken:3,minutesSeen:1);
			},Take) { Permission=EnumPermType.ClaimView,ChangesNothing="somebody else has the claim" },
			new TrialAction("Edit Claim opens a claim that the same person has at another computer",x => {
				ArrangeSent(x);
				Hold(x,TrialUser.FrontDesk,OTHER_COMPUTER,minutesTaken:3,minutesSeen:1);
			},Take) { Permission=EnumPermType.ClaimView,ChangesNothing="the claim is open at another computer" },
			new TrialAction("Edit Claim opens a claim whose holder has not been heard of for ten minutes",x => {
				ArrangeSent(x);
				Hold(x,TrialUser.Administrator,OTHER_COMPUTER,minutesTaken:30,minutesSeen:10);
			},Take) { Permission=EnumPermType.ClaimView },
			new TrialAction("An open claim is kept for another minute",x => {
				ArrangeSent(x);
				Hold(x,TrialUser.FrontDesk,ODEnvironment.MachineName,minutesTaken:4,minutesSeen:2);
			},Keep) { Permission=EnumPermType.ClaimView },
			new TrialAction("An open claim is kept that was released and that somebody else has now",x => {
				ArrangeSent(x);
				Hold(x,TrialUser.Administrator,OTHER_COMPUTER,minutesTaken:1,minutesSeen:1);
			},Keep) { Permission=EnumPermType.ClaimView,ChangesNothing="it is not kept: somebody else has it" },
			new TrialAction("An open claim is kept that was released and that nobody has now",ArrangeSent,Keep) { Permission=EnumPermType.ClaimView,ChangesNothing="it is not kept, and not taken again" },
			new TrialAction("Edit Claim is closed and gives the claim back",x => {
				ArrangeSent(x);
				Hold(x,TrialUser.FrontDesk,ODEnvironment.MachineName,minutesTaken:4,minutesSeen:1);
			},GiveBack) { Permission=EnumPermType.ClaimView },
			new TrialAction("Edit Claim is closed after somebody else got the claim",x => {
				ArrangeSent(x);
				Hold(x,TrialUser.Administrator,OTHER_COMPUTER,minutesTaken:1,minutesSeen:1);
			},GiveBack) { Permission=EnumPermType.ClaimView,ChangesNothing="nobody gives back what somebody else has" },
			new TrialAction("An administrator releases a claim that somebody has open",x => {
				ArrangeSent(x);
				Hold(x,TrialUser.FrontDesk,OTHER_COMPUTER,minutesTaken:7,minutesSeen:1);
			},Release) { User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin },
			new TrialAction("An administrator releases a claim that nobody has any more",ArrangeSent,Release) { User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin,
				ChangesNothing="nobody had it" },
			#endregion One person at a time

			#region A claim's form
			new TrialAction("The form of a claim that was sent is shown",ArrangeSent,x => LogForm(x,ClaimFormOutput.Previewed)) { Permission=EnumPermType.ClaimSend },
			new TrialAction("The form of a claim that was not sent yet is shown",ArrangeClaim,x => LogForm(x,ClaimFormOutput.Previewed)) { Permission=EnumPermType.ClaimSend },
			new TrialAction("The form of a claim is printed from Edit Claim",ArrangeSent,x => LogForm(x,ClaimFormOutput.Printed)) { Permission=EnumPermType.ClaimSend },
			new TrialAction("The form of a claim is printed from the window that shows it",ArrangeSent,x => LogForm(x,ClaimFormOutput.PrintedFromPreview)) { Permission=EnumPermType.ClaimSend },
			#endregion A claim's form
		};

		private static bool IsRouted => ApiRouting.IsRouted(ApiArea.Claims);

		private static void Hold(TrialContext trialContext,string userName,string computerName,int minutesTaken,int minutesSeen) {
			DataCore.NonQ("INSERT INTO forkrecordlock (RecordType,RecordNum,UserNum,ComputerName,DateTimeTaken,DateTimeSeen) VALUES ('"+RecordLocks.TYPE_CLAIM+"',"+POut.Long(trialContext.Keys["claim"])+","
				+POut.Long(Userods.GetUserByName(userName,false).UserNum)+",'"+POut.String(computerName)+"',NOW()-INTERVAL "+POut.Int(minutesTaken)+" MINUTE,NOW()-INTERVAL "+POut.Int(minutesSeen)+" MINUTE)");
		}

		///<summary>Null: the claim is this window's now. The time that somebody has had it is left out: it moves between the two sides.</summary>
		private static void SayHolder(TrialContext trialContext,RecordLock? recordLock) {
			trialContext.Say("Who has it",recordLock==null ? "this window" : Userods.GetName(recordLock.UserNum)+" on "+(recordLock.ComputerName==ODEnvironment.MachineName ? "this computer" : recordLock.ComputerName));
			RecordLock? recordLockStored=RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,trialContext.Keys["claim"],ClaimEditLocks.GetFreeMinutes());
			trialContext.Say("Stored",recordLockStored==null ? "nobody" : Userods.GetName(recordLockStored.UserNum));
		}

		private static void Take(TrialContext trialContext) {
			long claimNum=trialContext.Keys["claim"];
			if(!IsRouted) {
				SayHolder(trialContext,RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,Security.CurUser.UserNum,ODEnvironment.MachineName,ClaimEditLocks.GetFreeMinutes()));
				return;
			}
			ClaimEditLockState claimEditLockState=ClaimEditLockCalls.Take(claimNum);
			if(!claimEditLockState.IsMine && claimEditLockState.Holder==null) {
				throw new InvalidOperationException("The claim was not taken, and nobody is named who has it.");
			}
			if(claimEditLockState.KeepSeconds>ClaimEditLocks.KEEP_ALIVE_SECONDS) {
				throw new InvalidOperationException("The claim would be kept every "+claimEditLockState.KeepSeconds+" seconds only.");
			}
			SayHolder(trialContext,claimEditLockState.IsMine ? null : claimEditLockState.Holder);
		}

		private static void Keep(TrialContext trialContext) {
			long claimNum=trialContext.Keys["claim"];
			trialContext.Say("Kept",IsRouted ? ClaimEditLockCalls.Keep(claimNum).IsMine
				: RecordLocks.KeepAlive(RecordLocks.TYPE_CLAIM,claimNum,Security.CurUser.UserNum,ODEnvironment.MachineName));
		}

		private static void GiveBack(TrialContext trialContext) {
			long claimNum=trialContext.Keys["claim"];
			if(IsRouted) {
				ClaimEditLockCalls.GiveBack(claimNum);
			}
			else {
				RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimNum,Security.CurUser.UserNum,ODEnvironment.MachineName);
			}
			RecordLock? recordLock=RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimNum,ClaimEditLocks.GetFreeMinutes());
			trialContext.Say("Stored",recordLock==null ? "nobody" : Userods.GetName(recordLock.UserNum));
		}

		///<summary>As butLockRelease_Click: the program writes the security log itself.</summary>
		private static void Release(TrialContext trialContext) {
			Claim claim=Claims.GetClaim(trialContext.Keys["claim"]);
			if(IsRouted) {
				trialContext.Say("Somebody had it",ClaimEditLockCalls.Release(claim.ClaimNum));
				return;
			}
			RecordLock? recordLock=RecordLocks.ReleaseAny(RecordLocks.TYPE_CLAIM,claim.ClaimNum);
			if(recordLock!=null) {
				SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,claim.PatNum,ClaimEditLocks.GetLogTextReleased(claim.ClaimNum,Userods.GetName(recordLock.UserNum),recordLock.ComputerName));
			}
			trialContext.Say("Somebody had it",recordLock!=null);
		}

		///<summary>The line that the window writes: FormClaimEdit.butPreview_Click and ButPrint_Click, FormClaimPrint.butPrint_Click. No paper is printed here.</summary>
		private static void LogForm(TrialContext trialContext,ClaimFormOutput claimFormOutput) {
			Claim claim=Claims.GetClaim(trialContext.Keys["claim"]);
			if(IsRouted) {
				ClaimFormFills.LogOutput(claim.ClaimNum,claimFormOutput,claimFormOutput==ClaimFormOutput.PrintedFromPreview ? (DateTime?)null : claim.SecDateTEdit);
				return;
			}
			switch(claimFormOutput) {
				case ClaimFormOutput.Previewed:
					SecurityLogs.MakeLogEntry(claim.ClaimStatus.In("S","R") ? EnumPermType.ClaimSentEdit : EnumPermType.ClaimEdit,claim.PatNum,
						"Claim Previewed for "+RecordReferenceText.Of(RecordKind.Patient,claim.PatNum),claim.ClaimNum,claim.SecDateTEdit);
					break;
				case ClaimFormOutput.Printed:
					SecurityLogs.MakeLogEntry(EnumPermType.ClaimSend,claim.PatNum,"Claim printed from Claim Edit window.",claim.ClaimNum,claim.SecDateTEdit);
					break;
				default:
					SecurityLogs.MakeLogEntry(EnumPermType.ClaimSend,claim.PatNum,"Claim printed from Claim Preview window.",claim.ClaimNum,claim.SecDateTEdit);
					break;
			}
		}
	}
}
