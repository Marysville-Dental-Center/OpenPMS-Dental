// RULES-A (docs/specs/inventory-answers.md, A1): each command of the Family module asks for its permission before anything else, so a user without it is
// not asked a question first. Read from the source, because the module cannot run without the program; what the commands write is tested in
// PatientSavesDbTests.Rules.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BAUDITTests {
	[TestClass]
	public class FamilyModuleWiringTests {
		private static string GetFirstStatement(string methodName) {
			string source=File.ReadAllText(ScratchDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","ControlFamily.cs"))).Replace("\r\n","\n");
			Match match=Regex.Match(source,@"\n\t\tprivate (void|bool) "+Regex.Escape(methodName)+@"\(\) \{\n\t\t\t([^\n]*)\n");
			Assert.IsTrue(match.Success,"Not found: "+methodName);
			return match.Groups[2].Value;
		}

		[TestMethod]
		public void EveryFamilyCommand_AsksForItsPermissionFirst() {
			foreach(string methodName in new[] { "ToolButGuarantor_Click","ToolButMove_Click","ToolButDelete_Click","ToolButAddSuper_Click","ToolButRemoveSuper_Click",
				"ToolButDisbandSuper_Click","IsValidForCloneAction" })
			{
				StringAssert.Contains(GetFirstStatement(methodName),"!Security.IsAuthorized(EnumPermType.PatientEdit)",methodName);
			}
			StringAssert.Contains(GetFirstStatement("ToolButDisbandSuper_Click"),"EnumPermType.SuperFamilyDisband");
			foreach(string methodName in new[] { "ToolButAddClone_Click","ToolButBreakClone_Click","ToolButSynchClone_Click" }) {
				StringAssert.Contains(GetFirstStatement(methodName),"!IsValidForCloneAction()",methodName);
			}
		}
	}
}
