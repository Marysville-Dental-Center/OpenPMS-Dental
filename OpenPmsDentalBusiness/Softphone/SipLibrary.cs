// opms_sip.dll loaded by its full path and bound export by export (docs/specs/crm.md, section 4.1.3). The DLL keeps PJSIP's state, so a
// copy of it under another name is another, independent softphone (the tests call one softphone from another that way).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenPmsDentalBusiness.Softphone {
	///<summary>The real opms_sip.dll. Strings go in as UTF-8 (terminated byte arrays) and come back through buffers this class owns; no PJSIP type
	///is declared here (opms_sip.h). The DLL is never unloaded: PJSIP's media thread may still be ending when Shutdown returns.</summary>
	public sealed class SipLibrary:ISipLibrary {
		///<summary>The file name next to the program.</summary>
		public const string FileName="opms_sip.dll";
		private const int TextCapacity=256;

		#region Delegates
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnVoid();
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnInt(int a);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnIntInt(int a,int b);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnBuffer(byte[] buffer,int capacity);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnIntBuffer(int a,byte[] buffer,int capacity);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnIntText(int a,byte[] text);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnTransportCreate(int kind,int port,byte[] bindAddress,int verifyServer,
			out int transportId,out int boundPort);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnAccountAdd(byte[] server,int port,int transportId,int kind,byte[] user,
			byte[] password,int srtpMode,int secureSignaling,int doRegister,out int accountId);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnCallMake(int accountId,byte[] uri,out int callId);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnDeviceInfo(int index,byte[] name,int capacity,out int inputCount,
			out int outputCount);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnPollEvent(out int kind,out int id,out int state,out int code,
			out int extra,byte[] text,int capacity);
		#endregion Delegates

		private readonly FnVoid _apiVersion;
		private readonly FnBuffer _pjsipVersion;
		private readonly FnIntBuffer _statusText;
		private readonly FnIntInt _init;
		private readonly FnVoid _shutdown;
		private readonly FnInt _handleEvents;
		private readonly FnTransportCreate _transportCreate;
		private readonly FnAccountAdd _accountAdd;
		private readonly FnInt _accountRemove;
		private readonly FnIntInt _accountSetRegistration;
		private readonly FnCallMake _callMake;
		private readonly FnIntInt _callAnswer;
		private readonly FnIntInt _callHangup;
		private readonly FnInt _callHold;
		private readonly FnInt _callUnhold;
		private readonly FnIntText _callTransfer;
		private readonly FnIntText _callDtmf;
		private readonly FnInt _setMute;
		private readonly FnVoid _hangupAll;
		private readonly FnVoid _audioDeviceCount;
		private readonly FnDeviceInfo _audioDeviceInfo;
		private readonly FnIntInt _audioSetDevices;
		private readonly FnPollEvent _pollEvent;
		private readonly byte[] _arrayEventText=new byte[TextCapacity];

		///<summary>The DLL's full path.</summary>
		public string Path { get; }

		private SipLibrary(string path,IntPtr handle) {
			Path=path;
			_apiVersion=Bind<FnVoid>(handle,"opms_sip_api_version");
			_pjsipVersion=Bind<FnBuffer>(handle,"opms_sip_pjsip_version");
			_statusText=Bind<FnIntBuffer>(handle,"opms_sip_status_text");
			_init=Bind<FnIntInt>(handle,"opms_sip_init");
			_shutdown=Bind<FnVoid>(handle,"opms_sip_shutdown");
			_handleEvents=Bind<FnInt>(handle,"opms_sip_handle_events");
			_transportCreate=Bind<FnTransportCreate>(handle,"opms_sip_transport_create");
			_accountAdd=Bind<FnAccountAdd>(handle,"opms_sip_account_add");
			_accountRemove=Bind<FnInt>(handle,"opms_sip_account_remove");
			_accountSetRegistration=Bind<FnIntInt>(handle,"opms_sip_account_set_registration");
			_callMake=Bind<FnCallMake>(handle,"opms_sip_call_make");
			_callAnswer=Bind<FnIntInt>(handle,"opms_sip_call_answer");
			_callHangup=Bind<FnIntInt>(handle,"opms_sip_call_hangup");
			_callHold=Bind<FnInt>(handle,"opms_sip_call_hold");
			_callUnhold=Bind<FnInt>(handle,"opms_sip_call_unhold");
			_callTransfer=Bind<FnIntText>(handle,"opms_sip_call_transfer");
			_callDtmf=Bind<FnIntText>(handle,"opms_sip_call_dtmf");
			_setMute=Bind<FnInt>(handle,"opms_sip_set_mute");
			_hangupAll=Bind<FnVoid>(handle,"opms_sip_hangup_all");
			_audioDeviceCount=Bind<FnVoid>(handle,"opms_sip_audio_device_count");
			_audioDeviceInfo=Bind<FnDeviceInfo>(handle,"opms_sip_audio_device_info");
			_audioSetDevices=Bind<FnIntInt>(handle,"opms_sip_audio_set_devices");
			_pollEvent=Bind<FnPollEvent>(handle,"opms_sip_poll_event");
		}

		///<summary>The DLL next to the program (the folder of this assembly).</summary>
		public static string GetDefaultPath() {
			return System.IO.Path.Combine(AppContext.BaseDirectory,FileName);
		}

		///<summary>True when the DLL is next to the program.</summary>
		public static bool IsInstalled() {
			return File.Exists(GetDefaultPath());
		}

		///<summary>Loads the DLL at path (a full path: no search of PATH or the current folder) and checks its interface version. Throws
		///FileNotFoundException, DllNotFoundException (it does not load), EntryPointNotFoundException (an export is missing) or
		///InvalidOperationException (another interface version).</summary>
		public static SipLibrary Load(string path) {
			if(string.IsNullOrEmpty(path) || !System.IO.Path.IsPathFullyQualified(path)) {
				throw new ArgumentException("The softphone library's path must be a full path.",nameof(path));
			}
			if(!File.Exists(path)) {
				throw new FileNotFoundException("The softphone library is not installed.",path);
			}
			IntPtr handle;
			try {
				handle=NativeLibrary.Load(path);
			}
			catch(BadImageFormatException ex) {
				throw new DllNotFoundException("The softphone library is not a 64-bit Windows library: "+ex.Message,ex);
			}
			SipLibrary sipLibrary=new SipLibrary(path,handle);
			int version=sipLibrary.ApiVersion();
			if(version!=SipApi.Version) {
				throw new InvalidOperationException("The softphone library speaks interface version "+version.ToString(System.Globalization.CultureInfo.InvariantCulture)
					+", not "+SipApi.Version.ToString(System.Globalization.CultureInfo.InvariantCulture)+".");
			}
			return sipLibrary;
		}

		private static T Bind<T>(IntPtr handle,string name) where T:Delegate {
			IntPtr address=NativeLibrary.GetExport(handle,name);//throws EntryPointNotFoundException
			return Marshal.GetDelegateForFunctionPointer<T>(address);
		}

		///<summary>A terminated UTF-8 copy of text ("" for null).</summary>
		private static byte[] Utf8(string? text) {
			byte[] arrayText=Encoding.UTF8.GetBytes(text??"");
			byte[] arrayResult=new byte[arrayText.Length+1];
			Buffer.BlockCopy(arrayText,0,arrayResult,0,arrayText.Length);
			return arrayResult;
		}

		///<summary>The terminated UTF-8 text in buffer, broken sequences replaced.</summary>
		private static string FromUtf8(byte[] buffer) {
			int length=Array.IndexOf(buffer,(byte)0);
			if(length<0) {
				length=buffer.Length;
			}
			return Encoding.UTF8.GetString(buffer,0,length);
		}

		public int ApiVersion() {
			return _apiVersion();
		}

		public string PjsipVersion() {
			byte[] buffer=new byte[64];
			_pjsipVersion(buffer,buffer.Length);
			return FromUtf8(buffer);
		}

		public string StatusText(int status) {
			byte[] buffer=new byte[TextCapacity];
			_statusText(status,buffer,buffer.Length);
			return FromUtf8(buffer);
		}

		public int Init(int logLevel,bool isNullAudio) {
			return _init(logLevel,isNullAudio ? 1 : 0);
		}

		public int Shutdown() {
			return _shutdown();
		}

		public int HandleEvents(int msec) {
			return _handleEvents(msec);
		}

		public int TransportCreate(SipTransportKind kind,int port,string bindAddress,bool verifyServer,out int transportId,out int boundPort) {
			return _transportCreate((int)kind,port,Utf8(bindAddress),verifyServer ? 1 : 0,out transportId,out boundPort);
		}

		public int AccountAdd(string server,int port,int transportId,SipTransportKind kind,string user,string password,SipSrtpMode srtpMode,
			bool secureSignaling,bool doRegister,out int accountId)
		{
			byte[] arrayPassword=Utf8(password);
			try {
				return _accountAdd(Utf8(server),port,transportId,(int)kind,Utf8(user),arrayPassword,(int)srtpMode,secureSignaling ? 1 : 0,
					doRegister ? 1 : 0,out accountId);
			}
			finally {
				Array.Clear(arrayPassword,0,arrayPassword.Length);
			}
		}

		public int AccountRemove(int accountId) {
			return _accountRemove(accountId);
		}

		public int AccountSetRegistration(int accountId,bool renew) {
			return _accountSetRegistration(accountId,renew ? 1 : 0);
		}

		public int CallMake(int accountId,string uri,out int callId) {
			return _callMake(accountId,Utf8(uri),out callId);
		}

		public int CallAnswer(int callId,int code) {
			return _callAnswer(callId,code);
		}

		public int CallHangup(int callId,int code) {
			return _callHangup(callId,code);
		}

		public int CallHold(int callId) {
			return _callHold(callId);
		}

		public int CallUnhold(int callId) {
			return _callUnhold(callId);
		}

		public int CallTransfer(int callId,string uri) {
			return _callTransfer(callId,Utf8(uri));
		}

		public int CallDtmf(int callId,string digits) {
			return _callDtmf(callId,Utf8(digits));
		}

		public int SetMute(bool isMuted) {
			return _setMute(isMuted ? 1 : 0);
		}

		public int HangupAll() {
			return _hangupAll();
		}

		public IReadOnlyList<SoftphoneAudioDevice> GetAudioDevices() {
			List<SoftphoneAudioDevice> listDevices=new List<SoftphoneAudioDevice>();
			int count=_audioDeviceCount();
			byte[] buffer=new byte[TextCapacity];
			for(int i=0;i<count && i<64;i++) {
				Array.Clear(buffer,0,buffer.Length);
				if(_audioDeviceInfo(i,buffer,buffer.Length,out int inputCount,out int outputCount)==SipApi.Success) {
					listDevices.Add(new SoftphoneAudioDevice(i,FromUtf8(buffer),inputCount,outputCount));
				}
			}
			return listDevices;
		}

		public int SetAudioDevices(int captureIndex,int playbackIndex) {
			return _audioSetDevices(captureIndex,playbackIndex);
		}

		public bool PollEvent(out SipEvent sipEvent) {
			Array.Clear(_arrayEventText,0,_arrayEventText.Length);
			if(_pollEvent(out int kind,out int id,out int state,out int code,out int extra,_arrayEventText,_arrayEventText.Length)==0) {
				sipEvent=default;
				return false;
			}
			sipEvent=new SipEvent((SipEventKind)kind,id,state,code,extra,FromUtf8(_arrayEventText));
			return true;
		}
	}
}
