// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ImagingCapture.Dicom;
using ImagingCapture.Session;
using ImagingCapture.Settings;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests {
	///<summary>A device's shared capture settings for the tests (DEVSET): rows in memory with the business layer's rules for a save (the signature
	///of the rows loaded, Stored last, the Setup security-log entry written through the screen's store, so the models read it back).</summary>
	internal sealed class FakeDeviceSettingsStore:IDeviceSettingsStore {
		public readonly List<ImagingDeviceSetting> ListRows=new List<ImagingDeviceSetting>();
		///<summary>Where Save writes its security-log entry (the screen's fake store), or null.</summary>
		public FakeCaptureSettingsStore LogStore;
		///<summary>Save throws this ApplicationException message instead (another computer, the lock).</summary>
		public string ThrowOnSave;
		public bool IsThrowOnGet;
		public int CountSaves;
		private long _numNext=1;
		private DateTime _dateTimeNext=new DateTime(2026,11,29,8,0,0);

		public List<ImagingDeviceSetting> GetRows(long imagingDeviceNum) {
			if(IsThrowOnGet) {
				throw new Exception("The database is not reachable.");
			}
			return ListRows.Where(x => x.ImagingDeviceNum==imagingDeviceNum).Select(x => x.Copy()).ToList();
		}

		public void Save(long imagingDeviceNum,string signatureLoaded,List<ImagingDeviceSetting> listSettings,string logText) {
			if(ThrowOnSave!=null) {
				throw new ApplicationException(ThrowOnSave);
			}
			if(ImagingDeviceSettings.GetSignature(GetRows(imagingDeviceNum))!=signatureLoaded) {
				throw new ApplicationException(ImagingDeviceSettings.TEXT_CHANGED);
			}
			CountSaves++;
			_dateTimeNext=_dateTimeNext.AddMinutes(1);
			ListRows.RemoveAll(x => x.ImagingDeviceNum==imagingDeviceNum);
			foreach(ImagingDeviceSetting setting in listSettings) {
				ListRows.Add(new ImagingDeviceSetting { ImagingDeviceSettingNum=_numNext++,ImagingDeviceNum=imagingDeviceNum,SettingKey=setting.SettingKey,
					SettingValue=setting.SettingValue,DateTEdit=_dateTimeNext });
			}
			LogStore?.MakeLogEntry(EnumPermType.Setup,0,logText,imagingDeviceNum);
		}

		///<summary>Rows written outside the program (no entry).</summary>
		public void SetRow(long imagingDeviceNum,string key,string value) {
			ListRows.RemoveAll(x => x.ImagingDeviceNum==imagingDeviceNum && string.Equals(x.SettingKey,key,StringComparison.OrdinalIgnoreCase));
			ListRows.Add(new ImagingDeviceSetting { ImagingDeviceSettingNum=_numNext++,ImagingDeviceNum=imagingDeviceNum,SettingKey=key,SettingValue=value,
				DateTEdit=_dateTimeNext });
		}

		public string GetValue(long imagingDeviceNum,string key) {
			return ListRows.FirstOrDefault(x => x.ImagingDeviceNum==imagingDeviceNum && string.Equals(x.SettingKey,key,StringComparison.OrdinalIgnoreCase))
				?.SettingValue;
		}
	}

	///<summary>DEVSET (docs/specs/sensor-settings-per-device.md): the rule for the first "Shared" tick, the rows read as untrusted text, the device
	///hash, the effective settings, the check against the latest entry, and the Test capture record's pair.</summary>
	[TestClass]
	public class DeviceSettingsTests {
		private string _tempDir;

		[TestInitialize]
		public void Init() {
			_tempDir=Path.Combine(Path.GetTempPath(),"DeviceSettingsTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_tempDir);
		}

		[TestCleanup]
		public void Cleanup() {
			try {
				Directory.Delete(_tempDir,true);
			}
			catch {
			}
		}

		private LocalCaptureConfig File(params string[] arrayLines) {
			string path=Path.Combine(_tempDir,"capture.ini");
			System.IO.File.WriteAllBytes(path,new UTF8Encoding(false).GetBytes(string.Join("\r\n",arrayLines)+"\r\n"));
			return LocalCaptureConfig.Load(path);
		}

		private static ImagingDeviceSetting Row(string key,string value,long imagingDeviceNum=12) {
			return new ImagingDeviceSetting { ImagingDeviceNum=imagingDeviceNum,SettingKey=key,SettingValue=value };
		}

		private static DeviceSettingsState Stored(params ImagingDeviceSetting[] arrayRows) {
			return DeviceSettingsState.FromRows(12,arrayRows.Concat(new[] { Row("Stored","1") }));
		}

		///<summary>The device's entry for the state's values, as a save writes it.</summary>
		internal static SecurityLog EntryLog(DeviceSettingsState state,string computerName="OPERATORY2",long securityLogNum=950) {
			DeviceSettingsLogEntry entry=new DeviceSettingsLogEntry {
				ImagingDeviceNum=state.ImagingDeviceNum,
				ComputerName=computerName,
				DeviceSettingsHash=DeviceSettingsHash.Compute(state),
				DateTimeSaved=new DateTime(2026,11,29,8,30,0),
				ListPerComputerKeys=state.ListPerComputerKeys.ToList(),
				DictValues=state.DictValues.ToDictionary(x => x.Key,x => x.Value,StringComparer.OrdinalIgnoreCase),
			};
			return new SecurityLog { SecurityLogNum=securityLogNum,FKey=state.ImagingDeviceNum,PermType=EnumPermType.Setup,
				LogDateTime=entry.DateTimeSaved,LogText=entry.ToLogText() };
		}

		#region The first tick
		[TestMethod]
		public void SharedByDefault_HardwareIdentifiersStartPerComputer_ByNameOrValue() {
			string reason;
			foreach(string key in new[] { "Source.Sensor.UsbDevice","Source.Sensor.DevicePath","Source.Link.ComPort","Source.Sensor.SerialNumber",
				"Source.Sensor.InstanceId","Source.Net.ServerAddress","Source.Sensor.usbdevice" })
			{
				Assert.IsFalse(DeviceSettingsKeys.IsSharedByDefault(key,"",out reason),key);
				Assert.AreEqual(DeviceSettingsKeys.TextHardwareReason,reason);
			}
			foreach(string value in new[] { @"USB\VID_0000&PID_0001\EXAMPLE0001",@"pci\ven_0000",@"\\server\share\calibration",@"D:\Calibration" }) {
				Assert.IsFalse(DeviceSettingsKeys.IsSharedByDefault("Source.Sensor.Calibration",value,out reason),value);
			}
			foreach(string key in new[] { "Source.Sensor.XRaySource","Source.Capture.Timeout","Source.Adjust.Gamma","Source.Devices.Mode" }) {
				Assert.IsTrue(DeviceSettingsKeys.IsSharedByDefault(key,"Wall",out reason),key+": only the last part counts.");
				Assert.AreEqual("",reason);
			}
			Assert.IsTrue(DeviceSettingsKeys.IsSharedByDefault("Source.Sensor.XRaySource","1:2",out reason),"Not a drive path.");
			Assert.IsTrue(DeviceSettingsKeys.IsShareableSourceKey("Source.Sensor.XRaySource"));
			Assert.IsFalse(DeviceSettingsKeys.IsShareableSourceKey("Source.A.B.C"),"A hand-edited key stays per computer.");
			Assert.IsFalse(DeviceSettingsKeys.IsShareableSourceKey("Bits"));
		}
		#endregion The first tick

		#region The rows as untrusted text
		[TestMethod]
		public void State_ValidRows_Stored_WithValuesAndPerComputerKeys() {
			DeviceSettingsState state=Stored(Row("Bits","16"),Row("Polarity","Invert"),Row("Source.Sensor.XRaySource","Wall"),Row("Source.Capture.Timeout",""),
				Row("PerComputerKeys","Source.Sensor.UsbDevice|Source.Link.ComPort"));
			Assert.AreEqual("",state.Error);
			Assert.IsTrue(state.IsStored);
			Assert.AreEqual("Wall",state.GetValue("source.sensor.xraysource"));
			Assert.IsFalse(state.HasValue("Source.Capture.Timeout"),"An empty value is no value.");
			CollectionAssert.AreEqual(new[] { "Source.Link.ComPort","Source.Sensor.UsbDevice" },state.ListPerComputerKeys.ToArray());
			Assert.IsTrue(state.IsPerComputer("SOURCE.SENSOR.USBDEVICE"));
			Assert.IsFalse(DeviceSettingsState.FromRows(12,new[] { Row("Bits","16") }).IsStored,"Without Stored the device has not moved.");
			Assert.IsFalse(DeviceSettingsState.Empty(12).IsStored);
		}

		[TestMethod]
		public void State_ABadRow_RefusesTheDeviceAsAWhole_WithTheReason() {
			Dictionary<string,ImagingDeviceSetting[]> dictCases=new Dictionary<string,ImagingDeviceSetting[]> {
				{ "Stored is not 1",new[] { Row("Stored","2") } },
				{ "Bits=12",new[] { Row("Bits","12") } },
				{ "Polarity=Upside",new[] { Row("Polarity","Upside") } },
				{ "has ';' or '='",new[] { Row("Source.Sensor.XRaySource","Wall;Gain=3") } },
				{ "control character",new[] { Row("Source.Sensor.XRaySource","Wall\r\n[Twain]") } },
				{ "not a capture setting a device shares",new[] { Row("SessionMode","Continuous") } },
				{ "not a sensor driver setting",new[] { Row("PerComputerKeys","Bits") } },
				{ "both shared and per computer",new[] { Row("Source.Sensor.UsbDevice","USB"),Row("PerComputerKeys","Source.Sensor.UsbDevice") } },
				{ "a row of another device",new[] { Row("Bits","16",13) } },
				{ "longer than the 1025 bytes",new[] { Row("Source.Sensor.A",new string('a',600)),Row("Source.Sensor.B",new string('b',600)) } },
			};
			foreach(KeyValuePair<string,ImagingDeviceSetting[]> pair in dictCases) {
				DeviceSettingsState state=DeviceSettingsState.FromRows(12,pair.Value.Concat(pair.Key=="Stored is not 1" ? new ImagingDeviceSetting[0]
					: new[] { Row("Stored","1") }));
				StringAssert.Contains(state.Error,pair.Key,pair.Key);
				StringAssert.StartsWith(state.Error,"The capture settings of device 12 in the database are not valid (");
				Assert.IsFalse(state.IsStored,pair.Key);
				Assert.AreEqual(0,state.DictValues.Count,pair.Key+": none of them is used.");
				DeviceSettingsView view=DeviceSettingsView.Build(File("[Device.12]","Bits=8"),12,state,new List<SecurityLog>());
				Assert.AreEqual(DeviceSettingsStatus.Invalid,view.Status,pair.Key);
				Assert.IsFalse(view.IsUsable);
			}
		}
		#endregion The rows as untrusted text

		#region The device hash
		[TestMethod]
		public void Hash_CanonicalText_ImageKeysNormalised_SourceKeysOrdered_PerComputerKeysIncluded() {
			DeviceSettingsState state=Stored(Row("Source.Sensor.XRaySource","Wall"),Row("ByteOrder16","le"),Row("Source.Capture.Timeout","180"),
				Row("PerComputerKeys","Source.Sensor.UsbDevice"));
			Assert.AreEqual("capture-device-settings/1\nDevice=12\nDevice.Bits=16\nDevice.ByteOrder16=le\nDevice.Polarity=\n"
				+"Device.source.capture.timeout=180\nDevice.source.sensor.xraysource=Wall\nPerComputerKeys=source.sensor.usbdevice\n",
				DeviceSettingsHash.GetCanonicalText(12,state.DictValues,state.ListPerComputerKeys),"Bits empty is 16, as in the file hash.");
			string hash=DeviceSettingsHash.Compute(state);
			Assert.AreEqual(64,hash.Length);
			Assert.AreEqual(hash,DeviceSettingsHash.Compute(Stored(Row("Bits","16"),Row("Source.Sensor.XRaySource","Wall"),Row("ByteOrder16","LE"),
				Row("Source.Capture.Timeout","180"),Row("PerComputerKeys","Source.Sensor.UsbDevice"))),"Same meaning, same hash.");
			Assert.AreNotEqual(hash,DeviceSettingsHash.Compute(Stored(Row("Source.Sensor.XRaySource","wall"),Row("ByteOrder16","le"),
				Row("Source.Capture.Timeout","180"),Row("PerComputerKeys","Source.Sensor.UsbDevice"))),"A driver value is sent as written: case counts.");
			Assert.AreNotEqual(hash,DeviceSettingsHash.Compute(Stored(Row("Source.Sensor.XRaySource","Wall"),Row("ByteOrder16","le"),
				Row("Source.Capture.Timeout","180"))),"Moving a key between shared and per computer changes the hash.");
			Assert.AreNotEqual(hash,DeviceSettingsHash.Compute(Stored(Row("Source.Sensor.XRaySource","Wall"),Row("ByteOrder16","le"),Row("Polarity","Invert"),
				Row("Source.Capture.Timeout","180"),Row("PerComputerKeys","Source.Sensor.UsbDevice"))),"Polarity is shared.");
			Assert.AreNotEqual(DeviceSettingsHash.Compute(12,new Dictionary<string,string>(),null),DeviceSettingsHash.Compute(13,new Dictionary<string,string>(),null));
			Assert.AreEqual("",DeviceSettingsHash.Compute(DeviceSettingsState.Empty(12)));
		}

		[TestMethod]
		public void LogEntry_RoundTrip_AndTheLatestOfAnyComputer() {
			DeviceSettingsState state=Stored(Row("Bits","14"),Row("Source.Sensor.XRaySource","Wall"),
				Row("PerComputerKeys","Source.Sensor.UsbDevice"));
			SecurityLog securityLog=EntryLog(state,"OPERATORY2",950);
			StringAssert.StartsWith(securityLog.LogText,"Capture device settings saved (capture-device-settings/1): Device=12; ");
			DeviceSettingsLogEntry entry;
			Assert.IsTrue(DeviceSettingsLogEntry.TryParse(securityLog.LogText,out entry));
			Assert.AreEqual(DeviceSettingsHash.Compute(state),entry.DeviceSettingsHash);
			Assert.AreEqual("OPERATORY2",entry.ComputerName);
			Assert.AreEqual("14",entry.GetValue("Bits"));
			Assert.AreEqual("Wall",entry.GetValue("Source.Sensor.XRaySource"));
			CollectionAssert.AreEqual(new[] { "Source.Sensor.UsbDevice" },entry.ListPerComputerKeys);
			Assert.IsFalse(CaptureSettingsLogEntry.TryParse(securityLog.LogText,out CaptureSettingsLogEntry _),"Its own prefix: not a file entry.");
			SecurityLog securityLogLater=EntryLog(Stored(Row("Bits","16")),"OPERATORY3",951);
			securityLogLater.LogDateTime=securityLog.LogDateTime.AddMinutes(5);
			Assert.AreEqual("OPERATORY3",DeviceSettingsLogEntry.FindLatest(new[] { securityLogLater,securityLog },12).ComputerName,"Whatever computer.");
			Assert.IsNull(DeviceSettingsLogEntry.FindLatest(new[] { securityLog },13));
		}
		#endregion The device hash

		#region The effective settings and the check
		[TestMethod]
		public void Effective_Stored_SharedKeysFromTheDatabase_PerComputerFromTheFile_FileValuesOfSharedKeysIgnored() {
			LocalCaptureConfig file=File("[Device.12]","Bits=8","Polarity=Invert","SettingsCap=0x8101","Source.Sensor.XRaySource=Handheld",
				"Source.Capture.Timeout=60","Source.Sensor.UsbDevice=USB\\VID_0000&PID_0001\\EX1","Source.Sensor.Gain=4","SessionMode=PerSlot");
			DeviceSettingsState state=Stored(Row("Bits","16"),Row("Source.Sensor.XRaySource","Wall"),Row("PerComputerKeys","Source.Sensor.Gain"));
			DeviceSettingsView view=DeviceSettingsView.Build(file,12,state,new List<SecurityLog> { EntryLog(state) });
			Assert.AreEqual(DeviceSettingsStatus.Verified,view.Status);
			Assert.IsTrue(view.IsUsable);
			LocalCaptureConfig effective=view.Effective;
			Assert.AreEqual("16",effective.GetString("Device.12","Bits",""));
			Assert.AreEqual("",effective.GetString("Device.12","Polarity",""),"The file's Invert is ignored: no value in the database is the default.");
			Assert.AreEqual("Wall",effective.GetString("Device.12","Source.Sensor.XRaySource",""));
			Assert.AreEqual("",effective.GetString("Device.12","Source.Capture.Timeout",""),"No tick saved yet, and shared by the rule: ignored.");
			Assert.AreEqual("4",effective.GetString("Device.12","Source.Sensor.Gain",""),"Per computer: from the file.");
			Assert.AreEqual(@"USB\VID_0000&PID_0001\EX1",effective.GetString("Device.12","Source.Sensor.UsbDevice",""),
				"A hardware identifier without a tick saved yet stays per computer.");
			Assert.AreEqual("PerSlot",effective.GetString("Device.12","SessionMode",""),"The rest of [Device.N] stays per computer.");
			CollectionAssert.AreEquivalent(new[] { "Bits","Polarity","Source.Sensor.XRaySource","Source.Capture.Timeout" },view.ListLeftoverKeys);
			StringAssert.StartsWith(view.LogNotice,"capture.ini still has driver settings for device 12; the database's are used");
			TwainCaptureOptions options=TwainCaptureOptions.FromConfig(effective,12);
			Assert.AreEqual(16,options.Bits);
			Assert.AreEqual(TwainPolarity.AsDelivered,options.Polarity);
			StringAssert.Contains(options.SourceSettings,"Sensor.XRaySource=Wall");
			StringAssert.Contains(options.SourceSettings,"Sensor.Gain=4");
			Assert.IsFalse(options.SourceSettings.Contains("Capture.Timeout"));
			//The copy has no path: a stray Save cannot write it, and the file is untouched.
			Assert.IsNull(effective.PathPrimary);
			Assert.IsNull(effective.PathFallback);
			Assert.IsFalse(effective.Save());
			Assert.AreEqual("8",LocalCaptureConfig.Load(file.PathPrimary).GetString("Device.12","Bits",""));
			//The file hash is the file's, unchanged by the database.
			Assert.AreEqual(GatedSettingsHash.Compute(file,12),GatedSettingsHash.Compute(LocalCaptureConfig.Load(file.PathPrimary),12));
		}

		[TestMethod]
		public void Effective_NotStored_IsTheFile() {
			LocalCaptureConfig file=File("[Device.12]","Bits=8","Source.Sensor.XRaySource=Handheld");
			DeviceSettingsView view=DeviceSettingsView.Build(file,12,DeviceSettingsState.FromRows(12,new[] { Row("Bits","16") }),new List<SecurityLog>());
			Assert.AreEqual(DeviceSettingsStatus.NotStored,view.Status);
			Assert.IsTrue(view.IsUsable);
			Assert.AreEqual("",view.HashForRecord);
			Assert.AreEqual("8",view.Effective.GetString("Device.12","Bits",""));
			Assert.AreEqual("Handheld",view.Effective.GetString("Device.12","Source.Sensor.XRaySource",""));
			Assert.IsNull(view.Effective.PathPrimary,"Also a copy.");
			Assert.AreEqual(DeviceSettingsStatus.NotStored,DeviceSettingsView.Load(file,12,null,null).Status,"No store: not stored.");
		}

		[TestMethod]
		public void Effective_AComputerWithoutSettingsCap_UsesTheImageKeys_NotTheSharedDriverValues() {
			LocalCaptureConfig file=File("[Device.12]","Bits=8");
			DeviceSettingsState state=Stored(Row("Bits","14"),Row("Source.Sensor.XRaySource","Wall"));
			DeviceSettingsView view=DeviceSettingsView.Build(file,12,state,new List<SecurityLog> { EntryLog(state) });
			Assert.IsTrue(view.IsSourceSettingsUnused);
			TwainCaptureOptions options=TwainCaptureOptions.FromConfig(view.Effective,12);
			Assert.AreEqual(14,options.Bits);
			Assert.AreEqual("",options.SourceSettings,"Nothing to send without SettingsCap, so the open does not fail.");
			Assert.AreEqual("",options.SourceSettingsError);
		}

		[TestMethod]
		public void Check_RowsWithoutAnEntry_OrChangedSince_ChangedOutside_WithTheKeys_AndTheSessionsSentence() {
			LocalCaptureConfig file=File("[Device.12]","SettingsCap=0x8101");
			DeviceSettingsState stateSaved=Stored(Row("Bits","16"),Row("Source.Sensor.XRaySource","Wall"));
			DeviceSettingsView viewNoEntry=DeviceSettingsView.Build(file,12,stateSaved,new List<SecurityLog>());
			Assert.AreEqual(DeviceSettingsStatus.ChangedOutside,viewNoEntry.Status,"Rows without an entry.");
			Assert.IsFalse(viewNoEntry.IsUsable);
			StringAssert.StartsWith(viewNoEntry.Text,DeviceSettingsView.TextChangedOutside);
			DeviceSettingsState stateNow=Stored(Row("Bits","16"),Row("Source.Sensor.XRaySource","Handheld"),Row("PerComputerKeys","Source.Sensor.Gain"));
			DeviceSettingsView view=DeviceSettingsView.Build(file,12,stateNow,new List<SecurityLog> { EntryLog(stateSaved) });
			Assert.AreEqual(DeviceSettingsStatus.ChangedOutside,view.Status);
			CollectionAssert.AreEqual(new[] { "Source.Sensor.XRaySource","PerComputerKeys" },view.ListChangedKeys);
			Assert.AreEqual("The shared settings Source.Sensor.XRaySource and its Shared ticks of this device were changed outside Open PMS - Dental; "
				+"review them in Setup.",view.Text);
			Assert.AreEqual("Saving repairs them.",view.TextRepair);
			Assert.AreEqual("The shared setting Bits of this device was changed outside Open PMS - Dental; review it in Setup.",
				DeviceSettingsView.GetTextChangedOutside(new[] { "Bits" }));
			Assert.AreEqual("The shared settings Bits, Polarity and Source.Sensor.XRaySource of this device were changed outside Open PMS - Dental; "
				+"review them in Setup.",DeviceSettingsView.GetTextChangedOutside(new[] { "Bits","Polarity","Source.Sensor.XRaySource" }));
			Assert.AreEqual("The Shared ticks of this device were changed outside Open PMS - Dental; review them in Setup.",
				DeviceSettingsView.GetTextChangedOutside(new[] { "PerComputerKeys" }));
			Assert.AreEqual(DeviceSettingsView.TextChangedOutside,DeviceSettingsView.GetTextChangedOutside(new[] { "Stored" }),"Rows without an entry.");
			Assert.AreEqual(DeviceSettingsView.TextChangedOutside,viewNoEntry.Text);
			Assert.AreEqual("",view.HashForRecord,"Not verified: no record may name it.");
			Assert.AreEqual(DeviceSettingsStatus.Unknown,DeviceSettingsView.Build(file,12,stateSaved,null).Status,"The security log could not be read.");
			FakeDeviceSettingsStore store=new FakeDeviceSettingsStore { IsThrowOnGet=true };
			DeviceSettingsView viewUnknown=DeviceSettingsView.Load(file,12,store,new List<SecurityLog>());
			Assert.AreEqual(DeviceSettingsStatus.Unknown,viewUnknown.Status);
			Assert.IsFalse(viewUnknown.IsUsable);
			StringAssert.Contains(viewUnknown.Text,"The database is not reachable");
		}
		#endregion The effective settings and the check

		#region Test capture's record
		[TestMethod]
		public void VerificationRecord_DeviceSettingsHashPair_WrittenWhenStored_ReadsAsBeforeWithout() {
			CaptureVerificationRecord record=CaptureControllerHarness.PassedRecord(new string('b',64));
			string textWithout=record.ToLogText();
			Assert.IsFalse(textWithout.Contains("deviceSettingsHash"),"A device that is not stored: the record reads as before.");
			string hashDevice=new string('d',64);
			record.DeviceSettingsHash=hashDevice;
			string textWith=record.ToLogText();
			StringAssert.Contains(textWith,"; deviceSettingsHash="+hashDevice);
			CaptureVerificationRecord recordRead;
			Assert.IsTrue(CaptureVerificationRecord.TryParse(textWith,out recordRead));
			Assert.AreEqual(hashDevice,recordRead.DeviceSettingsHash);
			Assert.IsTrue(CaptureVerificationRecord.TryParse(textWithout,out recordRead));
			Assert.AreEqual("",recordRead.DeviceSettingsHash);
			string imageHash=record.ImageSettingsHash;
			Assert.AreEqual(CaptureRecordMismatch.None,recordRead.GetMismatch(12,"Example Sensor DS",CaptureControllerHarness.Driver,imageHash,new string('e',64)),
				"Without the pair the device hash is not compared.");
			CaptureVerificationRecord.TryParse(textWith,out recordRead);
			Assert.AreEqual(CaptureRecordMismatch.None,recordRead.GetMismatch(12,"Example Sensor DS",CaptureControllerHarness.Driver,imageHash,hashDevice));
			Assert.AreEqual(CaptureRecordMismatch.DeviceSettings,recordRead.GetMismatch(12,"Example Sensor DS",CaptureControllerHarness.Driver,imageHash,
				new string('e',64)),"The device's shared settings changed since the test.");
			Assert.AreEqual(CaptureRecordMismatch.DeviceSettings,recordRead.GetMismatch(12,"Example Sensor DS",CaptureControllerHarness.Driver,imageHash,""));
			Assert.AreEqual(CaptureRecordMismatch.None,recordRead.GetMismatch(12,"Example Sensor DS",CaptureControllerHarness.Driver,imageHash),
				"Not compared by a caller that does not pass it.");
		}

		[TestMethod]
		public void Decision_AChangedSharedPolarityOrValue_MakesTheRecordStale_OnEveryComputer() {
			string hashGated=new string('b',64);
			DeviceSettingsState stateTested=Stored(Row("Source.Sensor.XRaySource","Wall"));
			CaptureVerificationRecord record=CaptureControllerHarness.PassedRecord(hashGated);
			record.DeviceSettingsHash=DeviceSettingsHash.Compute(stateTested);
			CaptureBitDepthInput input=new CaptureBitDepthInput {
				Options=new TwainCaptureOptions { ImagingDeviceNum=12,Bits=16,Allow16Bit=true },
				Record=record,
				ImagingDeviceNum=12,
				ComputerName="OPERATORY3",
				TwainName="Example Sensor DS",
				DriverIdentity=CaptureControllerHarness.Driver,
				GatedSettingsHash=hashGated,
				SettingsCheck=CaptureSettingsTestKit.VerifiedHash(hashGated),
				DeviceSettingsHash=DeviceSettingsHash.Compute(stateTested),
				Target=new IntraOralTarget { HasMountSlot=true,ToothNumbers="2,3" },
			};
			Assert.AreEqual(16,CaptureBitDepthDecision.Decide(input).Bits,"Another computer with the same shared settings: verified.");
			input.DeviceSettingsHash=DeviceSettingsHash.Compute(Stored(Row("Source.Sensor.XRaySource","Wall"),Row("Polarity","Invert")));
			CaptureBitDepthChoice choice=CaptureBitDepthDecision.Decide(input);
			Assert.AreEqual(8,choice.Bits);
			StringAssert.Contains(choice.ReasonFallback,"other shared settings of this device");
			input.DeviceSettingsHash=DeviceSettingsHash.Compute(stateTested);
			input.Options=new TwainCaptureOptions { ImagingDeviceNum=12,Bits=16,Allow16Bit=true,Polarity=TwainPolarity.Invert };
			Assert.AreEqual(8,CaptureBitDepthDecision.Decide(input).Bits,"The image settings a record covers changed too.");
		}
		#endregion Test capture's record
	}
}
