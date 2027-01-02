// READS-IMAGES (docs/port-notes/READS-IMAGES.md, section 6): what a capture compares its settings with, kept by the OpenPMS API (getImagingDeviceSettings with Checks, saveCaptureChecks) in place of the device's
// lines in the security log, which who takes X-rays may seldom read. They come as the lines that say the same, so the program compares them as it always did.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.SecurityArea;
using OpenPmsDentalBusiness.Api.SetupLists;
using SecurityLog=OpenPmsDentalBusiness.SecurityLog;
using AuditTrailLines=OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines;

namespace ImagingCapture.Settings {
	public static class CaptureChecksRouted {
		///<summary>Reading and saving go together: what one computer says another reads.</summary>
		public static bool IsOn => ImageFiles.IsOn && ImagesCalls.IsOn();

		///<summary>The Setup lines of the device that the program reads: of each kind the last. From the security log, or made of what the API keeps. Throws when they cannot be read.</summary>
		public static List<SecurityLog> GetSetupLogEntries(long imagingDeviceNum) {
			if(!IsOn) {
				return SecurityLogs.Refresh(0,new List<EnumPermType> { EnumPermType.Setup },imagingDeviceNum).ToList();
			}
			if(imagingDeviceNum<=0) {
				return new List<SecurityLog>();
			}
			CaptureChecks? captureChecks=SetupListCalls.Send<ApiImagingDeviceSettings>(new ApiCall(ApiOperations.GetImagingDeviceSettings) {
				PathValues=SetupListCalls.Path(nameof(ImagingDevice.ImagingDeviceNum),imagingDeviceNum),Query=new[] { new KeyValuePair<string,string>("Checks","true") } }).Value!.Checks;
			if(captureChecks==null) {
				throw OpenPmsDentalBusiness.Api.Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.GetImagingDeviceSettings.OperationId,"Checks");
			}
			return ToEntries(imagingDeviceNum,captureChecks);
		}

		internal static List<SecurityLog> ToEntries(long imagingDeviceNum,CaptureChecks captureChecks) {
			List<SecurityLog> listSecurityLogs=new List<SecurityLog>();
			void Add(long securityLogNum,DateTimeOffset dateTimeOffset,long? userNum,string logText) {
				listSecurityLogs.Add(new SecurityLog { SecurityLogNum=securityLogNum,PermType=EnumPermType.Setup,UserNum=userNum??0,LogDateTime=PracticeClock.FromApi(dateTimeOffset),LogText=logText,
					FKey=imagingDeviceNum,CompName="" });
			}
			foreach(CaptureChecksSettingsSavedItem settingsSaved in captureChecks.SettingsSaved) {
				CaptureSettingsLogEntry captureSettingsLogEntry=new CaptureSettingsLogEntry { ImagingDeviceNum=imagingDeviceNum,ComputerName=settingsSaved.ComputerName,GatedSettingsHash=settingsSaved.SettingsHash,
					DateTimeSaved=PracticeClock.FromApi(settingsSaved.LogDateTime) };
				foreach(CaptureSettingValue captureSettingValue in settingsSaved.Values) {
					captureSettingsLogEntry.DictGatedValues[captureSettingValue.SettingKey]=captureSettingValue.SettingValue;
				}
				Add(settingsSaved.SecurityLogNum,settingsSaved.LogDateTime,settingsSaved.UserNum,captureSettingsLogEntry.ToLogText());
			}
			if(captureChecks.DeviceSettingsSaved!=null) {
				DeviceSettingsLogEntry deviceSettingsLogEntry=new DeviceSettingsLogEntry { ImagingDeviceNum=imagingDeviceNum,ComputerName=captureChecks.DeviceSettingsSaved.ComputerName,
					DeviceSettingsHash=captureChecks.DeviceSettingsSaved.DeviceSettingsHash,DateTimeSaved=PracticeClock.FromApi(captureChecks.DeviceSettingsSaved.LogDateTime),
					ListPerComputerKeys=captureChecks.DeviceSettingsSaved.PerComputerKeys };
				foreach(CaptureSettingValue captureSettingValue in captureChecks.DeviceSettingsSaved.Values) {
					deviceSettingsLogEntry.DictValues[captureSettingValue.SettingKey]=captureSettingValue.SettingValue;
				}
				Add(captureChecks.DeviceSettingsSaved.SecurityLogNum,captureChecks.DeviceSettingsSaved.LogDateTime,captureChecks.DeviceSettingsSaved.UserNum,deviceSettingsLogEntry.ToLogText());
			}
			CaptureChecksTest? test=captureChecks.Test;
			if(test!=null) {
				CaptureVerificationRecord captureVerificationRecord=new CaptureVerificationRecord { ImagingDeviceNum=imagingDeviceNum,ComputerName=test.ComputerName,SourceName=test.SourceName,
					DriverIdentity=TwainDriverIdentity.TryParse(test.DriverProductName,test.DriverVersion,test.DriverVersionInfo),ImageSettingsHash=test.ImageSettingsHash,DeviceSettingsHash=test.DeviceSettingsHash??"",
					DateTimeVerified=PracticeClock.FromApi(test.LogDateTime),BitsRequested=test.BitsRequested,BitDepthInEffect=test.BitDepthInEffect,BitsDelivered=test.BitsDelivered,
					TransferMechanism=test.TransferMechanism,ByteOrderCheck=test.ByteOrderCheck,IsByteOrderConfirmed=test.IsByteOrderConfirmed,Polarity=test.Polarity,PixelFlavor=test.PixelFlavor,
					IsPolarityConfirmed=test.IsPolarityConfirmed,MaxValue=test.MaxValue };
				Add(test.SecurityLogNum,test.LogDateTime,test.UserNum,captureVerificationRecord.ToLogText());
			}
			return listSecurityLogs;
		}

