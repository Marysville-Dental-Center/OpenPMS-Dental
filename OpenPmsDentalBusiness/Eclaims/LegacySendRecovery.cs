// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, section 6.4): after the program or the computer stopped, or the OpenPMS API was away, says what became of the sends this computer
// asked about, from its notes (LegacySendJournal). It never sends a claim. What the note cannot tell is told as not known, which a person settles.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	public sealed class LegacySendRecovery {
		///<summary>A note older than this is of no use any more: the API said long ago that nobody knows, and a person settled it.</summary>
		public static readonly TimeSpan TimeSpanKept=TimeSpan.FromDays(30);
		///<summary>How far this computer's clock and the API server's may be apart, and how long a begin may take.</summary>
		private static readonly TimeSpan _timeSpanClocks=TimeSpan.FromMinutes(5);
		public const string ReasonNotHandedOver="Open PMS stopped before the claims were handed over.";
		public const string ReasonHandingOver="Open PMS stopped while the claims were handed over.";
		private readonly ILegacySendApi _legacySendApi;
		private readonly LegacySendJournal _legacySendJournal;
		private readonly TimeProvider _timeProvider;
		private readonly long _userNum;
		///<summary>Whether the OpenPMS API's own clearinghouse has a delivery of the claim made since then; null when it cannot tell.</summary>
		private readonly Func<long,DateTimeOffset,bool?> _funcIsDelivered;

		public LegacySendRecovery(ILegacySendApi legacySendApi,LegacySendJournal legacySendJournal,TimeProvider timeProvider,long userNum,Func<long,DateTimeOffset,bool?> funcIsDelivered) {
			_legacySendApi=legacySendApi;
			_legacySendJournal=legacySendJournal;
			_timeProvider=timeProvider;
			_userNum=userNum;
			_funcIsDelivered=funcIsDelivered;
		}

		///<summary>With the workstation's heartbeat, so also soon after each sign-in: what is left on this computer. Costs nothing when nothing is. Not on the screen's thread.</summary>
		public static void RunInBackground() {
			LegacySendJournal legacySendJournal=LegacySender.MakeJournal();
			if(!legacySendJournal.IsAny() || Security.CurUser==null || (LegacySender.FuncMakeApiForTests==null && ApiConnection.GetAddress()==null)) {
				return;
			}
			RunLeft(LegacySender.MakeApi(isBackground:true),legacySendJournal);
		}

		internal static void RunLeft(ILegacySendApi legacySendApi,LegacySendJournal legacySendJournal) {
			if(legacySendJournal.IsAny()) {
				new LegacySendRecovery(legacySendApi,legacySendJournal,TimeProvider.System,Security.CurUser.UserNum,IsDelivered).Run();
			}
		}

		private static bool? IsDelivered(long claimNum,DateTimeOffset dateTimeSince) {
			try {
				ClearinghouseDelivery? clearinghouseDelivery=OpenPmsApiClaimsToSend.CreateClient().GetNewestDelivery(claimNum);
				return clearinghouseDelivery!=null && clearinghouseDelivery.State!=OpenPmsApiClaimDelivery.StateCancelled && clearinghouseDelivery.DateTimeCreated>=dateTimeSince-_timeSpanClocks;
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("LEGACY-SEND: the claim's delivery was not read: "+ex.GetType().Name);
				return null;
			}
		}

		///<summary>Each note that a program that ended left: the API is told, and the note goes; when the API does not answer, the rest waits for the next time. Returns how many are done.
		///Never throws ApiException.</summary>
		public int Run() {
			int count=0;
			List<LegacySendNote> listLegacySendNotes=_legacySendJournal.TakeLeft();
			try {
				foreach(LegacySendNote legacySendNote in listLegacySendNotes) {
					if(_timeProvider.GetUtcNow()-legacySendNote.Entry.DateTimeCreated>TimeSpanKept) {
						_legacySendJournal.Log("an old note of a send ("+legacySendNote.Entry.Step+") goes: the API never took it.");
						legacySendNote.Delete();
						continue;
					}
					bool? isDone=TellResult(legacySendNote.Entry,listLegacySendNotes.Select(x => x.Entry).ToList());
					if(isDone==null) {
						break;//no answer: the others would wait for one as long
					}
					if(isDone.Value) {
						legacySendNote.Delete();
						count++;
					}
				}
			}
			finally {
				listLegacySendNotes.ForEach(x => x.Dispose());
			}
			return count;
		}

		///<summary>True: done, the API has it or needs nothing. False: not now, for this one's own reason. Null: the API does not answer.</summary>
		private bool? TellResult(LegacySendEntry legacySendEntry,List<LegacySendEntry> listLegacySendEntries) {
			long legacySendNum=legacySendEntry.LegacySendNum;
			FinishLegacyClaimSendRequest finishLegacyClaimSendRequest;
			switch(legacySendEntry.Step) {
				case LegacySendStep.Asking:
					try {
						legacySendNum=FindBegun(legacySendEntry,listLegacySendEntries);
					}
					catch(ApiException ex) {
						ApiLog.Write("LEGACY-SEND: a send cut short at its beginning was not looked up: "+ex.ToLogLine());
						return IsNoAnswer(ex) ? (bool?)null : false;
					}
					if(legacySendNum==0) {
						return true;//nothing is begun
					}
					finishLegacyClaimSendRequest=MakeNotSent();
					break;
				case LegacySendStep.Begun:
				case LegacySendStep.FileNamed:
					finishLegacyClaimSendRequest=LegacyBatchFiles.Remove(legacySendEntry.CommBridge,legacySendEntry.ListPaths) ? MakeNotSent() : MakeNotKnown(legacySendEntry);
					break;
				case LegacySendStep.HandingOver:
					bool? isDelivered=legacySendEntry.CommBridge==EclaimsCommBridge.OpenPmsApi && legacySendEntry.Request.ClaimNums.Count>0
						? _funcIsDelivered(legacySendEntry.Request.ClaimNums[0],legacySendEntry.DateTimeAsked) : null;//that it has none proves nothing
					if(isDelivered==true) {
						finishLegacyClaimSendRequest=new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateSent,HandedOver=nameof(ClaimHandedOver.Answered) };
						break;
					}
					finishLegacyClaimSendRequest=MakeNotKnown(legacySendEntry);
					LegacyBatchFiles.Remove(legacySendEntry.CommBridge,legacySendEntry.ListPaths);//nothing left behind may go later
					break;
				default://Known
					finishLegacyClaimSendRequest=new FinishLegacyClaimSendRequest { Result=legacySendEntry.Result,HandedOver=legacySendEntry.HandedOver=="" ? null : legacySendEntry.HandedOver,
						MessageText=legacySendEntry.Result==LegacyFinish.StateNotSent ? null : ReadText(legacySendEntry) };
					break;
			}
			LegacyFinishResult legacyFinishResult=LegacyFinish.Tell(_legacySendApi,legacySendNum,finishLegacyClaimSendRequest);
			if(legacyFinishResult.Outcome!=LegacyFinishOutcome.Later) {
				return true;//also when it is settled another way: the API's word on it stands
			}
			return IsNoAnswer(legacyFinishResult.ApiException!) ? (bool?)null : false;
		}

		private static bool IsNoAnswer(ApiException apiException) {
			return apiException.Status==0;
		}

		private static FinishLegacyClaimSendRequest MakeNotSent() {
			return new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateNotSent,Reason=ReasonNotHandedOver };
		}

		private static FinishLegacyClaimSendRequest MakeNotKnown(LegacySendEntry legacySendEntry) {
			return new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateUnknown,Reason=ReasonHandingOver,MessageText=ReadText(legacySendEntry) };
		}

		///<summary>The send whose begin was asked and not known to be answered; 0 for none. The user who asked asks the same again with the same key: it gives the send it began, or begins one
		///now, which is ended at once like the other. For anybody else the API's list is read, for a key is its user's own.</summary>
		private long FindBegun(LegacySendEntry legacySendEntry,List<LegacySendEntry> listLegacySendEntries) {
			if(legacySendEntry.IdempotencyKey=="" || legacySendEntry.Request.ClaimNums.Count==0) {
				return 0;
			}
			if(legacySendEntry.UserNum==_userNum) {
				try {
					return _legacySendApi.Begin(legacySendEntry.Request,legacySendEntry.IdempotencyKey).LegacySendNum;
				}
				catch(ApiException ex) when(!IsNotAsked(ex)) {
					return 0;//refused, so the key began nothing: the API looks for it before it checks anything
				}
			}
			HashSet<long> hashSetClaimNums=new HashSet<long>(legacySendEntry.Request.ClaimNums);
			if(listLegacySendEntries.Any(x => x!=legacySendEntry && x.DateTimeCreated>=legacySendEntry.DateTimeCreated && x.Request.ClaimNums.Any(y => hashSetClaimNums.Contains(y)))) {
				return 0;//sent again since, so this one was not open; the later note tells its own
			}
			return _legacySendApi.ListOpen(legacySendEntry.Request.ClaimNums[0]).FirstOrDefault(x => x.State==LegacyFinish.StateSending
				&& x.UserNum==legacySendEntry.UserNum && string.Equals(x.ComputerName,legacySendEntry.ComputerName,StringComparison.OrdinalIgnoreCase)
				&& x.ClearinghouseNum==legacySendEntry.Request.ClearinghouseNum && hashSetClaimNums.SetEquals(x.Claims.Select(y => y.ClaimNum))
				&& (x.DateTimeBegun-legacySendEntry.DateTimeAsked).Duration()<=_timeSpanClocks)?.LegacySendNum??0;
		}

		///<summary>Whether the API did not look at the begin: no answer, or one of the session or the server.</summary>
		private static bool IsNotAsked(ApiException apiException) {
			return apiException.Status==0 || apiException.Status==401 || apiException.Status==403 || apiException.Status==408 || apiException.Status==429 || apiException.Status>=500
				|| (apiException.Status>=200 && apiException.Status<300);
		}

		///<summary>What went out, from the copy the program keeps of an X12 batch's file; null when there is none of this batch (the numbers begin again after 999).</summary>
		private static string? ReadText(LegacySendEntry legacySendEntry) {
			if(legacySendEntry.ListPaths.Count!=1 || !ClaimExportFolder.IsClaimFile(legacySendEntry.ListPaths[0])) {
				return null;
			}
			try {
				FileInfo fileInfo=new FileInfo(x837Controller.GetArchivePath(legacySendEntry.ListPaths[0]));
				if(!fileInfo.Exists || fileInfo.Length>ApiClaims.LegacyTextBytesMax || fileInfo.LastWriteTimeUtc<legacySendEntry.DateTimeCreated.UtcDateTime.AddMinutes(-1)) {
					return null;
				}
				return LegacyFinish.GetText(File.ReadAllText(fileInfo.FullName,Encoding.ASCII));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("LEGACY-SEND: the copy of a batch was not read: "+ex.GetType().Name);
				return null;
			}
		}
	}
}
