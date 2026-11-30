// The softphone as the program holds it (docs/specs/crm.md, sections 4.1.3 and 4.1.6): this workstation's settings, the engine, the
// windows' host, and the entry point of click to call (CRM-3c): IsEnabledOnThisWorkstation and Dial. One instance, held by the main
// window; no static state.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Softphone {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	///<summary>What the program's windows do for the service. Called on the UI thread.</summary>
	public interface ISoftphoneWindowHost {
		///<summary>Opens the softphone window, or brings it to the front.</summary>
		void ShowSoftphone();
		///<summary>Shows the incoming-call notice of call.</summary>
		void ShowIncomingCall(SoftphoneCall call);
		///<summary>The caller of a ringing call was found (CRM-3b's lookup).</summary>
		void ShowCallerMatch(int callId,SoftphoneCallerMatch callerMatch);
		///<summary>A message for the user (a call that could not be placed).</summary>
		void ShowMessage(string text);
		///<summary>Click to call while a call is up (CRM-3c): the softphone window forward with number in its number box and the line "End or hold
		///the current call, then press Call."; no second call is placed.</summary>
		void ShowNumberWhileBusy(string number);
		///<summary>Click to call of a number with an extension (CRM-3c): the softphone window shows "Extension 45" and Send extension, which sends
		///the digits as tones once the call is connected.</summary>
		void ShowExtension(string extension);
	}

	public sealed class SoftphoneService:IDisposable {
		#region Fields
		private readonly string _pathSettings;
		private readonly string _pathAudioSettings;
		private readonly Func<string> _funcLibraryPath;
		private readonly Func<string,ISipLibrary> _funcLoadLibrary;
		private readonly SynchronizationContext? _synchronizationContext;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		private readonly ICallerLookup _callerLookup;
		private readonly IPlacedCallReporter _placedCallReporter;
		private ISipLibrary? _sipLibrary;
		private SoftphoneEngine? _engine;
		private SoftphoneSettings _settings=new SoftphoneSettings();
		private string _settingsProblem="";
		#endregion Fields

		///<summary>The engine started or stopped, or the settings were read again.</summary>
		public event EventHandler? StatusChanged;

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
			LineSource=lineSource??new NoSoftphoneLineSource();
		}

		///<summary>The program's softphone: softphone.xml beside the program, the user's audio file, opms_sip.dll beside the program.</summary>
		public static SoftphoneService CreateDefault(SynchronizationContext? synchronizationContext,Action<string>? actionLog) {
			return new SoftphoneService(SoftphoneSettingsFile.GetDefaultPath(),SoftphoneAudioSettings.GetDefaultPath(),SipLibrary.GetDefaultPath,
				x => SipLibrary.Load(x),synchronizationContext,actionLog);
		}

		#region Properties
		///<summary>Set by the program once its main window is up.</summary>
		public ISoftphoneWindowHost? WindowHost { get; set; }
		public ISoftphoneLineSource LineSource { get; }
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
				throw new SoftphoneException("The softphone's password was saved on another computer: type it again in Setup > Softphone.",0);
			}
			SoftphoneEngine engine=GetEngine();
			SoftphoneEngineOptions options=SoftphoneEngineOptions.FromSettings(_settings,password);
			await engine.StartAsync(options).ConfigureAwait(false);
			await ApplyAudioSettingsAsync(engine,ReadAudioSettings()).ConfigureAwait(false);
			RaiseStatusChanged();
		}

		///<summary>Unregisters and stops the softphone (at most about 3 seconds).</summary>
		public async Task StopAsync() {
			if(_engine!=null) {
				await _engine.StopAsync().ConfigureAwait(false);
				RaiseStatusChanged();
			}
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
				_engine=new SoftphoneEngine(GetLibrary(),_synchronizationContext,_timeProvider,_actionLog,_placedCallReporter);
				_engine.IncomingCall+=Engine_IncomingCall;
			}
			return _engine;
		}
		#endregion Start and stop

		#region Dial (CRM-3c's entry point)
		///<summary>Click to call: false when the softphone is not on here or number has nothing to dial; otherwise opens or brings forward the
		///softphone window and places the call (a failure is shown in the window). On the UI thread.</summary>
		public bool Dial(string number,long patNum=0) {
			if(!IsEnabledOnThisWorkstation || DialString.Normalize(number)==null) {
				return false;
			}
			WindowHost?.ShowSoftphone();
			_=DialAsync(number,patNum).ContinueWith(x => {
				string message=x.Exception?.GetBaseException().Message??"";
				_actionLog("Softphone: a call could not be placed: "+message);
				Post(() => WindowHost?.ShowMessage(message));
			},TaskContinuationOptions.OnlyOnFaulted);
			return true;
		}

		///<summary>Click to call (CRM-3c, docs/specs/click-to-call.md, section 5): digits (CallNumber's, the dial prefix in front) for patNum.
		///False when the softphone is not on here or there is nothing to dial. While a call is up no second call is placed: the window comes
		///forward with displayText in its number box and says to end or hold the current call. An extension goes to the window, which offers
		///Send extension once the call is connected. On the UI thread.</summary>
		public bool Dial(string digits,long patNum,string extension,string displayText) {
			if(!IsEnabledOnThisWorkstation || DialString.Normalize(digits)==null) {
				return false;
			}
			if(IsCallUp()) {
				WindowHost?.ShowNumberWhileBusy(displayText=="" ? digits : displayText);
				return true;
			}
			if(!Dial(digits,patNum)) {
				return false;
			}
			if(!string.IsNullOrEmpty(extension)) {
				WindowHost?.ShowExtension(extension);
			}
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
			string? digits=DialString.Normalize(number);
			if(digits==null) {
				throw new ArgumentException("There is no number to dial.",nameof(number));
			}
			if(_engine==null || !_engine.IsRunning) {
				throw new SoftphoneException("The softphone is not running.",0);
			}
			return _engine.CallAsync(DialString.ToUri(digits,_settings.Server,_settings.Port,_settings.Transport),digits,patNum);
		}
		#endregion Dial

		private void Engine_IncomingCall(object? sender,SoftphoneCallEventArgs e) {
			WindowHost?.ShowIncomingCall(e.Call);
			if(e.Call.Number=="") {
				return;
			}
			int callId=e.Call.CallId;
			_=Task.Run(() => _callerLookup.LookupAsync(e.Call.Number,CancellationToken.None)).ContinueWith(x => {
				if(x.IsFaulted) {
					_actionLog("Softphone: the caller could not be looked up: "+x.Exception?.GetBaseException().Message);
					return;
				}
				SoftphoneCallerMatch? callerMatch=x.Result;
				if(callerMatch!=null) {
					Post(() => WindowHost?.ShowCallerMatch(callId,callerMatch));
				}
			},TaskScheduler.Default);
		}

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
