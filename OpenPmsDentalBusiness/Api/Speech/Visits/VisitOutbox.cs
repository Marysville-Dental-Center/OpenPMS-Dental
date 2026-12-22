// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3): recorded visits not sent yet, in a folder of their own beside dictation's outbox (whose
// files, steps and days they share, DictationOutbox): so no list of dictations offers one, also not that of an earlier version of the program. The file of
// IDs says whether "Did everyone agree?" was answered Yes. It is written, with no answer, before the microphone opens, so whatever ends the program before
// the Yes was noted leaves a recording that is deleted at the next start and never offered. Tidy does that, whoever is signed in, and also finishes what
// could not be deleted at once; the program calls it at each sign-in and each minute. A job made
// of a recording that nobody wants any more is thrown away by it too, until the API took that. In doubt a recording nobody is known to have agreed to is deleted; only
// a file of IDs that cannot be read just now is left for the next time.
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
	///<summary>The recorded visits of one user of the program on this computer that are not sent.</summary>
	public sealed class VisitOutbox {
		///<summary>DictationUnsent.Kind of a visit.</summary>
		public const string Kind="Visit";
		private readonly string _folder;
		private readonly string _api;
		private readonly long _userNum;
		private readonly Action<string> _actionLog;
		///<summary>The files and their steps, for DictationSender.</summary>
		internal DictationOutbox Files { get; }
		public string Folder {
			get {
				return _folder;
			}
		}

		///<summary>As DictationOutbox's; folder: GetDefaultFolder in the program.</summary>
		public VisitOutbox(string folder,string api,long userNum,TimeProvider timeProvider,Action<string>? actionLog=null) {
			_folder=folder;
			_api=api;
			_userNum=userNum;
			_actionLog=actionLog??ApiLog.Write;
			Files=new DictationOutbox(folder,api,userNum,timeProvider,_actionLog);
		}

		///<summary>%LOCALAPPDATA%\OpenPMS-Dental\Visits: in the Windows user's own profile, which no other user's account may read.</summary>
		public static string GetDefaultFolder() {
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,"Visits");
		}

		///<summary>The bytes free where recordings are written, -1 when that cannot be asked (a profile on the network).</summary>
		public static long GetBytesFree(string folder) {
			try {
				return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))??"").AvailableFreeSpace;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) {
				return -1;
			}
		}

		///<summary>A new recording, that nobody has agreed to yet. Throws IOException or UnauthorizedAccessException.</summary>
		public DictationClaim Begin(long patNum,long aptNum,long provNum) {
			DictationClaim dictationClaim=Files.Begin(new DictationTarget(DictationPlaceKind.Unknown,patNum,0,aptNum),provNum);
			try {
				dictationClaim.Unsent.Kind=Kind;
				dictationClaim.Unsent.IsAgreed=false;
				Files.Save(dictationClaim.Unsent);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Files.Delete(dictationClaim);
				throw;
			}
			return dictationClaim;
		}

		///<summary>Notes how far a recording is, and whether everyone agreed. Throws IOException or UnauthorizedAccessException.</summary>
		public void Save(DictationUnsent dictationUnsent) {
			Files.Save(dictationUnsent);
		}

		///<summary>This user's recordings that everyone agreed to and that were never sent, the oldest first: offered at the next start.</summary>
		public List<DictationUnsent> GetUnsent() {
			return Files.GetUnsent().Where(x => x.IsAgreed==true && x.Kind==Kind).ToList();
		}

		///<summary>Holds a recording of GetUnsent to send it or throw it away; null when it is gone, held by another window, or not agreed to.</summary>
		public DictationClaim? TryClaim(string id) {
			DictationClaim? dictationClaim=Files.TryClaim(id);
			if(dictationClaim!=null && dictationClaim.Unsent.IsAgreed!=true) {
				dictationClaim.Dispose();
				return null;
			}
			return dictationClaim;
		}

		///<summary>Deletes what is older than daysKept, as dictation's outbox does. Returns how many files.</summary>
		public int Purge(int daysKept) {
			return Files.Purge(daysKept);
		}

		///<summary>Deletes a recording everywhere: here, its copy in the dictation folder, and the job it may have become. It is first noted as one nobody
		///agreed to, so that what cannot be deleted now is never offered or sent, and is deleted by Tidy. False while something is left. Never throws for
		///the disk, the folder or the API. dictationFolder and speechClient: null when they are not there now.</summary>
		public bool Erase(DictationClaim dictationClaim,DictationFolder? dictationFolder,SpeechClient? speechClient) {
			DictationUnsent dictationUnsent=dictationClaim.Unsent;
			NoteToDelete(dictationUnsent);
			bool isAllDeleted=TryDelete(dictationUnsent.Id,DictationFolder.Extension);//first: it is what must not stay
			if(DictationFolder.IsName(dictationUnsent.AudioFileName)) {
				isAllDeleted&=EraseCopy(dictationUnsent,dictationFolder,speechClient);
			}
			isAllDeleted=isAllDeleted && TryDelete(dictationUnsent.Id,".json");
			dictationClaim.Dispose();
			return isAllDeleted;
		}

		///<summary>From here on the recording is one nobody agreed to: whatever ends the program next, it is deleted and never offered or sent.</summary>
		public void NoteToDelete(DictationUnsent dictationUnsent) {
			if(dictationUnsent.IsAgreed==false) {
				return;//so it says already
			}
			dictationUnsent.IsAgreed=false;
			try {
				Files.Save(dictationUnsent);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_actionLog("Visit recording "+dictationUnsent.Id+": could not be noted as one to delete: "+ex.GetType().Name);
			}
		}

		private bool EraseCopy(DictationUnsent dictationUnsent,DictationFolder? dictationFolder,SpeechClient? speechClient) {
			if(dictationUnsent.Api!=_api) {
				return false;//another practice's folder and API: Purge's, unless its own sign-in comes first
			}
			if(dictationUnsent.GetStep()==DictationStep.Sent && dictationUnsent.JobNum>0) {//staff threw it away while it became a job
				return speechClient!=null && dictationUnsent.UserNum==_userNum && DiscardJob(dictationUnsent.JobNum,speechClient);
			}
			if(dictationUnsent.GetStep()==DictationStep.Copied) {//a job may exist
				if(speechClient==null || dictationUnsent.UserNum!=_userNum) {
					return false;
				}
				try {
					SpeechJob? speechJob=speechClient.ListJobs().FirstOrDefault(x => x.AudioFileName==dictationUnsent.AudioFileName);
					if(speechJob!=null) {
						speechClient.DiscardJob(speechJob.JobNum);
						return true;//the service deletes the job's recording
					}
				}
				catch(ApiException ex) {
					_actionLog("Visit recording "+dictationUnsent.Id+": the job it may have become could not be thrown away yet: "+ex.ToLogLine());
					return false;
				}
			}
			return dictationFolder!=null && dictationFolder.TryDelete(dictationUnsent.AudioFileName);
		}

		///<summary>Throws away the job a recording became that nobody wants any more, with the recording the API has. It is noted here first, so what the API does
		///not take now is asked again by Tidy, also after the next start. False when the API did not take it yet. Never throws for the disk or the API.</summary>
		public bool DiscardJob(long jobNum,SpeechClient speechClient) {
			try {
				Files.QueueDiscard(jobNum);
				return Files.SendAccepts(speechClient)==0;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_actionLog("Speech job "+jobNum.ToString(CultureInfo.InvariantCulture)+": that it is to be thrown away could not be noted here: "+ex.GetType().Name);
			}
			try {
				speechClient.DiscardJob(jobNum);
				return true;
			}
			catch(ApiException ex) {//it stays in the user's dictations, to throw away there
				_actionLog("Speech job "+jobNum.ToString(CultureInfo.InvariantCulture)+" could not be thrown away: "+ex.ToLogLine());
				return false;
			}
		}

		///<summary>The jobs still to throw away: left out of the list of dictations.</summary>
		public HashSet<long> GetDiscards() {
			return Files.GetAccepts();
		}

		///<summary>Deletes every recording on this Windows account that nobody is known to have agreed to and no window holds, whoever's it is, and throws away
		///this user's jobs that DiscardJob could not. Returns how many are left.</summary>
		public int Tidy(DictationFolder? dictationFolder,SpeechClient? speechClient) {
			int countLeft=speechClient==null ? GetDiscards().Count : Files.SendAccepts(speechClient);
			foreach(string id in ListIds()) {
				DictationClaim? dictationClaim=Files.TryLock(new DictationUnsent { Id=id,IsAgreed=false });
				if(dictationClaim==null) {
					continue;//being recorded or sent
				}
				using(dictationClaim) {
					DictationUnsent? dictationUnsent;
					try {
						dictationUnsent=ReadIds(id);
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
						countLeft++;//held by another program for a moment: whether everyone agreed is known the next time
						continue;
					}
					if(dictationUnsent?.IsAgreed==true) {
						continue;
					}
					if(!Erase(new DictationClaim(dictationUnsent??dictationClaim.Unsent,dictationClaim.PathWav,null),dictationFolder,speechClient)) {
						countLeft++;
					}
				}
			}
			return countLeft;
		}

		///<summary>The file of IDs of a recording; null when there is none or it cannot be one.</summary>
		private DictationUnsent? ReadIds(string id) {
			try {
				DictationUnsent? dictationUnsent=JsonSerializer.Deserialize<DictationUnsent>(File.ReadAllBytes(Files.GetPath(id,".json")),ApiJson.Options);
				return dictationUnsent?.Id==id ? dictationUnsent : null;
			}
			catch(FileNotFoundException) {
				return null;
			}
			catch(JsonException) {
				return null;
			}
		}

		private List<string> ListIds() {
			try {
				return !Directory.Exists(_folder) ? new List<string>() : Directory.GetFiles(_folder)
					.Where(x => Path.GetExtension(x)==".json" || Path.GetExtension(x)==DictationFolder.Extension)
					.Select(x => Path.GetFileNameWithoutExtension(x)).Where(DictationFolder.IsId).Distinct().ToList();
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_actionLog("Recorded visits: the recordings on this computer could not be listed: "+ex.GetType().Name);
				return new List<string>();
			}
		}

		private bool TryDelete(string id,string extension) {
			try {
				File.Delete(Files.GetPath(id,extension));
				return true;
			}
			catch(DirectoryNotFoundException) {
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_actionLog("Visit recording "+id+": a file could not be deleted now: "+ex.GetType().Name);
				return false;
			}
		}
	}
}
