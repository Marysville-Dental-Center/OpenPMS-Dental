// The gallery of two benefits of one kind (docs/port-notes/B-INSH.md): Edit Benefits of a plan with two annual maximums, at 100% and 150%, on a scratch database (DocScreenshotDb). The "before"
// pictures were drawn by this file with the window as it was and OPMS_BENEFITSTWO_NAME=before.
// Opt-in: OPMS_BENEFITSTWO_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class BenefitsTwoGallery {
		public const string VARIABLE_FOLDER="OPMS_BENEFITSTWO_GALLERY";
		public const string VARIABLE_NAME="OPMS_BENEFITSTWO_NAME";

		[TestMethod]
		public void Gallery_BenefitsTwo_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
				return;
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string name=Environment.GetEnvironmentVariable(VARIABLE_NAME)??"after";
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					foreach(float scale in new[] { 1f,1.5f }) {
						string suffix="-"+name+"-"+(scale==1f ? "100" : "150");
						Save(folder,"benefits-two"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormInsBenefits(1,0) { ListBenefits=GetBenefits(),Note="" },scale));
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual("",string.Join("; ",listFailed));
			Assert.AreEqual(2,listSaved.Count(x => x.Contains("benefits-two")),string.Join("; ",listSaved));
		}

		private static List<Benefit> GetBenefits() {
			Benefit create(InsBenefitType insBenefitType,EbenefitCategory? ebenefitCategory,double amount,int percent,BenefitCoverageLevel benefitCoverageLevel) => new Benefit { PlanNum=1,BenefitType=insBenefitType,
				CovCatNum=ebenefitCategory==null ? 0 : CovCats.GetForEbenCat(ebenefitCategory.Value).CovCatNum,MonetaryAmt=amount,Percent=percent,CoverageLevel=benefitCoverageLevel,
				TimePeriod=BenefitTimePeriod.CalendarYear };
			return new List<Benefit> { create(InsBenefitType.Limitations,null,1500,-1,BenefitCoverageLevel.Individual),create(InsBenefitType.Limitations,EbenefitCategory.General,1000,-1,BenefitCoverageLevel.Individual),
				create(InsBenefitType.Deductible,null,50,-1,BenefitCoverageLevel.Individual),create(InsBenefitType.CoInsurance,EbenefitCategory.Restorative,-1,80,BenefitCoverageLevel.None),
				create(InsBenefitType.CoInsurance,EbenefitCategory.Crowns,-1,50,BenefitCoverageLevel.None) };
		}

		private static void Save(string folder,string name,List<string> listSaved,List<string> listFailed,Func<Bitmap> funcDraw) {
			try {
				DocScreenshots.Save(folder,name,listSaved,listFailed,funcDraw);
			}
			finally {
				FB2aScreenshots.ClearMainWindowStandIn();
			}
		}
	}
}
