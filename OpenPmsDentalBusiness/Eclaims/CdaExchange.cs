// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md, sections 1 and 3): a message to Canada's claim networks (CDAnet) goes to the CDA service on this computer as a file, and its answer comes
// back as one. What keeps an answer from being lost, and a message from going twice:
//   tempinput.NNN  the message while it is written. The service does not look at it: one that is found after a stop never went.
//   input.NNN      the message, handed over by giving it this name. NNN are the last three digits of its sequence number (field A02).
//   _nput.NNN      the same file, once the service has processed it.
//   output.NNN     the answer. An item of a carrier's mailbox is nowhere else any more once it is here.
// The note of the send (LegacySendJournal) says that the message is handed over before it is, and has the answer, protected, before output.NNN is deleted. Where it cannot be kept there, the file stays until
// the OpenPMS API has the answer. Whatever stops in between, CdaLateAnswer finds it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What is said of CDAnet's certification, and why nothing goes through a connection to Canada's claim networks. The one place that decides it: every message passes Canadian.GetServiceFolder, which asks here.</summary>
	public static class CdaCertification {
		///<summary>Open PMS writes the files for the networks without the certification (owner, 2027-01-01). Edit Clearinghouse says so, and once more when such a connection is switched on; no claim asks.</summary>
		public const string TextNotCertified="Open PMS isn't certified by the Canadian Dental Association. Ask your network before you send.";
		public const string TextNoSoftwareNumber="No software number is entered for this clearinghouse. Ask your network for the number it gives Open PMS, and enter it in Setup, Family / Insurance, Clearinghouses.";
		///<summary>The label of ISA08 in Edit Clearinghouse for the format Canadian.</summary>
		public const string TextSoftwareNumberLabel="Software number (from your network)";
		public const string TextSoftwareNumberInvalid="The software number has exactly three letters or digits.";
		public const string TextItransRetired="ITRANS 1 was retired on June 30, 2026. Nothing was sent. Go to Setup, Family / Insurance, Clearinghouses, and change this clearinghouse to ITRANS 2.0.";

		///<summary>"" when this connection may send. Not about RAMQ, whose file staff upload themselves.</summary>
		public static string GetRefusal(Clearinghouse? clearinghouse) {
			if(clearinghouse==null || clearinghouse.Eformat==ElectronicClaimFormat.Ramq) {
				return "";
			}
			if(clearinghouse.CommBridge==EclaimsCommBridge.ITRANS) {
				return Lans.g("Canadian",TextItransRetired);
			}
			return GetSoftwareNumber(clearinghouse.ISA08)=="" ? Lans.g("Canadian",TextNoSoftwareNumber) : "";
		}

		///<summary>Field A06 of every message, which names the software that wrote it: the number that the network gave the practice, kept in the clearinghouse's ISA08 (owner, 2027-01-01: "The practice types it in").
		///The practice's row has it, never a clinic's. "" for anything but three letters or digits.</summary>
		public static string GetSoftwareNumber(string? isa08) {
			string number=(isa08??"").Trim();
			return number.Length==3 && number.All(char.IsAsciiLetterOrDigit) ? number : "";
		}
	}

	///<summary>What came back for a message, or why nothing did. Immutable.</summary>
	public sealed class CdaAnswer {
		///<summary>The carrier's message, without what the service writes before it. "" when none came; an error's remains otherwise.</summary>
		public string Text { get; }
		///<summary>What staff read when there is no answer of a carrier. "" when there is one.</summary>
		public string Error { get; }
		///<summary>With an error: the message may have gone all the same.</summary>
		public bool IsUnconfirmed { get; }
		///<summary>The carrier says that items wait in the mailbox (field A11).</summary>
		public bool IsMailboxWaiting { get; }

		public CdaAnswer(string text,string error="",bool isUnconfirmed=false,bool isMailboxWaiting=false) {
			Text=text;
			Error=error;
			IsUnconfirmed=isUnconfirmed;
			IsMailboxWaiting=isMailboxWaiting;
		}

		public ClaimSendOutcome Outcome => Error=="" ? ClaimSendOutcome.Sent : IsUnconfirmed ? ClaimSendOutcome.NotKnown : ClaimSendOutcome.NotSent;
	}

	///<summary>A message's files, and which answers are its own. Immutable.</summary>
	public sealed class CdaMessage {
		private static readonly Encoding _encoding=Encoding.GetEncoding(850);
		public string Folder { get; }
		///<summary>Field A02.</summary>
		public int SequenceNumber { get; }
		///<summary>Field A04.</summary>
		public string MessageType { get; }

		public CdaMessage(string folder,int sequenceNumber,string messageType) {
			Folder=folder;
			SequenceNumber=sequenceNumber;
			MessageType=messageType;
		}

		///<summary>Of a message as it is sent: both fields stand at the same place in every one.</summary>
		public static CdaMessage Of(string folder,string text) {
			return new CdaMessage(folder,int.Parse(text.Substring(12,6),NumberStyles.None,CultureInfo.InvariantCulture),text.Substring(20,2));
		}

		public static byte[] GetBytes(string text) {
			return _encoding.GetBytes(text);
		}

		///<summary>Every byte is a character of this code page, so nothing is lost on the way to the note and back.</summary>
		public static string GetText(byte[] arrayBytes) {
			return _encoding.GetString(arrayBytes);
		}

		private string GetPath(string name) {
			return Path.Combine(Folder,name+"."+(SequenceNumber%1000).ToString("000",CultureInfo.InvariantCulture));
		}

		public string PathTemp => GetPath("tempinput");
		public string PathInput => GetPath("input");
		public string PathProcessed => GetPath("_nput");
		public string PathOutput => GetPath("output");

		internal const string NameUnread="unread-";

		///<summary>Where an answer that somebody else's note still waits for is put aside when a newer message needs its file's name. number: field A02 of the answer.</summary>
		public string GetPathUnread(int number) {
			return GetPath(NameUnread+number.ToString("000000",CultureInfo.InvariantCulture));
		}

		///<summary>Field A02 of a carrier's message; null for a text without one.</summary>
		public static int? GetNumberOf(string text) {
			return text.Length>=22 && int.TryParse(text.Substring(12,6),NumberStyles.None,CultureInfo.InvariantCulture,out int number) ? number : (int?)null;
		}

		///<summary>Whether an answer is to a message whose files have the same names, 1000 numbers before or after.</summary>
		public bool IsOfSameNames(string text) {
			int? number=GetNumberOf(text);
			return number!=null && number!=SequenceNumber && number%1000==SequenceNumber%1000;
		}

		///<summary>Every place where this message's answer may be.</summary>
		public List<string> GetPathsOfAnswer() {
			List<string> listPaths=new List<string> { PathOutput };
			if(MessageType!="04") {
				listPaths.Add(GetPathUnread(SequenceNumber));
				return listPaths;
			}
			try {//an item of the mailbox has the number of its own claim
				listPaths.AddRange(Directory.GetFiles(Folder,NameUnread+"*"+Path.GetExtension(PathOutput)));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("LEGACY-SEND: the answers put aside could not be listed: "+ex.GetType().Name);
			}
			return listPaths;
		}

		///<summary>No number is cut to its field's length: what is left would be another message's.</summary>
		public static bool AreNumbersWhole(int officeSequenceNumber,int carrierTransCounter,int carrierTransCounter2=0) {
			return officeSequenceNumber<=999999 && carrierTransCounter<=99999 && carrierTransCounter2<=99999;
		}

		///<summary>Whether the carrier's message (CdaAnswer.Text) belongs to this one. The names begin again after 1000 messages, and a reversal has its claim's number, so the type counts too. An item of the
		///mailbox has the number of the claim that it is about, never of the request (04).</summary>
		public bool IsAnsweredBy(string text) {
			if(MessageType=="04") {
				return true;
			}
			if(text.Length<22) {
				return true;//the service's own word on the file of this name: it has no number
			}
			return text.Substring(12,6)==SequenceNumber.ToString("000000",CultureInfo.InvariantCulture) && GetTypesOfAnswer(MessageType,text.Substring(18,2)).Contains(text.Substring(20,2));
		}

		private static string[] GetTypesOfAnswer(string messageType,string version) {
			switch(messageType) {
				case "01":
				case "07":
					return new[] { "11","21" };
				case "02":
					return new[] { "12" };
				case "03":
					return new[] { "13","23" };
				case "05":
					return new[] { "15" };
				case "06":
					return new[] { "16" };
				case "00":
				case "08":
					return new[] { version=="02" ? "10" : "18" };
				case "09":
					return new[] { "19" };
				default:
					return Array.Empty<string>();
			}
		}
	}

	///<summary>One message and its answer. Not on the screen's thread, unless with an actionTick that keeps the window alive.</summary>
	public sealed class CdaExchange {
		private static readonly TimeSpan _timeSpanLook=TimeSpan.FromMilliseconds(200);
		///<summary>How long an answer's file may be there and still be written.</summary>
		private static readonly TimeSpan _timeSpanWritten=TimeSpan.FromSeconds(10);
		private readonly string _folder;
		private readonly LegacySendNote? _legacySendNote;
		private readonly TimeSpan _timeSpanWait;
		private readonly Func<byte[],CdaAnswer> _funcRead;
		private readonly string _textNoAnswer;
		private readonly Func<string,byte[],bool>? _funcBeforeFile;
		private CdaMessage? _cdaMessage;
		private LegacySendFile? _legacySendFile;
		private bool _isAnswerRead;
		///<summary>The answer's file is there, and is another message's.</summary>
		private bool _isOtherThere;
		///<summary>Tests only: just before the message gets its name.</summary>
		internal Action? ActionRenaming;

		///<summary>folder: Canadian.GetServiceFolder. legacySendNote: the note of the send, or of the request; null for none, then the answer's file stays until Stored. funcRead: Canadian.ReadAnswer.
		///textNoAnswer: what staff read when none comes. funcBeforeFile: told the file's path and content before it is written, and notes it; false: nothing is written. Null: it is noted here.</summary>
		public CdaExchange(string folder,LegacySendNote? legacySendNote,TimeSpan timeSpanWait,Func<byte[],CdaAnswer> funcRead,string textNoAnswer,Func<string,byte[],bool>? funcBeforeFile=null) {
			_folder=folder;
			_legacySendNote=legacySendNote;
			_timeSpanWait=timeSpanWait;
			_funcRead=funcRead;
			_textNoAnswer=textNoAnswer;
			_funcBeforeFile=funcBeforeFile;
		}

		public CdaAnswer Run(string text,Action? actionTick=null) {
			return Begin(text)??Finish(actionTick);
		}

		///<summary>Hands the message over. Null once it is; else why it could not be.</summary>
		public CdaAnswer? Begin(string text) {
			CdaMessage cdaMessage=CdaMessage.Of(_folder,text);
			_cdaMessage=cdaMessage;
			RemoveOldUnread();
			//An answer under this name is 1000 messages old. This user's notes looked for theirs before this message was begun (CdaLateAnswer); another Windows user's, or another computer's, may still do so.
			if(!PutAside(cdaMessage)) {
				return NotHandedOver(Lans.g("Canadian","Failed to remove old output file to make room for new output file.  Please try again.  File: ")+" '"+cdaMessage.PathOutput+"'");
			}
			if(File.Exists(cdaMessage.PathInput)) {
				return NotHandedOver(Lans.g("Canadian","Failed to save outgoing message to file.")+"  "+Lans.g("Canadian","The service has not taken an earlier message yet:")+" "+cdaMessage.PathInput);
			}
			byte[] arrayBytes=CdaMessage.GetBytes(text);
			LegacySendFile legacySendFile=LegacySendFile.Of(cdaMessage.PathInput,arrayBytes);
			_legacySendFile=legacySendFile;
			if(!(_funcBeforeFile?.Invoke(legacySendFile.Path,arrayBytes)??_legacySendNote==null || _legacySendNote!.Add(LegacySendStep.HandingOver,x => {
				x.Path=legacySendFile.Path;
				x.Size=legacySendFile.Size;
				x.Sha256=legacySendFile.Sha256;
				x.Sha256Head=legacySendFile.Sha256Head;
				x.SequenceNumber=cdaMessage.SequenceNumber;
				x.MessageType=cdaMessage.MessageType;
				x.Message=LegacySendJournal.Protect(text);
			}))) {
				return new CdaAnswer("",Lans.g("Canadian","The message could not be noted on this computer, so it was not sent. Is the disk full?"));
			}
			if(_legacySendNote!=null && !_legacySendNote.IsOnDisk) {//after a stop nobody would look for the answer
				return NotHandedOver(Lans.g("Canadian","The message could not be noted on this computer, so it was not sent. Is the disk full?"));
			}
			bool isRenaming=false;
			try {
				using(FileStream fileStream=new FileStream(cdaMessage.PathTemp,FileMode.Create,FileAccess.Write,FileShare.None)) {
					fileStream.Write(arrayBytes,0,arrayBytes.Length);
					fileStream.Flush(flushToDisk:true);
				}
				isRenaming=true;
				ActionRenaming?.Invoke();
				File.Move(cdaMessage.PathTemp,cdaMessage.PathInput);//from here on the service may take it
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				//Find says NotKnown when the folder's drive is gone.
				if(!isRenaming || File.Exists(cdaMessage.PathTemp) || legacySendFile.Find()==LegacyFileFound.None && !File.Exists(cdaMessage.PathProcessed) && !File.Exists(cdaMessage.PathOutput)) {
					ClaimExportFolder.TryDelete(cdaMessage.PathTemp);
					return NotHandedOver(Lans.g("Canadian","Failed to save outgoing message to file.")+"  "+ex.Message);
				}
				//A folder on another computer: it has the message, only the word of it was lost.
			}
			return null;
		}

		///<summary>An answer put aside that no note waits for any more: a note without its answer is given up after as long. Until then it stays, for somebody may look.</summary>
		private void RemoveOldUnread() {
			try {
				foreach(string path in Directory.GetFiles(_folder,CdaMessage.NameUnread+"*")) {
					if(new DateTimeOffset(File.GetLastWriteTimeUtc(path))<DateTimeOffset.UtcNow-LegacySendRecovery.TimeSpanKept && ClaimExportFolder.TryDelete(path)) {
						ApiLog.Write("LEGACY-SEND: an answer that was put aside, and that no note came for in "+LegacySendRecovery.TimeSpanKept.Days.ToString(CultureInfo.InvariantCulture)+" days, was removed.");
					}
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("LEGACY-SEND: the answers put aside could not be looked through: "+ex.GetType().Name);
			}
		}

		///<summary>False: the old answer is still there.</summary>
		private bool PutAside(CdaMessage cdaMessage) {
			byte[]? arrayBytes=TryReadWhole(cdaMessage.PathOutput);
			int? number=arrayBytes==null ? null : CdaMessage.GetNumberOf(_funcRead(arrayBytes).Text);
			if(number==null) {//none, or the service's own word without a message
				return ClaimExportFolder.TryDelete(cdaMessage.PathOutput);
			}
			try {
				File.Move(cdaMessage.PathOutput,cdaMessage.GetPathUnread(number.Value),overwrite:true);
				ApiLog.Write("LEGACY-SEND: an answer that no note of this user's waited for was put aside.");
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("LEGACY-SEND: an old answer could not be put aside: "+ex.GetType().Name);
				return false;
			}
		}

		///<summary>Waits for the answer. After a Begin that returned null.</summary>
		public CdaAnswer Finish(Action? actionTick=null) {
			CdaMessage cdaMessage=_cdaMessage!;
			LegacySendFile legacySendFile=_legacySendFile!;
			byte[]? arrayBytesAnswer=Wait(cdaMessage,actionTick);
			if(arrayBytesAnswer==null) {
				string error=_textNoAnswer;
				if(File.Exists(cdaMessage.PathOutput) && !_isOtherThere) {
					error=Lans.g("Canadian","Failed to read response from file.")+"  "+cdaMessage.PathOutput;//it stays: CdaLateAnswer reads it
				}
				else if(legacySendFile.Find()!=LegacyFileFound.None) {
					error+="\r\n"+(ClaimExportFolder.TryDelete(cdaMessage.PathInput)
						? Lans.g("Canadian","The service had not finished with the message, which is usual when it is not running. The message was removed, so it is not sent later.")
						: Lans.g("Canadian","This file could not be removed. Delete it, so it is not sent later:")+" "+cdaMessage.PathInput);
				}
				Know(ClaimSendOutcome.NotKnown,null);
				return new CdaAnswer("",error,isUnconfirmed:true);
			}
			_isAnswerRead=true;
			CdaAnswer cdaAnswer=_funcRead(arrayBytesAnswer);
			if(Know(cdaAnswer.Outcome,arrayBytesAnswer)) {
				RemoveAnswer(cdaMessage);
			}
			return cdaAnswer;
		}

		///<summary>The OpenPMS API has the answer: what is still in the folder goes.</summary>
		public void Stored() {
			if(_cdaMessage!=null && _isAnswerRead) {
				RemoveAnswer(_cdaMessage);
			}
		}

		internal static void RemoveAnswer(CdaMessage cdaMessage) {//nothing of a claim is left lying around
			ClaimExportFolder.TryDelete(cdaMessage.PathProcessed);
			ClaimExportFolder.TryDelete(cdaMessage.PathOutput);
		}

		private CdaAnswer NotHandedOver(string error) {
			Know(ClaimSendOutcome.NotSent,null);
			return new CdaAnswer("",error);
		}

		///<summary>Notes what is known, with the answer. Returns whether the answer is kept there.</summary>
		private bool Know(ClaimSendOutcome claimSendOutcome,byte[]? arrayBytesAnswer) {
			return _legacySendNote!=null && Know(_legacySendNote,claimSendOutcome,arrayBytesAnswer);
		}

		internal static bool Know(LegacySendNote legacySendNote,ClaimSendOutcome claimSendOutcome,byte[]? arrayBytesAnswer) {
			string? answer=arrayBytesAnswer==null ? null : LegacySendJournal.Protect(CdaMessage.GetText(arrayBytesAnswer));
			bool isNoted=legacySendNote.Add(LegacySendStep.Known,x => {
				x.Result=LegacyFinish.GetName(claimSendOutcome);
				x.HandedOver=nameof(ClaimHandedOver.Answered);
				x.Answer=answer;
			});
			return isNoted && answer!=null && legacySendNote.IsOnDisk;
		}

		///<summary>The answer's bytes once the service has written all of it; null when none came in time.</summary>
		private byte[]? Wait(CdaMessage cdaMessage,Action? actionTick) {
			Stopwatch stopwatch=Stopwatch.StartNew();//not the clock of the day, which somebody may set
			DateTime dateTimeOther=default;
			while(true) {
				DateTime dateTimeWritten=File.GetLastWriteTimeUtc(cdaMessage.PathOutput);//a day of 1601 without a file
				byte[]? arrayBytes=_isOtherThere && dateTimeWritten==dateTimeOther ? null : TryReadWhole(cdaMessage.PathOutput);
				if(arrayBytes!=null) {
					_isOtherThere=cdaMessage.MessageType!="04" && cdaMessage.IsOfSameNames(_funcRead(arrayBytes).Text);
					if(!_isOtherThere) {
						return arrayBytes;
					}
					dateTimeOther=dateTimeWritten;//it stays for its own note, until the service writes this message's in its place
				}
				if(stopwatch.Elapsed>=_timeSpanWait && (_isOtherThere || !File.Exists(cdaMessage.PathOutput) || stopwatch.Elapsed>=_timeSpanWait+_timeSpanWritten)) {
					return null;
				}
				Thread.Sleep(_timeSpanLook);
				actionTick?.Invoke();
			}
		}

		///<summary>The file, unless it is not there or somebody still has it open. An empty one is still to be written.</summary>
		internal static byte[]? TryReadWhole(string path) {
			try {
				if(!File.Exists(path)) {
					return null;
				}
				using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None);
				if(fileStream.Length==0 || fileStream.Length>LENGTH_MAX) {
					return null;
				}
				byte[] arrayBytes=new byte[fileStream.Length];
				fileStream.ReadExactly(arrayBytes);
				return arrayBytes;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return null;
			}
		}

		///<summary>An answer has a few thousand characters; field A07 has five digits.</summary>
		private const int LENGTH_MAX=1024*1024;
	}

	///<summary>What a stop, or a service that took longer than anybody waited, left of a message. Immutable.</summary>
	public sealed class CdaFound {
		///<summary>The answer, which is in the note by now. Null for none.</summary>
		public CdaAnswer? Answer { get; }
		///<summary>The message was never given to the service.</summary>
		public bool IsNotHandedOver { get; }
		///<summary>The message's own file that is still there and could not be removed: it may go later. "" for none.</summary>
		public string PathLeft { get; }
		///<summary>The answer could not be kept in the note, so its file is still there: to be run once the API has it. Null otherwise.</summary>
		public Action? ActionStored { get; }

		public CdaFound(CdaAnswer? cdaAnswer=null,bool isNotHandedOver=false,string pathLeft="",Action? actionStored=null) {
			ActionStored=actionStored;
			Answer=cdaAnswer;
			IsNotHandedOver=isNotHandedOver;
			PathLeft=pathLeft;
		}
	}

	///<summary>After a stop, and for as long as it is not known what became of a message: its answer, from the note or from the service's folder. Before each new message too, for after 1000 messages their
	///files have the same names.</summary>
	public static class CdaLateAnswer {
		///<summary>Whether the note is one of a message to Canada's networks.</summary>
		public static bool IsOfCda(LegacySendEntry legacySendEntry) {
			return legacySendEntry.SequenceNumber>0 && legacySendEntry.ListFiles.Count>0;
		}

		///<summary>An answer that is found is in the note when this returns, and its file is gone, unless it could not be kept there. Without one the message's own file is taken back, so that it isn't sent
		///later. It can be asked again and again. legacySendNote: of IsOfCda. funcRead: Canadian.ReadAnswer.</summary>
		public static CdaFound Look(LegacySendNote legacySendNote,Func<byte[],CdaAnswer> funcRead) {
			LegacySendEntry legacySendEntry=legacySendNote.Entry;
			LegacySendFile legacySendFile=legacySendEntry.ListFiles[^1];
			CdaMessage cdaMessage=new CdaMessage(Path.GetDirectoryName(legacySendFile.Path)??"",legacySendEntry.SequenceNumber,legacySendEntry.MessageType);
			if(legacySendEntry.Answer!=null) {
				RemoveOwn(cdaMessage,legacySendFile,legacySendEntry.Answer);//the stop came between the note and this
				return new CdaFound(funcRead(CdaMessage.GetBytes(legacySendEntry.Answer)));
			}
			foreach(string path in cdaMessage.GetPathsOfAnswer()) {
				byte[]? arrayBytes=IsOfThisTime(path,legacySendFile) ? CdaExchange.TryReadWhole(path) : null;
				if(arrayBytes==null) {
					continue;
				}
				CdaAnswer cdaAnswer=funcRead(arrayBytes);
				if(!cdaMessage.IsAnsweredBy(cdaAnswer.Text) || (path!=cdaMessage.PathOutput && cdaMessage.IsOfSameNames(cdaAnswer.Text))) {
					continue;
				}
				void Stored() => RemoveOwn(cdaMessage,legacySendFile,CdaMessage.GetText(arrayBytes));
				if(!CdaExchange.Know(legacySendNote,cdaAnswer.Outcome,arrayBytes)) {
					return new CdaFound(cdaAnswer,actionStored:Stored);
				}
				Stored();
				return new CdaFound(cdaAnswer);
			}
			if(File.Exists(cdaMessage.PathTemp) && new LegacySendFile(cdaMessage.PathTemp,legacySendFile.Size,legacySendFile.Sha256,legacySendFile.Sha256Head).Find()==LegacyFileFound.Own
				&& legacySendFile.Find()==LegacyFileFound.None)
			{
				ClaimExportFolder.TryDelete(cdaMessage.PathTemp);
				return new CdaFound(isNotHandedOver:true);
			}
			bool isLeft=legacySendFile.FindAfterStop(isSettled:false)==LegacyFileFound.Own && !ClaimExportFolder.TryDelete(legacySendFile.Path);
			return new CdaFound(pathLeft:isLeft ? legacySendFile.Path : "");
		}

		///<summary>The answer's file, and the message as the service left it, when they are this one's: a message 1000 numbers later has files of the same names.</summary>
		private static void RemoveOwn(CdaMessage cdaMessage,LegacySendFile legacySendFile,string textAnswer) {
			foreach(string path in cdaMessage.GetPathsOfAnswer()) {
				byte[]? arrayBytes=CdaExchange.TryReadWhole(path);
				if(arrayBytes!=null && CdaMessage.GetText(arrayBytes)==textAnswer) {
					ClaimExportFolder.TryDelete(path);
				}
			}
			RemoveProcessed(cdaMessage,legacySendFile);
		}

		private static void RemoveProcessed(CdaMessage cdaMessage,LegacySendFile legacySendFile) {
			if(legacySendFile.FindAt(cdaMessage.PathProcessed)==LegacyFileFound.Own) {
				ClaimExportFolder.TryDelete(cdaMessage.PathProcessed);
			}
		}

		///<summary>No answer came, and its note is given up: nothing of a patient's stays in the folder.</summary>
		internal static void RemoveLeft(LegacySendEntry legacySendEntry) {
			LegacySendFile legacySendFile=legacySendEntry.ListFiles[^1];
			RemoveProcessed(new CdaMessage(Path.GetDirectoryName(legacySendFile.Path)??"",legacySendEntry.SequenceNumber,legacySendEntry.MessageType),legacySendFile);
		}

		///<summary>An answer comes after its message; the folder's computer may have another clock.</summary>
		private static bool IsOfThisTime(string path,LegacySendFile legacySendFile) {
			try {
				return File.Exists(path) && (legacySendFile.DateTimeNoted==null || new DateTimeOffset(File.GetLastWriteTimeUtc(path))>=legacySendFile.DateTimeNoted.Value-LegacySendFile.TimeSpanClocks);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return false;
			}
		}
	}
}
