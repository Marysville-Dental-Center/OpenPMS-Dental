// The buttons (SCRIBE-1b) from Raw Input's bytes, with made-up devices: names, repeats, the 300 ms rule, and that the keys of a device nobody asked
// for are not even read. No real keyboard is listened to.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Speech;

namespace DictationTests {
	internal sealed class FakeTimeProvider:TimeProvider {
		private long _milliseconds=1000;

		public override long TimestampFrequency { get { return 1000; } }

		public override long GetTimestamp() {
			return _milliseconds;
		}

		public void Advance(int milliseconds) {
			_milliseconds+=milliseconds;
		}
	}

	///<summary>Windows with devices the test makes up. The handle of a message is its place in the list.</summary>
	internal sealed class FakeRawInputSystem:IRawInputSystem {
		private readonly List<byte[]> _listMessages=new List<byte[]>();
		public readonly Dictionary<IntPtr,string> DictionaryPaths=new Dictionary<IntPtr,string>();
		public string Problem="";
		public bool IsRegistered;
		public int CountRegistered;
		///<summary>Messages whose key was read, not only their header.</summary>
		public int CountRead;

		public IntPtr Add(byte[] bytes) {
			_listMessages.Add(bytes);
			return new IntPtr(_listMessages.Count);
		}

		public string Register(IntPtr handleWindow) {
			CountRegistered++;
			IsRegistered=Problem=="" && handleWindow!=IntPtr.Zero;
			return Problem;
		}

		public void Unregister(IntPtr handleWindow) {
			IsRegistered=false;
		}

		public bool TryReadHeader(IntPtr handleInput,out RawInputHeader rawInputHeader) {
			return RawInputHeader.TryRead(_listMessages[(int)handleInput-1],out rawInputHeader);
		}

		public byte[]? Read(IntPtr handleInput) {
			CountRead++;
			return _listMessages[(int)handleInput-1];
		}

		public string GetDevicePath(IntPtr handleDevice) {
			return DictionaryPaths.TryGetValue(handleDevice,out string? path) ? path : "";
		}

		///<summary>These made-up reports are a number, then usages of two bytes; number 9 is a report without buttons.</summary>
		public IReadOnlyCollection<ushort>? GetConsumerUsages(IntPtr handleDevice,byte[] report) {
			if(report[0]==9) {
				return null;
			}
			return Enumerable.Range(0,(report.Length-1)/2).Select(x => BitConverter.ToUInt16(report,1+x*2)).Where(x => x!=0).ToList();
		}

		public void Forget(IntPtr handleDevice) {
		}
	}

	internal sealed class FakeDeviceTree:IDictationDeviceTree {
		public string GetBluetoothName(string address) {
			return "";
		}

		public List<DictationDeviceNode> GetNodes(string instanceId) {
			if(instanceId=="") {
				return new List<DictationDeviceNode>();
			}
			return new List<DictationDeviceNode> { new DictationDeviceNode { InstanceId=instanceId,FriendlyName="Remote "+instanceId.Split('\\').Last() } };
		}
	}

	[TestClass]
	public class RawInputTests {
		private static readonly IntPtr _handleRemote=new IntPtr(0x10001);
		private static readonly IntPtr _handleKeyboard=new IntPtr(0x20002);
		private const string KeyRemote="usb:1111:2222:aa11";
		private const string KeyKeyboard="usb:3333:4444:bb22";
		private readonly FakeRawInputSystem _fakeRawInputSystem=new FakeRawInputSystem();
		private readonly FakeTimeProvider _fakeTimeProvider=new FakeTimeProvider();
		private readonly List<DictationButtonPress> _listPresses=new List<DictationButtonPress>();
		private RawInputButtons _rawInputButtons=null!;

		[TestInitialize]
		public void Initialize() {
			_fakeRawInputSystem.DictionaryPaths[_handleRemote]=@"\\?\USB#VID_1111&PID_2222#AA11#{884b96c3-56ef-11d1-bc8c-00a0c91405dd}";
			_fakeRawInputSystem.DictionaryPaths[_handleKeyboard]=@"\\?\USB#VID_3333&PID_4444#BB22#{884b96c3-56ef-11d1-bc8c-00a0c91405dd}";
			_rawInputButtons=new RawInputButtons(_fakeRawInputSystem,new FakeDeviceTree(),_fakeTimeProvider);
			_rawInputButtons.Pressed+=dictationButtonPress => _listPresses.Add(dictationButtonPress);
		}

