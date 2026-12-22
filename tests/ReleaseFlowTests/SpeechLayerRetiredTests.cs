// The speech layer of SCRIBE-0 (Whisper.net, the .NET binding of whisper.cpp, which no screen used) left the program on 2026-12-21
// (docs/port-notes/SCRIBE-0.md). Its two files, which v0.2 to v0.5.3 installed, are retired files: Build-Release.ps1 refuses them, the release
// channel never publishes them again and the setup deletes them on an upgrade. The program's build has no runtimes\ folder any more, so the
// release's scan of the Release output skips no folder but Helper32\, the shipped one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using ProjectFileTests;

namespace ReleaseFlowTests {
	[TestClass]
	public class SpeechLayerRetiredTests {
		///<summary>The two files that left the release, as v0.2 to v0.5.3 installed them in the program folder.</summary>
		private static readonly string[] _arrayFiles={ "Whisper.net.dll","Microsoft.Extensions.AI.Abstractions.dll" };

		///<summary>Every folder of the Release output but Helper32\ ends the release: none is passed over.</summary>
		[TestMethod]
		public void BuildRelease_SkipsNoFolderOfTheReleaseOutput_ButHelper32() {
			string script=TestPaths.ReadSource("tools","Build-Release.ps1").Replace("\r\n","\n");
			Match match=Regex.Match(script,@"(?s)\n\tif\(\$item\.PSIsContainer\)\{\n(.*?)\n\t\}\n");
			Assert.IsTrue(match.Success,"The scan of the Release output looks at the folders.");
			string[] arrayLines=match.Groups[1].Value.Split('\n').Select(x => x.Trim()).ToArray();
			CollectionAssert.AreEqual(new[] {
				"if($relative -eq $HelperFolder){ continue }",
				"$reason=Get-DenyReason $item.Name",
				"if($reason){ $problems.Add(\"Denied folder in the Release output: $relative ($reason)\") }",
				"else{ $problems.Add(\"Unexpected folder in the Release output: $relative\") }",
				"continue",
			},arrayLines,match.Value);
			CollectionAssert.AreEqual(new[] { "OpenDentalReplicationService","Helper32" },ForkReleases.ListSpecialDirs,
				"The release channel carries no other folder.");
		}

		[TestMethod]
		public void TheTwoFiles_AreRetired_DeniedAndDeletedOnAnUpgrade() {
			string script=TestPaths.ReadSource("tools","Build-Release.ps1");
			int indexDenyList=script.IndexOf("$DenyList=@(",StringComparison.Ordinal);
			Assert.IsTrue(indexDenyList>0,"Build-Release.ps1 has a deny-list.");
			string iss=TestPaths.ReadSource("installer","OpenPmsDental.iss");
			string notices=TestPaths.ReadSource("THIRD-PARTY-NOTICES.txt");
			foreach(string fileName in _arrayFiles) {
				CollectionAssert.Contains(ForkReleases.ListRetiredFiles,fileName,"Never published again by the release channel.");
				Assert.IsFalse(ForkReleases.ShouldPublishFile(fileName),fileName);
				Assert.IsFalse(script.Substring(0,indexDenyList).Contains("'"+fileName+"'"),"Build-Release.ps1 still ships "+fileName);
				StringAssert.Contains(script.Substring(indexDenyList),"@('"+fileName+"',","Build-Release.ps1 refuses "+fileName+".");
				StringAssert.Contains(iss,@"Type: files; Name: ""{app}\"+fileName+@"""","An upgrade removes "+fileName);
				Assert.IsFalse(notices.Contains(Path.GetFileNameWithoutExtension(fileName)),"The notices still name "+fileName);
			}
		}

		///<summary>No project of the program gets the packages back through another one: neither they nor the native runtimes are in its lock file.
		///</summary>
		[TestMethod]
		public void TheProgramsLockFile_HasNoneOfThePackages() {
			string[] arrayIds=NuGetFiles.ReadLockFile(Path.Combine(TestPaths.RepoRoot,"OpenPmsDental","packages.lock.json")).Select(x => x.Id).ToArray();
			Assert.IsTrue(arrayIds.Length>=25,"The program's lock file names its packages.");
			string[] arrayFound=arrayIds.Where(x => x.StartsWith("Whisper.net",StringComparison.OrdinalIgnoreCase)
				|| x.Equals("Microsoft.Extensions.AI.Abstractions",StringComparison.OrdinalIgnoreCase)).ToArray();
			Assert.AreEqual(0,arrayFound.Length,string.Join(", ",arrayFound));
		}
	}
}
