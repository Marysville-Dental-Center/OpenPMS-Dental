// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 3.8): the shared capture settings of an imaging device, saved whole through the OpenPMS API, which
// takes the same lock, compares the same signature and writes the same security-log line as ImagingDeviceSettings.Save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using DbImagingDeviceSettings=OpenPmsDentalBusiness.ImagingDeviceSettings;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>ImagingDeviceSettings.Save and GetForDevice, once routed.</summary>
	public static class ImagingDeviceSettingsSave {
		///<summary>The rows of the device, in the order they were added. Throws ApiException when they cannot be read.</summary>
		public static List<ImagingDeviceSetting> GetForDevice(long imagingDeviceNum) {
			if(imagingDeviceNum<=0) {
				return new List<ImagingDeviceSetting>();
			}
			return SetupListCalls.Send<ApiImagingDeviceSettings>(new ApiCall(ApiOperations.GetImagingDeviceSettings) { PathValues=SetupListCalls.Path(nameof(ImagingDevice.ImagingDeviceNum),imagingDeviceNum) }).Value!
				.Items.Select(x => new ImagingDeviceSetting { ImagingDeviceSettingNum=x.ImagingDeviceSettingNum,ImagingDeviceNum=imagingDeviceNum,SettingKey=x.SettingKey,SettingValue=x.SettingValue,
					DateTEdit=x.DateTEdit==null ? DateTime.MinValue : PracticeClock.FromApi(x.DateTEdit.Value) }).ToList();
		}

		///<summary>Replaces the device's settings. signatureLoaded, the signature of the rows the window loaded, is the API's ETag. Throws an
		///ApplicationException with the words Capture settings knows (TEXT_CHANGED), and with the API's own for any other refusal, as that
		///window shows an ApplicationException and stays open.</summary>
		public static void Save(long imagingDeviceNum,string signatureLoaded,List<ImagingDeviceSetting> listSettings,string logText) {
			SaveImagingDeviceSettingsRequest saveImagingDeviceSettingsRequest=new SaveImagingDeviceSettingsRequest {
				Items=listSettings.Select(x => new SaveImagingDeviceSettingsRequestItemsItem { SettingKey=x.SettingKey,SettingValue=x.SettingValue }).ToList(),
				LogText=logText,
			};
			try {
				SetupListsApi.GetSession().Send<ApiImagingDeviceSettings>(new ApiCall(ApiOperations.SaveImagingDeviceSettings) {
					PathValues=new Dictionary<string,long> { [nameof(ImagingDevice.ImagingDeviceNum)]=imagingDeviceNum },
					IfMatch="\""+signatureLoaded+"\"",
					Body=saveImagingDeviceSettingsRequest,
				});
			}
			catch(ApiPreconditionFailedException) {
				throw new ApplicationException(Lans.g("ImagingDeviceSettings",DbImagingDeviceSettings.TEXT_CHANGED));
			}
			catch(ApiException ex) {
				throw new ApplicationException(ex.Message,ex);
			}
		}
	}
}
