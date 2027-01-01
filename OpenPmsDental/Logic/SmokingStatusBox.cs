// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, C3): the box of the smoking statuses in Medical and in the EHR window for the smoking status: None, the eight statuses of SmokingSnoMed in their order, and the
// patient's own when it is another SNOMED CT code.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class SmokingStatusBox {
		///<summary>Save wrote this for a box with nothing selected, before that was corrected. It is no status.</summary>
		private const string CODE_OF_NOTHING="2";
		private static readonly int _countStatuses=Enum.GetValues(typeof(SmokingSnoMed)).Length;

		///<summary>comboBox has None and the eight already. Another code gets an item of its own, with its description, or the code when its list was not imported (funcGetDescription gives null).</summary>
		public static void SelectStored(ComboBox comboBox,string? smokingSnoMed,Func<string,string?> funcGetDescription) {
			while(comboBox.Items.Count>_countStatuses+1) {
				comboBox.Items.RemoveAt(_countStatuses+1);//another code of before
			}
			if(string.IsNullOrEmpty(smokingSnoMed) || smokingSnoMed==CODE_OF_NOTHING) {
				comboBox.SelectedIndex=0;//None
				return;
			}
			if(Enum.TryParse("_"+smokingSnoMed,out SmokingSnoMed smokingStatus) && Enum.IsDefined(typeof(SmokingSnoMed),smokingStatus)) {
				comboBox.SelectedIndex=(int)smokingStatus+1;
				return;
			}
			comboBox.SelectedIndex=comboBox.Items.Add(funcGetDescription(smokingSnoMed)??smokingSnoMed+" ("+Lan.g("SmokingStatusBox","unknown code")+")");
		}

		///<summary>One of the eight, not None and not the patient's own other code.</summary>
		public static bool IsOneOfTheEight(int selectedIndex) {
			return selectedIndex>0 && selectedIndex<=_countStatuses;
		}

		///<summary>What comboBox calls a stored status: for one that somebody else has chosen.</summary>
		public static string GetText(ComboBox comboBox,string? smokingSnoMed) {
			if(string.IsNullOrEmpty(smokingSnoMed) || smokingSnoMed==CODE_OF_NOTHING) {
				return comboBox.GetItemText(comboBox.Items[0])??"";//None
			}
			return Enum.TryParse("_"+smokingSnoMed,out SmokingSnoMed smokingStatus) && Enum.IsDefined(typeof(SmokingSnoMed),smokingStatus)
				? comboBox.GetItemText(comboBox.Items[(int)smokingStatus+1])??"" : smokingSnoMed;
		}

		///<summary>What Save writes. Nothing selected: the box was never filled, as without the EHR features, and the stored status stays; so does another code.</summary>
		public static string GetSmokingSnoMed(int selectedIndex,string smokingSnoMedStored) {
			if(selectedIndex==0) {
				return "";
			}
			if(IsOneOfTheEight(selectedIndex)) {
				return ((SmokingSnoMed)(selectedIndex-1)).ToString().Substring(1);
			}
			return smokingSnoMedStored==CODE_OF_NOTHING ? "" : smokingSnoMedStored;
		}
	}
}
