// Routine maintenance (docs/specs/routine-maintenance.md, "Permissions and the audit trail"): audit trail entries.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>The audit trail (securitylog) entries of routine maintenance. Item changes are logged under MaintenanceSetup, recorded completions
	///and their corrections under MaintenanceRecord; FKey is the MaintItemNum. The user and time are the logged-on user and the server's, as for
	///every entry.</summary>
	public static class MaintAudit {
		public static string GetTextAdded(MaintItem maintItem) {
			return "Maintenance item added: "+maintItem.ItemName;
		}

		public static string GetTextEdited(MaintItem maintItem,string changes) {
			return "Maintenance item edited: "+maintItem.ItemName+(string.IsNullOrEmpty(changes) ? "" : " ("+changes+")");
		}

		public static string GetTextHidden(MaintItem maintItem,bool isHidden) {
			return (isHidden ? "Maintenance item hidden: " : "Maintenance item shown again: ")+maintItem.ItemName;
		}

		public static string GetTextDeleted(MaintItem maintItem) {
			return "Maintenance item deleted: "+maintItem.ItemName;
		}

		///<summary>"Maintenance recorded: name, done 2026-11-02, due 2026-11-01" and ", flagged" when a value was flagged, ", corrective actions
		///recorded" when they were filled in (MAINT-2). Dates in yyyy-MM-dd, so the entry reads the same everywhere.</summary>
		public static string GetTextRecorded(MaintItem maintItem,MaintRecord maintRecord) {
			string text="Maintenance recorded: "+maintItem.ItemName+", done "+MaintValues.DateToDb(maintRecord.DateDone);
			if(maintRecord.DateDue.Year>1880) {
				text+=", due "+MaintValues.DateToDb(maintRecord.DateDue);
			}
			if(maintRecord.IsFlagged) {
				text+=", flagged";
			}
			if(!string.IsNullOrWhiteSpace(maintRecord.CorrectiveActions)) {
				text+=", corrective actions recorded";
			}
			return text;
		}

		///<summary>"Maintenance completion corrected: name, done 2026-11-02 (MaintRecordNum 7): " and every change of the plan, separated by "; ", for
		///example "Temperature: '119.5 C' to '121.5 C'; Spore test: 'fail' to 'pass'; note: '(blank)' to 'Re-read the gauge'", then ", now flagged"
		///or ", no longer flagged" when the completion's flag changes. itemName is the item's name (it may be blank when the item is gone).</summary>
		public static string GetTextCorrected(string itemName,MaintRecord maintRecordOld,MaintCorrections.CorrectionPlan correctionPlan) {
			string text="Maintenance completion corrected: "+itemName+", done "+MaintValues.DateToDb(maintRecordOld.DateDone)+" (MaintRecordNum "
				+maintRecordOld.MaintRecordNum+"): "+string.Join("; ",correctionPlan.ListChanges);
			if(correctionPlan.IsFlagChanged(maintRecordOld)) {
				text+=correctionPlan.MaintRecord.IsFlagged ? ", now flagged" : ", no longer flagged";
			}
			return text;
		}

		///<summary>"Maintenance work days changed: Mon, Tue, Wed, Thu, Fri to Mon, Tue, Wed, Thu, Fri, Sat" (MAINT-2, section 7). Weekday names in
		///English, the same on every workstation.</summary>
		public static string GetTextWorkDaysChanged(int weekdaysOld,int weekdaysNew) {
			return "Maintenance work days changed: "+GetWeekdaysLogText(weekdaysOld)+" to "+GetWeekdaysLogText(weekdaysNew);
		}

		///<summary>The weekdays of a mask in English, Sunday first: "Mon, Wed, Fri"; "(none)" for an empty mask.</summary>
		public static string GetWeekdaysLogText(int weekdays) {
			string[] arrayNames={ "Sun","Mon","Tue","Wed","Thu","Fri","Sat" };
			List<string> listNames=new List<string>();
			for(int i=0;i<7;i++) {
				if(MaintSchedules.HasWeekday(weekdays,(DayOfWeek)i)) {
					listNames.Add(arrayNames[i]);
				}
			}
			return listNames.Count==0 ? "(none)" : string.Join(", ",listNames);
		}

		///<summary>The step picture changes of an item edit as the audit trail writes them (MAINT-2, section 7): "picture added to step 2", "picture
		///removed from step 3", "picture replaced on step 1"; steps are counted from 1 in the new order. listStepsOld are the stored steps (by
		///MaintStepNum); a new step with a picture is "added". Empty when no picture changed.</summary>
		public static List<string> GetStepPictureChanges(List<MaintStep> listStepsOld,
			List<MaintStep> listStepsNew)
		{
			List<string> listChanges=new List<string>();
			listStepsOld=listStepsOld??new List<MaintStep>();
			listStepsNew=listStepsNew??new List<MaintStep>();
			for(int i=0;i<listStepsNew.Count;i++) {
				MaintStep maintStepNew=listStepsNew[i];
				MaintStep maintStepOld=maintStepNew.MaintStepNum==0 ? null : listStepsOld.Find(x => x.MaintStepNum==maintStepNew.MaintStepNum);
				string fileOld=maintStepOld?.ImageFileName??"";
				string fileNew=maintStepNew.ImageFileName??"";
				if(fileOld==fileNew) {
					continue;
				}
				int stepNumber=i+1;
				if(fileOld=="") {
					listChanges.Add("picture added to step "+stepNumber);
				}
				else if(fileNew=="") {
					listChanges.Add("picture removed from step "+stepNumber);
				}
				else {
					listChanges.Add("picture replaced on step "+stepNumber);
				}
			}
			return listChanges;
		}

		///<summary>Logs a change to an item under MaintenanceSetup.</summary>
		public static void LogSetup(MaintItem maintItem,string logText) {
			SecurityLogs.MakeLogEntry(EnumPermType.MaintenanceSetup,0,logText,maintItem.MaintItemNum,DateTime.MinValue);
		}

		///<summary>Logs a recorded completion under MaintenanceRecord.</summary>
		public static void LogRecorded(MaintItem maintItem,MaintRecord maintRecord) {
			SecurityLogs.MakeLogEntry(EnumPermType.MaintenanceRecord,0,GetTextRecorded(maintItem,maintRecord),maintItem.MaintItemNum,DateTime.MinValue);
		}
	}
}
