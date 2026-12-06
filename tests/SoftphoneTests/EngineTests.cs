// The engine with a fake library (docs/specs/crm.md, section 4.1.7): every library call on the engine's own thread, events posted to the
// program's synchronisation context (never sent), no continuation on the engine thread, shutdown ends the thread, a restart works, the
// placed call reported off the engine thread, the CRM-3c entry point. No native code.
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

namespace OpenPmsDentalBusiness.Softphone.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class EngineTests {
		private static readonly TimeSpan Timeout=TimeSpan.FromSeconds(10);

		[TestMethod]
		public async Task EveryLibraryCall_IsOnTheEngineThread_AndEventsArePosted() {
			FakeSipLibrary fake=new FakeSipLibrary();
			RecordingContext context=new RecordingContext();
			using SoftphoneEngine engine=new SoftphoneEngine(fake,context);
			List<SoftphoneRegistrationState> listStates=new List<SoftphoneRegistrationState>();
			engine.RegistrationChanged+=(sender,e) => {
				Assert.AreEqual(context.ThreadId,Environment.CurrentManagedThreadId,"an event handler ran off the program's thread");
				listStates.Add(e.Registration.State);
			};
			await engine.StartAsync(Options());
			Thread? engineThread=engine.EngineThread;
			Assert.IsNotNull(engineThread);
			Assert.AreNotEqual(Environment.CurrentManagedThreadId,engineThread.ManagedThreadId);
			SoftphoneRegistration registration=await engine.WaitForRegistrationAsync(Timeout);
			Assert.AreEqual(SoftphoneRegistrationState.Registered,registration.State);
			SoftphoneCall call=await engine.CallAsync("sip:5550123@pbx.example.com:5061;transport=tls","5550123",patNum:7);
			Assert.AreEqual(SoftphoneCallDirection.Outgoing,call.Direction);
			await WaitUntil(() => engine.Calls.Any(x => x.Status==SoftphoneCallStatus.Connected));
			await engine.HoldAsync(call.CallId);
			await engine.SetMuteAsync(true);
			Assert.IsTrue(engine.IsMuted);
			await engine.HangupAsync(call.CallId);
			await engine.StopAsync();
			context.RunAll();
			Assert.AreEqual(0,context.SendCount,"the engine sent to the program's thread (it may only post)");
			Assert.IsTrue(context.PostCount>0);
			CollectionAssert.Contains(listStates,SoftphoneRegistrationState.Registering);
			CollectionAssert.Contains(listStates,SoftphoneRegistrationState.Registered);
			Assert.AreEqual(SoftphoneRegistrationState.Off,listStates.Last());
			Assert.IsTrue(fake.ThreadIds.Count>0);
			Assert.IsTrue(fake.ThreadIds.All(x => x==engineThread.ManagedThreadId),"a library call ran off the engine thread");
			Assert.IsTrue(engineThread.Join(Timeout),"the engine thread did not end");
			Assert.IsFalse(engine.IsRunning);
			Assert.IsTrue(fake.IsShutDown);
		}

		[TestMethod]
		public async Task ACommand_CompletesWhileTheProgramsThreadIsBusy() {
			//The program's thread is busy (it never pumps its posts while this test waits): the command still completes, because the engine never
			//waits for that thread.
			FakeSipLibrary fake=new FakeSipLibrary();
			RecordingContext context=new RecordingContext();
			using SoftphoneEngine engine=new SoftphoneEngine(fake,context);
			engine.CallChanged+=(sender,e) => { };
			await engine.StartAsync(Options());
			Task<SoftphoneCall> task=engine.CallAsync("sip:5550123@pbx.example.com:5061;transport=tls","5550123");
			Assert.IsTrue(task.Wait(Timeout),"the command waited for the busy program thread");
			Assert.IsTrue(context.PendingCount>0,"the events are queued for the program's thread, not run on the engine thread");
			await engine.StopAsync();
		}

		[TestMethod]
		public async Task Continuations_NeverRunOnTheEngineThread() {
			FakeSipLibrary fake=new FakeSipLibrary();
			using SoftphoneEngine engine=new SoftphoneEngine(fake,null);
			await engine.StartAsync(Options());
			int engineThreadId=engine.EngineThread!.ManagedThreadId;
			int continuationThreadId=0;
			await engine.SetMuteAsync(false).ContinueWith(x => continuationThreadId=Environment.CurrentManagedThreadId,TaskContinuationOptions.ExecuteSynchronously);
			Assert.AreNotEqual(engineThreadId,continuationThreadId);
			await engine.StopAsync();
		}

