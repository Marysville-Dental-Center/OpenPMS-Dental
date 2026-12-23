// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, section 7): what the chart's windows share once their records are saved through the OpenPMS API: a refusal shown
// with the window left open, a window that closes unsaved, and this computer's lists read again without a signal of the program's own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public static class ClinicalL {
		///<summary>Runs a save. Refused, the refusal is shown, row is as it was loaded (rowOld), and false is returned: the window stays open.</summary>
		public static bool TrySave(Action actionSave,TableBase? row=null,TableBase? rowOld=null) {
			return SetupListsL.TrySave(actionSave,row,rowOld);
		}

		///<summary>Saves one row of a window through the API, new or changed, with the security log's line. Nothing changed: nothing is sent, and the line the program
		///always wrote is written ("edited"). funcGetLogText: that line, from the row as it is saved.</summary>
		public static bool TrySaveRow<T>(T row,T rowOld,bool isNew,EnumPermType enumPermType,long patNum,Func<string> funcGetLogText) where T:TableBase {
			bool isSent=true;
			if(!TrySave(() => isSent=HealthSaves.SaveRow(row,rowOld,isNew),row,rowOld)) {
				return false;
			}
			if(!isSent) {
				SecurityLogs.MakeLogEntry(enumPermType,patNum,funcGetLogText());
			}
			return true;
		}

		///<summary>After the save of a window that closes was refused: whether it closes all the same, and its changes are lost.</summary>
		public static bool IsClosedUnsaved() {
			return MsgBox.Show(MsgBoxButtons.YesNo,Lans.g("Clinical","The changes were not saved. Close the window and lose them?"));
		}

		///<summary>After a save of one of the area's lists. Saved through the API, which signals the other computers itself: this computer's lists alone are read again.
		///Else DataValid.SetInvalid, as before.</summary>
		public static void SetInvalid(params InvalidType[] arrayInvalidTypes) {
			if(ClinicalCalls.IsOn()) {
				DataValid.SetInvalidNoSignal(arrayInvalidTypes);
				return;
			}
			DataValid.SetInvalid(arrayInvalidTypes);
		}
	}
}
