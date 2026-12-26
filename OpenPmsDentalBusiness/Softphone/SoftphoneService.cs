// The softphone as the program holds it (docs/specs/crm.md, sections 4.1.3, 4.1.6 and 13): this workstation's settings, the engine, the
// windows' host, the entry point of click to call (CRM-3c): IsEnabledOnThisWorkstation and Dial; and CRM-3b's providers: who is calling (each
// call's CallerView, kept by its ClientCallKey), the report of the calls placed and answered here, and this workstation's line. The providers
// belong to a sign-in (SetProviders): a result of an earlier sign-in is dropped. One instance, held by the main window; no static state.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Softphone {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	///<summary>What the program's windows do for the service. Called on the UI thread.</summary>
	public interface ISoftphoneWindowHost {
		///<summary>Opens the softphone window, or brings it to the front.</summary>
		void ShowSoftphone();
		///<summary>Shows the incoming-call notice of call (its caller band: SoftphoneService.GetCallerView and CallerViewChanged).</summary>
		void ShowIncomingCall(SoftphoneCall call);
		///<summary>A message for the user (a call that could not be placed).</summary>
		void ShowMessage(string text);
		///<summary>Click to call while a call is up (CRM-3c): the softphone window forward with number in its number box and the line "End or hold
		///the current call, then press Call."; no second call is placed.</summary>
		void ShowNumberWhileBusy(string number);
		///<summary>Click to call of a number with an extension (CRM-3c): the softphone window shows "Extension 45" and Send extension, which sends
		///the digits as tones once the call is connected.</summary>
		void ShowExtension(string extension);
	}

	///<summary>A call's caller band changed (CRM-3b).</summary>
	public sealed class SoftphoneCallerViewEventArgs:EventArgs {
		public SoftphoneCallerViewEventArgs(Guid clientCallKey,CallerView callerView) {
			ClientCallKey=clientCallKey;
			CallerView=callerView;
		}

		public Guid ClientCallKey { get; }
		public CallerView CallerView { get; }
	}

	public sealed class SoftphoneService:IDisposable {
		///<summary>The lookup's bound (crm.md 13.3): after it the band says the lookup did not answer in time; a later answer still shows.</summary>
		public static readonly TimeSpan LookupTimeout=TimeSpan.FromSeconds(3);
		///<summary>How long a call waits for its report to start before it is dialled unreported (crm.md 13.5).</summary>
		public static readonly TimeSpan OutboundReportTimeout=TimeSpan.FromSeconds(2);
		///<summary>How long a dial waits for the API's dial prefix before dialling the number as stored (CRM-3c).</summary>
		public static readonly TimeSpan PrefixTimeout=TimeSpan.FromSeconds(3);
		///<summary>At exit, the time the reports still waiting may take within the softphone's stop (crm.md 13.5).</summary>
		public static readonly TimeSpan ReportsAtStopTimeout=TimeSpan.FromSeconds(2);

		#region Fields
		private readonly string _pathSettings;
		private readonly string _pathAudioSettings;
		private readonly Func<string> _funcLibraryPath;
		private readonly Func<string,ISipLibrary> _funcLoadLibrary;
		private readonly SynchronizationContext? _synchronizationContext;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		private readonly object _lock=new object();
		///<summary>Under _lock: the providers of the sign-in now, and its generation.</summary>
		private ICallerLookup _callerLookup;
		private IPlacedCallReporter _placedCallReporter;
		private ISoftphoneLineSource _lineSource;
		private int _generation;
		///<summary>Under _lock: each call's band and report, by ClientCallKey, until it ends.</summary>
		private readonly Dictionary<Guid,CallTrack> _dictTracks=new Dictionary<Guid,CallTrack>();
		///<summary>Under _lock: the reports on their way (the stop waits for them).</summary>
		private readonly List<Task> _listReportTasks=new List<Task>();
		private ISipLibrary? _sipLibrary;
		private SoftphoneEngine? _engine;
		private SoftphoneSettings _settings=new SoftphoneSettings();
		private string _settingsProblem="";
		#endregion Fields

		///<summary>The engine started or stopped, or the settings were read again.</summary>
		public event EventHandler? StatusChanged;
		///<summary>CRM-3b: a call's caller band changed (raised on the UI thread).</summary>
		public event EventHandler<SoftphoneCallerViewEventArgs>? CallerViewChanged;

		///<param name="pathSettings">softphone.xml (SoftphoneSettingsFile.GetDefaultPath()).</param>
		///<param name="pathAudioSettings">softphone-audio.xml (SoftphoneAudioSettings.GetDefaultPath()).</param>
		///<param name="funcLibraryPath">The full path of opms_sip.dll (SipLibrary.GetDefaultPath).</param>
		///<param name="funcLoadLibrary">Loads it (SipLibrary.Load); the tests give a fake.</param>
		///<param name="synchronizationContext">The UI thread's, where events and the host's calls run.</param>
		public SoftphoneService(string pathSettings,string pathAudioSettings,Func<string> funcLibraryPath,Func<string,ISipLibrary> funcLoadLibrary,
			SynchronizationContext? synchronizationContext,Action<string>? actionLog=null,TimeProvider? timeProvider=null,
			ICallerLookup? callerLookup=null,IPlacedCallReporter? placedCallReporter=null,ISoftphoneLineSource? lineSource=null)
		{
			_pathSettings=pathSettings;
			_pathAudioSettings=pathAudioSettings;
			_funcLibraryPath=funcLibraryPath;
			_funcLoadLibrary=funcLoadLibrary;
			_synchronizationContext=synchronizationContext;
			_actionLog=actionLog??(x => { });
			_timeProvider=timeProvider??TimeProvider.System;
			_callerLookup=callerLookup??new NoCallerLookup();
			_placedCallReporter=placedCallReporter??new NoPlacedCallReporter();
			_lineSource=lineSource??new NoSoftphoneLineSource();
		}

		///<summary>The program's softphone: softphone.xml beside the program, the user's audio file, opms_sip.dll beside the program.</summary>
		public static SoftphoneService CreateDefault(SynchronizationContext? synchronizationContext,Action<string>? actionLog) {
			return new SoftphoneService(SoftphoneSettingsFile.GetDefaultPath(),SoftphoneAudioSettings.GetDefaultPath(),SipLibrary.GetDefaultPath,
				x => SipLibrary.Load(x),synchronizationContext,actionLog);
		}

		#region Properties
		///<summary>Set by the program once its main window is up.</summary>
		public ISoftphoneWindowHost? WindowHost { get; set; }
		public ICallerLookup CallerLookup {
			get {
				lock(_lock) {
					return _callerLookup;
				}
			}
		}
		public IPlacedCallReporter PlacedCallReporter {
			get {
				lock(_lock) {
					return _placedCallReporter;
				}
			}
		}
		public ISoftphoneLineSource LineSource {
			get {
				lock(_lock) {
					return _lineSource;
				}
			}
		}
		///<summary>Moves on each time the providers change (a sign-in, a log off): a lookup's result of an earlier generation is dropped.</summary>
		public int SignInGeneration {
			get {
				lock(_lock) {
					return _generation;
				}
			}
		}
		///<summary>Click to call (CRM-3c): the dial prefix's one home, the OpenPMS API's record of this workstation (owner, 2026-11-30). Set by the
		///program once its main window is up; without the API, no prefix.</summary>
		public ISoftphoneDialPrefixStore DialPrefixStore { get; set; }=new NoSoftphoneDialPrefixStore();
		public string SettingsPath => _pathSettings;
		public string AudioSettingsPath => _pathAudioSettings;
		///<summary>A copy of the settings as last read.</summary>
		public SoftphoneSettings Settings => _settings.Copy();
		///<summary>Why the settings file was refused ("" when it was read or there is none).</summary>
		public string SettingsProblem => _settingsProblem;
		///<summary>The engine, once the softphone has started (null before).</summary>
		public SoftphoneEngine? Engine => _engine;
		public SoftphoneRegistration Registration => _engine?.Registration??SoftphoneRegistration.Off;

		///<summary>True when opms_sip.dll is beside the program.</summary>
		public bool IsInstalled => System.IO.File.Exists(_funcLibraryPath());

		///<summary>True when the softphone is on in this workstation's settings and installed: what CRM-3c's click to call shows itself by.</summary>
		public bool IsEnabledOnThisWorkstation => _settings.IsEnabled && _settingsProblem=="" && IsInstalled;
		#endregion Properties

		#region Providers (CRM-3b)
		///<summary>A sign-in's lookup, reporter and line (CrmHost makes them for each sign-in in which the CRM is there); null for CRM-3a's, which do
		///nothing (log off, the CRM not there). The softphone is not restarted; the generation moves on, so a result of the earlier sign-in is
		///dropped. A call reported by the earlier sign-in sends nothing more (its client refuses for another user, crm.md 13.2).</summary>
		public void SetProviders(ICallerLookup? callerLookup,IPlacedCallReporter? placedCallReporter,ISoftphoneLineSource? lineSource) {
			lock(_lock) {
				_callerLookup=callerLookup??new NoCallerLookup();
				_placedCallReporter=placedCallReporter??new NoPlacedCallReporter();
				_lineSource=lineSource??new NoSoftphoneLineSource();
				_generation++;
			}
		}

		///<summary>The caller band of a call (CallerView.None when it has none or has ended).</summary>
		public CallerView GetCallerView(Guid clientCallKey) {
			lock(_lock) {
				return _dictTracks.TryGetValue(clientCallKey,out CallTrack? callTrack) ? callTrack.CallerView : CallerView.None;
			}
		}

		///<summary>True when the call has a record in the API: Got their number? is offered only for such a call (crm.md 13.4).</summary>
		public bool IsCallReported(Guid clientCallKey) {
			IPlacedCallReporter? placedCallReporter;
			lock(_lock) {
				placedCallReporter=_dictTracks.TryGetValue(clientCallKey,out CallTrack? callTrack) ? callTrack.Reporter : null;
			}
			return placedCallReporter!=null && placedCallReporter.IsReported(clientCallKey);
		}

		///<summary>Got their number? (crm.md 13.4): moves the reported call from a hidden caller to phone, then looks phone up for the band. Returns
		///the problem to show ("" when moved). Never throws for the API's failures.</summary>
		public async Task<string> MoveCallToNumberAsync(Guid clientCallKey,string phone) {
			IPlacedCallReporter? placedCallReporter;
			int generation;
			ICallerLookup callerLookup;
			lock(_lock) {
				placedCallReporter=_dictTracks.TryGetValue(clientCallKey,out CallTrack? callTrack) ? callTrack.Reporter : null;
				generation=_generation;
				callerLookup=_callerLookup;
			}
			if(placedCallReporter==null) {
				return "This call is not reported to the OpenPMS API.";
			}
			string problem=await Task.Run(() => placedCallReporter.MoveToNumberAsync(clientCallKey,phone,CancellationToken.None)).ConfigureAwait(false);
			if(problem=="") {
				LookUpForCall(clientCallKey,phone,0,false,callerLookup,generation);
			}
			return problem;
		}
		#endregion Providers

		#region Settings
		///<summary>Reads softphone.xml again. A refused file is logged and leaves the softphone off.</summary>
		public void LoadSettings() {
			SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(_pathSettings);
			_settings=readResult.Settings;
			_settingsProblem=readResult.Problem;
			if(readResult.IsRefused) {
				_actionLog("Softphone: "+SoftphoneSettingsFile.FileName+" refused, the softphone stays off: "+readResult.Problem);
			}
			RaiseStatusChanged();
		}

		public SoftphoneAudioSettings ReadAudioSettings() {
			SoftphoneAudioSettings audioSettings=SoftphoneAudioSettings.Read(_pathAudioSettings,out string problem);
			if(problem!="") {
				_actionLog("Softphone: "+SoftphoneAudioSettings.FileName+": "+problem);
			}
			return audioSettings;
		}
		#endregion Settings

		#region Start and stop
		///<summary>Starts the softphone when it is on (does nothing when it is off or runs). Throws SoftphoneException (the library refused, the
		///password does not decrypt on this computer), or the load's exceptions (FileNotFoundException, DllNotFoundException,
		///InvalidOperationException).</summary>
		public async Task StartAsync() {
			if(!IsEnabledOnThisWorkstation || _engine!=null && _engine.IsRunning) {
				return;
			}
			if(!_settings.TryGetPassword(out string password)) {
				throw new SoftphoneException("The softphone's password was saved on another computer: type it again in Setup > Manage > Softphone.",0);
			}
			SoftphoneEngine engine=GetEngine();
			SoftphoneEngineOptions options=SoftphoneEngineOptions.FromSettings(_settings,password);
			await engine.StartAsync(options).ConfigureAwait(false);
			await ApplyAudioSettingsAsync(engine,ReadAudioSettings()).ConfigureAwait(false);
			RaiseStatusChanged();
		}

		///<summary>Unregisters and stops the softphone (at most about 3 seconds), then gives the reports still waiting (the calls it ended among them)
		///at most 2 seconds more (crm.md 13.5).</summary>
		public async Task StopAsync() {
			if(_engine!=null) {
				bool wasRunning=_engine.IsRunning;
				await _engine.StopAsync().ConfigureAwait(false);
				RaiseStatusChanged();
				if(wasRunning) {
					Task taskReports=SendReportsAtStopAsync();
					await Task.WhenAny(taskReports,Task.Delay(ReportsAtStopTimeout,_timeProvider)).ConfigureAwait(false);
				}
			}
		}

		///<summary>The engine's last call events are posted to the UI thread: once they have run (a marker posted after them), the reports they
		///started are awaited and the reporter's kept updates sent.</summary>
		private async Task SendReportsAtStopAsync() {
			TaskCompletionSource<bool> taskCompletionSource=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			Post(() => taskCompletionSource.TrySetResult(true));
			await taskCompletionSource.Task.ConfigureAwait(false);
			Task[] arrayTasks;
			lock(_lock) {
				arrayTasks=_listReportTasks.ToArray();
			}
			await Task.WhenAll(arrayTasks).ConfigureAwait(false);
			await PlacedCallReporter.FlushAsync(CancellationToken.None).ConfigureAwait(false);
		}

		///<summary>After the settings were saved: reads them again and starts the softphone with them (or leaves it off).</summary>
		public async Task RestartAsync() {
			await StopAsync().ConfigureAwait(false);
			LoadSettings();
			await StartAsync().ConfigureAwait(false);
		}

		///<summary>The Test button: stops this workstation's softphone (one per program), registers with settings and password, and gives the
		///phone system's answer (at most timeout). The softphone stays stopped: the caller starts it again (RestartAsync).</summary>
		public async Task<SoftphoneRegistration> TestAsync(SoftphoneSettings settings,string password,TimeSpan timeout) {
			await StopAsync().ConfigureAwait(false);
			SoftphoneEngine engine=new SoftphoneEngine(GetLibrary(),null,_timeProvider,_actionLog);
			try {
				SoftphoneEngineOptions options=SoftphoneEngineOptions.FromSettings(settings,password);
				options.IsNullAudio=true;
				await engine.StartAsync(options).ConfigureAwait(false);
				return await engine.WaitForRegistrationAsync(timeout).ConfigureAwait(false);
			}
			finally {
				await engine.StopAsync().ConfigureAwait(false);
			}
		}

		///<summary>Chooses the user's audio devices by name (the Windows default when a name is not found).</summary>
		public async Task ApplyAudioSettingsAsync(SoftphoneEngine engine,SoftphoneAudioSettings audioSettings) {
			if(audioSettings.MicrophoneName=="" && audioSettings.SpeakerName=="") {
				return;
			}
			IReadOnlyList<SoftphoneAudioDevice> listDevices=await engine.GetAudioDevicesAsync().ConfigureAwait(false);
			int capture=SoftphoneAudioSettings.FindIndex(listDevices,audioSettings.MicrophoneName,isInput:true);
			int playback=SoftphoneAudioSettings.FindIndex(listDevices,audioSettings.SpeakerName,isInput:false);
			try {
				await engine.SetAudioDevicesAsync(capture,playback).ConfigureAwait(false);
			}
			catch(SoftphoneException ex) {
				_actionLog("Softphone: the chosen audio devices could not be used: "+ex.Message);
			}
		}

		public void Dispose() {
			_engine?.Dispose();
		}

		private ISipLibrary GetLibrary() {
			return _sipLibrary??=_funcLoadLibrary(_funcLibraryPath());
		}

		private SoftphoneEngine GetEngine() {
			if(_engine==null) {
				_engine=new SoftphoneEngine(GetLibrary(),_synchronizationContext,_timeProvider,_actionLog);
				_engine.IncomingCall+=Engine_IncomingCall;
				_engine.CallChanged+=Engine_CallChanged;
			}
			return _engine;
		}
		#endregion Start and stop

		#region Dial (CRM-3c's entry point)
		///<summary>Click to call: false when the softphone is not on here or number has nothing to dial; otherwise opens or brings forward the
		///softphone window and places the call (a failure is shown in the window). On the UI thread.</summary>
		public bool Dial(string number,long patNum=0) {
			return Dial(new SoftphoneDialRequest(number,patNum));
		}

		///<summary>Click to call (CRM-3c, docs/specs/click-to-call.md, section 5) with digits as dialled (no prefix added), its patient, extension and
		///text.</summary>
		public bool Dial(string digits,long patNum,string extension,string displayText) {
			return Dial(new SoftphoneDialRequest(digits,patNum) { Extension=extension??"",DisplayText=displayText??"" });
		}

		///<summary>A call from a dial request (crm.md 13.5): false when the softphone is not on here or there is nothing to dial. While a call is up no
		///second call is placed: the window comes forward with the number in its number box and says to end or hold the current call. Otherwise
		///the window comes forward and the call is placed (PlaceCallAsync); a failure is shown in the window. On the UI thread.</summary>
		public bool Dial(SoftphoneDialRequest dialRequest) {
			if(!IsEnabledOnThisWorkstation || DialString.Normalize(dialRequest.Number)==null) {
				return false;
			}
			if(IsCallUp()) {
				WindowHost?.ShowNumberWhileBusy(dialRequest.DisplayText=="" ? dialRequest.Number : dialRequest.DisplayText);
				return true;
			}
			WindowHost?.ShowSoftphone();
			if(dialRequest.Extension!="") {
				WindowHost?.ShowExtension(dialRequest.Extension);
			}
			_=PlaceCallAsync(dialRequest).ContinueWith(x => {
				string message=x.Exception?.GetBaseException().Message??"";
				_actionLog("Softphone: a call could not be placed: "+message);
				Post(() => WindowHost?.ShowMessage(message));
			},TaskContinuationOptions.OnlyOnFaulted);
			return true;
		}

		///<summary>True while a call of this softphone has not ended (ringing, connected or on hold).</summary>
		public bool IsCallUp() {
			SoftphoneEngine? engine=_engine;
			if(engine==null || !engine.IsRunning) {
				return false;
			}
			foreach(SoftphoneCall call in engine.Calls) {
				if(!call.IsEnded) {
					return true;
				}
			}
			return false;
		}

		///<summary>Places a call to number (any form a person types: 555-0123, (555) 555-0123, +1 555 555 0123). Throws ArgumentException when it
		///has nothing to dial, SoftphoneException when the softphone is off or the call cannot be placed.</summary>
		public Task<SoftphoneCall> DialAsync(string number,long patNum=0) {
			if(DialString.Normalize(number)==null) {
				throw new ArgumentException("There is no number to dial.",nameof(number));
			}
			return PlaceCallAsync(new SoftphoneDialRequest(number,patNum));
		}

		///<summary>Places the call of dialRequest (crm.md 13.5): its report starts first, bounded to 2 seconds, and the API's dial string is dialled;
		///without a report (the CRM not there, a refusal, no answer in time) the number is dialled at once, with the API's dial prefix for click to
		///call's numbers (read meanwhile, at most 3 seconds) and as typed otherwise. Then who is called is looked up for the band. Throws
		///ArgumentException when there is nothing to dial, SoftphoneException when the softphone is off or the call cannot be placed.</summary>
		public async Task<SoftphoneCall> PlaceCallAsync(SoftphoneDialRequest dialRequest) {
			string? number=DialString.Normalize(dialRequest.Number);
			if(number==null) {
				throw new ArgumentException("There is no number to dial.",nameof(dialRequest));
			}
			SoftphoneEngine? engine=_engine;
			if(engine==null || !engine.IsRunning) {
				throw new SoftphoneException("The softphone is not running.",0);
			}
			IPlacedCallReporter placedCallReporter;
			ICallerLookup callerLookup;
			int generation;
			lock(_lock) {
				placedCallReporter=_placedCallReporter;
				callerLookup=_callerLookup;
				generation=_generation;
			}
			Guid clientCallKey=Guid.NewGuid();
			bool isReporting=!(placedCallReporter is NoPlacedCallReporter);
			Task<string> taskPrefix=dialRequest.Kind==null && !isReporting ? Task.FromResult("") : ReadPrefixAsync();
			SoftphoneDialRequest dialRequestReported=dialRequest;
			if(dialRequest.Kind==null && isReporting) {
				//A typed number that already starts with the workstation's prefix is reported without it, so the API's dial string adds it once
				//(owner, 2026-11-30: "Don't double it"); unreported it is dialled as typed.
				string numberReported=CallNumber.RemoveTypedPrefix(number,await taskPrefix.ConfigureAwait(false));
				if(numberReported!=number) {
					dialRequestReported=new SoftphoneDialRequest(numberReported,dialRequest.PatNum,dialRequest.ContactNum) { Extension=dialRequest.Extension,
						DisplayText=dialRequest.DisplayText };
				}
			}
			string? dialStringApi=await StartOutboundAsync(placedCallReporter,dialRequestReported,clientCallKey).ConfigureAwait(false);
			string? digits=null;
			bool isReported=false;
			if(dialStringApi!=null) {
				digits=DialString.Normalize(dialStringApi);
				if(digits==null) {
					//What the API says to dial is untrusted: refused as a whole, its record ended Failed, and the number dialled as the program makes it.
					_actionLog("Softphone: the OpenPMS API's dial string was refused (not digits, *, # and a leading +); the call is placed unreported ("
						+clientCallKey.ToString("N")+").");
					Report(() => placedCallReporter.EndedAsync(clientCallKey,PlacedCallEndReason.Failed,CancellationToken.None));
				}
				else {
					isReported=true;
				}
			}
			if(digits==null) {
				string prefix=await taskPrefix.ConfigureAwait(false);
				digits=dialRequest.Kind==null ? number : CallNumber.ApplyPrefix(number,prefix,dialRequest.Kind.Value);
			}
			CallTrack callTrack=new CallTrack(SoftphoneCallDirection.Outgoing,generation) { Reporter=isReported ? placedCallReporter : null };
			lock(_lock) {
				_dictTracks[clientCallKey]=callTrack;
			}
			SoftphoneCall call;
			try {
				call=await engine.CallAsync(DialString.ToUri(digits,_settings.Server,_settings.Port,_settings.Transport),number,dialRequest.PatNum,clientCallKey)
					.ConfigureAwait(false);
			}
			catch(SoftphoneException) {
				lock(_lock) {
					_dictTracks.Remove(clientCallKey);
				}
				if(isReported) {
					Report(() => placedCallReporter.EndedAsync(clientCallKey,PlacedCallEndReason.Failed,CancellationToken.None));
				}
				throw;
			}
			if(callerLookup.GetInitialView(number).State==CallerViewState.LookingUp) {
				LookUpForCall(clientCallKey,number,dialRequest.PatNum,true,callerLookup,generation);
			}
			return call;
		}

		///<summary>The reporter's start, on the thread pool, bounded to OutboundReportTimeout: null (dial unreported) when it does not answer in time
		///or fails.</summary>
		private async Task<string?> StartOutboundAsync(IPlacedCallReporter placedCallReporter,SoftphoneDialRequest dialRequest,Guid clientCallKey) {
			if(placedCallReporter is NoPlacedCallReporter) {
				return null;
			}
			//Not disposed: the reporter may still read the token after the time is up (a late create is then ended as Failed).
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			Task<string?> taskStart=Task.Run(() => placedCallReporter.StartOutboundAsync(dialRequest,clientCallKey,cancellationTokenSource.Token));
			Task taskFirst=await Task.WhenAny(taskStart,Task.Delay(OutboundReportTimeout,_timeProvider)).ConfigureAwait(false);
			if(taskFirst!=taskStart) {
				cancellationTokenSource.Cancel();
				_actionLog("Softphone: the OpenPMS API did not record the call within 2 seconds; it is placed unreported ("+clientCallKey.ToString("N")+").");
				_=taskStart.ContinueWith(x => _actionLog("Softphone: a late report failed: "+x.Exception?.GetBaseException().GetType().Name),
					TaskContinuationOptions.OnlyOnFaulted);
				return null;
			}
			try {
				return await taskStart.ConfigureAwait(false);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_actionLog("Softphone: the call's report could not start ("+ex.GetType().Name+"); it is placed unreported ("+clientCallKey.ToString("N")+").");
				return null;
			}
		}

		///<summary>The API's dial prefix for this workstation (CRM-3c), or "" (dialled as stored) when there is none, it is not valid, or the API
		///does not answer within PrefixTimeout. Never throws.</summary>
		private async Task<string> ReadPrefixAsync() {
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			try {
				Task<SoftphoneDialPrefix> taskRead=DialPrefixStore.ReadAsync(cancellationTokenSource.Token);
				Task taskFirst=await Task.WhenAny(taskRead,Task.Delay(PrefixTimeout,_timeProvider)).ConfigureAwait(false);
				if(taskFirst!=taskRead) {
					cancellationTokenSource.Cancel();
					_actionLog("Click to call: the OpenPMS API did not give the dial prefix in time; the number is dialled as stored.");
					return "";
				}
				SoftphoneDialPrefix softphoneDialPrefix=await taskRead.ConfigureAwait(false);
				string prefix=softphoneDialPrefix.PrefixToDial;
				if(!CallNumber.IsValidPrefix(prefix)) {
					_actionLog("Click to call: the OpenPMS API's dial prefix is not 0 to 8 characters of digits, * and #; the number is dialled as stored.");
					return "";
				}
				return prefix;
			}
			catch(Exception ex) when(ex is OperationCanceledException || ex is InvalidOperationException) {
				//The store answers Unreachable rather than throw (ISoftphoneDialPrefixStore.ReadAsync); a dial never fails for want of a prefix.
				_actionLog("Click to call: the dial prefix could not be read ("+ex.GetType().Name+"); the number is dialled as stored.");
				return "";
			}
		}
		#endregion Dial

		#region Who is calling, and the reports (CRM-3b)
		private void Engine_IncomingCall(object? sender,SoftphoneCallEventArgs e) {
			ICallerLookup callerLookup;
			int generation;
			lock(_lock) {
				callerLookup=_callerLookup;
				generation=_generation;
			}
			//Nothing slows answering: the notice opens at once with what the phone system sent, the band with what is known without a request.
			CallerView callerView=callerLookup.GetInitialView(e.Call.Number);
			lock(_lock) {
				_dictTracks[e.Call.ClientCallKey]=new CallTrack(SoftphoneCallDirection.Incoming,generation) { CallerView=callerView };
			}
			WindowHost?.ShowIncomingCall(e.Call);
			if(callerView.State==CallerViewState.LookingUp) {
				LookUpForCall(e.Call.ClientCallKey,e.Call.Number,0,false,callerLookup,generation);
			}
		}

		///<summary>Looks number up on the thread pool for the call's band; after LookupTimeout without an answer the band says so, and an answer that
		///comes later still shows while the call is up. For an outgoing call only an answer that names someone (or a new number) shows.</summary>
		private void LookUpForCall(Guid clientCallKey,string number,long patNumPreferred,bool isOutgoing,ICallerLookup callerLookup,int generation) {
			long timestampStart=_timeProvider.GetTimestamp();
			Task<CallerView> taskLookup=Task.Run(() => callerLookup.LookupAsync(number,patNumPreferred,CancellationToken.None));
			if(!isOutgoing) {
				_=Task.Delay(LookupTimeout,_timeProvider).ContinueWith(x => {
					if(!taskLookup.IsCompleted) {
						Post(() => ApplyCallerView(clientCallKey,generation,CallerView.TimedOut,false));
					}
				},TaskScheduler.Default);
			}
			_=taskLookup.ContinueWith(x => {
				CallerView callerView;
				if(x.IsFaulted || x.IsCanceled) {
					_actionLog("Softphone: the caller could not be looked up ("+(x.Exception?.GetBaseException().GetType().Name??"cancelled")+").");
					callerView=CallerView.Unavailable;
				}
				else {
					callerView=x.Result;
				}
				TimeSpan timeSpanElapsed=_timeProvider.GetElapsedTime(timestampStart);
				_actionLog("Softphone: the caller lookup ended: "+callerView.State+" in "
					+((int)timeSpanElapsed.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture)+" ms.");
				Post(() => ApplyCallerView(clientCallKey,generation,callerView,isOutgoing));
			},TaskScheduler.Default);
		}

		///<summary>On the UI thread: shows a lookup's result unless it belongs to an earlier sign-in, the call has ended, or (the time-out) the answer
		///came first.</summary>
		private void ApplyCallerView(Guid clientCallKey,int generation,CallerView callerView,bool isOutgoing) {
			if(isOutgoing && callerView.IsMessage) {
				return;//an outgoing call shows who is called, never the lookup's own state
			}
			lock(_lock) {
				if(generation!=_generation) {
					return;//user A's lookup never shows on user B's screen (crm.md 13.2)
				}
				if(!_dictTracks.TryGetValue(clientCallKey,out CallTrack? callTrack)) {
					return;//the call has ended
				}
				if(callerView.State==CallerViewState.TimedOut && callTrack.CallerView.State!=CallerViewState.LookingUp) {
					return;//the answer came first
				}
				callTrack.CallerView=callerView;
			}
			CallerViewChanged?.Invoke(this,new SoftphoneCallerViewEventArgs(clientCallKey,callerView));
		}

		///<summary>On the UI thread (or the engine's, without a context): reports a call's answer and end. An incoming call is reported when it is
		///answered here (crm.md 13.12, answer 3); one answered elsewhere is not.</summary>
		private void Engine_CallChanged(object? sender,SoftphoneCallEventArgs e) {
			SoftphoneCall call=e.Call;
			Guid clientCallKey=call.ClientCallKey;
			IPlacedCallReporter? placedCallReporterAnswered=null;
			IPlacedCallReporter? placedCallReporterInbound=null;
			IPlacedCallReporter? placedCallReporterEnded=null;
			string phone="";
			lock(_lock) {
				if(!_dictTracks.TryGetValue(clientCallKey,out CallTrack? callTrack)) {
					return;
				}
				if(call.IsConnected && !callTrack.IsConnectedSeen) {
					callTrack.IsConnectedSeen=true;
					if(call.Direction==SoftphoneCallDirection.Outgoing) {
						placedCallReporterAnswered=callTrack.Reporter;
					}
					else if(call.Direction==SoftphoneCallDirection.Incoming && callTrack.Generation==_generation && !(_placedCallReporter is NoPlacedCallReporter)) {
						callTrack.Reporter=_placedCallReporter;
						placedCallReporterInbound=_placedCallReporter;
						phone=callTrack.CallerView.Phone!="" ? callTrack.CallerView.Phone : call.Number;
					}
				}
				if(call.IsEnded) {
					_dictTracks.Remove(clientCallKey);//the band is dropped with the call (nothing of the match is kept)
					placedCallReporterEnded=callTrack.Reporter;
				}
			}
			if(placedCallReporterAnswered!=null) {
				Report(() => placedCallReporterAnswered.AnsweredAsync(clientCallKey,CancellationToken.None));
			}
			if(placedCallReporterInbound!=null) {
				long patNum=call.PatNum;
				Report(() => placedCallReporterInbound.StartInboundAsync(clientCallKey,phone,patNum,CancellationToken.None));
			}
			if(placedCallReporterEnded!=null) {
				PlacedCallEndReason placedCallEndReason=PlacedCallEnd.From(call.LastCode,call.WasConnected,call.IsEndedHere,call.IsTransferred);
				Report(() => placedCallReporterEnded.EndedAsync(clientCallKey,placedCallEndReason,CancellationToken.None));
			}
		}

		///<summary>Runs a report on the thread pool (never on the engine or UI thread); the stop waits for those on their way.</summary>
		private void Report(Func<Task> funcReport) {
			Task task=Task.Run(funcReport);
			lock(_lock) {
				_listReportTasks.RemoveAll(x => x.IsCompleted);
				_listReportTasks.Add(task);
			}
			_=task.ContinueWith(x => _actionLog("Softphone: a report failed ("+x.Exception?.GetBaseException().GetType().Name+")."),
				TaskContinuationOptions.OnlyOnFaulted);
		}

		///<summary>A call's band and report while it is up.</summary>
		private sealed class CallTrack {
			public CallTrack(SoftphoneCallDirection direction,int generation) {
				Direction=direction;
				Generation=generation;
			}

			public SoftphoneCallDirection Direction { get; }
			///<summary>The sign-in generation the call began in.</summary>
			public int Generation { get; }
			public CallerView CallerView { get; set; }=CallerView.None;
			///<summary>The reporter of the sign-in that reported it, null while it is not reported.</summary>
			public IPlacedCallReporter? Reporter { get; set; }
			public bool IsConnectedSeen { get; set; }
		}
		#endregion Who is calling, and the reports

		private void RaiseStatusChanged() {
			Post(() => StatusChanged?.Invoke(this,EventArgs.Empty));
		}

		private void Post(Action action) {
			if(_synchronizationContext==null) {
				action();
				return;
			}
			try {
				_synchronizationContext.Post(x => action(),null);
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				_actionLog("Softphone: the window is gone: "+ex.Message);
			}
		}
	}
}
