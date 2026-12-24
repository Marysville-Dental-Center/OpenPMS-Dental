// BUGS-PREFERENCES (docs/port-notes/BUGS-PREFERENCES.md): the rules behind Setup > Preferences: what counts as a change of the user, whose value stays, the lists
// that follow the three appointment statuses, percents. Without a database, but the last test.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class PrefEditsTests {
		private readonly PrefEdits _prefEdits=new PrefEdits();
		private string _stored="a";
		private int _countWrites;

		private bool Save(string value) {
			return _prefEdits.Save("key",value,() => _stored,() => {
				_countWrites++;
				if(_stored==value) {
					return false;
				}
				_stored=value;
				return true;
			},"The setting:\r\n");
		}

		private void Record(string shown) {
			_prefEdits.StartRecording("Page");
			Assert.IsFalse(Save(shown));
			_prefEdits.EndRecording();
			Assert.AreEqual(0,_countWrites,"Recording writes nothing.");
		}

		[TestMethod]
		public void NotChanged_IsNotWritten_WhateverIsStored() {
			Record("shown");//the box may show the stored value in another way
			_stored="b";
			_prefEdits.StartSave();
			Assert.IsFalse(Save("shown"));
			Assert.AreEqual(0,_countWrites);
			Assert.IsFalse(_prefEdits.HasWritten);
			Assert.AreEqual(0,_prefEdits.ListConflicts.Count);
		}

		[TestMethod]
		public void Changed_IsWritten_AndChangedBackAfterARefusedSave_IsWrittenBack() {
			Record("a");
			_prefEdits.StartSave();
			Assert.IsTrue(Save("mine"));
			Assert.AreEqual("mine",_stored);
			Assert.IsTrue(_prefEdits.HasWritten);
			_prefEdits.StartSave();//a later page refused; the user puts the first value back and saves again
			Assert.IsTrue(Save("a"));
			Assert.AreEqual("a",_stored);
		}

		[TestMethod]
		public void ChangedHereAndThere_WaitsForTheUser() {
			Record("a");
			_stored="theirs";
			_prefEdits.StartSave();
			Assert.IsFalse(Save("mine"));
			CollectionAssert.AreEqual(new[] { "Page: The setting" },_prefEdits.ListConflicts);
			_prefEdits.SaveConflicts(isMine:false);
			Assert.AreEqual("theirs",_stored);
			Assert.AreEqual(0,_prefEdits.ListConflicts.Count);
			_prefEdits.StartSave();
			Save("mine");
			_prefEdits.SaveConflicts(isMine:true);
			Assert.AreEqual("mine",_stored);
			Assert.IsTrue(_prefEdits.HasWritten);
		}

		[TestMethod]
		public void BothTheSameValue_IsNoConflict() {
			Record("a");
			_stored="same";
			_prefEdits.StartSave();
			Assert.IsFalse(Save("same"));
			Assert.AreEqual(0,_prefEdits.ListConflicts.Count);
		}

		[TestMethod]
		public void NotRecorded_IsWrittenWhenItDiffers() {
			Assert.IsTrue(Save("b"));
			Assert.AreEqual("b",_stored);
		}

		[TestMethod]
		public void StatusLists_TakeAStatusOnce_AndNoZero() {
			Assert.AreEqual("21,22,30",ApptStatusTriggers.Add("21,22",30));
			Assert.AreEqual("21,22",ApptStatusTriggers.Add("21,0,22,",22));
			Assert.AreEqual("30",ApptStatusTriggers.Add("",30));
			Assert.AreEqual("21",ApptStatusTriggers.Remove("21,22",22));
		}

		[TestMethod]
		public void Percents_AreNumbersFrom0To100() {
			CultureInfo cultureInfoOld=Thread.CurrentThread.CurrentCulture;
			try {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				foreach(string text in new[] { "","abc","NaN","Infinity","-Infinity" }) {
					Assert.IsFalse(PercentText.TryParse(text,out _),text);
				}
				Assert.IsTrue(PercentText.TryParse("7.25",out double percent));
				Assert.AreEqual(7.25,percent);
				Thread.CurrentThread.CurrentCulture=new CultureInfo("de-DE");
				Assert.IsTrue(PercentText.TryParse("7,25",out percent));
				Assert.AreEqual(7.25,percent);
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfoOld;
			}
			Assert.IsTrue(PercentText.IsInRange(0) && PercentText.IsInRange(100));
			Assert.IsFalse(PercentText.IsInRange(-0.01) || PercentText.IsInRange(100.01));
		}

		[TestMethod]
		public void ReportingServer_ItsLogLines_NameWhatChanged() {
			ReportingServerPrefs reportingServerPrefsOld=new ReportingServerPrefs { CompName="old",DbName="reports",MySqlPassHash="osd1$a" };
			ReportingServerPrefs reportingServerPrefsNew=new ReportingServerPrefs { CompName="new",DbName="reports",MySqlPassHash="osd1$b" };
			Assert.AreEqual("Server Name changed from old to new\nMySQL Password changed",ReportingServerPrefs.GetLogText(reportingServerPrefsOld,reportingServerPrefsNew));
			Assert.AreEqual("",ReportingServerPrefs.GetLogText(reportingServerPrefsNew,reportingServerPrefsNew));
		}

		///<summary>Every page's settings are remembered when the window opens, each with the name the question about a conflict would say.</summary>
		[TestMethod]
		public void TheWindow_RemembersEverySetting_WithItsName() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup));
			Dictionary<string,string> dictTexts=new Dictionary<string,string>();
			AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				formPreferences.ShowDialog();
			},null,form => {
				PrefEdits prefEdits=AccessRig.Get<PrefEdits>(form,"_prefEdits");
				foreach(DictionaryEntry entry in AccessRig.Get<IDictionary>(prefEdits,"_dictShown")) {
					dictTexts[(string)entry.Key]=AccessRig.Get<string>(entry.Value!,"Text");
				}
			});
			Console.WriteLine(string.Join("\r\n",dictTexts.OrderBy(x => x.Value).Select(x => x.Key+" = "+x.Value)));
			CollectionAssert.AreEqual(new string[0],dictTexts.Where(x => x.Value.Trim()=="" || x.Value.EndsWith(": ",StringComparison.Ordinal)).Select(x => x.Key).ToList());
			Assert.AreEqual("Appointment, Appearance: Time Arrived trigger",dictTexts["AppointmentTimeArrivedTrigger"]);
			Assert.AreEqual("Payments prompt for Payment Type",dictTexts["PaymentsPromptForPayType"]);
			//The 358 preferences and the program's own 5 settings of docs/specs/api-preferences.md, but the ten lists that follow a status; the reporting server (5), the
			//read-only server (6), the replication delays (3) and the claim reports' time (2) are one each.
			Assert.IsTrue(dictTexts.Count>=335,dictTexts.Count+" settings");
		}
	}
}
