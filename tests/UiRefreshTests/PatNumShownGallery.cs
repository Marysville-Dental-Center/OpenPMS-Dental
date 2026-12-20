// CHART-PATNUM (docs/specs/patient-number-shown.md, its gallery; owner, 2026-12-19): the patient number shown where the chart number was, and
// a claim's number under it in the Account module.
// - family: the Family module's Patient Information with the Chart Num row added (a practice adds it in its display fields). Before: "Chart
//   Num" and the chart number where the practice put it; after: "Patient Num" and the patient number, the first row, in bold.
// - account: the Account module, a sent claim, Show payment numbers on. After: "Claim Number:" under the claim, as under a payment.
// - preferences-account-general, preferences-billing-statements: Setup > Preferences, the two labels that changed.
// The same file runs on the tree before CHART-PATNUM for the before pictures. Opt-in: OPMS_PATNUM_GALLERY names the folder, OPMS_PATNUM_SIDE
// is before or after (default after). Files <side>/<name>-<100|150>.png. Fictional practice (DocScreenshots' sample) in a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PatNumShownGallery {
		public const string VARIABLE_FOLDER="OPMS_PATNUM_GALLERY";
		public const string VARIABLE_SIDE="OPMS_PATNUM_SIDE";
		private static readonly (string name,string window)[] _arrayWindows={
			("preferences-account-general","OpenPmsDental.UserControlAccountGeneral"),
			("preferences-billing-statements","OpenPmsDental.UserControlManageBillingStatements"),
		};

		private static string GetFolderSide() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder, "+VARIABLE_SIDE+" before or after.");
			}
			string folderSide=Path.Combine(folder,Environment.GetEnvironmentVariable(VARIABLE_SIDE)=="before" ? "before" : "after");
			Directory.CreateDirectory(folderSide);
			return folderSide;
		}

		[TestMethod]
		public void Gallery_PatNumShown_SetupPages_At100And150() {
			string folderSide=GetFolderSide();
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				foreach((string name,string window) in _arrayWindows) {
					ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey==window);
					foreach(float scale in new[] { 1f,1.5f }) {
						using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
						Control root=builtWindow.Root;
						if(scale!=1f) {
							builtWindow.LayOutAt(scale);
						}
						FitGallery.SettleAfterHandles(builtWindow);
						if(scale!=1f) {
							GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
						}
						DesignSheetWindows.CreateHandles(root);
						DocScreenshots.Settle();
						using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
						bitmap.Save(Path.Combine(folderSide,name+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
						countPictures++;
					}
				}
			},TimeSpan.FromMinutes(10));
			Assert.AreEqual(_arrayWindows.Length*2,countPictures);
		}

		[TestMethod]
		public void Gallery_PatNumShown_Modules_At100And150() {
			string folderSide=GetFolderSide();
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					long patNum=docSampleData.PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					Patient patient=Patients.GetPat(patNum);
					Patient patientOld=patient.Copy();
					patient.ChartNumber="A100";
					Patients.Update(patient,patientOld);
					AddChartNumRow();
					InsertClaim(patient);
					Prefs.UpdateBool(PrefName.AccountShowPaymentNums,true);
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(int)Math.Round(scale*100);
							DocScreenshots.Save(folderSide,"family"+suffix,listSaved,listFailed,() => DocScreenshots.DrawModule(EnumModuleType.Family,
								new ControlFamily(),control => {
									((ControlFamily)control).InitializeOnStartup();
									((ControlFamily)control).ModuleSelected(patNum);
								},scale));
							DocScreenshots.Save(folderSide,"account"+suffix,listSaved,listFailed,() => DocScreenshots.DrawModule(EnumModuleType.Account,
								new ControlAccount(),control => {
									((ControlAccount)control).InitializeOnStartup();
									((ControlAccount)control).ModuleSelected(patNum);
								},scale));
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(15));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) {
					Console.WriteLine("The scratch database was not dropped ("+ex.GetType().Name+"); drop docs_screens_* by hand.");
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(4,listSaved.Count);
		}

		///<summary>The Patient Information rows a practice sees by default, with Chart Num added after the billing type, as a practice adds it in
		///Setup > Display Fields.</summary>
		private static void AddChartNumRow() {
			List<DisplayField> listDisplayFields=DisplayFields.GetDefaultList(DisplayFieldCategory.PatientInformation);
			int index=listDisplayFields.FindIndex(x => x.InternalName=="Billing Type");
			listDisplayFields.Insert(index<0 ? 0 : index+1,new DisplayField("Chart Num",0,DisplayFieldCategory.PatientInformation));
			for(int i=0;i<listDisplayFields.Count;i++) {
				listDisplayFields[i].ItemOrder=i;
				DisplayFields.Insert(listDisplayFields[i]);
			}
			DisplayFields.RefreshCache();
		}

		///<summary>A primary claim, sent, for the patient's last completed procedure.</summary>
		private static void InsertClaim(Patient patient) {
			Procedure procedure=Procedures.Refresh(patient.PatNum).FindAll(x => x.ProcStatus==ProcStat.C).OrderByDescending(x => x.ProcDate).First();
			InsSub insSub=InsSubs.GetOne(PatPlans.Refresh(patient.PatNum)[0].InsSubNum);
			Claim claim=new Claim {
				PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="S",
				DateService=procedure.ProcDate,DateSent=procedure.ProcDate.AddDays(1),ProvTreat=procedure.ProvNum,ProvBill=procedure.ProvNum,
				ClaimFee=procedure.ProcFee,ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm),
			};
			Claims.Insert(claim);
			ClaimProcs.Insert(new ClaimProc {
				ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,
				ProvNum=procedure.ProvNum,Status=ClaimProcStatus.NotReceived,FeeBilled=procedure.ProcFee,InsPayEst=Math.Round(procedure.ProcFee*0.8,2),
				AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,BaseEst=procedure.ProcFee*0.8,ProcDate=procedure.ProcDate,DateCP=procedure.ProcDate,
				CodeSent=ProcedureCodes.GetStringProcCode(procedure.CodeNum),LineNumber=1,
			});
		}
	}
}