		///<summary>SecurityLogs.MakeLogEntry of a device's Setup line: saved settings and a test capture are kept by the API too, and any other line is only a line. Throws when it is not written.</summary>
		public static void MakeSetupLogEntry(string logText,long imagingDeviceNum) {
			SaveCaptureChecksRequestItemsItem? item=IsOn ? ToItem(logText) : null;
			if(item==null && imagingDeviceNum==0) {//the camera's picture settings (CameraSettingsModel): the OpenPMS API is told that they changed, and not to what
				AuditTrailLines.Enter(new ApiAuditLine { Kind="CameraSettingsChanged",Changed=new List<string> { "Camera" } },
					() => SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,logText,imagingDeviceNum,DateTime.MinValue));
				return;
			}
			if(item==null) {
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,logText,imagingDeviceNum,DateTime.MinValue);
				return;
			}
			SetupListCalls.Send<CaptureChecksSaved>(new ApiCall(ApiOperations.SaveCaptureChecks) { Body=ToBody(item) });
		}

		///<summary>What a test capture doesn't know (a device without shared settings, a depth or a highest value that the driver doesn't tell) is said as null: the API refuses a test that leaves it out.</summary>
		internal static JsonObject ToBody(SaveCaptureChecksRequestItemsItem item) {
			JsonObject jsonObject=JsonSerializer.SerializeToNode(new SaveCaptureChecksRequest { Items=new List<SaveCaptureChecksRequestItemsItem> { item } },ApiJson.Options)!.AsObject();
			if(jsonObject[nameof(SaveCaptureChecksRequest.Items)]![0]![nameof(SaveCaptureChecksRequestItemsItem.Test)] is JsonObject jsonObjectTest) {
				foreach(string name in new[] { nameof(CaptureTest.DeviceSettingsHash),nameof(CaptureTest.BitDepthInEffect),nameof(CaptureTest.MaxValue) }.Where(x => !jsonObjectTest.ContainsKey(x))) {
					jsonObjectTest[name]=null;
				}
			}
			return jsonObject;
		}

		///<summary>Null for a line that says nothing a capture is compared with.</summary>
		internal static SaveCaptureChecksRequestItemsItem? ToItem(string logText) {
			if(CaptureSettingsLogEntry.TryParse(logText,out CaptureSettingsLogEntry entry)) {
				return new SaveCaptureChecksRequestItemsItem { ImagingDeviceNum=entry.ImagingDeviceNum,LogText=logText,SettingsSaved=new CaptureSettingsSaved { ComputerName=entry.ComputerName,
					SettingsHash=entry.GatedSettingsHash,Values=entry.DictGatedValues.Select(x => new CaptureSettingValue { SettingKey=x.Key,SettingValue=x.Value }).ToList() } };
			}
			if(!CaptureVerificationRecord.TryParse(logText,out CaptureVerificationRecord record) || record.IsLegacyFormat) {
				return null;
			}
			return new SaveCaptureChecksRequestItemsItem { ImagingDeviceNum=record.ImagingDeviceNum,LogText=logText,Test=new CaptureTest { ComputerName=record.ComputerName,SourceName=record.SourceName,
				DriverProductName=record.DriverIdentity.ProductName,DriverVersion=record.DriverIdentity.VersionText,DriverVersionInfo=record.DriverIdentity.Info??"",ImageSettingsHash=record.ImageSettingsHash,
				DeviceSettingsHash=record.DeviceSettingsHash=="" ? null : record.DeviceSettingsHash,BitsRequested=record.BitsRequested,BitDepthInEffect=record.BitDepthInEffect,BitsDelivered=record.BitsDelivered,
				TransferMechanism=record.TransferMechanism,ByteOrderCheck=record.ByteOrderCheck,IsByteOrderConfirmed=record.IsByteOrderConfirmed,Polarity=record.Polarity,PixelFlavor=record.PixelFlavor,
				IsPolarityConfirmed=record.IsPolarityConfirmed,MaxValue=record.MaxValue } };
		}
	}
}
