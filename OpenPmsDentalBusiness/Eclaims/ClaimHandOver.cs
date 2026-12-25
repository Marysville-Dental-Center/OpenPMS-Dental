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
	///<summary>What a connection's Launch tells besides true or false. Made by the caller, one per launch.</summary>
	public class ClaimLaunchReport {
		///<summary>True when Launch returned false but the receiver may have the claims: they are neither sent nor simply waiting.</summary>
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
		///<summary>The API refused because of an earlier send of a claim, which it is still at or which may have reached the payer. Nothing went now, but "not sent" would be wrong.</summary>
		public bool IsSentBefore;
		///<summary>The claims that staff did not send, asked by the API; nothing of the batch went.</summary>
		public List<long> ListClaimNumsNotConfirmed=new List<long>();

		public void AddNotice(string text) {
			if(text!="") {
				Notice+=(Notice=="" ? "" : "\r\n")+text;
			}
		}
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