		[TestMethod]
		public async Task StartRefused_StopsTheEngine_AndAStartAfterWorks() {
			FakeSipLibrary fake=new FakeSipLibrary { TransportStatus=120098 };
			using SoftphoneEngine engine=new SoftphoneEngine(fake,null);
			SoftphoneException exception=await Assert.ThrowsExactlyAsync<SoftphoneException>(() => engine.StartAsync(Options()));
			StringAssert.Contains(exception.Message,"transport");
			await WaitUntil(() => !engine.IsRunning);
			Assert.IsTrue(fake.IsShutDown);
			fake.TransportStatus=0;
			await engine.StartAsync(Options());
			Assert.IsTrue(engine.IsRunning);
			await engine.StopAsync();
			Assert.AreEqual(2,fake.InitCount);
		}

		[TestMethod]
		public async Task CommandsAfterStop_Fail_TheyNeverHang() {
			FakeSipLibrary fake=new FakeSipLibrary();
			using SoftphoneEngine engine=new SoftphoneEngine(fake,null);
			await Assert.ThrowsExactlyAsync<SoftphoneException>(() => engine.CallAsync("sip:5550123@pbx.example.com","5550123"));
			await engine.StartAsync(Options());
			await engine.StopAsync();
			await Assert.ThrowsExactlyAsync<SoftphoneException>(() => engine.SetMuteAsync(true));
		}

		[TestMethod]
		public async Task PlacedCall_CarriesItsKey_AndWhoEndedIt() {
			//CRM-3b: the program's own ID of the call (never the library's reused slot) and whether staff ended it, for the report's end reason.
			FakeSipLibrary fake=new FakeSipLibrary();
			using SoftphoneEngine engine=new SoftphoneEngine(fake,null);
			List<SoftphoneCall> listChanges=new List<SoftphoneCall>();
			engine.CallChanged+=(sender,e) => { lock(listChanges) { listChanges.Add(e.Call); } };
			await engine.StartAsync(Options());
			Guid clientCallKey=Guid.NewGuid();
			SoftphoneCall call=await engine.CallAsync("sip:5550123@pbx.example.com:5061;transport=tls","5550123",patNum:42,clientCallKey:clientCallKey);
			Assert.AreEqual(clientCallKey,call.ClientCallKey);
			await WaitUntil(() => engine.Calls.Any(x => x.Status==SoftphoneCallStatus.Connected));
			await engine.HangupAsync(call.CallId);
			await WaitUntil(() => { lock(listChanges) { return listChanges.Any(x => x.IsEnded); } });
			SoftphoneCall ended;
			lock(listChanges) {
				ended=listChanges.Last(x => x.IsEnded);
			}
			Assert.AreEqual(clientCallKey,ended.ClientCallKey);
			Assert.IsTrue(ended.IsEndedHere);
			Assert.IsTrue(ended.WasConnected);
			Assert.AreEqual(PlacedCallEndReason.HungUp,PlacedCallEnd.From(ended.LastCode,ended.WasConnected,ended.IsEndedHere,ended.IsTransferred));
			SoftphoneCall second=await engine.CallAsync("sip:5550124@pbx.example.com:5061;transport=tls","5550124");
			Assert.AreNotEqual(Guid.Empty,second.ClientCallKey,"a call placed without a key gets one");
			Assert.AreNotEqual(clientCallKey,second.ClientCallKey);
			await engine.StopAsync();
		}

		[TestMethod]
		public async Task Service_Dial_IsTheClickToCallEntryPoint() {
			string folder=Path.Combine(Path.GetTempPath(),"SoftphoneServiceTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			try {
				string pathLibrary=Path.Combine(folder,"opms_sip.dll");
				File.WriteAllBytes(pathLibrary,new byte[] { 0 });//only its existence is looked at: the fake is the library
				FakeSipLibrary fake=new FakeSipLibrary();
				RecordingHost host=new RecordingHost();
				SoftphoneService service=new SoftphoneService(SoftphoneSettingsFile.GetPath(folder),Path.Combine(folder,SoftphoneAudioSettings.FileName),
					() => pathLibrary,x => fake,null) { WindowHost=host };
				service.LoadSettings();
				Assert.IsFalse(service.IsEnabledOnThisWorkstation,"no file: off");
				Assert.IsFalse(service.Dial("555-0123"),"off: click to call does nothing");
				SoftphoneSettings settings=new SoftphoneSettings { IsEnabled=true,Server="pbx.example.com",UserName="frontdesk01" };
				settings.SetPassword("Example-Sip-Secret-0123");
				SoftphoneSettingsFile.Write(service.SettingsPath,settings);
				await service.RestartAsync();
				Assert.IsTrue(service.IsEnabledOnThisWorkstation);
				Assert.IsFalse(service.Dial("call me maybe"),"nothing to dial");
				Assert.AreEqual(0,host.ShowSoftphoneCount);
				Assert.IsTrue(service.Dial("(555) 555-0123",patNum:9));
				Assert.AreEqual(1,host.ShowSoftphoneCount);
				await WaitUntil(() => fake.CallUris.Count>0);
				Assert.AreEqual("sip:5555550123@pbx.example.com:5061;transport=tls",fake.CallUris[0]);
				await WaitUntil(() => service.Engine!.Calls.Any(x => x.PatNum==9));
				await service.StopAsync();
				File.Delete(pathLibrary);
				Assert.IsFalse(service.IsEnabledOnThisWorkstation,"not installed: off");
			}
			finally {
				Directory.Delete(folder,true);
			}
		}

