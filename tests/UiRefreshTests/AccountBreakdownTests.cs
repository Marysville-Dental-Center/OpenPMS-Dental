// The Account module's two small lists, which show while the mouse is over the unearned amount and over the insurance estimate: they are as high as their header and rows at every scale, so no scroll bar lies
// over their last column, and their rows are measured at their width (docs/port-notes/UI-COLS.md, section 8). The test uses no database. The gallery draws the two lists in the module on DocScreenshots' fictional practice in a scratch database; it is
// opt-in: OPMS_ACCOUNT_BREAKDOWN_GALLERY names the folder, OPMS_ACCOUNT_BREAKDOWN_NAME is "before" or "after". Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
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
	public class AccountBreakdownTests {
		private static readonly string[] _arrayGrids=new[] { "gridUnearnedBreakdown","gridInsEstOpenClaims" };

		[TestMethod]
		public void TheListsUnderTheMouse_ShowEveryRowOnOneLine_WithoutAScrollBar_AtEveryScale() {
			List<string> listProblems=new List<string>();
			StaRunner.Run(() => {
				foreach(float scale in new[] { 1f,1.25f,1.5f }) {
					using(new GridColumnFitTests.PrefCacheEmptyScope())
					using(HostFormOD hostFormOD=new HostFormOD(new Size(1200,700))) {
						LayoutManagerForms layoutManager=hostFormOD.GetLayoutManager();
						layoutManager.SetScaleMS(scale);
						ControlAccount controlAccount=new ControlAccount { Bounds=new Rectangle(0,0,1100,650) };
						layoutManager.Add(controlAccount,hostFormOD);
						layoutManager.LayoutControlBoundsAndFonts(hostFormOD);
						Assert.AreEqual(scale,((LayoutManagerForms)typeof(ControlAccount).GetField("LayoutManager")!.GetValue(controlAccount)!).ScaleMy(),"the module's scale");
						foreach(string name in _arrayGrids) {
							foreach(int countRows in new[] { 1,2,9 }) {
								GridOD gridOD=GetGrid(controlAccount,name);
								Fill(gridOD,countRows);
								typeof(ControlAccount).GetMethod("EndUpdateBreakdown",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(controlAccount,new object[] { gridOD });
								string place=name+" with "+countRows+" rows at "+scale.ToString(CultureInfo.InvariantCulture)+": ";
								if(gridOD.ListGridRows.Any(x => x.State.HeightTotal>24*scale)) {//17 for one line at 100%, 32 for two
									listProblems.Add(place+"a row of two lines");
								}
								if(gridOD.Controls.OfType<VScrollBar>().Single().Enabled) {
									listProblems.Add(place+"a scroll bar");
								}
								Assert.AreEqual((int)Math.Round(200*scale),gridOD.Width,1f,place+"the width of its columns");
							}
						}
					}
				}
			});
			Assert.AreEqual("",string.Join("; ",listProblems));
		}

		///<summary>Filled anew, as the module does for each patient, up to its EndUpdate: the size the list had before must not count.</summary>
		private static void Fill(GridOD gridOD,int countRows) {
			gridOD.BeginUpdate();
			gridOD.Columns.Clear();
			gridOD.Columns.Add(new GridColumn("Type",120));
			gridOD.Columns.Add(new GridColumn("Amount",80,HorizontalAlignment.Right));
			gridOD.ListGridRows.Clear();
			for(int i=0;i<countRows;i++) {
				gridOD.ListGridRows.Add(new GridRow("Prepayment","1,125.50"));
			}
		}

		private static GridOD GetGrid(object controlAccount,string name) {
			return (GridOD)typeof(ControlAccount).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(controlAccount)!;
		}

		[TestMethod]
		public void Gallery_AccountBreakdown_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_ACCOUNT_BREAKDOWN_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_ACCOUNT_BREAKDOWN_GALLERY names the folder.");
				return;
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string name=Environment.GetEnvironmentVariable("OPMS_ACCOUNT_BREAKDOWN_NAME")??"after";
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
					long patNum=DocSampleData.Insert().PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					InsertUnearnedAndEstimates(patNum);
					foreach(float scale in new[] { 1f,1.5f }) {
						foreach(string grid in _arrayGrids) {
							string file=(grid=="gridUnearnedBreakdown" ? "account-unearned-" : "account-insurance-estimate-")+name+"-"+(scale==1f ? "100" : "150");
							DocScreenshots.Save(folder,file,listSaved,listFailed,() => Draw(patNum,scale,grid));
							FB2aScreenshots.ClearMainWindowStandIn();
						}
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
			Assert.AreEqual(4,listSaved.Count(x => x.Contains("account-")),string.Join("; ",listSaved));
		}

		///<summary>Two kinds of unearned money, and three completed procedures on a claim that waits for its payment.</summary>
		private static void InsertUnearnedAndEstimates(long patNum) {
			Patient patient=Patients.GetPat(patNum);
			List<Def> listDefs=Defs.GetUnearnedDefs();
			if(listDefs.Count<2) {
				Defs.Insert(new Def { Category=DefCat.PaySplitUnearnedType,ItemName="Ortho Deposit",ItemOrder=98,ItemValue="" });
				Defs.Insert(new Def { Category=DefCat.PaySplitUnearnedType,ItemName="Prepaid Visit",ItemOrder=99,ItemValue="" });
				Cache.Refresh(InvalidType.Defs);
				listDefs=Defs.GetUnearnedDefs();
			}
			DateTime datePay=new DateTime(2026,12,4);
			for(int i=0;i<2;i++) {
				Payment payment=new Payment { PatNum=patNum,PayDate=datePay,DateEntry=datePay,PayAmt=1125.5+i*80,PayType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum,CheckNum="",BankBranch="",PayNote="" };
				Payments.Insert(payment);
				PaySplits.Insert(new PaySplit { PayNum=payment.PayNum,PatNum=patNum,ProvNum=patient.PriProv,SplitAmt=payment.PayAmt,DatePay=datePay,ProcDate=datePay,DateEntry=datePay,UnearnedType=listDefs[i].DefNum });
			}
			List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
			InsSub insSub=InsSubs.GetOne(listPatPlans[0].InsSubNum);
			Claim claim=new Claim { PatNum=patNum,ClaimType="P",ClaimStatus="S",DateService=datePay,DateSent=datePay,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,ProvTreat=patient.PriProv,ProvBill=patient.PriProv };
			Claims.Insert(claim);
			foreach(Procedure procedure in Procedures.Refresh(patNum).Where(x => x.ProcStatus==ProcStat.C).Take(3)) {
				ClaimProcs.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=patNum,ProvNum=patient.PriProv,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,DateCP=datePay,ProcDate=datePay,
					Status=ClaimProcStatus.NotReceived,FeeBilled=procedure.ProcFee,InsPayEst=procedure.ProcFee*0.8,WriteOff=12.5 });
			}
		}

		///<summary>The module with the list shown as under the mouse: the list and what is around it.</summary>
		private static Bitmap Draw(long patNum,float scale,string grid) {
			Rectangle rectangle=Rectangle.Empty;
			Bitmap bitmapModule=DesignSheetWindows.DrawAtDpi(scale,() => DocScreenshots.DrawModule(EnumModuleType.Account,new ControlAccount(),control => {
				((ControlAccount)control).InitializeOnStartup();
				((ControlAccount)control).ModuleSelected(patNum);
			},scale,control => {
				GridStyleGallery.ScaleFontsAsWindowsDoes(control,scale);
				GridOD gridOD=GetGrid(control,grid);
				gridOD.Visible=true;
				rectangle=gridOD.Bounds;
				rectangle.Offset(control.Location);
				rectangle.Inflate((int)(60*scale),(int)(35*scale));
			}));
			using(bitmapModule) {
				rectangle.Intersect(new Rectangle(Point.Empty,bitmapModule.Size));
				return bitmapModule.Clone(rectangle,bitmapModule.PixelFormat);
			}
		}
	}
}
