// LEGACY-SEND, slice LS-0 (docs/specs/legacy-claims-sending.md, section 13): what the program's own claim connections share, so that a claim never
// goes out twice by itself and is never marked sent when it did not go. A send can fail before the hand-over (the receiver has nothing) or after it
// (nobody knows): ClaimLaunchReport says which. ClaimExportFolder keeps files of earlier batches out of a send. ClaimHandOver holds the transport the
// tests replace. The bytes that go over the wire are the ones the connections always sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using CodeBase;
using OpenPmsDentalStorage;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What a send that counts as sent rests on (HandedOver of finishLegacyClaimSend).</summary>
	public enum ClaimHandedOver {
		///<summary>The receiver answered that it has the claims.</summary>
		Answered,
		///<summary>The file is where the vendor's program, or staff, take it from.</summary>
		FileWritten,
		///<summary>The same, and the vendor's program was started.</summary>
		ProgramStarted,
	}

	///<summary>LEGACY-SEND, slice LS-4: what became of a hand-over, by the side of it a failure is on: sent, not sent, or nobody knows. What every
	///connection's Launch returns. Immutable.</summary>
	public sealed class ClaimLaunchResult {
		public ClaimSendOutcome Outcome { get; }
		///<summary>Why it did not go or nobody knows, in the connection's words, for staff; of one that went, what staff should know. "" for nothing.</summary>
		public string Reason { get; }
		public ClaimHandedOver HandedOver { get; }
		///<summary>The 999 or TA1 that came back with the send. "" for none.</summary>
		public string Acknowledgment { get; private set; }="";
		///<summary>What staff read once the claims are marked sent. "" for nothing.</summary>
		public string TextDone { get; private set; }="";
		///<summary>Staff did not send it, asked during the hand-over: there is nothing to tell them.</summary>
		public bool IsCancelled { get; private set; }
		public bool IsSent => Outcome==ClaimSendOutcome.Sent;
		///<summary>LEGACY-SEND: the OpenPMS API's clearinghouse took nothing of the batch, for somebody had said meanwhile what became of its send: that send; 0 for none.</summary>
		public long LegacySendNumSettled { get; private set; }

		private ClaimLaunchResult(ClaimSendOutcome claimSendOutcome,string? reason,ClaimHandedOver claimHandedOver) {
			Outcome=claimSendOutcome;
			Reason=reason??"";
			HandedOver=claimHandedOver;
		}

		public static ClaimLaunchResult Sent(ClaimHandedOver claimHandedOver,string reason="",string textDone="",string acknowledgment="") {
			return new ClaimLaunchResult(ClaimSendOutcome.Sent,reason,claimHandedOver) { TextDone=textDone,Acknowledgment=acknowledgment };
		}

		public static ClaimLaunchResult NotSent(string? reason,bool isCancelled=false) {
			return new ClaimLaunchResult(ClaimSendOutcome.NotSent,reason,ClaimHandedOver.Answered) { IsCancelled=isCancelled };
		}

		public static ClaimLaunchResult Settled(long legacySendNum,string? reason) {
			return new ClaimLaunchResult(ClaimSendOutcome.NotSent,reason,ClaimHandedOver.Answered) { LegacySendNumSettled=legacySendNum };
		}

		public static ClaimLaunchResult NotKnown(string? reason) {
			return new ClaimLaunchResult(ClaimSendOutcome.NotKnown,reason,ClaimHandedOver.Answered);
		}

		///<summary>Of a connection that answers: isOk, or the side of the hand-over it failed on (isUnconfirmed: after it).</summary>
		internal static ClaimLaunchResult Of(bool isOk,bool isUnconfirmed,string? reason) {
			return isOk ? Sent(ClaimHandedOver.Answered) : isUnconfirmed ? NotKnown(reason) : NotSent(reason);
		}
	}

	///<summary>Runs work that may take minutes away from the window's thread, with a progress window: its text, whether Cancel is offered, and the question before it (null: none). True when
	///the work ended; false when staff stopped waiting: it may still run then, and what it finds is not looked at any more. What the work throws goes on.</summary>
	public delegate bool ClaimRunWaiting(string text,bool isCancelAllowed,string? messageCancel,Action action);

	///<summary>What a send tells besides its result, and what its caller tells the send. Made by the caller, one per send.</summary>
	public class ClaimLaunchReport {
		///<summary>True when the claims were not marked sent but the receiver may have them: they are neither sent nor simply waiting.</summary>
		public bool IsUnconfirmed;
		///<summary>What staff should know although the launch went on: files of earlier batches moved aside, a file left behind. "" for nothing.</summary>
		public string Notice="";
		///<summary>Set by the caller: the claims of which staff have just said, warned, that they go although the payer may have them. The API's question about them is the same one and
		///is not asked twice.</summary>
		public List<long> ListClaimNumsConfirmed=new List<long>();
		///<summary>Set by a caller that keeps the other claims selected when staff do not send some: what the API's question then says besides. "" for nothing.</summary>
		public string TextOthers="";
		///<summary>Set by a window: asks staff a question that warns, with No as the default; true for Yes. Null when nobody is there to ask: the claims stay then.</summary>
		public Func<string,bool>? FuncAskWarning;
		///<summary>Set by the caller: the program sends by itself, so nobody is asked, and a claim that may be with the payer is not sent.</summary>
		public bool IsNobodyAsked;
		///<summary>LEGACY-SEND, slice LS-4, set by the caller, for beginLegacyClaimSend and sendClaims: where the send was asked for.</summary>
		public LegacySendContext Context=LegacySendContext.SendClaims;
		///<summary>Set by Edit Claim's Resend: false for the original again, true for a replacement. Null: no Resend.</summary>
		public bool? IsResendReplacement;
		///<summary>The OpenPMS API wrote the security log's line of the send, so its caller writes none.</summary>
		public bool IsLoggedByApi;
		///<summary>Set by a window. Null: the work runs where it is.</summary>
		public ClaimRunWaiting? FuncRunWaiting;
		///<summary>Set for the file of a batch the OpenPMS API was asked about: told each file's path and content before it is written; false: too late, nothing is written.</summary>
		internal Func<string,byte[],bool>? FuncBeforeFile;
		///<summary>Why the batch's file was not written, for the send's own message. "" for nothing, or when it was shown.</summary>
		internal string ReasonNoFile="";
		///<summary>WebMD's export folder is used by another send or retrieval: another time will do.</summary>
		public bool IsFolderInUse;
		///<summary>The export folder that no other send may use until this one is over (ClaimExportFolder.Hold); null for none.</summary>
		private IDisposable? _folderHeld;
		///<summary>Claims of a format with a file each, whose result is not the batch's.</summary>
		internal readonly Dictionary<long,ClaimSendOutcome> DictOutcomes=new Dictionary<long,ClaimSendOutcome>();
		///<summary>The API refused because of an earlier send of a claim, which it is still at or which may have reached the payer. Nothing went now, but "not sent" would be wrong.</summary>
		public bool IsSentBefore;
		///<summary>The API refused because the claim is sent (already_sent): somebody else, or the server by itself, was first.</summary>
		public bool IsAlreadySent;
		///<summary>The API refused because it is sending the claim right now (claim_being_sent of sendClaims), for somebody else or by itself.</summary>
		public bool IsBeingSent;
		///<summary>The claims that staff did not send, asked by the API; nothing of the batch went.</summary>
		public List<long> ListClaimNumsNotConfirmed=new List<long>();
		///<summary>The claims that the OpenPMS API names as received, sent, printed or held since the window read its list; nothing of the batch went.</summary>
		public List<long> ListClaimNumsNotWaiting=new List<long>();

		public void AddNotice(string text) {
			if(text!="") {
				Notice+=(Notice=="" ? "" : "\r\n")+text;
			}
		}

		internal bool RunWaiting(string text,bool isCancelAllowed,string? messageCancel,Action action) {
			if(FuncRunWaiting!=null) {
				return FuncRunWaiting(text,isCancelAllowed,messageCancel,action);
			}
			action();
			return true;
		}

		///<summary>Holds the folder until ReleaseFolder. False: another send has it. A folder that cannot be held at all (its rights) is used without, as before.</summary>
		internal bool HoldFolder(string folder) {
			if(_folderHeld!=null) {
				return true;
			}
			_folderHeld=ClaimExportFolder.Hold(folder,out bool isInUse);
			IsFolderInUse|=isInUse;
			return !isInUse;
		}

		internal void ReleaseFolder() {
			_folderHeld?.Dispose();
			_folderHeld=null;
		}
	}

	///<summary>The Context of beginLegacyClaimSend; the names are the specification's.</summary>
	public enum LegacySendContext {
		SendClaims,
		EditClaim,
		Predetermination,
	}

	///<summary>The transport of the claim connections that write their own HTTP and SFTP calls, and the rule for a call that failed.</summary>
	public static class ClaimHandOver {
		///<summary>Tests only: answers every Post (address, content type, bytes) instead of the network. Null in the program.</summary>
		internal static Func<string,string,byte[],string>? FuncPostForTests;
		///<summary>Tests only: makes the SFTP connection (host, port) instead of SSH.NET. Null in the program.</summary>
		internal static Func<string,int,ISftpSession>? FuncSftpForTests;

		///<summary>Posts the bytes and returns the answer as ASCII text, as ClaimConnect's and EDS's claim uploads always did. isLengthSet: ClaimConnect
		///names the length itself, EDS leaves it to the request. Throws WebException for a call that failed; IsNotReached says on which side.</summary>
		public static string Post(string url,string contentType,byte[] arrayBytes,bool isLengthSet) {
			if(FuncPostForTests!=null) {
				return FuncPostForTests(url,contentType,arrayBytes);
			}
			HttpWebRequest httpWebRequest=(HttpWebRequest)WebRequest.Create(url);
			httpWebRequest.KeepAlive=false;
			httpWebRequest.Method="POST";
			httpWebRequest.ContentType=contentType;
			if(isLengthSet) {
				httpWebRequest.ContentLength=arrayBytes.Length;
			}
			using(Stream stream=httpWebRequest.GetRequestStream()) {
				stream.Write(arrayBytes,0,arrayBytes.Length);
			}
			using WebResponse webResponse=httpWebRequest.GetResponse();
			using StreamReader streamReader=new StreamReader(webResponse.GetResponseStream(),Encoding.ASCII);
			return streamReader.ReadToEnd();
		}

		///<summary>True when the failed call never reached the receiver, or the receiver turned it away (an HTTP status of 400 to 499): it has nothing.
		///Anything else (no answer in time, a connection lost on the way, a server error) may have come after it took the claims.</summary>
		public static bool IsNotReached(Exception ex) {
			for(Exception? exCur=ex;exCur!=null;exCur=exCur.InnerException) {
				if(exCur is WebException webException) {
					if(webException.Status.In(WebExceptionStatus.NameResolutionFailure,WebExceptionStatus.ProxyNameResolutionFailure,
						WebExceptionStatus.ConnectFailure,WebExceptionStatus.SecureChannelFailure,WebExceptionStatus.TrustFailure))
					{
						return true;
					}
					if(webException.Status==WebExceptionStatus.ProtocolError && webException.Response is HttpWebResponse httpWebResponse
						&& (int)httpWebResponse.StatusCode>=400 && (int)httpWebResponse.StatusCode<500)
					{
						return true;
					}
				}
				if(exCur is HttpRequestException httpRequestException && httpRequestException.HttpRequestError.In(HttpRequestError.NameResolutionError,
					HttpRequestError.ConnectionError,HttpRequestError.SecureConnectionError))
				{
					return true;
				}
			}
			return false;
		}
	}

	///<summary>The files of one claim, of a format that writes files for each claim (Renaissance, Dutch).</summary>
	public sealed class ClaimFiles {
		private readonly ClaimLaunchReport? _claimLaunchReport;
		public long ClaimNum { get; }
		///<summary>Those saved, or cut short.</summary>
		public List<string> ListPaths { get; }=new List<string>();

		public ClaimFiles(long claimNum,ClaimLaunchReport? claimLaunchReport) {
			ClaimNum=claimNum;
			_claimLaunchReport=claimLaunchReport;
		}

		///<summary>False: too late, the file is not written (ClaimLaunchReport.FuncBeforeFile).</summary>
		internal bool IsInTime(string path,string text) {
			return _claimLaunchReport?.FuncBeforeFile==null || _claimLaunchReport.FuncBeforeFile(path,GetBytes(text));
		}

		///<summary>The text as File.WriteAllText and StreamWriter write it.</summary>
		private static byte[] GetBytes(string text) {
			return new UTF8Encoding(false).GetBytes(text);
		}

		///<summary>After a batch that failed half way: removes the files that are still there. A claim of which one is gone, or cannot be removed, may go or have gone: the report says so,
		///of the batch and of the claim. (Both formats' files are taken by the vendor's program, or by staff.)</summary>
		internal static void TakeBack(List<ClaimFiles> listClaimFiles,ClaimLaunchReport? claimLaunchReport) {
			foreach(ClaimFiles claimFiles in listClaimFiles) {
				bool isTaken=claimFiles.ListPaths.Exists(x => !File.Exists(x));
				foreach(string path in claimFiles.ListPaths.FindAll(x => File.Exists(x))) {
					if(!ClaimExportFolder.TryDelete(path)) {
						isTaken=true;//it stays, or somebody has it open at this moment
						claimLaunchReport?.AddNotice(Lans.g("Eclaims","This file could not be removed. Delete it, so it is never sent:")+" "+path);
					}
				}
				if(claimLaunchReport==null) {
					continue;
				}
				claimLaunchReport.DictOutcomes[claimFiles.ClaimNum]=isTaken ? ClaimSendOutcome.NotKnown : ClaimSendOutcome.NotSent;
				claimLaunchReport.IsUnconfirmed|=isTaken;
			}
		}
	}

	///<summary>The export folder of a connection that uploads what it finds there. A batch's file stays there when the program stopped, or when an
	///earlier release's send failed, while its claims stayed Waiting to Send: uploaded with a later batch, those claims would go out twice.</summary>
	public static class ClaimExportFolder {
		///<summary>Files of earlier batches are moved here, inside the export folder. Nothing in it is ever sent.</summary>
		public const string FolderNotSent="NotSent";
		///<summary>A file written more recently is another computer's send, still going on, not a leftover.</summary>
		public static readonly TimeSpan TimeSpanInUse=TimeSpan.FromMinutes(10);

		public static string GetFileName(int batchNum) {
			return "claims"+batchNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+".txt";
		}

		private const string FILE_HOLD="Sending.lock";

		///<summary>Keeps every other send away from a folder of which the vendor's program uploads all files (WebMD), from before the batch's file is written until that program ended: another
		///computer's file would go too, or its program would take this one. A file that is held open, in FolderNotSent, where nothing is sent from; Windows lets go of it when the program or the
		///computer stops. isInUse: another send has it. Null without isInUse: it cannot be held (the rights on the folder).</summary>
		public static IDisposable? Hold(string folder,out bool isInUse) {
			const int SHARING_VIOLATION=unchecked((int)0x80070020);
			isInUse=false;
			if(!Directory.Exists(folder)) {
				return null;//it is not made here
			}
			try {
				string folderNotSent=Path.Combine(folder,FolderNotSent);
				Directory.CreateDirectory(folderNotSent);
				return new FileStream(Path.Combine(folderNotSent,FILE_HOLD),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				isInUse=ex.HResult==SHARING_VIOLATION;
				Log(isInUse ? "another send uses the folder." : "the folder could not be held: "+ex.GetType().Name);
				return null;
			}
		}

		///<summary>Whether the file has the name the program gives a batch's file.</summary>
		public static bool IsClaimFile(string path) {
			string name=Path.GetFileName(path);
			return name.StartsWith("claims",StringComparison.OrdinalIgnoreCase) && name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)
				&& name.Length>10 && name.Substring(6,name.Length-10).All(x => x>='0' && x<='9');
		}

		///<summary>Moves the files of earlier batches out of the folder, into FolderNotSent, and says so in claimLaunchReport and the log, by file name.
		///fileNameOwn is this batch's file ("" when no batch is sent). isEveryFile: the vendor's own program uploads whatever is there, so every file
		///goes aside, not only claim files. Returns the files that are still there and must not go out with this batch: another computer's (written
		///within TimeSpanInUse), or ones that could not be moved.</summary>
		public static List<string> SetAsideEarlier(string folder,string fileNameOwn,bool isEveryFile,ClaimLaunchReport claimLaunchReport,DateTime dateTimeNow) {
			List<string> listNamesMoved=new List<string>();
			List<string> listNamesLeft=new List<string>();
			string folderNotSent=Path.Combine(folder,FolderNotSent);
			foreach(string path in Directory.GetFiles(folder)) {
				string name=Path.GetFileName(path);
				if(string.Equals(name,fileNameOwn,StringComparison.OrdinalIgnoreCase) || (!isEveryFile && !IsClaimFile(path))) {
					continue;
				}
				if(IsClaimFile(path) && dateTimeNow-File.GetLastWriteTime(path)<TimeSpanInUse) {
					listNamesLeft.Add(name);
					continue;
				}
				try {
					Directory.CreateDirectory(folderNotSent);
					File.Move(path,GetFreePath(folderNotSent,name));
					listNamesMoved.Add(name);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					Log(name+" of an earlier batch could not be moved aside: "+ex.GetType().Name);
					listNamesLeft.Add(name);
				}
			}
			if(listNamesMoved.Count>0) {
				Log("files of earlier batches moved aside, not sent: "+string.Join(", ",listNamesMoved));
				claimLaunchReport.AddNotice(Lans.g("Eclaims","Files of earlier batches were still in the export folder. They were not sent, and were moved to")+" "
					+folderNotSent+": "+string.Join(", ",listNamesMoved)+".\r\n"
					+Lans.g("Eclaims","Look whether the claims in them are still Waiting to Send. Do not send the files themselves as well."));
			}
			return listNamesLeft;
		}

		///<summary>Removes the file of a batch that failed: its claims stay Waiting to Send and go with a new file, so this one must never go out.
		///Says so when it cannot be removed. Nothing for batchNum 0 (a retrieval).</summary>
		public static void RemoveFailed(string? folder,int batchNum,ClaimLaunchReport claimLaunchReport) {
			string path=Path.Combine(folder??"",GetFileName(batchNum));
			if(batchNum!=0 && File.Exists(path) && !TryDelete(path)) {
				claimLaunchReport.AddNotice(Lans.g("Eclaims","This file could not be removed. Delete it, so it is never sent:")+" "+path);
			}
		}

		///<summary>Whether the batch's file, once written, is gone: the vendor's program took it.</summary>
		public static bool IsTaken(Clearinghouse clearinghouseClin,int batchNum) {
			return clearinghouseClin.IsClaimExportAllowed && Directory.Exists(clearinghouseClin.ExportPath)
				&& !File.Exists(Path.Combine(clearinghouseClin.ExportPath,GetFileName(batchNum)));
		}

		///<summary>Removes this batch's file after a send, so no later one can take it along. False when it is still there (logged).</summary>
		public static bool TryDelete(string path) {
			try {
				File.Delete(path);
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Log(Path.GetFileName(path)+" could not be deleted: "+ex.GetType().Name);
				return false;
			}
		}

		private static string GetFreePath(string folder,string name) {
			string path=Path.Combine(folder,name);
			for(int i=2;File.Exists(path);i++) {//The batch numbers start again after 999.
				path=Path.Combine(folder,Path.GetFileNameWithoutExtension(name)+"_"+i.ToString(System.Globalization.CultureInfo.InvariantCulture)
					+Path.GetExtension(name));
			}
			return path;
		}

		private static void Log(string line) {
			ODException.SwallowAnyException(() => Logger.WriteLine("Claim export folder: "+line,"Eclaims"));
		}
	}
}
