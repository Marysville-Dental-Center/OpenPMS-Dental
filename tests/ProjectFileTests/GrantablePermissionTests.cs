// Every permission the program checks must be one an administrator can give: a value that is only written to the audit trail (Open Dental has about 30)
// has no line in the Security window, so a check of one refuses everybody but the groups that once had Set All (found 2026-12-22,
// docs/specs/api-migration.md, section 8). Source scan only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class GrantablePermissionTests {
		private static readonly string[] _arrayFolders=new[] { "OpenPmsDentalBusiness","OpenPmsDental","WpfControlsOD","CentralManager" };
		private static readonly Regex _regexCommentLine=new Regex(@"^\s*//.*$",RegexOptions.Multiline);
		///<summary>A check itself, the CRM's (Can), or a permission put in a list that is checked later (listPerms; not that of
		///GroupPermissions, which says what the audit trail shows).</summary>
		private static readonly Regex _regexCheck=new Regex(@"\b(?:(?:IsAuthorized|HasPermission|IsUserAuthorized|Can)\([^;{}]*?|listPerms\.Add\()(?:EnumPermType|Permissions)\.(\w+)");
		///<summary>Granted elsewhere than by a line of its own in the tree: DashboardWidget for each widget; EhrInfoButton, Open Dental's, which "no one has by
		///default" and a user's EHR settings give. Not granted any more: the two of the wiki, whose windows nothing opens (WikiGoneTests).</summary>
		private static readonly string[] _arrayGrantedElsewhere=new[] { "DashboardWidget","EhrInfoButton","WikiAdmin","WikiListSetup" };

		[TestMethod]
		public void EveryPermissionChecked_CanBeGivenInTheSecurityWindow() {
			string root=FixtureFolder.RepoRoot();
			string textTree=Read(Path.Combine(root,"OpenPmsDental","User Controls","UserControlSecurityTree.cs"));
			HashSet<string> hashSetGrantable=new HashSet<string>(Regex.Matches(textTree,@"SetNode\([^;]*?EnumPermType\.(\w+)").Cast<Match>().Select(x => x.Groups[1].Value),StringComparer.Ordinal);
			Assert.IsTrue(hashSetGrantable.Count>150,"The Security window's lines were not found: "+hashSetGrantable.Count);
			hashSetGrantable.UnionWith(_arrayGrantedElsewhere);
			//Open Dental's own HQ-only permissions are reserved: refused for everyone on purpose (HQPERMS).
			string textEnum=File.ReadAllText(Path.Combine(root,"OpenPmsDentalBusiness","TableTypes","GroupPermission.cs"));
			List<string> listReserved=Regex.Matches(textEnum,@"\[[^\r\n]*IsODHQ[^\r\n]*\]\s*(?:\[[^\r\n]*\]\s*)*(\w+)").Cast<Match>().Select(x => x.Groups[1].Value).ToList();
			Assert.IsTrue(listReserved.Contains("SalesTaxAdjEdit"),"The reserved permissions were not found.");
			hashSetGrantable.UnionWith(listReserved);
			List<string> listProblems=new List<string>();
			foreach(string folder in _arrayFolders) {
				foreach(string path in Directory.GetFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories)) {
					string pathRelative=path.Substring(root.Length+1).Replace('\\','/');
					if(pathRelative.Contains("/obj/") || pathRelative.Contains("/bin/") || pathRelative.EndsWith("/GroupPermissions.cs",StringComparison.Ordinal)) {
						continue;
					}
					foreach(Match match in _regexCheck.Matches(Read(path))) {
						if(!hashSetGrantable.Contains(match.Groups[1].Value)) {
							listProblems.Add(pathRelative+": "+match.Groups[1].Value);
						}
					}
				}
			}
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),"Checks a permission that no administrator can give. Check one that stands in the Security window.");
		}

		private static string Read(string path) {
			return _regexCommentLine.Replace(File.ReadAllText(path),"");
		}
	}
}
