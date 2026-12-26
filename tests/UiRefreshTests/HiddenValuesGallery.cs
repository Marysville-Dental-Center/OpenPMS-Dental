// The gallery of HIDDEN-VALUES (docs/port-notes/HIDDEN-VALUES.md): how a stored value that was hidden since looks, in Edit Benefit (its category) and Edit Payment (its type), at 100% and
// 150% on DocScreenshots' fictional practice in a scratch database (DocScreenshotDb). The "before" pictures were drawn by this file with the two windows as they were (commit abe9e4768) and
// OPMS_HIDDENVALUES_NAME=before.
// Opt-in: OPMS_HIDDENVALUES_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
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
	public class HiddenValuesGallery {
		public const string VARIABLE_FOLDER="OPMS_HIDDENVALUES_GALLERY";
		public const string VARIABLE_NAME="OPMS_HIDDENVALUES_NAME";

		[TestMethod]
		public void Gallery_HiddenValues_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the HIDDEN-VALUES pictures.");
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
					DocSampleData docSampleData=DocSampleData.Insert();
					FormOpenDental.PatNumCur=docSampleData.PatNumSelected;
					Patient patient=Patients.GetPat(docSampleData.PatNumSelected);
					CovCat covCat=new CovCat { Description="Crowns",DefaultPercent=-1,CovOrder=99,IsHidden=true };
					CovCats.Insert(covCat);
					CovCats.RefreshCache();
					Def def=new Def { Category=DefCat.PaymentTypes,ItemName="Money Order",ItemOrder=99,ItemValue="",IsHidden=true };
					Defs.Insert(def);
					Cache.Refresh(InvalidType.Defs);
					Payment payment=new Payment { PatNum=patient.PatNum,PayDate=new DateTime(2026,12,4),DateEntry=new DateTime(2026,12,4),PayAmt=85,PayType=def.DefNum,CheckNum="",BankBranch="",PayNote="" };
					Payments.Insert(payment);
					PaySplits.Insert(new PaySplit { PayNum=payment.PayNum,PatNum=patient.PatNum,ProvNum=patient.PriProv,SplitAmt=85,DatePay=payment.PayDate,ProcDate=payment.PayDate,DateEntry=payment.PayDate });
					foreach(float scale in new[] { 1f,1.5f }) {
						string suffix="-"+name+"-"+(scale==1f ? "100" : "150");
						Save(folder,"hidden-benefit"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormBenefitEdit(0,1) { BenefitCur=new Benefit { PlanNum=1,CovCatNum=covCat.CovCatNum,
							BenefitType=InsBenefitType.CoInsurance,Percent=50,MonetaryAmt=-1,TimePeriod=BenefitTimePeriod.CalendarYear } },scale));
						Save(folder,"hidden-payment"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
							new FormPayment(patient.Copy(),Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false) { IsNew=false },scale));
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual("",string.Join("; ",listFailed));
			Assert.AreEqual(4,listSaved.Count(x => x.Contains("hidden-")),string.Join("; ",listSaved));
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
