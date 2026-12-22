// The recorder (SCRIBE-1b) with a made-up microphone: pause, stop, cancel, a microphone that goes away or hangs, a full disk.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Speech;

namespace DictationTests {
	///<summary>A microphone that gives what the test gives it.</summary>
	internal sealed class FakeCapture:IDictationCapture {
		private readonly ConcurrentQueue<byte[]> _concurrentQueue=new ConcurrentQueue<byte[]>();
		private readonly AutoResetEvent _autoResetEvent=new AutoResetEvent(false);
		private int _framesGiven;
		private int _readsEmpty;
		private volatile bool _isLost;
		private volatile bool _isDisposed;

		public DictationCaptureFormat Format { get; }=new DictationCaptureFormat(48000,2,DictationSampleType.Float32);
		public WaitHandle DataReady { get { return _autoResetEvent; } }
		public bool IsStarted { get; private set; }
		public bool IsStopped { get; private set; }
		public bool IsDisposed { get { return _isDisposed; } }
		///<summary>What the device still holds when it is stopped.</summary>
		public byte[]? BytesAtStop { get; set; }
		///<summary>Read waits for it, as a driver that hangs.</summary>
		public ManualResetEventSlim? ManualResetEventHang { get; set; }

		///<summary>So much of a 440 Hz tone, in pieces of 10 ms, going on where the last ended.</summary>
		public void Give(int milliseconds) {
			for(int i=0;i<milliseconds/10;i++) {
				_concurrentQueue.Enqueue(Signal.GetTone(Format,440,480,_framesGiven));
				_framesGiven+=480;
			}
			_autoResetEvent.Set();
		}

		public void Lose() {
			_isLost=true;
			_autoResetEvent.Set();
		}

		///<summary>Waits until the recorder has read all there is and has done what it was asked before this call.</summary>
		public void WaitUntilRead() {
			int reads=Volatile.Read(ref _readsEmpty);
			//The first of them can be the end of a turn that began before the call, the second is in the turn that sees what was asked, and only the third is
			//after that turn did it (a pause writes the converter's last samples then).
			Assert.IsTrue(SpinWait.SpinUntil(() => _concurrentQueue.IsEmpty && Volatile.Read(ref _readsEmpty)>=reads+3,TimeSpan.FromSeconds(20)));
		}

		public void Start() {
			IsStarted=true;
		}

		public int Read(ref byte[] buffer) {
			ManualResetEventHang?.Wait();
			if(_concurrentQueue.TryDequeue(out byte[]? bytes)) {
				if(buffer.Length<bytes.Length) {
					buffer=new byte[bytes.Length+100];
				}
				bytes.CopyTo(buffer,0);
				return bytes.Length;
			}
			if(_isLost) {
				throw new DictationCaptureException("The microphone is not connected.");
			}
			Interlocked.Increment(ref _readsEmpty);
			return 0;
		}

		public void Stop() {
			if(_isLost) {
				throw new DictationCaptureException("The microphone is not connected.");
			}
			IsStopped=true;
			if(BytesAtStop!=null) {
				_concurrentQueue.Enqueue(BytesAtStop);
			}
		}

		public void Dispose() {
			_isDisposed=true;
		}
	}

	///<summary>A file on a disk that is full after so many bytes.</summary>
	internal sealed class FullDiskStream:FileStream {
		private readonly long _bytesMax;

		public FullDiskStream(string path,long bytesMax):base(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read,0) {
			_bytesMax=bytesMax;
		}

		public override void Write(byte[] buffer,int offset,int count) {
			if(Position+count>_bytesMax) {
				int countFit=(int)Math.Max(0,_bytesMax-Position);
				base.Write(buffer,offset,countFit);//Windows writes what still fits
				throw new IOException("There is not enough space on the disk.",unchecked((int)0x80070070));
			}
			base.Write(buffer,offset,count);
		}
	}

	///<summary>A file on a disk, or a network, that takes its time: it writes once it may.</summary>
	internal sealed class SlowDiskStream:FileStream {
		private readonly ManualResetEventSlim _manualResetEventSlim;

		public SlowDiskStream(string path,ManualResetEventSlim manualResetEventSlim):base(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read,0) {
			_manualResetEventSlim=manualResetEventSlim;
		}

		public override void Write(byte[] buffer,int offset,int count) {
			_manualResetEventSlim.Wait();
			base.Write(buffer,offset,count);
		}
	}

