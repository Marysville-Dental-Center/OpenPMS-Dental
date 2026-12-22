// How devices are known again (SCRIBE-1b), from the texts Windows gives of them. Every ID here is made up.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace DictationTests {
	[TestClass]
	public class DictationDeviceKeyTests {
		private static DictationDeviceNode Node(string instanceId,string friendlyName="",string reportedName="",string bluetoothAddress="") {
			return new DictationDeviceNode { InstanceId=instanceId,FriendlyName=friendlyName,ReportedName=reportedName,BluetoothAddress=bluetoothAddress };
		}

		private static void AssertKey(string keyExpected,bool isUniqueExpected,string nameExpected,string name,params DictationDeviceNode[] nodes) {
			DictationDeviceKey dictationDeviceKey=DictationDeviceKey.Get(nodes,name)!;
			Assert.AreEqual(keyExpected,dictationDeviceKey.Key);
			Assert.AreEqual(isUniqueExpected,dictationDeviceKey.IsKeyUnique);
			Assert.AreEqual(nameExpected,dictationDeviceKey.Name);
		}

		[TestMethod]
		public void BluetoothMicrophone_ByItsAddress() {
			//The hands-free sound of a headset: the address is two steps up.
			AssertKey("bt:0011223344aa",true,"Headset (Sample Mic)","Headset (Sample Mic)",
				Node(@"SWD\MMDEVAPI\{0.0.1.00000000}.{11111111-2222-3333-4444-555555555555}","Headset (Sample Mic)"),
				Node(@"BTHHFENUM\BTHHFPAUDIO\8&1A2B3C4D&0&97"),
				Node(@"BTHENUM\{0000111E-0000-1000-8000-00805F9B34FB}_VID&00010000_PID&0001\7&1A2B3C4&0&0011223344AA_C00000000"),
				Node(@"BTH\MS_BTHBRB\6&1A2B3C&0&1"),
				Node(@"USB\VID_1111&PID_2222\A1B2C3D4"));
			//Windows' own property comes first, in either form.
			AssertKey("bt:0011223344aa",true,"Mic","Mic",Node(@"BTHENUM\OTHER\1","","","00:11:22:33:44:AA"));
		}

		[TestMethod]
		public void BluetoothButtons_ByTheirAddress_NamedByTheDevice() {
			AssertKey("bt:0011223344bb",true,"Sample Remote","",
				Node(@"HID\{00001812-0000-1000-8000-00805F9B34FB}_DEV_VID&02AAAA_PID&BBBB_REV&0001_0011223344BB&COL01\9&1A2B3C&0&0000","HID Keyboard Device"),
				Node(@"BTHLEDEVICE\{00001812-0000-1000-8000-00805F9B34FB}_DEV_VID&02AAAA_PID&BBBB_REV&0001_0011223344BB\8&1A2B3C&0&0024","Sample Remote"),
				Node(@"BTHLE\DEV_0011223344BB\7&1A2B3C&0&0011223344BB"));
			AssertKey("bt:0011223344bb",true,"Sample Remote","",
				Node(@"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002AAAA_PID&BBBB\8&1A2B3C&0&0000"),
				Node(@"BTHENUM\DEV_0011223344BB\7&1A2B3C&0&BLUETOOTHDEVICE_0011223344BB","Sample Remote"));
			//The name it was paired under stands elsewhere in Windows' tree, and comes first; the radio's never counts.
			DictationDeviceNode[] nodes=new[] {
				Node(@"BTHENUM\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002AAAA_PID&BBBB\8&1A2B3C&0&0011223344BB_C00000000","Bluetooth HID Device"),
				Node(@"BTH\MS_BTHBRB\6&1A2B3C&0&1","The radio") };
			Assert.AreEqual("Paired as",DictationDeviceKey.Get(nodes,"",address => address=="0011223344bb" ? "Paired as" : "")!.Name);
			Assert.AreEqual("Bluetooth HID Device",DictationDeviceKey.Get(nodes,"",address => "")!.Name);
		}

		[TestMethod]
		public void ABluetoothDeviceWithoutAnAddress_IsNotTheComputersRadio() {
			foreach(string address in new[] { "000000000000","FFFFFFFFFFFF","not an address" }) {
				AssertKey("name:Sample Remote",false,"Sample Remote","",
					Node(@"BTHENUM\SOMETHING\7&1&0","Sample Remote","",address),
					Node(@"BTH\MS_BTHBRB\6&1A2B3C&0&1"),
					Node(@"USB\VID_1111&PID_2222\A1B2C3D4","The radio"));
			}
		}

		[TestMethod]
		public void UsbDevice_ByItsOwnSerial() {
			AssertKey("usb:1111:2222:sn-48151623",true,"Microphone (2- Sample USB)","Microphone (2- Sample USB)",
				Node(@"SWD\MMDEVAPI\{0.0.1.00000000}.{11111111-2222-3333-4444-555555555555}"),
				Node(@"USB\VID_1111&PID_2222&MI_00\7&1A2B3C4D&0&0000"),
				Node(@"USB\VID_1111&PID_2222\SN-48151623"),
				Node(@"USB\ROOT_HUB30\4&1A2B3C&0&0"));
		}

		[TestMethod]
		public void UsbDevice_WithoutARealSerial_IsKnownByItsModel() {
			foreach(string serial in new[] { "5&1A2B3C4D&0&3","000000000000","0123456789ABCDEF","123456789","1","A B C D" }) {
				AssertKey("name:1111:2222:Microphone (Sample USB)",false,"Microphone (2- Sample USB)","Microphone (2- Sample USB)",
					Node(@"USB\VID_1111&PID_2222&MI_00\7&1A2B3C4D&0&0000"),
					Node(@"USB\VID_1111&PID_2222\"+serial),
					Node(@"USB\VID_3333&PID_4444\HUB-48151623"));//the hub it is plugged into
			}
		}

		[TestMethod]
		public void DevicesOfOneName_ButOfDifferentModels_AreToldApart() {
			AssertKey("name:1111:2222:USB Keyboard",false,"USB Keyboard","",
				Node(@"HID\VID_1111&PID_2222&MI_00\8&1A2B3C&0&0000","HID Keyboard Device"),
				Node(@"USB\VID_1111&PID_2222&MI_00\7&1A2B3C&0&0000"),
				Node(@"USB\VID_1111&PID_2222\5&1A2B3C&0&1","","USB Keyboard"));
			AssertKey("name:aaaa:bbbb:USB Keyboard",false,"USB Keyboard","",Node(@"USB\VID_AAAA&PID_BBBB\5&1A2B3C&0&2","","USB Keyboard"),
				Node(@"USB\VID_3333&PID_4444\HUB-48151623"));
			//Bluetooth without a usable address, both of its forms; the radio's model is never taken.
			AssertKey("name:aaaa:bbbb:Sample Remote",false,"Sample Remote","",
				Node(@"BTHENUM\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002AAAA_PID&BBBB\8&1A2B3C&0&000000000000_C00000000","Sample Remote"),
				Node(@"USB\VID_1111&PID_2222\A1B2C3D4"));
			AssertKey("name:aaaa:bbbb:Sample Remote",false,"Sample Remote","",
				Node(@"HID\{00001812-0000-1000-8000-00805F9B34FB}_DEV_VID&02AAAA_PID&BBBB_REV&0001_000000000000&COL01\9&1&0&0000","Sample Remote"));
			//A vendor no maker has.
			AssertKey("name:Sample Mic",false,"Sample Mic","Sample Mic",
				Node(@"BTHENUM\{0000111E-0000-1000-8000-00805F9B34FB}_VID&00010000_PID&0001\7&1A2B3C4&0&000000000000_C00000000"));
		}

		[TestMethod]
		public void WindowsNumberOfASecondDevice_IsNotInTheKey() {
			AssertKey("name:Microphone (Sample USB)",false,"Microphone (13- Sample USB)","Microphone (13- Sample USB)");
			AssertKey("name:Sample 3- way",false,"Sample 3- way","Sample 3- way");
		}

		[TestMethod]
		public void ADeviceWithNothingOfItsOwn_HasNoKey_NorItsHubsName() {
			AssertKey("name:1111:2222:Unknown device",false,"Unknown device","",Node(@"USB\VID_1111&PID_2222\5&1A2B&0&1"),
				Node(@"USB\VID_3333&PID_4444\AB12","A hub"));
			Assert.IsNull(DictationDeviceKey.Get(new DictationDeviceNode[0],""));
			Assert.IsNull(DictationDeviceKey.Get(new[] { Node(@"HID\X\1"),Node(@"ACPI\X\1","A bus") },""));
			AssertKey("usb:1111:2222:ab12",true,"Unknown device","",Node(@"USB\VID_1111&PID_2222\AB12"),Node(@"USB\ROOT_HUB30\1","A hub"));
		}

		[TestMethod]
		public void UsbButtons_AreNamedByTheDevice() {
			AssertKey("usb:1111:2222:ab12",true,"Sample Pedal","",
				Node(@"HID\VID_1111&PID_2222&MI_01&COL01\8&1A2B3C&0&0000","HID Keyboard Device"),
				Node(@"USB\VID_1111&PID_2222&MI_01\7&1A2B3C&0&0001","USB Input Device"),
				Node(@"USB\VID_1111&PID_2222\AB12","USB Composite Device","Sample Pedal"));
		}

		[TestMethod]
		public void HostileTexts_AreBoundedAndCleaned() {
			string hostile="Mic\0\r\n\u202Eevil\u200B "+new string('x',5000)+"\uD800";
			DictationDeviceKey dictationDeviceKey=DictationDeviceKey.Get(new[] { Node(@"USB\VID_1111&PID_2222\"+new string('9',150)+"1") },hostile)!;
			Assert.IsFalse(dictationDeviceKey.IsKeyUnique);
			Assert.IsTrue(dictationDeviceKey.Name.StartsWith("Mic evil xxx",StringComparison.Ordinal),dictationDeviceKey.Name);
			Assert.AreEqual(DictationDeviceKey.NameLengthMax,dictationDeviceKey.Name.Length);
			Assert.AreEqual(DictationDeviceKey.KeyLengthMax,dictationDeviceKey.Key.Length);
			Assert.IsTrue(dictationDeviceKey.Key.StartsWith("name:1111:2222:Mic evil xxx",StringComparison.Ordinal),dictationDeviceKey.Key);
			foreach(string id in new[] { "",@"USB\",@"BTH",new string('_',200000),"BTH"+string.Concat(Enumerable.Repeat("_00112233445",20000)) }) {
				Assert.IsNull(DictationDeviceKey.Get(new[] { Node(id,"\u0007") },""));
			}
			Assert.AreEqual("a \U0001F9B7 b",DictationDeviceKey.Clean(" a\t\U0001F9B7  b\u0000 ",100));
			Assert.AreEqual("ab",DictationDeviceKey.Clean("ab\U0001F9B7",3));//never half a character
		}

		[TestMethod]
		public void InterfacePath_GivesTheInstanceId() {
			Assert.AreEqual(@"HID\VID_1111&PID_2222&MI_01&Col01\8&1a2b3c&0&0000",
				DictationDeviceKey.GetInstanceId(@"\\?\HID#VID_1111&PID_2222&MI_01&Col01#8&1a2b3c&0&0000#{884b96c3-56ef-11d1-bc8c-00a0c91405dd}"));
			Assert.AreEqual(@"HID\{00001812-0000-1000-8000-00805f9b34fb}_Dev_VID&02aaaa\9&1&0",
				DictationDeviceKey.GetInstanceId(@"\\?\HID#{00001812-0000-1000-8000-00805f9b34fb}_Dev_VID&02aaaa#9&1&0#{884b96c3-56ef-11d1-bc8c-00a0c91405dd}"));
			foreach(string path in new[] { "","HID#A#B#{1}",@"\\?\",@"\\?\#{1}",@"\\?\HID\..\A#{1}",@"\\?\"+new string('a',2000)+"#{1}" }) {
				Assert.AreEqual("",DictationDeviceKey.GetInstanceId(path));
			}
		}

		[TestMethod]
		public void SampleRate_FromTheDevicesFormat() {
			byte[] bytes=new byte[40];
			bytes[0]=1;
			bytes[2]=1;
			BitConverter.GetBytes(8000).CopyTo(bytes,4);
			Assert.AreEqual(8000,Microphones.GetSampleRate(bytes));
			BitConverter.GetBytes(int.MaxValue).CopyTo(bytes,4);
			Assert.AreEqual(0,Microphones.GetSampleRate(bytes));
			Assert.AreEqual(0,Microphones.GetSampleRate(new byte[15]));
			Assert.AreEqual(0,Microphones.GetSampleRate(null));
		}
	}
}
