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
	///<summary>What the OpenPMS API's own clearinghouse says of a batch: whether it has it (null: it cannot say now), what its acknowledgment says of it as a whole (LegacyFinish.GetAckCode), and the
	///acknowledgment itself when it could be read.</summary>
	public sealed class LegacyTakenBatch {
		public bool? IsTaken;
		public string AckCode="";
		public string? Acknowledgment;
	}

	public sealed class LegacySendRecovery {
		///<summary>A note older than this is of no use any more: the API said long ago that nobody knows, and a person settled it.</summary>
		public static readonly TimeSpan TimeSpanKept=TimeSpan.FromDays(30);
		///<summary>How far this computer's clock and the API server's may be apart, and how long a begin may take.</summary>
		private static readonly TimeSpan _timeSpanClocks=TimeSpan.FromMinutes(5);
		public const string ReasonNotHandedOver="Open PMS stopped before the claims were handed over.";
		public const string ReasonMessageNotHandedOver="Open PMS stopped before the message was handed over.";
		public const string ReasonNoAnswer="Open PMS stopped before the answer came.";
		public const string ReasonHandingOver="Open PMS stopped while the claims were handed over.";
		public const string ReasonTaken="Open PMS stopped before it handed the claims over, but their file is gone from the export folder.";
		public const string ReasonRejected="The clearinghouse rejected the batch as a whole.";
		///<summary>How long the OpenPMS API may be at a batch whose sender got no answer: until then that it has none proves less than nothing.</summary>
		private static readonly TimeSpan _timeSpanApiBusy=TimeSpan.FromMinutes(5);
		///<summary>How long it is asked for what it cannot say at the moment, before the result is told without it.</summary>
		private static readonly TimeSpan _timeSpanApiAsked=TimeSpan.FromHours(1);
		///<summary>How long the acknowledgment of a batch that was not rejected is looked for: it says that the claims are accepted, which its batch says already.</summary>
		private static readonly TimeSpan _timeSpanAckAwaited=TimeSpan.FromDays(1);
		private readonly ILegacySendApi _legacySendApi;
		private readonly LegacySendJournal _legacySendJournal;
		private readonly TimeProvider _timeProvider;
		private readonly long _userNum;
		private readonly Func<LegacySendEntry,LegacyTakenBatch> _funcReadTaken;
		private readonly Func<LegacySendEntry,byte[],CdaAnswer> _funcReadCda;
		///<summary>Of the note that is told now: CdaFound.ActionStored.</summary>
		private Action? _actionStored;

		public LegacySendRecovery(ILegacySendApi legacySendApi,LegacySendJournal legacySendJournal,TimeProvider timeProvider,long userNum,
			Func<LegacySendEntry,LegacyTakenBatch> funcReadTaken,Func<LegacySendEntry,byte[],CdaAnswer>? funcReadCda=null)
		{
			_funcReadCda=funcReadCda??ReadCda;
			_legacySendApi=legacySendApi;
			_legacySendJournal=legacySendJournal;
			_timeProvider=timeProvider;
			_userNum=userNum;
			_funcReadTaken=funcReadTaken;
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
					string text=GetTextToShow(legacySendNote.Entry);
					if(text!="") {
						actionShow(text);
					}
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
		public const string TextShowSentAfterAll="The claims of {0} did go out, although Open PMS thought that they did not. They are marked as sent. Do not send them again.";
		public const string TextShowNotKnown="It is not known whether these claims went out on {0}, and the OpenPMS API did not record it. Ask the clearinghouse about them before you send them again.";

		public const string TextShowRejected="The clearinghouse rejected the claims sent on {0} as a whole, so none of them reached the insurance. Look at them, and send them again.";
		public const string TextShowFile="Open PMS stopped on {0} while it was sending claims, and this file of them is still in the export folder:";
		public const string TextShowFileThen="Look in the clearinghouse's own program first. If the claims are there already, or were sent again since with another file, delete this file. Otherwise they could go twice.";

		///<summary>"" when there is nothing left to say: the file is gone.</summary>
		private static string GetTextToShow(LegacySendEntry legacySendEntry) {
			string date=Api.PracticeClock.FromApi(legacySendEntry.DateTimeCreated).ToString("g",CultureInfo.CurrentCulture);
			List<string> listTexts=new List<string>();
			if(legacySendEntry.Outcome!=nameof(LegacyFinishOutcome.Recorded)) {
				listTexts.Add(GetTextResult(legacySendEntry,date));
			}
			else if(IsRejected(legacySendEntry)) {
				listTexts.Add(string.Format(CultureInfo.CurrentCulture,Lans.g("Eclaims",TextShowRejected),date));
			}
			List<string> listPaths=legacySendEntry.ListPathsLeft.FindAll(x => File.Exists(x));
			if(listPaths.Count>0) {
				listTexts.Add(string.Format(CultureInfo.CurrentCulture,Lans.g("Eclaims",TextShowFile),date)+"\r\n"+string.Join("\r\n",listPaths)+"\r\n"+Lans.g("Eclaims",TextShowFileThen));
			}
			return listTexts.Count==0 ? "" : string.Join("\r\n\r\n",listTexts)+"\r\n"+LegacySender.GetClaimNames(legacySendEntry.Request.ClaimNums);
		}

		private static bool IsRejected(LegacySendEntry legacySendEntry) {
			return legacySendEntry.Result==LegacyFinish.StateNotSent && legacySendEntry.AckCode==LegacyFinish.AckRejected;
		}

		private static string GetTextResult(LegacySendEntry legacySendEntry,string date) {
			bool isOtherwise=legacySendEntry.Outcome==nameof(LegacyFinishOutcome.SettledOtherwise);
			string text=legacySendEntry.IsSettledAsSent ? TextShowSentAfterAll : legacySendEntry.Result==LegacyFinish.StateSent ? (isOtherwise ? TextShowSentOtherwise : TextShowSent)
				: legacySendEntry.Result==LegacyFinish.StateNotSent && legacySendEntry.ListClaimNumsNotKnown.Count==0 ? (isOtherwise ? TextShowNotSentOtherwise : TextShowNotSent) : TextShowNotKnown;
			return string.Format(CultureInfo.CurrentCulture,Lans.g("Eclaims",text),date);
		}

		internal static void RunLeft(ILegacySendApi legacySendApi,LegacySendJournal legacySendJournal) {
			if(legacySendJournal.IsAny()) {
				new LegacySendRecovery(legacySendApi,legacySendJournal,TimeProvider.System,Security.CurUser.UserNum,x => ReadTaken(OpenPmsApiClearinghouse.CreateClient(),x)).Run();
			}
		}

		///<summary>What Canada's service answered, by the connection that the message went through.</summary>
		private static CdaAnswer ReadCda(LegacySendEntry legacySendEntry,byte[] arrayBytes) {
			return Canadian.ReadAnswer(arrayBytes,Clearinghouses.GetClearinghouse(legacySendEntry.Request.ClearinghouseNum)??new Clearinghouse { CommBridge=legacySendEntry.CommBridge });
		}

		///<summary>Of a message to Canada's networks, whose answer is in the note or may still have come (CdaLateAnswer). Null without one. isNotHandedOver: it was never given to the service.</summary>
		private FinishLegacyClaimSendRequest? FindCdaAnswer(LegacySendNote legacySendNote,out bool isNotHandedOver) {
			CdaFound cdaFound=CdaLateAnswer.Look(legacySendNote,x => _funcReadCda(legacySendNote.Entry,x));
			isNotHandedOver=cdaFound.IsNotHandedOver;
			_actionStored=cdaFound.ActionStored;
			return cdaFound.Answer==null ? null : CanadianFinish.Make(cdaFound.Answer,legacySendNote.Entry.Message);
		}

		///<summary>By the batch's own number, so that neither an earlier nor a later send of a claim answers for this one.</summary>
		public static LegacyTakenBatch ReadTaken(ClearinghouseApiClient clearinghouseApiClient,LegacySendEntry legacySendEntry) {
			if(legacySendEntry.BatchNumber==0 || legacySendEntry.Request.ClaimNums.Count==0) {
				return new LegacyTakenBatch { IsTaken=false };
			}
			LegacyTakenBatch legacyTakenBatch=new LegacyTakenBatch();
			try {
				ClearinghouseBatch? clearinghouseBatch=clearinghouseApiClient.GetBatchTaken(legacySendEntry.BatchNumber,legacySendEntry.Request.ClaimNums[0],legacySendEntry.DateTimeAsked-_timeSpanClocks);
				legacyTakenBatch.IsTaken=clearinghouseBatch!=null;
				if(clearinghouseBatch!=null) {
					legacyTakenBatch.AckCode=clearinghouseBatch.AckCode;
					legacyTakenBatch.Acknowledgment=clearinghouseBatch.AckReportNum==null ? null : clearinghouseApiClient.GetReportX12(clearinghouseBatch.AckReportNum.Value);
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {//of the acknowledgment alone: the batch is there all the same
				ApiLog.Write("LEGACY-SEND: "+(legacyTakenBatch.IsTaken==true ? "the acknowledgment of a batch" : "whether the batch was taken")+" was not read: "+ex.GetType().Name);
			}
			return legacyTakenBatch;
		}

		///<summary>Each note that a program that ended left: the API is told, and the note goes; when the API does not answer, the rest waits for the next time. Returns how many are done.
		///Never throws ApiException.</summary>
		public int Run() {
			int count=0;
			bool isAnswering=true;
			_legacySendJournal.RemoveOld(_timeProvider.GetUtcNow()-TimeSpanKept);
			List<LegacySendNote> listLegacySendNotes=_legacySendJournal.TakeLeft();
			try {
				if(listLegacySendNotes.Count>0 && !LegacyFinish.IsServedOrNotKnown(_legacySendApi)) {
					ApiLog.Write("LEGACY-SEND: this API does not serve the program's sends, so nothing is told: its \"not found\" would read as a refusal.");
					isAnswering=false;
				}
				foreach(LegacySendNote legacySendNote in listLegacySendNotes) {
					//Without an answer to one, the others are not asked about: they would wait for one as long.
					LegacySendStep legacySendStepBefore=legacySendNote.Entry.Step;
					bool? isDone=isAnswering ? TellResult(legacySendNote,listLegacySendNotes.Select(x => x.Entry).ToList()) : null;
					if(isDone==true) {
						//Kept: one that a person has to read, and one that has just begun to wait for its acknowledgment.
						if(legacySendNote.Entry.Step!=LegacySendStep.ToShow && (legacySendNote.Entry.Step!=LegacySendStep.AckAwaited || legacySendStepBefore==LegacySendStep.AckAwaited)) {
							legacySendNote.Delete();
						}
						count++;
						continue;
					}
					isAnswering&=isDone!=null;
					if(_timeProvider.GetUtcNow()-legacySendNote.Entry.DateTimeCreated>TimeSpanKept && legacySendNote.Entry.Answer==null) {//a Canadian carrier's answer may be a payment: it is not given up
						_legacySendJournal.Log("an old note of a send ("+legacySendNote.Entry.Step+"): the API never took it.");
						List<string> listPathsLeft=LegacyBatchFiles.FindLeft(legacySendNote.Entry.CommBridge,legacySendNote.Entry.ListFiles);
						if(legacySendNote.Entry.Step==LegacySendStep.Known) {
							SetToShow(legacySendNote,LegacyFinishOutcome.Refused);
						}
						else if(listPathsLeft.Count>0) {//never without a word while its file is there
							SetToShow(legacySendNote,LegacyFinishOutcome.Recorded,listPathsLeft);
						}
						else {
							if(CdaLateAnswer.IsOfCda(legacySendNote.Entry)) {
								CdaLateAnswer.RemoveLeft(legacySendNote.Entry);
							}
							legacySendNote.Delete();
						}
					}
				}
			}
			finally {
				listLegacySendNotes.ForEach(x => x.Dispose());
			}
			return count;
		}

		private static void SetToShow(LegacySendNote legacySendNote,LegacyFinishOutcome legacyFinishOutcome,List<string>? listPathsLeft=null,bool isSettledAsSent=false) {
			legacySendNote.Add(LegacySendStep.ToShow,x => {
				x.Outcome=legacyFinishOutcome.ToString();
				x.PathsLeft=listPathsLeft;
				x.IsSettledAsSent=isSettledAsSent;
			});
			legacySendNote.Dispose();
		}

		///<summary>What a stop came to, noted before the API is told: the files are looked at and removed once, not again each time the API does not answer. Another batch may have their names by
		///then.</summary>
		private static FinishLegacyClaimSendRequest Note(LegacySendNote legacySendNote,FinishLegacyClaimSendRequest finishLegacyClaimSendRequest) {
			legacySendNote.Add(LegacySendStep.Known,x => {
				x.Result=finishLegacyClaimSendRequest.Result;
				x.HandedOver=finishLegacyClaimSendRequest.HandedOver;
				x.Reason=finishLegacyClaimSendRequest.Reason;
				x.Acknowledgment=LegacySendJournal.Protect(finishLegacyClaimSendRequest.Acknowledgment);
				x.AckCode=finishLegacyClaimSendRequest.Reason==ReasonRejected ? LegacyFinish.AckRejected : LegacyFinish.GetAckCode(finishLegacyClaimSendRequest.Acknowledgment);
				x.PathsLeft=LegacyBatchFiles.FindLeft(legacySendNote.Entry.CommBridge,legacySendNote.Entry.ListFiles);
			});
			return finishLegacyClaimSendRequest;
		}

		///<summary>Nothing left behind may go later: removes the send's own files, unless one of its claims went (then the file may be how), or the API does not know the send any more. When a claim was
		///settled as not sent it may have been sent again, from any computer, and its new file can have the same name and the same content: LegacySendFile.FindAfterStop. What stays and may go is told to a
		///person. False: the API cannot say now, so nothing is removed yet. isRemoved: none is left that could go.</summary>
		private bool TryRemoveFiles(LegacySendEntry legacySendEntry,long legacySendNum,out bool isRemoved) {
			isRemoved=true;
			if(legacySendEntry.ListFiles.Count==0) {
				return true;
			}
			List<string> listStates;
			try {
				listStates=_legacySendApi.Get(legacySendNum).Claims.Select(x => x.State).ToList();
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: the send was not read, so its files stay: "+ex.ToLogLine());
				if(LegacyFinish.IsLater(ex)) {
					return false;
				}
				listStates=new List<string>();//a send the API does not know: nobody can say what came after it
			}
			if(listStates.Count>0 && !listStates.Contains(LegacyFinish.StateSent)) {
				LegacyBatchFiles.Remove(legacySendEntry.CommBridge,legacySendEntry.ListFiles,isAfterStop:true,isSettled:listStates.Contains(LegacyFinish.StateNotSent));
			}
			isRemoved=LegacyBatchFiles.FindLeft(legacySendEntry.CommBridge,legacySendEntry.ListFiles).Count==0;
			return true;
		}

		private static FinishLegacyClaimSendRequest MakeSent(string? acknowledgment) {
			return new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateSent,HandedOver=nameof(ClaimHandedOver.Answered),Acknowledgment=LegacyFinish.GetText(acknowledgment) };
		}

		///<summary>For a batch handed to the OpenPMS API's own clearinghouse, whose answer did not come or whose acknowledgment is lost: the result once it has the batch; else null, with isLater when it is
		///looked for again later. Its own try may still run at first, and that it cannot be asked now says nothing. That it has none proves nothing. A batch it rejected as a whole did not go; that is told
		///with its acknowledgment (the API marks the claims by it), and without one only when it cannot be read for an hour. isAckAwaited: the batch went, and its acknowledgment is looked for later.</summary>
		private FinishLegacyClaimSendRequest? FindTaken(LegacySendEntry legacySendEntry,out bool isLater,out bool isAckAwaited) {
			LegacyTakenBatch legacyTakenBatch=_funcReadTaken(legacySendEntry);
			TimeSpan timeSpanSince=_timeProvider.GetUtcNow()-legacySendEntry.DateTimeHandingOver;
			isAckAwaited=false;
			isLater=false;
			if(legacyTakenBatch.IsTaken!=true) {
				isLater=timeSpanSince<_timeSpanApiBusy || (legacyTakenBatch.IsTaken==null && timeSpanSince<_timeSpanApiAsked);
				return null;
			}
			if(legacyTakenBatch.Acknowledgment!=null) {
				return MakeSent(legacyTakenBatch.Acknowledgment);
			}
			if(legacyTakenBatch.AckCode!=LegacyFinish.AckRejected) {
				isAckAwaited=true;
				return MakeSent(null);
			}
			isLater=timeSpanSince<_timeSpanApiAsked;
			return isLater ? null : MakeRejected();
		}

		private static FinishLegacyClaimSendRequest MakeRejected() {
			return new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateNotSent,Reason=ReasonRejected };
		}

		///<summary>The acknowledgment that came with the batch and could not be kept in the note: read again from the batch; else a rejection is told as what it means. Null, with isLater: later.</summary>
		private FinishLegacyClaimSendRequest? FindLostAcknowledgment(LegacySendEntry legacySendEntry,out bool isLater,out bool isAckAwaited) {
			isLater=false;
			isAckAwaited=false;
			if(legacySendEntry.CommBridge==EclaimsCommBridge.OpenPmsApi) {
				LegacyTakenBatch legacyTakenBatch=_funcReadTaken(legacySendEntry);
				if(legacyTakenBatch.Acknowledgment!=null) {
					return MakeSent(legacyTakenBatch.Acknowledgment);
				}
				if(legacySendEntry.AckCode==LegacyFinish.AckRejected && _timeProvider.GetUtcNow()-legacySendEntry.DateTimeHandingOver<_timeSpanApiAsked) {
					isLater=true;
					return null;
				}
				isAckAwaited=legacySendEntry.AckCode!=LegacyFinish.AckRejected;
			}
			return legacySendEntry.AckCode==LegacyFinish.AckRejected ? MakeRejected() : null;
		}

		///<summary>True: done, the API has it, needs nothing, or a person has to read it (the note says so). False: not now, for this one's own reason. Null: the API does not answer.</summary>
		private bool? TellResult(LegacySendNote legacySendNote,List<LegacySendEntry> listLegacySendEntries) {
			LegacySendEntry legacySendEntry=legacySendNote.Entry;
			if(legacySendEntry.LegacyRequestNum!=0) {//LS-7
				return CanadianRequester.TellLeft(_legacySendApi,legacySendNote,x => _funcReadCda(legacySendEntry,x));
			}
			_actionStored=null;
			long legacySendNum=legacySendEntry.LegacySendNum;
			bool isAckAwaited=false;
			bool isLater;
			bool isOfCda=CdaLateAnswer.IsOfCda(legacySendEntry);
			FinishLegacyClaimSendRequest finishLegacyClaimSendRequest;
			switch(legacySendEntry.Step) {
				case LegacySendStep.Asking:
					try {
						long? legacySendNumFound=FindBegun(legacySendEntry,listLegacySendEntries);
						if(legacySendNumFound==null) {
							if(_timeProvider.GetUtcNow()-legacySendEntry.DateTimeCreated<TimeSpan.FromMinutes(10)) {
								ApiLog.Write("LEGACY-SEND: a send that may have begun was not found; its note, which says that nothing went, is kept.");
							}
							return false;
						}
						legacySendNum=legacySendNumFound.Value;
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
				case LegacySendStep.FileNamed when RamqBatch.IsOf(legacySendEntry):
				case LegacySendStep.Known when RamqBatch.IsOf(legacySendEntry):
					finishLegacyClaimSendRequest=RamqBatch.MakeFinishAfterStop(legacySendEntry);
					break;
				case LegacySendStep.Begun:
				case LegacySendStep.FileNamed:
					bool mayBeTaken=LegacyBatchFiles.MayBeTaken(legacySendEntry.CommBridge,legacySendEntry.ListFiles);
					if(!TryRemoveFiles(legacySendEntry,legacySendNum,out bool isRemoved)) {
						return null;
					}
					finishLegacyClaimSendRequest=Note(legacySendNote,isRemoved && !mayBeTaken ? MakeNotSent() : MakeNotKnown(legacySendEntry,mayBeTaken ? ReasonTaken : ReasonHandingOver));
					break;
				case LegacySendStep.HandingOver:
					if(isOfCda) {
						finishLegacyClaimSendRequest=FindCdaAnswer(legacySendNote,out bool isNotHandedOver)??(isNotHandedOver ? MakeNotSent()
							: new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateUnknown,Reason=ReasonHandingOver,MessageText=LegacyFinish.GetText(legacySendEntry.Message) });
						if(legacySendEntry.Answer==null) {
							Note(legacySendNote,finishLegacyClaimSendRequest);
						}
						break;
					}
					if(legacySendEntry.CommBridge==EclaimsCommBridge.OpenPmsApi) {
						FinishLegacyClaimSendRequest? finishTaken=FindTaken(legacySendEntry,out isLater,out isAckAwaited);
						if(isLater) {
							return false;
						}
						if(finishTaken!=null) {
							finishLegacyClaimSendRequest=Note(legacySendNote,finishTaken);
							break;
						}
					}
					if(!TryRemoveFiles(legacySendEntry,legacySendNum,out bool _)) {
						return null;
					}
					finishLegacyClaimSendRequest=Note(legacySendNote,MakeNotKnown(legacySendEntry,ReasonHandingOver));
					break;
				case LegacySendStep.AckAwaited when isOfCda:
					FinishLegacyClaimSendRequest? finishLate=FindCdaAnswer(legacySendNote,out bool _);
					if(finishLate==null) {
						return false;//the API knows that nobody knows; looked for again until the note is old
					}
					finishLegacyClaimSendRequest=finishLate;
					break;
				case LegacySendStep.AckAwaited:
					string? acknowledgment=_funcReadTaken(legacySendEntry).Acknowledgment;
					if(acknowledgment==null) {
						return _timeProvider.GetUtcNow()-legacySendEntry.DateTimeHandingOver>=_timeSpanAckAwaited;//its batch said already that it was not rejected
					}
					LegacyFinishResult legacyFinishResultAck=LegacyFinish.Tell(_legacySendApi,legacySendNum,MakeSent(acknowledgment));
					return legacyFinishResultAck.Outcome!=LegacyFinishOutcome.Later ? true : IsNoAnswer(legacyFinishResultAck.ApiException!) ? (bool?)null : false;
				case LegacySendStep.Known when isOfCda && legacySendEntry.Result!=LegacyFinish.StateNotSent:
					finishLegacyClaimSendRequest=FindCdaAnswer(legacySendNote,out bool _)??new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateUnknown,
						Reason=legacySendEntry.Reason,MessageText=LegacyFinish.GetText(legacySendEntry.Message) };
					break;
				default://Known
					bool isAckLost=legacySendEntry.Result==LegacyFinish.StateSent && legacySendEntry.Acknowledgment==null && legacySendEntry.AckCode!="";
					if(isAckLost || (legacySendEntry.CommBridge==EclaimsCommBridge.OpenPmsApi && legacySendEntry.Result==LegacyFinish.StateUnknown)) {
						FinishLegacyClaimSendRequest? finishTakenSince=isAckLost ? FindLostAcknowledgment(legacySendEntry,out isLater,out isAckAwaited)
							: FindTaken(legacySendEntry,out isLater,out isAckAwaited);
						if(isLater) {
							return false;
						}
						if(finishTakenSince!=null) {
							finishLegacyClaimSendRequest=Note(legacySendNote,finishTakenSince);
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
			LegacyFinishResult legacyFinishResult=CanadianFinish.Tell(_legacySendApi,legacySendNum,finishLegacyClaimSendRequest,out bool _);
			if(legacyFinishResult.Outcome==LegacyFinishOutcome.Later) {
				return IsNoAnswer(legacyFinishResult.ApiException!) ? (bool?)null : false;
			}
			if(isOfCda && legacyFinishResult.Outcome==LegacyFinishOutcome.Refused && (legacySendEntry.Answer!=null || CanadianRequester.IsOfOtherUser(legacyFinishResult.ApiException!))) {
				return false;//a carrier's answer, here or still to come, is not given up: it may be a payment, and the API may take it after an update, or from another user
			}
			if(isOfCda && legacyFinishResult.Outcome==LegacyFinishOutcome.Recorded && finishLegacyClaimSendRequest.ResponseText!=null) {
				_actionStored?.Invoke();//what the answer asks of staff is an alert of the API's
				return true;
			}
			if(isOfCda && legacyFinishResult.Outcome==LegacyFinishOutcome.Recorded && finishLegacyClaimSendRequest.Result==LegacyFinish.StateUnknown && legacySendEntry.Answer==null) {
				legacySendNote.Add(LegacySendStep.AckAwaited);
				legacySendNote.Dispose();
				return true;
			}
			//Of a send this program knows nothing of, somebody else's word on it stands, and there is nothing to tell a person. Else they have to read it, as in the window. That the claims went, by the
			//insurance's answer or because the API's own clearinghouse has the batch, is the result, unless this program told that they did not.
			bool isRefused=legacyFinishResult.Outcome==LegacyFinishOutcome.Refused || (legacyFinishResult.Outcome==LegacyFinishOutcome.SettledOtherwise
				&& finishLegacyClaimSendRequest.Result!=LegacyFinish.StateUnknown && !(legacyFinishResult.IsSettledAsSent && finishLegacyClaimSendRequest.Result==LegacyFinish.StateSent));
			if(isRefused && legacySendEntry.Step!=LegacySendStep.Known) {
				Note(legacySendNote,finishLegacyClaimSendRequest);
			}
			if(isRefused || IsRejected(legacySendEntry) || legacySendEntry.ListPathsLeft.Exists(x => File.Exists(x))) {
				SetToShow(legacySendNote,isRefused ? legacyFinishResult.Outcome : LegacyFinishOutcome.Recorded,isSettledAsSent:isRefused && legacyFinishResult.IsSettledAsSent);
			}
			else if(isAckAwaited && legacyFinishResult.Outcome==LegacyFinishOutcome.Recorded) {
				legacySendNote.Add(LegacySendStep.AckAwaited);
				legacySendNote.Dispose();
			}
			return true;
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

		///<summary>The send whose begin was asked and not known to be answered; 0 for none; null when there may be one that was not found. The user who asked asks the same again with the same key: it gives the send it began, or begins one
		///now, which is ended at once like the other. For anybody else the API's list is read, for a key is its user's own.</summary>
		private long? FindBegun(LegacySendEntry legacySendEntry,List<LegacySendEntry> listLegacySendEntries) {
			if(legacySendEntry.IdempotencyKey=="" || legacySendEntry.Request.ClaimNums.Count==0) {
				return 0;
			}
			if(legacySendEntry.UserNum==_userNum) {
				try {
					return _legacySendApi.Begin(legacySendEntry.Request,legacySendEntry.IdempotencyKey).LegacySendNum;
				}
				catch(ApiException ex) when(!LegacyFinish.IsNotAsked(ex)) {
					if(ex.Code!=LegacyFinish.CodeIdempotencyMismatch) {
						return 0;//refused, so the key began nothing: the API looks for it before it checks anything
					}
					//The key did begin a send, asked in other words than now. An older API does not say which: it is in the list.
					if(ex.LegacySendNum>0) {
						return ex.LegacySendNum;
					}
				}
			}
			HashSet<long> hashSetClaimNums=new HashSet<long>(legacySendEntry.Request.ClaimNums);
			if(listLegacySendEntries.Any(x => x!=legacySendEntry && x.LegacySendNum>0 && x.DateTimeCreated>=legacySendEntry.DateTimeCreated
				&& x.Request.ClaimNums.Any(y => hashSetClaimNums.Contains(y))))
			{
				return 0;//a send of its claims was begun since, so this one was not open; the later note tells its own
			}
			//Open: being sent, or not known, which the API makes of it when its time is over.
			return _legacySendApi.ListOpen(legacySendEntry.Request.ClaimNums[0]).FirstOrDefault(x => (x.State==LegacyFinish.StateSending || x.State==LegacyFinish.StateUnknown)
				&& x.UserNum==legacySendEntry.UserNum && string.Equals(x.ComputerName,legacySendEntry.ComputerName,StringComparison.OrdinalIgnoreCase)
				&& x.ClearinghouseNum==legacySendEntry.Request.ClearinghouseNum && hashSetClaimNums.SetEquals(x.Claims.Select(y => y.ClaimNum))
				&& (x.DateTimeBegun-legacySendEntry.DateTimeAsked).Duration()<=_timeSpanClocks)?.LegacySendNum;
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
