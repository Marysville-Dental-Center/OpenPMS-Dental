// Update Setup without Open Dental's unused update settings (UPDATE-SETUP, docs/specs/update-setup.md; the owner, 2026-12-13, "Consolidate").
// The window no longer reads or writes the seven preferences, and no program source does: their rows stay in the database, unread.
// Source scans only; no database, no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ReleaseFlowTests {
	[TestClass]
	public class UpdateSetupTests {
		///<summary>The preferences only Update Setup read; nothing reads them now (update-setup.md section 1).</summary>
		public static readonly string[] ArrayRemovedPrefs={ "UpdateServerAddress","UpdateWebsitePath","UpdateWebProxyAddress","UpdateWebProxyUserName",
			"UpdateWebProxyPassword","UpdateShowMsiButtons","UpdateMultipleDatabases" };
		///<summary>The controls of those settings, gone from the designer with HideUnusedSettings.</summary>
		private static readonly string[] _arrayRemovedControls={ "textUpdateServerAddress","label1","textWebsitePath","label3","groupBox1",
			"textWebProxyAddress","label7","textWebProxyUserName","label8","textWebProxyPassword","label9","checkShowMsi","label10","textMultiple",
			"label5","label6","HideUnusedSettings" };
		///<summary>Folders of the repository that hold no program source: the tests and their fixtures, Open Dental's generated preference pages,
		///the third-party source and build output.</summary>
		private static readonly string[] _arraySkippedFolders={ ".git",".claude","tests","UnitTests","DocumentationBuilder","third-party","bin","obj",
			"AdoptionValidation","node_modules" };

		[TestMethod]
		public void UpdateSetup_ReadsNoneOfTheRemovedPreferences() {
			string code=FileCopierStartTests.StripComments(TestPaths.ReadSource("OpenPmsDental","Forms","FormUpdateSetup.cs"));
			string designer=TestPaths.ReadSource("OpenPmsDental","Forms","FormUpdateSetup.designer.cs");
			foreach(string pref in ArrayRemovedPrefs) {
				Assert.IsFalse(Regex.IsMatch(code,@"\b"+pref+@"\b"),pref+": Update Setup no longer reads or writes it.");
			}
			foreach(string name in _arrayRemovedControls) {
				Assert.IsFalse(Regex.IsMatch(code,@"\b"+name+@"\b"),name+": gone from the code.");
				Assert.IsFalse(Regex.IsMatch(designer,@"\b"+name+@"\b"),name+": gone from the designer.");
			}
			//What stays: the notification time (read by the title countdown), Recopy and the check interval.
			StringAssert.Contains(code,"PrefC.GetDateT(PrefName.UpdateDateTime)");
			StringAssert.Contains(code,"Prefs.UpdateDateT(PrefName.UpdateDateTime,dateTimeUpdateNew)");
			StringAssert.Contains(code,"PrefL.CopyFromHereToUpdateFiles(");
			StringAssert.Contains(code,"SettingKey=UpdateCheck.KEY_INTERVAL_MINUTES");
			foreach(string name in new[] { "textUpdateTime","butChangeTime","butRecopy","labelRecopy","textUpdateCheckMinutes","butSave" }) {
				Assert.IsTrue(Regex.IsMatch(designer,@"this\.Controls\.Add\(this\."+name+@"\);"),name+": still on the window.");
			}
		}

		///<summary>No program source reads the seven preferences: no PrefName member access anywhere, and their names as text only in Open Dental's
		///conversion steps (which insert or rewrite the rows) and the adoption step (which blanks two of them). The Middle Tier, the OpenPMS API's
		///generated client and models, the setup scripts and every other window are covered by the scan.</summary>
		[TestMethod]
		public void RemovedPreferences_NothingInTheProgramReadsThem() {
			List<string> listProblems=new List<string>();
			int countFiles=0;
			foreach(string path in EnumerateSources(TestPaths.RepoRoot)) {
				countFiles++;
				string text=File.ReadAllText(path);
				string relative=path.Substring(TestPaths.RepoRoot.Length).TrimStart('\\','/').Replace('\\','/');
				string fileName=Path.GetFileName(path);
				bool isWriterOfRows=fileName.StartsWith("ConvertDatabases",StringComparison.Ordinal)
					|| relative=="OpenPmsDentalBusiness/Misc/ForkMigrations/Adoption.cs";
				foreach(string pref in ArrayRemovedPrefs) {
					if(!text.Contains(pref,StringComparison.Ordinal)) {
						continue;
					}
					if(Regex.IsMatch(text,@"\bPrefName\s*\.\s*"+pref+@"\b")) {
						listProblems.Add(relative+": PrefName."+pref);
					}
					if(relative=="OpenPmsDentalBusiness/TableTypes/Pref.cs" || isWriterOfRows || relative.StartsWith("OpenPmsDentalBusiness/Api/Generated/",StringComparison.Ordinal)) {
						continue;//the enum's member; the steps that write the rows; the API's own list of preferences, as its specification has it
					}
					if(Regex.IsMatch(text,@"\b"+pref+@"\b")) {
						listProblems.Add(relative+": "+pref);
					}
				}
			}
			Assert.IsTrue(countFiles>3000,"The program's source files: "+countFiles);
			Assert.AreEqual(0,listProblems.Count,"Sources that name a preference Update Setup no longer edits:"+Environment.NewLine
				+string.Join(Environment.NewLine,listProblems));
		}

		private static IEnumerable<string> EnumerateSources(string root) {
			Stack<string> stackFolders=new Stack<string>();
			stackFolders.Push(root);
			while(stackFolders.Count>0) {
				string folder=stackFolders.Pop();
				foreach(string sub in Directory.GetDirectories(folder)) {
					if(_arraySkippedFolders.Contains(Path.GetFileName(sub),StringComparer.OrdinalIgnoreCase)) {
						continue;
					}
					if((File.GetAttributes(sub) & FileAttributes.ReparsePoint)!=0) {
						continue;
					}
					stackFolders.Push(sub);
				}
				foreach(string path in Directory.GetFiles(folder)) {
					string extension=Path.GetExtension(path);
					if(extension.Equals(".cs",StringComparison.OrdinalIgnoreCase) || extension.Equals(".iss",StringComparison.OrdinalIgnoreCase)
						|| extension.Equals(".xaml",StringComparison.OrdinalIgnoreCase))
					{
						yield return path;
					}
				}
			}
		}
	}
}
