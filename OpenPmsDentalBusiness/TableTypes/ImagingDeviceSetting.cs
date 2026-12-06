// A sensor's driver settings saved per device in the database (docs/specs/sensor-settings-per-device.md, package DEVSET): one shared capture
// setting of one imaging device. A fork table; Open Dental has no such table.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness {
	///<summary>One capture setting of an imaging device that every computer uses (imagingdevicesetting; one row per device and key, unique key
	///ImagingDeviceKey): the image keys Bits, ByteOrder16 and Polarity, each `Source.*` key of the sensor driver whose "Shared" tick is on in
	///Capture settings, the row PerComputerKeys (the `|`-separated `Source.*` keys whose tick is off) and the row Stored (1: the device's
	///settings moved to the database). Written only by a Setup save of Capture settings (ImagingDeviceSettings.Save), which also writes the
	///Setup security-log entry the capture session checks the rows against; deleted with the device (ImagingDevices.Delete). ImagingCapture
	///reads the rows as untrusted text (DeviceSettingsState).</summary>
	[Serializable]
	[CrudTable]
	public class ImagingDeviceSetting:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long ImagingDeviceSettingNum;
		///<summary>FK to imagingdevice.ImagingDeviceNum.</summary>
		public long ImagingDeviceNum;
		///<summary>The capture.ini key of the device's [Device.N] section ("Bits", "Source.Sensor.XRaySource"), or PerComputerKeys or Stored.
		///Unique per device, without case.</summary>
		public string SettingKey;
		///<summary>The value as saved, trimmed.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.IsText)]
		public string SettingValue;
		///<summary>When the row was last written (the database server's time).</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.DateT)]
		public DateTime DateTEdit;

		///<summary></summary>
		public ImagingDeviceSetting Copy() {
			return (ImagingDeviceSetting)this.MemberwiseClone();
		}
	}
}
