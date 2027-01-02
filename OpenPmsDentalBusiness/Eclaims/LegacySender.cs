// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, sections 6 and 8.2): a batch of claims through the program's own connection, at a practice whose claims the OpenPMS API keeps. The
// program asks first (beginLegacyClaimSend: the API checks, gives the batch its number and marks the claims), then makes the file and hands it over, then says what became of it
// (finishLegacyClaimSend: the API writes everything a send writes). Before each step the computer's own note says what is about to happen (LegacySendJournal), so a claim never goes twice by itself,
// wherever the program or the computer stops. The program writes nothing of the claims area here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>The part of a send that knows the connection: makes the batch's file and hands it over.</summary>
	public interface ILegacyBatch {
		///<summary>Before the file: the clearinghouse's row with what the API gave the send to sign in with, from here on in place of the row it was made with.</summary>
		void SignIn(Clearinghouse clearinghouseSignedIn);
		///<summary>The text of what goes out; "" when it could not be made, with the reason in error or among the messages. listLegacyClaimFiles: the files as the API made them, to be
		///written as they are (LegacyClaimFiles.AreWhole); null: the program makes them.</summary>
		string MakeFile(int batchNum,List<LegacyClaimFile>? listLegacyClaimFiles,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage,out string error);
		ClaimLaunchResult HandOver(int batchNum,string messageText,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage);
		///<summary>Canada (CanadianClaimBatch): the file is the hand-over and is written there, not in MakeFile, and an answer comes back with it.</summary>
		bool IsFileWrittenInHandOver => false;
		///<summary>Once the API began the send: the numbers that it gave, and the send's note.</summary>
		void SetBegun(LegacyClaimSend legacyClaimSend,LegacySendNote legacySendNote) { }
		///<summary>What came back from Canada's network. Null for every other connection.</summary>
		CdaAnswer? Answer => null;
		///<summary>The API has the result.</summary>
		void Stored() { }
	}

	///<summary>A batch through a clearinghouse's connection, by the code every send of the program uses (Eclaims).</summary>
	public sealed class LegacyConnectionBatch:ILegacyBatch {
		///<summary>Gone with the batch, which is made for one send.</summary>
		private Clearinghouse _clearinghouseClin;
		private readonly List<ClaimSendQueueItem> _listClaimSendQueueItems;
		private readonly EnumClaimMedType _enumClaimMedType;
		private readonly IFormClaimFormItemEdit? _formClaimFormItemEdit;
		private readonly Renaissance.FillRenaissanceDelegate? _fillRenaissance;
		private readonly bool _isAutomatic;

		public LegacyConnectionBatch(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> listClaimSendQueueItems,EnumClaimMedType enumClaimMedType,
			IFormClaimFormItemEdit? formClaimFormItemEdit,Renaissance.FillRenaissanceDelegate? fillRenaissance,bool isAutomatic)
		{
			_clearinghouseClin=clearinghouseClin;
			_listClaimSendQueueItems=listClaimSendQueueItems;
			_enumClaimMedType=enumClaimMedType;
			_formClaimFormItemEdit=formClaimFormItemEdit;
			_fillRenaissance=fillRenaissance;
			_isAutomatic=isAutomatic;
		}

		public void SignIn(Clearinghouse clearinghouseSignedIn) {
			_clearinghouseClin=clearinghouseSignedIn;
		}

		public string MakeFile(int batchNum,List<LegacyClaimFile>? listLegacyClaimFiles,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage,out string error) {
			return Eclaims.MakeFile(_clearinghouseClin,_listClaimSendQueueItems,batchNum,_enumClaimMedType,_formClaimFormItemEdit!,_fillRenaissance!,_isAutomatic,claimLaunchReport,
				actionMessage,out error,listLegacyClaimFiles);
		}

		public ClaimLaunchResult HandOver(int batchNum,string messageText,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage) {
			return Eclaims.HandOver(_clearinghouseClin,_listClaimSendQueueItems,batchNum,messageText,_enumClaimMedType,claimLaunchReport,actionMessage,isWaitShown:true);
		}
	}

	///<summary>The files of a batch, by the connection they are for.</summary>
	public static class LegacyBatchFiles {
		///<summary>Whether the file itself is the hand-over: the vendor's program, or staff, take it from the folder as soon as it is there. The other connections upload the batch
		///themselves, once they are told to.</summary>
		public static bool IsHandedOverByFile(EclaimsCommBridge eclaimsCommBridge) {
			return !eclaimsCommBridge.In(EclaimsCommBridge.WebMD,EclaimsCommBridge.ClaimConnect,EclaimsCommBridge.MercuryDE,EclaimsCommBridge.EmdeonMedical,EclaimsCommBridge.DentiCal,
				EclaimsCommBridge.EDS,EclaimsCommBridge.EdsMedical,EclaimsCommBridge.OpenPmsApi);
		}

		///<summary>Whether a file left behind may still go: a program takes whatever it finds in the folder.</summary>
		public static bool MayStillGo(EclaimsCommBridge eclaimsCommBridge) {
			return IsHandedOverByFile(eclaimsCommBridge) || eclaimsCommBridge==EclaimsCommBridge.WebMD;
		}

		///<summary>Whether the file has a name the program gives a batch's file: claims and digits (X12, Dutch), ecs (RECS), C, digits, C and digits (Renaissance), input and
		///three digits (Canada, CdaExchange).</summary>
		public static bool IsOwnFile(string path) {
			string name=Path.GetFileName(path);
			return ClaimExportFolder.IsClaimFile(path) || string.Equals(name,"ecs.txt",StringComparison.OrdinalIgnoreCase)
				|| Regex.IsMatch(name,@"^C[0-9]{3,6}C[0-9]{3,6}\.rss\z",RegexOptions.CultureInvariant) || Regex.IsMatch(name,@"^input\.[0-9]{3}\z",RegexOptions.CultureInvariant);
		}

		///<summary>After a stop: the files of the send that are there, or somebody has open, and may still go.</summary>
		public static List<string> FindLeft(EclaimsCommBridge eclaimsCommBridge,IEnumerable<LegacySendFile> enumerableFiles) {
			return !MayStillGo(eclaimsCommBridge) ? new List<string>()
				: enumerableFiles.Where(x => IsOwnFile(x.Path) && (x.Find()==LegacyFileFound.Own || x.Find()==LegacyFileFound.NotKnown)).Select(x => x.Path).Distinct().ToList();
		}

		///<summary>Nothing left behind may go later: removes those of the batch's files that are still there. Another batch's file of the same name is let be: its claims count as sent. False when
		///one stays that could still go: then nobody can say that the claims did not.</summary>
		///isAfterStop: from a note, which may be old; isSettled: one of its claims is settled (LegacySendFile.FindAfterStop).
		public static bool Remove(EclaimsCommBridge eclaimsCommBridge,IEnumerable<LegacySendFile> enumerableFiles,ClaimLaunchReport? claimLaunchReport=null,bool isAfterStop=false,
			bool isSettled=false)
		{
			bool isRemoved=true;
			foreach(LegacySendFile legacySendFile in enumerableFiles.Where(x => IsOwnFile(x.Path))) {
				LegacyFileFound legacyFileFound=isAfterStop ? legacySendFile.FindAfterStop(isSettled) : legacySendFile.Find();
				if(legacyFileFound==LegacyFileFound.None || legacyFileFound==LegacyFileFound.Other || (legacyFileFound==LegacyFileFound.Own && ClaimExportFolder.TryDelete(legacySendFile.Path))) {
					continue;
				}
				isRemoved&=!MayStillGo(eclaimsCommBridge);
				string notice=Lans.g("Eclaims","This file could not be removed. Delete it, so it is never sent:")+" "+legacySendFile.Path;
				if(claimLaunchReport!=null && !claimLaunchReport.Notice.Contains(notice)) {//the connection may have said so already
					claimLaunchReport.AddNotice(notice);
				}
			}
			return isRemoved;
		}

		///<summary>After a stop, before Remove: whether a file noted for a connection that uploads may have gone although this program uploaded nothing. Only WebMD's: an older version of Open PMS on
		///another computer uploads every file of a shared folder. One that is there, or was moved aside, did not go; of one that is gone, nobody knows.</summary>
		public static bool MayBeTaken(EclaimsCommBridge eclaimsCommBridge,IEnumerable<LegacySendFile> enumerableFiles) {
			return eclaimsCommBridge==EclaimsCommBridge.WebMD && enumerableFiles.Any(x => x.Find().In(LegacyFileFound.None,LegacyFileFound.Other) && !IsAside(x));
		}

		private static bool IsAside(LegacySendFile legacySendFile) {
			try {
				string folder=Path.Combine(Path.GetDirectoryName(legacySendFile.Path)??"",ClaimExportFolder.FolderNotSent);
				return Directory.Exists(folder) && Directory.EnumerateFiles(folder,Path.GetFileNameWithoutExtension(legacySendFile.Path)+"*").Any(x => legacySendFile.FindAt(x)==LegacyFileFound.Own);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return false;
			}
		}
	}

	///<summary>One send. Run once.</summary>
	public sealed class LegacySender {
		///<summary>How many questions of the API one send may have.</summary>
		private const int QUESTIONS_MAX=10;
		private readonly ILegacySendApi _legacySendApi;
		private readonly LegacySendJournal _legacySendJournal;
		private readonly ILegacyBatch _legacyBatch;
		private readonly TimeProvider _timeProvider;
		private readonly Clearinghouse _clearinghouseClin;
		private readonly List<ClaimSendQueueItem> _listClaimSendQueueItems;
		private readonly ClaimLaunchReport _claimLaunchReport;
		private readonly Action<string> _actionShow;
		private readonly string _computerName;
		private readonly long _userNum;
		private readonly bool _isWithFiles;
		private readonly bool _isWithSignIn;
		///<summary>When the begin that was answered was asked, by both clocks: the wall clock may be set meanwhile.</summary>
		private DateTimeOffset _dateTimeAsked;
		private long _timestampAsked;
		private string? _answerNextInsurance;
		private IReadOnlyList<long> _listClaimNumsNextInsurance=Array.Empty<long>();
		///<summary>The send as the API recorded its result. Null while it has not.</summary>
		public LegacyClaimSend? SendRecorded { get; private set; }

		///<summary>isWithFiles: the API makes the files (ApiClaims.IsMakingTheFiles).</summary>
		public LegacySender(ILegacySendApi legacySendApi,LegacySendJournal legacySendJournal,ILegacyBatch legacyBatch,TimeProvider timeProvider,Clearinghouse clearinghouseClin,
			List<ClaimSendQueueItem> listClaimSendQueueItems,ClaimLaunchReport claimLaunchReport,Action<string> actionShow,string computerName,long userNum,bool isWithFiles=false)
		{
			_legacySendApi=legacySendApi;
			_legacySendJournal=legacySendJournal;
			_legacyBatch=legacyBatch;
			_timeProvider=timeProvider;
			_clearinghouseClin=clearinghouseClin;
			_listClaimSendQueueItems=listClaimSendQueueItems;
			_claimLaunchReport=claimLaunchReport;
			_actionShow=actionShow;
			_computerName=computerName;
			_userNum=userNum;
			_isWithFiles=isWithFiles;
			_isWithSignIn=isWithFiles && LegacyRequests.IsWithSignIn();
		}

		#region The program's sends
		///<summary>Tests only: the API and the folder of the notes, in place of this computer's.</summary>
		public static Func<ILegacySendApi>? FuncMakeApiForTests { get; set; }
		public static Func<LegacySendJournal>? FuncMakeJournalForTests { get; set; }

		internal static ILegacySendApi MakeApi(bool isBackground) {
			return FuncMakeApiForTests!=null ? FuncMakeApiForTests() : new LegacySendApi(isBackground);
		}

		internal static LegacySendJournal MakeJournal() {
			return FuncMakeJournalForTests!=null ? FuncMakeJournalForTests() : LegacySendJournal.ForThisComputer();
		}

		///<summary>Eclaims.SendBatch for ClaimsSender.ProgramAskingApi, after its own first checks: those that need no number come before the API is asked. True when the claims went.</summary>
		internal static bool SendBatch(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> listClaimSendQueueItems,EnumClaimMedType enumClaimMedType,
			IFormClaimFormItemEdit? formClaimFormItemEdit,Renaissance.FillRenaissanceDelegate? fillRenaissance,Action<string> actionShow,bool isAutomatic,ClaimLaunchReport claimLaunchReport)
		{
			if(!Eclaims.HasFormat(clearinghouseClin)) {
				actionShow(Eclaims.GetNoFormatMessage(clearinghouseClin));
				return false;
			}
			bool isX12=!clearinghouseClin.Eformat.In(ElectronicClaimFormat.Renaissance,ElectronicClaimFormat.Dutch);
			if(isX12 && !x837Controller.CanSaveFile(clearinghouseClin,isAutomatic)) {
				return false;
			}
			if(!isX12 && !Directory.Exists(clearinghouseClin.ExportPath)) {
				actionShow(clearinghouseClin.ExportPath+" "+Lans.g("Dutch","not found. Go to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path."));
				return false;
			}
			bool isWithFiles;
			try {
				isWithFiles=ApiClaims.IsMakingTheFiles();
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: whether the API makes the files is not known; nothing was sent: "+ex.ToLogLine());
				actionShow(ex.Message);
				return false;
			}
			return PrepareAndMake(clearinghouseClin,listClaimSendQueueItems,new LegacyConnectionBatch(clearinghouseClin,listClaimSendQueueItems,enumClaimMedType,formClaimFormItemEdit,fillRenaissance,isAutomatic),
				actionShow,isAutomatic,claimLaunchReport,isWithFiles,out LegacySender? legacySender) && legacySender!.Run();
		}

		///<summary>Tells the API what an earlier send on this computer left, and makes the send of this batch. False, having said why, when nothing may be begun.</summary>
		internal static bool PrepareAndMake(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> listClaimSendQueueItems,ILegacyBatch legacyBatch,Action<string> actionShow,bool isAutomatic,
			ClaimLaunchReport claimLaunchReport,bool isWithFiles,out LegacySender? legacySender)
		{
			legacySender=null;
			ILegacySendApi legacySendApi=MakeApi(isBackground:false);
			LegacySendJournal legacySendJournal=MakeJournal();
			bool isServed=true;
			//A send cut short on this computer may hold these very claims.
			if(!claimLaunchReport.RunWaiting(Lans.g("Eclaims",TextWaitAsking),true,null,() => {
				isServed=LegacyFinish.IsServedOrNotKnown(legacySendApi);
				if(isServed) {
					LegacySendRecovery.RunLeft(legacySendApi,legacySendJournal);
				}
			})) {
				return false;//nothing is begun
			}
			if(!isServed) {//an API put back to an older version: its "not found" would read as a refusal
				actionShow(ApiAreaUnavailableException.MakeClaimsNeedNewerApi().Message);
				return false;
			}
			if(!isAutomatic) {
				LegacySendRecovery.ShowLeft(legacySendJournal,actionShow);
			}
			legacySender=new LegacySender(legacySendApi,legacySendJournal,legacyBatch,TimeProvider.System,clearinghouseClin,listClaimSendQueueItems,claimLaunchReport,actionShow,ODEnvironment.MachineName,
				Security.CurUser.UserNum,isWithFiles);
			return true;
		}

		///<summary>Those of the claims that the API says are being sent or may have gone. Its own refusal names them and says what to do, so the program's question about them (UnconfirmedSends)
		///is not asked as well. Empty when the program does not send for the API, or the API does not answer: then the question is asked.</summary>
		public static HashSet<long> GetClaimNumsOpen(List<long> listClaimNums) {
			if(!ApiClaims.HasProgramSends()) {
				return new HashSet<long>();
			}
			try {
				return new HashSet<long>(MakeApi(isBackground:false).ListOpen(0).SelectMany(x => x.Claims).Where(x => x.State==LegacyFinish.StateSending || x.State==LegacyFinish.StateUnknown)
					.Select(x => x.ClaimNum).Where(x => listClaimNums.Contains(x)));
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: the open sends were not read: "+ex.ToLogLine());
				return new HashSet<long>();
			}
		}
		#endregion The program's sends

		#region The texts
		public const string TextWaitAsking="Asking the OpenPMS API...";
		public const string TextWaitTelling="Telling the OpenPMS API what became of the claims...";
		public const string TextStopped="You stopped, so no claim was sent. If the claims are shown as being sent, that ends within a few minutes. Then send them again.";
		public const string TextLookedUpLater="Open PMS asks the OpenPMS API again within a few minutes.";
		public const string TextNextNotSent="These claims of the next insurance were not sent. Send them yourself once they are shown as waiting to be sent:";
		public const string TextNextNotPrinted="These claims of the next insurance were not printed. Print them yourself once they are shown as waiting to be sent:";
		public const string TextNotAnswering="The OpenPMS API does not answer, so no claim was sent.";
		public const string TextBeginLost="The OpenPMS API's answer did not come, so no claim was sent. If the claims are shown as being sent, that ends within a few minutes. Then send them again.";
		public const string TextTooLate="Too much time passed before the claims could be handed over, so they were not sent. Send them again.";
		public const string TextNotNoted="Open PMS could not write its own note of this send to this computer's disk, so the claims were not sent.";
		public const string TextWentLater="The claims went out. Open PMS will record it when the OpenPMS API is back. Do not send them again.";
		public const string TextWentRefused="The claims went out, but the OpenPMS API did not record it. Do not send them again. Tell your administrator.";
		public const string TextSettledSent="Somebody said meanwhile that these claims went out, so they were not sent now. They are marked as sent.";
		public const string TextSettledNotSent="Somebody said meanwhile that these claims did not go out, so they were not sent now: they may have been sent again already. Look at them before you send them.";
		public const string TextSettledNotRead="Somebody said meanwhile what became of these claims, so they were not sent now. Look at the claims before you send them.";
		public const string TextBusy="The OpenPMS API is busy, so no claim was sent. Send them again in a minute.";
		public const string TextFoundSent="The OpenPMS API found that the claims went out. They are marked as sent.";
		public const string TextFoundSentAfterAll="These claims did go out, although Open PMS thought that they did not. They are marked as sent. Do not send them again.";
		public const string TextNotSentLater="The OpenPMS API does not answer. Until it is back, the claims are shown as being sent. Open PMS then records that they were not.";
		public const string TextNotKnownLater="The OpenPMS API does not answer. Open PMS will tell it when it is back.";

		///<summary>What staff read when nobody knows. Nobody can send the claims again before a person said what became of them (the API's alert; slice LS-6 gives it its place in the windows).
		///</summary>
		public static string GetTextNotKnown(int countClaims,string reason,string batchText) {
			return (countClaims==1 ? Lans.g("Eclaims","It is not known whether this claim was sent.") : Lans.g("Eclaims","It is not known whether these claims were sent."))
				+(string.IsNullOrWhiteSpace(reason) ? "" : "\r\n"+reason.Trim())+"\r\n\r\n"
				+Lans.g("Eclaims","Ask the clearinghouse about")+" "+batchText+". "+Lans.g("Eclaims","A claim that is not listed there may still have arrived.")+"\r\n"
				+Lans.g("Eclaims","Until it is known, the claims stay marked and cannot be sent again.");
		}
		///<summary>The same for Canada's networks, which have no batch and no list of claims. isAnswered: an answer came, and could not be used: none is waited for.</summary>
		public static string GetTextNotKnownCanada(string reason,bool isAnswered=false) {
			return Lans.g("Eclaims","It is not known whether this claim was sent.")+(string.IsNullOrWhiteSpace(reason) ? "" : "\r\n"+reason.Trim())+"\r\n\r\n"
				+(isAnswered ? "" : Lans.g("Eclaims","Ask the carrier or the network, or look with Outstanding in Insurance Claims. If the answer still comes, Open PMS records it by itself.")+"\r\n")
				+Lans.g("Eclaims","Until it is known, the claim stays marked and cannot be sent again.");
		}
		#endregion The texts

		///<summary>True when the claims went. False when they did not, after its message, or when nobody knows (ClaimLaunchReport.IsUnconfirmed).</summary>
		public bool Run() {
			_claimLaunchReport.IsLoggedByApi=true;
			using LegacySendNote legacySendNote=_legacySendJournal.Open();//let go of on every way out; it stays only for a send whose result the API has not got
			LegacyClaimSend? legacyClaimSend=Begin(legacySendNote);
			if(legacyClaimSend==null) {
				return false;
			}
			List<string> listMessages=new List<string>();
			ClaimLaunchResult claimLaunchResult=MakeAndHandOver(legacySendNote,legacyClaimSend,listMessages,out string messageText,out ExceptionDispatchInfo? exceptionDispatchInfo);
			string? handedOver=claimLaunchResult.IsSent ? claimLaunchResult.HandedOver.ToString() : null;
			FinishLegacyClaimSendRequest finishLegacyClaimSendRequest=MakeFinish(claimLaunchResult,handedOver,messageText);
			legacySendNote.Add(LegacySendStep.Known,x => {
				x.Result=finishLegacyClaimSendRequest.Result;
				x.HandedOver=handedOver;
				x.ClaimNumsNotKnown=finishLegacyClaimSendRequest.ClaimResults?.Select(y => y.ClaimNum).ToList();
				x.Acknowledgment=LegacySendJournal.Protect(finishLegacyClaimSendRequest.Acknowledgment);
				x.AckCode=LegacyFinish.GetAckCode(claimLaunchResult.Acknowledgment);
			});
			if(claimLaunchResult.LegacySendNumSettled!=0) {
				return ShowSettled(legacySendNote,claimLaunchResult.LegacySendNumSettled,listMessages);
			}
			LegacyFinishResult legacyFinishResult=null!;
			bool isTextAlone=false;
			_claimLaunchReport.RunWaiting(Lans.g("Eclaims",TextWaitTelling),false,null,
				() => legacyFinishResult=CanadianFinish.Tell(_legacySendApi,legacyClaimSend.LegacySendNum,finishLegacyClaimSendRequest,out isTextAlone));
			if(legacyFinishResult.Outcome==LegacyFinishOutcome.Recorded) {
				SendRecorded=legacyFinishResult.Send;
				_legacyBatch.Stored();
			}
			if(isTextAlone && legacyFinishResult.Outcome==LegacyFinishOutcome.Recorded) {//staff read what the API has: the claim is in doubt there, and its payment not entered
				claimLaunchResult=ClaimLaunchResult.NotKnown(Lans.g("Canadian",CanadianFinish.TextNotReadable));
				_claimLaunchReport.IsUnconfirmed=true;
			}
			if(IsCanadasAnswerAwaited(claimLaunchResult,legacyFinishResult)) {
				legacySendNote.Add(LegacySendStep.AckAwaited);
			}
			else if(legacyFinishResult.Outcome!=LegacyFinishOutcome.Later && !(legacyFinishResult.Outcome==LegacyFinishOutcome.Refused && legacySendNote.Entry.Answer!=null) && !(IsLookedUpLater(claimLaunchResult) && legacyFinishResult.Outcome==LegacyFinishOutcome.Recorded)) {
				legacySendNote.Delete();
			}
			legacySendNote.Dispose();//before any message box, so that the heartbeat can tell the API while one stands open
			bool isSent=ShowResult(claimLaunchResult,legacyFinishResult,legacyClaimSend.BatchNumber,listMessages);
			exceptionDispatchInfo?.Throw();
			return isSent;
		}

		///<summary>Canada: no answer came in time, and the API knows that. One that comes later is found by LegacySendRecovery (CdaLateAnswer).</summary>
		private bool IsCanadasAnswerAwaited(ClaimLaunchResult claimLaunchResult,LegacyFinishResult legacyFinishResult) {
			return _legacyBatch.IsFileWrittenInHandOver && claimLaunchResult.Outcome==ClaimSendOutcome.NotKnown && string.IsNullOrEmpty(_legacyBatch.Answer?.Text)
				&& legacyFinishResult.Outcome==LegacyFinishOutcome.Recorded;
		}

		///<summary>RAMQ (slice LS-7): makes a file that staff upload themselves. The claims are not sent, and the API keeps their numbers and the text.</summary>
		public void RunForFile(RamqBatch ramqBatch,Action<string> actionShow) {
			_claimLaunchReport.IsLoggedByApi=true;
			using LegacySendNote legacySendNote=_legacySendJournal.Open();
			LegacyClaimSend? legacyClaimSend=Begin(legacySendNote);
			if(legacyClaimSend==null) {
				return;
			}
			string fileName="";
			string messageText="";
			string error="";
			try {
				messageText=ramqBatch.MakeFile(legacyClaimSend.BatchNumber,null,_claimLaunchReport,x => { },out error);
				//Its name is noted before the file is there, with its text: after a stop the API has to know that these numbers are used.
				fileName=messageText=="" ? "" : ramqBatch.Save(messageText,path => legacySendNote.Add(LegacySendStep.FileNamed,x => {
					x.Path=path;
					x.Message=LegacySendJournal.Protect(messageText);
				}) && legacySendNote.IsOnDisk,out error);
			}
			catch(Exception ex) when(ex is ApplicationException || ex is ODException || ex is ApiException) {//a claim that could not be read
				error=ex.Message;
			}
			FinishLegacyClaimSendRequest finishLegacyClaimSendRequest=new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateNotSent,Reason=LegacyFinish.GetReason(Ramq.GetNote(fileName)),
				HandedOver=fileName=="" ? null : nameof(ClaimHandedOver.FileWritten),MessageText=LegacyFinish.GetText(messageText) };
			legacySendNote.Add(LegacySendStep.Known,x => {
				x.Result=finishLegacyClaimSendRequest.Result;
				x.Reason=finishLegacyClaimSendRequest.Reason;
				x.HandedOver=finishLegacyClaimSendRequest.HandedOver;
			});
			LegacyFinishResult legacyFinishResult=null!;
			_claimLaunchReport.RunWaiting(Lans.g("Eclaims",TextWaitTelling),false,null,() => legacyFinishResult=LegacyFinish.Tell(_legacySendApi,legacyClaimSend.LegacySendNum,finishLegacyClaimSendRequest));
			if(legacyFinishResult.Outcome!=LegacyFinishOutcome.Later) {
				legacySendNote.Delete();
			}
			legacySendNote.Dispose();
			actionShow(Ramq.GetText(_clearinghouseClin,fileName,error)+(legacyFinishResult.Outcome==LegacyFinishOutcome.Later ? "\r\n\r\n"+Lans.g("Eclaims",TextNotSentLater) : ""));
		}

		///<summary>The OpenPMS API's own clearinghouse knows whether it has a batch, once a try that broke is over: LegacySendRecovery asks it.</summary>
		private bool IsLookedUpLater(ClaimLaunchResult claimLaunchResult) {
			return _clearinghouseClin.CommBridge==EclaimsCommBridge.OpenPmsApi && claimLaunchResult.Outcome==ClaimSendOutcome.NotKnown;
		}

		#region Begin
		///<summary>Asks the API until it begins the send, with its questions answered. Null: nothing goes, and staff were told unless they chose it.</summary>
		private LegacyClaimSend? Begin(LegacySendNote legacySendNote) {
			Dictionary<string,string> dictAnswers=new Dictionary<string,string>(StringComparer.Ordinal);
			List<long> listSendAnyway=new List<long>();
			for(int i=0;;i++) {
				BeginLegacyClaimSendRequest beginLegacyClaimSendRequest=new BeginLegacyClaimSendRequest {
					ClaimNums=_listClaimSendQueueItems.Select(x => x.ClaimNum).ToList(),ClearinghouseNum=_clearinghouseClin.HqClearinghouseNum,
					Context=_claimLaunchReport.Context.ToString(),ComputerName=_computerName,
					IsResend=_claimLaunchReport.IsResendReplacement!=null ? (bool?)true : null,AsReplacement=_claimLaunchReport.IsResendReplacement==true ? (bool?)true : null,
					Answers=dictAnswers.Count==0 ? null : new Dictionary<string,string>(dictAnswers,StringComparer.Ordinal),
					SendAnyway=listSendAnyway.Count==0 ? null : listSendAnyway.ToList(),
					WithFiles=_isWithFiles ? (bool?)true : null,WithSignIn=_isWithSignIn ? (bool?)true : null,
				};
				string idempotencyKey=Guid.NewGuid().ToString("N");//another request than the one before it, which began nothing
				if(!_legacySendJournal.AddAsking(legacySendNote,_userNum,_computerName,beginLegacyClaimSendRequest,idempotencyKey)) {
					_actionShow(Lans.g("Eclaims",TextNotNoted));
					return null;
				}
				_dateTimeAsked=_timeProvider.GetUtcNow();
				_timestampAsked=_timeProvider.GetTimestamp();
				LegacyClaimSend legacyClaimSend=null!;
				try {
					if(!_claimLaunchReport.RunWaiting(Lans.g("Eclaims",TextWaitAsking),true,null,
						() => legacyClaimSend=LegacyFinish.WhileBusy(() => _legacySendApi.Begin(beginLegacyClaimSendRequest,idempotencyKey))))
					{
						ApiLog.Write("LEGACY-SEND: beginLegacyClaimSend: staff stopped waiting; nothing was sent.");
						_actionShow(Lans.g("Eclaims",TextStopped));//the note stays: LegacySendRecovery ends the send, if there is one
						return null;
					}
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code==ApiClaims.CodeQuestion && ex.Question!=null && i<QUESTIONS_MAX && !dictAnswers.ContainsKey(ex.Question.Code)) {
					string? answer=Ask(ex.Question);
					if(answer==null || !ex.Question.Choices.Any(x => x.value==answer)) {
						ApiLog.Write("LEGACY-SEND: beginLegacyClaimSend: its question was cancelled; nothing was sent.");
						legacySendNote.Delete();
						return null;
					}
					dictAnswers[ex.Question.Code]=answer;
					continue;
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code==ApiClaims.CodeMayBeWithPayer && i<QUESTIONS_MAX && ex.MayBeWithPayer.Any(x => !listSendAnyway.Contains(x.DeliveryNum))) {
					bool? isSentAnyway=OpenPmsApiClearinghouse.IsSentAnyway(ex.MayBeWithPayer,_listClaimSendQueueItems,_claimLaunchReport,x => Lans.g("Eclaims",x));
					if(isSentAnyway!=true) {
						legacySendNote.Delete();
						if(isSentAnyway==null) {//nobody is there to ask
							_actionShow(GetRefusalText(ex));
						}
						return null;
					}
					listSendAnyway=listSendAnyway.Union(ex.MayBeWithPayer.Select(x => x.DeliveryNum)).ToList();
					//The connection to the OpenPMS API asks the same of the batch.
					_claimLaunchReport.ListClaimNumsConfirmed.AddRange(ex.MayBeWithPayer.Where(x => x.ClaimNum!=null).Select(x => x.ClaimNum!.Value));
					continue;
				}
				catch(ApiException ex) {
					ApiLog.Write("LEGACY-SEND: beginLegacyClaimSend for "+_listClaimSendQueueItems.Count.ToString(CultureInfo.InvariantCulture)+" claims failed: "+ex.ToLogLine());
					if(LegacyFinish.MayHaveBegun(ex)) {
						_actionShow(Lans.g("Eclaims",TextBeginLost));//the note stays: LegacySendRecovery ends the send, if there is one
						return null;
					}
					legacySendNote.Delete();
					_claimLaunchReport.IsSentBefore|=ex.Status==409 && (ex.Code==ApiClaims.CodeClaimBeingSent || ex.Code==ApiClaims.CodeMayBeWithPayer);
					string textNotWaiting=ClaimsSendRouted.NoteNotWaiting(ex,_listClaimSendQueueItems.ConvertAll(x => x.ClaimNum),_claimLaunchReport);
					_actionShow(ex is ApiUnavailableException ? ex.GetNoAnswerText(Lans.g("Eclaims",TextNotAnswering)) : LegacyFinish.IsBusy(ex) ? Lans.g("Eclaims",TextBusy) : GetRefusalText(ex)+textNotWaiting);
					return null;
				}
				legacySendNote.Add(LegacySendStep.Begun,x => {
					x.LegacySendNum=legacyClaimSend.LegacySendNum;
					x.BatchNumber=legacyClaimSend.BatchNumber;
					x.SecondsAwaited=(long)GetAwaited(legacyClaimSend).TotalSeconds;
					x.CommBridge=_clearinghouseClin.CommBridge.ToString();
				});
				NoteRead();
				_legacyBatch.SetBegun(legacyClaimSend,legacySendNote);
				return legacyClaimSend;
			}
		}

		private string? Ask(ApiQuestion apiQuestion) {
			string? answer=_claimLaunchReport.IsNobodyAsked ? null : ClaimsNextInsurance.FuncAskProgram?.Invoke(apiQuestion);
			if(ClaimsNextInsurance.IsNextInsuranceQuestion(apiQuestion)) {
				_answerNextInsurance=answer;
				_listClaimNumsNextInsurance=apiQuestion.ClaimNums;
			}
			return answer;
		}

		///<summary>A refusal in the API's words. Its detail names each claim with its reason; without one, the reasons are listed.</summary>
		internal static string GetRefusalText(ApiException apiException) {
			return apiException.Code==LegacyRequests.CodeClientNotTrusted ? LegacyRequests.GetPlainRefusal(apiException) : apiException.UserDetail!="" ? ClaimsAreaRouted.GetUserTextFieldErrorsApart(apiException) : ClaimsSendRouted.GetRefusalText(apiException);
		}
		#endregion Begin

		#region The file and the hand-over
		///<summary>How long the API awaits the result: a setting of its own, read as the difference of its two times. This computer's clock is never compared with them.</summary>
		private static TimeSpan GetAwaited(LegacyClaimSend legacyClaimSend) {
			TimeSpan timeSpanAwaited=legacyClaimSend.DateTimeExpected-legacyClaimSend.DateTimeBegun;
			return timeSpanAwaited>TimeSpan.Zero ? timeSpanAwaited : TimeSpan.Zero;
		}

		private static readonly TimeSpan _timeSpanMargin=TimeSpan.FromMinutes(5);

		///<summary>How long after the asking a hand-over may still begin: no later than 5 minutes, or a third of the time for a short one, before the API stops awaiting the result. From then on somebody may
		///say that the claims did not go, and send them again from another computer. (A question stood open, or the computer slept.)</summary>
		public static TimeSpan GetTimeToBegin(LegacyClaimSend legacyClaimSend) {
			TimeSpan timeSpanAwaited=GetAwaited(legacyClaimSend);
			TimeSpan timeSpanThird=timeSpanAwaited/3;
			return timeSpanAwaited-(timeSpanThird<_timeSpanMargin ? timeSpanThird : _timeSpanMargin);
		}

		///<summary>When the API last said that the send is still being sent, by both clocks.</summary>
		private DateTimeOffset _dateTimeRead;
		private long _timestampRead;
		///<summary>Longer than anything between two steps takes, but for a computer that slept, or a message that stood open.</summary>
		private static readonly TimeSpan _timeSpanUnread=TimeSpan.FromMinutes(1);

		private void NoteRead() {
			_dateTimeRead=_timeProvider.GetUtcNow();
			_timestampRead=_timeProvider.GetTimestamp();
		}

		///<summary>Directly before each hand-over. More than a minute after the API's last word (the computer slept, a message stood open) the send is read again: only one that is still being sent may be handed
		///over. Without an answer nothing is.</summary>
		private bool IsStillBeingSent(LegacyClaimSend legacyClaimSend) {
			if(_timeProvider.GetUtcNow()-_dateTimeRead<=_timeSpanUnread && _timeProvider.GetElapsedTime(_timestampRead)<=_timeSpanUnread) {
				return true;
			}
			try {
				LegacyClaimSend legacyClaimSendNow=null!;
				_claimLaunchReport.RunWaiting(Lans.g("Eclaims",TextWaitAsking),false,null,() => legacyClaimSendNow=_legacySendApi.Get(legacyClaimSend.LegacySendNum));
				if(legacyClaimSendNow.Claims.Exists(x => x.State!=LegacyFinish.StateSending)) {
					return false;
				}
				NoteRead();
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: send "+legacyClaimSend.LegacySendNum.ToString(CultureInfo.InvariantCulture)+" was not read again, so nothing is handed over: "+ex.ToLogLine());
				return false;
			}
		}

		///<summary>By the longer of this computer's two clocks: the one that only counts (Stopwatch, which on Windows goes on while the computer sleeps), and the wall clock,
		///which somebody may set.</summary>
		private bool IsInTime(LegacyClaimSend legacyClaimSend) {
			TimeSpan timeSpanToBegin=GetTimeToBegin(legacyClaimSend);
			return _timeProvider.GetUtcNow()-_dateTimeAsked<timeSpanToBegin && _timeProvider.GetElapsedTime(_timestampAsked)<timeSpanToBegin;
		}

		///<summary>What became of the batch, its files removed when it did not go or nobody knows. exceptionDispatchInfo: an error nobody expected while the file was made; it goes on to the
		///window once the API was told that nothing went.</summary>
		private ClaimLaunchResult MakeAndHandOver(LegacySendNote legacySendNote,LegacyClaimSend legacyClaimSend,List<string> listMessages,out string messageText,
			out ExceptionDispatchInfo? exceptionDispatchInfo)
		{
			messageText="";
			exceptionDispatchInfo=null;
			if(legacyClaimSend.State!=LegacyFinish.StateSending) {//begun by this very request, so its time is over already
				return ClaimLaunchResult.NotSent(Lans.g("Eclaims",TextTooLate));
			}
			List<LegacyClaimFile>? listLegacyClaimFiles=_isWithFiles ? legacyClaimSend.Files : null;
			if(_isWithFiles && !LegacyClaimFiles.AreWhole(_clearinghouseClin.Eformat,listLegacyClaimFiles,_listClaimSendQueueItems.ConvertAll(x => x.ClaimNum))) {
				ApiLog.Write("LEGACY-SEND: send "+legacyClaimSend.LegacySendNum.ToString(CultureInfo.InvariantCulture)+" came without the files of all its claims.");
				return ClaimLaunchResult.NotSent(Lans.g("Eclaims",LegacyClaimFiles.TextNotGiven));
			}
			if(_isWithSignIn) {
				if(legacyClaimSend.SignIn==null || legacyClaimSend.Connection==null) {
					ApiLog.Write("LEGACY-SEND: send "+legacyClaimSend.LegacySendNum.ToString(CultureInfo.InvariantCulture)+" came without its sign-in.");
					return ClaimLaunchResult.NotSent(Lans.g("Eclaims",LegacyRequests.TextNoSignIn));
				}
				_legacyBatch.SignIn(LegacyRequests.WithSignIn(_clearinghouseClin,legacyClaimSend));
			}
			LegacySendStep legacySendStepFile=LegacyBatchFiles.IsHandedOverByFile(_clearinghouseClin.CommBridge) ? LegacySendStep.HandingOver : LegacySendStep.FileNamed;
			bool isHandingOver=false;
			string errorStop="";
			string textKept="";//Canada's message, which nobody else has after a stop
			bool MayGoOn(LegacySendStep legacySendStep,LegacySendFile? legacySendFile) {
				bool isNoted=legacySendNote.Add(legacySendStep,x => {
					x.Path=legacySendFile?.Path;
					x.Size=legacySendFile?.Size;
					x.Sha256=legacySendFile?.Sha256;
					x.Sha256Head=legacySendFile?.Sha256Head;
					if(textKept!="") {
						CdaMessage cdaMessage=CdaMessage.Of("",textKept);
						x.SequenceNumber=cdaMessage.SequenceNumber;
						x.MessageType=cdaMessage.MessageType;
						x.Message=LegacySendJournal.Protect(textKept);
					}
				});
				if(!isNoted && legacySendStep==LegacySendStep.HandingOver) {
					errorStop=Lans.g("Eclaims",TextNotNoted);
					return false;
				}
				//The last thing before the hand-over, after the note, and before each file: of a batch with several the later ones may wait as well. The reading takes time, too.
				if(!IsInTime(legacyClaimSend) || !IsStillBeingSent(legacyClaimSend) || !IsInTime(legacyClaimSend)) {
					errorStop=Lans.g("Eclaims",TextTooLate);
					return false;
				}
				isHandingOver|=legacySendStep==LegacySendStep.HandingOver;
				return true;
			}
			_claimLaunchReport.FuncBeforeFile=(path,arrayBytes) => MayGoOn(legacySendStepFile,LegacySendFile.Of(path,arrayBytes));
			ClaimLaunchResult claimLaunchResult;
			string error="";
			try {
				messageText=_legacyBatch.MakeFile(legacyClaimSend.BatchNumber,listLegacyClaimFiles,_claimLaunchReport,listMessages.Add,out error);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("LEGACY-SEND: the file of send "+legacyClaimSend.LegacySendNum.ToString(CultureInfo.InvariantCulture)+" could not be made: "+ex.GetType().Name);
				exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				messageText="";
				error="";
			}
			if(!_legacyBatch.IsFileWrittenInHandOver) {
				_claimLaunchReport.FuncBeforeFile=null;
			}
			if(messageText=="") {
				claimLaunchResult=ClaimLaunchResult.Of(false,_claimLaunchReport.IsUnconfirmed,errorStop!="" ? errorStop : error);
			}
			else if(!isHandingOver && !_legacyBatch.IsFileWrittenInHandOver && !MayGoOn(LegacySendStep.HandingOver,null)) {
				claimLaunchResult=ClaimLaunchResult.NotSent(errorStop);
			}
			else {
				textKept=_legacyBatch.IsFileWrittenInHandOver ? messageText : "";
				try {
					claimLaunchResult=_legacyBatch.HandOver(legacyClaimSend.BatchNumber,messageText,_claimLaunchReport,listMessages.Add);
					if(errorStop!="") {//the file was not written
						claimLaunchResult=ClaimLaunchResult.NotSent(errorStop);
					}
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {//no connection throws by design; whatever this is, the receiver may have the batch
					ApiLog.Write("LEGACY-SEND: the hand-over of send "+legacyClaimSend.LegacySendNum.ToString(CultureInfo.InvariantCulture)+" ended with an error: "+ex.GetType().Name);
					claimLaunchResult=ClaimLaunchResult.NotKnown(ex.Message);
				}
			}
			_claimLaunchReport.FuncBeforeFile=null;
			if(!claimLaunchResult.IsSent && !LegacyBatchFiles.Remove(_clearinghouseClin.CommBridge,legacySendNote.Entry.ListFiles,_claimLaunchReport)
				&& claimLaunchResult.Outcome==ClaimSendOutcome.NotSent)
			{
				claimLaunchResult=ClaimLaunchResult.NotKnown(claimLaunchResult.Reason);//the file may still go
			}
			_claimLaunchReport.ReleaseFolder();//its files are gone; not while a message stands open
			_claimLaunchReport.IsUnconfirmed=claimLaunchResult.Outcome==ClaimSendOutcome.NotKnown;
			return claimLaunchResult;
		}
		#endregion The file and the hand-over

		#region The result
		private FinishLegacyClaimSendRequest MakeFinish(ClaimLaunchResult claimLaunchResult,string? handedOver,string messageText) {
			if(_legacyBatch.Answer!=null && claimLaunchResult.Outcome!=ClaimSendOutcome.NotSent) {
				return CanadianFinish.Make(_legacyBatch.Answer,messageText);
			}
			string? reason=claimLaunchResult.IsSent ? null : LegacyFinish.GetReason(claimLaunchResult.Reason);
			FinishLegacyClaimSendRequest finishLegacyClaimSendRequest=new FinishLegacyClaimSendRequest { Result=LegacyFinish.GetName(claimLaunchResult.Outcome),HandedOver=handedOver,Reason=reason,
				MessageText=claimLaunchResult.Outcome==ClaimSendOutcome.NotSent ? null : LegacyFinish.GetText(messageText),
				Acknowledgment=claimLaunchResult.IsSent ? LegacyFinish.GetText(claimLaunchResult.Acknowledgment) : null };
			List<long> listClaimNumsTaken=_claimLaunchReport.DictOutcomes.Where(x => x.Value==ClaimSendOutcome.NotKnown).Select(x => x.Key).ToList();
			if(claimLaunchResult.Outcome==ClaimSendOutcome.NotKnown && listClaimNumsTaken.Count>0) {
				//A file for each claim, and only some of them were taken: the others certainly did not go.
				finishLegacyClaimSendRequest.Result=LegacyFinish.StateNotSent;
				finishLegacyClaimSendRequest.ClaimResults=listClaimNumsTaken.Select(x => new FinishLegacyClaimSendRequestClaimResultsItem { ClaimNum=x,Result=LegacyFinish.StateUnknown,
					Reason=reason }).ToList();
			}
			return finishLegacyClaimSendRequest;
		}

		///<summary>Tells staff what became of the batch, and does what follows. True when the claims went.</summary>
		private bool ShowResult(ClaimLaunchResult claimLaunchResult,LegacyFinishResult legacyFinishResult,int batchNum,List<string> listMessages) {
			bool isLater=legacyFinishResult.Outcome==LegacyFinishOutcome.Later;
			//An answer of the insurance, or a payment, may have settled a send of which this program thought otherwise.
			bool isSent=claimLaunchResult.IsSent || legacyFinishResult.IsSettledAsSent;
			string textOtherwise=legacyFinishResult.Outcome.In(LegacyFinishOutcome.SettledOtherwise,LegacyFinishOutcome.Refused) && legacyFinishResult.ApiException!=null
				? GetRefusalText(legacyFinishResult.ApiException) : "";
			if(legacyFinishResult.IsSettledAsSent) {//the result, not a disagreement that a person has to sort out
				textOtherwise=claimLaunchResult.IsSent ? "" : Lans.g("Eclaims",claimLaunchResult.Outcome==ClaimSendOutcome.NotSent ? TextFoundSentAfterAll : TextFoundSent);
			}
			if(isSent) {
				_claimLaunchReport.IsUnconfirmed=false;
				_listClaimSendQueueItems.ForEach(x => x.ClaimStatus="S");
				listMessages.Add(claimLaunchResult.IsSent ? Eclaims.GetTextDone(claimLaunchResult,_claimLaunchReport) : "");
				listMessages.Add(isLater ? Lans.g("Eclaims",TextWentLater) : legacyFinishResult.Outcome==LegacyFinishOutcome.Refused ? Lans.g("Eclaims",TextWentRefused)+"\r\n"+textOtherwise
					: textOtherwise);
				if(legacyFinishResult.Outcome!=LegacyFinishOutcome.Recorded) {
					listMessages.Add(GetTextNextInsurance());
				}
				ShowAll(listMessages);
				if(legacyFinishResult.Outcome==LegacyFinishOutcome.Recorded) {
					ClaimsNextInsurance.CarryOut(_answerNextInsurance,legacyFinishResult.Send?.NextInsuranceClaimNums??new List<long>());
				}
				return true;
			}
			if(claimLaunchResult.Outcome==ClaimSendOutcome.NotKnown) {
				listMessages.Add((_legacyBatch.IsFileWrittenInHandOver ? GetTextNotKnownCanada(claimLaunchResult.Reason,isAnswered:claimLaunchResult.Reason==Lans.g("Canadian",CanadianFinish.TextNotReadable))
					: GetTextNotKnown(_listClaimSendQueueItems.Count,claimLaunchResult.Reason,Eclaims.GetBatchText(_clearinghouseClin,batchNum)))+Eclaims.GetTextNotice(_claimLaunchReport));
				listMessages.Add(isLater ? Lans.g("Eclaims",TextNotKnownLater) : textOtherwise!="" ? textOtherwise : IsLookedUpLater(claimLaunchResult) ? Lans.g("Eclaims",TextLookedUpLater) : "");
			}
			else {
				if(!claimLaunchResult.IsCancelled && (claimLaunchResult.Reason!="" || _claimLaunchReport.Notice!="")) {
					listMessages.Add(Eclaims.GetTextNotSent(claimLaunchResult.Reason,_claimLaunchReport));
				}
				listMessages.Add(isLater ? Lans.g("Eclaims",TextNotSentLater) : textOtherwise);
			}
			ShowAll(listMessages);
			return false;
		}

		///<summary>The claims of the next insurance that staff wanted sent or printed with this answer: the API sets them waiting when it hears of the send, and nothing does it by itself then.</summary>
		private string GetTextNextInsurance() {
			if(_listClaimNumsNextInsurance.Count==0 || (_answerNextInsurance!=ClaimsNextInsurance.ChoiceSend && _answerNextInsurance!=ClaimsNextInsurance.ChoicePrint)) {
				return "";
			}
			return Lans.g("Eclaims",_answerNextInsurance==ClaimsNextInsurance.ChoiceSend ? TextNextNotSent : TextNextNotPrinted)+"\r\n"+GetClaimNames(_listClaimNumsNextInsurance);
		}

		private const int CLAIMS_NAMED_MAX=10;

		///<summary>The claims as staff know them, a line for each.</summary>
		public static string GetClaimNames(IReadOnlyList<long> listClaimNums) {
			RecordNameBook recordNameBook=FuncReadNamesForTests!=null ? FuncReadNamesForTests(listClaimNums)
				: RecordNameReader.ReadAsSeen(listClaimNums.Take(CLAIMS_NAMED_MAX).Select(x => (RecordKind.Claim,x)));
			List<string> listLines=listClaimNums.Take(CLAIMS_NAMED_MAX).Select(x => {
				string name=recordNameBook.Get(RecordKind.Claim,x)?.Short??RecordReferenceText.Of(RecordKind.Claim,x);
				return "- "+RecordReferenceText.Capitalize(name);
			}).ToList();
			if(listClaimNums.Count>CLAIMS_NAMED_MAX) {
				listLines.Add(Lans.g("Eclaims",OpenPmsApiClearinghouse.MessageAndMore)+" "+(listClaimNums.Count-CLAIMS_NAMED_MAX).ToString(CultureInfo.CurrentCulture));
			}
			return string.Join("\r\n",listLines);
		}

		///<summary>Tests only: the names of claims without a database.</summary>
		public static Func<IReadOnlyList<long>,RecordNameBook>? FuncReadNamesForTests { get; set; }

		///<summary>Somebody settled the send before its batch was handed over, and the OpenPMS API's clearinghouse took nothing: their word stands, and nothing is told over it.</summary>
		private bool ShowSettled(LegacySendNote legacySendNote,long legacySendNum,List<string> listMessages) {
			string state="";
			_claimLaunchReport.RunWaiting(Lans.g("Eclaims",TextWaitAsking),false,null,() => {
				try {
					state=_legacySendApi.Get(legacySendNum).State;
				}
				catch(ApiException ex) {
					ApiLog.Write("LEGACY-SEND: a settled send was not read: "+ex.ToLogLine());
				}
			});
			legacySendNote.Delete();
			bool isSent=state==LegacyFinish.StateSent;
			if(isSent) {
				_listClaimSendQueueItems.ForEach(x => x.ClaimStatus="S");
			}
			listMessages.Add(Lans.g("Eclaims",isSent ? TextSettledSent : state==LegacyFinish.StateNotSent ? TextSettledNotSent : TextSettledNotRead));
			ShowAll(listMessages);
			return isSent;
		}

		private void ShowAll(List<string> listMessages) {
			string text=string.Join("\r\n\r\n",listMessages.Where(x => !string.IsNullOrWhiteSpace(x)));
			if(text!="") {
				_actionShow(text);
			}
		}
		#endregion The result
	}
}
