// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ForkMigrationTests;
using ImagingCapture.Session;
using ImagingCapture.Settings;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace ImagingCapture.Tests.Db {
	///<summary>DEVSET (docs/specs/sensor-settings-per-device.md): a device's shared capture settings on the scratch database (CaptureDb, which the
	///fork migration runner built, SQL step 2026112901 included): ImagingDeviceSettings' rows with parameters, the unique key, the named lock and
	///the signature check, deletion with the device, the length limits, the Setup permission, the fork table's declaration, and the Capture
	///settings screen moving a device through OdDeviceSettingsStore. Synthetic devices and values only.</summary>
	[TestClass]
	public class DeviceSettingsDbTests {
		private string _folder;

		[TestInitialize]
		public void Init() {
			CaptureDb.Begin();
			_folder=Path.Combine(Path.GetTempPath(),"capdb_devset_"+Guid.NewGuid().ToString("N"));
		}

		[TestCleanup]
		public void Cleanup() {
			try {
				Directory.Delete(_folder,true);
			}
			catch {
			}
		}

		private static ImagingDeviceSetting Setting(string key,string value) {
			return new ImagingDeviceSetting { SettingKey=key,SettingValue=value };
		}

		private static string Signature(long imagingDeviceNum) {
			return ImagingDeviceSettings.GetSignature(ImagingDeviceSettings.GetForDevice(imagingDeviceNum));
		}

		private static List<SecurityLog> Entries(long imagingDeviceNum) {
			return CaptureDb.GetLogsByFKey(EnumPermType.Setup,imagingDeviceNum,DeviceSettingsLogEntry.LogPrefix);
		}

		[TestMethod]
		public void Save_WritesTheRowsWithParameters_StoredLast_AndTheSetupEntry() {
			ImagingDevice imagingDevice=CaptureDb.CreateImagingDevice("devset save");
			long num=imagingDevice.ImagingDeviceNum;
			Assert.AreEqual(0,ImagingDeviceSettings.GetForDevice(num).Count);
			//Values that would break a statement built as text: quotes, a backslash, a comment, non-ASCII.
			string valueOdd="O'Brien \"tube\" C:\\Sensor\\ -- é";
			ImagingDeviceSettings.Save(num,Signature(num),new List<ImagingDeviceSetting> { Setting("Stored","1"),Setting(" Bits ","16"),
				Setting("Source.Sensor.XRaySource",valueOdd),Setting("PerComputerKeys","Source.Sensor.UsbDevice") },"Capture device settings saved (test): one");
			List<ImagingDeviceSetting> listRows=ImagingDeviceSettings.GetForDevice(num);
			CollectionAssert.AreEqual(new[] { "Bits","Source.Sensor.XRaySource","PerComputerKeys","Stored" },listRows.Select(x => x.SettingKey).ToArray(),
				"The value rows first, Stored last, keys trimmed.");
			Assert.AreEqual(valueOdd,listRows[1].SettingValue);
			Assert.IsTrue(listRows.All(x => x.ImagingDeviceNum==num && x.DateTEdit.Year>2000));
			SecurityLog securityLog=CaptureDb.GetLogsByFKey(EnumPermType.Setup,num,"Capture device settings saved (test)").Single();
			Assert.AreEqual(0,securityLog.PatNum);
			Assert.AreEqual(Security.CurUser.UserNum,securityLog.UserNum);
			//A second save: a changed value updated, a missing key deleted, a new key inserted, Stored rewritten; the signature changes.
			string signatureBefore=Signature(num);
			ImagingDeviceSettings.Save(num,signatureBefore,new List<ImagingDeviceSetting> { Setting("Bits","14"),Setting("Polarity","Invert"),
				Setting("Stored","1") },"Capture device settings saved (test): two");
			listRows=ImagingDeviceSettings.GetForDevice(num);
			CollectionAssert.AreEquivalent(new[] { "Bits","Polarity","Stored" },listRows.Select(x => x.SettingKey).ToArray());
			Assert.AreEqual("14",listRows.Single(x => x.SettingKey=="Bits").SettingValue);
			Assert.AreNotEqual(signatureBefore,Signature(num));
		}

		[TestMethod]
		public void Save_RefusedWhenTheRowsChangedSinceLoaded_NothingWritten() {
			ImagingDevice imagingDevice=CaptureDb.CreateImagingDevice("devset stale");
			long num=imagingDevice.ImagingDeviceNum;
			string signatureLoaded=Signature(num);
			ImagingDeviceSettings.Save(num,signatureLoaded,new List<ImagingDeviceSetting> { Setting("Bits","16"),Setting("Stored","1") },"Capture device settings saved (test): A");
			string signatureNow=Signature(num);
			ApplicationException ex=null;
			try {
				ImagingDeviceSettings.Save(num,signatureLoaded,new List<ImagingDeviceSetting> { Setting("Bits","8"),Setting("Stored","1") },"Capture device settings saved (test): B");
			}
			catch(ApplicationException exCaught) {
				ex=exCaught;
			}
			Assert.IsNotNull(ex,"Another computer saved since this one loaded the rows.");
			Assert.AreEqual(ImagingDeviceSettings.TEXT_CHANGED,ex.Message);
			Assert.AreEqual(signatureNow,Signature(num),"Nothing written.");
			Assert.AreEqual(0,CaptureDb.GetLogsByFKey(EnumPermType.Setup,num,"Capture device settings saved (test): B").Count);
		}

		[TestMethod]
		public void Save_WaitsForTheNamedLock_AndIsRefusedAfterTenSeconds() {
			ImagingDevice imagingDevice=CaptureDb.CreateImagingDevice("devset lock");
			long num=imagingDevice.ImagingDeviceNum;
			Assert.AreEqual("opms_imagingdevicesetting_"+num,ImagingDeviceSettings.GetLockName(num));
			using(MySqlConnection connection=TestDb.OpenServer()) {
				Assert.AreEqual("1",TestDb.Scalar(connection,"SELECT GET_LOCK('"+ImagingDeviceSettings.GetLockName(num)+"',0)"),"Another computer's save holds it.");
				Stopwatch stopwatch=Stopwatch.StartNew();
				ApplicationException ex=null;
				try {
					ImagingDeviceSettings.Save(num,Signature(num),new List<ImagingDeviceSetting> { Setting("Stored","1") },"Capture device settings saved (test): locked");
				}
				catch(ApplicationException exCaught) {
					ex=exCaught;
				}
				Assert.IsNotNull(ex);
				Assert.AreEqual(ImagingDeviceSettings.TEXT_LOCKED,ex.Message);
				Assert.IsTrue(stopwatch.Elapsed.TotalSeconds>=ImagingDeviceSettings.LOCK_TIMEOUT_SECONDS-1,stopwatch.Elapsed.ToString());
				Assert.AreEqual(0,ImagingDeviceSettings.GetForDevice(num).Count);
				TestDb.Scalar(connection,"SELECT RELEASE_LOCK('"+ImagingDeviceSettings.GetLockName(num)+"')");
			}
			ImagingDeviceSettings.Save(num,Signature(num),new List<ImagingDeviceSetting> { Setting("Stored","1") },"Capture device settings saved (test): free");
			Assert.AreEqual(1,ImagingDeviceSettings.GetForDevice(num).Count);
			using(MySqlConnection connection=TestDb.OpenServer()) {
				Assert.AreEqual("1",TestDb.Scalar(connection,"SELECT IS_FREE_LOCK('"+ImagingDeviceSettings.GetLockName(num)+"')"),"The save released it.");
			}
		}

		[TestMethod]
		public void UniqueKey_LengthLimits_AndThePermission() {
			ImagingDevice imagingDevice=CaptureDb.CreateImagingDevice("devset limits");
			long num=imagingDevice.ImagingDeviceNum;
			ImagingDeviceSettings.Save(num,Signature(num),new List<ImagingDeviceSetting> { Setting("Bits","16") },"Capture device settings saved (test): unique");
			string error=null;
			try {
				DataCore.NonQ("INSERT INTO imagingdevicesetting (ImagingDeviceNum,SettingKey,SettingValue,DateTEdit) VALUES ("+POut.Long(num)+",'BITS','8',NOW())");
			}
			catch(Exception ex) {
				error=ex.GetBaseException().Message;
			}
			Assert.IsNotNull(error,"One row per device and key, without case.");
			StringAssert.Contains(error,"Duplicate");
			Action<List<ImagingDeviceSetting>,string> assertRefused=(listSettings,fragment) => {
				ApplicationException ex=null;
				try {
					ImagingDeviceSettings.Save(num,Signature(num),listSettings,"Capture device settings saved (test): refused");
				}
				catch(ApplicationException exCaught) {
					ex=exCaught;
				}
				Assert.IsNotNull(ex,fragment);
				StringAssert.Contains(ex.Message,fragment);
			};
			assertRefused(new List<ImagingDeviceSetting> { Setting(new string('k',256),"1") },"longer than 255");
			assertRefused(new List<ImagingDeviceSetting> { Setting("Source.Sensor.A",new string('v',ImagingDeviceSettings.VALUE_LENGTH_MAX+1)) },"longer than");
			assertRefused(new List<ImagingDeviceSetting> { Setting("Bits","16"),Setting("bits","8") },"listed twice");
			assertRefused(Enumerable.Range(0,ImagingDeviceSettings.ROWS_MAX+1).Select(x => Setting("Source.Sensor.K"+x,"1")).ToList(),"at most");
			assertRefused(new List<ImagingDeviceSetting> { Setting("","1") },"empty");
			Assert.AreEqual(0,CaptureDb.GetLogsByFKey(EnumPermType.Setup,num,"Capture device settings saved (test): refused").Count);
			CaptureDb.LogInWith(EnumPermType.ImageCreate);
			assertRefused(new List<ImagingDeviceSetting> { Setting("Bits","8") },"Only a user with Setup");
			Assert.AreEqual("16",ImagingDeviceSettings.GetForDevice(num).Single().SettingValue);
		}

		[TestMethod]
		public void DeletingTheDevice_DeletesItsRows_OnlyItsRows() {
			ImagingDevice imagingDevice=CaptureDb.CreateImagingDevice("devset delete");
			ImagingDevice imagingDeviceOther=CaptureDb.CreateImagingDevice("devset keep");
			foreach(ImagingDevice device in new[] { imagingDevice,imagingDeviceOther }) {
				ImagingDeviceSettings.Save(device.ImagingDeviceNum,Signature(device.ImagingDeviceNum),new List<ImagingDeviceSetting> { Setting("Bits","16"),
					Setting("Stored","1") },"Capture device settings saved (test): delete");
			}
			ImagingDevices.Delete(imagingDevice.ImagingDeviceNum);
			Assert.AreEqual(0,ImagingDeviceSettings.GetForDevice(imagingDevice.ImagingDeviceNum).Count);
			Assert.AreEqual(2,ImagingDeviceSettings.GetForDevice(imagingDeviceOther.ImagingDeviceNum).Count);
		}

		[TestMethod]
		public void TheForkTable_IsAsDeclared_AndTheSchemaVerifierAllowsIt() {
			SchemaVerifyResult result=ForkTables.VerifyDatabase(CaptureDb.DbName);
			Assert.AreEqual(0,result.ListDifferences.Count(x => x.Table==ImagingDeviceSettingTables.TABLE_DEVICE_SETTING),result.GetReport());
			Assert.IsTrue(SchemaVerifier.DocumentedExceptions.Any(x => x.Table==ImagingDeviceSettingTables.TABLE_DEVICE_SETTING
				&& x.Kind==SchemaDifferenceKind.ExtraTable),"Not Open Dental schema: allowed as this program's table.");
			Assert.IsTrue(DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='"+ForkVersions.PREF_FORK_MIGRATIONS_APPLIED+"'").Split(',')
				.Contains(ImagingDeviceSettingTables.LEVEL.ToString(System.Globalization.CultureInfo.InvariantCulture)),
				"The runner applied the SQL step.");
		}

		///<summary>The screen moves a device through OdDeviceSettingsStore, and the session's view of it reads back Verified through the stores the
		///session uses.</summary>
		[TestMethod]
		public void CaptureSettings_MovesTheDevice_TheSessionsViewIsVerified() {
			ImagingDevice imagingDevice=CaptureDb.CreateImagingDevice("devset move");
			long num=imagingDevice.ImagingDeviceNum;
			string section=LocalCaptureConfig.GetDeviceSection(num);
			CaptureDb.WriteCaptureIni(_folder,"["+section+"]","Bits=16","SettingsCap=0x8101","Source.Sensor.XRaySource=Wall",
				@"Source.Sensor.UsbDevice=USB\VID_0000&PID_0001\SYNTH");
			CaptureSettingsServices services=new CaptureSettingsServices {
				Store=new OdCaptureSettingsStore(),
				FuncLoadConfig=() => CaptureDb.LoadCaptureIni(_folder),
				FuncGetComputerName=() => CaptureDb.ComputerName,
				FuncNow=() => DateTime.Now,
				DeviceSettingsStore=new OdDeviceSettingsStore(),
			};
			CaptureSettingsModel model=new CaptureSettingsModel(new CaptureSettingsDevice { ImagingDeviceNum=num,Description=imagingDevice.Description,
				TwainName=imagingDevice.TwainName },services);
			model.Load();
			Assert.AreEqual(CaptureSettingsModel.TextMove,model.GetDeviceNoticeText());
			CaptureSettingsSaveResult result=model.Save();
			Assert.IsTrue(result.IsDeviceSaved && result.IsSaved && result.IsLogged,result.Error);
			Assert.AreEqual(1,Entries(num).Count);
			Assert.AreEqual(result.DeviceEntry.ToLogText(),Entries(num).Single().LogText);
			OdCaptureSessionStore sessionStore=new OdCaptureSessionStore();
			LocalCaptureConfig config=CaptureDb.LoadCaptureIni(_folder);
			List<SecurityLog> listSetupLogs=sessionStore.GetSetupLogEntries(num);
			DeviceSettingsView view=DeviceSettingsView.Load(config,num,new OdDeviceSettingsStore(),listSetupLogs);
			Assert.AreEqual(DeviceSettingsStatus.Verified,view.Status);
			Assert.IsTrue(CaptureSettingsCheck.Check(config,num,CaptureDb.ComputerName,listSetupLogs).IsVerified);
			TwainCaptureOptions options=TwainCaptureOptions.FromConfig(view.Effective,num);
			Assert.AreEqual(@"Sensor.UsbDevice=USB\VID_0000&PID_0001\SYNTH;Sensor.XRaySource=Wall",options.SourceSettings);
			Assert.IsNull(config.GetString(section,"Source.Sensor.XRaySource",null),"Moved out of the file.");
			//Changed by hand in the database: the session's view refuses it.
			DataCore.NonQ("UPDATE imagingdevicesetting SET SettingValue='Handheld' WHERE ImagingDeviceNum="+POut.Long(num)+" AND SettingKey='Source.Sensor.XRaySource'");
			view=DeviceSettingsView.Load(config,num,new OdDeviceSettingsStore(),sessionStore.GetSetupLogEntries(num));
			Assert.AreEqual(DeviceSettingsStatus.ChangedOutside,view.Status);
			CollectionAssert.AreEqual(new[] { "Source.Sensor.XRaySource" },view.ListChangedKeys);
		}
	}
}
