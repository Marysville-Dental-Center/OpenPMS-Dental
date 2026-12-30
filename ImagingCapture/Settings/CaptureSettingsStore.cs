// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using ImagingDeviceManager.Config;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Settings {
	///<summary>The Capture settings screen's database seam: the Setup permission, the Setup security-log entries of a device (where the screen and
	///Test capture write theirs, FKey=ImagingDeviceNum), and the imaging device rows.</summary>
	public interface ICaptureSettingsStore {
		///<summary>Security.IsAuthorized(permType,suppressMessage:true): the caller shows the refusal itself.</summary>
		bool IsAuthorized(EnumPermType permType);
		///<summary>The Setup security-log entries with FKey=imagingDeviceNum.</summary>
		List<SecurityLog> GetSetupLogEntries(long imagingDeviceNum);
		///<summary>SecurityLogs.MakeLogEntry(permType,patNum,logText,fKey,DateTime.MinValue). Throws on failure.</summary>
		void MakeLogEntry(EnumPermType permType,long patNum,string logText,long fKey);
		///<summary>Every imaging device row (ImagingDevices.GetDeepCopy): a save that changes the shared [Session] or [Twain] keys logs the new hash
		///of each other device whose settings were verified.</summary>
		List<ImagingDevice> GetImagingDevices();
	}

	///<summary>ICaptureSettingsStore through OpenPmsDentalBusiness. Not exercised by the unit tests, which have no database.</summary>
	public sealed class OdCaptureSettingsStore:ICaptureSettingsStore {
		public bool IsAuthorized(EnumPermType permType) {
			return Security.IsAuthorized(permType,suppressMessage:true);
		}

		public List<SecurityLog> GetSetupLogEntries(long imagingDeviceNum) {
			return CaptureChecksRouted.GetSetupLogEntries(imagingDeviceNum);
		}

		public void MakeLogEntry(EnumPermType permType,long patNum,string logText,long fKey) {
			if(permType==EnumPermType.Setup && patNum==0) {
				CaptureChecksRouted.MakeSetupLogEntry(logText,fKey);
				return;
			}
			SecurityLogs.MakeLogEntry(permType,patNum,logText,fKey,DateTime.MinValue);
		}

		public List<ImagingDevice> GetImagingDevices() {
			return ImagingDevices.GetDeepCopy();
		}
	}

	///<summary>The Capture settings screen's connections to the rest of the program, so that it can be tested with stand-ins.</summary>
	public sealed class CaptureSettingsServices {
		public ICaptureSettingsStore Store { get; set; }
		///<summary>capture.ini, read fresh from disk on every call (LocalCaptureConfig.Load).</summary>
		public Func<LocalCaptureConfig> FuncLoadConfig { get; set; }
		///<summary>This computer (ODEnvironment.MachineName).</summary>
		public Func<string> FuncGetComputerName { get; set; }
		public Func<DateTime> FuncNow { get; set; }
		///<summary>DEVSET: the device's shared capture settings in the database (OdDeviceSettingsStore). Null: none; the screen then edits capture.ini
		///only, as before DEVSET.</summary>
		public IDeviceSettingsStore DeviceSettingsStore { get; set; }
		///<summary>IMG-DISP-2: the image categories, for the category picker of RawCategory. Null: the row is checked as a number only.</summary>
		public ImagingCapture.UI.ImageCategoryRule CategoryRule { get; set; }
		///<summary>IMG-DISP-2: the mount templates (description and default category), so that originals never go to a category staff file working
		///images in. Null: none.</summary>
		public Func<List<ImagingCapture.UI.MountTemplateCategory>> FuncGetMountTemplates { get; set; }
		///<summary>IMG-DISP-2: creates an image category with this name, no usage letters, not hidden, at the end of the list, exactly as Setup >
		///Definitions does (Defs.Insert and its DefEdit security-log entry), and returns its DefNum. Null: New... is not offered.</summary>
		public Func<string,long> FuncCreateImageCategory { get; set; }

		public static CaptureSettingsServices CreateDefault() {
			return new CaptureSettingsServices {
				Store=new OdCaptureSettingsStore(),
				FuncLoadConfig=() => LocalCaptureConfig.Load(),
				FuncGetComputerName=() => ODEnvironment.MachineName,
				FuncNow=() => DateTime.Now,
				DeviceSettingsStore=new OdDeviceSettingsStore(),
				CategoryRule=new ImagingCapture.UI.ImageCategoryRule(),
				FuncGetMountTemplates=() => MountDefs.GetDeepCopy().Select(x => new ImagingCapture.UI.MountTemplateCategory { Description=x.Description,
					DefaultCat=x.DefaultCat }).ToList(),
				FuncCreateImageCategory=CreateImageCategory,
			};
		}

		///<summary>An image category as Setup > Definitions creates one (FormDefEdit through DefL.Insert): the DefEdit security-log entry, Defs.Insert
		///at the end of the category's list, then the Defs cache is refreshed here and signalled to the other workstations.</summary>
		private static long CreateImageCategory(string name) {
			Def def=new Def {
				Category=DefCat.ImageCats,
				ItemName=name,
				ItemValue="",
				IsHidden=false,
				ItemOrder=Defs.GetDefsForCategory(DefCat.ImageCats).Count,
			};
			Defs.MakeLogEntry("Definition created: "+def.ItemName+" with category: "+def.Category.GetDescription());
			long defNum=Defs.Insert(def);
			Signalods.SetInvalid(InvalidType.Defs);
			Defs.RefreshCache();
			return defNum;
		}
	}
}