		[TestMethod]
		public async Task IncomingCall_ReachesTheHost_WithTheCallerNumber() {
			FakeSipLibrary fake=new FakeSipLibrary();
			using SoftphoneEngine engine=new SoftphoneEngine(fake,null);
			SoftphoneCall? incoming=null;
			engine.IncomingCall+=(sender,e) => incoming=e.Call;
			await engine.StartAsync(Options());
			fake.Push(new SipEvent(SipEventKind.IncomingCall,2,0,0,0,"\"Jane Example\" <sip:5550142@pbx.example.com>"));
			await WaitUntil(() => incoming!=null);
			Assert.AreEqual("5550142",incoming!.Number);
			Assert.AreEqual("Jane Example",incoming.DisplayName);
			Assert.AreEqual(SoftphoneCallStatus.RingingHere,incoming.Status);
			await engine.DeclineAsync(2);
			Assert.AreEqual(486,fake.LastAnswerCode,"declining here is 486: the other workstations keep ringing");
			await engine.StopAsync();
		}

		private static SoftphoneEngineOptions Options() {
			return new SoftphoneEngineOptions { Server="pbx.example.com",Port=5061,Transport=SipTransportKind.Tls,UserName="frontdesk01",Password="secret",
				IsNullAudio=true };
		}

		private static async Task WaitUntil(Func<bool> condition) {
			DateTime deadline=DateTime.UtcNow+Timeout;
			while(!condition()) {
				if(DateTime.UtcNow>deadline) {
					Assert.Fail("The condition did not come true in time.");
				}
				await Task.Delay(10);
			}
		}

		///<summary>The program's thread: posts are kept until RunAll (this test's thread), sends are counted.</summary>
		private sealed class RecordingContext:SynchronizationContext {
			private readonly ConcurrentQueue<(SendOrPostCallback,object?)> _queue=new ConcurrentQueue<(SendOrPostCallback,object?)>();
			public int ThreadId=Environment.CurrentManagedThreadId;
			public int PostCount;
			public int SendCount;
			public int PendingCount => _queue.Count;

			public override void Post(SendOrPostCallback d,object? state) {
				Interlocked.Increment(ref PostCount);
				_queue.Enqueue((d,state));
			}

			public override void Send(SendOrPostCallback d,object? state) {
				Interlocked.Increment(ref SendCount);
				d(state);
			}

			public void RunAll() {
				ThreadId=Environment.CurrentManagedThreadId;
				while(_queue.TryDequeue(out (SendOrPostCallback callback,object? state) item)) {
					item.callback(item.state);
				}
			}
		}