		[TestCleanup]
		public void Cleanup() {
			_rawInputButtons.Dispose();
		}

		private static byte[] GetMessage(uint type,IntPtr handleDevice,byte[] data) {
			return BitConverter.GetBytes(type).Concat(BitConverter.GetBytes((uint)(24+data.Length))).Concat(BitConverter.GetBytes(handleDevice.ToInt64()))
				.Concat(new byte[8]).Concat(data).ToArray();
		}

		private static byte[] GetKey(IntPtr handleDevice,ushort virtualKey,ushort makeCode=0x64,ushort flags=0) {
			byte[] data=new byte[16];
			BitConverter.GetBytes(makeCode).CopyTo(data,0);
			BitConverter.GetBytes(flags).CopyTo(data,2);
			BitConverter.GetBytes(virtualKey).CopyTo(data,6);
			return GetMessage(1,handleDevice,data);
		}

		private void SendKey(IntPtr handleDevice,ushort virtualKey,bool isUp=false) {
			_rawInputButtons.ReadInput(_fakeRawInputSystem.Add(GetKey(handleDevice,virtualKey,flags:(ushort)(isUp ? 1 : 0))));
		}

		private void SendReport(IntPtr handleDevice,byte number,params ushort[] usages) {
			byte[] report=new[] { number }.Concat(usages.SelectMany(x => BitConverter.GetBytes(x))).ToArray();
			byte[] data=BitConverter.GetBytes((uint)report.Length).Concat(BitConverter.GetBytes(1u)).Concat(report).ToArray();
			_rawInputButtons.ReadInput(_fakeRawInputSystem.Add(GetMessage(2,handleDevice,data)));
		}

		private string GetButtons() {
			return string.Join(",",_listPresses.Select(x => x.Button));
		}

		private static string GetName(ushort virtualKey,ushort makeCode=0x64,ushort flags=0) {
			Assert.IsTrue(RawKey.TryRead(GetKey(new IntPtr(1),virtualKey,makeCode,flags),out RawKey rawKey));
			return RawInputNames.GetKeyName(rawKey);
		}

		[TestMethod]
		public void Press_IsRaisedWithItsDevice() {
			_rawInputButtons.SetDevices(new[] { KeyRemote });
			Assert.IsTrue(_rawInputButtons.IsListening);
			Assert.AreNotEqual(IntPtr.Zero,_rawInputButtons.Handle);
			SendKey(_handleRemote,0x7C);
			SendKey(_handleRemote,0x7C,isUp:true);
			SendKey(_handleRemote,0x41);
			Assert.AreEqual("Key.F13,Key.A",GetButtons());
			Assert.AreEqual(KeyRemote,_listPresses[0].DeviceKey);
			Assert.IsTrue(_listPresses[0].IsKeyUnique);
			Assert.AreEqual("Remote AA11",_listPresses[0].DeviceName);
			Assert.IsFalse(_listPresses[0].ActsElsewhere);
			Assert.IsTrue(_listPresses[1].ActsElsewhere);
		}

		[TestMethod]
		public void ADeviceNotAskedFor_IsDroppedBeforeItsKeyIsRead() {
			_rawInputButtons.SetDevices(new[] { KeyRemote });
			SendKey(_handleKeyboard,0x41);
			SendReport(_handleKeyboard,1,0xCD);
			SendKey(IntPtr.Zero,0x41);//made by a program
			SendKey(new IntPtr(0x30003),0x41);//Windows does not say what it is
			Assert.AreEqual("",GetButtons());
			Assert.AreEqual(0,_fakeRawInputSystem.CountRead);
			_rawInputButtons.SetDevices(new[] { KeyKeyboard });
			SendKey(_handleRemote,0x7C);
			Assert.AreEqual(0,_fakeRawInputSystem.CountRead);
			SendKey(_handleKeyboard,0x7C);
			Assert.AreEqual("Key.F13",GetButtons());
		}

