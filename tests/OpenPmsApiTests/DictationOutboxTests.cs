// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 2 and 3): what a crash leaves at each step of section 3 and what the next start does with it,
// never losing a recording and never sending one twice; the accepts not made; whose recordings are offered; the days kept; and the dictation folder:
// the names, the UNC path, the copy, and a hostile file or a wrong hash at playback. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationOutboxTests {
		private static readonly DictationTarget _target=new DictationTarget(DictationPlaceKind.GroupNote,DictationRig.PatNum,DictationRig.ProcNum);

		///<summary>A recording in the outbox as a crash at dictationStep left it: nothing holds it any more.</summary>
		private static DictationUnsent Leave(DictationRig rig,DictationStep dictationStep,Action<DictationClaim>? actionMore=null,bool isFinished=true) {
			DictationOutbox dictationOutbox=rig.MakeOutbox();
			using DictationClaim dictationClaim=dictationOutbox.Begin(_target,0);
			File.WriteAllBytes(dictationClaim.PathWav,FakeDictationRecorder.MakeWav(3,isFinished));
			dictationClaim.Unsent.Seconds=dictationStep==DictationStep.Recording ? 0 : 3;
			actionMore?.Invoke(dictationClaim);
			dictationOutbox.SaveStep(dictationClaim.Unsent,dictationStep);
			return dictationClaim.Unsent;
		}

		private static DictationSendResult Send(DictationRig rig,string id) {
			DictationOutbox dictationOutbox=rig.MakeOutbox();
			using DictationClaim dictationClaim=dictationOutbox.TryClaim(id)!;
			return new DictationSender(dictationOutbox,rig.MakeFolder(),rig.Client,true,rig.ListLog.Add).Send(dictationClaim,"Crown.");
		}

		#region A crash at each step
		[TestMethod]
		public void CrashWhileRecording_TheLengthsAreSet_AndItIsSent() {
			using DictationRig rig=new DictationRig();
			DictationUnsent dictationUnsent=Leave(rig,DictationStep.Recording,isFinished:false);
			Assert.AreEqual(dictationUnsent.Id,rig.MakeOutbox().GetUnsent().Single().Id);
			DictationSendResult dictationSendResult=Send(rig,dictationUnsent.Id);
			Assert.AreEqual("",dictationSendResult.Problem);
			Assert.AreEqual(3m,dictationSendResult.Job!.AudioSeconds);
			CollectionAssert.AreEqual(FakeDictationRecorder.MakeWav(3),File.ReadAllBytes(rig.GetShareFiles().Single()),"A whole WAV file.");
			//The microphone never gave anything: nothing is offered, and nothing is left.
			Leave(rig,DictationStep.Recording,x => File.WriteAllBytes(x.PathWav,FakeDictationRecorder.MakeWav(0,isFinished:false)));
			Leave(rig,DictationStep.Recording,x => File.Delete(x.PathWav));
			Assert.AreEqual(0,rig.MakeOutbox().GetUnsent().Count);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
		}

		[TestMethod]
		public void CrashWhileCopying_TheHalfCopyIsReplaced() {
			using DictationRig rig=new DictationRig();
			DictationUnsent dictationUnsent=Leave(rig,DictationStep.Copying,x => {
				x.Unsent.AudioFileName=DictationFolder.MakeName();
				File.WriteAllBytes(Path.Combine(rig.FolderShare,x.Unsent.AudioFileName),new byte[1000]);
			});
			DictationSendResult dictationSendResult=Send(rig,dictationUnsent.Id);
			Assert.AreNotEqual(dictationUnsent.AudioFileName,dictationSendResult.Job!.AudioFileName);
			Assert.AreEqual(dictationSendResult.Job.AudioFileName,Path.GetFileName(rig.GetShareFiles().Single()));
		}

		[TestMethod]
		public void CrashOnceCopied_ItIsNotCopiedAgain() {
			using DictationRig rig=new DictationRig();
			DictationUnsent dictationUnsent=Leave(rig,DictationStep.Copied,x => Copy(rig,x));
			Assert.AreEqual(dictationUnsent.AudioFileName,Send(rig,dictationUnsent.Id).Job!.AudioFileName);
			Assert.AreEqual(1,rig.GetShareFiles().Length);
		}

		[TestMethod]
		public void CrashOnceTheJobExists_ItsJobIsFound_NeverASecond() {
			using DictationRig rig=new DictationRig();
			//The API made the job; the program crashed, or the answer was lost, before it was noted here. The prompt is another after the restart.
			DictationUnsent dictationUnsent=Leave(rig,DictationStep.Copied,x => {
				Copy(rig,x);
				rig.Client.CreateJob(new SpeechJobCreate { Kind="Note",PatNum=DictationRig.PatNum,Place=_target.ToPlace(),AudioFileName=x.Unsent.AudioFileName,
					AudioSha256=x.Unsent.AudioSha256,AudioSeconds=3,Prompt="Another." },x.Unsent.IdempotencyKey);
			});
			long jobNum=rig.Fake.ListJobs.Single().JobNum;
			rig.Fake.Transcribe(jobNum,"Example.");
			Assert.AreEqual(jobNum,Send(rig,dictationUnsent.Id).Job!.JobNum);
			Assert.AreEqual(1,rig.Fake.ListJobs.Count);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
			//Another key, as after a refusal: the name is taken, and the job is found by it, also when it is closed already.
			dictationUnsent=Leave(rig,DictationStep.Copied,x => {
				x.Unsent.AudioFileName=rig.Fake.Get(jobNum).AudioFileName!;
				x.Unsent.AudioSha256=rig.Fake.Get(jobNum).AudioSha256!;
				x.Unsent.IdempotencyKey="another";
			});
			rig.Fake.SetState(jobNum,"Discarded");
			Assert.AreEqual(jobNum,Send(rig,dictationUnsent.Id).Job!.JobNum);
			Assert.AreEqual(1,rig.Fake.ListJobs.Count);
		}

		[TestMethod]
		public void CrashOnceSent_ItIsTidiedAway() {
			using DictationRig rig=new DictationRig();
			Leave(rig,DictationStep.Sent);
			Assert.AreEqual(0,rig.MakeOutbox().GetUnsent().Count);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
		}

		[TestMethod]
		public void AnswersLost_OneJob() {
			using DictationRig rig=new DictationRig();
			rig.Fake.CountCreateAnswersLost=2;//the request and the transport's own retry
			DictationUnsent dictationUnsent=Leave(rig,DictationStep.Recorded);
			DictationSendResult dictationSendResult=Send(rig,dictationUnsent.Id);
			Assert.IsNull(dictationSendResult.Job);
			Assert.IsTrue(dictationSendResult.CanRetry);
			Assert.AreEqual(1,rig.MakeOutbox().GetUnsent().Count);
			Assert.IsNotNull(Send(rig,dictationUnsent.Id).Job);
			Assert.AreEqual(1,rig.Fake.ListJobs.Count);
			Assert.AreEqual(1,rig.GetShareFiles().Length);
		}

		[TestMethod]
		public void ThrownAway_WithItsCopy_OrAsTheJobItBecame() {
			using DictationRig rig=new DictationRig();
			DictationOutbox dictationOutbox=rig.MakeOutbox();
			DictationSender dictationSender=new DictationSender(dictationOutbox,rig.MakeFolder(),rig.Client,true,rig.ListLog.Add);
			dictationSender.ThrowAway(dictationOutbox.TryClaim(Leave(rig,DictationStep.Copied,x => Copy(rig,x)).Id)!);
			Assert.AreEqual(0,rig.GetShareFiles().Length);
			SpeechJob speechJob=rig.Fake.Add(DictationRig.UserNum,"Ready",x => x.AudioFileName=DictationFolder.MakeName());
			DictationUnsent dictationUnsent=Leave(rig,DictationStep.Copied,x => x.Unsent.AudioFileName=speechJob.AudioFileName!);
			rig.Fake.HashSetDown.Add("list");
			using(DictationClaim dictationClaim=dictationOutbox.TryClaim(dictationUnsent.Id)!) {
				Assert.ThrowsExactly<ApiException>(() => dictationSender.ThrowAway(dictationClaim));
			}
			Assert.AreEqual(1,dictationOutbox.GetUnsent().Count,"Kept: whether a job has it is not known.");
			rig.Fake.HashSetDown.Clear();
			dictationSender.ThrowAway(dictationOutbox.TryClaim(dictationUnsent.Id)!);
			Assert.AreEqual("Discarded",speechJob.State);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
		}

		private static void Copy(DictationRig rig,DictationClaim dictationClaim) {
			dictationClaim.Unsent.AudioFileName=DictationFolder.MakeName();
			dictationClaim.Unsent.AudioSha256=rig.MakeFolder().Put(dictationClaim.PathWav,dictationClaim.Unsent.AudioFileName);
			dictationClaim.Unsent.IdempotencyKey="key-1";
		}
		#endregion A crash at each step

		#region Whose, and how long
		[TestMethod]
		public void OfferedToTheSameUserAndApiOnly_AndNotWhileHeld() {
			using DictationRig rig=new DictationRig();
			DictationUnsent dictationUnsent=Leave(rig,DictationStep.Recorded);
			Assert.AreEqual(0,rig.MakeOutbox(userNum:8).GetUnsent().Count);
			Assert.IsNull(rig.MakeOutbox(userNum:8).TryClaim(dictationUnsent.Id));
			Assert.AreEqual(0,rig.MakeOutbox(api:"other.example.com").GetUnsent().Count,"Another practice's API never gets it.");
			Assert.IsNull(rig.MakeOutbox().TryClaim("..\\"+dictationUnsent.Id));
			using(DictationClaim? dictationClaim=rig.MakeOutbox().TryClaim(dictationUnsent.Id)) {
				Assert.IsNotNull(dictationClaim);
				Assert.IsNull(rig.MakeOutbox().TryClaim(dictationUnsent.Id));
				Assert.AreEqual(0,rig.MakeOutbox().GetUnsent().Count);
			}
			Assert.AreEqual(1,rig.MakeOutbox().GetUnsent().Count);
			File.WriteAllText(Path.Combine(rig.FolderOutbox,DictationFolder.MakeId()+".json"),"{ not json");
			Assert.AreEqual(1,rig.MakeOutbox().GetUnsent().Count,"A file that cannot be read is passed over.");
		}

		[TestMethod]
		public void Purge_AfterTheDaysKept_ButNotWhatAWindowHolds() {
			using DictationRig rig=new DictationRig();
			DictationUnsent dictationUnsentHeld=Leave(rig,DictationStep.Recorded);
			Leave(rig,DictationStep.Recorded);
			rig.MakeOutbox(userNum:8).QueueAccept(5);
			using DictationClaim? dictationClaim=rig.MakeOutbox().TryClaim(dictationUnsentHeld.Id);
			rig.Clock.Advance(TimeSpan.FromDays(6));
			Assert.AreEqual(0,rig.MakeOutbox().Purge(7));
			rig.Clock.Advance(TimeSpan.FromDays(2));
			Assert.AreEqual(3,rig.MakeOutbox().Purge(7));
			Assert.IsTrue(File.Exists(dictationClaim!.PathWav));
		}
		#endregion Whose, and how long

		#region Accepts
		[TestMethod]
		public void Accept_TriedAgain_UntilTheApiTookIt() {
			using DictationRig rig=new DictationRig();
			long jobNumA=rig.Fake.Add(DictationRig.UserNum,"Ready").JobNum;
			long jobNumB=rig.Fake.Add(DictationRig.UserNum,"Ready").JobNum;
			rig.MakeOutbox().QueueAccept(jobNumA);
			rig.MakeOutbox().QueueAccept(jobNumB);
			rig.MakeOutbox(userNum:8).QueueAccept(jobNumB);
			rig.MakeOutbox(api:"other.example.com").QueueAccept(999);
			rig.Fake.HashSetDown.Add("accept");
			Assert.AreEqual(2,rig.MakeOutbox().SendAccepts(rig.Client));
			CollectionAssert.AreEquivalent(new[] { jobNumA,jobNumB },rig.MakeOutbox().GetAccepts().ToArray());
			rig.Fake.HashSetDown.Clear();
			//The next start, by the same user: a job already closed elsewhere counts as done.
			rig.Fake.SetState(jobNumB,"Expired");
			Assert.AreEqual(0,rig.MakeOutbox().SendAccepts(rig.Client));
			Assert.AreEqual("Accepted",rig.Fake.Get(jobNumA).State);
			Assert.AreEqual(0,rig.MakeOutbox().GetAccepts().Count);
			Assert.AreEqual(1,rig.MakeOutbox(userNum:8).GetAccepts().Count);
		}

		[TestMethod]
		public void NoteSaved_AcceptsWhatIsStillInIt() {
			DictationNoteInserts dictationNoteInserts=new DictationNoteInserts();
			dictationNoteInserts.Add(1," Crown prep on number three.","Patient arrived.");
			dictationNoteInserts.Add(2," Shade A2 taken today.","Patient arrived. Crown prep on number three.");
			CollectionAssert.AreEqual(new long[] { 1 },dictationNoteInserts.TakeAccepted("Patient arrived. Crown prep on tooth three."),
				"Corrected in the note, and the second taken out again.");
			Assert.AreEqual(0,dictationNoteInserts.Count);
			dictationNoteInserts.Add(1,"Crown prep.","Crown prep.");
			CollectionAssert.AreEqual(new long[] { },dictationNoteInserts.TakeAccepted("Crown prep."),"Undone: the same words were there before.");
			dictationNoteInserts.Add(1,"Crown prep.","");
			dictationNoteInserts.Clear();
			Assert.AreEqual(0,dictationNoteInserts.TakeAccepted("Crown prep.").Count,"Closed without saving.");
		}
		#endregion Accepts

		#region The dictation folder
		[TestMethod]
		public void Folder_OnlyASharedOne() {
			Assert.AreEqual(@"\\server\share\dictation",DictationFolder.TryParse(@" \\server\share\dictation\ ",out string problem)!.Path);
			Assert.AreEqual("",problem);
			foreach(string path in new[] { "",@"C:\Dictation",@"Z:\Dictation",@"\\server",@"\\server\",@"\\?\C:\Dictation",@"\\.\pipe\x",@"\\server\share\..\other",
				@"\\server@SSL\share",@"//server/share",@"\\server\share\a|b",@"\\server\\share",@"\\server\share\a ","\\\\server\\share\\a\nb",
				@"\\server\"+new string('a',260) })
			{
				Assert.IsNull(DictationFolder.TryParse(path+(path.EndsWith(" ",StringComparison.Ordinal) ? @"\b" : ""),out problem),path);
				Assert.AreNotEqual("",problem,path);
			}
		}

		[TestMethod]
		public void Names_AreRandom_AndNothingElseIsOpened() {
			HashSet<string> hashSetNames=new HashSet<string>(Enumerable.Range(0,1000).Select(x => DictationFolder.MakeName()));
			Assert.AreEqual(1000,hashSetNames.Count);
			Assert.IsTrue(hashSetNames.All(x => DictationFolder.IsName(x) && System.Text.RegularExpressions.Regex.IsMatch(x,@"^[0-9a-f]{32}\.wav\z")));
			DictationFolder dictationFolder=DictationFolder.TryParse(@"\\server\share",out _)!;
			string name=hashSetNames.First();
			Assert.AreEqual(@"\\server\share\"+name,dictationFolder.GetFilePath(name));
			foreach(string bad in new[] { "",@"..\"+name,name.ToUpperInvariant(),name+"\n",name.Substring(1),"example.wav",name.Replace(".wav",".exe") }) {
				Assert.ThrowsExactly<ArgumentException>(() => dictationFolder.GetFilePath(bad),bad);
			}
		}

		[TestMethod]
		public void Put_NeverOverAnotherFile() {
			using DictationRig rig=new DictationRig();
			string pathLocal=Path.Combine(rig.FolderTemp,"local.wav");
			File.WriteAllBytes(pathLocal,FakeDictationRecorder.MakeWav(1));
			string name=DictationFolder.MakeName();
			string sha256=rig.MakeFolder().Put(pathLocal,name);
			using System.Security.Cryptography.SHA256 hash=System.Security.Cryptography.SHA256.Create();
			Assert.AreEqual(Convert.ToHexString(hash.ComputeHash(File.ReadAllBytes(pathLocal))).ToLowerInvariant(),sha256);
			File.WriteAllText(rig.GetShareFiles().Single(),"another's");
			Assert.ThrowsExactly<IOException>(() => rig.MakeFolder().Put(pathLocal,name));
			Assert.AreEqual("another's",File.ReadAllText(rig.GetShareFiles().Single()),"Neither written over nor deleted.");
			Assert.AreEqual("",rig.MakeFolder().GetTestProblem());
			Assert.AreEqual(1,rig.GetShareFiles().Length);
			StringAssert.Contains(DictationFolder.ForTests(Path.Combine(rig.FolderTemp,"none")).GetTestProblem(),"was not found");
		}

		[TestMethod]
		public void Playback_RefusesWhatIsNotTheRecording() {
			using DictationRig rig=new DictationRig();
			string pathLocal=Path.Combine(rig.FolderTemp,"local.wav");
			File.WriteAllBytes(pathLocal,FakeDictationRecorder.MakeWav(1));
			string name=DictationFolder.MakeName();
			SpeechJob speechJob=new SpeechJob { JobNum=1,AuthorUserNum=7,AudioFileName=name,AudioSha256=rig.MakeFolder().Put(pathLocal,name) };
			Assert.AreEqual("",rig.MakeFolder().ReadForPlayback(speechJob,7).Problem);
			Assert.AreEqual(DictationFolder.TextNotAuthor,rig.MakeFolder().ReadForPlayback(speechJob,8).Problem);
			//Deleted while it is read or played: the service is never kept from it.
			string path=rig.GetShareFiles().Single();
			using(FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)) {
				Assert.AreEqual("",rig.MakeFolder().ReadForPlayback(speechJob,7).Problem);
			}
			byte[] arrayBytes=File.ReadAllBytes(path);
			arrayBytes[60]=1;
			File.WriteAllBytes(path,arrayBytes);
			Assert.AreEqual(DictationFolder.TextNotTheRecording,rig.MakeFolder().ReadForPlayback(speechJob,7).Problem);
			using(FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Write)) {
				fileStream.SetLength(DictationFolder.MaxAudioBytes+1);
			}
			DictationAudio dictationAudio=rig.MakeFolder().ReadForPlayback(speechJob,7);
			Assert.AreEqual(DictationFolder.TextNotTheRecording,dictationAudio.Problem);
			Assert.AreEqual(0,dictationAudio.Bytes.Length);
			File.Delete(path);
			Directory.CreateDirectory(path);
			Assert.AreEqual(DictationFolder.TextNotTheRecording,rig.MakeFolder().ReadForPlayback(speechJob,7).Problem,"A folder of that name.");
			foreach(string bad in new[] { @"..\local.wav",@"C:\Windows\win.ini","local.wav" }) {
				speechJob.AudioFileName=bad;
				Assert.AreEqual(DictationFolder.TextNotTheRecording,rig.MakeFolder().ReadForPlayback(speechJob,7).Problem,bad);
			}
			speechJob.AudioDeleted=true;
			Assert.AreEqual(DictationFolder.TextGone,rig.MakeFolder().ReadForPlayback(speechJob,7).Problem);
		}
		#endregion The dictation folder
	}
}
