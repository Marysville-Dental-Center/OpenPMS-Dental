// The gallery of BUGS-CHART (docs/specs/api-chart-clinical.md, 3.6): Perio Setup with the box "Save readings every", at 100% and 150%, on a scratch database
// (DocScreenshotDb). The same file drawn on the program before it is the gallery's "before".
// Opt-in: OPMS_PERIO_SETUP_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PerioSetupGallery {
		public const string VARIABLE_FOLDER="OPMS_PERIO_SETUP_GALLERY";

		[TestMethod]
		public void Gallery_PerioSetup_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder!);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					DocScreenshotDb.Create(dbName);
					foreach(float scale in new[] { 1f,1.5f }) {
						FB3Gallery.Save(folder,"perio-setup-"+(scale==1f ? "100" : "150"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormPerioSetup(),scale));
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(2,listSaved.Count,string.Join("; ",listFailed));
		}
	}
}