		[TestMethod]
		public void NothingIsListenedTo_UntilAskedAndAfterwards() {
			SendKey(_handleRemote,0x7C);
			Assert.IsFalse(_fakeRawInputSystem.IsRegistered);
			Assert.AreEqual(0,_fakeRawInputSystem.CountRegistered);
			_rawInputButtons.SetDevices(null);
			Assert.IsTrue(_fakeRawInputSystem.IsRegistered);
			_rawInputButtons.SetDevices(new[] { KeyRemote });
			Assert.AreEqual(1,_fakeRawInputSystem.CountRegistered);
			_rawInputButtons.SetDevices(new string[0]);
			Assert.IsFalse(_fakeRawInputSystem.IsRegistered);
			SendKey(_handleRemote,0x7C);
			_rawInputButtons.SetDevices(null);
			_rawInputButtons.Dispose();
			Assert.IsFalse(_fakeRawInputSystem.IsRegistered);
			SendKey(_handleRemote,0x7C);
			Assert.AreEqual("",GetButtons());
			Assert.AreEqual(0,_fakeRawInputSystem.CountRead);
		}

		[TestMethod]
		public void WindowsRefusing_IsNotAnError() {
			_fakeRawInputSystem.Problem="another part of the program already listens to usage 1/6";
			_rawInputButtons.SetDevices(new[] { KeyRemote });
			Assert.IsFalse(_rawInputButtons.IsListening);
			SendKey(_handleRemote,0x7C);
			Assert.AreEqual("",GetButtons());
		}

		[TestMethod]
		public void SetupsNull_RaisesEveryDevice() {
			_rawInputButtons.SetDevices(null);
			SendKey(_handleRemote,0x7C);
			SendKey(_handleKeyboard,0x7D);
			SendReport(_handleRemote,1,0xCD);
			Assert.AreEqual("Key.F13,Key.F14,Consumer.00CD",GetButtons());
			CollectionAssert.AreEqual(new[] { KeyRemote,KeyKeyboard,KeyRemote },_listPresses.Select(x => x.DeviceKey).ToArray());
		}

		[TestMethod]
		public void InSetup_OnlyTheLastPressIsKept() {
			RawInputPresses rawInputPresses=new RawInputPresses(_fakeTimeProvider);
			rawInputPresses.Clear(isOnlyLastKept:true);
			foreach(string button in new[] { "Key.S","Key.E","Key.C","Key.R" }) {
				Assert.IsTrue(rawInputPresses.Down("a",button));
				rawInputPresses.Up("a",button);
				Assert.AreEqual(1,rawInputPresses.Count);
			}
			rawInputPresses.Clear(isOnlyLastKept:false);
			Assert.AreEqual(0,rawInputPresses.Count);
		}

		[TestMethod]
		public void AHeldKeysRepeats_AreOnePress() {
			_rawInputButtons.SetDevices(new[] { KeyRemote });
			SendKey(_handleRemote,0x7C);
			_fakeTimeProvider.Advance(900);
			for(int i=0;i<100;i++) {
				SendKey(_handleRemote,0x7C);
				_fakeTimeProvider.Advance(33);
			}
			SendKey(_handleRemote,0x7C,isUp:true);
			Assert.AreEqual("Key.F13",GetButtons());
			_fakeTimeProvider.Advance(300);
			SendKey(_handleRemote,0x7C);
			Assert.AreEqual("Key.F13,Key.F13",GetButtons());
			//Its release is lost, and it is pressed again later.
			_fakeTimeProvider.Advance(1500);
			SendKey(_handleRemote,0x7C);
			Assert.AreEqual("Key.F13,Key.F13,Key.F13",GetButtons());
		}

