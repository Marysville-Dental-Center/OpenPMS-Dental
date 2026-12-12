// Open Dental 26.2 (release notes, Miscellaneous): "New preference to automatically switch patients' prophy or perio recall based on completed
// procedures". Package P262-MISC; the rules are listed in docs/port-notes/P262-MISC.md. SP-RECALL (owner, 2026-12-12): the rules and the setting
// moved to the OpenPMS API with the recalls area; the program keeps only the setting's name (docs/port-notes/SP-RECALL.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
namespace OpenPmsDentalBusiness {
	///<summary>The setting "Automatically switch between the Prophy and Perio recall based on completed procedures" (Setup, Recall Types). Off by
	///default. SP-RECALL: the OpenPMS API applies the switch in its recall rule (synchRecalls; never in Recall Sync for all patients) and keeps the
	///setting, the settings part Recalls, key Recalls.SwitchProphyPerio (Api.ApiRecalls.GetSwitchProphyPerio and SaveSwitchProphyPerio), stored in the
	///forksetting row KEY_NAME as before (FORKSET-2 moved it from the preference row ForkRecallSwitchProphyPerio), so a practice that turned it on
	///keeps it. The rules (P262-MISC) are the API's: OpenPMS-Dental-API-Service docs/recalls-area.md, section 2.</summary>
	public static class RecallProphyPerioSwitch {
		///<summary>The forksetting row. Boolean, default off. Global. INFERRED: Open Dental's name is not public.</summary>
		public const string KEY_NAME="RecallSwitchProphyPerio";
	}
}
