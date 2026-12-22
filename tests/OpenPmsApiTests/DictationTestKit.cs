// SCRIBE-1: what the dictation tests share: a recorder that writes a real WAV file of silence and ends as a test says, an event source a test drives,
// a place for work in the background (run at once, or when the test says), and a rig with the fake API, a dictation folder, an outbox and the
// program's log, all in a temporary folder deleted with it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	public sealed class FakeDictationRecorder:IDictationRecorder {
		private string _path="";
		public event Action<float>? LevelChanged;
		public event Action<short[]>? SamplesRecorded;
		public event Action<DictationRecording>? EndedEarly;
		public TimeSpan Elapsed { get; set; }
		public bool IsRecording { get; private set; }
		public bool IsPaused { get; private set; }
		public bool IsDisposed { get; private set; }
		public string DeviceId { get; private set; }="";
		///<summary>What Start answers; "" starts.</summary>
		public string StartProblem { get; set; }="";
		public DictationRecorderEnd EndOfStop { get; set; }=DictationRecorderEnd.Stopped;

		public string Start(string deviceId,string filePath) {
			if(StartProblem!="") {
				return StartProblem;
			}
			DeviceId=deviceId;
			_path=filePath;
			IsRecording=true;
			Elapsed=TimeSpan.FromSeconds(2);
			File.WriteAllBytes(_path,MakeWav(2,isFinished:false));//the lengths are written at the end, as a crash would leave it
			return "";
		}

		///<summary>16 kHz, 16-bit, mono, PCM, seconds long. isFinished false: the header's lengths are still 0.</summary>
		public static byte[] MakeWav(int seconds,bool isFinished=true) {
			using MemoryStream memoryStream=new MemoryStream();
			using BinaryWriter binaryWriter=new BinaryWriter(memoryStream);
			int lengthData=seconds*32000;
			binaryWriter.Write(Encoding.ASCII.GetBytes("RIFF"));
			binaryWriter.Write(isFinished ? lengthData+36 : 0);
			binaryWriter.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
			binaryWriter.Write(16);
			binaryWriter.Write((short)1);
			binaryWriter.Write((short)1);
			binaryWriter.Write(16000);
			binaryWriter.Write(32000);
			binaryWriter.Write((short)2);
			binaryWriter.Write((short)16);
			binaryWriter.Write(Encoding.ASCII.GetBytes("data"));
			binaryWriter.Write(isFinished ? lengthData : 0);
			binaryWriter.Write(new byte[lengthData]);
			binaryWriter.Flush();
			return memoryStream.ToArray();
		}

		public void RaiseLevel(float level) {
			LevelChanged?.Invoke(level);
			SamplesRecorded?.Invoke(new short[1600]);
		}

		///<summary>The microphone is unplugged, or the disk is full.</summary>
		public void EndEarly(DictationRecorderEnd dictationRecorderEnd) {
			IsRecording=false;
			if(dictationRecorderEnd!=DictationRecorderEnd.WriteFailed) {
				File.WriteAllBytes(_path,MakeWav(2));
			}
			EndedEarly?.Invoke(new DictationRecording { FilePath=_path,Length=Elapsed,End=dictationRecorderEnd });
		}

		public void Pause() {
			IsPaused=true;
		}

		public void Resume() {
			IsPaused=false;
		}

		public DictationRecording Stop() {
			IsRecording=false;
			if(EndOfStop==DictationRecorderEnd.Stopped) {
				File.WriteAllBytes(_path,MakeWav(2));
			}
			return new DictationRecording { FilePath=_path,Length=Elapsed,End=EndOfStop,PeakLevel=0.5f };
		}

		public void Cancel() {
			IsRecording=false;
			File.Delete(_path);
		}

		public void Dispose() {
			IsDisposed=true;
		}
	}

	///<summary>The event stream, driven by the test.</summary>
	public sealed class FakeDictationEvents:IDictationEvents {
		private Action<IReadOnlyList<ApiEvent>>? _actionEvents;
		private Action? _actionReread;
		public bool IsConnected { get; set; }=true;

		public bool IsSubscribed {
			get {
				return _actionEvents!=null;
			}
		}

		public IDisposable Subscribe(Action<IReadOnlyList<ApiEvent>> actionEvents,Action actionReread) {
			_actionEvents=actionEvents;
			_actionReread=actionReread;
			return new Subscription(this);
		}

		public void Send(string type,long? key) {
			_actionEvents?.Invoke(new[] { new ApiEvent { EventNum=1,Type=type,Key=key } });
		}

		public void Reset() {
			_actionReread?.Invoke();
		}

		private sealed class Subscription:IDisposable {
			private readonly FakeDictationEvents _fakeDictationEvents;

			public Subscription(FakeDictationEvents fakeDictationEvents) {
				_fakeDictationEvents=fakeDictationEvents;
			}

			public void Dispose() {
				_fakeDictationEvents._actionEvents=null;
				_fakeDictationEvents._actionReread=null;
			}
		}
	}

	public sealed class DictationRig:IDisposable {
		public const long UserNum=7;
		public const long PatNum=12;
		public const long ProcNum=345;
		private readonly string _loggerDirBefore;
		public string FolderTemp { get; }
		public string FolderShare { get; }
		public string FolderOutbox { get; }
		public string FolderLog { get; }
		public FakeApiServer Server { get; }
		public FakeSpeechApi Fake { get; }=new FakeSpeechApi();
		public ApiTransport Transport { get; }
		public ApiSession Session { get; }
		public SpeechClient Client { get; }
		public ManualTimeProvider Clock { get; }=new ManualTimeProvider();
		public FakeDictationEvents Events { get; }=new FakeDictationEvents();
		public List<FakeDictationRecorder> ListRecorders { get; }=new List<FakeDictationRecorder>();
		public string StartProblem { get; set; }="";
		public string Prompt { get; set; }="Dr. Example. Crown, SRP.";
		///<summary>The transport's lines and the flow's.</summary>
		public List<string> ListLog { get; }=new List<string>();
		///<summary>Work in the background waits here for RunBackground while IsHeld; else it runs at once.</summary>
		public Queue<Action> QueueHeld { get; }=new Queue<Action>();
		public bool IsHeld { get; set; }

		public DictationRig() {
			FolderTemp=Path.Combine(Path.GetTempPath(),"OpmsDictation"+Guid.NewGuid().ToString("N"));
			FolderShare=Path.Combine(FolderTemp,"share");
			FolderOutbox=Path.Combine(FolderTemp,"outbox");
			FolderLog=Path.Combine(FolderTemp,"log");
			Directory.CreateDirectory(FolderShare);
			Directory.CreateDirectory(FolderLog);
			_loggerDirBefore=Logger.LoggerDirOverride;
			Logger.CloseLogger();//a log file already open would go on taking the lines
			Logger.LoggerDirOverride=FolderLog;
			Server=ApiTestKit.StartServer();
			Server.Speech=Fake;
			Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
			Client=new SpeechClient(() => Session);
		}

		public FakeDictationRecorder Recorder {
			get {
				return ListRecorders.Last();
			}
		}

		public DictationOutbox MakeOutbox(long userNum=UserNum,string api="api.example.com") {
			return new DictationOutbox(FolderOutbox,api,userNum,Clock,ListLog.Add);
		}

		public DictationFolder MakeFolder() {
			return DictationFolder.ForTests(FolderShare);
		}

		public DictationJobFlow MakeFlow(DictationTarget? dictationTarget=null,SpeechSetup? speechSetup=null) {
			return new DictationJobFlow(new DictationFlowOptions(
				dictationTarget??new DictationTarget(DictationPlaceKind.ProcedureNote,PatNum,ProcNum,words:"Procedure note, #3 D2392, 12/21/2026"),
				speechSetup??SpeechSetup.ForTests(MakeFolder()),Client,MakeOutbox(),() => {
					FakeDictationRecorder fakeDictationRecorder=new FakeDictationRecorder { StartProblem=StartProblem };
					ListRecorders.Add(fakeDictationRecorder);
					return fakeDictationRecorder;
				},UserNum) {
				FuncPrompt=() => Prompt,Events=Events,TimeProvider=Clock,ActionLog=ListLog.Add,
				ActionBackground=x => {
					if(IsHeld) {
						QueueHeld.Enqueue(x);
					}
					else {
						x();
					}
				},
			});
		}

		///<summary>A flow whose recording was sent and waits.</summary>
		public DictationJobFlow MakeWaiting() {
			DictationJobFlow dictationJobFlow=MakeFlow();
			dictationJobFlow.Start("");
			dictationJobFlow.StopAndSend();
			Assert.AreEqual(DictationFlowState.Waiting,dictationJobFlow.State,dictationJobFlow.StatusText);
			return dictationJobFlow;
		}

		///<summary>A flow showing text to check.</summary>
		public DictationJobFlow MakeReady(string text) {
			DictationJobFlow dictationJobFlow=MakeWaiting();
			Fake.Transcribe(dictationJobFlow.Job!.JobNum,text);
			Events.Send("speech.job.transcribed",dictationJobFlow.Job.JobNum);
			Assert.AreEqual(DictationFlowState.Ready,dictationJobFlow.State);
			return dictationJobFlow;
		}

		public void RunBackground() {
			while(QueueHeld.Count>0) {
				QueueHeld.Dequeue()();
			}
		}

		public string[] GetShareFiles() {
			return Directory.GetFiles(FolderShare);
		}

		public string[] GetOutboxFiles() {
			return Directory.Exists(FolderOutbox) ? Directory.GetFiles(FolderOutbox) : Array.Empty<string>();
		}

		public void Dispose() {
			Transport.Dispose();
			Server.Dispose();
			Logger.CloseLogger();
			Logger.LoggerDirOverride=_loggerDirBefore;
			Directory.Delete(FolderTemp,recursive:true);
		}
	}
}
