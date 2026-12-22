// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3): a recorded visit's file: 90 minutes copied through a small buffer, cut off and gone on
// with, never sent twice; what the API refuses at each step; a decline that comes before it is sent; the days kept; and that nothing leaves the computer
// that nobody is known to have agreed to. Synthetic data only: noise.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class VisitSendTests {
		private static string GetSha256(string path) {
			using FileStream fileStream=File.OpenRead(path);
			return Convert.ToHexString(SHA256.HashData(fileStream)).ToLowerInvariant();
		}

		///<summary>A recording everyone agreed to, as a stop, or a crash at dictationStep, left it.</summary>
		private static DictationUnsent Leave(VisitRig visitRig,DictationStep dictationStep,TimeSpan length,Action<DictationClaim>? actionMore=null,bool? isAgreed=true) {
			VisitOutbox visitOutbox=visitRig.MakeOutbox();
			using DictationClaim dictationClaim=visitOutbox.Begin(VisitRig.PatNum,VisitRig.AptNum,0);
			LongRecorder.Write(dictationClaim.PathWav,length);
			dictationClaim.Unsent.IsAgreed=isAgreed;
			dictationClaim.Unsent.Seconds=length.TotalSeconds;
			dictationClaim.Unsent.Step=dictationStep.ToString();
			actionMore?.Invoke(dictationClaim);
			visitOutbox.Save(dictationClaim.Unsent);
			return dictationClaim.Unsent;
		}

		private static VisitSendResult Send(VisitRig visitRig,string id,Action<VisitCopyProgress>? actionProgress=null,CancellationToken cancellationToken=default) {
			VisitOutbox visitOutbox=visitRig.MakeOutbox();
			using DictationClaim dictationClaim=visitOutbox.TryClaim(id)!;
			return new VisitSender(visitOutbox,visitRig.Rig.MakeFolder(),visitRig.Rig.Client,true,visitRig.Rig.ListLog.Add,cancellationToken) {
				ActionProgress=actionProgress??(x => { }) }.SendVisit(dictationClaim,"Crown.");
		}

		#region Long files
		[TestMethod]
		public void NinetyMinutes_AreCopiedWhole_WithProgress_ThroughASmallBuffer() {
			using VisitRig visitRig=new VisitRig { Settings=VisitRig.MakeSettings(maxMinutes:90) };
			visitRig.Rig.Fake.AmbientMaxMinutes=90;
			TimeSpan length=new TimeSpan(1,29,58);
			LongRecorder longRecorder=new LongRecorder(length);
			VisitRecordingFlow flow=visitRig.MakeAnnouncing(visitRig.MakeOptions(funcRecorder:() => longRecorder));
			flow.AnswerEveryoneAgreed(true);
			longRecorder.Elapsed=length;
			string pathWav=visitRig.GetFiles().Single(x => x.EndsWith(".wav",StringComparison.Ordinal));
			Assert.AreEqual(172_736_044L,new FileInfo(pathWav).Length);
			string sha256=GetSha256(pathWav);
			List<string> listTexts=new List<string>();
			flow.Changed+=() => {
				if(flow.State==VisitFlowState.Sending) {
					listTexts.Add(flow.StatusText);
				}
			};
			long bytesAllocatedBefore=GC.GetAllocatedBytesForCurrentThread();
			flow.Tick();//at its limit it stops by itself
			long bytesAllocated=GC.GetAllocatedBytesForCurrentThread()-bytesAllocatedBefore;
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End,flow.StatusText);
			Assert.AreEqual(VisitStopReason.TimeLimit,flow.StopReason);
			SpeechJob speechJob=visitRig.Rig.Fake.Get(flow.JobNum);
			Assert.AreEqual(sha256,speechJob.AudioSha256);
			Assert.AreEqual(sha256,GetSha256(visitRig.Rig.GetShareFiles().Single()));
			Assert.AreEqual(5398m,speechJob.AudioSeconds);
			Assert.IsTrue(bytesAllocated<8*1024*1024,"All that sending took: "+bytesAllocated+" bytes.");
			Assert.IsTrue(listTexts.Contains("Saving the recording to the dictation folder: 50%"),string.Join("; ",listTexts.Take(5)));
			Assert.IsTrue(listTexts.Count<110,"Told once for each percent: "+listTexts.Count);
			Assert.AreEqual(0,visitRig.GetFiles().Length);
		}

		///<summary>40 minutes, 76.8 MB: four places where the copy is noted.</summary>
		private static readonly TimeSpan _long=TimeSpan.FromMinutes(40);

		[TestMethod]
		public void CopyCutOff_GoesOnFromThere_AndIsSentOnce() {
			using VisitRig visitRig=new VisitRig();
			DictationUnsent dictationUnsent=Leave(visitRig,DictationStep.Recorded,_long);
			string sha256=GetSha256(visitRig.GetFiles().Single(x => x.EndsWith(".wav",StringComparison.Ordinal)));
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			VisitSendResult visitSendResult=Send(visitRig,dictationUnsent.Id,x => {
				if(x.Percent>=60) {
					cancellationTokenSource.Cancel();//log off
				}
			},cancellationTokenSource.Token);
			Assert.IsNull(visitSendResult.Job);
			Assert.IsTrue(visitSendResult.CanRetry);
			DictationUnsent dictationUnsentLeft=visitRig.MakeOutbox().GetUnsent().Single();
			Assert.AreEqual(DictationStep.Copying,dictationUnsentLeft.GetStep());
			Assert.AreEqual(32L*1024*1024,dictationUnsentLeft.BytesCopied,"What is known to be on the folder's disk.");
			//The tail after it is not trusted: a power loss can leave anything there.
			string pathCopy=visitRig.Rig.GetShareFiles().Single();
			using(FileStream fileStream=new FileStream(pathCopy,FileMode.Open,FileAccess.Write)) {
				fileStream.Position=33L*1024*1024;
				fileStream.Write(new byte[1000]);
			}
			List<int> listPercents=new List<int>();
			visitSendResult=Send(visitRig,dictationUnsent.Id,x => listPercents.Add(x.Percent));
			Assert.IsNotNull(visitSendResult.Job,visitSendResult.Problem);
			Assert.IsTrue(listPercents[0]>=40,"It went on: "+listPercents[0]);
			Assert.AreEqual(Path.GetFileName(pathCopy),visitSendResult.Job.AudioFileName,"In the same file.");
			Assert.AreEqual(sha256,visitSendResult.Job.AudioSha256);
			Assert.AreEqual(sha256,GetSha256(visitRig.Rig.GetShareFiles().Single()));
			Assert.AreEqual(1,visitRig.Rig.Fake.ListJobs.Count);
			Assert.AreEqual(0,visitRig.GetFiles().Length);
		}

		[TestMethod]
		public void CopyThatIsNotTheRecordingsBeginning_IsMadeAnew() {
			foreach(string what in new[] { "changed","shorter","gone" }) {
				using VisitRig visitRig=new VisitRig();
				string name=DictationFolder.MakeName();
				DictationUnsent dictationUnsent=Leave(visitRig,DictationStep.Copying,TimeSpan.FromMinutes(1),x => {
					string pathCopy=Path.Combine(visitRig.Rig.FolderShare,name);
					byte[] arrayBytes=File.ReadAllBytes(x.PathWav).Take(what=="shorter" ? 1000 : 1_500_000).ToArray();
					arrayBytes[500]^=1;
					if(what!="gone") {
						File.WriteAllBytes(pathCopy,arrayBytes);
					}
					x.Unsent.AudioFileName=name;
					x.Unsent.BytesCopied=1_400_000;
				});
				string sha256=GetSha256(visitRig.GetFiles().Single(x => x.EndsWith(".wav",StringComparison.Ordinal)));
				VisitSendResult visitSendResult=Send(visitRig,dictationUnsent.Id);
				Assert.IsNotNull(visitSendResult.Job,what+": "+visitSendResult.Problem);
				Assert.AreNotEqual(name,visitSendResult.Job.AudioFileName);
				Assert.AreEqual(sha256,GetSha256(visitRig.Rig.GetShareFiles().Single()),what);
			}
		}
		#endregion Long files

		#region A crash at each step
		[TestMethod]
		public void CrashAtEachStep_SendsItOnce() {
			TimeSpan length=TimeSpan.FromSeconds(3);
			foreach(string what in new[] { "Recording","Recorded","Copying","Copied","JobMade","Sent" }) {
				using VisitRig visitRig=new VisitRig();
				DictationStep dictationStep=what=="JobMade" ? DictationStep.Copied : Enum.Parse<DictationStep>(what);
				DictationUnsent dictationUnsent=Leave(visitRig,dictationStep,length,x => {
					x.Unsent.AudioFileName=dictationStep>=DictationStep.Copying ? DictationFolder.MakeName() : "";
					x.Unsent.IdempotencyKey="key-1";
					if(what=="Copying") {
						File.WriteAllBytes(Path.Combine(visitRig.Rig.FolderShare,x.Unsent.AudioFileName),new byte[1000]);
					}
					if(dictationStep==DictationStep.Copied) {
						x.Unsent.AudioSha256=visitRig.Rig.MakeFolder().Put(x.PathWav,x.Unsent.AudioFileName);
					}
					if(what=="JobMade") {//with another prompt than after the start: another body under the same key
						visitRig.Rig.Client.CreateJob(new SpeechJobCreate { Kind="Ambient",PatNum=VisitRig.PatNum,AptNum=VisitRig.AptNum,Place=new SpeechPlace { Window="VisitRecording" },
							AudioFileName=x.Unsent.AudioFileName,AudioSha256=x.Unsent.AudioSha256,AudioSeconds=3,Prompt="Another." },x.Unsent.IdempotencyKey);
					}
				});
				Assert.AreEqual(0,visitRig.MakeOutbox().Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client));
				if(what=="Sent") {
					Assert.AreEqual(0,visitRig.MakeOutbox().GetUnsent().Count);
					Assert.AreEqual(0,visitRig.GetFiles().Length);
					continue;
				}
				Assert.AreEqual(1,visitRig.MakeOutbox().GetUnsent().Count,what);
				VisitSendResult visitSendResult=Send(visitRig,dictationUnsent.Id);
				Assert.IsNotNull(visitSendResult.Job,what+": "+visitSendResult.Problem);
				Assert.AreEqual(1,visitRig.Rig.Fake.ListJobs.Count,what);
				Assert.AreEqual(1,visitRig.Rig.GetShareFiles().Length,what);
				Assert.AreEqual(0,visitRig.GetFiles().Length,what);
			}
		}

		[TestMethod]
		public void Recordings_AreOfferedToTheirOwnUserAndPractice_AndNeverAsDictations() {
			using VisitRig visitRig=new VisitRig();
			DictationUnsent dictationUnsent=Leave(visitRig,DictationStep.Recorded,TimeSpan.FromSeconds(3));
			Assert.AreEqual(0,visitRig.MakeOutbox(userNum:8).GetUnsent().Count);
			Assert.AreEqual(0,visitRig.MakeOutbox(api:"other.example.com").GetUnsent().Count);
			Assert.AreEqual(0,visitRig.Rig.MakeOutbox().GetUnsent().Count);
			Assert.AreNotEqual(DictationOutbox.GetDefaultFolder(),VisitOutbox.GetDefaultFolder(),"A folder of their own.");
			Assert.AreEqual("Visit",dictationUnsent.Kind);
			//A dictation's file of IDs says nothing of an agreement.
			using DictationClaim dictationClaim=visitRig.Rig.MakeOutbox().Begin(new DictationTarget(DictationPlaceKind.GroupNote,12,345),0);
			Assert.IsFalse(File.ReadAllText(Path.ChangeExtension(dictationClaim.PathWav,".json")).Contains("Agreed"));
		}

		[TestMethod]
		public void Days_AreKeptAsADictations() {
			using VisitRig visitRig=new VisitRig();
			Leave(visitRig,DictationStep.Recorded,TimeSpan.FromSeconds(3));
			visitRig.Rig.Clock.Advance(TimeSpan.FromDays(6));
			Assert.AreEqual(0,visitRig.MakeOutbox().Purge(7));
			visitRig.Rig.Clock.Advance(TimeSpan.FromDays(2));
			Assert.AreEqual(2,visitRig.MakeOutbox().Purge(7));
			Assert.AreEqual(0,visitRig.GetFiles().Length);
		}
		#endregion A crash at each step

		#region Nobody agreed
		[TestMethod]
		public void WhateverIsNotKnownToBeAgreed_IsDeleted_NeverSent() {
			foreach(bool? isAgreed in new bool?[] { false,null }) {
				using VisitRig visitRig=new VisitRig();
				DictationUnsent dictationUnsent=Leave(visitRig,DictationStep.Recorded,TimeSpan.FromSeconds(3),isAgreed:isAgreed);
				VisitOutbox visitOutbox=visitRig.MakeOutbox();
				Assert.AreEqual(0,visitOutbox.GetUnsent().Count);
				Assert.IsNull(visitOutbox.TryClaim(dictationUnsent.Id));
				//Even were it given to the sender by hand.
				using DictationClaim dictationClaim=visitOutbox.Begin(VisitRig.PatNum,VisitRig.AptNum,0);
				LongRecorder.Write(dictationClaim.PathWav,TimeSpan.FromSeconds(3));
				dictationClaim.Unsent.IsAgreed=isAgreed;
				VisitSender visitSender=new VisitSender(visitOutbox,visitRig.Rig.MakeFolder(),visitRig.Rig.Client,true,visitRig.Rig.ListLog.Add);
				Assert.ThrowsExactly<InvalidOperationException>(() => visitSender.Send(dictationClaim,""));
				Assert.IsTrue(visitSender.SendVisit(dictationClaim,"").IsDeleted);
				Assert.AreEqual(0,visitOutbox.Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client));
				visitRig.AssertNothingKept();
				Assert.AreEqual(0,visitRig.Rig.Fake.ListJobs.Count);
			}
		}

		[TestMethod]
		public void Tidy_DeletesARecordingWithoutItsIds_AndLeavesWhatIsHeldOrAgreed() {
			using VisitRig visitRig=new VisitRig();
			DictationUnsent dictationUnsentAgreed=Leave(visitRig,DictationStep.Recorded,TimeSpan.FromSeconds(3));
			string folder=visitRig.MakeOutbox().Folder;
			string idNoIds=DictationFolder.MakeId();
			File.WriteAllBytes(Path.Combine(folder,idNoIds+".wav"),new byte[100]);
			string idBroken=DictationFolder.MakeId();
			File.WriteAllBytes(Path.Combine(folder,idBroken+".wav"),new byte[100]);
			File.WriteAllText(Path.Combine(folder,idBroken+".json"),"{\"IsAgreed\":tru");
			string idOfAnother=DictationFolder.MakeId();
			File.WriteAllBytes(Path.Combine(folder,idOfAnother+".wav"),new byte[100]);
			File.WriteAllText(Path.Combine(folder,idOfAnother+".json"),"{\"Id\":\""+idNoIds+"\",\"IsAgreed\":true}");
			using DictationClaim dictationClaimHeld=visitRig.MakeOutbox().Begin(VisitRig.PatNum,VisitRig.AptNum,0);
			File.WriteAllBytes(dictationClaimHeld.PathWav,new byte[100]);
			string pathIds=Path.Combine(folder,dictationUnsentAgreed.Id+".json");
			using(new FileStream(pathIds,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {
				Assert.AreEqual(1,visitRig.MakeOutbox().Tidy(null,null),"Whether it was agreed to cannot be read just now.");
				Assert.IsTrue(File.Exists(Path.ChangeExtension(pathIds,".wav")));
			}
			Assert.AreEqual(0,visitRig.MakeOutbox().Tidy(null,null));
			CollectionAssert.AreEquivalent(new[] { dictationUnsentAgreed.Id,dictationClaimHeld.Unsent.Id },
				visitRig.GetFiles().Select(x => Path.GetFileNameWithoutExtension(x)).Distinct().ToList());
		}

		[TestMethod]
		public void DeclinedBeforeItIsSent_IsDeletedEverywhere() {
			foreach(DictationStep dictationStep in new[] { DictationStep.Recorded,DictationStep.Copying,DictationStep.Copied }) {
				using VisitRig visitRig=new VisitRig();
				DictationUnsent dictationUnsent=Leave(visitRig,dictationStep,TimeSpan.FromSeconds(3),x => {
					if(dictationStep!=DictationStep.Recorded) {
						x.Unsent.AudioFileName=DictationFolder.MakeName();
						x.Unsent.AudioSha256=visitRig.Rig.MakeFolder().Put(x.PathWav,x.Unsent.AudioFileName);
					}
				});
				visitRig.Rig.Fake.AddConsent(VisitRig.PatNum,false,VisitRig.ConsentVersion);
				VisitSendResult visitSendResult=Send(visitRig,dictationUnsent.Id);
				Assert.IsTrue(visitSendResult.IsDeleted && visitSendResult.IsDeclined);
				visitRig.AssertNothingKept(dictationStep.ToString());
			}
		}

		[TestMethod]
		public void DeclinedWhileItIsCopied_IsDeletedEverywhere() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			flow.Changed+=() => {
				if(flow.State==VisitFlowState.Sending && visitRig.Rig.Fake.ListConsents.Count==1 && visitRig.Rig.GetShareFiles().Length>0) {
					visitRig.Rig.Fake.AddConsent(VisitRig.PatNum,false,VisitRig.ConsentVersion);
				}
			};
			flow.Stop();
			Assert.AreEqual(VisitFlowEnd.PatientDeclined,flow.End);
			Assert.AreEqual(VisitTexts.DeletedDeclined,flow.StatusText);
			visitRig.AssertNothingKept();
		}
		#endregion Nobody agreed

		#region The API refuses
		[TestMethod]
		public void Refused_AtEachStep_ItIsKept_SaysWhy_AndIsSentOnceThatIsPutRight() {
			void Check(string expected,Action<VisitRig> actionBreak,Action<VisitRig> actionMend,bool isCopied=true) {
				using VisitRig visitRig=new VisitRig();
				VisitRecordingFlow flow=visitRig.MakeRecording();
				actionBreak(visitRig);
				flow.Stop();
				Assert.AreEqual(VisitFlowState.NotSent,flow.State,expected);
				StringAssert.Contains(flow.StatusText,expected);
				StringAssert.Contains(flow.StatusText,DictationTexts.KeptHere);
				Assert.AreEqual(isCopied ? 1 : 0,visitRig.Rig.GetShareFiles().Length,expected);
				Assert.IsTrue(visitRig.GetFiles().Any(x => x.EndsWith(".wav",StringComparison.Ordinal)));
				Assert.AreEqual(VisitFlowState.NotSent,flow.State);
				flow.Tick();
				Assert.AreEqual(VisitFlowState.NotSent,flow.State,"Not again at once.");
				actionMend(visitRig);
				visitRig.Pass(flow,VisitRecordingFlow.RetryEvery);
				Assert.AreEqual(VisitFlowEnd.Sent,flow.End,expected+": "+flow.StatusText);
				Assert.AreEqual(1,visitRig.Rig.Fake.ListJobs.Count);
				Assert.AreEqual(1,visitRig.Rig.GetShareFiles().Length);
				Assert.AreEqual(0,visitRig.GetFiles().Length);
			}
			Check("The patient's answer could not be read",x => x.Rig.Fake.HashSetDown.Add("consents"),x => x.Rig.Fake.HashSetDown.Clear(),isCopied:false);
			Check("The recording could not be sent",x => x.Rig.Fake.HashSetDown.Add("create"),x => x.Rig.Fake.HashSetDown.Clear());
			Check("Recording visits was turned off",x => x.Rig.Fake.IsAmbientOn=false,x => x.Rig.Fake.IsAmbientOn=true);
			Check("no agreement of this patient",x => x.Rig.Fake.ListConsents.Clear(),x => x.Rig.Fake.AddConsent(VisitRig.PatNum,true,VisitRig.ConsentVersion));
			Check("has a type now",x => x.Rig.Fake.HashSetAmbientTypes.Clear(),x => x.Rig.Fake.HashSetAmbientTypes.Add(VisitRig.TypeNum));
			Check("The appointment is no longer there",x => x.Rig.Fake.DictAppointments.Clear(),
				x => x.Rig.Fake.DictAppointments[VisitRig.AptNum]=(VisitRig.TypeNum,VisitRig.PatNum));
			Check("longer than the practice allows now",x => x.Rig.Fake.AmbientMaxMinutes=0,x => x.Rig.Fake.AmbientMaxMinutes=60);
			Check("The recording could not be sent",x => x.Rig.Fake.CountCreateAnswersLost=2,x => { });
		}

		[TestMethod]
		public void FolderNotReached_IsTriedAgain() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeNotSent();
			StringAssert.Contains(flow.StatusText,DictationTexts.FolderNotReached);
			flow.Retry();
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End);
		}

		[TestMethod]
		public void ProviderHiddenMeanwhile_ItIsSentWithoutOne() {
			using VisitRig visitRig=new VisitRig();
			visitRig.Rig.Fake.ProvNumRefused=4;
			VisitFlowOptions visitFlowOptions=visitRig.MakeOptions();
			visitFlowOptions.ProvNum=4;
			VisitRecordingFlow flow=visitRig.MakeRecording(visitFlowOptions);
			flow.Stop();
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End,flow.StatusText);
			Assert.IsNull(visitRig.Rig.Fake.Get(flow.JobNum).ProvNum);
			Assert.AreEqual(1,visitRig.Rig.Fake.ListJobs.Count);
		}
		#endregion The API refuses
	}
}
