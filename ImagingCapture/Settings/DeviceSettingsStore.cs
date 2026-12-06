// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Settings {
	///<summary>DEVSET (docs/specs/sensor-settings-per-device.md): the database seam of a device's shared capture settings, so the models that read
	///and write them stay testable without a database.</summary>
	public interface IDeviceSettingsStore {
		///<summary>The device's rows (ImagingDeviceSettings.GetForDevice). Throws when the database cannot be read.</summary>
		List<ImagingDeviceSetting> GetRows(long imagingDeviceNum);
		///<summary>Replaces the device's rows and writes the Setup security-log entry logText, under the device's lock (ImagingDeviceSettings.Save).
		///signatureLoaded: ImagingDeviceSettings.GetSignature of the rows loaded. Throws an ApplicationException, changing nothing, when the rows
		///changed since, another computer is saving, or the user lacks Setup.</summary>
		void Save(long imagingDeviceNum,string signatureLoaded,List<ImagingDeviceSetting> listSettings,string logText);
	}

	///<summary>IDeviceSettingsStore through OpenPmsDentalBusiness (ImagingDeviceSettings). Its database tests are DeviceSettingsDbTests.</summary>
	public sealed class OdDeviceSettingsStore:IDeviceSettingsStore {
		public List<ImagingDeviceSetting> GetRows(long imagingDeviceNum) {
			return ImagingDeviceSettings.GetForDevice(imagingDeviceNum);
		}

		public void Save(long imagingDeviceNum,string signatureLoaded,List<ImagingDeviceSetting> listSettings,string logText) {
			ImagingDeviceSettings.Save(imagingDeviceNum,signatureLoaded,listSettings,logText);
		}
	}
}
