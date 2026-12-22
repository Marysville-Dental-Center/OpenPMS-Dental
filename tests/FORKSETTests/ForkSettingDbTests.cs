// FORKSET (docs/specs/fork-settings-table.md): the program's settings table on the scratch database (ForksetDb, which the fork migration runner
// built, SQL step 2026112911 included): ForkSettings' reads and saves with parameters, only changed values written, the security-log entry, the
// permission, the unique key, the declaration, and the CRM's refresh settings saved and read through it. Synthetic keys and values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace FORKSETTests {
	[TestClass]
	public class ForkSettingDbTests {
		[TestInitialize]
		public void Init() {
			ForksetDb.Begin();
		}

		private static ForkSetting Setting(string key,string value) {
			return new ForkSetting { SettingKey=key,SettingValue=value };
		}

		///<summary>A key of its own for each test (the tests share one database): "Test" and eight hex digits, with a word after it.</summary>
		private static string NewKey(string word) {
			return "Test"+Guid.NewGuid().ToString("N").Substring(0,8)+word;
		}

		private static string GetDateTEdit(string key) {
			return ForksetDb.Scalar("SELECT DATE_FORMAT(DateTEdit,'%Y-%m-%d %H:%i:%s') FROM forksetting WHERE SettingKey='"+key+"'");
		}

		[TestMethod]
		public void Save_InsertsWithParameters_ThenUpdatesOnlyWhatChanged_AndLogsWhatChanged() {
			string keyA=NewKey("A");
			string keyB=NewKey("B");
			string prefix="Forkset test "+keyA;
			Assert.IsNull(ForkSettings.GetValue(keyA),"No row yet.");
			//A value that would break a statement built as text: quotes, a backslash, a comment, non-ASCII.
			string valueOdd="O'Brien \"x\" C:\\a\\ -- é";
			CollectionAssert.AreEqual(new[] { keyA,keyB },ForkSettings.Save(new List<ForkSetting> { Setting(keyA,valueOdd),Setting(keyB,"1") },
				EnumPermType.Setup,prefix));
			Assert.AreEqual(valueOdd,ForkSettings.GetValue(keyA));
			Assert.AreEqual("1",ForkSettings.GetValue(keyB.ToUpperInvariant()),"The key is read without case.");
			Assert.IsTrue(string.CompareOrdinal(GetDateTEdit(keyA),"2000")>0,"The server's time.");
			List<string> listLogs=ForksetDb.GetLogTexts(EnumPermType.Setup,prefix);
			Assert.AreEqual(1,listLogs.Count);
			Assert.AreEqual(prefix+": "+keyA+" (none) to "+valueOdd+"; "+keyB+" (none) to 1",listLogs[0]);
			//An unchanged save writes nothing: no row is touched and no entry is written.
			ForksetDb.Execute("UPDATE forksetting SET DateTEdit='2020-01-02 03:04:05' WHERE SettingKey IN ('"+keyA+"','"+keyB+"')");
			Assert.AreEqual(0,ForkSettings.Save(new List<ForkSetting> { Setting(keyA,valueOdd),Setting(keyB,"1") },EnumPermType.Setup,prefix).Count);
			Assert.AreEqual("2020-01-02 03:04:05",GetDateTEdit(keyA),"An unchanged value keeps its edit time.");
			Assert.AreEqual(1,ForksetDb.GetLogTexts(EnumPermType.Setup,prefix).Count);
			//One changed value: only it is written, and the entry names only it.
			CollectionAssert.AreEqual(new[] { keyB },ForkSettings.Save(new List<ForkSetting> { Setting(keyA,valueOdd),Setting(keyB,"2") },
				EnumPermType.Setup,prefix));
			Assert.AreEqual("2020-01-02 03:04:05",GetDateTEdit(keyA));
			Assert.AreNotEqual("2020-01-02 03:04:05",GetDateTEdit(keyB));
			listLogs=ForksetDb.GetLogTexts(EnumPermType.Setup,prefix);
			Assert.AreEqual(2,listLogs.Count);
			Assert.AreEqual(prefix+": "+keyB+" 1 to 2",listLogs[1]);
			Assert.AreEqual("1",ForksetDb.Scalar("SELECT COUNT(*) FROM forksetting WHERE SettingKey='"+keyB+"'"),"One row per key.");
		}

		[TestMethod]
		public void Save_ChangeOfCase_IsAChange() {
			string key=NewKey("Case");
			ForkSettings.Save(new List<ForkSetting> { Setting(key,"abc") },EnumPermType.Setup,"Forkset test case");
			CollectionAssert.AreEqual(new[] { key },ForkSettings.Save(new List<ForkSetting> { Setting(key,"ABC") },EnumPermType.Setup,"Forkset test case"));
			Assert.AreEqual("ABC",ForkSettings.GetValue(key));
		}

		[TestMethod]
		public void Save_RefusedForABadPair_WritesNothing() {
			string key=NewKey("Refused");
			string prefix="Forkset test "+key;
			try {
				ForkSettings.Save(new List<ForkSetting> { Setting(key,"1"),Setting("not a key","2") },EnumPermType.Setup,prefix);
				Assert.Fail("A bad key refuses the save.");
			}
			catch(ApplicationException) {
			}
			Assert.IsNull(ForkSettings.GetValue(key),"Nothing written.");
			Assert.AreEqual(0,ForksetDb.GetLogTexts(EnumPermType.Setup,prefix).Count);
		}

		[TestMethod]
		public void Save_WithoutThePermission_IsRefused_NothingWritten() {
			string key=NewKey("NoSetup");
			string prefix="Forkset test "+key;
			ForksetDb.LogInWith(EnumPermType.CommContacts);
			try {
				ForkSettings.Save(new List<ForkSetting> { Setting(key,"1") },EnumPermType.Setup,prefix);
				Assert.Fail("A user without Setup cannot save.");
			}
			catch(ApplicationException ex) {
				StringAssert.Contains(ex.Message,"permission");
			}
			Assert.IsNull(ForkSettings.GetValue(key));
			Assert.AreEqual(0,ForksetDb.GetLogTexts(EnumPermType.Setup,prefix).Count);
			try {
				CrmRefreshSetting.SaveBoth(90,20);
				Assert.Fail("Setup > CRM needs Setup.");
			}
			catch(ApplicationException) {
			}
		}

		[TestMethod]
		public void UniqueKey_RefusesASecondRowDifferingOnlyInCase() {
			string key=NewKey("Unique");
			ForkSettings.Save(new List<ForkSetting> { Setting(key,"1") },EnumPermType.Setup,"Forkset test unique");
			string error=null;
			try {
				ForksetDb.Execute("INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit) VALUES ('"+key.ToUpperInvariant()+"','2',NOW())");
			}
			catch(MySqlException ex) {
				error=ex.Message;
			}
			Assert.IsNotNull(error,"The unique key compares the key without case.");
			StringAssert.Contains(error,"Duplicate");
		}

		[TestMethod]
		public void GetValues_ReadsOnlyTheNamedKeys_InOneCall() {
			string keyA=NewKey("ReadA");
			string keyB=NewKey("ReadB");
			ForkSettings.Save(new List<ForkSetting> { Setting(keyA,"a"),Setting(keyB,"b") },EnumPermType.Setup,"Forkset test read");
			Dictionary<string,string> dictValues=ForkSettings.GetValues(new[] { keyA,NewKey("Missing") });
			Assert.AreEqual(1,dictValues.Count);
			Assert.AreEqual("a",dictValues[keyA.ToLowerInvariant()],"By key without case.");
			Assert.AreEqual(0,ForkSettings.GetValues(new string[0]).Count);
			try {
				ForkSettings.GetValues(new[] { "x' OR '1'='1" });
				Assert.Fail("A bad key is refused before any statement.");
			}
			catch(ApplicationException) {
			}
		}

		///<summary>Setup > CRM's save: both values in forksetting, none in preference, one entry; the read applies the defaults and bounds.</summary>
		[TestMethod]
		public void CrmRefreshSetting_SavesAndReadsThroughTheTable_NotThePreferences() {
			Assert.IsTrue(CrmRefreshSetting.SaveBoth(90,20));
			Assert.AreEqual("90",ForkSettings.GetValue(CrmRefreshSetting.KEY_REFRESH_SECONDS));
			Assert.AreEqual("20",ForkSettings.GetValue(CrmRefreshSetting.KEY_ACTIVE_MINUTES));
			Assert.AreEqual("0",ForksetDb.Scalar("SELECT COUNT(*) FROM preference WHERE PrefName IN ('"+CrmRefreshSetting.PrefName+"','"
				+CrmRefreshSetting.PrefNameActiveMinutes+"')"),"No preference row.");
			CrmRefreshValues values=CrmRefreshSetting.Read();
			Assert.AreEqual(90,values.Seconds);
			Assert.AreEqual(20,values.ActiveMinutes);
			Assert.AreEqual(90,CrmRefreshSetting.Get());
			Assert.AreEqual(20,CrmRefreshSetting.GetActiveMinutes());
			Assert.IsFalse(CrmRefreshSetting.SaveBoth(90,20),"Unchanged.");
			Assert.IsTrue(CrmRefreshSetting.Save(120));
			Assert.AreEqual(120,CrmRefreshSetting.Get());
			Assert.IsTrue(ForksetDb.GetLogTexts(EnumPermType.Setup,CrmRefreshSetting.LOG_PREFIX+": ").Any(x => x.Contains("CrmRefreshSeconds 90 to 120")));
			ForksetDb.Execute("UPDATE forksetting SET SettingValue='5' WHERE SettingKey='"+CrmRefreshSetting.KEY_REFRESH_SECONDS+"'");
			ForksetDb.Execute("UPDATE forksetting SET SettingValue='often' WHERE SettingKey='"+CrmRefreshSetting.KEY_ACTIVE_MINUTES+"'");
			values=CrmRefreshSetting.Read();
			Assert.AreEqual(CrmRefreshSetting.MinSeconds,values.Seconds,"A stored value is kept within the bounds.");
			Assert.AreEqual(CrmRefreshSetting.DefaultActiveMinutes,values.ActiveMinutes,"Not a number: the default.");
			try {
				CrmRefreshSetting.SaveBoth(5,20);
				Assert.Fail("Outside the bounds.");
			}
			catch(ArgumentOutOfRangeException) {
			}
		}

		///<summary>SCRIBE-1d: whether a user holds Dictate down is a row of the user's own, written without a permission and without a log entry.
		///</summary>
		[TestMethod]
		public void DictationHoldToTalk_ARowForEachUser_NoPermissionNoLog() {
			long userNum=900000000+new Random().Next(1000000);
			string key=OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.GetKeyHoldToTalk(userNum);
			Assert.AreEqual("",ForkSettings.GetKeyProblem(key));
			Assert.IsFalse(OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.GetIsHoldToTalk(userNum),"Press to start, until it is changed.");
			string countLogs=ForksetDb.Scalar("SELECT COUNT(*) FROM securitylog");
			OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.SetIsHoldToTalk(userNum,false);
			Assert.IsNull(ForkSettings.GetValue(key),"The default needs no row.");
			OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.SetIsHoldToTalk(userNum,true);
			OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.SetIsHoldToTalk(userNum,true);
			Assert.IsTrue(OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.GetIsHoldToTalk(userNum));
			Assert.IsFalse(OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.GetIsHoldToTalk(userNum+1),"Another user's is their own.");
			OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.SetIsHoldToTalk(userNum,false);
			Assert.AreEqual("0",ForkSettings.GetValue(key));
			Assert.AreEqual(countLogs,ForksetDb.Scalar("SELECT COUNT(*) FROM securitylog"));
			Assert.IsFalse(OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.GetIsHoldToTalk(0),"Nobody signed in.");
			ForksetDb.Execute("DELETE FROM forksetting WHERE SettingKey='"+key+"'");
		}

		///<summary>SCRIBE-3: what a user sees first of a dictation, and the auto note they filled last, are rows of the user's own too.</summary>
		[TestMethod]
		public void DictationShowFirstAndTemplate_ARowForEachUser_NoPermissionNoLog() {
			long userNum=901000000+new Random().Next(1000000);
			string keyView=DictationComputerSettings.GetKeyShowFirst(userNum);
			string keyTemplate=DictationComputerSettings.GetKeyTemplate(userNum);
			string countLogs=ForksetDb.Scalar("SELECT COUNT(*) FROM securitylog");
			Assert.AreEqual(DictationView.AsDictated,DictationComputerSettings.GetDraftChoice(userNum).View);
			DictationComputerSettings.SetShowFirst(userNum,DictationView.AsDictated);
			Assert.IsNull(ForkSettings.GetValue(keyView),"The default needs no row.");
			AutoNote autoNote=new AutoNote { AutoNoteName="Dictated "+userNum,MainText="" };
			autoNote.AutoNoteNum=AutoNotes.Insert(autoNote);
			AutoNotes.RefreshCache();
			DictationComputerSettings.SetShowFirst(userNum,DictationView.FilledTemplate);
			DictationComputerSettings.SetTemplate(userNum,autoNote.AutoNoteNum);
			DictationDraftChoice dictationDraftChoice=DictationComputerSettings.GetDraftChoice(userNum);
			Assert.AreEqual(DictationView.FilledTemplate,dictationDraftChoice.View);
			Assert.AreEqual(autoNote.AutoNoteNum,dictationDraftChoice.AutoNoteNum);
			Assert.AreEqual(autoNote.AutoNoteName,dictationDraftChoice.AutoNoteName);
			Assert.AreEqual(DictationView.AsDictated,DictationComputerSettings.GetDraftChoice(userNum+1).View,"Another user's is their own.");
			AutoNotes.Delete(autoNote.AutoNoteNum);
			AutoNotes.RefreshCache();
			Assert.AreEqual(0L,DictationComputerSettings.GetDraftChoice(userNum).AutoNoteNum,"An auto note that is gone is none.");
			ForksetDb.Execute("UPDATE forksetting SET SettingValue='SomethingElse' WHERE SettingKey='"+keyView+"'");
			Assert.AreEqual(DictationView.AsDictated,DictationComputerSettings.GetDraftChoice(userNum).View,"A value this build does not know.");
			Assert.AreEqual(countLogs,ForksetDb.Scalar("SELECT COUNT(*) FROM securitylog"));
			ForksetDb.Execute("DELETE FROM forksetting WHERE SettingKey IN ('"+keyView+"','"+keyTemplate+"')");
		}

		[TestMethod]
		public void Table_MatchesItsDeclaration_AndTheSchemaVerifierAcceptsIt() {
			SchemaVerifyResult result=ForkTables.VerifyDatabase(ForksetDb.DbName);
			Assert.AreEqual(0,result.ListDifferences.Count(x => x.Table==ForkSettingTables.TABLE_FORK_SETTING),result.GetReport());
			SchemaVerifyResult resultOd=SchemaVerifier.VerifyDatabase(ForksetDb.DbName);
			SchemaDifference difference=resultOd.ListDifferences.Single(x => x.Table==ForkSettingTables.TABLE_FORK_SETTING);
			Assert.AreEqual(SchemaDifferenceKind.ExtraTable,difference.Kind);
			Assert.IsTrue(difference.IsExcepted,"A documented exception: the program's own table.");
			StringAssert.Contains(ForksetDb.Scalar("SELECT ValueString FROM preference WHERE PrefName='ForkMigrationsApplied'"),
				ForkSettingTables.LEVEL.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}
	}
}