	[TestClass]
	public class MicrophoneRecorderTests {
		private readonly TempFolder _tempFolder=new TempFolder();
		private readonly FakeCapture _fakeCapture=new FakeCapture();
		private readonly List<DictationRecording> _listEndedEarly=new List<DictationRecording>();
		private MicrophoneRecorder _microphoneRecorder=null!;
		private string _path="";

		[TestInitialize]
		public void Initialize() {
			_path=_tempFolder.GetPath("a.wav");
			_microphoneRecorder=Create(deviceId => _fakeCapture,PcmWavFile.Create);
		}

		[TestCleanup]
		public void Cleanup() {
			_fakeCapture.ManualResetEventHang?.Set();
			_microphoneRecorder.Dispose();
			Assert.IsTrue(SpinWait.SpinUntil(() => _fakeCapture.IsDisposed || !_fakeCapture.IsStarted,TimeSpan.FromSeconds(10)),
				"The microphone is not let go.");
			_tempFolder.Dispose();
		}

		private MicrophoneRecorder Create(Func<string,IDictationCapture> funcOpen,Func<string,PcmWavFile> funcCreate) {
			MicrophoneRecorder microphoneRecorder=new MicrophoneRecorder(funcOpen,funcCreate);
			microphoneRecorder.EndedEarly+=dictationRecording => {
				lock(_listEndedEarly) {
					_listEndedEarly.Add(dictationRecording);
				}
			};
			return microphoneRecorder;
		}

		private short[] ReadFile() {
			short[]? samples=PcmWavFile.ReadSamples(_path,out string problem);
			Assert.IsNotNull(samples,problem);
			return samples;
		}

		private void AssertEndedEarly(DictationRecorderEnd dictationRecorderEnd) {
			Assert.IsTrue(SpinWait.SpinUntil(() => {
				lock(_listEndedEarly) {
					return _listEndedEarly.Count>0;
				}
			},TimeSpan.FromSeconds(20)));
			Assert.AreEqual(1,_listEndedEarly.Count);
			Assert.AreEqual(dictationRecorderEnd,_listEndedEarly[0].End);
		}

		///<summary>No step from one sample to the next is larger than those a 440 Hz tone at half of full scale makes. Not at the file's two ends,
		///where this tone starts and stops in the middle of its wave.</summary>
		private static void AssertNoClick(short[] samples) {
			double stepMax=0.5*32768*2*Math.PI*440/16000;
			for(int i=100;i<samples.Length-100;i++) {
				Assert.IsTrue(Math.Abs(samples[i]-samples[i-1])<=stepMax*1.05,"A click at "+i);
			}
		}

		///<summary>SCRIBE-5b: live phrases. The samples come as for a file, and there is none, however the recording ends.</summary>
		[TestMethod]
		[DataRow("stop")]
		[DataRow("cancel")]
		[DataRow("lost")]
		public void Live_GivesTheSamples_AndWritesNoFile(string end) {
			FakeCapture fakeCapture=new FakeCapture();
			using MicrophoneRecorder microphoneRecorder=new MicrophoneRecorder(x => fakeCapture,MicrophoneRecorder.CreateNoFile);
			int countSamples=0;
			using ManualResetEventSlim manualResetEventEnded=new ManualResetEventSlim(false);
			microphoneRecorder.SamplesRecorded+=x => Interlocked.Add(ref countSamples,x.Length);
			microphoneRecorder.EndedEarly+=x => manualResetEventEnded.Set();
			Assert.AreEqual("",microphoneRecorder.Start("",""));
			fakeCapture.Give(1000);
			fakeCapture.WaitUntilRead();
			if(end=="lost") {
				fakeCapture.Lose();
				Assert.IsTrue(manualResetEventEnded.Wait(TimeSpan.FromSeconds(20)));
			}
			else if(end=="cancel") {
				microphoneRecorder.Cancel();
			}
			Assert.AreEqual("",microphoneRecorder.Stop().FilePath);
			Assert.IsTrue(countSamples>14000,"16 kHz: "+countSamples);
			Assert.IsTrue(fakeCapture.IsDisposed || SpinWait.SpinUntil(() => fakeCapture.IsDisposed,TimeSpan.FromSeconds(20)));
			Assert.Throws<ArgumentException>(() => MicrophoneRecorder.CreateNoFile("phrase.wav"));
		}

