// FORKSET (docs/specs/fork-settings-table.md): the rules of the program's settings table that need no database: which keys and values are
// accepted, which settings a save changes, the security-log text, and the CRM's refresh settings read from stored values.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Comm;

namespace FORKSETTests {
	[TestClass]
	public class ForkSettingRulesTests {
		private static ForkSetting Setting(string key,string value) {
			return new ForkSetting { SettingKey=key,SettingValue=value };
		}

		[TestMethod]
		public void KeyProblem_LettersAndDigits_StartingWithACapital_AtMost64() {
			Assert.AreEqual("",ForkSettings.GetKeyProblem("CrmRefreshSeconds"));
			Assert.AreEqual("",ForkSettings.GetKeyProblem("A"));
			Assert.AreEqual("",ForkSettings.GetKeyProblem("Inbox2Minutes"));
			Assert.AreEqual("",ForkSettings.GetKeyProblem("A"+new string('b',ForkSettings.KEY_LENGTH_MAX-1)));
			Assert.AreNotEqual("",ForkSettings.GetKeyProblem("A"+new string('b',ForkSettings.KEY_LENGTH_MAX)),"Too long.");
			Assert.AreNotEqual("",ForkSettings.GetKeyProblem(null));
			Assert.AreNotEqual("",ForkSettings.GetKeyProblem(""));
			Assert.AreNotEqual("",ForkSettings.GetKeyProblem("crmRefresh"),"Starts with a small letter.");
			Assert.AreNotEqual("",ForkSettings.GetKeyProblem("2Crm"));
			Assert.AreNotEqual("",ForkSettings.GetKeyProblem("Crm.Refresh"));
			Assert.AreNotEqual("",ForkSettings.GetKeyProblem("Crm Refresh"));
			Assert.AreNotEqual("",ForkSettings.GetKeyProblem("Crm'--"));
			Assert.AreNotEqual("",ForkSettings.GetKeyProblem("CrmÉ"),"ASCII only.");
		}

		[TestMethod]
		public void ValueProblem_AtMost4000Characters_NoControlCharacterButTab() {
			Assert.AreEqual("",ForkSettings.GetValueProblem("Key",""));
			Assert.AreEqual("",ForkSettings.GetValueProblem("Key","O'Brien \"x\" C:\\a -- é\tb"));
			Assert.AreEqual("",ForkSettings.GetValueProblem("Key",new string('x',ForkSettings.VALUE_LENGTH_MAX)));
			Assert.AreNotEqual("",ForkSettings.GetValueProblem("Key",new string('x',ForkSettings.VALUE_LENGTH_MAX+1)));
			Assert.AreNotEqual("",ForkSettings.GetValueProblem("Key",null));
			Assert.AreNotEqual("",ForkSettings.GetValueProblem("Key","a\r\nb"));
			Assert.AreNotEqual("",ForkSettings.GetValueProblem("Key","a\0b"));
		}

		[TestMethod]
		public void ValidatePairs_RefusesTheWholeListForOneProblem() {
			List<ForkSetting> listOk=ForkSettings.ValidatePairs(new List<ForkSetting> { Setting("One","1"),Setting("Two","2") });
			CollectionAssert.AreEqual(new[] { "One","Two" },listOk.Select(x => x.SettingKey).ToArray());
			AssertRefused(null,"No list.");
			AssertRefused(new List<ForkSetting>(),"Nothing to save.");
			AssertRefused(new List<ForkSetting> { Setting("One","1"),null },"A missing entry.");
			AssertRefused(new List<ForkSetting> { Setting("One","1"),Setting("ONE","2") },"A key twice, ignoring case.");
			AssertRefused(new List<ForkSetting> { Setting("One","1"),Setting("bad","2") },"A bad key.");
			AssertRefused(new List<ForkSetting> { Setting("One","1"),Setting("Two","a\nb") },"A bad value.");
			AssertRefused(Enumerable.Range(0,ForkSettings.PAIRS_MAX+1).Select(x => Setting("Key"+x,"v")).ToList(),"Too many.");
			Assert.AreEqual(ForkSettings.PAIRS_MAX,ForkSettings.ValidatePairs(Enumerable.Range(0,ForkSettings.PAIRS_MAX).Select(x => Setting("Key"+x,"v")).ToList()).Count);
		}

		private static void AssertRefused(List<ForkSetting> listSettings,string message) {
			try {
				ForkSettings.ValidatePairs(listSettings);
			}
			catch(ApplicationException) {
				return;
			}
			Assert.Fail("Not refused: "+message);
		}

