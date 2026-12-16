// SIGNAL-PURGE (owner, 2026-12-16): the weekly purge of old signals and acknowledged messages is the OpenPMS API's workflow job
// SignalPurge, so the program's start-up no longer runs it and the program has no copy of its logic (docs/specs/signal-purge-api.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BSHELLTests {
	[TestClass]
	public class SignalPurgeMovedTests {
		[TestMethod]
		public void Startup_DoesNotPurgeSignals() {
			string source=TestPaths.ReadRepoFile("OpenPmsDental","Main Modules","FormOpenDental.cs");
			Assert.IsFalse(source.Contains("Signalods.ClearOldSignals();"),"The start-up purge is the API's SignalPurge job.");
			Assert.IsFalse(source.Contains("ClearOldSigMessages"));
			//The preferences are still refreshed where the purge used to need them: later start-up code reads them.
			StringAssert.Contains(source,"RefreshLocalData(InvalidType.Prefs);");
		}

		[TestMethod]
		public void PurgeMethods_AreGone() {
			//One rule per job: the logic lives in the API only, so no program computer can run it again.
			Assert.IsNull(typeof(Signalods).GetMethod("ClearOldSignals",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static));
			Assert.IsNull(typeof(SigMessages).GetMethod("ClearOldSigMessages",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static));
		}

		[TestMethod]
		public void LastClearedPreference_StaysDefined() {
			//The API's job reads and sets SignalLastClearedDate, as a computer still on an older release does, so the two purge once a week.
			Assert.IsTrue(Enum.IsDefined(typeof(PrefName),"SignalLastClearedDate"));
		}
	}
}
