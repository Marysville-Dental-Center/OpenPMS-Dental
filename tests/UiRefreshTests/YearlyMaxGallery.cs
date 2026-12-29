// The gallery of the mark "Separate from the yearly maximum" (docs/port-notes/YEARLY-MAX.md): Edit Benefit and Edit Benefits, full and simplified, at 100% and 150%, on a scratch database (DocScreenshotDb). At 100% it
// also draws the picture of the how-to. The "before" pictures were drawn by this file with the windows as they were and OPMS_YEARLYMAX_NAME=before: what is new is set by its name.
// Opt-in: OPMS_YEARLYMAX_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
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
	public class YearlyMaxGallery {
		public const string VARIABLE_FOLDER="OPMS_YEARLYMAX_GALLERY";
		public const string VARIABLE_NAME="OPMS_YEARLYMAX_NAME";

		[TestMethod]
		public void Gallery_YearlyMax_At100And150() {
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
					Save(folder,"howto-yearly-maximum",listSaved,listFailed,() => DrawEditBenefit(2,1f));
					foreach(float scale in new[] { 1f,1.5f }) {
						string suffix="-"+name+"-"+(scale==1f ? "100" : "150");
						Save(folder,"yearly-max-benefits-full"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormInsBenefits(1,0) { ListBenefits=GetBenefits(isFull:true),Note="" },scale));
						Save(folder,"yearly-max-benefits-simplified"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormInsBenefits(1,0) { ListBenefits=GetBenefits(isFull:false),Note="" },scale));
						foreach((string what,int index) in new[] { ("counts",1),("separate",2),("not-decided",3),("other",0) }) {
							Save(folder,"yearly-max-edit-"+what+suffix,listSaved,listFailed,() => DrawEditBenefit(index,scale));
						}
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
			Assert.AreEqual(12,listSaved.Count(x => x.Contains("yearly-max-")),string.Join("; ",listSaved));
		}

		private static Bitmap DrawEditBenefit(int index,float scale) {
			List<Benefit> listBenefits=GetBenefits(isFull:false);
			FormBenefitEdit formBenefitEdit=new FormBenefitEdit(0,1) { BenefitCur=listBenefits[index] };
			typeof(FormBenefitEdit).GetField("ListBenefitsAll")?.SetValue(formBenefitEdit,listBenefits);
			return FB3Gallery.DrawDialogAt(formBenefitEdit,scale);
		}

		///<summary>A plan with a person's and a family's yearly maximum and four limits: one that counts, one that is separate, two that nobody decided. isFull: with a second maximum, so that the window opens with the full list.</summary>
		private static List<Benefit> GetBenefits(bool isFull) {
			Benefit create(InsBenefitType insBenefitType,EbenefitCategory? ebenefitCategory,double amount,int percent,BenefitCoverageLevel benefitCoverageLevel,string decision="") {
				Benefit benefit=new Benefit { PlanNum=1,BenefitType=insBenefitType,CovCatNum=ebenefitCategory==null ? 0 : CovCats.GetForEbenCat(ebenefitCategory.Value).CovCatNum,MonetaryAmt=amount,Percent=percent,
					CoverageLevel=benefitCoverageLevel,TimePeriod=BenefitTimePeriod.CalendarYear };
				System.Reflection.FieldInfo? fieldInfo=typeof(Benefit).GetField("YearlyMaximum");
				if(decision!="" && fieldInfo!=null) {
					fieldInfo.SetValue(benefit,Enum.Parse(fieldInfo.FieldType,decision));
				}
				return benefit;
			}
			List<Benefit> listBenefits=new List<Benefit> { create(InsBenefitType.Limitations,null,1500,-1,BenefitCoverageLevel.Individual),
				create(InsBenefitType.Limitations,EbenefitCategory.Crowns,1000,-1,BenefitCoverageLevel.Individual,"Counts"),
				create(InsBenefitType.Limitations,EbenefitCategory.Endodontics,800,-1,BenefitCoverageLevel.Individual,"Separate"),
				create(InsBenefitType.Limitations,EbenefitCategory.Periodontics,600,-1,BenefitCoverageLevel.Individual),
				create(InsBenefitType.Limitations,EbenefitCategory.Orthodontics,1200,-1,BenefitCoverageLevel.Individual),
				create(InsBenefitType.Limitations,null,3000,-1,BenefitCoverageLevel.Family),create(InsBenefitType.Deductible,null,50,-1,BenefitCoverageLevel.Individual),
				create(InsBenefitType.CoInsurance,EbenefitCategory.Restorative,-1,80,BenefitCoverageLevel.None),create(InsBenefitType.CoInsurance,EbenefitCategory.Crowns,-1,50,BenefitCoverageLevel.None) };
			if(isFull) {
				listBenefits.Add(create(InsBenefitType.Limitations,EbenefitCategory.General,1400,-1,BenefitCoverageLevel.Individual));
			}
			return listBenefits;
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
