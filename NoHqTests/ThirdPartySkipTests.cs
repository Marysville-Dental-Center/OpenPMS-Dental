// The scans that walk the repository tree skip third-party/: it holds the git submodules (PDFsharp, WeCantSpell.Hunspell, the Direct
// Project's nhin-d), upstream repositories whose own forms, projects and examples are not this repository's code. An initialised submodule
// must not fail a scan (nhin-d's NLog examples set AutoScaleMode.Font). It reads the scans' skip rules only: no files, build or database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NoHqTests {
	[TestClass]
	public class ThirdPartySkipTests {
		private const string THIRD_PARTY="third-party";

		[TestMethod]
		public void TreeScans_SkipThirdParty() {
			Assert.IsTrue(AutoScaleModeScanTests.ArrayExcludedFolders.Contains(THIRD_PARTY,StringComparer.OrdinalIgnoreCase),"AutoScaleModeScanTests");
			Assert.IsTrue(Helper32VendorScanTests.ArrayFoldersSkipped.Contains(THIRD_PARTY,StringComparer.OrdinalIgnoreCase),"Helper32VendorScanTests");
			Assert.IsTrue(BrandTests._arrayFoldersSkipped.Contains(THIRD_PARTY,StringComparer.OrdinalIgnoreCase),"BrandTests");
			Assert.IsTrue(ObsoletePrefNamesTests._arrayFoldersSkipped.Contains(THIRD_PARTY,StringComparer.OrdinalIgnoreCase),"ObsoletePrefNamesTests");
			string pathRoot=Path.Combine(Path.GetTempPath(),"repo");
			string pathProject=Path.Combine(pathRoot,THIRD_PARTY,"nhin-d","csharp","agent","Agent.csproj");
			Assert.IsTrue(CdtRetiredTests.IsUnderIgnoredFolder(pathRoot,pathProject),"CdtRetiredTests");
			Assert.IsFalse(CdtRetiredTests.IsUnderIgnoredFolder(pathRoot,Path.Combine(pathRoot,"OpenPmsDental","OpenPmsDental.csproj")),"CdtRetiredTests");
			Assert.IsTrue(UiThemeScanTests.IsSkippedFolder(THIRD_PARTY+@"\nhin-d\csharp\Form1.cs"),"UiThemeScanTests");
			Assert.IsFalse(UiThemeScanTests.IsSkippedFolder(@"OpenPmsDental\Forms\FormUpdateSetup.cs"),"UiThemeScanTests");
		}
	}
}
