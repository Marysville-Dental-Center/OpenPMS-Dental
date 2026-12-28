// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 2 and 3): what is not finished yet, kept in the user's own local application data so nothing said
// is lost: recordings not sent (a WAV file and a small file of IDs beside it), and jobs whose note was saved while the API did not take the accept
// (one file per job, its number and the kind of draft the note was made from, if any), and documents whose creation got no answer (a random number each), and the jobs of which something is on the
// chart while they are not accepted yet. Every file is named by a random ID or a job number. No file here holds a name, a transcript or the prompt.
// DictationSender does section 3's steps for one recording, each noted before the next starts, so that after a failure or a crash Retry does the rest
// and nothing is sent twice:
//   Recording  the recorder is writing the file. A crash leaves a file whose lengths are not written (PcmWavFile.Repair).
//   Recorded   the file is closed.
//   Copying    the name in the dictation folder is chosen; no job can exist yet, so on a retry the copy is deleted and made again.
//   Copied     the copy is whole and hashed; from here a job may exist, so the copy is never deleted before the API said there is none.
//   Sent       the job exists; the files here are deleted.
// Call every member on a background thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum DictationStep { Recording,Recorded,Copying,Copied,Sent }

	///<summary>A recording not sent yet, as its file in the outbox holds it: IDs only.</summary>
	public sealed class DictationUnsent {
		public int Version { get; set; }=1;
		public string Id { get; set; }="";
		///<summary>The API it is for: a computer that works with another practice database never sends it there.</summary>
		public string Api { get; set; }="";
		public long UserNum { get; set; }
		public DateTimeOffset DateTimeCreated { get; set; }
		public string Step { get; set; }="";
		public string Kind { get; set; }="";
		public long PatNum { get; set; }
		public long AptNum { get; set; }
		public long ProcNum { get; set; }
		///<summary>The provider who spoke, 0 when not known.</summary>
		public long ProvNum { get; set; }
		public double Seconds { get; set; }
		///<summary>The recording's name in the dictation folder, once chosen.</summary>
		public string AudioFileName { get; set; }="";
		public string AudioSha256 { get; set; }="";
		public string IdempotencyKey { get; set; }="";
		public long JobNum { get; set; }
		#region A recorded visit (SCRIBE-8, VisitOutbox); null, and not written, for a dictation
		///<summary>Whether "Did everyone agree?" was answered Yes. Anything but true: nobody may hear, send or be offered the recording, and it is deleted.
		///</summary>
		public bool? IsAgreed { get; set; }
		///<summary>How much of the copy is known to be on the dictation folder's disk, from where copying goes on after a failure.</summary>
		public long? BytesCopied { get; set; }
		#endregion A recorded visit

		public DictationStep GetStep() {
			return Enum.TryParse(Step,out DictationStep dictationStep) ? dictationStep : DictationStep.Recorded;
		}

		///<summary>Where it goes. words: made again by the window from the keys (DictationTexts.GetWhere); they are not kept.</summary>
		public DictationTarget GetTarget(string words="") {
			DictationPlaceKind kind=Enum.TryParse(Kind,out DictationPlaceKind value) ? value : DictationPlaceKind.Unknown;
			return new DictationTarget(kind,PatNum,ProcNum,AptNum,words);
		}
	}

	///<summary>One recording of the outbox, held by this window: no other window or program on this computer sends or deletes it meanwhile. Dispose to
	///let go of it; a crash lets go of it too.</summary>
	public sealed class DictationClaim:IDisposable {
		private FileStream? _fileStreamLock;
		public DictationUnsent Unsent { get; }
		public string PathWav { get; }

		internal DictationClaim(DictationUnsent dictationUnsent,string pathWav,FileStream? fileStreamLock) {
			Unsent=dictationUnsent;
			PathWav=pathWav;
			_fileStreamLock=fileStreamLock;
		}

		public void Dispose() {
			_fileStreamLock?.Dispose();
			_fileStreamLock=null;
		}
	}

	///<summary>The outbox of one user of the program on this computer.</summary>
	public sealed class DictationOutbox {
		private const int _maxFileBytes=64*1024;
		private const string _prefixAccept="accept-";
		private const string _prefixDocument="document-";
		private const string _prefixOnChart="chart-";
		///<summary>So long after a document's creation got no answer the API may still be making its job.</summary>
		public static readonly TimeSpan DocumentLookedFor=TimeSpan.FromMinutes(15);
		///<summary>In an accept's place for a draft's kind: the job is thrown away.</summary>
		private const string _discard="Discard";
		private readonly string _folder;
		private readonly string _api;
		private readonly long _userNum;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		///<summary>One file of IDs is written at a time: a visit's is noted from two pieces of background work (SCRIBE-8).</summary>
		private readonly object _lockSave=new object();

		///<summary>folder: GetDefaultFolder in the program. api: the API's address on this computer (ApiConnection.GetAddressText).</summary>
		public DictationOutbox(string folder,string api,long userNum,TimeProvider timeProvider,Action<string>? actionLog=null) {
			_folder=folder;
			_api=api;
			_userNum=userNum;
			_timeProvider=timeProvider;
			_actionLog=actionLog??ApiLog.Write;
		}

		///<summary>%LOCALAPPDATA%\OpenPMS-Dental\Dictation: in the Windows user's own profile, which no other user's account may read.</summary>
		public static string GetDefaultFolder() {
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,"Dictation");
		}

		#region Recordings
		///<summary>A new recording for dictationTarget: its file of IDs is written before the recorder starts, so a crash while recording is found again.
		///Throws IOException or UnauthorizedAccessException.</summary>
		public DictationClaim Begin(DictationTarget dictationTarget,long provNum) {
			Directory.CreateDirectory(_folder);
			DictationUnsent dictationUnsent=new DictationUnsent {
				Id=DictationFolder.MakeId(),Api=_api,UserNum=_userNum,DateTimeCreated=_timeProvider.GetUtcNow(),Step=DictationStep.Recording.ToString(),
				Kind=dictationTarget.Kind.ToString(),PatNum=dictationTarget.PatNum,AptNum=dictationTarget.AptNum,ProcNum=dictationTarget.ProcNum,ProvNum=provNum };
			DictationClaim dictationClaim=TryLock(dictationUnsent)??throw new IOException("A new recording's files could not be made.");
			try {
				Save(dictationUnsent);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				dictationClaim.Dispose();
				throw;
			}
			return dictationClaim;
		}

		///<summary>Notes how far a recording is. Throws IOException or UnauthorizedAccessException.</summary>
		public void Save(DictationUnsent dictationUnsent) {
			lock(_lockSave) {
				WriteFile(GetPath(dictationUnsent.Id,".json"),JsonSerializer.SerializeToUtf8Bytes(dictationUnsent,ApiJson.Options),
					isFlushed:dictationUnsent.IsAgreed!=null);//a power loss must not take a visit's Yes, and the recording with it
			}
		}

		public void SaveStep(DictationUnsent dictationUnsent,DictationStep dictationStep) {
			dictationUnsent.Step=dictationStep.ToString();
			Save(dictationUnsent);
		}

		///<summary>This user's recordings for this API that were never sent and are in no window now, the oldest first: offered at the next start. What a
		///crash left finished, or empty, is deleted instead.</summary>
		public List<DictationUnsent> GetUnsent() {
			List<DictationUnsent> listUnsent=new List<DictationUnsent>();
			//A visit's recording that is to be deleted is VisitOutbox's: its file of IDs may name a job still to throw away.
			foreach(DictationUnsent dictationUnsent in ReadAll().Where(x => x.UserNum==_userNum && x.Api==_api && x.IsAgreed!=false)) {
				using DictationClaim? dictationClaim=TryLock(dictationUnsent);
				if(dictationClaim==null) {
					continue;//recording or being sent in another window
				}
				if(dictationUnsent.GetStep()==DictationStep.Sent || !HasSound(dictationClaim)) {
					DeleteFiles(dictationUnsent.Id);
					continue;
				}
				listUnsent.Add(dictationUnsent);
			}
			return listUnsent.OrderBy(x => x.DateTimeCreated).ToList();
		}

		///<summary>Holds a recording of GetUnsent to send it or throw it away; null when it is gone or another window holds it.</summary>
		public DictationClaim? TryClaim(string id) {
			DictationUnsent? dictationUnsent=DictationFolder.IsId(id) ? ReadUnsent(GetPath(id,".json")) : null;
			if(dictationUnsent==null || dictationUnsent.Id!=id || dictationUnsent.UserNum!=_userNum || dictationUnsent.Api!=_api) {
				return null;
			}
			return TryLock(dictationUnsent);
		}

		///<summary>The recording is sent or thrown away: its files are deleted and the claim let go. A file that cannot be deleted is deleted by Purge.
		///</summary>
		public void Delete(DictationClaim dictationClaim) {
			DeleteFiles(dictationClaim.Unsent.Id);
			dictationClaim.Dispose();
		}

		///<summary>Lets go of a recording that is not offered any more, and deletes it only when its file is seen to hold no sound: a file that cannot be
		///read now is kept, and offered at the next start.</summary>
		public void DeleteIfNothing(DictationClaim dictationClaim) {
			if(!HasSound(dictationClaim)) {
				DeleteFiles(dictationClaim.Unsent.Id);
			}
			dictationClaim.Dispose();
		}

		///<summary>Deletes what is older than daysKept, whoever's it is on this Windows account and whatever became of its other files; what a window holds
		///is left. Returns how many files.</summary>
		public int Purge(int daysKept) {
			DateTimeOffset dateTimeLimit=_timeProvider.GetUtcNow().AddDays(-daysKept);
			int count=0;
			foreach(string path in ListFiles("*")) {
				if(File.Exists(GetPath(Path.GetFileNameWithoutExtension(path),".lock"))) {
					continue;//held (the lock goes with its window, or its program)
				}
				try {
					if(new DateTimeOffset(File.GetLastWriteTimeUtc(path),TimeSpan.Zero)<dateTimeLimit) {
						File.Delete(path);
						count++;
					}
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					_actionLog("Dictation: a file past its days could not be deleted from the outbox: "+ex.GetType().Name);
				}
			}
			return count;
		}

		private bool HasSound(DictationClaim dictationClaim) {
			try {
				return GetSound(dictationClaim.PathWav)!=TimeSpan.Zero;
			}
			catch(FileNotFoundException) {
				return false;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_actionLog("Dictation: a recording in the outbox could not be read: "+ex.GetType().Name);
				return true;//it may be readable later: never deleted on a doubt
			}
		}

		///<summary>The length of a recording's sound, its header made right when a crash left it open (PcmWavFile.Repair). Zero: nothing was recorded.
		///Null: it is not a file the recorder wrote, so it is left as it is and the transcription service judges it.</summary>
		internal static TimeSpan? GetSound(string pathWav) {
			TimeSpan? timeSpan=PcmWavFile.Repair(pathWav,out _);
			return timeSpan==null && new FileInfo(pathWav).Length<=PcmWavFile.HeaderBytes ? TimeSpan.Zero : timeSpan;
		}

		internal DictationClaim? TryLock(DictationUnsent dictationUnsent) {
			try {
				FileStream fileStream=new FileStream(GetPath(dictationUnsent.Id,".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,
					FileOptions.DeleteOnClose);
				return new DictationClaim(dictationUnsent,GetPath(dictationUnsent.Id,DictationFolder.Extension),fileStream);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return null;
			}
		}

		private void DeleteFiles(string id) {
			//The recording first: were the file of IDs to go first and the recording to stay, only Purge would find it.
			foreach(string extension in new[] { DictationFolder.Extension,".json" }) {
				try {
					File.Delete(GetPath(id,extension));
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					_actionLog("Dictation: a file of the outbox could not be deleted now: "+ex.GetType().Name);
					return;
				}
			}
		}

		private List<DictationUnsent> ReadAll() {
			List<DictationUnsent> listUnsent=new List<DictationUnsent>();
			foreach(string path in ListFiles("*.json")) {
				string id=Path.GetFileNameWithoutExtension(path);
				DictationUnsent? dictationUnsent=DictationFolder.IsId(id) ? ReadUnsent(path) : null;
				if(dictationUnsent!=null && dictationUnsent.Id==id) {
					listUnsent.Add(dictationUnsent);
				}
			}
			return listUnsent;
		}

		private DictationUnsent? ReadUnsent(string path) {
			try {
				byte[]? arrayBytes=ReadFile(path);
				return arrayBytes==null ? null : JsonSerializer.Deserialize<DictationUnsent>(arrayBytes,ApiJson.Options);
			}
			catch(JsonException) {
				_actionLog("Dictation: a file of the outbox could not be read as one; it is deleted after the days kept.");
				return null;
			}
		}
		#endregion Recordings

		#region Accepts not made
		///<summary>The note holding job jobNum's text was saved: noted before the API is asked, so the accept survives a crash.
		///draftKind: as SpeechClient.AcceptJob.</summary>
		public void QueueAccept(long jobNum,string draftKind="") {
			Directory.CreateDirectory(_folder);
			WriteFile(GetAcceptPath(jobNum),JsonSerializer.SerializeToUtf8Bytes(draftKind=="" ? new[] { _api } : new[] { _api,draftKind }));
		}

		///<summary>SCRIBE-4b: lines of this job are being added to the chart. Noted before they are, for whoever opens the dictation again on this Windows account: after a crash, or
		///after the rest was thrown away, its lines are not taken for new ones. Gone with the accept, and with the days kept. Throws IOException or UnauthorizedAccessException.</summary>
		public void NoteOnChart(long jobNum) {
			Directory.CreateDirectory(_folder);
			WriteFile(GetOnChartPath(jobNum),JsonSerializer.SerializeToUtf8Bytes(new[] { _api }));
		}

		///<summary>The jobs of NoteOnChart, whichever user of the program noted them.</summary>
		public HashSet<long> GetOnChart() {
			HashSet<long> hashSetJobNums=new HashSet<long>();
			foreach(string path in ListFiles(_prefixOnChart+"*.json")) {
				if(!long.TryParse(Path.GetFileNameWithoutExtension(path).Substring(_prefixOnChart.Length),NumberStyles.None,CultureInfo.InvariantCulture,out long jobNum)) {
					continue;
				}
				try {
					byte[]? arrayBytes=ReadFile(path);
					string[]? arrayParts=arrayBytes==null ? null : JsonSerializer.Deserialize<string[]>(arrayBytes);
					if(arrayParts?.Length>0 && arrayParts[0]!=_api) {
						continue;//another practice database's
					}
				}
				catch(JsonException) {
					_actionLog("Dictation: a note of what is on the chart could not be read in the outbox.");
				}
				hashSetJobNums.Add(jobNum);//also one that cannot be read: its lines then wait for a person
			}
			return hashSetJobNums;
		}

		private string GetOnChartPath(long jobNum) {
			return Path.Combine(_folder,_prefixOnChart+jobNum.ToString(CultureInfo.InvariantCulture)+".json");
		}

		///<summary>SCRIBE-7: a document's job whose text is not wanted any more, kept and sent as the accepts are.</summary>
		public void QueueDiscard(long jobNum) {
			QueueAccept(jobNum,_discard);
		}

		///<summary>SCRIBE-7: no answer came to a new document's creation, so the API may have its job, with the text in it: it is looked for by documentId
		///(SpeechClient.KeyDocumentId) and thrown away with the accepts. Throws IOException or UnauthorizedAccessException.</summary>
		public void QueueUnanswered(long documentId) {
			Directory.CreateDirectory(_folder);
			WriteFile(GetDocumentPath(documentId),JsonSerializer.SerializeToUtf8Bytes(new[] { _api,_timeProvider.GetUtcNow().ToString("O",CultureInfo.InvariantCulture) }));
		}

		///<summary>Something is left for SendAccepts.</summary>
		public bool HasToSend {
			get {
				return ReadAccepts().Count>0 || ReadUnanswered().Count>0;
			}
		}

		///<summary>Each document looked for, with when its creation got no answer.</summary>
		private Dictionary<long,DateTimeOffset> ReadUnanswered() {
			Dictionary<long,DateTimeOffset> dictUnanswered=new Dictionary<long,DateTimeOffset>();
			string prefix=_prefixDocument+_userNum.ToString(CultureInfo.InvariantCulture)+"-";
			foreach(string path in ListFiles(prefix+"*.json")) {
				if(!long.TryParse(Path.GetFileNameWithoutExtension(path).Substring(prefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out long documentId)) {
					continue;
				}
				try {
					byte[]? arrayBytes=ReadFile(path);
					string[]? arrayParts=arrayBytes==null ? null : JsonSerializer.Deserialize<string[]>(arrayBytes);
					if(arrayParts?.Length==2 && arrayParts[0]==_api
						&& DateTimeOffset.TryParse(arrayParts[1],CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out DateTimeOffset dateTimeOffset))
					{
						dictUnanswered[documentId]=dateTimeOffset;
					}
				}
				catch(JsonException) {
					_actionLog("Dictation: a document kept in the outbox could not be read.");
				}
			}
			return dictUnanswered;
		}

		///<summary>Throws away the jobs of ReadUnanswered that the API has. One it does not have is looked for again until DocumentLookedFor is over. Returns
		///how many are left.</summary>
		private int SendUnanswered(SpeechClient speechClient) {
			Dictionary<long,DateTimeOffset> dictUnanswered=ReadUnanswered();
			if(dictUnanswered.Count==0) {
				return 0;
			}
			int countLeft=dictUnanswered.Count;
			try {
				List<SpeechJob> listJobs=speechClient.ListJobs(isBackground:true);
				foreach((long documentId,DateTimeOffset dateTimeOffset) in dictUnanswered) {
					SpeechJob? speechJob=listJobs.FirstOrDefault(x => SpeechClient.GetDocumentId(x)==documentId);
					if(speechJob!=null) {
						speechClient.DiscardJob(speechJob.JobNum);
					}
					else if(_timeProvider.GetUtcNow()-dateTimeOffset<DocumentLookedFor) {
						continue;
					}
					try {
						File.Delete(GetDocumentPath(documentId));
						countLeft--;
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
						_actionLog("Dictation: a document looked for could not be taken out of the outbox: "+ex.GetType().Name);
					}
				}
			}
			catch(ApiException ex) {
				_actionLog("Document: a job whose creation got no answer is looked for again later: "+ex.ToLogLine());
			}
			return countLeft;
		}

		private string GetDocumentPath(long documentId) {
			return Path.Combine(_folder,_prefixDocument+_userNum.ToString(CultureInfo.InvariantCulture)+"-"+documentId.ToString(CultureInfo.InvariantCulture)+".json");
		}

		///<summary>This user's jobs still to accept. They are left out of My dictations: their text is in a note.</summary>
		public HashSet<long> GetAccepts() {
			return ReadAccepts().Keys.ToHashSet();
		}

		///<summary>The jobs still to accept, each with its draft's kind, "" for none.</summary>
		private Dictionary<long,string> ReadAccepts() {
			Dictionary<long,string> dictAccepts=new Dictionary<long,string>();
			string prefix=_prefixAccept+_userNum.ToString(CultureInfo.InvariantCulture)+"-";
			foreach(string path in ListFiles(prefix+"*.json")) {
				string number=Path.GetFileNameWithoutExtension(path).Substring(prefix.Length);
				if(!long.TryParse(number,NumberStyles.None,CultureInfo.InvariantCulture,out long jobNum) || jobNum<=0) {
					continue;
				}
				try {
					byte[]? arrayBytes=ReadFile(path);
					string[]? arrayParts=arrayBytes==null ? null : JsonSerializer.Deserialize<string[]>(arrayBytes);
					if(arrayParts!=null && arrayParts.Length>0 && arrayParts[0]==_api) {
						string draftKind=arrayParts.Length>1 ? arrayParts[1] : "";
						bool isKnown=draftKind==DictationDraftRequest.KindSummary || draftKind==DictationDraftRequest.KindTemplate
							|| draftKind==DocumentDraftReader.KindDocument || draftKind==_discard
							|| draftKind==DictationDraftRequest.KindAmbientNote || draftKind==DictationDraftRequest.KindTreatmentPlan
							|| draftKind==DictationDraftRequest.KindCompleteProcedure || DictationDraftRequest.IsOfOrders(draftKind);
						dictAccepts[jobNum]=isKnown ? draftKind : "";
					}
				}
				catch(JsonException) {
					_actionLog("Dictation: an accept kept in the outbox could not be read.");
				}
			}
			return dictAccepts;
		}

		///<summary>Accepts every job of GetAccepts, and throws away the documents of QueueUnanswered. Stops at the first failure and keeps the rest for the next call (each minute while the program runs, and
		///the next start). Returns how many are left. Never throws an ApiException.</summary>
		public int SendAccepts(SpeechClient speechClient) {
			Dictionary<long,string> dictAccepts=ReadAccepts();
			List<long> listJobNums=dictAccepts.Keys.OrderBy(x => x).ToList();
			for(int i=0;i<listJobNums.Count;i++) {
				try {
					if(dictAccepts[listJobNums[i]]==_discard) {
						speechClient.DiscardJob(listJobNums[i]);
					}
					else {
						speechClient.AcceptJob(listJobNums[i],dictAccepts[listJobNums[i]]);
					}
				}
				catch(ApiException ex) {
					_actionLog("Speech job "+listJobNums[i].ToString(CultureInfo.InvariantCulture)+": its accept is tried again later: "+ex.ToLogLine());
					return listJobNums.Count-i+ReadUnanswered().Count;
				}
				try {
					File.Delete(GetOnChartPath(listJobNums[i]));//no error when there is none
					File.Delete(GetAcceptPath(listJobNums[i]));
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					_actionLog("Dictation: an accept made could not be taken out of the outbox: "+ex.GetType().Name);//made again next time, harmlessly
				}
			}
			return SendUnanswered(speechClient);
		}

		private string GetAcceptPath(long jobNum) {
			return Path.Combine(_folder,_prefixAccept+_userNum.ToString(CultureInfo.InvariantCulture)+"-"+jobNum.ToString(CultureInfo.InvariantCulture)+".json");
		}
		#endregion Accepts not made

		internal string GetPath(string id,string extension) {
			return Path.Combine(_folder,id+extension);
		}

		private List<string> ListFiles(string pattern) {
			try {
				return Directory.Exists(_folder) ? Directory.GetFiles(_folder,pattern).ToList() : new List<string>();
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_actionLog("Dictation: the outbox could not be listed: "+ex.GetType().Name);
				return new List<string>();
			}
		}

		///<summary>Null when it is gone, too large, or cannot be read now.</summary>
		private byte[]? ReadFile(string path) {
			try {
				return new FileInfo(path).Length>_maxFileBytes ? null : File.ReadAllBytes(path);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return null;
			}
		}

		///<summary>Written whole or not at all: a crash never leaves half a file.</summary>
		private static void WriteFile(string path,byte[] arrayBytes,bool isFlushed=false) {
			string pathNew=path+".new";
			using(FileStream fileStream=new FileStream(pathNew,FileMode.Create,FileAccess.Write,FileShare.Read)) {
				fileStream.Write(arrayBytes);
				fileStream.Flush(isFlushed);
			}
			File.Move(pathNew,path,overwrite:true);
		}
	}

	///<summary>What sending a recording came to: the job, or why there is none, in staff words.</summary>
	public sealed class DictationSendResult {
		public SpeechJob? Job { get; private set; }
		public string Problem { get; private set; }="";
		///<summary>False when Retry cannot help (the recording is gone from this computer).</summary>
		public bool CanRetry { get; private set; }
		///<summary>Nothing was sent yet: the disk filled up as the recording was stopped, so staff say whether its beginning is sent.</summary>
		public bool IsCutShort { get; private set; }

		public static DictationSendResult Of(SpeechJob speechJob) {
			return new DictationSendResult { Job=speechJob };
		}

		public static DictationSendResult Failed(string problem,bool canRetry) {
			return new DictationSendResult { Problem=problem,CanRetry=canRetry };
		}

		public static DictationSendResult CutShort() {
			return new DictationSendResult { Problem=DictationTexts.CutShort,CanRetry=true,IsCutShort=true };
		}
	}

	///<summary>Section 3's steps from a closed recording to its job. A recorded visit (SCRIBE-8, VisitSender) does the copy, the place and the refusals its
	///own way.</summary>
	public class DictationSender {
		private readonly DictationOutbox _dictationOutbox;
		private readonly DictationFolder _dictationFolder;
		private readonly SpeechClient _speechClient;
		private readonly bool _hasSpeakingProvider;
		private readonly Action<string> _actionLog;
		///<summary>The kind of the jobs made: KindTemplate while the practice has drafts on with an API that fills no template from a Note.</summary>
		public string JobKind { get; set; }=SpeechClient.KindNote;

		public DictationSender(DictationOutbox dictationOutbox,DictationFolder dictationFolder,SpeechClient speechClient,bool hasSpeakingProvider,
			Action<string>? actionLog=null)
		{
			_dictationOutbox=dictationOutbox;
			_dictationFolder=dictationFolder;
			_speechClient=speechClient;
			_hasSpeakingProvider=hasSpeakingProvider;
			_actionLog=actionLog??ApiLog.Write;
		}

		///<summary>Does the steps that are left, then deletes the recording here. On a failure everything is kept for the next call. prompt: SpeechPrompt's.
		///Never throws for the disk, the folder or the API.</summary>
		public DictationSendResult Send(DictationClaim dictationClaim,string prompt) {
			return Send(dictationClaim,prompt,isAgain:false);
		}

		private DictationSendResult Send(DictationClaim dictationClaim,string prompt,bool isAgain) {
			DictationUnsent dictationUnsent=dictationClaim.Unsent;
			try {
				SpeechJob? speechJob=null;
				if(dictationUnsent.GetStep()==DictationStep.Copied) {
					speechJob=Create(dictationUnsent,prompt);
				}
				if(speechJob==null) {
					DictationSendResult? dictationSendResult=Copy(dictationClaim);
					if(dictationSendResult!=null) {
						return dictationSendResult;
					}
					speechJob=Create(dictationUnsent,prompt);
				}
				if(speechJob==null) {
					//The API says the new name is taken by a job this user cannot see: random names do not meet, so something is wrong.
					return Fail(dictationUnsent,"name taken twice","The recording could not be sent. "+DictationTexts.KeptHere);
				}
				dictationUnsent.JobNum=speechJob.JobNum;
				try {
					_dictationOutbox.SaveStep(dictationUnsent,DictationStep.Sent);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					//The job exists, so this is no failure to retry: were the files to stay, the next start finds the job by its recording's name.
					_actionLog("Dictation "+dictationUnsent.Id+": sent, but not noted here: "+ex.GetType().Name);
				}
				_dictationOutbox.Delete(dictationClaim);
				return DictationSendResult.Of(speechJob);
			}
			catch(ApiException ex) {
				if(ApiSession.IsTimedOutException(ex) && !isAgain) {
					//The session was idle past its time-out during a long recording, which only a call finds out. Whoever pressed Stop uses the program: the
					//next call opens a session for the same sign-in.
					return Send(dictationClaim,prompt,isAgain:true);
				}
				if(GetRefusal(dictationUnsent,ex) is DictationSendResult dictationSendResultRefused) {
					return dictationSendResultRefused;
				}
				if(ex.FieldErrors.Any(x => x.Field=="ProvNum")) {
					return Fail(dictationUnsent,ex.ToLogLine(),DictationTexts.ProviderRefused);
				}
				return Fail(dictationUnsent,ex.ToLogLine(),"The recording could not be sent: "+ex.Message+" "+DictationTexts.KeptHere);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return Fail(dictationUnsent,ex.GetType().Name,"The recording could not be read on this computer. Press Retry.");
			}
		}

		private DictationSendResult Fail(DictationUnsent dictationUnsent,string reason,string problem) {
			_actionLog("Dictation "+dictationUnsent.Id+" is not sent (after "+dictationUnsent.Step+"): "+reason);
			return DictationSendResult.Failed(problem,true);
		}

		///<summary>What a refusal means for a recording that is no dictation; null: as for a dictation.</summary>
		private protected virtual DictationSendResult? GetRefusal(DictationUnsent dictationUnsent,ApiException apiException) {
			return null;
		}

		///<summary>The practice's, for the day the job of a dictation that becomes lines says it was recorded.</summary>
		public TimeZoneInfo TimeZoneRecorded { get; set; }=TimeZoneInfo.Local;

		///<summary>With when it was recorded, for one that becomes lines: treatment is entered with that day, also when it was sent on another.</summary>
		private protected virtual SpeechPlace GetPlace(DictationUnsent dictationUnsent) {
			DictationTarget dictationTarget=dictationUnsent.GetTarget();
			SpeechPlace speechPlace=dictationTarget.ToPlace();
			if(DictationListKinds.IsForList(dictationTarget.Kind)) {
				Dictionary<string,long> dictKeys=new Dictionary<string,long> { { VisitRecorded.Key,VisitRecorded.ToKey(TimeZoneInfo.ConvertTime(dictationUnsent.DateTimeCreated,TimeZoneRecorded).DateTime) } };
				if(dictationTarget.ProcNum>0) {
					dictKeys[DictationTarget.KeyProcNum]=dictationTarget.ProcNum;
				}
				speechPlace.Keys=JsonSerializer.SerializeToElement(dictKeys);
			}
			return speechPlace;
		}

		///<summary>Copies the recording to the dictation folder under a new name: null when it is there whole, else why not.</summary>
		private protected virtual DictationSendResult? Copy(DictationClaim dictationClaim) {
			DictationUnsent dictationUnsent=dictationClaim.Unsent;
			if(!File.Exists(dictationClaim.PathWav)) {
				return DictationSendResult.Failed(DictationTexts.LocalGone,false);
			}
			TimeSpan? timeSpanSound=DictationOutbox.GetSound(dictationClaim.PathWav);
			if(timeSpanSound==TimeSpan.Zero) {
				return DictationSendResult.Failed(DictationTexts.NothingRecorded,false);
			}
			if(timeSpanSound!=null) {
				dictationUnsent.Seconds=timeSpanSound.Value.TotalSeconds;
			}
			if(dictationUnsent.GetStep()==DictationStep.Copying && DictationFolder.IsName(dictationUnsent.AudioFileName)) {
				_dictationFolder.TryDelete(dictationUnsent.AudioFileName);//half a copy, which no job names
			}
			dictationUnsent.AudioFileName=DictationFolder.MakeName();
			dictationUnsent.AudioSha256="";
			dictationUnsent.IdempotencyKey=Guid.NewGuid().ToString("N");
			_dictationOutbox.SaveStep(dictationUnsent,DictationStep.Copying);
			try {
				dictationUnsent.AudioSha256=_dictationFolder.Put(dictationClaim.PathWav,dictationUnsent.AudioFileName);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_actionLog("Dictation "+dictationUnsent.Id+": the copy to the dictation folder failed: "+ex.GetType().Name);
				return DictationSendResult.Failed(DictationTexts.FolderNotReached+" "+DictationTexts.KeptHere,true);
			}
			_dictationOutbox.SaveStep(dictationUnsent,DictationStep.Copied);
			return null;
		}

		///<summary>Creates the job, or finds the one an earlier attempt created whose answer was lost. Null: the name is taken and no job of this user has
		///it, so the recording is copied again under another.</summary>
		private SpeechJob? Create(DictationUnsent dictationUnsent,string prompt) {
			SpeechJobCreate speechJobCreate=new SpeechJobCreate {
				Kind=JobKind,
				PatNum=dictationUnsent.PatNum,
				AptNum=dictationUnsent.AptNum>0 ? dictationUnsent.AptNum : (long?)null,
				ProvNum=_hasSpeakingProvider && dictationUnsent.ProvNum>0 ? dictationUnsent.ProvNum : (long?)null,
				Place=GetPlace(dictationUnsent),
				AudioFileName=dictationUnsent.AudioFileName,
				AudioSha256=dictationUnsent.AudioSha256,
				AudioSeconds=Math.Round((decimal)dictationUnsent.Seconds,1),
				Prompt=prompt=="" ? null : prompt,
			};
			try {
				return _speechClient.CreateJob(speechJobCreate,dictationUnsent.IdempotencyKey);
			}
			catch(ApiException ex) when(ex.Code==SpeechClient.CodeAudioNameTaken || ex.Code==SpeechClient.CodeIdempotencyMismatch) {
				_actionLog("Dictation "+dictationUnsent.Id+": an earlier attempt reached the API; looking for its job ("+ex.ToLogLine()+")");
				string[] arrayStates={ SpeechJobStates.Waiting,SpeechJobStates.Transcribing,SpeechJobStates.Ready,SpeechJobStates.Failed,SpeechJobStates.Accepted,
					SpeechJobStates.Discarded,SpeechJobStates.Expired };
				SpeechJob? speechJob=_speechClient.ListJobs(arrayStates).FirstOrDefault(x => x.AudioFileName==dictationUnsent.AudioFileName);
				if(speechJob==null && ex.Code==SpeechClient.CodeIdempotencyMismatch) {
					//The key was used and answered with a refusal: asked again with a new one.
					dictationUnsent.IdempotencyKey=Guid.NewGuid().ToString("N");
					_dictationOutbox.Save(dictationUnsent);
					speechJob=_speechClient.CreateJob(speechJobCreate,dictationUnsent.IdempotencyKey);
				}
				return speechJob;
			}
			catch(ApiException ex) when(ex.Status>=400 && ex.Status<500 && !ex.IsRecordBusy) {
				//Refused: the next attempt may send another provider, which the same key would not take.
				dictationUnsent.IdempotencyKey=Guid.NewGuid().ToString("N");
				_dictationOutbox.Save(dictationUnsent);
				throw;
			}
		}

		///<summary>Throws a recording never sent away: here, and its copy in the dictation folder. A copy whose job may exist (Copied) is thrown away as
		///that job. Throws ApiException when the API could not be asked; everything is kept then.</summary>
		public void ThrowAway(DictationClaim dictationClaim) {
			DictationUnsent dictationUnsent=dictationClaim.Unsent;
			if(dictationUnsent.GetStep()==DictationStep.Copied) {
				SpeechJob? speechJob=_speechClient.ListJobs().FirstOrDefault(x => x.AudioFileName==dictationUnsent.AudioFileName);
				if(speechJob!=null) {
					_speechClient.DiscardJob(speechJob.JobNum);
					_dictationOutbox.Delete(dictationClaim);
					return;//the service deletes the job's recording
				}
			}
			if(DictationFolder.IsName(dictationUnsent.AudioFileName)) {
				_dictationFolder.TryDelete(dictationUnsent.AudioFileName);
			}
			_dictationOutbox.Delete(dictationClaim);
		}
	}
}
