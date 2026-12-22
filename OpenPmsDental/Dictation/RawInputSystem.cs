// SCRIBE-1b (docs/specs/scribe-1-dictation.md, section 7): Windows' Raw Input functions, behind a seam so RawInputButtons is tested without a keyboard.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace OpenPmsDental {
	///<summary>What RawInputButtons asks of Windows.</summary>
	public interface IRawInputSystem {
		///<summary>Has Windows send the keys and media buttons of every device to the window, also while another program is in front. "" or, for the log,
		///why not.</summary>
		string Register(IntPtr handleWindow);
		///<summary>Ends that, if it is still the window's.</summary>
		void Unregister(IntPtr handleWindow);
		///<summary>Only the header of a WM_INPUT message: the device, not the key. False when there is none.</summary>
		bool TryReadHeader(IntPtr handleInput,out RawInputHeader rawInputHeader);
		///<summary>The whole message, header included; null when there is none.</summary>
		byte[]? Read(IntPtr handleInput);
		///<summary>The path of the device's interface, "" when it has gone.</summary>
		string GetDevicePath(IntPtr handleDevice);
		///<summary>The media buttons (usages of page 0x0C) that are down in a report; null when the report is not one of buttons.</summary>
		IReadOnlyCollection<ushort>? GetConsumerUsages(IntPtr handleDevice,byte[] report);
		///<summary>Forgets what was kept of a device.</summary>
		void Forget(IntPtr handleDevice);
	}

	///<summary>user32's Raw Input and hid.dll's reading of reports. Used on one thread.</summary>
	public sealed class RawInputSystem:IRawInputSystem {
		private const uint RIDEV_REMOVE=0x1;
		private const uint RIDEV_INPUTSINK=0x100;
		private const uint RIDEV_DEVNOTIFY=0x2000;
		private const uint RID_INPUT=0x10000003;
		private const uint RID_HEADER=0x10000005;
		private const uint RIDI_PREPARSEDDATA=0x20000005;
		private const uint RIDI_DEVICENAME=0x20000007;
		private const uint HIDP_STATUS_SUCCESS=0x110000;
		private const uint Failed=0xFFFFFFFF;
		private const int BytesMax=64*1024;
		private const ushort PageConsumer=0x0C;
		///<summary>Keyboards (page 1, usage 6) and media buttons (page 0x0C, usage 1).</summary>
		private static readonly (ushort page,ushort usage)[] _usages=new (ushort,ushort)[] { (1,6),(PageConsumer,1) };
		///<summary>How each media remote's reports are read (Windows' own description of them).</summary>
		private readonly Dictionary<IntPtr,byte[]> _dictionaryPreparsed=new Dictionary<IntPtr,byte[]>();

		public string Register(IntPtr handleWindow) {
			//A process has one registration for a usage, and the last one wins: another window's (a scanner's or signature pad's library) is not taken away.
			foreach(RawInputDevice rawInputDevice in GetRegistered()) {
				if(IsOurs(rawInputDevice) && rawInputDevice.HandleTarget!=handleWindow) {
					return "another part of the program already listens to usage "+rawInputDevice.UsagePage+"/"+rawInputDevice.Usage;
				}
			}
			return RegisterAll(RIDEV_INPUTSINK|RIDEV_DEVNOTIFY,handleWindow);
		}

		public void Unregister(IntPtr handleWindow) {
			bool isOurs=false;
			foreach(RawInputDevice rawInputDevice in GetRegistered()) {
				isOurs|=IsOurs(rawInputDevice) && rawInputDevice.HandleTarget==handleWindow;
			}
			if(isOurs) {
				RegisterAll(RIDEV_REMOVE,IntPtr.Zero);
			}
			_dictionaryPreparsed.Clear();
		}

		private static bool IsOurs(RawInputDevice rawInputDevice) {
			return Array.IndexOf(_usages,(rawInputDevice.UsagePage,rawInputDevice.Usage))>=0;
		}

		private static string RegisterAll(uint flags,IntPtr handleTarget) {
			RawInputDevice[] rawInputDevices=new RawInputDevice[_usages.Length];
			for(int i=0;i<rawInputDevices.Length;i++) {
				rawInputDevices[i]=new RawInputDevice { UsagePage=_usages[i].page,Usage=_usages[i].usage,Flags=flags,HandleTarget=handleTarget };
			}
			if(RegisterRawInputDevices(rawInputDevices,(uint)rawInputDevices.Length,(uint)Marshal.SizeOf<RawInputDevice>())) {
				return "";
			}
			return new Win32Exception(Marshal.GetLastWin32Error()).Message;
		}

		private static RawInputDevice[] GetRegistered() {
			uint size=(uint)Marshal.SizeOf<RawInputDevice>();
			uint count=0;
			GetRegisteredRawInputDevices(null,ref count,size);
			if(count==0 || count>1000) {
				return Array.Empty<RawInputDevice>();
			}
			RawInputDevice[] rawInputDevices=new RawInputDevice[count];
			uint countRead=GetRegisteredRawInputDevices(rawInputDevices,ref count,size);
			if(countRead==Failed) {
				return Array.Empty<RawInputDevice>();
			}
			Array.Resize(ref rawInputDevices,(int)Math.Min(countRead,(uint)rawInputDevices.Length));
			return rawInputDevices;
		}

		public bool TryReadHeader(IntPtr handleInput,out RawInputHeader rawInputHeader) {
			byte[] bytes=new byte[RawInputHeader.Size];
			uint size=(uint)bytes.Length;
			uint countRead=GetRawInputData(handleInput,RID_HEADER,bytes,ref size,(uint)RawInputHeader.Size);
			return RawInputHeader.TryRead(countRead==bytes.Length ? bytes : Array.Empty<byte>(),out rawInputHeader);
		}

		public byte[]? Read(IntPtr handleInput) {
			uint size=0;
			if(GetRawInputData(handleInput,RID_INPUT,null,ref size,(uint)RawInputHeader.Size)!=0 || size<RawInputHeader.Size || size>BytesMax) {
				return null;
			}
			byte[] bytes=new byte[size];
			if(GetRawInputData(handleInput,RID_INPUT,bytes,ref size,(uint)RawInputHeader.Size)!=bytes.Length) {
				return null;
			}
			return bytes;
		}

		public string GetDevicePath(IntPtr handleDevice) {
			uint length=0;//in characters, for this question only
			if(GetRawInputDeviceInfoW(handleDevice,RIDI_DEVICENAME,null,ref length)!=0 || length==0 || length>1000) {
				return "";
			}
			byte[] bytes=new byte[length*sizeof(char)];
			uint count=GetRawInputDeviceInfoW(handleDevice,RIDI_DEVICENAME,bytes,ref length);
			if(count==0 || count==Failed) {
				return "";
			}
			string path=System.Text.Encoding.Unicode.GetString(bytes);
			int index=path.IndexOf('\0');
			return index<0 ? path : path.Substring(0,index);
		}

		public IReadOnlyCollection<ushort>? GetConsumerUsages(IntPtr handleDevice,byte[] report) {
			byte[]? preparsed=GetPreparsed(handleDevice);
			if(preparsed==null) {
				return null;
			}
			UsageAndPage[] usageAndPages=new UsageAndPage[64];
			uint count=(uint)usageAndPages.Length;
			//0: an input report, and every collection in it. It fails for a report of another kind, such as a value.
			if(HidP_GetUsagesEx(0,0,usageAndPages,ref count,preparsed,report,(uint)report.Length)!=HIDP_STATUS_SUCCESS) {
				return null;
			}
			List<ushort> listUsages=new List<ushort>();
			for(int i=0;i<count && i<usageAndPages.Length;i++) {
				if(usageAndPages[i].UsagePage==PageConsumer && usageAndPages[i].Usage!=0) {
					listUsages.Add(usageAndPages[i].Usage);
				}
			}
			return listUsages;
		}

		public void Forget(IntPtr handleDevice) {
			_dictionaryPreparsed.Remove(handleDevice);
		}

		private byte[]? GetPreparsed(IntPtr handleDevice) {
			if(_dictionaryPreparsed.TryGetValue(handleDevice,out byte[]? preparsed)) {
				return preparsed;
			}
			uint size=0;
			if(GetRawInputDeviceInfoW(handleDevice,RIDI_PREPARSEDDATA,null,ref size)!=0 || size==0 || size>BytesMax) {
				return null;
			}
			preparsed=new byte[size];
			uint count=GetRawInputDeviceInfoW(handleDevice,RIDI_PREPARSEDDATA,preparsed,ref size);
			if(count==0 || count==Failed) {
				return null;
			}
			_dictionaryPreparsed[handleDevice]=preparsed;
			return preparsed;
		}

		///<summary>RAWINPUTDEVICE</summary>
		[StructLayout(LayoutKind.Sequential)]
		private struct RawInputDevice {
			public ushort UsagePage;
			public ushort Usage;
			public uint Flags;
			public IntPtr HandleTarget;
		}

		///<summary>USAGE_AND_PAGE</summary>
		[StructLayout(LayoutKind.Sequential)]
		private struct UsageAndPage {
			public ushort Usage;
			public ushort UsagePage;
		}

		[DllImport("user32.dll",ExactSpelling=true,SetLastError=true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool RegisterRawInputDevices([In] RawInputDevice[] rawInputDevices,uint count,uint size);

		[DllImport("user32.dll",ExactSpelling=true,SetLastError=true)]
		private static extern uint GetRegisteredRawInputDevices([In,Out] RawInputDevice[]? rawInputDevices,ref uint count,uint size);

		[DllImport("user32.dll",ExactSpelling=true,SetLastError=true)]
		private static extern uint GetRawInputData(IntPtr handleInput,uint command,[In,Out] byte[]? data,ref uint size,uint sizeHeader);

		[DllImport("user32.dll",ExactSpelling=true,SetLastError=true)]
		private static extern uint GetRawInputDeviceInfoW(IntPtr handleDevice,uint command,[In,Out] byte[]? data,ref uint size);

		[DllImport("hid.dll",ExactSpelling=true)]
		private static extern uint HidP_GetUsagesEx(int reportType,ushort linkCollection,[In,Out] UsageAndPage[] usageAndPages,ref uint count,
			[In] byte[] preparsedData,[In] byte[] report,uint reportLength);
	}
}