		private sealed class RecordingHost:ISoftphoneWindowHost {
			public int ShowSoftphoneCount;
			public void ShowSoftphone() { ShowSoftphoneCount++; }
			public void ShowIncomingCall(SoftphoneCall call) { }
			public void ShowMessage(string text) { }
			public readonly List<string> ListBusyNumbers=new List<string>();
			public readonly List<string> ListExtensions=new List<string>();
			public void ShowNumberWhileBusy(string number) { ListBusyNumbers.Add(number); }
			public void ShowExtension(string extension) { ListExtensions.Add(extension); }
		}
	}

	///<summary>A library that answers at once: registration succeeds, a call rings and connects, hold puts the media on hold.</summary>
	internal sealed class FakeSipLibrary:ISipLibrary {
		private readonly ConcurrentQueue<SipEvent> _queue=new ConcurrentQueue<SipEvent>();
		public readonly ConcurrentBag<int> ThreadIds=new ConcurrentBag<int>();
		public readonly List<string> CallUris=new List<string>();
		public int TransportStatus;
		public bool IsShutDown;
		public int InitCount;
		public int LastAnswerCode;
		private int _nextCallId;

		public void Push(SipEvent sipEvent) {
			_queue.Enqueue(sipEvent);
		}

		private void Record() {
			ThreadIds.Add(Environment.CurrentManagedThreadId);
		}

		public int ApiVersion() { return SipApi.Version; }
		public string PjsipVersion() { return "fake"; }
		public string StatusText(int status) { return "fake status "+status; }
		public int Init(int logLevel,bool isNullAudio) { Record(); InitCount++; IsShutDown=false; return 0; }
		public int Shutdown() { Record(); IsShutDown=true; return 0; }
		public int HandleEvents(int msec) { Record(); Thread.Sleep(1); return 0; }

		public int TransportCreate(SipTransportKind kind,int port,string bindAddress,bool verifyServer,out int transportId,out int boundPort) {
			Record();
			transportId=0;
			boundPort=TransportStatus==0 ? 50600 : 0;
			return TransportStatus;
		}

		public int AccountAdd(string server,int port,int transportId,SipTransportKind kind,string user,string password,SipSrtpMode srtpMode,bool secureSignaling,
			bool doRegister,out int accountId)
		{
			Record();
			accountId=0;
			if(doRegister) {
				Push(new SipEvent(SipEventKind.RegistrationState,0,1,200,1,"OK"));
			}
			return 0;
		}

		public int AccountRemove(int accountId) { Record(); return 0; }

		public int AccountSetRegistration(int accountId,bool renew) {
			Record();
			Push(new SipEvent(SipEventKind.RegistrationState,0,renew ? 1 : 0,200,renew ? 1 : 0,"OK"));
			return 0;
		}

		///<summary>CRM-3b: a final status the called side answers with instead of connecting (486 busy, ...); 0: it connects.</summary>
		public int CallRejectCode;

		public int CallMake(int accountId,string uri,out int callId) {
			Record();
			lock(CallUris) {
				CallUris.Add(uri);
			}
			callId=_nextCallId++;
			Push(new SipEvent(SipEventKind.CallState,callId,(int)SipCallState.Calling,0,0,""));
			Push(new SipEvent(SipEventKind.CallState,callId,(int)SipCallState.Early,180,0,"Ringing"));
			if(CallRejectCode!=0) {
				Push(new SipEvent(SipEventKind.CallState,callId,(int)SipCallState.Disconnected,CallRejectCode,0,"Rejected"));
				return 0;
			}
			Push(new SipEvent(SipEventKind.CallState,callId,(int)SipCallState.Confirmed,200,0,"OK"));
			Push(new SipEvent(SipEventKind.CallMedia,callId,(int)SipMediaState.Active,0,1,""));
			return 0;
		}

		///<summary>Answering with 200 connects the call (CRM-3b's answered calls); other codes (486) only decline.</summary>
		public int CallAnswer(int callId,int code) {
			Record();
			LastAnswerCode=code;
			if(code==200) {
				Push(new SipEvent(SipEventKind.CallState,callId,(int)SipCallState.Confirmed,200,0,"OK"));
				Push(new SipEvent(SipEventKind.CallMedia,callId,(int)SipMediaState.Active,0,1,""));
			}
			return 0;
		}

		///<summary>The other side hangs up a call (BYE).</summary>
		public void PushRemoteHangup(int callId) {
			Push(new SipEvent(SipEventKind.CallState,callId,(int)SipCallState.Disconnected,200,0,"Normal call clearing"));
		}

		public int CallHangup(int callId,int code) {
			Record();
			Push(new SipEvent(SipEventKind.CallState,callId,(int)SipCallState.Disconnected,200,0,"Normal call clearing"));
			return 0;
		}

		public int CallHold(int callId) {
			Record();
			Push(new SipEvent(SipEventKind.CallMedia,callId,(int)SipMediaState.LocalHold,0,0,""));
			return 0;
		}

		public int CallUnhold(int callId) { Record(); return 0; }
		public int CallTransfer(int callId,string uri) { Record(); return 0; }
		public int CallDtmf(int callId,string digits) { Record(); return 0; }
		public int SetMute(bool isMuted) { Record(); return 0; }
		public int HangupAll() { Record(); return 0; }
		public IReadOnlyList<SoftphoneAudioDevice> GetAudioDevices() { Record(); return new List<SoftphoneAudioDevice>(); }
		public int SetAudioDevices(int captureIndex,int playbackIndex) { Record(); return 0; }

		public bool PollEvent(out SipEvent sipEvent) {
			Record();
			return _queue.TryDequeue(out sipEvent);
		}
	}
}
