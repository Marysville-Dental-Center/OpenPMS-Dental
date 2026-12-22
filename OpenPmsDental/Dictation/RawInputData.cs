// SCRIBE-1b (docs/specs/scribe-1-dictation.md, section 7): the bytes of Windows' Raw Input (WM_INPUT) read and named: which key or media button went
// down or up. Pure code: no window, no device. The bytes of a media button's report come from the device itself: every length is checked.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;

namespace OpenPmsDental {
	///<summary>RAWINPUTHEADER: what kind of input it is and the device it came from (zero: made by a program, not a device).</summary>
	public struct RawInputHeader {
		public const uint TypeKeyboard=1;
		public const uint TypeHid=2;
		public static readonly int Size=8+2*IntPtr.Size;

		public uint Type;
		public uint SizeAll;
		public IntPtr Device;

		public static bool TryRead(ReadOnlySpan<byte> bytes,out RawInputHeader rawInputHeader) {
			rawInputHeader=new RawInputHeader();
			if(bytes.Length<Size) {
				return false;
			}
			rawInputHeader.Type=BinaryPrimitives.ReadUInt32LittleEndian(bytes);
			rawInputHeader.SizeAll=BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4));
			rawInputHeader.Device=IntPtr.Size==8 ? new IntPtr(BinaryPrimitives.ReadInt64LittleEndian(bytes.Slice(8)))
				: new IntPtr(BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(8)));
			return true;
		}
	}

	///<summary>RAWKEYBOARD: one key going down or up.</summary>
	public struct RawKey {
		private const int Size=16;
		private const ushort FlagBreak=1;
		private const ushort FlagE0=2;
		private const ushort FlagE1=4;

		public ushort MakeCode;
		public ushort VirtualKey;
		public bool IsUp;
		///<summary>The key's code has the prefix E0 (the arrow keys beside the number pad, its Enter) or E1 (Pause).</summary>
		public bool IsExtended;

		///<summary>Reads a whole keyboard message, header included.</summary>
		public static bool TryRead(ReadOnlySpan<byte> bytes,out RawKey rawKey) {
			rawKey=new RawKey();
			if(bytes.Length<RawInputHeader.Size+Size) {
				return false;
			}
			bytes=bytes.Slice(RawInputHeader.Size);
			ushort flags=BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(2));
			rawKey.MakeCode=BinaryPrimitives.ReadUInt16LittleEndian(bytes);
			rawKey.VirtualKey=BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(6));
			rawKey.IsUp=(flags & FlagBreak)!=0;
			rawKey.IsExtended=(flags & (FlagE0|FlagE1))!=0;
			return true;
		}
	}

	///<summary>RAWHID: the reports of a media remote.</summary>
	public static class RawHid {
		private const int ReportBytesMax=1024;
		private const int ReportsMax=64;

		///<summary>The reports of a whole message, header included; none when its lengths are not true.</summary>
		public static List<byte[]> ReadReports(ReadOnlySpan<byte> bytes) {
			List<byte[]> listReports=new List<byte[]>();
			if(bytes.Length<RawInputHeader.Size+8) {
				return listReports;
			}
			bytes=bytes.Slice(RawInputHeader.Size);
			uint size=BinaryPrimitives.ReadUInt32LittleEndian(bytes);
			uint count=BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4));
			bytes=bytes.Slice(8);
			if(size==0 || size>ReportBytesMax || count>ReportsMax || size*count>bytes.Length) {
				return listReports;
			}
			for(int i=0;i<count;i++) {
				listReports.Add(bytes.Slice(i*(int)size,(int)size).ToArray());
			}
			return listReports;
		}
	}

	///<summary>The names buttons are kept by in the API, at most 40 letters, digits and "_.:-", and whether the button does something of its own.</summary>
	public static class RawInputNames {
		private static readonly Dictionary<ushort,string> _dictionaryKeys=new Dictionary<ushort,string> {
			{ 0x03,"Cancel" },{ 0x08,"Backspace" },{ 0x09,"Tab" },{ 0x0C,"Clear" },{ 0x0D,"Enter" },{ 0x13,"Pause" },{ 0x14,"CapsLock" },
			{ 0x1B,"Escape" },{ 0x20,"Space" },{ 0x21,"PageUp" },{ 0x22,"PageDown" },{ 0x23,"End" },{ 0x24,"Home" },{ 0x25,"Left" },{ 0x26,"Up" },
			{ 0x27,"Right" },{ 0x28,"Down" },{ 0x2C,"PrintScreen" },{ 0x2D,"Insert" },{ 0x2E,"Delete" },{ 0x2F,"Help" },{ 0x5D,"Menu" },
			{ 0x5F,"Sleep" },{ 0x6A,"NumMultiply" },{ 0x6B,"NumAdd" },{ 0x6C,"NumSeparator" },{ 0x6D,"NumSubtract" },{ 0x6F,"NumDivide" },
			{ 0x90,"NumLock" },{ 0x91,"ScrollLock" },{ 0xA6,"BrowserBack" },{ 0xA7,"BrowserForward" },{ 0xA8,"BrowserRefresh" },
			{ 0xA9,"BrowserStop" },{ 0xAA,"BrowserSearch" },{ 0xAB,"BrowserFavorites" },{ 0xAC,"BrowserHome" },{ 0xAD,"VolumeMute" },
			{ 0xAE,"VolumeDown" },{ 0xAF,"VolumeUp" },{ 0xB0,"MediaNext" },{ 0xB1,"MediaPrevious" },{ 0xB2,"MediaStop" },
			{ 0xB3,"MediaPlayPause" },{ 0xB4,"LaunchMail" },{ 0xB5,"LaunchMedia" },{ 0xB6,"LaunchApp1" },{ 0xB7,"LaunchApp2" },
		};

		///<summary>The number pad by where the key is, 0x47 to 0x53: its virtual keys change with Num Lock, and the button must not.</summary>
		private static readonly string[] _namesNumberPad=new string[] { "Num7","Num8","Num9","","Num4","Num5","Num6","","Num1","Num2","Num3","Num0",
			"NumDecimal" };

		///<summary>Media buttons Windows itself acts on or passes to the program in front (volume, playing, brightness, sleep, starting programs, the
		///browser's buttons).</summary>
		private static readonly HashSet<ushort> _hashSetConsumerActs=new HashSet<ushort> { 0x30,0x32,0x40,0x41,0x42,0x43,0x44,0x45,0x46,0x6F,0x70,0x8A,
			0x8D,0x9C,0x9D,0xB0,0xB1,0xB2,0xB3,0xB4,0xB5,0xB6,0xB7,0xB8,0xCD,0xCF,0xE2,0xE5,0xE7,0xE9,0xEA };

		///<summary>The key's name ("Key.F13"), or "" for one that is no button: a key held with others (Shift, Ctrl, Alt, Windows), and the codes a
		///keyboard sends around some keys.</summary>
		public static string GetKeyName(RawKey rawKey) {
			ushort virtualKey=rawKey.VirtualKey;
			if((virtualKey>=0x10 && virtualKey<=0x12) || virtualKey==0x5B || virtualKey==0x5C || (virtualKey>=0xA0 && virtualKey<=0xA5)) {
				return "";
			}
			if(virtualKey==0 || virtualKey>=0xFF) {//Windows has no key for the code: it can still be a button
				switch(rawKey.MakeCode) {
					case 0:
					case 0xFF://the keyboard's own "too many keys"
					case 0x1D:
					case 0x2A:
					case 0x36:
					case 0x45:
						return "";
					default:
						return "Key.SC"+(rawKey.IsExtended ? "E0" : "")+rawKey.MakeCode.ToString("X2",CultureInfo.InvariantCulture);
				}
			}
			if(!rawKey.IsExtended && rawKey.MakeCode>=0x47 && rawKey.MakeCode<=0x53 && _namesNumberPad[rawKey.MakeCode-0x47]!="") {
				return "Key."+_namesNumberPad[rawKey.MakeCode-0x47];
			}
			if(virtualKey>=0x60 && virtualKey<=0x69) {
				return "Key.Num"+(char)('0'+virtualKey-0x60);
			}
			if(virtualKey==0x6E) {
				return "Key.NumDecimal";
			}
			if(virtualKey==0x0D && rawKey.IsExtended) {
				return "Key.NumEnter";
			}
			if((virtualKey>='0' && virtualKey<='9') || (virtualKey>='A' && virtualKey<='Z')) {
				return "Key."+(char)virtualKey;
			}
			if(virtualKey>=0x70 && virtualKey<=0x87) {
				return "Key.F"+(virtualKey-0x6F).ToString(CultureInfo.InvariantCulture);
			}
			if(_dictionaryKeys.TryGetValue(virtualKey,out string? name)) {
				return "Key."+name;
			}
			return "Key.VK"+virtualKey.ToString("X2",CultureInfo.InvariantCulture);
		}

		///<summary>False for F13 to F24 and the codes Windows keeps free or has no key for; true for every other key.</summary>
		public static bool DoesKeyAct(ushort virtualKey) {
			return !(virtualKey==0 || virtualKey>=0xFF
				|| (virtualKey>=0x7C && virtualKey<=0x87)//F13 to F24
				|| virtualKey==0x07 || virtualKey==0x0A || virtualKey==0x0B || virtualKey==0x5E
				|| (virtualKey>=0x88 && virtualKey<=0x8F) || (virtualKey>=0x97 && virtualKey<=0x9F) || virtualKey==0xB8 || virtualKey==0xB9
				|| (virtualKey>=0xC1 && virtualKey<=0xDA) || virtualKey==0xE0 || virtualKey==0xE8);
		}

		///<summary>"Consumer.00CD": the usage's number in the HID tables, page 0x0C.</summary>
		public static string GetConsumerName(ushort usage) {
			return "Consumer."+usage.ToString("X4",CultureInfo.InvariantCulture);
		}

		///<summary>True for the buttons Windows or programs act on. From 0x150 on they are tone controls, starting programs and the browser's buttons.</summary>
		public static bool DoesConsumerAct(ushort usage) {
			return _hashSetConsumerActs.Contains(usage) || (usage>=0x150 && usage<=0x155) || (usage>=0x180 && usage<=0x1CF)
				|| (usage>=0x201 && usage<=0x29D);
		}
	}
}