		[TestMethod]
		public void TheSameButtonWithin300ms_CountsOnce_AnotherDoesNot() {
			_rawInputButtons.SetDevices(new[] { KeyRemote,KeyKeyboard });
			SendKey(_handleRemote,0x7C);
			SendKey(_handleRemote,0x7C,isUp:true);
			_fakeTimeProvider.Advance(100);
			SendKey(_handleRemote,0x7D);
			SendKey(_handleKeyboard,0x7C);
			_fakeTimeProvider.Advance(199);
			SendKey(_handleRemote,0x7C);
			SendKey(_handleRemote,0x7C,isUp:true);
			Assert.AreEqual("Key.F13,Key.F14,Key.F13",GetButtons());
			_fakeTimeProvider.Advance(1);//300 ms after the one that counted
			SendKey(_handleRemote,0x7C);
			Assert.AreEqual("Key.F13,Key.F14,Key.F13,Key.F13",GetButtons());
		}

		[TestMethod]
		public void MediaButtons_FromTheirReports() {
			_rawInputButtons.SetDevices(new[] { KeyRemote });
			SendReport(_handleRemote,1,0xCD);
			_fakeTimeProvider.Advance(5000);
			SendReport(_handleRemote,1,0xCD);//still down
			SendReport(_handleRemote,9);//not of buttons
			SendReport(_handleRemote,2,0x00E9);//another report says nothing of the first's buttons
			SendReport(_handleRemote,1,0xCD,0xB5);
			Assert.AreEqual("Consumer.00CD,Consumer.00E9,Consumer.00B5",GetButtons());
			Assert.IsTrue(_listPresses.All(x => x.ActsElsewhere));
			_listPresses.Clear();
			SendReport(_handleRemote,1);
			SendReport(_handleRemote,1,0xCD);
			SendReport(_handleRemote,1,0x0500);
			Assert.AreEqual("Consumer.00CD,Consumer.0500",GetButtons());
			Assert.IsFalse(_listPresses[1].ActsElsewhere);
		}

		[TestMethod]
		public void ADeviceThatComesBack_IsHeardAgain() {
			_rawInputButtons.SetDevices(new[] { KeyRemote });
			SendReport(_handleRemote,1,0xCD);
			_rawInputButtons.ForgetDevice(_handleRemote);//switched off with its button down
			//Windows gives its handle to the keyboard, and the remote a new one.
			IntPtr handleNew=new IntPtr(0x40004);
			_fakeRawInputSystem.DictionaryPaths[handleNew]=_fakeRawInputSystem.DictionaryPaths[_handleRemote];
			_fakeRawInputSystem.DictionaryPaths[_handleRemote]=_fakeRawInputSystem.DictionaryPaths[_handleKeyboard];
			_fakeTimeProvider.Advance(1000);
			SendReport(_handleRemote,1,0xB5);
			SendReport(handleNew,1,0xCD);
			Assert.AreEqual("Consumer.00CD,Consumer.00CD",GetButtons());
		}

		[TestMethod]
		public void Names_OfKeys() {
			Assert.AreEqual("Key.F1",GetName(0x70));
			Assert.AreEqual("Key.F13",GetName(0x7C));
			Assert.AreEqual("Key.F24",GetName(0x87));
			Assert.AreEqual("Key.7",GetName('7',0x08));
			Assert.AreEqual("Key.Z",GetName('Z',0x2C));
			Assert.AreEqual("Key.Enter",GetName(0x0D,0x1C));
			Assert.AreEqual("Key.NumEnter",GetName(0x0D,0x1C,2));
			Assert.AreEqual("Key.PageUp",GetName(0x21,0x49,2));
			Assert.AreEqual("Key.Num9",GetName(0x21,0x49),"Num Lock off");
			Assert.AreEqual("Key.Num9",GetName(0x69,0x49),"Num Lock on");
			Assert.AreEqual("Key.NumDecimal",GetName(0x6E,0x53));
			Assert.AreEqual("Key.NumAdd",GetName(0x6B,0x4E));
			Assert.AreEqual("Key.VolumeUp",GetName(0xAF,0x30,2));
			Assert.AreEqual("Key.Pause",GetName(0x13,0x1D,4));
			Assert.AreEqual("Key.VKE8",GetName(0xE8));
			Assert.AreEqual("Key.SCE06F",GetName(0xFF,0x6F,2));
			foreach(ushort virtualKey in new ushort[] { 0x10,0x11,0x12,0x5B,0x5C,0xA0,0xA5 }) {
				Assert.AreEqual("",GetName(virtualKey),"Held with other keys: "+virtualKey);
			}
			foreach(ushort makeCode in new ushort[] { 0,0xFF,0x2A,0x36,0x45 }) {
				Assert.AreEqual("",GetName(0xFF,makeCode),"No key of its own: "+makeCode);
			}
		}

