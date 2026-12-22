// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3): a recorded visit from its closed file to its job. DictationSender's steps, each noted
// before the next, so that nothing is sent twice; with what a visit adds: nothing leaves the computer that nobody is known to have agreed to; the patient's
// answer is read again before the recording is copied, and a decline since then deletes it everywhere; the copy of a long file goes on where it was cut off
// (VisitCopier); and what the API refuses of a visit is said in its own words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>What sending a visit came to: its job; or that it was deleted; or why neither, in staff words, with the recording kept here.</summary>
	public sealed class VisitSendResult {
		public SpeechJob? Job { get; private set; }
		public string Problem { get; private set; }="";
		public bool CanRetry { get; private set; }
		///<summary>The recording is gone, for the reason in Problem.</summary>
		public bool IsDeleted { get; private set; }
		///<summary>It was deleted because the patient has declined since.</summary>
		public bool IsDeclined { get; private set; }

		internal static VisitSendResult From(DictationSendResult dictationSendResult) {
			return new VisitSendResult { Job=dictationSendResult.Job,Problem=dictationSendResult.Problem,CanRetry=dictationSendResult.CanRetry };
		}

		internal static VisitSendResult Failed(string problem,bool canRetry=true) {
			return new VisitSendResult { Problem=problem,CanRetry=canRetry };
		}

		internal static VisitSendResult Deleted(string problem,bool isDeclined=false) {
			return new VisitSendResult { Problem=problem,IsDeleted=true,IsDeclined=isDeclined };
		}
	}

	///<summary>The steps from a visit's closed recording to its job. One recording at a time.</summary>
	public sealed class VisitSender:DictationSender {
		public const string PlaceWindow="VisitRecording";
		public const string KeyAptNum="AptNum";
		private readonly VisitOutbox _visitOutbox;
		private readonly DictationFolder _dictationFolder;
		private readonly SpeechClient _speechClient;
		private readonly VisitConsents _visitConsents;
		private readonly Action<string> _actionLog;
		private readonly CancellationToken _cancellationToken;
		///<summary>What the API refused last, "" for nothing.</summary>
		private string _codeRefused="";
		public Action<VisitCopyProgress> ActionProgress { get; set; }=x => { };
		///<summary>The practice's, for the day the job says it was recorded.</summary>
		public TimeZoneInfo TimeZone { get; set; }=TimeZoneInfo.Local;

		///<summary>cancellationToken: ends the copy (the user logs off); the recording is kept.</summary>
		public VisitSender(VisitOutbox visitOutbox,DictationFolder dictationFolder,SpeechClient speechClient,bool hasSpeakingProvider,Action<string>? actionLog=null,
			CancellationToken cancellationToken=default)
			:base(visitOutbox.Files,dictationFolder,speechClient,hasSpeakingProvider,actionLog)
		{
			_visitOutbox=visitOutbox;
			_dictationFolder=dictationFolder;
			_speechClient=speechClient;
			_actionLog=actionLog??ApiLog.Write;
			_visitConsents=new VisitConsents(speechClient,_actionLog);
			_cancellationToken=cancellationToken;
			JobKind=SpeechClient.KindAmbient;
		}

		///<summary>Does the steps that are left, then deletes the recording here. On a failure everything is kept for the next call. Never throws for the
		///disk, the folder or the API. (DictationSender.Send is for its own recordings.)</summary>
		public VisitSendResult SendVisit(DictationClaim dictationClaim,string prompt) {
			DictationUnsent dictationUnsent=dictationClaim.Unsent;
			if(dictationUnsent.IsAgreed!=true) {
				_visitOutbox.Erase(dictationClaim,_dictationFolder,_speechClient);
				return VisitSendResult.Deleted(VisitTexts.DeletedNotAgreed);
			}
			VisitSendResult? visitSendResult=EraseIfDeclined(dictationClaim,out string problem);
			if(visitSendResult!=null || problem!="") {
				return visitSendResult??VisitSendResult.Failed(problem+" "+DictationTexts.KeptHere);
			}
			try {
				DictationSendResult dictationSendResult=SendOnce(dictationClaim,prompt);
				if(dictationSendResult.Job==null && _codeRefused==_codeProvider) {
					dictationUnsent.ProvNum=0;//hidden since the visit began: the job is then its author's alone
					dictationSendResult=SendOnce(dictationClaim,prompt);
				}
				if(dictationSendResult.Job==null && _codeRefused==VisitTexts.CodeNoConsent) {
					visitSendResult=EraseIfDeclined(dictationClaim,out problem);//declined while it was copied
				}
				return visitSendResult??VisitSendResult.From(dictationSendResult);
			}
			catch(OperationCanceledException) {
				return VisitSendResult.Failed(DictationTexts.NotSent+" "+DictationTexts.KeptHere);
			}
		}

		private const string _codeProvider="provider";

		private DictationSendResult SendOnce(DictationClaim dictationClaim,string prompt) {
			_codeRefused="";
			return Send(dictationClaim,prompt);
		}

		///<summary>The result when the patient has declined; null with problem "" to go on, or problem saying that nobody knows now.</summary>
		private VisitSendResult? EraseIfDeclined(DictationClaim dictationClaim,out string problem) {
			problem="";
			VisitConsent visitConsent=_visitConsents.Read(dictationClaim.Unsent.PatNum,0);
			if(visitConsent.State==VisitConsentState.Unreachable) {
				problem=visitConsent.Problem;
				return null;
			}
			if(visitConsent.State!=VisitConsentState.Declined) {
				return null;
			}
			_visitOutbox.Erase(dictationClaim,_dictationFolder,_speechClient);
			return VisitSendResult.Deleted(VisitTexts.DeletedDeclined,isDeclined:true);
		}

		private protected override SpeechPlace GetPlace(DictationUnsent dictationUnsent) {
			CheckAgreed(dictationUnsent);
			return new SpeechPlace { Window=PlaceWindow,Field=DictationTarget.FieldNote,Keys=JsonSerializer.SerializeToElement(new Dictionary<string,long> {
				{ KeyAptNum,dictationUnsent.AptNum },{ VisitRecorded.Key,VisitRecorded.ToKey(TimeZoneInfo.ConvertTime(dictationUnsent.DateTimeCreated,TimeZone).DateTime) } }) };
		}

		private protected override DictationSendResult? GetRefusal(DictationUnsent dictationUnsent,ApiException apiException) {
			_codeRefused=apiException.Code;
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				if(apiFieldError.Field=="ProvNum" && dictationUnsent.ProvNum>0) {
					_codeRefused=_codeProvider;
				}
			}
			string text=VisitTexts.GetSendRefusal(apiException.Code);
			if(text=="") {
				return null;
			}
			_actionLog("Visit recording "+dictationUnsent.Id+" is not sent (after "+dictationUnsent.Step+"): "+apiException.ToLogLine());
			return DictationSendResult.Failed(text+" "+DictationTexts.KeptHere,true);
		}

		///<summary>Whatever calls it: no recording leaves the computer without the Yes.</summary>
		private static void CheckAgreed(DictationUnsent dictationUnsent) {
			if(dictationUnsent.IsAgreed!=true) {
				throw new InvalidOperationException("Nobody is known to have agreed to this recording.");
			}
		}

		private protected override DictationSendResult? Copy(DictationClaim dictationClaim) {
			DictationUnsent dictationUnsent=dictationClaim.Unsent;
			CheckAgreed(dictationUnsent);
			if(!File.Exists(dictationClaim.PathWav)) {
				return DictationSendResult.Failed(VisitTexts.LocalGone,false);
			}
			TimeSpan? timeSpanSound=DictationOutbox.GetSound(dictationClaim.PathWav);
			if(timeSpanSound==TimeSpan.Zero) {
				return DictationSendResult.Failed(VisitTexts.NothingRecorded,false);
			}
			if(timeSpanSound!=null) {
				dictationUnsent.Seconds=timeSpanSound.Value.TotalSeconds;
			}
			bool isToGoOn=dictationUnsent.GetStep()==DictationStep.Copying && DictationFolder.IsName(dictationUnsent.AudioFileName)
				&& dictationUnsent.BytesCopied>0;
			if(isToGoOn) {
				try {
					return Copy(dictationClaim,dictationUnsent.BytesCopied!.Value);
				}
				catch(Exception ex) when(ex is InvalidDataException || ex is FileNotFoundException || ex is UnauthorizedAccessException) {
					//Gone, not the recording's beginning, or a folder that lets nobody write on in a file: copied anew under another name.
					_actionLog("Visit recording "+dictationUnsent.Id+": its copy could not go on, so it starts again: "+ex.GetType().Name);
				}
			}
			if(dictationUnsent.GetStep()==DictationStep.Copying && DictationFolder.IsName(dictationUnsent.AudioFileName)) {
				_dictationFolder.TryDelete(dictationUnsent.AudioFileName);//half a copy, which no job names
			}
			dictationUnsent.AudioFileName=DictationFolder.MakeName();
			dictationUnsent.AudioSha256="";
			dictationUnsent.BytesCopied=null;
			dictationUnsent.IdempotencyKey=Guid.NewGuid().ToString("N");
			_visitOutbox.Files.SaveStep(dictationUnsent,DictationStep.Copying);
			try {
				return Copy(dictationClaim,0);
			}
			catch(UnauthorizedAccessException ex) {
				return FailCopy(dictationUnsent,ex);
			}
		}

		///<summary>Null when the copy is whole, else why not. Throws what a copy that cannot go on throws.</summary>
		private DictationSendResult? Copy(DictationClaim dictationClaim,long bytesNoted) {
			DictationUnsent dictationUnsent=dictationClaim.Unsent;
			VisitCopier visitCopier=new VisitCopier(_dictationFolder) { ActionProgress=ActionProgress,ActionNoted=x => {
				dictationUnsent.BytesCopied=x;
				try {
					_visitOutbox.Save(dictationUnsent);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					_actionLog("Visit recording "+dictationUnsent.Id+": how far its copy is could not be noted: "+ex.GetType().Name);
				}
			} };
			try {
				dictationUnsent.AudioSha256=visitCopier.Copy(dictationClaim.PathWav,dictationUnsent.AudioFileName,bytesNoted,_cancellationToken);
			}
			catch(IOException ex) when(!(ex is FileNotFoundException)) {
				return FailCopy(dictationUnsent,ex);
			}
			_visitOutbox.Files.SaveStep(dictationUnsent,DictationStep.Copied);
			return null;
		}

		private DictationSendResult FailCopy(DictationUnsent dictationUnsent,Exception ex) {
			_actionLog("Visit recording "+dictationUnsent.Id+": the copy to the dictation folder failed: "+ex.GetType().Name);
			return DictationSendResult.Failed(DictationTexts.FolderNotReached+" "+DictationTexts.KeptHere,true);
		}
	}
}
