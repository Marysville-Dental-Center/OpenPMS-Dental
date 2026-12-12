// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace P262MiscTests {
	///<summary>The automatic Prophy and Perio switch (Open Dental 26.2 item 41) on the scratch database: what the program still keeps of it, its setting
	///row's name and its log line. SP-RECALL (owner, 2026-12-12): the rules and the setting moved to the OpenPMS API with the recalls area, and the
	///tests of the rules (the decisions, both directions through the sync, the edge cases) moved to the API's service
	///(OpenPMS-Dental-API-Service docs/recalls-area.md, section 9); the program's routing to it is tested in OpenPmsApiTests (RecallsApiTests).
	///</summary>
	[TestClass]
	public class RecallSwitchDbTests {
		[TestInitialize]
		public void Init() {
			MiscDb.Begin();
		}

		[TestMethod]
		public void NewDatabase_HasNoSettingRow_SoTheSettingIsOff() {
			Assert.AreEqual("0",MiscDb.CountRecallSwitchRowsAtStart,"No migration step writes the row; the office turns the setting on.");
		}

		[TestMethod]
		public void Setting_IsTheProgramsOwnRow_NotAPreference() {
			Assert.IsFalse(Enum.GetNames(typeof(PrefName)).Contains(RecallProphyPerioSwitch.KEY_NAME),"Open Dental's name is not public: not in PrefName.");
			Assert.AreEqual("ForkRecallSwitchProphyPerio",ForkSettingKeys.Find(RecallProphyPerioSwitch.KEY_NAME).PrefNameBefore,
				"A forksetting row (FORKSET-2 moved it from this preference row); the OpenPMS API keeps it as Recalls.SwitchProphyPerio.");
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM preference WHERE PrefName='ForkRecallSwitchProphyPerio'"));
		}

		[TestMethod]
		public void ChangeLogLine() {
			//FORKSET-2: the audit entry of a change of the row, by the setting's display name and its values as a person reads them.
			Assert.AreEqual("Automatically switch between Prophy and Perio recall: Off to On",
				ForkSettings.GetChangeText(new ForkSettingChange(RecallProphyPerioSwitch.KEY_NAME,null,"1")));
			Assert.AreEqual("Automatically switch between Prophy and Perio recall: On to Off",
				ForkSettings.GetChangeText(new ForkSettingChange(RecallProphyPerioSwitch.KEY_NAME,"1","0")));
		}
	}
}
