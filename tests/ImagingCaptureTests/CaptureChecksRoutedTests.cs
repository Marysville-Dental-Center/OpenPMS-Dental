// READS-IMAGES (docs/port-notes/READS-IMAGES.md, section 6): what a capture compares its settings with, given to the OpenPMS API and read from it: it says the same as the line of the security log. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ImagingCapture.Settings;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using SecurityLog=OpenPmsDentalBusiness.SecurityLog;

namespace ImagingCaptureTests {
	[TestClass]
	public class CaptureChecksRoutedTests {
		private const long DEVICE=12;
		private static readonly DateTimeOffset _dateTimeOffset=new DateTimeOffset(2026,3,4,9,30,0,TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026,3,4)));

		private static CaptureChecksSettingsSavedItem Keep(CaptureSettingsSaved captureSettingsSaved,long securityLogNum) {
			return new CaptureChecksSettingsSavedItem { ComputerName=captureSettingsSaved.ComputerName,SettingsHash=captureSettingsSaved.SettingsHash,Values=captureSettingsSaved.Values,SecurityLogNum=securityLogNum,
				LogDateTime=_dateTimeOffset };
		}

		[TestMethod]
		public void SavedSettings_SayTheSame_ForEachComputer() {
			CaptureSettingsLogEntry MakeEntry(string computerName,char digit) {
				CaptureSettingsLogEntry entry=new CaptureSettingsLogEntry { ImagingDeviceNum=DEVICE,ComputerName=computerName,GatedSettingsHash=new string(digit,64),DateTimeSaved=new DateTime(2026,3,4,9,30,0),Note="Sample" };
				entry.DictGatedValues["Twain.RestrictSources"]="";//empty is something else than missing
				entry.DictGatedValues["Twain.AllowedSources"]="Sample; Source=1";
				entry.DictGatedValues["Device.Bits"]="16";
				return entry;
			}
			CaptureChecks captureChecks=new CaptureChecks();
			foreach(CaptureSettingsLogEntry entry in new[] { MakeEntry("OPERATORY1",'a'),MakeEntry("OPERATORY2",'b') }) {
				SaveCaptureChecksRequestItemsItem item=CaptureChecksRouted.ToItem(entry.ToLogText())!;
				Assert.AreEqual((DEVICE,entry.ToLogText()),(item.ImagingDeviceNum,item.LogText));
				Assert.IsNull(item.Test);
				captureChecks.SettingsSaved.Add(Keep(item.SettingsSaved!,7));
			}
			List<SecurityLog> listSecurityLogs=CaptureChecksRouted.ToEntries(DEVICE,captureChecks);
			CaptureSettingsLogEntry entryRead=CaptureSettingsLogEntry.FindLatest(listSecurityLogs,DEVICE,"operatory2");
			Assert.AreEqual((new string('b',64),new DateTime(2026,3,4,9,30,0)),(entryRead.GatedSettingsHash,entryRead.DateTimeSaved));
			CollectionAssert.AreEquivalent(new[] { "Twain.RestrictSources=","Twain.AllowedSources=Sample; Source=1","Device.Bits=16" },entryRead.DictGatedValues.Select(x => x.Key+"="+x.Value).ToArray());
			Assert.AreEqual(CaptureSettingsStatus.Verified,CaptureSettingsCheck.CheckHash(new string('a',64),DEVICE,"OPERATORY1",listSecurityLogs).Status);
			Assert.AreEqual(CaptureSettingsStatus.ChangedOutside,CaptureSettingsCheck.CheckHash(new string('c',64),DEVICE,"OPERATORY1",listSecurityLogs).Status);
			Assert.AreEqual(CaptureSettingsStatus.NeverSaved,CaptureSettingsCheck.CheckHash(new string('a',64),DEVICE,"OPERATORY3",listSecurityLogs).Status);
		}

		[TestMethod]
		public void ATestCapture_IsMatched_AndFoundGoodOrNot_AsBefore() {
			foreach(bool isConfirmed in new[] { true,false }) {
				TwainDriverIdentity twainDriverIdentity=new TwainDriverIdentity("Sample Sensor",2,5,"build 7");
				CaptureVerificationRecord record=new CaptureVerificationRecord { ImagingDeviceNum=DEVICE,SourceName="Sample Source",DriverIdentity=twainDriverIdentity,ImageSettingsHash=new string('d',64),
					DeviceSettingsHash=new string('e',64),ComputerName="OPERATORY1",DateTimeVerified=new DateTime(2026,3,4,9,30,0),BitsRequested=16,BitDepthInEffect=16,BitsDelivered=16,TransferMechanism="Memory",
					ByteOrderCheck="LooksRight",IsByteOrderConfirmed=isConfirmed,Polarity="Invert",PixelFlavor="Vanilla",IsPolarityConfirmed=true,MaxValue=60000 };
				CaptureTest test=CaptureChecksRouted.ToItem(record.ToLogText())!.Test!;
				List<SecurityLog> listSecurityLogs=CaptureChecksRouted.ToEntries(DEVICE,new CaptureChecks { Test=new CaptureChecksTest { ComputerName=test.ComputerName,SourceName=test.SourceName,
					DriverProductName=test.DriverProductName,DriverVersion=test.DriverVersion,DriverVersionInfo=test.DriverVersionInfo,ImageSettingsHash=test.ImageSettingsHash,DeviceSettingsHash=test.DeviceSettingsHash,
					BitsRequested=test.BitsRequested,BitDepthInEffect=test.BitDepthInEffect,BitsDelivered=test.BitsDelivered,TransferMechanism=test.TransferMechanism,ByteOrderCheck=test.ByteOrderCheck,
					IsByteOrderConfirmed=test.IsByteOrderConfirmed,Polarity=test.Polarity,PixelFlavor=test.PixelFlavor,IsPolarityConfirmed=test.IsPolarityConfirmed,MaxValue=test.MaxValue,SecurityLogNum=8,
					LogDateTime=_dateTimeOffset } });
				Assert.IsTrue(CaptureVerificationRecord.TryParse(listSecurityLogs.Single().LogText,out CaptureVerificationRecord recordRead));
				Assert.AreEqual((record.IsPassedFor(16),isConfirmed),(recordRead.IsPassedFor(16),recordRead.IsPassedFor(16)));
				Assert.AreEqual(CaptureRecordMismatch.None,recordRead.GetMismatch(DEVICE,"sample source",twainDriverIdentity,new string('d',64),new string('e',64)));
				Assert.AreEqual(CaptureRecordMismatch.Driver,recordRead.GetMismatch(DEVICE,"sample source",new TwainDriverIdentity("Sample Sensor",2,6,"build 7"),new string('d',64),new string('e',64)));
				Assert.AreEqual(CaptureRecordMismatch.DeviceSettings,recordRead.GetMismatch(DEVICE,"sample source",twainDriverIdentity,new string('d',64),new string('f',64)));
			}
		}

		[TestMethod]
		public void ATestCapture_SaysNull_ForWhatItDoesNotKnow() {
			string MakeText(string deviceSettingsHash,int? bitDepthInEffect,int? maxValue) => CaptureChecksRouted.ToBody(CaptureChecksRouted.ToItem(new CaptureVerificationRecord { ImagingDeviceNum=DEVICE,
				SourceName="Sample Source",DriverIdentity=new TwainDriverIdentity("Sample Sensor",2,5,"build 7"),ImageSettingsHash=new string('d',64),DeviceSettingsHash=deviceSettingsHash,ComputerName="OPERATORY1",
				DateTimeVerified=new DateTime(2026,3,4,9,30,0),BitsRequested=16,BitDepthInEffect=bitDepthInEffect,BitsDelivered=16,TransferMechanism="Memory",ByteOrderCheck="LooksRight",IsByteOrderConfirmed=true,
				Polarity="Invert",PixelFlavor="Vanilla",IsPolarityConfirmed=true,MaxValue=maxValue }.ToLogText())!).ToJsonString();
			string text=MakeText("",null,null);
			foreach(string name in new[] { "DeviceSettingsHash","BitDepthInEffect","MaxValue" }) {
				StringAssert.Contains(text,"\""+name+"\":null");
			}
			text=MakeText(new string('e',64),16,60000);
			Assert.IsFalse(text.Contains("null"),text);
			StringAssert.Contains(text,"\"MaxValue\":60000");
		}

		[TestMethod]
		public void TheSharedSettingsOfADevice_SayTheSame() {
			CaptureChecksDeviceSettingsSaved deviceSettingsSaved=new CaptureChecksDeviceSettingsSaved { ComputerName="OPERATORY1",DeviceSettingsHash=new string('a',64),LogDateTime=_dateTimeOffset,SecurityLogNum=9,
				PerComputerKeys=new List<string> { "Source.Sensor.UsbDevice" },Values=new List<CaptureSettingValue> { new CaptureSettingValue { SettingKey="Bits",SettingValue="16" } } };
			DeviceSettingsLogEntry entry=DeviceSettingsLogEntry.FindLatest(CaptureChecksRouted.ToEntries(DEVICE,new CaptureChecks { DeviceSettingsSaved=deviceSettingsSaved }),DEVICE);
			Assert.AreEqual((new string('a',64),"16","Source.Sensor.UsbDevice"),(entry.DeviceSettingsHash,entry.GetValue("Bits"),entry.ListPerComputerKeys.Single()));
			Assert.AreEqual(0,CaptureChecksRouted.ToEntries(DEVICE,new CaptureChecks()).Count);
		}

		///<summary>Another line about the device is a line and nothing more.</summary>
		[TestMethod]
		public void AnotherSetupLine_IsNoCheck() {
			Assert.IsNull(CaptureChecksRouted.ToItem("Imaging Devices"));
			Assert.IsNull(CaptureChecksRouted.ToItem(""));
		}
	}
}