		[TestMethod]
		public void GetChanges_NewKeys_AndChangedValues_Ordinal() {
			Dictionary<string,ForkSetting> dictOld=new Dictionary<string,ForkSetting>(StringComparer.OrdinalIgnoreCase) {
				{ "Same",Setting("Same","60") },
				{ "Changed",Setting("Changed","10") },
				{ "Cased",Setting("Cased","abc") },
			};
			List<ForkSettingChange> listChanges=ForkSettings.GetChanges(dictOld,new List<ForkSetting> {
				Setting("Same","60"),Setting("Changed","20"),Setting("Cased","ABC"),Setting("New","5"),Setting("SAME","60") });
			CollectionAssert.AreEqual(new[] { "Changed","Cased","New" },listChanges.Select(x => x.Key).ToArray(),"A change of case is a change; a key is matched "
				+"without case.");
			Assert.AreEqual("10",listChanges[0].ValueOld);
			Assert.AreEqual("20",listChanges[0].ValueNew);
			Assert.IsNull(listChanges[2].ValueOld,"No row.");
			Assert.AreEqual(1,ForkSettings.GetChanges(new Dictionary<string,ForkSetting>(),new List<ForkSetting> { Setting("Empty","") }).Count,
				"An empty value where there is no row is a change.");
		}

		[TestMethod]
		public void LogText_NamesEachChangedKey_WithItsOldAndNewValue() {
			string text=ForkSettings.GetLogText(CrmRefreshSetting.LOG_PREFIX,new List<ForkSettingChange> {
				new ForkSettingChange("CrmRefreshSeconds","60","90"),new ForkSettingChange("CrmPollActiveMinutes",null,"20") });
			Assert.AreEqual("CRM settings: CrmRefreshSeconds 60 to 90; CrmPollActiveMinutes (none) to 20",text);
		}

		[TestMethod]
		public void CrmRefreshValues_FromStoredValues_DefaultsAndBounds() {
			CrmRefreshValues values=CrmRefreshSetting.FromValues(new Dictionary<string,string>());
			Assert.AreEqual(CrmRefreshSetting.DefaultSeconds,values.Seconds,"No row: the default.");
			Assert.AreEqual(CrmRefreshSetting.DefaultActiveMinutes,values.ActiveMinutes);
			values=CrmRefreshSetting.FromValues(new Dictionary<string,string> { { "CrmRefreshSeconds","90" },{ "CrmPollActiveMinutes","20" } });
			Assert.AreEqual(90,values.Seconds);
			Assert.AreEqual(20,values.ActiveMinutes);
			values=CrmRefreshSetting.FromValues(new Dictionary<string,string> { { "CrmRefreshSeconds","soon" },{ "CrmPollActiveMinutes","999" } });
			Assert.AreEqual(CrmRefreshSetting.DefaultSeconds,values.Seconds,"Not a number: the default.");
			Assert.AreEqual(CrmRefreshSetting.MaxActiveMinutes,values.ActiveMinutes,"Kept within the bounds.");
			Assert.AreEqual(CrmRefreshSetting.DefaultSeconds,CrmRefreshValues.Default.Seconds);
			Assert.AreEqual(CrmRefreshSetting.DefaultActiveMinutes,CrmRefreshValues.Default.ActiveMinutes);
			Assert.AreEqual("",ForkSettings.GetKeyProblem(CrmRefreshSetting.KEY_REFRESH_SECONDS));
			Assert.AreEqual("",ForkSettings.GetKeyProblem(CrmRefreshSetting.KEY_ACTIVE_MINUTES));
		}

		///<summary>The CRM's settings no longer go through the preference table: CrmRefreshSetting neither reads nor writes a preference row.</summary>
		[TestMethod]
		public void CrmRefreshSetting_UsesNoPreferenceRow() {
			string source=System.IO.File.ReadAllText(ForksetDb.FindRepoFile(System.IO.Path.Combine("OpenPmsDentalBusiness","Api","Comm","CrmSession.cs")));
			int start=source.IndexOf("public static class CrmRefreshSetting",StringComparison.Ordinal);
			int end=source.IndexOf("public sealed class CrmRefreshValues",StringComparison.Ordinal);
			Assert.IsTrue(start>0 && end>start);
			string classText=source.Substring(start,end-start);
			StringAssert.DoesNotMatch(classText,new System.Text.RegularExpressions.Regex(@"PrefC\.|Prefs\.|Signalods\."));
		}
	}
}
