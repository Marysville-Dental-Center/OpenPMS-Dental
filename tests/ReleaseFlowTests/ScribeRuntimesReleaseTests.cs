// SCRIBE-0 (docs/specs/scribing.md section 8.1): the program's output has whisper.cpp's native runtimes in runtimes\ (Directory.Build.targets,
// ODWhisperRuntimes), and a release leaves that one folder out until SCRIBE-1 ships dictation: the release channel and UpdateFileCopier carry the
// top of the program folder and one level of special folders only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using ProjectFileTests;

namespace ReleaseFlowTests {
	[TestClass]
	public class ScribeRuntimesReleaseTests {
		[TestMethod]
		public void BuildRelease_SkipsOnlyTheRuntimesFolder_OfTheReleaseOutput() {
			string script=TestPaths.ReadSource("tools","Build-Release.ps1").Replace("\r\n","\n");
			Match match=Regex.Match(script,@"(?m)^\$NotShippedFolders=@\(\n((?:\t.*\n)+)\)");
			Assert.IsTrue(match.Success,"Build-Release.ps1 lists the folders it does not ship yet.");
			string[] arrayEntries=match.Groups[1].Value.Split('\n').Where(x => x.Trim()!="").ToArray();
			Assert.AreEqual(1,arrayEntries.Length,"One folder: "+match.Groups[1].Value);
			StringAssert.StartsWith(arrayEntries[0].Trim(),",@('runtimes','");
			StringAssert.Contains(arrayEntries[0],"SCRIBE-1");
			//The scan of the Release output skips exactly those folders, and only there: a staging folder with one fails as an unexpected folder.
			StringAssert.Contains(script,"if(@($NotShippedFolders | Where-Object { $_[0] -eq $relative }).Count -gt 0){ continue }");
		}

		[TestMethod]
		public void ReleaseChannel_DoesNotCarryTheRuntimesFolderYet() {
			Assert.IsFalse(ForkReleases.ListSpecialDirs.Any(x => x.StartsWith("runtimes",StringComparison.OrdinalIgnoreCase)),
				"When the release channel carries the runtimes, SCRIBE-1 ships them and Build-Release.ps1 no longer skips them.");
		}

		[TestMethod]
		public void Program_SetsTheRuntimes() {
			string project=TestPaths.ReadSource("OpenPmsDental","OpenPmsDental.csproj");
			StringAssert.Contains(project,"<ODWhisperRuntimes>true</ODWhisperRuntimes>");
			string targets=TestPaths.ReadSource("Directory.Build.targets");
			StringAssert.Contains(targets,"DestinationFolder=\"$(OutDir)runtimes\\win-x64\"");
			StringAssert.Contains(targets,"DestinationFolder=\"$(OutDir)runtimes\\vulkan\\win-x64\"");
		}
	}
}
