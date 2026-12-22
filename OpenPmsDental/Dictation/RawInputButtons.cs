// SCRIBE-1b (docs/specs/scribe-1-dictation.md, section 7; docs/port-notes/SCRIBE-1b.md): the buttons of a worn button device, a keyboard or media
// remote to Windows, heard through Raw Input, which says which device a key came from, also while another program is in front. Windows then sends this
// class every key of every keyboard: of a device nobody asked for, only the message's header (the device) is read, never its key; nothing here is ever
// logged; and of what is raised, only what telling repeats needs is kept. It listens only while somebody asked for devices.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	///<summary>Made, used and disposed on the UI thread, where Pressed is raised. One per process: Windows sends a kind of device to one window only.
	///It does not hear while a program run as administrator is in front (Windows' rule).</summary>
	public sealed class RawInputButtons:IDictationButtonSource {
		private readonly IRawInputSystem _rawInputSystem;
		private readonly IDictationDeviceTree _dictationDeviceTree;
		private readonly RawInputPresses _rawInputPresses;
		private readonly RawInputWindow _rawInputWindow;
		///<summary>Each device heard since listening began, known by Windows' handle until it is disconnected. Null: nothing says which it is.</summary>
		private readonly Dictionary<IntPtr,DictationDeviceKey?> _dictionaryDevices=new Dictionary<IntPtr,DictationDeviceKey?>();
		///<summary>The devices asked for; null is all of them.</summary>
		private HashSet<string>? _hashSetDeviceKeys=new HashSet<string>();
		private bool _isListening;
		private bool _isDisposed;

		public event Action<DictationButtonPress>? Pressed;

		public RawInputButtons():this(new RawInputSystem(),new DictationDeviceTree(),TimeProvider.System) {
		}

		public RawInputButtons(IRawInputSystem rawInputSystem,IDictationDeviceTree dictationDeviceTree,TimeProvider timeProvider) {
			_rawInputSystem=rawInputSystem;
			_dictationDeviceTree=dictationDeviceTree;
			_rawInputPresses=new RawInputPresses(timeProvider);
			_rawInputWindow=new RawInputWindow(this);
		}

		///<summary>False when Windows refused, or another part of the program listens to keyboards itself (the log says which): no press will come.</summary>
		public bool IsListening {
			get { return _isListening; }
		}

		///<summary>Every device's presses are asked for (Setup > Dictation learns a button), not the practice's devices alone.</summary>
		public bool IsEveryDevice {
			get { return _hashSetDeviceKeys==null; }
		}

		///<summary>The handle of this class's own window, zero before anything was asked for.</summary>
		public IntPtr Handle {
			get { return _rawInputWindow.Handle; }
		}

		///<summary>Until this is called, and with an empty collection, nothing is listened to at all.</summary>
		public void SetDevices(IReadOnlyCollection<string>? deviceKeys) {
			if(_isDisposed) {
				throw new ObjectDisposedException(nameof(RawInputButtons));
			}
			_hashSetDeviceKeys=deviceKeys==null ? null : new HashSet<string>(deviceKeys,StringComparer.Ordinal);
			_rawInputPresses.Clear(isOnlyLastKept:deviceKeys==null);
			if(deviceKeys!=null && deviceKeys.Count==0) {
				StopListening();
				return;
			}
			if(_isListening) {
				return;
			}
			_rawInputWindow.Create();
			string problem=_rawInputSystem.Register(_rawInputWindow.Handle);
			if(problem!="") {
				ApiLog.Write("Dictation: the buttons cannot be heard: "+problem);
				return;
			}
			_isListening=true;
		}

		public void Dispose() {
			if(_isDisposed) {
				return;
			}
			_isDisposed=true;
			StopListening();
			_rawInputWindow.DestroyHandle();
		}

		private void StopListening() {
			if(_isListening) {
				_isListening=false;
				_rawInputSystem.Unregister(_rawInputWindow.Handle);
			}
			_dictionaryDevices.Clear();
			_rawInputPresses.Clear(isOnlyLastKept:false);
		}

		///<summary>One WM_INPUT message.</summary>
		public void ReadInput(IntPtr handleInput) {
			if(!_isListening || !_rawInputSystem.TryReadHeader(handleInput,out RawInputHeader rawInputHeader) || rawInputHeader.Device==IntPtr.Zero) {
				return;//no device: a program made the key (SendInput), or Windows itself, from a media button already heard
			}
			DictationDeviceKey? dictationDeviceKey=GetDeviceKey(rawInputHeader.Device);
			if(dictationDeviceKey==null || (_hashSetDeviceKeys!=null && !_hashSetDeviceKeys.Contains(dictationDeviceKey.Key))) {
				return;//before its key is read
			}
			byte[]? bytes=_rawInputSystem.Read(handleInput);
			if(bytes==null) {
				return;
			}
			if(rawInputHeader.Type==RawInputHeader.TypeKeyboard) {
				ReadKey(bytes,dictationDeviceKey);
			}
			else if(rawInputHeader.Type==RawInputHeader.TypeHid) {
				ReadReports(bytes,rawInputHeader.Device,dictationDeviceKey);
			}
		}

		private void ReadKey(byte[] bytes,DictationDeviceKey dictationDeviceKey) {
			if(!RawKey.TryRead(bytes,out RawKey rawKey)) {
				return;
			}
			string button=RawInputNames.GetKeyName(rawKey);
			if(button=="") {
				return;
			}
			if(rawKey.IsUp) {
				_rawInputPresses.Up(dictationDeviceKey.Key,button);
			}
			else if(_rawInputPresses.Down(dictationDeviceKey.Key,button)) {
				Raise(dictationDeviceKey,button,RawInputNames.DoesKeyAct(rawKey.VirtualKey));
			}
		}

		private void ReadReports(byte[] bytes,IntPtr handleDevice,DictationDeviceKey dictationDeviceKey) {
			foreach(byte[] report in RawHid.ReadReports(bytes)) {
				IReadOnlyCollection<ushort>? collectionUsages=_rawInputSystem.GetConsumerUsages(handleDevice,report);
				if(collectionUsages==null) {
					continue;
				}
				//A report says which buttons are down now; its first byte is its number, and another number's buttons are not in it.
				string prefix=report[0].ToString("X2")+"/";
				Dictionary<string,ushort> dictionaryDown=new Dictionary<string,ushort>();
				foreach(ushort usage in collectionUsages) {
					dictionaryDown[RawInputNames.GetConsumerName(usage)]=usage;
				}
				_rawInputPresses.UpExcept(dictationDeviceKey.Key,prefix,dictionaryDown.Keys);
				foreach(KeyValuePair<string,ushort> keyValuePair in dictionaryDown) {
					if(_rawInputPresses.Down(dictationDeviceKey.Key,keyValuePair.Key,prefix)) {
						Raise(dictationDeviceKey,keyValuePair.Key,RawInputNames.DoesConsumerAct(keyValuePair.Value));
					}
				}
			}
		}

		private void Raise(DictationDeviceKey dictationDeviceKey,string button,bool doesActElsewhere) {
			Pressed?.Invoke(new DictationButtonPress {
				DeviceKey=dictationDeviceKey.Key,
				IsKeyUnique=dictationDeviceKey.IsKeyUnique,
				DeviceName=dictationDeviceKey.Name,
				Button=button,
				ActsElsewhere=doesActElsewhere,
			});
		}

		///<summary>One WM_INPUT_DEVICE_CHANGE message: a device came or went. Windows can give a new device the handle of one that went.</summary>
		public void ForgetDevice(IntPtr handleDevice) {
			if(_dictionaryDevices.Remove(handleDevice,out DictationDeviceKey? dictationDeviceKey) && dictationDeviceKey!=null) {
				_rawInputPresses.UpAll(dictationDeviceKey.Key);//what was down when it went will send no release
			}
			_rawInputSystem.Forget(handleDevice);
		}

		private DictationDeviceKey? GetDeviceKey(IntPtr handleDevice) {
			if(_dictionaryDevices.TryGetValue(handleDevice,out DictationDeviceKey? dictationDeviceKey)) {
				return dictationDeviceKey;
			}
			string instanceId=DictationDeviceKey.GetInstanceId(_rawInputSystem.GetDevicePath(handleDevice));
			List<DictationDeviceNode> listNodes=instanceId=="" ? new List<DictationDeviceNode>() : _dictationDeviceTree.GetNodes(instanceId);
			dictationDeviceKey=DictationDeviceKey.Get(listNodes,"",_dictationDeviceTree.GetBluetoothName);
			_dictionaryDevices[handleDevice]=dictationDeviceKey;
			return dictationDeviceKey;
		}

		///<summary>A window nobody sees, only for messages.</summary>
		private sealed class RawInputWindow:NativeWindow {
			private const int WM_INPUT_DEVICE_CHANGE=0xFE;
			private const int WM_INPUT=0xFF;
			private static readonly IntPtr _handleMessageOnly=new IntPtr(-3);//HWND_MESSAGE
			private readonly RawInputButtons _rawInputButtons;

			public RawInputWindow(RawInputButtons rawInputButtons) {
				_rawInputButtons=rawInputButtons;
			}

			public void Create() {
				if(Handle==IntPtr.Zero) {
					CreateHandle(new CreateParams { Parent=_handleMessageOnly,Caption="Dictation buttons" });
				}
			}

			protected override void WndProc(ref Message m) {
				if(m.Msg==WM_INPUT) {
					_rawInputButtons.ReadInput(m.LParam);
				}
				else if(m.Msg==WM_INPUT_DEVICE_CHANGE) {
					_rawInputButtons.ForgetDevice(m.LParam);
				}
				base.WndProc(ref m);//Windows frees the input's memory there
			}
		}
	}

	///<summary>Tells a press from a held key's repeats and from a button that bounces. Keeps, of each button that was pressed, only when.</summary>
	public sealed class RawInputPresses {
		public static readonly TimeSpan OncePer=TimeSpan.FromMilliseconds(300);
		///<summary>A held key repeats at least every half second, the first time within one second. A key that is down longer without repeating lost its
		///release (a wireless device out of reach): it counts again.</summary>
		private static readonly TimeSpan _timeSpanRepeat=TimeSpan.FromMilliseconds(1500);

		private readonly TimeProvider _timeProvider;
		private readonly Dictionary<(string deviceKey,string button),Press> _dictionaryPresses=new Dictionary<(string,string),Press>();
		private bool _isOnlyLastKept;

		public RawInputPresses(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		///<summary>How many buttons something is kept of.</summary>
		public int Count {
			get { return _dictionaryPresses.Count; }
		}

		///<summary>isOnlyLastKept: from now on nothing but the last press is kept.</summary>
		public void Clear(bool isOnlyLastKept) {
			_dictionaryPresses.Clear();
			_isOnlyLastKept=isOnlyLastKept;
		}

		///<summary>True when this is a press to raise. report: the number of the media remote's report the button is in, "" for a key.</summary>
		public bool Down(string deviceKey,string button,string report="") {
			long now=_timeProvider.GetTimestamp();
			_dictionaryPresses.TryGetValue((deviceKey,button),out Press? press);
			bool isRepeat=press!=null && press.IsDown && (report!="" || _timeProvider.GetElapsedTime(press.LastDown,now)<_timeSpanRepeat);
			bool isTooSoon=press!=null && _timeProvider.GetElapsedTime(press.LastRaised,now)<OncePer;
			bool isPress=!isRepeat && !isTooSoon;
			if(press==null) {
				if(_isOnlyLastKept) {
					_dictionaryPresses.Clear();
				}
				press=new Press();
				_dictionaryPresses[(deviceKey,button)]=press;
			}
			press.IsDown=true;
			press.LastDown=now;
			press.Report=report;
			if(isPress) {
				press.LastRaised=now;
			}
			return isPress;
		}

		public void Up(string deviceKey,string button) {
			if(_dictionaryPresses.TryGetValue((deviceKey,button),out Press? press)) {
				press.IsDown=false;
			}
		}

		///<summary>The device's buttons of this report that are not among those down now are up.</summary>
		public void UpExcept(string deviceKey,string report,IReadOnlyCollection<string> collectionButtonsDown) {
			foreach(KeyValuePair<(string deviceKey,string button),Press> keyValuePair in _dictionaryPresses) {
				if(keyValuePair.Key.deviceKey==deviceKey && keyValuePair.Value.Report==report && !collectionButtonsDown.Contains(keyValuePair.Key.button)) {
					keyValuePair.Value.IsDown=false;
				}
			}
		}

		public void UpAll(string deviceKey) {
			foreach(KeyValuePair<(string deviceKey,string button),Press> keyValuePair in _dictionaryPresses) {
				if(keyValuePair.Key.deviceKey==deviceKey) {
					keyValuePair.Value.IsDown=false;
				}
			}
		}

		private sealed class Press {
			public bool IsDown;
			public long LastDown;
			public long LastRaised;
			public string Report="";
		}
	}
}