		[TestMethod]
		public void Names_AreOnesTheApiTakes_AndDiffer() {
			Regex regex=new Regex("^[A-Za-z0-9_.:-]+$");
			Dictionary<string,int> dictionaryNames=new Dictionary<string,int>();
			for(int i=1;i<=0xFE;i++) {
				string name=GetName((ushort)i);
				if(name=="") {
					continue;
				}
				Assert.IsTrue(regex.IsMatch(name) && name.Length<=40,name);
				Assert.IsTrue(dictionaryNames.TryAdd(name,i),name);
			}
			for(int i=0;i<=0xFFFF;i+=0x0F) {
				string name=RawInputNames.GetConsumerName((ushort)i);
				Assert.IsTrue(regex.IsMatch(name) && name.Length<=40,name);
				name=GetName(0xFF,(ushort)i,2);
				Assert.IsTrue(name=="" || (regex.IsMatch(name) && name.Length<=40),name);
			}
		}

		[TestMethod]
		public void ActsElsewhere_IsFalseOnlyForKeysNothingUses() {
			for(ushort i=0x7C;i<=0x87;i++) {
				Assert.IsFalse(RawInputNames.DoesKeyAct(i));
			}
			Assert.IsFalse(RawInputNames.DoesKeyAct(0xE8));
			Assert.IsFalse(RawInputNames.DoesKeyAct(0xFF));
			foreach(ushort virtualKey in new ushort[] { 0x08,0x0D,0x20,0x21,0x25,0x30,0x41,0x60,0x70,0x7B,0xAD,0xAF,0xB3,0xBA,0xBC }) {
				Assert.IsTrue(RawInputNames.DoesKeyAct(virtualKey),virtualKey.ToString("X"));
			}
			foreach(ushort usage in new ushort[] { 0x30,0xB5,0xCD,0xE2,0xE9,0xEA,0x18A,0x192,0x221,0x223,0x224 }) {
				Assert.IsTrue(RawInputNames.DoesConsumerAct(usage),usage.ToString("X"));
			}
			Assert.IsFalse(RawInputNames.DoesConsumerAct(0x0500));
		}

		[TestMethod]
		public void BytesThatAreNotWhole_AreNothing() {
			byte[] key=GetKey(_handleRemote,0x7C);
			for(int i=0;i<key.Length;i++) {
				Assert.IsFalse(RawKey.TryRead(key.AsSpan(0,i),out RawKey _));
				Assert.AreEqual(i>=RawInputHeader.Size,RawInputHeader.TryRead(key.AsSpan(0,i),out RawInputHeader _));
			}
			//A media remote's lengths that are not true.
			foreach((uint size,uint count) in new[] { (0u,1u),(3u,2u),(uint.MaxValue,1u),(1u,uint.MaxValue),(0x80000000u,2u),(1025u,1u),(1u,65u) }) {
				byte[] data=BitConverter.GetBytes(size).Concat(BitConverter.GetBytes(count)).Concat(new byte[] { 1,0xCD,0 }).ToArray();
				Assert.AreEqual(0,RawHid.ReadReports(GetMessage(2,_handleRemote,data)).Count);
			}
			Assert.AreEqual(0,RawHid.ReadReports(new byte[RawInputHeader.Size+7]).Count);
			byte[] dataTwo=BitConverter.GetBytes(3u).Concat(BitConverter.GetBytes(2u)).Concat(new byte[] { 1,2,3,4,5,6 }).ToArray();
			List<byte[]> listReports=RawHid.ReadReports(GetMessage(2,_handleRemote,dataTwo));
			CollectionAssert.AreEqual(new byte[] { 4,5,6 },listReports[1]);
		}
	}
}
