// CRASH-FOLDER (docs/specs/crash-report-folder.md, section 2): Setup > Advanced Setup > Data Paths with the folder for crash reports: looked at in the background, saved by itself after the rest of the window, and what
// the window says when it can't be used, or when the OpenPMS API does not know the setting. On this run's scratch database; no folder is asked, and nothing is kept on this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace ODOPTSTests {
	[TestClass]
	public class CrashFolderWindowTests {
		private const string FOLDER="\\\\server\\share\\crashes";
		private long _securityLogNum;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-7",null,AccessRig.NewGroup(EnumPermType.Setup));
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+CrashFolder.KEY+"'");
			ForkSettings.GetTableFromCache(true);
			CrashFolder.FuncGetFolderProblemOverride=x => "";
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
		}

		[TestCleanup]
		public void TestCleanup() {
			CrashFolder.FuncGetFolderProblemOverride=null;
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRows.FuncGetSessionOverride=null;
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+CrashFolder.KEY+"'");
			ForkSettings.GetTableFromCache(true);
		}

		private static string GetRow() {
			return DataCore.GetScalar("SELECT COALESCE((SELECT SettingValue FROM forksetting WHERE SettingKey='"+CrashFolder.KEY+"'),'(none)')");
		}

		///<summary>Opens the window, does the action, presses Save and waits until it is closed or can be saved again. Returns the messages.</summary>
		private static List<string> Save(Action<FormPath> action,Action<FormPath>? actionAfter=null,DialogResult[]? arrayAnswers=null) {
			using PrefsFor prefsFor=new PrefsFor((PrefName.AtoZfolderUsed,"0"));
			return AccessRig.Run(() => {
				using FormPath formPath=new FormPath();
				formPath.ShowDialog();
			},arrayAnswers,form => {
				FormPath formPath=(FormPath)form;
				action(formPath);
				AccessRig.Call(formPath,"butSave_Click");
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(formPath.DialogResult==DialogResult.None && !AccessRig.Get<Control>(formPath,"butOK").Enabled) {
					Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(30),"The window didn't come back.");
					Application.DoEvents();
				}
				actionAfter?.Invoke(formPath);
			});
		}

		private static void SetFolder(FormPath formPath,string folder) {
			AccessRig.Get<TextBox>(formPath,"textCrashFolder").Text=folder;
		}

		[TestMethod]
		public void AFolder_IsSaved_WithItsLine_AndTakenAwayAgain() {
			List<string> listMessages=Save(x => {
				Assert.AreEqual("",AccessRig.Get<TextBox>(x,"textCrashFolder").Text);
				StringAssert.Contains(AccessRig.Get<Label>(x,"labelCrashFolderNote").Text,"Everybody who may open the folder can read it.");
				SetFolder(x,FOLDER+"\\");
			},x => Assert.AreEqual(DialogResult.OK,x.DialogResult));
			Assert.AreEqual(0,listMessages.Count,string.Join("\r\n",listMessages));
			Assert.AreEqual(FOLDER,GetRow());
			Assert.AreEqual(FOLDER,CrashFolder.GetStored());
			Save(x => Assert.AreEqual(FOLDER,AccessRig.Get<TextBox>(x,"textCrashFolder").Text));
			Save(x => SetFolder(x,""));
			Assert.AreEqual("",GetRow());
			CollectionAssert.AreEqual(new[] { "Folder for crash reports: (none: only on each computer) to "+FOLDER,"Folder for crash reports: "+FOLDER+" to (none: only on each computer)" },
				AccessRig.LogTexts(_securityLogNum,EnumPermType.Setup).Where(x => x!="Data Path").ToList(),"A save without a change has no line.");
		}

		///<summary>Nothing of the window is saved before the folder is in order.</summary>
		[TestMethod]
		public void AFolderThatCannotBeUsed_IsSaid_AndNothingIsSaved() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.ExportPath,"before"));
			CrashFolder.FuncGetFolderProblemOverride=x => "No such folder.";
			List<string> listMessages=Save(x => {
				AccessRig.Get<TextBox>(x,"textExportPath").Text="after";
				SetFolder(x,FOLDER);
			},x => {
				Assert.AreEqual(DialogResult.None,x.DialogResult);
				Assert.AreEqual(FOLDER,AccessRig.Get<TextBox>(x,"textCrashFolder").Text,"What was typed stays.");
				Assert.IsFalse(AccessRig.Get<TextBox>(x,"textCrashFolder").ReadOnly);
			});
			StringAssert.Contains(listMessages.Single(),"No such folder.");
			Assert.AreEqual("(none)",GetRow());
			Assert.AreEqual("before",ScratchDb.GetPrefRaw("ExportPath"));
		}

		[TestMethod]
		public void AFolderOfThisComputer_IsAskedAbout_AndNoSavesNothing() {
			List<string> listMessages=Save(x => SetFolder(x,"C:\\Crashes"),x => Assert.AreEqual(DialogResult.None,x.DialogResult),new[] { DialogResult.No });
			StringAssert.Contains(listMessages.Single(),"a drive of this computer");
			Assert.AreEqual("(none)",GetRow());
			Save(x => SetFolder(x,"C:\\Crashes"),x => Assert.AreEqual(DialogResult.OK,x.DialogResult));
			Assert.AreEqual("C:\\Crashes",GetRow());
		}

		///<summary>An OpenPMS API from before the setting: the rest of the window is saved, the field says why it is not, and Save closes the window.</summary>
		[TestMethod]
		public void AnApiThatDoesNotKnowTheSetting_SpoilsNothingElse() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.ExportPath,"before"));
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			ApiRows.FuncGetSessionOverride=() => throw new ApiException("updateProgramSettings",422,"unknown_setting","","Refused.");
			List<string> listMessages=Save(x => {
				AccessRig.Get<TextBox>(x,"textExportPath").Text="after";
				SetFolder(x,FOLDER);
			},x => {
				Assert.AreEqual(DialogResult.None,x.DialogResult);
				Assert.AreEqual("",AccessRig.Get<TextBox>(x,"textCrashFolder").Text,"As it is stored.");
				Assert.IsTrue(AccessRig.Get<TextBox>(x,"textCrashFolder").ReadOnly);
				StringAssert.Contains(AccessRig.Get<Label>(x,"labelCrashFolderNote").Text,"doesn't know this setting yet");
				AccessRig.Call(x,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,x.DialogResult);
			});
			StringAssert.Contains(listMessages.Single(),"Everything else in this window is saved.");
			Assert.AreEqual("after",ScratchDb.GetPrefRaw("ExportPath"));
			Assert.AreEqual("(none)",GetRow());
		}
	}
}