		[TestMethod]
		public void Record_AndStop_GivesAWholeFileOfTheExactLength() {
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			Assert.IsTrue(_microphoneRecorder.IsRecording);
			_fakeCapture.Give(1000);
			_fakeCapture.BytesAtStop=Signal.GetTone(_fakeCapture.Format,440,480,48000);//the end of the last word, still in the device
			DictationRecording dictationRecording=_microphoneRecorder.Stop();
			Assert.AreEqual(DictationRecorderEnd.Stopped,dictationRecording.End);
			Assert.AreEqual(_path,dictationRecording.FilePath);
			Assert.AreEqual(TimeSpan.FromMilliseconds(1010),dictationRecording.Length);
			Assert.AreEqual(0.5f,dictationRecording.PeakLevel,0.01f);
			short[] samples=ReadFile();
			Assert.AreEqual(16160,samples.Length);
			for(int i=200;i<samples.Length-200;i++) {
				Assert.AreEqual(0.5*Math.Sin(2*Math.PI*440*i/16000),samples[i]/32768.0,0.001,"Sample "+i);
			}
			Assert.IsFalse(_microphoneRecorder.IsRecording);
			Assert.IsTrue(_fakeCapture.IsStopped);
			Assert.AreEqual(0,_listEndedEarly.Count);
			Assert.AreSame(dictationRecording,_microphoneRecorder.Stop());//again: the same
		}

		[TestMethod]
		public void Pause_LeavesOutWhatIsSaid_WithoutGapOrClick() {
			List<short[]> listSamples=new List<short[]>();
			_microphoneRecorder.SamplesRecorded+=samples => {
				lock(listSamples) {
					listSamples.Add(samples);
				}
			};
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(500);
			_microphoneRecorder.Pause();//what was given before it is still recorded
			Assert.IsTrue(_microphoneRecorder.IsPaused);
			Assert.IsTrue(_microphoneRecorder.IsRecording);
			_fakeCapture.WaitUntilRead();
			Assert.AreEqual(TimeSpan.FromMilliseconds(500),_microphoneRecorder.Elapsed);
			int count=listSamples.Count;
			_fakeCapture.Give(330);
			_fakeCapture.WaitUntilRead();
			Assert.AreEqual(count,listSamples.Count);
			Assert.AreEqual(TimeSpan.FromMilliseconds(500),_microphoneRecorder.Elapsed);
			_microphoneRecorder.Resume();
			_fakeCapture.WaitUntilRead();
			Assert.IsFalse(_microphoneRecorder.IsPaused);
			_fakeCapture.Give(250);
			DictationRecording dictationRecording=_microphoneRecorder.Stop();
			Assert.AreEqual(TimeSpan.FromMilliseconds(750),dictationRecording.Length);
			short[] samplesFile=ReadFile();
			Assert.AreEqual(12000,samplesFile.Length);
			AssertNoClick(samplesFile);
			//Both sides of the joint are the tone again a few milliseconds away: nothing silent was put in.
			Assert.IsTrue(samplesFile.Skip(8000-280).Take(200).Max(x => Math.Abs((int)x))>15000);
			Assert.IsTrue(samplesFile.Skip(8000+80).Take(200).Max(x => Math.Abs((int)x))>15000);
		}

		[TestMethod]
		public void StopWhilePaused_KeepsWhatWasBefore() {
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(400);
			_microphoneRecorder.Pause();
			_fakeCapture.WaitUntilRead();
			_fakeCapture.Give(400);
			Assert.AreEqual(TimeSpan.FromMilliseconds(400),_microphoneRecorder.Stop().Length);
			Assert.AreEqual(6400,ReadFile().Length);
		}

		[TestMethod]
		public void Level_ComesTenTimesASecond() {
			List<float> listLevels=new List<float>();
			_microphoneRecorder.LevelChanged+=level => {
				lock(listLevels) {
					listLevels.Add(level);
				}
			};
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(2000);
			_fakeCapture.WaitUntilRead();
			_microphoneRecorder.Stop();
			Assert.AreEqual(20,listLevels.Count,1);
			Assert.IsTrue(listLevels.All(x => Math.Abs(x-0.5f)<0.01f));
		}

		[TestMethod]
		public void Cancel_DeletesTheFile() {
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(500);
			_microphoneRecorder.Cancel();
			Assert.IsFalse(File.Exists(_path));
			Assert.IsFalse(_microphoneRecorder.IsRecording);
			Assert.AreEqual(DictationRecorderEnd.Cancelled,_microphoneRecorder.Stop().End);
			Assert.AreEqual(0,_listEndedEarly.Count);
		}

