// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, section 6.4): after the program or the computer stopped, or the OpenPMS API was away, says what became of the sends this computer
// asked about, from its notes (LegacySendJournal). It never sends a claim. What the note cannot tell is told as not known, which a person settles.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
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
		public const string ReasonTaken="Open PMS stopped before it handed the claims over, but their file is gone from the export folder.";
		///<summary>How long the OpenPMS API may be at a batch whose sender got no answer: until then that it has none proves less than nothing.</summary>
		private static readonly TimeSpan _timeSpanApiBusy=TimeSpan.FromMinutes(5);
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
			if(ActionShowProgram!=null && IsAnyToShow(legacySendJournal)) {
				ActionShowProgram();
			}
		}

		///<summary>Set once at start-up: calls ShowLeft on the main window's thread, without waiting for it.</summary>
		public static Action? ActionShowProgram { get; set; }

		///<summary>ShowLeft of this computer's notes.</summary>
		public static void ShowLeft(Action<string> actionShow) {
			ShowLeft(LegacySender.MakeJournal(),actionShow);
		}

		private static bool IsAnyToShow(LegacySendJournal legacySendJournal) {
			List<LegacySendNote> listLegacySendNotes=legacySendJournal.TakeToShow();
			listLegacySendNotes.ForEach(x => x.Dispose());
			return listLegacySendNotes.Count>0;
		}

		///<summary>What the API did not take, or has otherwise, and nobody has read yet: shown one after another, each note going only once it was. actionShow returns when it was read.</summary>
		internal static void ShowLeft(LegacySendJournal legacySendJournal,Action<string> actionShow) {
			List<LegacySendNote> listLegacySendNotes=legacySendJournal.TakeToShow();
			try {
				foreach(LegacySendNote legacySendNote in listLegacySendNotes) {
					actionShow(GetTextToShow(legacySendNote.Entry));
					legacySendNote.Delete();
				}
			}
			finally {
				listLegacySendNotes.ForEach(x => x.Dispose());
			}
		}

		public const string TextShowSent="These claims went out on {0}, but the OpenPMS API did not record it. Do not send them again. Tell your administrator.";
		public const string TextShowSentOtherwise="These claims went out on {0}, but the OpenPMS API says they did not. Do not send them again. Tell your administrator.";
		public const string TextShowNotSent="These claims did not go out on {0}, and the OpenPMS API did not record it. Look at them, and send those that are still waiting.";
		public const string TextShowNotSentOtherwise="These claims did not go out from this computer on {0}, but the OpenPMS API says they did. Look at each before you rely on it.";
		public const string TextShowNotKnown="It is not known whether these claims went out on {0}, and the OpenPMS API did not record it. Ask the clearinghouse about them before you send them again.";

		private static string GetTextToShow(LegacySendEntry legacySendEntry) {
			bool isOtherwise=legacySendEntry.Outcome==nameof(LegacyFinishOutcome.SettledOtherwise);
			string text=legacySendEntry.Result==LegacyFinish.StateSent ? (isOtherwise ? TextShowSentOtherwise : TextShowSent)
				: legacySendEntry.Result==LegacyFinish.StateNotSent && legacySendEntry.ListClaimNumsNotKnown.Count==0 ? (isOtherwise ? TextShowNotSentOtherwise : TextShowNotSent) : TextShowNotKnown;
			return string.Format(CultureInfo.CurrentCulture,Lans.g("Eclaims",text),legacySendEntry.DateTimeCreated.LocalDateTime.ToString("g",CultureInfo.CurrentCulture))+"\r\n"
				+LegacySender.GetClaimNames(legacySendEntry.Request.ClaimNums);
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
			_legacySendJournal.RemoveOld(_timeProvider.GetUtcNow()-TimeSpanKept);
			List<LegacySendNote> listLegacySendNotes=_legacySendJournal.TakeLeft();
			try {
				foreach(LegacySendNote legacySendNote in listLegacySendNotes) {
					if(_timeProvider.GetUtcNow()-legacySendNote.Entry.DateTimeCreated>TimeSpanKept) {
						_legacySendJournal.Log("an old note of a send ("+legacySendNote.Entry.Step+"): the API never took it.");
						if(legacySendNote.Entry.Step==LegacySendStep.Known) {
							SetToShow(legacySendNote,LegacyFinishOutcome.Refused);
							continue;
						}
						LegacyBatchFiles.Remove(legacySendNote.Entry.CommBridge,legacySendNote.Entry.ListFiles);//nothing left behind may go later
						legacySendNote.Delete();
						continue;
					}
					bool? isDone=TellResult(legacySendNote,listLegacySendNotes.Select(x => x.Entry).ToList());
					if(isDone==null) {
						break;//no answer: the others would wait for one as long
					}
					if(isDone.Value) {
						if(legacySendNote.Entry.Step!=LegacySendStep.ToShow) {
							legacySendNote.Delete();
						}
						count++;
					}
				}
			}
			finally {
				listLegacySendNotes.ForEach(x => x.Dispose());
			}
			return count;
		}

		private static void SetToShow(LegacySendNote legacySendNote,LegacyFinishOutcome legacyFinishOutcome) {
			legacySendNote.Add(LegacySendStep.ToShow,x => x.Outcome=legacyFinishOutcome.ToString());
			legacySendNote.Dispose();
		}

		///<summary>What a stop came to, noted before the API is told: the files are looked at and removed once, not again each time the API does not answer. Another batch may have their names by
		///then.</summary>
		private static FinishLegacyClaimSendRequest Note(LegacySendNote legacySendNote,FinishLegacyClaimSendRequest finishLegacyClaimSendRequest) {
			legacySendNote.Add(LegacySendStep.Known,x => {
				x.Result=finishLegacyClaimSendRequest.Result;
				x.HandedOver=finishLegacyClaimSendRequest.HandedOver;
				x.Reason=finishLegacyClaimSendRequest.Reason;
			});
			return finishLegacyClaimSendRequest;
		}

		///<summary>For a batch handed to the OpenPMS API's own clearinghouse without an answer: true, it has it; false, it has not said so in time; null, look again later. Its own try may still
		///run at first, and that it cannot be asked now says nothing.</summary>
		private bool? IsDeliveredByNow(LegacySendEntry legacySendEntry) {
			if(legacySendEntry.Request.ClaimNums.Count==0) {
				return false;
			}
			bool? isDelivered=_funcIsDelivered(legacySendEntry.Request.ClaimNums[0],legacySendEntry.DateTimeAsked);
			if(isDelivered==true) {
				return true;
			}
			TimeSpan timeSpanSince=_timeProvider.GetUtcNow()-legacySendEntry.DateTimeAsked;
			return timeSpanSince<_timeSpanApiBusy || (isDelivered==null && timeSpanSince<_timeSpanApiAsked) ? (bool?)null : false;//that it has none proves nothing
		}

		private static readonly TimeSpan _timeSpanApiAsked=TimeSpan.FromHours(1);

		///<summary>True: done, the API has it, needs nothing, or a person has to read it (the note says so). False: not now, for this one's own reason. Null: the API does not answer.</summary>
		private bool? TellResult(LegacySendNote legacySendNote,List<LegacySendEntry> listLegacySendEntries) {
			LegacySendEntry legacySendEntry=legacySendNote.Entry;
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
					bool mayBeTaken=LegacyBatchFiles.MayBeTaken(legacySendEntry.CommBridge,legacySendEntry.ListFiles);
					bool isRemoved=LegacyBatchFiles.Remove(legacySendEntry.CommBridge,legacySendEntry.ListFiles);
					finishLegacyClaimSendRequest=Note(legacySendNote,isRemoved && !mayBeTaken ? MakeNotSent() : MakeNotKnown(legacySendEntry,mayBeTaken ? ReasonTaken : ReasonHandingOver));
					break;
				case LegacySendStep.HandingOver:
					if(legacySendEntry.CommBridge==EclaimsCommBridge.OpenPmsApi) {
						bool? isDelivered=IsDeliveredByNow(legacySendEntry);
						if(isDelivered==null) {
							return false;
						}
						if(isDelivered==true) {
							finishLegacyClaimSendRequest=Note(legacySendNote,MakeDelivered());
							break;
						}
					}
					LegacyBatchFiles.Remove(legacySendEntry.CommBridge,legacySendEntry.ListFiles);//nothing left behind may go later
					finishLegacyClaimSendRequest=Note(legacySendNote,MakeNotKnown(legacySendEntry,ReasonHandingOver));
					break;
				default://Known
					if(legacySendEntry.CommBridge==EclaimsCommBridge.OpenPmsApi && legacySendEntry.Result==LegacyFinish.StateUnknown) {
						bool? isDeliveredSince=IsDeliveredByNow(legacySendEntry);
						if(isDeliveredSince==null) {
							return false;
						}
						if(isDeliveredSince==true) {
							finishLegacyClaimSendRequest=Note(legacySendNote,MakeDelivered());
							break;
						}
					}
					finishLegacyClaimSendRequest=new FinishLegacyClaimSendRequest { Result=legacySendEntry.Result,HandedOver=legacySendEntry.HandedOver=="" ? null : legacySendEntry.HandedOver,
						Reason=legacySendEntry.Result==LegacyFinish.StateSent ? null : legacySendEntry.Reason,Acknowledgment=legacySendEntry.Result==LegacyFinish.StateSent ? legacySendEntry.Acknowledgment : null,
						MessageText=legacySendEntry.Result==LegacyFinish.StateNotSent && legacySendEntry.ListClaimNumsNotKnown.Count==0 ? null : ReadText(legacySendEntry) };
					if(legacySendEntry.ListClaimNumsNotKnown.Count>0) {
						finishLegacyClaimSendRequest.ClaimResults=legacySendEntry.ListClaimNumsNotKnown.Select(x => new FinishLegacyClaimSendRequestClaimResultsItem { ClaimNum=x,
							Result=LegacyFinish.StateUnknown }).ToList();
					}
					break;
			}
			LegacyFinishResult legacyFinishResult=LegacyFinish.Tell(_legacySendApi,legacySendNum,finishLegacyClaimSendRequest);
			if(legacyFinishResult.Outcome==LegacyFinishOutcome.Later) {
				return IsNoAnswer(legacyFinishResult.ApiException!) ? (bool?)null : false;
			}
			//Of a send this program knows nothing of, somebody else's word on it stands, and there is nothing to tell a person. Else they have to read it, as in the window.
			if(legacyFinishResult.Outcome==LegacyFinishOutcome.Refused
				|| (legacyFinishResult.Outcome==LegacyFinishOutcome.SettledOtherwise && finishLegacyClaimSendRequest.Result!=LegacyFinish.StateUnknown))
			{
				if(legacySendEntry.Step!=LegacySendStep.Known) {
					Note(legacySendNote,finishLegacyClaimSendRequest);
				}
				SetToShow(legacySendNote,legacyFinishResult.Outcome);
			}
			return true;
		}

		private static FinishLegacyClaimSendRequest MakeDelivered() {
			return new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateSent,HandedOver=nameof(ClaimHandedOver.Answered) };
		}

		private static bool IsNoAnswer(ApiException apiException) {
			return apiException.Status==0;
		}

		private static FinishLegacyClaimSendRequest MakeNotSent() {
			return new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateNotSent,Reason=ReasonNotHandedOver };
		}

		private static FinishLegacyClaimSendRequest MakeNotKnown(LegacySendEntry legacySendEntry,string reason) {
			return new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateUnknown,Reason=reason,MessageText=ReadText(legacySendEntry) };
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
				catch(ApiException ex) when(!LegacyFinish.IsNotAsked(ex)) {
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

		///<summary>What went out, from the copy the program keeps of an X12 batch's file; null when there is none of this very batch (the numbers begin again after 999).</summary>
		private static string? ReadText(LegacySendEntry legacySendEntry) {
			if(legacySendEntry.ListFiles.Count!=1 || !ClaimExportFolder.IsClaimFile(legacySendEntry.ListFiles[0].Path)) {
				return null;
			}
			LegacySendFile legacySendFile=legacySendEntry.ListFiles[0];
			try {
				FileInfo fileInfo=new FileInfo(x837Controller.GetArchivePath(legacySendFile.Path));
				if(!fileInfo.Exists || fileInfo.Length!=legacySendFile.Size || fileInfo.Length>ApiClaims.LegacyTextBytesMax) {
					return null;
				}
				byte[] arrayBytes=File.ReadAllBytes(fileInfo.FullName);
				return legacySendFile.IsContent(arrayBytes) ? LegacyFinish.GetText(Encoding.ASCII.GetString(arrayBytes)) : null;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("LEGACY-SEND: the copy of a batch was not read: "+ex.GetType().Name);
				return null;
			}
		}
	}
}
