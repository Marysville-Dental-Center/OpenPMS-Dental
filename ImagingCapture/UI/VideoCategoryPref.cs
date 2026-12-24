// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ImagingCapture.UI {
	///<summary>The camera photo category: the VideoImageCategoryDefault preference that every camera photo and video goes to (0: not set,
	///the next Camera click asks). It is the same preference as Setup, Imaging, "Camera photo category", so changing it needs the Setup
	///permission and is logged like a preference change.</summary>
	public static class VideoCategoryPref {
		///<summary>The current value. 0 means not set.</summary>
		public static long Get() {
			return PrefC.GetLong(PrefName.VideoImageCategoryDefault);
		}

		///<summary>True when the current user may change it (Setup permission). Shows no message.</summary>
		public static bool CanEdit() {
			return Security.IsAuthorized(EnumPermType.Setup,true);
		}

		///<summary>Saves defNumNew when it differs from defNumOld. Returns false, with error, when the user lacks the Setup permission
		///or the save failed; the preference is then unchanged. On a change it tells the other workstations (signal) and makes a
		///Setup security log entry.</summary>
		public static bool Save(long defNumOld,long defNumNew,ImageCategoryRule imageCategoryRule,out string error) {
			return Save(defNumOld,defNumNew,imageCategoryRule,"in the camera Learn window",out error);
		}

		///<summary>Save, with where it was changed for the log, for example "at the first Camera click".</summary>
		public static bool Save(long defNumOld,long defNumNew,ImageCategoryRule imageCategoryRule,string where,out string error) {
			error="";
			if(defNumNew==defNumOld) {
				return true;
			}
			if(!CanEdit()) {
				error="The camera photo category was not changed, because that needs the Setup permission.";
				return false;
			}
			try {
				if(Prefs.UpdateLong(PrefName.VideoImageCategoryDefault,defNumNew)) {
					DataValid.SetInvalid(InvalidType.Prefs);
				}
				if(OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.IsOn()) {
					return true;//MA-ROUTE-PREFS: the OpenPMS API writes the line
				}
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Camera photo category changed from "+GetLogName(imageCategoryRule,defNumOld)
					+" to "+GetLogName(imageCategoryRule,defNumNew)+" "+where+".");
			}
			catch(Exception ex) {
				error="The camera photo category could not be saved: "+ex.Message;
				return false;
			}
			return true;
		}

		private static string GetLogName(ImageCategoryRule imageCategoryRule,long defNum) {
			if(defNum==0) {
				return "(not set)";
			}
			ImageCategoryItem item=imageCategoryRule?.Find(defNum);
			return item==null ? "DefNum "+defNum : "\""+item.Name+"\"";
		}
	}
}