		[TestMethod]
		public void DeviceLost_KeepsWhatWasRecorded_Whole() {
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(700);
			_fakeCapture.Lose();
			AssertEndedEarly(DictationRecorderEnd.DeviceLost);
			Assert.AreEqual(TimeSpan.FromMilliseconds(700),_listEndedEarly[0].Length);
			Assert.AreEqual(11200,ReadFile().Length);
			Assert.IsFalse(_microphoneRecorder.IsRecording);
			Assert.AreSame(_listEndedEarly[0],_microphoneRecorder.Stop());
			Assert.IsTrue(File.Exists(_path));
		}

		[TestMethod]
		public void DeviceLost_ThenCancel_DeletesTheFile() {
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(100);
			_fakeCapture.Lose();
			AssertEndedEarly(DictationRecorderEnd.DeviceLost);
			_microphoneRecorder.Cancel();
			Assert.IsFalse(File.Exists(_path));
		}

		[TestMethod]
		public void AMicrophoneThatGivesNothingMore_IsLost() {
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(300);
			AssertEndedEarly(DictationRecorderEnd.DeviceLost);//after 5 seconds
			Assert.AreEqual(4800,ReadFile().Length);
		}

		[TestMethod]
		public void ADriverThatHangs_DoesNotHoldStop() {
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(300);
			_fakeCapture.WaitUntilRead();
			_fakeCapture.ManualResetEventHang=new ManualResetEventSlim(false);
			_fakeCapture.Give(10);
			DictationRecording dictationRecording=_microphoneRecorder.Stop();
			Assert.AreEqual(DictationRecorderEnd.Stopped,dictationRecording.End);
			Assert.AreEqual(TimeSpan.FromMilliseconds(300),dictationRecording.Length);
			Assert.AreEqual(4800,ReadFile().Length);
			_fakeCapture.ManualResetEventHang.Set();
			Assert.IsTrue(SpinWait.SpinUntil(() => _fakeCapture.IsDisposed,TimeSpan.FromSeconds(10)));
			Assert.AreEqual(4800,ReadFile().Length);
			Assert.AreEqual(0,_listEndedEarly.Count);
		}

		[TestMethod]
		public void FullDisk_EndsWithWriteFailed_AndTheFileIsWhatWasWritten() {
			_microphoneRecorder=Create(deviceId => _fakeCapture,path => new PcmWavFile(new FullDiskStream(path,20001)));
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(1000);
			AssertEndedEarly(DictationRecorderEnd.WriteFailed);
			Assert.AreEqual(_path,_listEndedEarly[0].FilePath);
			short[] samples=ReadFile();
			Assert.AreEqual((20001-44)/2,samples.Length);
			Assert.AreEqual(PcmWavFile.GetLength(samples.Length*2),_listEndedEarly[0].Length);
		}

		///<summary>A slow disk at the end: the recorder does not know what is on it, says so (WriteFailed, no length), and the file is whole once the disk
		///has caught up. Whoever stopped it must not take it for lost (DictationJobFlow).</summary>
		[TestMethod]
		public void SlowDiskAtStop_SaysItDoesNotKnow_AndTheFileIsWholeLater() {
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim(true);
			_microphoneRecorder=Create(deviceId => _fakeCapture,path => new PcmWavFile(new SlowDiskStream(path,manualResetEventSlim)));
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			manualResetEventSlim.Reset();
			_fakeCapture.Give(300);
			DictationRecording dictationRecording=_microphoneRecorder.Stop();
			manualResetEventSlim.Set();
			Assert.AreEqual(DictationRecorderEnd.WriteFailed,dictationRecording.End);
			Assert.AreEqual(TimeSpan.Zero,dictationRecording.Length,"Not known.");
			Assert.IsTrue(SpinWait.SpinUntil(() => _fakeCapture.IsDisposed,TimeSpan.FromSeconds(20)));
			Assert.AreEqual(4800,ReadFile().Length);
		}

