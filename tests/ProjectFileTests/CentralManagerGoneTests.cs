// CENTRAL-REMOVE (docs/specs/central-manager-removal.md): Open Dental's Central Manager left the source. Its project does not come back, nobody asks whether a user or a user group was once its own, and the
// lock that it kept for itself holds no window back. Read from the source, without a window and a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class CentralManagerGoneTests {
		private static readonly Regex _regexComment=new Regex(@"^\s*//[^\n]*$|^\s*/\*.*?\*/",RegexOptions.Multiline|RegexOptions.Singleline);
		///<summary>A question whether something was the Central Manager's own, its preferences, and its tables in a command.</summary>
		private static readonly Regex _regexUse=new Regex(@"(?<!public bool )\bIsFromCentralManager\b|\bPrefName\.(?:CentralManager\w+|ConnGroupCEMT)\b|\bUser(?:Group)?NumCEMT\s*(?:=|!=|<>|>)|"
			+@"(?i:\b(?:FROM|INTO|UPDATE|JOIN)\s+`?(?:centralconnection|connectiongroup|conngroupattach)\b)|\bcheckShowCEMTUsers\b|\bFormCentral\w+|\bFormSecurityCentralUserEdit\b");
		///<summary>Where the names stand all the same: the classes of the rows, with their generated readers and writers; the preferences that the program does not send to the API; the order that Crud's generator
		///knows.</summary>
		private static readonly string[] _arrayFilesAllowed=new[] { "Userod.cs","UserGroup.cs","UserodCrud.cs","UserGroupCrud.cs","CentralConnectionCrud.cs","PreferenceKeys.cs" };

		[TestMethod]
		public void TheProjectIsGone_AndNothingAsksForWhatWasItsOwn() {
			string root=FixtureFolder.RepoRoot();
			string separator=Path.DirectorySeparatorChar.ToString();
			Assert.AreEqual(0,!Directory.Exists(Path.Combine(root,"CentralManager")) ? 0 : Directory.GetFiles(Path.Combine(root,"CentralManager"),"*.cs",SearchOption.AllDirectories)
				.Count(x => !x.Contains(separator+"obj"+separator)),"The folder has source files.");
			foreach(string file in new[] { "OpenDental.sln","OpenDental.Local.slnf" }) {
				Assert.IsFalse(File.ReadAllText(Path.Combine(root,file)).Contains("CentralManager",StringComparison.Ordinal),file);
			}
			List<string> listFound=new List<string>();
			int count=0;
			foreach(string path in new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalBusiness","CodeBase" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))) {
				string name=Path.GetFileName(path);
				if(path.Contains(separator+"obj"+separator) || path.Contains(separator+"bin"+separator) || name.EndsWith(".g.cs",StringComparison.Ordinal) || name.StartsWith("ConvertDatabases",StringComparison.Ordinal)) {
					continue;
				}
				count++;
				if(!_arrayFilesAllowed.Contains(name)) {
					listFound.AddRange(_regexUse.Matches(_regexComment.Replace(File.ReadAllText(path),"")).Select(x => name+": "+x.Value));
				}
			}
			Assert.IsTrue(count>2000,"The program's files were not found: "+count);
			Assert.AreEqual("",string.Join(Environment.NewLine,listFound),"The Central Manager is gone: what it wrote into an office is the office's own.");
		}

		[TestMethod]
		public void TheScan_KnowsWhatWasThere() {
			foreach(string text in new[] { "listUserOds.RemoveAll(x => x.IsFromCentralManager);","PrefC.GetBool(PrefName.CentralManagerSecurityLock)","WHERE userod.UserNumCEMT > 0","SELECT * FROM conngroupattach",
				"new FormSecurityCentralUserEdit()" })
			{
				Assert.IsTrue(_regexUse.IsMatch(text),text);
			}
			Assert.IsFalse(_regexUse.IsMatch("CentralConnections.TryToConnect(chooseDatabaseInfo.CentralConnectionCur)"),"The program's own connection.");
		}
	}
}
