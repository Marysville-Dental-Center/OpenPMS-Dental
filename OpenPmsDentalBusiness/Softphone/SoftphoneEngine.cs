// The softphone's engine (docs/specs/crm.md, section 4.1.3): one thread of its own is the only one that calls the native library; the
// program queues commands, each a Task that completes off that thread, and gets the library's events on its own thread through the
// SynchronizationContext it gives.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Softphone {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	///<summary>A status code of the library, with its text. The message never holds a password (the library is never given one to report).
	///</summary>
	public sealed class SoftphoneException:Exception {
		public int Status { get; }

		public SoftphoneException(string message,int status):base(message) {
			Status=status;
		}
	}

	///<summary>What the engine starts with. Password is only held until the account is added.</summary>
	public sealed class SoftphoneEngineOptions {
		public string Server { get; set; }="";
		public int Port { get; set; }=SoftphoneSettings.DefaultPortTls;
		public SipTransportKind Transport { get; set; }=SipTransportKind.Tls;
		public string UserName { get; set; }="";
		public string Password { get; set; }="";
		///<summary>False: an account without registration (direct calls; the tests).</summary>
		public bool IsRegister { get; set; }=true;
		public SipSrtpMode SrtpMode { get; set; }=SipSrtpMode.Off;
		///<summary>Offer SRTP only over TLS.</summary>
		public bool IsSecureSignaling { get; set; }=true;
		public bool IsVerifyServer { get; set; }=true;
		///<summary>The local SIP port (0: any free one).</summary>
		public int LocalPort { get; set; }
		///<summary>The local address to bind ("" every address; the tests use 127.0.0.1).</summary>
		public string BindAddress { get; set; }="";
		///<summary>No sound device (the tests).</summary>
		public bool IsNullAudio { get; set; }
		///<summary>PJSIP's log level, 0 to 3.</summary>
		public int LogLevel { get; set; }=2;
		///<summary>Audio device indexes (-1: the Windows default).</summary>
		public int CaptureIndex { get; set; }=-1;
		public int PlaybackIndex { get; set; }=-1;

		///<summary>The options for this workstation's settings.</summary>
		public static SoftphoneEngineOptions FromSettings(SoftphoneSettings settings,string password) {
			return new SoftphoneEngineOptions {
				Server=settings.Server,
				Port=settings.Port,
				Transport=settings.Transport,
				UserName=settings.UserName,
				Password=password??"",
				IsRegister=true,
				//Optional: SRTP offered over TLS only, so its keys never cross the network in clear. Over TCP and UDP the library is told Off: asked
				//for Optional with secure signaling it refuses every call there, out and in (PJSIP_ESESSIONINSECURE), and makes no plain one.
				//Mandatory: what the office chose, over any transport.
				SrtpMode=settings.SrtpMode==SipSrtpMode.Optional && settings.Transport!=SipTransportKind.Tls ? SipSrtpMode.Off : settings.SrtpMode,
				IsSecureSignaling=settings.SrtpMode!=SipSrtpMode.Mandatory,
				IsVerifyServer=settings.VerifyServerCertificate,
			};
		}
	}

	///<summary>One softphone. Thread-safe: every public member may be called from any thread; the commands run in order on the engine's thread.
	///Events are posted to the SynchronizationContext given (the UI thread's), or raised on the engine thread when there is none.</summary>
	public sealed class SoftphoneEngine:IDisposable {
		#region Fields
		private const int PollMsec=10;
		private const int UnregisterWaitMsec=3000;
		private readonly ISipLibrary _sipLibrary;
		private readonly SynchronizationContext? _synchronizationContext;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		private readonly ConcurrentQueue<Action> _queueCommands=new ConcurrentQueue<Action>();
		private readonly AutoResetEvent _autoResetEventCommand=new AutoResetEvent(false);
		private readonly object _lock=new object();
		private Thread? _thread;
		private bool _isAccepting;
		//Engine thread only:
		private bool _isLibraryStarted;
		private bool _isExitRequested;
		private int _accountId=-1;
		private SoftphoneEngineOptions? _options;
		private readonly Dictionary<int,CallRecord> _dictCalls=new Dictionary<int,CallRecord>();
		private string _transferTarget="";
		private TaskCompletionSource<SoftphoneRegistration>? _taskCompletionSourceRegistration;
		//Published:
		private volatile SoftphoneRegistration _registration=SoftphoneRegistration.Off;
		private volatile IReadOnlyList<SoftphoneCall> _listCalls=new List<SoftphoneCall>();
		private volatile bool _isMuted;
		private int _localPort;
		#endregion Fields

		public event EventHandler<SoftphoneRegistrationEventArgs>? RegistrationChanged;
		///<summary>A call changed (placed, ringing, connected, held, ended).</summary>
		public event EventHandler<SoftphoneCallEventArgs>? CallChanged;
		///<summary>The phone system offers a call to this softphone (it rings here).</summary>
		public event EventHandler<SoftphoneCallEventArgs>? IncomingCall;
		public event EventHandler<SoftphoneCallInfoEventArgs>? DtmfReceived;
		public event EventHandler<SoftphoneCallInfoEventArgs>? TransferProgress;

		///<param name="synchronizationContext">Where events are raised (the UI thread's); null: on the engine thread.</param>
		///<param name="actionLog">Gets the library's log lines and the engine's own (no password, no number).</param>
		public SoftphoneEngine(ISipLibrary sipLibrary,SynchronizationContext? synchronizationContext,TimeProvider? timeProvider=null,
			Action<string>? actionLog=null)
		{
			_sipLibrary=sipLibrary??throw new ArgumentNullException(nameof(sipLibrary));
			_synchronizationContext=synchronizationContext;
			_timeProvider=timeProvider??TimeProvider.System;
			_actionLog=actionLog??(x => { });
		}

		#region Properties
		public SoftphoneRegistration Registration => _registration;
		///<summary>The calls now, newest last (ended calls are gone).</summary>
		public IReadOnlyList<SoftphoneCall> Calls => _listCalls;
		public bool IsMuted => _isMuted;
		///<summary>The SIP port this softphone listens on (0 until started).</summary>
		public int LocalPort => Volatile.Read(ref _localPort);

		///<summary>True from StartAsync until StopAsync has finished.</summary>
		public bool IsRunning {
			get {
				lock(_lock) {
					return _isAccepting;
				}
			}
		}

		///<summary>The engine's thread (null when not running): for the tests.</summary>
		public Thread? EngineThread {
			get {
				lock(_lock) {
					return _thread;
				}
			}
		}
		#endregion Properties

		#region Start and stop
		///<summary>Starts the library on the engine's own thread, creates the transport and adds the account (registering when the options say so).
		///Throws SoftphoneException when the library refuses (the engine is stopped again), InvalidOperationException when it runs already.
		///</summary>
		public Task StartAsync(SoftphoneEngineOptions options) {
			if(options==null) {
				throw new ArgumentNullException(nameof(options));
			}
			lock(_lock) {
				if(_thread!=null) {
					throw new InvalidOperationException("The softphone runs already.");
				}
				_isAccepting=true;
				_thread=new Thread(RunThread) { IsBackground=true,Name="Softphone" };
				_thread.Start();
			}
			return Run(() => {
				StartOnThread(options);
				return true;
			});
		}

		///<summary>Ends every call, unregisters (waiting up to 3 seconds for the phone system), shuts the library down and ends the thread. Does
		///nothing when not running.</summary>
		public Task StopAsync() {
			lock(_lock) {
				if(_thread==null || !_isAccepting) {
					return Task.CompletedTask;
				}
			}
			return Run(() => {
				StopOnThread();
				return true;
			});
		}

		///<summary>Completes with the registration once it is no longer Registering (at once when it is not), or with the state then when the
		///timeout comes first.</summary>
		public async Task<SoftphoneRegistration> WaitForRegistrationAsync(TimeSpan timeout) {
			Task<SoftphoneRegistration> task=await Run(() => {
				if(_registration.State!=SoftphoneRegistrationState.Registering) {
					return Task.FromResult(_registration);
				}
				_taskCompletionSourceRegistration??=new TaskCompletionSource<SoftphoneRegistration>(TaskCreationOptions.RunContinuationsAsynchronously);
				return _taskCompletionSourceRegistration.Task;
			}).ConfigureAwait(false);
			Task taskDone=await Task.WhenAny(task,Task.Delay(timeout,_timeProvider)).ConfigureAwait(false);
			return taskDone==task ? await task.ConfigureAwait(false) : _registration;
		}

		public void Dispose() {
			if(IsRunning) {
				//Never waits: the thread is a background thread; StopAsync is the way to unregister before exit.
				_=StopAsync().ContinueWith(x => _actionLog("Softphone: stop on dispose: "+x.Exception?.GetBaseException().Message),
					TaskContinuationOptions.OnlyOnFaulted);
			}
		}

		private void StartOnThread(SoftphoneEngineOptions options) {
			_options=options;
			Check(_sipLibrary.Init(options.LogLevel<0 ? 0 : options.LogLevel>3 ? 3 : options.LogLevel,options.IsNullAudio),"start the softphone library");
			_isLibraryStarted=true;
			try {
				Check(_sipLibrary.TransportCreate(options.Transport,options.LocalPort,options.BindAddress,options.IsVerifyServer,out int transportId,
					out int boundPort),"open the "+options.Transport.ToString().ToUpperInvariant()+" transport");
				Volatile.Write(ref _localPort,boundPort);
				if(!options.IsNullAudio && (options.CaptureIndex>=0 || options.PlaybackIndex>=0)) {
					int status=_sipLibrary.SetAudioDevices(options.CaptureIndex,options.PlaybackIndex);
					if(status!=SipApi.Success) {
						_actionLog("Softphone: the chosen audio devices could not be opened, the Windows defaults are used: "+_sipLibrary.StatusText(status));
					}
				}
				if(options.IsRegister) {
					SetRegistration(new SoftphoneRegistration(SoftphoneRegistrationState.Registering,0,""));
				}
				Check(_sipLibrary.AccountAdd(options.Server,options.Port,transportId,options.Transport,options.UserName,options.Password,options.SrtpMode,
					options.IsSecureSignaling,options.IsRegister,out _accountId),"add the phone system's account");
			}
			catch(SoftphoneException) {
				ShutdownLibrary();
				_isExitRequested=true;
				throw;
			}
			finally {
				options.Password="";//held only until the account has it
			}
		}

		private void StopOnThread() {
			if(_isLibraryStarted) {
				foreach(CallRecord callRecord in _dictCalls.Values) {
					callRecord.IsEndedHere=true;//the program closed with the call up (crm.md 13.5: HungUp)
				}
				_sipLibrary.HangupAll();
				if(_accountId>=0 && _registration.State==SoftphoneRegistrationState.Registered) {
					if(_sipLibrary.AccountSetRegistration(_accountId,false)==SipApi.Success) {
						long deadline=Environment.TickCount64+UnregisterWaitMsec;
						while(_registration.State==SoftphoneRegistrationState.Registered && Environment.TickCount64<deadline) {
							_sipLibrary.HandleEvents(PollMsec);
							DrainEvents();
						}
					}
				}
				ShutdownLibrary();
			}
			_isExitRequested=true;
		}

		private void ShutdownLibrary() {
			if(!_isLibraryStarted) {
				return;
			}
			int status=_sipLibrary.Shutdown();
			if(status!=SipApi.Success) {
				_actionLog("Softphone: shutdown: "+_sipLibrary.StatusText(status));
			}
			_isLibraryStarted=false;
			_accountId=-1;
			Volatile.Write(ref _localPort,0);
			foreach(CallRecord callRecord in _dictCalls.Values.ToList()) {
				callRecord.SipState=SipCallState.Disconnected;
				callRecord.EndedUtc=Now();
				Raise(CallChanged,new SoftphoneCallEventArgs(callRecord.ToCall()));
			}
			_dictCalls.Clear();
			PublishCalls();
			SetRegistration(SoftphoneRegistration.Off);
		}
		#endregion Start and stop

		#region Commands
		///<summary>Calls uri (a sip: address from DialString.ToUri). number and patNum are what the call shows and reports; clientCallKey is the
		///program's own ID of the call (CRM-3b's report), a new one when empty.</summary>
		public Task<SoftphoneCall> CallAsync(string uri,string number,long patNum=0,Guid clientCallKey=default) {
			return Run(() => {
				RequireStarted();
				Check(_sipLibrary.CallMake(_accountId,uri,out int callId),"place the call");
				CallRecord callRecord=new CallRecord(callId,SoftphoneCallDirection.Outgoing,number,"",patNum,Now(),clientCallKey);
				_dictCalls[callId]=callRecord;
				PublishCalls();
				SoftphoneCall call=callRecord.ToCall();
				Raise(CallChanged,new SoftphoneCallEventArgs(call));
				return call;
			});
		}

		public Task AnswerAsync(int callId) {
			return RunCall(callId,x => _sipLibrary.CallAnswer(x,200),"answer the call");
		}

		///<summary>Declines here with 486 Busy Here: the phone system keeps offering the call to the other workstations.</summary>
		public Task DeclineAsync(int callId) {
			return RunCall(callId,x => {
				_dictCalls[x].IsEndedHere=true;
				return _sipLibrary.CallAnswer(x,486);
			},"decline the call");
		}

		public Task HangupAsync(int callId) {
			return RunCall(callId,x => {
				_dictCalls[x].IsEndedHere=true;//staff ended it (crm.md 13.5: HungUp, or NoAnswer before it connected)
				return _sipLibrary.CallHangup(x,0);
			},"end the call");
		}

		public Task HoldAsync(int callId) {
			return RunCall(callId,x => _sipLibrary.CallHold(x),"put the call on hold");
		}

		public Task UnholdAsync(int callId) {
			return RunCall(callId,x => _sipLibrary.CallUnhold(x),"resume the call");
		}

		///<summary>Blind transfer of the other side to uri; this softphone ends its call when the transfer succeeds.</summary>
		public Task TransferAsync(int callId,string uri) {
			return RunCall(callId,x => _sipLibrary.CallTransfer(x,uri),"transfer the call");
		}

		public Task SendDtmfAsync(int callId,string digits) {
			return RunCall(callId,x => _sipLibrary.CallDtmf(x,digits),"send the tones");
		}

		public Task SetMuteAsync(bool isMuted) {
			return Run(() => {
				RequireStarted();
				Check(_sipLibrary.SetMute(isMuted),isMuted ? "mute the microphone" : "unmute the microphone");
				_isMuted=isMuted;
				return true;
			});
		}

		public Task<IReadOnlyList<SoftphoneAudioDevice>> GetAudioDevicesAsync() {
			return Run(() => {
				RequireStarted();
				return _sipLibrary.GetAudioDevices();
			});
		}

		public Task SetAudioDevicesAsync(int captureIndex,int playbackIndex) {
			return Run(() => {
				RequireStarted();
				Check(_sipLibrary.SetAudioDevices(captureIndex,playbackIndex),"use the audio devices");
				return true;
			});
		}

		///<summary>Registers again (the phone system restarted, the network came back).</summary>
		public Task RegisterAgainAsync() {
			return Run(() => {
				RequireStarted();
				if(_accountId<0 || _options==null || !_options.IsRegister) {
					return false;
				}
				SetRegistration(new SoftphoneRegistration(SoftphoneRegistrationState.Registering,0,""));
				Check(_sipLibrary.AccountSetRegistration(_accountId,true),"register");
				return true;
			});
		}

		private Task RunCall(int callId,Func<int,int> func,string what) {
			return Run(() => {
				RequireStarted();
				if(!_dictCalls.ContainsKey(callId)) {
					throw new SoftphoneException("The call has ended.",0);
				}
				Check(func(callId),what);
				return true;
			});
		}

		private void RequireStarted() {
			if(!_isLibraryStarted) {
				throw new SoftphoneException("The softphone is not running.",0);
			}
		}

		private void Check(int status,string what) {
			if(status!=SipApi.Success) {
				throw new SoftphoneException("The softphone could not "+what+": "+_sipLibrary.StatusText(status)+" ("+status.ToString(System.Globalization.CultureInfo.InvariantCulture)+")",status);
			}
		}

		///<summary>Queues func for the engine thread. The task's continuations never run on the engine thread.</summary>
		private Task<T> Run<T>(Func<T> func) {
			TaskCompletionSource<T> taskCompletionSource=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
			lock(_lock) {
				if(_thread==null || !_isAccepting) {
					taskCompletionSource.SetException(new SoftphoneException("The softphone is not running.",0));
					return taskCompletionSource.Task;
				}
				_queueCommands.Enqueue(() => {
					try {
						taskCompletionSource.SetResult(func());
					}
					catch(SoftphoneException ex) {
						taskCompletionSource.SetException(ex);
					}
					catch(Exception ex) when(ex is InvalidOperationException || ex is ArgumentException || ex is System.Runtime.InteropServices.SEHException) {
						taskCompletionSource.SetException(ex);
					}
				});
			}
			_autoResetEventCommand.Set();
			return taskCompletionSource.Task;
		}
		#endregion Commands

		#region Engine thread
		private void RunThread() {
			while(true) {
				while(_queueCommands.TryDequeue(out Action? action)) {
					action();
					if(_isExitRequested) {
						break;
					}
				}
				if(_isExitRequested) {
					break;
				}
				if(_isLibraryStarted) {
					int handled=_sipLibrary.HandleEvents(PollMsec);
					if(handled<0) {
						_autoResetEventCommand.WaitOne(PollMsec);//a library error: never spin
					}
					DrainEvents();
				}
				else {
					_autoResetEventCommand.WaitOne(50);
				}
			}
			//Under the lock, so a StartAsync that follows gets a clean engine and a thread of its own.
			lock(_lock) {
				_isAccepting=false;
				//Commands queued while the thread ended fail rather than wait forever (RequireStarted throws: the task fails).
				while(_queueCommands.TryDequeue(out Action? action)) {
					action();
				}
				_isExitRequested=false;
				_thread=null;
			}
		}

		private void DrainEvents() {
			for(int i=0;i<256 && _sipLibrary.PollEvent(out SipEvent sipEvent);i++) {
				HandleEvent(sipEvent);
			}
		}

		private void HandleEvent(SipEvent sipEvent) {
			switch(sipEvent.Kind) {
				case SipEventKind.Log:
					_actionLog("PJSIP: "+sipEvent.Text.TrimEnd());
					return;
				case SipEventKind.RegistrationState:
					if(sipEvent.State==1) {
						SetRegistration(new SoftphoneRegistration(SoftphoneRegistrationState.Registered,sipEvent.Code,sipEvent.Text));
					}
					else if(sipEvent.Extra==0 && sipEvent.Code/100==2) {
						SetRegistration(new SoftphoneRegistration(SoftphoneRegistrationState.Unregistered,sipEvent.Code,sipEvent.Text));
					}
					else {
						SetRegistration(new SoftphoneRegistration(SoftphoneRegistrationState.Failed,sipEvent.Code,sipEvent.Text));
					}
					return;
				case SipEventKind.IncomingCall: {
						CallerId.Parse(sipEvent.Text,out string number,out string displayName);
						CallRecord callRecord=new CallRecord(sipEvent.Id,SoftphoneCallDirection.Incoming,number,displayName,0,Now());
						callRecord.SipState=SipCallState.Incoming;
						callRecord.IsRemoteRole=true;
						_dictCalls[sipEvent.Id]=callRecord;
						PublishCalls();
						SoftphoneCall call=callRecord.ToCall();
						Raise(IncomingCall,new SoftphoneCallEventArgs(call));
						Raise(CallChanged,new SoftphoneCallEventArgs(call));
						return;
					}
				case SipEventKind.CallState:
					HandleCallState(sipEvent);
					return;
				case SipEventKind.CallMedia:
					if(_dictCalls.TryGetValue(sipEvent.Id,out CallRecord? callRecordMedia)) {
						callRecordMedia.MediaState=(SipMediaState)sipEvent.State;
						callRecordMedia.IsSecure=sipEvent.Extra==1;
						PublishCalls();
						Raise(CallChanged,new SoftphoneCallEventArgs(callRecordMedia.ToCall()));
					}
					return;
				case SipEventKind.Dtmf:
					Raise(DtmfReceived,new SoftphoneCallInfoEventArgs(sipEvent.Id,(char)sipEvent.Code,0,false));
					return;
				case SipEventKind.TransferRequest:
					_transferTarget=sipEvent.Text;
					return;
				case SipEventKind.TransferStatus:
					Raise(TransferProgress,new SoftphoneCallInfoEventArgs(sipEvent.Id,'\0',sipEvent.Code,sipEvent.State==1));
					if(sipEvent.State==1 && sipEvent.Code/100==2 && _dictCalls.TryGetValue(sipEvent.Id,out CallRecord? callRecordTransferred)) {
						callRecordTransferred.IsTransferred=true;
						callRecordTransferred.IsEndedHere=true;
						_sipLibrary.CallHangup(sipEvent.Id,0);//the blind transfer is done: this side leaves
					}
					return;
			}
		}

		private void HandleCallState(SipEvent sipEvent) {
			SipCallState sipCallState=(SipCallState)sipEvent.State;
			if(!_dictCalls.TryGetValue(sipEvent.Id,out CallRecord? callRecord)) {
				//A call this softphone did not place or receive: the one a transfer request made it place.
				CallerId.Parse(_transferTarget,out string number,out string displayName);
				_transferTarget="";
				callRecord=new CallRecord(sipEvent.Id,sipEvent.Extra==1 ? SoftphoneCallDirection.Incoming : SoftphoneCallDirection.Transferred,number,
					displayName,0,Now());
				callRecord.IsRemoteRole=sipEvent.Extra==1;
				_dictCalls[sipEvent.Id]=callRecord;
			}
			callRecord.SipState=sipCallState;
			callRecord.LastCode=sipEvent.Code;
			callRecord.LastReason=sipEvent.Text;
			if(sipCallState==SipCallState.Confirmed && callRecord.ConnectedUtc==DateTime.MinValue) {
				callRecord.ConnectedUtc=Now();
			}
			if(sipCallState!=SipCallState.Disconnected) {
				PublishCalls();
				Raise(CallChanged,new SoftphoneCallEventArgs(callRecord.ToCall()));
				return;
			}
			callRecord.EndedUtc=Now();
			_dictCalls.Remove(sipEvent.Id);//the library reuses call ids
			PublishCalls();
			//CRM-3b: the service reports the end from this event, on the thread pool (never on the engine thread).
			Raise(CallChanged,new SoftphoneCallEventArgs(callRecord.ToCall()));
		}

		private void SetRegistration(SoftphoneRegistration registration) {
			_registration=registration;
			if(registration.State!=SoftphoneRegistrationState.Registering && _taskCompletionSourceRegistration!=null) {
				_taskCompletionSourceRegistration.TrySetResult(registration);
				_taskCompletionSourceRegistration=null;
			}
			Raise(RegistrationChanged,new SoftphoneRegistrationEventArgs(registration));
		}

		private void PublishCalls() {
			_listCalls=_dictCalls.Values.OrderBy(x => x.StartedUtc).ThenBy(x => x.CallId).Select(x => x.ToCall()).ToList();
		}

		private DateTime Now() {
			return _timeProvider.GetUtcNow().UtcDateTime;
		}

		///<summary>Raises the event on the program's thread (posted, never sent: the engine thread never waits for the UI thread). A post that fails
		///(the window is gone) and a handler that throws without a context are logged, never thrown on the engine thread.</summary>
		private void Raise<T>(EventHandler<T>? eventHandler,T args) where T:EventArgs {
			if(eventHandler==null) {
				return;
			}
			if(_synchronizationContext==null) {
				try {
					eventHandler(this,args);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_actionLog("Softphone: an event handler failed: "+ex.Message);
				}
				return;
			}
			try {
				_synchronizationContext.Post(x => eventHandler(this,args),null);
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				_actionLog("Softphone: an event could not reach the window: "+ex.Message);
			}
		}
		#endregion Engine thread

		///<summary>The engine thread's own record of a call.</summary>
		private sealed class CallRecord {
			public readonly int CallId;
			public readonly SoftphoneCallDirection Direction;
			public readonly string Number;
			public readonly string DisplayName;
			public readonly long PatNum;
			public readonly DateTime StartedUtc;
			///<summary>CRM-3b: the program's own ID of the call, for its report (the library's call id is reused).</summary>
			public readonly Guid ClientCallKey;
			public SipCallState SipState=SipCallState.Calling;
			public SipMediaState MediaState=SipMediaState.None;
			public bool IsSecure;
			public bool IsRemoteRole;
			public int LastCode;
			public string LastReason="";
			public DateTime ConnectedUtc=DateTime.MinValue;
			public DateTime EndedUtc=DateTime.MinValue;
			///<summary>Staff ended or declined it here, or the program closed with it up.</summary>
			public bool IsEndedHere;
			///<summary>A blind transfer of it succeeded.</summary>
			public bool IsTransferred;

			public CallRecord(int callId,SoftphoneCallDirection direction,string number,string displayName,long patNum,DateTime startedUtc,
				Guid clientCallKey=default)
			{
				CallId=callId;
				Direction=direction;
				Number=number??"";
				DisplayName=displayName??"";
				PatNum=patNum;
				StartedUtc=startedUtc;
				ClientCallKey=clientCallKey==Guid.Empty ? Guid.NewGuid() : clientCallKey;
			}

			public SoftphoneCallStatus GetStatus() {
				switch(SipState) {
					case SipCallState.Disconnected:
						return SoftphoneCallStatus.Ended;
					case SipCallState.Confirmed:
						if(MediaState==SipMediaState.LocalHold) {
							return SoftphoneCallStatus.OnHold;
						}
						if(MediaState==SipMediaState.RemoteHold) {
							return SoftphoneCallStatus.HeldByOtherSide;
						}
						return SoftphoneCallStatus.Connected;
					case SipCallState.Connecting:
						return SoftphoneCallStatus.Connecting;
					case SipCallState.Incoming:
						return SoftphoneCallStatus.RingingHere;
					case SipCallState.Early:
						if(IsRemoteRole) {
							return SoftphoneCallStatus.RingingHere;
						}
						return LastCode==180 || LastCode==183 ? SoftphoneCallStatus.RingingRemote : SoftphoneCallStatus.Calling;
					default:
						return SoftphoneCallStatus.Calling;
				}
			}

			public SoftphoneCall ToCall() {
				return new SoftphoneCall(CallId,Direction,GetStatus(),Number,DisplayName,IsSecure,LastCode,LastReason,PatNum,StartedUtc,ConnectedUtc,EndedUtc,
					ClientCallKey,IsEndedHere,IsTransferred);
			}
		}
	}
}