		///<summary>A virus scanner holds the file as a full disk ends the recording: its lengths cannot be written, and what was said is there.</summary>
		[TestMethod]
		public void FullDisk_FileHeldByAnotherProgram_SaysItDoesNotKnow_AndTheFileStays() {
			FileStream? fileStreamHeld=null;
			_microphoneRecorder=Create(deviceId => _fakeCapture,path => new PcmWavFile(new FullDiskStream(path,20001)));
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			try {
				fileStreamHeld=new FileStream(_path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
				_fakeCapture.Give(1000);
				AssertEndedEarly(DictationRecorderEnd.WriteFailed);
				Assert.AreEqual(TimeSpan.Zero,_listEndedEarly[0].Length,"Not known.");
			}
			finally {
				fileStreamHeld?.Dispose();
			}
			Assert.AreEqual(PcmWavFile.GetLength(20000-44),PcmWavFile.Repair(_path,out string _));
		}

		[TestMethod]
		public void FullDisk_AtStop_SaysSo() {
			_microphoneRecorder=Create(deviceId => _fakeCapture,path => new PcmWavFile(new FullDiskStream(path,1000)));
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(100);//less than the file keeps back, so the failure comes at the end
			Assert.AreEqual(DictationRecorderEnd.WriteFailed,_microphoneRecorder.Stop().End);
			Assert.AreEqual(0,_listEndedEarly.Count);
		}

		[TestMethod]
		public void AMicrophoneThatDoesNotOpen_SaysWhy_AndLeavesNoFile() {
			_microphoneRecorder=Create(deviceId => throw new DictationCaptureException("The microphone is not connected."),PcmWavFile.Create);
			Assert.AreEqual("The microphone is not connected.",_microphoneRecorder.Start("x",_path));
			Assert.IsFalse(_microphoneRecorder.IsRecording);
			Assert.AreEqual(0,_tempFolder.GetFiles().Length);
			Assert.AreEqual(DictationRecorderEnd.Cancelled,_microphoneRecorder.Stop().End);
		}

		[TestMethod]
		public void AFileThatCannotBeCreated_SaysSo_AndLetsTheMicrophoneGo() {
			File.WriteAllText(_path,"another's");
			Assert.AreEqual("Open PMS could not create the recording's file on this computer.",_microphoneRecorder.Start("",_path));
			Assert.AreEqual("another's",File.ReadAllText(_path));
			Assert.IsTrue(_fakeCapture.IsDisposed);
		}

		[TestMethod]
		public void StopWhileTheMicrophoneOpens_StartsNothing() {
			using ManualResetEventSlim manualResetEventOpen=new ManualResetEventSlim(false);
			using ManualResetEventSlim manualResetEventOpening=new ManualResetEventSlim(false);
			_microphoneRecorder=Create(deviceId => {
				manualResetEventOpening.Set();
				manualResetEventOpen.Wait();
				return _fakeCapture;
			},PcmWavFile.Create);
			Task<string> task=Task.Run(() => _microphoneRecorder.Start("",_path));
			manualResetEventOpening.Wait();
			_microphoneRecorder.Cancel();
			manualResetEventOpen.Set();
			Assert.AreNotEqual("",task.Result);
			Assert.IsFalse(_microphoneRecorder.IsRecording);
			Assert.IsTrue(_fakeCapture.IsDisposed);
			Assert.AreEqual(0,_tempFolder.GetFiles().Length);
		}

		[TestMethod]
		public void ASecondStart_IsRefusedWhileOneRuns_AndTakenAfterwards() {
			FakeCapture fakeCaptureSecond=new FakeCapture();
			int opened=0;
			_microphoneRecorder=Create(deviceId => ++opened==1 ? _fakeCapture : fakeCaptureSecond,PcmWavFile.Create);
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			Assert.AreEqual("A recording is already under way.",_microphoneRecorder.Start("",_tempFolder.GetPath("b.wav")));
			_fakeCapture.Give(100);
			_microphoneRecorder.Stop();
			_path=_tempFolder.GetPath("b.wav");
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			Assert.AreEqual(TimeSpan.Zero,_microphoneRecorder.Elapsed);
			fakeCaptureSecond.Give(200);
			Assert.AreEqual(TimeSpan.FromMilliseconds(200),_microphoneRecorder.Stop().Length);
			Assert.AreEqual(3200,ReadFile().Length);
		}

		[TestMethod]
		public void AHandlerThatFails_DoesNotEndTheRecording() {
			_microphoneRecorder.SamplesRecorded+=samples => throw new InvalidOperationException("a window's error");
			_microphoneRecorder.LevelChanged+=level => throw new InvalidOperationException("a window's error");
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(500);
			Assert.AreEqual(TimeSpan.FromMilliseconds(500),_microphoneRecorder.Stop().Length);
		}

		[TestMethod]
		public void Dispose_KeepsTheRecording_Whole() {
			Assert.AreEqual("",_microphoneRecorder.Start("",_path));
			_fakeCapture.Give(200);
			_microphoneRecorder.Dispose();
			Assert.AreEqual(3200,ReadFile().Length);
			Assert.ThrowsExactly<ObjectDisposedException>(() => _microphoneRecorder.Start("",_tempFolder.GetPath("b.wav")));
		}
	}
}
