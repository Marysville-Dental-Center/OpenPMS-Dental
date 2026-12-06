// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ImagingCapture.Session;
using ImagingCapture.Settings;
using ImagingCapture.UI;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests {
	///<summary>DEVSET (docs/specs/sensor-settings-per-device.md, "Saving and moving"): Capture settings with a device's shared settings in a fake
	///database, on two computers' capture.ini files: the move of a device, the Shared ticks, leftovers, the repair of values changed outside, the
	///concurrent-save refusal and a computer without SettingsCap; and the readers that refuse values changed outside (the capture session, Test
	///capture).</summary>
	[TestClass]
	public class DeviceSettingsModelTests {
		private const string SchemaJson="{\"schema\":\"source-settings-schema/1\",\"source\":\"Example Sensor DS\",\"version\":\"1.4\",\"settings\":["
			+"{\"key\":\"Sensor.XRaySource\",\"type\":\"choice\",\"values\":[\"Wall\",\"Handheld\"],\"default\":\"\",\"help\":\"The X-ray source.\"},"
			+"{\"key\":\"Capture.Timeout\",\"type\":\"integer\",\"min\":10,\"max\":600,\"default\":\"180\",\"help\":\"Seconds per arming.\"},"
			+"{\"key\":\"Sensor.UsbDevice\",\"type\":\"text\",\"default\":\"\",\"help\":\"The sensor's USB instance ID.\"}]}";
		private string _tempDir;
		private string _pathA;
		private string _pathB;
		private FakeCaptureSettingsStore _store;
		private FakeDeviceSettingsStore _deviceStore;

		[TestInitialize]
		public void Init() {
			_tempDir=Path.Combine(Path.GetTempPath(),"DeviceSettingsModelTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(Path.Combine(_tempDir,"A"));
			Directory.CreateDirectory(Path.Combine(_tempDir,"B"));
			_pathA=Path.Combine(_tempDir,"A","capture.ini");
			_pathB=Path.Combine(_tempDir,"B","capture.ini");
			File.WriteAllText(Path.Combine(_tempDir,"A",TwainSourceSettings.GetSchemaFileName(12)),SchemaJson);
			File.WriteAllText(Path.Combine(_tempDir,"B",TwainSourceSettings.GetSchemaFileName(12)),SchemaJson);
			Write(_pathA,"[Session]","Enabled=1","[Device.12]","Bits=16","Polarity=AsDelivered","SettingsCap=0x8101","SettingsSchemaCap=0x8102",
				"Source.Sensor.XRaySource=Wall","Source.Capture.Timeout=180",@"Source.Sensor.UsbDevice=USB\VID_0000&PID_0001\EXAMPLEA");
			Write(_pathB,"[Session]","Enabled=1","[Device.12]","Bits=8","SettingsCap=0x8101","SettingsSchemaCap=0x8102","Source.Sensor.XRaySource=Handheld",
				@"Source.Sensor.UsbDevice=USB\VID_0000&PID_0001\EXAMPLEB");
			_store=new FakeCaptureSettingsStore();
			_deviceStore=new FakeDeviceSettingsStore { LogStore=_store };
		}

		[TestCleanup]
		public void Cleanup() {
			try {
				Directory.Delete(_tempDir,true);
			}
			catch {
			}
		}

		private static void Write(string path,params string[] arrayLines) {
			File.WriteAllBytes(path,new UTF8Encoding(false).GetBytes(string.Join("\r\n",arrayLines)+"\r\n"));
		}

		private CaptureSettingsModel Model(string path,string computerName) {
			CaptureSettingsModel model=new CaptureSettingsModel(new CaptureSettingsDevice { ImagingDeviceNum=12,Description="Intraoral sensor",
				TwainName="Example Sensor DS" },new CaptureSettingsServices {
					Store=_store,
					FuncLoadConfig=() => LocalCaptureConfig.Load(path),
					FuncGetComputerName=() => computerName,
					FuncNow=() => new DateTime(2026,11,29,9,30,0),
					DeviceSettingsStore=_deviceStore,
				});
			model.Load();
			return model;
		}

		private CaptureSettingsModel ModelA() {
			return Model(_pathA,"OPERATORY1");
		}

		private CaptureSettingsModel ModelB() {
			return Model(_pathB,"OPERATORY2");
		}

		private static CaptureSettingRow Row(CaptureSettingsModel model,string key) {
			int idx=model.IndexOf("Device",key);
			Assert.IsTrue(idx>=0,key);
			return model.ListRows[idx];
		}

		private static string FileValue(string path,string key) {
			LocalCaptureConfig config=LocalCaptureConfig.Load(path);
			return config.ContainsKey("Device.12",key) ? config.GetString("Device.12",key,"") : null;
		}

		private List<DeviceSettingsLogEntry> DeviceEntries() {
			List<DeviceSettingsLogEntry> listEntries=new List<DeviceSettingsLogEntry>();
			foreach(SecurityLog securityLog in _store.GetSetupLogEntries(12)) {
				DeviceSettingsLogEntry entry;
				if(DeviceSettingsLogEntry.TryParse(securityLog.LogText,out entry)) {
					listEntries.Add(entry);
				}
			}
			return listEntries;
		}

		///<summary>The first save on computer A moves the device.</summary>
		private CaptureSettingsModel MoveOnA() {
			CaptureSettingsModel model=ModelA();
			CaptureSettingsSaveResult result=model.Save();
			Assert.IsTrue(result.IsDeviceSaved && result.IsSaved && result.IsLogged,result.Error);
			return model;
		}

		#region The move
		[TestMethod]
		public void NotStored_TheSharedColumn_HardwareIdentifiersUnticked_AndTheMoveNotice() {
			CaptureSettingsModel model=ModelA();
			Assert.IsFalse(model.IsDeviceStored);
			Assert.AreEqual(DeviceSettingsStatus.NotStored,model.DeviceView.Status);
			Assert.AreEqual(CaptureSettingShareKind.Fixed,Row(model,"Bits").ShareKind);
			Assert.AreEqual(CaptureSettingShareKind.Fixed,Row(model,"Polarity").ShareKind);
			Assert.AreEqual(CaptureSettingShareKind.Tick,Row(model,"Source.Sensor.XRaySource").ShareKind);
			Assert.IsTrue(Row(model,"Source.Sensor.XRaySource").IsShared,"On by default.");
			Assert.IsTrue(Row(model,"Source.Capture.Timeout").IsShared);
			Assert.IsFalse(Row(model,"Source.Sensor.UsbDevice").IsShared,"The USB instance ID starts per computer.");
			Assert.AreEqual(DeviceSettingsKeys.TextHardwareReason,Row(model,"Source.Sensor.UsbDevice").SharedReason);
			Assert.AreEqual(CaptureSettingShareKind.None,Row(model,"SettingsCap").ShareKind,"The capability numbers stay per computer.");
			Assert.AreEqual(CaptureSettingShareKind.None,Row(model,"SessionMode").ShareKind);
			Assert.AreEqual(CaptureSettingsModel.TextMove,model.GetDeviceNoticeText());
			Assert.IsFalse(model.HasChanges,"The first ticks are not edits.");
			List<string> listMoves=model.GetPendingMoveTexts();
			CollectionAssert.Contains(listMoves,"[Device.12] Source.Sensor.XRaySource=Wall: capture.ini -> the database, for every computer");
			CollectionAssert.Contains(listMoves,"[Device.12] Bits=16: capture.ini -> the database, for every computer");
			Assert.IsFalse(listMoves.Any(x => x.Contains("UsbDevice")));
		}

		[TestMethod]
		public void FirstSave_MovesTheSharedKeysToTheDatabase_RemovesThemFromTheFile_AndLogsBothHashes() {
			CaptureSettingsModel model=ModelA();
			CaptureSettingsSaveResult result=model.Save();
			Assert.AreEqual("",result.Error);
			Assert.IsTrue(result.IsDeviceSaved);
			Assert.IsTrue(result.IsSaved);
			Assert.IsTrue(result.IsLogged);
			Assert.AreEqual("16",_deviceStore.GetValue(12,"Bits"));
			Assert.AreEqual("AsDelivered",_deviceStore.GetValue(12,"Polarity"));
			Assert.AreEqual("Wall",_deviceStore.GetValue(12,"Source.Sensor.XRaySource"));
			Assert.AreEqual("180",_deviceStore.GetValue(12,"Source.Capture.Timeout"));
			Assert.IsNull(_deviceStore.GetValue(12,"Source.Sensor.UsbDevice"));
			Assert.AreEqual("Source.Sensor.UsbDevice",_deviceStore.GetValue(12,"PerComputerKeys"));
			Assert.AreEqual("1",_deviceStore.GetValue(12,"Stored"));
			Assert.AreEqual("Stored",_deviceStore.ListRows.Last().SettingKey,"Stored is written last.");
			//The file keeps what is per computer.
			Assert.IsNull(FileValue(_pathA,"Bits"));
			Assert.IsNull(FileValue(_pathA,"Polarity"));
			Assert.IsNull(FileValue(_pathA,"Source.Sensor.XRaySource"));
			Assert.IsNull(FileValue(_pathA,"Source.Capture.Timeout"));
			Assert.AreEqual(@"USB\VID_0000&PID_0001\EXAMPLEA",FileValue(_pathA,"Source.Sensor.UsbDevice"));
			Assert.AreEqual("0x8101",FileValue(_pathA,"SettingsCap"));
			//Both entries: the device's (its own prefix, the saved values) and this computer's file, with the file's new hash.
			DeviceSettingsLogEntry entryDevice=DeviceEntries().Single();
			Assert.AreEqual("OPERATORY1",entryDevice.ComputerName);
			Assert.AreEqual("",entryDevice.PreviousDeviceSettingsHash);
			Assert.AreEqual("Wall",entryDevice.GetValue("Source.Sensor.XRaySource"));
			CollectionAssert.Contains(entryDevice.ListChangedKeys,"Stored");
			StringAssert.StartsWith(entryDevice.Note,"Moved to the database from capture.ini on OPERATORY1");
			CaptureSettingsLogEntry entryFile=_store.GetEntries(12).Single();
			Assert.AreEqual(GatedSettingsHash.Compute(LocalCaptureConfig.Load(_pathA),12),entryFile.GatedSettingsHash);
			Assert.IsTrue(entryFile.ListChanges.Any(x => x.Label=="Device.12.Source.Sensor.XRaySource" && x.OldValue=="Wall" && x.NewValue==""),
				"The file's entry lists what left the file.");
			StringAssert.Contains(entryFile.Note,"capture-device-settings/1");
			//Read again: stored and verified, the shared values from the database.
			Assert.IsTrue(model.IsDeviceStored);
			Assert.AreEqual(DeviceSettingsStatus.Verified,model.DeviceView.Status);
			Assert.AreEqual(CaptureSettingsStatus.Verified,model.SettingsCheck.Status);
			Assert.AreEqual("Wall",Row(model,"Source.Sensor.XRaySource").Text);
			Assert.IsTrue(Row(model,"Source.Sensor.XRaySource").IsFromDatabase);
			Assert.IsFalse(Row(model,"Source.Sensor.UsbDevice").IsShared);
			Assert.AreEqual(CaptureSettingsModel.TextStored,model.GetDeviceNoticeText());
			Assert.IsFalse(model.HasChanges);
			//A save without edits writes no new device entry.
			Assert.IsTrue(model.Save().IsLogged);
			Assert.AreEqual(1,_deviceStore.CountSaves);
		}

		[TestMethod]
		public void NotStoredAndNoKeys_TheFirstSaveStoresTheDevice() {
			Write(_pathA,"[Session]","Enabled=1");
			CaptureSettingsModel model=ModelA();
			Assert.AreEqual("",model.GetDeviceNoticeText());
			Assert.IsTrue(model.Save().IsDeviceSaved);
			Assert.AreEqual("1",_deviceStore.GetValue(12,"Stored"));
			CollectionAssert.AreEqual(new[] { "PerComputerKeys","Stored" },_deviceStore.ListRows.Select(x => x.SettingKey).ToArray(),
				"No shared key has a value; the driver's USB ID starts per computer.");
			Assert.AreEqual("Source.Sensor.UsbDevice",_deviceStore.GetValue(12,"PerComputerKeys"));
		}
		#endregion The move

		#region Ticks
		[TestMethod]
		public void Untick_MovesTheValueToThisComputersFile_Tick_MovesThisComputersValueToTheDatabase() {
			CaptureSettingsModel model=MoveOnA();
			int idxSource=model.IndexOf("Device","Source.Sensor.XRaySource");
			int idxUsb=model.IndexOf("Device","Source.Sensor.UsbDevice");
			Assert.IsTrue(model.SetShared(idxSource,false));
			Assert.IsTrue(model.SetShared(idxUsb,true));
			Assert.IsFalse(model.SetShared(model.IndexOf("Device","Bits"),false),"The image keys are always shared.");
			Assert.IsTrue(model.HasChanges);
			List<string> listMoves=model.GetPendingMoveTexts();
			CollectionAssert.Contains(listMoves,"[Device.12] Source.Sensor.XRaySource: shared by every computer -> this computer only (capture.ini)");
			CollectionAssert.Contains(listMoves,"[Device.12] Source.Sensor.UsbDevice: this computer -> shared by every computer (database)");
			string hashBefore=model.DeviceView.CurrentHash;
			CaptureSettingsSaveResult result=model.Save();
			Assert.IsTrue(result.IsDeviceSaved && result.IsLogged,result.Error);
			Assert.IsNull(_deviceStore.GetValue(12,"Source.Sensor.XRaySource"));
			Assert.AreEqual("Source.Sensor.XRaySource",_deviceStore.GetValue(12,"PerComputerKeys"));
			Assert.AreEqual(@"USB\VID_0000&PID_0001\EXAMPLEA",_deviceStore.GetValue(12,"Source.Sensor.UsbDevice"));
			Assert.AreEqual("Wall",FileValue(_pathA,"Source.Sensor.XRaySource"));
			Assert.IsNull(FileValue(_pathA,"Source.Sensor.UsbDevice"));
			DeviceSettingsLogEntry entry=DeviceEntries().Last();
			Assert.AreEqual(hashBefore,entry.PreviousDeviceSettingsHash);
			CollectionAssert.Contains(entry.ListChangedKeys,"PerComputerKeys","Moving a key between shared and per computer is logged.");
			Assert.AreEqual(DeviceSettingsStatus.Verified,model.DeviceView.Status);
			Assert.IsFalse(Row(model,"Source.Sensor.XRaySource").IsShared);
			Assert.IsTrue(Row(model,"Source.Sensor.UsbDevice").IsShared,"The stored tick wins over the rule.");
			//Another computer has no value of the unticked key until it sets one.
			Write(_pathB,"[Device.12]","SettingsCap=0x8101");
			CaptureSettingsModel modelB=ModelB();
			Assert.AreEqual("",Row(modelB,"Source.Sensor.XRaySource").Text);
			Assert.IsFalse(Row(modelB,"Source.Sensor.XRaySource").IsShared);
		}
		#endregion Ticks

		#region Other computers
		[TestMethod]
		public void AnotherComputer_SeesTheDatabasesValues_TheLeftoverNotice_AndItsSaveRemovesThem() {
			MoveOnA();
			CaptureSettingsModel modelB=ModelB();
			Assert.IsTrue(modelB.IsDeviceStored);
			Assert.AreEqual("16",Row(modelB,"Bits").Text,"The database's Bits, not the file's 8.");
			Assert.AreEqual("Wall",Row(modelB,"Source.Sensor.XRaySource").Text);
			Assert.AreEqual(@"USB\VID_0000&PID_0001\EXAMPLEB",Row(modelB,"Source.Sensor.UsbDevice").Text,"Per computer: B's own.");
			StringAssert.Contains(modelB.GetDeviceNoticeText(),CaptureSettingsModel.TextLeftovers);
			CollectionAssert.AreEquivalent(new[] { "Bits","Source.Sensor.XRaySource" },modelB.DeviceView.ListLeftoverKeys);
			Assert.AreEqual(16,TwainCaptureOptions.FromConfig(modelB.DeviceView.Effective,12).Bits);
			string hashFileBefore=GatedSettingsHash.Compute(LocalCaptureConfig.Load(_pathB),12);
			CaptureSettingsSaveResult result=modelB.Save();
			Assert.IsTrue(result.IsSaved && result.IsLogged,result.Error);
			Assert.IsFalse(result.IsDeviceSaved,"Nothing of the device changed.");
			Assert.AreEqual(1,_deviceStore.CountSaves);
			Assert.IsNull(FileValue(_pathB,"Bits"));
			Assert.IsNull(FileValue(_pathB,"Source.Sensor.XRaySource"));
			Assert.AreEqual(@"USB\VID_0000&PID_0001\EXAMPLEB",FileValue(_pathB,"Source.Sensor.UsbDevice"));
			CaptureSettingsLogEntry entryB=_store.GetEntries(12).Last();
			Assert.AreEqual("OPERATORY2",entryB.ComputerName);
			Assert.AreEqual(hashFileBefore,entryB.PreviousGatedSettingsHash);
			Assert.AreEqual(GatedSettingsHash.Compute(LocalCaptureConfig.Load(_pathB),12),entryB.GatedSettingsHash,"The file's new hash.");
			Assert.IsFalse(modelB.GetDeviceNoticeText().Contains(CaptureSettingsModel.TextLeftovers));
		}

		[TestMethod]
		public void AComputerWithoutSettingsCap_IsToldTheSharedDriverValuesAreNotUsed() {
			MoveOnA();
			Write(_pathB,"[Device.12]","Bits=8");
			CaptureSettingsModel modelB=ModelB();
			StringAssert.Contains(modelB.GetDeviceNoticeText(),CaptureSettingsModel.TextSourceSettingsUnused);
			TwainCaptureOptions options=TwainCaptureOptions.FromConfig(modelB.DeviceView.Effective,12);
			Assert.AreEqual(16,options.Bits,"It still uses the shared image keys.");
			Assert.AreEqual("",options.SourceSettings);
		}
		#endregion Other computers

		#region Changed outside and concurrent saves
		[TestMethod]
		public void RowsChangedOutside_ShownAndRefused_ASetupSaveRepairsThem() {
			MoveOnA();
			_deviceStore.SetRow(12,"Source.Sensor.XRaySource","Handheld");//by hand in the database
			CaptureSettingsModel model=ModelA();
			Assert.AreEqual(DeviceSettingsStatus.ChangedOutside,model.DeviceView.Status);
			Assert.AreEqual("The shared setting Source.Sensor.XRaySource of this device was changed outside Open PMS - Dental; review it in Setup. "
				+"Saving repairs it.",model.GetDeviceNoticeText());
			CaptureSettingRow row=Row(model,"Source.Sensor.XRaySource");
			Assert.IsTrue(row.IsChangedOutside);
			Assert.AreEqual("Wall",row.SavedText);
			Assert.AreEqual("Handheld",row.Text);
			Assert.IsFalse(Row(model,"Bits").IsChangedOutside);
			CaptureSettingChange change=model.GetChangesOutside().Single();
			Assert.AreEqual("[Device.12] Source.Sensor.XRaySource: Wall -> Handheld "+CaptureSettingChange.TextChangedOutside,change.GetText());
			CaptureSettingsSaveResult result=model.Save();
			Assert.IsTrue(result.IsDeviceSaved && result.IsLogged,result.Error);
			StringAssert.Contains(result.DeviceEntry.Note,"1 value(s) changed outside Open PMS - Dental were accepted");
			Assert.AreEqual(DeviceSettingsStatus.Verified,model.DeviceView.Status);
			Assert.AreEqual("Handheld",Row(model,"Source.Sensor.XRaySource").Text);
		}

		[TestMethod]
		public void ConcurrentSave_TheSecondIsRefused_NothingSaved() {
			MoveOnA();
			CaptureSettingsModel modelA=ModelA();
			CaptureSettingsModel modelB=ModelB();
			modelA.SetText(modelA.IndexOf("Device","Bits"),"14");
			Assert.IsTrue(modelA.Save().IsDeviceSaved);
			modelB.SetText(modelB.IndexOf("Device","Polarity"),"Invert");
			string fileBefore=File.ReadAllText(_pathB);
			CaptureSettingsSaveResult result=modelB.Save();
			Assert.IsFalse(result.IsDeviceSaved);
			Assert.IsFalse(result.IsSaved);
			Assert.IsTrue(result.IsDeviceChangedSinceLoad);
			StringAssert.StartsWith(result.Error,ImagingDeviceSettings.TEXT_CHANGED);
			Assert.AreEqual(fileBefore,File.ReadAllText(_pathB),"Not even B's leftovers were removed.");
			Assert.AreEqual("14",_deviceStore.GetValue(12,"Bits"));
			Assert.AreEqual("AsDelivered",_deviceStore.GetValue(12,"Polarity"));
			_deviceStore.ThrowOnSave=ImagingDeviceSettings.TEXT_LOCKED;
			CaptureSettingsModel modelB2=ModelB();
			modelB2.SetText(modelB2.IndexOf("Device","Polarity"),"Invert");
			CaptureSettingsSaveResult resultLocked=modelB2.Save();
			Assert.IsTrue(resultLocked.IsDeviceChangedSinceLoad);
			StringAssert.StartsWith(resultLocked.Error,ImagingDeviceSettings.TEXT_LOCKED);
		}
		#endregion Changed outside and concurrent saves

		#region The readers
		[TestMethod]
		public void Launcher_ValuesChangedOutside_TheSourceDoesNotOpen() {
			MoveOnA();
			_deviceStore.SetRow(12,"Source.Sensor.XRaySource","Handheld");
			LocalCaptureConfig config=LocalCaptureConfig.Load(_pathA);
			FakeCaptureSessionStore sessionStore=new FakeCaptureSessionStore();
			sessionStore.ListSetupLogs.AddRange(_store.GetSetupLogEntries(12));
			FakeWindowRunner windowRunner=new FakeWindowRunner();
			List<string> listLog=new List<string>();
			CaptureSessionLauncher launcher=new CaptureSessionLauncher(new CaptureSessionServices {
				Store=sessionStore,
				RadiographStore=new FakeSessionRadiographStore(),
				FuncCreateSession=() => new FakeTwainCaptureSession(),
				FuncCreateDispatcher=() => new QueueCaptureDispatcher(),
				Clock=new FakeCaptureClock(),
				FuncLoadConfig=() => config,
				FuncGetComputerName=() => "OPERATORY1",
				ActionWriteLog=line => listLog.Add(line),
				WindowRunner=windowRunner,
				DeviceSettingsStore=_deviceStore,
			});
			CaptureSessionLaunchRequest request=new CaptureSessionLaunchRequest {
				Patient=CaptureControllerHarness.Pat(),
				PatNum=55,
				FuncGetPatNumCur=() => 55,
				ImagingDevice=CaptureControllerHarness.Device(),
				CategoryDefNum=20,
			};
			CaptureSessionLaunchResult result=launcher.Run(request);
			Assert.AreEqual(CaptureSessionLaunchKind.Refused,result.Kind,result.Reason);
			Assert.AreEqual("The shared setting Source.Sensor.XRaySource of this device was changed outside Open PMS - Dental; review it in Setup.",
				result.Reason);
			Assert.AreEqual(0,windowRunner.CountShown);
			//Repaired: the session starts with the database's values.
			ModelA().Save();
			sessionStore.ListSetupLogs.Clear();
			sessionStore.ListSetupLogs.AddRange(_store.GetSetupLogEntries(12));
			config=LocalCaptureConfig.Load(_pathA);
			CaptureSessionSetup setup=null;
			windowRunner.ActionWhileShown=controller => {
				setup=(CaptureSessionSetup)typeof(CaptureSessionController).GetField("_setup",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(controller);
				controller.Begin();
				controller.OnClosing();
			};
			result=launcher.Run(request);
			Assert.AreEqual(CaptureSessionLaunchKind.Completed,result.Kind,result.Reason);
			Assert.IsNotNull(setup);
			StringAssert.Contains(setup.Options.SourceSettings,"Sensor.XRaySource=Handheld");
			StringAssert.Contains(setup.Options.SourceSettings,@"Sensor.UsbDevice=USB\VID_0000&PID_0001\EXAMPLEA");
			Assert.AreEqual(DeviceSettingsHash.Compute(DeviceSettingsState.FromRows(12,_deviceStore.GetRows(12))),setup.DeviceSettingsHash);
			Assert.IsNull(setup.Config.PathPrimary,"The session runs with the pathless effective copy.");
		}

		[TestMethod]
		public void TestCapture_ValuesChangedOutside_DoesNotOpen_AndARecordNamesTheDeviceHash() {
			MoveOnA();
			LocalCaptureConfig config=LocalCaptureConfig.Load(_pathA);
			List<SecurityLog> listLogs=_store.GetSetupLogEntries(12);
			CaptureSettingsCheck settingsCheck=CaptureSettingsCheck.Check(config,12,"OPERATORY1",listLogs);
			Assert.IsTrue(settingsCheck.IsVerified);
			TestCaptureDevice device=new TestCaptureDevice { ImagingDeviceNum=12,Description="Intraoral sensor",TwainName="Example Sensor DS" };
			DeviceSettingsView view=DeviceSettingsView.Load(config,12,_deviceStore,listLogs);
			TestCaptureModel model=new TestCaptureModel(device,config,"OPERATORY1",new ImageCategoryRule(() => new List<ImageCategoryItem>()),null,null,
				settingsCheck,view);
			Assert.IsTrue(model.CanStart);
			Assert.AreEqual("",model.DeviceSettingsText);
			StringAssert.Contains(model.Options.SourceSettings,"Sensor.XRaySource=Wall");
			StringAssert.Contains(model.GetSettingsText(),"from the database, Verified");
			_deviceStore.SetRow(12,"Polarity","Invert");
			view=DeviceSettingsView.Load(config,12,_deviceStore,listLogs);
			model=new TestCaptureModel(device,config,"OPERATORY1",new ImageCategoryRule(() => new List<ImageCategoryItem>()),null,null,settingsCheck,view);
			Assert.IsFalse(model.CanStart,"The sensor software is not opened.");
			Assert.AreEqual("The shared setting Polarity of this device was changed outside Open PMS - Dental; review it in Setup.",model.DeviceSettingsText);
		}
		#endregion The readers
	}
}
